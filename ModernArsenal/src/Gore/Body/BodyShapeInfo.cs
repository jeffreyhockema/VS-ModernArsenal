using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>One severable part resolved against a concrete shape.</summary>
    internal sealed class BodyPart
    {
        public GorePart Def;
        public int Index;
        public int Root;
        /// <summary>Element the stump wound goes on (StumpOn, else the first ancestor with a volume).</summary>
        public int Stump;
        /// <summary>Element indices of the whole subtree (root first).</summary>
        public int[] Elements;
        /// <summary>Exact element names of the subtree (for willDeleteElements; the removal is case-insensitive).</summary>
        public string[] Names;
        public bool IsHead => string.Equals(Def.Kind, "head", StringComparison.OrdinalIgnoreCase);
        public string Code => Def.Code;
    }

    /// <summary>
    /// W3. Cached facts about one shape element tree (the flattened depth-first element order is the same order the animator
    /// builds its ElementPose tree in) plus the creature's part map resolved against it. Built lazily, keyed by the element
    /// array the animator uses (so cloned / step-parented shapes get their own info). Read-only after construction and
    /// shared between entities of a type, so it is safe on any thread.
    /// </summary>
    internal sealed class BodyShapeInfo
    {
        public ShapeElement[] Elements;
        public int[] Parent;
        /// <summary>Box size in blocks (To - From) / 16.</summary>
        public float[] SizeX, SizeY, SizeZ;
        /// <summary>Elements a bullet can hit / a wound can sit on: non-trivial volume and a name unique in the shape.</summary>
        public bool[] Hittable;
        /// <summary>
        /// v0.5 (precise hits): elements a BULLET can strike: a box or a plane (at most one size below 0.02 blocks) with at least one
        /// drawn side (invisible helper boxes do not stop rounds). Unlike <see cref="Hittable"/> the name need not be unique.
        /// </summary>
        public bool[] Solid;
        /// <summary>
        /// Per element, bit f (BlockFacing index 0 N, 1 E, 2 S, 3 W, 4 U, 5 D) = that box side is RENDERED (a face with a texture
        /// that is enabled). Rays only stop on rendered sides: a mark on a disabled side would sit inside the body or float in the
        /// air (v0.4 fix: e.g. the polar bear's missing bottoms, the pig's buried Midsection side, fur fringes with three faces).
        /// The server's shapes lose their faces (ShapeElement.FreeRAMServer), so there the masks come from the shape asset
        /// (<see cref="ShapeFaceMasks"/>), matched by element name; unknown elements count as closed boxes.
        /// </summary>
        public byte[] FaceMask;
        /// <summary>Where the face masks came from: "shape" (the live elements), "asset" (re-read shape file), "none" (all closed).</summary>
        public string FaceSource = "none";
        /// <summary>Element index -> part index (-1 = torso / not severable).</summary>
        public int[] PartOf;
        public BodyPart[] Parts = Array.Empty<BodyPart>();
        public GorePartMap Map;
        public int GibChunks;
        /// <summary>True when the map forbids every kind of dismemberment (humanoid NPCs, bosses).</summary>
        public bool NoDismember;
        public int AnimVersion;
        /// <summary>Rest pose model matrices (16 floats per element), the fallback when no animated pose is available.</summary>
        public float[] RestMats;
        public readonly Dictionary<string, int> IndexByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private static readonly ConditionalWeakTable<ShapeElement[], Holder> cache = new ConditionalWeakTable<ShapeElement[], Holder>();
        private sealed class Holder { public BodyShapeInfo Info; public GorePartMap Map; }
        private static readonly object buildLock = new object();
        private static readonly HashSet<string> heuristicLogged = new HashSet<string>();

        public int Count => Elements.Length;

        /// <summary>The info for an element tree + the entity's part map (null when the tree is empty).</summary>
        public static BodyShapeInfo For(Entity e, ShapeElement[] roots, Animation[] animations, ILogger log)
            => For(e, roots, animations, GorePartMapTable.Current.For(e), log);

        /// <summary>Like <see cref="For(Entity, ShapeElement[], Animation[], ILogger)"/> with an explicit part map (unit tests; null = the name heuristic).</summary>
        internal static BodyShapeInfo For(Entity e, ShapeElement[] roots, Animation[] animations, GorePartMap map, ILogger log)
        {
            if (roots == null || roots.Length == 0) return null;
            lock (buildLock)
            {
                if (cache.TryGetValue(roots, out Holder h) && h.Map == map && h.Info != null) return h.Info;
                BodyShapeInfo info = Build(e, roots, animations, map, log);
                if (h == null) { h = new Holder(); cache.Add(roots, h); }
                h.Info = info; h.Map = map;
                return info;
            }
        }

        private static BodyShapeInfo Build(Entity e, ShapeElement[] roots, Animation[] animations, GorePartMap map, ILogger log)
        {
            var info = new BodyShapeInfo { Map = map };
            var els = new List<ShapeElement>(64);
            var par = new List<int>(64);
            Flatten(roots, -1, els, par);
            int n = els.Count;
            info.Elements = els.ToArray();
            info.Parent = par.ToArray();
            info.SizeX = new float[n]; info.SizeY = new float[n]; info.SizeZ = new float[n];
            info.Hittable = new bool[n];
            info.Solid = new bool[n];
            info.FaceMask = new byte[n];
            System.Collections.Generic.IReadOnlyDictionary<string, byte> assetMasks = null;
            bool needAsset = false;
            for (int i = 0; i < n && !needAsset; i++) needAsset = info.Elements[i].FacesResolved == null;
            if (needAsset) assetMasks = ShapeFaceMasks.For(e);
            int fromShape = 0, fromAsset = 0;
            info.PartOf = new int[n];
            var nameCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < n; i++)
            {
                string nm = info.Elements[i].Name ?? "";
                nameCount[nm] = nameCount.TryGetValue(nm, out int c) ? c + 1 : 1;
            }
            for (int i = 0; i < n; i++)
            {
                ShapeElement el = info.Elements[i];
                double[] f = el.From, t = el.To;
                if (f != null && t != null && f.Length == 3 && t.Length == 3)
                {
                    info.SizeX[i] = (float)Math.Abs(t[0] - f[0]) / 16f;
                    info.SizeY[i] = (float)Math.Abs(t[1] - f[1]) / 16f;
                    info.SizeZ[i] = (float)Math.Abs(t[2] - f[2]) / 16f;
                }
                string nm = el.Name ?? "";
                bool unique = nm.Length > 0 && nameCount[nm] == 1;
                if (unique) info.IndexByName[nm] = i;
                float sx = info.SizeX[i], sy = info.SizeY[i], sz = info.SizeZ[i];
                int small = (sx < 0.02f ? 1 : 0) + (sy < 0.02f ? 1 : 0) + (sz < 0.02f ? 1 : 0);
                info.Hittable[i] = unique && sx * sy * sz > 1e-7f && small < 2;
                if (TryMaskOf(el, out byte fm)) { info.FaceMask[i] = fm; fromShape++; }
                else if (assetMasks != null && nm.Length > 0 && assetMasks.TryGetValue(nm, out fm)) { info.FaceMask[i] = fm; fromAsset++; }
                else info.FaceMask[i] = AllFaces;
                info.PartOf[i] = -1;
                bool sized = f != null && t != null && f.Length == 3 && t.Length == 3;
                info.Solid[i] = sized && small < 2 && info.FaceMask[i] != 0;
            }
            info.FaceSource = fromShape > 0 ? "shape" : fromAsset > 0 ? "asset" : "none";
            info.AnimVersion = animations != null && animations.Length > 0 ? animations[0].Version : 0;
            info.RestMats = new float[16 * n];
            info.ComputeRest();
            info.ResolveParts(e, map, nameCount, log);
            return info;
        }

        public const byte AllFaces = 0x3F;

        /// <summary>The rendered-sides mask of an element that still has its faces (client, tests, asset shapes).</summary>
        internal static bool TryMaskOf(ShapeElement el, out byte mask)
        {
            mask = 0;
            if (el == null) return false;
            if (el.FacesResolved != null && el.FacesResolved.Length >= 6)
            {
                for (int f = 0; f < 6; f++)
                {
                    ShapeElementFace face = el.FacesResolved[f];
                    if (face != null && face.Enabled && face.Texture != null) mask |= (byte)(1 << f);
                }
                return true;
            }
            return false;
        }

        private static void Flatten(ShapeElement[] els, int parent, List<ShapeElement> into, List<int> par)
        {
            if (els == null) return;
            foreach (ShapeElement el in els)
            {
                if (el == null) continue;
                int idx = into.Count;
                into.Add(el);
                par.Add(parent);
                Flatten(el.Children, idx, into, par);
            }
        }

        private void ComputeRest()
        {
            var local = new float[16];
            var tmp = new float[16];
            for (int i = 0; i < Elements.Length; i++)
            {
                Mat4f.Identity(local);
                Elements[i].GetLocalTransformMatrix(AnimVersion, local);
                int p = Parent[i];
                if (p < 0) Array.Copy(local, 0, RestMats, i * 16, 16);
                else
                {
                    Array.Copy(RestMats, p * 16, tmp, 0, 16);
                    float[] outm = new float[16];
                    Mat4f.Mul(outm, tmp, local);
                    Array.Copy(outm, 0, RestMats, i * 16, 16);
                }
            }
        }

        private static readonly Regex HeadRx = new Regex(@"^(head|neck\d?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex LimbRx = new Regex(@"^(l|r)[ _](front|back|upper)?[ _]?(leg|arm|thigh|haunch|shoulder)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex TailRx = new Regex(@"^tail$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private void ResolveParts(Entity e, GorePartMap map, Dictionary<string, int> nameCount, ILogger log)
        {
            List<GorePart> defs;
            if (map != null)
            {
                defs = map.Parts ?? new List<GorePart>();
                GibChunks = map.GibChunks;
                NoDismember = defs.Count == 0 && map.GibChunks <= 0;
            }
            else
            {
                // fallback heuristic for creatures without a part map (other mods): first matching element per pattern
                defs = new List<GorePart>();
                bool head = false;
                int limbs = 0;
                for (int i = 0; i < Elements.Length; i++)
                {
                    string nm = Elements[i].Name ?? "";
                    if (Parent[i] < 0) continue;
                    if (!head && HeadRx.IsMatch(nm)) { defs.Add(new GorePart { Code = "head", Root = nm, Kind = "head", HarvestShare = 0.06f }); head = true; }
                    else if (limbs < 6 && LimbRx.IsMatch(nm) && !IsUnderAny(i, defs)) { defs.Add(new GorePart { Code = "limb" + limbs, Root = nm, Kind = "limb", HarvestShare = 0.06f }); limbs++; }
                    else if (TailRx.IsMatch(nm)) { defs.Add(new GorePart { Code = "tail", Root = nm, Kind = "tail", HarvestShare = 0.02f }); }
                }
                GibChunks = 3;
                string key = e?.Code?.ToString() ?? "?";
                lock (heuristicLogged)
                {
                    if (heuristicLogged.Add(key))
                        log?.Notification("[ModernArsenal] Gore: no part map for {0}, guessed {1} severable part(s) from element names.", key, defs.Count);
                }
            }
            var parts = new List<BodyPart>();
            foreach (GorePart d in defs)
            {
                if (d?.Root == null || d.Code == null) continue;
                if (!IndexByName.TryGetValue(d.Root, out int root)) continue;   // missing or duplicated root: not severable here
                if (Parent[root] < 0 && d.StumpOn == null) continue;
                var sub = new List<int>();
                CollectSubtree(root, sub);
                bool ok = true;
                foreach (int s in sub)
                {
                    string nm = Elements[s].Name ?? "";
                    if (nm.Length == 0 || nameCount[nm] != 1 || PartOf[s] >= 0) { ok = false; break; }   // removal by name must not hit anything else
                }
                if (!ok) continue;
                int stump = -1;
                if (d.StumpOn != null && IndexByName.TryGetValue(d.StumpOn, out int so)) stump = so;
                if (stump < 0)
                {
                    for (int p = Parent[root]; p >= 0; p = Parent[p])
                        if (SizeX[p] * SizeY[p] * SizeZ[p] > 1e-6f) { stump = p; break; }
                }
                var bp = new BodyPart { Def = d, Index = parts.Count, Root = root, Stump = stump, Elements = sub.ToArray() };
                bp.Names = new string[sub.Count];
                for (int k = 0; k < sub.Count; k++) { bp.Names[k] = Elements[sub[k]].Name; PartOf[sub[k]] = bp.Index; }
                parts.Add(bp);
            }
            Parts = parts.ToArray();
        }

        private bool IsUnderAny(int i, List<GorePart> defs)
        {
            for (int p = Parent[i]; p >= 0; p = Parent[p])
                foreach (GorePart d in defs) if (string.Equals(d.Root, Elements[p].Name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void CollectSubtree(int root, List<int> into)
        {
            into.Add(root);
            for (int i = root + 1; i < Elements.Length; i++)
            {
                // depth-first order: the subtree is the contiguous run of descendants after the root
                if (!IsDescendant(i, root)) break;
                into.Add(i);
            }
        }

        public bool IsDescendant(int i, int ancestor)
        {
            for (int p = Parent[i]; p >= 0; p = Parent[p]) if (p == ancestor) return true;
            return false;
        }

        public BodyPart Part(string code)
        {
            if (code == null) return null;
            foreach (BodyPart p in Parts) if (string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        public BodyPart PartOfElement(int idx) => idx >= 0 && idx < PartOf.Length && PartOf[idx] >= 0 ? Parts[PartOf[idx]] : null;

        /// <summary>Elements hidden because their part is severed (bitmask by element index), into a reusable array.</summary>
        public void SeveredMask(string[] severed, bool[] mask)
        {
            Array.Clear(mask, 0, mask.Length);
            if (severed == null) return;
            foreach (string s in severed)
            {
                BodyPart p = Part(s);
                if (p == null) continue;
                foreach (int i in p.Elements) mask[i] = true;
            }
        }

        /// <summary>
        /// The element's pivot (RotationOrigin, else its From corner) in its parent's element-local frame (block units, origin at
        /// the parent's From corner: child coordinates are relative to the parent, see ShapeElement.GetLocalTransformMatrix).
        /// </summary>
        public void PivotInParent(int idx, out float x, out float y, out float z)
        {
            ShapeElement el = Elements[idx];
            double[] ro = el.RotationOrigin ?? el.From ?? new double[3];
            x = (float)(ro[0] / 16.0);
            y = (float)(ro[1] / 16.0);
            z = (float)(ro[2] / 16.0);
        }
    }
}
