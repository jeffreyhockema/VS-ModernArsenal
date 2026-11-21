using System;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// One block decal (pooled and reused): timing / tint, and its clipped pieces. Vertex positions are stored in the face plane:
    /// (U, V) relative to the decal centre (Cu, Cv) on the world tangent axes (Tu, Tv); the normal axis K sits at Plane.
    /// </summary>
    public sealed class BlockDecal
    {
        public int Id;
        public DecalKind Kind;
        /// <summary>Fluid (gore) decal: wet sheen, dries, hidden at gore level Off.</summary>
        public bool Fluid;
        public float Birth, Life, Grow, Dry, StartScale = 1f;
        public float Tr = 1, Tg = 1, Tb = 1, Ta = 1;

        public int Face, K, Tu, Tv;
        public double Plane, Cu, Cv;

        public int PieceCount, LivePieces;
        public int[] PieceX = new int[4], PieceY = new int[4], PieceZ = new int[4];
        public int[] PieceStart = new int[4], PieceLen = new int[4];
        public bool[] PieceBoundary = new bool[4], PieceAlive = new bool[4];

        public int VertCount;
        public float[] U = new float[16], V = new float[16], S = new float[16], T = new float[16];
        public int[] Light = new int[16];

        public void BeginGeometry()
        {
            PieceCount = LivePieces = 0;
            VertCount = 0;
        }

        public bool AddPiece(int x, int y, int z, bool boundary, int verts)
        {
            if (PieceCount >= DecalClipper.MaxPieces) return false;
            if (PieceCount >= PieceX.Length)
            {
                int n = Math.Min(DecalClipper.MaxPieces, PieceX.Length * 2);
                Array.Resize(ref PieceX, n); Array.Resize(ref PieceY, n); Array.Resize(ref PieceZ, n);
                Array.Resize(ref PieceStart, n); Array.Resize(ref PieceLen, n);
                Array.Resize(ref PieceBoundary, n); Array.Resize(ref PieceAlive, n);
            }
            int p = PieceCount++;
            LivePieces++;
            PieceX[p] = x; PieceY[p] = y; PieceZ[p] = z;
            PieceStart[p] = VertCount;
            PieceLen[p] = verts;
            PieceBoundary[p] = boundary;
            PieceAlive[p] = true;
            return true;
        }

        public void AddVertex(float u, float v, float s, float t)
        {
            if (VertCount >= U.Length)
            {
                int n = U.Length * 2;
                Array.Resize(ref U, n); Array.Resize(ref V, n); Array.Resize(ref S, n); Array.Resize(ref T, n); Array.Resize(ref Light, n);
            }
            int i = VertCount++;
            U[i] = u; V[i] = v; S[i] = s; T[i] = t;
            Light[i] = 0;
        }

        /// <summary>Removes the pieces lying on this block (InternalY). Returns how many were removed.</summary>
        public int RemovePiecesAt(int x, int y, int z)
        {
            int removed = 0;
            for (int p = 0; p < PieceCount; p++)
            {
                if (!PieceAlive[p] || PieceX[p] != x || PieceY[p] != y || PieceZ[p] != z) continue;
                PieceAlive[p] = false;
                LivePieces--;
                removed++;
            }
            return removed;
        }

        public bool Expired(float now) => Life > 0 && now > Birth + Life;
    }
}
