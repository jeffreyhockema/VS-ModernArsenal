using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// 0.520 (user decision 2026-12-04): an attachment can stop fitting a gun it used to fit. The laser sight no longer fits the
    /// Thompson, the Winchester Model 21 and the S&amp;W Model 27 (<c>attachment.excludeGuns</c>: lasers came in the 1960s), but a gun
    /// from an older save can still carry one in its <c>ma:attach</c> tree.
    /// <para>
    /// Rule: an installed attachment is retired from a gun when it is a valid attachment and its <c>excludeGuns</c> names that gun.
    /// The SERVER takes it off and gives it back to the player (or drops it) when the gun is held, before any shot or action, and when
    /// the gun is on a Gunsmith Bench. Only <c>excludeGuns</c> counts: other rules (slot, category, conflicts) are not re-judged here, so a
    /// gun that is legal today is never changed. An excluded attachment must not change the magazine size or carry a launcher (the
    /// laser does neither), because taking it off here does not hand back surplus rounds.
    /// </para>
    /// </summary>
    public static class AttachmentMigration
    {
        /// <summary>True when the installed attachment <paramref name="att"/> no longer fits the gun <paramref name="gunId"/>.</summary>
        public static bool IsRetired(ItemStack att, string gunId)
        {
            if (att?.Collectible == null || gunId == null) return false;
            AttachmentProps ap = AttachmentProps.FromStack(att);
            return ap.Valid && ap.Excludes(gunId);
        }

        /// <summary>
        /// Takes every retired attachment off the gun (the tree attribute goes when it ends up empty, as with
        /// <see cref="AttachmentUtil.SetAttachment"/>) and returns them, one stack each, or null when none was retired.
        /// The caller marks the slot dirty and gives the stacks back.
        /// </summary>
        public static List<ItemStack> TakeOffRetired(ItemStack gun, IWorldAccessor world)
        {
            ITreeAttribute tree = gun?.Attributes?.GetTreeAttribute(ArsenalAttr.Attach);
            if (tree == null || tree.Count == 0) return null;
            FirearmProps gp = FirearmProps.FromStack(gun);
            if (!gp.Valid || gp.GunId == null) return null;
            List<(string slot, ItemStack att)> retired = null;
            foreach (string slot in ArsenalAttr.Slots)
            {
                if (!tree.HasAttribute(slot)) continue;
                ItemStack att = AttachmentUtil.GetAttachment(gun, slot, world);
                if (!IsRetired(att, gp.GunId)) continue;
                (retired ??= new List<(string, ItemStack)>()).Add((slot, att));
            }
            if (retired == null) return null;
            var back = new List<ItemStack>(retired.Count);
            foreach (var (slot, att) in retired)
            {
                AttachmentUtil.SetAttachment(gun, slot, null);
                ItemStack copy = att.Clone();
                copy.StackSize = 1;
                back.Add(copy);
            }
            return back;
        }
    }
}
