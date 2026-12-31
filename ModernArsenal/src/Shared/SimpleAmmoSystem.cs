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
    /// v053-simpleammo. The world setting "Simple Ammo" (<c>maSimpleAmmo</c> in worldconfig.json, chosen on the Create World screen) and the server option
    /// <c>SimpleAmmo</c> decide whether the world uses class rounds (<see cref="SimpleAmmoRules"/>). On the SERVER, once the recipes are loaded and BEFORE the
    /// era filter (<see cref="EraSystem"/> runs at 1.5 and then only sees this mode's recipes), this system
    /// <list type="bullet">
    /// <item>fixes the world setting: the value a world had at its first start with this option is stored in the save, so a later /worldconfig change does
    /// not switch an existing world (the server option still can, on purpose; nothing is converted),</item>
    /// <item>removes every grid and smithing recipe of this mod that makes or needs an item of the other mode (class items in a classic world; the per-caliber
    /// rounds, cases, dies and the per-size primers in a Simple Ammo world), before the clients get the recipes,</item>
    /// <item>keeps the rules in <see cref="SimpleAmmoRules.Current"/> for the guns, loot, traders and the starting kit.</item>
    /// </list>
    /// Clients learn the mode from the config packet (<see cref="SetClientMode"/>).
    /// </summary>
    public class SimpleAmmoSystem : ModSystem
    {
        public const string DataAsset = "modernarsenal:config/simpleammo.json";
        public const string SaveKey = "modernarsenal:simpleammo-world";

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

        /// <summary>After the game's RecipeLoader (1.0), before the era filter (1.5) and before the recipe registrations are closed.</summary>
        public override double ExecuteOrder() => 1.4;

        /// <summary>v0.700: the world was played with this mod before. Read in StartPre: the game adds this start's items to the save's list while the assets load.</summary>
        private bool hadModBefore = true;

        public override void StartPre(ICoreAPI api)
        {
            if (api is ICoreServerAPI sapi) hadModBefore = HadModBefore(sapi);
        }

        public override void AssetsLoaded(ICoreAPI api)
        {
            ICoreServerAPI sapi = api as ICoreServerAPI;
            if (sapi == null) return;
            try
            {
                SimpleAmmoData data = LoadData(api) ?? throw new InvalidOperationException("config/simpleammo.json is missing or unreadable");
                int configured = 0;
                try { configured = sapi.LoadModConfig<ArsenalConfig>(ArsenalConfig.FileName)?.SimpleAmmo ?? 0; }
                catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Simple Ammo: could not read ModConfig/{0} ({1}); using the world setting.", ArsenalConfig.FileName, e.Message); }
                bool? set = sapi.World.Config.HasAttribute(SimpleAmmoRules.WorldKey) ? sapi.World.Config.GetBool(SimpleAmmoRules.WorldKey, true) : (bool?)null;
                bool? stored = ReadStored(sapi);
                bool worldCfg = set ?? stored ?? true;
                bool world = stored ?? SimpleAmmoRules.FirstWorldSetting(set, sapi.WorldManager.SaveGame.IsNew, hadModBefore);   // v0.700: on by default, but never switched on in a world played with per-caliber rounds
                if (stored == null) Store(sapi, world);
                else if (stored.Value != worldCfg) sapi.Logger.Warning("[ModernArsenal] Simple Ammo: the world setting was changed to {0} after the world was created; the world keeps {1} (use the server option SimpleAmmo to switch, nothing is converted).", worldCfg, stored.Value);
                bool on = SimpleAmmoRules.ResolveMode(configured, world);
                sapi.World.Config.SetBool(SimpleAmmoRules.ActiveKey, on);   // v0.700: for the clients' handbook (SimpleAmmoHandbook)

                var smithing = sapi.ModLoader.GetModSystem<RecipeRegistrySystem>()?.SmithingRecipes;
                var recipes = new List<EraRecipe>();
                foreach (GridRecipe r in sapi.World.GridRecipes) { EraRecipe er = EraSystem.FromGrid(r); if (er != null) recipes.Add(er); }
                if (smithing != null) foreach (SmithingRecipe r in smithing) { EraRecipe er = EraSystem.FromSmithing(r); if (er != null) recipes.Add(er); }
                SimpleAmmoRules rules = SimpleAmmoRules.Build(data, on, recipes);
                SimpleAmmoRules.Current = rules;
                AmmoProps.ClearCache();
                AmmoTypes.ClearCache();

                int gridRemoved = RecipeRemoval.RemoveGrid(sapi, r => { EraRecipe er = EraSystem.FromGrid(r); return er != null && rules.IsRecipeInactive(er); });
                int smithRemoved = RecipeRemoval.RemoveSmithing(sapi, smithing, r => { EraRecipe er = EraSystem.FromSmithing(r); return er != null && rules.IsRecipeInactive(er); });
                sapi.Logger.Notification("[ModernArsenal] Simple Ammo: {0} (world setting {1}{2}, SimpleAmmo {3}): {4} grid and {5} smithing recipes of the other mode removed; further items not made: [{6}].",
                    on ? "on" : "off", world, stored == null ? ", fixed now" : ", fixed at creation", configured, gridRemoved, smithRemoved, string.Join(",", rules.DerivedInactive));
            }
            catch (Exception e)
            {
                SimpleAmmoRules.Current = null;
                sapi.Logger.Error("[ModernArsenal] Simple Ammo could not be applied, the world uses the classic per-caliber rounds: {0}", e);
            }
        }

        public override void StartServerSide(ICoreServerAPI sapi)
        {
            // evidence for the boot test: the rounds the server's final recipe registry can make (after the era filter and the recipes ArsenalConfig switches off at GameReady too)
            sapi.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
            {
                SimpleAmmoRules rules = SimpleAmmoRules.Current;
                if (rules == null) return;
                var rounds = sapi.World.GridRecipes.Where(r => r?.Enabled == true).Select(r => r.Output?.Code).Where(c => c != null && c.Domain == ArsenalIds.ModId && c.Path.StartsWith("ammo-", StringComparison.Ordinal)).Select(c => c.Path.Substring(5)).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
                var cases = sapi.World.GridRecipes.Where(r => r?.Enabled == true).Select(r => r.Output?.Code).Where(c => c != null && c.Domain == ArsenalIds.ModId && (c.Path.StartsWith("casing-", StringComparison.Ordinal) || c.Path.StartsWith("hull-", StringComparison.Ordinal) || c.Path.StartsWith("primer", StringComparison.Ordinal))).Select(c => c.Path).Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
                bool leak = rounds.Any(p => rules.IsInactive("ammo-" + p)) || cases.Any(p => rules.IsInactive(p));
                sapi.Logger.Notification("[ModernArsenal] Simple Ammo check ({0}): craftable rounds [{1}]; cases and primers [{2}]{3}.", rules.Enabled ? "on" : "off", string.Join(",", rounds), string.Join(",", cases), leak ? " ERROR-LEAK: an item of the other mode is still craftable" : ", none of the other mode");
            });
        }

        public override void Dispose()
        {
            SimpleAmmoRules.Current = null;
            SimpleAmmoRules.ClientView = null;
            base.Dispose();
        }

        internal static SimpleAmmoData LoadData(ICoreAPI api)
        {
            try { return api?.Assets.TryGet(new AssetLocation(DataAsset))?.ToObject<SimpleAmmoData>(); }
            catch (Exception e) { api?.Logger.Warning("[ModernArsenal] config/simpleammo.json could not be read: {0}", e.Message); return null; }
        }

        private static bool? ReadStored(ICoreServerAPI sapi)
        {
            try
            {
                byte[] b = sapi.WorldManager?.SaveGame?.GetData(SaveKey);
                if (b == null || b.Length == 0) return null;
                return b[0] != 0;
            }
            catch (Exception) { return null; }
        }

        /// <summary>v0.700: true when the save's item list names items of this mod.</summary>
        private static bool HadModBefore(ICoreServerAPI sapi)
        {
            try
            {
                byte[] ids = sapi.WorldManager?.SaveGame?.GetData("ItemIDs");
                return ids != null && System.Text.Encoding.UTF8.GetString(ids).Contains(ArsenalIds.ModId + ":", StringComparison.Ordinal);
            }
            catch (Exception) { return true; }   // unknown: leave the world as it is
        }

        private static void Store(ICoreServerAPI sapi, bool value)
        {
            try { sapi.WorldManager?.SaveGame?.StoreData(SaveKey, new[] { value ? (byte)1 : (byte)0 }); }
            catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Simple Ammo: could not store the world setting in the save ({0}).", e.Message); }
        }

        // ---------------------------------------------------------------- client side

        /// <summary>CLIENT: the server's mode from the config packet.</summary>
        internal static void SetClientMode(ICoreClientAPI capi, bool on)
        {
            try
            {
                SimpleAmmoData data = LoadData(capi);
                SimpleAmmoRules.ClientView = data == null ? null : SimpleAmmoRules.Direct(data, on);
            }
            catch (Exception e)
            {
                SimpleAmmoRules.ClientView = null;
                capi?.Logger.Warning("[ModernArsenal] Simple Ammo: could not read config/simpleammo.json on the client: {0}", e.Message);
            }
        }

        /// <summary>"pistol rounds" / "rifle rounds" for a gun caliber in a Simple Ammo world (lang simpleammo-class-&lt;key&gt;); null in a classic world or for a caliber that keeps its rounds.</summary>
        public static string ClassRoundsName(string caliber)
        {
            SimpleAmmoRules sa = SimpleAmmoRules.Active;
            if (sa == null || !sa.Enabled || !sa.HasClassItems(caliber)) return null;
            return Lang.Get("modernarsenal:simpleammo-class-" + sa.AmmoKey(caliber));
        }

        public static string ClassAmmoName(string caliber)
        {
            SimpleAmmoRules sa = SimpleAmmoRules.Active;
            if (sa == null || !sa.Enabled || !sa.HasClassItems(caliber)) return null;
            return Lang.Get("modernarsenal:simpleammo-name-" + sa.AmmoKey(caliber));
        }

        /// <summary>The tooltip line of a round, corroded round or case the world does not use ("Not used in this Simple Ammo world ..." / "Only used in a Simple Ammo world"); null otherwise.</summary>
        public static string TooltipLine(CollectibleObject item)
        {
            SimpleAmmoRules sa = SimpleAmmoRules.Active;
            if (sa == null || item?.Code == null || item.Code.Domain != ArsenalIds.ModId || !sa.IsDirectlyInactive(item.Code.Path)) return null;
            if (!sa.Enabled) return Lang.Get("modernarsenal:tooltip-simpleammo-onlyclass");
            string cal = SimpleAmmoRules.CaliberOfPath(item.Code.Path);
            return Lang.Get("modernarsenal:tooltip-simpleammo-notused", Lang.Get("modernarsenal:simpleammo-class-" + sa.AmmoKey(cal)));
        }
    }
}
