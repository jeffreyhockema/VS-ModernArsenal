using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace ModernArsenal.Tripod
{
    /// <summary>
    /// M192 Lightweight Ground Mount (variant "side" = where the front leg / the gun points). Placed on a solid top face, facing the
    /// way the player looks. Right click: mount the held M249 / man the mounted gun; sneak + right click with an empty hand: take
    /// the gun off, then fold the tripod up (<see cref="MABETripod.OnInteract"/>, rules in <see cref="TripodRules"/>).
    /// </summary>
    public class MABlockTripod : Block
    {
        private WorldInteraction[] help;

        public override void OnLoaded(ICoreAPI api)
        {
            base.OnLoaded(api);
            help = new[]
            {
                new WorldInteraction { ActionLangCode = "modernarsenal:tripod-help-mount", MouseButton = EnumMouseButton.Right },
                new WorldInteraction { ActionLangCode = "modernarsenal:tripod-help-man", MouseButton = EnumMouseButton.Right },
                new WorldInteraction { ActionLangCode = "modernarsenal:tripod-help-take", MouseButton = EnumMouseButton.Right, HotKeyCode = "sneak" },
            };
        }

        public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
        {
            if (!world.Claims.TryAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.BuildOrBreak))
            {
                byPlayer?.InventoryManager?.ActiveHotbarSlot?.MarkDirty();
                failureCode = "claimed";
                return false;
            }
            if (!CanPlaceBlock(world, byPlayer, blockSel, ref failureCode)) return false;
            // the three feet need a solid top face under them (not a slab edge, fence, plant...)
            BlockPos below = blockSel.Position.DownCopy();
            Block under = world.BlockAccessor.GetBlock(below);
            if (!under.CanAttachBlockAt(world.BlockAccessor, this, below, BlockFacing.UP))
            {
                failureCode = "requiresolidground";
                return false;
            }
            string side = TripodArc.FacingOfYaw(byPlayer?.Entity?.Pos.Yaw ?? 0);
            Block placed = world.GetBlock(CodeWithVariant("side", side)) ?? this;
            placed.DoPlaceBlock(world, byPlayer, blockSel, itemstack);
            return true;
        }

        public override void OnNeighbourBlockChange(IWorldAccessor world, BlockPos pos, BlockPos neibpos)
        {
            // ground removed under the tripod: it falls over (block breaks, gun and tripod drop)
            if (world.Side == EnumAppSide.Server && neibpos.Equals(pos.DownCopy()))
            {
                Block under = world.BlockAccessor.GetBlock(neibpos);
                if (!under.CanAttachBlockAt(world.BlockAccessor, this, neibpos, BlockFacing.UP)) world.BlockAccessor.BreakBlock(pos, null);
            }
            base.OnNeighbourBlockChange(world, pos, neibpos);
        }

        public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
        {
            if (blockSel == null) return false;
            if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is MABETripod be) return be.OnInteract(byPlayer);
            return base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        public override ItemStack[] GetDrops(IWorldAccessor world, BlockPos pos, IPlayer byPlayer, float dropQuantityMultiplier = 1)
        {
            // always the north variant (one stackable item); the gun is dropped by the block entity
            Block item = world.GetBlock(CodeWithVariant("side", "north")) ?? this;
            return new[] { new ItemStack(item) };
        }

        public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos)
        {
            Block item = world.GetBlock(CodeWithVariant("side", "north")) ?? this;
            return new ItemStack(item);
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        {
            WorldInteraction[] own = help ?? Array.Empty<WorldInteraction>();
            return own.Append(base.GetPlacedBlockInteractionHelp(world, selection, forPlayer) ?? Array.Empty<WorldInteraction>());
        }
    }
}
