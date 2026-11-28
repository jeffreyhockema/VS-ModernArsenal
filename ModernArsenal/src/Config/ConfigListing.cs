using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ModernArsenal.Config
{
    /// <summary>
    /// v06r-config: the text of <c>/arsenal config</c> without arguments (options grouped by section, each with its current value, the
    /// default and the allowed range) and of the "disabled features" line of <c>/arsenal status</c>. Pure logic over an
    /// <see cref="ArsenalConfig"/>; the language lookup is injected so it can be tested.
    /// </summary>
    public static class ConfigListing
    {
        /// <summary>Lang lookup: key (without the mod domain) plus format arguments.</summary>
        public delegate string Lookup(string key, params object[] args);

        // public fields of ArsenalConfig that are not settings
        private static readonly HashSet<string> Hidden = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { nameof(ArsenalConfig.ConfigVersion), nameof(ArsenalConfig.ExplosionsDestroyBlocks), nameof(ArsenalConfig.EnableTestMenu) };

        /// <summary>Every option path (table order, then any top-level field the table does not know) of one section; null = all.</summary>
        public static IEnumerable<string> Paths(string section)
        {
            foreach (string sec in ConfigSchema.Sections)
            {
                if (section != null && !string.Equals(section, sec, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (ConfigOption o in ConfigSchema.Options) if (o.Section == sec) yield return o.Path;
            }
            if (section == null || string.Equals(section, "other", StringComparison.OrdinalIgnoreCase))
                foreach (FieldInfo f in typeof(ArsenalConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (!Hidden.Contains(f.Name) && ConfigSchema.Find(f.Name) == null && !IsNested(f)) yield return f.Name;
        }

        private static bool IsNested(FieldInfo f) => f.FieldType.IsClass && f.FieldType != typeof(string) && !typeof(System.Collections.IEnumerable).IsAssignableFrom(f.FieldType);

        public static bool IsSection(string name) =>
            name != null && (string.Equals(name, "other", StringComparison.OrdinalIgnoreCase) || ConfigSchema.Sections.Any(s => string.Equals(s, name, StringComparison.OrdinalIgnoreCase)));

        /// <summary>One option: "Path = value (default d, allowed lo..hi)", with a "*" when the value differs from the default.</summary>
        public static string Line(ArsenalConfig cfg, string path, Lookup L)
        {
            string cur = ConfigSchema.ValueText(ConfigSchema.ValueOf(cfg, path));
            string def = ConfigSchema.ValueText(ConfigSchema.DefaultOf(path));
            string range = ConfigSchema.RangeText(ConfigSchema.Find(path));
            bool changed = !ConfigPresets.SameValue(cur, def);
            string tail = range != null ? L("admin-opt-default-range", def, range) : L("admin-opt-default", def);
            return "  " + path + " = " + cur + (changed ? " *" : "") + "  (" + tail + ")";
        }

        /// <summary>The whole listing (or one section of it).</summary>
        public static string Build(ArsenalConfig cfg, Lookup L, string section = null)
        {
            var lines = new List<string>();
            string last = null;
            foreach (string path in Paths(section))
            {
                ConfigOption o = ConfigSchema.Find(path);
                string sec = o?.Section ?? "other";
                if (sec != last) { lines.Add(L("admin-sec-" + sec)); last = sec; }
                lines.Add(Line(cfg, path, L));
            }
            if (section == null) lines.Insert(0, L("admin-config-list-head"));
            return string.Join("\n", lines);
        }

        /// <summary>Paths of the on/off options (default on) that are currently off, plus the other "off" settings: the "disabled features" of the status line.</summary>
        public static List<string> DisabledFeatures(ArsenalConfig cfg)
        {
            var list = new List<string>();
            foreach (ConfigOption o in ConfigSchema.Options)
            {
                object cur = ConfigSchema.ValueOf(cfg, o.Path), def = ConfigSchema.DefaultOf(o.Path);
                if (cur is bool b && def is bool d && d && !b) list.Add(o.Path);
            }
            if (string.Equals(cfg.ExplosionBlockDamage, "off", StringComparison.OrdinalIgnoreCase)) list.Add(nameof(ArsenalConfig.ExplosionBlockDamage) + "=off");
            if (!cfg.RealisticBallistics) list.Add(nameof(ArsenalConfig.BallisticsMode) + "=" + cfg.BallisticsMode);
            if (string.Equals(cfg.CasingRecovery, "off", StringComparison.OrdinalIgnoreCase)) list.Add(nameof(ArsenalConfig.CasingRecovery) + "=off");
            if (string.Equals(Debug.TestMenuGate.Normalize(cfg.TestMenuMode), "Off", StringComparison.Ordinal)) list.Add(nameof(ArsenalConfig.TestMenuMode) + "=Off");
            if (cfg.RustedGunLoot && cfg.RustedGunLootMult <= 0f) list.Add(nameof(ArsenalConfig.RustedGunLootMult) + "=0");
            if (cfg.RustedGunLoot && cfg.RuinAmmoLootMult <= 0f) list.Add(nameof(ArsenalConfig.RuinAmmoLootMult) + "=0");
            return list;
        }
    }
}
