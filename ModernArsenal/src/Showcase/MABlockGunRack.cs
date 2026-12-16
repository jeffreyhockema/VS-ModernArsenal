using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace ModernArsenal.Showcase
{
    /// <summary>
    /// Wall-mounted gun rack (4 slots: up to 3 long guns or 4 pistols). Placement/orientation: vanilla HorizontalAttachable behavior
    /// (variant "side" = the wall it hangs on, like the vanilla tool rack). One selection box per slot; the slot comes from
    /// <c>blockSel.SelectionBoxIndex</c>.
    /// </summary>
    public class MABlockGunRack : Block
    {
        private Cuboidf[] slotBoxes;

        public override Cuboidf[] GetSelectionBoxes(IBlockAccessor blockAccessor, BlockPos pos)
        {
            // v060-fix2-rack: on the client the rows follow the arranged guns (the server keeps the nominal rows; it takes the box index
            // from the client and falls back to the next free / filled slot)
            if (blockAccessor?.GetBlockEntity(pos) is MABEGunRack be && be.SelectionBoxes != null) return be.SelectionBoxes;
            return slotBoxes ??= RackLayout.SelectionBoxes(Shape?.rotateY ?? 0f);
        }

        public override Cuboidf[] GetCollisionBoxes(IBlockAccessor blockAccessor, BlockPos pos) => System.Array.Empty<Cuboidf>();

        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            if (blockSel == null) return false;
            if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is MABEGunRack be) return be.OnInteract(byPlayer, blockSel.SelectionBoxIndex);
            return base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        {
            var own = new[]
            {
                new WorldInteraction { ActionLangCode = "modernarsenal:rack-help-put", MouseButton = EnumMouseButton.Right },
                new WorldInteraction { ActionLangCode = "modernarsenal:rack-help-take", MouseButton = EnumMouseButton.Right, HotKeyCode = "sneak" },
            };
            return own.Append(base.GetPlacedBlockInteractionHelp(world, selection, forPlayer) ?? System.Array.Empty<WorldInteraction>());
        }
    }
}
