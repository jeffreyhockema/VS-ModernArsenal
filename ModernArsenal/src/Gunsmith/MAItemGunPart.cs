using System.Text;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Gunsmith
{
    /// <summary>
    /// v053-meteoric: item class of the gun parts (itemtypes/gunpart.json). A plain item, except that an iron part smithed from
    /// meteoric iron (stack attribute <see cref="ArsenalAttr.Meteoric"/>) is named and described as one. It is still the iron item.
    /// </summary>
    public class MAItemGunPart : Item
    {
        public override string GetHeldItemName(ItemStack itemStack)
        {
            string name = base.GetHeldItemName(itemStack);
            return MeteoricRules.IsMeteoric(itemStack) ? Lang.Get("modernarsenal:gunpart-meteoric-name", name) : name;
        }

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            if (MeteoricRules.IsMeteoric(inSlot?.Itemstack)) dsc.AppendLine("<font color=\"#a9b8c9\">" + Lang.Get("modernarsenal:gunpart-meteoric-tt") + "</font>");
        }
    }
}
