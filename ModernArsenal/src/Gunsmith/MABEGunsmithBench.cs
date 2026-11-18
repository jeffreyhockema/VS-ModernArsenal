using System;
using ModernArsenal.Config;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Gunsmith bench block entity (vanilla openable-container pattern: server owns the inventory).</summary>
    public class MABEGunsmithBench : BlockEntityOpenableContainer
    {
        /// <summary>Client -> server: repair button pressed.</summary>
        public const int PacketRepair = 2001;

        private readonly InventoryGunsmith inventory;

        public MABEGunsmithBench()
        {
            inventory = new InventoryGunsmith(null, null);
        }

        public override InventoryBase Inventory => inventory;
        public override string InventoryClassName => "magunsmith";
        public virtual string DialogTitle => Lang.Get("modernarsenal:bench-title");

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api); // LateInitialize + resolve of the inventory
            inventory.BenchPos = Pos;
        }

        public override bool OnPlayerRightClick(IPlayer byPlayer, BlockSelection blockSel)
        {
            if (Api.Side == EnumAppSide.Client)
            {
                toggleInventoryDialogClient(byPlayer, () => new GuiDialogGunsmith(DialogTitle, Inventory, Pos, Api as ICoreClientAPI));
            }
            return true;
        }

        public override void OnReceivedClientPacket(IPlayer player, int packetid, byte[] data)
        {
            if (packetid == PacketRepair)
            {
                TryRepair(player);
                return;
            }

            // slot moves arrive here (ids < 1000): remember who did it so surplus rounds go to them
            inventory.Actor = player;
            try
            {
                base.OnReceivedClientPacket(player, packetid, data);
            }
            finally
            {
                inventory.Actor = null;
            }
        }

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            ITreeAttribute invTree = tree.GetTreeAttribute("inventory");
            if (invTree != null) Inventory.FromTreeAttributes(invTree); // same as vanilla quern
            if (Api != null) Inventory.AfterBlocksLoaded(Api.World);
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            ITreeAttribute inv = new TreeAttribute();
            Inventory.ToTreeAttributes(inv);
            tree["inventory"] = inv;
        }

        // ------------------------------------------------------------------ repair

        private void TryRepair(IPlayer player)
        {
            if (!(Api is ICoreServerAPI sapi) || !(player is IServerPlayer splayer)) return;

            if (!player.InventoryManager.HasInventory(inventory)) return;   // the bench must be open for this player
            if (player.Entity == null || player.Entity.Pos.XYZ.DistanceTo(new Vintagestory.API.MathTools.Vec3d(Pos.X + 0.5, Pos.Y + 0.5, Pos.Z + 0.5)) > 8.0) return;
            if (sapi.World.Claims.TestAccess(player, Pos, EnumBlockAccessFlags.Use) != EnumWorldAccessResponse.Granted) return;

            ItemSlot gunSlot = inventory[InventoryGunsmith.GunSlotId];
            ItemSlot kitSlot = inventory[InventoryGunsmith.KitSlotId];
            ItemStack gun = inventory.GunStack;
            ItemStack kit = kitSlot.Itemstack;

            string lang = splayer.LanguageCode;
            if (gun == null) { Fail(splayer, "bench-err-no-gun", lang); return; }
            if (!(kit?.Collectible is MAItemGunKit)) { Fail(splayer, "bench-err-no-kit", lang); return; }

            CollectibleObject gc = gun.Collectible;
            int max = gc.GetMaxDurability(gun);
            int cur = gc.GetRemainingDurability(gun);
            bool jammed = gun.Attributes.GetBool(ArsenalAttr.Jammed, false);
            bool durOn = ArsenalConfig.Current.EnableDurability;
            if ((!durOn || cur >= max) && !jammed) { Fail(splayer, "bench-err-nothing", lang); return; }

            if (durOn && cur < max) gc.SetDurability(gun, Math.Min(max, cur + Math.Max(1, max / 2)));
            gun.Attributes.RemoveAttribute(ArsenalAttr.Jammed);

            int left = kit.Collectible.GetRemainingDurability(kit) - 1;
            if (left <= 0) kitSlot.Itemstack = null;
            else kit.Collectible.SetDurability(kit, left);

            gunSlot.MarkDirty();
            kitSlot.MarkDirty();
            inventory.PlayBenchSound("modernarsenal:sounds/block/bench-repair");
            try { splayer.SendLocalisedMessage(GlobalConstants.InfoLogChatGroup, "modernarsenal:bench-repair-ok"); } catch (Exception) { }
            Api.World.BlockAccessor.GetChunkAtBlockPos(Pos)?.MarkModified();
        }

        private static void Fail(IServerPlayer player, string key, string lang)
        {
            player.SendIngameError("bench-repair-fail", Lang.GetL(lang, "modernarsenal:" + key));
        }
    }
}
