using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>Realistic ballistics side of the server gun authority (BallisticsMode "realistic"): simulated shots and zeroing.</summary>
    public partial class FirearmServer
    {
        /// <summary>Fire-sound range (blocks) of a suppressed subsonic load (.45 ACP): barely more than the action cycling.</summary>
        public const float SubsonicSuppressedSoundRange = 10f;

        /// <summary>Bullet flights in progress.</summary>
        public ServerBallistics Ballistic { get; }

        /// <summary>Audible range of the shot (the same on the shooter's client).</summary>
        public static float SoundRangeOf(FirearmProps props, FirearmStats stats, ShotBallistics b)
        {
            if (!stats.Suppressed) return props.SoundRange;
            return b != null && b.Subsonic ? SubsonicSuppressedSoundRange : FirearmProps.SuppressedSoundRange;
        }

        /// <summary>
        /// Starts the simulated flight of a validated shot and tells the observers (who simulate it themselves). The directions are
        /// the client's own floats when the server kept them (bit-identical prediction), otherwise the server's corrected ones.
        /// </summary>
        private void FireBallistic(IServerPlayer player, ItemStack stack, FirearmStats stats, ShotBallistics sb, Vec3d origin, Vec3d[] dirs, FirePacket p, float radius, int seed, bool gl = false)
        {
            float[] raw = WireFloats(p.Dirs, dirs, sb.Pellets);
            var wire = new Vec3d[dirs.Length];
            for (int i = 0; i < wire.Length; i++) wire[i] = ShotBallistics.WireDir(raw[i * 3], raw[i * 3 + 1], raw[i * 3 + 2]);
            long shooterId = player.Entity.EntityId;
            // v06r-security (BAL-7): the seed comes from the caller (Shared.ShotSeq: server salt + shot index), no longer from p.Seq
            BallisticWind.Sample(sapi.World, origin, out double wx, out double wz);

            IServerPlayer[] audience = Nearby(player, origin, radius);
            if (audience.Length > 0)
            {
                channel.SendPacket(new ShotFxPacket
                {
                    ShooterId = shooterId,
                    ItemId = stack.Id,
                    OriginX = origin.X, OriginY = origin.Y, OriginZ = origin.Z,
                    Suppressed = stats.Suppressed,
                    Ends = Array.Empty<float>(),
                    HitTypes = Array.Empty<byte>(),
                    Ballistic = true,
                    ShotId = p.Seq,
                    Dirs = raw,
                    V0 = (float)sb.V0,
                    Load = sb.Load.Code,
                    Seed = seed,
                    WindX = (float)wx,
                    WindZ = (float)wz,
                    NoOverPen = !(stats.Ammo?.Penetrates ?? true),
                    Gl = gl,
                }, audience);
            }
            Ballistic.Fire(player, stats, sb, origin, wire, p.Seq, seed, wx, wz, audience);
        }

        /// <summary>
        /// The float triplets to simulate: the client's own values for every direction the server did not change (clamping, resampling),
        /// so the shooter's prediction matches bit for bit; the server's direction (as float) otherwise. Only the first
        /// <paramref name="pellets"/> triplets are read, as ParseDirs does (v0.500: the loop was unbounded on the client's array).
        /// </summary>
        internal static float[] WireFloats(float[] clientRaw, Vec3d[] dirs, int pellets)
        {
            var outF = new float[dirs.Length * 3];
            var accepted = new List<int>(dirs.Length);
            if (clientRaw != null)
                for (int i = 0, n = 3 * Math.Max(1, pellets); i + 2 < clientRaw.Length && i < n; i += 3)
                {
                    double x = clientRaw[i], y = clientRaw[i + 1], z = clientRaw[i + 2];
                    if (!AimMath.IsFinite(x) || !AimMath.IsFinite(y) || !AimMath.IsFinite(z) || x * x + y * y + z * z < 1e-6) continue;
                    accepted.Add(i);   // same filter as ParseDirs
                }
            for (int k = 0; k < dirs.Length; k++)
            {
                Vec3d d = dirs[k];
                bool same = false;
                if (k < accepted.Count)
                {
                    int i = accepted[k];
                    Vec3d c = ShotBallistics.WireDir(clientRaw[i], clientRaw[i + 1], clientRaw[i + 2]);
                    same = AimMath.Dot(c, d) > 1 - 1e-10;
                    if (same) { outF[k * 3] = clientRaw[i]; outF[k * 3 + 1] = clientRaw[i + 1]; outF[k * 3 + 2] = clientRaw[i + 2]; }
                }
                if (!same) { outF[k * 3] = (float)d.X; outF[k * 3 + 1] = (float)d.Y; outF[k * 3 + 2] = (float)d.Z; }
            }
            return outF;
        }

        private IServerPlayer[] Nearby(IServerPlayer shooter, Vec3d origin, float radius)
        {
            float r2 = radius * radius;
            var targets = new List<IServerPlayer>();
            foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
            {
                if (pl is not IServerPlayer sp || sp == shooter || sp.Entity == null) continue;
                if (sp.ConnectionState != EnumClientState.Playing) continue;
                if (sp.Entity.Pos.SquareDistanceTo(origin) <= r2) targets.Add(sp);
            }
            return targets.ToArray();
        }

        /// <summary>GunAction.Zero: stores the zero when the mounted sight offers it (adjustable optics only).</summary>
        private void SetZero(ItemSlot slot, int metres)
        {
            ItemStack stack = slot?.Itemstack;
            if (stack == null) return;
            SightInfo sight = Zeroing.SightOf(stack, sapi.World);
            if (!sight.Adjustable || Array.IndexOf(sight.Zeros, metres) < 0) return;
            if (stack.Attributes.GetInt(Zeroing.StackAttr, sight.DefaultZero) == metres) return;
            stack.Attributes.SetInt(Zeroing.StackAttr, metres);
            slot.MarkDirty();
        }
    }
}
