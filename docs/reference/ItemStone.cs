using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace Vintagestory.GameContent;

public class ItemStone : Item
{
	private float damage;

	public override void OnLoaded(ICoreAPI api)
	{
		base.OnLoaded(api);
		damage = Attributes["damage"].AsFloat(1f);
	}

	public override string GetHeldTpUseAnimation(ItemSlot activeHotbarSlot, Entity byEntity)
	{
		return null;
	}

	public override string GetHeldTpHitAnimation(ItemSlot slot, Entity byEntity)
	{
		if (slot.Itemstack?.Collectible == this)
		{
			return "knap";
		}
		return base.GetHeldTpHitAnimation(slot, byEntity);
	}

	public override void OnHeldInteractStart(ItemSlot itemslot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, bool firstEvent, ref EnumHandHandling handling)
	{
		Block block = ((blockSel == null) ? null : byEntity.World.BlockAccessor.GetBlock(blockSel.Position));
		if (block is BlockDisplayCase || block is BlockSign || block is BlockBloomery)
		{
			base.OnHeldInteractStart(itemslot, byEntity, blockSel, entitySel, firstEvent, ref handling);
			handling = EnumHandHandling.NotHandled;
			return;
		}
		EnumHandHandling handHandling = EnumHandHandling.NotHandled;
		CollectibleBehavior[] collectibleBehaviors = CollectibleBehaviors;
		foreach (CollectibleBehavior obj in collectibleBehaviors)
		{
			EnumHandling handling2 = EnumHandling.PassThrough;
			obj.OnHeldInteractStart(itemslot, byEntity, blockSel, entitySel, firstEvent, ref handHandling, ref handling2);
			if (handling2 == EnumHandling.PreventSubsequent)
			{
				break;
			}
		}
		if (handHandling != EnumHandHandling.NotHandled)
		{
			handling = handHandling;
			return;
		}
		bool flag = itemslot.Itemstack.Collectible.Attributes != null && itemslot.Itemstack.Collectible.Attributes["knappable"].AsBool();
		bool flag2 = false;
		IPlayer player = (byEntity as EntityPlayer)?.Player;
		if (byEntity.Controls.ShiftKey && blockSel != null)
		{
			Block block2 = byEntity.World.BlockAccessor.GetBlock(blockSel.Position);
			flag2 = block2.Code.PathStartsWith("loosestones") && block2.FirstCodePart(1).Equals(itemslot.Itemstack.Collectible.FirstCodePart(1));
		}
		if (flag2)
		{
			if (!flag)
			{
				if (byEntity.World.Side == EnumAppSide.Client)
				{
					(api as ICoreClientAPI).TriggerIngameError(this, "toosoft", Lang.Get("This type of stone is too soft to be used for knapping."));
				}
				return;
			}
			if (!byEntity.World.Claims.TryAccess(player, blockSel.Position, EnumBlockAccessFlags.Use))
			{
				itemslot.MarkDirty();
				return;
			}
			IWorldAccessor world = byEntity.World;
			Block block3 = world.GetBlock(new AssetLocation("knappingsurface"));
			if (block3 == null)
			{
				return;
			}
			string failureCode = "";
			BlockPos position = blockSel.Position;
			block3.CanPlaceBlock(world, player, blockSel, ref failureCode);
			if (failureCode == "entityintersecting")
			{
				bool selfBlocked = false;
				string text;
				if (world.GetIntersectingEntities(position, block3.GetCollisionBoxes(world.BlockAccessor, position), (Entity e) =>
				{
					selfBlocked = e == byEntity;
					return !(e is EntityItem);
				}).Length != 0)
				{
					text = (selfBlocked ? Lang.Get("Cannot place a knapping surface here, too close to you") : Lang.Get("Cannot place a knapping surface here, to close to another player or creature."));
				}
				else
				{
					text = Lang.Get("Cannot place a knapping surface here");
				}
				(api as ICoreClientAPI).TriggerIngameError(this, "cantplace", text);
				return;
			}
			world.BlockAccessor.SetBlock(block3.BlockId, position);
			world.BlockAccessor.TriggerNeighbourBlockUpdate(blockSel.Position);
			(api as ICoreClientAPI)?.World.Player.TriggerFpAnimation(EnumHandInteract.HeldItemInteract);
			if (block3.Sounds != null)
			{
				world.PlaySoundAt(block3.Sounds.Place, blockSel.Position, -0.5);
			}
			if (world.BlockAccessor.GetBlockEntity(position) is BlockEntityKnappingSurface blockEntityKnappingSurface)
			{
				blockEntityKnappingSurface.BaseMaterial = itemslot.Itemstack.Clone();
				blockEntityKnappingSurface.BaseMaterial.StackSize = 1;
				if (byEntity.World is IClientWorldAccessor)
				{
					blockEntityKnappingSurface.OpenDialog(world as IClientWorldAccessor, position, itemslot.Itemstack);
				}
			}
			handling = EnumHandHandling.PreventDefault;
			byEntity.Attributes.SetInt("aimingCancel", 1);
		}
		else
		{
			if (blockSel == null || byEntity?.World == null || !byEntity.Controls.ShiftKey)
			{
				return;
			}
			IWorldAccessor world2 = byEntity.World;
			Block block4 = world2.GetBlock(CodeWithPath("loosestones-" + LastCodePart() + "-free"));
			if (block4 == null)
			{
				block4 = world2.GetBlock(CodeWithPath("loosestones-" + LastCodePart(1) + "-" + LastCodePart() + "-free"));
			}
			if (block4 == null)
			{
				return;
			}
			BlockPos blockPos = blockSel.Position.AddCopy(blockSel.Face);
			blockPos.Y--;
			if (!world2.BlockAccessor.GetMostSolidBlock(blockPos).CanAttachBlockAt(world2.BlockAccessor, block4, blockPos, BlockFacing.UP))
			{
				return;
			}
			blockPos.Y++;
			BlockSelection blockSelection = blockSel.Clone();
			blockSelection.Position = blockPos;
			blockSelection.DidOffset = true;
			string failureCode2 = "";
			if (!block4.TryPlaceBlock(world2, player, itemslot.Itemstack, blockSelection, ref failureCode2))
			{
				if (api.Side == EnumAppSide.Client)
				{
					(api as ICoreClientAPI).TriggerIngameError(this, "cantplace", Lang.Get("placefailure-" + failureCode2));
				}
				return;
			}
			world2.BlockAccessor.TriggerNeighbourBlockUpdate(blockSel.Position);
			if (block4.Sounds != null)
			{
				world2.PlaySoundAt(block4.Sounds.Place, blockSel.Position, -0.5);
			}
			(api as ICoreClientAPI)?.World.Player.TriggerFpAnimation(EnumHandInteract.HeldItemInteract);
			itemslot.Itemstack.StackSize--;
			handling = EnumHandHandling.PreventDefault;
			byEntity.Attributes.SetInt("aimingCancel", 1);
		}
	}

	public override void OnHeldAttackStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel, ref EnumHandHandling handling)
	{
		if (blockSel != null && byEntity.World.BlockAccessor.GetBlock(blockSel.Position) is BlockKnappingSurface && byEntity.World.BlockAccessor.GetBlockEntity(blockSel.Position) is BlockEntityKnappingSurface blockEntityKnappingSurface)
		{
			IPlayer player = null;
			if (byEntity is EntityPlayer)
			{
				player = byEntity.World.PlayerByUid(((EntityPlayer)byEntity).PlayerUID);
			}
			if (player != null)
			{
				blockEntityKnappingSurface.OnBeginUse(player, blockSel);
				handling = EnumHandHandling.PreventDefaultAction;
			}
		}
	}

	public override bool OnHeldAttackCancel(float secondsPassed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection, EntitySelection entitySel, EnumItemUseCancelReason cancelReason)
	{
		return false;
	}

	public override bool OnHeldAttackStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSelection, EntitySelection entitySel)
	{
		return false;
	}

	public override void OnHeldAttackStop(float secondsPassed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
	{
		if (blockSel == null || !(byEntity.World.BlockAccessor.GetBlock(blockSel.Position) is BlockKnappingSurface) || !(byEntity.World.BlockAccessor.GetBlockEntity(blockSel.Position) is BlockEntityKnappingSurface blockEntityKnappingSurface))
		{
			return;
		}
		IPlayer player = null;
		if (byEntity is EntityPlayer)
		{
			player = byEntity.World.PlayerByUid(((EntityPlayer)byEntity).PlayerUID);
		}
		if (player != null)
		{
			GetToolMode(slot, player, blockSel);
			if (byEntity.World is IClientWorldAccessor)
			{
				blockEntityKnappingSurface.OnUseOver(player, blockSel.SelectionBoxIndex, blockSel.Face, mouseMode: true);
			}
		}
	}

	public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
	{
		return new WorldInteraction[1]
		{
			new WorldInteraction
			{
				ActionLangCode = "heldhelp-place",
				HotKeyCode = "shift",
				MouseButton = EnumMouseButton.Right
			}
		}.Append(base.GetHeldInteractionHelp(inSlot));
	}
}
