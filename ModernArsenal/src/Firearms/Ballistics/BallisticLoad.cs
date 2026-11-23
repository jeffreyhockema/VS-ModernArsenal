using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// One real load (a row of <c>config/ballistics/loads.json</c>, see docs/reports/v05-ballistics.md for the schema). Units: SI plus
    /// grains for bullet mass. Immutable after parsing. Shot loads (buckshot) describe ONE pellet through the pellet* fields.
    /// </summary>
    public sealed class BallisticLoad
    {
        public const double GrainKg = 0.06479891e-3;

        /// <summary>Ammo item code without domain ("ammo-9mm", "ammo-556-ap").</summary>
        public string Code = "";
        public string Caliber = "";
        /// <summary>Shown in tooltips and the handbook ("124 gr FMJ").</summary>
        public string Name = "";
        public double BulletGr;
        public double DiameterMm;
        public double Bc;
        public DragModel Drag = DragModel.G1;
        /// <summary>Muzzle velocity (m/s) from the reference barrel.</summary>
        public double RefVelocity;
        public double RefBarrelMm;
        /// <summary>m/s gained (or lost) per mm of barrel against the reference.</summary>
        public double VelPerMm;
        /// <summary>fmj | sp | hp | ap | apinc | inc | match | buck | slug | rocket</summary>
        public string Construction = "fmj";
        /// <summary>Relative hardness for block and armour penetration (AP above 1, HP below 1).</summary>
        public double Penetration = 1.0;
        public int Pellets = 1;
        public double PelletGr, PelletDiameterMm, PelletBc;
        // v06g-loads: representative pellets (#7.5 birdshot: 24 simulated pellets stand for 394 real ones). PelletGr / PelletDiameterMm above are the
        // REPRESENTATIVE pellet's (k x the mass, sqrt(k) x the diameter of a real one: the same sectional density, so the same BC and drag).
        /// <summary>Real pellets each simulated pellet stands for (1 = none, buckshot).</summary>
        public double RepK = 1;
        public int RealPellets;
        public double RealPelletDiameterMm;
        public bool IsRepresentative => IsShot && RepK > 1.0001;
        public DragModel PelletDrag = DragModel.G1;
        public bool Tracer;
        /// <summary>Tracer glow colour name: red (US tracers), green (Russian tracers), fire (dragon's breath). Empty = red.</summary>
        public string TracerColor = "";
        public double PowderGr;
        public string Source = "";

        /// <summary>Several pellets with their own mass / diameter / BC (buckshot).</summary>
        public bool IsShot => Pellets > 1 && PelletGr > 0 && PelletDiameterMm > 0 && PelletBc > 0;

        /// <summary>Mass of ONE projectile (a pellet for shot loads), kg.</summary>
        public double ProjectileMassKg => (IsShot ? PelletGr : BulletGr) * GrainKg;
        public double ProjectileDiameterM => (IsShot ? PelletDiameterMm : DiameterMm) * 0.001;
        public double ProjectileBc => IsShot ? PelletBc : Bc;
        public DragModel ProjectileDrag => IsShot ? PelletDrag : Drag;

        /// <summary>Usable for flight: positive mass, diameter, BC and velocity.</summary>
        public bool Valid => ProjectileMassKg > 0 && ProjectileDiameterM > 0 && ProjectileBc > 0 && RefVelocity > 0;

        /// <summary>Kinetic energy (J) of one projectile at <paramref name="v"/> m/s.</summary>
        public double Energy(double v) => 0.5 * ProjectileMassKg * v * v;
    }

    /// <summary>Per-caliber case data (handloading, owned by the ammo workstream; read here only for the standard load).</summary>
    public sealed class BallisticCaliber
    {
        public string Key = "";
        public bool CaseReloadable;
        public int MaxReloads;
        public string CaseMaterial = "";
        /// <summary>Item code of the caliber's standard load ("ammo-9mm").</summary>
        public string StandardLoad = "";
    }

    /// <summary>Atmosphere used by every flight (loads.json "atmosphere").</summary>
    public sealed class BallisticAtmosphere
    {
        public double AirDensity = 1.225;
        public double SpeedOfSound = 343.0;
    }

    /// <summary>Parsed loads.json. Unknown fields are ignored (the ammo workstream may add more); bad rows are skipped, never thrown.</summary>
    public sealed class LoadTable
    {
        public int Version = 1;
        public BallisticAtmosphere Atmosphere = new BallisticAtmosphere();
        public readonly Dictionary<string, BallisticLoad> Loads = new Dictionary<string, BallisticLoad>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, BallisticCaliber> Calibers = new Dictionary<string, BallisticCaliber>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Problems found while parsing (logged as warnings by the loader).</summary>
        public readonly List<string> Problems = new List<string>();

        public static readonly LoadTable Empty = new LoadTable();

        public BallisticLoad Get(string code)
        {
            if (string.IsNullOrEmpty(code)) return null;
            int colon = code.IndexOf(':');
            if (colon >= 0) code = code.Substring(colon + 1);
            return Loads.TryGetValue(code, out BallisticLoad l) ? l : null;
        }

        /// <summary>The caliber's standard load: calibers[cal].standardLoad, else "ammo-&lt;cal&gt;".</summary>
        public BallisticLoad Standard(string caliber)
        {
            if (string.IsNullOrEmpty(caliber)) return null;
            if (Calibers.TryGetValue(caliber, out BallisticCaliber c) && !string.IsNullOrEmpty(c.StandardLoad))
            {
                BallisticLoad l = Get(c.StandardLoad);
                if (l != null) return l;
            }
            return Get("ammo-" + caliber);
        }

        public static LoadTable Parse(string json)
        {
            var t = new LoadTable();
            JObject root;
            try { root = JObject.Parse(json ?? "{}"); }
            catch (Exception e) { t.Problems.Add("not valid JSON: " + e.Message); return t; }

            t.Version = (int?)root["version"] ?? 1;
            if (root["atmosphere"] is JObject atm)
            {
                t.Atmosphere.AirDensity = Positive(Num(atm, "airDensity", 1.225), 1.225);
                t.Atmosphere.SpeedOfSound = Positive(Num(atm, "speedOfSound", 343), 343);
            }
            if (root["loads"] is JObject loads)
            {
                foreach (JProperty p in loads.Properties())
                {
                    if (!(p.Value is JObject o)) continue;
                    try
                    {
                        BallisticLoad l = ParseLoad(p.Name, o);
                        if (l.Valid) t.Loads[l.Code] = l;
                        else t.Problems.Add("load " + p.Name + ": missing mass, diameter, BC or velocity (skipped)");
                    }
                    catch (Exception e) { t.Problems.Add("load " + p.Name + ": " + e.Message); }
                }
            }
            if (root["calibers"] is JObject cals)
            {
                foreach (JProperty p in cals.Properties())
                {
                    if (!(p.Value is JObject o)) continue;
                    t.Calibers[p.Name] = new BallisticCaliber
                    {
                        Key = p.Name,
                        CaseReloadable = (bool?)o["caseReloadable"] ?? false,
                        MaxReloads = (int?)o["maxReloads"] ?? 0,
                        CaseMaterial = (string)o["caseMaterial"] ?? "",
                        StandardLoad = (string)o["standardLoad"] ?? "",
                    };
                }
            }
            return t;
        }

        private static BallisticLoad ParseLoad(string code, JObject o)
        {
            var l = new BallisticLoad
            {
                Code = code,
                Caliber = (string)o["caliber"] ?? "",
                Name = (string)o["name"] ?? "",
                BulletGr = Num(o, "bulletGr", 0),
                DiameterMm = Num(o, "diameterMm", 0),
                Bc = Num(o, "bc", 0),
                Drag = DragTables.Parse((string)o["dragModel"]),
                RefVelocity = Num(o, "refVelocity", 0),
                RefBarrelMm = Num(o, "refBarrelMm", 0),
                VelPerMm = Num(o, "velPerMm", 0),
                Construction = ((string)o["construction"] ?? "fmj").Trim().ToLowerInvariant(),
                Penetration = Positive(Num(o, "penetration", 1), 1),
                Pellets = Math.Max(1, (int?)o["pellets"] ?? 1),
                PelletGr = Num(o, "pelletGr", 0),
                PelletDiameterMm = Num(o, "pelletDiameterMm", 0),
                PelletBc = Num(o, "pelletBc", 0),
                PelletDrag = DragTables.Parse((string)o["pelletDragModel"]),
                RepK = Math.Max(1, Num(o, "repK", 1)),                       // v06g-loads
                RealPellets = Math.Max(0, (int)Num(o, "realPellets", 0)),
                RealPelletDiameterMm = Num(o, "realPelletDiameterMm", 0),
                Tracer = (bool?)o["tracer"] ?? false,
                TracerColor = ((string)o["tracerColor"] ?? "").Trim().ToLowerInvariant(),
                PowderGr = Num(o, "powderGr", 0),
                Source = (string)o["source"] ?? "",
            };
            return l;
        }

        private static double Num(JObject o, string key, double def)
        {
            JToken v = o[key];
            if (v == null || v.Type == JTokenType.Null) return def;
            if (v.Type == JTokenType.Integer || v.Type == JTokenType.Float)
            {
                double d = (double)v;
                return double.IsNaN(d) || double.IsInfinity(d) ? def : d;
            }
            return def;
        }

        private static double Positive(double v, double def) => v > 0 ? v : def;
    }
}
