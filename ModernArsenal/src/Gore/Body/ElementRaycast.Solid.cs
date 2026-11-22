using System;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// v0.5 (precise hits, shared with Firearms/Ballistics/EntityHitTest): the bullet-vs-model test. Unlike <see cref="Cast"/>
    /// (wound placement: only DRAWN sides the ray runs into), this treats every solid element as a closed box, because a round
    /// that enters a body through a side that is not drawn (the polar bear's open belly, a buried joint side) still struck it.
    /// </summary>
    internal sealed partial class ElementRaycast
    {
        /// <summary>
        /// Nearest entry, t in [0, maxT] (origin relative to entity.Pos, dir normalized), into the closed box of a solid element
        /// (<see cref="BodyShapeInfo.Solid"/>). When no box is struck exactly and <paramref name="inflate"/> &gt; 0, the boxes grown
        /// by that many world blocks on every side are tried (the hit forgiveness for the gap between the server's pose estimate
        /// and the client's animation); the result then lies on the REAL box: the point of the box closest to the ray, pushed onto
        /// its nearest side (<see cref="ElementHit.Near"/> = true, <paramref name="exact"/> = false). An exact hit always wins over a
        /// margin-only one. Elements in <paramref name="skip"/> (severed) are ignored. Allocation-free.
        /// </summary>
        public bool CastSolid(BodyShapeInfo info, double ox, double oy, double oz, double dx, double dy, double dz, double maxT, bool[] skip, float inflate, out ElementHit hit, out bool exact)
        {
            hit = default;
            hit.Element = -1;
            exact = false;
            double bestExact = double.MaxValue, bestMargin = double.MaxValue;
            int exactEl = -1, marginEl = -1, exactAxis = 0;
            bool exactMax = false;
            for (int i = 0; i < count; i++)
            {
                if (!solid[i] || (skip != null && skip[i])) continue;
                Local(i, ox, oy, oz, dx, dy, dz, out double lox, out double loy, out double loz, out double ldx, out double ldy, out double ldz);
                float sx = info.SizeX[i], sy = info.SizeY[i], sz = info.SizeZ[i];
                if (SlabRange(lox, loy, loz, ldx, ldy, ldz, 0, 0, 0, sx, sy, sz, out double t, out int axis, out bool maxSide))
                {
                    if (t <= maxT && t < bestExact) { bestExact = t; exactEl = i; exactAxis = axis; exactMax = maxSide; }
                    continue;
                }
                if (inflate <= 0 || exactEl >= 0) continue;
                int s = i * 3;
                double ix = inflate / Math.Max(1e-6, axisScale[s]), iy = inflate / Math.Max(1e-6, axisScale[s + 1]), iz = inflate / Math.Max(1e-6, axisScale[s + 2]);
                if (SlabRange(lox, loy, loz, ldx, ldy, ldz, -ix, -iy, -iz, sx + ix, sy + iy, sz + iz, out double tm, out _, out _) && tm <= maxT && tm < bestMargin)
                {
                    bestMargin = tm; marginEl = i;
                }
            }
            if (exactEl >= 0)
            {
                int i = exactEl;
                Local(i, ox, oy, oz, dx, dy, dz, out double lox, out double loy, out double loz, out double ldx, out double ldy, out double ldz);
                double t = bestExact;
                hit.Element = i;
                hit.T = t;
                hit.LX = (float)GameMath.Clamp(lox + ldx * t, 0, info.SizeX[i]);
                hit.LY = (float)GameMath.Clamp(loy + ldy * t, 0, info.SizeY[i]);
                hit.LZ = (float)GameMath.Clamp(loz + ldz * t, 0, info.SizeZ[i]);
                hit.Face = BodyMath.FaceOf(exactAxis, exactMax);
                hit.WX = ox + dx * t; hit.WY = oy + dy * t; hit.WZ = oz + dz * t;
                SetDir(ref hit, ldx, ldy, ldz);
                exact = true;
                return true;
            }
            if (marginEl < 0) return false;
            {
                int i = marginEl;
                Local(i, ox, oy, oz, dx, dy, dz, out double lox, out double loy, out double loz, out double ldx, out double ldy, out double ldz);
                float sx = info.SizeX[i], sy = info.SizeY[i], sz = info.SizeZ[i];
                int s = i * 3;
                // the ray point closest to the real box: sample the chord through the grown box (it is at most a few margins long)
                double minScale = Math.Max(1e-6, Math.Min(axisScale[s], Math.Min(axisScale[s + 1], axisScale[s + 2])));
                double maxSize = Math.Max(sx, Math.Max(sy, sz));
                double span = maxSize + 4 * inflate / minScale;
                double bestD = double.MaxValue, bt = bestMargin, qx = 0, qy = 0, qz = 0;
                for (int k = 0; k <= 16; k++)
                {
                    double tk = Math.Min(maxT, bestMargin + span * k / 16.0);
                    double px = lox + ldx * tk, py = loy + ldy * tk, pz = loz + ldz * tk;
                    double cx = GameMath.Clamp(px, 0, sx), cy = GameMath.Clamp(py, 0, sy), cz = GameMath.Clamp(pz, 0, sz);
                    double ex = (px - cx) * axisScale[s], ey = (py - cy) * axisScale[s + 1], ez = (pz - cz) * axisScale[s + 2];
                    double d2 = ex * ex + ey * ey + ez * ez;
                    if (d2 < bestD) { bestD = d2; bt = tk; qx = cx; qy = cy; qz = cz; }
                }
                // onto the side nearest to that point, preferring a side that faces the ray
                int face = NearestSide(qx, qy, qz, sx, sy, sz, ldx, ldy, ldz);
                int ax = AxisOfFace(face);
                bool mx = IsMaxFace(face);
                double plane = mx ? (ax == 0 ? sx : ax == 1 ? sy : sz) : 0;
                if (ax == 0) qx = plane; else if (ax == 1) qy = plane; else qz = plane;
                hit.Element = i;
                hit.T = bt;
                hit.LX = (float)qx; hit.LY = (float)qy; hit.LZ = (float)qz;
                hit.Face = face;
                hit.Near = true;
                ToWorld(i, qx, qy, qz, out hit.WX, out hit.WY, out hit.WZ);
                SetDir(ref hit, ldx, ldy, ldz);
                return true;
            }
        }

        /// <summary>The element may stop a bullet (solid and prepared).</summary>
        public bool IsSolid(int i) => i >= 0 && i < count && solid[i];

        /// <summary>Box side (BlockFacing index) closest to the point; among near-equal ones, the one facing the ray (element space).</summary>
        private static int NearestSide(double qx, double qy, double qz, float sx, float sy, float sz, double ldx, double ldy, double ldz)
        {
            int best = -1;
            double bestScore = double.MaxValue;
            for (int f = 0; f < 6; f++)
            {
                int ax = AxisOfFace(f);
                bool mx = IsMaxFace(f);
                double v = ax == 0 ? qx : ax == 1 ? qy : qz;
                double size = ax == 0 ? sx : ax == 1 ? sy : sz;
                double dist = mx ? size - v : v;
                double d = ax == 0 ? ldx : ax == 1 ? ldy : ldz;
                bool facesRay = mx ? d < 0 : d > 0;
                double score = dist + (facesRay ? 0 : 1e-3);
                if (score < bestScore) { bestScore = score; best = f; }
            }
            return best;
        }

        private void Local(int i, double ox, double oy, double oz, double dx, double dy, double dz,
            out double lox, out double loy, out double loz, out double ldx, out double ldy, out double ldz)
        {
            int b = i * 16;
            lox = inv[b] * ox + inv[b + 4] * oy + inv[b + 8] * oz + inv[b + 12];
            loy = inv[b + 1] * ox + inv[b + 5] * oy + inv[b + 9] * oz + inv[b + 13];
            loz = inv[b + 2] * ox + inv[b + 6] * oy + inv[b + 10] * oz + inv[b + 14];
            ldx = inv[b] * dx + inv[b + 4] * dy + inv[b + 8] * dz;
            ldy = inv[b + 1] * dx + inv[b + 5] * dy + inv[b + 9] * dz;
            ldz = inv[b + 2] * dx + inv[b + 6] * dy + inv[b + 10] * dz;
        }

        /// <summary>Ray vs. box [lo, hi] (element space): entry parameter t &gt;= 0 (0 when the origin is inside), entry axis and side.</summary>
        internal static bool SlabRange(double ox, double oy, double oz, double dx, double dy, double dz, double x1, double y1, double z1, double x2, double y2, double z2, out double tEnter, out int axis, out bool maxSide)
        {
            tEnter = 0; axis = 0; maxSide = false;
            double tmin = double.MinValue, tmax = double.MaxValue;
            if (!SlabAxis(ox, dx, x1, x2, 0, ref tmin, ref tmax, ref axis, ref maxSide)) return false;
            if (!SlabAxis(oy, dy, y1, y2, 1, ref tmin, ref tmax, ref axis, ref maxSide)) return false;
            if (!SlabAxis(oz, dz, z1, z2, 2, ref tmin, ref tmax, ref axis, ref maxSide)) return false;
            if (tmax < 0 || tmax < tmin) return false;
            tEnter = Math.Max(0, tmin);
            return true;
        }

        private static bool SlabAxis(double o, double d, double a, double b, int ax, ref double tmin, ref double tmax, ref int axis, ref bool maxSide)
        {
            if (Math.Abs(d) < 1e-12) return o >= a && o <= b;
            double t1 = (a - o) / d, t2 = (b - o) / d;
            bool enterMax = false;
            if (t1 > t2) { double t = t1; t1 = t2; t2 = t; enterMax = true; }
            if (t1 > tmin) { tmin = t1; axis = ax; maxSide = enterMax; }
            if (t2 < tmax) tmax = t2;
            return tmin <= tmax;
        }
    }
}
