using System;
using ModernArsenal.Config;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Gunsmith bench dialog: gun slot, 5 attachment slots, kit slot, stats panel and Repair button.</summary>
    public partial class GuiDialogGunsmith : GuiDialogBlockEntity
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
            if (Inventory == null || !IsOpened() || capi.World?.Player == null) return;

            ItemSlot hovered = capi.World.Player.InventoryManager.CurrentHoveredSlot;
            if (hovered != null && hovered.Inventory == Inventory) capi.Input.TriggerOnMouseLeaveSlot(hovered);
            else hovered = null;

            var bench = Inventory as InventoryGunsmith;
            ItemStack rusted = bench?.RustedStack;
            if (rusted != null) { SetupRestoreDialog(rusted, hovered); return; }
            lastRestoring = false;

            ItemStack gun = bench?.GunStack;
            ItemStack kit = Inventory[InventoryGunsmith.KitSlotId]?.Itemstack;

            CairoFont label = CairoFont.WhiteDetailText().WithFontSize(13);
            CairoFont slotLabel = CairoFont.WhiteDetailText().WithFontSize(11);
            CairoFont text = CairoFont.WhiteSmallText().WithFontSize(15);

            ElementBounds inner = ElementBounds.Fixed(0, 0, 590, 342);
            ElementBounds bg = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bg.BothSizing = ElementSizing.FitToChildren;
            bg.WithChildren(inner);
            ElementBounds dlgBounds = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.CenterMiddle)
                .WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, 0);

            // left block: gun slot on top, attachments to its right, kit + repair underneath
            ElementBounds gunLabel = ElementBounds.Fixed(0, 30, 76, 16);
            ElementBounds gunSlot = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 48, 1, 1);
            ElementBounds attSlots = ElementStdBounds.SlotGrid(EnumDialogArea.None, 80, 48, 5, 1);   // v06-bayonet: five attachment slots
            ElementBounds kitLabel = ElementBounds.Fixed(0, 140, 200, 16);
            ElementBounds kitSlot = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 158, 1, 1);
            ElementBounds repairBtn = ElementBounds.Fixed(80, 164, 150, 30);
            ElementBounds hint = ElementBounds.Fixed(80, 202, 240, 52);   // three lines in German / French / Polish
            ElementBounds slotInfo = ElementBounds.Fixed(80, 102, 250, 30);
            ElementBounds stats = ElementBounds.Fixed(342, 30, 248, 270);

            ClearComposers();
            SingleComposer = capi.Gui.CreateCompo("magunsmith" + BlockEntityPosition, dlgBounds)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(DialogTitle, OnTitleBarClose)
                .BeginChildElements(bg)
                    .AddStaticText(Lang.Get("modernarsenal:bench-gun-slot"), label, gunLabel)
                    .AddItemSlotGrid(Inventory, SendInvPacket, 1, new[] { InventoryGunsmith.GunSlotId }, gunSlot, "gunslot");

            for (int i = 0; i < ArsenalAttr.Slots.Length; i++)
            {
                string shortKey = "modernarsenal:bench-slot-short-" + ArsenalAttr.Slots[i];
                SingleComposer.AddStaticText(Lang.Get(shortKey),
                    slotLabel.Clone().WithOrientation(EnumTextOrientation.Center),
                    ElementBounds.Fixed(80 + i * SlotPitch - 10, 30, SlotPitch + 20, 16));
            }

            for (int i = 0; i < Inventory.Count; i++) (Inventory[i] as ItemSlotAttachment)?.RefreshLook();
            SingleComposer
                    .AddItemSlotGrid(Inventory, SendInvPacket, 5, new[] { 1, 2, 3, 4, InventoryGunsmith.BayonetSlotId }, attSlots, "attslots")
                    .AddStaticText(SlotsLine(gun), slotLabel, slotInfo)
                    .AddStaticText(Lang.Get("modernarsenal:bench-kit-slot"), label, kitLabel)
                    .AddItemSlotGrid(Inventory, SendInvPacket, 1, new[] { InventoryGunsmith.KitSlotId }, kitSlot, "kitslot")
                    .AddSmallButton(Lang.Get("modernarsenal:bench-repair"), OnRepairClicked, repairBtn, EnumButtonStyle.Normal, "repairbtn")
                    .AddStaticText(Lang.Get("modernarsenal:bench-repair-hint"), label, hint)
                    .AddRichtext(GunStatsText.Build(gun, kit, capi.World), text, stats, "stats");
            AddFinishControls(gun);   // Finish row (GuiDialogGunsmith.Finish.cs)
            AddSawOffControls(gun);   // v0.700 (GuiDialogGunsmith.SawOff.cs)
            SingleComposer.AddSmallButton(Lang.Get("modernarsenal:bench-settings"), OnSettingsClicked, ElementBounds.Fixed(460, 316, 130, 24), EnumButtonStyle.Normal, "settingsbtn");   // opens .maconfig
            SingleComposer.EndChildElements().Compose();

            GuiElementTextButton btn = SingleComposer.GetButton("repairbtn");
            if (btn != null) btn.Enabled = CanRepair(gun, kit);

            if (hovered != null) SingleComposer.OnMouseMove(new MouseEvent(capi.Input.MouseX, capi.Input.MouseY));
        }

        private static bool CanRepair(ItemStack gun, ItemStack kit)
        {
            if (gun == null || !(kit?.Collectible is MAItemGunKit)) return false;
            if (gun.Attributes.GetBool(ArsenalAttr.Jammed, false) || gun.Attributes.GetBool(ArsenalAttr.Worn, false)) return true;
            if (!ArsenalConfig.Current.EnableDurability) return false;   // nothing to repair but jams
            int max = gun.Collectible.GetMaxDurability(gun);
            return gun.Collectible.GetRemainingDurability(gun) < max;
        }

        /// <summary>"Slots: Optic, Muzzle" for the supported slots of the gun on the bench.</summary>
        private static string SlotsLine(ItemStack gun)
        {
            if (gun == null) return "";
            FirearmProps fp = FirearmProps.FromStack(gun);
            if (!fp.Valid) return "";
            var names = new System.Collections.Generic.List<string>();
            foreach (string sl in ArsenalAttr.Slots)
            {
                if (!fp.HasAttachmentSlot(sl)) continue;
                if (sl == ArsenalAttr.SlotOptic && fp.IntegralScope) continue;
                names.Add(Lang.Get("modernarsenal:attach-slot-" + sl));
            }
            return Lang.Get("modernarsenal:bench-slots-supported", names.Count == 0 ? "-" : string.Join(", ", names));
        }

        /// <summary>"Settings" button: opens the client settings dialog (.maconfig; ConfigLib users get the same file through its own screen).</summary>
        private bool OnSettingsClicked()
        {
            Shared.SafeRun.Guard(capi.Logger, "client.bench.settings", () => capi.TriggerChatMessage(".maconfig"));
            return true;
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
            tickId = capi.Event.RegisterGameTickListener(OnDialogTick, 100);
            // The constructor's SetupDialog runs before the dialog is open (and returns early); without this the dialog stays blank
            // until the first slot change arrives (seen with an empty bench).
            capi.Event.EnqueueMainThreadTask(SetupDialog, "setupgunsmithdlg-open");
        }

        public override void OnGuiClosed()
        {
            Inventory.SlotModified -= OnInventorySlotModified;
            if (tickId != 0) { capi.Event.UnregisterGameTickListener(tickId); tickId = 0; }
            SingleComposer?.GetSlotGrid("partslots")?.OnGuiClosed(capi);
            SingleComposer?.GetSlotGrid("gunslot")?.OnGuiClosed(capi);
            SingleComposer?.GetSlotGrid("attslots")?.OnGuiClosed(capi);
            SingleComposer?.GetSlotGrid("kitslot")?.OnGuiClosed(capi);
            base.OnGuiClosed();
        }
    }
}
