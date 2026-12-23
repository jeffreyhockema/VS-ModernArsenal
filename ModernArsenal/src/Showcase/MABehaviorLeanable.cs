using System;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace ModernArsenal.Showcase
{
    /// <summary>
    /// v052-wallgun: sneak + ctrl + right click on the SIDE of a block with a long gun in hand leans the gun upright against that
    /// wall (muzzle up, butt on the floor in front of it); two guns fit per wall block. Clicking the top of a block still puts the gun
    /// flat on the floor (the vanilla GroundStorable behavior, which sits right behind this one in the gun's behavior list).
    /// Only items whose attributes carry a <c>groundLeanTransform</c> (generated for rifles, shotguns, SMGs, machine guns and launchers,
    /// not for pistols) take part. The server places the block; the client only claims the click so nothing else reacts to it.
    /// </summary>
    public class MABehaviorLeanable : CollectibleBehavior
    {
        public const string Code = "MALeanable";
        public const string BlockCode = "modernarsenal:leanedgun";

        public MABehaviorLeanable(CollectibleObject collObj) : base(collObj) { }

        public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handHandling, ref EnumHandling handling)
        {
            if (blockSel == null || byEntity?.World == null || !byEntity.Controls.ShiftKey || !byEntity.Controls.CtrlKey) return;
            if (!(byEntity is EntityPlayer ep) || byEntity.World.PlayerByUid(ep.PlayerUID) is not IPlayer player) return;
            if (blockSel.Block?.Code?.Path == "leanedgun")
            {
                // a gun already leans here: a second one takes the free place (vanilla ground storage refuses it, the layouts differ)
                if (byEntity.World.BlockAccessor.GetBlockEntity(blockSel.Position) is MABELeanedGun lbe && lbe.FreeSlotFor(blockSel) is ItemSlot free && slot?.Itemstack?.ItemAttributes?["groundLeanTransform"]?.Exists == true)
                {
                    handHandling = EnumHandHandling.PreventDefaultAction;
                    handling = EnumHandling.PreventSubsequent;
                    if (byEntity.World.Side == EnumAppSide.Server && byEntity.World.Claims.TryAccess(player, blockSel.Position, EnumBlockAccessFlags.BuildOrBreak) && lbe.PutGun(slot, free)) lbe.MarkDirty(true);
                }
                return;
            }
            if (!Valid(byEntity.World, slot, blockSel, out Block lean, out BlockPos cell)) return;
            handHandling = EnumHandHandling.PreventDefaultAction;
            handling = EnumHandling.PreventSubsequent;
            if (byEntity.World.Side == EnumAppSide.Server) Place(byEntity.World, player, slot, blockSel, lean, cell);
        }

        /// <summary>True when this click (on the side of a block) can lean the gun in the slot: a solid wall face, a free cell in front of it, a floor under that cell.</summary>
        public static bool Valid(IWorldAccessor world, ItemSlot slot, BlockSelection blockSel, out Block lean, out BlockPos cell)
        {
            lean = null; cell = null;
            BlockFacing face = blockSel.Face;
            if (face == null || !face.IsHorizontal) return false;   // top face: the floor placement
            if (slot?.Itemstack?.ItemAttributes?["groundLeanTransform"]?.Exists != true) return false;   // pistols: floor only
            if (blockSel.Block is BlockGroundStorage) return false;   // a gun already lying or leaning here: vanilla puts the second one in
            IBlockAccessor acc = world.BlockAccessor;
            BlockPos wallPos = blockSel.Position;
            if (acc.GetBlockEntity(wallPos) != null) return false;   // some other block with an entity: not a wall to lean on
            lean = world.GetBlock(new AssetLocation(BlockCode));
            cell = wallPos.AddCopy(face);
            if (lean == null || cell.Y >= acc.MapSizeY) return false;
            if (!acc.GetBlock(wallPos).CanAttachBlockAt(acc, lean, wallPos, face)) return false;   // not a solid wall face
            if (acc.GetBlock(cell).Replaceable < 6000) return false;
            BlockPos below = cell.DownCopy();
            return acc.GetBlock(below).CanAttachBlockAt(acc, lean, below, BlockFacing.UP);   // something to stand on
        }

        /// <summary>Server: puts the block and the gun in.</summary>
        public static bool Place(IWorldAccessor world, IPlayer player, ItemSlot slot, BlockSelection blockSel, Block lean, BlockPos cell)
        {
            BlockFacing face = blockSel.Face;
            if (!world.Claims.TryAccess(player, blockSel.Position, EnumBlockAccessFlags.BuildOrBreak)) { slot.MarkDirty(); return false; }
            // review-2026-12: the block goes into the cell in front of the wall, which can lie in another claim than the wall; and never over a solid block
            if (!world.Claims.TryAccess(player, cell, EnumBlockAccessFlags.BuildOrBreak)) { slot.MarkDirty(); return false; }
            if (world.BlockAccessor.GetBlock(cell).Replaceable < 6000) return false;
            IBlockAccessor acc = world.BlockAccessor;
            BlockFacing toWall = face.Opposite;
            acc.SetBlock(lean.BlockId, cell);
            if (!(acc.GetBlockEntity(cell) is MABELeanedGun be)) { acc.SetBlock(0, cell); return false; }
            be.MeshAngle = (float)Math.Atan2(toWall.Normali.X, toWall.Normali.Z);
            be.AttachFace = toWall;
            be.ForceStorageProps(new GroundStorageProperties
            {
                Layout = EnumGroundStorageLayout.WallHalves,
                WallOffY = 1,
                CtrlKey = true,
                CollisionBox = new Cuboidf(0, 0, 0, 0, 0, 0),
                SelectionBox = new Cuboidf(0, 0, 0, 1, 1, 1),
            });
            // the click position inside the new cell decides which of the two places the gun takes
            BlockSelection sel = blockSel.Clone();
            sel.Position = cell;
            sel.HitPosition = blockSel.HitPosition - new Vec3d(face.Normali.X, face.Normali.Y, face.Normali.Z);
            sel.Block = lean;
            if (!be.OnPlayerInteractStart(player, sel)) { acc.SetBlock(0, cell); return false; }
            acc.TriggerNeighbourBlockUpdate(cell);
            return true;
        }
    }
}
