using System;
using Vintagestory.API.Common;
using ModernArsenal.Config;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// Effective numbers of one gun stack: base (JSON) -> attachments -> config multipliers -> config per-gun overrides.
    /// Cheap enough to call per shot; do not cache across attachment changes.
    /// Per-gun override keys (ArsenalConfig.GunOverrides["m4a1"]["damage"] = 7):
    /// damage, rpm, hipSpread, adsSpread, recoilPitch, recoilYaw, range, falloffStart, adsZoom, adsTime, noiseRadius,
    /// magSize, reloadTime, headshotMult, minDamageMult, cycleTime.
    /// </summary>
    public class FirearmStats
    {
        public FirearmProps Base;

        public float Damage, HipSpread, AdsSpread, RecoilPitch, RecoilYaw, Range, FalloffStart, AdsZoom, AdsTime, NoiseRadius;
        public int MagSize;
        public bool Suppressed, Laser, ScopeOverlay;

        // Ammo type (see AmmoProps): effective pellet count, penetration, armour tier of a shot and the type's props.
        public int Pellets, Penetration, DamageTier;
        public AmmoProps Ammo = AmmoProps.Default;

        // Extras that the core needs and that config can change.
        public float Rpm, ReloadTime, HeadshotMult, MinDamageMult, CycleTime;

        public float SecondsPerRound => 60f / Math.Max(1f, Rpm);

        public static FirearmStats Compute(ItemStack gun, IWorldAccessor world) => Compute(gun, world, null, null);

        /// <summary>
        /// <paramref name="overrideId"/> / <paramref name="fallbackOverrideId"/> replace the gun id used for GunOverrides (the M203 computes on the M79 stack
        /// but reads "m203" first, then "m79"). Null = the stack's own gun id.
        /// </summary>
        public static FirearmStats Compute(ItemStack gun, IWorldAccessor world, string overrideId, string fallbackOverrideId)
        {
            FirearmProps b = FirearmProps.FromStack(gun);
            ArsenalConfig cfg = ArsenalConfig.Current;

            var s = new FirearmStats
            {
                Base = b,
                Damage = b.Damage,
                HipSpread = b.HipSpread,
                AdsSpread = b.AdsSpread,
                RecoilPitch = b.RecoilPitch,
                RecoilYaw = b.RecoilYaw,
                Range = b.Range,
                FalloffStart = b.FalloffStart,
                AdsZoom = b.AdsZoom,
                AdsTime = b.AdsTime,
                NoiseRadius = b.NoiseRadius,
                ScopeOverlay = b.ScopeOverlay,
                Rpm = b.Rpm,
                ReloadTime = b.ReloadTime,
                HeadshotMult = b.HeadshotMult,
                MinDamageMult = b.MinDamageMult,
                CycleTime = b.CycleTime,
                Pellets = b.Pellets,
                Penetration = b.Penetration,
            };
            float magF = b.MagSize;

            // --- attachments
            if (gun != null && world != null && AttachmentUtil.HasAnyAttachment(gun))
            {
                foreach (string slot in ArsenalAttr.Slots)
                {
                    ItemStack att = AttachmentUtil.GetAttachment(gun, slot, world);
                    if (att == null) continue;
                    AttachmentProps a = AttachmentProps.FromStack(att);
                    if (!a.Valid) continue;

                    if (a.HasAdsZoom && !b.IntegralScope) s.AdsZoom = a.AdsZoom;
                    if (a.ScopeOverlay && !b.IntegralScope) s.ScopeOverlay = true;
                    s.HipSpread *= a.HipSpreadMult;
                    s.AdsSpread *= a.AdsSpreadMult;
                    s.RecoilPitch *= a.RecoilMult;
                    s.RecoilYaw *= a.RecoilMult;
                    magF = a.MagFor(b.GunId, magF);   // v0.700: a real size per gun, else the multiplier
                    s.NoiseRadius *= a.NoiseMult;
                    s.Damage *= a.DamageMult;
                    s.Range *= a.RangeMult;
                    s.FalloffStart *= a.RangeMult;
                    s.AdsTime *= a.AdsTimeMult;
                    s.ReloadTime *= a.ReloadMult;   // v052-heavy: the Thompson drum
                    s.Suppressed |= a.Suppressed;
                    s.Laser |= a.Laser;
                }
            }
            s.MagSize = Math.Max(1, (int)Math.Floor(magF + 1e-4f)); // "rounded down", never below 1

            // --- global config multipliers
            s.Damage *= cfg.GlobalDamageMult;
            s.NoiseRadius *= cfg.NoiseRadiusMult;
            s.RecoilPitch *= cfg.RecoilMult;
            s.RecoilYaw *= cfg.RecoilMult;
            s.HipSpread *= cfg.SpreadMult;
            s.AdsSpread *= cfg.SpreadMult;
            s.ReloadTime *= cfg.ReloadTimeMult;
            s.HeadshotMult = cfg.EnableHeadshots ? s.HeadshotMult * cfg.HeadshotMult : 1f;

            // --- per-gun overrides (replace the final value; "damage" is a base damage and still follows GlobalDamageMult)
            string id = overrideId ?? b.GunId;
            if (cfg.GunOverrides != null && cfg.GunOverrides.Count > 0)
            {
                float v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "damage", out v)) s.Damage = v * cfg.GlobalDamageMult;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "rpm", out v)) s.Rpm = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "hipSpread", out v)) s.HipSpread = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "adsSpread", out v)) s.AdsSpread = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "recoilPitch", out v)) s.RecoilPitch = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "recoilYaw", out v)) s.RecoilYaw = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "range", out v)) s.Range = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "falloffStart", out v)) s.FalloffStart = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "adsZoom", out v)) s.AdsZoom = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "adsTime", out v)) s.AdsTime = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "noiseRadius", out v)) s.NoiseRadius = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "magSize", out v)) s.MagSize = Math.Max(1, (int)Math.Floor(v + 1e-4f));
                if (cfg.TryGetOverride(id, fallbackOverrideId, "reloadTime", out v)) s.ReloadTime = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "headshotMult", out v)) s.HeadshotMult = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "minDamageMult", out v)) s.MinDamageMult = v;
                if (cfg.TryGetOverride(id, fallbackOverrideId, "cycleTime", out v)) s.CycleTime = Math.Max(0f, v);
            }

            // --- ammo type (applied last: it scales whatever the final numbers are)
            if (gun != null && world != null && !b.HasProjectile)
            {
                AmmoProps a = AmmoProps.ForGun(world, b.Caliber, GunStackUtil.EffectiveType(gun));   // v053-simpleammo: a class round fires as the gun's own load
                s.Ammo = a;
                s.Damage *= a.DamageMult;
                s.Range *= a.RangeMult;
                s.FalloffStart *= a.RangeMult;
                s.HipSpread *= a.SpreadMult;
                s.AdsSpread *= a.SpreadMult;
                if (a.MinDamageMult > 0f) s.MinDamageMult = a.MinDamageMult;
                if (a.Pellets > 0) s.Pellets = a.Pellets;
                if (!a.Penetrates) s.Penetration = 0;
                s.DamageTier = a.Tier;
            }
            else s.DamageTier = 3;

            // --- sanity
            s.Rpm = Math.Max(1f, s.Rpm);
            s.Range = Math.Max(1f, s.Range);
            s.FalloffStart = Math.Min(s.Range, Math.Max(0f, s.FalloffStart));
            s.AdsZoom = Math.Max(1f, s.AdsZoom);
            s.AdsTime = Math.Max(0.01f, s.AdsTime);
            s.ReloadTime = Math.Max(0.05f, s.ReloadTime);
            s.Damage = Math.Max(0f, s.Damage);
            s.HipSpread = Math.Max(0f, s.HipSpread);
            s.AdsSpread = Math.Max(0f, s.AdsSpread);
            s.NoiseRadius = Math.Max(0f, s.NoiseRadius);
            return s;
        }
    }
}
