using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>
    /// Steel plate target: a static stand (the block shape) plus a plate drawn by <see cref="SteelPlateRenderer"/>. The collision
    /// and selection boxes come from the JSON (stand rail, two posts, plate = 4 boxes); when the plate is knocked down the plate
    /// box is dropped. Right-click stands the plate up again and repaints it.
    /// </summary>
    public class MABlockSteelTarget : Block
    {
        private Cuboidf[] downCollision, downSelection;

        private static bool IsDown(IBlockAccessor ba, BlockPos pos) => ba.GetBlockEntity(pos) is MABESteelTarget be && be.DownDir != 0;

        public override Cuboidf[] GetCollisionBoxes(IBlockAccessor blockAccessor, BlockPos pos)
        {
            Cuboidf[] all = base.GetCollisionBoxes(blockAccessor, pos);
            if (all != null && all.Length >= 4 && IsDown(blockAccessor, pos)) return downCollision ??= Take3(all);
            return all;
        }

        public override Cuboidf[] GetSelectionBoxes(IBlockAccessor blockAccessor, BlockPos pos)
        {
            Cuboidf[] all = base.GetSelectionBoxes(blockAccessor, pos);
            if (all != null && all.Length >= 4 && IsDown(blockAccessor, pos)) return downSelection ??= Take3(all);
            return all;
        }

        private static Cuboidf[] Take3(Cuboidf[] all) { var r = new Cuboidf[3]; Array.Copy(all, r, 3); return r; }

        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            if (blockSel == null) return false;
            if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is MABESteelTarget be)
            {
                if (world.Side == EnumAppSide.Server && world.Claims.TestAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return true;
                be.Reset();
                return true;
            }
            return base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        {
            var own = new[] { new WorldInteraction { ActionLangCode = "modernarsenal:target-help-reset", MouseButton = EnumMouseButton.Right } };
            return own.Append(base.GetPlacedBlockInteractionHelp(world, selection, forPlayer) ?? Array.Empty<WorldInteraction>());
        }
    }

    /// <summary>Gel and melon targets: plain blocks, the work is done by <see cref="MABEFruitTarget"/>.</summary>
    public class MABlockFruitTarget : Block
    {
    }
}
