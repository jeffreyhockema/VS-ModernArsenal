using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms
{
    /// <summary>Ammo item ("MAItemAmmo"): caliber + the guns that fire it in the tooltip.</summary>
    public class MAItemAmmo : Item
    {
        private string usedBy;

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            string caliber = AmmoUtil.CaliberOf(inSlot?.Itemstack);
            if (caliber == null) return;

            dsc.AppendLine(Lang.Get("modernarsenal:tooltip-caliber", FirearmClient.CaliberName(caliber)));

            if (usedBy == null)
            {
                // Built once: item list is static after load.
                var names = new List<string>();
                foreach (Item item in world.Items)
                {
                    if (item is not MAItemFirearm) continue;
                    FirearmProps p = FirearmProps.FromCollectible(item);
                    if (p.Valid && string.Equals(p.Caliber, caliber, System.StringComparison.OrdinalIgnoreCase))
                        names.Add(new ItemStack(item).GetName());
                }
                usedBy = string.Join(", ", names);
            }
            if (usedBy.Length > 0) dsc.AppendLine(Lang.Get("modernarsenal:tooltip-usedby", usedBy));
        }
    }
}
