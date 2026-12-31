using System;
using System.Collections.Generic;
using System.Linq;

namespace ModernArsenal.Shared
{
    // ======================================================================================================
    // v053-simpleammo: the world setting "Simple Ammo" (worldconfig.json attribute maSimpleAmmo, server option SimpleAmmo).
    // In a Simple Ammo world the guns share their rounds by class (config/simpleammo.json): every pistol takes ammo-pistol[-type], every rifle
    // ammo-rifle[-type]; a class whose key is a caliber (.22 LR, 12 gauge) keeps that caliber's items; "unchanged" calibers keep their own rounds.
    // Both item sets are always registered: the mode decides which ones the world makes (recipes, loot, traders, kit) and which ones the guns take.
    // Pure logic (unit-tested in SimpleAmmoTests); the game side is SimpleAmmoSystem.
    // ======================================================================================================

    /// <summary>One class of config/simpleammo.json. <c>Reference</c> null = the class keeps the items of its caliber (<c>Key</c> is that caliber).</summary>
    public class SimpleAmmoClass
    {
        public string Key = "";
        public List<string> Calibers = new List<string>();
        public string Reference;
        public string Primer;
        public string PrimerFrom;
        /// <summary>The per-size primers that loot gives as this class's primer in a Simple Ammo world.</summary>
        public List<string> PrimersReplaced = new List<string>();
        public List<string> Types = new List<string>();
    }

    /// <summary>assets/modernarsenal/config/simpleammo.json.</summary>
    public class SimpleAmmoData
    {
        public Dictionary<string, SimpleAmmoClass> Classes = new Dictionary<string, SimpleAmmoClass>(StringComparer.OrdinalIgnoreCase);
        public List<string> Unchanged = new List<string>();
        /// <summary>A caliber part of an item code that belongs to another caliber ("38spl" cases are .357 brass).</summary>
        public Dictionary<string, string> CaliberAlias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Class load type -> the native load types tried in order when a gun's caliber has no load of that type ("hp": hp, tip).</summary>
        public Dictionary<string, List<string>> TypeFallback = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The Simple Ammo rules of one world. <see cref="Enabled"/> false = the classic per-caliber ammunition (the class items are the inactive ones);
    /// true = class rounds (the per-caliber items of the classes with items of their own are inactive). Inactive items are never made: their recipes
    /// are removed, loot and traders swap them for the active ones; items already in a world are never converted.
    /// </summary>
    public sealed class SimpleAmmoRules
    {
        public const string WorldKey = "maSimpleAmmo";
        /// <summary>v0.700: the mode in use, written into the world config by the server at every start, so clients know it before the handbook is built.</summary>
        public const string ActiveKey = "maSimpleAmmoActive";
        private static readonly string[] CaliberPrefixes = { "ammo-", "ammocorroded-", "casing-", "casedie-" };

        /// <summary>The server's rules (set by SimpleAmmoSystem; null before it ran or on a client of a dedicated server).</summary>
        public static SimpleAmmoRules Current;
        /// <summary>A client's view of the server's mode (from the config packet). Used by the HUD, the reload prediction and the tooltips.</summary>
        public static SimpleAmmoRules ClientView;
        /// <summary>The rules to consult in the current process: the server's if there are any, else the client view.</summary>
        public static SimpleAmmoRules Active => Current ?? ClientView;
        /// <summary>True when the current process plays a Simple Ammo world.</summary>
        public static bool On => Active?.Enabled == true;

        public readonly bool Enabled;
        public readonly SimpleAmmoData Data;
        private readonly Dictionary<string, string> classOfCaliber = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> classKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);   // keys of classes with items of their own
        private readonly HashSet<string> classPrimers = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> derived = new HashSet<string>(StringComparer.Ordinal);

        private SimpleAmmoRules(SimpleAmmoData data, bool enabled)
        {
            Data = data ?? new SimpleAmmoData();
            Enabled = enabled;
            foreach (KeyValuePair<string, SimpleAmmoClass> kv in Data.Classes)
            {
                SimpleAmmoClass c = kv.Value;
                if (c == null) continue;
                foreach (string cal in c.Calibers ?? new List<string>()) if (!string.IsNullOrWhiteSpace(cal)) classOfCaliber[cal.Trim()] = kv.Key;
                if (HasItems(c)) classKeys.Add(c.Key);
                if (HasItems(c) && !string.IsNullOrEmpty(c.Primer)) classPrimers.Add(c.Primer.Trim().ToLowerInvariant());
            }
        }

        /// <summary>Rules without the recipe graph (enough for the guns, the HUD and the tooltips).</summary>
        public static SimpleAmmoRules Direct(SimpleAmmoData data, bool enabled) => new SimpleAmmoRules(data, enabled);

        /// <summary>
        /// The rules with the recipe graph: besides the direct items (rounds, corroded rounds, cases, case dies, class primers), an item of the mod that is
        /// used by at least one recipe and only by dead recipes (making or needing an inactive item) is inactive too: in a Simple Ammo world that are the
        /// six per-size primers that only served the per-caliber reloads; the primers of the shotgun and the .50 BMG stay.
        /// </summary>
        public static SimpleAmmoRules Build(SimpleAmmoData data, bool enabled, IEnumerable<EraRecipe> recipes)
        {
            var r = new SimpleAmmoRules(data, enabled);
            r.Propagate((recipes ?? Enumerable.Empty<EraRecipe>()).Where(x => x != null).ToList());
            return r;
        }

        /// <summary>
        /// The effective mode. <paramref name="configured"/> is the server option SimpleAmmo: 0 = follow the world, 1 = on, -1 = off whatever the world says.
        /// <paramref name="world"/> is the world's setting as it was fixed when the world was created.
        /// </summary>
        public static bool ResolveMode(int configured, bool world) => configured > 0 || (configured == 0 && world);

        /// <summary>
        /// The world setting a world keeps: the one stored at its first start with this option (<paramref name="stored"/>, null = none yet) wins over the
        /// world config (<paramref name="worldConfig"/>), so a /worldconfig change later does not switch an existing world.
        /// </summary>
        public static bool FixedWorldSetting(bool? stored, bool worldConfig) => stored ?? worldConfig;

        /// <summary>
        /// v0.700 (Simple Ammo is the default): the setting a world gets at its first start with this option. A new world, or one that never had this mod,
        /// takes its world setting (<paramref name="worldConfig"/>, null = not set) and else the default, on. A world that already had the mod before
        /// the option existed keeps its per-caliber rounds: its value could only be the new default, never the player's choice.
        /// </summary>
        public static bool FirstWorldSetting(bool? worldConfig, bool isNewWorld, bool hadModBefore) => (isNewWorld || !hadModBefore) && (worldConfig ?? true);

        private static bool HasItems(SimpleAmmoClass c) => c != null && !string.IsNullOrEmpty(c.Reference) && !string.IsNullOrEmpty(c.Key);

        // ---------------------------------------------------------------- the mapping

        private string Alias(string caliber)
        {
            string c = (caliber ?? "").Trim();
            return Data.CaliberAlias.TryGetValue(c, out string a) && !string.IsNullOrEmpty(a) ? a : c;
        }

        /// <summary>The class id of a caliber ("556" gives "rifle", "22lr" gives "22"), null when it is in no class (unchanged or unknown).</summary>
        public string ClassIdOf(string caliber) => caliber != null && classOfCaliber.TryGetValue(Alias(caliber), out string id) ? id : null;

        public SimpleAmmoClass ClassOf(string caliber) => ClassIdOf(caliber) is string id && Data.Classes.TryGetValue(id, out SimpleAmmoClass c) ? c : null;

        /// <summary>True when the caliber's class has items of its own (pistol, rifle): only then does the mode change anything for its guns.</summary>
        public bool HasClassItems(string caliber) => HasItems(ClassOf(caliber));

        /// <summary>True for the key of a class with items of its own ("pistol", "rifle").</summary>
        public bool IsClassKey(string key) => key != null && classKeys.Contains(key);

        /// <summary>The caliber part of the rounds a gun of <paramref name="caliber"/> takes in this world: the class key in a Simple Ammo world, else the caliber.</summary>
        public string AmmoKey(string caliber)
        {
            if (!Enabled || string.IsNullOrEmpty(caliber)) return caliber;
            SimpleAmmoClass c = ClassOf(caliber);
            return HasItems(c) ? c.Key : caliber;
        }

        /// <summary><see cref="AmmoKey"/> of the process's active rules (the caliber itself when there are none).</summary>
        public static string KeyFor(string caliber) => Active?.AmmoKey(caliber) ?? caliber;

        /// <summary>The native load types a class load of <paramref name="type"/> is fired as, in order: the type itself, then its fallbacks (hp: hp, tip).</summary>
        public IReadOnlyList<string> TypeChain(string type)
        {
            string t = (type ?? AmmoTypes.Fmj).ToLowerInvariant();
            var list = new List<string> { t };
            if (Data.TypeFallback.TryGetValue(t, out List<string> more) && more != null)
                foreach (string m in more) if (!string.IsNullOrEmpty(m) && !list.Contains(m.ToLowerInvariant())) list.Add(m.ToLowerInvariant());
            return list;
        }

        /// <summary>The class load a native load maps to (loot, traders): the same type when the class has it, else the class type whose fallback names it, else fmj.</summary>
        public string ClassType(SimpleAmmoClass c, string nativeType)
        {
            string t = (nativeType ?? AmmoTypes.Fmj).ToLowerInvariant();
            if (t == CorrodedRounds.Type) return t;
            if (c?.Types == null || c.Types.Count == 0 || c.Types.Contains(t)) return t;
            foreach (string ct in c.Types) if (Data.TypeFallback.TryGetValue(ct, out List<string> fb) && fb != null && fb.Contains(t)) return ct;
            return AmmoTypes.Fmj;
        }

        /// <summary>
        /// The item a loot or trade code becomes in this world: in a Simple Ammo world a round, corroded round or case of a caliber whose class has items
        /// becomes the class item ("modernarsenal:ammo-9mm-hp" -> "modernarsenal:ammo-pistol-hp", "ammo-45acp-plusp" -> "ammo-pistol",
        /// "casing-303-worn" -> "casing-rifle-worn"). Everything else (and every code in a classic world) is returned unchanged.
        /// </summary>
        public string ConvertCode(string code)
        {
            if (!Enabled || string.IsNullOrEmpty(code)) return code;
            int colon = code.IndexOf(':');
            string domain = colon >= 0 ? code.Substring(0, colon + 1) : "";
            string path = colon >= 0 ? code.Substring(colon + 1) : code;
            if (colon >= 0 && !string.Equals(code.Substring(0, colon), ArsenalIds.ModId, StringComparison.OrdinalIgnoreCase)) return code;
            string converted = ConvertPath(path);
            return converted == null ? code : domain + converted;
        }

        private string ConvertPath(string path)
        {
            foreach (SimpleAmmoClass pc in Data.Classes.Values)
                if (HasItems(pc) && !string.IsNullOrEmpty(pc.Primer) && pc.PrimersReplaced != null && pc.PrimersReplaced.Contains(path)) return pc.Primer;
            foreach (string prefix in CaliberPrefixes)
            {
                if (!path.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string rest = path.Substring(prefix.Length);
                int dash = rest.IndexOf('-');
                string cal = dash < 0 ? rest : rest.Substring(0, dash), tail = dash < 0 ? "" : rest.Substring(dash + 1);
                SimpleAmmoClass c = ClassOf(cal);
                if (!HasItems(c) || IsClassKey(cal)) return null;
                switch (prefix)
                {
                    case "ammo-":
                        string t = ClassType(c, tail.Length == 0 ? AmmoTypes.Fmj : tail);
                        return t == AmmoTypes.Fmj ? "ammo-" + c.Key : "ammo-" + c.Key + "-" + t;
                    case "casing-":
                        return tail == "worn" || tail == "tired" ? "casing-" + c.Key + "-" + tail : "casing-" + c.Key;
                    default:
                        return prefix + c.Key;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- what this world does not make

        /// <summary>The caliber part of a round / corroded round / case / case die path, null for any other path.</summary>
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

        /// <summary>
        /// True when the item (a path of this mod) belongs to the other mode by its own code: in a Simple Ammo world the rounds, corroded rounds, cases and
        /// case dies of the calibers of the pistol and rifle classes; in a classic world the class rounds, corroded rounds, cases, case dies and primers.
        /// </summary>
        public bool IsDirectlyInactive(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (!Enabled && classPrimers.Contains(path)) return true;
            string cal = CaliberOfPath(path);
            if (cal == null) return false;
            if (IsClassKey(cal)) return !Enabled;
            return Enabled && HasClassItems(cal);
        }

        /// <summary>True when the world does not make this item (a path or a full code of this mod; other domains never).</summary>
        public bool IsInactive(string codeOrPath)
        {
            string path = EraLimits.PathOf(codeOrPath);
            if (path == null) return false;
            return IsDirectlyInactive(path) || derived.Contains(path);
        }

        /// <summary>v0.700: items the handbook leaves out in this world: those of the other ammo mode, and in a Simple Ammo world the primers its class primers replace.</summary>
        public bool IsHiddenInHandbook(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (IsDirectlyInactive(path)) return true;
            return Enabled && Data.Classes.Values.Any(c => HasItems(c) && c.PrimersReplaced != null && c.PrimersReplaced.Contains(path));
        }

        /// <summary>
        /// v0.700: where a handbook link to a left-out item goes instead: the class item in a Simple Ammo world ("item-modernarsenal:ammo-9mm" gives
        /// "item-modernarsenal:ammo-pistol"), the Simple Ammo page for a class item in a classic world. Every other page code is returned unchanged.
        /// </summary>
        public string HandbookTarget(string page)
        {
            const string prefix = "item-" + ArsenalIds.ModId + ":";
            if (page == null || !page.StartsWith(prefix, StringComparison.Ordinal)) return page;
            string path = page.Substring(prefix.Length);
            if (!IsHiddenInHandbook(path)) return page;
            return Enabled ? "item-" + ConvertCode(ArsenalIds.ModId + ":" + path) : "modernarsenal-simpleammo";
        }

        /// <summary>The items made inactive by the recipe graph (not by their own code), sorted. For logs and tests.</summary>
        public IReadOnlyList<string> DerivedInactive => derived.OrderBy(s => s, StringComparer.Ordinal).ToList();

        /// <summary>True when the recipe makes an inactive item or needs one (every alternative of an ingredient inactive).</summary>
        public bool IsRecipeInactive(EraRecipe r)
        {
            if (r == null) return false;
            if (r.Output != null && IsInactive(r.Output)) return true;
            foreach (string[] slot in r.Inputs) if (SlotInactive(slot)) return true;
            return false;
        }

        private HashSet<string> universe = new HashSet<string>(StringComparer.Ordinal);

        private bool SlotInactive(string[] alternatives)
        {
            if (alternatives == null || alternatives.Length == 0) return false;
            foreach (string alt in alternatives)
            {
                if (alt == null) return false;
                if (alt.IndexOf('*') < 0) { if (!IsInactive(alt)) return false; continue; }
                bool any = false;
                foreach (string u in universe)
                {
                    if (!EraLimits.Matches(alt, u)) continue;
                    any = true;
                    if (!IsInactive(u)) return false;
                }
                if (!any) return false;
            }
            return true;
        }

        private void Propagate(List<EraRecipe> recipes)
        {
            universe = new HashSet<string>(StringComparer.Ordinal);
            foreach (EraRecipe r in recipes)
            {
                if (r.Output != null && r.Output.IndexOf('*') < 0) universe.Add(r.Output);
                foreach (string[] slot in r.Inputs) foreach (string alt in slot) if (alt != null && alt.IndexOf('*') < 0) universe.Add(alt);
            }
            // only items without a verdict of their own; restoration pseudo recipes ("restore-<gun>") are never inactive
            var candidates = universe.Where(u => !IsDirectlyInactive(u) && !u.StartsWith("restore-", StringComparison.Ordinal)).OrderBy(u => u, StringComparer.Ordinal).ToList();
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 64)
            {
                changed = false;
                var dead = new bool[recipes.Count];
                for (int i = 0; i < recipes.Count; i++) dead[i] = IsRecipeInactive(recipes[i]);
                foreach (string u in candidates)
                {
                    if (derived.Contains(u)) continue;
                    int consumers = 0, deadConsumers = 0;
                    for (int i = 0; i < recipes.Count; i++)
                    {
                        if (!Consumes(recipes[i], u)) continue;
                        consumers++;
                        if (dead[i]) deadConsumers++;
                    }
                    if (consumers > 0 && consumers == deadConsumers) { derived.Add(u); changed = true; }
                }
            }
        }

        private static bool Consumes(EraRecipe r, string path)
        {
            foreach (string[] slot in r.Inputs) foreach (string alt in slot) if (alt != null && EraLimits.Matches(alt, path)) return true;
            return false;
        }

        // ---------------------------------------------------------------- checks

        /// <summary>The calibers of <paramref name="gunCalibers"/> that are in no class and not listed as unchanged (must be empty: unit test).</summary>
        public IReadOnlyList<string> Unmapped(IEnumerable<string> gunCalibers)
        {
            var res = new List<string>();
            foreach (string cal in gunCalibers ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(cal)) continue;
                if (ClassIdOf(cal) != null || Data.Unchanged.Any(u => string.Equals(u, cal, StringComparison.OrdinalIgnoreCase))) continue;
                if (!res.Contains(cal)) res.Add(cal);
            }
            return res;
        }

        /// <summary>The class groups for the era filter: class key -> the calibers of the class (a class is there as soon as any allowed gun uses it).</summary>
        public Dictionary<string, List<string>> EraGroups()
        {
            var g = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (SimpleAmmoClass c in Data.Classes.Values) if (HasItems(c)) g[c.Key] = new List<string>(c.Calibers);
            return g;
        }
    }
}
