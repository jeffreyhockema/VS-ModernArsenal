using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// All block decals (oldest first) and their ONE static mesh. The mesh is rebuilt at most once per frame and only after a
    /// change (add, remove, expiry, light change, origin re-base); fades and growth run in the shader, so an unchanged frame costs
    /// nothing on the CPU. Pieces count against <see cref="GoreSettings.MaxDecals"/>; the oldest decal is removed first.
    /// Smooth per-vertex light: each vertex gets the bilinear mix of the four face-corner averages of the light in front of the
    /// face (like the block's own smooth lighting), refreshed round-robin (8 decals per frame).
    /// </summary>
    public sealed class BlockDecalStore : IDisposable
    {
        private const int LightRefreshPerFrame = 8;
        private const double RebaseDistance = 256;

        private readonly ICoreClientAPI capi;
        private readonly DecalMesh mesh;
        private readonly List<BlockDecal> decals = new List<BlockDecal>();
        private readonly Stack<BlockDecal> pool = new Stack<BlockDecal>();
        private int nextId = 1, pieceTotal, lightCursor;
        private bool dirty;
        private double ox, oy, oz;
        private bool originSet;
        private float expiryTimer;

        // light scratch: 3x3 front samples (r, g, b, sun) and 4 corners
        private readonly float[] samp = new float[9 * 4];
        private readonly bool[] sampOk = new bool[9];
        private readonly float[] corner = new float[4 * 4];
        private readonly BlockPos tmpPos = new BlockPos(0);

        public int Count => decals.Count;
        public int Pieces => pieceTotal;
        public double OriginX => ox;
        public double OriginY => oy;
        public double OriginZ => oz;
        public int IndexCount => mesh.Indices;
        public MeshRef MeshRef => mesh.Ref;
        public int Rebuilds { get; private set; }

        public BlockDecalStore(ICoreClientAPI capi)
        {
            this.capi = capi;
            mesh = new DecalMesh(capi);
        }

        public BlockDecal Rent()
        {
            BlockDecal d = pool.Count > 0 ? pool.Pop() : new BlockDecal();
            d.BeginGeometry();
            return d;
        }

        public void Return(BlockDecal d)
        {
            if (d != null) pool.Push(d);
        }

        /// <summary>Takes ownership of a built decal (or returns it to the pool when refused by the cap).</summary>
        public bool Commit(BlockDecal d)
        {
            int cap = GoreSettings.MaxDecals;
            if (cap <= 0 || d.LivePieces <= 0 || d.LivePieces > cap) { Return(d); return false; }
            while (decals.Count > 0 && pieceTotal + d.LivePieces > cap) RemoveIndex(0);
            d.Id = nextId++;
            ComputeLight(d);
            decals.Add(d);
            pieceTotal += d.LivePieces;
            dirty = true;
            return true;
        }

        private void RemoveIndex(int i)
        {
            BlockDecal d = decals[i];
            decals.RemoveAt(i);
            pieceTotal -= d.LivePieces;
            pool.Push(d);
            dirty = true;
        }

        /// <summary>Removes the pieces on this block (decals left without pieces go away).</summary>
        public void RemoveAt(int x, int y, int z)
        {
            for (int i = decals.Count - 1; i >= 0; i--)
            {
                BlockDecal d = decals[i];
                int n = d.RemovePiecesAt(x, y, z);
                if (n == 0) continue;
                pieceTotal -= n;
                dirty = true;
                if (d.LivePieces <= 0)
                {
                    decals.RemoveAt(i);
                    pool.Push(d);
                }
            }
        }

        /// <summary>Removes every decal matching the filter (0 = fluids, 1 = holes / scorch / chips, 2 = all).</summary>
        public void RemoveWhere(int what)
        {
            for (int i = decals.Count - 1; i >= 0; i--)
            {
                BlockDecal d = decals[i];
                if (what == 2 || (what == 0) == d.Fluid) RemoveIndex(i);
            }
        }

        public void Clear() => RemoveWhere(2);

        /// <summary>Per frame: expiry, cap shrink, light refresh, origin re-base, then (only if something changed) the rebuild.</summary>
        public void Update(float dt, float now, double camX, double camY, double camZ)
        {
            expiryTimer += dt;
            if (expiryTimer >= 0.25f)
            {
                expiryTimer = 0;
                for (int i = decals.Count - 1; i >= 0; i--) if (decals[i].Expired(now)) RemoveIndex(i);
                int cap = GoreSettings.MaxDecals;
                while (decals.Count > 0 && pieceTotal > cap) RemoveIndex(0);
            }

            int n = Math.Min(LightRefreshPerFrame, decals.Count);
            for (int i = 0; i < n; i++)
            {
                if (lightCursor >= decals.Count) lightCursor = 0;
                if (ComputeLight(decals[lightCursor])) dirty = true;
                lightCursor++;
            }

            if (!originSet || Math.Abs(camX - ox) > RebaseDistance || Math.Abs(camY - oy) > RebaseDistance || Math.Abs(camZ - oz) > RebaseDistance)
            {
                ox = Math.Floor(camX); oy = Math.Floor(camY); oz = Math.Floor(camZ);
                originSet = true;
                dirty = true;
            }
            if (dirty) Rebuild();
        }

        private void Rebuild()
        {
            dirty = false;
            Rebuilds++;
            int cap = Math.Max(1, GoreSettings.MaxDecals);
            int wantV = Math.Max(cap, pieceTotal) * DecalClipper.MaxPieceVerts;
            int wantI = Math.Max(cap, pieceTotal) * (DecalClipper.MaxPieceVerts - 2) * 3;
            mesh.Ensure(wantV, wantI);
            mesh.Begin();
            for (int i = 0; i < decals.Count; i++)
            {
                BlockDecal d = decals[i];
                int flags = BlockFacing.ALLFACES[d.Face].NormalPackedFlags | (d.Kind == DecalKind.Scorch ? 0x100 : 0);   // bit 8: soft (shader)
                double cx = 0, cy = 0, cz = 0;
                Place(d, 0, 0, out cx, out cy, out cz);
                float fcx = (float)(cx - ox), fcy = (float)(cy - oy), fcz = (float)(cz - oz);
                for (int p = 0; p < d.PieceCount; p++)
                {
                    if (!d.PieceAlive[p]) continue;
                    int len = d.PieceLen[p];
                    if (mesh.Verts + len > mesh.VertexCapacity || mesh.Indices + (len - 2) * 3 > mesh.IndexCapacity) break;
                    int first = -1;
                    for (int v = 0; v < len; v++)
                    {
                        int vi = d.PieceStart[p] + v;
                        Place(d, d.U[vi], d.V[vi], out double wx, out double wy, out double wz);
                        int idx = mesh.Vertex((float)(wx - ox), (float)(wy - oy), (float)(wz - oz), d.S[vi], d.T[vi], d.Light[vi], flags,
                            d.Tr, d.Tg, d.Tb, d.Ta, d.Birth, d.Life, d.Grow, d.Dry, fcx, fcy, fcz, d.StartScale);
                        if (first < 0) first = idx;
                        else if (v >= 2) mesh.Tri(first, idx - 1, idx);
                    }
                }
            }
            mesh.Upload();
            if (GoreDecals.Trace && Rebuilds < 40 && decals.Count > 0)
            {
                BlockDecal d0 = decals[decals.Count - 1];
                Place(d0, d0.U[0], d0.V[0], out double x0, out double y0, out double z0);
                capi.Logger.Notification("[ModernArsenal] decal rebuild #{0}: {1} verts {2} idx; newest v0 {3:0.000},{4:0.000},{5:0.000} uv {6:0.000},{7:0.000} light {8:X8} birth {9:0.0} life {10:0} tint {11:0.0},{12:0.0}",
                    Rebuilds, mesh.Verts, mesh.Indices, x0, y0, z0, d0.S[0], d0.T[0], d0.Light[0], d0.Birth, d0.Life, d0.Tr, d0.Ta);
            }
        }

        private static void Place(BlockDecal d, float u, float v, out double x, out double y, out double z)
        {
            double a = d.Plane, b = d.Cu + u, c = d.Cv + v;
            x = d.K == 0 ? a : d.Tu == 0 ? b : c;
            y = d.K == 1 ? a : d.Tu == 1 ? b : c;
            z = d.K == 2 ? a : d.Tu == 2 ? b : c;
        }

        // ------------------------------------------------------------------ light

        /// <summary>Recomputes the per-vertex light; true when any value changed.</summary>
        private bool ComputeLight(BlockDecal d)
        {
            IBlockAccessor ba = capi.World.BlockAccessor;
            BlockFacing face = BlockFacing.ALLFACES[d.Face];
            int nx = face.Normali.X, ny = face.Normali.Y, nz = face.Normali.Z;
            bool changed = false;
            for (int p = 0; p < d.PieceCount; p++)
            {
                if (!d.PieceAlive[p]) continue;
                int fx = d.PieceX[p], fy = d.PieceY[p], fz = d.PieceZ[p];
                if (d.PieceBoundary[p]) { fx += nx; fy += ny; fz += nz; }
                // 3x3 samples in the front layer (tangent offsets -1..1)
                for (int j = 0; j < 3; j++)
                    for (int i = 0; i < 3; i++)
                    {
                        int sx = fx, sy = fy, sz = fz;
                        Offset(d.Tu, i - 1, ref sx, ref sy, ref sz);
                        Offset(d.Tv, j - 1, ref sx, ref sy, ref sz);
                        int s = j * 3 + i;
                        bool centre = i == 1 && j == 1;
                        if (!centre)
                        {
                            tmpPos.dimension = sy / BlockPos.DimensionBoundary;
                            tmpPos.Set(sx, sy % BlockPos.DimensionBoundary, sz);
                            Block b = ba.GetBlock(tmpPos);
                            if (b != null && b.Id != 0 && b.AllSidesOpaque) { sampOk[s] = false; continue; }
                        }
                        int l = ba.GetLightRGBsAsInt(sx, sy, sz);
                        samp[s * 4] = (l >> 16) & 255; samp[s * 4 + 1] = (l >> 8) & 255; samp[s * 4 + 2] = l & 255; samp[s * 4 + 3] = (l >> 24) & 255;
                        sampOk[s] = true;
                    }
                // corner (cu, cv) of the front block face = average of the 4 samples touching it
                for (int cv = 0; cv < 2; cv++)
                    for (int cu = 0; cu < 2; cu++)
                    {
                        int ci = (cv * 2 + cu) * 4;
                        float r = 0, g = 0, bl = 0, su = 0; int cnt = 0;
                        for (int dj = 0; dj < 2; dj++)
                            for (int di = 0; di < 2; di++)
                            {
                                int s = (cv + dj) * 3 + (cu + di);
                                if (!sampOk[s]) continue;
                                r += samp[s * 4]; g += samp[s * 4 + 1]; bl += samp[s * 4 + 2]; su += samp[s * 4 + 3]; cnt++;
                            }
                        if (cnt == 0) { r = samp[16]; g = samp[17]; bl = samp[18]; su = samp[19]; cnt = 1; }
                        corner[ci] = r / cnt; corner[ci + 1] = g / cnt; corner[ci + 2] = bl / cnt; corner[ci + 3] = su / cnt;
                    }
                int baseU = d.Tu == 0 ? fx : d.Tu == 1 ? fy : fz;
                int baseV = d.Tv == 0 ? fx : d.Tv == 1 ? fy : fz;
                int len = d.PieceLen[p];
                for (int v = 0; v < len; v++)
                {
                    int vi = d.PieceStart[p] + v;
                    float fu = GameMath.Clamp((float)(d.Cu + d.U[vi] - baseU), 0f, 1f);
                    float fv = GameMath.Clamp((float)(d.Cv + d.V[vi] - baseV), 0f, 1f);
                    int packed = 0;
                    for (int ch = 0; ch < 4; ch++)
                    {
                        float a = corner[ch] + (corner[4 + ch] - corner[ch]) * fu;
                        float b = corner[8 + ch] + (corner[12 + ch] - corner[8 + ch]) * fu;
                        int val = GameMath.Clamp((int)(a + (b - a) * fv + 0.5f), 0, 255);
                        packed |= ch == 0 ? val << 16 : ch == 1 ? val << 8 : ch == 2 ? val : val << 24;
                    }
                    if (d.Light[vi] != packed) { d.Light[vi] = packed; changed = true; }
                }
            }
            return changed;
        }

        private static void Offset(int axis, int by, ref int x, ref int y, ref int z)
        {
            if (axis == 0) x += by; else if (axis == 1) y += by; else z += by;
        }

        public void Dispose()
        {
            mesh.Dispose();
            decals.Clear();
            pool.Clear();
        }
    }
}
