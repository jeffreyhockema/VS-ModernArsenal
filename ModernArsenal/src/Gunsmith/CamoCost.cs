using System.Collections.Generic;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Util;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Material cost of a finish: counting what a player carries (hotbar + backpack) and consuming it (server side only).</summary>
    public static class CamoCost
    {
        private static IEnumerable<ItemSlot> Slots(IPlayer player)
        {
            foreach (string cls in new[] { GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName })
            {
                IInventory inv = player.InventoryManager.GetOwnInventory(cls);
                if (inv == null) continue;
                foreach (ItemSlot s in inv) yield return s;
            }
        }

        private static bool Matches(ItemStack st, string code)
        {
            if (st?.Collectible?.Code == null) return false;
            return WildcardUtil.Match(new AssetLocation(code), st.Collectible.Code);
        }

        public static int Count(IPlayer player, string code)
        {
            int n = 0;
            foreach (ItemSlot s in Slots(player)) if (!s.Empty && Matches(s.Itemstack, code)) n += s.Itemstack.StackSize;
            return n;
        }

        /// <summary>Index of the first affordable cost alternative, or -1.</summary>
        public static int Affordable(IPlayer player, CamoFinish f)
        {
            if (f == null) return -1;
            if (f.Cost == null || f.Cost.Length == 0) return 0;
            for (int i = 0; i < f.Cost.Length; i++)
            {
                bool ok = true;
                foreach (CamoCostItem c in f.Cost[i]) if (Count(player, c.Code) < c.Qty) { ok = false; break; }
                if (ok) return i;
            }
            return -1;
        }

        /// <summary>Takes the items of one alternative. Call only after <see cref="Affordable"/> (server thread, same tick).</summary>
        public static void Consume(IPlayer player, CamoFinish f, int alternative)
        {
            if (f.Cost == null || alternative < 0 || alternative >= f.Cost.Length) return;
            foreach (CamoCostItem c in f.Cost[alternative])
            {
                int need = c.Qty;
                foreach (ItemSlot s in Slots(player))
                {
                    if (need <= 0) break;
                    if (s.Empty || !Matches(s.Itemstack, c.Code)) continue;
                    int take = System.Math.Min(need, s.Itemstack.StackSize);
                    s.TakeOut(take);
                    s.MarkDirty();
                    need -= take;
                }
            }
        }
    }
}
