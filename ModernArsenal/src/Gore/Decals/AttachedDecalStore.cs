using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// Decals that move with something (wounds on animated limbs, holes in the dummy, marks on the swinging steel plate). Fixed
    /// slot array (cap 512); every frame each live, near, visible slot asks its anchor for the camera-relative matrix and writes
    /// one quad into the preallocated dynamic mesh (one UpdateMesh, one draw). Light is sampled per anchor every 250 ms.
    /// Handles carry a generation so a stale handle never removes a newer decal in the same slot.
    /// </summary>
    public sealed class AttachedDecalStore : IDisposable
    {
        public const int Cap = 512;

        private sealed class Slot
        {
            public IDecalAnchor Anchor;
            public int Gen;
            public DecalCell Cell;
            public float Tr, Tg, Tb, Ta;
            public float Birth, Life, Dry;
            public int Light;
            public float NextLight;
        }

        private readonly ICoreClientAPI capi;
        private readonly DecalMesh mesh;
        private readonly Slot[] slots = new Slot[Cap];
        private int live, searchFrom;
        private readonly float[] mat = new float[16];

        public int Count => live;
        public MeshRef MeshRef => mesh.Ref;
        public int IndexCount => mesh.Indices;
        public int DrawnLastFrame { get; private set; }

        public AttachedDecalStore(ICoreClientAPI capi)
        {
            this.capi = capi;
            mesh = new DecalMesh(capi);
            for (int i = 0; i < Cap; i++) slots[i] = new Slot();
        }

        public int Add(IDecalAnchor anchor, DecalCell cell, int color, float birth, float life, float dry)
        {
            if (anchor == null) return 0;
            int idx = -1;
            for (int n = 0; n < Cap; n++)
            {
                int i = (searchFrom + n) % Cap;
                if (slots[i].Anchor == null) { idx = i; break; }
            }
            if (idx < 0)
            {
                // v06r-gorebal GORE-3: full: evict the mark FARTHEST from the player (a dead or unplaced anchor counts as infinitely far),
                // so nearby corpses keep their wounds while far-away bodies give up slots; oldest only when there is no player yet
                Vec3d me = capi.World?.Player?.Entity?.Pos?.XYZ;
                if (me != null)
                {
                    double worst = -1;
                    for (int i = 0; i < Cap; i++)
                    {
                        Vec3d ap;
                        try { ap = slots[i].Anchor.Dead ? null : slots[i].Anchor.Position; } catch (Exception) { ap = null; }
                        double d2 = ap == null ? double.PositiveInfinity : DistSq(ap.X - me.X, ap.Y - me.Y, ap.Z - me.Z);
                        if (d2 > worst) { worst = d2; idx = i; }
                    }
                }
                else
                {
                    float oldest = float.MaxValue;
                    for (int i = 0; i < Cap; i++) if (slots[i].Birth < oldest) { oldest = slots[i].Birth; idx = i; }
                }
                if (idx < 0) return 0;
                Free(slots[idx]);
            }
            searchFrom = (idx + 1) % Cap;
            Slot s = slots[idx];
            s.Anchor = anchor;
            s.Gen = (s.Gen + 1) & 0x1FFFFF;
            s.Cell = cell;
            GoreDecals.UnpackTint(color, out s.Tr, out s.Tg, out s.Tb, out s.Ta);
            s.Birth = birth; s.Life = life; s.Dry = dry;
            s.NextLight = 0;
            s.Light = 0;
            live++;
            return (s.Gen << 10) | (idx + 1);   // slot 1..512 in the low 10 bits, generation above (always > 0)
        }

        private static double DistSq(double dx, double dy, double dz) => dx * dx + dy * dy + dz * dz;   // v06r-gorebal

        private static int SlotOf(int handle) => (handle & 0x3FF) - 1;
        private static int GenOf(int handle) => (handle >> 10) & 0x1FFFFF;

        public void Remove(int handle)
        {
            int i = SlotOf(handle);
            if (i < 0 || i >= Cap) return;
            Slot s = slots[i];
            if (s.Anchor == null || s.Gen != GenOf(handle)) return;
            Free(s);
        }

        private void Free(Slot s)
        {
            s.Anchor = null;
            live--;
        }

        public void Clear()
        {
            for (int i = 0; i < Cap; i++) if (slots[i].Anchor != null) Free(slots[i]);
        }

        /// <summary>Fills the dynamic mesh for this frame (camera-relative vertices). Returns the index count to draw.</summary>
        public int Fill(float now, double camX, double camY, double camZ, float lod, FrustumPlanes frustum)
        {
            DrawnLastFrame = 0;
            if (live == 0) { mesh.Indices = 0; return 0; }
            mesh.Ensure(Cap * 4, Cap * 6);
            mesh.Begin();
            IBlockAccessor ba = capi.World.BlockAccessor;
            float lod2 = lod * lod;
            for (int i = 0; i < Cap; i++)
            {
                Slot s = slots[i];
                IDecalAnchor a = s.Anchor;
                if (a == null) continue;
                bool dead;
                try { dead = a.Dead || (s.Life > 0 && now > s.Birth + s.Life); }
                catch (Exception) { dead = true; }
                if (dead) { Free(s); continue; }
                Vec3d p;
                try { p = a.Position; } catch (Exception) { p = null; }
                if (p == null) continue;
                double rx = p.X - camX, ry = p.Y - camY, rz = p.Z - camZ;
                if (rx * rx + ry * ry + rz * rz > lod2) continue;
                if (!frustum.Sphere((float)rx, (float)ry, (float)rz, 1.5f)) continue;
                bool ok;
                try { ok = a.TryGetMatrix(mat); } catch (Exception) { ok = false; }
                if (!ok) continue;
                if (now >= s.NextLight)
                {
                    s.NextLight = now + 0.25f + (i & 7) * 0.01f;
                    s.Light = ba.GetLightRGBsAsInt((int)Math.Floor(p.X), (int)Math.Floor(p.Y), (int)Math.Floor(p.Z));
                }
                // normal = quad +Z mapped by the matrix
                float nx = mat[8], ny = mat[9], nz = mat[10];
                float nl = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (nl < 1e-6f) continue;
                int flags = VertexFlags.PackNormal(nx / nl, ny / nl, nz / nl);
                float cx = mat[12], cy = mat[13], cz = mat[14];
                int first = mesh.Verts;
                for (int c = 0; c < 4; c++)
                {
                    float lx = c == 1 || c == 2 ? 0.5f : -0.5f;
                    float ly = c >= 2 ? 0.5f : -0.5f;
                    float x = mat[0] * lx + mat[4] * ly + mat[12];
                    float y = mat[1] * lx + mat[5] * ly + mat[13];
                    float z = mat[2] * lx + mat[6] * ly + mat[14];
                    float u = s.Cell.U0 + (lx + 0.5f) * (s.Cell.U1 - s.Cell.U0);
                    float v = s.Cell.V0 + (0.5f - ly) * (s.Cell.V1 - s.Cell.V0);
                    mesh.Vertex(x, y, z, u, v, s.Light, flags, s.Tr, s.Tg, s.Tb, s.Ta, s.Birth, s.Life, 0f, s.Dry, cx, cy, cz, 1f);
                }
                mesh.Tri(first, first + 1, first + 2);
                mesh.Tri(first, first + 2, first + 3);
                DrawnLastFrame++;
            }
            mesh.Upload();
            return mesh.Indices;
        }

        public void Dispose()
        {
            mesh.Dispose();
        }
    }
}
