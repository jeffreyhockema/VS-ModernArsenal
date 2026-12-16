using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// v052-nativearms: config/fparms.json "native" (written by tools/modelgen/gen-arms.js): how the Native arm style cuts the
    /// player's own arm out of its shape and maps it onto the IK bones. Units: seraph shape units for the cut, rig shape units
    /// (32 u = 1 m) per seraph unit for the scales, rig units for the hand offset.
    /// </summary>
    public sealed class NativeArmsConfig
    {
        public string[] Upper = { "UpperArmR", "UpperArmL" }, Lower = { "LowerArmR", "LowerArmL" };
        public float HandLen = 2f, Overlap = 0.5f, UpperGirth = 1.25f, ForeGirth = 1.2f, HandLenScale = 1.6f, HandGirth = 1.1f;
        /// <summary>v060-handflicker: how far apart (seraph units, along the arm) the caps of the layers cut at the wrist sit (<see cref="NativeArmsMeshes"/> CapRanks).</summary>
        public float CapStep = 0.02f;
        public float[] HandOffset = { 0.15f, -0.6f, 0f };
        /// <summary>v0.600 fix pass: the support (left) hand's offset (null = <see cref="HandOffset"/>): it holds the handguard from below.</summary>
        public float[] HandOffsetL;
        public AssetLocation FallbackShape = new AssetLocation(ArsenalIds.ModId, "shapes/entity/fparms-native.json");
        /// <summary>Fallback shape: element name -> (tint channel sleeve / cuff / skin, variant long / short / all).</summary>
        public readonly Dictionary<string, (string tint, string variant)> FallbackElements = new Dictionary<string, (string, string)>();

        public static NativeArmsConfig Parse(JObject o)
        {
            var c = new NativeArmsConfig();
            if (o == null) return c;
            if (o["arms"] is JObject arms)
                for (int s = 0; s < 2; s++)
                    if (arms[s == 0 ? "R" : "L"] is JObject a) { c.Upper[s] = Json.S(a["upper"]) ?? c.Upper[s]; c.Lower[s] = Json.S(a["lower"]) ?? c.Lower[s]; }
            c.HandLen = Json.F(o["handLen"], c.HandLen);
            c.Overlap = Json.F(o["overlap"], c.Overlap);
            c.UpperGirth = Json.F(o["upperGirth"], c.UpperGirth);
            c.ForeGirth = Json.F(o["foreGirth"], c.ForeGirth);
            c.CapStep = Json.F(o["capStep"], c.CapStep);
            if (o["hand"] is JObject h)
            {
                c.HandLenScale = Json.F(h["len"], c.HandLenScale);
                c.HandGirth = Json.F(h["girth"], c.HandGirth);
                c.HandOffset = Json.Vec(h["offset"]) ?? c.HandOffset;
                c.HandOffsetL = Json.Vec(h["offsetL"]);
            }
            string fs = Json.S(o["fallbackShape"]);
            if (fs != null) c.FallbackShape = new AssetLocation(fs);
            if (o["fallbackElements"] is JObject fe)
                foreach (var p in fe.Properties())
                    if (p.Value is JObject e) c.FallbackElements[p.Name] = (Json.S(e["tint"]) ?? "none", Json.S(e["variant"]) ?? "all");
            return c;
        }
    }

    /// <summary>
    /// v052-nativearms: GPU meshes of the Native first-person arms: Vintage Story's own blocky arm (upper arm, forearm, block hand)
    /// cut out of the local player's composed shape, so they wear exactly the skin and clothes of the character (the seraph shape
    /// plus every worn garment step-parented onto it like <see cref="EntityBehaviorContainer"/> does, textured with the composited
    /// skin in the entity atlas, <see cref="EntityShapeRenderer.skinTexPos"/>). Per arm three meshes in bone-local mesh units
    /// (upper, fore, hand), drawn with the IK matrices of <see cref="ArmsSolver"/> (6 draw calls, no fingers).
    /// The pipeline (twin: tools/shapepreview/native-arms.js): flatten the upper / lower arm subtrees (rest rotation of the arm
    /// ignored, rotated garment parts kept whole), cut the lower arm at the wrist (side-face UVs cut to match, the hand piece reaches
    /// back into the forearm so a bent wrist shows no gap), tesselate, and map each piece into its bone frame.
    /// When the player shape cannot be used yet (no renderer / skin, or the arm elements are missing because another mod replaced the
    /// shape) the generated stand-in shapes/entity/fparms-native.json is used, tinted from <see cref="OutfitSampler"/>.
    /// The worn clothing is polled once a second; a change rebuilds once. Client render thread only.
    /// </summary>
    public static class NativeArmsMeshes
    {
        private const string LogType = "modernarsenal-fparms-native";
        private static readonly Dictionary<int, MultiTextureMeshRef[][]> cache = new Dictionary<int, MultiTextureMeshRef[][]>();
        private static Shape fallbackShape;
        private static double nextPoll;
        private static int curKey;
        private static MultiTextureMeshRef[][] cur;
        private static bool warned, composedOk;
        private static int lastGarments;
        private static readonly bool Diag = Environment.GetEnvironmentVariable("MA_NATIVEARMS_DIAG") == "1";

        /// <summary>Back of the block hand for decals (the gore hook, <see cref="ArmsSolver.GloveBackX"/>): bone-local mesh units.</summary>
        public static readonly float[] BackX = { 0.3f / 16f, 3.2f / 16f }, BackZ = { -1.3f / 16f, 1.3f / 16f };
        public static float BackY = 0.5f / 16f;

        /// <summary>True when the meshes in use come from the player's own shape (false: the tinted stand-in).</summary>
        public static bool UsesPlayerShape => composedOk;

        public static MultiTextureMeshRef[][] Get(ICoreClientAPI capi, ArmsRig rig, VmArmsConfig cfg, OutfitSampler outfit, double now)
        {
            if (rig?.Native == null) return null;
            if (cur != null && now < nextPoll) return cur;
            nextPoll = now + 1.0;
            int key;
            EntityPlayer ep = capi.World?.Player?.Entity;
            var renderer = ep?.Properties?.Client?.Renderer as EntityShapeRenderer;
            var clothing = ep?.GetBehavior<EntityBehaviorTexturedClothing>();
            bool canCompose = renderer?.skinTexPos != null && ep.Properties.Client.LoadedShapeForEntity?.Elements != null;
            if (canCompose) key = Signature(renderer, clothing);
            else { ArmsOutfit o = outfit.Get(cfg, now); key = o.Key() * 31 + 7; }
            if (cur != null && key == curKey) return cur;
            if (!cache.TryGetValue(key, out MultiTextureMeshRef[][] refs))
            {
                refs = null;
                if (canCompose)
                {
                    try { refs = BuildComposed(capi, rig.Native, rig, ep, renderer, clothing); }
                    catch (Exception e) { refs = null; Warn(capi, "the player shape could not be used (" + e.Message + "); using the stand-in arms"); }
                    composedOk = refs != null;
                }
                if (refs == null)
                {
                    try { refs = BuildFallback(capi, rig.Native, rig, outfit.Get(cfg, now)); composedOk = false; }
                    catch (Exception e) { Warn(capi, "the stand-in arms failed (" + e.Message + ")"); return cur = null; }
                }
                capi.Logger.Debug("[ModernArsenal] Native first-person arms built from {0}.", composedOk ? "the player shape (" + lastGarments + " garment(s))" : "the stand-in shape");
                if (cache.Count >= 4) Dispose();
                cache[key] = refs;
            }
            curKey = key;
            return cur = refs;
        }

        private static void Warn(ICoreClientAPI capi, string msg)
        {
            if (warned) return;
            warned = true;
            capi.Logger.Warning("[ModernArsenal] Native first-person arms: {0}.", msg);
        }

        public static void Dispose()
        {
            foreach (var refs in cache.Values) foreach (var arm in refs) if (arm != null) foreach (var r in arm) r?.Dispose();
            cache.Clear();
            cur = null;
            fallbackShape = null;
            nextPoll = 0;
        }

        /// <summary>What decides the composed meshes: the worn gear (item per slot), hidden clothing, where the composited skin sits in the atlas.</summary>
        private static int Signature(EntityShapeRenderer r, EntityBehaviorTexturedClothing cl)
        {
            unchecked
            {
                int h = 17;
                TextureAtlasPosition sp = r.skinTexPos;
                h = h * 31 + sp.atlasTextureId * 131 + (int)(sp.x1 * 65536f) + (int)(sp.y1 * 65536f) * 7;
                h = h * 31 + (cl == null ? 0 : cl.hideClothing ? 1 : 2);
                InventoryBase inv = cl?.Inventory;
                if (inv != null)
                    for (int i = 0; i < inv.Count; i++)
                    {
                        ItemStack st = inv[i]?.Itemstack;
                        h = h * 31 + (st?.Collectible == null ? 0 : st.Collectible.Id * 2 + (st.Class == EnumItemClass.Block ? 1 : 0));
                    }
                return h * 2 + 1;
            }
        }

        // ------------------------------------------------------------------ sources

        /// <summary>Texture source of the composed shape: codes the player entity defines itself go to the player renderer first (its "seraph"
        /// code is the composited skin; a garment may bring its own "seraph" texture, which must not replace the skin), then the garments'
        /// textures collected while step-parenting, then the renderer for the rest, else the unknown texture.</summary>
        private sealed class ComposedTex : ITexPositionSource
        {
            private readonly ICoreClientAPI capi;
            private readonly Dictionary<string, CompositeTexture> collected;
            private readonly ITexPositionSource renderer;
            private readonly IDictionary<string, CompositeTexture> own;
            public ComposedTex(ICoreClientAPI capi, Dictionary<string, CompositeTexture> collected, ITexPositionSource renderer, IDictionary<string, CompositeTexture> own)
            { this.capi = capi; this.collected = collected; this.renderer = renderer; this.own = own; }
            public TextureAtlasPosition this[string code]
            {
                get
                {
                    if (code != null && own != null && own.ContainsKey(code))
                    {
                        TextureAtlasPosition op = null;
                        try { op = renderer[code]; } catch (Exception) { op = null; }
                        if (op != null) return op;
                    }
                    if (code != null && collected.TryGetValue(code, out CompositeTexture ct) && ct?.Baked != null)
                    {
                        int id = ct.Baked.TextureSubId;
                        var pos = capi.EntityTextureAtlas.Positions;
                        if (id >= 0 && id < pos.Length && pos[id] != null) return pos[id];
                    }
                    TextureAtlasPosition p = null;
                    try { p = renderer[code]; } catch (Exception) { p = null; }
                    return p ?? capi.EntityTextureAtlas.UnknownTexturePosition;
                }
            }
            public Size2i AtlasSize => capi.EntityTextureAtlas.Size;
        }

        private sealed class ShapeTex : ITexPositionSource
        {
            private readonly ICoreClientAPI capi;
            private readonly Shape sh;
            public ShapeTex(ICoreClientAPI capi, Shape sh) { this.capi = capi; this.sh = sh; }
            public TextureAtlasPosition this[string code]
            {
                get
                {
                    if (code != null && sh.Textures != null && sh.Textures.TryGetValue(code, out AssetLocation loc)
                        && capi.EntityTextureAtlas.GetOrInsertTexture(loc, out _, out TextureAtlasPosition pos) && pos != null) return pos;
                    return capi.EntityTextureAtlas.UnknownTexturePosition;
                }
            }
            public Size2i AtlasSize => capi.EntityTextureAtlas.Size;
        }

        /// <summary>The player's shape with every worn garment step-parented on (EntityBehaviorContainer.addGearToShape, the vanilla code),
        /// on a copy of the element tree: the player's own shape and animator are never touched.</summary>
        private static MultiTextureMeshRef[][] BuildComposed(ICoreClientAPI capi, NativeArmsConfig nc, ArmsRig rig, EntityPlayer ep, EntityShapeRenderer renderer, EntityBehaviorTexturedClothing clothing)
        {
            Shape src = ep.Properties.Client.LoadedShapeForEntity;
            var shape = new Shape
            {
                Elements = src.CloneElements(),
                Textures = src.Textures != null ? new Dictionary<string, AssetLocation>(src.Textures) : new Dictionary<string, AssetLocation>(),
                TextureSizes = src.TextureSizes != null ? new Dictionary<string, int[]>(src.TextureSizes) : new Dictionary<string, int[]>(),
                TextureWidth = src.TextureWidth,
                TextureHeight = src.TextureHeight,
            };
            foreach (ShapeElement e in shape.Elements) e.ResolveReferences();
            var collected = new Dictionary<string, CompositeTexture>();
            lastGarments = 0;
            InventoryBase inv = clothing?.Inventory;
            if (inv != null && !clothing.hideClothing)
            {
                string[] willDelete = Array.Empty<string>();
                foreach (ItemSlot slot in inv)
                {
                    ItemStack st = slot?.Itemstack;
                    if (st?.Collectible == null) continue;
                    try
                    {
                        IAttachableToEntity iatta = IAttachableToEntity.FromCollectible(st.Collectible);
                        if (iatta == null || !iatta.IsAttachable(ep, st)) continue;
                        shape = EntityBehaviorContainer.addGearToShape(capi, ep, capi.EntityTextureAtlas, shape, st, iatta, "default", LogType, ref willDelete, collected);
                        lastGarments++;
                    }
                    catch (Exception e) { capi.Logger.Debug("[ModernArsenal] Native arms: skipped garment {0}: {1}", st.Collectible.Code, e.Message); }
                }
            }
            if (Diag) { TextureAtlasPosition sk = renderer.skinTexPos; capi.Logger.Notification("[ModernArsenal] Native arms diag: skinTexPos {0}:{1:0.000},{2:0.000} collected [{3}]", sk.atlasTextureId, sk.x1, sk.y1, string.Join(", ", collected.Keys)); }
            var refs = Build(capi, nc, rig, shape, new ComposedTex(capi, collected, renderer, ep.Properties.Client.Textures), null, null);
            if (refs == null) throw new Exception("arm elements " + nc.Upper[0] + " / " + nc.Lower[0] + " not found in the player shape");
            return refs;
        }

        private static MultiTextureMeshRef[][] BuildFallback(ICoreClientAPI capi, NativeArmsConfig nc, ArmsRig rig, in ArmsOutfit o)
        {
            fallbackShape ??= Shape.TryGet(capi, nc.FallbackShape) ?? throw new Exception("shape " + nc.FallbackShape + " not found");
            string variant = o.Bare ? "short" : "long";
            int sleeve = Rgba(o.SleeveR, o.SleeveG, o.SleeveB), cuff = Rgba(o.SleeveR * 0.78f, o.SleeveG * 0.78f, o.SleeveB * 0.78f), skin = Rgba(o.SkinR, o.SkinG, o.SkinB);
            var tint = new Dictionary<string, int>();
            var drop = new HashSet<string>();
            foreach (var kv in nc.FallbackElements)
            {
                if (kv.Value.variant != "all" && kv.Value.variant != variant) { drop.Add(kv.Key); continue; }
                switch (kv.Value.tint) { case "sleeve": tint[kv.Key] = sleeve; break; case "cuff": tint[kv.Key] = cuff; break; case "skin": tint[kv.Key] = skin; break; }
            }
            return Build(capi, nc, rig, fallbackShape, new ShapeTex(capi, fallbackShape), tint, drop) ?? throw new Exception("fallback shape has no arm elements");
        }

        private static int Rgba(float r, float g, float b) => ColorUtil.ToRgba(255, GameMath.Clamp((int)(r * 255), 0, 255), GameMath.Clamp((int)(g * 255), 0, 255), GameMath.Clamp((int)(b * 255), 0, 255));

        // ------------------------------------------------------------------ geometry (twin: tools/shapepreview/native-arms.js)

        /// <summary>Both arms: [arm][0 upper, 1 fore, 2 hand], or null when the arm elements are missing.</summary>
        private static MultiTextureMeshRef[][] Build(ICoreClientAPI capi, NativeArmsConfig nc, ArmsRig rig, Shape shape, ITexPositionSource tex, Dictionary<string, int> tint, HashSet<string> drop)
        {
            var meshes = new MeshData[2][];
            for (int side = 0; side < 2; side++)
            {
                ShapeElement U = shape.GetElementByName(nc.Upper[side]);
                ShapeElement L = U == null ? null : FindIn(U.Children, nc.Lower[side]);
                if (U?.From == null || L?.From == null || U.RotationOrigin == null || L.RotationOrigin == null) return null;
                bool left = side == 1;
                var up = new List<ShapeElement>(); var lo = new List<ShapeElement>();
                Flatten(U, 0, 0, 0, true, L, up, drop, tint);
                Flatten(L, 0, 0, 0, true, null, lo, drop, tint);
                // pivots: shoulder = the upper arm's rotation origin (its parent frame), elbow = the lower arm's (upper arm frame)
                double sy = U.RotationOrigin[1], ey = U.From[1] + L.RotationOrigin[1], elbowLen = sy - ey;
                double ux = (U.From[0] + U.To[0]) / 2, uz = (U.From[2] + U.To[2]) / 2;
                double ly = L.RotationOrigin[1], lx = (L.From[0] + L.To[0]) / 2, lz = (L.From[2] + L.To[2]) / 2;
                double distal = Math.Min(L.From[1], L.To[1]), cut = distal + nc.HandLen, foreLen = ly - cut, ov = cut + nc.Overlap;
                if (elbowLen < 0.5 || foreLen < 0.5) return null;
                var fore = new List<ShapeElement>(); var hand = new List<ShapeElement>();
                // v060-handflicker: the layers cut at one plane (skin, sleeve, cuff, glove) get their caps staggered (CapRanks)
                Dictionary<ShapeElement, int> rc = CapRanks(lo, cut), ro = CapRanks(lo, ov);
                foreach (ShapeElement f in lo)
                {
                    if (IsRigid(f))
                    {
                        ((f.From[1] + f.To[1]) / 2 < cut ? hand : fore).Add(f);   // rigid (rotated) garment part: whole, by its centre
                        continue;
                    }
                    double y0 = f.From[1], y1 = f.To[1];
                    double c0 = Math.Max(y0, cut - (rc.TryGetValue(f, out int kc) ? kc : 0) * nc.CapStep);
                    double c1 = Math.Min(y1, ov + (ro.TryGetValue(f, out int ko) ? ko : 0) * nc.CapStep);
                    if (y1 > cut + 1e-4) fore.Add(y0 >= c0 ? f : Slice(f, c0, y1));
                    if (y0 < ov - 1e-4) hand.Add(y1 <= c1 ? f : Slice(f, y0, c1));
                }
                float[] off = left && nc.HandOffsetL != null ? nc.HandOffsetL : nc.HandOffset;
                if (Diag && side == 0)
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var grp in new[] { ("up", up), ("fore", fore), ("hand", hand) })
                        foreach (ShapeElement e in grp.Item2)
                        {
                            sb.Append(grp.Item1).Append(' ').Append(e.Name).Append(" from ").Append(string.Join(",", e.From)).Append(" to ").Append(string.Join(",", e.To)).Append(" faces ");
                            for (int i = 0; i < 6; i++) { var fc = e.FacesResolved?[i]; if (fc == null) { sb.Append("- "); continue; } TextureAtlasPosition tp = tex[fc.Texture]; sb.Append(fc.Texture).Append(fc.Enabled ? "" : "(off)").Append('@').Append(tp == null ? "null" : tp.atlasTextureId + ":" + tp.x1.ToString("0.000") + "," + tp.y1.ToString("0.000")).Append(' '); }
                            sb.Append(" | ");
                        }
                    capi.Logger.Notification("[ModernArsenal] Native arms diag: {0}", sb.ToString());
                }
                meshes[side] = new[]
                {
                    Tess(capi, shape, up, tex, PieceMat(rig.UpperLen / elbowLen, nc.UpperGirth, sy, ux, uz, left, null)),
                    Tess(capi, shape, fore, tex, PieceMat(rig.ForeLen / foreLen, nc.ForeGirth, ly, lx, lz, left, null)),
                    Tess(capi, shape, hand, tex, PieceMat(nc.HandLenScale, nc.HandGirth, cut, lx, lz, left, off)),
                };
                if (side == 0)
                {
                    // the gore hook's back-of-hand patch on the block hand (right arm; the left is its mirror)
                    double w = Math.Abs(L.To[0] - L.From[0]), t = Math.Abs(L.To[2] - L.From[2]);
                    BackX[0] = (off[0] + 0.15f) / 16f; BackX[1] = (float)(off[0] + nc.HandLenScale * nc.HandLen - 0.15) / 16f;
                    BackZ[0] = (float)(off[2] - nc.HandGirth * w / 2 + 0.1) / 16f; BackZ[1] = (float)(off[2] + nc.HandGirth * w / 2 - 0.1) / 16f;
                    BackY = (float)(off[1] + nc.HandGirth * t / 2 + 0.02) / 16f;
                }
            }
            var refs = new MultiTextureMeshRef[2][];
            for (int side = 0; side < 2; side++)
            {
                refs[side] = new MultiTextureMeshRef[3];
                for (int k = 0; k < 3; k++) if (meshes[side][k] != null) refs[side][k] = capi.Render.UploadMultiTextureMesh(meshes[side][k]);
                if (Diag) capi.Logger.Notification("[ModernArsenal] Native arms diag: side {0} verts {1} / {2} / {3}", side, meshes[side][0]?.VerticesCount ?? -1, meshes[side][1]?.VerticesCount ?? -1, meshes[side][2]?.VerticesCount ?? -1);
            }
            return refs;
        }

        private static ShapeElement FindIn(ShapeElement[] list, string name)
        {
            if (list == null) return null;
            foreach (ShapeElement e in list)
            {
                if (string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) return e;
                ShapeElement c = FindIn(e.Children, name);
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>
        /// Flat (unrotated) copies of a subtree in absolute coordinates of the root's parent frame (the root's own rotation is ignored:
        /// the IK poses the arm). An element with a rotation or scale keeps its subtree whole (a "rigid" deep copy moved by the offset).
        /// </summary>
        private static void Flatten(ShapeElement e, double ox, double oy, double oz, bool root, ShapeElement skip, List<ShapeElement> outList, HashSet<string> drop, Dictionary<string, int> tint)
        {
            if (e == skip || e.From == null || e.To == null || (drop != null && e.Name != null && drop.Contains(e.Name))) return;
            if (!root && (e.RotationX != 0 || e.RotationY != 0 || e.RotationZ != 0 || e.ScaleX != 1 || e.ScaleY != 1 || e.ScaleZ != 1 || e.From[1] > e.To[1]))
            {
                if (!AnyFaces(e)) return;
                ShapeElement c = e.Clone();
                c.From = new[] { e.From[0] + ox, e.From[1] + oy, e.From[2] + oz };
                c.To = new[] { e.To[0] + ox, e.To[1] + oy, e.To[2] + oz };
                double[] ro = e.RotationOrigin ?? new double[3];
                c.RotationOrigin = new[] { ro[0] + ox, ro[1] + oy, ro[2] + oz };
                if (tint != null && e.Name != null && tint.TryGetValue(e.Name, out int col)) c.Color = col;
                outList.Add(c);
                return;
            }
            var f = new ShapeElement
            {
                Name = e.Name,
                From = new[] { e.From[0] + ox, e.From[1] + oy, e.From[2] + oz },
                To = new[] { e.To[0] + ox, e.To[1] + oy, e.To[2] + oz },
                FacesResolved = (ShapeElementFace[])e.FacesResolved?.Clone() ?? new ShapeElementFace[6],
                Shade = e.Shade, GradientShade = e.GradientShade, RenderPass = e.RenderPass, ZOffset = e.ZOffset,
                DisableRandomDrawOffset = e.DisableRandomDrawOffset, Color = e.Color, DamageEffect = e.DamageEffect,
                ClimateColorMap = e.ClimateColorMap, SeasonColorMap = e.SeasonColorMap,
            };
            if (tint != null && e.Name != null && tint.TryGetValue(e.Name, out int tc)) f.Color = tc;
            if (f.HasFaces()) outList.Add(f);
            if (e.Children != null)
                foreach (ShapeElement ch in e.Children) Flatten(ch, ox + e.From[0], oy + e.From[1], oz + e.From[2], false, skip, outList, drop, tint);
        }

        private static bool AnyFaces(ShapeElement e)
        {
            if (e.FacesResolved != null && e.HasFaces()) return true;
            if (e.Children != null) foreach (ShapeElement c in e.Children) if (AnyFaces(c)) return true;
            return false;
        }

        private static bool IsRigid(ShapeElement f) => f.RotationX != 0 || f.RotationY != 0 || f.RotationZ != 0 || f.ScaleX != 1 || f.ScaleY != 1 || f.ScaleZ != 1 || f.From[1] > f.To[1];

        /// <summary>
        /// v060-handflicker: the flat elements a cut at height <paramref name="plane"/> slices (they reach past it on both sides) -> their rank
        /// by cross section (smallest first, then list order). A slice keeps the element's own up / down face as its cap, so before this every
        /// layer (skin, sleeve, cuff, glove) put a cap in the SAME plane and they z-fought (flickered) where the cap shows: under the wrist
        /// (the hand piece's proximal caps below the forearm) and on the back / thumb side (the forearm's distal caps beside the hand). Each
        /// rank moves the cap <see cref="NativeArmsConfig.CapStep"/> further out of its piece, so a bigger shell's cap covers the smaller
        /// ones like closed nested boxes. Twin: capRanks in tools/shapepreview/native-arms.js; check: tools/shapepreview/arms-zfight.js.
        /// </summary>
        private static Dictionary<ShapeElement, int> CapRanks(List<ShapeElement> els, double plane)
        {
            var idx = new List<int>();
            for (int i = 0; i < els.Count; i++)
            {
                ShapeElement f = els[i];
                if (!IsRigid(f) && f.From[1] < plane - 1e-4 && f.To[1] > plane + 1e-4) idx.Add(i);
            }
            double Area(ShapeElement f) => Math.Abs((f.To[0] - f.From[0]) * (f.To[2] - f.From[2]));
            idx.Sort((a, b) => { int c = Area(els[a]).CompareTo(Area(els[b])); return c != 0 ? c : a.CompareTo(b); });
            var r = new Dictionary<ShapeElement, int>();
            for (int k = 0; k < idx.Count; k++) r[els[idx[k]]] = k;
            return r;
        }

        // side faces (N, E, S, W): the uv entries that run along the element's Y axis (bottom, top) for uv rotation 0 / 90 / 180 / 270
        // (ShapeTesselator + CubeMeshUtil.CubeUvCoords: rotation 0 maps v from uv[3] at the bottom to uv[1] at the top)
        private static readonly int[][] YUv = { new[] { 3, 1 }, new[] { 2, 0 }, new[] { 1, 3 }, new[] { 0, 2 } };

        /// <summary>The part of a flat element between heights lo..hi (absolute y): side-face uvs cut to match; the caps keep the original up / down faces.</summary>
        private static ShapeElement Slice(ShapeElement f, double lo, double hi)
        {
            double y0 = f.From[1], h = f.To[1] - y0;
            float a = (float)((lo - y0) / h), b = (float)((hi - y0) / h);
            var n = new ShapeElement
            {
                Name = f.Name, From = new[] { f.From[0], lo, f.From[2] }, To = new[] { f.To[0], hi, f.To[2] },
                FacesResolved = (ShapeElementFace[])f.FacesResolved.Clone(),
                Shade = f.Shade, GradientShade = f.GradientShade, RenderPass = f.RenderPass, ZOffset = f.ZOffset,
                DisableRandomDrawOffset = f.DisableRandomDrawOffset, Color = f.Color, DamageEffect = f.DamageEffect,
                ClimateColorMap = f.ClimateColorMap, SeasonColorMap = f.SeasonColorMap,
            };
            for (int i = 0; i < 4; i++)
            {
                ShapeElementFace fc = f.FacesResolved[i];
                if (fc?.Uv == null || fc.Uv.Length != 4) continue;
                int r = (((int)Math.Round(fc.Rotation / 90f)) % 4 + 4) % 4;
                int bi = YUv[r][0], ti = YUv[r][1];
                float ub = fc.Uv[bi], ut = fc.Uv[ti];
                var uv = (float[])fc.Uv.Clone();
                uv[bi] = ub + (ut - ub) * a;
                uv[ti] = ub + (ut - ub) * b;
                n.FacesResolved[i] = new ShapeElementFace
                {
                    Texture = fc.Texture, Uv = uv, Rotation = fc.Rotation, Glow = fc.Glow, Enabled = fc.Enabled,
                    ReflectiveMode = fc.ReflectiveMode, WindMode = fc.WindMode, WindData = fc.WindData,
                };
            }
            return n;
        }

        /// <summary>Column-major matrix from seraph coordinates (blocks = units / 16) to bone-local mesh units: X distal (= -Y), Y dorsal
        /// (-Z on the right arm, +Z on the mirrored left), mesh Z = thumb side negative (seraph -X = forward); centred on the box axis.</summary>
        private static float[] PieceMat(double ls, double g, double py, double cx, double cz, bool left, float[] off)
        {
            float s = left ? 1f : -1f, L = (float)ls, G = (float)g;
            float ox = off?[0] ?? 0f, oy = off?[1] ?? 0f, oz = off?[2] ?? 0f;
            return new float[]
            {
                0, 0, G, 0,
                -L, 0, 0, 0,
                0, s * G, 0, 0,
                (float)(L * py / 16) + ox / 16f, (float)(-s * G * cz / 16) + oy / 16f, (float)(-G * cx / 16) + oz / 16f, 1,
            };
        }

        private static MeshData Tess(ICoreClientAPI capi, Shape src, List<ShapeElement> els, ITexPositionSource tex, float[] mat)
        {
            if (els.Count == 0) return null;
            var sh = new Shape { Elements = els.ToArray(), Textures = src.Textures, TextureSizes = src.TextureSizes ?? new Dictionary<string, int[]>(), TextureWidth = src.TextureWidth, TextureHeight = src.TextureHeight };
            capi.Tesselator.TesselateShape(LogType, sh, out MeshData md, tex, null, 0, 0, 0, null, null);
            if (md == null || md.VerticesCount == 0) return null;
            md.MatrixTransform(mat);
            return md;
        }
    }
}
