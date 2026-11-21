using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>What the arms wear: long sleeves or bare forearms, and the tints (linear 0..1 RGB).</summary>
    public struct ArmsOutfit
    {
        public bool Bare;
        public float SleeveR, SleeveG, SleeveB, SkinR, SkinG, SkinB;

        /// <summary>Quantized key for the mesh cache (an outfit change rebuilds the meshes once).</summary>
        public int Key()
        {
            int q(float v) => (int)Math.Round(GameMath.Clamp(v, 0f, 1f) * 31f);
            return (Bare ? 1 : 0) | q(SleeveR) << 1 | q(SleeveG) << 6 | q(SleeveB) << 11 | q(SkinR) << 16 | q(SkinG) << 21 | q(SkinB) << 26;
        }
    }

    /// <summary>
    /// GPU meshes of the arm rig: one mesh per bone (bone-local, mesh units), the outfit tint baked into the vertex colours
    /// (the standard shader multiplies them), cached per outfit key. Textures go into the entity atlas on first use.
    /// Client render thread only; disposed with the gun view-model meshes (LeaveWorld / ReloadShapes / ReloadTextures / dispose).
    /// </summary>
    public static class ArmsMeshes
    {
        private static readonly Dictionary<int, MultiTextureMeshRef[]> cache = new Dictionary<int, MultiTextureMeshRef[]>();
        private static Shape shape;
        private static bool failed;

        public static MultiTextureMeshRef[] Get(ICoreClientAPI capi, ArmsRig rig, in ArmsOutfit outfit)
        {
            if (failed || rig == null) return null;
            int key = outfit.Key();
            if (cache.TryGetValue(key, out MultiTextureMeshRef[] refs)) return refs;
            try { refs = Build(capi, rig, outfit); }
            catch (Exception e)
            {
                capi.Logger.Warning("[ModernArsenal] First-person arms mesh build failed, arms disabled: {0}", e.Message);
                failed = true;
                return null;
            }
            if (cache.Count > 8) Dispose();   // outfits change rarely; keep the cache small
            cache[key] = refs;
            return refs;
        }

        public static void Dispose()
        {
            foreach (var refs in cache.Values) foreach (var r in refs) r?.Dispose();
            cache.Clear();
            shape = null;
            failed = false;
        }

        private sealed class TexSource : ITexPositionSource
        {
            private readonly ICoreClientAPI capi;
            private readonly Shape sh;
            public TexSource(ICoreClientAPI capi, Shape sh) { this.capi = capi; this.sh = sh; }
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

        private static MultiTextureMeshRef[] Build(ICoreClientAPI capi, ArmsRig rig, in ArmsOutfit o)
        {
            shape ??= Shape.TryGet(capi, rig.ShapeLoc) ?? throw new Exception("shape " + rig.ShapeLoc + " not found");
            var src = new TexSource(capi, shape);
            string variant = o.Bare ? "bare" : "sleeve";
            var boneMesh = new MeshData[rig.BoneCount];
            // group elements by (bone, layout, tint) -> one tesselation each
            var groups = new Dictionary<string, List<ArmsRig.Elem>>();
            foreach (ArmsRig.Elem e in rig.Elements)
            {
                if (e.Variant != "all" && e.Variant != variant) continue;
                string gk = e.Bone + "|" + e.Layout[0] + "," + e.Layout[1] + "," + e.Layout[2] + "|" + e.Tint;
                if (!groups.TryGetValue(gk, out var list)) groups[gk] = list = new List<ArmsRig.Elem>();
                list.Add(e);
            }
            foreach (var list in groups.Values)
            {
                ArmsRig.Elem e0 = list[0];
                var names = new string[list.Count];
                for (int i = 0; i < names.Length; i++) names[i] = list[i].Name;
                capi.Tesselator.TesselateShape("modernarsenal-fparms", shape, out MeshData md, src, null, 0, 0, 0, null, names);
                if (md == null || md.VerticesCount == 0) continue;
                md.Translate(-e0.Layout[0] / 16f, -e0.Layout[1] / 16f, -e0.Layout[2] / 16f);
                float r = 1, g = 1, b = 1;
                switch (e0.Tint)
                {
                    case "sleeve": r = o.SleeveR; g = o.SleeveG; b = o.SleeveB; break;
                    case "cuff": r = o.SleeveR * 0.78f; g = o.SleeveG * 0.78f; b = o.SleeveB * 0.78f; break;
                    case "skin": r = o.SkinR; g = o.SkinG; b = o.SkinB; break;
                }
                if (md.Rgba != null && (r != 1 || g != 1 || b != 1))
                {
                    byte br = (byte)GameMath.Clamp((int)(r * 255), 0, 255), bg = (byte)GameMath.Clamp((int)(g * 255), 0, 255), bb = (byte)GameMath.Clamp((int)(b * 255), 0, 255);
                    for (int v = 0; v < md.VerticesCount; v++) { md.Rgba[v * 4] = br; md.Rgba[v * 4 + 1] = bg; md.Rgba[v * 4 + 2] = bb; }
                }
                if (boneMesh[e0.Bone] == null) boneMesh[e0.Bone] = md;
                else boneMesh[e0.Bone].AddMeshData(md);
            }
            var refs = new MultiTextureMeshRef[rig.BoneCount];
            for (int i = 0; i < refs.Length; i++) if (boneMesh[i] != null) refs[i] = capi.Render.UploadMultiTextureMesh(boneMesh[i]);
            return refs;
        }
    }

    /// <summary>
    /// Reads what the local player wears to dress the first-person arms: the worn upper-body clothing (over-garment first)
    /// decides long sleeves vs bare forearms and the sleeve tint (average colour of the garment texture, cached per item code);
    /// the character's skin colour comes from the vanilla character customisation (skinConfig.appliedParts.baseskin).
    /// Polled about once a second; nothing worn = a neutral field-jacket sleeve (viewmodel.json arms.outfit).
    /// </summary>
    public sealed class OutfitSampler
    {
        private readonly ICoreClientAPI capi;
        private readonly Dictionary<string, float[]> colourCache = new Dictionary<string, float[]>();
        private double nextPoll;
        private int lastOver = -2, lastUpper = -2;
        private string lastSkin;
        public ArmsOutfit Current;
        private bool have;

        public OutfitSampler(ICoreClientAPI capi) { this.capi = capi; }

        public ArmsOutfit Get(VmArmsConfig cfg, double now)
        {
            if (have && now < nextPoll) return Current;
            nextPoll = now + 1.0;
            try { Poll(cfg); }
            catch (Exception e) { Shared.SafeRun.Warn(capi.Logger, "client.arms.outfit", "Reading the worn clothing for the first-person arms failed", e); }
            if (!have) { Fallback(cfg, ref Current); have = true; }
            return Current;
        }

        private static void Fallback(VmArmsConfig cfg, ref ArmsOutfit o)
        {
            o.Bare = false;
            o.SleeveR = cfg.OutfitSleeve[0]; o.SleeveG = cfg.OutfitSleeve[1]; o.SleeveB = cfg.OutfitSleeve[2];
            o.SkinR = cfg.OutfitSkin[0]; o.SkinG = cfg.OutfitSkin[1]; o.SkinB = cfg.OutfitSkin[2];
        }

        private void Poll(VmArmsConfig cfg)
        {
            IPlayer plr = capi.World?.Player;
            if (plr?.Entity == null) return;
            IInventory inv = plr.InventoryManager?.GetOwnInventory(GlobalConstants.characterInvClassName);
            ItemStack over = Slot(inv, (int)EnumCharacterDressType.UpperBodyOver), upper = Slot(inv, (int)EnumCharacterDressType.UpperBody);
            string skin = plr.Entity.WatchedAttributes?.GetTreeAttribute("skinConfig")?.GetTreeAttribute("appliedParts")?.GetString("baseskin");
            int ov = over?.Collectible?.Id ?? -1, up = upper?.Collectible?.Id ?? -1;
            if (have && ov == lastOver && up == lastUpper && skin == lastSkin) return;
            lastOver = ov; lastUpper = up; lastSkin = skin;

            var o = new ArmsOutfit();
            Fallback(cfg, ref o);
            int overSl = Sleeves(over), upperSl = Sleeves(upper);   // 2 long, 1 short, 0 none
            ItemStack wear = overSl == 2 ? over : upperSl == 2 ? upper : overSl == 1 ? over : upperSl == 1 ? upper : null;
            if (wear != null)
            {
                o.Bare = Sleeves(wear) == 1;
                float[] c = Colour(wear.Collectible);
                if (c != null)
                {
                    // the sleeve texture is a light grey (~0.8); scale so the result shows the garment's own colour
                    o.SleeveR = GameMath.Clamp(c[0] / 0.8f, 0.1f, 1f); o.SleeveG = GameMath.Clamp(c[1] / 0.8f, 0.1f, 1f); o.SleeveB = GameMath.Clamp(c[2] / 0.8f, 0.1f, 1f);
                    ClampSleeve(ref o, cfg);
                }
            }
            else if (upper != null || over != null) o.Bare = true;   // sleeveless garment only
            if (skin != null)
            {
                float[] c = TextureColour("game:textures/entity/humanoid/seraphskinparts/body/" + skin + ".png");
                if (c != null) { o.SkinR = GameMath.Clamp(c[0] / 0.87f, 0.15f, 1f); o.SkinG = GameMath.Clamp(c[1] / 0.87f, 0.15f, 1f); o.SkinB = GameMath.Clamp(c[2] / 0.87f, 0.15f, 1f); }
            }
            ClampSkin(ref o);
            Current = o;
            have = true;
        }

        /// <summary>
        /// Keeps the sleeve readable: a white / very light garment (the default new character's shirt) tinted the grey sleeve texture
        /// to a blank near-white. Cap the luminance and pull light colours towards the neutral field-jacket cloth.
        /// </summary>
        private static void ClampSleeve(ref ArmsOutfit o, VmArmsConfig cfg)
        {
            const float MaxLum = 0.56f;
            float lum = 0.3f * o.SleeveR + 0.59f * o.SleeveG + 0.11f * o.SleeveB;
            if (lum <= MaxLum) return;
            float k = MaxLum / lum;
            float w = GameMath.Clamp((lum - MaxLum) / 0.4f, 0f, 0.65f);   // the lighter the garment, the more neutral cloth
            o.SleeveR = o.SleeveR * k * (1 - w) + cfg.OutfitSleeve[0] * w;
            o.SleeveG = o.SleeveG * k * (1 - w) + cfg.OutfitSleeve[1] * w;
            o.SleeveB = o.SleeveB * k * (1 - w) + cfg.OutfitSleeve[2] * w;
        }

        /// <summary>Pale skins read as a blank grey-white forearm under the glove: cap the luminance and keep a warm skin hue.</summary>
        private static void ClampSkin(ref ArmsOutfit o)
        {
            const float MaxLum = 0.72f;
            float lum = 0.3f * o.SkinR + 0.59f * o.SkinG + 0.11f * o.SkinB;
            if (lum > MaxLum) { float k = MaxLum / lum; o.SkinR *= k; o.SkinG *= k; o.SkinB *= k; }
            o.SkinG = Math.Min(o.SkinG, o.SkinR * 0.88f);
            o.SkinB = Math.Min(o.SkinB, o.SkinR * 0.74f);
        }

        private static ItemStack Slot(IInventory inv, int i) => inv != null && i >= 0 && i < inv.Count ? inv[i]?.Itemstack : null;

        /// <summary>2 = long sleeves, 1 = short sleeves / sleeveless, 0 = no sleeves at all (apron) or nothing.</summary>
        private static int Sleeves(ItemStack s)
        {
            if (s?.Collectible == null) return 0;
            string shape = (s.Item?.Shape?.Base?.Path ?? "").ToLowerInvariant();
            string code = s.Collectible.Code?.Path ?? "";
            if (code.Contains("sleeveless") || shape.Contains("sleeveless")) return 1;
            if (shape.Contains("shortsleeve")) return 1;
            if (shape.Contains("longsleeve") || shape.Contains("sleeve")) return 2;
            if (shape.Contains("apron")) return 0;
            return 2;   // unknown modded garment: assume sleeves
        }

        private float[] Colour(CollectibleObject c)
        {
            string key = c.Code?.ToString() ?? "?";
            if (colourCache.TryGetValue(key, out float[] col)) return col;
            col = null;
            if (c is Item it && it.Textures != null)
                foreach (var kv in it.Textures)
                {
                    if (kv.Key == "seraph" || kv.Value?.Base == null) continue;
                    AssetLocation b = kv.Value.Base;
                    col = TextureColour(b.Domain + ":textures/" + b.Path + ".png");
                    if (col != null) break;
                }
            colourCache[key] = col;
            return col;
        }

        /// <summary>Average colour of the opaque pixels of a texture asset (linear-ish 0..1), or null.</summary>
        private float[] TextureColour(string path)
        {
            if (colourCache.TryGetValue(path, out float[] col)) return col;
            col = null;
            IAsset a = capi.Assets.TryGet(new AssetLocation(path));
            if (a?.Data != null)
            {
                IBitmap bmp = capi.Render.BitmapCreateFromPng(a.Data);
                if (bmp != null)
                {
                    double r = 0, g = 0, b = 0; int n = 0;
                    int[] px = bmp.Pixels;
                    for (int i = 0; i < px.Length; i++)
                    {
                        uint p = (uint)px[i];
                        if ((p >> 24) < 128) continue;   // ARGB
                        r += (p >> 16) & 255; g += (p >> 8) & 255; b += p & 255; n++;
                    }
                    if (n > 0) col = new[] { (float)(r / n / 255.0), (float)(g / n / 255.0), (float)(b / n / 255.0) };
                    (bmp as IDisposable)?.Dispose();
                }
            }
            colourCache[path] = col;
            return col;
        }
    }
}
