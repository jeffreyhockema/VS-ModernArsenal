using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>Result of a gib mesh build: the mesh (centred on the piece) and where its cut end is.</summary>
    internal sealed class GibMesh
    {
        public MeshData Mesh;
        /// <summary>Bounding box of the centred mesh (unscaled block units).</summary>
        public float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
        /// <summary>The cut end (stump cap) in centred mesh space, null for chunks.</summary>
        public float[] CapLocal;
        public bool IsPart;
    }

    /// <summary>
    /// W3 (client). Builds the mesh of a gib once (GORE_ARCHITECTURE Q3 "gib mesh"): the severed subtree of the source
    /// creature's shape, each element tesselated with the creature's textures and moved into the part root's frame with the
    /// pose it had when it came off (pose snapshot taken by <see cref="EntityBehaviorGore"/>, else the live pose, else the rest
    /// pose). Generic chunks and the Off / Reduced "wrapped bundle" use W4's chunk shapes (a cuboid placeholder if missing).
    /// </summary>
    internal static class GibMeshBuilder
    {
        private static readonly Dictionary<string, Shape> chunkShapes = new Dictionary<string, Shape>();
        private static readonly Dictionary<string, TextureAtlasPosition> chunkTex = new Dictionary<string, TextureAtlasPosition>();

        // review-2026-12: tesselated mesh caches (GORE_ARCHITECTURE §8). A full gib used to tesselate every piece from scratch on
        // the main thread in the frame it came into view. Every Build hands out a Clone() (the renderer uploads it, the part path
        // translates it). Snapshot / live-posed part meshes are never cached (each corpse has its own pose). Client only, main
        // thread (MAGibRenderer.BeforeRender); the locks only guard against a stray caller. Cleared with ClearCaches (LeaveWorld,
        // ReloadTextures, ReloadShapes, Dispose: the atlas positions baked into the UVs may change).
        internal const int ChunkCacheSize = 32, BurstCacheSize = 96, PartCacheSize = 64;
        /// <summary>Head-burst bit shapes per set (the seed picks one of these; spin and flight still use the full seed).</summary>
        internal const int BurstVariants = 16;
        private static readonly GoreLru<string, GibMesh> chunkMeshes = new GoreLru<string, GibMesh>(ChunkCacheSize, StringComparer.Ordinal);
        private static readonly GoreLru<string, GibMesh> burstMeshes = new GoreLru<string, GibMesh>(BurstCacheSize, StringComparer.Ordinal);
        /// <summary>Rest-pose part meshes BEFORE the centre translation (the centre is per gib).</summary>
        private static readonly GoreLru<string, MeshData> partMeshes = new GoreLru<string, MeshData>(PartCacheSize, StringComparer.Ordinal);

        public static void ClearCaches()
        {
            lock (chunkShapes) chunkShapes.Clear();
            lock (chunkTex) chunkTex.Clear();
            lock (chunkMeshes) { chunkMeshes.Clear(); burstMeshes.Clear(); partMeshes.Clear(); }
        }

        /// <summary>Cache sizes (tests, diagnostics).</summary>
        internal static (int chunks, int bursts, int parts) CacheCounts()
        {
            lock (chunkMeshes) return (chunkMeshes.Count, burstMeshes.Count, partMeshes.Count);
        }

        // ------------------------------------------------------------------ cache keys (pure)

        internal static string ChunkKey(string assetPath) => "chunk|" + (assetPath ?? "");

        /// <summary>The burst-bit shape variant of a gib seed (0..BurstVariants-1, also for negative seeds).</summary>
        internal static int BurstVariant(int seed) => (int)((uint)seed % BurstVariants);

        /// <summary>"skin" bits use the creature's own texture, so its code and texture alternate are part of the key.</summary>
        internal static string BurstKey(string set, int seed, string sourceCode, int texIndex)
            => set == "skin" ? "burst|skin|" + sourceCode + "|" + texIndex + "|" + BurstVariant(seed) : "burst|" + set + "|" + BurstVariant(seed);

        /// <summary>Rest-pose part mesh: source type, shape alternate (0 = main shape), part root path and the resolved textures.</summary>
        internal static string PartKey(string sourceCode, int shapeAlternate, string rootPath, string texSignature)
            => "part|" + sourceCode + "|" + shapeAlternate + "|" + rootPath + "|" + texSignature;

        private static GibMesh CopyOf(GibMesh t) => t == null ? null : new GibMesh
        {
            Mesh = t.Mesh.Clone(),
            MinX = t.MinX, MinY = t.MinY, MinZ = t.MinZ, MaxX = t.MaxX, MaxY = t.MaxY, MaxZ = t.MaxZ,
            CapLocal = t.CapLocal == null ? null : (float[])t.CapLocal.Clone(),
            IsPart = t.IsPart,
        };

        public static GibMesh Build(ICoreClientAPI capi, Entity gib, bool bundle)
        {
            string part = gib.WatchedAttributes.GetString(GoreIds.AttrGibPart) ?? "";
            // head-burst bits are pure gore: nothing at all below the Full level (no bundle either)
            if (part.StartsWith("burst", StringComparison.OrdinalIgnoreCase)) return bundle ? null : BuildBurstBit(capi, gib);
            if (bundle) return BuildChunk(capi, gib, "modernarsenal:shapes/entity/gore/chunk-bundle.json");
            if (part.StartsWith("chunk", StringComparison.OrdinalIgnoreCase))
            {
                string set = gib.WatchedAttributes.GetString(GoreIds.AttrGibRootPath);
                if (string.IsNullOrEmpty(set)) set = "flesh";
                int seed = gib.WatchedAttributes.GetInt(GoreIds.AttrGibSeed);
                var rng = new GoreRng(seed);
                int n = rng.Next(4);
                if (set == "flesh" && rng.NextFloat() < 0.3f) set = "bone";
                GibMesh m = BuildChunk(capi, gib, "modernarsenal:shapes/entity/gore/chunk-" + set + "-" + n + ".json");
                return m ?? BuildChunk(capi, gib, "modernarsenal:shapes/entity/gore/chunk-flesh-0.json");
            }
            // review-2026-12: a part whose mesh cannot be built (source shape gone, element path not found) is drawn as a
            // generic chunk instead of nothing (GORE_ARCHITECTURE risk #5)
            return BuildPart(capi, gib, part) ?? BuildChunk(capi, gib, "modernarsenal:shapes/entity/gore/chunk-flesh-0.json");
        }

        // ================================================================== part

        private static GibMesh BuildPart(ICoreClientAPI capi, Entity gib, string partCode)
        {
            string code = gib.WatchedAttributes.GetString(GoreIds.AttrGibSourceCode);
            if (code == null) return null;
            EntityProperties type = capi.World.GetEntityType(new AssetLocation(code));
            if (type?.Client == null) return null;
            long srcId = gib.WatchedAttributes.GetLong(GoreIds.AttrGibSourceId);
            Entity src = capi.World.GetEntityById(srcId);
            if (src != null && src.Code?.ToString() != code) src = null;
            Shape shape = src?.Properties?.Client?.LoadedShapeForEntity ?? ShapeFor(type.Client, srcId);
            if (shape?.Elements == null) return null;

            // the part root by element path (robust against duplicate names elsewhere in the shape)
            string path = gib.WatchedAttributes.GetString(GoreIds.AttrGibRootPath);
            ShapeElement root = FindByPath(shape.Elements, path);
            if (root == null) return null;
            var els = new List<ShapeElement>();
            root.WalkRecursive(els.Add);

            // poses relative to the root: snapshot -> live -> rest
            var rel = new Dictionary<ShapeElement, float[]>();
            Dictionary<string, float[]> snap = null;
            src?.GetBehavior<EntityBehaviorGore>()?.PoseSnapshots.TryGetValue(partCode, out snap);
            IAnimator anim = src?.AnimManager?.Animator;
            float[] rootPose = Lookup(snap, anim, root.Name);
            if (rootPose != null && Mat4f.Invert(new float[16], rootPose) is float[] invRoot)
            {
                foreach (ShapeElement e in els)
                {
                    float[] pe = Lookup(snap, anim, e.Name);
                    if (pe == null) { rel.Clear(); break; }
                    rel[e] = Mat4f.Mul(new float[16], invRoot, pe);
                }
            }
            int animVersion = shape.Animations != null && shape.Animations.Length > 0 ? shape.Animations[0].Version : 0;
            bool restPose = rel.Count != els.Count;
            if (restPose) RestRelative(root, rel, animVersion);

            var tex = new GibTexSource(capi, src?.Properties?.Client?.Textures ?? type.Client.Textures, gib.WatchedAttributes.GetInt(GoreIds.AttrGibTexIndex));
            // review-2026-12: the rest-pose mesh only depends on the type's shared shape, the subtree and the textures: cached. A
            // shape that is neither the type's main shape nor one of its alternates (another mod's per-entity copy) is not.
            int alt = restPose ? AlternateIndex(type.Client, shape) : -1;
            string key = alt >= 0 ? PartKey(code, alt, path, tex.Signature) : null;
            MeshData all = null;
            if (key != null) lock (chunkMeshes) { if (partMeshes.TryGet(key, out MeshData cached)) all = cached.Clone(); }
            if (all == null) all = TesselatePart(capi, shape, els, rel, tex);
            else key = null;   // came from the cache: nothing to store
            if (all == null || all.VerticesCount == 0) return null;
            if (key != null) lock (chunkMeshes) partMeshes.Put(key, all.Clone());

            float[] c = (gib.WatchedAttributes[MAEntityGib.AttrCenter] as Vintagestory.API.Datastructures.FloatArrayAttribute)?.value;
            float cx = c != null && c.Length >= 3 ? c[0] : 0, cy = c != null && c.Length >= 3 ? c[1] : 0, cz = c != null && c.Length >= 3 ? c[2] : 0;
            all.Translate(-cx, -cy, -cz);
            var res = new GibMesh { Mesh = all, IsPart = true };
            Bounds(res);
            res.CapLocal = CapMatrix(root, cx, cy, cz);
            return res;
        }

        /// <summary>0 = the type's main shape, 1.. = its alternate n-1, -1 = some other shape object.</summary>
        private static int AlternateIndex(EntityClientProperties cp, Shape shape)
        {
            if (shape == null) return -1;
            if (ReferenceEquals(shape, cp.LoadedShape)) return 0;
            Shape[] alts = cp.LoadedAlternateShapes;
            if (alts != null) for (int i = 0; i < alts.Length; i++) if (ReferenceEquals(alts[i], shape)) return i + 1;
            return -1;
        }

        /// <summary>Each element as its own one-element shape, moved into the part root's frame (rel(e) x inverse(Local(e))).</summary>
        private static MeshData TesselatePart(ICoreClientAPI capi, Shape shape, List<ShapeElement> els, Dictionary<ShapeElement, float[]> rel, ITexPositionSource tex)
        {
            MeshData all = null;
            var local = new float[16];
            var m = new float[16];
            foreach (ShapeElement e in els)
            {
                if (!e.HasFaces()) continue;
                ShapeElement clone = e.Clone();
                clone.Children = null;
                var mini = new Shape
                {
                    Elements = new[] { clone },
                    Textures = shape.Textures,
                    TextureSizes = shape.TextureSizes,
                    TextureWidth = shape.TextureWidth,
                    TextureHeight = shape.TextureHeight,
                };
                capi.Tesselator.TesselateShape("gore gib", mini, out MeshData md, tex);
                if (md == null || md.VerticesCount == 0) continue;
                // tesselated = Local(e) * p ; wanted = rel(e) * p
                Mat4f.Identity(local);
                e.GetLocalTransformMatrix(0, local);
                if (Mat4f.Invert(local, local) == null) continue;
                Mat4f.Mul(m, rel[e], local);
                md.MatrixTransform(m);
                if (all == null) all = md; else all.AddMeshData(md);
            }
            return all;
        }

        private static float[] Lookup(Dictionary<string, float[]> snap, IAnimator anim, string name)
        {
            if (name == null) return null;
            if (snap != null && snap.TryGetValue(name, out float[] s)) return s;
            if (snap != null) return null;   // a snapshot exists but lacks this element: do not mix poses
            ElementPose p = anim?.GetPosebyName(name);
            if (p == null) return null;
            // v06p-gorefix: the source's own pose (the shared AnimModelMatrix belongs to the type's last animated entity)
            if (PoseMatrices.Joints(anim) == null) return p.AnimModelMatrix;
            var m = new float[16];
            return PoseMatrices.TryElement(anim, p.ForElement, new float[16], m) ? m : null;
        }

        /// <summary>rel(root) = I, rel(child) = rel(parent) * Local(child) (rest pose inside the piece).</summary>
        private static void RestRelative(ShapeElement root, Dictionary<ShapeElement, float[]> rel, int animVersion)
        {
            rel.Clear();
            rel[root] = Mat4f.Create();
            Walk(root, rel, animVersion);
        }

        private static void Walk(ShapeElement parent, Dictionary<ShapeElement, float[]> rel, int animVersion)
        {
            if (parent.Children == null) return;
            foreach (ShapeElement ch in parent.Children)
            {
                var local = Mat4f.Create();
                ch.GetLocalTransformMatrix(animVersion, local);
                rel[ch] = Mat4f.Mul(new float[16], rel[parent], local);
                Walk(ch, rel, animVersion);
            }
        }

        /// <summary>The root's cut end: the root box face nearest to its pivot (where it hung on the body).</summary>
        private static float[] CapMatrix(ShapeElement root, float cx, float cy, float cz)
        {
            if (root.From == null || root.To == null) return null;
            float sx = (float)(root.To[0] - root.From[0]) / 16f, sy = (float)(root.To[1] - root.From[1]) / 16f, sz = (float)(root.To[2] - root.From[2]) / 16f;
            // pivot in root-local: inverse(Local(root)) * rotationOrigin (parent frame)
            double[] ro = root.RotationOrigin ?? root.From;
            var local = Mat4f.Create();
            root.GetLocalTransformMatrix(0, local);
            if (Mat4f.Invert(local, local) == null) return null;
            BodyMath.TransformPoint(local, ro[0] / 16.0, ro[1] / 16.0, ro[2] / 16.0, out double px, out double py, out double pz);
            px = GameMath.Clamp(px, 0, sx); py = GameMath.Clamp(py, 0, sy); pz = GameMath.Clamp(pz, 0, sz);
            double[] d = { px, sx - px, py, sy - py, pz, sz - pz };
            int k = 0;
            for (int j = 1; j < 6; j++) if (d[j] < d[k]) k = j;
            int axis = k / 2;
            bool max = (k & 1) == 1;
            float lx = (float)px, ly = (float)py, lz = (float)pz;
            if (axis == 0) lx = max ? sx : 0; else if (axis == 1) ly = max ? sy : 0; else lz = max ? sz : 0;
            float fa = axis == 0 ? sz : sx, fb = axis == 1 ? sz : sy;
            float size = Math.Max(0.04f, Math.Min(fa, fb) * 1.05f);
            var cap = new float[16];
            BodyMath.WoundLocal(cap, lx - cx, ly - cy, lz - cz, BodyMath.FaceOf(axis, max), 0.7f, size, size, 0.004f);
            return cap;
        }

        private static ShapeElement FindByPath(ShapeElement[] els, string path)
        {
            if (els == null || string.IsNullOrEmpty(path)) return null;
            string[] parts = path.Split('/');
            ShapeElement[] cur = els;
            ShapeElement found = null;
            foreach (string p in parts)
            {
                found = null;
                if (cur == null) return null;
                foreach (ShapeElement e in cur) if (string.Equals(e.Name, p, StringComparison.OrdinalIgnoreCase)) { found = e; break; }
                if (found == null) return null;
                cur = found.Children;
            }
            return found;
        }

        /// <summary>The source's per-entity shape alternate, like EntityClientProperties.DetermineLoadedShape.</summary>
        private static Shape ShapeFor(EntityClientProperties cp, long forEntityId)
        {
            if (cp.LoadedAlternateShapes != null && cp.LoadedAlternateShapes.Length > 0)
            {
                int n = GameMath.MurmurHash3Mod(0, 0, (int)forEntityId, 1 + cp.LoadedAlternateShapes.Length);
                if (n > 0) return cp.LoadedAlternateShapes[n - 1] ?? cp.LoadedShape;
            }
            return cp.LoadedShape;
        }

        // ================================================================== chunks / bundle

        private static GibMesh BuildChunk(ICoreClientAPI capi, Entity gib, string assetPath)
        {
            // review-2026-12: one tesselation per chunk shape (the placeholder, which depends on the source creature, is not cached)
            string key = ChunkKey(assetPath);
            lock (chunkMeshes) { if (chunkMeshes.TryGet(key, out GibMesh hit)) return CopyOf(hit); }
            Shape shape = LoadChunkShape(capi, assetPath);
            MeshData md = null;
            if (shape != null)
            {
                var src = new ChunkTexSource(capi, shape);
                try { capi.Tesselator.TesselateShape("gore chunk", shape, out md, src); }
                catch (Exception) { md = null; }
            }
            bool cacheable = md != null && md.VerticesCount > 0;
            if (!cacheable) md = Placeholder(capi, gib);
            if (md == null) return null;
            var res = new GibMesh { Mesh = md };
            Bounds(res);
            float cx = (res.MinX + res.MaxX) / 2, cy = (res.MinY + res.MaxY) / 2, cz = (res.MinZ + res.MaxZ) / 2;
            md.Translate(-cx, -cy, -cz);
            Bounds(res);
            if (cacheable) lock (chunkMeshes) chunkMeshes.Put(key, CopyOf(res));
            return res;
        }

        private static Shape LoadChunkShape(ICoreClientAPI capi, string path)
        {
            lock (chunkShapes)
            {
                if (chunkShapes.TryGetValue(path, out Shape s)) return s;
                try { s = capi.Assets.TryGet(new AssetLocation(path))?.ToObject<Shape>(); }
                catch (Exception) { s = null; }
                if (s != null)
                {
                    try { s.ResolveReferences(capi.Logger, path); } catch (Exception) { }
                }
                chunkShapes[path] = s;
                return s;
            }
        }

        /// <summary>
        /// v0.4 head-burst bit: one small seeded cuboid (1-3.5 px a side). RootPath "skin" uses a random window of the creature's
        /// own texture (fur, hide, plating), "bone" / "flesh" / "ichor" / "scrap" the W4 chunk textures.
        /// </summary>
        private static GibMesh BuildBurstBit(ICoreClientAPI capi, Entity gib)
        {
            string set = gib.WatchedAttributes.GetString(GoreIds.AttrGibRootPath);
            if (string.IsNullOrEmpty(set)) set = "flesh";
            int seed = gib.WatchedAttributes.GetInt(GoreIds.AttrGibSeed);
            string srcCode = gib.WatchedAttributes.GetString(GoreIds.AttrGibSourceCode);
            int texIndex = gib.WatchedAttributes.GetInt(GoreIds.AttrGibTexIndex);
            // review-2026-12: the bit's size and UV window come from one of BurstVariants shapes per set (was the full seed, so
            // every bit was tesselated anew); the renderer still spins and throws each bit by its own seed
            string key = BurstKey(set, seed, srcCode, texIndex);
            lock (chunkMeshes) { if (burstMeshes.TryGet(key, out GibMesh hit)) return CopyOf(hit); }
            var rng = new GoreRng(BurstVariant(seed) + 1);
            TextureAtlasPosition pos = null;
            if (set == "skin")
            {
                EntityProperties type = srcCode != null ? capi.World.GetEntityType(new AssetLocation(srcCode)) : null;
                pos = new GibTexSource(capi, type?.Client?.Textures, texIndex).First;
                if (pos == null) set = "flesh";
            }
            if (pos == null) pos = ChunkTexPos(capi, "modernarsenal:gore/chunk/" + set) ?? ChunkTexPos(capi, "modernarsenal:gore/chunk/flesh");
            if (pos == null) return null;
            float sx = rng.Range(1.4f, 3.4f), sy = rng.Range(0.9f, 2.4f), sz = rng.Range(1.4f, 3.4f);
            bool bone = set == "bone";
            // v0.600 fix pass: a bone bit is a slim splinter (it was a pale cube as big as the flesh bits), textured from the shaft
            // region of the bone texture (v 0..8, tools/gore/gen-chunks.js)
            if (bone) { sx = rng.Range(0.6f, 1.1f); sy = rng.Range(0.5f, 0.9f); sz = rng.Range(1.6f, 2.8f); }
            var shape = new Shape { TextureWidth = 16, TextureHeight = 16, TextureSizes = new Dictionary<string, int[]>() };
            var el = new ShapeElement { Name = "bit", From = new double[] { 8 - sx / 2, 0, 8 - sz / 2 }, To = new double[] { 8 + sx / 2, sy, 8 + sz / 2 }, FacesResolved = new ShapeElementFace[6] };
            float u0 = rng.Range(0f, 12f), v0 = bone ? rng.Range(0f, 5f) : rng.Range(0f, 12f);
            for (int i = 0; i < 6; i++)
            {
                float w = i == 1 || i == 3 ? sz : sx, h = i >= 4 ? sz : sy;
                el.FacesResolved[i] = new ShapeElementFace { Texture = "bit", Enabled = true, Uv = new float[] { u0, v0, Math.Min(16f, u0 + w), Math.Min(16f, v0 + h) } };
            }
            shape.Elements = new[] { el };
            MeshData md;
            try { capi.Tesselator.TesselateShape("gore burst bit", shape, out md, new SingleTex(pos, capi.EntityTextureAtlas.Size)); }
            catch (Exception) { return null; }
            if (md == null || md.VerticesCount == 0) return null;
            var res = new GibMesh { Mesh = md };
            Bounds(res);
            float cx = (res.MinX + res.MaxX) / 2, cy = (res.MinY + res.MaxY) / 2, cz = (res.MinZ + res.MaxZ) / 2;
            md.Translate(-cx, -cy, -cz);
            Bounds(res);
            lock (chunkMeshes) burstMeshes.Put(key, CopyOf(res));
            return res;
        }

        /// <summary>A W4 chunk texture (domain:gore/chunk/set) in the entity atlas, inserted on first use; null when missing.</summary>
        private static TextureAtlasPosition ChunkTexPos(ICoreClientAPI capi, string code)
        {
            lock (chunkTex)
            {
                if (chunkTex.TryGetValue(code, out TextureAtlasPosition p)) return p;
                AssetLocation full = new AssetLocation(code).WithPathAppendixOnce(".png");
                if (capi.Assets.TryGet(full.Clone().WithPathPrefixOnce("textures/")) == null) p = null;
                else if (!capi.EntityTextureAtlas.GetOrInsertTexture(full, out _, out p)) p = null;
                chunkTex[code] = p;
                return p;
            }
        }

        /// <summary>A small cuboid in the source creature's first texture (when W4's chunk shapes are missing).</summary>
        private static MeshData Placeholder(ICoreClientAPI capi, Entity gib)
        {
            string code = gib.WatchedAttributes.GetString(GoreIds.AttrGibSourceCode);
            EntityProperties type = code != null ? capi.World.GetEntityType(new AssetLocation(code)) : null;
            var tex = new GibTexSource(capi, type?.Client?.Textures, 0);
            TextureAtlasPosition pos = tex.First;
            if (pos == null) return null;
            var shape = new Shape { TextureWidth = 16, TextureHeight = 16, TextureSizes = new Dictionary<string, int[]>() };
            var el = new ShapeElement { Name = "chunk", From = new double[] { 6, 0, 6 }, To = new double[] { 10, 3, 10.5 }, FacesResolved = new ShapeElementFace[6] };
            for (int i = 0; i < 6; i++) el.FacesResolved[i] = new ShapeElementFace { Texture = "placeholder", Uv = new float[] { 0, 0, 4, 3 } };
            shape.Elements = new[] { el };
            capi.Tesselator.TesselateShape("gore chunk", shape, out MeshData md, new SingleTex(pos, capi.EntityTextureAtlas.Size));
            return md;
        }

        private static void Bounds(GibMesh g)
        {
            MeshData md = g.Mesh;
            float[] xyz = md.xyz;
            g.MinX = g.MinY = g.MinZ = float.MaxValue;
            g.MaxX = g.MaxY = g.MaxZ = float.MinValue;
            for (int i = 0; i < md.VerticesCount; i++)
            {
                float x = xyz[i * 3], y = xyz[i * 3 + 1], z = xyz[i * 3 + 2];
                if (x < g.MinX) g.MinX = x; if (y < g.MinY) g.MinY = y; if (z < g.MinZ) g.MinZ = z;
                if (x > g.MaxX) g.MaxX = x; if (y > g.MaxY) g.MaxY = y; if (z > g.MaxZ) g.MaxZ = z;
            }
            if (g.MinX > g.MaxX) { g.MinX = g.MinY = g.MinZ = -0.1f; g.MaxX = g.MaxY = g.MaxZ = 0.1f; }
        }

        // ================================================================== texture sources

        /// <summary>A creature's entity-atlas textures (like vanilla's entity TextureSource, without error spam for missing codes).</summary>
        private sealed class GibTexSource : ITexPositionSource
        {
            private readonly Dictionary<string, TextureAtlasPosition> map = new Dictionary<string, TextureAtlasPosition>(StringComparer.OrdinalIgnoreCase);
            public TextureAtlasPosition First;
            /// <summary>review-2026-12: the resolved texture codes and atlas sub ids ("code=id;..."), part of the part mesh cache key.</summary>
            public readonly string Signature = "";
            private readonly ICoreClientAPI capi;

            public GibTexSource(ICoreClientAPI capi, IDictionary<string, CompositeTexture> textures, int alt)
            {
                this.capi = capi;
                if (textures == null) return;
                TextureAtlasPosition[] positions = capi.EntityTextureAtlas.Positions;
                var sig = new System.Text.StringBuilder();
                foreach (KeyValuePair<string, CompositeTexture> kv in textures)
                {
                    BakedCompositeTexture b = kv.Value?.Baked;
                    if (b == null) continue;
                    int id = b.BakedVariants != null && b.BakedVariants.Length > 0 ? b.BakedVariants[Math.Abs(alt) % b.BakedVariants.Length].TextureSubId : b.TextureSubId;
                    if (id < 0 || positions == null || id >= positions.Length || positions[id] == null) continue;
                    map[kv.Key] = positions[id];
                    First ??= positions[id];
                    sig.Append(kv.Key).Append('=').Append(id).Append(';');
                }
                Signature = sig.ToString();
            }

            public TextureAtlasPosition this[string textureCode]
            {
                get
                {
                    if (textureCode != null && map.TryGetValue(textureCode, out TextureAtlasPosition p)) return p;
                    if (map.TryGetValue("all", out p)) return p;
                    return First ?? capi.EntityTextureAtlas.UnknownTexturePosition;
                }
            }

            public Size2i AtlasSize => capi.EntityTextureAtlas.Size;
        }

        /// <summary>W4 chunk shape textures, inserted into the entity atlas on first use.</summary>
        private sealed class ChunkTexSource : ITexPositionSource
        {
            private readonly ICoreClientAPI capi;
            private readonly Shape shape;

            public ChunkTexSource(ICoreClientAPI capi, Shape shape) { this.capi = capi; this.shape = shape; }

            public TextureAtlasPosition this[string textureCode]
            {
                get
                {
                    AssetLocation loc = null;
                    if (textureCode != null && shape.Textures != null && shape.Textures.TryGetValue(textureCode, out AssetLocation l)) loc = l;
                    if (loc == null && shape.Textures != null) foreach (var kv in shape.Textures) { loc = kv.Value; break; }
                    if (loc == null) return capi.EntityTextureAtlas.UnknownTexturePosition;
                    string key = loc.ToString();
                    lock (chunkTex)
                    {
                        if (chunkTex.TryGetValue(key, out TextureAtlasPosition p)) return p;
                        // GetOrInsertTexture prefixes "textures/" itself
                        AssetLocation full = loc.Clone().WithPathAppendixOnce(".png");
                        if (!capi.EntityTextureAtlas.GetOrInsertTexture(full, out _, out p) || p == null) p = capi.EntityTextureAtlas.UnknownTexturePosition;
                        chunkTex[key] = p;
                        return p;
                    }
                }
            }

            public Size2i AtlasSize => capi.EntityTextureAtlas.Size;
        }

        private sealed class SingleTex : ITexPositionSource
        {
            private readonly TextureAtlasPosition pos;
            public SingleTex(TextureAtlasPosition pos, Size2i size) { this.pos = pos; AtlasSize = size; }
            public TextureAtlasPosition this[string textureCode] => pos;
            public Size2i AtlasSize { get; }
        }
    }
}
