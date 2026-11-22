using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// <see cref="IFlightWorld"/> on a real VS world (server: authoritative; client: prediction and remote visuals). Blocks through
    /// <see cref="ShotTracer.TraceBlocks"/> (collision-box filter, optional glass breaking) and entities through
    /// <see cref="ShotTracer.TraceEntity"/> per chord, with ONE candidate lookup per pellet and batch (<see cref="Prepare"/>).
    /// </summary>
    public sealed class VsFlightWorld : IFlightWorld
    {
        private readonly IWorldAccessor world;
        private readonly System.Func<BlockPos, bool> glassRule;
        private readonly long shooterId;
        private Entity[] candidates = Array.Empty<Entity>();
        private readonly BlockPos tmpPos = new BlockPos(0, 0, 0);
        /// <summary>Entity candidates of the current batch must include corpses etc.? No: shootable (living) entities only.</summary>
        public bool TraceEntities = true;
        /// <summary>World height (blocks); positions above or below are "out of the world".</summary>
        private readonly int maxY;

        public VsFlightWorld(IWorldAccessor world, System.Func<BlockPos, bool> glassRule, long shooterId)
        {
            this.world = world;
            this.glassRule = glassRule;
            this.shooterId = shooterId;
            maxY = Math.Max(256, world.BlockAccessor.MapSizeY);
        }

        public void Prepare(FlightPellet p, Vec3d from, Vec3d to)
        {
            if (!TraceEntities) return;
            double len = from.DistanceTo(to);
            if (len < 0.05) { candidates = Array.Empty<Entity>(); return; }
            Vec3d dir = new Vec3d((to.X - from.X) / len, (to.Y - from.Y) / len, (to.Z - from.Z) / len);
            candidates = ShotTracer.Candidates(world, from, dir, len + 2.0, shooterId);
        }

        public bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit)
        {
            BlockTraceResult bt = ShotTracer.TraceBlocks(world, a, dir, len, glassRule);
            double blockDist = bt.BlockSel != null ? bt.Distance : len;
            EntitySelection es = null;
            if (TraceEntities && candidates.Length > 0)
                es = ShotTracer.TraceEntity(world, a, dir, blockDist, shooterId, p.HitEntities, candidates);

            double stop = len;
            // TraceEntity tests the selection boxes along the whole line: keep only a body in front of the block (and on this chord)
            if (es != null && a.DistanceTo(ShotTracer.HitPoint(es)) > blockDist + 0.05) es = null;
            if (es != null)
            {
                Vec3d hp = ShotTracer.HitPoint(es);
                hit.Kind = FlightHitKind.Entity;
                hit.Entity = es;
                hit.Dist = Math.Min(a.DistanceTo(hp), len);
                hit.Point.Set(a.X + dir.X * hit.Dist, a.Y + dir.Y * hit.Dist, a.Z + dir.Z * hit.Dist);
                Cuboidf box = es.Entity.SelectionBox;
                hit.Thickness = box != null ? Terminal.BodyDepth(box.XSize, box.ZSize) : 0.3;
                stop = hit.Dist;
            }
            else if (bt.BlockSel != null)
            {
                hit.Kind = FlightHitKind.Block;
                hit.Dist = Math.Min(bt.Distance, len);
                hit.Point.Set(a.X + dir.X * hit.Dist, a.Y + dir.Y * hit.Dist, a.Z + dir.Z * hit.Dist);
                hit.BlockSel = bt.BlockSel;
                hit.Pos = bt.BlockSel.Position.Copy();
                hit.Face = bt.BlockSel.Face;
                Block b = world.BlockAccessor.GetBlock(hit.Pos);
                hit.BlockCode = b?.Code?.Path;
                hit.Material = b == null ? BallisticMaterial.None : Terminal.Classify(b.BlockMaterial, hit.BlockCode);
                Cuboidf[] boxes = b?.GetCollisionBoxes(world.BlockAccessor, hit.Pos);
                BlockPath(boxes, hit.Pos, hit.Point, dir, hit);
                stop = hit.Dist;
            }

            if (bt.Glass != null && bt.Glass.Count > 0)
            {
                foreach (BlockPos g in bt.Glass)
                {
                    // ray parameter of the glass cell's centre projected on the chord
                    double t = (g.X + 0.5 - a.X) * dir.X + (g.InternalY + 0.5 - a.Y) * dir.Y + (g.Z + 0.5 - a.Z) * dir.Z;
                    if (t <= stop + 0.5) (hit.Glass ??= new List<BlockPos>()).Add(g);
                }
            }
            return hit.Kind != FlightHitKind.None;
        }

        public bool IsLoaded(double x, double y, double z)
        {
            if (y < 0 || y > maxY + 64) return false;
            tmpPos.Set((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            if (y >= maxY) return true;   // above the build limit: open sky, nothing to hit (it will fall back or run out of range)
            return world.BlockAccessor.GetChunkAtBlockPos(tmpPos) != null;
        }

        /// <summary>
        /// Path through the block's collision boxes along dir from the contact point: length, exit point and face (union of the boxes'
        /// slab intervals), and where the ray leaves the block's unit cell.
        /// </summary>
        public static void BlockPath(Cuboidf[] boxes, BlockPos pos, Vec3d point, Vec3d dir, FlightHit hit)
        {
            double ox = point.X - dir.X * 0.02 - pos.X, oy = point.Y - dir.Y * 0.02 - pos.InternalY, oz = point.Z - dir.Z * 0.02 - pos.Z;
            hit.PathLen = 0;
            hit.Exit = null;
            hit.ExitFace = null;
            double best = -1;
            int bestAxis = 0;
            if (boxes != null && boxes.Length > 0)
            {
                // intervals of every box, merged (they rarely overlap; sort by entry)
                var spans = new List<(double t0, double t1, int axis)>(boxes.Length);
                foreach (Cuboidf c in boxes)
                {
                    if (Slab(ox, oy, oz, dir, c.X1, c.Y1, c.Z1, c.X2, c.Y2, c.Z2, out double t0, out double t1, out int ax) && t1 > 0)
                        spans.Add((Math.Max(t0, 0), t1, ax));
                }
                spans.Sort((x, y) => x.t0.CompareTo(y.t0));
                double curEnd = -1;
                foreach (var s in spans)
                {
                    if (s.t0 > curEnd) hit.PathLen += s.t1 - s.t0;
                    else if (s.t1 > curEnd) hit.PathLen += s.t1 - curEnd;
                    if (s.t1 > curEnd) curEnd = s.t1;
                    if (s.t1 > best) { best = s.t1; bestAxis = s.axis; }
                }
            }
            if (best > 0)
            {
                hit.Exit = new Vec3d(pos.X + ox + dir.X * best, pos.InternalY + oy + dir.Y * best, pos.Z + oz + dir.Z * best);
                double comp = bestAxis == 0 ? dir.X : bestAxis == 1 ? dir.Y : dir.Z;
                hit.ExitFace = bestAxis == 0 ? (comp > 0 ? BlockFacing.EAST : BlockFacing.WEST)
                             : bestAxis == 1 ? (comp > 0 ? BlockFacing.UP : BlockFacing.DOWN)
                             : (comp > 0 ? BlockFacing.SOUTH : BlockFacing.NORTH);
            }
            if (Slab(ox, oy, oz, dir, 0, 0, 0, 1, 1, 1, out _, out double ct1, out _) && ct1 > 0)
                hit.CellExit = new Vec3d(pos.X + ox + dir.X * ct1, pos.InternalY + oy + dir.Y * ct1, pos.Z + oz + dir.Z * ct1);
        }

        /// <summary>Ray (o + t dir) against an axis-aligned box: entry / exit parameters and the axis of the exit plane.</summary>
        public static bool Slab(double ox, double oy, double oz, Vec3d dir, double x1, double y1, double z1, double x2, double y2, double z2,
            out double t0, out double t1, out int exitAxis)
        {
            t0 = double.NegativeInfinity; t1 = double.PositiveInfinity; exitAxis = 0;
            if (!Axis(ox, dir.X, x1, x2, 0, ref t0, ref t1, ref exitAxis)) return false;
            if (!Axis(oy, dir.Y, y1, y2, 1, ref t0, ref t1, ref exitAxis)) return false;
            if (!Axis(oz, dir.Z, z1, z2, 2, ref t0, ref t1, ref exitAxis)) return false;
            return t1 >= t0;
        }

        private static bool Axis(double o, double d, double lo, double hi, int axis, ref double t0, ref double t1, ref int exitAxis)
        {
            if (Math.Abs(d) < 1e-12) return o >= lo && o <= hi;
            double a = (lo - o) / d, b = (hi - o) / d;
            if (a > b) { double t = a; a = b; b = t; }
            if (a > t0) t0 = a;
            if (b < t1) { t1 = b; exitAxis = axis; }
            return t0 <= t1;
        }
    }
}
