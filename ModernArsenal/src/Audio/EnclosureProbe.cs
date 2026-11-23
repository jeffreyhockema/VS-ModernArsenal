using System;
using Vintagestory.API.Common;

namespace ModernArsenal.Audio
{
    /// <summary>
    /// v06-audio: samples the world around a point (1 ray up, 8 horizontal, half-block steps, at most about 190 block lookups, a rain-map
    /// early-out under open sky) and scores it with <see cref="EnclosureScore"/>. One instance per side; main thread only (reuses its buffers).
    /// The last result is cached for <see cref="CacheMs"/> while the point stays within a block or two, so a burst costs one probe.
    /// </summary>
    public sealed class EnclosureProbe
    {
        public const long CacheMs = 500;
        private static readonly float[] Dx = new float[8], Dz = new float[8];
        private readonly float[] side = new float[8];
        private double cx, cy, cz;
        private long cacheAt = long.MinValue;
        private float cached;

        static EnclosureProbe()
        {
            for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4.0; Dx[i] = (float)Math.Cos(a); Dz[i] = (float)Math.Sin(a); }
        }

        /// <summary>Enclosure score 0..1 at the point (typically the head; <paramref name="y"/> is the InternalY, dimension aware). <paramref name="nowMs"/> is a monotonic clock.</summary>
        public float Score(IBlockAccessor ba, double x, double y, double z, long nowMs)
        {
            if (ba == null) return 0f;
            double dx = x - cx, dy = y - cy, dz = z - cz;
            if (cacheAt != long.MinValue && nowMs >= cacheAt && nowMs - cacheAt < CacheMs && dx * dx + dy * dy + dz * dz < 2.25) return cached;
            float s;
            try { s = Compute(ba, x, y, z); }
            catch (Exception) { s = 0f; }   // never let a world lookup break a shot or a packet handler
            cx = x; cy = y; cz = z; cacheAt = nowMs; cached = s;
            return s;
        }

        /// <summary>v06r-client CLI-4: splits an InternalY (y + dimension * 32768, like <c>EntityPos.XYZ</c>) into the dimension and the local Y.</summary>
        internal static double SplitInternalY(double internalY, out int dimension)
        {
            dimension = (int)Math.Floor(internalY / 32768.0);
            return internalY - dimension * 32768.0;
        }

        private float Compute(IBlockAccessor ba, double x, double y, double z)
        {
            y = SplitInternalY(y, out int dim);
            pos.dimension = dim;
            int bx = (int)Math.Floor(x), by = (int)Math.Floor(y), bz = (int)Math.Floor(z);
            // Open sky above (nothing blocks rain at or above this height): cannot be enclosed.
            if (dim == 0 && by >= ba.GetRainMapHeightAt(bx, bz)) return 0f;   // the rain map is per column of dimension 0 only

            float up = float.PositiveInfinity;
            for (float d = 0.5f; d <= EnclosureScore.MaxUp; d += 0.5f)
            {
                if (Solid(ba, bx, (int)Math.Floor(y + d), bz)) { up = d; break; }
            }
            if (!(up < EnclosureScore.MaxUp)) return 0f;

            for (int i = 0; i < 8; i++)
            {
                float hit = float.PositiveInfinity;
                for (float d = 0.5f; d <= EnclosureScore.MaxSide; d += 0.5f)
                {
                    if (Solid(ba, (int)Math.Floor(x + Dx[i] * d), by, (int)Math.Floor(z + Dz[i] * d))) { hit = d; break; }
                }
                side[i] = hit;
            }
            return EnclosureScore.Score(up, side, 8);
        }

        private readonly Vintagestory.API.MathTools.BlockPos pos = new Vintagestory.API.MathTools.BlockPos(0, 0, 0, 0);

        private bool Solid(IBlockAccessor ba, int x, int y, int z)
        {
            pos.Set(x, y, z);
            Block b = ba.GetBlock(pos);
            return b != null && b.Id != 0 && b.CollisionBoxes != null && b.CollisionBoxes.Length > 0;
        }
    }
}
