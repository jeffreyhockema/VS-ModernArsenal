using System;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gore.Body
{
    /// <summary>Result of a ray vs. shape-element test.</summary>
    internal struct ElementHit
    {
        public int Element;
        /// <summary>Ray parameter (blocks along the normalized ray).</summary>
        public double T;
        /// <summary>Hit point in element-local block units (origin at the element's From corner).</summary>
        public float LX, LY, LZ;
        /// <summary>BlockFacing index of the box side that was hit (element space).</summary>
        public int Face;
        /// <summary>Hit point relative to entity.Pos (world axes).</summary>
        public double WX, WY, WZ;
        /// <summary>The ray direction in element space (normalized), for the wound rotation / graze test.</summary>
        public float DX, DY, DZ;
        /// <summary>The fallback picked the closest element instead of a real intersection.</summary>
        public bool Near;
    }

    /// <summary>
    /// W3 (server). Ray vs. the oriented boxes of all shape elements in their posed model space (GORE_ARCHITECTURE §6.4):
    /// M_e = Model * AnimModelMatrix(e) (+ the shape offset term), slab test in element space against [0, (To - From) / 16].
    /// All buffers are owned by the instance (one per server, main thread only): no allocation per call.
    /// </summary>
    internal sealed class ElementRaycast
    {
        private float[] world = new float[16 * 64];
        private float[] inv = new float[16 * 64];
        private bool[] valid = new bool[64];
        private readonly float[] tmp = new float[16];
        private readonly float[] tmp2 = new float[16];
        private int count;

        /// <summary>Builds the per-element world (entity-relative) and inverse matrices from the pose matrices.</summary>
        public void Prepare(BodyShapeInfo info, float[] poseMats, float[] model, float offX, float offY, float offZ)
        {
            count = info.Count;
            if (world.Length < count * 16) { world = new float[count * 16]; inv = new float[count * 16]; valid = new bool[count]; }
            bool offset = offX != 0 || offY != 0 || offZ != 0;
            for (int i = 0; i < count; i++)
            {
                Array.Copy(poseMats, i * 16, tmp, 0, 16);
                if (offset)
                {
                    // skinned shape offset (EntityShapeRenderer translates the mesh before skinning): + linear(J) * offset,
                    // J = Anim(e) * inverseRest(e) (rest = info.RestMats)
                    Array.Copy(info.RestMats, i * 16, tmp2, 0, 16);
                    if (Mat4f.Invert(tmp2, tmp2) != null)
                    {
                        Mat4f.Mul(tmp2, tmp, tmp2);
                        BodyMath.TransformVector(tmp2, offX, offY, offZ, out double ox, out double oy, out double oz);
                        tmp[12] += (float)ox; tmp[13] += (float)oy; tmp[14] += (float)oz;
                    }
                }
                Mat4f.Mul(tmp2, model, tmp);
                Array.Copy(tmp2, 0, world, i * 16, 16);
                valid[i] = info.Hittable[i] && Mat4f.Invert(tmp2, tmp2) != null;
                if (valid[i]) Array.Copy(tmp2, 0, inv, i * 16, 16);
            }
        }

        /// <summary>World (entity-relative) matrix of an element after <see cref="Prepare"/>.</summary>
        public void WorldMatrix(int i, float[] into) => Array.Copy(world, i * 16, into, 0, 16);

        public void ToWorld(int i, double lx, double ly, double lz, out double wx, out double wy, out double wz)
        {
            int o = i * 16;
            wx = world[o] * lx + world[o + 4] * ly + world[o + 8] * lz + world[o + 12];
            wy = world[o + 1] * lx + world[o + 5] * ly + world[o + 9] * lz + world[o + 13];
            wz = world[o + 2] * lx + world[o + 6] * ly + world[o + 10] * lz + world[o + 14];
        }

        /// <summary>
        /// Nearest element hit along origin + t * dir, t in [0, maxT] (origin relative to entity.Pos, dir normalized). Elements
        /// in <paramref name="skip"/> (severed) are ignored. With <paramref name="nearFallback"/> &gt; 0 and no real hit, the
        /// element whose box comes closest to the ray within that distance (blocks) is returned instead.
        /// </summary>
        public bool Cast(BodyShapeInfo info, double ox, double oy, double oz, double dx, double dy, double dz, double maxT, bool[] skip, float nearFallback, out ElementHit hit)
        {
            hit = default;
            hit.Element = -1;
            double best = double.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (!valid[i] || (skip != null && skip[i])) continue;
                int b = i * 16;
                // ray in element space
                double lox = inv[b] * ox + inv[b + 4] * oy + inv[b + 8] * oz + inv[b + 12];
                double loy = inv[b + 1] * ox + inv[b + 5] * oy + inv[b + 9] * oz + inv[b + 13];
                double loz = inv[b + 2] * ox + inv[b + 6] * oy + inv[b + 10] * oz + inv[b + 14];
                double ldx = inv[b] * dx + inv[b + 4] * dy + inv[b + 8] * dz;
                double ldy = inv[b + 1] * dx + inv[b + 5] * dy + inv[b + 9] * dz;
                double ldz = inv[b + 2] * dx + inv[b + 6] * dy + inv[b + 10] * dz;
                if (!Slab(lox, loy, loz, ldx, ldy, ldz, info.SizeX[i], info.SizeY[i], info.SizeZ[i], out double tEnter, out int axis, out bool maxSide)) continue;
                if (tEnter < 0 || tEnter > maxT || tEnter >= best) continue;
                best = tEnter;
                hit.Element = i;
                hit.T = tEnter;
                hit.LX = (float)GameMath.Clamp(lox + ldx * tEnter, 0, info.SizeX[i]);
                hit.LY = (float)GameMath.Clamp(loy + ldy * tEnter, 0, info.SizeY[i]);
                hit.LZ = (float)GameMath.Clamp(loz + ldz * tEnter, 0, info.SizeZ[i]);
                hit.Face = BodyMath.FaceOf(axis, maxSide);
                double l = Math.Sqrt(ldx * ldx + ldy * ldy + ldz * ldz);
                if (l > 1e-12) { hit.DX = (float)(ldx / l); hit.DY = (float)(ldy / l); hit.DZ = (float)(ldz / l); }
            }
            if (hit.Element >= 0)
            {
                hit.WX = ox + dx * hit.T; hit.WY = oy + dy * hit.T; hit.WZ = oz + dz * hit.T;
                return true;
            }
            if (nearFallback <= 0) return false;
            return Nearest(info, ox, oy, oz, dx, dy, dz, maxT, skip, nearFallback, out hit);
        }

        /// <summary>Closest element to the ray (box surface point nearest to the ray, within <paramref name="maxDist"/>).</summary>
        private bool Nearest(BodyShapeInfo info, double ox, double oy, double oz, double dx, double dy, double dz, double maxT, bool[] skip, float maxDist, out ElementHit hit)
        {
            hit = default;
            hit.Element = -1;
            double bestD = maxDist;
            for (int i = 0; i < count; i++)
            {
                if (!valid[i] || (skip != null && skip[i])) continue;
                int b = i * 16;
                // box centre in entity-relative world space, its closest ray parameter
                double cx = 0.5 * info.SizeX[i], cy = 0.5 * info.SizeY[i], cz = 0.5 * info.SizeZ[i];
                ToWorld(i, cx, cy, cz, out double wx, out double wy, out double wz);
                double t = GameMath.Clamp((wx - ox) * dx + (wy - oy) * dy + (wz - oz) * dz, 0, maxT);
                double px = ox + dx * t, py = oy + dy * t, pz = oz + dz * t;
                // that ray point in element space, clamped onto the box
                double lx = inv[b] * px + inv[b + 4] * py + inv[b + 8] * pz + inv[b + 12];
                double ly = inv[b + 1] * px + inv[b + 5] * py + inv[b + 9] * pz + inv[b + 13];
                double lz = inv[b + 2] * px + inv[b + 6] * py + inv[b + 10] * pz + inv[b + 14];
                double qx = GameMath.Clamp(lx, 0, info.SizeX[i]), qy = GameMath.Clamp(ly, 0, info.SizeY[i]), qz = GameMath.Clamp(lz, 0, info.SizeZ[i]);
                ToWorld(i, qx, qy, qz, out double sx, out double sy, out double sz);
                double ddx = sx - px, ddy = sy - py, ddz = sz - pz;
                double d = Math.Sqrt(ddx * ddx + ddy * ddy + ddz * ddz);
                if (d >= bestD) continue;
                bestD = d;
                // put the point on the box face nearest to it
                double[] dist = { qx, info.SizeX[i] - qx, qy, info.SizeY[i] - qy, qz, info.SizeZ[i] - qz };
                int k = 0;
                for (int j = 1; j < 6; j++) if (dist[j] < dist[k]) k = j;
                int axis = k / 2;
                bool maxSide = (k & 1) == 1;
                if (axis == 0) qx = maxSide ? info.SizeX[i] : 0; else if (axis == 1) qy = maxSide ? info.SizeY[i] : 0; else qz = maxSide ? info.SizeZ[i] : 0;
                hit.Element = i;
                hit.LX = (float)qx; hit.LY = (float)qy; hit.LZ = (float)qz;
                hit.Face = BodyMath.FaceOf(axis, maxSide);
                ToWorld(i, qx, qy, qz, out hit.WX, out hit.WY, out hit.WZ);
                hit.T = t;
                double ldx = inv[b] * dx + inv[b + 4] * dy + inv[b + 8] * dz;
                double ldy = inv[b + 1] * dx + inv[b + 5] * dy + inv[b + 9] * dz;
                double ldz = inv[b + 2] * dx + inv[b + 6] * dy + inv[b + 10] * dz;
                double l = Math.Sqrt(ldx * ldx + ldy * ldy + ldz * ldz);
                if (l > 1e-12) { hit.DX = (float)(ldx / l); hit.DY = (float)(ldy / l); hit.DZ = (float)(ldz / l); }
                hit.Near = true;
            }
            return hit.Element >= 0;
        }

        /// <summary>Ray vs. axis-aligned box [0, s]: entry parameter, the axis and side of the entry face.</summary>
        private static bool Slab(double ox, double oy, double oz, double dx, double dy, double dz, float sx, float sy, float sz, out double tEnter, out int axis, out bool maxSide)
        {
            tEnter = double.MinValue;
            double tExit = double.MaxValue;
            axis = 0; maxSide = false;
            if (!Axis(ox, dx, sx, 0, ref tEnter, ref tExit, ref axis, ref maxSide)) return false;
            if (!Axis(oy, dy, sy, 1, ref tEnter, ref tExit, ref axis, ref maxSide)) return false;
            if (!Axis(oz, dz, sz, 2, ref tEnter, ref tExit, ref axis, ref maxSide)) return false;
            return tExit >= tEnter && tExit >= 0;
        }

        private static bool Axis(double o, double d, double s, int ax, ref double tEnter, ref double tExit, ref int axis, ref bool maxSide)
        {
            if (Math.Abs(d) < 1e-12)
            {
                return o >= 0 && o <= s;
            }
            double t1 = (0 - o) / d, t2 = (s - o) / d;
            bool enterMax = false;
            if (t1 > t2) { double t = t1; t1 = t2; t2 = t; enterMax = true; }
            if (t1 > tEnter) { tEnter = t1; axis = ax; maxSide = enterMax; }
            if (t2 < tExit) tExit = t2;
            return tEnter <= tExit;
        }
    }
}
