using System;
using System.Text;
using ModernArsenal.Restoration;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Restore panel of the bench dialog (shown instead of the attachment UI while a rusted gun is in the gun slot).</summary>
    public partial class GuiDialogGunsmith
    {
        private long tickId;
        private bool lastRestoring;

        private MABEGunsmithBench BenchEntity => capi.World.BlockAccessor.GetBlockEntity(BlockEntityPosition) as MABEGunsmithBench;

        /// <summary>Mechanism / barrel / fat slots, the requirement list and the Restore button replace the attachment UI.</summary>
        private void SetupRestoreDialog(ItemStack rusted, ItemSlot hovered)
        {
            RustedProps props = RustedProps.FromStack(rusted);
            MABEGunsmithBench be = BenchEntity;
            bool busy = be != null && be.Restoring;
            lastRestoring = busy;

            ItemStack kit = Inventory[InventoryGunsmith.KitSlotId]?.Itemstack;
            ItemStack mech = Inventory[InventoryGunsmith.PartMechSlotId]?.Itemstack;
            ItemStack barrel = Inventory[InventoryGunsmith.PartBarrelSlotId]?.Itemstack;
            ItemStack fat = Inventory[InventoryGunsmith.PartFatSlotId]?.Itemstack;
            bool ready = props != null && RestoreRules.Validate(rusted, kit, mech, barrel, fat) == null;

            CairoFont label = CairoFont.WhiteDetailText().WithFontSize(13);
            CairoFont slotLabel = CairoFont.WhiteDetailText().WithFontSize(11);
            CairoFont text = CairoFont.WhiteSmallText().WithFontSize(15);

            ElementBounds inner = ElementBounds.Fixed(0, 0, 590, 300);
            ElementBounds bg = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bg.BothSizing = ElementSizing.FitToChildren;
            bg.WithChildren(inner);
            ElementBounds dlgBounds = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.CenterMiddle)
                .WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, 0);

            ElementBounds gunLabel = ElementBounds.Fixed(0, 30, 60, 16);
            ElementBounds gunSlot = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 48, 1, 1);
            ElementBounds partSlots = ElementStdBounds.SlotGrid(EnumDialogArea.None, 80, 48, 3, 1);
            ElementBounds kitLabel = ElementBounds.Fixed(0, 140, 200, 16);   // same width as the attachment view (60 wrapped "Gun Repair Kit")
            ElementBounds kitSlot = ElementStdBounds.SlotGrid(EnumDialogArea.None, 0, 158, 1, 1);
            ElementBounds restoreBtn = ElementBounds.Fixed(80, 164, 150, 30);
            ElementBounds status = ElementBounds.Fixed(80, 202, 240, 40);
            ElementBounds slotInfo = ElementBounds.Fixed(80, 102, 250, 30);
            ElementBounds needs = ElementBounds.Fixed(335, 30, 255, 270);

            ClearComposers();
            SingleComposer = capi.Gui.CreateCompo("magunsmith" + BlockEntityPosition, dlgBounds)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(DialogTitle, OnTitleBarClose)
                .BeginChildElements(bg)
                    .AddStaticText(Lang.Get("modernarsenal:bench-gun-slot"), label, gunLabel)
                    .AddItemSlotGrid(Inventory, SendInvPacket, 1, new[] { InventoryGunsmith.GunSlotId }, gunSlot, "gunslot");

            string[] shortKeys = { "mechanism", "barrel", "fat" };
            for (int i = 0; i < 3; i++)
            {
                SingleComposer.AddStaticText(Lang.Get("modernarsenal:bench-part-short-" + shortKeys[i]),
                    slotLabel.Clone().WithOrientation(EnumTextOrientation.Center),
                    ElementBounds.Fixed(80 + i * SlotPitch - 10, 30, SlotPitch + 20, 16));   // wide enough for "Mechanism" and its translations
            }

            SingleComposer
                    .AddItemSlotGrid(Inventory, SendInvPacket, 3, new[] { InventoryGunsmith.PartMechSlotId, InventoryGunsmith.PartBarrelSlotId, InventoryGunsmith.PartFatSlotId }, partSlots, "partslots")
                    .AddStaticText(Lang.Get("modernarsenal:bench-rusted-info"), slotLabel, slotInfo)
                    .AddStaticText(Lang.Get("modernarsenal:bench-kit-slot"), label, kitLabel)
                    .AddItemSlotGrid(Inventory, SendInvPacket, 1, new[] { InventoryGunsmith.KitSlotId }, kitSlot, "kitslot")
                    .AddSmallButton(Lang.Get("modernarsenal:bench-restore"), OnRestoreClicked, restoreBtn, EnumButtonStyle.Normal, "restorebtn")
                    .AddDynamicText(StatusText(busy, be, ready, RestoreRules.IsDisabled(props), RestoreRules.IsEraBlocked(props)), label, status, "restorestatus")
                    .AddRichtext(NeedsText(rusted, props, kit, mech, barrel, fat), text, needs, "stats")
                    .AddSmallButton(Lang.Get("modernarsenal:bench-settings"), OnSettingsClicked, ElementBounds.Fixed(0, 272, 110, 24), EnumButtonStyle.Normal, "settingsbtn")
                .EndChildElements()
                .Compose();

            GuiElementTextButton btn = SingleComposer.GetButton("restorebtn");
            if (btn != null) btn.Enabled = ready && !busy;

            if (hovered != null) SingleComposer.OnMouseMove(new MouseEvent(capi.Input.MouseX, capi.Input.MouseY));
        }

        private static string StatusText(bool busy, MABEGunsmithBench be, bool ready, bool disabled, bool eraBlocked)
        {
            if (eraBlocked) return Lang.Get("modernarsenal:bench-err-restore-era");   // v052-era
            if (disabled) return Lang.Get("modernarsenal:bench-err-restore-disabled");
            if (busy) return Lang.Get("modernarsenal:bench-restoring", (int)Math.Round((be?.RestoreProgress ?? 0f) * 100f));
            return Lang.Get(ready ? "modernarsenal:bench-restore-ready" : "modernarsenal:bench-restore-hint");
        }

        private static string NeedsText(ItemStack rusted, RustedProps p, ItemStack kit, ItemStack mech, ItemStack barrel, ItemStack fat)
        {
            var sb = new StringBuilder();
            sb.Append("<strong>").Append(Lang.Get("modernarsenal:bench-restore-title")).Append("</strong>\n");
            sb.Append("<font color=\"#bbbbbb\">").Append(rusted.GetName()).Append("</font>\n\n");
            if (p == null) return sb.ToString();
            bool[] ok =
            {
                RestoreRules.KitCoversRestore(kit),   // v06r-dataqol: 2 uses
                RestoreRules.MechanismOk(mech, p),
                RestoreRules.BarrelOk(barrel, p),
                RestoreRules.FitsKind(fat, PartKind.Fat) && fat.StackSize >= p.Fat,
            };
            var lines = RestoreRules.NeedLines(p);
            for (int i = 0; i < lines.Count; i++)
            {
                sb.Append("<font color=\"" + (ok[i] ? "#80d070" : "#e0a060") + "\">").Append(ok[i] ? "[x] " : "[ ] ").Append(lines[i]).Append("</font>\n");
            }
            sb.Append("\n<font color=\"#bbbbbb\">").Append(Lang.Get("modernarsenal:bench-restore-time", p.Seconds.ToString("0"))).Append("\n");
            sb.Append(Lang.Get("modernarsenal:rusted-tt-result", (int)(p.DurMin * 100), (int)(p.DurMax * 100))).Append("</font>");
            return sb.ToString();
        }

        private bool OnRestoreClicked()
        {
            capi.Network.SendBlockEntityPacket(BlockEntityPosition, MABEGunsmithBench.PacketRestore);
            return true;
        }

        private void OnDialogTick(float dt)
        {
            if (!IsOpened() || SingleComposer == null) return;
            MABEGunsmithBench be = BenchEntity;
            bool busy = be != null && be.Restoring;
            if (busy != lastRestoring)
            {
                lastRestoring = busy;
                SetupDialog();   // state change (started elsewhere, finished or cancelled): rebuild
                return;
            }
            if (busy) SingleComposer.GetDynamicText("restorestatus")?.SetNewText(StatusText(true, be, false, false, false));
        }
    }
}
