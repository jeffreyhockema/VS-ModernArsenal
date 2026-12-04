using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v06g-mech: client prediction and first-person clips of the 1915+ gun pack actions (rules: Shared/GunActions.cs; the server
    /// decides in Server/FirearmServer.Actions.cs). Hooks in FirearmClient.cs are marked "v06g-mech".
    /// <list type="bullet">
    /// <item>Staged reload (break-open, revolver, top-loaded bolt): clip roles <c>reloadOpen</c>, <c>reloadEject</c> (revolver),
    /// <c>shellInsert</c> per round (the existing shell machinery: one clip per ShellLoaded event), <c>reloadClose</c>. The open / eject
    /// stages run on the local clock (same durations as the server), the close starts on the server's ReloadClosing event or at once when
    /// the player presses the trigger during the inserts (finish early). The fired cases fly at the end of the open.</item>
    /// <item>En-bloc: R with an empty rifle loads a clip (<c>reloadEmpty</c>); with rounds left a TAP only shows a hint and a HOLD of
    /// <see cref="GunActions.EnblocHoldMs"/> ejects the partial clip and loads a full one (<c>reloadTactical</c>, packet Value 1). The last
    /// shot plays <c>enblocPing</c> (the clip flies out).</item>
    /// <item>Revolver: every shot plays <c>shot</c> (the hammer falls, the cylinder indexes).</item>
    /// </list>
    /// </summary>
    public partial class FirearmClient
    {
        private ReloadStage mechStage;
        private ReloadStages mechProfile;
        private long mechStageEndMs;
        private bool mechFinish;
        private int mechSpentAtStart, mechLoadedAtStart;
        private bool mechOpenOnly;   // v06r-dataqol: the running staged reload only clears the fired cases
        private bool mechSwapAtStart;
        private long enblocHoldStartMs = -1;
        private int enblocHoldKey = -1;

        /// <summary>Dev screenshot harness (AutoShot): the next en-bloc reload key press counts as held.</summary>
        internal static bool DebugForceHold;

        private void MechReset()
        {
            mechStage = ReloadStage.None;
            mechProfile = null;
            mechFinish = false;
            mechOpenOnly = false;
            enblocHoldStartMs = -1;
        }

        /// <summary>A staged reload is running: no ADS (the action is open).</summary>
        private bool MechBlocksAds => mechStage != ReloadStage.None;

        private int mechInserts;

        /// <summary>
        /// ShellLoaded hook for staged reloads: the next insert clip (the Win 21 fills the right barrel, then the left: role
        /// <c>shellInsert2</c>), or nothing when the finish-early close already plays. True = handled.
        /// </summary>
        private bool MechNextShell()
        {
            if (mechStage == ReloadStage.None) return false;
            if (mechStage == ReloadStage.Close || mechFinish) return true;
            mechInserts++;
            VmAnim.NextShell(shellSeconds, props.Sounds.Reload, InsertRole());
            return true;
        }

        private string InsertRole() => mechProfile?.Kind == StageKind.BreakOpen && mechInserts > 0 ? "shellInsert2" : "shellInsert";

        // ================================================================== staged reload

        /// <summary>StartReloadVisuals hook: a gun with a staged reload opens its action first. True = handled.</summary>
        private bool MechStartVisuals(bool empty)
        {
            ReloadStages sp = GunActions.StagesOf(props);
            if (sp == null) return false;
            long now = capi.ElapsedMilliseconds;
            mechProfile = sp;
            mechStage = ReloadStage.Open;
            mechFinish = false;
            mechLoadedAtStart = PredictedAmmo(now);
            mechSpentAtStart = GunActions.SpentCount(stack, stats?.MagSize ?? props.MagSize);   // v06r-security (SRV-4): the effective mag size, as the server
            mechSwapAtStart = WantsTypeSwap(mechLoadedAtStart);
            mechStageEndMs = now + (long)(sp.Open * 1000);
            reloadFromEmpty = empty;
            VmAnim.Play("reloadOpen", sp.Open);
            MechTimers(now, sp.BeforeInsert + shellSeconds);
            return true;
        }

        /// <summary>
        /// v06r-dataqol: R with fired cases in a break-open / revolver and no ammunition of the caliber: open, throw the cases out, close
        /// (the clips without the insert). The server decides and recovers the cases (FirearmServer.TryOpenToClear). True = started.
        /// </summary>
        private bool MechStartOpenToClear(long now)
        {
            if (!GunActions.OpensToClear(props, GunActions.SpentCount(stack, stats?.MagSize ?? props.MagSize), AmmoUtil.CountAmmo(capi.World.Player.Entity, props.Caliber), IsCreativeMode)) return false;   // v06r-integration: the effective mag size (security SRV-4)
            if (GunActions.StagesOf(props) == null) return false;
            reloading = true;
            reloadSingle = true;
            shellSeconds = stats.ReloadTime;
            burstLeft = 0;
            StartReloadVisuals(false, stats.ReloadTime);
            mechOpenOnly = true;
            mechFinish = true;   // nothing goes in: the server's ReloadClosing starts the close
            mechSwapAtStart = false;
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Reload, HotbarSlot = slotNum });
            return true;
        }

        /// <summary>ReloadStart event hook: the generic handler set the shell timers; a staged reload keeps its own.</summary>
        private void MechFixTimers(long now)
        {
            if (mechStage == ReloadStage.Open || mechStage == ReloadStage.Eject) MechTimers(now, (mechStageEndMs - now) / 1000f + (mechStage == ReloadStage.Open ? mechProfile.Eject : 0f) + shellSeconds);
        }

        private void MechTimers(long now, float seconds)
        {
            reloadStartMs = now;
            reloadNextMs = now + (long)(Math.Max(0.05f, seconds) * 1000);
            reloadTimeoutMs = reloadNextMs + 2000;
        }

        /// <summary>Per frame: advances the locally timed open / eject stages and the en-bloc hold.</summary>
        private void UpdateMech(long now)
        {
            UpdateEnblocHold(now);
            if (mechStage == ReloadStage.None || props == null) return;
            if (!reloading) { MechReset(); return; }
            ReloadStages sp = mechProfile;
            if (sp == null || now < mechStageEndMs) return;
            if (mechStage == ReloadStage.Open)
            {
                if (sp.Kind == StageKind.BreakOpen) MechCasings(mechSpentAtStart);   // the ejectors throw the fired hulls; unfired shells stay
                if (sp.Eject > 0f)
                {
                    mechStage = ReloadStage.Eject;
                    mechStageEndMs = now + (long)(sp.Eject * 1000);
                    VmAnim.Play("reloadEject", sp.Eject);
                    capi.Event.RegisterCallback(_ => SafeRun.Guard(capi.Logger, CtxNet + ".mechcasings", () => { if (mechStage == ReloadStage.Eject) MechCasings(mechSpentAtStart + (mechOpenOnly ? 0 : mechLoadedAtStart)); }), (int)(sp.Eject * 450));   // v06r-dataqol: open only keeps the unfired rounds   // the rod pushes out everything
                    return;
                }
            }
            if (mechStage == ReloadStage.Open || mechStage == ReloadStage.Eject)
            {
                mechStage = ReloadStage.Insert;
                int kept = sp.Kind == StageKind.SwingOut || (sp.Kind == StageKind.BreakOpen && mechSwapAtStart) ? 0 : mechLoadedAtStart;
                int reserve = IsCreativeMode ? int.MaxValue : AmmoUtil.CountAmmo(capi.World.Player.Entity, props.Caliber, SelectedType);
                if (!mechFinish && GunActions.RoundsToInsert(stats.MagSize, kept, reserve, IsCreativeMode) > 0)
                {
                    mechInserts = 0;
                    VmAnim.BeginShells(false, shellSeconds, props.Sounds.Reload, InsertRole());
                    MechTimers(now, shellSeconds);
                }
                // else: nothing goes in; the server's ReloadClosing starts the close
            }
        }

        /// <summary>Trigger pressed during a staged reload: stop inserting and close (the shot is not fired). True = the trigger is consumed.</summary>
        private bool MechTriggerDuringReload(bool pressEdge)
        {
            if (mechStage == ReloadStage.None) return false;
            if (!pressEdge || mechFinish || mechStage == ReloadStage.Close) return true;
            mechFinish = true;
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.CancelReload, HotbarSlot = slotNum });
            if (mechStage == ReloadStage.Insert) MechPlayClose(capi.ElapsedMilliseconds, mechProfile?.Close ?? 0.4f);
            return true;
        }

        /// <summary>The server's ReloadClosing event: the action closes now (unless the predicted close already plays).</summary>
        private void MechOnClosing(GunEventPacket p, long now)
        {
            SetAmmoHint(p.Ammo, now);
            if (mechStage == ReloadStage.None) return;
            if (mechStage != ReloadStage.Close) MechPlayClose(now, p.Duration);
            else MechTimers(now, p.Duration);
        }

        private void MechPlayClose(long now, float seconds)
        {
            mechStage = ReloadStage.Close;
            VmAnim.Play("reloadClose", seconds);   // chained onto the held open / insert clip (EndShells would stop it and cross-fade)
            MechTimers(now, seconds);
        }

        /// <summary>ReloadDone / ReloadCancel / timeout. <paramref name="abort"/>: the held open / insert clip is stopped (blends back).</summary>
        private void MechReloadEnded(bool abort = false)
        {
            if (abort && mechStage != ReloadStage.None && VmAnim.ClipRole != "reloadClose") VmAnim.StopClip();
            mechStage = ReloadStage.None;
            mechProfile = null;
            mechFinish = false;
            mechOpenOnly = false;
        }

        /// <summary>Cases leaving the open action (break-open: at the breech, revolver: out of the cylinder).</summary>
        private void MechCasings(int count)
        {
            if (count <= 0 || props == null) return;
            EntityPlayer e = capi.World?.Player?.Entity;
            if (e == null) return;
            GunMounts m = Mounts.Get(props);
            Vec3d eye = e.Pos.XYZ.Add(e.LocalEyePos);
            bool fp = capi.World.Player.CameraMode == EnumCameraMode.FirstPerson;
            Vec3d at = GunPointWorld(m, eye, e.Pos.Pitch, e.Pos.Yaw, m.Eject, fp);
            for (int i = 0; i < Math.Min(count, 8); i++) Fx.Casing(at, e.Pos.Yaw + (i - count / 2f) * 0.25, props, true);
        }

        // ================================================================== en-bloc

        /// <summary>
        /// Reload key hook. En-bloc rifle with rounds left: start watching the key (a hold ejects the partial clip, a tap only shows the
        /// hint). True = handled (no ordinary reload).
        /// </summary>
        private bool MechReloadKey(long now)
        {
            if (!GunActions.IsEnbloc(props) || PredictedAmmo(now) <= 0) return false;
            if (DebugForceHold) { DebugForceHold = false; EnblocEject(now); return true; }
            if (enblocHoldStartMs >= 0) return true;   // key repeat while held: keep the first press time
            enblocHoldStartMs = now;
            enblocHoldKey = -1;
            try { enblocHoldKey = capi.Input.GetHotKeyByCode(HotkeyReload)?.CurrentMapping?.KeyCode ?? -1; } catch (Exception) { enblocHoldKey = -1; }
            return true;
        }

        private void UpdateEnblocHold(long now)
        {
            if (enblocHoldStartMs < 0) return;
            if (props == null || !GunActions.IsEnbloc(props) || reloading || unjamming) { enblocHoldStartMs = -1; return; }
            bool down = false;
            try { down = enblocHoldKey >= 0 && enblocHoldKey < capi.Input.KeyboardKeyState.Length && capi.Input.KeyboardKeyState[enblocHoldKey]; } catch (Exception) { down = false; }
            if (down && now - enblocHoldStartMs >= GunActions.EnblocHoldMs)
            {
                enblocHoldStartMs = -1;
                EnblocEject(now);
            }
            else if (!down)
            {
                enblocHoldStartMs = -1;
                // a tap: a partly fired clip cannot be topped up
                if (FullText) capi.TriggerIngameError(this, "modernarsenal-enbloc", Lang.Get("modernarsenal:err-enbloc-hold", HotkeyName(HotkeyReload)));
                else DryClick(now);
            }
        }

        /// <summary>Held reload key: the partial clip (and its rounds) comes out, a full clip goes in (server: EnblocReloadGate).</summary>
        private void EnblocEject(long now)
        {
            if (reloading || unjamming || props == null) return;
            float seconds = stats.ReloadTime + GunActions.EnblocEjectSeconds;
            reloading = true;
            reloadSingle = false;
            reloadStartMs = now;
            reloadNextMs = now + (long)(seconds * 1000);
            reloadTimeoutMs = reloadNextMs + 2000;
            burstLeft = 0;
            StartReloadVisuals(false, seconds);   // reloadTactical role = the eject-and-reload clip
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Reload, Value = 1, HotbarSlot = slotNum });
        }

        // ================================================================== shots

        /// <summary>FireOne hook (after the shot): the revolver's hammer and cylinder, the en-bloc ping on the last round.</summary>
        private void MechAfterShot(long now)
        {
            if (GunActions.IsRevolver(props)) VmAnim.Play("shot", (float)Math.Min(0.35, Math.Max(0.12, stats.SecondsPerRound)), ArsenalIds.ModId + ":sounds/weapon/revolver-cock", 0.09f);   // v051 sound: the hammer is thumbed back after the shot (revolver-cock was unused)
            else if (GunActions.IsEnbloc(props) && GunActions.EnblocPings(PredictedAmmo(now)))
                VmAnim.Play("enblocPing", GunActions.EnblocPingSeconds, ArsenalIds.ModId + ":sounds/weapon/enbloc-ping", 0.02f);
            else VmAnim.Play("shot", (float)Math.Max(0.05, stats.SecondsPerRound));   // 0.520: any other gun with a "shot" clip role (the Lewis pan turns one step per round); no clip = no-op
        }

        /// <summary>FireOne hook: when the case leaves a cycling gun (bolt: bolt back; lever: lever down; pump: the legacy delay).</summary>
        private float MechCasingDelay()
        {
            if (props.IsBolt) return props.CycleTime * GunTiming.BoltCasingAt;
            if (GunActions.IsLever(props)) return props.CycleTime * GunActions.LeverCasingAt;
            return CycleSoundDelay;
        }

        // ================================================================== AutoShot (dev only)

        /// <summary>Dev screenshot harness (v052-gapfix): feeds <see cref="OnShotFx"/> the packet another player's shot would produce, with this player as the "shooter", so a camera beside the player sees the observer's flash (gl: an M203 round, with the Gl flag the server sets; control: the same without it).</summary>
        internal void DebugObserverShot(bool gl, bool glFlag)
        {
            EntityPlayer e = capi.World?.Player?.Entity;
            if (props == null || stack == null || e == null) return;
            Vec3d eye = e.Pos.XYZ.Add(e.LocalEyePos);
            Vec3d look = AimMath.Forward(e.Pos.Pitch, e.Pos.Yaw);
            var pkt = new ShotFxPacket
            {
                ShooterId = e.EntityId, ItemId = stack.Id, OriginX = eye.X, OriginY = eye.Y, OriginZ = eye.Z,
                Ends = gl ? new[] { (float)look.X, (float)look.Y, (float)look.Z } : System.Array.Empty<float>(),
                HitTypes = gl ? new[] { (byte)ShotHitType.None } : System.Array.Empty<byte>(),
                Projectile = gl, Gl = gl && glFlag,
            };
            OnShotFx(pkt);
        }

        /// <summary>Dev screenshot harness: presses the reload key (hold = the en-bloc partial-clip ejection).</summary>
        internal void DebugReload(bool hold)
        {
            if (props == null || reloading || unjamming) return;
            long now = capi.ElapsedMilliseconds;
            DebugForceHold = hold;
            try { if (!MechReloadKey(now)) TryStartReload(now); }
            finally { DebugForceHold = false; }
        }
    }
}
