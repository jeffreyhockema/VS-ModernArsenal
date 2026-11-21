using System;
using Vintagestory.API.Client;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// A preallocated GPU mesh in the madecal vertex format, plus its CPU-side MeshData that is refilled and uploaded with
    /// UpdateMesh (BufferSubData: no reallocation unless the capacity grows).
    /// Layout: 0 xyz, 1 uv, 2 rgba bytes (block light rgb + sun), 3 flags (packed normal), 4 tint (vec4), 5 time (birth, life,
    /// grow, dry), 6 centre (xyz + start scale).
    /// </summary>
    public sealed class DecalMesh : IDisposable
    {
        public const int FloatsPerVertex = 12;

        private readonly ICoreClientAPI capi;
        public MeshData Data { get; private set; }
        public MeshRef Ref { get; private set; }
        public int VertexCapacity { get; private set; }
        public int IndexCapacity { get; private set; }
        public int Verts, Indices;

        public DecalMesh(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        /// <summary>(Re)allocates when the requested capacity exceeds the current one. Returns true when a new mesh was made.</summary>
        public bool Ensure(int verts, int indices)
        {
            if (Ref != null && verts <= VertexCapacity && indices <= IndexCapacity) return false;
            Dispose();
            VertexCapacity = Math.Max(64, verts);
            IndexCapacity = Math.Max(96, indices);
            var cf = new CustomMeshDataPartFloat(VertexCapacity * FloatsPerVertex)
            {
                InterleaveSizes = new[] { 4, 4, 4 },
                InterleaveStride = FloatsPerVertex * 4,
                InterleaveOffsets = new[] { 0, 16, 32 },
                Count = VertexCapacity * FloatsPerVertex,
                StaticDraw = true,
            };
            Data = new MeshData(VertexCapacity, IndexCapacity, false, true, true, true) { CustomFloats = cf };
            // UploadMesh with the full capacity (zeroed) sizes the buffers; later frames UpdateMesh a prefix of them.
            // (AllocateEmptyMesh is not used: with SSBO support it builds a chunk-style SSBO mesh this vertex format cannot use.)
            Data.VerticesCount = VertexCapacity;
            Data.IndicesCount = IndexCapacity;
            Ref = capi.Render.UploadMesh(Data);
            Data.VerticesCount = 0;
            Data.IndicesCount = 0;
            Verts = Indices = 0;
            return true;
        }

        public void Begin()
        {
            Verts = 0;
            Indices = 0;
        }

        /// <summary>Writes one vertex; returns its index.</summary>
        public int Vertex(float x, float y, float z, float u, float v, int light, int flags,
            float tr, float tg, float tb, float ta, float birth, float life, float grow, float dry,
            float cx, float cy, float cz, float startScale)
        {
            MeshData m = Data;
            int i = Verts++;
            m.xyz[i * 3] = x; m.xyz[i * 3 + 1] = y; m.xyz[i * 3 + 2] = z;
            m.Uv[i * 2] = u; m.Uv[i * 2 + 1] = v;
            // block light (r, g, b) + sun level from GetLightRGBsAsInt, which packs ColorUtil.HsvToRgba style: a << 24 | b << 16 | g << 8 | r
            // (verified in game: reading it as ARGB turns warm torch light blue)
            m.Rgba[i * 4] = (byte)light;
            m.Rgba[i * 4 + 1] = (byte)(light >> 8);
            m.Rgba[i * 4 + 2] = (byte)(light >> 16);
            m.Rgba[i * 4 + 3] = (byte)(light >> 24);
            m.Flags[i] = flags;
            float[] f = m.CustomFloats.Values;
            int o = i * FloatsPerVertex;
            f[o] = tr; f[o + 1] = tg; f[o + 2] = tb; f[o + 3] = ta;
            f[o + 4] = birth; f[o + 5] = life; f[o + 6] = grow; f[o + 7] = dry;
            f[o + 8] = cx; f[o + 9] = cy; f[o + 10] = cz; f[o + 11] = startScale;
            return i;
        }

        public void Tri(int a, int b, int c)
        {
            int[] ix = Data.Indices;
            ix[Indices++] = a; ix[Indices++] = b; ix[Indices++] = c;
        }

        /// <summary>Uploads what was written since <see cref="Begin"/>.</summary>
        public void Upload()
        {
            MeshData m = Data;
            m.VerticesCount = Verts;
            m.IndicesCount = Indices;
            m.CustomFloats.Count = Verts * FloatsPerVertex;
            capi.Render.UpdateMesh(Ref, m);   // also sets the GPU-side index count (0 when empty)
        }

        public void Dispose()
        {
            if (Ref != null)
            {
                try { capi.Render.DeleteMesh(Ref); } catch (Exception) { }
                Ref = null;
            }
            VertexCapacity = IndexCapacity = 0;
        }
    }
}
