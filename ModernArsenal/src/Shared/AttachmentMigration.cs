using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// 0.520 (v052-nolaser): attachments that were removed from the mod (the laser sight, 0.520.0-pre.3) can still sit in a gun's
    /// <c>ma:attach</c> tree in an old save. VS 1.22.7 keeps the item id of a removed item reserved and resolves it to a placeholder
    /// item (<c>CollectibleObject.IsMissing</c>, no attributes; <c>ServerSystemItemIdRemapper.RemapItems</c> / <c>FillMissingItem</c>), so
    /// such an entry resolves but is not an attachment any more.
    /// <para>
    /// Rule: an entry is stale when it holds no item stack, when the item id no longer resolves, when it resolves to a missing
    /// placeholder, or when the item is not an attachment (no <c>attributes.attachment</c>). Every reader ignores stale entries
    /// (<see cref="AttachmentUtil.GetAttachment"/> returns null for them); the SERVER removes them (<see cref="Strip"/>) when the gun is
    /// held, before any shot or action, and when the gun is put on (or loaded with) a Gunsmith Bench. Nothing is given back: the
    /// removed item no longer exists.
    /// </para>
    /// </summary>
    public static class AttachmentMigration
    {
        /// <summary>
        /// True when <paramref name="att"/> (an installed attachment or a bench slot's stack) is not a usable attachment.
        /// An unresolved stack is only judged with a world (without one it is assumed usable: no data is dropped on a guess).
        /// </summary>
        public static bool IsStale(ItemStack att, IWorldAccessor world)
        {
            if (att == null) return true;
            if (att.Collectible == null)
            {
                if (world == null) return false;
                if (!att.ResolveBlockOrItem(world)) return true;
            }
            if (att.Collectible == null || att.Collectible.IsMissing) return true;
            return !AttachmentProps.FromStack(att).Valid;
        }

        /// <summary>True when the entry <paramref name="slot"/> of the gun's tree exists and is stale (false when the slot is empty).</summary>
        public static bool IsStaleEntry(ITreeAttribute tree, string slot, IWorldAccessor world)
        {
            if (tree == null || slot == null || !tree.HasAttribute(slot)) return false;
            if (tree[slot] is not ItemstackAttribute ia) return true;
            return IsStale(ia.value, world);
        }

        /// <summary>
        /// Removes every stale entry from the gun's attachment tree (the tree attribute itself goes when it ends up empty, as with
        /// <see cref="AttachmentUtil.SetAttachment"/>). Returns what was removed as "slot=code" (the code is the item code path, or "#id"
        /// when the id no longer resolves), or null when nothing was stale. The caller marks the slot dirty.
        /// </summary>
        public static List<string> Strip(ItemStack gun, IWorldAccessor world)
        {
            ITreeAttribute tree = gun?.Attributes?.GetTreeAttribute(ArsenalAttr.Attach);
            if (tree == null || tree.Count == 0) return null;
            List<string> removed = null;
            foreach (string slot in ArsenalAttr.Slots)
            {
                if (!IsStaleEntry(tree, slot, world)) continue;
                ItemStack s = (tree[slot] as ItemstackAttribute)?.value;
                string code = s?.Collectible?.Code?.Path ?? (s != null ? "#" + s.Id : "?");
                (removed ??= new List<string>()).Add(slot + "=" + code);
            }
            if (removed == null) return null;
            foreach (string r in removed) AttachmentUtil.SetAttachment(gun, r.Substring(0, r.IndexOf('=')), null);
            return removed;
        }

        /// <summary>The removed attachment's display name for the chat line: the code without "attachment-" ("laser"), or the raw entry.</summary>
        public static string ShortName(string removedEntry)
        {
            if (string.IsNullOrEmpty(removedEntry)) return "?";
            int eq = removedEntry.IndexOf('=');
            string code = eq >= 0 ? removedEntry.Substring(eq + 1) : removedEntry;
            return code.StartsWith(ArsenalIds.AttachmentCodePrefix) ? code.Substring(ArsenalIds.AttachmentCodePrefix.Length) : code;
        }
    }
}
