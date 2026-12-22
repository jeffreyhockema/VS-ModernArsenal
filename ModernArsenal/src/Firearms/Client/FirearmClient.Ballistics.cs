using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>Realistic ballistics on the client: zeroed aim, the predicted flight, and the zero keys / HUD of adjustable optics.</summary>
    public partial class FirearmClient
    {
        public const string HotkeyZeroUp = "modernarsenal-zeroup";
        public const string HotkeyZeroDown = "modernarsenal-zerodown";

        /// <summary>Simulated bullets (local prediction and other players' shots).</summary>
        public ClientBallistics Ballistic { get; }

        // zero chosen with the keys, until the stack sync carries it
        private int zeroOverride = -1;
        private long zeroOverrideUntil;
        /// <summary>A zero key press shows the zero for a moment even at the hip.</summary>
        private long zeroShowUntil;
        public const int ZeroShowMs = 1500;

        private void RegisterZeroKeys()
        {
            // PageUp / PageDown are unbound in vanilla 1.22; rebindable in Settings > Controls
            capi.Input.RegisterHotKey(HotkeyZeroUp, Lang.Get("modernarsenal:hotkey-zeroup"), GlKeys.PageUp, HotkeyType.CharacterControls);
            capi.Input.RegisterHotKey(HotkeyZeroDown, Lang.Get("modernarsenal:hotkey-zerodown"), GlKeys.PageDown, HotkeyType.CharacterControls);
            capi.Input.SetHotKeyHandler(HotkeyZeroUp, k => GuardKey(c => OnZeroKey(+1, c), k));
            capi.Input.SetHotKeyHandler(HotkeyZeroDown, k => GuardKey(c => OnZeroKey(-1, c), k));
        }

        /// <summary>Zero in use for the held gun (the keys' pending choice wins until the server's stack sync arrives).</summary>
        private int CurrentZero(SightInfo sight)
        {
            int stored = Zeroing.ZeroOf(stack, sight);
            if (zeroOverride > 0 && capi.ElapsedMilliseconds < zeroOverrideUntil && stored != zeroOverride && Array.IndexOf(sight.Zeros, zeroOverride) >= 0)
                return zeroOverride;
            zeroOverride = -1;
            return stored;
        }

        private bool OnZeroKey(int delta, KeyCombination comb)
        {
            if (props == null || stack == null || !CanUseGunKeys()) return false;
            // review-2026-12: holding the key scrolls through the zeros (like clicking a turret), but at most every ZeroRepeatMs (not at the
            // ~30 Hz keyboard repeat, one packet each)
            if (GlModeActive(capi.ElapsedMilliseconds)) return !KeyActs(comb, ZeroRepeatMs) || OnGlZeroKey(delta);   // v06-launchers: the M203 leaf range
            bool lobbing = Launchers.LauncherIds.IsLauncherCaliber(props.Caliber);   // v06-launchers: grenades always fly ballistically
            if (!ArsenalConfig.Current.RealisticBallistics && !lobbing) return false;   // hitscan mode has no drop: nothing to zero (v0.500)
            SightInfo sight = Zeroing.SightOf(stack, capi.World);
            if (!sight.Adjustable) return false;   // let the key through: nothing to adjust
            if (!KeyActs(comb, ZeroRepeatMs)) return true;
            int z = sight.Step(CurrentZero(sight), delta);
            zeroOverride = z;
            zeroOverrideUntil = capi.ElapsedMilliseconds + 3000;
            zeroShowUntil = capi.ElapsedMilliseconds + ZeroShowMs;
            channel.SendPacket(new GunActionPacket { Action = (int)GunAction.Zero, Value = z, HotbarSlot = slotNum });
            var e = capi.World.Player.Entity;
            SoundUtil.PlayAt(capi.World, props.Sounds.Firemode, e.Pos.X, e.Pos.InternalY + e.LocalEyePos.Y, e.Pos.Z, null, 6f, 0.35f);
            RefreshHud();
            return true;
        }

        /// <summary>HUD: the zero ("300 m") while aiming with an adjustable optic (and for a moment after a zero key press), else empty.</summary>
        private string ZeroHudText()
        {
            bool shown = Ads.T >= 0.5f || capi.ElapsedMilliseconds < zeroShowUntil;
            if (props == null || stack == null || !shown) return "";
            bool leaf = Launchers.LauncherIds.IsLauncherCaliber(props.Caliber);   // v06-launchers: the M79 leaf sight (also in hitscan mode)
            if (!ArsenalConfig.Current.RealisticBallistics && !leaf) return "";
            SightInfo sight = Zeroing.SightOf(stack, capi.World);
            return sight.Adjustable ? Lang.Get(leaf ? "modernarsenal:hud-leaf" : "modernarsenal:hud-zero", CurrentZero(sight)) : "";
        }

        /// <summary>Bore origin (sight height below the eye) and the zeroed aim direction for this shot.</summary>
        private void BallisticAim(ShotBallistics sb, Vec3d eye, Vec3d look, out Vec3d origin, out Vec3d aim)
        {
            SightInfo sight = Zeroing.SightOf(stack, capi.World);
            int zero = Zeroing.ShotZero(Launchers.LauncherIds.IsLauncherCaliber(props.Caliber), sb.Load != null && sb.Load.IsShot, CurrentZero(sight));   // v06r-gorebal BAL-1
            double angle = Zeroing.Angle(sb.Params, sb.V0, zero, sight.HeightM);
            aim = Zeroing.Tilt(look, angle);
            origin = Zeroing.BoreOrigin(eye, look, sight.HeightM);
            // the server rejects origins inside blocks: keep the eye when the bore point is in a wall
            if (!Explosives.Explosion.HasLineOfSight(capi.World, eye, origin)) origin = eye.Clone();
        }

        /// <summary>The local prediction of a simulated shot: exactly the server's inputs (wire directions, seed, v0), the local wind.</summary>
        private void StartBallistic(ShotBallistics sb, EntityPlayer ent, int seq, int seed, Vec3d origin, float[] raw, Vec3d muzzle)
        {
            int n = raw.Length / 3;
            var dirs = new Vec3d[n];
            for (int i = 0; i < n; i++) dirs[i] = ShotBallistics.WireDir(raw[i * 3], raw[i * 3 + 1], raw[i * 3 + 2]);
            BallisticWind.Sample(capi.World, origin, out double wx, out double wz);
            CaliberClass goreCls = CaliberProfileTable.Current.For(props.Caliber, stats.Ammo?.Type).Class;
            Ballistic.StartLocal(sb, ent.EntityId, seq, seed, origin, dirs, wx, wz, stats.Ammo?.Penetrates ?? true, muzzle, goreCls);   // v06r-security: predicted server seed
        }
    }
}
