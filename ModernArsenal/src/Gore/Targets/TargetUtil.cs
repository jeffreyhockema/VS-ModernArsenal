using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>Client-side receiver of <see cref="TargetFxPacket"/> kinds that need the block entity (hit / topple / jiggle).</summary>
    public interface ITargetFxReceiver
    {
        void OnTargetFx(TargetFxPacket p);
    }

    public static class TargetKind
    {
        public const byte SteelHit = 0, SteelTopple = 1, GelHit = 2, GelBurst = 3, MelonHit = 4, MelonBurst = 5;
    }

    /// <summary>Shared helpers of the W4 targets (packet sending, impulse scale, block-space maths, sounds).</summary>
    internal static class TargetUtil
    {
        // v06r-client GORE-8: the FX range is GoreSettings.Server.FxBroadcastRange (was a separate 96 here and 128 in DecalNet)

        /// <summary>
        /// False when a land claim at <paramref name="pos"/> denies <paramref name="cause"/> (build or break), or when the cause is unknown
        /// (null) and the block is claimed at all: a shot or blast must not destroy a gel or melon target inside someone else's claim.
        /// </summary>
        public static bool MayBreak(ICoreServerAPI sapi, BlockPos pos, IPlayer cause)
        {
            try
            {
                var one = new Cuboidi(pos.X, pos.Y, pos.Z, pos.X, pos.Y, pos.Z);
                foreach (LandClaim claim in sapi.World.Claims.All.ToArray())
                {
                    if (!claim.Intersects(one)) continue;
                    if (cause == null) return false;
                    if (claim.TestPlayerAccess(cause, EnumBlockAccessFlags.BuildOrBreak) == EnumPlayerAccessResult.Denied) return false;
                }
                return true;
            }
            catch (Exception e)
            {
                SafeRun.Warn(sapi.Logger, "gore.targets.claim", "Claim check failed, target not destroyed", e);
                return false;
            }
        }

        /// <summary>How hard a round hits a target, in "impulse units": damage times a small class factor (Barrett 45 x 1.2, slug, rocket topple the plate at 30).</summary>
        public static float ImpulseFor(GoreShotContext shot, CaliberProfile profile)
        {
            float dmg = shot?.Stats?.Damage ?? 5f;
            float f;
            switch (profile?.Class ?? CaliberClass.Intermediate)
            {
                case CaliberClass.Pistol: f = 1f; break;
                case CaliberClass.Magnum: f = 1f; break;
                case CaliberClass.Intermediate: f = 1f; break;
                case CaliberClass.FullPower: f = 0.9f; break;
                case CaliberClass.AntiMateriel: f = 1.2f; break;
                case CaliberClass.Buckshot: f = 1f; break;
                case CaliberClass.Slug: f = 1.3f; break;
                case CaliberClass.Explosive: f = 3f; break;
                default: f = 1f; break;
            }
            return dmg * f;
        }

        public static bool IsHeavy(CaliberClass c) => c == CaliberClass.FullPower || c == CaliberClass.AntiMateriel || c == CaliberClass.Slug || c == CaliberClass.Explosive;

        /// <summary>v06r-client GORE-8: <paramref name="dim"/> is the block's dimension; the range test is dimension aware (InternalY) and uses the shared FxBroadcastRange.</summary>
        public static void SendFx(ICoreServerAPI sapi, TargetFxPacket p, int dim)
        {
            IServerNetworkChannel ch = sapi?.Network.GetChannel(GoreIds.Channel);
            if (ch == null) return;
            p.Dim = dim;
            double range = GoreSettings.Server.FxBroadcastRange;
            double cx = p.X + 0.5, cy = p.Y + dim * 32768.0 + 0.5, cz = p.Z + 0.5;
            System.Collections.Generic.List<IServerPlayer> to = null;
            foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
            {
                if (!(pl is IServerPlayer sp) || sp.ConnectionState != EnumClientState.Playing || sp.Entity == null) continue;
                double dx = sp.Entity.Pos.X - cx, dy = sp.Entity.Pos.InternalY - cy, dz = sp.Entity.Pos.Z - cz;
                if (dx * dx + dy * dy + dz * dz > range * range) continue;
                (to ??= new System.Collections.Generic.List<IServerPlayer>()).Add(sp);
            }
            if (to != null) ch.SendPacket(p, to.ToArray());   // review-2026-12: serialized once for all receivers (was once per player)
        }

        /// <summary>World-space offset from the block centre (x, z in blocks) to shape space in 1/16 units (origin at the block corner), undoing the block's rotateY.</summary>
        public static void ToShapeSpace(float rotYDeg, double cx, double cz, out double sx, out double sz)
        {
            double a = rotYDeg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            sx = (cx * c - cz * s) * 16.0 + 8.0;
            sz = (cx * s + cz * c) * 16.0 + 8.0;
        }

        /// <summary>Same for a direction (no translation).</summary>
        public static void DirToShapeSpace(float rotYDeg, double dx, double dz, out double sx, out double sz)
        {
            double a = rotYDeg * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            sx = dx * c - dz * s;
            sz = dx * s + dz * c;
        }

        /// <summary>GL texture id of the block atlas page that holds the block's texture <paramref name="key"/> (mod textures are not always on page 0).</summary>
        public static int AtlasTexId(ICoreClientAPI capi, Block block, string key)
        {
            try
            {
                if (block?.Textures != null && block.Textures.TryGetValue(key, out CompositeTexture ct) && ct?.Baked != null)
                {
                    TextureAtlasPosition pos = capi.BlockTextureAtlas.Positions[ct.Baked.TextureSubId];
                    if (pos != null) return pos.atlasTextureId;
                }
            }
            catch (Exception) { }
            return capi.BlockTextureAtlas.AtlasTextures[0].TextureId;
        }

        public static void PlayAt(ICoreClientAPI capi, string path, double x, double y, double z, float volume = 1f, float range = 40f)
        {
            SoundUtil.PlayAt(capi.World, path, x, y, z, null, range, volume, true);
        }
    }
}
