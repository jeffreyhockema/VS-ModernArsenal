using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Launchers;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v06-launchers: client side of the 40 mm launchers. M79: an M406 is lobbed (the aim is tilted up by the leaf-sight elevation for the
    /// selected range, <see cref="Grenade40Flight.LeafAngle"/>) instead of a predicted bullet. M203 on the M4A1: GL mode (the extra fire-mode
    /// index) takes over the trigger, the reload key (one round into the launcher), the ammo key, the zero keys (the launcher's leaf range)
    /// and the HUD counter. Everything here only predicts and draws; FirearmServer.Launchers decides. Hooks in FirearmClient.cs are marked
    /// "v06-launchers".
    /// </summary>
    public partial class FirearmClient
    {
        private GlAttachmentProps glProps;
        private bool glFitted, glReloading;
        private int glLoadedOverride = -1, glZeroOverride = -1;
        private long glOverrideUntil, glZeroUntil, glReloadStartMs, glReloadEndMs, glReloadTimeoutMs;

        private const string SndGlOpen = "modernarsenal:sounds/weapon/m203-open";

        private void ResetGl()
        {
            if (glReloading) VmAnim.StopClip();
            glReloading = false;
            glLoadedOverride = glZeroOverride = -1;
            VmAnim.SwayMult = 1f;
        }

        /// <summary>Per frame: is a launcher fitted (sway, GL mode), and the safety timeout of a lost GL reload event.</summary>
        private void UpdateGl(long now)
        {
            glProps = LauncherUtil.FittedGl(stack, capi.World);
            glFitted = glProps != null;
            VmAnim.SwayMult = glProps?.SwayMult ?? 1f;
            if (glReloading && now > glReloadTimeoutMs) { glReloading = false; VmAnim.StopClip(); }
        }

        /// <summary>The held gun is in GL mode (predicted mode index).</summary>
        private bool GlModeActive(long now) => props != null && glFitted && GlModes.IsGl(CurrentModeIndex(now), props.FireModes.Length, true);

        private int GlLoaded(long now)
        {
            int server = GlRounds.Loaded(stack?.Attributes);
            if (glLoadedOverride >= 0 && (server == glLoadedOverride || now > glOverrideUntil)) glLoadedOverride = -1;
            return glLoadedOverride >= 0 ? glLoadedOverride : server;
        }

        private int CurrentGlZero()
        {
            int stored = LauncherUtil.LeafRange(stack, true);
            if (glZeroOverride > 0 && capi.ElapsedMilliseconds < glZeroUntil && stored != glZeroOverride) return glZeroOverride;
            glZeroOverride = -1;
            return stored;
        }

        private string GlSelectedType => AmmoTypes.Enabled ? GlRounds.SelectedType(stack?.Attributes) : AmmoTypes.Fmj;

        private bool HasGlReserve()
        {
            if (IsCreativeMode) return true;
            EntityPlayer e = capi.World.Player.Entity;
            return AmmoUtil.CountAmmo(e, LauncherIds.Caliber, GlSelectedType) > 0 || (GlLoaded(capi.ElapsedMilliseconds) <= 0 && AmmoUtil.CountAmmo(e, LauncherIds.Caliber) > 0);
        }

        // ================================================================== trigger

        private void HandleGlTrigger(long now, bool lmb, bool sprinting)
        {
            bool pressEdge = lmb && !triggerPrev;
            triggerPrev = lmb;
            burstLeft = 0;
            bufferedPressUntil = 0;
            if (!pressEdge) return;
            if (sprinting) { sprintCueUntil = now + 900; return; }
            if (GunStackUtil.IsBroken(stack)) { DryClick(now); return; }   // review-2026-12: a broken host gun cannot fire its M203 (the server refuses it too)
            if (glReloading || reloading || unjamming || now < nextShotMs) return;
            if (GlLoaded(now) <= 0)
            {
                DryClick(now);
                if (HasGlReserve()) TryStartGlReload(now);
                return;
            }
            FireGl(now);
            nextShotMs = now + 450;
        }

        /// <summary>The lob direction: the look tilted up by the leaf elevation for <paramref name="rangeM"/>, then the pointing error.</summary>
        private Vec3d LobAim(Vec3d look, int rangeM, double v0, double spreadDeg)
        {
            Vec3d aim = Zeroing.Tilt(look, Grenade40Flight.LeafAngle(rangeM, v0));
            return spreadDeg > 0 ? AimMath.SampleCone(aim, spreadDeg, rand) : aim;
        }

        private float LobSpread(FirearmStats s, FirearmProps p)
        {
            EntityPlayer ent = capi.World.Player.Entity;
            bool moving = ent.Controls.TriesToMove || !ent.OnGround;
            float hip = s.HipSpread * (moving ? p.MoveSpreadMult : 1f);
            float e = Ads.T * Ads.T * (3f - 2f * Ads.T);
            return GameMath.Lerp(hip, s.AdsSpread, e) + bloom;
        }

        private void FireGl(long now)
        {
            IClientPlayer plr = capi.World.Player;
            EntityPlayer ent = plr.Entity;
            string type = GlRounds.LoadedType(stack.Attributes);
            FirearmStats gs = LauncherUtil.GlStats(capi.World, type, out FirearmProps gp);
            if (gs == null) return;
            string proj = LauncherUtil.ProjectileOf(capi.World, LauncherIds.Caliber, type);
            Vec3d eye = ent.Pos.XYZ.Add(ent.LocalEyePos);
            float pitch = ent.Pos.Pitch, yaw = ent.Pos.Yaw;
            Vec3d fwd = AimMath.Forward(pitch, yaw);
            float spread = LobSpread(gs, gp);
            int zero = CurrentGlZero();

            ShotBallistics sb = proj == null ? ShotBallistics.For(gp, gs) : null;
            float[] raw;
            Vec3d glCentre = null; double glPattern = 0;   // v06r-security (SRV-2)
            if (proj != null) raw = Wire(new[] { LobAim(fwd, zero, gs.Ammo.V0 > 0 ? gs.Ammo.V0 : Grenade40Flight.DefaultV0, spread) });
            else
            {
                Vec3d aim = sb != null ? Zeroing.Tilt(fwd, Zeroing.Angle(sb.Params, sb.V0, sb.Load != null && sb.Load.IsShot ? Zeroing.PelletLauncherZeroM : zero, 0)) : fwd;   // v06r-gorebal BAL-1: pellet loads ignore the leaf
                raw = Wire(Pellets(aim, sb?.Pellets ?? Math.Max(1, gs.Pellets), spread, gp, gs, out glCentre, out glPattern));   // v06r-integration: security seeded-pattern outs + gorebal zero
            }

            int shotSeed = PredictShotSeed(ent);   // v06r-security (BAL-7)
            float[] sendDirs = SeedPattern(glCentre, glPattern, shotSeed, null, raw, out float sendPattern);   // v06r-security (SRV-2)
            int seq = NextSeq();   // no pending entry: the rifle's ammo prediction is not affected (v06r-security: windowed Seq)
            channel.SendPacket(new FirePacket { Seq = seq, OriginX = eye.X, OriginY = eye.Y, OriginZ = eye.Z, Dirs = sendDirs, Ads = Ads.T > 0.5f, HotbarSlot = slotNum, Pattern = sendPattern });
            glLoadedOverride = 0;
            glOverrideUntil = now + 1500;

            // ---------------- predicted visuals
            bool fp = plr.CameraMode == EnumCameraMode.FirstPerson;
            GunMounts m = Mounts.Get(props);
            Vec3f mp = LauncherUtil.GlMuzzleMount(m.Underbarrel, glProps) ?? m.Muzzle;
            Vec3d muzzle = GunPointWorld(m, eye, pitch, yaw, mp, fp);
            Fx.MuzzleFlash(muzzle, fwd, false, false, true);
            if (sb != null)
            {
                var dirs = new Vec3d[raw.Length / 3];
                for (int i = 0; i < dirs.Length; i++) dirs[i] = ShotBallistics.WireDir(raw[i * 3], raw[i * 3 + 1], raw[i * 3 + 2]);
                BallisticWind.Sample(capi.World, eye, out double wx, out double wz);
                CaliberClass goreCls = CaliberProfileTable.Current.For(gp.Caliber, gs.Ammo?.Type).Class;
                Ballistic.StartLocal(sb, ent.EntityId, seq, shotSeed, eye, dirs, wx, wz, gs.Ammo?.Penetrates ?? true, muzzle, goreCls);
            }
            SoundUtil.PlayGunfireAt(capi, gp.Sounds.Fire, eye.X, eye.Y, eye.Z, ModernArsenal.Audio.GunAcoustics.Curve(Server.FirearmServer.SoundRangeOf(gp, gs, sb)), 1f, true, "own");   // v052-gunfire
            poseShotMs = capi.ElapsedMilliseconds;
            Recoil.Kick(gs.RecoilPitch * 0.8f, gs.RecoilYaw * 0.8f);
            VmAnim.Kick(1.3f);
            RefreshHud();
        }

        /// <summary>M79 with an M406 loaded (FireOne hook): the lobbed grenade; ammo is predicted like any shot.</summary>
        private void FireLobbed(long now)
        {
            poseShotMs = capi.ElapsedMilliseconds;
            IClientPlayer plr = capi.World.Player;
            EntityPlayer ent = plr.Entity;
            Vec3d eye = ent.Pos.XYZ.Add(ent.LocalEyePos);
            float pitch = ent.Pos.Pitch, yaw = ent.Pos.Yaw;
            Vec3d fwd = AimMath.Forward(pitch, yaw);
            if (stats.Ammo.Type != GunStackUtil.EffectiveType(stack)) { stats = FirearmStats.Compute(stack, capi.World); statsMs = now; }
            double v0 = stats.Ammo.V0 > 0 ? stats.Ammo.V0 : Grenade40Flight.DefaultV0;
            float[] raw = Wire(new[] { LobAim(fwd, CurrentZero(Zeroing.SightOf(stack, capi.World)), v0, CurrentSpread()) });

            int seq = NextSeq();   // v06r-security (SRV-1)
            pending.Add((seq, now));
            channel.SendPacket(new FirePacket { Seq = seq, OriginX = eye.X, OriginY = eye.Y, OriginZ = eye.Z, Dirs = raw, Ads = Ads.T > 0.5f, HotbarSlot = slotNum });

            bool fp = plr.CameraMode == EnumCameraMode.FirstPerson;
            GunMounts m = Mounts.Get(props);
            Fx.MuzzleFlash(GunPointWorld(m, eye, pitch, yaw, m.Muzzle, fp), fwd, false, false, true);
            SoundUtil.PlayGunfireAt(capi, props.Sounds.Fire, eye.X, eye.Y, eye.Z, ModernArsenal.Audio.GunAcoustics.Curve(Server.FirearmServer.SoundRangeOf(props, stats, null)), 1f, true, "own");   // v052-gunfire
            float adsRecoil = Ads.T > 0.5f ? 0.8f : 1f;
            Recoil.Kick(stats.RecoilPitch * adsRecoil, stats.RecoilYaw * adsRecoil);
            VmAnim.Kick(1.4f);
            bloom = Math.Min(bloom + 0.25f, stats.HipSpread * 2f);
            RefreshHud();
        }

        /// <summary>Pellet directions: the pointing error places the centre once, the pellets scatter by the launcher's pattern (like FireOne).</summary>
        private Vec3d[] Pellets(Vec3d aim, int n, float spread, FirearmProps gp, FirearmStats gs, out Vec3d centreOut, out double patternOut)
        {
            var dirs = new Vec3d[n];
            double patternDeg = ShotPattern.HalfAngleDeg(gp.PatternInPerYd, gs.Ammo?.PatternMult ?? 1f, n);
            double pointing = spread;
            float adsW = Ads.T * Ads.T * (3f - 2f * Ads.T);
            if (patternDeg > 0) ShotPattern.Mix(adsW, spread, patternDeg, out pointing, out patternDeg);
            Vec3d centre = patternDeg > 0 ? AimMath.SampleCone(aim, pointing, rand) : null;
            for (int i = 0; i < n; i++) dirs[i] = centre != null ? ShotPattern.Sample(centre, patternDeg, rand) : AimMath.SampleCone(aim, spread, rand);
            centreOut = centre; patternOut = patternDeg;   // v06r-security (SRV-2): FireGl re-places the pellets from the shot seed
            return dirs;
        }

        private static float[] Wire(Vec3d[] dirs)
        {
            var raw = new float[dirs.Length * 3];
            for (int i = 0; i < dirs.Length; i++) { raw[i * 3] = (float)dirs[i].X; raw[i * 3 + 1] = (float)dirs[i].Y; raw[i * 3 + 2] = (float)dirs[i].Z; }
            return raw;
        }

        // ================================================================== keys

        private bool OnGlReloadKey()
        {
            TryStartGlReload(capi.ElapsedMilliseconds);
            return true;
        }

        private void TryStartGlReload(long now)
        {
            if (glReloading || reloading || unjamming || glProps == null) return;
            if (GunStackUtil.IsBroken(stack))   // review-2026-12: nor load it, same message as the rifle's own reload
            {
                if (FullText) capi.TriggerIngameError(this, "modernarsenal-broken", Lang.Get("modernarsenal:err-broken"));
                else DryClick(now);
                return;
            }
            int loaded = GlLoaded(now);
            string sel = GlSelectedType;
            bool swap = loaded > 0 && GlRounds.LoadedType(stack.Attributes) != sel && (IsCreativeMode || AmmoUtil.CountAmmo(capi.World.Player.Entity, LauncherIds.Caliber, sel) > 0);
            if (loaded > 0 && !swap) return;
            if (!HasGlReserve())
            {
                if (FullText) capi.TriggerIngameError(this, "modernarsenal-noammo", Lang.Get("modernarsenal:gl-err-noammo"));
                else DryClick(now);
                return;
            }
            float seconds = ConfigSanity.ReloadSeconds(glProps.ReloadTime, ArsenalConfig.Current.ReloadTimeMult);   // v06r-config: same 0.05 s floor as the server
            StartGlVisuals(now, seconds);
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Reload, HotbarSlot = slotNum });
        }

        private void StartGlVisuals(long now, float seconds)
        {
            glReloading = true;
            glReloadStartMs = now;
            glReloadEndMs = now + (long)(seconds * 1000);
            glReloadTimeoutMs = glReloadEndMs + 2000;
            burstLeft = 0;
            VmAnim.Play("glReload", seconds, SndGlOpen);
        }

        private bool OnGlZeroKey(int delta)
        {
            int z = LeafSight.Step(CurrentGlZero(), delta);
            glZeroOverride = z;
            glZeroUntil = capi.ElapsedMilliseconds + 3000;
            zeroShowUntil = capi.ElapsedMilliseconds + ZeroShowMs;
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Zero, Value = z, HotbarSlot = slotNum });
            var e = capi.World.Player.Entity;
            SoundUtil.PlayAt(capi.World, props.Sounds.Firemode, e.Pos.X, e.Pos.InternalY + e.LocalEyePos.Y, e.Pos.Z, null, 6f, 0.35f);
            RefreshHud();
            return true;
        }

        /// <summary>Server events of the M203's own reload (GunEventPacket.Type == "gl").</summary>
        private void OnGlEvent(GunEventPacket p, long now)
        {
            switch ((GunEvent)p.Event)
            {
                case GunEvent.ReloadStart:
                    if (!glReloading) StartGlVisuals(now, p.Duration);
                    else { glReloadEndMs = now + (long)(p.Duration * 1000); glReloadTimeoutMs = glReloadEndMs + 2000; }
                    break;
                case GunEvent.ReloadDone:
                    glReloading = false;
                    glLoadedOverride = 1;
                    glOverrideUntil = now + 1500;
                    break;
                case GunEvent.ReloadCancel:
                    if (glReloading) VmAnim.StopClip();
                    glReloading = false;
                    break;
            }
        }

        // ================================================================== HUD

        private void GlHud(long now, IClientPlayer plr)
        {
            bool creative = plr.WorldData?.CurrentGameMode == EnumGameMode.Creative;
            int loaded = GlLoaded(now);
            string sel = GlSelectedType, loadedType = GlRounds.LoadedType(stack.Attributes);
            int reserve = AmmoUtil.CountAmmo(plr.Entity, LauncherIds.Caliber, sel);
            if (reserve == 0 && loaded == 0) reserve = AmmoUtil.CountAmmo(plr.Entity, LauncherIds.Caliber);
            bool full = FullText;
            string status = "";
            if (full)
            {
                if (glReloading) status = Lang.Get("modernarsenal:hud-reloading");
                else if (now < sprintCueUntil) status = Lang.Get("modernarsenal:hud-sprint");
                else if (loaded == 0) status = creative || reserve > 0 ? Lang.Get("modernarsenal:hud-reload", HotkeyName(HotkeyReload)) : Lang.Get("modernarsenal:gl-err-noammo");
            }
            string typeText = AmmoTypes.Tag(capi.World, LauncherIds.Caliber, loaded > 0 ? loadedType : sel);
            if (loaded > 0 && sel != loadedType) typeText += "  >  " + AmmoTypes.Tag(capi.World, LauncherIds.Caliber, sel);
            hud.Set(loaded + " / " + (creative ? "∞" : reserve.ToString()), Lang.Get("modernarsenal:firemode-gl"), status, typeText);
            bool showZero = Ads.T >= 0.5f || now < zeroShowUntil;
            hud.SetZero(showZero ? Lang.Get("modernarsenal:hud-leaf", CurrentGlZero()) : "");
            double[] tint = loaded == 0 && !glReloading ? (now < dryFlashUntil && ((now / 90) & 1) == 0 ? TintFlash : TintRed) : TintWhite;
            hud.SetCues(0, 0, full ? TintWhite : tint);
            float progress = glReloading && glReloadEndMs > glReloadStartMs ? GameMath.Clamp((float)(now - glReloadStartMs) / (glReloadEndMs - glReloadStartMs), 0f, 1f) : -1f;
            hud.SetProgress(progress);
        }
    }
}
