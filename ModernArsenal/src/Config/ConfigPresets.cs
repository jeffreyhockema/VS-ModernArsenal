using System;
using System.Collections.Generic;
using System.Globalization;

namespace ModernArsenal.Config
{
    /// <summary>
    /// v06r-config: server presets for <c>/arsenal preset pvp|hardcore|casual [confirm]</c>. ONE data table; the values are the
    /// recommendations of docs/FAQ.md (PvP: PlayerDamageMult 0.5 and PlayerHeadshotMult 0.7; hardcore server: BossDamageMult 0.35; jamming
    /// switched off for a relaxed server, bosses as vanilla-strength guns: BossDamageMult 1). Hardcore also pins the wear options to on
    /// so the preset really is hardcore on a server that had turned them off. A preset only changes the listed options.
    /// </summary>
    public static class ConfigPresets
    {
        public sealed class Change
        {
            public readonly string Path;
            public readonly string Value;   // typed as an admin would type it ("0.5", "true")
            public Change(string path, string value) { Path = path; Value = value; }
        }

        public static readonly string[] Names = { "pvp", "hardcore", "casual" };

        private static readonly Dictionary<string, Change[]> Table = new Dictionary<string, Change[]>(StringComparer.OrdinalIgnoreCase)
        {
            // FAQ "make PvP less deadly": players have 15 HP, so one-hit kills by default; this halves it and softens headshots.
            ["pvp"] = new[] { new Change("PlayerDamageMult", "0.5"), new Change("PlayerHeadshotMult", "0.7") },
            // FAQ "bosses die too fast": 0.35 for a hardcore server; jamming and wear forced on.
            ["hardcore"] = new[] { new Change("BossDamageMult", "0.35"), new Change("EnableJamming", "true"), new Change("EnableDurability", "true") },
            // FAQ: servers can switch jamming off; BossDamageMult 1 = vanilla-strength guns against bosses.
            ["casual"] = new[] { new Change("EnableJamming", "false"), new Change("BossDamageMult", "1") },
        };

        public static bool TryGet(string name, out Change[] changes)
        {
            changes = null;
            return name != null && Table.TryGetValue(name.Trim(), out changes);
        }

        /// <summary>One line of the preview: what an option is now and what the preset sets it to.</summary>
        public sealed class Step
        {
            public string Path, From, To;
            public bool Differs;
        }

        /// <summary>The preview of a preset against the current values (<paramref name="current"/> maps a path to its text, null = unknown option).</summary>
        public static List<Step> Plan(Change[] changes, Func<string, string> current)
        {
            var list = new List<Step>();
            foreach (Change c in changes)
            {
                string from = current(c.Path) ?? "?";
                list.Add(new Step { Path = c.Path, From = from, To = c.Value, Differs = !SameValue(from, c.Value) });
            }
            return list;
        }

        /// <summary>"0.5" equals "0.50", "true" equals "True".</summary>
        public static bool SameValue(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            return float.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out float fa)
                && float.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out float fb) && Math.Abs(fa - fb) < 1e-6f;
        }
    }
}
