using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug
{
    /// <summary>
    /// Server chat commands: <c>/arsenal kit [all|guns|ammo|attachments|bags]</c> and <c>/arsenal menu</c> (test helpers, same privilege as
    /// vanilla /giveitem: <see cref="Privilege.gamemode"/>, see Vintagestory.Server.CmdGive) and <c>/arsenal reloadconfig</c>
    /// (<see cref="Privilege.controlserver"/>, works from the server console too).
    /// Items that do not fit in the caller's inventory are dropped at their feet. The giving logic lives in <see cref="TestKit"/>.
    /// </summary>
    public static class ArsenalCommands
    {
        private const string Domain = ArsenalIds.ModId;
        private static string L(string key, params object[] args) => Lang.Get(Domain + ":" + key, args);
        /// <summary>review-2026-12: a reply in the caller's language (descriptions at registration stay in the server's).</summary>
        private static string LFor(TextCommandCallingArgs args, string key, params object[] a) => Lang.GetL(args.LanguageCode ?? Lang.CurrentLocale, Domain + ":" + key, a);

        public static void Register(ICoreServerAPI sapi)
        {
            CommandArgumentParsers parsers = sapi.ChatCommands.Parsers;
            sapi.ChatCommands.Create("arsenal")
                .WithDescription(L("cmd-arsenal-desc"))
                // The server refuses every subcommand ("Incomplete command") when the ROOT has no privilege; each subcommand keeps its own.
                .RequiresPrivilege(Privilege.chat)
                .BeginSubCommand("kit")
                    .WithDescription(L("cmd-kit-desc"))
                    .RequiresPrivilege(Privilege.gamemode)
                    .RequiresPlayer()
                    .WithExamples("/arsenal kit", "/arsenal kit guns", "/arsenal kit ammo", "/arsenal kit attachments", "/arsenal kit bags")
                    .WithArgs(parsers.OptionalWordRange("part", "all", "guns", "ammo", "attachments", "bags"))
                    .HandleWith(args => Kit(sapi, args))
                .EndSubCommand()
                .BeginSubCommand("menu")
                    .WithDescription(L("cmd-menu-desc"))
                    .RequiresPrivilege(Privilege.gamemode)
                    .RequiresPlayer()
                    .HandleWith(args => Menu(sapi, args))
                .EndSubCommand()
                .BeginSubCommand("reloadconfig")
                    .WithDescription(L("cmd-reloadconfig-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .HandleWith(args => ReloadConfig(sapi))
                .EndSubCommand()
                .BeginSubCommand("bridgetest")   // v07-bridge: pushes modernarsenal:bridge and prints the filled tree; "noise" logs the noise events
                    .WithDescription(L("cmd-bridgetest-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .WithArgs(parsers.OptionalWordRange("mode", "query", "noise"))
                    .HandleWith(args => Bridge.BridgeTestCommand.Run(sapi, args))
                .EndSubCommand()
                .BeginSubCommand("noisetest")   // v07-bridge: pushes modernarsenal:noise through the real shot / explosion path (console-safe)
                    .WithDescription(L("cmd-noisetest-desc"))
                    .RequiresPrivilege(Privilege.controlserver)
                    .WithExamples("/arsenal noisetest 512 120 512", "/arsenal noisetest 512 120 512 frag", "/arsenal noisetest 512 120 512 m79", "/arsenal noisetest 512 120 512 gun suppressed")
                    .WithArgs(parsers.Double("x"), parsers.Double("y"), parsers.Double("z"), parsers.OptionalWord("what"), parsers.OptionalWord("flag"))
                    .HandleWith(args => Bridge.BridgeTestCommand.NoiseTest(sapi, args))
                .EndSubCommand();
        }

        private static TextCommandResult ReloadConfig(ICoreServerAPI sapi)
        {
            string error = Config.ArsenalConfig.Reload(sapi, out int players);
            return error == null
                ? TextCommandResult.Success(L("cmd-reloadconfig-ok", players))
                : TextCommandResult.Error(L("cmd-reloadconfig-fail", error));
        }

        /// <summary>Asks the caller's client to open the test menu (works on a dedicated server too).</summary>
        private static TextCommandResult Menu(ICoreServerAPI sapi, TextCommandCallingArgs args)
        {
            if (!(args.Caller.Player is IServerPlayer player)) return TextCommandResult.Error(LFor(args, "cmd-kit-noplayer"));
            string why = TestMenuGate.Check(player, Config.ArsenalConfig.Current);   // TestMenuMode: Off / Creative / Always (default)
            if (why != null) return TextCommandResult.Error(LFor(args, why));
            sapi.Network.GetChannel(TestMenuIds.Channel)?.SendPacket(new TestMenuOpenPacket(), player);
            return TextCommandResult.Success(LFor(args, "cmd-menu-opened"));   // a bare Success() prints an empty chat line
        }

        private static TextCommandResult Kit(ICoreServerAPI sapi, TextCommandCallingArgs args)
        {
            Entity caller = args.Caller.Entity;
            if (caller == null) return TextCommandResult.Error(LFor(args, "cmd-kit-noplayer"));
            if (args.Caller.Player is IServerPlayer kitPlayer)
            {
                string why = TestMenuGate.Check(kitPlayer, Config.ArsenalConfig.Current);   // TestMenuMode Off means off for the kit too
                if (why != null) return TextCommandResult.Error(LFor(args, why));
            }
            string part = (args.Parsers[0].IsMissing ? "all" : (string)args[0])?.ToLowerInvariant() ?? "all";
            bool all = part == "all";
            IWorldAccessor world = sapi.World;

            // Equip cloth bags first so the extra capacity is available for everything else.
            int bagsEquipped = 0;
            if (all || part == "bags") bagsEquipped = TestKit.EquipBags(world, args.Caller.Player as IServerPlayer);
            if (part == "bags") return TextCommandResult.Success(LFor(args, "cmd-kit-bags", bagsEquipped));

            List<ItemStack> stacks = TestKit.KitStacks(world, part);
            if (stacks.Count == 0) return TextCommandResult.Error(LFor(args, "cmd-kit-empty"));

            int dropped = TestKit.Give(world, caller, stacks);
            string msg = LFor(args, "cmd-kit-done", part, stacks.Count, dropped);
            if (all) msg += " " + LFor(args, "cmd-kit-bags", bagsEquipped);
            return TextCommandResult.Success(msg);
        }
    }
}
