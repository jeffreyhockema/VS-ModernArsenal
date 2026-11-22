using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Util;

namespace ModernArsenal.Gore.Shared
{
    /// <summary>
    /// FROZEN CONTRACT (schema of config/gore/parts/*.json, docs/GORE_ARCHITECTURE.md §5.3). Which subtrees of a creature's shape
    /// can come off. Element names are the shape's element names (case-insensitive, like Shape.GetElementByName).
    /// </summary>
    public class GorePart
    {
        /// <summary>Stable code stored in WatchedAttributes ("head", "legFL", "legFR", "legHL", "legHR", "armL", "armR", "tail"...).</summary>
        public string Code;
        /// <summary>Root element of the severable subtree; everything below it comes off with it.</summary>
        public string Root;
        /// <summary>"head", "limb", "tail", "other": sever rules (head = headshots) and gib selection.</summary>
        public string Kind = "limb";
        /// <summary>Share of the creature's harvest this piece carries (the corpse loses it). Sum over parts should stay &lt; 0.6.</summary>
        public float HarvestShare = 0.08f;
        /// <summary>Element the stump wound is placed on (default: the root's parent).</summary>
        public string StumpOn;
        /// <summary>false = this part never comes off by itself (only with a full gib).</summary>
        public bool Severable = true;
    }

    public class GorePartMap
    {
        /// <summary>Entity code wildcards this map applies to ("game:wolf-*"). Checked before Shapes.</summary>
        public string[] Entities;
        /// <summary>Shape location wildcards ("game:entity/animal/mammal/wolf/*").</summary>
        public string[] Shapes;
        public List<GorePart> Parts = new List<GorePart>();
        /// <summary>Elements that make up the torso (generic chunks spawn there on a gib; never severed alone).</summary>
        public string[] Torso;
        /// <summary>
        /// Generic chunks on a full gib (scaled with hitbox volume by W3). On a full gib the corpse is removed and the whole harvest
        /// is distributed: every not-yet-severed part keeps its HarvestShare, the chunks split the remainder (1 - sum) equally.
        /// </summary>
        public int GibChunks = 4;
        /// <summary>
        /// v0.5 (precise hits): element names whose whole subtrees are the HEADSHOT zone. null = the elements of the "head" parts,
        /// minus their neck elements (names starting with "neck"); no head part either = the element-name heuristic
        /// (head / skull and everything below; nothing found = the old hitbox rule). [] = no weak spot (never a headshot).
        /// </summary>
        public string[] Headshot;
        /// <summary>v0.5: mod id this map belongs to (maps for other mods' creatures); the map is skipped unless that mod is loaded.</summary>
        public string RequiresMod;

        public GorePart Part(string code)
        {
            if (code == null) return null;
            foreach (GorePart p in Parts) if (string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }
    }

    /// <summary>Both sides: all part maps of all domains; lookup by entity code, then by shape location. Cached.</summary>
    public sealed class GorePartMapTable
    {
        public static GorePartMapTable Current { get; private set; } = new GorePartMapTable();

        public readonly List<GorePartMap> Maps = new List<GorePartMap>();
        /// <summary>Maps skipped because their RequiresMod is not loaded (info for /arsenal status and the boot log).</summary>
        public int SkippedForMissingMods;
        private readonly Dictionary<string, GorePartMap> cache = new Dictionary<string, GorePartMap>();
        private readonly object cacheLock = new object();

        public static GorePartMapTable Load(ICoreAPI api)
        {
            var t = new GorePartMapTable();
            try
            {
                List<IAsset> assets = api.Assets.GetMany(GoreIds.PartMapsFolder, null, true);
                assets.Sort((a, b) => (a.Location.Domain == ArsenalIdsShim.ModId ? 1 : 0).CompareTo(b.Location.Domain == ArsenalIdsShim.ModId ? 1 : 0));
                foreach (IAsset a in assets)
                {
                    if (!a.Location.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        GorePartMap m = a.ToObject<GorePartMap>();
                        if (m?.Parts == null) continue;
                        if (!string.IsNullOrEmpty(m.RequiresMod) && api.ModLoader?.IsModEnabled(m.RequiresMod) != true) { t.SkippedForMissingMods++; continue; }
                        t.Maps.Add(m);
                    }
                    catch (Exception e) { api.Logger.Warning("[ModernArsenal] Gore part map {0} skipped: {1}", a.Location, e.Message); }
                }
            }
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] Gore part maps could not be loaded: {0}", e.Message); }
            Current = t;
            return t;
        }

        /// <summary>The part map of an entity (null = no severable parts known; W3 may fall back to its name heuristic).</summary>
        public GorePartMap For(Entity e)
        {
            if (e?.Code == null || e is EntityPlayer) return null;
            string key = e.Code.ToString();
            lock (cacheLock)
            {
                if (cache.TryGetValue(key, out GorePartMap hit)) return hit;
                GorePartMap found = null;
                AssetLocation shape = e.Properties?.Client?.Shape?.Base;
                // v0.5: entity-code maps first across ALL maps (a mod creature that reuses a vanilla shape gets its own map), then shapes
                foreach (GorePartMap m in Maps)
                {
                    if (m.Entities != null) foreach (string w in m.Entities) if (WildcardUtil.Match(new AssetLocation(w), e.Code)) { found = m; break; }
                    if (found != null) break;
                }
                if (found == null && shape != null)
                {
                    foreach (GorePartMap m in Maps)
                    {
                        if (m.Shapes != null) foreach (string w in m.Shapes) if (WildcardUtil.Match(new AssetLocation(w), shape)) { found = m; break; }
                        if (found != null) break;
                    }
                }
                cache[key] = found;
                return found;
            }
        }
    }
}
