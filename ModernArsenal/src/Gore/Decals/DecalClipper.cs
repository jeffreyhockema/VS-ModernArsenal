using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// Places a block decal: finds the collision-box face under the point (slabs, stairs, snow layers), builds the decal quad in
    /// that plane (size, rotation, stretch), clips it (Sutherland-Hodgman) to every coplanar, exposed box face of the block and its
    /// neighbours, and writes the pieces into a <see cref="BlockDecal"/>. Faces are axis aligned, so the clip runs in 2D on the
    /// two world axes of the face plane and the texture coordinates are interpolated exactly. Nothing wraps around an edge onto a
    /// perpendicular face (no stretched texels). Main thread only (shared scratch buffers).
    /// </summary>
    public sealed class DecalClipper
    {
        /// <summary>Distance of the decal above the surface (blocks). The shader adds a distance-scaled pull towards the camera.</summary>
        public const float SurfaceOffset = 0.0025f;
        /// <summary>Most block faces one decal may cover (big scorches).</summary>
        public const int MaxPieces = 25;
        public const int MaxPieceVerts = 8;

        private readonly ICoreClientAPI capi;
        private readonly BlockPos tmpPos = new BlockPos(0);
        private readonly BlockPos tmpFront = new BlockPos(0);

        // polygon scratch: (u, v, s, t) per vertex
        private readonly float[] polyA = new float[4 * 16], polyB = new float[4 * 16];
        private readonly float[] quad = new float[4 * 4];

        public DecalClipper(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        /// <summary>World axis index (0 x, 1 y, 2 z) of the face normal, and the two tangent axes.</summary>
        public static void Axes(BlockFacing face, out int k, out int tu, out int tv)
        {
            k = face.Axis == EnumAxis.X ? 0 : face.Axis == EnumAxis.Y ? 1 : 2;
            if (k == 1) { tu = 0; tv = 2; }
            else if (k == 0) { tu = 2; tv = 1; }
            else { tu = 0; tv = 1; }
        }

        private static float Min(Cuboidf b, int axis) => axis == 0 ? b.X1 : axis == 1 ? b.Y1 : b.Z1;
        private static float Max(Cuboidf b, int axis) => axis == 0 ? b.X2 : axis == 1 ? b.Y2 : b.Z2;
        private static int Coord(BlockPos p, int axis) => axis == 0 ? p.X : axis == 1 ? p.InternalY : p.Z;
        private static double Coord(Vec3d p, int axis) => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;

        /// <summary>
        /// Builds the pieces of a decal into <paramref name="d"/> (geometry + per-piece block keys). Returns false when the decal
        /// would not touch any exposed face (refused).
        /// </summary>
        public bool Build(in BlockDecalSpec spec, BlockDecal d, DecalCell cell, System.Func<Block, DecalKind, bool> accepts)
        {
            IBlockAccessor ba = capi.World.BlockAccessor;
            BlockFacing face = spec.Face;
            Axes(face, out int k, out int tu, out int tv);
            int sgn = k == 0 ? face.Normali.X : k == 1 ? face.Normali.Y : face.Normali.Z;

            Block block = ba.GetBlock(spec.Pos);
            if (block == null || block.Id == 0 || !accepts(block, spec.Kind)) return false;
            Cuboidf[] boxes = block.GetCollisionBoxes(ba, spec.Pos);
            if (boxes == null || boxes.Length == 0) return false;

            // ---- the face plane under the point: the box face nearest to it (in plane distance + outside-rect distance)
            double px = spec.Point.X - spec.Pos.X, py = spec.Point.Y - spec.Pos.InternalY, pz = spec.Point.Z - spec.Pos.Z;
            double pk = k == 0 ? px : k == 1 ? py : pz, pu = tu == 0 ? px : tu == 1 ? py : pz, pv = tv == 0 ? px : tv == 1 ? py : pz;
            double best = double.MaxValue;
            float plane = 0;
            for (int i = 0; i < boxes.Length; i++)
            {
                Cuboidf b = boxes[i];
                if (b == null) continue;
                float pl = sgn > 0 ? Max(b, k) : Min(b, k);
                double du = Math.Max(0, Math.Max(Min(b, tu) - pu, pu - Max(b, tu)));
                double dv = Math.Max(0, Math.Max(Min(b, tv) - pv, pv - Max(b, tv)));
                double score = Math.Abs(pk - pl) + du + dv;
                if (score < best) { best = score; plane = pl; }
            }
            if (best > 0.75) return false;
            double planeWorld = Coord(spec.Pos, k) + plane;

            // ---- decal quad in the plane (u, v world coords; s, t texture coords 0..1)
            double cu = Coord(spec.Point, tu), cv = Coord(spec.Point, tv);
            float size = GameMath.Clamp(spec.Size, 0.01f, 8f);
            float stretch = GameMath.Clamp(spec.Stretch <= 0 ? 1f : spec.Stretch, 1f, 6f);
            double ang = spec.RotDeg * GameMath.DEG2RAD;
            if (stretch > 1.01f && spec.StretchDir != null)
            {
                float sdu = tu == 0 ? spec.StretchDir.X : tu == 1 ? spec.StretchDir.Y : spec.StretchDir.Z;
                float sdv = tv == 0 ? spec.StretchDir.X : tv == 1 ? spec.StretchDir.Y : spec.StretchDir.Z;
                if (sdu * sdu + sdv * sdv > 0.0025f) ang = Math.Atan2(sdv, sdu);
                else stretch = 1f;
            }
            float halfL = size * 0.5f * stretch, halfW = size * 0.5f;
            float ax = (float)Math.Cos(ang), ay = (float)Math.Sin(ang);
            // local x along (ax, ay) = texture +s; local y along (-ay, ax) = texture -t (t grows downwards in the image)
            for (int c = 0; c < 4; c++)
            {
                float lx = c == 1 || c == 2 ? 0.5f : -0.5f;
                float ly = c >= 2 ? 0.5f : -0.5f;
                quad[c * 4 + 0] = (float)(ax * lx * 2 * halfL - ay * ly * 2 * halfW);
                quad[c * 4 + 1] = (float)(ay * lx * 2 * halfL + ax * ly * 2 * halfW);
                quad[c * 4 + 2] = lx + 0.5f;
                quad[c * 4 + 3] = 0.5f - ly;
            }
            // quad u/v are relative to (cu, cv) for precision; bounding rect in world coords
            float minU = float.MaxValue, maxU = float.MinValue, minV = float.MaxValue, maxV = float.MinValue;
            for (int c = 0; c < 4; c++)
            {
                minU = Math.Min(minU, quad[c * 4]); maxU = Math.Max(maxU, quad[c * 4]);
                minV = Math.Min(minV, quad[c * 4 + 1]); maxV = Math.Max(maxV, quad[c * 4 + 1]);
            }
            int bu0 = (int)Math.Floor(cu + minU), bu1 = (int)Math.Floor(cu + maxU - 1e-6);
            int bv0 = (int)Math.Floor(cv + minV), bv1 = (int)Math.Floor(cv + maxV - 1e-6);
            int baseU = Coord(spec.Pos, tu), baseV = Coord(spec.Pos, tv);
            bu0 = Math.Max(bu0, baseU - 3); bu1 = Math.Min(bu1, baseU + 3);
            bv0 = Math.Max(bv0, baseV - 3); bv1 = Math.Min(bv1, baseV + 3);

            d.BeginGeometry();
            d.Face = face.Index;
            d.Cu = cu; d.Cv = cv; d.Plane = planeWorld + sgn * SurfaceOffset;
            d.K = k; d.Tu = tu; d.Tv = tv;
            float cellW = cell.U1 - cell.U0, cellH = cell.V1 - cell.V0;
            int layer = Coord(spec.Pos, k);

            for (int bu = bu0; bu <= bu1; bu++)
                for (int bv = bv0; bv <= bv1; bv++)
                {
                    if (d.PieceCount >= MaxPieces) break;
                    SetPos(tmpPos, k, tu, tv, layer, bu, bv, spec.Pos.dimension);
                    bool main = bu == baseU && bv == baseV;
                    Block nb = main ? block : ba.GetBlock(tmpPos);
                    if (nb == null || nb.Id == 0) continue;
                    if (!main && !accepts(nb, spec.Kind)) continue;
                    // a bullet hole is a mark IN one material: it may continue onto a neighbour of the same material only
                    if (!main && (spec.Kind == DecalKind.BulletHole || spec.Kind == DecalKind.Chip) && nb.BlockMaterial != block.BlockMaterial) continue;
                    Cuboidf[] nboxes = main ? boxes : nb.GetCollisionBoxes(ba, tmpPos);
                    if (nboxes == null) continue;
                    for (int i = 0; i < nboxes.Length && d.PieceCount < MaxPieces; i++)
                    {
                        Cuboidf b = nboxes[i];
                        if (b == null) continue;
                        float pl = sgn > 0 ? Max(b, k) : Min(b, k);
                        if (Math.Abs(layer + pl - planeWorld) > 1e-3) continue;
                        // face rect relative to the decal centre
                        float r0u = (float)(bu + Min(b, tu) - cu), r1u = (float)(bu + Max(b, tu) - cu);
                        float r0v = (float)(bv + Min(b, tv) - cv), r1v = (float)(bv + Max(b, tv) - cv);
                        if (r1u - r0u < 1e-4f || r1v - r0v < 1e-4f) continue;
                        int n = Clip(r0u, r1u, r0v, r1v);
                        if (n < 3) continue;
                        // exposure: a box face on the block boundary needs a non-solid, non-liquid block in front of it
                        bool boundary = sgn > 0 ? pl > 0.999f : pl < 0.001f;
                        if (boundary)
                        {
                            tmpFront.dimension = tmpPos.dimension;
                            tmpFront.Set(tmpPos.X + face.Normali.X, tmpPos.Y + face.Normali.Y, tmpPos.Z + face.Normali.Z);
                            Block fb = ba.GetBlock(tmpFront);
                            if (fb != null && fb.Id != 0)
                            {
                                if ((fb.SideSolid[face.Opposite.Index] && fb.BlockMaterial != EnumBlockMaterial.Glass && fb.BlockMaterial != EnumBlockMaterial.Ice) || fb.IsLiquid()) continue;   // seen through glass: still exposed
                            }
                            Block fl = ba.GetBlock(tmpFront, BlockLayersAccess.Fluid);
                            if (fl != null && fl.Id != 0 && fl.IsLiquid()) continue;
                        }
                        // emit the piece
                        if (!d.AddPiece(tmpPos.X, tmpPos.InternalY, tmpPos.Z, boundary, n)) break;
                        for (int vtx = 0; vtx < n; vtx++)
                        {
                            float u = polyA[vtx * 4], v = polyA[vtx * 4 + 1], s = polyA[vtx * 4 + 2], t = polyA[vtx * 4 + 3];
                            d.AddVertex(u, v, cell.U0 + s * cellW, cell.V0 + t * cellH);
                        }
                    }
                }
            return d.PieceCount > 0;
        }

        private static void SetPos(BlockPos p, int k, int tu, int tv, int layer, int bu, int bv, int dim)
        {
            int x = k == 0 ? layer : tu == 0 ? bu : bv;
            int y = k == 1 ? layer : tu == 1 ? bu : bv;
            int z = k == 2 ? layer : tu == 2 ? bu : bv;
            p.dimension = dim;
            p.Set(x, y - dim * BlockPos.DimensionBoundary, z);
        }

        /// <summary>Clips the quad (scratch) to the rect; the result is in polyA. Returns the vertex count.</summary>
        private int Clip(float u0, float u1, float v0, float v1)
        {
            Array.Copy(quad, polyA, 16);
            int n = 4;
            n = ClipEdge(polyA, n, polyB, 0, u0, true);
            n = ClipEdge(polyB, n, polyA, 0, u1, false);
            n = ClipEdge(polyA, n, polyB, 1, v0, true);
            n = ClipEdge(polyB, n, polyA, 1, v1, false);
            return n;
        }

        /// <summary>One Sutherland-Hodgman pass: keep the side coord &gt;= lim (keepGreater) or &lt;= lim.</summary>
        private static int ClipEdge(float[] src, int n, float[] dst, int axis, float lim, bool keepGreater)
        {
            int m = 0;
            if (n < 3) return 0;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float a = src[i * 4 + axis], b = src[j * 4 + axis];
                bool ina = keepGreater ? a >= lim : a <= lim;
                bool inb = keepGreater ? b >= lim : b <= lim;
                if (ina && m < 16) { Array.Copy(src, i * 4, dst, m * 4, 4); m++; }
                if (ina != inb && m < 16)
                {
                    float f = (lim - a) / (b - a);
                    for (int c = 0; c < 4; c++) dst[m * 4 + c] = src[i * 4 + c] + (src[j * 4 + c] - src[i * 4 + c]) * f;
                    dst[m * 4 + axis] = lim;
                    m++;
                }
            }
            return m;
        }
    }
}
