using System;
using Vintagestory.API.Common;
using ModernArsenal.Config;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// Typed access to a gun stack's runtime attributes (ArsenalAttr keys). Safe on null stacks.
    /// Only the SERVER writes gameplay values (ammo, jam, mode, seq); client writes are overwritten by the next sync.
    /// </summary>
    public static class GunStackUtil
    {
        public static bool IsGun(ItemStack stack) => stack != null && FirearmProps.FromStack(stack).Valid;

        public static int GetAmmo(ItemStack stack) => stack?.Attributes?.GetInt(ArsenalAttr.Ammo, 0) ?? 0;

        public static void SetAmmo(ItemStack stack, int value)
        {
            stack?.Attributes?.SetInt(ArsenalAttr.Ammo, Math.Max(0, value));
        }

        public static int GetModeIndex(ItemStack stack) => stack?.Attributes?.GetInt(ArsenalAttr.Mode, 0) ?? 0;

        public static void SetModeIndex(ItemStack stack, int value)
        {
            stack?.Attributes?.SetInt(ArsenalAttr.Mode, value);
        }

        /// <summary>Current fire mode name ("auto" | "burst" | "semi").</summary>
        public static string GetMode(ItemStack stack, FirearmProps props) => props.ModeAt(GetModeIndex(stack));

        public static bool IsJammed(ItemStack stack) => stack?.Attributes?.GetBool(ArsenalAttr.Jammed, false) ?? false;

        public static void SetJammed(ItemStack stack, bool jammed)
        {
            if (stack?.Attributes == null) return;
            if (jammed) stack.Attributes.SetBool(ArsenalAttr.Jammed, true);
            else stack.Attributes.RemoveAttribute(ArsenalAttr.Jammed);
        }

        public static int GetSeq(ItemStack stack) => stack?.Attributes?.GetInt(ArsenalAttr.Seq, 0) ?? 0;

        public static void SetSeq(ItemStack stack, int seq)
        {
            stack?.Attributes?.SetInt(ArsenalAttr.Seq, seq);
        }

        /// <summary>Broken = durability enabled and worn down to 0. Broken guns are never destroyed, only repaired at the bench.</summary>
        public static bool IsBroken(ItemStack stack)
        {
            if (stack?.Collectible == null || !ArsenalConfig.Current.EnableDurability) return false;
            if (stack.Collectible.GetMaxDurability(stack) <= 0) return false;
            return stack.Collectible.GetRemainingDurability(stack) <= 0;
        }

        /// <summary>Remaining durability as 0..1 (1 when the item has no durability).</summary>
        public static float DurabilityFraction(ItemStack stack)
        {
            if (stack?.Collectible == null) return 1f;
            int max = stack.Collectible.GetMaxDurability(stack);
            if (max <= 0) return 1f;
            return Math.Clamp(stack.Collectible.GetRemainingDurability(stack) / (float)max, 0f, 1f);
        }

        /// <summary>DESIGN section 4: chance = 0.002 * (1/reliability) + 0.06 * (1 - dur/maxDur)^2.</summary>
        public static float JamChance(ItemStack stack, FirearmProps props)
        {
            // With durability disabled no wear is applied, so leftover wear from before the switch must not raise the jam chance.
            float wear = ArsenalConfig.Current.EnableDurability ? 1f - DurabilityFraction(stack) : 0f;
            return 0.002f / Math.Max(0.05f, props.Reliability) + 0.06f * wear * wear;
        }
    }
}
