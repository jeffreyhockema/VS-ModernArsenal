using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Util;

namespace ModernArsenal.Gore.Shared
{
    /// <summary>
    /// FROZEN CONTRACT (schema of config/gore/materials.json, see docs/GORE_ARCHITECTURE.md §5.1). One gore material: what a body
    /// bleeds / sheds when hit. Colours are [r, g, b] 0..255 (particles use ColorUtil.ToRgba(a, r, g, b)).
    /// </summary>
    public class GoreMaterial
    {
        [JsonIgnore] public string Code;
        /// <summary>Main fluid colour (sprays, splats, drips). null = no fluid (wood, stone).</summary>
        public int[] Fluid;
        /// <summary>Darker shade (mist core, dried splats, wound centres).</summary>
        public int[] FluidDark;
        /// <summary>Optional emissive glint mixed into sprays (temporal dust: cyan).</summary>
        public int[] Glint;
        public float GlintChance;
        /// <summary>Spawn fine mist quads with the droplets.</summary>
        public bool Mist = true;
        /// <summary>Sparks (VertexFlags 255 + light) on hit: mechanical bodies, steel.</summary>
        public bool Sparks;
        /// <summary>Solid debris on hit: "splinters" (wood), "scrap" (metal), "chips" (stone), null = none.</summary>
        public string Debris;
        /// <summary>v0.5: optional debris particle colours [r, g, b] (paper, clay, bone...); null = the colours of the Debris kind.</summary>
        public int[] DebrisColor;
        public int[] DebrisColorDark;
        /// <summary>Decal-atlas cell prefixes (W2/W4): splats "splat-blood-*", wounds "wound-flesh-*", holes "hole-wood-*".</summary>
        public string SplatSet = "blood";
        public string WoundSet = "flesh";
        /// <summary>Gib chunk family for generic chunks ("flesh", "ichor", "scrap") (W3/W4 assets).</summary>
        public string ChunkSet = "flesh";
        /// <summary>Can this material be severed / gibbed at all (wood dummy: false).</summary>
        public bool Dismember = true;
        /// <summary>Wounded bodies drip / leave a trail.</summary>
        public bool Trail = true;
        /// <summary>Surface splats from sprays.</summary>
        public bool Splats = true;
        /// <summary>Sound overrides (asset paths); null = GoreIds defaults.</summary>
        public string HitSound;
        public string HeavySound;
        public string GibSound;
        /// <summary>Spray size multiplier (bigger bodies, thicker fluid).</summary>
        public float SprayMult = 1f;
    }

    /// <summary>One entity rule: first match wins (domain-qualified wildcard, e.g. "game:drifter-*").</summary>
    public class GoreEntityRule
    {
        public string Match;
        public string Material;
        /// <summary>Optional: never sever / gib this entity even if the material allows it (bosses).</summary>
        public bool NoDismember;
        /// <summary>Optional: never apply gore at all (flying insects, fish).</summary>
        public bool Ignore;
    }

    /// <summary>Block material (EnumBlockMaterial name) -> impact look on blocks (W2).</summary>
    public class GoreBlockSurface
    {
        /// <summary>Decal-atlas cell prefix of the bullet hole ("hole-stone"); null = no hole (leaves, plants).</summary>
        public string Hole;
        /// <summary>Particles: "chips", "splinters", "dirt", "sparks", "snow", "glass", "dust".</summary>
        public string Particles = "dust";
        /// <summary>Can fluid splats stick here.</summary>
        public bool AcceptsSplats = true;
        /// <summary>Hole size multiplier (soft materials leave smaller marks).</summary>
        public float HoleScale = 1f;
    }

    /// <summary>File schema of config/gore/materials.json.</summary>
    public class GoreMaterialsFile
    {
        public Dictionary<string, GoreMaterial> Materials = new Dictionary<string, GoreMaterial>();
        public List<GoreEntityRule> Entities = new List<GoreEntityRule>();
        public Dictionary<string, GoreBlockSurface> Blocks = new Dictionary<string, GoreBlockSurface>();
        /// <summary>Material used when no rule matches (null = the entity gets no gore).</summary>
        public string Default = "blood";
    }

    /// <summary>
    /// Both sides: the merged materials table. Every domain's config/gore/materials.json is loaded; files from OTHER domains are
    /// merged first so their entity rules win over ours (modders just ship their own file). Resolve results are cached per entity code.
    /// Thread-safe for reads after <see cref="Load"/>.
    /// </summary>
    public sealed class GoreMaterialTable
    {
        public static GoreMaterialTable Current { get; private set; } = new GoreMaterialTable();

        public readonly Dictionary<string, GoreMaterial> Materials = new Dictionary<string, GoreMaterial>(StringComparer.OrdinalIgnoreCase);
        public readonly List<GoreEntityRule> Rules = new List<GoreEntityRule>();
        public readonly Dictionary<string, GoreBlockSurface> Blocks = new Dictionary<string, GoreBlockSurface>(StringComparer.OrdinalIgnoreCase);
        public string Default = "blood";

        private readonly Dictionary<string, GoreEntityRule> cache = new Dictionary<string, GoreEntityRule>();
        private readonly object cacheLock = new object();

        /// <summary>Loads and merges all domains. Never throws (bad files are logged as Warnings and skipped).</summary>
        public static GoreMaterialTable Load(ICoreAPI api)
        {
            var t = new GoreMaterialTable();
            try
            {
                List<IAsset> assets = api.Assets.GetMany(GoreIds.MaterialsAsset, null, true);
                // other domains first (their rules win), ours last
                assets.Sort((a, b) => (a.Location.Domain == ArsenalIdsShim.ModId ? 1 : 0).CompareTo(b.Location.Domain == ArsenalIdsShim.ModId ? 1 : 0));
                foreach (IAsset a in assets)
                {
                    if (!a.Location.Path.Equals(GoreIds.MaterialsAsset, StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        GoreMaterialsFile f = a.ToObject<GoreMaterialsFile>();
                        if (f == null) continue;
                        if (f.Materials != null)
                            foreach (var kv in f.Materials)
                                if (kv.Value != null && !t.Materials.ContainsKey(kv.Key)) { kv.Value.Code = kv.Key; t.Materials[kv.Key] = kv.Value; }
                        if (f.Entities != null) foreach (GoreEntityRule r in f.Entities) if (r?.Match != null) t.Rules.Add(r);
                        if (f.Blocks != null) foreach (var kv in f.Blocks) if (kv.Value != null && !t.Blocks.ContainsKey(kv.Key)) t.Blocks[kv.Key] = kv.Value;
                        if (a.Location.Domain == ArsenalIdsShim.ModId && f.Default != null) t.Default = f.Default;
                    }
                    catch (Exception e) { api.Logger.Warning("[ModernArsenal] Gore materials file {0} skipped: {1}", a.Location, e.Message); }
                }
            }
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] Gore materials could not be loaded: {0}", e.Message); }
            Current = t;
            return t;
        }

        /// <summary>The matching rule for an entity code (null = default material applies). Cached.</summary>
        public GoreEntityRule RuleFor(AssetLocation entityCode)
        {
            if (entityCode == null) return null;
            string key = entityCode.ToString();
            lock (cacheLock)
            {
                if (cache.TryGetValue(key, out GoreEntityRule hit)) return hit;
                GoreEntityRule found = null;
                foreach (GoreEntityRule r in Rules)
                {
                    if (WildcardUtil.Match(new AssetLocation(r.Match), entityCode)) { found = r; break; }
                }
                cache[key] = found;
                return found;
            }
        }

        /// <summary>The material of an entity (WatchedAttribute override first), or null when the entity gets no gore.</summary>
        public GoreMaterial Resolve(Entity e)
        {
            if (e == null) return null;
            string over = e.WatchedAttributes?.GetString(GoreIds.AttrMaterial);
            if (over != null && Materials.TryGetValue(over, out GoreMaterial m0)) return m0;
            GoreEntityRule r = RuleFor(e.Code);
            if (r != null && r.Ignore) return null;
            string code = r?.Material ?? Default;
            return code != null && Materials.TryGetValue(code, out GoreMaterial m) ? m : null;
        }

        public GoreMaterial Get(string code) => code != null && Materials.TryGetValue(code, out GoreMaterial m) ? m : null;

        /// <summary>True when this entity may be severed / gibbed (material + rule; players never).</summary>
        public bool CanDismember(Entity e)
        {
            if (e == null || e is EntityPlayer) return false;
            GoreEntityRule r = RuleFor(e.Code);
            if (r != null && (r.NoDismember || r.Ignore)) return false;
            return Resolve(e)?.Dismember ?? false;
        }

        public GoreBlockSurface Surface(EnumBlockMaterial m) => Blocks.TryGetValue(m.ToString(), out GoreBlockSurface s) ? s : null;
    }

    /// <summary>Avoids a dependency of the frozen contracts on ModernArsenal.Shared.ArsenalIds' file layout.</summary>
    internal static class ArsenalIdsShim
    {
        public const string ModId = "modernarsenal";
    }
}
