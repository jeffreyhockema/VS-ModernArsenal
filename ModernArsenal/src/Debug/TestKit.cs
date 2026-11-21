using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using ModernArsenal.Firearms;
using ModernArsenal.Gunsmith;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug
{
    /// <summary>
    /// SERVER side giving helpers shared by <c>/arsenal kit</c> and the test menu. Items that do not fit in the
    /// receiver's inventory are dropped at their feet.
    /// </summary>
    public static class TestKit
    {
        private const string Domain = ArsenalIds.ModId;

        /// <summary>A gun loaded to a full (base) magazine.</summary>
        public static ItemStack LoadedGun(Item gun)
        {
            var stack = new ItemStack(gun);
            FirearmProps props = FirearmProps.FromStack(stack);
            if (props.Valid) GunStackUtil.SetAmmo(stack, props.MagSize);
            return stack;
        }

        /// <summary>The stacks of <c>/arsenal kit [part]</c> (part = all, guns, ammo or attachments).</summary>
        public static List<ItemStack> KitStacks(IWorldAccessor world, string part)
        {
            bool all = part == "all";
            var stacks = new List<ItemStack>();
            IEnumerable<Item> ours = world.Items.Where(i => i?.Code != null && i.Code.Domain == Domain);

            if (all || part == "guns")
            {
                foreach (Item gun in ours.Where(i => i is MAItemFirearm).OrderBy(i => i.Code.Path)) stacks.Add(LoadedGun(gun));
            }
            if (all || part == "ammo")
            {
                foreach (Item ammo in ours.Where(i => i.Code.Path.StartsWith("ammo-")).OrderBy(i => i.Code.Path))
                {
                    for (int n = 0; n < 2; n++) stacks.Add(new ItemStack(ammo, Math.Max(1, ammo.MaxStackSize)));
                }
            }
            if (all || part == "attachments")
            {
                foreach (Item att in ours.Where(i => i is MAItemAttachment).OrderBy(i => i.Code.Path)) stacks.Add(new ItemStack(att));
            }
            if (all)
            {
                AddItem(world, stacks, "grenade-frag", 8);
                AddItem(world, stacks, "grenade-flash", 8);
                AddItem(world, stacks, "gunkit", 1);
                AddItem(world, stacks, "gunkit", 1); // durability items do not stack
                Block bench = world.GetBlock(new AssetLocation(Domain, "gunsmithbench-north"));
                if (bench != null) stacks.Add(new ItemStack(bench));
                // gore targets (W4)
                foreach (string tc in new[] { "steeltarget-north", "geltarget", "melontarget" })
                {
                    Block tb = world.GetBlock(new AssetLocation(Domain, tc));
                    if (tb != null) stacks.Add(new ItemStack(tb, 2));
                }
            }
            return stacks;
        }

        public static void AddItem(IWorldAccessor world, List<ItemStack> into, string path, int qty)
        {
            Item item = world.GetItem(new AssetLocation(Domain, path));
            if (item != null) into.Add(new ItemStack(item, Math.Min(qty, Math.Max(1, item.MaxStackSize))));
        }

        /// <summary>Gives every stack; what does not fit is dropped at the receiver's feet. Returns how many stacks were dropped.</summary>
        public static int Give(IWorldAccessor world, Entity receiver, IEnumerable<ItemStack> stacks)
        {
            int dropped = 0;
            foreach (ItemStack stack in stacks)
            {
                receiver.TryGiveItemStack(stack); // moves what fits; the remainder stays in "stack"
                if (stack.StackSize > 0)
                {
                    world.SpawnItemEntity(stack, receiver.Pos.XYZ.Add(0, 0.25, 0));
                    dropped++;
                }
            }
            return dropped;
        }

        /// <summary>
        /// Puts a vanilla linen sack (cloth bag) into every EMPTY bag slot of the player's backpack inventory.
        /// Occupied bag slots are left alone. Slots 0-3 of InventoryPlayerBackpacks are the bag slots; MarkDirty
        /// triggers OnItemSlotModified, which reloads the bag contents and syncs to the client.
        /// </summary>
        public static int EquipBags(IWorldAccessor world, IServerPlayer player)
        {
            Item sack = world.GetItem(new AssetLocation("game", "linensack"));
            IInventory inv = player?.InventoryManager?.GetOwnInventory(GlobalConstants.backpackInvClassName);
            if (sack == null || inv == null) return 0;

            int equipped = 0;
            for (int i = 0; i < 4 && i < inv.Count; i++)
            {
                ItemSlot slot = inv[i];
                if (slot == null || !slot.Empty) continue;
                slot.Itemstack = new ItemStack(sack);
                slot.MarkDirty();
                equipped++;
            }
            return equipped;
        }

        /// <summary>
        /// Refills the held gun: full (effective) magazine, jam cleared, full durability.
        /// Returns false when the active slot does not hold a gun.
        /// </summary>
        public static bool RefillHeld(IWorldAccessor world, IServerPlayer player)
        {
            ItemSlot slot = player?.InventoryManager?.ActiveHotbarSlot;
            ItemStack stack = slot?.Itemstack;
            if (stack == null || !GunStackUtil.IsGun(stack)) return false;

            FirearmStats stats = FirearmStats.Compute(stack, world);
            GunStackUtil.SetAmmo(stack, Math.Max(stats.MagSize, stats.Base.MagSize));
            GunStackUtil.SetJammed(stack, false);
            int max = stack.Collectible.GetMaxDurability(stack);
            if (max > 0) stack.Collectible.SetDurability(stack, max);
            slot.MarkDirty();
            return true;
        }

        /// <summary>Ammo stacks of the held gun's caliber, up to <paramref name="maxStacks"/> that FIT (nothing is dropped). Returns the number of stacks given, or -1 when no gun is held.</summary>
        public static int MaxAmmoHeld(IWorldAccessor world, IServerPlayer player, int maxStacks)
        {
            ItemStack held = player?.InventoryManager?.ActiveHotbarSlot?.Itemstack;
            if (held == null || !GunStackUtil.IsGun(held)) return -1;
            Item ammo = AmmoUtil.AmmoItem(world, FirearmProps.FromStack(held).Caliber);
            if (ammo == null) return -1;

            int full = Math.Max(1, ammo.MaxStackSize);
            int given = 0;
            for (int i = 0; i < maxStacks; i++)
            {
                var stack = new ItemStack(ammo, full);
                player.Entity.TryGiveItemStack(stack);
                if (stack.StackSize > 0)
                {
                    if (stack.StackSize < full) given++; // a partial stack fit: the inventory is now full
                    break;
                }
                given++;
            }
            return given;
        }
    }
}
