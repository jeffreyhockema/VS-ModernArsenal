using System;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Launchers
{
    /// <summary>v06-launchers: the launcher-only fields of an attachment's <c>attributes.attachment</c> (grenadeLauncher, swayMult, reloadTime, muzzle;
    /// the gun restriction is the shared <c>compatibleGuns</c>, see AttachmentProps.FitsGun).</summary>
    public sealed class GlAttachmentProps
    {
        public bool GrenadeLauncher;
        /// <summary>View-model sway multiplier while fitted (weight).</summary>
        public float SwayMult = 1f;
        /// <summary>Seconds to load one round into the launcher.</summary>
        public float ReloadTime = 2.6f;
        /// <summary>Launcher muzzle relative to the attachment's mount origin, shape units (FX).</summary>
        public Vec3f Muzzle = new Vec3f(3.4f, -1.3f, 0f);

        public static readonly GlAttachmentProps None = new GlAttachmentProps();
        private static readonly ConditionalWeakTable<CollectibleObject, GlAttachmentProps> cache = new ConditionalWeakTable<CollectibleObject, GlAttachmentProps>();

        public static GlAttachmentProps From(CollectibleObject c) => c == null ? None : cache.GetValue(c, Parse);

        private static GlAttachmentProps Parse(CollectibleObject c)
        {
            var p = new GlAttachmentProps();
            JsonObject j = c.Attributes?["attachment"];
            if (j == null || !j.Exists) return p;
            p.GrenadeLauncher = j["grenadeLauncher"].AsBool(false);
            p.SwayMult = Math.Max(0.1f, j["swayMult"].AsFloat(1f));
            p.ReloadTime = Math.Max(0.3f, j["reloadTime"].AsFloat(p.ReloadTime));
            float[] m = j["muzzle"].AsArray<float>(null);
            if (m != null && m.Length >= 3) p.Muzzle = new Vec3f(m[0], m[1], m[2]);
            return p;
        }
    }

    /// <summary>v06-launchers: lookups shared by the server authority, the client controller, tooltips and the bench.</summary>
    public static class LauncherUtil
    {
        // v06-integration: the gun restriction (attachment.compatibleGuns, the M203: M4A1 only) is AttachmentProps.FitsGun, shared with the bayonets.

        /// <summary>The fitted under-barrel grenade launcher of <paramref name="gun"/>, or null.</summary>
        public static GlAttachmentProps FittedGl(ItemStack gun, IWorldAccessor world)
        {
            if (gun == null || !AttachmentUtil.HasAnyAttachment(gun)) return null;
            ItemStack att = AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotUnderbarrel, world);
            GlAttachmentProps p = GlAttachmentProps.From(att?.Collectible);
            return p.GrenadeLauncher ? p : null;
        }

        /// <summary>The M203 attachment item (its muzzle point is the observers' flash position), null without it.</summary>
        public static Item M203Item(IWorldAccessor world) => world?.GetItem(new AssetLocation(ArsenalIds.ModId, LauncherIds.M203Code));

        /// <summary>The launcher muzzle in gun shape units: the host gun's underbarrel mount plus the attachment's muzzle offset. Null when the gun has no underbarrel mount.</summary>
        public static Vec3f GlMuzzleMount(float[] underbarrel, GlAttachmentProps gl)
            => underbarrel == null || underbarrel.Length < 3 || gl == null ? null : new Vec3f(underbarrel[0] + gl.Muzzle.X, underbarrel[1] + gl.Muzzle.Y, underbarrel[2] + gl.Muzzle.Z);

        public static bool HasGl(ItemStack gun, IWorldAccessor world) => FittedGl(gun, world) != null;

        /// <summary>The held gun is in GL mode (launcher fitted and the mode index on the launcher).</summary>
        public static bool IsGlMode(ItemStack gun, FirearmProps props, IWorldAccessor world, int modeIndex)
            => props != null && HasGl(gun, world) && GlModes.IsGl(modeIndex, props.FireModes.Length, true);

        public static bool IsGlMode(ItemStack gun, FirearmProps props, IWorldAccessor world)
            => IsGlMode(gun, props, world, GunStackUtil.GetModeIndex(gun));

        /// <summary>Server switch + DisabledGuns ("m79", "m203").</summary>
        public static bool Allowed(string launcherId)
        {
            ArsenalConfig cfg = ArsenalConfig.Current;
            return cfg.Launchers.Enabled && !cfg.IsGunDisabled(launcherId);
        }

        private static readonly ConcurrentDictionary<string, string> projectiles = new ConcurrentDictionary<string, string>();

        /// <summary>Entity code a round of (caliber, type) is fired as (attributes.ammo.projectile, the M406), or null (a ballistic load: buckshot).</summary>
        public static string ProjectileOf(IWorldAccessor world, string caliber, string type)
        {
            if (world == null || !LauncherIds.IsLauncherCaliber(caliber)) return null;
            string key = caliber + "|" + AmmoTypes.Normalize(type);
            if (projectiles.TryGetValue(key, out string hit)) return hit.Length == 0 ? null : hit;
            Item item = AmmoUtil.AmmoItem(world, caliber, type);
            if (item == null) return null;
            string code = item.Attributes?["ammo"]?["projectile"].AsString(null) ?? "";
            projectiles[key] = code;
            return code.Length == 0 ? null : code;
        }

        /// <summary>The round that fires next from a 40 mm gun (the loaded type) is a lobbed grenade.</summary>
        public static bool FiresGrenade(ItemStack gun, FirearmProps props, IWorldAccessor world)
            => props != null && LauncherIds.IsLauncherCaliber(props.Caliber) && GunStackUtil.GetAmmo(gun) > 0
               && ProjectileOf(world, props.Caliber, GunStackUtil.GetLoadedType(gun)) != null;

        /// <summary>The M79 item: its props are the ballistic profile of every 40 mm launch (the M203 shares the round and the velocity).</summary>
        public static Item M79(IWorldAccessor world) => world?.GetItem(new AssetLocation(ArsenalIds.ModId, LauncherIds.M79Code));

        /// <summary>Effective numbers for a 40 mm shot of <paramref name="type"/> from the M203 (the M79's stats with that round loaded). Null without the M79 item.</summary>
        public static FirearmStats GlStats(IWorldAccessor world, string type, out FirearmProps props)
        {
            props = null;
            Item m79 = M79(world);
            if (m79 == null) return null;
            props = FirearmProps.FromCollectible(m79);
            var s = new ItemStack(m79);
            GunStackUtil.SetAmmo(s, 1);
            GunStackUtil.SetLoadedType(s, type);
            return FirearmStats.Compute(s, world, ArsenalConfig.M203OverrideId, LauncherIds.M79Id);   // v052-gapfix: GunOverrides "m203", then "m79" per key
        }

        /// <summary>Leaf range in use: the M79's zero (ma:zero) or the M203's own (ma:glzero).</summary>
        public static int LeafRange(ItemStack gun, bool gl)
            => LeafSight.Resolve(gun?.Attributes?.GetInt(gl ? LauncherIds.GlZero : Firearms.Ballistics.Zeroing.StackAttr, LeafSight.Default) ?? LeafSight.Default);

        /// <summary>Clears the caches (asset reload).</summary>
        public static void ClearCache() => projectiles.Clear();
    }
}
