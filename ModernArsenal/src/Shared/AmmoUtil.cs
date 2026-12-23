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

        /// <summary>
        /// v053-simpleammo: the caliber part of the rounds a gun of <paramref name="caliber"/> takes in this world: the class ("rifle") in a Simple Ammo world,
        /// else the caliber itself. Every lookup of this class (count, take, give, the ammo item, the type list) goes through it, so the guns, the reload,
        /// the HUD, unloading, the test menu and the casing recovery follow the world's mode without knowing about it.
        /// </summary>
        public static string AmmoKey(string caliber) => SimpleAmmoRules.KeyFor(caliber);

        /// <summary>True when the stack is ammo of the caliber (and of the type when <paramref name="type"/> is not null). In a Simple Ammo world: the caliber's class round.</summary>
        public static bool IsAmmoFor(ItemStack stack, string caliber, string type = null)
        {
            if (string.IsNullOrEmpty(caliber) || stack == null || stack.StackSize <= 0) return false;
            if (!string.Equals(CaliberOf(stack), AmmoKey(caliber), StringComparison.OrdinalIgnoreCase)) return false;
            if (!AmmoTypes.Enabled && TypeOf(stack) != AmmoTypes.Fmj) return false;   // special ammo is inert while ammo types are disabled
            return type == null || TypeOf(stack) == AmmoTypes.Normalize(type);
        }

        /// <summary>The player's own inventories ammo is counted, taken from and walked in.</summary>
        private static readonly string[] OwnInventories = { "hotbar", "backpack" };

        /// <summary>Walks only the player's own hotbar and backpack (not open chests, the crafting grid or the mouse slot).</summary>
        private static void WalkOwn(EntityAgent agent, System.Func<ItemSlot, bool> visit)
        {
            IPlayer p = (agent as EntityPlayer)?.Player;
            if (p?.InventoryManager == null) { agent.WalkInventory(s => s is ItemSlotCreative || visit(s)); return; }
            foreach (string cls in OwnInventories)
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
            // review-2026-12: the HUD counts several times a second: a plain index loop over the own inventories (no array, closure or enumerator per call)
            IPlayer p = (agent as EntityPlayer)?.Player;
            if (p?.InventoryManager != null)
            {
                for (int k = 0; k < OwnInventories.Length; k++)
                {
                    IInventory inv = p.InventoryManager.GetOwnInventory(OwnInventories[k]);
                    if (inv == null) continue;
                    int n = inv.Count;
                    for (int i = 0; i < n; i++)
                    {
                        ItemSlot s = inv[i];
                        if (s == null || s is ItemSlotCreative) continue;
                        if (IsAmmoFor(s.Itemstack, caliber, type)) total += s.Itemstack.StackSize;
                    }
                }
                return total;
            }
            WalkOwn(agent, slot =>
            {
                if (IsAmmoFor(slot?.Itemstack, caliber, type)) total += slot.Itemstack.StackSize;
                return true;
            });
            return total;
        }

        /// <summary>SERVER: removes up to <paramref name="max"/> matching rounds and returns how many were taken.</summary>
        public static int TakeAmmo(EntityAgent agent, string caliber, int max, string type = null) => TakeAmmo(agent, caliber, max, type, out _);

        /// <summary>As above; <paramref name="tiers"/> gets the case wear tier of the rounds taken, as (tier, count) runs in the order taken.</summary>
        public static int TakeAmmo(EntityAgent agent, string caliber, int max, string type, out List<(int tier, int count)> tiers)
        {
            var runs = new List<(int tier, int count)>();
            tiers = runs;
            if (agent == null || max <= 0 || string.IsNullOrEmpty(caliber)) return 0;
            int taken = 0;
            WalkOwn(agent, slot =>
            {
                if (taken >= max) return false;
                if (!IsAmmoFor(slot?.Itemstack, caliber, type)) return true;
                int n = Math.Min(max - taken, slot.Itemstack.StackSize);
                LoadedRounds.Append(runs, CaseTierOf(slot.Itemstack), n);
                slot.TakeOut(n);
                slot.MarkDirty();
                taken += n;
                return taken < max;
            });
            return taken;
        }

        /// <summary>The ammo item for a caliber ("modernarsenal:ammo-556"; in a Simple Ammo world the class round, "ammo-rifle"), or null if missing.</summary>
        public static Item AmmoItem(IWorldAccessor world, string caliber, string type = null) => AmmoItemOf(world, AmmoKey(caliber), type);

        /// <summary>The ammo item of exactly this caliber or class key, whatever the world's mode ("556" gives ammo-556, "rifle" ammo-rifle).</summary>
        public static Item AmmoItemOf(IWorldAccessor world, string caliber, string type = null)
        {
            if (world == null || string.IsNullOrEmpty(caliber)) return null;
            type = AmmoTypes.Normalize(type);
            if (type == CorrodedRounds.Type) return world.GetItem(new AssetLocation(ArsenalIds.ModId, CorrodedRounds.ItemPath(caliber)));   // v07-bridge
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

        /// <summary>SERVER: gives rounds back with their case wear: one stack per tier (factory rounds keep stacking with factory ammo).</summary>
        public static void GiveRounds(EntityAgent agent, string caliber, string type, List<(int tier, int count)> runs)
        {
            int[] per = LoadedRounds.PerTier(runs);
            for (int t = 0; t < per.Length; t++) if (per[t] > 0) GiveAmmo(agent, caliber, per[t], type, t);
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
