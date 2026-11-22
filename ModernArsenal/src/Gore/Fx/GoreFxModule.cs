using System;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Fx
{
    /// <summary>
    /// W1 OWNED. FX pipeline: GoreServer (ShotResolver / Explosion hook, GoreFxPacket), GoreFxClient (sprays, exits, headshot bursts, drips,
    /// trails), blood on the first-person gun and the scope lens, config wiring (GoreSettings sources), the <c>.magore</c> debug command.
    /// Contract: docs/GORE_ARCHITECTURE.md. Never throws out of these methods (GoreModule guards them, but a throw disables the workstream).
    /// </summary>
    public sealed class GoreFxModule : IArsenalModule
    {
        private static readonly GoreServerConfig FallbackServer = new GoreServerConfig();
        private static readonly GoreClientPrefs prefs = new GoreClientPrefs();
        private static int prefsVersion = -1;

        private GoreServer server;
        private GoreFxClient client;
        private ICoreClientAPI capi;

        public void Start(ICoreAPI api) { }

        // ------------------------------------------------------------------ config wiring

        /// <summary>The server options: ArsenalConfig.Current is per side (server threads: the loaded file; the client thread: the synced copy).</summary>
        private static GoreServerConfig ServerCfg() => ArsenalConfig.Current?.Gore ?? FallbackServer;

        /// <summary>The client prefs, mirrored from the flat fields of ArsenalClientConfig whenever its Version changed.</summary>
        private static GoreClientPrefs ClientPrefs()
        {
            ArsenalClientConfig c = ArsenalClientConfig.Current;
            if (prefsVersion != ArsenalClientConfig.Version && c != null)
            {
                prefsVersion = ArsenalClientConfig.Version;
                prefs.GoreLevel = c.GoreLevel;
                prefs.BloodOnGun = c.BloodOnGun;
                prefs.MaxDecalsClient = c.MaxDecalsClient;
                prefs.DecalLifetimeClient = c.DecalLifetimeClient;
                prefs.GoreLodDistance = c.GoreLodDistance;
                prefs.ShowWoundsOnPlayers = c.ShowWoundsOnPlayers;
                prefs.BulletHoles = c.BulletHoles;
            }
            return prefs;
        }

        // ------------------------------------------------------------------ server

        public void StartServerSide(ICoreServerAPI sapi)
        {
            GoreSettings.ServerSource = ServerCfg;
            server = new GoreServer(sapi);
            server.Start();
            sapi.Logger.Notification("[ModernArsenal] Gore FX server hooks active (GoreEnabled={0}, MaxGoreLevel={1})", ServerCfg().GoreEnabled, ServerCfg().MaxGoreLevel);
        }

        // ------------------------------------------------------------------ client

        public void StartClientSide(ICoreClientAPI capi)
        {
            this.capi = capi;
            GoreSettings.ServerSource = ServerCfg;
            GoreSettings.ClientSource = ClientPrefs;
            client = new GoreFxClient(capi);
            GoreClientServices.Fx = client;
            capi.Network.GetChannel(GoreIds.Channel)
                .SetMessageHandler<GoreFxPacket>(pkt => SafeRun.Guard(capi.Logger, GoreIds.CtxClientFx, () => client?.OnPacket(pkt)));
            if (ArsenalClientConfig.DevCommandsEnabled)   // .magore is a developer tool (DevTools or MA_DEV=1)
            try
            {
                var parsers = capi.ChatCommands.Parsers;
                capi.ChatCommands.Create("magore")
                    .WithDescription("Gore FX debug (client): level [0-2], clear, stats, spray <material>")
                    .WithArgs(parsers.OptionalWord("action"), parsers.OptionalWord("arg"))
                    .HandleWith(Command);
            }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Could not register .magore: {0}", e.Message); }
        }

        private TextCommandResult Command(TextCommandCallingArgs args)
        {
            string action = (args[0] as string ?? "").ToLowerInvariant();
            string arg = args[1] as string;
            try
            {
                switch (action)
                {
                    case "level":
                        if (arg != null)
                        {
                            string err = ArsenalClientConfig.Set(capi, nameof(ArsenalClientConfig.GoreLevel), arg);
                            if (err != null) return TextCommandResult.Error(err);
                        }
                        return TextCommandResult.Success("GoreLevel " + ArsenalClientConfig.Current.GoreLevel + ", effective " + GoreSettings.EffectiveLevel + " (server cap " + GoreSettings.Server.MaxGoreLevel + ", enabled " + GoreSettings.Server.GoreEnabled + ")");
                    case "clear":
                        GoreClientServices.Decals?.ClearAll();
                        client?.WipeGun();
                        client?.Trails.Clear();
                        return TextCommandResult.Success("gore cleared");
                    case "stats":
                    {
                        var sb = new StringBuilder();
                        sb.Append("level ").Append(GoreSettings.EffectiveLevel);
                        sb.Append(" | packets ").Append(client?.PacketsHandled ?? 0).Append(", sprays ").Append(client?.SpraysDrawn ?? 0);
                        sb.Append(" | trails ").Append(client?.Trails.TrackedCount ?? 0);
                        sb.Append(" | decals ").Append(GoreClientServices.Decals?.BlockDecalCount ?? -1).Append("/").Append(GoreSettings.MaxDecals);
                        sb.Append(", attached ").Append(GoreClientServices.Decals?.AttachedCount ?? -1);
                        sb.Append(" | gun flecks ").Append(client?.Gun.Active == true ? "on" : "off");
                        sb.Append(" | decals svc ").Append(GoreClientServices.Decals != null).Append(", body svc ").Append(GoreClientServices.Body != null);
                        return TextCommandResult.Success(sb.ToString());
                    }
                    case "spray":
                    {
                        GoreMaterial m = GoreMaterialTable.Current.Get(arg ?? "blood");
                        if (m == null) return TextCommandResult.Error("unknown material " + arg);
                        EntityPlayer me = capi.World.Player.Entity;
                        Vec3d eye = me.CameraPos;
                        Vec3d fwd = me.Pos.GetViewVector().ToVec3d();
                        var at = new Vec3d(eye.X + fwd.X * 3, eye.Y + fwd.Y * 3 - 0.3, eye.Z + fwd.Z * 3);
                        var rng = new GoreRng(Environment.TickCount);
                        GoreLevel level = GoreSettings.EffectiveLevel;
                        client.Sprayer.Entry(at, fwd, 1f, false, ref rng, m, level);
                        client.Sprayer.Exit(at, fwd, 1f, ref rng, m, level);
                        return TextCommandResult.Success("sprayed " + m.Code);
                    }
                    default:
                        return TextCommandResult.Success("usage: .magore level [0-2] | clear | stats | spray <material>");
                }
            }
            catch (Exception e)
            {
                SafeRun.Warn(capi.Logger, "client.magore", ".magore failed", e);
                return TextCommandResult.Error(e.Message);
            }
        }

        public void Dispose()
        {
            if (server != null) { server.Stop(); server = null; }
            if (client != null)
            {
                if (GoreClientServices.Fx == client) GoreClientServices.Fx = null;
                client.Dispose();
                client = null;
            }
        }
    }
}
