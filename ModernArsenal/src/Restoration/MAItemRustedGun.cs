using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Restoration
{
    /// <summary>
    /// A rusted, unusable gun (found in ruins). It has no <c>attributes.firearm</c>, so none of the firearm code treats it as a weapon;
    /// it is restored into the real gun at a Gunsmith Bench (see MABEGunsmithBench, RestoreRules).
    /// </summary>
    public class MAItemRustedGun : Item
    {
        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            RustedProps p = RustedProps.FromStack(inSlot?.Itemstack);
            dsc.AppendLine();
            dsc.AppendLine("<font color=\"#ff8a50\">" + Lang.Get("modernarsenal:rusted-tt-cannot-fire") + "</font>");
            string eraLine = Shared.EraSystem.TooltipLine(this);   // v052-era
            if (eraLine != null) dsc.AppendLine("<font color=\"#e0b050\">" + eraLine + "</font>");
            dsc.AppendLine(Lang.Get("modernarsenal:rusted-tt-restore"));
            if (p == null) return;
            dsc.AppendLine(Lang.Get("modernarsenal:rusted-tt-needs"));
            foreach (string line in RestoreRules.NeedLines(p)) dsc.AppendLine("  - " + line);
            dsc.AppendLine(Lang.Get("modernarsenal:rusted-tt-result", (int)(p.DurMin * 100), (int)(p.DurMax * 100)));
        }
    }
}
