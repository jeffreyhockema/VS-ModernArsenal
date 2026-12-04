using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms
{
    /// <summary>
    /// v052-heavy: <see cref="IBipodProbe"/> on the real world (both sides): block collision boxes (slabs, stairs, fences, chiselled
    /// blocks all count by their real tops). At most ~4 block columns x 3 blocks per evaluation, evaluated at most 10 times a second
    /// per player holding a bipod gun. Reused per side (one instance per thread): no allocation per call except VS's own box arrays.
    /// </summary>
    public sealed class BipodProbe : IBipodProbe
    {
        private IWorldAccessor world;
        private int dim;
        private readonly BlockPos pos = new BlockPos(0, 0, 0, 0);

        public BipodProbe Bind(IWorldAccessor w, int dimension) { world = w; dim = dimension; return this; }

        public double HighestTop(double x, double z, double yTop, double depth, double half, out bool blocked)
        {
            blocked = false;
            double best = double.NaN;
            if (world == null) return best;
            IBlockAccessor ba = world.BlockAccessor;
            int y0 = (int)Math.Floor(yTop - depth) - 1, y1 = (int)Math.Floor(yTop);
            int x0 = (int)Math.Floor(x - half), x1 = (int)Math.Floor(x + half), z0 = (int)Math.Floor(z - half), z1 = (int)Math.Floor(z + half);
            for (int bx = x0; bx <= x1; bx++)
                for (int bz = z0; bz <= z1; bz++)
                    for (int by = y1; by >= y0; by--)
                    {
                        pos.Set(bx, by, bz);
                        pos.dimension = dim;
                        Block b = ba.GetBlock(pos);
                        if (b == null || b.Id == 0) continue;
                        Cuboidf[] boxes = b.GetCollisionBoxes(ba, pos);
                        if (boxes == null) continue;
                        foreach (Cuboidf c in boxes)
                        {
                            if (c == null) continue;
                            // xz overlap of the box with the foot square
                            if (bx + c.X2 <= x - half || bx + c.X1 >= x + half || bz + c.Z2 <= z - half || bz + c.Z1 >= z + half) continue;
                            double top = by + c.Y2, bottom = by + c.Y1;
                            if (bottom < yTop - 0.01 && top > yTop + 0.01) { blocked = true; return double.NaN; }
                            if (top <= yTop + 0.01 && (double.IsNaN(best) || top > best)) best = top;
                        }
                    }
            return best;
        }

        // v052-fixes: ray endpoints are in InternalY (y + dimension * 32768, like EntityPos.XYZ), the callers pass the local Y
        public bool Clear(double ax, double ay, double az, double bx, double by, double bz)
        {
            if (world == null) return false;
            return Explosives.Explosion.HasLineOfSight(world, new Vec3d(ax, ay + dim * 32768.0, az), new Vec3d(bx, by + dim * 32768.0, bz));
        }
    }
}
