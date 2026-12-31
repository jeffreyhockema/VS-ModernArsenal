using System;
using System.Collections.Generic;
using System.Linq;
using ModernArsenal.Config;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ModernArsenal.Restoration
{
    /// <summary>
    /// SERVER. DisabledGuns (and, v052-era, the world's gun era limit) for traders: patches/traders.json is static JSON, so the disabled guns are removed at run time instead. Every
    /// trader entity (EntityTradingHumanoid) gets its own copy of the trade list when it loads or spawns; this takes the disabled
    /// <c>modernarsenal:gun-*</c> rows out of that copy (so a restock never offers them) and empties a stock slot that already holds one.
    /// A change of DisabledGuns (/arsenal reloadconfig, /arsenal config) is noticed by a 5 s check and re-applied to the loaded traders;
    /// a gun that is enabled again reappears for a trader once the entity is loaded again (relog / chunk reload). Only our own gun
    /// rows are touched, other mods' trade lists are left alone.
    /// </summary>
    public sealed class TraderFilter : IDisposable
    {
        private const string Ctx = "server.traderfilter";
        private readonly ICoreServerAPI sapi;
        private long tickId;
        private string lastKey = "";

        public TraderFilter(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            sapi.Event.OnEntityLoaded += OnEntity;
            sapi.Event.OnEntitySpawn += OnEntity;
            tickId = sapi.Event.RegisterGameTickListener(dt => SafeRun.Guard(sapi.Logger, Ctx, Sweep), SafeRun.ErrorHandler(sapi.Logger, Ctx), 5000);
        }

        public void Dispose()
        {
            sapi.Event.OnEntityLoaded -= OnEntity;
            sapi.Event.OnEntitySpawn -= OnEntity;
            if (tickId != 0) sapi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
        }

        private void OnEntity(Entity e) => SafeRun.Guard(sapi.Logger, Ctx, () => Filter(e as EntityTradingHumanoid));

        private void Sweep()
        {
            string key = string.Join(",", ArsenalConfig.Current.DisabledGuns.Select(g => g?.Trim().ToLowerInvariant()).OrderBy(g => g, StringComparer.Ordinal)) + (ArsenalConfig.Current.AmmoTypesOn ? "" : "|plain");
            if (key == lastKey) return;
            lastKey = key;
            foreach (Entity e in sapi.World.LoadedEntities.Values) if (e is EntityTradingHumanoid t) Filter(t);
        }

        private bool IsDisabledGun(AssetLocation code)
        {
            if (code == null || code.Domain != ArsenalIds.ModId) return false;
            if (EraLimits.ServerBlocks(code.Path)) return true;   // v052-era: any item of ours past the world's gun era (guns, rounds, primers, attachments, grenades)
            if (SimpleAmmoRules.Current?.IsInactive(code.Path) == true) return true;   // v053-simpleammo: the rows of the other ammo mode (patches/traders.json and traders-simpleammo.json both add theirs)
            if (!ArsenalConfig.Current.AmmoTypesOn && ArsenalConfig.IsSpecialAmmoCode(code.Path)) return true;   // v0.700: no gun takes them in this world
            if (!code.Path.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.Ordinal)) return false;
            return ArsenalConfig.Current.IsGunDisabled(code.Path.Substring(ArsenalIds.GunCodePrefix.Length));
        }

        private void Filter(EntityTradingHumanoid trader)
        {
            if (trader == null || (ArsenalConfig.Current.DisabledGuns.Count == 0 && EraLimits.Current?.HasCap != true && SimpleAmmoRules.Current == null && ArsenalConfig.Current.AmmoTypesOn)) return;
            TradeItem[] list = trader.TradeProps?.Selling?.List;
            if (list != null && list.Any(i => IsDisabledGun(i?.Code))) trader.TradeProps.Selling.List = list.Where(i => !IsDisabledGun(i?.Code)).ToArray();
            TradeItem[] buying = trader.TradeProps?.Buying?.List;   // v053-simpleammo: nor does it buy the other mode's rounds and cases
            if (buying != null && SimpleAmmoRules.Current != null && buying.Any(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && SimpleAmmoRules.Current.IsInactive(i.Code.Path)))
                trader.TradeProps.Buying.List = buying.Where(i => !(i?.Code != null && i.Code.Domain == ArsenalIds.ModId && SimpleAmmoRules.Current.IsInactive(i.Code.Path))).ToArray();

            ItemSlotTrade[] slots = trader.Inventory?.SellingSlots;
            if (slots == null) return;
            foreach (ItemSlotTrade slot in slots)
            {
                if (slot?.Itemstack?.Collectible == null || !IsDisabledGun(slot.Itemstack.Collectible.Code)) continue;
                slot.Itemstack = null;
                slot.TradeItem = null;
                slot.MarkDirty();
            }
        }
    }
}
