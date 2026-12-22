using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Client.ViewModel;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Launchers;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Client gun controller. Runs every frame (Before stage) for responsive input:
    /// trigger timing (auto / burst / semi at the gun's rpm, pump/bolt cycle), ADS, recoil, bloom, predicted effects and the
    /// fire packets. Reload / unjam / fire mode come from rebindable hotkeys. The server is authoritative for ammo, damage,
    /// durability and jams; the client predicts ammo with the ma:seq acknowledgement and mirrors server timing for visuals.
    ///
    /// Input quirk: vanilla only starts a held-item use while no other use is running, and treats LMB+RMB together as "reset",
    /// so the trigger and ADS are read from the raw in-world mouse state here instead of OnHeldAttack*/OnHeldInteract*.
    /// Vanilla LMB (block breaking / melee) is suppressed through the InWorldAction event.
    /// </summary>
    public partial class FirearmClient : IRenderer
    {
        public static FirearmClient Instance { get; private set; }

        public const string HotkeyReload = "modernarsenal-reload";
        public const string HotkeyFireMode = "modernarsenal-firemode";
        public const string HotkeyInspect = "modernarsenal-inspect";
        public const string HotkeyAmmoType = "modernarsenal-ammotype";
        private const float CycleSoundDelay = GunTiming.CycleSoundDelay;
        private const long BurstLockoutMs = GunTiming.BurstLockoutMs;
        private const long TriggerBufferMs = 150;

        // SafeRun contexts (one per entry point; see Shared/SafeRun.cs). Any exception escaping a client renderer / tick / callback is fatal.
        private const string CtxFrame = "client.frame", CtxNet = "client.net", CtxInput = "client.input", CtxHud = "client.hud", CtxLasers = "client.lasers";
        // review-2026-12: one circuit breaker per packet handler (a failing remote-shot handler must not switch off the own gun's events)
        private const string CtxNetGunEvent = CtxNet + ".gunevent", CtxNetHitConfirm = CtxNet + ".hitconfirm", CtxNetShotFx = CtxNet + ".shotfx",
            CtxNetGunSound = CtxNet + ".gunsound", CtxNetShotResult = CtxNet + ".shotresult", CtxNetBayonetImpact = CtxNet + ".bayonetimpact";
        private float frameDt;
        private Action hudInner;   // guarded immediate HUD refresh (after every shot / server event)
        private readonly Action frameInner;

        private readonly ICoreClientAPI capi;
        private readonly IClientNetworkChannel channel;
        private readonly Random rand = new Random();

        public AdsController Ads { get; }
        public RecoilController Recoil { get; }
        /// <summary>CoD-style view model: animation/motion state, current mesh set, renderer, FP-hand hiding.</summary>
        public ViewModelAnimator VmAnim { get; } = new ViewModelAnimator();
        public VmMeshSet VmSet { get; private set; }
        /// <summary>True while the custom FP renderer draws the held gun (vanilla held item and FP hands hidden).</summary>
        public bool ViewModelActive { get; private set; }
        private readonly ViewModelConfig vmCfg;
        private VmGunConfig vmGun;
        private readonly ViewModelRenderer vmRenderer;
        private readonly MuzzleFlashFx vmFlash;
        private readonly FpHandsHider fpHands;
        /// <summary>.mavm hands on: keep the vanilla FP hands (debug; they do not follow the gun).</summary>
        private bool devShowHands;
        public FirearmEffects Fx { get; }
        public MountPoints Mounts { get; }
        private readonly OverlayRenderer overlay;
        private HudAmmo hud;
        private long hudTickId, laserTickId;

        // --- held gun
        private ItemSlot slot;
        private ItemStack stack;
        private int slotNum = -1;
        private int heldItemId;
        private FirearmProps props;
        private FirearmStats stats;
        private long statsMs;
        private bool heldStatApplied;

        // --- trigger
        private double nextShotMs;
        private long cycleUntilMs, burstLockUntilMs, bufferedPressUntil, lastDryMs;
        private long scopeCycleEndMs;   // v052-gapfix: end of the bolt cycle that is being worked off the scope (0 = none)
        private long rackUntilMs;   // review-2026-12: mirror of the server's per-player pump-rack lockout (ShooterState.NoFireUntilMs)
        private int burstLeft;
        private bool triggerPrev;
        private long sprintCueUntil, lastSprintErrMs, dryFlashUntil;
        /// <summary>Full wording on screen (client setting); off = icons, tints and sounds only.</summary>
        private static bool FullText => ArsenalClientConfig.Current.HudTextFull;
        private float bloom;
        private bool rmbPrev, adsToggled;

        // --- ammo prediction: shots sent but not yet acknowledged via the stack's ma:seq
        private int seqCounter;
        private readonly List<(int seq, long ms)> pending = new List<(int, long)>();
        // Authoritative ammo carried by server events (ReloadDone / ShellLoaded / ShotRejected): valid until the stack sync that
        // carries the same value arrives (the event usually comes first), so the HUD / dry-click logic never sees a stale count.
        private int ammoHint = -1, ammoHintBase;
        private long ammoHintUntil;

        // --- fire mode prediction (until the server's stack sync arrives)
        private int modeOverride = -1;
        private long modeOverrideUntil;

        // --- mirrored server timing (visuals / HUD / input gating)
        private bool reloading, reloadSingle, unjamming, reloadFromEmpty;
        private long reloadStartMs, reloadNextMs, reloadTimeoutMs, unjamTimeoutMs, localJamUntil;
        private float shellSeconds;

        public double RenderOrder => 0.05;
        public int RenderRange => 0;

        public bool HoldingGun => props != null;

        public FirearmClient(ICoreClientAPI capi)
        {
            Instance = this;
            MAItemFirearm.ResetRendererFailed();
            this.capi = capi;
            foreach (string ctx in new[] { CtxFrame, CtxInput, CtxHud, CtxLasers, CtxLaserDraw, CtxHeat,   // v052-heavy: CtxHeat
                CtxNetGunEvent, CtxNetHitConfirm, CtxNetShotFx, CtxNetGunSound, CtxNetShotResult, CtxNetBayonetImpact }) SafeRun.Reset(ctx);
            frameInner = () => RenderFrameInner(frameDt);
            channel = capi.Network.GetChannel(ArsenalIds.ChannelFire);
            // Packet handlers run as main-thread tasks: an exception there is as fatal as one in a renderer.
            channel.SetMessageHandler<GunEventPacket>(pkt => SafeRun.Guard(capi.Logger, CtxNetGunEvent, () => OnGunEvent(pkt)));
            channel.SetMessageHandler<HitConfirmPacket>(pkt => SafeRun.Guard(capi.Logger, CtxNetHitConfirm, () => OnHitConfirm(pkt)));
            channel.SetMessageHandler<ShotFxPacket>(pkt => SafeRun.Guard(capi.Logger, CtxNetShotFx, () => OnShotFx(pkt)));

            channel.SetMessageHandler<GunSoundPacket>(pkt => SafeRun.Guard(capi.Logger, CtxNetGunSound, () =>
            {
                if (pkt != null) ModernArsenal.Audio.HearingClient.OnGunSound(capi, pkt);   // v06-audio: close/distant variant, speed-of-sound delay, ear ringing (was a plain PlayAt)
            }));

            Ads = new AdsController(capi);
            Recoil = new RecoilController(capi);
            vmCfg = ViewModelConfig.Load(capi);
            VmAnim.Init(capi, vmCfg);
            fpHands = new FpHandsHider(capi);
            vmRenderer = new ViewModelRenderer(capi, this);
            vmFlash = new MuzzleFlashFx(capi, this);
            MuzzleFlashFx.Enabled = vmCfg.FlashSprite;
            Fx = new FirearmEffects(capi) { MuzzleLightEnabled = vmCfg.MuzzleLight };
            Fx.OwnGunHidden = () => HideHeldGun && capi.World?.Player?.CameraMode == EnumCameraMode.FirstPerson;
            Mounts = new MountPoints(capi);
            Ballistic = new ClientBallistics(capi, Fx);   // simulated bullets (realistic mode)
            channel.SetMessageHandler<ShotResultPacket>(pkt => SafeRun.Guard(capi.Logger, CtxNetShotResult, () => Ballistic.OnResult(pkt)));
            channel.SetMessageHandler<BayonetImpactPacket>(pkt => SafeRun.Guard(capi.Logger, CtxNetBayonetImpact, () => OnBayonetImpact(pkt)));   // v052-gaps
            RegisterZeroKeys();
            overlay = new OverlayRenderer(capi);

            capi.Input.RegisterHotKey(HotkeyReload, Lang.Get("modernarsenal:hotkey-reload"), GlKeys.R, HotkeyType.CharacterControls);
            capi.Input.RegisterHotKey(HotkeyFireMode, Lang.Get("modernarsenal:hotkey-firemode"), GlKeys.B, HotkeyType.CharacterControls);
            capi.Input.SetHotKeyHandler(HotkeyReload, k => GuardKey(OnReloadKey, k));
            capi.Input.SetHotKeyHandler(HotkeyFireMode, k => GuardKey(OnFireModeKey, k));
            // Inspect: I is unused by vanilla 1.22.7 (H handbook, J journal, M map, Y time switch); rebindable in Settings > Controls.
            capi.Input.RegisterHotKey(HotkeyAmmoType, Lang.Get("modernarsenal:hotkey-ammotype"), GlKeys.N, HotkeyType.CharacterControls);   // plain N is free (vanilla only binds Ctrl+N)
            capi.Input.SetHotKeyHandler(HotkeyAmmoType, k => GuardKey(OnAmmoTypeKey, k));
            capi.Input.RegisterHotKey(HotkeyInspect, Lang.Get("modernarsenal:hotkey-inspect"), GlKeys.I, HotkeyType.CharacterControls);
            capi.Input.SetHotKeyHandler(HotkeyInspect, k => GuardKey(OnInspectKey, k));
            RegisterBayonetKey();   // v06-bayonet
            capi.Input.InWorldAction += OnInWorldAction;
            capi.Event.KeyUp += OnKeyUp;   // review-2026-12: releases the auto-repeat latch of the toggle keys

            capi.Event.RegisterRenderer(this, EnumRenderStage.Before, "modernarsenal-firearms");
            StartLaserStage();   // v0.600
            capi.Event.LevelFinalize += () =>
            {
                try
                {
                    hud = new HudAmmo(capi);
                    capi.Gui.RegisterDialog(hud);
                }
                catch (Exception e) { SafeRun.Warn(capi.Logger, "client.hudcreate", "Ammo HUD could not be created", e); hud = null; }
            };
            // The errorHandler overload catches whatever the body throws (a plain listener would rethrow into the game loop).
            hudTickId = capi.Event.RegisterGameTickListener(OnHudTick, SafeRun.ErrorHandler(capi.Logger, CtxHud), 50);
            hudInner = () => OnHudTick(0f);
            laserTickId = capi.Event.RegisterGameTickListener(RefreshOtherLasers, SafeRun.ErrorHandler(capi.Logger, CtxLasers), 500);
            StartHeat();   // v052-heavy: barrel smoke (FirearmClient.Smoke.cs)
            capi.Event.LeaveWorld += Teardown;
            capi.Event.LeaveWorld += fpHands.Flush;   // v06r-client CLI-5: the synchronous settings save stays on the leave path
            capi.Event.LeaveWorld += ViewModelMeshes.Dispose;
            capi.Event.ReloadShapes += ViewModelMeshes.Dispose;
            capi.Event.ReloadTextures += ViewModelMeshes.Dispose;
            capi.Event.PlayerDeath += p => { if (p == capi.World?.Player) Teardown(); };

            // .mavm is a developer tool: only with MA_DEV=1 in the environment or DevTools in the client config.
            if (ArsenalClientConfig.Current.DevTools || Environment.GetEnvironmentVariable("MA_DEV") == "1") RegisterDevCommand();
        }

        public void Dispose()
        {
            Teardown();
            fpHands.Flush();   // v06r-client CLI-5
            Ads.FlushFile();   // the crash-recovery file is written/deleted in the background during play
            capi.Input.InWorldAction -= OnInWorldAction;
            capi.Event.KeyUp -= OnKeyUp;
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Before);
            StopLaserStage();
            vmRenderer.Dispose();
            vmFlash.Dispose();
            capi.Event.LeaveWorld -= ViewModelMeshes.Dispose;
            capi.Event.LeaveWorld -= fpHands.Flush;
            capi.Event.ReloadShapes -= ViewModelMeshes.Dispose;
            capi.Event.ReloadTextures -= ViewModelMeshes.Dispose;
            ViewModelMeshes.Dispose();
            if (hudTickId != 0) capi.Event.UnregisterGameTickListener(hudTickId);
            if (laserTickId != 0) capi.Event.UnregisterGameTickListener(laserTickId);
            StopHeat();   // v052-heavy
            overlay.Dispose();
            Ballistic.Dispose();
            Fx.Dispose();
            hud?.TryClose();
            hud?.Dispose();
            if (Instance == this) Instance = null;
        }

        /// <summary>Drops ADS / restores FOV + sensitivity / removes stats. Idempotent; safe on every exit path.</summary>
        private void Teardown()
        {
            // Every step is independent: one failing step must not skip restoring FOV / sensitivity / hands / stats.
            void Step(string what, Action a)
            {
                try { a(); } catch (Exception e) { SafeRun.Warn(capi.Logger, "client.teardown." + what, "Teardown (" + what + ") failed", e); }
            }
            Step("ads", Ads.Reset);
            Step("recoil", Recoil.Reset);
            Step("vmanim", VmAnim.Reset);
            ViewModelActive = false;
            VmSet = null;
            Step("hands", fpHands.Restore);
            overlay.ScopeAlpha = 0f;
            overlay.DotAlpha = 0f; overlay.DotSpec = null;   // v06r-client CLI-1
            reloading = unjamming = false;
            burstLeft = 0;
            Step("stats", RemoveHeldStat);
            Step("holdanim", StopHoldAnimation);
            Step("gl", ResetGl);   // v06-launchers
            Step("mech", MechReset);   // v06g-mech
            Step("bipodvisuals", BipodVisuals.Clear);   // v052-fixes: other players bipod weights never leave the world
        }

        /// <summary>Hotkey handlers run from the input event: never throw, and pass the key through when something went wrong.</summary>
        private bool GuardKey(System.Func<KeyCombination, bool> handler, KeyCombination comb)
        {
            bool result = false;
            SafeRun.Guard(capi.Logger, CtxInput, () => result = handler(comb));
            return result;
        }

        /// <summary>review-2026-12: the gun keys act only in play, like the trigger: mouse grabbed, alive, not a spectator.</summary>
        private bool CanUseGunKeys()
        {
            IClientPlayer plr = capi.World?.Player;
            return capi.Input.MouseGrabbed && plr?.Entity != null && plr.Entity.Alive && plr.WorldData?.CurrentGameMode != EnumGameMode.Spectator;
        }

        // review-2026-12: keyboard auto-repeat sends KeyDown about 30 times a second while a key is held, and every KeyDown reaches the hotkey
        // handler. The toggle keys (fire mode, ammo type, inspect) act once per press: the key code is latched when it acts and released by
        // KeyUp, or by the frame loop once the key is no longer down (should another KeyUp listener swallow the event). The zero keys may
        // scroll while held, at most every ZeroRepeatMs. (R is not latched: the en-bloc hold-to-eject relies on its repeats.)
        private const long ZeroRepeatMs = 160;
        private readonly Dictionary<int, long> heldKeys = new Dictionary<int, long>();
        private readonly List<int> heldKeysScratch = new List<int>(4);

        /// <summary>True when this KeyDown should act: a new press, or (<paramref name="repeatMs"/> &gt; 0) a held key's repeat once that much time has passed.</summary>
        private bool KeyActs(KeyCombination comb, long repeatMs = 0)
        {
            if (comb == null) return true;
            long now = capi.ElapsedMilliseconds;
            if (heldKeys.TryGetValue(comb.KeyCode, out long last) && (repeatMs <= 0 || now - last < repeatMs)) return false;
            heldKeys[comb.KeyCode] = now;
            return true;
        }

        private void OnKeyUp(KeyEvent e)
        {
            if (e != null && heldKeys.Count > 0) heldKeys.Remove(e.KeyCode);
        }

        private void SweepHeldKeys()
        {
            if (heldKeys.Count == 0) return;
            bool[] raw = capi.Input.KeyboardKeyStateRaw;
            heldKeysScratch.Clear();
            foreach (int k in heldKeys.Keys) if (raw == null || k < 0 || k >= raw.Length || !raw[k]) heldKeysScratch.Add(k);
            for (int i = 0; i < heldKeysScratch.Count; i++) heldKeys.Remove(heldKeysScratch[i]);
        }

        // ================================================================== frame loop

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            // A renderer exception is fatal on the client. Guard + circuit breaker; on trip the settings we changed are restored.
            frameDt = dt;
            SafeRun.Guard(capi.Logger, CtxFrame, frameInner, Teardown);
            // review-2026-12: the shot / event refreshes of this frame, coalesced into one HUD update
            if (hudDirty) { hudDirty = false; if (hud != null && hudInner != null) SafeRun.Guard(capi.Logger, CtxHud, hudInner); }
        }

        private void RenderFrameInner(float dt)
        {
            IClientPlayer plr = capi.World?.Player;
            if (plr?.Entity == null) return;
            dt = Math.Min(dt, 0.1f);
            long now = capi.ElapsedMilliseconds;
            SweepHeldKeys();   // review-2026-12

            TrackHeld(plr);
            UpdateHoldAnimation(plr);
            try { TpAimFollow.Ensure(capi); }   // third person: torso follows the look pitch while a gun is held (every player)
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.tpaim.ensure", "Third-person aim follow setup failed", e); }
            MountPoints.UpdateFovScale(capi);
            Recoil.Update(dt);

            if (props == null)
            {
                ViewModelActive = false;
                // first-person arms: the grenade view model also replaces the vanilla FP hands (ViewModel/GrenadeViewModel)
                fpHands.Update(GrenadeViewModel.Active && vmCfg.HideFpHands && !devShowHands && !ArsenalClientConfig.Current.KeepFpHands);
                if (Ads.T > 0f || Ads.Target) Ads.Update(dt, false, 1f, 0.2f, 1f);
                overlay.ScopeAlpha = 0f;
                overlay.DotAlpha = 0f; overlay.DotSpec = null;   // v06r-client CLI-1
                return;   // (other players' lasers are drawn by the Opaque-stage LaserStage, even without a gun in hand)
            }

            if (now - statsMs > 250) { stats = FirearmStats.Compute(stack, capi.World); statsMs = now; }
            UpdateGl(now);   // v06-launchers: M203 fitted (GL mode, sway)
            ExpireMirroredTimers(now);
            UpdateMech(now);   // v06g-mech: staged reload stages, en-bloc hold (FirearmClient.Actions.cs)

            EntityPlayer ent = plr.Entity;
            bool inWorld = capi.Input.MouseGrabbed && !capi.IsGamePaused && ent.Alive
                           && plr.WorldData?.CurrentGameMode != EnumGameMode.Spectator;
            EntityControls c = ent.Controls;
            bool sprinting = c.Sprint && c.TriesToMove;
            bool lmb = inWorld && capi.Input.InWorldMouseButton.Left;
            bool rmb = inWorld && capi.Input.InWorldMouseButton.Right && c.HandUse != EnumHandInteract.BlockInteract;
            if (VmDebug.Enabled) // dev screenshot harness only (MA_AUTOSHOT); inert for players
            {
                if (VmDebug.ForceInWorld) inWorld = ent.Alive;
                sprinting = VmDebug.Sprint ?? sprinting;
                lmb = VmDebug.Lmb ?? lmb;
                rmb = VmDebug.Rmb ?? rmb;
            }

            // Menus / pause: drop ADS at once so the FOV and sensitivity we wrote never stay in the settings the player is editing.
            if (!inWorld && (Ads.T > 0f || Ads.Target))
            {
                bool wasAiming = Ads.Target;
                Ads.Reset();
                if (wasAiming) channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Ads, Value = 0, HotbarSlot = slotNum });
            }

            // The scope / zoom belong to the first-person sight: in third person (F5) cap the zoom and never show the overlay.
            bool fpView = plr.CameraMode == EnumCameraMode.FirstPerson;
            float zoom = fpView ? stats.AdsZoom : Math.Min(stats.AdsZoom, 1.3f);
            {
                // client option AdsZoomStrength: scales the magnification (1 + (zoom-1) * strength). Real scopes keep the full zoom
                // while ScopeZoomAlways is on; otherwise they follow the strength but never drop below a mild 1.25x.
                ArsenalClientConfig zc = ArsenalClientConfig.Current;
                bool scoped = stats.ScopeOverlay || VmOverlay != null;
                if (!(scoped && zc.ScopeZoomAlways) && zc.AdsZoomStrength < 0.999f)
                {
                    zoom = 1f + (zoom - 1f) * zc.AdsZoomStrength;
                    if (scoped) zoom = Math.Max(zoom, Math.Min(stats.AdsZoom, 1.25f));
                }
            }
            // Hold or toggle aim (client option). Sneak + RMB on something is a block/entity use, not an aim input.
            ArsenalClientConfig ccfg = ArsenalClientConfig.Current;
            bool useIntent = c.ShiftKey && (plr.CurrentBlockSelection != null || plr.CurrentEntitySelection != null);
            bool rmbEdge = rmb && !rmbPrev && !useIntent;
            rmbPrev = rmb;
            if (ccfg.AdsToggle) { if (rmbEdge) adsToggled = !adsToggled; } else adsToggled = false;
            bool aimInput = ccfg.AdsToggle ? adsToggled : rmb;
            bool adsWanted = aimInput && !sprinting && !(reloading && !reloadSingle) && !unjamming && !BayonetBlocksAds(now) && !glReloading && !MechBlocksAds;   // v06g-mech: not with the action open   // v06-bayonet: a thrust drops the sights; v06-launchers: not while loading the M203
            if (ccfg.AdsToggle && (sprinting || (reloading && !reloadSingle) || unjamming || !inWorld)) adsToggled = false;
            // v052-gapfix: after a shot with a full-screen scope the view comes off the scope for the bolt cycle (ScopeCycle)
            float adsCap = 1f, adsTimeNow = stats.AdsTime;
            if (scopeCycleEndMs > 0)
            {
                if (now >= scopeCycleEndMs) scopeCycleEndMs = 0;
                else if (adsWanted) { adsTimeNow = ScopeCycle.AdsTime(stats.AdsTime); if (ScopeCycle.OffScope(now, scopeCycleEndMs, stats.AdsTime)) adsCap = ScopeCycle.OffScopeAds; }
            }
            if (Ads.Update(dt, adsWanted, zoom, adsTimeNow, props.AdsMoveSpeedMult, adsCap))
            {
                channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Ads, Value = Ads.Target ? 1 : 0, HotbarSlot = slotNum });
            }
            // A view-model optic overlay (viewmodel.json guns.<id>.adsOverlay, e.g. the RPG-7 PGO-7) works like a scope overlay.
            // v053-54r: an integral scope with its own reticle texture (the SVD PSO-1: guns.svd.adsOverlay) draws that texture, not the generic scope.
            overlay.ScopeTexOverride = (stats.ScopeOverlay && !(props.IntegralScope && vmGun?.AdsOverlay != null)) ? null : VmOverlay;
            overlay.ScopeAlpha = fpView && (stats.ScopeOverlay || VmOverlay != null) ? GameMath.Clamp((Ads.T - ScopeRampStart) / 0.15f, 0f, 1f) : 0f;

            UpdateBipod(ent, dt, now, sprinting);   // v052-heavy: before the view model (leg pose, sway)
            UpdateViewModel(plr, dt, sprinting, now);
            float[] dotSpec = fpView && ViewModelActive ? VmSet?.OpticDot : null;
            overlay.DotSpec = dotSpec;
            overlay.DotAlpha = dotSpec != null ? GameMath.Clamp((Ads.T - 0.8f) / 0.2f, 0f, 1f) : 0f;

            bloom = Math.Max(0f, bloom - 4f * dt);
            HandleTrigger(now, lmb, sprinting);
            // v0.600: the laser beams are drawn later in the frame (LaserStage, Opaque stage after the entities: FirearmClient.Lasers.cs)
        }

        // ------------------------------------------------------------------ hold animation (third-person pose)
        private string holdAnim;
        private float poseSpeed = 1f;
        private FirearmProps poseProps;
        private long poseShotMs = -100000;
        /// <summary>v052-gaps: local third-person stab / draw windows (capi.ElapsedMilliseconds) and the draw animation speed.</summary>
        private long stabUntilMs = -100000, localDrawUntilMs;
        private float localDrawSpeed = 1f;
        /// <summary>Dev screenshot harness only (MA_AUTOSHOT, VmDebug.Enabled): forces the local pose state (hold|aim|sprint|reload).</summary>
        internal static string DebugTpState;

        /// <summary>
        /// Keeps the gun's pose animation running on the local player while a gun is held: TpPose picks hold / aim (also right
        /// after a shot) / sprint / reload, one at a time, by the same rule as the server (FirearmServer tick, which makes other
        /// players see it); starting it here too gives an instant local pose. Vanilla's held-ready/idle animations are disabled
        /// for guns (MAItemFirearm returns null) because vanilla stops them whenever LMB or RMB is down, which would drop the
        /// hands - and the gun posed on them - every time you fire or aim. The server's animation sync can re-add a pose the
        /// local state has already left (it never removes animations from the own player), so the other poses of the gun are
        /// stopped here whenever they show up.
        /// </summary>
        private void UpdateHoldAnimation(IClientPlayer plr)
        {
            // Same AnimManager calls that threw NREs on the server during a delayed join: cosmetic, so never let one escape;
            // holdAnim is cleared and the pose is simply retried next frame.
            try
            {
                EntityPlayer ent = plr.Entity;
                IAnimationManager am = ent?.AnimManager;
                if (am == null) return;
                string want = null;
                if (props != null && ent.Alive)
                {
                    EntityControls c = ent.Controls;
                    bool sprinting = c.Sprint && c.TriesToMove;
                    if (VmDebug.Enabled && VmDebug.Sprint.HasValue) sprinting = VmDebug.Sprint.Value;   // dev screenshot harness only
                    bool fired = capi.ElapsedMilliseconds - poseShotMs < TpPose.FireRaiseMs;
                    bool aiming = Ads.Target, busy = reloading || unjamming;
                    long nowMs = capi.ElapsedMilliseconds;
                    bool stabbing = nowMs < stabUntilMs, drawing = nowMs < localDrawUntilMs;   // v052-gaps
                    Tripod.TripodHooks.GunnerPose(ent, ref aiming, ref fired);   // v06-tripod: a gunner's hands stay on the mounted gun
                    if (VmDebug.Enabled && DebugTpState != null)
                    {
                        aiming = DebugTpState == "aim"; busy = DebugTpState == "reload"; sprinting = DebugTpState == "sprint"; fired = false;
                        stabbing &= DebugTpState == "stab"; drawing &= DebugTpState == "draw";
                    }
                    want = TpPose.Resolve(ent, TpPose.Select(props, aiming, fired, sprinting, busy, stabbing, drawing), capi.Logger);
                    poseSpeed = drawing && want != null && want == props.DrawAnimation ? localDrawSpeed : 1f;
                }
                if (!ReferenceEquals(props, poseProps))
                {
                    StopPoses(am, poseProps, want);
                    poseProps = props;
                }
                if (want != holdAnim)
                {
                    if (holdAnim != null) am.StopAnimation(holdAnim);
                    holdAnim = want;
                    if (want != null) ReadHandAttachPoint(ent);
                }
                if (holdAnim != null && !am.IsAnimationActive(holdAnim)) TpPose.Start(am, ent, holdAnim, poseSpeed);   // v052-gaps: draw speed
                StopPoses(am, props, holdAnim);
            }
            catch (Exception e)
            {
                holdAnim = null;
                SafeRun.Warn(capi.Logger, "client.holdanim", "Gun hold animation update failed (retrying)", e);
            }
        }

        /// <summary>Stops the pose animations of <paramref name="p"/> that are running but not <paramref name="keep"/>.</summary>
        private static void StopPoses(IAnimationManager am, FirearmProps p, string keep)
        {
            if (p == null || am == null) return;
            // called twice per frame: no array per call (v0.500)
            StopPose(am, p.HoldAnimation, keep);
            StopPose(am, p.AimAnimation, keep);
            StopPose(am, p.SprintAnimation, keep);
            StopPose(am, p.ReloadAnimation, keep);
            StopPose(am, p.StabAnimation, keep);   // v052-gaps
            StopPose(am, p.DrawAnimation, keep);
            StopPose(am, TpPose.Fallback, keep);
        }

        private static void StopPose(IAnimationManager am, string code, string keep)
        {
            if (code != null && code != keep && am.IsAnimationActive(code)) am.StopAnimation(code);
        }

        private void StopHoldAnimation()
        {
            try { StopPoses(capi.World?.Player?.Entity?.AnimManager, poseProps, null); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.holdanim.stop", "Stopping the gun poses failed", e); }
            poseProps = null;
            if (holdAnim == null) return;
            try { capi.World?.Player?.Entity?.AnimManager?.StopAnimation(holdAnim); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.holdanim.stop", "Stopping the gun hold animation failed", e); }
            holdAnim = null;
        }

        /// <summary>The RightHand attachment point rotation enters the held-item matrix; the view-model math needs it.</summary>
        private static void ReadHandAttachPoint(EntityPlayer e)
        {
            AttachmentPoint ap = e?.AnimManager?.Animator?.GetAttachmentPointPose("RightHand")?.AttachPoint;
            if (ap == null) return;
            LegacyViewModel.HandApRotX = (float)ap.RotationX;
            LegacyViewModel.HandApRotY = (float)ap.RotationY;
            LegacyViewModel.HandApRotZ = (float)ap.RotationZ;
        }

        private void TrackHeld(IClientPlayer plr)
        {
            ItemSlot s = plr.InventoryManager?.ActiveHotbarSlot;
            int num = plr.InventoryManager?.ActiveHotbarSlotNumber ?? -1;
            // v06-tripod: while manning a tripod its gun (in the block entity) is the held gun; packets carry TripodHooks.MountSlot
            ItemSlot manned = Tripod.TripodHooks.MannedGunSlot(plr.Entity);
            if (manned != null) { s = manned; num = Tripod.TripodHooks.MountSlot; }
            bool isGun = s?.Itemstack?.Collectible is MAItemFirearm && FirearmProps.FromStack(s.Itemstack).Valid;

            if (!isGun)
            {
                if (props != null) Unequip();
                return;
            }
            if (props == null || num != slotNum || s.Itemstack.Id != heldItemId || Holster.HolsterHooks.ClientRedraw(s.Itemstack, capi.ElapsedMilliseconds, num))   // v06-holster: a drawn gun of the same type is equipped again
            {
                if (props != null) Unequip();
                Equip(s, num);
            }
            // Server syncs may replace the ItemStack object: always use the current one.
            slot = s;
            stack = s.Itemstack;
        }

        private void Equip(ItemSlot s, int num)
        {
            slot = s;
            stack = s.Itemstack;
            slotNum = num;
            heldItemId = stack.Id;
            props = FirearmProps.FromStack(stack);
            stats = FirearmStats.Compute(stack, capi.World);
            statsMs = capi.ElapsedMilliseconds;
            SeqOnEquip();   // v06r-security (SRV-1): was Math.Max(seqCounter, ma:seq), which a poisoned gun pushed to int.MaxValue
            pending.Clear();
            // review-2026-12: the previous gun's ammo hint, zero choice, bolt cycle and scope cycle do not carry over (the server neither
            // knows nor enforces them for the new gun; the draw delay below still applies). The burst lockout stays: the server keeps its
            // own per player (ShooterState.BurstShots), and it is over within one interval + 250 ms anyway.
            ammoHint = -1;
            zeroOverride = -1;
            cycleUntilMs = rackUntilMs;   // the server's pump-rack lockout is per player too, so that part stays
            scopeCycleEndMs = 0;
            InvalidateHudReserve();
            burstLeft = 0;
            modeOverride = -1;
            reloading = unjamming = false;
            localJamUntil = 0;
            ResetGl();   // v06-launchers
            MechReset();   // v06g-mech
            // Can't fire instantly after drawing the gun (also stops slot-scroll spam).
            nextShotMs = capi.ElapsedMilliseconds + 180;
            float drawSec = Holster.HolsterHooks.TakeClientDraw(stack, capi.ElapsedMilliseconds, num);   // v06-holster: drawn from the sling / holster (v06r-security: slot-bound)
            if (drawSec > 0f) nextShotMs = capi.ElapsedMilliseconds + Math.Max(180, (long)(drawSec * 1000f));
            triggerPrev = capi.Input.InWorldMouseButton.Left;
            ApplyHeldStat();
            vmGun = vmCfg.For(props);
            VmAnim.SetGun(vmGun);
            if (drawSec > 0f) VmAnim.SetRaiseSeconds(drawSec);   // v06-holster: the raise from below lasts the draw
            // v052-gaps: the third-person draw pose runs for the same time (own third-person view; others see the server's)
            localDrawUntilMs = drawSec > 0f ? capi.ElapsedMilliseconds + (long)(drawSec * 1000f) : 0;
            localDrawSpeed = drawSec > 0f ? TpPose.DrawSpeed(Holster.HolsterRules.BaseDrawSeconds(props.Category), drawSec) : 1f;
            if (hud != null && !hud.IsOpened() && !Debug.Client.SoundTestClient.PanelShown) hud.TryOpen();
        }

        private void Unequip()
        {
            // The server also drops ADS on slot change, but not when a different gun lands in the same slot.
            if (Ads.Target) channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Ads, Value = 0, HotbarSlot = slotNum });
            Ads.Reset();
            scopeCycleEndMs = 0;
            ammoHint = -1;   // review-2026-12
            VmAnim.Reset();
            ResetBipod();   // v052-heavy
            ResetOwnHeat();
            localDrawUntilMs = 0;   // v052-gaps
            stabUntilMs = -100000;
            GoreClientHooks.WipeGun();
            ViewModelActive = false;
            VmSet = null;
            overlay.ScopeAlpha = 0f;
            overlay.DotAlpha = 0f; overlay.DotSpec = null;   // v06r-client CLI-1
            reloading = unjamming = false;
            adsToggled = false;
            burstLeft = 0;
            ResetGl();   // v06-launchers
            MechReset();   // v06g-mech
            RemoveHeldStat();
            props = null;
            stats = null;
            stack = null;
            slot = null;
            slotNum = -1;
            hud?.TryClose();
        }

        /// <summary>heldMoveSpeedMult: client-side copy for instant response; the server sets the same stat for everyone else.</summary>
        private void ApplyHeldStat()
        {
            var ent = capi.World?.Player?.Entity;
            if (ent == null || props == null) return;
            float mod = props.HeldMoveSpeedMult - 1f;
            if (Math.Abs(mod) < 1e-4f) { RemoveHeldStat(); return; }
            ent.Stats.Set("walkspeed", Server.FirearmServer.StatHeld, mod, false);
            heldStatApplied = true;
        }

        private void RemoveHeldStat()
        {
            if (!heldStatApplied) return;
            capi.World?.Player?.Entity?.Stats.Remove("walkspeed", Server.FirearmServer.StatHeld);
            heldStatApplied = false;
        }

        // ================================================================== trigger

        private bool IsJammed(long now) => GunStackUtil.IsJammed(stack) || now < localJamUntil;

        private int CurrentModeIndex(long now)
        {
            int server = GunStackUtil.GetModeIndex(stack);
            if (modeOverride >= 0 && (server == modeOverride || now > modeOverrideUntil)) modeOverride = -1;
            return modeOverride >= 0 ? modeOverride : server;
        }

        public string CurrentMode => props == null ? "semi" : Launchers.GlModes.ModeAt(props.FireModes, CurrentModeIndex(capi.ElapsedMilliseconds), glFitted);   // v06-launchers: "gl" with an M203

        /// <summary>Loaded rounds as the server will see them: server value minus our unacknowledged shots.</summary>
        public int PredictedAmmo(long now)
        {
            if (CaliberMigration.HasStaleRounds(stack)) return 0;   // 0.520: rounds of the gun's old caliber never fire (the server gives them back)
            int serverSeq = ShotSeq.Normalize(GunStackUtil.GetSeq(stack));   // v06r-security: a poisoned ma:seq reads as 0, like on the server
            for (int i = pending.Count - 1; i >= 0; i--)
                if (pending[i].seq <= serverSeq || now - pending[i].ms > 2000) pending.RemoveAt(i);
            int ammo = GunStackUtil.GetAmmo(stack);
            if (ammoHint >= 0)
            {
                // The stack sync arrived (its ammo changed) or the hint is old: the stack is authoritative again.
                if (now >= ammoHintUntil || ammo != ammoHintBase) ammoHint = -1;
                else ammo = ammoHint;
            }
            return Math.Max(0, ammo - pending.Count);
        }

        private void SetAmmoHint(int ammo, long now)
        {
            if (ammo < 0 || stack == null) return;
            ammoHint = ammo;
            ammoHintBase = GunStackUtil.GetAmmo(stack);
            ammoHintUntil = now + 600;
        }

        private void HandleTrigger(long now, bool lmb, bool sprinting)
        {
            if (GlModeActive(now)) { HandleGlTrigger(now, lmb, sprinting); return; }   // v06-launchers: the M203 has its own trigger logic
            bool pressEdge = lmb && !triggerPrev;
            triggerPrev = lmb;
            if (pressEdge) bufferedPressUntil = now + TriggerBufferMs;

            bool jammed = IsJammed(now);
            bool broken = GunStackUtil.IsBroken(stack);
            if (sprinting || jammed || broken || unjamming)
            {
                if (pressEdge && (jammed || broken)) DryClick(now);
                if (sprinting && pressEdge && !jammed && !broken && !unjamming)
                {
                    sprintCueUntil = now + 900;
                    if (FullText && now - lastSprintErrMs > 5000)
                    {
                        lastSprintErrMs = now;
                        capi.TriggerIngameError(this, "modernarsenal-sprint", Lang.Get("modernarsenal:err-sprinting"));
                    }
                }
                burstLeft = 0;
                bufferedPressUntil = 0;
                return;
            }

            int ammo = PredictedAmmo(now);
            if (reloading && MechTriggerDuringReload(pressEdge)) return;   // v06g-mech: a staged reload closes first (no shot)
            if (reloading)
            {
                // Shell-by-shell reloads can be interrupted by firing; magazine reloads can't.
                if (reloadSingle && pressEdge && ammo > 0) CancelShellReload();
                else return;
            }

            string mode = props.ModeAt(CurrentModeIndex(now));
            // Frame-rate independence: at low fps one frame can span several rounds of a fast gun. Still one packet per round
            // (the server limiter allows a short bunch for guns this fast, see ShooterState).
            int maxRounds = stats.SecondsPerRound <= 0.12f ? 3 : 1;
            for (int round = 0; round < maxRounds; round++)
            {
                bool wantShot = burstLeft > 0 || (mode == "auto" ? lmb : now <= bufferedPressUntil);
                if (!wantShot) return;
                if (now < nextShotMs || now < cycleUntilMs || now < burstLockUntilMs) return;

                if (ammo <= 0)
                {
                    burstLeft = 0;
                    bufferedPressUntil = 0;
                    if (pressEdge || now - lastDryMs > 600)
                    {
                        DryClick(now);
                        // CoD-style: pulling the trigger on an empty gun starts a reload if there is ammo.
                        if (pressEdge && HasReserve()) TryStartReload(now);
                    }
                    return;
                }

                bufferedPressUntil = 0;
                if (mode == "burst" && burstLeft == 0) burstLeft = Math.Max(1, props.BurstCount);

                FireOne(now);

                double interval = stats.SecondsPerRound * 1000.0;
                nextShotMs = now - nextShotMs < interval * 1.5 ? nextShotMs + interval : now + interval;
                if (burstLeft > 0)
                {
                    burstLeft--;
                    if (burstLeft == 0) burstLockUntilMs = now + (long)interval + BurstLockoutMs;
                }
                ammo = PredictedAmmo(now);
            }
        }

        private long soundCueUntilMs;   // v06r-config: end of the visual cue for a sound-only event (jam, empty click, unavailable choice)
        private const long SoundCueMs = 600;

        private void DryClick(long now)
        {
            lastDryMs = now;
            dryFlashUntil = now + 450;
            if (ArsenalClientConfig.Current.VisualSoundCues) soundCueUntilMs = now + SoundCueMs;   // v06r-config
            var e = capi.World.Player.Entity;
            SoundUtil.PlayAt(capi.World, props.Sounds.Dry, e.Pos.X, e.Pos.InternalY + e.LocalEyePos.Y, e.Pos.Z, null, 8f, 0.8f);   // v051 sound: pitch varies (the click was bit-identical)
        }

        private float CurrentSpread()
        {
            EntityPlayer ent = capi.World.Player.Entity;
            bool manned = Tripod.TripodHooks.MannedTripod(ent) != null;   // v06-integration: a seated / emplaced gunner is neither moving nor airborne
            bool moving = !manned && (ent.Controls.TriesToMove || !ent.OnGround);
            float hip = stats.HipSpread * (moving ? props.MoveSpreadMult : 1f);
            float e = Ads.T * Ads.T * (3f - 2f * Ads.T);
            // v06-smallwins: crouching steadies hip and ADS spread (not the bloom): the same CrouchAim factor the server's checks use
            // v06-tripod: the mount steadies the gun (spread and bloom x Tripod.SpreadMult)
            // v06-integration: on the tripod the mount replaces the stance: no crouch factor (sneaking dismounts anyway), so the two never stack
            float bipod = BipodSpread();
            float steady = manned ? 1f : CrouchAim.Factor(ent.Controls.Sneak, ent.Controls.TriesToMove, ent.OnGround, ArsenalConfig.Current.CrouchSpreadMult);
            return (GameMath.Lerp(hip, stats.AdsSpread, e) * BipodRules.Steady(steady, bipod) + bloom * bipod) * Tripod.TripodHooks.SpreadMult(ent);   // v052-heavy: bipod; v052-fixes: replaces the crouch factor (bloom keeps the bipod factor)
        }

        private void FireOne(long now)
        {
            if (Launchers.LauncherUtil.FiresGrenade(stack, props, capi.World)) { FireLobbed(now); return; }   // v06-launchers: an M406 in the M79
            poseShotMs = capi.ElapsedMilliseconds;   // third-person pose: hip fire raises the gun to the shoulder (TpPose)
            IClientPlayer plr = capi.World.Player;
            EntityPlayer ent = plr.Entity;
            Vec3d eye = ent.Pos.XYZ.Add(ent.LocalEyePos);
            float pitch = ent.Pos.Pitch, yaw = ent.Pos.Yaw;
            Vec3d fwd = AimMath.Forward(pitch, yaw);

            // the ammo type decides pellets / spread / range: refresh at once when the loaded type changed since the last 250 ms refresh
            if (!props.HasProjectile && stats.Ammo.Type != GunStackUtil.EffectiveType(stack)) { stats = FirearmStats.Compute(stack, capi.World); statsMs = now; }
            float spread = CurrentSpread();
            float adsW = Ads.T * Ads.T * (3f - 2f * Ads.T);   // the same ADS blend as CurrentSpread
            // realistic ballistics (FirearmClient.Ballistics.cs): the bore starts below the sight line and is tilted up by the zero
            ShotBallistics ballistic = props.HasProjectile ? null : ShotBallistics.For(props, stats);
            Vec3d aim = fwd, shotOrigin = eye;
            if (ballistic != null) BallisticAim(ballistic, eye, fwd, out shotOrigin, out aim);
            int pellets = props.HasProjectile ? 1 : (ballistic?.Pellets ?? Math.Max(1, stats.Pellets));
            var dirs = new Vec3d[pellets];
            var raw = new float[pellets * 3];
            // pointing error (hip / ADS cone) places the shell's centre line ONCE; the pellets then scatter around it by the gun's pattern
            double patternDeg = ShotPattern.HalfAngleDeg(props.PatternInPerYd, stats.Ammo?.PatternMult ?? 1f, pellets);
            double pointing = spread;
            if (patternDeg > 0) ShotPattern.Mix(adsW, spread, patternDeg, out pointing, out patternDeg);   // hip fire: wider pattern, less pointing error
            Vec3d centre = patternDeg > 0 ? AimMath.SampleCone(aim, pointing, rand) : null;
            for (int i = 0; i < pellets; i++)
            {
                dirs[i] = centre != null ? ShotPattern.Sample(centre, patternDeg, rand) : AimMath.SampleCone(aim, spread, rand);
                raw[i * 3] = (float)dirs[i].X;
                raw[i * 3 + 1] = (float)dirs[i].Y;
                raw[i * 3 + 2] = (float)dirs[i].Z;
            }

            int shotSeed = PredictShotSeed(ent);   // v06r-security (BAL-7): the server's salt + shot index
            float[] sendDirs = SeedPattern(centre, patternDeg, shotSeed, dirs, raw, out float sendPattern);   // v06r-security (SRV-2)
            int seq = NextSeq();   // v06r-security (SRV-1)
            pending.Add((seq, now));
            channel.SendPacket(new FirePacket
            {
                Seq = seq,
                OriginX = shotOrigin.X, OriginY = shotOrigin.Y, OriginZ = shotOrigin.Z,
                Dirs = sendDirs,
                Ads = Ads.T > 0.5f,
                HotbarSlot = slotNum,
                Pattern = sendPattern,
            });
            if (PredictMisfire(shotSeed, now)) return;   // v07-bridge: a corroded round that will misfire: no shot, only the jam cue

            // ---------------- predicted visuals (no gameplay effect)
            bool fp = plr.CameraMode == EnumCameraMode.FirstPerson;
            GunMounts m = Mounts.Get(props);
            Vec3d muzzle = GunPointWorld(m, eye, pitch, yaw, m.Muzzle, fp);
            if (!fp && Tripod.TripodHooks.TryGunPoint(ent, m.Muzzle, out Vec3d tripodMuzzle)) muzzle = tripodMuzzle;   // v06-tripod: third person, the gun on the tripod
            bool big = props.Category is "sniper" or "shotgun" or "lmg" or "launcher";
            Fx.MuzzleFlash(muzzle, fwd, stats.Suppressed, big, true, stats.Ammo?.BlackPowder ?? false);   // 0.510: black powder smoke
            WorldFx.WorldFxClient.OnShot(capi, props, stats.Suppressed, muzzle, fwd);   // v052-world: muzzle blast on the ground

            if (props.HasProjectile)
            {
                Fx.Backblast(eye.AddCopy(-fwd.X * 0.9, -fwd.Y * 0.9 - 0.2, -fwd.Z * 0.9), fwd);
                WorldFx.WorldFxClient.OnBackblast(capi, eye, fwd);   // v052-world: the cloud from the ground behind the shooter
                CameraShakeUtil.Add(capi, 0.25f);   // v06-smallwins: scaled by CameraShakeIntensity
            }
            else if (ballistic != null)
            {
                StartBallistic(ballistic, ent, seq, shotSeed, shotOrigin, raw, muzzle);
            }
            else
            {
                System.Func<BlockPos, bool> glass = ArsenalConfig.Current.BulletsBreakGlass ? (pos => !Explosives.BlockDestruction.IsBlastProofAt(capi.World, pos)) : null;   // v051: predict the server's blast-proof glass rule
                Entity[] cands = ShotTracer.Candidates(capi.World, eye, fwd, System.Math.Min(stats.Range, 160.0) + 2.0, ent.EntityId);
                CaliberClass goreCls = CaliberProfileTable.Current.For(props.Caliber, stats.Ammo?.Type).Class;   // gore FX (damage visuals)
                for (int i = 0; i < pellets; i++)
                {
                    BlockTraceResult bt = ShotTracer.TraceBlocks(capi.World, eye, dirs[i], stats.Range, glass);
                    EntitySelection es = ShotTracer.TraceEntity(capi.World, eye, dirs[i], System.Math.Min(bt.Distance, 160.0), ent.EntityId, null, cands);
                    Vec3d end = es != null ? ShotTracer.HitPoint(es) : bt.End;
                    Fx.Tracer(muzzle, end);
                    if (es != null && es.Entity is not EntityPlayer)
                    {
                        if (!GoreClientHooks.PredictEntityHit(capi, es.Entity, end, dirs[i], goreCls, ShotTracer.IsHeadshot(es))) Fx.Blood(end, dirs[i], pellets == 1);
                    }
                    else if (bt.BlockSel != null)
                    {
                        if (!GoreClientHooks.BlockImpact(capi, end, dirs[i], bt.BlockSel.Position, bt.BlockSel.Face, goreCls)) Fx.BlockImpact(end, dirs[i]);
                        Fx.Shots.FarImpact(end, dirs[i], bt.BlockSel.Position, bt.BlockSel.Face, goreCls, pellets);   // v06-feedback
                        Fx.Shots.CloseImpact(end, dirs[i], bt.BlockSel.Position, bt.BlockSel.Face, goreCls, pellets);   // v052-underfire
                    }
                }
            }

            // ---------------- sound, casing, cycle
            string snd = stats.Suppressed && props.Sounds.FireSuppressed != null ? props.Sounds.FireSuppressed : props.Sounds.Fire;
            float range = Server.FirearmServer.SoundRangeOf(props, stats, ballistic);
            SoundUtil.PlayGunfireAt(capi, snd, eye.X, eye.Y, eye.Z, ModernArsenal.Audio.GunAcoustics.Curve(range), 1f, true, "own");   // v052-gunfire: the stretched curve
            ModernArsenal.Audio.HearingClient.OnOwnShot(capi, props, stats);   // v06-audio: ear ringing in enclosed spaces
            WorldFx.WorldFxClient.OnOwnShotHeard(capi, props, stats.Suppressed, muzzle);   // v052-world: terrain echoes

            if (props.NeedsCycle)
            {
                cycleUntilMs = now + (long)(props.CycleTime * 1000);
                // Pump / bolt clip with its component sounds (pump-back/forward, bolt-open/close); the old single cycle sound
                // plays at +0.3 s only when none of the component files exist.
                VmAnim.Cycle(props.CycleTime, props.Sounds.Cycle, CycleSoundDelay);
                if (ArsenalClientConfig.Current.ScopeBoltCycleOffScope && fp && Ads.Target && (stats.ScopeOverlay || VmOverlay != null) && ScopeCycle.Applies(props.CycleTime, stats.AdsTime))
                    scopeCycleEndMs = cycleUntilMs;   // v052-gapfix
                FirearmProps p = props;
                capi.Event.RegisterCallback(_ => SafeRun.Guard(capi.Logger, CtxNet + ".casing", () =>
                {
                    EntityPlayer e2 = capi.World?.Player?.Entity;
                    if (e2 == null || props != p) return;
                    Vec3d eye2 = e2.Pos.XYZ.Add(e2.LocalEyePos);
                    bool fp2 = capi.World.Player.CameraMode == EnumCameraMode.FirstPerson;
                    Fx.Casing(GunPointWorld(m, eye2, e2.Pos.Pitch, e2.Pos.Yaw, m.Eject, fp2), e2.Pos.Yaw, p, true);
                }), (int)(MechCasingDelay() * 1000));   // v06g-mech: bolt back / lever down / pump
            }
            else if (!GunActions.KeepsSpent(props))   // v06g-mech: a break-open / revolver keeps its cases until the reload
            {
                Vec3d ejectAt = !fp && Tripod.TripodHooks.TryGunPoint(ent, m.Eject, out Vec3d te) ? te : GunPointWorld(m, eye, pitch, yaw, m.Eject, fp);   // v06-tripod
                Fx.Casing(ejectAt, yaw, props, true);
            }
            MechAfterShot(now);   // v06g-mech: revolver hammer / cylinder, en-bloc ping

            // ---------------- feel
            float adsRecoil = (Ads.T > 0.5f ? 0.8f : 1f) * Tripod.TripodHooks.RecoilMult(ent) * BipodRecoil();   // v06-tripod: the tripod and T&E take the recoil; v052-heavy: so does a bipod
            Recoil.Kick(stats.RecoilPitch * adsRecoil, stats.RecoilYaw * adsRecoil);
            VmAnim.Kick((props.HasProjectile || props.Category == "sniper" ? 1.4f : 1f) * Math.Max(0.35f, Tripod.TripodHooks.RecoilMult(ent) * BipodRecoil()));
            HeatOnOwnShot();   // v052-heavy: barrel heat for the smoke (client only, no gameplay effect)
            bloom = Math.Min(bloom + (Ads.T > 0.5f ? 0.05f : 0.25f), stats.HipSpread * 2f);
            RefreshHud();
        }

        // ================================================================== reload / unjam / fire mode

        private bool IsCreativeMode => capi.World.Player.WorldData?.CurrentGameMode == EnumGameMode.Creative;

        /// <summary>Ammo type the next reload loads (the server's selection; "fmj" while ammo types are off).</summary>
        private string SelectedType => AmmoTypes.Enabled ? GunStackUtil.GetSelectedType(stack) : AmmoTypes.Fmj;

        /// <summary>
        /// Rounds the next reload can use: the selected type, or (empty gun only) any type of the caliber: the server falls back to
        /// another type when the selected one ran out.
        /// </summary>
        private bool HasReserve()
        {
            if (IsCreativeMode) return true;
            EntityPlayer e = capi.World.Player.Entity;
            if (AmmoUtil.CountAmmo(e, props.Caliber, SelectedType) > 0) return true;
            return PredictedAmmo(capi.ElapsedMilliseconds) <= 0 && AmmoUtil.CountAmmo(e, props.Caliber) > 0;
        }

        /// <summary>A reload with another type than the loaded one swaps the magazine contents (allowed with a full magazine).</summary>
        private bool WantsTypeSwap(int loaded)
        {
            if (loaded <= 0 || !AmmoTypes.Enabled || GunStackUtil.GetLoadedType(stack) == SelectedType) return false;
            return IsCreativeMode || AmmoUtil.CountAmmo(capi.World.Player.Entity, props.Caliber, SelectedType) > 0;
        }

        private bool OnAmmoTypeKey(KeyCombination comb)
        {
            if (props == null || !CanUseGunKeys()) return false;
            if (GlModeActive(capi.ElapsedMilliseconds)) { if (KeyActs(comb) && AmmoTypes.Enabled && !glReloading) channel.SendPacket(new GunActionPacket { Action = (int)GunAction.CycleAmmo, HotbarSlot = slotNum }); return true; }   // v06-launchers: the M203's next round
            if (!AmmoTypes.Enabled || props.HasProjectile) return false;   // v06r-client CLI-15: nothing to do, so the key passes through (like the fire-mode key)
            if (!KeyActs(comb)) return true;   // review-2026-12: once per press
            if (reloading || unjamming) return true;
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.CycleAmmo, HotbarSlot = slotNum });
            return true;
        }

        private bool OnReloadKey(KeyCombination comb)
        {
            if (props == null || !CanUseGunKeys()) return false;
            long now = capi.ElapsedMilliseconds;
            if (reloading || unjamming || glReloading) return true;
            if (GlModeActive(now)) return OnGlReloadKey();   // v06-launchers: R loads the M203 in GL mode

            if (IsJammed(now))
            {
                unjamming = true;
                unjamTimeoutMs = now + Server.FirearmServer.UnjamMs + 2000;
                VmAnim.Unjam(Server.FirearmServer.UnjamMs / 1000f);
                var e = capi.World.Player.Entity;
                SoundUtil.PlayAt(capi.World, props.Sounds.Unjam, e.Pos.X, e.Pos.InternalY + e.LocalEyePos.Y, e.Pos.Z, null, 16f, 0.9f);
                channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Unjam, HotbarSlot = slotNum });
                return true;
            }
            if (GunStackUtil.IsBroken(stack))
            {
                if (FullText) capi.TriggerIngameError(this, "modernarsenal-broken", Lang.Get("modernarsenal:err-broken"));
                else DryClick(now);
                return true;
            }
            if (MechReloadKey(now)) return true;   // v06g-mech: en-bloc with rounds left (tap = hint, hold = eject the partial clip)
            TryStartReload(now);
            return true;
        }

        private void TryStartReload(long now)
        {
            if (reloading || unjamming || props == null) return;
            int loadedNow = PredictedAmmo(now);
            bool swap = WantsTypeSwap(loadedNow);
            if (loadedNow >= stats.MagSize && !swap) return;
            if (MechStartOpenToClear(now)) return;   // v06r-dataqol: no ammunition, but fired cases to throw out
            if (!HasReserve())
            {
                if (!FullText) DryClick(capi.ElapsedMilliseconds);   // click + the counter flashes (HUD)
                else if (loadedNow > 0 && AmmoUtil.CountAmmo(capi.World.Player.Entity, props.Caliber) > 0)
                    capi.TriggerIngameError(this, "modernarsenal-notype", Lang.Get("modernarsenal:ammo-none-left", AmmoTypes.Tag(capi.World, props.Caliber, SelectedType)));
                else
                    capi.TriggerIngameError(this, "modernarsenal-noammo", Lang.Get("modernarsenal:err-noammo", AmmoName(props.Caliber)));
                return;
            }

            int loaded = swap ? 0 : loadedNow;   // a type swap is a full reload
            float seconds = props.MagReloadSeconds(stats.ReloadTime, loaded);
            reloading = true;
            reloadSingle = props.ReloadsSingly;
            shellSeconds = stats.ReloadTime;
            reloadStartMs = now;
            reloadNextMs = now + (long)(seconds * 1000);
            reloadTimeoutMs = reloadNextMs + 2000;
            burstLeft = 0;
            StartReloadVisuals(loaded <= 0, seconds);
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Reload, HotbarSlot = slotNum });
        }

        /// <summary>Reload clip + component sounds (the single legacy reload sound only plays when no component file exists).</summary>
        private void StartReloadVisuals(bool empty, float seconds)
        {
            GoreClientHooks.WipeGun();   // blood flecks on the gun are wiped when the reload starts
            reloadFromEmpty = empty;
            if (reloadSingle && MechStartVisuals(empty)) return;   // v06g-mech: staged reload (open first)
            if (reloadSingle) VmAnim.BeginShells(empty, shellSeconds, props.Sounds.Reload);
            else VmAnim.StartReload(empty, seconds, props.Sounds.Reload);
        }

        private void CancelShellReload()
        {
            reloading = false;
            VmAnim.EndShells(false, null);
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.CancelReload, HotbarSlot = slotNum });
        }

        /// <summary>Local mirror of the server timers: per-shell sounds/dips and safety timeouts if a server event got lost.</summary>
        private void ExpireMirroredTimers(long now)
        {
            if (reloading)
            {
                // Shell reloads: sound + next dip come with the server's ShellLoaded event (the server knows when it stops).
                if (now > reloadTimeoutMs)
                {
                    reloading = false;
                    MechReloadEnded(true);   // v06g-mech
                    if (reloadSingle) VmAnim.EndShells(false, null); else VmAnim.StopClip();
                }
            }
            if (unjamming && now > unjamTimeoutMs) { unjamming = false; VmAnim.StopClip(); }
        }

        /// <summary>CoD-style weapon inspect (view model only, no gameplay effect). Ignored while aiming, reloading or busy.</summary>
        private bool OnInspectKey(KeyCombination comb)
        {
            if (props == null || !CanUseGunKeys()) return false;
            if (!KeyActs(comb)) return true;   // review-2026-12: holding I does not restart the clip
            if (reloading || unjamming || Ads.T > 0.05f) return true;
            GoreClientHooks.WipeGun();   // inspecting wipes the blood flecks off the gun
            VmAnim.Inspect();
            return true;
        }

        private bool OnFireModeKey(KeyCombination comb)
        {
            if (props == null || !CanUseGunKeys()) return false;
            if (props.FireModes.Length <= 1 && !glFitted) return false;   // single mode: let other mods use the key
            if (!KeyActs(comb)) return true;   // review-2026-12: one mode step per press (auto-repeat flipped it ~30 times a second)
            long now = capi.ElapsedMilliseconds;
            int idx = Launchers.GlModes.Next(CurrentModeIndex(now), props.FireModes.Length, glFitted);   // v06-launchers: semi / burst / auto ... and GL with an M203
            if (glReloading && !Launchers.GlModes.IsGl(idx, props.FireModes.Length, glFitted)) { glReloading = false; VmAnim.StopClip(); }
            modeOverride = idx;
            modeOverrideUntil = now + 2000;
            burstLeft = 0;
            var e = capi.World.Player.Entity;
            SoundUtil.PlayAt(capi.World, props.Sounds.Firemode, e.Pos.X, e.Pos.InternalY + e.LocalEyePos.Y, e.Pos.Z, null, 6f, 0.7f);
            VmAnim.FireMode();
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.FireMode, Value = idx, HotbarSlot = slotNum });
            return true;
        }

        /// <summary>
        /// While a gun is held: LMB never breaks blocks or melees, and RMB aims instead of using the looked-at block/entity
        /// (vanilla tries block use BEFORE the held item, so aiming at a chest would open it). Sneak + RMB keeps vanilla
        /// interaction so doors, chests and traders stay usable without switching slots.
        /// </summary>
        private void OnInWorldAction(EnumEntityAction action, bool on, ref EnumHandling handled)
        {
            if (!on) return;
            try
            {
                var plr = capi.World?.Player;
                // v06-tripod: manning a tripod, LMB fires and RMB aims the mounted gun (never vanilla breaking / use)
                if (Tripod.TripodHooks.MannedGunSlot(plr?.Entity) != null)
                {
                    if (action == EnumEntityAction.InWorldLeftMouseDown || action == EnumEntityAction.InWorldRightMouseDown) handled = EnumHandling.PreventDefault;
                    return;
                }
                if (plr?.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible is not MAItemFirearm) return;
                if (action == EnumEntityAction.InWorldLeftMouseDown) handled = EnumHandling.PreventDefault;
                else if (action == EnumEntityAction.InWorldRightMouseDown && !plr.Entity.Controls.ShiftKey
                         && plr.CurrentBlockSelection?.Block is not Gunsmith.MABlockGunsmithBench
                         && !Tripod.TripodHooks.IsTripod(plr.CurrentBlockSelection?.Block)) handled = EnumHandling.PreventDefault;   // the bench (and v06-tripod: the tripod) keep their plain right click
            }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.inworldaction", "In-world action hook failed", e); }
        }

        // ================================================================== server -> client

        private void OnGunEvent(GunEventPacket p)
        {
            if (props == null || p.HotbarSlot != slotNum) return;
            long now = capi.ElapsedMilliseconds;
            InvalidateHudReserve();   // review-2026-12: reloads, unloads and type swaps change the inventory
            try { OnGunEventInner(p, now); } finally { RefreshHud(); }
        }

        private void OnGunEventInner(GunEventPacket p, long now)
        {
            if (p.Type == Launchers.LauncherIds.GlEventTag) { OnGlEvent(p, now); return; }   // v06-launchers: the M203's own reload
            switch ((GunEvent)p.Event)
            {
                case GunEvent.ReloadStart:
                    if (!reloading)
                    {
                        reloadStartMs = now;
                        reloading = true;
                        reloadSingle = props.ReloadsSingly;
                        shellSeconds = p.Duration;
                        StartReloadVisuals(PredictedAmmo(now) <= 0, p.Duration);
                    }
                    else if (!reloadSingle) VmAnim.RescaleReload(p.Duration);
                    reloadNextMs = now + (long)(p.Duration * 1000);
                    if (reloadStartMs <= 0 || reloadNextMs <= reloadStartMs) reloadStartMs = now;
                    reloadTimeoutMs = reloadNextMs + 2000;
                    MechFixTimers(now);   // v06g-mech: a staged reload keeps its stage timers
                    break;
                case GunEvent.ShellLoaded:
                {
                    reloadTimeoutMs = now + (long)(shellSeconds * 1000) + 2000;
                    reloadStartMs = now;                                       // progress bar restarts for the next shell
                    reloadNextMs = now + (long)(shellSeconds * 1000);
                    SetAmmoHint(p.Ammo, now);
                    // The insert sound comes from the shell-insert clip (or its legacy fallback), timed with the dip.
                    // The event usually arrives just before the stack sync that carries the new count: use the count it carries.
                    int loadedNow = p.Ammo >= 0 ? p.Ammo : GunStackUtil.GetAmmo(stack) + 1;
                    if (loadedNow < stats.MagSize && !MechNextShell()) VmAnim.NextShell(shellSeconds, props.Sounds.Reload);   // v06g-mech: staged reloads choose their own insert clip
                    break;
                }
                case GunEvent.ReloadDone:
                    SetAmmoHint(p.Ammo, now);
                    // An empty pump gun racks after the last shell (same duration the server blocks firing for).
                    if (reloadSingle && reloadFromEmpty && GunActions.RacksAfterEmptyLoad(props) && p.Ammo != 0) { rackUntilMs = now + GunTiming.PumpRackMs; cycleUntilMs = Math.Max(cycleUntilMs, rackUntilMs); } // v06g-mech: also the lever
                    if (reloadSingle) VmAnim.EndShells(true, props.Sounds.Cycle); else VmAnim.ReloadFinished();
                    reloading = false;
                    MechReloadEnded(true);   // v06g-mech
                    break;
                case GunEvent.ReloadClosing:   // v06g-mech: the staged reload closes the action
                    MechOnClosing(p, now);
                    break;
                case GunEvent.ShotRejected:
                case GunEvent.Broken when p.AckSeq > 0:
                    // The reply acknowledges the rejected shot(s): forget them and take the authoritative ammo it carries.
                    if (p.AckSeq > 0) pending.RemoveAll(x => x.seq <= p.AckSeq);
                    SetAmmoHint(p.Ammo, now);
                    if ((GunEvent)p.Event == GunEvent.Broken && FullText) capi.TriggerIngameError(this, "modernarsenal-broken", Lang.Get("modernarsenal:err-broken"));
                    break;
                case GunEvent.NoneLeft:
                case GunEvent.Fallback:
                case GunEvent.NoOtherType:
                    // Minimal text: the HUD ammo-type line already shows the result; an unavailable choice is only a click.
                    if ((GunEvent)p.Event != GunEvent.Fallback) DryClick(now);
                    if (FullText && props != null)
                    {
                        GunEvent ev = (GunEvent)p.Event;
                        string tag = AmmoTypes.Tag(capi.World, props.Caliber, p.Type);
                        capi.TriggerIngameDiscovery(this, ev == GunEvent.Fallback ? "modernarsenal-fallback" : "modernarsenal-notype",
                            ev == GunEvent.NoOtherType ? Lang.Get("modernarsenal:ammo-no-other") : Lang.Get(ev == GunEvent.Fallback ? "modernarsenal:ammo-fallback" : "modernarsenal:ammo-none-left", tag));
                    }
                    break;
                case GunEvent.UnjamCancel:
                    if (unjamming) { unjamming = false; VmAnim.StopClip(); }
                    break;
                case GunEvent.ReloadCancel:
                    if (reloading) { if (reloadSingle) VmAnim.EndShells(false, null); else VmAnim.StopClip(); }
                    reloading = false;
                    MechReloadEnded(true);   // v06g-mech: the held open / insert clip
                    break;
                case GunEvent.Jammed:
                    localJamUntil = now + 1500; // until the stack sync carrying ma:jammed arrives
                    if (ViewModel.VmDebug.Enabled) capi.Logger.Notification("[ModernArsenal] gun jammed (server event)");   // dev screenshot harness only (v052-trim: why a long burst stops)
                    burstLeft = 0;
                    // The jam cue is not a sentence: a click, a short stuck-slide twitch, and the HUD counter turns red with a warning glyph.
                    DryClick(now);
                    VmAnim.Kick(0.35f);
                    break;
                case GunEvent.UnjamStart:
                    if (!unjamming) { unjamming = true; VmAnim.Unjam(p.Duration); }
                    unjamTimeoutMs = now + (long)(p.Duration * 1000) + 2000;
                    break;
                case GunEvent.UnjamDone:
                    unjamming = false;
                    localJamUntil = 0;
                    break;
                case GunEvent.Broken:
                    if (FullText) capi.TriggerIngameError(this, "modernarsenal-broken", Lang.Get("modernarsenal:err-broken"));
                    break;
            }
        }

        private void OnHitConfirm(HitConfirmPacket p)
        {
            ArsenalClientConfig cfg = ArsenalClientConfig.Current;
            if (cfg.HitmarkerEnabled) overlay.ShowHitmarker(p.Headshot, p.Kill, cfg.HitmarkerScale);
            var e = capi.World?.Player?.Entity;
            if (e == null) return;
            double x = e.Pos.X, y = e.Pos.InternalY + e.LocalEyePos.Y, z = e.Pos.Z;
            bool killSnd = p.Kill && cfg.KillSoundEnabled && cfg.KillSoundVolume > 0f;
            // the plain tick is replaced by the kill sound; the headshot ding is added on top of either
            if (killSnd) SoundUtil.PlayUi(capi, "modernarsenal:sounds/weapon/killconfirm", cfg.KillSoundVolume);
            else if (cfg.HitmarkerVolume > 0f) SoundUtil.PlayUi(capi, "modernarsenal:sounds/weapon/hitmarker", cfg.HitmarkerVolume);
            if (p.Headshot && cfg.HeadshotSoundEnabled && cfg.HeadshotSoundVolume > 0f)
                SoundUtil.PlayUi(capi, "modernarsenal:sounds/weapon/headshot", cfg.HeadshotSoundVolume);
            RefreshHud();
        }

        /// <summary>Another player's shot: flash, tracers, impacts, casing (their sound comes from the server).</summary>
        private void OnShotFx(ShotFxPacket p)
        {
            if (p == null) return;
            var origin = new Vec3d(p.OriginX, p.OriginY, p.OriginZ);
            Item item = capi.World.GetItem(p.ItemId);
            FirearmProps fp = FirearmProps.FromCollectible(item);
            var shooter = capi.World.GetEntityById(p.ShooterId) as EntityAgent;

            double pitch = shooter?.Pos.Pitch ?? Math.PI, yaw = shooter?.Pos.Yaw ?? 0;
            Vec3d look = AimMath.Forward(pitch, yaw);
            GunMounts m = Mounts.Get(fp);
            Vec3d muzzle = shooter != null ? MountPoints.ToWorld(m, origin, pitch, yaw, m.Muzzle, false, 0f) : origin;
            if (Tripod.TripodHooks.TryGunPoint(shooter, m.Muzzle, out Vec3d tripodMuzzle)) muzzle = tripodMuzzle;   // v06-tripod: a gunner on a tripod
            if (p.Gl && shooter != null && LauncherUtil.GlMuzzleMount(m.Underbarrel, GlAttachmentProps.From(LauncherUtil.M203Item(capi.World))) is Vec3f glMp)
                muzzle = MountPoints.ToWorld(m, origin, pitch, yaw, glMp, false, 0f);   // v052-gapfix: the M203 shot starts at the launcher under the barrel
            bool big = fp.Category is "sniper" or "shotgun" or "lmg" or "launcher";
            // v052-trim: a 40 mm grenade shot (the M203 under a rifle, p.Gl, or a grenade lobbed by the M79) kicks up no ground blast and heats no
            // barrel in the shooter's own view (FireGl, FireLobbed), so other players see neither (before, an M203 shot used the host rifle's values)
            if (!p.Gl && !(p.Projectile && !fp.HasProjectile))
            {
                WorldFx.WorldFxClient.OnShot(capi, fp, p.Suppressed, muzzle, look);   // v052-world: muzzle blast on the ground (the same on every client)
                HeatOnRemoteShot(shooter, fp);   // v052-heavy: their barrel heats (smoke)
            }
            Fx.MuzzleFlash(muzzle, look, p.Suppressed, big, false, AmmoTypes.IsBlackPowder(p.Load));   // v06r-client CLI-3: remote shot, never own; 0.510: the load code tells a black powder shot (realistic ballistics)

            if (p.Projectile && !fp.HasProjectile) return;   // v06-launchers: a 40 mm grenade (M79 / M203): muzzle flash only, no backblast
            if (p.Projectile)
            {
                Vec3d dir = p.Ends != null && p.Ends.Length >= 3 ? AimMath.Normalized(new Vec3d(p.Ends[0], p.Ends[1], p.Ends[2])) : look;
                Fx.Backblast(origin.AddCopy(-dir.X * 0.9, -dir.Y * 0.9 - 0.2, -dir.Z * 0.9), dir);
                WorldFx.WorldFxClient.OnBackblast(capi, origin, dir);   // v052-world
                return;
            }

            if (p.Ballistic)
            {
                // realistic mode: simulate the flight here (tracer, impacts, crack); the casing below still flies
                Ballistic.StartRemote(p, muzzle, CaliberProfileTable.Current.For(fp.Caliber, null).Class);
            }
            int n = p.Ballistic ? 0 : Math.Min(p.Ends?.Length / 3 ?? 0, p.HitTypes?.Length ?? 0);
            CaliberClass obsCls = CaliberProfileTable.Current.For(fp.Caliber, null).Class;
            for (int i = 0; i < n; i++)
            {
                var end = new Vec3d(origin.X + p.Ends[i * 3], origin.Y + p.Ends[i * 3 + 1], origin.Z + p.Ends[i * 3 + 2]);
                Vec3d dir = AimMath.Normalized(end.SubCopy(origin));
                Fx.Tracer(muzzle, end);
                var type = (ShotHitType)p.HitTypes[i];
                if (type == ShotHitType.Block)
                {
                    // gore system: needs the struck face, found with a short trace along the shot (the packet only has the end point)
                    BlockTraceResult fbt = ShotTracer.TraceBlocks(capi.World, end.AddCopy(-dir.X * 0.5, -dir.Y * 0.5, -dir.Z * 0.5), dir, 0.7, null);
                    if (fbt.BlockSel == null || !GoreClientHooks.BlockImpact(capi, end, dir, fbt.BlockSel.Position, fbt.BlockSel.Face, obsCls)) Fx.BlockImpact(end, dir);
                    if (fbt.BlockSel != null) Fx.Shots.CloseImpact(end, dir, fbt.BlockSel.Position, fbt.BlockSel.Face, obsCls, n);   // v052-underfire
                }
                else if (type == ShotHitType.Entity)
                {
                    if (!GoreClientHooks.HandlesObservedEntityHits) Fx.Blood(end, dir, n == 1);   // otherwise the GoreFxPacket draws it
                }
            }
            if (shooter != null && !fp.NeedsCycle && !GunActions.KeepsSpent(fp))   // v06g-mech: a break-open / revolver keeps its cases
                Fx.Casing(Tripod.TripodHooks.TryGunPoint(shooter, m.Eject, out Vec3d te) ? te : MountPoints.ToWorld(m, origin, pitch, yaw, m.Eject, false, 0f), yaw, fp, false);   // v06-tripod
        }

        // ================================================================== HUD

        /// <summary>
        /// HUD refresh after a shot / server event, so the counter never lags automatic fire. review-2026-12: only marks the HUD;
        /// the frame loop (<see cref="OnRenderFrame"/>) updates it at most once per frame (was up to 3 full updates per frame at low fps).
        /// </summary>
        private void RefreshHud() => hudDirty = true;

        private bool hudDirty;

        // review-2026-12: the reserve count of the HUD walks the inventory; recounted at most every ReserveRecountMs (and at once after
        // a server event or a gun change), not on every refresh
        private const long ReserveRecountMs = 250;
        private sealed class ReserveCache
        {
            private string cal, type;
            private int count;
            private long ms = long.MinValue / 2;
            public int Get(EntityAgent e, string caliber, string ammoType, long now)
            {
                if (now >= ms && now - ms < ReserveRecountMs && cal == caliber && type == ammoType) return count;
                count = AmmoUtil.CountAmmo(e, caliber, ammoType);
                cal = caliber; type = ammoType; ms = now;
                return count;
            }
            public void Invalidate() => ms = long.MinValue / 2;
        }
        private readonly ReserveCache hudReserve = new ReserveCache(), hudReserveAny = new ReserveCache();
        private void InvalidateHudReserve() { hudReserve.Invalidate(); hudReserveAny.Invalidate(); }

        // review-2026-12: the fire-mode label only changes with the mode
        private string hudModeKey, hudModeText;
        private string HudModeText(string mode)
        {
            if (mode != hudModeKey) { hudModeKey = mode; hudModeText = Lang.Get("modernarsenal:firemode-" + mode); }
            return hudModeText;
        }

        private void OnHudTick(float dt)
        {
            if (hud == null) return;
            if (props == null || stack == null || Debug.Client.SoundTestClient.PanelShown)   // v052-soundtest: the panel covers the HUD, hide the counter while it is open
            {
                if (hud.IsOpened()) hud.TryClose();
                return;
            }
            if (!hud.IsOpened()) hud.TryOpen();
            hud.ApplyConfig(ArsenalClientConfig.Current);

            long now = capi.ElapsedMilliseconds;
            hud.SetSoundCue(soundCueUntilMs > now && ArsenalClientConfig.Current.VisualSoundCues ? (int)Math.Ceiling((soundCueUntilMs - now) * 4.0 / SoundCueMs) : 0);   // v06r-config
            IClientPlayer plr = capi.World?.Player;
            if (plr?.Entity == null) return;
            if (GlModeActive(now)) { GlHud(now, plr); return; }   // v06-launchers: the counter shows the M203's round
            bool creative = plr.WorldData?.CurrentGameMode == EnumGameMode.Creative;
            int loaded = PredictedAmmo(now);
            string selType = SelectedType;
            string loadedType = GunStackUtil.GetLoadedType(stack);
            int reserve = hudReserve.Get(plr.Entity, props.Caliber, selType, now);
            if (reserve == 0 && loaded == 0) reserve = hudReserveAny.Get(plr.Entity, props.Caliber, null, now);   // the reload falls back to another type
            string reserveText = creative ? "∞" : reserve.ToString();
            bool full = FullText;
            string mode = full ? HudModeText(CurrentMode) : "";
            bool multiType = AmmoTypes.Enabled && !props.HasProjectile && AmmoTypes.TypesFor(capi.World, props.Caliber).Length > 1;

            // Status line: words, not just colour; each names the thing the player has to do.
            string status = "";
            if (!full) { }
            else if (GunStackUtil.IsBroken(stack)) status = Lang.Get("modernarsenal:hud-broken-bench");
            else if (unjamming) status = Lang.Get("modernarsenal:hud-unjamming");
            else if (IsJammed(now)) status = Lang.Get("modernarsenal:hud-jammed-key", HotkeyName(HotkeyReload));
            else if (reloading) status = Lang.Get("modernarsenal:hud-reloading");
            else if (now < sprintCueUntil) status = Lang.Get("modernarsenal:hud-sprint");
            else if (loaded == 0)
            {
                if (creative || reserve > 0) status = Lang.Get("modernarsenal:hud-reload", HotkeyName(HotkeyReload));
                else status = multiType
                    ? Lang.Get("modernarsenal:hud-noammo-cal-type", AmmoName(props.Caliber), HotkeyName(HotkeyAmmoType))
                    : Lang.Get("modernarsenal:hud-noammo-cal", AmmoName(props.Caliber));
            }

            string typeText = "";
            if (multiType)
            {
                string shown = loaded > 0 ? loadedType : selType;
                typeText = AmmoTypes.Tag(capi.World, props.Caliber, shown);
                if (loaded > 0 && selType != loadedType) typeText += "  >  " + AmmoTypes.Tag(capi.World, props.Caliber, selType);
            }
            string cls = SimpleAmmoSystem.ClassAmmoName(props.Caliber);   // v053-simpleammo: the class the gun takes ("Rifle FMJ")
            if (cls != null) typeText = typeText.Length > 0 ? cls + " " + typeText : cls;

            // Reload progress 0..1 (negative = hidden). Magazine reloads: the whole reload; shell reloads: the shell being inserted.
            float progress = -1f;
            if (reloading && reloadNextMs > reloadStartMs && reloadStartMs > 0) progress = GameMath.Clamp((float)(now - reloadStartMs) / (reloadNextMs - reloadStartMs), 0f, 1f);
            else if (unjamming) progress = GameMath.Clamp(1f - (float)(unjamTimeoutMs - 2000 - now) / Server.FirearmServer.UnjamMs, 0f, 1f);
            hud.Set(loaded + " / " + reserveText, mode, status, typeText);
            hud.SetZero(ZeroHudText());
            bool worn = !GunStackUtil.IsBroken(stack) && GunStackUtil.DurabilityFraction(stack) < 0.25f;   // v06r-config: a worn gun gets a diamond glyph, not only the orange counter
            if (full) hud.SetCues(worn && status.Length == 0 ? 3 : 0, 0, TintWhite);
            else
            {
                bool broken = GunStackUtil.IsBroken(stack), jam = IsJammed(now);
                int glyph = broken || (jam && !unjamming) ? 1 : (unjamming ? 2 : (worn ? 3 : 0));
                double[] tint = TintWhite;
                if (broken || jam) tint = TintRed;
                else if (loaded == 0 && !reloading) tint = now < dryFlashUntil && ((now / 90) & 1) == 0 ? TintFlash : TintRed;
                else if (GunStackUtil.DurabilityFraction(stack) < 0.25f) tint = TintOrange;
                int pips = props.FireModes.Length <= 1 ? 0 : CurrentMode == "auto" ? 5 : CurrentMode == "burst" ? 3 : 1;
                hud.SetCues(glyph, pips, tint);
            }
            hud.SetProgress(progress);
        }

        private static readonly double[] TintWhite = { 1, 1, 1, 1 }, TintRed = { 1, 0.3, 0.25, 1 }, TintOrange = { 1, 0.65, 0.2, 1 }, TintFlash = { 1, 0.85, 0.8, 1 };

        // review-2026-12: key names for the HUD texts, re-read every 2 s (a rebinding in Settings > Controls shows up within that)
        private readonly Dictionary<string, string> hotkeyNames = new Dictionary<string, string>();
        private long hotkeyNamesMs;

        private string HotkeyName(string code)
        {
            long now = capi.ElapsedMilliseconds;
            if (now < hotkeyNamesMs || now - hotkeyNamesMs > 2000) { hotkeyNames.Clear(); hotkeyNamesMs = now; }
            if (hotkeyNames.TryGetValue(code, out string name)) return name;
            try { name = capi.Input.GetHotKeyByCode(code)?.CurrentMapping?.ToString() ?? "?"; }
            catch { name = "?"; }
            hotkeyNames[code] = name;
            return name;
        }

        /// <summary>v053-simpleammo: the name of the rounds the gun takes in this world: the class ("Rifle") in a Simple Ammo world, else the caliber name.</summary>
        public static string AmmoName(string caliber) => SimpleAmmoSystem.ClassAmmoName(caliber) ?? CaliberName(caliber);

        public static string CaliberName(string caliber)
        {
            string key = "modernarsenal:caliber-" + caliber;
            string s = Lang.Get(key);
            return s == key ? caliber : s;
        }

        // ================================================================== render hooks used by MAItemFirearm.OnBeforeRender

        /// <summary>True when this render call draws the local player's held gun in first person.</summary>
        public bool IsLocalFirstPersonGun(ItemStack itemstack, EnumItemRenderTarget target, ItemRenderInfo renderinfo)
        {
            if (target != EnumItemRenderTarget.HandTp || props == null || itemstack == null) return false;
            IClientPlayer plr = capi.World?.Player;
            if (plr == null || plr.CameraMode != EnumCameraMode.FirstPerson) return false;
            if (renderinfo?.InSlot != null && renderinfo.InSlot.Itemstack != itemstack) return false;
            return itemstack == stack || itemstack == plr.InventoryManager?.ActiveHotbarSlot?.Itemstack;
        }

        /// <summary>Scope overlay is up: hide the gun model so it does not cover the reticle.</summary>
        public bool HideHeldGun => props != null && stats != null && (stats.ScopeOverlay || VmOverlay != null) && Ads.T > ScopeHideAt;

        // v051: an integral scope (M40A3, Barrett) sits so close to the eye that its cheek riser crosses the near plane between ADS
        // 0.6 and 0.9 (near-clip.js). For those guns the overlay fades in earlier (0.45 -> 0.6) and the gun is hidden from 0.58, so the
        // cut never shows; attachment optics and the PGO-7 keep the old 0.85 -> 1.0 fade and hide at 0.9.
        private bool EarlyScope => props != null && props.IntegralScope;
        private float ScopeRampStart => EarlyScope ? 0.45f : 0.85f;
        private float ScopeHideAt => EarlyScope ? 0.58f : 0.9f;

        /// <summary>View-model optic overlay at full ADS: the gun's own (RPG-7 PGO-7) or the mounted optic's (ACOG), else null.</summary>
        private string VmOverlay => vmGun?.AdsOverlay ?? VmSet?.OpticOverlay;

        /// <summary>Legacy path (custom renderer inactive, e.g. immersive first person): offsets on the vanilla held item.</summary>
        public void ApplyViewModel(ref ItemRenderInfo renderinfo)
        {
            if (props == null) return;
            VmAnim.Legacy.Apply(ref renderinfo, props, Ads.T);
        }

        // ================================================================== CoD view model

        private void UpdateViewModel(IClientPlayer plr, float dt, bool sprinting, long now)
        {
            EntityPlayer ent = plr.Entity;
            bool fpCam = plr.CameraMode == EnumCameraMode.FirstPerson && !capi.Settings.Bool["immersiveFpMode"]
                         && ent.Alive && plr.WorldData?.CurrentGameMode != EnumGameMode.Spectator;
            // Any view-model failure falls back to the vanilla held item (legacy path) instead of escaping the frame.
            try
            {
                VmSet = fpCam && !ViewModelRenderer.Disabled && !vmFailed ? ViewModelMeshes.Get(capi, stack, props, vmGun, vmCfg, Mounts.Get(props)) : null;
                ViewModelActive = VmSet != null;
                VmAnim.Update(dt, ent, Ads.T, sprinting);
                if (ViewModelActive) VmAnim.ComputePose(VmSet, Ads.T, PredictedAmmo(now));
                vmErrors = 0;
            }
            catch (Exception e)
            {
                VmSet = null;
                ViewModelActive = false;
                SafeRun.Warn(capi.Logger, "client.viewmodel.update", "View-model update failed", e);
                if (++vmErrors >= SafeRun.TripAfter)
                {
                    vmFailed = true;
                    capi.Logger.Warning("[ModernArsenal] First-person view model disabled for this session after repeated errors; using the vanilla held item.");
                }
            }
            try { fpHands.Update(ViewModelActive && vmCfg.HideFpHands && !devShowHands && !ArsenalClientConfig.Current.KeepFpHands); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.fphands", "Hiding the first-person hands failed", e); }
        }

        private int vmErrors;
        private bool vmFailed;

        /// <summary>
        /// A gun shape point in world space for effects (muzzle flash, tracer start, casings, laser). With the custom view model the
        /// point follows the drawn pose (sway, bob, recoil, reload clip), rescaled from the view-model FOV to the world FOV.
        /// Otherwise (third person, legacy) the derived mount-point frames are used.
        /// </summary>
        public Vec3d GunPointWorld(GunMounts m, Vec3d eye, double pitch, double yaw, Vec3f pt, bool firstPerson)
        {
            if (firstPerson && ViewModelActive
                && VmAnim.EyePoint(pt.X, pt.Y, pt.Z, capi.Settings.Int["fieldOfView"], out double rt, out double uo, out double fw))
                return MountPoints.EyeToWorld(eye, pitch, yaw, rt, uo, fw);
            return MountPoints.ToWorld(m, eye, pitch, yaw, pt, firstPerson, Ads.T);
        }

        public FirearmProps HeldProps => props;
    }
}
