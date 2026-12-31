using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace ModernArsenal.Shared
{
    /// <summary>v06-bayonet: <c>attributes.attachment.bayonet</c> of a bayonet item.</summary>
    public class BayonetProps
    {
        public float Damage = BayonetRules.DefaultDamage, Reach = BayonetRules.DefaultReach, CooldownSec = BayonetRules.DefaultCooldownSec, WearPerHit = BayonetRules.DefaultWearPerHit;
        public int DamageTier = BayonetRules.DefaultDamageTier;
    }

    /// <summary>v0.700: how an attachment looks on one gun: a shape in the gun's own coordinates and textures, in place of the gun elements <see cref="Hide"/>.</summary>
    public class AttachmentGunModel
    {
        public string Shape;
        public string[] Hide = Array.Empty<string>();
    }

    /// <summary>Static (JSON) properties of an attachment: every field of <c>attributes.attachment</c>.</summary>
    public class AttachmentProps
    {
        /// <summary>False when the collectible is not an attachment.</summary>
        public bool Valid;

        /// <summary>"optic" | "muzzle" | "magazine" | "underbarrel" | "bayonet"</summary>
        public string Slot = "";
        /// <summary>Gun categories this attachment fits ("pistol","smg","rifle","shotgun","sniper","lmg").</summary>
        public string[] Compatible = Array.Empty<string>();

        /// <summary>Optic: replaces the gun's adsZoom when &gt; 0.</summary>
        public float AdsZoom = 0f;
        public bool ScopeOverlay;

        public float HipSpreadMult = 1f;
        public float AdsSpreadMult = 1f;
        public float RecoilMult = 1f;
        public float MagMult = 1f;
        /// <summary>v0.700: magazine size per gun id (the extended magazine: 10 in the M1911A1, 40 in the M4A1); null = <see cref="MagMult"/> for every gun.</summary>
        public Dictionary<string, int> MagSizes;
        public float NoiseMult = 1f;
        public float DamageMult = 1f;
        public float RangeMult = 1f;
        public float AdsTimeMult = 1f;
        public bool Suppressed;
        public bool Laser;

        /// <summary>v06-bayonet: gun ids this attachment fits (empty = every gun of the compatible categories).</summary>
        public string[] CompatibleGuns = Array.Empty<string>();
        /// <summary>0.520: gun ids this attachment does NOT fit although their category does (the laser: the 1920s-30s guns, older than lasers).</summary>
        public string[] ExcludeGuns = Array.Empty<string>();
        /// <summary>v06-bayonet: slots that must be empty while this one is fitted (a bayonet needs the muzzle free).</summary>
        public string[] BlocksSlots = Array.Empty<string>();
        /// <summary>v06-bayonet: thrust numbers of a bayonet (null = not a bayonet).</summary>
        public BayonetProps Bayonet;
        /// <summary>v052-heavy: gun shape elements this attachment replaces (the Thompson's stick magazine under the 50-round drum).</summary>
        public string[] HideGunElements = Array.Empty<string>();
        /// <summary>v0.700: the attachment's own model per gun id (the extended magazine: each gun's magazine, longer); null = its item shape at the mount point.</summary>
        public Dictionary<string, AttachmentGunModel> GunModels;
        /// <summary>v0.700: size of the fitted item shape per gun category (the laser and the suppressor are smaller on a pistol); null = as modelled.</summary>
        public Dictionary<string, float> ScaleByCategory;

        /// <summary>v0.700: the attachment's own model for a gun, or null.</summary>
        public AttachmentGunModel ModelFor(string gunId) => gunId != null && GunModels != null && GunModels.TryGetValue(gunId, out AttachmentGunModel m) && !string.IsNullOrEmpty(m?.Shape) ? m : null;

        /// <summary>v0.700: the gun elements this attachment takes the place of on a gun.</summary>
        public string[] HideFor(string gunId) => ModelFor(gunId)?.Hide ?? HideGunElements;

        /// <summary>v0.700: size of the fitted item shape on a gun of a category (1 = as modelled).</summary>
        public float ScaleFor(string category) => category != null && ScaleByCategory != null && ScaleByCategory.TryGetValue(category, out float s) && s > 0f ? s : 1f;

        /// <summary>v052-heavy: reload time multiplier (the drum: x1.5 of the stick magazine).</summary>
        public float ReloadMult = 1f;

        public bool HasAdsZoom => AdsZoom > 0f;

        /// <summary>v0.700: the magazine size with this attachment on a gun: its own number for that gun, else (a gun of another mod) <see cref="MagMult"/> times <paramref name="mag"/>.</summary>
        public float MagFor(string gunId, float mag) => gunId != null && MagSizes != null && MagSizes.TryGetValue(gunId, out int n) && n > 0 ? n : mag * MagMult;

        /// <summary>v06-integration: the one gun-restriction rule. <c>attachment.compatibleGuns</c> (gun ids, case-insensitive) limits an attachment to those guns
        /// (the bayonets, the M203); empty or missing = every gun of a <see cref="Compatible"/> category.</summary>
        public bool FitsGun(string gunId) => FitsGun(CompatibleGuns, gunId) && !Excludes(gunId);

        /// <summary>0.520: true when <c>attachment.excludeGuns</c> names this gun (case-insensitive).</summary>
        public bool Excludes(string gunId) => Excludes(ExcludeGuns, gunId);

        public static bool Excludes(string[] excludeGuns, string gunId)
        {
            if (excludeGuns == null || excludeGuns.Length == 0 || gunId == null) return false;
            return Array.Exists(excludeGuns, g => string.Equals(g, gunId, StringComparison.OrdinalIgnoreCase));
        }

        public static bool FitsGun(string[] compatibleGuns, string gunId)
        {
            if (compatibleGuns == null || compatibleGuns.Length == 0) return true;
            if (gunId == null) return false;
            return Array.Exists(compatibleGuns, g => string.Equals(g, gunId, StringComparison.OrdinalIgnoreCase));
        }

        public bool FitsCategory(string category)
        {
            if (Compatible == null || category == null) return false;
            return Array.IndexOf(Compatible, category) >= 0;
        }

        // ---------------------------------------------------------------- cache

        private static readonly ConditionalWeakTable<CollectibleObject, AttachmentProps> cache = new ConditionalWeakTable<CollectibleObject, AttachmentProps>();

        /// <summary>Never returns null (Valid=false when not an attachment).</summary>
        public static AttachmentProps FromCollectible(CollectibleObject collectible)
        {
            if (collectible == null) return new AttachmentProps();
            return cache.GetValue(collectible, Parse);
        }

        public static AttachmentProps FromStack(ItemStack stack) => FromCollectible(stack?.Collectible);

        private static AttachmentProps Parse(CollectibleObject c)
        {
            var p = new AttachmentProps();
            JsonObject j = c.Attributes?["attachment"];
            if (j == null || !j.Exists) return p;
            p.Valid = true;

            p.Slot = j["slot"].AsString("").ToLowerInvariant();
            string[] compat = j["compatible"].AsArray<string>(null);
            if (compat != null) p.Compatible = compat;

            p.AdsZoom = j["adsZoom"].AsFloat(0f);
            p.ScopeOverlay = j["scopeOverlay"].AsBool(false);
            p.HipSpreadMult = j["hipSpreadMult"].AsFloat(1f);
            p.AdsSpreadMult = j["adsSpreadMult"].AsFloat(1f);
            p.RecoilMult = j["recoilMult"].AsFloat(1f);
            p.MagMult = j["magMult"].AsFloat(1f);
            Dictionary<string, int> sizes = j["magSizes"].Exists ? j["magSizes"].AsObject<Dictionary<string, int>>(null) : null;   // v0.700
            if (sizes != null && sizes.Count > 0) p.MagSizes = new Dictionary<string, int>(sizes, StringComparer.OrdinalIgnoreCase);
            p.NoiseMult = j["noiseMult"].AsFloat(1f);
            p.DamageMult = j["damageMult"].AsFloat(1f);
            p.RangeMult = j["rangeMult"].AsFloat(1f);
            p.AdsTimeMult = j["adsTimeMult"].AsFloat(1f);
            p.Suppressed = j["suppressed"].AsBool(false);
            p.Laser = j["laser"].AsBool(false);
            // v06-bayonet
            p.CompatibleGuns = j["compatibleGuns"].AsArray<string>(null) ?? Array.Empty<string>();
            p.ExcludeGuns = j["excludeGuns"].AsArray<string>(null) ?? Array.Empty<string>();   // 0.520
            p.BlocksSlots = j["blocksSlots"].AsArray<string>(null) ?? Array.Empty<string>();
            p.HideGunElements = j["hideGunElements"].AsArray<string>(null) ?? Array.Empty<string>();   // v052-heavy
            p.ReloadMult = j["reloadMult"].AsFloat(1f);   // v052-heavy
            if (j["gunModels"].Exists && j["gunModels"].AsObject<Dictionary<string, AttachmentGunModel>>(null) is { Count: > 0 } models)   // v0.700
                p.GunModels = new Dictionary<string, AttachmentGunModel>(models, StringComparer.OrdinalIgnoreCase);
            if (j["scaleByCategory"].Exists && j["scaleByCategory"].AsObject<Dictionary<string, float>>(null) is { Count: > 0 } scales)
                p.ScaleByCategory = new Dictionary<string, float>(scales, StringComparer.OrdinalIgnoreCase);
            JsonObject bj = j["bayonet"];
            if (bj != null && bj.Exists)
                p.Bayonet = new BayonetProps
                {
                    Damage = bj["damage"].AsFloat(BayonetRules.DefaultDamage),
                    Reach = bj["reach"].AsFloat(BayonetRules.DefaultReach),
                    CooldownSec = bj["cooldown"].AsFloat(BayonetRules.DefaultCooldownSec),
                    DamageTier = bj["damageTier"].AsInt(BayonetRules.DefaultDamageTier),
                    WearPerHit = bj["wearPerHit"].AsFloat(BayonetRules.DefaultWearPerHit),
                };
            return p;
        }
    }
}
