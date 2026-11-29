using Vintagestory.API.Common;
using Vintagestory.API.Server;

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
            if (world.Side == EnumAppSide.Client)
            {
                float factor = Shared.SoundTuning.Factor(path);   // v052-soundtest
                volume *= Shared.SoundUtil.ClientVolume(path) * factor;   // client-played: the WeaponVolume option applies (GunshotVolume too for the blasts, v051-loud)
                if (volume <= 0.001f) return;
                Shared.SoundUtil.PlayLayeredAt(world, loc, x, y, z, null, randomPitch, range, volume, factor);   // v052-loudset: layered above 100 %
                return;
            }
            // Server: the world would broadcast the sound with no way for a client to scale it, so every client in range plays its own
            // copy (GunSoundPacket on the firearms channel) and the WeaponVolume option applies to explosions and grenades too.
            if (world.Api is ICoreServerAPI sapi && BroadcastToClients(sapi, loc, x, y, z, range, volume, !randomPitch)) return;
            Shared.SoundUtil.PlayTunedAt(world, loc, x, y, z, null, randomPitch, range, volume);   // fallback (channel unavailable)
        }

        private static bool BroadcastToClients(ICoreServerAPI sapi, AssetLocation loc, double x, double y, double z, float range, float volume, bool fixedPitch)
        {
            try
            {
                IServerNetworkChannel channel = sapi.Network.GetChannel(Shared.ArsenalIds.ChannelFire);
                if (channel == null) return false;
                float r2 = (range + 8f) * (range + 8f);
                var pos = new Vintagestory.API.MathTools.Vec3d(x, y, z);
                var targets = new System.Collections.Generic.List<IServerPlayer>();
                foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
                {
                    if (pl is not IServerPlayer sp || sp.Entity == null || sp.ConnectionState != EnumClientState.Playing) continue;
                    if (sp.Entity.Pos.SquareDistanceTo(pos) <= r2) targets.Add(sp);
                }
                if (targets.Count == 0) return true;
                string path = loc.ToString();
                channel.SendPacket(new Firearms.Net.GunSoundPacket { Path = path, X = x, Y = y, Z = z, Range = range, Volume = volume, FixedPitch = fixedPitch }, targets.ToArray());
                return true;
            }
            catch (System.Exception e) { sapi.Logger.Warning("[ModernArsenal] Explosive sound broadcast failed: {0}", e.Message); return false; }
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
