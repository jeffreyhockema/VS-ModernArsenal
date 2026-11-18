using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// ITexPositionSource wrapper: shape texture codes listed in the map resolve to camo texture positions (in the SAME atlas as the
    /// wrapped source), every other code falls through to the wrapped source. Reusable for any item/block tesselation
    /// (see <see cref="CamoUtil.WrapTextureSource(ICoreClientAPI, ItemStack, ITexPositionSource)"/>).
    /// </summary>
    public sealed class CamoTextureSource : ITexPositionSource
    {
        private readonly ITexPositionSource inner;
        private readonly Dictionary<string, TextureAtlasPosition> map;

        public CamoTextureSource(ITexPositionSource inner, Dictionary<string, TextureAtlasPosition> map)
        {
            this.inner = inner;
            this.map = map;
        }

        public TextureAtlasPosition this[string textureCode]
        {
            get
            {
                if (map != null && textureCode != null && map.TryGetValue(textureCode, out TextureAtlasPosition pos) && pos != null) return pos;
                return inner[textureCode];
            }
        }

        public Size2i AtlasSize => inner.AtlasSize;
    }

    /// <summary>
    /// Item textures resolved into the BLOCK atlas (what terrain meshes of block entities must use), the same way vanilla
    /// BlockEntityDisplay does it: item texture code -> baked texture name -> block atlas position (inserted on first use).
    /// </summary>
    public sealed class BlockAtlasItemSource : ITexPositionSource
    {
        private readonly ICoreClientAPI capi;
        private readonly Item item;

        public BlockAtlasItemSource(ICoreClientAPI capi, Item item)
        {
            this.capi = capi;
            this.item = item;
        }

        public TextureAtlasPosition this[string textureCode]
        {
            get
            {
                AssetLocation loc = null;
                if (item.Textures != null && item.Textures.TryGetValue(textureCode, out CompositeTexture ct))
                    loc = ct.Baked?.BakedName ?? ct.Base;
                if (loc == null && item.Textures != null && item.Textures.TryGetValue("all", out CompositeTexture all))
                    loc = all.Baked?.BakedName ?? all.Base;
                if (loc == null) loc = new AssetLocation(textureCode);
                TextureAtlasPosition pos = capi.BlockTextureAtlas[loc];
                if (pos == null && !capi.BlockTextureAtlas.GetOrInsertTexture(loc, out _, out pos)) return capi.BlockTextureAtlas.UnknownTexturePosition;
                return pos;
            }
        }

        public Size2i AtlasSize => capi.BlockTextureAtlas.Size;
    }
}
