using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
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

        /// <summary>Ammo type of the rounds in the gun ("fmj" when never set). Server-written.</summary>
        public static string GetLoadedType(ItemStack stack) => AmmoTypes.Normalize(stack?.Attributes?.GetString(ArsenalAttr.LoadedType, null));

        public static void SetLoadedType(ItemStack stack, string type)
        {
            type = AmmoTypes.Normalize(type);
            if (stack?.Attributes == null) return;
            if (type == AmmoTypes.Fmj) stack.Attributes.RemoveAttribute(ArsenalAttr.LoadedType);
            else stack.Attributes.SetString(ArsenalAttr.LoadedType, type);
        }

        /// <summary>Case wear of the rounds in the gun: (tier, count) runs in firing order, summing to the ammo count (<see cref="LoadedRounds"/>).</summary>
        public static List<(int tier, int count)> GetLoadedRounds(ItemStack stack)
        {
            int[] flat = (stack?.Attributes?[ArsenalAttr.LoadedTiers] as IntArrayAttribute)?.value;
            return LoadedRounds.Read(flat, stack?.Attributes?.GetInt(ArsenalAttr.LoadedTier, 0) ?? 0, GetAmmo(stack));
        }

        /// <summary>Stores the runs (server). Call it after any change of the rounds; the pre-v0.500 single tier attribute is removed.</summary>
        public static void SetLoadedRounds(ItemStack stack, List<(int tier, int count)> runs)
        {
            if (stack?.Attributes == null) return;
            stack.Attributes.RemoveAttribute(ArsenalAttr.LoadedTier);
            int[] flat = runs == null ? null : LoadedRounds.Write(runs);
            if (flat == null) stack.Attributes.RemoveAttribute(ArsenalAttr.LoadedTiers);
            else stack.Attributes[ArsenalAttr.LoadedTiers] = new IntArrayAttribute(flat);
        }

        /// <summary>Case wear tier of the round that fires next (0 = factory ammo).</summary>
        public static int GetLoadedTier(ItemStack stack) => LoadedRounds.Next(GetLoadedRounds(stack));

        /// <summary>Dev harness: every round in the gun gets this case tier.</summary>
        public static void SetLoadedTier(ItemStack stack, int tier)
        {
            var runs = new List<(int tier, int count)>();
            LoadedRounds.Append(runs, tier, GetAmmo(stack));
            SetLoadedRounds(stack, runs);
        }

        /// <summary>SERVER: one round leaves the gun (a shot): the ammo count drops by one; returns the case tier of that round.</summary>
        public static int ConsumeRound(ItemStack stack)
        {
            List<(int tier, int count)> runs = GetLoadedRounds(stack);
            int tier = LoadedRounds.TakeFront(runs);
            SetAmmo(stack, GetAmmo(stack) - 1);
            SetLoadedRounds(stack, runs);
            return tier;
        }

        /// <summary>Ammo type the next reload loads ("fmj" when never set). Server-written.</summary>
        public static string GetSelectedType(ItemStack stack) => AmmoTypes.Normalize(stack?.Attributes?.GetString(ArsenalAttr.SelectedType, null));

        public static void SetSelectedType(ItemStack stack, string type)
        {
            type = AmmoTypes.Normalize(type);
            if (stack?.Attributes == null) return;
            if (type == AmmoTypes.Fmj) stack.Attributes.RemoveAttribute(ArsenalAttr.SelectedType);
            else stack.Attributes.SetString(ArsenalAttr.SelectedType, type);
        }

        /// <summary>The type whose numbers apply to this gun now: the loaded rounds, or the selected type while the gun is empty. Always "fmj" when ammo types are disabled.</summary>
        public static string EffectiveType(ItemStack stack)
        {
            if (!AmmoTypes.Enabled) return AmmoTypes.Fmj;
            return GetAmmo(stack) > 0 ? GetLoadedType(stack) : GetSelectedType(stack);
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

        /// <summary>Extra jam chance per shot of a gun carrying ma:worn.</summary>
        public const float WornJamBonus = 0.02f;

        /// <summary>DESIGN section 4: chance = 0.002 * (1/reliability) + 0.06 * (1 - dur/maxDur)^2.</summary>
        public static float JamChance(ItemStack stack, FirearmProps props)
        {
            // With durability disabled no wear is applied, so leftover wear from before the switch must not raise the jam chance.
            float wear = ArsenalConfig.Current.EnableDurability ? 1f - DurabilityFraction(stack) : 0f;
            float worn = stack?.Attributes?.GetBool(ArsenalAttr.Worn, false) == true ? WornJamBonus : 0f;   // restored from rust, not yet fully repaired
            return 0.002f / Math.Max(0.05f, props.Reliability) + 0.06f * wear * wear + worn;
        }
    }
}
