using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v053-simpleammo: takes grid and smithing recipes out of a running server for good. Removing a recipe from <c>World.GridRecipes</c> is not enough in
    /// 1.22: the crafting grid (<c>InventoryCraftingGrid.FindMatchingRecipe</c>) looks recipes up through <c>World.FastSearchRecipesByIngredient</c>, which the
    /// recipe loader filled while resolving the ingredients (before <c>AssetsLoaded</c> of this mod), and only skips a recipe whose <c>Enabled</c> is false.
    /// Without this the server still matched a removed recipe and synced its output into the player's grid (found with an in-game AutoShot craft, v053).
    /// So a removed recipe is also disabled and dropped from every fast-search list (the dictionary keys stay: ingredients point at them by index).
    /// The clients never get a removed recipe (they receive the registry after this), so their own lookup is clean.
    /// </summary>
    public static class RecipeRemoval
    {
        public static int RemoveGrid(ICoreServerAPI sapi, Predicate<GridRecipe> dead)
        {
            var removed = new HashSet<IRecipeBase>(ReferenceEqualityComparer.Instance);
            int n = sapi.World.GridRecipes.RemoveAll(r => { if (r == null || !dead(r)) return false; r.Enabled = false; removed.Add(r); return true; });
            Purge(sapi.World, removed);
            return n;
        }

        public static int RemoveSmithing(ICoreServerAPI sapi, List<SmithingRecipe> list, Predicate<SmithingRecipe> dead)
        {
            if (list == null) return 0;
            var removed = new HashSet<IRecipeBase>(ReferenceEqualityComparer.Instance);
            int n = list.RemoveAll(r => { if (r == null || !dead(r)) return false; r.Enabled = false; removed.Add(r); return true; });
            Purge(sapi.World, removed);
            return n;
        }

        private static void Purge(IWorldAccessor world, HashSet<IRecipeBase> removed)
        {
            if (removed.Count == 0) return;
            var fast = world.FastSearchRecipesByIngredient;
            if (fast == null) return;
            foreach (KeyValuePair<IRecipeIngredientBase, List<IRecipeBase>> kv in fast) kv.Value?.RemoveAll(r => removed.Contains(r));
        }
    }
}
