using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Debug;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms;
using ModernArsenal.Gore.Body;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;

namespace ModernArsenal.Admin
{
    /// <summary>
    /// <c>/arsenal status</c> (any player), <c>/arsenal config &lt;key&gt; [value]</c> (controlserver: reads or edits
    /// ModConfig/modernarsenal.json and applies it through <see cref="ArsenalConfig.Reload"/>) and <c>/arsenal loottest [count] [type]</c>
    /// (controlserver: breaks real loot vessels and counts the rusted loot, to verify the loot behaviour and DisabledGuns).
    /// The startup summary line shares <see cref="SummaryLine"/> with the status command.
    /// </summary>
    public static class AdminCommands
    {
        private static string L(string key, params object[] args) => Lang.Get(ArsenalIds.ModId + ":" + key, args);
        private static string OnOff(bool b) => L(b ? "admin-on" : "admin-off");
        private static string N(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

        public static void Register(ICoreServerAPI sapi)
        {
            CommandArgumentParsers parsers = sapi.ChatCommands.Parsers;
            IChatCommand root = sapi.ChatCommands.GetOrCreate("arsenal");
            // The server refuses every subcommand ("Incomplete command") when the ROOT has no privilege; each subcommand keeps its own.
            if (root.Incomplete) root.RequiresPrivilege(Privilege.chat);
            root.BeginSubCommand("status")
                    .WithDescription(L("cmd-status-desc"))
                    .RequiresPrivilege(Privilege.chat)
                    .HandleWith(args => TextCommandResult.Success(Status(sapi)))
                .EndSubCommand()
                .BeginSubCommand("config")
                    .WithDescription(L("cmd-config-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .WithExamples("/arsenal config", "/arsenal config GlobalDamageMult", "/arsenal config GlobalDamageMult 0.5", "/arsenal config DisabledGuns barrett,rpg7", "/arsenal config Gore.MaxGibs 10")
                    .WithArgs(parsers.OptionalWord("key"), parsers.OptionalAll("value"))
                    .HandleWith(args => Config(sapi, args[0] as string, (args[1] as string)?.Trim()))
                .EndSubCommand()
                .BeginSubCommand("preset")   // v06r-config
                    .WithDescription(L("cmd-preset-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .WithExamples("/arsenal preset", "/arsenal preset pvp", "/arsenal preset pvp confirm")
                    .WithArgs(parsers.OptionalWord("name"), parsers.OptionalWord("confirm"))
                    .HandleWith(args => Preset(sapi, args[0] as string, args[1] as string))
                .EndSubCommand()
                .BeginSubCommand("hittest")
                    .WithDescription(L("cmd-hittest-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .RequiresPlayer()
                    .WithArgs(parsers.OptionalInt("grid", 12), parsers.OptionalWordRange("target", "look", "self"))
                    .HandleWith(args => Firearms.Ballistics.HitTestCommand.Run(sapi, args))
                .EndSubCommand()
                .BeginSubCommand("startkit")   // v051-startkit
                    .WithDescription(L("cmd-startkit-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .BeginSubCommand("give")
                        .WithDescription(L("cmd-startkit-give-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .WithArgs(parsers.OnlinePlayer("player"))
                        .HandleWith(args => StartKitCommand(args[0] as IServerPlayer, true))
                    .EndSubCommand()
                    .BeginSubCommand("reset")
                        .WithDescription(L("cmd-startkit-reset-desc"))
                        .RequiresPrivilege(Privilege.controlserver)
                        .WithArgs(parsers.OnlinePlayer("player"))
                        .HandleWith(args => StartKitCommand(args[0] as IServerPlayer, false))
                    .EndSubCommand()
                .EndSubCommand()
                .BeginSubCommand("loottest")
                    .WithDescription(L("cmd-loottest-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .RequiresPlayer()
                    .WithArgs(parsers.OptionalInt("count", 200), parsers.OptionalWord("type"))
                    .HandleWith(args => LootTest(sapi, args))
                .EndSubCommand();
        }

        private static TextCommandResult StartKitCommand(IServerPlayer target, bool give)
        {
            if (target == null) return TextCommandResult.Error(L("admin-startkit-noplayer"));
            try
            {
                if (give)
                {
                    int n = Onboarding.StartKitSystem.AdminGive(target);
                    return n < 0 ? TextCommandResult.Error(L("admin-startkit-notready", target.PlayerName)) : TextCommandResult.Success(L("admin-startkit-given", target.PlayerName, n));
                }
                bool had = Onboarding.StartKitSystem.AdminReset(target);
                return TextCommandResult.Success(L(had ? "admin-startkit-reset" : "admin-startkit-reset-none", target.PlayerName));
            }
            catch (Exception e) { return TextCommandResult.Error(L("admin-startkit-failed", e.Message)); }
        }

        // ---------------------------------------------------------------- status / summary

        private static void CountGuns(ICoreServerAPI sapi, out int total, out List<string> disabled)
        {
            total = 0;
            disabled = new List<string>();
            ArsenalConfig cfg = ArsenalConfig.Current;
            foreach (Item item in sapi.World.Items)
            {
                AssetLocation code = item?.Code;
                if (code == null || code.Domain != ArsenalIds.ModId || !code.Path.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.Ordinal)) continue;
                total++;
                string id = code.Path.Substring(ArsenalIds.GunCodePrefix.Length);
                if (cfg.IsGunDisabled(id)) disabled.Add(id);
            }
            disabled.Sort(StringComparer.Ordinal);
        }

        /// <summary>One log line: version, guns (and which are disabled) and the options that change gameplay.</summary>
        public static string SummaryLine(ICoreServerAPI sapi)
        {
            ArsenalConfig c = ArsenalConfig.Current;
            CountGuns(sapi, out int total, out List<string> disabled);
            string ver = sapi.ModLoader.GetMod(ArsenalIds.ModId)?.Info?.Version ?? "?";
            string on(bool b) => b ? "on" : "off";
            return string.Format(CultureInfo.InvariantCulture,
                "Modern Arsenal {0}: {1} guns ({2} disabled{3}), ammo types {4}, jamming {5}, durability {6}, damage x{7} (players x{8}), noise x{9}, explosion block damage {10}, rusted loot {11} (x{12}), gore {13}, test menu {14}, ballistics {15}",
                ver, total, disabled.Count, disabled.Count > 0 ? ": " + string.Join(", ", disabled) : "", on(c.EnableAmmoTypes), on(c.EnableJamming), on(c.EnableDurability),
                N(c.GlobalDamageMult), N(c.PlayerDamageMult), c.NoiseAttractsMobs ? N(c.NoiseRadiusMult) : "off", c.ExplosionBlockDamage,
                on(c.RustedGunLoot && c.RustedGunLootMult > 0f), N(c.RustedGunLootMult), c.Gore != null && c.Gore.GoreEnabled ? "on (max level " + c.Gore.MaxGoreLevel + ")" : "off",
                TestMenuGate.Normalize(c.TestMenuMode), c.BallisticsMode + (c.RealisticBallistics ? " (wind " + on(c.BallisticWind) + ")" : ""));
        }

        private static string Status(ICoreServerAPI sapi)
        {
            ArsenalConfig c = ArsenalConfig.Current;
            CountGuns(sapi, out int total, out List<string> disabled);
            string ver = sapi.ModLoader.GetMod(ArsenalIds.ModId)?.Info?.Version ?? "?";
            var sb = new StringBuilder();
            sb.AppendLine(L("admin-status-head", ver));
            sb.AppendLine(L("admin-status-guns", total - disabled.Count, disabled.Count, disabled.Count > 0 ? ": " + string.Join(", ", disabled) : ""));
            sb.AppendLine(L("admin-status-era", EraLimits.Current != null && EraLimits.Current.HasCap ? L("admin-status-era-cap", EraLimits.Current.Cap) : L("admin-status-era-none")));   // v052-era
            sb.AppendLine(L("admin-status-startkit", Onboarding.StartKitSystem.StatusText(sapi)));   // v053-worldopts
            sb.AppendLine(L("admin-status-simpleammo", L(SimpleAmmoRules.Current?.Enabled == true ? "admin-status-simpleammo-on" : "admin-status-simpleammo-off")));   // v053-simpleammo
            sb.AppendLine(L("admin-status-combat", N(c.GlobalDamageMult), N(c.PlayerDamageMult), OnOff(c.EnableHeadshots), N(c.HeadshotMult), N(c.RecoilMult), N(c.SpreadMult), N(c.ReloadTimeMult)));
            sb.AppendLine(L("admin-status-hits", OnOff(c.PreciseHits), N(c.HitForgiveness)));
            sb.AppendLine(L("admin-status-gameplay", OnOff(c.EnableJamming), OnOff(c.EnableDurability), N(c.DurabilityMult), OnOff(c.NoiseAttractsMobs), N(c.NoiseRadiusMult), OnOff(c.EnableAmmoTypes)));
            sb.AppendLine(L("admin-status-handloading", L("admin-casing-mode-" + CasingRules.NormalizeMode(c.CasingRecovery)), Math.Round(c.CasingRecoveryChance * 100f).ToString(CultureInfo.InvariantCulture) + " %"));
            sb.AppendLine(L("admin-status-ballistics", c.BallisticsMode, OnOff(c.BallisticWind), Firearms.Server.ServerBallistics.InFlight));
            sb.AppendLine(L("admin-status-world", c.ExplosionBlockDamage, N(c.ExplosionDamageMult), OnOff(c.BulletsBreakGlass), OnOff(c.RustedGunLoot && c.RustedGunLootMult > 0f), N(c.RustedGunLootMult)));

            int gibs = GibRegistry.Current?.Count ?? 0;
            string decals = GoreClientServices.Decals != null ? (GoreClientServices.Decals.BlockDecalCount + GoreClientServices.Decals.AttachedCount).ToString() : L("admin-status-decals-client");
            GoreServerConfig g = c.Gore ?? new GoreServerConfig();
            sb.AppendLine(L("admin-status-gore", OnOff(g.GoreEnabled), g.MaxGoreLevel, gibs, g.MaxGibs, decals));

            int online = 0, armed = 0;
            foreach (IPlayer p in sapi.World.AllOnlinePlayers)
            {
                online++;
                if (p?.InventoryManager?.ActiveHotbarSlot?.Itemstack?.Collectible is MAItemFirearm) armed++;
            }
            sb.AppendLine(L("admin-status-players", online, armed));
            List<string> off = ConfigListing.DisabledFeatures(c);   // v06r-config
            sb.AppendLine(off.Count == 0 ? L("admin-status-disabled-none") : L("admin-status-disabled", string.Join(", ", off)));
            sb.Append(L("admin-status-testmenu", TestMenuGate.Normalize(c.TestMenuMode)));
            return sb.ToString();
        }

        // ---------------------------------------------------------------- config

        private static TextCommandResult Config(ICoreServerAPI sapi, string key, string value)
        {
            JObject file;
            try { file = sapi.LoadModConfig<JObject>(ArsenalConfig.FileName); }
            catch (Exception e) { return TextCommandResult.Error(L("cmd-reloadconfig-fail", e.Message)); }
            if (file == null) return TextCommandResult.Error(L("cmd-reloadconfig-fail", "file not found"));

            // v06r-config: no argument = every option grouped by section with its current value, default and allowed range; a section name lists just that section
            if (string.IsNullOrEmpty(key)) return TextCommandResult.Success(ConfigListing.Build(ArsenalConfig.Current, Lk));
            bool found = TryFind(file, key, out JObject owner, out JProperty prop);
            if (string.IsNullOrEmpty(value) && ConfigListing.IsSection(key) && (!found || prop.Value is JObject))
                return TextCommandResult.Success(ConfigListing.Build(ArsenalConfig.Current, Lk, key.ToLowerInvariant()));
            if (!found) return TextCommandResult.Error(L("admin-config-unknown", key, string.Join(", ", ValidKeys(file))));
            if (string.IsNullOrEmpty(value)) return TextCommandResult.Success(L("admin-config-value", prop.Name, Show(prop.Value)));

            if (prop.Name == nameof(ArsenalConfig.ConfigVersion)) return TextCommandResult.Error(L("admin-config-unknown", key, string.Join(", ", ValidKeys(file))));
            string err = Coerce(prop.Value, prop.Name, value, out JToken parsed);
            if (err != null) return TextCommandResult.Error(L("admin-config-badvalue", prop.Name, value, err));

            // validate the edited document as a whole before touching the file
            JToken old = prop.Value;
            prop.Value = parsed;
            try { file.ToObject<ArsenalConfig>(); }
            catch (Exception e)
            {
                prop.Value = old;
                return TextCommandResult.Error(L("admin-config-badvalue", prop.Name, value, e.Message));
            }
            try { sapi.StoreModConfig(file, ArsenalConfig.FileName); }
            catch (Exception e) { return TextCommandResult.Error(L("admin-config-failed", e.Message)); }

            string reload = ArsenalConfig.Reload(sapi, out int players);
            if (reload != null) return TextCommandResult.Error(L("cmd-reloadconfig-fail", reload));
            // v06r-config (SRV-7): report the value that is really in force (Reload sanitised it), not the typed one
            string typed = Show(prop.Value);
            string applied = AppliedText(key, prop.Value, typed);
            sapi.Logger.Notification("[ModernArsenal] Config changed by command: {0} = {1}", prop.Name, applied);
            string reply = ConfigPresets.SameValue(applied, typed)
                ? L("admin-config-set", prop.Name, applied, players)
                : L("admin-config-set-clamped", prop.Name, applied, typed, players);
            if (TakesEffectOnRestart(prop.Name)) reply += "\n" + L("admin-config-restart");   // review-2026-12
            return TextCommandResult.Success(reply);
        }

        /// <summary>review-2026-12: options read once at server start (EraSystem / SimpleAmmoSystem.AssetsLoaded): saved now, in force after a restart.</summary>
        internal static bool TakesEffectOnRestart(string key)
            => string.Equals(key, nameof(ArsenalConfig.EraLimit), StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, nameof(ArsenalConfig.SimpleAmmo), StringComparison.OrdinalIgnoreCase);

        private static string Lk(string key, params object[] args) => L(key, args);

        /// <summary>The value of a numeric / bool option as ArsenalConfig.Current holds it now (after Sanitize); the typed text for everything else.</summary>
        private static string AppliedText(string key, JToken typedToken, string typed)
        {
            if (typedToken.Type != JTokenType.Float && typedToken.Type != JTokenType.Integer && typedToken.Type != JTokenType.Boolean) return typed;
            object now = ConfigSchema.ValueOf(ArsenalConfig.Current, key);
            return now == null ? typed : ConfigSchema.ValueText(now);
        }

        // ---------------------------------------------------------------- presets (v06r-config)

        private static TextCommandResult Preset(ICoreServerAPI sapi, string name, string confirm)
        {
            if (string.IsNullOrWhiteSpace(name) || !ConfigPresets.TryGet(name, out ConfigPresets.Change[] changes))
            {
                var sb0 = new StringBuilder();
                sb0.AppendLine(string.IsNullOrWhiteSpace(name) ? L("admin-preset-usage") : L("admin-preset-unknown", name));
                foreach (string n in ConfigPresets.Names)
                {
                    ConfigPresets.TryGet(n, out ConfigPresets.Change[] cs);
                    sb0.AppendLine("  " + n + ": " + string.Join(", ", cs.Select(c => c.Path + " = " + c.Value)));
                }
                return string.IsNullOrWhiteSpace(name) ? TextCommandResult.Success(sb0.ToString().TrimEnd()) : TextCommandResult.Error(sb0.ToString().TrimEnd());
            }
            name = name.Trim().ToLowerInvariant();
            ArsenalConfig cur = ArsenalConfig.Current;
            List<ConfigPresets.Step> plan = ConfigPresets.Plan(changes, p => { object v = ConfigSchema.ValueOf(cur, p); return v == null ? null : ConfigSchema.ValueText(v); });
            int diff = plan.Count(s => s.Differs);
            bool apply = string.Equals(confirm, "confirm", StringComparison.OrdinalIgnoreCase);
            if (!apply)
            {
                var sb = new StringBuilder();
                sb.AppendLine(L("admin-preset-head", name));
                foreach (ConfigPresets.Step s in plan) sb.AppendLine(s.Differs ? L("admin-preset-line", s.Path, s.From, s.To) : L("admin-preset-same", s.Path, s.To));
                sb.Append(diff == 0 ? L("admin-preset-nothing") : L("admin-preset-confirm", name));
                return TextCommandResult.Success(sb.ToString());
            }
            if (diff == 0) return TextCommandResult.Success(L("admin-preset-nothing"));

            JObject file;
            try { file = sapi.LoadModConfig<JObject>(ArsenalConfig.FileName); }
            catch (Exception e) { return TextCommandResult.Error(L("cmd-reloadconfig-fail", e.Message)); }
            if (file == null) return TextCommandResult.Error(L("cmd-reloadconfig-fail", "file not found"));
            foreach (ConfigPresets.Step s in plan)
            {
                if (!s.Differs) continue;
                if (!TryFind(file, s.Path, out _, out JProperty prop)) return TextCommandResult.Error(L("admin-config-unknown", s.Path, ""));
                string err = Coerce(prop.Value, prop.Name, s.To, out JToken parsed);
                if (err != null) return TextCommandResult.Error(L("admin-config-badvalue", prop.Name, s.To, err));
                prop.Value = parsed;
            }
            try { file.ToObject<ArsenalConfig>(); }
            catch (Exception e) { return TextCommandResult.Error(L("admin-config-badvalue", name, "", e.Message)); }
            try { sapi.StoreModConfig(file, ArsenalConfig.FileName); }
            catch (Exception e) { return TextCommandResult.Error(L("admin-config-failed", e.Message)); }
            string reload = ArsenalConfig.Reload(sapi, out int players);
            if (reload != null) return TextCommandResult.Error(L("cmd-reloadconfig-fail", reload));
            sapi.Logger.Notification("[ModernArsenal] Preset \"{0}\" applied by command: {1}", name, string.Join(", ", plan.Where(s => s.Differs).Select(s => s.Path + " = " + s.To)));
            return TextCommandResult.Success(L("admin-preset-applied", name, diff, players));
        }

        private static IEnumerable<string> ValidKeys(JObject file)
        {
            foreach (JProperty p in file.Properties())
            {
                if (p.Name == nameof(ArsenalConfig.ConfigVersion)) continue;   // migration counter, not a setting
                if (p.Value is JObject nested && p.Name != nameof(ArsenalConfig.GunOverrides))
                    foreach (JProperty q in nested.Properties()) yield return p.Name + "." + q.Name;
                else yield return p.Name;
            }
        }

        private static bool TryFind(JObject file, string key, out JObject owner, out JProperty prop)
        {
            owner = file;
            prop = null;
            string[] parts = key.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                prop = owner.Property(parts[i], StringComparison.OrdinalIgnoreCase);
                if (prop == null) return false;
                if (i < parts.Length - 1)
                {
                    if (!(prop.Value is JObject next)) return false;
                    owner = next;
                }
            }
            return prop != null;
        }

        private static string Show(JToken t) => t is JArray a ? "[" + string.Join(", ", a.Select(x => x.ToString())) + "]" : t?.ToString(Newtonsoft.Json.Formatting.None) ?? "null";

        /// <summary>Converts the typed text to the JSON type of the setting's current value. Returns an error text or null.</summary>
        private static string Coerce(JToken current, string name, string text, out JToken result)
        {
            result = null;
            switch (current.Type)
            {
                case JTokenType.Boolean:
                    switch (text.ToLowerInvariant())
                    {
                        case "true": case "on": case "yes": case "1": result = new JValue(true); return null;
                        case "false": case "off": case "no": case "0": result = new JValue(false); return null;
                    }
                    return L("admin-config-err-bool");
                case JTokenType.Integer:
                    if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l)) { result = new JValue(l); return null; }
                    return L("admin-config-err-number");
                case JTokenType.Float:
                    if (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f) && !float.IsInfinity(f))
                    {
                        if (name == nameof(ArsenalConfig.HitForgiveness) && (f < 0f || f > ArsenalConfig.MaxHitForgiveness))
                            return L("admin-config-err-forgiveness", N(ArsenalConfig.MaxHitForgiveness));
                        result = new JValue(f);
                        return null;
                    }
                    return L("admin-config-err-number");
                case JTokenType.String:
                    if (name == nameof(ArsenalConfig.CasingRecovery))
                    {
                        string mode = CasingRules.ParseMode(text);
                        if (mode == null) return L("admin-config-err-casingmode");
                        result = new JValue(mode);
                        return null;
                    }
                    if (name == nameof(ArsenalConfig.BallisticsMode))
                    {
                        string bm = BallisticsModes.Parse(text);
                        if (bm == null) return L("admin-config-err-ballistics");
                        result = new JValue(bm);
                        return null;
                    }
                    if (name == nameof(ArsenalConfig.TestMenuMode))
                    {
                        string norm = TestMenuGate.Normalize(text);
                        if (!string.Equals(norm, text.Trim(), StringComparison.OrdinalIgnoreCase)) return L("admin-config-err-mode");
                        result = new JValue(norm);
                        return null;
                    }
                    if (name == nameof(ArsenalConfig.ExplosionBlockDamage))
                    {
                        string t = text.Trim();
                        if (!(t.Equals(BlastRules.ModeOff, StringComparison.OrdinalIgnoreCase) || t.Equals(BlastRules.ModeMaterial, StringComparison.OrdinalIgnoreCase) || t.Equals(BlastRules.ModeAll, StringComparison.OrdinalIgnoreCase)))
                            return L("admin-config-err-blastmode");   // NormalizeMode would silently turn a typo into "material"
                        result = new JValue(BlastRules.NormalizeMode(t));
                        return null;
                    }
                    result = new JValue(text);
                    return null;
                case JTokenType.Array:
                {
                    var arr = new JArray();
                    if (!text.Equals("none", StringComparison.OrdinalIgnoreCase) && text != "[]")
                        foreach (string part in text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)) arr.Add(part.Trim());
                    result = arr;
                    return null;
                }
                default:
                    return L("admin-config-err-complex");
            }
        }

        // ---------------------------------------------------------------- loot test

        private static TextCommandResult LootTest(ICoreServerAPI sapi, TextCommandCallingArgs args)
        {
            IServerPlayer player = args.Caller.Player as IServerPlayer;
            if (player?.Entity == null) return TextCommandResult.Error(L("cmd-kit-noplayer"));
            int count = Math.Max(1, Math.Min(5000, args.Parsers[0].IsMissing ? 200 : (int)args[0]));
            string type = args.Parsers[1].IsMissing ? "tool" : ((string)args[1]).ToLowerInvariant();
            Block vessel = sapi.World.GetBlock(new AssetLocation("game", "lootvessel-" + type));
            if (vessel == null || vessel.Id == 0) return TextCommandResult.Error(L("admin-loot-badtype", type));

            IBlockAccessor ba = sapi.World.BlockAccessor;
            Vintagestory.API.MathTools.BlockPos pos = player.Entity.Pos.AsBlockPos.UpCopy(4);
            if (ba.GetBlock(pos).Id != 0) return TextCommandResult.Error(L("admin-loot-nospace"));

            var spawned = new List<Entity>();
            EntityDelegate onSpawn = e => { if (e is EntityItem) spawned.Add(e); };
            int guns = 0, parts = 0, ammoStacks = 0, vanilla = 0, brokenWithRusted = 0;
            var perGun = new SortedDictionary<string, int>(StringComparer.Ordinal);
            sapi.Event.OnEntitySpawn += onSpawn;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    spawned.Clear();
                    ba.SetBlock(vessel.Id, pos);
                    vessel.OnBlockBroken(sapi.World, pos, null, 1f);   // the real break path: behaviours first, then the vanilla drops
                    bool any = false;
                    foreach (Entity e in spawned)
                    {
                        ItemStack s = (e as EntityItem)?.Itemstack;
                        AssetLocation code = s?.Collectible?.Code;
                        if (code != null && code.Domain == ArsenalIds.ModId)
                        {
                            any = true;
                            if (code.Path.StartsWith("rustedgun-", StringComparison.Ordinal)) { guns += s.StackSize; perGun.TryGetValue(code.Path, out int c0); perGun[code.Path] = c0 + s.StackSize; }
                            else if (code.Path.StartsWith("rustedpart-", StringComparison.Ordinal)) parts += s.StackSize;
                            else ammoStacks++;
                        }
                        else vanilla++;
                        e.Die(EnumDespawnReason.Removed);
                    }
                    if (any) brokenWithRusted++;
                }
            }
            finally
            {
                sapi.Event.OnEntitySpawn -= onSpawn;
                if (ba.GetBlock(pos).Id != 0) ba.SetBlock(0, pos);
            }
            string detail = perGun.Count == 0 ? "-" : string.Join(", ", perGun.Select(kv => kv.Key.Substring("rustedgun-".Length) + " " + kv.Value));
            return TextCommandResult.Success(L("admin-loot-result", count, type, vanilla, guns, parts, ammoStacks, brokenWithRusted, detail));
        }
    }
}
