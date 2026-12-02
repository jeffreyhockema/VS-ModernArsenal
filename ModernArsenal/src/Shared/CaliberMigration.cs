using System.Collections.Generic;
using Vintagestory.API.Common;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// 0.520 (v052-303): guns whose caliber changed in an update keep their item code (saves keep the gun), but the rounds already in
    /// them belong to the OLD caliber. The Lewis gun was a .30-06 gun in 0.520.0-pre.1 / pre.2 and is the .303 British Mk I since pre.3.
    /// <para>
    /// Rule: for a tracked gun every load writes the caliber of its rounds into the stack (<see cref="AttrLoadedCaliber"/>, set by
    /// <see cref="GunStackUtil.SetAmmo"/>). A tracked gun holding rounds without that attribute (loaded before the change), or with another
    /// caliber in it, has stale rounds: the SERVER takes them out and gives them back as rounds of the old caliber (with their ammo
    /// type and case wear; what does not fit in the inventory is dropped at the player's feet) the moment the player holds the gun, and
    /// again before any shot or action. The client never predicts a shot from stale rounds (<see cref="HasStaleRounds"/> reads as empty).
    /// Untracked guns are never touched and carry no extra attribute.
    /// </para>
    /// </summary>
    public static class CaliberMigration
    {
        /// <summary>string: caliber of the rounds in a tracked gun (absent = never loaded since the change, or empty).</summary>
        public const string AttrLoadedCaliber = "ma:lcal";

        /// <summary>Gun id -> the caliber its rounds had before the change.</summary>
        public static readonly IReadOnlyDictionary<string, string> OldCaliber = new Dictionary<string, string>
        {
            ["lewis"] = "3006",   // 0.520.0-pre.3: Lewis gun U.S. M1917 (.30-06) -> British Mk I (.303 British)
        };

        public static bool Tracks(string gunId) => gunId != null && OldCaliber.ContainsKey(gunId);

        /// <summary>
        /// Pure rule: the caliber of rounds that no longer fit the gun, or null when there are none.
        /// <paramref name="loadedCaliber"/> is the stack's <see cref="AttrLoadedCaliber"/> (null when absent).
        /// </summary>
        public static string StaleCaliber(string gunId, string currentCaliber, int ammo, string loadedCaliber)
        {
            if (ammo <= 0 || !Tracks(gunId) || string.IsNullOrEmpty(currentCaliber)) return null;
            if (loadedCaliber == currentCaliber) return null;
            return string.IsNullOrEmpty(loadedCaliber) ? OldCaliber[gunId] : loadedCaliber;
        }

        public static string StaleCaliber(ItemStack stack)
        {
            if (stack?.Attributes == null) return null;
            FirearmProps p = FirearmProps.FromStack(stack);
            if (!p.Valid || !Tracks(p.GunId)) return null;
            return StaleCaliber(p.GunId, p.Caliber, GunStackUtil.GetAmmo(stack), stack.Attributes.GetString(AttrLoadedCaliber, null));
        }

        public static bool HasStaleRounds(ItemStack stack) => StaleCaliber(stack) != null;

        /// <summary>Called by <see cref="GunStackUtil.SetAmmo"/>: a tracked gun records the caliber of its rounds (removed when empty).</summary>
        public static void NoteAmmo(ItemStack stack, int ammo)
        {
            if (stack?.Attributes == null) return;
            FirearmProps p = FirearmProps.FromStack(stack);
            if (!p.Valid || !Tracks(p.GunId)) return;
            if (ammo > 0) stack.Attributes.SetString(AttrLoadedCaliber, p.Caliber);
            else stack.Attributes.RemoveAttribute(AttrLoadedCaliber);
        }

        /// <summary>
        /// SERVER: takes stale rounds out of the gun and gives them back as rounds of their own caliber (type and case wear kept; dropped
        /// when the inventory is full). Creative players get nothing back. Returns (caliber, count) of the rounds taken out, or null.
        /// </summary>
        public static (string caliber, int count)? Unload(EntityAgent agent, ItemStack stack, bool creative)
        {
            string cal = StaleCaliber(stack);
            if (cal == null) return null;
            int n = GunStackUtil.GetAmmo(stack);
            if (!creative && agent != null) AmmoUtil.GiveRounds(agent, cal, GunStackUtil.GetLoadedType(stack), GunStackUtil.GetLoadedRounds(stack));
            GunStackUtil.SetAmmo(stack, 0);
            GunStackUtil.SetLoadedRounds(stack, null);
            GunStackUtil.SetLoadedType(stack, null);
            GunStackUtil.SetJammed(stack, false);   // a stuck .30-06 round comes out with the rest
            return (cal, n);
        }
    }
}
