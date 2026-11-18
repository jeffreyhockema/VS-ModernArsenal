using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Util;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Gunsmith bench: oriented by the "side" variant (front faces the player), right-click opens the GUI.</summary>
    public class MABlockGunsmithBench : Block
    {
        public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
        {
            if (byPlayer != null && Variant.ContainsKey("side"))
            {
                BlockFacing[] horVer = SuggestedHVOrientation(byPlayer, blockSel);
                Block oriented = world.BlockAccessor.GetBlock(CodeWithVariant("side", horVer[0].Opposite.Code));
                if (oriented != null && oriented.Id != 0)
                {
                    if (!oriented.CanPlaceBlock(world, byPlayer, blockSel, ref failureCode)) return false;
                    oriented.DoPlaceBlock(world, byPlayer, blockSel, itemstack);
                    return true;
                }
            }
            return base.TryPlaceBlock(world, byPlayer, itemstack, blockSel, ref failureCode);
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        {
            var own = new[]
            {
                new WorldInteraction { ActionLangCode = "modernarsenal:bench-help-open", MouseButton = EnumMouseButton.Right },
                new WorldInteraction { ActionLangCode = "modernarsenal:bench-help-open-armed", MouseButton = EnumMouseButton.Right, HotKeyCode = "shift" }
            };
            return own.Append(base.GetPlacedBlockInteractionHelp(world, selection, forPlayer) ?? System.Array.Empty<WorldInteraction>());
        }

        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            if (blockSel == null) return false;
            if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is MABEGunsmithBench be)
            {
                return be.OnPlayerRightClick(byPlayer, blockSel);
            }
            return base.OnBlockInteractStart(world, byPlayer, blockSel);
        }
    }
}
