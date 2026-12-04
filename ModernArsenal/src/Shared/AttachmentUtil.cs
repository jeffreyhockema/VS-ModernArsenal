using System.Collections.Generic;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// Reads/writes the attachments stored on a gun stack (tree attribute "ma:attach": slot name -> ItemStack).
    /// Works on both sides. Mutating methods do NOT mark slots dirty; callers do (slot.MarkDirty()).
    /// </summary>
    public static class AttachmentUtil
    {
        /// <summary>
        /// Returns the installed attachment stack (resolved, StackSize 1) or null. Needs a world to resolve item ids.
        /// v052-nolaser: an entry that is no usable attachment any more (an attachment removed from the mod, such as the laser: VS resolves
        /// it to a "missing" placeholder item) reads as an empty slot (<see cref="AttachmentMigration.IsStale"/>; the server strips it).
        /// </summary>
        public static ItemStack GetAttachment(ItemStack gun, string slot, IWorldAccessor world)
        {
            if (gun?.Attributes == null || slot == null) return null;
            ITreeAttribute tree = gun.Attributes.GetTreeAttribute(ArsenalAttr.Attach);
            if (tree == null || !tree.HasAttribute(slot)) return null;

            ItemStack stack = (tree[slot] as ItemstackAttribute)?.value;   // v052-nolaser: a damaged entry of another type reads as empty (GetItemstack would throw)
            if (stack == null) return null;
            if (stack.Collectible == null)
            {
                if (world == null || !stack.ResolveBlockOrItem(world)) return null;
            }
            return AttachmentMigration.IsStale(stack, world) ? null : stack;
        }

        /// <summary>Installs (att != null) or removes (att == null) the attachment in <paramref name="slot"/>. Stores a 1-item copy.</summary>
        public static void SetAttachment(ItemStack gun, string slot, ItemStack att)
        {
            if (gun?.Attributes == null || slot == null) return;

            if (att == null)
            {
                ITreeAttribute existing = gun.Attributes.GetTreeAttribute(ArsenalAttr.Attach);
                if (existing == null) return;
                existing.RemoveAttribute(slot);
                // Keep stacks without attachments attribute-identical so they still merge/compare equal.
                if (existing.Count == 0) gun.Attributes.RemoveAttribute(ArsenalAttr.Attach);
                return;
            }

            ITreeAttribute tree = gun.Attributes.GetOrAddTreeAttribute(ArsenalAttr.Attach);
            ItemStack copy = att.Clone();
            copy.StackSize = 1;
            tree.SetItemstack(slot, copy);
        }

        /// <summary>True when at least one attachment is installed (cheap; does not resolve).</summary>
        public static bool HasAnyAttachment(ItemStack gun)
        {
            ITreeAttribute tree = gun?.Attributes?.GetTreeAttribute(ArsenalAttr.Attach);
            return tree != null && tree.Count > 0;
        }

        /// <summary>
        /// Can <paramref name="att"/> be installed on <paramref name="gun"/> right now?
        /// Reasons (lang keys): attach-err-slot = gun has no such slot, attach-err-incompatible = not an attachment or
        /// wrong gun category, attach-err-occupied = that slot already holds an attachment.
        /// </summary>
        public static bool CanAttach(ItemStack gun, ItemStack att, out string reasonLangKey, IWorldAccessor world = null)
        {
            reasonLangKey = null;

            FirearmProps gp = FirearmProps.FromStack(gun);
            AttachmentProps ap = AttachmentProps.FromStack(att);
            if (!gp.Valid || !ap.Valid)
            {
                reasonLangKey = ArsenalIds.LangAttachErrIncompatible;
                return false;
            }

            // Slot must exist on the gun. Integral-scope guns have no usable optic slot even if one is listed.
            bool hasSlot = gp.HasAttachmentSlot(ap.Slot) && !(ap.Slot == ArsenalAttr.SlotOptic && gp.IntegralScope);
            if (!hasSlot)
            {
                reasonLangKey = ArsenalIds.LangAttachErrSlot;
                return false;
            }

            if (!ap.FitsCategory(gp.Category))
            {
                reasonLangKey = ArsenalIds.LangAttachErrIncompatible;
                return false;
            }
            // v06-bayonet / v06-launchers: some attachments only fit particular guns (attachment.compatibleGuns: the 6Kh2 bayonet the AK-47,
            // the M9 bayonet and the M203 the M4A1). One attribute and one rule since the v0.6 integration (AttachmentProps.FitsGun).
            if (!ap.FitsGun(gp.GunId))
            {
                reasonLangKey = ArsenalIds.LangAttachErrIncompatible;
                return false;
            }

            ITreeAttribute tree = gun.Attributes?.GetTreeAttribute(ArsenalAttr.Attach);
            if (tree != null && tree.HasAttribute(ap.Slot) && !AttachmentMigration.IsStaleEntry(tree, ap.Slot, world))   // v052-nolaser: a stale entry (removed attachment) is no obstacle
            {
                reasonLangKey = ArsenalIds.LangAttachErrOccupied;
                return false;
            }

            // v06-bayonet: a bayonet occupies the muzzle (ring over the flash hider), so it excludes a muzzle device and vice versa
            if (BayonetRules.Conflict(ap.Slot, ap.BlocksSlots, InstalledBlocks(gun, world)) != null)
            {
                reasonLangKey = ArsenalIds.LangAttachErrConflict;
                return false;
            }
            return true;
        }

        /// <summary>v06-bayonet: slot + blocked slots of every installed attachment.</summary>
        private static List<SlotBlock> InstalledBlocks(ItemStack gun, IWorldAccessor world)
        {
            var list = new List<SlotBlock>();
            ITreeAttribute tree = gun?.Attributes?.GetTreeAttribute(ArsenalAttr.Attach);
            if (tree == null) return list;
            foreach (string slot in ArsenalAttr.Slots)
            {
                ItemStack s = tree.HasAttribute(slot) ? GetAttachment(gun, slot, world) : null;
                if (s?.Collectible == null) continue;
                list.Add(new SlotBlock(slot, AttachmentProps.FromStack(s).BlocksSlots));
            }
            return list;
        }

        /// <summary>
        /// Stable key of the installed attachments for mesh caching, in slot order optic|muzzle|magazine|underbarrel|bayonet,
        /// e.g. "acog|suppressor||foregrip" (empty slot = empty segment). Returns "" when nothing is installed.
        /// Does not need a world (falls back to the numeric id for unresolved stacks).
        /// </summary>
        public static string CacheKey(ItemStack gun)
        {
            ITreeAttribute tree = gun?.Attributes?.GetTreeAttribute(ArsenalAttr.Attach);
            if (tree == null || tree.Count == 0) return "";

            var sb = new StringBuilder();
            // v06-bayonet: the key keeps its four-slot shape for guns without a bayonet (the bayonet segment is appended only when present)
            bool bayonet = tree.HasAttribute(ArsenalAttr.SlotBayonet) && tree.GetItemstack(ArsenalAttr.SlotBayonet) != null;
            for (int i = 0; i < ArsenalAttr.Slots.Length; i++)
            {
                if (ArsenalAttr.Slots[i] == ArsenalAttr.SlotBayonet && !bayonet) continue;
                if (i > 0) sb.Append('|');
                ItemStack s = tree.HasAttribute(ArsenalAttr.Slots[i]) ? tree.GetItemstack(ArsenalAttr.Slots[i]) : null;
                if (s == null) continue;

                string name = s.Collectible?.Code?.Path;
                if (name == null) name = "#" + s.Id;
                else if (name.StartsWith(ArsenalIds.AttachmentCodePrefix)) name = name.Substring(ArsenalIds.AttachmentCodePrefix.Length);
                sb.Append(name);
            }
            return sb.ToString();
        }
    }
}
