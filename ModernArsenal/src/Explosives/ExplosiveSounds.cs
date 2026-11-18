using Vintagestory.API.Common;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// Sound path helper. The data JSON lists base names ("...sounds/explosive/explosion") while the files are numbered
    /// variants (explosion1.ogg ...). Use the exact file when it exists, otherwise a random variant via the "*" wildcard.
    /// </summary>
    internal static class ExplosiveSounds
    {
        public static AssetLocation Resolve(ICoreAPI api, string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var loc = new AssetLocation(path);
            if (loc.Path.EndsWith("*")) return loc;
            try
            {
                if (api.Assets.Exists(new AssetLocation(loc.Domain, loc.Path + ".ogg"))) return loc;
            }
            catch { /* fall through to the wildcard */ }
            return new AssetLocation(loc.Domain, loc.Path + "*");
        }

        public static void PlayAt(IWorldAccessor world, string path, double x, double y, double z, float range, float volume = 1f, bool randomPitch = true)
        {
            AssetLocation loc = Resolve(world.Api, path);
            if (loc == null) return;
            world.PlaySoundAt(loc, x, y, z, null, randomPitch, range, volume);
        }

        public static void PlayAt(IWorldAccessor world, string path, Vec3dLike p, float range, float volume = 1f, bool randomPitch = true)
            => PlayAt(world, path, p.X, p.Y, p.Z, range, volume, randomPitch);

        /// <summary>Tiny adapter so callers can pass a Vec3d or an entity position without allocating.</summary>
        public readonly struct Vec3dLike
        {
            public readonly double X, Y, Z;
            public Vec3dLike(double x, double y, double z) { X = x; Y = y; Z = z; }
            public static implicit operator Vec3dLike(Vintagestory.API.MathTools.Vec3d v) => new Vec3dLike(v.X, v.Y, v.Z);
        }
    }
}
