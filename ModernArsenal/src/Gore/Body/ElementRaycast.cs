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
    internal sealed partial class ElementRaycast
    {
        private float[] world = new float[16 * 64];
        private float[] inv = new float[16 * 64];
        private bool[] valid = new bool[64];
        /// <summary>v0.5: the element may stop a bullet (<see cref="BodyShapeInfo.Solid"/>, invertible).</summary>
        private bool[] solid = new bool[64];
        /// <summary>v0.5: world length of one element-local block along x / y / z (3 per element), for the hit forgiveness margin.</summary>
        private float[] axisScale = new float[3 * 64];
        private readonly float[] tmp = new float[16];
        private readonly float[] tmp2 = new float[16];
        private int count;

        /// <summary>Builds the per-element world (entity-relative) and inverse matrices from the pose matrices.</summary>
        public void Prepare(BodyShapeInfo info, float[] poseMats, float[] model, float offX, float offY, float offZ)
        {
            count = info.Count;
            if (world.Length < count * 16) { world = new float[count * 16]; inv = new float[count * 16]; valid = new bool[count]; solid = new bool[count]; axisScale = new float[count * 3]; }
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
                for (int a = 0; a < 3; a++)
                    axisScale[i * 3 + a] = (float)Math.Sqrt(tmp2[a * 4] * tmp2[a * 4] + tmp2[a * 4 + 1] * tmp2[a * 4 + 1] + tmp2[a * 4 + 2] * tmp2[a * 4 + 2]);
                bool isSolid = info.Solid != null && info.Solid[i];
                bool inverted = (info.Hittable[i] || isSolid) && Mat4f.Invert(tmp2, tmp2) != null;
                valid[i] = inverted && info.Hittable[i];
                solid[i] = inverted && isSolid;
                if (inverted) Array.Copy(tmp2, 0, inv, i * 16, 16);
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
        /// The v0.3 test, kept only for the /arsenal gore raygrid comparison (before / after numbers): slab test against the whole
        /// box (any side, drawn or not), fallback = the box closest to the ray within <paramref name="nearFallback"/>, its mark on
        /// whichever side that closest point lies (often a side the shooter cannot see).
        /// </summary>
        public bool CastLegacy(BodyShapeInfo info, double ox, double oy, double oz, double dx, double dy, double dz, double maxT, bool[] skip, float nearFallback, out ElementHit hit)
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

        /// <summary>
        /// Nearest DRAWN element side the ray runs into, along origin + t * dir, t in [0, maxT] (origin relative to entity.Pos,
        /// dir normalized). Only sides that are rendered (<see cref="BodyShapeInfo.FaceMask"/>) and face the ray count, so the mark
        /// always lands on a surface the shooter can see: a side that is not drawn is either buried in another element or open
        /// (fur fringes, the bear's bottoms), and the ray passes through it to the next drawn side. Elements in
        /// <paramref name="skip"/> (severed) are ignored. With <paramref name="snapDistance"/> &gt; 0 and no side hit (the ray went
        /// through the hitbox but past the model: between the legs, beside a thin post, over the back), the drawn, ray-facing side
        /// closest to the ray within that distance (blocks) is used instead (<see cref="ElementHit.Near"/>), so every hit leaves a
        /// mark where the shooter sees it.
        /// </summary>
        public bool Cast(BodyShapeInfo info, double ox, double oy, double oz, double dx, double dy, double dz, double maxT, bool[] skip, float snapDistance, out ElementHit hit)
        {
            hit = default;
            hit.Element = -1;
            double best = double.MaxValue;
            byte[] masks = info.FaceMask;
            for (int i = 0; i < count; i++)
            {
                if (!valid[i] || (skip != null && skip[i])) continue;
                int mask = masks != null ? masks[i] : BodyShapeInfo.AllFaces;
                if (mask == 0) continue;
                int b = i * 16;
                double lox = inv[b] * ox + inv[b + 4] * oy + inv[b + 8] * oz + inv[b + 12];
                double loy = inv[b + 1] * ox + inv[b + 5] * oy + inv[b + 9] * oz + inv[b + 13];
                double loz = inv[b + 2] * ox + inv[b + 6] * oy + inv[b + 10] * oz + inv[b + 14];
                double ldx = inv[b] * dx + inv[b + 4] * dy + inv[b + 8] * dz;
                double ldy = inv[b + 1] * dx + inv[b + 5] * dy + inv[b + 9] * dz;
                double ldz = inv[b + 2] * dx + inv[b + 6] * dy + inv[b + 10] * dz;
                float sx = info.SizeX[i], sy = info.SizeY[i], sz = info.SizeZ[i];
                for (int f = 0; f < 6; f++)
                {
                    if ((mask & (1 << f)) == 0) continue;
                    if (!FaceT(f, lox, loy, loz, ldx, ldy, ldz, sx, sy, sz, out double t, out double px, out double py, out double pz)) continue;
                    if (t < 0 || t > maxT || t >= best) continue;
                    const double eps = 1e-4;
                    if (px < -eps || px > sx + eps || py < -eps || py > sy + eps || pz < -eps || pz > sz + eps) continue;
                    best = t;
                    hit.Element = i;
                    hit.T = t;
                    hit.LX = (float)GameMath.Clamp(px, 0, sx);
                    hit.LY = (float)GameMath.Clamp(py, 0, sy);
                    hit.LZ = (float)GameMath.Clamp(pz, 0, sz);
                    hit.Face = f;
                    SetDir(ref hit, ldx, ldy, ldz);
                }
            }
            if (hit.Element >= 0)
            {
                hit.WX = ox + dx * hit.T; hit.WY = oy + dy * hit.T; hit.WZ = oz + dz * hit.T;
                return true;
            }
            if (snapDistance <= 0) return false;
            // prefer sides that face the shooter properly (a mark on a side seen edge-on reads as no mark at all)
            if (Snap(info, ox, oy, oz, dx, dy, dz, maxT, skip, snapDistance, SnapMinFacing, out hit)) return true;
            return Snap(info, ox, oy, oz, dx, dy, dz, maxT, skip, snapDistance, 0.0, out hit);
        }

        /// <summary>Snapped marks only go on sides within ~75 degrees of facing the shooter (cosine), when there is one.</summary>
        public const double SnapMinFacing = 0.26;

        /// <summary>
        /// The fallback of <see cref="Cast"/>: over every drawn side that faces the ray, the point of the side (clamped into its
        /// rectangle) where the ray crosses the side's plane; the one closest to the ray wins, unless that point is buried inside
        /// another element (a joint: the top of a paw inside the leg). Distances are world blocks, perpendicular to the ray.
        /// </summary>

        private bool Snap(BodyShapeInfo info, double ox, double oy, double oz, double dx, double dy, double dz, double maxT, bool[] skip, float maxDist, double minFacing, out ElementHit hit)
        {
            hit = default;
            hit.Element = -1;
            double bestD = maxDist;
            byte[] masks = info.FaceMask;
            for (int i = 0; i < count; i++)
            {
                if (!valid[i] || (skip != null && skip[i])) continue;
                int mask = masks != null ? masks[i] : BodyShapeInfo.AllFaces;
                if (mask == 0) continue;
                int b = i * 16;
                double lox = inv[b] * ox + inv[b + 4] * oy + inv[b + 8] * oz + inv[b + 12];
                double loy = inv[b + 1] * ox + inv[b + 5] * oy + inv[b + 9] * oz + inv[b + 13];
                double loz = inv[b + 2] * ox + inv[b + 6] * oy + inv[b + 10] * oz + inv[b + 14];
                double ldx = inv[b] * dx + inv[b + 4] * dy + inv[b + 8] * dz;
                double ldy = inv[b + 1] * dx + inv[b + 5] * dy + inv[b + 9] * dz;
                double ldz = inv[b + 2] * dx + inv[b + 6] * dy + inv[b + 10] * dz;
                float sx = info.SizeX[i], sy = info.SizeY[i], sz = info.SizeZ[i];
                for (int f = 0; f < 6; f++)
                {
                    if ((mask & (1 << f)) == 0) continue;
                    if (!FaceT(f, lox, loy, loz, ldx, ldy, ldz, sx, sy, sz, out double t, out _, out _, out _)) continue;
                    if (minFacing > 0 && Facing(i, f, dx, dy, dz) < minFacing) continue;
                    if (t > maxT) t = maxT;
                    if (t < 0) t = 0;
                    // the ray point at that parameter, clamped into the side's rectangle (on its plane)
                    double px = lox + ldx * t, py = loy + ldy * t, pz = loz + ldz * t;
                    int axis = AxisOfFace(f);
                    double plane = IsMaxFace(f) ? (axis == 0 ? sx : axis == 1 ? sy : sz) : 0;
                    double qx = axis == 0 ? plane : GameMath.Clamp(px, 0, sx);
                    double qy = axis == 1 ? plane : GameMath.Clamp(py, 0, sy);
                    double qz = axis == 2 ? plane : GameMath.Clamp(pz, 0, sz);
                    ToWorld(i, qx, qy, qz, out double wx, out double wy, out double wz);
                    double vx = wx - ox, vy = wy - oy, vz = wz - oz;
                    double along = vx * dx + vy * dy + vz * dz;
                    if (along < 0) continue;
                    double rx = vx - dx * along, ry = vy - dy * along, rz = vz - dz * along;
                    double d = Math.Sqrt(rx * rx + ry * ry + rz * rz);
                    if (d >= bestD) continue;
                    WorldNormal(i, f, out double nx, out double ny, out double nz);
                    if (Buried(info, i, wx + nx * 0.01, wy + ny * 0.01, wz + nz * 0.01, skip)) continue;
                    bestD = d;
                    hit.Element = i;
                    hit.T = along;
                    hit.LX = (float)qx; hit.LY = (float)qy; hit.LZ = (float)qz;
                    hit.Face = f;
                    hit.WX = wx; hit.WY = wy; hit.WZ = wz;
                    SetDir(ref hit, ldx, ldy, ldz);
                    hit.Near = true;
                }
            }
            return hit.Element >= 0;
        }

        /// <summary>
        /// Cosine between side <paramref name="f"/>'s outward world normal and the reversed ray (1 = the side looks straight at the
        /// shooter, 0 = edge-on, below 0 = facing away). The normal is a covector: it maps with the inverse transpose, so
        /// non-uniform element scales are handled.
        /// </summary>
        public double Facing(int i, int f, double dx, double dy, double dz)
        {
            WorldNormal(i, f, out double nx, out double ny, out double nz);
            return -(nx * dx + ny * dy + nz * dz);
        }

        /// <summary>Unit outward world normal of side <paramref name="f"/> of element <paramref name="i"/>.</summary>
        public void WorldNormal(int i, int f, out double nx, out double ny, out double nz)
        {
            int b = i * 16, a = AxisOfFace(f);
            double sgn = IsMaxFace(f) ? 1 : -1;
            // row a of the inverse (column-major: inv[a], inv[4 + a], inv[8 + a])
            nx = inv[b + a] * sgn; ny = inv[b + 4 + a] * sgn; nz = inv[b + 8 + a] * sgn;
            BodyMath.Normalize(ref nx, ref ny, ref nz);
        }

        private static void SetDir(ref ElementHit hit, double ldx, double ldy, double ldz)
        {
            double l = Math.Sqrt(ldx * ldx + ldy * ldy + ldz * ldz);
            if (l > 1e-12) { hit.DX = (float)(ldx / l); hit.DY = (float)(ldy / l); hit.DZ = (float)(ldz / l); }
        }

        /// <summary>0 x, 1 y, 2 z for a BlockFacing index (0 N, 1 E, 2 S, 3 W, 4 U, 5 D).</summary>
        internal static int AxisOfFace(int f) => f == 1 || f == 3 ? 0 : f == 4 || f == 5 ? 1 : 2;

        /// <summary>The side lies on the box's max plane (E +x, U +y, S +z).</summary>
        internal static bool IsMaxFace(int f) => f == 1 || f == 4 || f == 2;

        /// <summary>
        /// Ray (element space) vs. the plane of side <paramref name="f"/> of box [0, s], only when the ray runs INTO that side
        /// (against its outward normal). Gives the plane parameter and the crossing point (not yet tested against the rectangle).
        /// </summary>
        internal static bool FaceT(int f, double ox, double oy, double oz, double dx, double dy, double dz, float sx, float sy, float sz, out double t, out double px, out double py, out double pz)
        {
            t = 0; px = py = pz = 0;
            int axis = AxisOfFace(f);
            bool max = IsMaxFace(f);
            double o = axis == 0 ? ox : axis == 1 ? oy : oz;
            double d = axis == 0 ? dx : axis == 1 ? dy : dz;
            // outward normal +axis on the max side, -axis on the min side: the ray must run against it
            if (max ? d > -1e-9 : d < 1e-9) return false;
            double plane = max ? (axis == 0 ? sx : axis == 1 ? sy : sz) : 0;
            t = (plane - o) / d;
            px = ox + dx * t; py = oy + dy * t; pz = oz + dz * t;
            if (axis == 0) px = plane; else if (axis == 1) py = plane; else pz = plane;
            return true;
        }

        /// <summary>The point (entity-relative world) lies inside element <paramref name="i"/>'s box, deeper than <paramref name="margin"/> (element units).</summary>
        public bool Inside(BodyShapeInfo info, int i, double wx, double wy, double wz, double margin)
        {
            if (i < 0 || i >= count || !valid[i]) return false;
            int b = i * 16;
            double lx = inv[b] * wx + inv[b + 4] * wy + inv[b + 8] * wz + inv[b + 12];
            double ly = inv[b + 1] * wx + inv[b + 5] * wy + inv[b + 9] * wz + inv[b + 13];
            double lz = inv[b + 2] * wx + inv[b + 6] * wy + inv[b + 10] * wz + inv[b + 14];
            return lx > margin && lx < info.SizeX[i] - margin && ly > margin && ly < info.SizeY[i] - margin && lz > margin && lz < info.SizeZ[i] - margin;
        }

        /// <summary>The point lies inside a drawn element other than <paramref name="self"/> (a mark there would be hidden).</summary>
        public bool Buried(BodyShapeInfo info, int self, double wx, double wy, double wz, bool[] skip = null)
        {
            byte[] masks = info.FaceMask;
            for (int k = 0; k < count; k++)
            {
                if (k == self || !valid[k] || (skip != null && skip[k]) || (masks != null && masks[k] == 0)) continue;
                if (Inside(info, k, wx, wy, wz, 0.002)) return true;
            }
            return false;
        }

        public bool Valid(int i) => i >= 0 && i < count && valid[i];
        public int Count => count;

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
