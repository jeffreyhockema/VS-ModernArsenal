using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Ballistics;

namespace ModernArsenal.Shared
{
    /// <summary>One row of <see cref="Ballistics.Simulate"/>: range (m, horizontal), height against the sight line (m, negative =
    /// below the point of aim), velocity (m/s), energy (J), time of flight (s), wind drift (m, + = with the wind).</summary>
    public struct TrajectoryPoint
    {
        public double Range, Height, Velocity, Energy, Time, Drift;
    }

    /// <summary>
    /// PUBLIC BALLISTICS API (both sides, usable from tooltips, the handbook and other modules). Reads
    /// <c>assets/modernarsenal/config/ballistics/loads.json</c> once at start (<see cref="Load"/>).
    /// Lives in ModernArsenal.Shared; from inside the ModernArsenal.Firearms namespaces write <c>Shared.Ballistics</c> (the namespace
    /// ModernArsenal.Firearms.Ballistics would otherwise win the name lookup).
    /// </summary>
    public static class Ballistics
    {
        public const string AssetPath = "config/ballistics/loads.json";
        /// <summary>Damage exponent k of <c>(E_impact / E_ref)^k</c>.</summary>
        public const double DamageExponent = 0.6;
        /// <summary>Upper cap of the energy factor (hot loads from long barrels).</summary>
        public const double MaxEnergyFactor = 1.25;
        /// <summary>Muzzle velocity gain of a suppressor (gas held behind the bullet a little longer): +1.5 %.</summary>
        public const double SuppressorGain = 0.015;
        /// <summary>Below this muzzle velocity (m/s) a load is subsonic (no crack; suppressed it is very quiet).</summary>
        public const double SubsonicLimit = 330;

        public static LoadTable Table { get; private set; } = LoadTable.Empty;

        /// <summary>Loads (or reloads) loads.json; problems are logged as warnings, never thrown.</summary>
        public static LoadTable Load(ICoreAPI api)
        {
            LoadTable t = LoadTable.Empty;
            try
            {
                IAsset a = api.Assets.TryGet(new AssetLocation(ArsenalIds.ModId, AssetPath));
                if (a == null) api.Logger.Warning("[ModernArsenal] {0} is missing: guns fall back to hitscan", AssetPath);
                else
                {
                    t = LoadTable.Parse(a.ToText());
                    foreach (string p in t.Problems) api.Logger.Warning("[ModernArsenal] {0}: {1}", AssetPath, p);
                }
            }
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] {0} could not be loaded: {1}", AssetPath, e.Message); }
            Table = t;
            return t;
        }

        /// <summary>Replaces the table (unit tests, hot reload).</summary>
        public static void SetTable(LoadTable t) => Table = t ?? LoadTable.Empty;

        /// <summary>Item code of a caliber / ammo type: "ammo-556" (standard round), "ammo-556-ap".</summary>
        public static string AmmoCode(string caliber, string type)
            => string.IsNullOrEmpty(type) || type == AmmoTypes.Fmj ? "ammo-" + caliber : "ammo-" + caliber + "-" + type;

        /// <summary>The load of an ammo item code ("ammo-9mm", "modernarsenal:ammo-9mm-hp"); null when unknown.</summary>
        public static BallisticLoad GetLoad(string code) => Table.Get(code);

        public static BallisticLoad GetLoad(string caliber, string type)
            => Table.Get(AmmoCode(caliber, type?.ToLowerInvariant())) ?? Table.Get(AmmoCode(caliber, AmmoTypes.Normalize(type)));

        /// <summary>The caliber's standard load (calibers[cal].standardLoad, else "ammo-&lt;cal&gt;").</summary>
        public static BallisticLoad StandardLoad(string caliber) => Table.Standard(caliber);

        public static BallisticAtmosphere Atmosphere => Table.Atmosphere;

        /// <summary>
        /// Muzzle velocity (m/s) of <paramref name="load"/> from <paramref name="gun"/>: <c>refVelocity + velPerMm * (barrelMm -
        /// refBarrelMm)</c>, clamped to 0.6..1.4 x refVelocity, then +1.5 % with a suppressor. A gun without barrelMm gets refVelocity.
        /// </summary>
        public static double MuzzleVelocity(FirearmProps gun, BallisticLoad load, bool suppressed)
            => MuzzleVelocity(gun?.BarrelMm ?? 0, load, suppressed);

        public static double MuzzleVelocity(double barrelMm, BallisticLoad load, bool suppressed)
        {
            if (load == null) return 0;
            double v = load.RefVelocity;
            if (barrelMm > 0 && load.RefBarrelMm > 0) v += load.VelPerMm * (barrelMm - load.RefBarrelMm);
            v = Math.Max(load.RefVelocity * 0.6, Math.Min(load.RefVelocity * 1.4, v));
            if (suppressed) v *= 1 + SuppressorGain;
            return v;
        }

        /// <summary>E_ref of the damage formula: muzzle energy of ONE projectile of the gun's standard load from this gun (unsuppressed).</summary>
        public static double ReferenceEnergy(FirearmProps gun, BallisticLoad load)
        {
            if (load == null) return 0;
            BallisticLoad std = StandardLoad(gun?.Caliber ?? load.Caliber) ?? load;
            return std.Energy(MuzzleVelocity(gun, std, false));
        }

        /// <summary>
        /// Damage of one projectile at the muzzle, as a multiple of the gun's damage number:
        /// <list type="bullet">
        /// <item>bullets: <c>(E_muzzle / E_ref)^k</c> (capped), the contract formula; the standard load gives exactly 1;</item>
        /// <item>shotguns (the standard load is shot): the gun's damage x its JSON pellet count is today's damage of a full standard shell,
        /// and every projectile of any load gets its ENERGY SHARE of it: <c>pellets_gun x E_projectile / (E_pellet_std x pellets_std)</c>.
        /// A full 00 pattern (9 pellets) therefore equals today's 8 x 3.5; #4 buck spreads a little more energy over 27 light pellets;
        /// a slug carries the energy of a whole shell in one piece.</item>
        /// </list>
        /// </summary>
        public static double MuzzleDamageScale(FirearmProps gun, BallisticLoad load, double v0)
        {
            if (load == null) return 1;
            BallisticLoad std = StandardLoad(gun?.Caliber ?? load.Caliber) ?? load;
            double eStd = std.Energy(MuzzleVelocity(gun, std, false));
            double e = load.Energy(v0);
            if (std.IsShot)
            {
                double shell = eStd * Math.Max(1, std.Pellets);
                return shell > 0 ? Math.Max(1, gun?.Pellets ?? 1) * e / shell : 1;
            }
            return EnergyFactor(e, eStd);
        }

        /// <summary>
        /// Terminal effect of the bullet construction (the old per-type HP / AP multipliers moved here): hollow points 1.25, match OTM
        /// 1.1, incendiary 1.1, AP 0.85, API 0.95, slug 0.7 (keeps today's slug balance against a full buckshot pattern), else 1.
        /// </summary>
        public static double ConstructionMult(string construction)
        {
            switch (construction)
            {
                case "hp": return 1.25;
                case "match": return 1.1;
                case "inc": return 1.1;
                case "ap": return 0.85;
                case "apinc": return 0.95;
                case "slug": return 0.7;
                default: return 1.0;
            }
        }

        /// <summary><c>(E_impact / E_muzzle)^k</c> (0..1): the energy a projectile kept since the muzzle, as a damage factor.</summary>
        public static double Retained(double impactJ, double muzzleJ)
        {
            if (!(muzzleJ > 0)) return 1;
            if (!(impactJ > 0)) return 0;
            double r = impactJ / muzzleJ;
            return r >= 1 ? 1 : Math.Pow(r, DamageExponent);
        }

        /// <summary><c>clamp((E_impact / E_ref)^k, 0, 1.25)</c>.</summary>
        public static double EnergyFactor(double impactJ, double refJ)
        {
            if (!(refJ > 0) || !(impactJ > 0)) return refJ > 0 ? 0 : 1;
            double f = Math.Pow(impactJ / refJ, DamageExponent);
            return f > MaxEnergyFactor ? MaxEnergyFactor : f;
        }

        /// <summary>Flight constants of a load in the table's atmosphere (no wind).</summary>
        public static FlightParams Params(BallisticLoad load) => FlightParams.For(load, Table.Atmosphere);

        public static bool IsSubsonic(double v0) => v0 < SubsonicLimit;

        /// <summary>
        /// Trajectory table of a load: height against the sight line (zeroed at <paramref name="zeroM"/> with the sight
        /// <paramref name="sightHeightM"/> above the bore), velocity, energy, time and drift in a full-value crosswind of
        /// <paramref name="crossWindMs"/>, at each of <paramref name="ranges"/> (m, ascending). Rows the bullet never reaches are omitted.
        /// </summary>
        public static TrajectoryPoint[] Simulate(BallisticLoad load, double v0, double[] ranges, double zeroM = 100, double sightHeightM = 0.05, double crossWindMs = 0)
        {
            if (load == null || ranges == null || ranges.Length == 0 || v0 <= 1) return Array.Empty<TrajectoryPoint>();
            FlightParams prm = Params(load);
            double angle = zeroM > 0 ? Zeroing.Angle(prm, v0, zeroM, sightHeightM) : 0;
            FlightParams fly = crossWindMs != 0 ? prm.WithWind(0, 0, crossWindMs) : prm;
            var s = new BulletState { Y = -sightHeightM, Vx = v0 * Math.Cos(angle), Vy = v0 * Math.Sin(angle) };
            var rows = new List<TrajectoryPoint>(ranges.Length);
            int next = 0;
            int n = (int)(Flight.MaxTime / BallisticSim.Step);
            for (int i = 0; i < n && next < ranges.Length; i++)
            {
                BulletState p = s;
                BallisticSim.StepOnce(ref s, fly);
                while (next < ranges.Length && s.X >= ranges[next])
                {
                    double t = (ranges[next] - p.X) / (s.X - p.X);
                    double vx = p.Vx + (s.Vx - p.Vx) * t, vy = p.Vy + (s.Vy - p.Vy) * t, vz = p.Vz + (s.Vz - p.Vz) * t;
                    double v = Math.Sqrt(vx * vx + vy * vy + vz * vz);
                    rows.Add(new TrajectoryPoint
                    {
                        Range = ranges[next],
                        Height = p.Y + (s.Y - p.Y) * t,
                        Velocity = v,
                        Energy = load.Energy(v),
                        Time = p.T + (s.T - p.T) * t,
                        Drift = p.Z + (s.Z - p.Z) * t,
                    });
                    next++;
                }
                if (s.Speed < Flight.MinSpeed) break;
            }
            return rows.ToArray();
        }

        /// <summary>Tooltip line "124 gr FMJ · 360 m/s" (empty when the load is unknown).</summary>
        public static string LoadLine(BallisticLoad load, double v0)
        {
            if (load == null) return "";
            string name = string.IsNullOrEmpty(load.Name) ? load.Code : load.Name;
            return name + " · " + Math.Round(v0).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m/s";
        }
    }
}

namespace ModernArsenal.Shared
{
    /// <summary>Values of the server config BallisticsMode.</summary>
    public static class BallisticsModes
    {
        public const string Realistic = "realistic";
        public const string Hitscan = "hitscan";

        /// <summary>"Hitscan" / "HITSCAN" -> "hitscan"; anything else (null, typos) -> "realistic".</summary>
        public static string Normalize(string mode)
            => mode != null && mode.Trim().Equals(Hitscan, System.StringComparison.OrdinalIgnoreCase) ? Hitscan : Realistic;

        /// <summary>Parses a command argument: null when it is neither mode.</summary>
        public static string Parse(string mode)
        {
            if (mode == null) return null;
            string m = mode.Trim().ToLowerInvariant();
            return m == Realistic || m == Hitscan ? m : null;
        }
    }
}
