using System;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using System.Collections.Generic;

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

        /// <summary>Ammo type of a stack ("fmj" for the plain <c>ammo-&lt;caliber&gt;</c> item and for anything that is not typed ammo).</summary>
        public static string TypeOf(ItemStack stack)
        {
            JsonObject j = stack?.Collectible?.Attributes?["ammo"];
            if (j == null || !j.Exists) return AmmoTypes.Fmj;
            return AmmoTypes.Normalize(j["type"].AsString(AmmoTypes.Fmj));
        }

        /// <summary>Wear tier of the case a stack of rounds was reloaded from (0 = factory fresh ammo).</summary>
        public static int CaseTierOf(ItemStack stack) => Math.Max(0, Math.Min(CaseWear.MaxTier, stack?.Attributes?.GetInt(ArsenalAttr.CaseTier, 0) ?? 0));

        /// <summary>True when the stack is ammo of the caliber (and of the type when <paramref name="type"/> is not null).</summary>
        public static bool IsAmmoFor(ItemStack stack, string caliber, string type = null)
        {
            if (string.IsNullOrEmpty(caliber) || stack == null || stack.StackSize <= 0) return false;
            if (!string.Equals(CaliberOf(stack), caliber, StringComparison.OrdinalIgnoreCase)) return false;
            if (!AmmoTypes.Enabled && TypeOf(stack) != AmmoTypes.Fmj) return false;   // special ammo is inert while ammo types are disabled
            return type == null || TypeOf(stack) == AmmoTypes.Normalize(type);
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
        public static int CountAmmo(EntityAgent agent, string caliber, string type = null)
        {
            if (agent == null || string.IsNullOrEmpty(caliber)) return 0;
            int total = 0;
            WalkOwn(agent, slot =>
            {
                if (IsAmmoFor(slot?.Itemstack, caliber, type)) total += slot.Itemstack.StackSize;
                return true;
            });
            return total;
        }

        /// <summary>SERVER: removes up to <paramref name="max"/> matching rounds and returns how many were taken.</summary>
        public static int TakeAmmo(EntityAgent agent, string caliber, int max, string type = null) => TakeAmmo(agent, caliber, max, type, out _);

        /// <summary>As above; <paramref name="maxTier"/> is the highest case wear tier among the rounds taken (0 when all were fresh).</summary>
        public static int TakeAmmo(EntityAgent agent, string caliber, int max, string type, out int maxTier)
        {
            int tierSeen = 0;
            maxTier = 0;
            if (agent == null || max <= 0 || string.IsNullOrEmpty(caliber)) return 0;
            int taken = 0;
            WalkOwn(agent, slot =>
            {
                if (taken >= max) return false;
                if (!IsAmmoFor(slot?.Itemstack, caliber, type)) return true;
                int n = Math.Min(max - taken, slot.Itemstack.StackSize);
                tierSeen = Math.Max(tierSeen, CaseTierOf(slot.Itemstack));
                slot.TakeOut(n);
                slot.MarkDirty();
                taken += n;
                return taken < max;
            });
            maxTier = tierSeen;
            return taken;
        }

        /// <summary>The ammo item for a caliber ("modernarsenal:ammo-556"), or null if missing.</summary>
        public static Item AmmoItem(IWorldAccessor world, string caliber, string type = null)
        {
            if (world == null || string.IsNullOrEmpty(caliber)) return null;
            type = AmmoTypes.Normalize(type);
            return world.GetItem(new AssetLocation(ArsenalIds.ModId, type == AmmoTypes.Fmj ? "ammo-" + caliber : "ammo-" + caliber + "-" + type));
        }

        /// <summary>
        /// Types of the caliber the agent can load now (canonical order): those with rounds in the inventory, or every type that exists
        /// for the caliber in creative mode.
        /// </summary>
        public static List<string> AvailableTypes(EntityAgent agent, IWorldAccessor world, string caliber, bool creative)
        {
            var res = new List<string>();
            foreach (string t in AmmoTypes.TypesFor(world, caliber))
                if (creative || CountAmmo(agent, caliber, t) > 0) res.Add(t);
            return res;
        }

        /// <summary>
        /// SERVER: gives <paramref name="count"/> rounds back to the agent (e.g. unloading, removing an extended mag).
        /// Whatever does not fit is dropped at the agent's feet. Returns false if the ammo item does not exist.
        /// </summary>
        public static bool GiveAmmo(EntityAgent agent, string caliber, int count, string type = null, int caseTier = 0)
        {
            if (agent?.World == null || count <= 0) return true;
            Item item = AmmoItem(agent.World, caliber, type);
            if (item == null) return false;

            int maxStack = Math.Max(1, item.MaxStackSize);
            while (count > 0)
            {
                int n = Math.Min(count, maxStack);
                count -= n;
                var stack = new ItemStack(item, n);
                if (caseTier > 0) stack.Attributes.SetInt(ArsenalAttr.CaseTier, Math.Min(CaseWear.MaxTier, caseTier));
                if (!agent.TryGiveItemStack(stack) || stack.StackSize > 0)
                {
                    if (stack.StackSize > 0) agent.World.SpawnItemEntity(stack, agent.Pos.XYZ.Add(0, 0.5, 0));
                }
            }
            return true;
        }
    }
}
