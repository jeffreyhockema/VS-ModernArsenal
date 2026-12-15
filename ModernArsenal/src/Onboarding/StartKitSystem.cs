using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Debug;
using ModernArsenal.Firearms;
using ModernArsenal.Shared;

namespace ModernArsenal.Onboarding
{
    /// <summary>
    /// SERVER (0.510). The starting kit: the first time a player joins the world in survival mode they get the items of
    /// <see cref="ArsenalConfig.StartingKitItems"/> once. The UIDs that already got a kit are the set stored in the save game
    /// (<see cref="StartKit.SaveKey"/>); that set is the only authority, so rejoining or dying never gives a second kit. A player in
    /// creative mode gets nothing and is not marked, so the kit comes when they later join as a survival player. Given a few seconds
    /// after <c>PlayerNowPlaying</c> (the player is then wired up and, in a new world, has had time to pass character creation; the
    /// kit only fills free slots, so items the class gives are never overwritten). Every entry point is guarded and never throws.
    /// </summary>
    public class StartKitSystem : ModSystem
    {
        public const int DelayMs = 3000;
        private const string Ctx = "server.startkit";

        private static StartKitSystem instance;
        private ICoreServerAPI sapi;
        private HashSet<string> given;          // null = the saved data was unreadable: no kits are given
        private readonly HashSet<string> warnedCodes = new HashSet<string>(StringComparer.Ordinal);

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

        public override double ExecuteOrder() => 0.6;

        public override void StartServerSide(ICoreServerAPI api)
        {
            sapi = api;
            instance = this;
            api.Event.SaveGameLoaded += OnSaveGameLoaded;
            api.Event.PlayerNowPlaying += OnPlayerNowPlaying;
        }

        public override void Dispose()
        {
            if (instance == this) instance = null;
            base.Dispose();
        }

        private void OnSaveGameLoaded()
        {
            SafeRun.Guard(sapi.Logger, Ctx + ".load", () =>
            {
                byte[] data = sapi.WorldManager.SaveGame.GetData(StartKit.SaveKey);
                given = StartKit.ParseUids(data);
                if (given == null) sapi.Logger.Error("[ModernArsenal] Saved starting-kit data is unreadable; no starting kits will be given until it is fixed (/arsenal startkit give <player> still works).");
            });
        }

        private void Save()
        {
            if (given == null) return;
            sapi.WorldManager.SaveGame.StoreData(StartKit.SaveKey, StartKit.SerializeUids(given));
        }

        private void OnPlayerNowPlaying(IServerPlayer player)
        {
            SafeRun.Guard(sapi.Logger, Ctx + ".join", () =>
            {
                if (player == null || !ArsenalConfig.Current.StartingKit) return;
                string uid = player.PlayerUID;
                if (given == null || given.Contains(uid)) return;
                sapi.Event.RegisterCallback(dt => SafeRun.Guard(sapi.Logger, Ctx + ".delayed", () => TryAutoGive(uid)), DelayMs);
            });
        }

        private void TryAutoGive(string uid)
        {
            if (!ArsenalConfig.Current.StartingKit || given == null || given.Contains(uid)) return;   // re-check: a config reload or a second callback may have changed it
            if (!(sapi.World.PlayerByUid(uid) is IServerPlayer player)) return;
            if (player.ConnectionState != EnumClientState.Playing || player.Entity == null || !player.Entity.Alive) return;
            if (player.WorldData?.CurrentGameMode != EnumGameMode.Survival) return;
            GiveKit(player);
            given.Add(uid);
            Save();
        }

        /// <summary>Gives the kit now. Returns the number of stacks given.</summary>
        private int GiveKit(IServerPlayer player)
        {
            List<ItemStack> stacks = BuildStacks(sapi.World, ArsenalConfig.Current, sapi.Logger, warnedCodes);
            int dropped = TestKit.Give(sapi.World, player.Entity, stacks, allHotbarFirst: true);
            sapi.Logger.Notification("[ModernArsenal] Starting kit given to {0} ({1} stacks{2}).", player.PlayerName, stacks.Count, dropped > 0 ? ", " + dropped + " dropped at their feet" : "");
            return stacks.Count;
        }

        // ---------------------------------------------------------------- admin (/arsenal startkit give|reset)

        /// <summary>Admin re-give: ignores the marker and the game mode, marks the player. Returns the stack count or -1.</summary>
        public static int AdminGive(IServerPlayer player)
        {
            StartKitSystem s = instance;
            if (s == null || player?.Entity == null || player.ConnectionState != EnumClientState.Playing) return -1;
            int n = -1;
            SafeRun.Guard(s.sapi.Logger, Ctx + ".admingive", () =>
            {
                n = s.GiveKit(player);
                if (s.given != null) { s.given.Add(player.PlayerUID); s.Save(); }
            });
            return n;
        }

        /// <summary>Admin reset: clears the marker (the next survival join gives a kit again). Returns false when the player had none.</summary>
        public static bool AdminReset(IServerPlayer player)
        {
            StartKitSystem s = instance;
            if (s == null || player == null) return false;
            bool had = false;
            SafeRun.Guard(s.sapi.Logger, Ctx + ".adminreset", () =>
            {
                if (s.given == null) s.given = new HashSet<string>(StringComparer.Ordinal);   // unreadable data: a reset starts a clean set
                had = s.given.Remove(player.PlayerUID);
                s.Save();
            });
            return had;
        }

        public static bool Received(string uid) => instance?.given != null && instance.given.Contains(uid);

        // ---------------------------------------------------------------- building the stacks

        /// <summary>The stacks of the configured kit. Unknown codes are logged once per code (<paramref name="warned"/>) and skipped; disabled guns are skipped.</summary>
        public static List<ItemStack> BuildStacks(IWorldAccessor world, ArsenalConfig cfg, ILogger log, HashSet<string> warned)
        {
            var stacks = new List<ItemStack>();
            List<StartKitEntry> kit = cfg.StartingKitItems ?? new List<StartKitEntry>();
            if (EraLimits.Current != null && EraLimits.Current.HasCap)   // v052-era: a gun past the cap is swapped for the earliest allowed starter gun
            {
                var notes = new List<string>();
                kit = StartKit.AdaptToEra(kit, EraLimits.Current, id => world.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + id)) != null && !cfg.IsGunDisabled(id), notes);
                foreach (string n in notes) if (warned == null || warned.Add(n)) log.Notification("[ModernArsenal] Starting kit (era limit {0}): {1}.", EraLimits.Current.Cap, n);
            }
            if (SimpleAmmoRules.Current?.Enabled == true)   // v053-simpleammo: rounds of a pistol or rifle caliber are class rounds (the default .22 kit is unchanged)
            {
                var notes = new List<string>();
                kit = StartKit.AdaptToSimpleAmmo(kit, SimpleAmmoRules.Current, notes);
                foreach (string n in notes) if (warned == null || warned.Add(n)) log.Notification("[ModernArsenal] Starting kit (Simple Ammo): {0}.", n);
            }
            foreach (StartKitEntry e in kit)
            {
                try
                {
                    AssetLocation loc = StartKit.ParseCode(e?.Code);
                    CollectibleObject obj = null;
                    if (loc != null)
                    {
                        Item item = world.GetItem(loc);
                        if (item != null && item.Id != 0) obj = item;
                        else
                        {
                            Block block = world.GetBlock(loc);
                            if (block != null && block.Id != 0) obj = block;
                        }
                    }
                    if (obj == null)
                    {
                        if (warned == null || warned.Add(e?.Code ?? "")) log.Warning("[ModernArsenal] Starting kit: unknown item code \"{0}\" (skipped).", e?.Code);
                        continue;
                    }
                    bool gun = GunStackUtil.IsGun(new ItemStack(obj));
                    if (gun)
                    {
                        string id = loc.Path.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.Ordinal) ? loc.Path.Substring(ArsenalIds.GunCodePrefix.Length) : loc.Path;
                        if (cfg.IsGunDisabled(id)) continue;
                    }
                    foreach (int size in StartKit.SplitQuantity(e.Quantity, obj.MaxStackSize))
                    {
                        var stack = new ItemStack(obj, size);
                        if (gun) LoadGun(stack, e);
                        ApplyDurability(stack, e);
                        stacks.Add(stack);
                    }
                }
                catch (Exception ex)
                {
                    log.Warning("[ModernArsenal] Starting kit: entry \"{0}\" failed and was skipped: {1}", e?.Code, ex.Message);
                }
            }
            return stacks;
        }

        /// <summary>Pre-loads standard (FMJ, factory case) rounds exactly like a finished reload: loaded count, no loaded type, no wear runs.</summary>
        private static void LoadGun(ItemStack stack, StartKitEntry e)
        {
            if (!e.Loaded.HasValue) return;
            FirearmProps props = FirearmProps.FromStack(stack);
            int rounds = StartKit.LoadedRounds(e.Loaded, props.MagSize);
            GunStackUtil.SetAmmo(stack, rounds);
            GunStackUtil.SetLoadedType(stack, AmmoTypes.Fmj);
            var runs = new List<(int tier, int count)>();
            LoadedRounds.Append(runs, 0, rounds);
            GunStackUtil.SetLoadedRounds(stack, runs);
        }

        /// <summary>Durability the same way the bench restore sets it (SetDurability in points). The rusted "worn" flag is never set.</summary>
        private static void ApplyDurability(ItemStack stack, StartKitEntry e)
        {
            if (!e.Durability.HasValue) return;
            int max = stack.Collectible.GetMaxDurability(stack);
            if (max <= 0) return;
            stack.Collectible.SetDurability(stack, StartKit.DurabilityPoints(e.Durability.Value, max));
        }
    }
}
