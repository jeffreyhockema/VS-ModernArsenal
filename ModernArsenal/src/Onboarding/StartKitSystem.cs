using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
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
            api.Event.ServerRunPhase(EnumServerRunPhase.GameReady, () => SafeRun.Guard(api.Logger, Ctx + ".ready", OnGameReady));   // v053-worldopts
        }

        public override void Dispose()
        {
            if (instance == this) instance = null;
            StarterWeapons.Current = null;
            base.Dispose();
        }

        // ---------------------------------------------------------------- v053-worldopts: the world setting "Starter weapon"

        /// <summary>Reads config/starterweapons.json; skips (and logs once) listed guns whose item does not exist; logs the kit this world gives.</summary>
        private void OnGameReady()
        {
            StarterWeaponData data = null;
            try { data = sapi.Assets.TryGet(new AssetLocation(StarterWeapons.DataAsset))?.ToObject<StarterWeaponData>(); }
            catch (Exception e) { sapi.Logger.Warning("[ModernArsenal] Starting kit: config/starterweapons.json is unreadable ({0}); only the Marlin 39A is offered.", e.Message); }
            data ??= StarterWeapons.Fallback();
            data.Weapons ??= new List<string>();
            var missing = new List<string>();
            data.Weapons.RemoveAll(id =>
            {
                bool gone = string.IsNullOrWhiteSpace(id) || sapi.World.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + id.Trim().ToLowerInvariant())) == null;
                if (gone) missing.Add(id ?? "");
                return gone;
            });
            if (missing.Count > 0) sapi.Logger.Warning("[ModernArsenal] Starting kit: starter weapon(s) without a gun item skipped: {0}.", string.Join(", ", missing));
            StarterWeapons.Current = data;
            sapi.Logger.Notification("[ModernArsenal] Starting kit: {0}.", Describe(sapi.World, ArsenalConfig.Current, sapi.Logger, warnedCodes, plain: true));
        }

        /// <summary>The world setting's value (maStarterWeapon) as stored in this world ("" when never set: worlds made before 0.600.0-pre.1).</summary>
        private static string WorldValue(IWorldAccessor world)
        {
            try { return world?.Config?.GetString(StarterWeapons.WorldKey, "") ?? ""; } catch (Exception) { return ""; }
        }

        private static StarterGunStats StatsOf(IWorldAccessor world, string gunId)
        {
            Item item = world.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + gunId));
            if (item == null || item.Id == 0) return null;
            FirearmProps p = FirearmProps.FromCollectible(item);
            if (!p.Valid) return null;
            return new StarterGunStats { Caliber = p.Caliber, DamagePerShot = p.Damage * Math.Max(1, p.Pellets), MagSize = p.MagSize };
        }

        private static bool GunUsable(IWorldAccessor world, ArsenalConfig cfg, string gunId) =>
            !string.IsNullOrEmpty(gunId) && world.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + gunId)) != null && !cfg.IsGunDisabled(gunId);

        /// <summary>
        /// The kit entries this server gives now, by the precedence of <see cref="StarterWeapons.Source"/>: StartingKit off = none; StartingKitItems set = that
        /// list (era-adapted as in 0.520, the fallback's rounds scaled to the same damage pool); else the world setting "Starter weapon" (era fallback built
        /// with the pool formula). Notes are logged once each.
        /// </summary>
        public static List<StartKitEntry> ResolveKit(IWorldAccessor world, ArsenalConfig cfg, ILogger log, HashSet<string> warned, out StartKitSource source, out string choice, out string finalGun)
        {
            source = StarterWeapons.Source(cfg.StartingKit, cfg.StartingKitItems);
            choice = null; finalGun = null;
            var notes = new List<string>();
            List<StartKitEntry> kit;
            EraLimits era = EraLimits.Current;
            if (source == StartKitSource.Off) kit = new List<StartKitEntry>();
            else if (source == StartKitSource.Server)
            {
                kit = cfg.StartingKitItems;
                if (era != null && era.HasCap)   // v052-era: a gun past the cap is swapped for the earliest allowed starter gun
                    kit = StartKit.AdaptToEra(kit, era, id => GunUsable(world, cfg, id), notes, id => StatsOf(world, id)?.DamagePerShot ?? 0f);
            }
            else
            {
                StarterWeaponData data = StarterWeapons.Current ?? StarterWeapons.Fallback();
                choice = StarterWeapons.ResolveChoice(data, WorldValue(world), notes);
                kit = StarterWeapons.WorldKit(data, choice, id => GunUsable(world, cfg, id), id => StatsOf(world, id), era, notes, out finalGun);
            }
            foreach (string n in notes) if (warned == null || warned.Add(n)) log.Notification("[ModernArsenal] Starting kit{0}: {1}.", era != null && era.HasCap ? " (era limit " + era.Cap + ")" : "", n);
            if (SimpleAmmoRules.Current?.Enabled == true)   // v053-simpleammo: rounds of a pistol or rifle caliber are class rounds (the default .22 kit is unchanged); after the era step
            {
                var saNotes = new List<string>();
                kit = StartKit.AdaptToSimpleAmmo(kit, SimpleAmmoRules.Current, saNotes);
                foreach (string n in saNotes) if (warned == null || warned.Add(n)) log.Notification("[ModernArsenal] Starting kit (Simple Ammo): {0}.", n);
            }
            return kit;
        }

        /// <summary>One line on the kit of this world (the boot log and /arsenal status): where it comes from and what it holds.</summary>
        public static string Describe(IWorldAccessor world, ArsenalConfig cfg, ILogger log, HashSet<string> warned, bool plain = false)
        {
            List<StartKitEntry> kit = ResolveKit(world, cfg, log, warned, out StartKitSource source, out string choice, out string finalGun);
            string items = string.Join(", ", kit.Select(e => e.ToString()));
            if (plain)
                return source == StartKitSource.Off ? "off (server option StartingKit false)"
                    : source == StartKitSource.Server ? "the server's StartingKitItems list [" + items + "]"
                    : "world setting " + StarterWeapons.WorldKey + " \"" + WorldValue(world) + "\" = " + (choice ?? "?") + (finalGun != null && finalGun != choice ? ", given as the " + finalGun : "") + " [" + items + "]";
            string L(string key, params object[] args) => Lang.Get(ArsenalIds.ModId + ":" + key, args);
            if (source == StartKitSource.Off) return L("admin-status-startkit-off");
            if (source == StartKitSource.Server) return L("admin-status-startkit-server", kit.Count);
            if (choice == StarterWeapons.NoneValue || finalGun == null) return L("admin-status-startkit-none");
            StartKitEntry gun = kit.FirstOrDefault(e => e.Code.EndsWith(":" + ArsenalIds.GunCodePrefix + finalGun, StringComparison.Ordinal));
            StartKitEntry ammo = kit.FirstOrDefault(e => e != gun);
            string text = L("admin-status-startkit-world", L("item-" + ArsenalIds.GunCodePrefix + finalGun), StartKit.LoadedRounds(gun?.Loaded, StatsOf(world, finalGun)?.MagSize ?? 0), ammo?.Quantity ?? 0);
            if (finalGun != choice && choice != null) text += L("admin-status-startkit-era", L("item-" + ArsenalIds.GunCodePrefix + choice));
            return text;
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

        /// <summary>v053-worldopts: the /arsenal status line text (translated): where the kit comes from and what it holds.</summary>
        public static string StatusText(ICoreServerAPI api) => Describe(api.World, ArsenalConfig.Current, api.Logger, instance?.warnedCodes ?? new HashSet<string>(StringComparer.Ordinal));

        public static bool Received(string uid) => instance?.given != null && instance.given.Contains(uid);

        // ---------------------------------------------------------------- building the stacks

        /// <summary>The stacks of the configured kit. Unknown codes are logged once per code (<paramref name="warned"/>) and skipped; disabled guns are skipped.</summary>
        public static List<ItemStack> BuildStacks(IWorldAccessor world, ArsenalConfig cfg, ILogger log, HashSet<string> warned)
        {
            var stacks = new List<ItemStack>();
            List<StartKitEntry> kit = ResolveKit(world, cfg, log, warned, out _, out _, out _) ?? new List<StartKitEntry>();   // v053-worldopts: server list or world setting, era-adapted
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
