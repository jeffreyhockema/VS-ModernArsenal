using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Repair kit used at the Gunsmith Bench (durability = number of uses).</summary>
    public class MAItemGunKit : Item
    {
        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            ItemStack stack = inSlot?.Itemstack;
            if (stack == null) return;

            dsc.AppendLine();
            dsc.AppendLine(Lang.Get("modernarsenal:kit-tt-effect"));
            dsc.AppendLine(Lang.Get("modernarsenal:kit-tt-uses", GetRemainingDurability(stack), GetMaxDurability(stack)));
        }
    }
}
