using System;
using ModernArsenal.Config;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Gunsmith
{
    /// <summary>
    /// v0.700: cutting a gun down at the Gunsmith Bench. A gun whose <c>attributes.firearm.sawOff</c> names another gun (the Winchester 21 -> the sawn-off)
    /// becomes that gun: same stack attributes (loaded shells, spent hulls, wear, jam), the same share of its condition. Needs a saw the player
    /// carries (hotbar or bags), which loses <see cref="SawWear"/> durability. Attachments must be off first. There is no way back.
    /// </summary>
    public static class SawOff
    {
        /// <summary>Durability the cut costs the saw.</summary>
        public const int SawWear = 10;
        private const string DurabilityKey = "durability";

        /// <summary>Why the gun cannot be cut now (a lang key without its domain), or null. Used by the server and, as a hint, by the dialog.</summary>
        public static string Problem(ItemStack gun, IWorldAccessor world, bool hasSaw)
        {
            if (gun == null) return "bench-err-no-gun";
            Item target = Target(gun, world);
            if (target == null) return "bench-err-saw-nogun";
            if (ArsenalConfig.Current.IsGunDisabled(FirearmProps.FromCollectible(target).GunId)) return "gun-disabled";
            if (AttachmentUtil.HasAnyAttachment(gun)) return "bench-err-saw-attachments";
            return hasSaw ? null : "bench-err-saw-nosaw";
        }

        /// <summary>True for a gun that can be cut down at all (the dialog shows the button for these only).</summary>
        public static bool CanEver(ItemStack gun) => gun != null && FirearmProps.FromStack(gun).SawOff != null;

        private static Item Target(ItemStack gun, IWorldAccessor world)
        {
            string code = FirearmProps.FromStack(gun).SawOff;
            return code == null ? null : world?.GetItem(new AssetLocation(code));
        }

        /// <summary>The cut-down gun (a new stack), or null when the gun has no cut-down version.</summary>
        public static ItemStack Cut(ItemStack gun, IWorldAccessor world)
        {
            Item target = gun == null ? null : Target(gun, world);
            if (target == null) return null;
            var made = new ItemStack(target, 1) { Attributes = gun.Attributes.Clone() };
            int max = gun.Collectible.GetMaxDurability(gun), newMax = target.GetMaxDurability(made);
            if (made.Attributes.HasAttribute(DurabilityKey))
                made.Attributes.SetInt(DurabilityKey, ScaleDurability(gun.Attributes.GetInt(DurabilityKey, max), max, newMax));
            return made;
        }

        /// <summary>The same share of the new maximum; a broken gun stays broken and a working one keeps at least 1.</summary>
        public static int ScaleDurability(int current, int max, int newMax)
        {
            if (max <= 0 || newMax <= 0) return Math.Max(0, newMax);
            if (current <= 0) return 0;
            return Math.Clamp((int)Math.Round((double)current * newMax / max), 1, newMax);
        }

        /// <summary>The first saw in the player's hotbar or bags, or null.</summary>
        public static ItemSlot FindSaw(IPlayer player)
        {
            foreach (string cls in new[] { GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName })
            {
                IInventory inv = player?.InventoryManager?.GetOwnInventory(cls);
                if (inv == null) continue;
                foreach (ItemSlot s in inv)
                    if (s != null && !s.Empty && s.Itemstack.Collectible.GetTool(s) == EnumTool.Saw) return s;
            }
            return null;
        }
    }
}
