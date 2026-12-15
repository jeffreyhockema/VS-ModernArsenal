using System;
using System.Collections.Generic;
using System.Linq;
using ModernArsenal.Config;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v052-era. The world setting "Gun era" (<c>maEraLimit</c> in worldconfig.json, chosen on the Create World screen) and the server option
    /// <c>EraLimit</c> give a cap year; <see cref="EraLimits"/> decides what is past it. This system, on the SERVER, runs once the recipes are
    /// loaded (<c>AssetsLoaded</c> after the game's recipe loader) and
    /// <list type="bullet">
    /// <item>removes every grid and smithing recipe of this mod that makes or needs an item past the cap (so the recipe also never reaches the clients: the
    /// handbook shows no "created by" for it and the grid cannot craft it; the anvil does not offer it),</item>
    /// <item>keeps the limits in <see cref="EraLimits.Current"/> for loot, traders, the bench and the starting kit.</item>
    /// </list>
    /// The cap is read once: a change of the world setting or of <c>EraLimit</c> applies on the next server start. Items that exist keep working;
    /// nothing in a save is deleted. The creative inventory and the test menu are not limited (creative is for building, the menu is a developer tool).
    /// Clients learn the cap from the config packet (<see cref="SetClientCap"/>) and show a tooltip line on capped items.
    /// </summary>
    public class EraSystem : ModSystem
    {
        public const string WorldKey = "maEraLimit";
        public const string DataAsset = "modernarsenal:config/eras.json";

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

        /// <summary>After the game's RecipeLoader (1.0), before the recipe registrations are closed (99999).</summary>
        public override double ExecuteOrder() => 1.5;

        public override void AssetsLoaded(ICoreAPI api)
        {
            ICoreServerAPI sapi = api as ICoreServerAPI;
            if (sapi == null) return;
            try
            {
                EraData data = LoadData(api);
                int configured = 0;
                try { configured = sapi.LoadModConfig<ArsenalConfig>(ArsenalConfig.FileName)?.EraLimit ?? 0; }
                catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Era limit: could not read ModConfig/{0} ({1}); using the world setting.", ArsenalConfig.FileName, e.Message); }
                string world = sapi.World.Config.GetString(WorldKey, "0");
                int cap = EraLimits.ResolveCap(configured, world);

                var smithing = sapi.ModLoader.GetModSystem<RecipeRegistrySystem>()?.SmithingRecipes;
                var recipes = new List<EraRecipe>();
                foreach (GridRecipe r in sapi.World.GridRecipes) AddIfOurs(recipes, FromGrid(r));
                // restoring a rusted gun at the bench uses a mechanism and a barrel part: count it as a use so those parts stay craftable for guns past the cap
                foreach (Item it in sapi.World.Items)
                    if (it?.Code != null && it.Code.Domain == ArsenalIds.ModId && it.Code.Path.StartsWith("rustedgun-", StringComparison.Ordinal))
                        AddIfOurs(recipes, EraRecipe.Restoration(it.Code.Path.Substring("rustedgun-".Length), it.Attributes?["rusted"]?["mechTiers"]?.AsArray<string>(null), it.Attributes?["rusted"]?["barrel"]?.AsString(null), it.Attributes?["rusted"]?["barrelTiers"]?.AsArray<string>(null)));
                if (smithing != null) foreach (SmithingRecipe r in smithing) AddIfOurs(recipes, FromSmithing(r));

                EraLimits limits = EraLimits.Build(data, cap, recipes);
                EraLimits.Current = limits;
                if (cap <= 0)
                {
                    sapi.Logger.Notification("[ModernArsenal] Gun era: no limit (world setting \"{0}\", EraLimit {1}).", world, configured);
                    return;
                }

                // v053-simpleammo: RecipeRemoval also disables the recipe and drops it from the grid's fast-search lists (a plain RemoveAll left it craftable on the server)
                int gridRemoved = RecipeRemoval.RemoveGrid(sapi, r => { EraRecipe er = FromGrid(r); return er != null && limits.IsRecipeBlocked(er); });
                int smithRemoved = RecipeRemoval.RemoveSmithing(sapi, smithing, r => { EraRecipe er = FromSmithing(r); return er != null && limits.IsRecipeBlocked(er); });
                int guns = data.Guns.Keys.Count(g => limits.IsGunBlocked(g));
                sapi.Logger.Notification("[ModernArsenal] Gun era: up to {0} (world setting \"{1}\", EraLimit {2}): {3} of {4} guns are past it; {5} grid and {6} smithing recipes removed; {7} further items blocked (parts, primers, tools).",
                    cap, world, configured, guns, data.Guns.Count, gridRemoved, smithRemoved, limits.DerivedBlocked.Count);
            }
            catch (Exception e)
            {
                EraLimits.Current = null;
                sapi.Logger.Error("[ModernArsenal] Gun era limit could not be applied, everything stays available: {0}", e);
            }
        }

        public override void StartServerSide(ICoreServerAPI sapi)
        {
            // evidence for the boot test: the guns the server's recipe registry (what crafting and the clients use) can still make
            sapi.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () =>
            {
                if (EraLimits.Current == null || !EraLimits.Current.HasCap) return;
                var craftable = sapi.World.GridRecipes.Select(r => r?.Output?.Code).Where(c => c != null && c.Domain == ArsenalIds.ModId && c.Path.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.Ordinal)).Select(c => c.Path.Substring(ArsenalIds.GunCodePrefix.Length)).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
                bool leak = craftable.Any(g => EraLimits.Current.IsGunBlocked(g));
                var parts = (sapi.ModLoader.GetModSystem<RecipeRegistrySystem>()?.SmithingRecipes ?? new List<SmithingRecipe>()).Select(r => r?.Output?.Code).Where(c => c != null && c.Domain == ArsenalIds.ModId && c.Path.StartsWith("gunpart-", StringComparison.Ordinal)).Select(c => c.Path.Substring(8)).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
                sapi.Logger.Notification("[ModernArsenal] Gun era check: {0} craftable guns [{1}]{2}; forgeable gun parts (for restoring rusted guns too) [{3}].", craftable.Count, string.Join(",", craftable), leak ? " ERROR-LEAK: a gun past the cap is still craftable" : ", none past the cap", string.Join(",", parts));
            });
        }

        public override void Dispose()
        {
            EraLimits.Current = null;
            EraLimits.ClientView = null;
            base.Dispose();
        }

        internal static EraData LoadData(ICoreAPI api)
        {
            EraData data = api.Assets.TryGet(new AssetLocation(DataAsset))?.ToObject<EraData>();
            if (data == null) throw new InvalidOperationException("config/eras.json is missing or unreadable");
            SimpleAmmoData sa = SimpleAmmoSystem.LoadData(api);   // v053-simpleammo: a class's rounds appear with the earliest gun of any of its calibers
            if (sa != null) data.CaliberGroups = SimpleAmmoRules.Direct(sa, true).EraGroups();
            return data;
        }

        // ---------------------------------------------------------------- recipes to the pure model

        private static void AddIfOurs(List<EraRecipe> list, EraRecipe r) { if (r != null) list.Add(r); }

        /// <summary>The recipe as the era filter sees it; null when it touches nothing of this mod.</summary>
        internal static EraRecipe FromGrid(GridRecipe r)
        {
            if (r == null) return null;
            var er = new EraRecipe { Output = PathOfOurs(r.Output?.Code) };
            if (r.Ingredients != null) foreach (CraftingRecipeIngredient ing in r.Ingredients.Values) AddInput(er, ing);
            return er.Output == null && er.Inputs.Count == 0 ? null : er;
        }

        internal static EraRecipe FromSmithing(SmithingRecipe r)
        {
            if (r == null) return null;
            var er = new EraRecipe { Output = PathOfOurs(r.Output?.Code) };
            AddInput(er, r.Ingredient);
            if (r.Ingredients != null) foreach (CraftingRecipeIngredient ing in r.Ingredients) AddInput(er, ing);
            return er.Output == null && er.Inputs.Count == 0 ? null : er;
        }

        private static string PathOfOurs(AssetLocation code) => code != null && code.Domain == ArsenalIds.ModId ? code.Path : null;

        private static void AddInput(EraRecipe er, CraftingRecipeIngredient ing)
        {
            string path = PathOfOurs(ing?.Code);
            if (path == null) return;
            if (path.IndexOf('*') >= 0 && ing.AllowedVariants != null && ing.AllowedVariants.Length > 0)
                er.Inputs.Add(ing.AllowedVariants.Select(v => path.Replace("*", v)).ToArray());
            else er.Inputs.Add(new[] { path });
        }

        // ---------------------------------------------------------------- client side

        /// <summary>CLIENT: the server's cap from the config packet (0 = none). Only used for tooltips and the bench text.</summary>
        internal static void SetClientCap(ICoreClientAPI capi, int cap)
        {
            try
            {
                if (cap <= 0) { EraLimits.ClientView = null; return; }
                EraLimits.ClientView = EraLimits.Direct(LoadData(capi), cap);
            }
            catch (Exception e)
            {
                EraLimits.ClientView = null;
                capi?.Logger.Warning("[ModernArsenal] Era limit: could not read config/eras.json on the client: {0}", e.Message);
            }
        }

        /// <summary>The tooltip line of an item past the world's cap ("Beyond this world's gun era (up to 1945): ..."), null when the item is not capped or there is no cap.</summary>
        public static string TooltipLine(CollectibleObject item)
        {
            EraLimits era = EraLimits.Active;
            if (era == null || !era.HasCap || item?.Code == null || item.Code.Domain != ArsenalIds.ModId || !era.IsBlocked(item.Code.Path)) return null;
            if (item.Code.Path.StartsWith("rustedgun-", StringComparison.Ordinal)) return Lang.Get("modernarsenal:tooltip-era-rusted", era.Cap);   // already found: still restorable
            int? year = era.YearToShow(item.Code.Path);
            return year.HasValue
                ? Lang.Get("modernarsenal:tooltip-era", year.Value, era.Cap)
                : Lang.Get("modernarsenal:tooltip-era-part", era.Cap);
        }
    }
}
