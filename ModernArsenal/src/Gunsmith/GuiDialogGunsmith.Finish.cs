using System.Text;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gunsmith
{
    /// <summary>"Finish" row of the bench dialog (normal guns only): previous / next arrows, finish name, Apply and the cost line.</summary>
    public partial class GuiDialogGunsmith
    {
        private int finishIdx;            // 0 = factory, 1.. = CamoUtil.All order
        private string shownCamo = "?";   // camo of the gun the row was last synced to

        private void AddFinishControls(ItemStack gun)
        {
            if (gun == null) return;   // nothing on the bench: no row
            CamoFinish[] all = CamoUtil.All(capi);
            if (all.Length == 0) return;

            string current = CamoUtil.GetCamo(gun);
            if (!CamoUtil.CanFinish(gun) && current == null)
            {
                // the 1915+ pack has no finish art: say so instead of offering (and charging for) a finish that cannot show
                SingleComposer.AddStaticText(Lang.Get("modernarsenal:bench-finish-none"), CairoFont.WhiteDetailText().WithFontSize(12), ElementBounds.Fixed(0, 268, 330, 32));
                return;
            }
            if (current != shownCamo)
            {
                shownCamo = current;
                finishIdx = 0;
                for (int i = 0; i < all.Length; i++) if (all[i].Id == current) finishIdx = i + 1;
            }
            if (finishIdx > all.Length) finishIdx = 0;
            CamoFinish sel = finishIdx == 0 ? null : all[finishIdx - 1];
            string selId = sel?.Id;

            CairoFont label = CairoFont.WhiteDetailText().WithFontSize(13);
            CairoFont name = CairoFont.WhiteSmallText().WithFontSize(15).WithOrientation(EnumTextOrientation.Center);
            const double y = 268;

            SingleComposer
                .AddStaticText(Lang.Get("modernarsenal:bench-finish"), label, ElementBounds.Fixed(0, y - 18, 100, 16))
                .AddSmallButton("<", OnFinishPrev, ElementBounds.Fixed(0, y, 30, 28), EnumButtonStyle.Normal, "finishprev")
                .AddStaticText(FinishName(selId), name, ElementBounds.Fixed(34, y + 4, 140, 22))
                .AddSmallButton(">", OnFinishNext, ElementBounds.Fixed(178, y, 30, 28), EnumButtonStyle.Normal, "finishnext")
                .AddSmallButton(Lang.Get("modernarsenal:bench-finish-apply"), OnFinishApply, ElementBounds.Fixed(218, y, 112, 28), EnumButtonStyle.Normal, "finishapply");

            bool same = selId == current;
            bool afford = sel == null || CanAfford(sel);
            CairoFont costFont = CairoFont.WhiteDetailText().WithFontSize(12);
            if (sel != null && !same) costFont = costFont.WithColor(afford ? new double[] { 0.6, 0.9, 0.6, 1 } : new double[] { 1, 0.45, 0.4, 1 });
            SingleComposer.AddStaticText(CostLine(sel, same), costFont, ElementBounds.Fixed(0, y + 32, 330, 32));

            GuiElementTextButton apply = SingleComposer.GetButton("finishapply");
            if (apply != null) apply.Enabled = !same;
        }

        private static string FinishName(string id) => Lang.Get("modernarsenal:finish-" + (id ?? "factory"));

        private string CostLine(CamoFinish sel, bool same)
        {
            if (same) return Lang.Get("modernarsenal:bench-finish-current");
            if (sel == null) return Lang.Get("modernarsenal:bench-finish-free");
            var sb = new StringBuilder();
            for (int a = 0; a < sel.Cost.Length; a++)
            {
                if (a > 0) sb.Append(Lang.Get("modernarsenal:bench-finish-or"));
                for (int i = 0; i < sel.Cost[a].Length; i++)
                {
                    if (i > 0) sb.Append(", ");
                    CamoCostItem c = sel.Cost[a][i];
                    sb.Append(c.Qty).Append("x ").Append(ItemName(c.Code));
                }
            }
            return Lang.Get("modernarsenal:bench-finish-cost", sb.ToString());
        }

        private string ItemName(string code)
        {
            Item it = capi.World.GetItem(new AssetLocation(code));
            return it == null ? code : new ItemStack(it).GetName();
        }

        /// <summary>Client-side hint only (the server decides): hotbar + backpack contents.</summary>
        private bool CanAfford(CamoFinish f)
        {
            if (f.Cost == null || f.Cost.Length == 0) return true;
            IPlayer p = capi.World.Player;
            foreach (CamoCostItem[] alt in f.Cost)
            {
                bool ok = true;
                foreach (CamoCostItem c in alt)
                {
                    int n = 0;
                    foreach (string cls in new[] { GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName })
                    {
                        IInventory inv = p.InventoryManager.GetOwnInventory(cls);
                        if (inv == null) continue;
                        foreach (ItemSlot s in inv)
                            if (!s.Empty && Vintagestory.API.Util.WildcardUtil.Match(new AssetLocation(c.Code), s.Itemstack.Collectible.Code)) n += s.Itemstack.StackSize;
                    }
                    if (n < c.Qty) { ok = false; break; }
                }
                if (ok) return true;
            }
            return false;
        }

        private bool OnFinishPrev() { StepFinish(-1); return true; }
        private bool OnFinishNext() { StepFinish(1); return true; }

        private void StepFinish(int d)
        {
            int n = CamoUtil.All(capi).Length + 1;
            finishIdx = ((finishIdx + d) % n + n) % n;
            capi.Event.EnqueueMainThreadTask(SetupDialog, "setupgunsmithdlg");
        }

        private bool OnFinishApply()
        {
            CamoFinish[] all = CamoUtil.All(capi);
            string id = finishIdx == 0 || finishIdx > all.Length ? "" : all[finishIdx - 1].Id;
            capi.Network.SendBlockEntityPacket(BlockEntityPosition, MABEGunsmithBench.PacketCamo, Encoding.UTF8.GetBytes(id));
            return true;
        }
    }
}
