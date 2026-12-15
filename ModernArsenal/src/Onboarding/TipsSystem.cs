using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using ModernArsenal.Debug;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms;
using ModernArsenal.Gunsmith;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;

namespace ModernArsenal.Onboarding
{
    /// <summary>Which tips a player has seen (ModConfig/modernarsenal-tips.json, per player UID so shared PCs do not mix).</summary>
    public class TipsFile
    {
        /// <summary>Master switch (<c>.arsenal tips off</c>).</summary>
        public bool Enabled = true;
        public Dictionary<string, PlayerTips> Players = new Dictionary<string, PlayerTips>();
    }

    public class PlayerTips
    {
        public List<string> Seen = new List<string>();
        /// <summary>Hash of the last hotkey-conflict set that was reported (see KeyConflicts).</summary>
        public string ConflictHash = "";
    }

    /// <summary>
    /// CLIENT. One-time tips shown as the vanilla discovery toast (<c>TriggerIngameDiscovery</c>): the first time the player holds a
    /// gun or a grenade, sees a Gunsmith Bench, picks up a rusted gun, has a jammed or an empty gun, plus a pointer to the settings.
    /// Detection is a 250 ms poll of the held item (no hooks into the firearm code). The texts use the player's real key names, so they
    /// follow a rebind. <c>.arsenal tips reset|on|off|status</c> and <c>.arsenal settings</c> are the client commands. Also runs
    /// <see cref="KeyConflicts"/> once after joining. Every entry point is guarded, a failing tip never reaches the game.
    /// </summary>
    public class TipsSystem : ModSystem
    {
        public const string FileName = "modernarsenal-tips.json";
        private const string Ctx = "client.tips";
        private const long MinGapMs = 7000;
        private const long SettingsTipDelayMs = 45000;

        private ICoreClientAPI capi;
        private TipsFile file = new TipsFile();
        private long tickId;
        private long lastShownMs;
        private long settingsTipAtMs;
        private int emptyTicks;
        private string noAmmoCaliber;
        private long rustedCheckMs;
        private readonly List<string> pending = new List<string>();

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Client;

        public override double ExecuteOrder() => 0.6;

        public override void StartClientSide(ICoreClientAPI api)
        {
            capi = api;
            SafeRun.Guard(api.Logger, Ctx, () => file = LoadFile());
            SafeRun.Guard(api.Logger, Ctx + ".cmd", RegisterCommands);
            api.Event.LevelFinalize += OnLevelFinalize;
            api.Event.LeaveWorld += OnLeaveWorld;
        }

        public override void Dispose()
        {
            if (capi != null)
            {
                capi.Event.LevelFinalize -= OnLevelFinalize;
                capi.Event.LeaveWorld -= OnLeaveWorld;
                if (tickId != 0) capi.Event.UnregisterGameTickListener(tickId);
            }
            tickId = 0;
            base.Dispose();
        }

        // ---------------------------------------------------------------- state

        private TipsFile LoadFile()
        {
            TipsFile f = null;
            try { f = capi.LoadModConfig<TipsFile>(FileName); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Could not read ModConfig/{0}, tips start fresh: {1}", FileName, e.Message); }
            if (f == null) f = new TipsFile();
            if (f.Players == null) f.Players = new Dictionary<string, PlayerTips>();
            return f;
        }

        private void Save()
        {
            try { capi.StoreModConfig(file, FileName); }
            catch (Exception e) { SafeRun.Warn(capi.Logger, Ctx + ".save", "Could not write ModConfig/" + FileName + ": " + e.Message); }
        }

        internal PlayerTips Mine()
        {
            string uid = capi.World?.Player?.PlayerUID ?? "local";
            if (!file.Players.TryGetValue(uid, out PlayerTips t) || t == null) file.Players[uid] = t = new PlayerTips();
            if (t.Seen == null) t.Seen = new List<string>();
            return t;
        }

        // ---------------------------------------------------------------- lifecycle

        private void OnLevelFinalize()
        {
            SafeRun.Guard(capi.Logger, Ctx + ".join", () =>
            {
                pending.Clear();
                emptyTicks = 0;
                lastShownMs = capi.World.ElapsedMilliseconds;   // let the world appear before the first toast
                if (tickId != 0) capi.Event.UnregisterGameTickListener(tickId);
                tickId = capi.Event.RegisterGameTickListener(dt => SafeRun.Guard(capi.Logger, Ctx + ".tick", Tick), SafeRun.ErrorHandler(capi.Logger, Ctx + ".tick"), 250);
                PlayerTips mine = Mine();
                KeyConflicts.CheckOnce(capi, mine, text => capi.ShowChatMessage(text), () => Save());
            });
        }

        private void OnLeaveWorld()
        {
            if (tickId != 0) capi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            pending.Clear();
        }

        // ---------------------------------------------------------------- polling

        private void Tick()
        {
            if (!file.Enabled) return;
            IClientPlayer player = capi.World?.Player;
            if (player?.Entity == null) return;
            long now = capi.World.ElapsedMilliseconds;
            PlayerTips mine = Mine();

            ItemStack held = player.InventoryManager?.ActiveHotbarSlot?.Itemstack;
            CollectibleObject col = held?.Collectible;
            // v06r-client UX: the important tips (first gun, jam, no ammo, bench, rusted gun, settings) show ONCE even in the default minimal
            // HUD (they are one-time and paced MinGapMs apart); only the grenade tip still needs the full text HUD. See TipPolicy.
            bool full = Config.ArsenalClientConfig.Current.HudTextFull;
            if (col is MAItemFirearm)
            {
                Queue(mine, "firearm");
                if (settingsTipAtMs == 0 && !Seen(mine, "settings")) settingsTipAtMs = now + SettingsTipDelayMs;
                CheckGunProblems(player, held, mine);
            }
            else
            {
                emptyTicks = 0;
                if (full && col is MAItemGrenade) Queue(mine, "grenade");   // TipPolicy.MinimalHud("grenade") == false
            }

            if (settingsTipAtMs != 0 && now >= settingsTipAtMs) Queue(mine, "settings");

            if (capi.World.Player.CurrentBlockSelection?.Block is MABlockGunsmithBench) Queue(mine, "bench");

            if (!Seen(mine, "rusted") && now - rustedCheckMs > 1000)
            {
                rustedCheckMs = now;
                if (HasRustedGun(player)) Queue(mine, "rusted");
            }

            if (pending.Count > 0 && now - lastShownMs >= MinGapMs) Show(mine, pending[0], now);
        }

        private void CheckGunProblems(IClientPlayer player, ItemStack gun, PlayerTips mine)
        {
            if (gun.Attributes.GetBool(ArsenalAttr.Jammed, false)) Queue(mine, "jam");
            // empty magazine and no matching ammunition anywhere in the inventory (not in creative mode)
            if (player.WorldData?.CurrentGameMode == EnumGameMode.Creative) { emptyTicks = 0; return; }
            FirearmProps fp = FirearmProps.FromStack(gun);
            if (fp.Valid && gun.Attributes.GetInt(ArsenalAttr.Ammo, 0) <= 0 && AmmoUtil.CountAmmo(player.Entity, fp.Caliber) <= 0)
            {
                if (++emptyTicks >= 8) { noAmmoCaliber = fp.Caliber; Queue(mine, "noammo"); }   // about 2 s, so a reload in progress does not trigger it
            }
            else emptyTicks = 0;
        }

        private static bool HasRustedGun(IClientPlayer player)
        {
            foreach (string cls in new[] { GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName })
            {
                IInventory inv = player.InventoryManager.GetOwnInventory(cls);
                if (inv == null) continue;
                foreach (ItemSlot slot in inv) if (slot?.Itemstack?.Collectible is MAItemRustedGun) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- queue / toast

        private static bool Seen(PlayerTips mine, string id) => mine.Seen.Contains(id);

        private void Queue(PlayerTips mine, string id)
        {
            if (Seen(mine, id) || pending.Contains(id)) return;
            pending.Add(id);
        }

        private void Show(PlayerTips mine, string id, long now)
        {
            pending.Remove(id);
            if (Seen(mine, id)) return;
            mine.Seen.Add(id);
            Save();
            lastShownMs = now;
            capi.Logger.Notification("[ModernArsenal] Showing tip: {0}", id);
            string text = TipText(id);
            if (text != null) capi.TriggerIngameDiscovery(this, "modernarsenal-tip-" + id, text);
        }

        private string Key(string hotkeyCode)
        {
            string k = capi.Input.GetHotKeyByCode(hotkeyCode)?.CurrentMapping?.ToString();
            return string.IsNullOrEmpty(k) ? "?" : k;
        }

        private string TipText(string id)
        {
            switch (id)
            {
                case "firearm":
                    if (!Config.ArsenalClientConfig.Current.HudTextFull)
                        return Lang.Get("modernarsenal:" + TipPolicy.TextKey(id, false), Key(Firearms.Client.FirearmClient.HotkeyReload), Key(Firearms.Client.FirearmClient.HotkeyFireMode), Key(Firearms.Client.FirearmClient.HotkeyAmmoType), Key(Holster.HolsterClient.Hotkey));
                    return Lang.Get("modernarsenal:tip-firearm", Key(Firearms.Client.FirearmClient.HotkeyReload), Key(Firearms.Client.FirearmClient.HotkeyFireMode),
                        Key(Firearms.Client.FirearmClient.HotkeyAmmoType), Key(Firearms.Client.FirearmClient.HotkeyInspect));
                case "grenade": return Lang.Get("modernarsenal:tip-grenade");
                case "jam": return Lang.Get("modernarsenal:tip-jam", Key(Firearms.Client.FirearmClient.HotkeyReload));
                case "noammo": return NoAmmoText();
                case "bench": return Lang.Get("modernarsenal:tip-bench");
                case "rusted": return Lang.Get("modernarsenal:tip-rusted");
                case "settings": return Lang.Get("modernarsenal:tip-settings");
            }
            return null;
        }

        /// <summary>v06r-client UX: names the caliber the held gun needs and where it comes from (falls back to the generic text).</summary>
        private string NoAmmoText()
        {
            string cal = noAmmoCaliber;
            string name = string.IsNullOrEmpty(cal) ? null : (Shared.SimpleAmmoSystem.ClassRoundsName(cal) ?? Lang.GetIfExists("modernarsenal:caliber-" + cal));   // v053-simpleammo: "pistol rounds" in a Simple Ammo world
            return name == null ? Lang.Get("modernarsenal:tip-noammo") : Lang.Get("modernarsenal:tip-noammo-gun", name);
        }

        // ---------------------------------------------------------------- commands

        private void RegisterCommands()
        {
            var parsers = capi.ChatCommands.Parsers;
            capi.ChatCommands.GetOrCreate("arsenal")
                .WithDescription(Lang.Get("modernarsenal:cmd-carsenal-desc"))
                .RequiresPrivilege(Privilege.chat)
                .BeginSubCommand("tips")
                    .WithDescription(Lang.Get("modernarsenal:cmd-tips-desc"))
                    .WithArgs(parsers.OptionalWordRange("action", "reset", "on", "off", "status"))
                    .HandleWith(args => SafeCommand(() => Tips(args.Parsers[0].IsMissing ? "status" : (string)args[0])))
                .EndSubCommand()
                .BeginSubCommand("settings")
                    .WithDescription(Lang.Get("modernarsenal:cmd-csettings-desc"))
                    .HandleWith(args => SafeCommand(() => { capi.TriggerChatMessage(".maconfig"); return TextCommandResult.Success(); }))
                .EndSubCommand();
        }

        private TextCommandResult SafeCommand(Func<TextCommandResult> body)
        {
            try { return body(); }
            catch (Exception e)
            {
                SafeRun.Warn(capi.Logger, Ctx + ".cmd", "Tips command failed: " + e.Message);
                return TextCommandResult.Error(e.Message);
            }
        }

        private TextCommandResult Tips(string action)
        {
            PlayerTips mine = Mine();
            switch (action)
            {
                case "reset":
                    mine.Seen.Clear();
                    mine.ConflictHash = "";
                    file.Enabled = true;
                    pending.Clear();
                    settingsTipAtMs = 0;
                    Save();
                    return TextCommandResult.Success(Lang.Get("modernarsenal:tips-reset"));
                case "on":
                    file.Enabled = true;
                    Save();
                    return TextCommandResult.Success(Lang.Get("modernarsenal:tips-on"));
                case "off":
                    file.Enabled = false;
                    pending.Clear();
                    Save();
                    return TextCommandResult.Success(Lang.Get("modernarsenal:tips-off"));
                default:
                    return TextCommandResult.Success(Lang.Get("modernarsenal:tips-status", file.Enabled ? Lang.Get("modernarsenal:admin-on") : Lang.Get("modernarsenal:admin-off"), mine.Seen.Count));
            }
        }
    }
}
