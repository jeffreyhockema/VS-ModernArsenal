using System;
using System.Runtime.CompilerServices;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace ModernArsenal.Shared
{
    /// <summary>Static (JSON) properties of an attachment: every field of <c>attributes.attachment</c>.</summary>
    public class AttachmentProps
    {
        /// <summary>False when the collectible is not an attachment.</summary>
        public bool Valid;

        /// <summary>"optic" | "muzzle" | "magazine" | "underbarrel"</summary>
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
        public float NoiseMult = 1f;
        public float DamageMult = 1f;
        public float RangeMult = 1f;
        public float AdsTimeMult = 1f;
        public bool Suppressed;
        public bool Laser;

        public bool HasAdsZoom => AdsZoom > 0f;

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

        public static void ClearCache() => cache.Clear();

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
            p.NoiseMult = j["noiseMult"].AsFloat(1f);
            p.DamageMult = j["damageMult"].AsFloat(1f);
            p.RangeMult = j["rangeMult"].AsFloat(1f);
            p.AdsTimeMult = j["adsTimeMult"].AsFloat(1f);
            p.Suppressed = j["suppressed"].AsBool(false);
            p.Laser = j["laser"].AsBool(false);
            return p;
        }
    }
}
