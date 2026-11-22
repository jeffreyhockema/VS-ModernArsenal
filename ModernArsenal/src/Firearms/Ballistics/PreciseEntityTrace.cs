using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// v0.5: the precise entity trace behind <see cref="ShotTracer.TraceEntity"/> (server option PreciseHits). Broad phase: each
    /// candidate's selection box joined with its model's reach (<see cref="EntityHitTest.BroadBox"/>), sorted by entry distance.
    /// Narrow phase only for those, nearest first, stopping as soon as no remaining box can beat the best model hit: a shotgun
    /// shell or a burst at a pack costs one pose per hit creature per tick, not per pellet. Main thread only (per-thread buffers).
    /// </summary>
    internal static class PreciseEntityTrace
    {
        [ThreadStatic] private static List<KeyValuePair<double, Entity>> broad;
        private static readonly Comparison<KeyValuePair<double, Entity>> byDist = (a, b) => a.Key.CompareTo(b.Key);

        public static EntitySelection Trace(IWorldAccessor world, Vec3d origin, Vec3d dir, double maxDist, HashSet<long> exclude, Entity[] candidates, float margin)
        {
            EntityHitTest.CountTrace();
            double dl = dir.Length();
            if (dl < 1e-9) return null;
            double dx = dir.X / dl, dy = dir.Y / dl, dz = dir.Z / dl;
            var list = broad ??= new List<KeyValuePair<double, Entity>>(8);
            list.Clear();
            foreach (Entity e in candidates)
            {
                if (e == null || e.State == EnumEntityState.Despawned) continue;
                if (exclude != null && exclude.Contains(e.EntityId)) continue;
                Cuboidd b = EntityHitTest.BroadBox(e, margin);
                double ox = origin.X - e.Pos.X, oy = origin.Y - e.Pos.InternalY, oz = origin.Z - e.Pos.Z;
                if (!Gore.Body.ElementRaycast.SlabRange(ox, oy, oz, dx, dy, dz, b.X1, b.Y1, b.Z1, b.X2, b.Y2, b.Z2, out double t, out _, out _)) continue;
                if (t > maxDist) continue;
                list.Add(new KeyValuePair<double, Entity>(t, e));
            }
            if (list.Count == 0) return null;
            if (list.Count > 1) list.Sort(byDist);

            var ndir = new Vec3d(dx, dy, dz);
            EntitySelection best = null;
            double bestDist = maxDist;
            Ray ray = null;
            AABBIntersectionTest tester = null;
            foreach (KeyValuePair<double, Entity> kv in list)
            {
                if (kv.Key >= bestDist) break;
                Entity e = kv.Value;
                switch (EntityHitTest.Test(e, origin, ndir, bestDist, margin, out EntityModelHit hit))
                {
                    case EntityHitTest.Result.Hit:
                        if (hit.Distance < bestDist)
                        {
                            bestDist = hit.Distance;
                            best = Select(e, hit);
                        }
                        break;
                    case EntityHitTest.Result.NoShape:
                        // no usable model: the selection box decides for this entity (as before 0.5)
                        if (ray == null)
                        {
                            ray = new Ray(origin.Clone(), new Vec3d(dx * maxDist, dy * maxDist, dz * maxDist));
                            tester = new AABBIntersectionTest(world as IWorldIntersectionSupplier);
                            tester.LoadRayAndPos(ray);
                        }
                        int boxIndex = 0;
                        if (!e.IntersectsRay(ray, tester, out _, ref boxIndex)) break;
                        double d = origin.DistanceTo(tester.hitPosition);
                        if (d >= bestDist) break;
                        bestDist = d;
                        Vec3d rel = tester.hitPosition.SubCopy(e.Pos.X, e.Pos.InternalY, e.Pos.Z);
                        best = new PreciseEntitySelection
                        {
                            Entity = e,
                            SelectionBoxIndex = boxIndex,
                            Face = tester.hitOnBlockFace,
                            HitPosition = rel,
                            Position = e.Pos.XYZ,
                            Model = new EntityModelHit { Entity = e, Kind = EntityHitKind.Box, HitRel = rel.Clone(), Distance = d },
                        };
                        break;
                }
            }
            return best;
        }

        private static PreciseEntitySelection Select(Entity e, EntityModelHit hit)
        {
            Vec3d n = hit.Normal;
            BlockFacing face = n != null ? BlockFacing.FromNormal(new Vec3f((float)n.X, (float)n.Y, (float)n.Z)) : BlockFacing.UP;
            return new PreciseEntitySelection
            {
                Entity = e,
                SelectionBoxIndex = 0,
                Face = face,
                HitPosition = hit.HitRel.Clone(),   // internal (dimension-aware) Y, like the ray
                Position = e.Pos.XYZ,
                Model = hit,
            };
        }
    }
}
