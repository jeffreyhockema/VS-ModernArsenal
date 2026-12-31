using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Gunsmith
{
    /// <summary>v0.700: the "Saw off barrels" row of the bench dialog, for guns that have a cut-down version. Two clicks, because it cannot be undone.</summary>
    public partial class GuiDialogGunsmith
    {
        private const long SawConfirmMs = 5000;
        private long sawArmedUntilMs;   // the second click counts until then

        private bool SawArmed => capi.ElapsedMilliseconds < sawArmedUntilMs;

        private void AddSawOffControls(ItemStack gun)
        {
            if (!SawOff.CanEver(gun)) { sawArmedUntilMs = 0; return; }
            string problem = SawOff.Problem(gun, capi.World, SawOff.FindSaw(capi.World.Player) != null);
            if (problem != null) sawArmedUntilMs = 0;
            CairoFont note = CairoFont.WhiteDetailText().WithFontSize(12);
            if (problem != null || SawArmed) note = note.WithColor(new double[] { 1, 0.45, 0.4, 1 });
            SingleComposer
                .AddSmallButton(Lang.Get("modernarsenal:bench-saw" + (SawArmed ? "-confirm" : "")), OnSawOffClicked, ElementBounds.Fixed(0, 306, 208, 28), EnumButtonStyle.Normal, "sawoff")
                .AddStaticText(Lang.Get("modernarsenal:" + (problem ?? (SawArmed ? "bench-saw-warning" : "bench-saw-cost")), SawOff.SawWear), note, ElementBounds.Fixed(218, 304, 232, 34));
            GuiElementTextButton b = SingleComposer.GetButton("sawoff");
            if (b != null) b.Enabled = problem == null;
        }

        private bool OnSawOffClicked()
        {
            if (SawArmed)
            {
                sawArmedUntilMs = 0;
                capi.Network.SendBlockEntityPacket(BlockEntityPosition, MABEGunsmithBench.PacketSawOff);
            }
            else
            {
                sawArmedUntilMs = capi.ElapsedMilliseconds + SawConfirmMs;
                capi.Event.RegisterCallback(_ => { if (IsOpened()) SetupDialog(); }, (int)SawConfirmMs + 100);   // the button falls back to its first text
            }
            capi.Event.EnqueueMainThreadTask(SetupDialog, "setupgunsmithdlg");
            return true;
        }
    }
}
