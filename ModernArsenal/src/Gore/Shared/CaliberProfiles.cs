using System;
using System.Collections.Generic;
using Vintagestory.API.Common;

namespace ModernArsenal.Gore.Shared
{
    /// <summary>
    /// FROZEN CONTRACT (schema of config/gore/calibers.json, docs/GORE_ARCHITECTURE.md §5.2). How a round behaves in flesh.
    /// Chances are 0..1 and are multiplied by GoreServerConfig.SeverChanceMult. The SERVER rolls every chance (world.Rand);
    /// clients only use the visual numbers.
    /// </summary>
    public class CaliberProfile
    {
        public string Code;
        public CaliberClass Class = CaliberClass.Intermediate;
        /// <summary>Spray size / particle count multiplier (pistol 0.6, rifle 1, .50 BMG 2.2).</summary>
        public float SprayScale = 1f;
        /// <summary>Entry wound diameter in blocks (body scale).</summary>
        public float WoundSize = 0.08f;
        /// <summary>Exit wound size multiplier.</summary>
        public float ExitWoundMult = 1.8f;
        /// <summary>The round exits when the body is thinner than this along the shot (blocks). 0 = never exits (unless it penetrates).</summary>
        public float ExitThickness = 0.9f;
        /// <summary>Chance a KILLING hit on a limb element severs that limb.</summary>
        public float SeverLimbOnKill;
        /// <summary>
        /// Up to v0.3: chance a killing headshot cut the head off as an intact piece. Ignored since v0.4 (heads never come off
        /// whole; see the HeadBurst* fields). Kept so old calibers.json files still load.
        /// </summary>
        public float SeverHeadOnKill;
        /// <summary>
        /// v0.4. Chance a killing round that strikes a head element directly BURSTS the head (head hidden, skull / meat bits, blood,
        /// neck stump) instead of leaving only wounds. Pistol and Intermediate classes never burst a head, whatever the file says.
        /// </summary>
        public float HeadBurstChance;
        /// <summary>HeadBurstChance only applies within this distance (blocks); 0 = any distance.</summary>
        public float HeadBurstRange;
        /// <summary>Within this distance (blocks) a killing direct head hit always bursts the head (0 = no point-blank rule).</summary>
        public float HeadBurstPointBlank;
        /// <summary>Pellets that must strike the head in the same shot (buckshot); 1 for single projectiles.</summary>
        public int HeadBurstMinPellets = 1;
        /// <summary>Chance a hit on a corpse severs the struck part (corpse shooting).</summary>
        public float SeverOnCorpse;
        /// <summary>Chance a killing torso hit bursts the body into chunks (.50 BMG).</summary>
        public float GibOnKill;
        /// <summary>Severing / gibbing needs at least this much damage in the event (stops a 9mm graze from severing).</summary>
        public float MinSeverDamage = 10f;
        /// <summary>Buckshot: the sever chances only apply within this distance (blocks), 0 = always.</summary>
        public float MaxSeverDistance;
    }

    /// <summary>Calibre/ammo type -> profile. File: { "profiles": { "556": {...}, "12ga-slug": {...} }, "explosive": {...} }.</summary>
    public class CaliberProfilesFile
    {
        public Dictionary<string, CaliberProfile> Profiles = new Dictionary<string, CaliberProfile>();
        /// <summary>Explosion kills (rockets, frag grenades): gib chance by falloff (1 = at the centre).</summary>
        public ExplosionGoreProfile Explosive = new ExplosionGoreProfile();
    }

    public class ExplosionGoreProfile
    {
        /// <summary>A kill with falloff &gt;= this gibs the body (direct hit / near the centre).</summary>
        public float GibFalloff = 0.55f;
        /// <summary>A kill with falloff &gt;= this (but below GibFalloff) severs 1..MaxSevered random limbs.</summary>
        public float SeverFalloff = 0.25f;
        public int MaxSevered = 2;
        /// <summary>Generic chunks spawned on a full gib in addition to the limbs (scaled by body size).</summary>
        public int GibChunks = 5;
        public float ScorchRadiusMult = 0.6f;
    }

    /// <summary>Both sides. Lookup order: "&lt;caliber&gt;-&lt;ammoType&gt;" (e.g. "12ga-slug"), then "&lt;caliber&gt;", then a neutral profile.</summary>
    public sealed class CaliberProfileTable
    {
        public static CaliberProfileTable Current { get; private set; } = new CaliberProfileTable();

        public readonly Dictionary<string, CaliberProfile> Profiles = new Dictionary<string, CaliberProfile>(StringComparer.OrdinalIgnoreCase);
        public ExplosionGoreProfile Explosive = new ExplosionGoreProfile();
        public static readonly CaliberProfile Neutral = new CaliberProfile { Code = "neutral" };

        public static CaliberProfileTable Load(ICoreAPI api)
        {
            var t = new CaliberProfileTable();
            try
            {
                IAsset a = api.Assets.TryGet(new AssetLocation(ArsenalIdsShim.ModId, GoreIds.CalibersAsset));
                CaliberProfilesFile f = a?.ToObject<CaliberProfilesFile>();
                if (f?.Profiles != null) foreach (var kv in f.Profiles) if (kv.Value != null) { kv.Value.Code = kv.Key; t.Profiles[kv.Key] = kv.Value; }
                if (f?.Explosive != null) t.Explosive = f.Explosive;
            }
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] {0} could not be loaded: {1}", GoreIds.CalibersAsset, e.Message); }
            Current = t;
            return t;
        }

        public CaliberProfile For(string caliber, string ammoType)
        {
            if (string.IsNullOrEmpty(caliber)) return Neutral;
            if (!string.IsNullOrEmpty(ammoType) && Profiles.TryGetValue(caliber + "-" + ammoType, out CaliberProfile p)) return p;
            return Profiles.TryGetValue(caliber, out p) ? p : Neutral;
        }
    }
}
