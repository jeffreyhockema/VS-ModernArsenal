using Vintagestory.API.Client;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Bottom-right ammo panel: "24 / 90  AUTO", with a red JAMMED / BROKEN line above it. Opened while a gun is held.
    /// Texts are only re-rendered when they change (SetNewText re-composes the text texture), and the controller updates it
    /// from a 100 ms tick, not every frame.
    /// </summary>
    public class HudAmmo : HudElement
    {
        private string lastAmmo, lastMode, lastStatus;

        public override string ToggleKeyCombinationCode => null;
        public override bool Focusable => false;

        public HudAmmo(ICoreClientAPI capi) : base(capi)
        {
            Compose();
        }

        private void Compose()
        {
            ElementBounds statusB = ElementBounds.Fixed(0, 0, 230, 24);
            ElementBounds ammoB = ElementBounds.Fixed(0, 24, 160, 34);
            ElementBounds modeB = ElementBounds.Fixed(166, 31, 64, 24);
            ElementBounds bg = ElementBounds.Fixed(0, 0, 230, 60).WithFixedPadding(6);
            bg.BothSizing = ElementSizing.FitToChildren;
            bg.WithChildren(statusB, ammoB, modeB);

            ElementBounds dlg = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.RightBottom)
                .WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, -GuiStyle.DialogToScreenPadding - 70);

            CairoFont ammoFont = CairoFont.WhiteMediumText().WithOrientation(EnumTextOrientation.Right).WithFontSize(26);
            CairoFont modeFont = CairoFont.WhiteSmallText().WithOrientation(EnumTextOrientation.Left);
            CairoFont statusFont = CairoFont.WhiteSmallText().WithOrientation(EnumTextOrientation.Right)
                .WithColor(new double[] { 1.0, 0.25, 0.2, 1.0 }).WithWeight(Cairo.FontWeight.Bold);

            SingleComposer = capi.Gui.CreateCompo("modernarsenal-ammohud", dlg)
                .AddGameOverlay(bg)
                .BeginChildElements(bg)
                    .AddDynamicText("", statusFont, statusB, "status")
                    .AddDynamicText("", ammoFont, ammoB, "ammo")
                    .AddDynamicText("", modeFont, modeB, "mode")
                .EndChildElements()
                .Compose();
        }

        public void Set(string ammo, string mode, string status)
        {
            if (SingleComposer == null) return;
            if (ammo != lastAmmo) { SingleComposer.GetDynamicText("ammo")?.SetNewText(ammo ?? ""); lastAmmo = ammo; }
            if (mode != lastMode) { SingleComposer.GetDynamicText("mode")?.SetNewText(mode ?? ""); lastMode = mode; }
            if (status != lastStatus) { SingleComposer.GetDynamicText("status")?.SetNewText(status ?? ""); lastStatus = status; }
        }

        public override bool ShouldReceiveKeyboardEvents() => false;
        public override bool ShouldReceiveMouseEvents() => false;
    }
}
