using System;
using System.Collections.Concurrent;
using Vintagestory.API.Datastructures;
using ModernArsenal.Shared;

namespace ModernArsenal.Launchers
{
    // v06-launchers: the pure rules of the 40x46mm launchers (M79, M203). No game state: unit tested in
    // tests/ModernArsenal.Tests/LauncherTests.cs. Real numbers and sources: docs/reports/v06-launchers.md.

    /// <summary>Codes and stack attribute keys of the launchers.</summary>
    public static class LauncherIds
    {
        public const string Caliber = "40mm";
        public const string M79Id = "m79";
        /// <summary>Id used in DisabledGuns for the under-barrel launcher.</summary>
        public const string M203Id = "m203";
        public const string M79Code = "gun-m79";
        public const string M203Code = "attachment-m203";
        public const string HostGun = "m4a1";
        public const string EntityCode = "modernarsenal:grenade40";

        /// <summary>int: rounds in the M203 (0 or 1). Server-written, on the HOST gun stack.</summary>
        public const string GlLoaded = "ma:gl";
        /// <summary>string: ammo type of the round in the M203 ("fmj" = HE when absent).</summary>
        public const string GlType = "ma:gltype";
        /// <summary>string: ammo type the next M203 reload loads.</summary>
        public const string GlSelected = "ma:glstype";
        /// <summary>int: leaf (quadrant) sight range of the M203, metres.</summary>
        public const string GlZero = "ma:glzero";

        /// <summary>GunEventPacket.Type marker of the M203's own reload events (ReloadStart / ReloadDone / ReloadCancel).</summary>
        public const string GlEventTag = "gl";

        public static bool IsLauncherCaliber(string caliber) => string.Equals(caliber, Caliber, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Fire modes with an M203 fitted: the host gun's own modes, then one extra index for "gl". The stored index (ma:mode) can be stale
    /// (the launcher was removed): it wraps like FirearmProps.ModeAt, and "gl" only exists while the launcher is fitted.
    /// </summary>
    public static class GlModes
    {
        public const string Gl = "gl";

        public static int Count(int baseCount, bool hasGl) => Math.Max(1, baseCount) + (hasGl ? 1 : 0);

        public static int Wrap(int index, int baseCount, bool hasGl)
        {
            int n = Count(baseCount, hasGl);
            return ((index % n) + n) % n;
        }

        /// <summary>True when <paramref name="index"/> selects the grenade launcher.</summary>
        public static bool IsGl(int index, int baseCount, bool hasGl) => hasGl && Wrap(index, baseCount, true) == Math.Max(1, baseCount);

        /// <summary>The mode name ("auto", "burst", "semi" ... or "gl").</summary>
        public static string ModeAt(string[] modes, int index, bool hasGl)
        {
            int baseCount = modes?.Length ?? 0;
            if (IsGl(index, baseCount, hasGl)) return Gl;
            if (baseCount == 0) return "semi";
            int i = ((index % baseCount) + baseCount) % baseCount;
            return modes[i];
        }

        /// <summary>The fire-mode key: the next index after <paramref name="index"/> (wrapping through "gl" when fitted).</summary>
        public static int Next(int index, int baseCount, bool hasGl) => (Wrap(index, baseCount, hasGl) + 1) % Count(baseCount, hasGl);

        /// <summary>Server check of a requested mode index.</summary>
        public static bool ValidRequest(int value, int baseCount, bool hasGl) => value >= 0 && value < Count(baseCount, hasGl);

        /// <summary>v06r-security (SYS-4): the fire mode after an attachment change. Taking the launcher off resets the gun to its first
        /// (default) mode, whatever was selected; anything else keeps the mode.</summary>
        public static int ModeAfterGlChange(int index, bool hadGl, bool hasGl) => hadGl && !hasGl ? 0 : index;
    }

    /// <summary>
    /// The M203's own round, kept on the host gun stack (separate from the rifle's magazine, kept across mode switches and slot changes).
    /// Works on any tree attribute (the stack's Attributes); only the server writes it.
    /// </summary>
    public static class GlRounds
    {
        public static int Loaded(ITreeAttribute a) => Math.Max(0, Math.Min(1, a?.GetInt(LauncherIds.GlLoaded, 0) ?? 0));

        public static string LoadedType(ITreeAttribute a) => AmmoTypes.Normalize(a?.GetString(LauncherIds.GlType, null));

        public static string SelectedType(ITreeAttribute a) => AmmoTypes.Normalize(a?.GetString(LauncherIds.GlSelected, null));

        public static void SetSelected(ITreeAttribute a, string type)
        {
            if (a == null) return;
            type = AmmoTypes.Normalize(type);
            if (type == AmmoTypes.Fmj) a.RemoveAttribute(LauncherIds.GlSelected); else a.SetString(LauncherIds.GlSelected, type);
        }

        /// <summary>Loads one round of <paramref name="type"/>. False (nothing changes) when a round is already in.</summary>
        public static bool Load(ITreeAttribute a, string type)
        {
            if (a == null || Loaded(a) > 0) return false;
            type = AmmoTypes.Normalize(type);
            a.SetInt(LauncherIds.GlLoaded, 1);
            if (type == AmmoTypes.Fmj) a.RemoveAttribute(LauncherIds.GlType); else a.SetString(LauncherIds.GlType, type);
            return true;
        }

        /// <summary>Takes the loaded round out (a shot, a swap, the bench): its type, or null when empty. Clears the loaded keys.</summary>
        public static string Take(ITreeAttribute a)
        {
            if (Loaded(a) <= 0) return null;
            string t = LoadedType(a);
            a.RemoveAttribute(LauncherIds.GlLoaded);
            a.RemoveAttribute(LauncherIds.GlType);
            return t;
        }

        /// <summary>A reload with another type than the loaded one swaps the round (the old one goes back to the inventory).</summary>
        public static bool WantsSwap(ITreeAttribute a, string target) => Loaded(a) > 0 && LoadedType(a) != AmmoTypes.Normalize(target);
    }

    /// <summary>The M550/M551-style fuze: it arms only after the grenade has flown a random distance in [min, max] (M406: 14-27 m).</summary>
    public static class Arming
    {
        /// <summary>Deterministic per round (seed = shooter id ^ shot sequence), uniform in [min, max].</summary>
        public static double ArmDistance(long seed, double min, double max)
        {
            if (max < min) { double t = min; min = max; max = t; }
            ulong h = (ulong)seed * 0x9E3779B97F4A7C15UL;
            h ^= h >> 31; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 27;
            double u = (h >> 11) * (1.0 / (1UL << 53));
            return min + (max - min) * u;
        }

        public static bool IsArmed(double travelledM, double armDistanceM) => travelledM >= armDistanceM;
    }

    /// <summary>v052-dud: the "why did it not explode" hint is shown once per player per server session (the set holds the uids already told).</summary>
    public static class DudHint
    {
        /// <summary>True the first time for this uid (and records it); never for a missing uid.</summary>
        public static bool ShouldShow(System.Collections.Generic.ISet<string> told, string uid) => !string.IsNullOrEmpty(uid) && told.Add(uid);
    }

    /// <summary>One flight state, SI units (1 block = 1 m).</summary>
    public struct Grenade40State
    {
        public double X, Y, Z, Vx, Vy, Vz;
        /// <summary>Path length flown so far (m): the fuze arms on this.</summary>
        public double Travelled;
        public double Speed => Math.Sqrt(Vx * Vx + Vy * Vy + Vz * Vz);
    }

    /// <summary>
    /// Flight of a 40 mm grenade: real gravity and quadratic drag a = -k |v| v, integrated in fixed 1/60 s steps (the entity and the
    /// leaf-sight solver use the same step, so the sight and the flight agree). k is fitted (no public drag data): Cd 0.32 on a 40 mm,
    /// 0.23 kg round gives k = 0.00107 /m and the published 400 m maximum range at 76 m/s (about 42 degrees, 9.5 s).
    /// </summary>
    public static class Grenade40Flight
    {
        public const double Gravity = 9.81;
        public const double DefaultDragK = 0.00107;
        public const double DefaultV0 = 76.0;
        public const double Step = 1.0 / 60.0;
        /// <summary>Simulation horizon (s) for the solver and the entity's lifetime.</summary>
        public const double MaxTime = 20.0;

        public static void StepOnce(ref Grenade40State s, double k, double dt)
        {
            double v = s.Speed;
            s.Vx -= k * v * s.Vx * dt;
            s.Vy -= (Gravity + k * v * s.Vy) * dt;
            s.Vz -= k * v * s.Vz * dt;
            double dx = s.Vx * dt, dy = s.Vy * dt, dz = s.Vz * dt;
            s.X += dx; s.Y += dy; s.Z += dz;
            s.Travelled += Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>Horizontal distance (m) at which a shot at <paramref name="angleRad"/> above level comes back down to the launch height; NaN if never.</summary>
        public static double LandingRange(double v0, double k, double angleRad)
        {
            var s = new Grenade40State { Vx = v0 * Math.Cos(angleRad), Vy = v0 * Math.Sin(angleRad) };
            int n = (int)(MaxTime / Step);
            for (int i = 0; i < n; i++)
            {
                double px = s.X, py = s.Y;
                StepOnce(ref s, k, Step);
                if (s.Y < 0 && s.Vy < 0 && i > 0)
                {
                    double t = py / (py - s.Y);
                    return px + (s.X - px) * t;
                }
            }
            return double.NaN;
        }

        /// <summary>The greatest range and its elevation (coarse search, then refined).</summary>
        public static double MaxRange(double v0, double k, out double bestAngleRad)
        {
            double best = 0; bestAngleRad = Math.PI / 4;
            for (double a = 0.2; a <= 1.2; a += 0.01)
            {
                double r = LandingRange(v0, k, a);
                if (r > best) { best = r; bestAngleRad = a; }
            }
            return best;
        }

        private static readonly ConcurrentDictionary<(int, long, long), double> angleCache = new ConcurrentDictionary<(int, long, long), double>();

        /// <summary>
        /// Leaf-sight elevation (radians above the sight line, low-angle solution) that lands the grenade at <paramref name="rangeM"/> on level
        /// ground. Beyond the maximum range: the elevation of the maximum range. Cached.
        /// </summary>
        public static double LeafAngle(double rangeM, double v0 = DefaultV0, double k = DefaultDragK)
        {
            if (rangeM <= 0 || v0 <= 1) return 0;
            var key = ((int)Math.Round(rangeM), (long)Math.Round(v0 * 100), (long)Math.Round(k * 1e7));
            if (angleCache.TryGetValue(key, out double hit)) return hit;
            double max = MaxRange(v0, k, out double maxAngle);
            double result;
            if (rangeM >= max) result = maxAngle;
            else
            {
                double lo = 0.0, hi = maxAngle;
                for (int i = 0; i < 40; i++)
                {
                    double mid = (lo + hi) * 0.5;
                    double r = LandingRange(v0, k, mid);
                    if (double.IsNaN(r) || r < rangeM) lo = mid; else hi = mid;
                }
                result = (lo + hi) * 0.5;
            }
            if (angleCache.Count > 512) angleCache.Clear();
            angleCache[key] = result;
            return result;
        }
    }

    /// <summary>The folding leaf sight of the M79 (and the M203's quadrant sight): selectable ranges, picked with the zero keys.</summary>
    public static class LeafSight
    {
        public const int Min = 50, Max = 350, StepM = 25, Default = 100;

        private static int[] ranges;

        public static int[] Ranges
        {
            get
            {
                if (ranges != null) return ranges;
                int n = (Max - Min) / StepM + 1;
                var r = new int[n];
                for (int i = 0; i < n; i++) r[i] = Min + i * StepM;
                return ranges = r;
            }
        }

        public static int Resolve(int stored) => Array.IndexOf(Ranges, stored) >= 0 ? stored : Default;

        public static int Step(int current, int delta)
        {
            int i = Array.IndexOf(Ranges, Resolve(current));
            i = Math.Max(0, Math.Min(Ranges.Length - 1, i + Math.Sign(delta)));
            return Ranges[i];
        }
    }
}
