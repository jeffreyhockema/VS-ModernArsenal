using System;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// Finds / consumes / returns cartridges in a player's inventory by caliber (ammo items carry <c>attributes.ammo.caliber</c>).
    /// Counting works on both sides (the client uses it for the HUD); taking and giving must run on the SERVER.
    /// </summary>
    public static class AmmoUtil
    {
        /// <summary>Caliber of an ammo stack, or null when the stack is not ammo.</summary>
        public static string CaliberOf(ItemStack stack)
        {
            if (stack?.Collectible?.Attributes == null) return null;
            var j = stack.Collectible.Attributes["ammo"];
            if (j == null || !j.Exists) return null;
            return j["caliber"].AsString(null);
        }

        public static bool IsAmmoFor(ItemStack stack, string caliber)
        {
            if (string.IsNullOrEmpty(caliber) || stack == null || stack.StackSize <= 0) return false;
            return string.Equals(CaliberOf(stack), caliber, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Walks only the player's own hotbar and backpack (not open chests, the crafting grid or the mouse slot).</summary>
        private static void WalkOwn(EntityAgent agent, System.Func<ItemSlot, bool> visit)
        {
            IPlayer p = (agent as EntityPlayer)?.Player;
            if (p?.InventoryManager == null) { agent.WalkInventory(s => s is ItemSlotCreative || visit(s)); return; }
            foreach (string cls in new[] { "hotbar", "backpack" })
            {
                IInventory inv = p.InventoryManager.GetOwnInventory(cls);
                if (inv == null) continue;
                foreach (ItemSlot s in inv)
                {
                    if (s is ItemSlotCreative) continue;
                    if (!visit(s)) return;
                }
            }
        }

        /// <summary>Total matching rounds in the agent's inventories (creative inventory excluded by EntityPlayer.WalkInventory).</summary>
        public static int CountAmmo(EntityAgent agent, string caliber)
        {
            if (agent == null || string.IsNullOrEmpty(caliber)) return 0;
            int total = 0;
            WalkOwn(agent, slot =>
            {
                if (IsAmmoFor(slot?.Itemstack, caliber)) total += slot.Itemstack.StackSize;
                return true;
            });
            return total;
        }

        /// <summary>SERVER: removes up to <paramref name="max"/> matching rounds and returns how many were taken.</summary>
        public static int TakeAmmo(EntityAgent agent, string caliber, int max)
        {
            if (agent == null || max <= 0 || string.IsNullOrEmpty(caliber)) return 0;
            int taken = 0;
            WalkOwn(agent, slot =>
            {
                if (taken >= max) return false;
                if (!IsAmmoFor(slot?.Itemstack, caliber)) return true;
                int n = Math.Min(max - taken, slot.Itemstack.StackSize);
                slot.TakeOut(n);
                slot.MarkDirty();
                taken += n;
                return taken < max;
            });
            return taken;
        }

        /// <summary>The ammo item for a caliber ("modernarsenal:ammo-556"), or null if missing.</summary>
        public static Item AmmoItem(IWorldAccessor world, string caliber)
        {
            if (world == null || string.IsNullOrEmpty(caliber)) return null;
            return world.GetItem(new AssetLocation(ArsenalIds.ModId, "ammo-" + caliber));
        }

        /// <summary>
        /// SERVER: gives <paramref name="count"/> rounds back to the agent (e.g. unloading, removing an extended mag).
        /// Whatever does not fit is dropped at the agent's feet. Returns false if the ammo item does not exist.
        /// </summary>
        public static bool GiveAmmo(EntityAgent agent, string caliber, int count)
        {
            if (agent?.World == null || count <= 0) return true;
            Item item = AmmoItem(agent.World, caliber);
            if (item == null) return false;

            int maxStack = Math.Max(1, item.MaxStackSize);
            while (count > 0)
            {
                int n = Math.Min(count, maxStack);
                count -= n;
                var stack = new ItemStack(item, n);
                if (!agent.TryGiveItemStack(stack) || stack.StackSize > 0)
                {
                    if (stack.StackSize > 0) agent.World.SpawnItemEntity(stack, agent.Pos.XYZ.Add(0, 0.5, 0));
                }
            }
            return true;
        }
    }
}
