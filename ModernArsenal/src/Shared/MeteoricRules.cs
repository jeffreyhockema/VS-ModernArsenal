using System;
using System.Collections.Generic;
using Vintagestory.API.Common;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v053-meteoric: meteoric iron gun parts. Vanilla puts meteoric iron at metal tier 3 with iron, so the anvil makes the IRON variant
    /// of every iron-tier part (barrels, receivers, mechanism) from a meteoric iron ingot (recipes/smithing/gunpart-*-meteoric.json),
    /// marked with the stack attribute <see cref="ArsenalAttr.Meteoric"/>. Being the iron item, a meteoric part is iron tier everywhere
    /// (gun recipes, rusted restoration, era rules) with no rule of its own; steel guns still need steel.
    ///
    /// The payoff is a look only: a gun built (grid recipe) or restored (bench) with meteoric parts ONLY carries the same attribute, and
    /// the renderers give its metal a faint blue-grey (CamoUtil). No stat reads it.
    /// </summary>
    public static class MeteoricRules
    {
        /// <summary>The attribute is set on this stack.</summary>
        public static bool IsMeteoric(ItemStack s) => s?.Attributes != null && s.Attributes.GetBool(ArsenalAttr.Meteoric, false);

        /// <summary>Sets (or removes) the mark.</summary>
        public static void Mark(ItemStack s, bool meteoric)
        {
            if (s?.Attributes == null) return;
            if (meteoric) s.Attributes.SetBool(ArsenalAttr.Meteoric, true);
            else s.Attributes.RemoveAttribute(ArsenalAttr.Meteoric);
        }

        /// <summary>
        /// A metal gun part of this mod (a barrel, receiver, mechanism or launch tube of any metal, or a rusted part from the ruins).
        /// Stock, grip, lens and everything else are not.
        /// </summary>
        public static bool IsMetalPart(ItemStack s)
        {
            AssetLocation code = s?.Collectible?.Code;
            if (code == null || code.Domain != ArsenalIds.ModId) return false;
            return IsMetalPartPath(code.Path);
        }

        public static bool IsMetalPartPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            if (path.StartsWith(Restoration.RestoreRules.RustedPartPrefix, StringComparison.Ordinal)) return true;
            if (!path.StartsWith("gunpart-", StringComparison.Ordinal)) return false;
            return path.StartsWith("gunpart-barrel", StringComparison.Ordinal) || path.StartsWith("gunpart-receiver", StringComparison.Ordinal)
                || path.StartsWith("gunpart-mechanism-", StringComparison.Ordinal) || path.StartsWith("gunpart-launchtube-", StringComparison.Ordinal);
        }

        /// <summary>
        /// The gun made from these inputs is a meteoric gun: it has at least one metal part and EVERY metal part is meteoric (a steel
        /// barrel or a rusted mechanism in the mix makes a plain gun: the tint covers all the metal, so it must not claim parts it lacks).
        /// Null stacks and non-metal inputs (stock, grip, fat, the kit) are ignored.
        /// </summary>
        public static bool BuiltFromMeteoric(IEnumerable<ItemStack> inputs)
        {
            if (inputs == null) return false;
            bool any = false;
            foreach (ItemStack s in inputs)
            {
                if (!IsMetalPart(s)) continue;
                if (!IsMeteoric(s)) return false;
                any = true;
            }
            return any;
        }

        /// <summary>Grid crafting: marks the output when every metal input is meteoric (MAItemFirearm.OnCreatedByCrafting).</summary>
        public static void ApplyToCrafted(ItemSlot[] inputs, ItemStack output)
        {
            if (output == null || inputs == null) return;
            var stacks = new List<ItemStack>(inputs.Length);
            foreach (ItemSlot sl in inputs) if (sl != null && !sl.Empty) stacks.Add(sl.Itemstack);
            Mark(output, BuiltFromMeteoric(stacks));
        }
    }
}
