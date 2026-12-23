using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace ModernArsenal.Config
{
    /// <summary>
    /// v06r-config: ONE data table of the server options: section (for the grouped <c>/arsenal config</c> list), allowed range and whether
    /// <see cref="Apply"/> sanitises the value. Used by <see cref="ArsenalConfig.Sanitize"/> (and <c>GoreServerConfig.Sanitize</c>) to
    /// sanitise, and by the admin commands to show "current / default / range". Defaults are read from a fresh <see cref="ArsenalConfig"/>
    /// so they are never written twice. Options with <c>Own = true</c> are sanitised by their own class (launchers, tripod, strings)
    /// and listed here for the range only. A test asserts that every public option appears in the table.
    /// </summary>
    public sealed class ConfigOption
    {
        public readonly string Path, Section;
        public readonly float Min, Max;
        /// <summary>True: sanitised by the owning class, the range is listed for the admin only.</summary>
        public readonly bool Own;
        public bool HasRange => !float.IsNaN(Min);
        public ConfigOption(string path, string section, float min = float.NaN, float max = float.NaN, bool own = false)
        { Path = path; Section = section; Min = min; Max = max; Own = own; }
    }

    public static class ConfigSchema
    {
        private const float N = float.NaN;

        public static readonly ConfigOption[] Options =
        {
            // damage
            new ConfigOption("GlobalDamageMult", "damage", 0f, 10f),
            new ConfigOption("PlayerDamageMult", "damage", 0f, 10f),
            new ConfigOption("HeadshotMult", "damage", 0f, 10f),
            new ConfigOption("PlayerHeadshotMult", "damage", 0f, 10f),
            new ConfigOption("EnableHeadshots", "damage"),
            new ConfigOption("BossDamageMult", "damage", 0f, 10f),
            new ConfigOption("ExplosionDamageMult", "damage", 0f, 10f),
            // handling
            new ConfigOption("RecoilMult", "handling", 0f, 10f),
            new ConfigOption("SpreadMult", "handling", 0f, 10f),
            new ConfigOption("ReloadTimeMult", "handling", 0f, 10f),
            new ConfigOption("CrouchSpreadMult", "handling", 0.2f, 1f),
            // wear and jams
            new ConfigOption("EnableJamming", "wear"),
            new ConfigOption("EnableDurability", "wear"),
            new ConfigOption("DurabilityMult", "wear", 0.01f, 100f),
            // hits
            new ConfigOption("PreciseHits", "hits"),
            new ConfigOption("HitForgiveness", "hits", 0f, ArsenalConfig.MaxHitForgiveness),
            new ConfigOption("BulletsBreakGlass", "hits"),
            // noise and animals
            new ConfigOption("NoiseAttractsMobs", "noise"),
            new ConfigOption("NoiseRadiusMult", "noise", 0f, 10f),
            new ConfigOption("NoiseScaresAnimals", "noise"),
            new ConfigOption("NearMissStartles", "noise"),
            new ConfigOption("EnclosedNoiseMult", "noise", 1f, 4f),
            new ConfigOption("DistantGunshots", "noise"),
            new ConfigOption("DistantRangeMult", "noise", 1f, 4f),
            new ConfigOption("SpeedOfSoundDelay", "noise"),
            // ballistics
            new ConfigOption("BallisticsMode", "ballistics", own: true),
            new ConfigOption("BallisticWind", "ballistics"),
            // ammo and handloading
            new ConfigOption("EnableAmmoTypes", "ammo"),
            new ConfigOption("IncendiaryIgnites", "ammo"),
            new ConfigOption("FlashbangAffectsMobs", "ammo"),
            new ConfigOption("CasingRecovery", "ammo", own: true),
            new ConfigOption("CasingRecoveryChance", "ammo", 0f, 1f),
            new ConfigOption("CorrodedMisfireChance", "ammo", 0f, 1f),   // v07-bridge
            // explosions
            new ConfigOption("ExplosionBlockDamage", "explosions", own: true),
            new ConfigOption("ExplosionProtectContainers", "explosions"),
            new ConfigOption("ExplosionBlockDropChance", "explosions", 0f, 1f),
            new ConfigOption("ExplosionMaxBlocks", "explosions", 0f, 2000f),
            // loot
            new ConfigOption("RustedGunLoot", "loot"),
            new ConfigOption("RustedGunLootMult", "loot", 0f, 20f),
            new ConfigOption("RuinAmmoLootMult", "loot", 0f, 20f),
            // guns
            new ConfigOption("DisabledGuns", "guns", own: true),
            new ConfigOption("EraLimit", "guns", -1f, 3000f),   // v052-era: 0 = the world setting, -1 = no limit, a year = that cap (EraLimits.ResolveCap)
            new ConfigOption("SimpleAmmo", "guns", -1f, 1f),   // v053-simpleammo: 0 = the world setting, 1 = on, -1 = off (SimpleAmmoRules.ResolveMode)
            new ConfigOption("GunOverrides", "guns", own: true),
            // start kit (v051)
            new ConfigOption("StartingKit", "startkit"),
            new ConfigOption("StartingKitItems", "startkit", own: true),
            // bayonet, holster
            new ConfigOption("EnableBayonet", "bayonet"),
            new ConfigOption("BayonetDamageMult", "bayonet", 0f, 10f),
            new ConfigOption("BayonetCooldownMult", "bayonet", 0.25f, 4f),
            new ConfigOption("BayonetWearMult", "bayonet", 0f, 10f),
            new ConfigOption("EnableHolster", "holster"),
            new ConfigOption("HolsterDrawTimeMult", "holster", 0f, 5f),
            // admin
            new ConfigOption("TestMenuMode", "admin", own: true),
            // launchers (sanitised by LauncherConfig)
            new ConfigOption("Launchers.Enabled", "launchers"),
            new ConfigOption("Launchers.DamageMult", "launchers", 0f, 10f, true),
            new ConfigOption("Launchers.BlockDamageRadiusMult", "launchers", 0f, 3f, true),
            new ConfigOption("Launchers.ArmingMinM", "launchers", 0f, 100f, true),
            new ConfigOption("Launchers.ArmingMaxM", "launchers", 0f, 100f, true),
            // tripod (the getters clamp)
            new ConfigOption("Tripod.Enabled", "tripod"),
            new ConfigOption("Tripod.SpreadMult", "tripod", 0.05f, 2f, true),
            new ConfigOption("Tripod.RecoilMult", "tripod", 0f, 2f, true),
            new ConfigOption("Tripod.TraverseDeg", "tripod", 1f, 90f, true),
            new ConfigOption("Tripod.ElevationDeg", "tripod", 0f, 60f, true),
            new ConfigOption("Tripod.DepressionDeg", "tripod", 0f, 60f, true),
            // gore
            new ConfigOption("Gore.GoreEnabled", "gore"),
            new ConfigOption("Gore.MaxGoreLevel", "gore", 0f, 2f),
            new ConfigOption("Gore.WoundsEnabled", "gore"),
            new ConfigOption("Gore.PlayerWounds", "gore"),
            new ConfigOption("Gore.MaxWoundsPerEntity", "gore", 0f, 64f),
            new ConfigOption("Gore.DismembermentEnabled", "gore"),
            new ConfigOption("Gore.GibbingEnabled", "gore"),
            new ConfigOption("Gore.GibHarvestMult", "gore", 0f, 1f),
            new ConfigOption("Gore.MaxGibs", "gore", 0f, 200f),
            new ConfigOption("Gore.GibLifetimeSeconds", "gore", 5f, 3600f),
            new ConfigOption("Gore.MaxDecals", "gore", 0f, 600f),   // review-2026-12: was 2000 (the block-decal mesh is rebuilt whole on every change)
            new ConfigOption("Gore.DecalLifetime", "gore", 1f, 3600f),
            new ConfigOption("Gore.BloodTrails", "gore"),
            new ConfigOption("Gore.CorpseDismemberment", "gore"),
            new ConfigOption("Gore.MaxSeversPerCorpse", "gore", 0f, 16f),
            new ConfigOption("Gore.PointBlankDistance", "gore", 0f, 10f),
            new ConfigOption("Gore.FxBroadcastRange", "gore", 16f, 256f),
            new ConfigOption("Gore.SeverChanceMult", "gore", 0f, 10f),
            // v052-heavy: bipods (barrel heat is client-only smoke since v052-trim: no server option)
            new ConfigOption("EnableBipods", "heavy"),
            new ConfigOption("BipodRecoilMult", "heavy", 0f, 1f),
            new ConfigOption("BipodSwayMult", "heavy", 0f, 1f),
            new ConfigOption("BipodSpreadMult", "heavy", 0.05f, 1f),
            // v052-gaps
            new ConfigOption("BayonetBlockWear", "bayonet"),
        };

        /// <summary>Section ids in display order.</summary>
        public static readonly string[] Sections =
            { "damage", "handling", "wear", "hits", "noise", "ballistics", "ammo", "explosions", "loot", "guns", "startkit", "bayonet", "holster", "launchers", "tripod", "gore", "heavy", "admin" };   // v052-heavy: heavy (v052-trim: before admin, which stays last)

        private static readonly Dictionary<string, ConfigOption> ByPath = Build();
        private static Dictionary<string, ConfigOption> Build()
        {
            var d = new Dictionary<string, ConfigOption>(StringComparer.OrdinalIgnoreCase);
            foreach (ConfigOption o in Options) d[o.Path] = o;
            return d;
        }

        private static readonly ArsenalConfig Defaults = new ArsenalConfig();

        public static ConfigOption Find(string path) => path != null && ByPath.TryGetValue(path, out ConfigOption o) ? o : null;

        /// <summary>Resolves a dotted path ("Gore.MaxGibs") on <paramref name="root"/> to the owning object and field.</summary>
        public static bool TryGetField(object root, string path, out object owner, out FieldInfo field)
        {
            owner = root; field = null;
            if (root == null || path == null) return false;
            string[] parts = path.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                field = owner.GetType().GetField(parts[i], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (field == null) return false;
                if (i < parts.Length - 1)
                {
                    owner = field.GetValue(owner);
                    if (owner == null) return false;
                }
            }
            return true;
        }

        public static object ValueOf(ArsenalConfig cfg, string path) => TryGetField(cfg, path, out object o, out FieldInfo f) ? f.GetValue(o) : null;
        public static object DefaultOf(string path) => ValueOf(Defaults, path);

        /// <summary>Sanitises the numeric options whose path starts with <paramref name="prefix"/> ("" = the top level, "Gore." ...) on <paramref name="target"/>.</summary>
        public static void Apply(object target, string prefix, ArsenalConfig root = null)
        {
            foreach (ConfigOption o in Options)
            {
                if (o.Own || !o.HasRange) continue;
                if (!o.Path.StartsWith(prefix, StringComparison.Ordinal) || o.Path.IndexOf('.', prefix.Length) >= 0) continue;
                string name = o.Path.Substring(prefix.Length);
                FieldInfo f = target.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
                if (f == null) continue;
                object def = DefaultOf(o.Path);
                if (f.FieldType == typeof(float)) f.SetValue(target, ConfigSanity.Float(o.Path, (float)f.GetValue(target), o.Min, o.Max, def is float df ? df : 1f));
                else if (f.FieldType == typeof(int)) f.SetValue(target, ConfigSanity.Int(o.Path, (int)f.GetValue(target), (int)o.Min, (int)o.Max, def is int di ? di : (int)o.Min));
            }
        }

        public static string RangeText(ConfigOption o) => o != null && o.HasRange ? ConfigSanity.Show(o.Min) + ".." + ConfigSanity.Show(o.Max) : null;

        public static string ValueText(object v)
        {
            switch (v)
            {
                case null: return "null";
                case float f: return ConfigSanity.Show(f);
                case bool b: return b ? "true" : "false";
                case System.Collections.IDictionary d: return d.Count == 0 ? "{}" : "{" + d.Count + " guns}";
                case System.Collections.IEnumerable e when !(v is string):
                {
                    var parts = new List<string>();
                    foreach (object x in e) parts.Add(Convert.ToString(x, CultureInfo.InvariantCulture));
                    return "[" + string.Join(", ", parts) + "]";
                }
                default: return Convert.ToString(v, CultureInfo.InvariantCulture);
            }
        }
    }
}
