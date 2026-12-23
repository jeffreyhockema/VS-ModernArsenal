using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Explosives;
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
                foreach (LandClaim claim in sapi.World.Claims.All.ToArray())
                {
                    if (!BlockDestruction.ClaimCovers(claim, pos)) continue;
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

        // ------------------------------------------------------------------ review-2026-12: one shot's pellets on one target (pure)

        /// <summary>Lead marks a steel hit packet carries beyond its main hit point (= the plate's MaxMarks - 1).</summary>
        public const int MaxExtraMarks = 11;
        /// <summary>Cap of the summed swing kick of one shot (a plate already stops at MaxSwing; this keeps omega sane).</summary>
        public const float MaxShotKick = 10f;

        /// <summary>
        /// The block hits of ONE shot grouped per block position (dimension included), groups in first-hit order and the pellets of a
        /// group in shot order. Hits without a position are dropped. A linear scan: a shot has a handful of block hits.
        /// </summary>
        public static List<List<GoreBlockHit>> GroupByBlock(IReadOnlyList<GoreBlockHit> hits)
        {
            var groups = new List<List<GoreBlockHit>>();
            if (hits == null) return groups;
            foreach (GoreBlockHit h in hits)
            {
                if (h?.Pos == null) continue;
                List<GoreBlockHit> into = null;
                foreach (List<GoreBlockHit> g in groups) if (g[0].Pos.Equals(h.Pos)) { into = g; break; }
                if (into == null) groups.Add(into = new List<GoreBlockHit>(2));
                into.Add(h);
            }
            return groups;
        }

        /// <summary>What one shot did to a steel plate: summed impulse, the hit that represents it, topple, pellets on the plate.</summary>
        public struct SteelShot
        {
            public float Impulse;
            /// <summary>Index of the representative hit: the nearest pellet on the plate, else the nearest pellet (stand).</summary>
            public int Main;
            public bool Topple;
            public int PlateHits;
        }

        /// <summary>
        /// The pellets of one shot on one steel target (all with the same per-pellet impulse). A pellet on the plate counts its full
        /// impulse, one on the stand 15 % (it only pings). The plate topples when a single pellet on it reaches
        /// <paramref name="toppleImpulse"/> (the per-pellet rule of before: buckshot does not topple a plate by its sum).
        /// </summary>
        public static SteelShot SummarizeSteel(IReadOnlyList<bool> onPlate, IReadOnlyList<double> distance, float pelletImpulse, float toppleImpulse)
        {
            var r = new SteelShot { Main = -1 };
            int n = onPlate?.Count ?? 0;
            double bestPlate = double.MaxValue, bestAny = double.MaxValue;
            int mainPlate = -1, mainAny = -1;
            for (int i = 0; i < n; i++)
            {
                double d = distance != null && i < distance.Count ? distance[i] : 0;
                if (onPlate[i])
                {
                    r.PlateHits++;
                    r.Impulse += pelletImpulse;
                    if (d < bestPlate) { bestPlate = d; mainPlate = i; }
                }
                else r.Impulse += pelletImpulse * 0.15f;
                if (d < bestAny) { bestAny = d; mainAny = i; }
            }
            r.Main = mainPlate >= 0 ? mainPlate : mainAny;
            r.Topple = r.PlateHits > 0 && pelletImpulse >= toppleImpulse;
            return r;
        }

        /// <summary>
        /// Client: the per-pellet impulse back from a summed steel packet (<paramref name="hits"/> pellets, <paramref name="plateHits"/> of
        /// them on the plate, the others 15 %). hits &lt;= 1 (one pellet, or an older server) returns the sum.
        /// </summary>
        public static float PelletImpulse(float sum, int hits, int plateHits)
        {
            if (hits <= 1) return sum;
            plateHits = Math.Max(0, Math.Min(plateHits, hits));
            float w = plateHits + 0.15f * (hits - plateHits);
            return w > 0f ? sum / w : sum;
        }

        /// <summary>Client: the plate's swing kick for one shot = the kicks its plate pellets gave one by one before, capped.</summary>
        public static float ShotKick(float pelletImpulse, int plateHits)
            => plateHits <= 0 ? 0f : Math.Min(MaxShotKick, GameMath.Clamp(pelletImpulse * 0.12f, 1.0f, 5.0f) * plateHits);

        /// <summary>Client: sparks of a steel hit packet (more pellets, more sparks; capped).</summary>
        public static int SteelSparks(bool topple, float impulse, int hits)
            => topple ? 18 : 6 + (int)Math.Min(12f, impulse * 0.4f) + Math.Min(8, 2 * Math.Max(0, hits - 1));

        /// <summary>A gel / melon target after one shot: hits counted, burst when a pellet was heavy or the hit budget ran out.</summary>
        public static bool FruitBursts(ref int hits, int maxHits, int pellets, bool heavy)
        {
            hits += Math.Max(0, pellets);
            return heavy || hits >= maxHits;
        }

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
