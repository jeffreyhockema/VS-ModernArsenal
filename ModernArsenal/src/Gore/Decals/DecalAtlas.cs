using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// The decal atlas: W4's textures/gore/decalatlas.png + config/gore/decalatlas.json, uploaded with mipmaps and linear
    /// magnification (GetOrLoadTexture would give neither). When W4's files are missing a small procedural placeholder atlas is
    /// built in memory (one soft cell per contract set) so the renderer still works. Nothing ever goes under textures/decal/
    /// (vanilla packs that folder of every domain into its crack atlas).
    /// </summary>
    public sealed class DecalAtlas : IDisposable
    {
        private readonly ICoreClientAPI capi;
        private LoadedTexture tex;
        public DecalAtlasIndex Index { get; private set; } = new DecalAtlasIndex();
        public int TextureId => tex?.TextureId ?? 0;
        public bool IsPlaceholder { get; private set; }
        /// <summary>Load() ran (successfully or with the placeholder); it is not retried every frame.</summary>
        public bool Loaded { get; private set; }

        public DecalAtlas(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        public void Load()
        {
            Loaded = true;
            tex?.Dispose();
            tex = new LoadedTexture(capi);
            IsPlaceholder = false;
            try
            {
                Index = DecalAtlasIndex.Load(capi);
                IAsset a = capi.Assets.TryGet(new AssetLocation(ArsenalIds.ModId, GoreIds.DecalAtlasTexture));
                if (a?.Data != null && Index.Sets.Count > 0)
                {
                    BitmapExternal bmp = capi.Render.BitmapCreateFromPng(a.Data);
                    try
                    {
                        capi.Render.LoadTexture(bmp, ref tex, true, 1, true);
                        if (bmp.Width > 0 && bmp.Height > 0 && (bmp.Width != Index.Width || bmp.Height != Index.Height))
                            SafeRun.Warn(capi.Logger, "gore-decal-atlas-size", string.Format("Decal atlas is {0}x{1} but its index says {2}x{3}; using the index", bmp.Width, bmp.Height, Index.Width, Index.Height));
                    }
                    finally { bmp.Dispose(); }
                    if (tex.TextureId != 0) return;
                }
                capi.Logger.Notification("[ModernArsenal] Decal atlas {0} not found; using a procedural placeholder.", GoreIds.DecalAtlasTexture);
            }
            catch (Exception e)
            {
                SafeRun.Warn(capi.Logger, "gore-decal-atlas", "Decal atlas could not be loaded (placeholder used)", e);
            }
            BuildPlaceholder();
        }

        /// <summary>UV rect of a set variant, inset by half a texel (no gutter sampling when magnified).</summary>
        public bool TryGet(string set, int variant, out DecalCell cell)
        {
            if (!Index.TryGet(set, variant, out cell)) return false;
            float hx = 0.5f / Math.Max(1, Index.Width), hy = 0.5f / Math.Max(1, Index.Height);
            cell.U0 += hx; cell.U1 -= hx; cell.V0 += hy; cell.V1 -= hy;
            return true;
        }

        public int VariantCount(string set) => Index.VariantCount(set);

        // ---------------------------------------------------------------- placeholder

        private static readonly string[] PlaceholderSets =
        {
            "splat-blood", "splat-ichor", "splat-oil", "splat-juice", "splat-gel", "drip-blood", "drip-ichor", "drip-oil",
            "smear-blood", "smear-ichor", "smear-oil", "pool-blood", "pool-ichor", "pool-oil", "wound-flesh", "wound-ichor",
            "wound-metal", "stump-flesh", "stump-ichor", "stump-metal", "graze-flesh", "hole-stone", "hole-wood", "hole-dirt",
            "hole-metal", "hole-glass", "hole-snow", "hole-ice", "hole-cloth", "hole-gel", "hole-melon", "lead-splash", "scorch",
        };

        private void BuildPlaceholder()
        {
            IsPlaceholder = true;
            const int cell = 64, grid = 8, size = cell * grid;
            var px = new int[size * size];
            var idx = new DecalAtlasIndex { Width = size, Height = size, Sets = new Dictionary<string, int[][]>(StringComparer.OrdinalIgnoreCase) };
            for (int i = 0; i < PlaceholderSets.Length && i < grid * grid; i++)
            {
                string set = PlaceholderSets[i];
                int cx = (i % grid) * cell, cy = (i / grid) * cell;
                Colour(set, out int r, out int g, out int b, out bool hole);
                var rng = new GoreRng(i * 7919 + 13);
                float[] lobes = new float[8];
                for (int k = 0; k < lobes.Length; k++) lobes[k] = rng.Range(0.75f, 1.1f);
                for (int y = 0; y < cell; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        float dx = (x + 0.5f) / cell * 2f - 1f, dy = (y + 0.5f) / cell * 2f - 1f;
                        float d = (float)Math.Sqrt(dx * dx + dy * dy);
                        float ang = (float)Math.Atan2(dy, dx) / (float)(Math.PI * 2) * lobes.Length;
                        int l0 = ((int)Math.Floor(ang) % lobes.Length + lobes.Length) % lobes.Length;
                        float f = ang - (float)Math.Floor(ang);
                        float rad = (hole ? 0.55f : 0.8f) * (lobes[l0] * (1 - f) + lobes[(l0 + 1) % lobes.Length] * f);
                        float alpha = Clamp01((rad - d) / 0.12f);
                        if (x < 4 || y < 4 || x >= cell - 4 || y >= cell - 4) alpha = 0f;   // gutter
                        int rr = r, gg = g, bb = b;
                        if (hole)
                        {
                            float core = Clamp01((0.22f - d) / 0.06f);
                            rr = (int)(r * (1 - core) + 12 * core); gg = (int)(g * (1 - core) + 10 * core); bb = (int)(b * (1 - core) + 9 * core);
                            alpha = Math.Max(alpha * 0.75f, core);
                        }
                        // straight alpha with the colour bled into transparent texels (mipmaps stay clean)
                        px[(cy + y) * size + cx + x] = rr | (gg << 8) | (bb << 16) | ((int)(alpha * 255) << 24);
                    }
                idx.Sets[set] = new[] { new[] { cx + 4, cy + 4, cell - 8, cell - 8 } };
            }
            tex.Width = size;
            tex.Height = size;
            capi.Render.LoadOrUpdateTextureFromRgba(px, true, 1, ref tex);
            Index = idx;
        }

        private static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;

        private static void Colour(string set, out int r, out int g, out int b, out bool hole)
        {
            hole = set.StartsWith("hole-", StringComparison.Ordinal) || set == "lead-splash";
            if (set.Contains("blood") || set.Contains("flesh")) { r = 120; g = 10; b = 12; }
            else if (set.Contains("ichor")) { r = 40; g = 24; b = 60; }
            else if (set.Contains("oil") || set.Contains("metal") && !hole) { r = 24; g = 21; b = 16; }
            else if (set.Contains("juice") || set.Contains("melon")) { r = 190; g = 40; b = 55; }
            else if (set.Contains("gel")) { r = 230; g = 215; b = 170; }
            else if (set == "scorch") { r = 16; g = 14; b = 12; }
            else if (set.Contains("glass") || set.Contains("ice") || set.Contains("snow")) { r = 210; g = 225; b = 235; }
            else if (set.Contains("wood")) { r = 120; g = 90; b = 55; }
            else if (set.Contains("dirt")) { r = 70; g = 52; b = 36; }
            else { r = 90; g = 88; b = 85; }
        }

        public void Dispose()
        {
            tex?.Dispose();
            tex = null;
        }
    }
}
