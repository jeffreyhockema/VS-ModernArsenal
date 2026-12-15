using System;
using System.Collections.Generic;
using System.Linq;

namespace ModernArsenal.Shared
{
    // ======================================================================================================
    // v052-era: the world setting "Gun era" (worldconfig.json attribute maEraLimit, server option EraLimit).
    // A cap year hides every gun, attachment, grenade and the ammunition, parts and tools that only serve
    // guns later than the cap: no crafting, no loot, no trader stock. Guns that already exist keep working.
    // Pure logic (unit-tested in EraTests); the game side is EraSystem.
    // ======================================================================================================

    /// <summary>One gun of config/eras.json: the year of the modelled gun, its caliber id (the first dash-free segment of its ammo codes) and a free text of which model is meant.</summary>
    public class EraGunData
    {
        public int Year;
        public string Caliber = "";
        public string Model = "";
    }

    /// <summary>An attachment: <c>Year</c> of the device itself; <c>Fits</c> (optional) lists the only guns it fits, so it is never available before the earliest of them.</summary>
    public class EraAttachmentData
    {
        public int Year;
        public string Model = "";
        public List<string> Fits = new List<string>();
    }

    /// <summary>A single item with its own year (grenades).</summary>
    public class EraItemData
    {
        public int Year;
        public string Model = "";
    }

    /// <summary>assets/modernarsenal/config/eras.json.</summary>
    public class EraData
    {
        /// <summary>The cap values the world setting offers (besides "no limit"), ascending.</summary>
        public List<int> Tiers = new List<int>();
        public Dictionary<string, EraGunData> Guns = new Dictionary<string, EraGunData>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, EraAttachmentData> Attachments = new Dictionary<string, EraAttachmentData>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, EraItemData> Items = new Dictionary<string, EraItemData>(StringComparer.OrdinalIgnoreCase);
        /// <summary>A caliber part of an item code that is another caliber's ammunition ("38spl" is fired by the .357 revolver).</summary>
        public Dictionary<string, string> CaliberAlias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Starting kit: the guns tried in this order when the kit's gun is past the cap.</summary>
        public List<string> StarterFallback = new List<string>();
        /// <summary>v053-simpleammo: the ammunition classes of a Simple Ammo world (class key -> its calibers; set from config/simpleammo.json by EraSystem, not read from eras.json). A class's rounds, cases and die appear with the earliest gun of any of its calibers.</summary>
        [Newtonsoft.Json.JsonIgnore]
        public Dictionary<string, List<string>> CaliberGroups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A crafting recipe reduced to what the era filter needs. <see cref="Output"/> is an item path of this mod (null when the recipe makes something
    /// else, e.g. lead bits). Each entry of <see cref="Inputs"/> is one ingredient slot: the alternatives it accepts, item paths of this mod, a
    /// trailing "*" being a wildcard ("gunpart-barrelshort-*"); ingredients of other mods are left out.
    /// </summary>
    public class EraRecipe
    {
        public string Output;
        public List<string[]> Inputs = new List<string[]>();

        /// <summary>
        /// The bench restoration of a rusted gun as a pseudo recipe (output "restore-&lt;gun&gt;", never blocked): it needs a mechanism part and a barrel part of the
        /// tiers the rusted gun accepts (default iron and steel, barrelshort). Counting it as a use keeps those parts craftable for a gun past the cap.
        /// </summary>
        public static EraRecipe Restoration(string gunId, string[] mechTiers, string barrel, string[] barrelTiers)
        {
            string[] mt = mechTiers != null && mechTiers.Length > 0 ? mechTiers : new[] { "iron", "steel" };
            string[] bt = barrelTiers != null && barrelTiers.Length > 0 ? barrelTiers : new[] { "iron", "steel" };
            string b = string.IsNullOrEmpty(barrel) ? "barrelshort" : barrel;
            var r = new EraRecipe { Output = "restore-" + gunId };
            r.Inputs.Add(mt.Select(t => "gunpart-mechanism-" + t).ToArray());
            r.Inputs.Add(bt.Select(t => "gunpart-" + b + "-" + t).ToArray());
            return r;
        }
    }

    /// <summary>
    /// The era filter for one cap year. <see cref="Cap"/> 0 = no limit (nothing is blocked). The year of an item comes from
    /// <see cref="DirectYear"/> (guns, rusted guns, attachments, grenades, ammunition and spent cases by caliber); every other item of the recipe
    /// graph (gun parts, primers, hulls, case dies, tools) is blocked when it is used by at least one recipe and every recipe that uses it is dead
    /// (makes a blocked item or needs a blocked one). That derives "ammunition, parts and attachments that only serve capped guns" without a table.
    /// </summary>
    public sealed class EraLimits
    {
        public const string DomainPrefix = ArsenalIds.ModId + ":";
        private static readonly string[] CaliberPrefixes = { "ammo-", "ammocorroded-", "casing-", "hull-", "casedie-" };

        /// <summary>The server's limits (set by EraSystem; null before it ran or on a client of a dedicated server).</summary>
        public static EraLimits Current;
        /// <summary>A client's view of the server's cap (direct years only: no recipe graph on the client). Used for tooltips.</summary>
        public static EraLimits ClientView;
        /// <summary>The limits to consult in the current process: the server's if there are any, else the client view.</summary>
        public static EraLimits Active => Current ?? ClientView;

        public readonly int Cap;
        public readonly EraData Data;
        private readonly HashSet<string> blocked = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> caliberYear = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private List<EraRecipe> recipes = new List<EraRecipe>();

        public bool HasCap => Cap > 0;

        private EraLimits(EraData data, int cap)
        {
            Data = data ?? new EraData();
            Cap = Math.Max(0, cap);
            foreach (var g in Data.Guns)
            {
                string cal = Normalize(g.Value?.Caliber);
                if (cal.Length == 0 || g.Value.Year <= 0) continue;
                if (!caliberYear.TryGetValue(cal, out int y) || g.Value.Year < y) caliberYear[cal] = g.Value.Year;
            }
            // v053-simpleammo: a class ("pistol", "rifle") is there as soon as any gun of its calibers is
            foreach (KeyValuePair<string, List<string>> grp in Data.CaliberGroups ?? new Dictionary<string, List<string>>())
            {
                int? year = null;
                foreach (string member in grp.Value ?? new List<string>())
                    if (caliberYear.TryGetValue(Normalize(member), out int my) && (year == null || my < year)) year = my;
                if (year.HasValue && !caliberYear.ContainsKey(Normalize(grp.Key))) caliberYear[Normalize(grp.Key)] = year.Value;
            }
        }

        /// <summary>Limits without a recipe graph (direct years only).</summary>
        public static EraLimits Direct(EraData data, int cap) => new EraLimits(data, cap);

        /// <summary>
        /// The effective cap year. <paramref name="configured"/> is the server option EraLimit: 0 = follow the world setting, -1 = no limit whatever
        /// the world says, a year = that cap. <paramref name="world"/> is the world setting value ("0" or "" = no limit, else the year; anything
        /// that is not a number is no limit). Capped to a sane range.
        /// </summary>
        public static int ResolveCap(int configured, string world)
        {
            if (configured < 0) return 0;
            int v = configured;
            if (v == 0 && !string.IsNullOrWhiteSpace(world) && !int.TryParse(world.Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out v)) v = 0;
            return v < 1000 ? 0 : Math.Min(v, 3000);
        }

        /// <summary>Builds the filter for <paramref name="cap"/> over the mod's recipes (the recipe graph is only needed when there is a cap).</summary>
        public static EraLimits Build(EraData data, int cap, IEnumerable<EraRecipe> recipes)
        {
            var e = new EraLimits(data, cap);
            if (e.Cap <= 0) return e;
            e.recipes = (recipes ?? Enumerable.Empty<EraRecipe>()).Where(r => r != null).ToList();
            e.Propagate();
            return e;
        }

        // ---------------------------------------------------------------- years

        private static string Normalize(string s) => (s ?? "").Trim().ToLowerInvariant();

        /// <summary>The path of an item code of this mod ("modernarsenal:gun-m1911" or "gun-m1911"); null for another domain.</summary>
        public static string PathOf(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            string c = code.Trim().ToLowerInvariant();
            int colon = c.IndexOf(':');
            if (colon < 0) return c;
            return string.Equals(c.Substring(0, colon), ArsenalIds.ModId, StringComparison.Ordinal) ? c.Substring(colon + 1) : null;
        }

        /// <summary>The year a caliber's ammunition appears: the earliest gun that fires it (null when no gun does).</summary>
        public int? CaliberYear(string caliber)
        {
            string cal = Normalize(caliber);
            if (Data.CaliberAlias.TryGetValue(cal, out string alias)) cal = Normalize(alias);
            return caliberYear.TryGetValue(cal, out int y) ? y : (int?)null;
        }

        /// <summary>The caliber id of a gun id ("m1911" gives "45acp"), null when unknown.</summary>
        public string CaliberOfGun(string gunId) => Data.Guns.TryGetValue(Normalize(gunId), out EraGunData g) && !string.IsNullOrEmpty(g?.Caliber) ? Normalize(g.Caliber) : null;

        /// <summary>The caliber of an ammunition, case or hull path ("ammo-762x39-ap" gives "762x39"); null for any other path.</summary>
        public static string CaliberOfPath(string path)
        {
            if (path == null) return null;
            foreach (string p in CaliberPrefixes)
            {
                if (!path.StartsWith(p, StringComparison.Ordinal)) continue;
                string rest = path.Substring(p.Length);
                int dash = rest.IndexOf('-');
                return dash < 0 ? rest : rest.Substring(0, dash);
            }
            return null;
        }

        /// <summary>The gun id of "gun-x" or "rustedgun-x"; null for any other path.</summary>
        public static string GunIdOfPath(string path)
        {
            if (path == null) return null;
            if (path.StartsWith("gun-", StringComparison.Ordinal)) return path.Substring(4);
            if (path.StartsWith("rustedgun-", StringComparison.Ordinal)) return path.Substring(10);
            return null;
        }

        /// <summary>The year of an attachment id: its own year, but never before the earliest gun it fits.</summary>
        public int? AttachmentYear(string id)
        {
            if (!Data.Attachments.TryGetValue(Normalize(id), out EraAttachmentData a) || a == null) return null;
            int year = a.Year;
            if (a.Fits != null && a.Fits.Count > 0)
            {
                int? earliest = null;
                foreach (string g in a.Fits) if (Data.Guns.TryGetValue(Normalize(g), out EraGunData gd) && gd != null && (earliest == null || gd.Year < earliest)) earliest = gd.Year;
                if (earliest.HasValue) year = Math.Max(year, earliest.Value);
            }
            return year;
        }

        /// <summary>The year an item of this mod appears (by its own data); null when the item has none (parts, primers and tools are derived from the recipes).</summary>
        public int? DirectYear(string path)
        {
            if (path == null) return null;
            string gun = GunIdOfPath(path);
            if (gun != null) return Data.Guns.TryGetValue(gun, out EraGunData g) && g != null ? g.Year : (int?)null;
            if (path.StartsWith("attachment-", StringComparison.Ordinal)) return AttachmentYear(path.Substring("attachment-".Length));
            if (Data.Items.TryGetValue(path, out EraItemData it) && it != null) return it.Year;
            string cal = CaliberOfPath(path);
            return cal == null ? null : CaliberYear(cal);
        }

        /// <summary>The year of a gun id; null when unknown (an unknown gun is never blocked).</summary>
        public int? GunYear(string gunId) => Data.Guns.TryGetValue(Normalize(gunId), out EraGunData g) && g != null ? g.Year : (int?)null;

        // ---------------------------------------------------------------- the filter

        /// <summary>True when the item (path of this mod, or a full "modernarsenal:..." code) is past the cap. Other domains are never blocked.</summary>
        public bool IsBlocked(string codeOrPath)
        {
            if (Cap <= 0) return false;
            string path = PathOf(codeOrPath);
            if (path == null) return false;
            int? y = DirectYear(path);
            if (y.HasValue && y.Value > Cap) return true;
            return blocked.Contains(path);
        }

        public bool IsGunBlocked(string gunId) => Cap > 0 && GunYear(gunId) is int y && y > Cap;

        /// <summary>The paths blocked by the recipe graph (not by their own year), sorted. For logs and tests.</summary>
        public IReadOnlyList<string> DerivedBlocked => blocked.OrderBy(s => s, StringComparer.Ordinal).ToList();

        /// <summary>True when the recipe makes a blocked item or needs one (every alternative of an ingredient blocked).</summary>
        public bool IsRecipeBlocked(EraRecipe r)
        {
            if (Cap <= 0 || r == null) return false;
            if (r.Output != null && IsBlocked(r.Output)) return true;
            foreach (string[] slot in r.Inputs) if (SlotBlocked(slot)) return true;
            return false;
        }

        private bool SlotBlocked(string[] alternatives)
        {
            if (alternatives == null || alternatives.Length == 0) return false;
            foreach (string alt in alternatives)
            {
                if (alt == null) return false;
                if (alt.IndexOf('*') < 0) { if (!IsBlocked(alt)) return false; continue; }
                bool any = false;
                foreach (string u in universe)
                {
                    if (!Matches(alt, u)) continue;
                    any = true;
                    if (!IsBlocked(u)) return false;
                }
                if (!any) return false;
            }
            return true;
        }

        private HashSet<string> universe = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>"gunpart-barrelshort-*" matches "gunpart-barrelshort-iron". Only a trailing or inner "*" (any text) is supported.</summary>
        public static bool Matches(string pattern, string path)
        {
            int star = pattern.IndexOf('*');
            if (star < 0) return string.Equals(pattern, path, StringComparison.Ordinal);
            string head = pattern.Substring(0, star), tail = pattern.Substring(star + 1);
            return path.Length >= head.Length + tail.Length && path.StartsWith(head, StringComparison.Ordinal) && path.EndsWith(tail, StringComparison.Ordinal);
        }

        private void Propagate()
        {
            universe = new HashSet<string>(StringComparer.Ordinal);
            foreach (EraRecipe r in recipes)
            {
                if (r.Output != null && r.Output.IndexOf('*') < 0) universe.Add(r.Output);
                foreach (string[] slot in r.Inputs) foreach (string alt in slot) if (alt != null && alt.IndexOf('*') < 0) universe.Add(alt);
            }
            // items without a year of their own, in the order the loop below tests them (stable output)
            var candidates = universe.Where(u => DirectYear(u) == null).OrderBy(u => u, StringComparer.Ordinal).ToList();
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 64)
            {
                changed = false;
                var dead = new bool[recipes.Count];
                for (int i = 0; i < recipes.Count; i++) dead[i] = IsRecipeBlocked(recipes[i]);
                foreach (string u in candidates)
                {
                    if (blocked.Contains(u)) continue;
                    int consumers = 0, deadConsumers = 0;
                    for (int i = 0; i < recipes.Count; i++)
                    {
                        if (!Consumes(recipes[i], u)) continue;
                        consumers++;
                        if (dead[i]) deadConsumers++;
                    }
                    if (consumers > 0 && consumers == deadConsumers) { blocked.Add(u); changed = true; }
                }
            }
        }

        private static bool Consumes(EraRecipe r, string path)
        {
            foreach (string[] slot in r.Inputs) foreach (string alt in slot) if (alt != null && Matches(alt, path)) return true;
            return false;
        }

        // ---------------------------------------------------------------- display

        /// <summary>The year to show for an item (its own, or null when it is only blocked by the recipe graph).</summary>
        public int? YearToShow(string codeOrPath) => DirectYear(PathOf(codeOrPath));

        // ---------------------------------------------------------------- convenience for the game code

        /// <summary>True when the server's era limit blocks the item (never on a client of another server: use <see cref="Active"/> for tooltips).</summary>
        public static bool ServerBlocks(string codeOrPath) => Current != null && Current.IsBlocked(codeOrPath);
    }
}
