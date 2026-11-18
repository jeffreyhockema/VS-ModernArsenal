using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Gunsmith bench dialog: gun slot, 4 attachment slots, kit slot, stats panel and Repair button.</summary>
    public class GuiDialogGunsmith : GuiDialogBlockEntity
    {
        private const double SlotPitch = 51;

        public GuiDialogGunsmith(string dialogTitle, InventoryBase inventory, BlockPos blockEntityPos, ICoreClientAPI capi)
            : base(dialogTitle, inventory, blockEntityPos, capi)
        {
            if (!IsDuplicate)
            {
                capi.World.Player.InventoryManager.OpenInventory(Inventory);
                SetupDialog();
            }
        }

        private void OnInventorySlotModified(int slotId)
        {
            capi.Event.EnqueueMainThreadTask(SetupDialog, "setupgunsmithdlg");
        }

        private void SetupDialog()
        {
            if (Inventory == null) return;

            ItemSlot hovered = capi.World.Player.InventoryManager.CurrentHoveredSlot;
            if (hovered != null && hovered.Inventory == Inventory) capi.Input.TriggerOnMouseLeaveSlot(hovered);
            else hovered = null;

            ItemStack gun = (Inventory as InventoryGunsmith)?.GunStack;
            ItemStack kit = Inventory[InventoryGunsmith.KitSlotId]?.Itemstack;

            CairoFont label = CairoFont.WhiteDetailText().WithFontSize(13);
            CairoFont text = CairoFont.WhiteSmallText().WithFontSize(15);

            ElementBounds inner = ElementBounds.Fixed(0, 0, 590, 250);
            ElementBounds bg = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bg.BothSizing = ElementSizing.FitToChildren;
            bg.WithChildren(inner);
            ElementBounds dlgBounds = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.CenterMiddle)
                .WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, 0);

            // left block: gun slot on top, attachments to its right, kit + repair underneath
            ElementBounds gunLabel = ElementBounds.Fixed(0, 30, 60, 16);
            ElementBounds gunSlot = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 48, 1, 1);
            ElementBounds attSlots = ElementStdBounds.SlotGrid(EnumDialogArea.None, 80, 48, 4, 1);
            ElementBounds kitLabel = ElementBounds.Fixed(0, 140, 60, 16);
            ElementBounds kitSlot = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 158, 1, 1);
            ElementBounds repairBtn = ElementBounds.Fixed(80, 164, 150, 30);
            ElementBounds hint = ElementBounds.Fixed(80, 202, 240, 40);
            ElementBounds stats = ElementBounds.Fixed(335, 30, 255, 220);

            ClearComposers();
            SingleComposer = capi.Gui.CreateCompo("magunsmith" + BlockEntityPosition, dlgBounds)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(DialogTitle, OnTitleBarClose)
                .BeginChildElements(bg)
                    .AddStaticText(Lang.Get("modernarsenal:bench-gun-slot"), label, gunLabel)
                    .AddItemSlotGrid(Inventory, SendInvPacket, 1, new[] { InventoryGunsmith.GunSlotId }, gunSlot, "gunslot");

            for (int i = 0; i < ArsenalAttr.Slots.Length; i++)
            {
                SingleComposer.AddStaticText(Lang.Get("modernarsenal:attach-slot-" + ArsenalAttr.Slots[i]),
                    label.Clone().WithOrientation(EnumTextOrientation.Center),
                    ElementBounds.Fixed(80 + i * SlotPitch - 2, 30, SlotPitch + 4, 16));
            }

            SingleComposer
                    .AddItemSlotGrid(Inventory, SendInvPacket, 4, new[] { 1, 2, 3, 4 }, attSlots, "attslots")
                    .AddStaticText(Lang.Get("modernarsenal:bench-kit-slot"), label, kitLabel)
                    .AddItemSlotGrid(Inventory, SendInvPacket, 1, new[] { InventoryGunsmith.KitSlotId }, kitSlot, "kitslot")
                    .AddSmallButton(Lang.Get("modernarsenal:bench-repair"), OnRepairClicked, repairBtn, EnumButtonStyle.Normal, "repairbtn")
                    .AddStaticText(Lang.Get("modernarsenal:bench-repair-hint"), label, hint)
                    .AddRichtext(GunStatsText.Build(gun, kit, capi.World), text, stats, "stats")
                .EndChildElements()
                .Compose();

            GuiElementTextButton btn = SingleComposer.GetButton("repairbtn");
            if (btn != null) btn.Enabled = CanRepair(gun, kit);

            if (hovered != null) SingleComposer.OnMouseMove(new MouseEvent(capi.Input.MouseX, capi.Input.MouseY));
        }

        private static bool CanRepair(ItemStack gun, ItemStack kit)
        {
            if (gun == null || !(kit?.Collectible is MAItemGunKit)) return false;
            int max = gun.Collectible.GetMaxDurability(gun);
            return gun.Collectible.GetRemainingDurability(gun) < max || gun.Attributes.GetBool(ArsenalAttr.Jammed, false);
        }

        private bool OnRepairClicked()
        {
            capi.Network.SendBlockEntityPacket(BlockEntityPosition, MABEGunsmithBench.PacketRepair);
            return true;
        }

        private void SendInvPacket(object packet)
        {
            capi.Network.SendBlockEntityPacket(BlockEntityPosition.X, BlockEntityPosition.InternalY, BlockEntityPosition.Z, packet);
        }

        private void OnTitleBarClose()
        {
            TryClose();
        }

        public override void OnGuiOpened()
        {
            base.OnGuiOpened();
            Inventory.SlotModified += OnInventorySlotModified;
        }

        public override void OnGuiClosed()
        {
            Inventory.SlotModified -= OnInventorySlotModified;
            SingleComposer?.GetSlotGrid("gunslot")?.OnGuiClosed(capi);
            SingleComposer?.GetSlotGrid("attslots")?.OnGuiClosed(capi);
            SingleComposer?.GetSlotGrid("kitslot")?.OnGuiClosed(capi);
            base.OnGuiClosed();
        }
    }
}
