using System;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Ballistics;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Bridge
{
    /// <summary>
    /// v07-bridge dev harness: <c>/arsenal bridgetest</c> (privilege controlserver, console too) pushes <c>modernarsenal:bridge</c> on a scratch
    /// server with a fresh tree, exactly as the Backrooms mod does, and prints and logs the filled tree. <c>/arsenal bridgetest noise</c> toggles
    /// a listener that logs (and tells the caller) every <c>modernarsenal:noise</c> event, so shots and blasts can be watched.
    /// </summary>
    public static class BridgeTestCommand
    {
        private static bool noiseLogging;
        private static bool noiseRegistered;
        private static ICoreServerAPI api;
        private static IServerPlayer notify;

        public static TextCommandResult Run(ICoreServerAPI sapi, TextCommandCallingArgs args)
        {
            string mode = (args.Parsers[0].IsMissing ? "query" : (string)args[0]) ?? "query";
            if (mode == "noise") return ToggleNoise(sapi, args.Caller?.Player as IServerPlayer);
            var tree = new TreeAttribute();
            sapi.Event.PushEvent(BridgeRules.EventBridge, tree);
            string text = tree.GetInt("bridge", 0) == 0 ? "no answer: the bridge listener did not fill the tree" : BridgeModule.Describe(tree);
            sapi.Logger.Notification("[ModernArsenal] bridgetest: {0}", text);
            return TextCommandResult.Success(text);
        }

        /// <summary>
        /// <c>/arsenal noisetest x y z [gun-id|gun|frag|flash|rocket|40mm] [suppressed]</c>: pushes <c>modernarsenal:noise</c> at the position through the
        /// SAME functions the real shot / launch / explosion code calls (<see cref="BridgeNoise.PushShot"/>, <see cref="BridgeNoise.PushExplosion"/>), so it
        /// proves the real path. No player needed: from the console the entity id is 0, from a player it is the caller's. Replies with the pushed fields.
        /// </summary>
        public static TextCommandResult NoiseTest(ICoreServerAPI sapi, TextCommandCallingArgs args)
        {
            var at = new Vec3d((double)args[0], (double)args[1], (double)args[2]);
            string what = (args.Parsers[3].IsMissing ? "gun" : (string)args[3] ?? "gun").ToLowerInvariant();
            bool suppressed = !args.Parsers[4].IsMissing && ((string)args[4] ?? "").ToLowerInvariant().StartsWith("supp");
            if (what == "suppressed") { what = "gun"; suppressed = true; }
            long id = args.Caller?.Entity?.EntityId ?? 0;
            IWorldAccessor world = sapi.World;
            string err = Fire(world, at, what, suppressed, id);
            if (err != null) return TextCommandResult.Error(err);
            string text = "pushed modernarsenal:noise " + BridgeNoise.Describe(BridgeNoise.Last);
            sapi.Logger.Notification("[ModernArsenal] noisetest: {0}", text);
            return TextCommandResult.Success(text);
        }

        /// <summary>Pushes the event for <paramref name="what"/> (gun id, "gun" = m4a1, frag, flash, rocket, 40mm); returns an error text or null. <paramref name="selfTest"/>: the boot self-test (payload field selftest = true).</summary>
        public static string Fire(IWorldAccessor world, Vec3d at, string what, bool suppressed, long entityId, bool selfTest = false)
        {
            BridgeNoise.Last = null;
            switch (what)
            {
                case "frag": BridgeNoise.PushExplosion(world, at, BridgeNoise.Blast.Frag, entityId, ArsenalIds.ModId + ":grenade-frag", selfTest); break;
                case "flash": BridgeNoise.PushExplosion(world, at, BridgeNoise.Blast.Flash, entityId, ArsenalIds.ModId + ":grenade-flash", selfTest); break;
                case "rocket": BridgeNoise.PushExplosion(world, at, BridgeNoise.Blast.Rocket, entityId, "modernarsenal:rocket", selfTest); break;
                case "40mm": BridgeNoise.PushExplosion(world, at, BridgeNoise.Blast.Grenade40, entityId, "modernarsenal:ammo-40mm", selfTest); break;
                default:
                    string gid = what == "gun" ? "m4a1" : BridgeRules.NormalizeGunId(what);
                    Item gun = gid == null ? null : world.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.GunCodePrefix + gid));
                    if (gun == null) return "unknown gun or kind '" + what + "' (gun id, gun, frag, flash, rocket, 40mm)";
                    var stack = new ItemStack(gun);
                    if (suppressed)
                    {
                        Item sup = world.GetItem(new AssetLocation(ArsenalIds.ModId, ArsenalIds.AttachmentCodePrefix + "suppressor"));
                        if (sup != null) AttachmentUtil.SetAttachment(stack, ArsenalAttr.SlotMuzzle, new ItemStack(sup));
                    }
                    FirearmStats stats = FirearmStats.Compute(stack, world);
                    ShotBallistics ballistic = ShotBallistics.For(FirearmProps.FromCollectible(gun), stats);
                    bool launcher = Launchers.LauncherIds.IsLauncherCaliber(FirearmProps.FromCollectible(gun).Caliber);
                    BridgeNoise.PushShot(world, at, stats, ballistic, launcher ? BridgeNoise.KindLaunch : BridgeNoise.KindShot, entityId, gun.Code.ToString(), selfTest);
                    break;
            }
            return null;
        }

        private static TextCommandResult ToggleNoise(ICoreServerAPI sapi, IServerPlayer caller)
        {
            api = sapi;
            if (!noiseRegistered)
            {
                sapi.Event.RegisterEventBusListener(OnNoise, 0.9, BridgeRules.EventNoise);
                noiseRegistered = true;
            }
            noiseLogging = !noiseLogging;
            notify = noiseLogging ? caller : null;
            return TextCommandResult.Success(noiseLogging ? "noise logging on (server log" + (caller != null ? " and your chat" : "") + ")" : "noise logging off");
        }

        private static void OnNoise(string eventName, ref EnumHandling handling, IAttribute data)
        {
            handling = EnumHandling.PassThrough;
            if (!noiseLogging || !(data is ITreeAttribute t)) return;
            try
            {
                string line = $"noise {t.GetString("kind")} item={t.GetString("item")} radius={t.GetFloat("radius"):0.#} suppressed={t.GetBool("suppressed")} entity={t.GetLong("entityId")} at {t.GetDouble("x"):0.#},{t.GetDouble("y"):0.#},{t.GetDouble("z"):0.#}";
                api.Logger.Notification("[ModernArsenal] bridgetest: {0}", line);
                if (notify != null && notify.ConnectionState == EnumClientState.Playing) api.SendMessage(notify, GlobalConstants.GeneralChatGroup, line, EnumChatType.Notification);
            }
            catch (Exception e) { SafeRun.Warn(api?.Logger, "server.bridge.testlog", "bridgetest noise log failed", e); }
        }

        public static void Reset() { noiseLogging = false; noiseRegistered = false; notify = null; api = null; }
    }
}
