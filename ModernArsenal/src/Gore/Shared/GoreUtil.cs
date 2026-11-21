using System;
using System.Collections.Generic;
using Vintagestory.API.Common;

namespace ModernArsenal.Gore.Shared
{
    /// <summary>
    /// FROZEN CONTRACT. Deterministic, allocation-free RNG (xorshift32) for seeded FX: every client given the same seed makes the
    /// same choices. Never use it for gameplay decisions (the server uses world.Rand for those).
    /// </summary>
    public struct GoreRng
    {
        private uint s;

        public GoreRng(int seed) { s = (uint)seed * 2654435761u ^ 0x9E3779B9u; if (s == 0) s = 1; }

        public uint NextUInt() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
        /// <summary>[0, 1)</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);
        /// <summary>[-1, 1)</summary>
        public float NextSigned() => NextFloat() * 2f - 1f;
        public int Next(int maxExclusive) => maxExclusive <= 0 ? 0 : (int)(NextUInt() % (uint)maxExclusive);
        public float Range(float min, float max) => min + (max - min) * NextFloat();

        /// <summary>Combines a packet seed with a sub-index (pellet, entity) into a new seed.</summary>
        public static int Mix(int seed, int index) => unchecked((int)(((uint)seed ^ ((uint)index * 0x85EBCA6Bu)) * 0xC2B2AE35u));
    }

    /// <summary>One cell of the decal atlas, in UV units (0..1).</summary>
    public struct DecalCell
    {
        public float U0, V0, U1, V1;
    }

    /// <summary>
    /// FROZEN CONTRACT (schema of config/gore/decalatlas.json, written by W4's tools/gore/gen-decals.js next to
    /// textures/gore/decalatlas.png). { "width": 1024, "height": 1024, "sets": { "splat-blood": [[x, y, w, h], ...], ... } }
    /// Cells are in pixels with a transparent gutter of at least 4 px around each cell (mipmaps must not bleed).
    /// </summary>
    public class DecalAtlasIndex
    {
        public int Width = 1024;
        public int Height = 1024;
        public Dictionary<string, int[][]> Sets = new Dictionary<string, int[][]>(StringComparer.OrdinalIgnoreCase);

        public static DecalAtlasIndex Load(ICoreAPI api)
        {
            try
            {
                IAsset a = api.Assets.TryGet(new AssetLocation(ArsenalIdsShim.ModId, GoreIds.DecalAtlasIndex));
                DecalAtlasIndex idx = a?.ToObject<DecalAtlasIndex>();
                if (idx?.Sets != null)
                {
                    var ci = new Dictionary<string, int[][]>(idx.Sets, StringComparer.OrdinalIgnoreCase);
                    idx.Sets = ci;
                    return idx;
                }
            }
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] {0} could not be loaded: {1}", GoreIds.DecalAtlasIndex, e.Message); }
            return new DecalAtlasIndex();
        }

        public int VariantCount(string set) => set != null && Sets.TryGetValue(set, out int[][] cells) && cells != null ? cells.Length : 0;

        /// <summary>UV rect of a set variant (wraps the index). False when the set is unknown.</summary>
        public bool TryGet(string set, int variant, out DecalCell cell)
        {
            cell = default;
            if (set == null || !Sets.TryGetValue(set, out int[][] cells) || cells == null || cells.Length == 0) return false;
            int[] r = cells[((variant % cells.Length) + cells.Length) % cells.Length];
            if (r == null || r.Length < 4 || Width <= 0 || Height <= 0) return false;
            cell.U0 = r[0] / (float)Width;
            cell.V0 = r[1] / (float)Height;
            cell.U1 = (r[0] + r[2]) / (float)Width;
            cell.V1 = (r[1] + r[3]) / (float)Height;
            return true;
        }
    }
}
