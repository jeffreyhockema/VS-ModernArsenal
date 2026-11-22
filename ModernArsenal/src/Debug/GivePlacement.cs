using System;

namespace ModernArsenal.Debug
{
    /// <summary>Pure "which inventory area does a given item prefer" decision for the test menu and /arsenal kit.</summary>
    public static class GivePlacement
    {
        public enum Area { Hotbar, Backpack }

        /// <summary>Guns and thrown grenades are wielded, so they prefer a hotbar slot. Everything else prefers the backpack.</summary>
        public static bool PrefersHotbar(bool isGun, string path)
        {
            if (isGun) return true;
            return path != null && path.StartsWith("grenade-", StringComparison.Ordinal);
        }

        /// <summary>Preferred area first, the other area as fallback.</summary>
        public static Area[] Order(bool prefersHotbar)
            => prefersHotbar ? new[] { Area.Hotbar, Area.Backpack } : new[] { Area.Backpack, Area.Hotbar };

        /// <summary>Index of the first backpack slot that holds ordinary items (slots 0-3 are the bag slots).</summary>
        public const int BackpackFirstItemSlot = 4;
    }
}
