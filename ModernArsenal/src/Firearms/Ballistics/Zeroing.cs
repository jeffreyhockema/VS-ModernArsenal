using System;
using System.Collections.Concurrent;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>The sight of a gun as mounted: zero distance(s) and the height of the sight line above the bore.</summary>
    public sealed class SightInfo
    {
        /// <summary>"irons" | "reddot" | "acog" | "scope"</summary>
        public string Kind = "irons";
        public int DefaultZero = 100;
        /// <summary>Selectable zeros (m); one entry = fixed.</summary>
        public int[] Zeros = { 100 };
        /// <summary>Sight line above the bore axis (m).</summary>
        public double HeightM = 0.065;

        public bool Adjustable => Zeros.Length > 1;

        /// <summary><paramref name="stored"/> when it is one of the zeros, else the default.</summary>
        public int Resolve(int stored) => Array.IndexOf(Zeros, stored) >= 0 ? stored : DefaultZero;

        /// <summary>Next zero up (+1) or down (-1), clamped.</summary>
        public int Step(int current, int delta)
        {
            int i = Array.IndexOf(Zeros, Resolve(current));
            i = Math.Max(0, Math.Min(Zeros.Length - 1, i + Math.Sign(delta)));
            return Zeros[i];
        }
    }

    /// <summary>
    /// Zeroing: the bore is tilted up against the sight line so the trajectory crosses the line of sight at the zero distance
    /// (flat-ground zero, as a real rifle is zeroed; shooting steeply up or down then hits high, like the rifleman's rule says).
    /// The sight line is the camera ray (the ADS pose puts the sight on the crosshair); the bullet starts <see cref="SightInfo.HeightM"/>
    /// below it. Client side only: the client sends the final directions, the server simulates them.
    /// </summary>
    public static class Zeroing
    {
        /// <summary>Stack attribute with the chosen zero (m) of an adjustable optic.</summary>
        public const string StackAttr = "ma:zero";

        /// <summary>The sight of a gun stack as mounted (its optic attachment, else iron sights / the integral scope).</summary>
        public static SightInfo SightOf(ItemStack gun, IWorldAccessor world)
        {
            FirearmProps props = FirearmProps.FromStack(gun);
            string optic = null;
            if (gun != null && world != null && props.HasAttachmentSlot(ArsenalAttr.SlotOptic))
            {
                string path = AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotOptic, world)?.Collectible?.Code?.Path;
                if (path != null && path.StartsWith(ArsenalIds.AttachmentCodePrefix)) optic = path.Substring(ArsenalIds.AttachmentCodePrefix.Length);
            }
            return For(props, optic);
        }

        /// <summary>The zero in use: the stack's stored zero when the sight offers it, else the sight's default.</summary>
        public static int ZeroOf(ItemStack gun, SightInfo sight)
            => sight.Resolve(gun?.Attributes?.GetInt(StackAttr, sight.DefaultZero) ?? sight.DefaultZero);

        /// <summary>v06r-gorebal BAL-1: a launcher firing a pellet load (M576 buckshot) ignores the leaf (it is the HE lob's range) and is zeroed here, like shotgun irons.</summary>
        public const int PelletLauncherZeroM = 25;

        /// <summary>The zero a shot is aimed with: the fixed pellet zero for a launcher firing a pellet load, else the selected one.</summary>
        public static int ShotZero(bool launcher, bool pelletLoad, int selected) => launcher && pelletLoad ? PelletLauncherZeroM : selected;

        public static readonly int[] ScopeZeros = { 100, 200, 300, 400, 500, 600 };
        public static readonly int[] ScopeZeros50 = { 100, 200, 300, 400, 500, 600, 700, 800, 900, 1000 };
        public static readonly int[] AcogZeros = { 100, 200, 300, 400, 500, 600 };

        /// <summary>
        /// Sight of a gun with the optic <paramref name="optic"/> ("reddot", "acog", "scope" or null for none). Iron sights: 100 m (pistols
        /// and shotguns 25 m); red dot 50 m; ACOG 100-600 m; scopes (attachment and the integral sniper scopes) 100-600 m, .50 BMG 100-1000 m.
        /// </summary>
        public static SightInfo For(FirearmProps gun, string optic)
        {
            string cat = gun?.Category ?? "rifle";
            // v06-launchers: the M79 leaf sight, 50-350 m (the trajectory model of the lobbed round: Launchers/LauncherRules.cs)
            if (gun != null && Launchers.LauncherIds.IsLauncherCaliber(gun.Caliber))
                return new SightInfo { Kind = "leaf", Zeros = Launchers.LeafSight.Ranges, DefaultZero = Launchers.LeafSight.Default, HeightM = 0.0 };
            if (gun != null && gun.IntegralScope)
            {
                bool fifty = gun.Caliber == "50bmg";
                return new SightInfo { Kind = "scope", Zeros = fifty ? ScopeZeros50 : ScopeZeros, DefaultZero = 100, HeightM = fifty ? 0.065 : 0.045 };
            }
            switch (optic)
            {
                case "scope": return new SightInfo { Kind = "scope", Zeros = ScopeZeros, DefaultZero = 100, HeightM = 0.065 };
                case "acog": return new SightInfo { Kind = "acog", Zeros = AcogZeros, DefaultZero = 100, HeightM = 0.07 };
                case "reddot": return new SightInfo { Kind = "reddot", Zeros = new[] { 50 }, DefaultZero = 50, HeightM = cat == "shotgun" || cat == "smg" ? 0.05 : 0.066 };
            }
            switch (cat)
            {
                case "pistol": return new SightInfo { Zeros = new[] { 25 }, DefaultZero = 25, HeightM = 0.018 };
                case "shotgun": return new SightInfo { Zeros = new[] { 25 }, DefaultZero = 25, HeightM = 0.012 };
                case "smg": return new SightInfo { Zeros = new[] { 100 }, DefaultZero = 100, HeightM = 0.045 };
                case "launcher": return new SightInfo { Zeros = new[] { 100 }, DefaultZero = 100, HeightM = 0.0 };
                default: return new SightInfo { Zeros = new[] { 100 }, DefaultZero = 100, HeightM = cat == "rifle" ? 0.065 : 0.06 };
            }
        }

        private static readonly ConcurrentDictionary<(double, DragModel, long, int, long), double> cache = new ConcurrentDictionary<(double, DragModel, long, int, long), double>();

        /// <summary>
        /// Bore elevation (radians, positive = up) that makes a level shot from <paramref name="sightHeightM"/> below the sight line
        /// cross it at <paramref name="zeroM"/> (the far crossing). No wind. Cached.
        /// </summary>
        public static double Angle(FlightParams prm, double v0, double zeroM, double sightHeightM)
        {
            if (prm == null || v0 <= 1 || zeroM <= 0) return 0;
            var key = (prm.K, prm.Model, (long)Math.Round(v0 * 10), (int)zeroM, (long)Math.Round(sightHeightM * 10000));
            if (cache.TryGetValue(key, out double hit)) return hit;
            FlightParams still = prm.WithWind(0, 0, 0);
            double lo = -0.01, hi = 0.15;
            for (int i = 0; i < 48; i++)
            {
                double mid = (lo + hi) * 0.5;
                double y = HeightAt(still, v0, mid, zeroM, sightHeightM);
                if (double.IsNaN(y) || y < 0) lo = mid; else hi = mid;
            }
            double a = (lo + hi) * 0.5;
            if (cache.Count > 4096) cache.Clear();
            cache[key] = a;
            return a;
        }

        /// <summary>Height (m) of the bullet against the level sight line at horizontal distance <paramref name="x"/>; NaN if it never gets there.</summary>
        public static double HeightAt(FlightParams prm, double v0, double angle, double x, double sightHeightM)
        {
            var s = new BulletState { Y = -sightHeightM, Vx = v0 * Math.Cos(angle), Vy = v0 * Math.Sin(angle) };
            double px = 0, py = s.Y;
            int n = (int)(Flight.MaxTime / BallisticSim.Step);
            for (int i = 0; i < n; i++)
            {
                px = s.X; py = s.Y;
                BallisticSim.StepOnce(ref s, prm);
                if (s.X >= x)
                {
                    double t = (x - px) / (s.X - px);
                    return py + (s.Y - py) * t;
                }
                if (s.Speed < Flight.MinSpeed) break;
            }
            return double.NaN;
        }

        /// <summary><paramref name="look"/> tilted up by <paramref name="angle"/> radians about its own horizontal right axis.</summary>
        public static Vec3d Tilt(Vec3d look, double angle)
        {
            if (Math.Abs(angle) < 1e-12) return look.Clone();
            AimMath.Basis(look, out _, out Vec3d up);
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return AimMath.Normalized(new Vec3d(look.X * c + up.X * s, look.Y * c + up.Y * s, look.Z * c + up.Z * s));
        }

        /// <summary>The bullet's start: <paramref name="heightM"/> below the eye, along the look direction's up vector.</summary>
        public static Vec3d BoreOrigin(Vec3d eye, Vec3d look, double heightM)
        {
            if (heightM <= 0) return eye.Clone();
            AimMath.Basis(look, out _, out Vec3d up);
            return new Vec3d(eye.X - up.X * heightM, eye.Y - up.Y * heightM, eye.Z - up.Z * heightM);
        }
    }
}
