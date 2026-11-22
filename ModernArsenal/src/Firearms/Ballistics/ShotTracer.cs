using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Net;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>Result of tracing one bullet/pellet against blocks.</summary>
    public class BlockTraceResult
    {
        public Vec3d End;
        public double Distance;
        public BlockSelection BlockSel;
        /// <summary>Glass blocks the ray passed through (only filled when glass breaking is allowed), nearest first is not guaranteed.</summary>
        public List<BlockPos> Glass;
    }

    /// <summary>
    /// Raytracing used by the server (authoritative) and by the shooter's client (visual prediction only).
    /// VS quirk: RayTraceForSelection tests block SELECTION boxes, so grass/flowers would stop bullets. The block filter below only
    /// accepts blocks that have collision boxes (plants, liquids, tall grass pass through). Entities are traced in a second pass
    /// (block filter rejects everything) limited to the block-hit distance; this keeps the expensive entity search short.
    /// </summary>
    public static class ShotTracer
    {
        /// <param name="glassMayBreak">null = glass is solid. Otherwise called per glass block: true = the bullet breaks it and passes.</param>
        public static BlockTraceResult TraceBlocks(IWorldAccessor world, Vec3d origin, Vec3d dir, double range, System.Func<BlockPos, bool> glassMayBreak)
        {
            var res = new BlockTraceResult();
            Vec3d to = origin.AddCopy(dir.X * range, dir.Y * range, dir.Z * range);
            BlockSelection bsel = null;
            EntitySelection esel = null;
            List<BlockPos> glass = null;

            BlockFilter bfilter = (pos, block) =>
            {
                if (block == null || block.Id == 0) return false;
                Cuboidf[] boxes = block.GetCollisionBoxes(world.BlockAccessor, pos);
                if (boxes == null || boxes.Length == 0) return false;
                if (glassMayBreak != null && block.BlockMaterial == EnumBlockMaterial.Glass && glassMayBreak(pos))
                {
                    (glass ??= new List<BlockPos>()).Add(pos.Copy());
                    return false;
                }
                return true;
            };

            world.RayTraceForSelection(origin, to, ref bsel, ref esel, bfilter, e => false);

            if (bsel != null)
            {
                res.BlockSel = bsel;
                res.End = bsel.FullPosition ?? to;
                res.Distance = origin.DistanceTo(res.End);
            }
            else
            {
                res.End = to;
                res.Distance = range;
            }

            if (glass != null)
            {
                // The filter may have visited glass beyond the final hit; keep only what the bullet actually crossed.
                glass.RemoveAll(p => origin.DistanceTo(new Vec3d(p.X + 0.5, p.InternalY + 0.5, p.Z + 0.5)) > res.Distance + 0.9);
                res.Glass = glass;
            }
            return res;
        }

        /// <summary>Things a bullet can hit: living, interactable, damageable entities other than the shooter.</summary>
        public static bool IsShootable(Entity e, long shooterId)
        {
            if (e == null || e.EntityId == shooterId || !e.Alive || !e.IsInteractable) return false;
            if (e is EntityItem) return false;
            return e is EntityAgent || e.GetBehavior("health") != null;
        }

        /// <summary>
        /// Shootable entities near the segment origin -> origin + dir * maxDist: a cylinder around the segment midpoint (radius half
        /// the length + margin) taken from the chunk-partitioned entity lookup. Compute once per shot and pass to
        /// <see cref="TraceEntity"/>; this replaces vanilla's range-sized cube around the origin on every ray.
        /// </summary>
        public static Entity[] Candidates(IWorldAccessor world, Vec3d origin, Vec3d dir, double maxDist, long shooterId)
        {
            if (maxDist <= 0.05) return System.Array.Empty<Entity>();
            CandidateVolume(origin, dir, maxDist, out Vec3d mid, out double r);
            return world.GetEntitiesAround(mid, (float)r, (float)r, e => IsShootable(e, shooterId));
        }

        /// <summary>
        /// The candidate volume of <see cref="Candidates"/>: around the segment midpoint, radius half the length + 4 m (entity size, and
        /// the pellets of a cone around the mean direction: ShotResolver and the client's hip-fire check pass one lookup for all of them).
        /// </summary>
        public static void CandidateVolume(Vec3d origin, Vec3d dir, double maxDist, out Vec3d mid, out double r)
        {
            mid = origin.AddCopy(dir.X * maxDist * 0.5, dir.Y * maxDist * 0.5, dir.Z * maxDist * 0.5);
            r = maxDist * 0.5 + 4.0;
        }

        /// <summary>
        /// Nearest shootable entity along the ray within <paramref name="maxDist"/>, skipping <paramref name="exclude"/>.
        /// <paramref name="candidates"/> (from <see cref="Candidates"/>, covering at least this ray) avoids a lookup per ray.
        /// v0.5: with the server option PreciseHits (default) the selection box is only the broad phase and the ray must strike the
        /// posed model (<see cref="PreciseEntityTrace"/>); the result is then a <see cref="PreciseEntitySelection"/> with the struck
        /// element, part, headshot zone, surface point and normal. A ray that misses every model flies on (the nearest real hit
        /// among the candidates wins, or none). Entities without a usable shape keep the box test.
        /// </summary>
        public static EntitySelection TraceEntity(IWorldAccessor world, Vec3d origin, Vec3d dir, double maxDist, long shooterId, HashSet<long> exclude, Entity[] candidates = null)
        {
            if (maxDist <= 0.05) return null;
            candidates ??= Candidates(world, origin, dir, maxDist, shooterId);
            if (candidates.Length == 0) return null;
            Config.ArsenalConfig cfg = Config.ArsenalConfig.Current;
            if (cfg.PreciseHits)
            {
                EntitySelection ps = PreciseEntityTrace.Trace(world, origin, dir, maxDist, exclude, candidates, cfg.HitForgiveness);
                return ps != null && !Reaches(origin.DistanceTo(HitPoint(ps)), maxDist) ? null : ps;   // belt and braces: never beyond maxDist
            }

            var ray = new Ray(origin.Clone(), new Vec3d(dir.X * maxDist, dir.Y * maxDist, dir.Z * maxDist));
            var tester = new AABBIntersectionTest(world as IWorldIntersectionSupplier);
            tester.LoadRayAndPos(ray);

            EntitySelection best = null;
            double bestDist = double.MaxValue;
            foreach (Entity e in candidates)
            {
                if (e == null || e.State == EnumEntityState.Despawned) continue;
                if (exclude != null && exclude.Contains(e.EntityId)) continue;
                int boxIndex = 0;
                if (!e.IntersectsRay(ray, tester, out double d, ref boxIndex) || d >= bestDist) continue;
                bestDist = d;
                best = new EntitySelection
                {
                    Entity = e,
                    SelectionBoxIndex = boxIndex,
                    Face = tester.hitOnBlockFace,
                    HitPosition = tester.hitPosition.SubCopy(e.Pos.X, e.Pos.InternalY, e.Pos.Z),   // internal (dimension-aware) Y, like the ray
                    Position = e.Pos.XYZ
                };
            }
            return best;
        }

        /// <summary>
        /// THE rule for bodies behind blocks: an entity hit counts only when it is strictly in front of the first blocking block
        /// (<paramref name="maxDist"/> = that block hit distance, or the segment length when nothing blocks). Penetrating a block is the
        /// caller's decision: after it passes the block it traces again from the exit with the next maxDist.
        /// </summary>
        public static bool Reaches(double hitDist, double maxDist) => hitDist <= maxDist + 0.02;

        /// <summary>Max entity distance along a ray for a block trace result: the first block hit, else <paramref name="openLen"/>.</summary>
        public static double EntityReach(BlockTraceResult bt, double openLen) => bt?.BlockSel != null ? System.Math.Min(bt.Distance, openLen) : openLen;

        /// <summary>World position of an entity hit (esel.HitPosition is relative to entity.Pos, using InternalY like the ray does).</summary>
        public static Vec3d HitPoint(EntitySelection esel)
        {
            Entity e = esel.Entity;
            return new Vec3d(e.Pos.X + esel.HitPosition.X, e.Pos.InternalY + esel.HitPosition.Y, e.Pos.Z + esel.HitPosition.Z);
        }

        /// <summary>
        /// Headshot of a hit. v0.5: precise hits use the model's head zone; the old rule below is the fallback for box hits:
        /// DESIGN section 4 headshot: top 20 % of the selection box, or within 0.15 blocks of the eye height when the eyes are in the
        /// top fifth of the box (upright bodies). Quadrupeds' eyes are lower than their box top, so only the 20 % rule applies there.
        /// </summary>
        /// <summary>Half height (blocks) of the fallback eye-height headshot band.</summary>
        public const double EyeBand = 0.15;

        public static bool IsHeadshot(EntitySelection esel)
        {
            Entity e = esel?.Entity;
            if (e == null) return false;
            // v0.5: a precise hit knows whether it struck the head zone of the model (part map / element names)
            if (esel is PreciseEntitySelection pe && pe.Model != null && pe.Model.HeadByPart) return pe.Model.Head;
            // callers that only have the hit point (the target dummy's damage source): the precise result of that very hit
            if (EntityHitTest.RecentHead(e, esel.HitPosition, out bool recent)) return recent;
            Cuboidf box = e.SelectionBox;
            double eye = e.LocalEyePos?.Y ?? (e.Properties?.EyeHeight ?? 0);
            return box != null ? BoxHeadshot(esel.HitPosition.Y, box.Y1, box.YSize, eye) : BoxHeadshot(esel.HitPosition.Y, 0, 0, eye);
        }

        /// <summary>
        /// The box rule of <see cref="IsHeadshot"/> (hit height <paramref name="y"/>, box bottom and height, eye height; all relative to
        /// the entity position). v0.500: the eye band only for upright bodies (eyes in the top fifth of the box): on a small quadruped
        /// the old +-0.3 band covered most of the box.
        /// </summary>
        public static bool BoxHeadshot(double y, double boxY1, double boxH, double eye)
        {
            bool sized = boxH > 0.2;
            if (sized && y >= boxY1 + 0.8 * boxH) return true;
            if (sized && eye - boxY1 < 0.8 * boxH) return false;
            return eye > 0.2 && System.Math.Abs(y - eye) < EyeBand;
        }

        /// <summary>Linear damage falloff between falloffStart and range, down to minMult.</summary>
        public static float Falloff(double dist, float falloffStart, float range, float minMult)
        {
            if (dist <= falloffStart || range <= falloffStart) return 1f;
            float t = (float)GameMath.Clamp((dist - falloffStart) / (range - falloffStart), 0, 1);
            return 1f + (minMult - 1f) * t;
        }

        public static ShotHitType TypeOf(BlockTraceResult b, EntitySelection e)
        {
            if (e != null) return ShotHitType.Entity;
            return b?.BlockSel != null ? ShotHitType.Block : ShotHitType.None;
        }
    }
}
