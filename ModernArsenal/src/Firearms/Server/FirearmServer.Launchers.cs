using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Launchers;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// v06-launchers: the 40 mm side of the gun authority.
    /// <list type="bullet">
    /// <item>M79: a round whose ammo item names a projectile (M406 HE) is launched as <see cref="MAEntityGrenade40"/> instead of a bullet;
    /// buckshot (M576) is an ordinary ballistic pellet shot (the load comes from config/ballistics/loads-40mm.json).</item>
    /// <item>M203 on the M4A1: GL mode (the extra fire-mode index) fires the launcher's own round (stack attributes ma:gl*, separate from the
    /// rifle's magazine), loads it with the reload key, cycles its type with the ammo key and sets its leaf range with the zero keys. The GL
    /// reload has its own timer here; the rifle's reload / unjam timers in ShooterState are untouched (one blocks the other: two hands).</item>
    /// </list>
    /// Hooks in FirearmServer.cs are marked "v06-launchers".
    /// </summary>
    public partial class FirearmServer
    {
        private sealed class GlReload
        {
            public bool Active;
            public long EndMs;
            public int Slot;
            public ItemStack Stack;
            public string Type;
            public long LastShotMs;
        }

        private readonly Dictionary<string, GlReload> glStates = new Dictionary<string, GlReload>();
        private long glTickId;
        private const long GlMinShotIntervalMs = 400;
        private const string SndGlOpen = "modernarsenal:sounds/weapon/m203-open", SndGlClose = "modernarsenal:sounds/weapon/m203-close";

        private void InitLaunchers()
        {
            glTickId = sapi.Event.RegisterGameTickListener(OnGlTick, SafeRun.ErrorHandler(sapi.Logger, "server.gl-tick"), 50);
            sapi.Event.PlayerDisconnect += p => { if (p != null) glStates.Remove(p.PlayerUID); };
            sapi.Event.PlayerDeath += (p, src) => { if (p != null && glStates.TryGetValue(p.PlayerUID, out GlReload g)) g.Active = false; };
        }

        private void DisposeLaunchers()
        {
            if (glTickId != 0) sapi.Event.UnregisterGameTickListener(glTickId);
            glTickId = 0;
            glStates.Clear();
        }

        private GlReload GlOf(IServerPlayer p)
        {
            if (!glStates.TryGetValue(p.PlayerUID, out GlReload g)) glStates[p.PlayerUID] = g = new GlReload();
            return g;
        }

        private bool GlReloading(IServerPlayer p) => glStates.TryGetValue(p.PlayerUID, out GlReload g) && g.Active;

        private void SendGlEvent(IServerPlayer p, GunEvent ev, float duration = 0f, int ammo = -1)
            => SendEvent(p, ev, duration, ammo, 0, -1, LauncherIds.GlEventTag);

        // ================================================================== fire

        /// <summary>HandleFire hook: the held M4A1 is in GL mode. Fires the M203's round (or rejects).</summary>
        private void HandleGlFire(IServerPlayer player, ItemSlot slot, FirearmProps hostProps, FirePacket p, ShooterState st, long now, System.Func<GunEvent, bool> reject)
        {
            ItemStack stack = slot.Itemstack;
            ITreeAttribute a = stack.Attributes;
            GlReload g = GlOf(player);
            if (!LauncherUtil.Allowed(LauncherIds.M203Id))
            {
                reject(GunEvent.ShotRejected);
                if (now - st.LastDisabledMsgMs >= 3000) { st.LastDisabledMsgMs = now; sapi.SendMessage(player, GlobalConstants.GeneralChatGroup, Lang.GetL(player.LanguageCode ?? Lang.CurrentLocale, "modernarsenal:gl-disabled"), EnumChatType.Notification); }
                return;
            }
            if (GunStackUtil.IsBroken(stack)) { reject(GunEvent.Broken); return; }   // review-2026-12: a broken host gun (0 durability) cannot fire its M203 either
            if (g.Active || st.Reloading || st.Unjamming || GlRounds.Loaded(a) <= 0 || now - g.LastShotMs < GlMinShotIntervalMs) { reject(GunEvent.ShotRejected); return; }
            if (Holster.HolsterHooks.ServerDrawing(player.PlayerUID, now, stack)) { reject(GunEvent.ShotRejected); return; }   // v06-integration: the v06-holster draw lockout also holds the M203 (HandleFire routes GL before its own check)
            EntityPlayer ent = player.Entity;
            EntityControls ctl = ent.MountedOn == null ? ent.Controls : null;
            if (ctl != null && ctl.Sprint && ctl.TriesToMove) { reject(GunEvent.ShotRejected); return; }

            string type = GlRounds.LoadedType(a);
            FirearmStats gs = LauncherUtil.GlStats(sapi.World, type, out FirearmProps gp);
            if (gs == null) { reject(GunEvent.ShotRejected); return; }
            string proj = LauncherUtil.ProjectileOf(sapi.World, LauncherIds.Caliber, type);
            ShotBallistics sb = proj == null ? ShotBallistics.For(gp, gs) : null;

            Vec3d origin = ValidOrigin(ent, p);
            Vec3d look = AimMath.Forward(ent.Pos.Pitch, ent.Pos.Yaw);
            int pelletCount = proj != null ? 1 : (sb?.Pellets ?? gs.Pellets);   // v06r-security (SRV-2)
            double seededBase = ShotPattern.HalfAngleDeg(gp.PatternInPerYd, gs.Ammo?.PatternMult ?? 1f, pelletCount);
            bool seeded = proj == null && PatternSeeded(pelletCount, seededBase);
            Vec3d[] dirs = ParseDirs(p.Dirs, seeded ? 1 : pelletCount) ?? new[] { look };
            Vec3d mean = seeded ? dirs[0] : Mean(dirs);
            if (AimMath.AngleDeg(mean, look) > MaxAimLagDeg) mean = look;
            double maxCone = (Math.Max(gs.HipSpread * Math.Max(1f, gp.MoveSpreadMult), gs.AdsSpread) + 2.0 * gs.HipSpread) * 1.25 + 0.5;
            int shotSeed = ShotSeq.PeekSeed(stack, ent.EntityId);   // v06r-security (BAL-7)
            if (seeded) dirs = ShotPattern.SeededPellets(mean, ShotPattern.ClampClaim(p.Pattern, seededBase, AimedForPattern(st, now)), shotSeed, pelletCount);
            else if (proj == null)
            {
                if (pelletCount >= 2 && dirs.Length < pelletCount) dirs = ResampleCone(mean, gs.AdsSpread, pelletCount);   // v06r-security: the full pellet count
                for (int i = 0; i < dirs.Length; i++) dirs[i] = AimMath.ClampToCone(dirs[i], mean, maxCone);
                ResamplePattern(dirs, mean, gp, gs);
            }

            // --- consume the launcher's round (authoritative); the rifle's rounds are not touched
            if (!ArsenalTestHooks.InfiniteAmmo(player)) GlRounds.Take(a);
            GunStackUtil.SetSeq(stack, p.Seq);
            ShotSeq.CommitShot(stack, sapi.World.Rand);   // v06r-security (BAL-7)
            st.LastShotMs = now;
            g.LastShotMs = now;
            slot.MarkDirty();

            float range = SoundRangeOf(gp, gs, sb);
            if (proj != null) LaunchLobbed(ent, origin, mean, gs, shotSeed);
            else if (sb != null)
            {
                try { FireBallistic(player, stack, gs, sb, origin, dirs, p, range + 32f, shotSeed, gl: true); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gl.ballistic", "M203 buckshot failed", e); }
            }
            else
            {
                ShotOutcome outcome = null;
                try { outcome = ShotResolver.Resolve(sapi, player, gs, origin, dirs); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gl.resolve", "M203 buckshot failed", e); }
                if (outcome != null && outcome.AnyHit) channel.SendPacket(new HitConfirmPacket { Headshot = outcome.AnyHeadshot, Kill = outcome.AnyKill }, player);
            }
            PlayShotRemote(gp.Sounds.Fire, origin, player, gp, gs, range);   // v06-integration: v06-audio distant variant / delay / ear ring like every other shot (was PlayRemote)
            if (sb == null)
            {
                try { BroadcastFx(player, stack, origin, new[] { mean }, null, false, true, range + 32f, gl: true); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gl.fx", "M203 FX broadcast failed", e); }
            }
            // v06-integration: same noise sweep as HandleFire (v06-smallwins prey flees, v06-audio enclosed spaces carry further)
            if (now - st.LastNoiseMs >= 500)   // v07-bridge: always (the bridge event does not depend on the noise flags)
            {
                st.LastNoiseMs = now;
                float noiseRadius = Bridge.BridgeNoise.PushShot(sapi.World, origin, gs, sb, Bridge.BridgeNoise.KindLaunch, ent.EntityId, stack.Collectible.Code.ToString());   // v07-bridge
                if (ArsenalConfig.Current.NoiseAttractsMobs || ArsenalConfig.Current.NoiseScaresAnimals)
                    NoiseAggro.Alert(sapi.World, ent, origin, EnclosedNoiseRadius(noiseRadius, origin, gs), ArsenalConfig.Current.NoiseAttractsMobs, ArsenalConfig.Current.NoiseScaresAnimals);
            }
        }

        /// <summary>M79 / M203: an M406 leaves the muzzle in the aimed direction (the client tilted it up by the leaf sight).</summary>
        private void LaunchLobbed(EntityPlayer ent, Vec3d origin, Vec3d dir, FirearmStats gs, int seed)
        {
            Vec3d launch = origin.AddCopy(dir.X * 0.6, dir.Y * 0.6, dir.Z * 0.6);
            if (!ClearPath(sapi.World, origin, launch)) launch = origin.Clone();   // hugging a wall: do not spawn past it
            double v0 = gs?.Ammo != null && gs.Ammo.V0 > 0 ? gs.Ammo.V0 : Grenade40Flight.DefaultV0;
            try { LaunchersModule.LaunchGrenade(ent, launch, dir, v0, seed); }   // v06r-security (BAL-7): the arming distance from the server seed
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.grenade40", "40mm launch failed", e); }
        }

        /// <summary>The same origin rule as the rifle shot: near the server's eye and not behind a wall, else the server's eye.</summary>
        private Vec3d ValidOrigin(EntityPlayer ent, FirePacket p)
        {
            Vec3d eye = ent.Pos.XYZ.Add(ent.LocalEyePos);
            var origin = new Vec3d(p.OriginX, p.OriginY, p.OriginZ);
            double speedAllowance = Math.Min(ent.Pos.Motion.Length() * 6, MaxSpeedAllowance);
            if (!AimMath.IsFinite(origin.X) || !AimMath.IsFinite(origin.Y) || !AimMath.IsFinite(origin.Z)
                || origin.DistanceTo(eye) > OriginTolerance + speedAllowance || !ClearPath(sapi.World, eye, origin)) origin = eye;
            return origin;
        }

        /// <summary>Pellets that do not spread are resampled with the server's RNG (the shotgun rule of HandleFire).</summary>
        private void ResamplePattern(Vec3d[] dirs, Vec3d mean, FirearmProps gp, FirearmStats gs)
        {
            if (dirs.Length < 4) return;
            double ss = 0;
            foreach (Vec3d d in dirs) { double ang = AimMath.AngleDeg(d, mean); ss += ang * ang; }
            double patternDeg = ShotPattern.HalfAngleDeg(gp.PatternInPerYd, gs.Ammo?.PatternMult ?? 1f, dirs.Length);
            double fullDeg = patternDeg > 0 ? patternDeg : gs.AdsSpread;
            if (Math.Sqrt(ss / dirs.Length) >= 0.35 * fullDeg / Math.Sqrt(2)) return;
            for (int i = 0; i < dirs.Length; i++) dirs[i] = patternDeg > 0 ? ShotPattern.Sample(mean, patternDeg, sapi.World.Rand) : AimMath.SampleCone(mean, gs.AdsSpread, sapi.World.Rand);
        }

        // ================================================================== actions

        /// <summary>HandleAction hook: fire mode with the launcher fitted, and reload / ammo type / zero while in GL mode. True = handled.</summary>
        private bool TryHandleGlAction(IServerPlayer player, ItemSlot slot, FirearmProps props, ShooterState st, GunActionPacket p, long now)
        {
            ItemStack stack = slot.Itemstack;
            bool hasGl = LauncherUtil.HasGl(stack, sapi.World);
            bool glMode = hasGl && GlModes.IsGl(GunStackUtil.GetModeIndex(stack), props.FireModes.Length, true);
            switch ((GunAction)p.Action)
            {
                case GunAction.FireMode:
                    if (!hasGl) return false;
                    if (GlModes.ValidRequest(p.Value, props.FireModes.Length, true))
                    {
                        GunStackUtil.SetModeIndex(stack, p.Value);
                        slot.MarkDirty();
                        if (!GlModes.IsGl(p.Value, props.FireModes.Length, true)) CancelGl(player, true);
                    }
                    return true;
                case GunAction.Reload:
                    if (glMode) { StartGlReload(player, slot, st, now); return true; }
                    if (GlReloading(player)) { SendEvent(player, GunEvent.ReloadCancel); return true; }   // hands busy with the launcher
                    return false;
                case GunAction.Unjam:
                    if (GlReloading(player)) { SendEvent(player, GunEvent.UnjamCancel); return true; }
                    return false;
                case GunAction.CycleAmmo:
                    if (!glMode) return false;
                    if (!AmmoTypes.Enabled || GlReloading(player)) return true;
                    {
                        string cur = GlRounds.SelectedType(stack.Attributes);
                        string next = NextAvailableType(player, LauncherIds.Caliber, cur, IsCreative(player));
                        if (next == null) { SendEvent(player, GunEvent.NoOtherType); return true; }
                        GlRounds.SetSelected(stack.Attributes, next);
                        slot.MarkDirty();
                    }
                    return true;
                case GunAction.Zero:
                    if (!glMode) return false;
                    if (Array.IndexOf(LeafSight.Ranges, p.Value) >= 0 && stack.Attributes.GetInt(LauncherIds.GlZero, LeafSight.Default) != p.Value)
                    {
                        stack.Attributes.SetInt(LauncherIds.GlZero, p.Value);
                        slot.MarkDirty();
                    }
                    return true;
            }
            return false;
        }

        private void StartGlReload(IServerPlayer player, ItemSlot slot, ShooterState st, long now)
        {
            ItemStack stack = slot.Itemstack;
            ITreeAttribute a = stack.Attributes;
            GlReload g = GlOf(player);
            if (g.Active) return;   // already loading: the client mirrors it
            GlAttachmentProps gl = LauncherUtil.FittedGl(stack, sapi.World);
            if (gl == null || st.Busy || !LauncherUtil.Allowed(LauncherIds.M203Id) || GunStackUtil.IsBroken(stack)) { SendGlEvent(player, GunEvent.ReloadCancel); return; }   // review-2026-12: nor load it

            bool creative = IsCreative(player);
            string target = AmmoTypes.Enabled ? GlRounds.SelectedType(a) : AmmoTypes.Fmj;
            if (!creative && AmmoUtil.CountAmmo(player.Entity, LauncherIds.Caliber, target) <= 0)
            {
                string alt = GlRounds.Loaded(a) <= 0 ? NextAvailableType(player, LauncherIds.Caliber, target, false) : null;
                if (alt == null) { SendGlEvent(player, GunEvent.ReloadCancel); return; }
                target = alt;
                GlRounds.SetSelected(a, target);
                slot.MarkDirty();
            }
            if (GlRounds.Loaded(a) > 0 && !GlRounds.WantsSwap(a, target)) { SendGlEvent(player, GunEvent.ReloadCancel); return; }

            float seconds = ConfigSanity.ReloadSeconds(gl.ReloadTime, ArsenalConfig.Current.ReloadTimeMult);   // v06r-config: 0.05 s floor, NaN-proof
            g.Active = true;
            g.EndMs = now + (long)(seconds * 1000);
            g.Slot = player.InventoryManager.ActiveHotbarSlotNumber;
            g.Stack = stack;
            g.Type = target;
            SendGlEvent(player, GunEvent.ReloadStart, seconds);
            EntityPlayer e = player.Entity;
            PlayRemote(SndGlOpen, e.Pos.X, e.Pos.InternalY + 1.2, e.Pos.Z, player, 16f, 0.9f);   // v06r-integration: InternalY (CLI-4)
        }

        private void CancelGl(IServerPlayer player, bool tell)
        {
            if (!glStates.TryGetValue(player.PlayerUID, out GlReload g) || !g.Active) return;
            g.Active = false;
            g.Stack = null;
            if (tell) SendGlEvent(player, GunEvent.ReloadCancel);
        }

        private void OnGlTick(float dt)
        {
            if (glStates.Count == 0) return;
            long now = sapi.World.ElapsedMilliseconds;
            foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
            {
                if (pl is not IServerPlayer player || player.Entity == null) continue;
                if (player.ConnectionState != EnumClientState.Playing) continue;
                if (!glStates.TryGetValue(player.PlayerUID, out GlReload g) || !g.Active) continue;
                try { TickGl(player, g, now); }
                catch (Exception ex) { g.Active = false; SafeRun.Warn(sapi.Logger, "gltick:" + player.PlayerUID, "M203 reload tick failed for " + player.PlayerName, ex); }
            }
        }

        private void TickGl(IServerPlayer player, GlReload g, long now)
        {
            ItemSlot slot = player.InventoryManager?.ActiveHotbarSlot;
            ItemStack stack = slot?.Itemstack;
            if (!player.Entity.Alive || player.InventoryManager.ActiveHotbarSlotNumber != g.Slot || stack == null) { g.Active = false; g.Stack = null; return; }
            if (!ReferenceEquals(stack, g.Stack) || !LauncherUtil.HasGl(stack, sapi.World)) { CancelGl(player, true); return; }
            if (now < g.EndMs) return;

            g.Active = false;
            g.Stack = null;
            ITreeAttribute a = stack.Attributes;
            bool creative = IsCreative(player);
            int got = creative ? 1 : AmmoUtil.TakeAmmo(player.Entity, LauncherIds.Caliber, 1, g.Type);
            if (got <= 0) { SendGlEvent(player, GunEvent.ReloadCancel); return; }
            string old = GlRounds.Take(a);
            if (old != null && !creative) AmmoUtil.GiveAmmo(player.Entity, LauncherIds.Caliber, 1, old);   // a type swap returns the old round
            GlRounds.Load(a, g.Type);
            slot.MarkDirty();
            SendGlEvent(player, GunEvent.ReloadDone, 0f, 1);
            EntityPlayer e = player.Entity;
            PlayRemote(SndGlClose, e.Pos.X, e.Pos.InternalY + 1.2, e.Pos.Z, player, 16f, 0.9f);   // v06r-integration: InternalY (CLI-4)
        }
    }
}
