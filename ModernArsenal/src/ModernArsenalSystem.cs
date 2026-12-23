using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Debug;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms;
using ModernArsenal.Gunsmith;
using ModernArsenal.Restoration;
using ModernArsenal.Showcase;

namespace ModernArsenal
{
    /// <summary>
    /// Module wiring contract. Each module registers its own classes/channels/handlers.
    /// </summary>
    public interface IArsenalModule
    {
        /// <summary>Runs on both sides. Register item/block/entity/BE classes and network channels + message types here.</summary>
        void Start(ICoreAPI api);
        void StartServerSide(ICoreServerAPI sapi);
        void StartClientSide(ICoreClientAPI capi);
        void Dispose();
    }

    /// <summary>
    /// Entry point of the mod. Owned by scaffold/integration only.
    /// </summary>
    public class ModernArsenalSystem : ModSystem
    {
        /// <summary>Common API of the current side (server api on the server, client api on the client).</summary>
        public ICoreAPI Api { get; private set; }
        public ICoreServerAPI ServerApi { get; private set; }
        public ICoreClientAPI ClientApi { get; private set; }

        private readonly IArsenalModule[] modules =
        {
            new FirearmsModule(),
            new ExplosivesModule(),
            new Launchers.LaunchersModule(),   // v06-launchers: 40 mm grenade entity + the M576 load (after FirearmsModule, which loads loads.json)
            new GunsmithModule(),
            new ShowcaseModule(),   // gun racks (Showcase/); finishes live in Gunsmith/ + Shared/CamoUtil
            new RestorationModule(),   // rusted guns, ruin loot (Restoration/)
            new TestMenuModule(),   // test / cheat menu + target dummy (Debug/)
            new Bridge.BridgeModule(),   // v07-bridge: cross-mod event bridge with the Backrooms mod
            new Gore.GoreModule(),  // damage visuals: blood, decals, wounds, dismemberment, targets (Gore/, docs/GORE_ARCHITECTURE.md)
        };

        public override void Start(ICoreAPI api)
        {
            Api = api;
            ArsenalConfig.RegisterChannel(api);
            foreach (IArsenalModule m in modules) Guard(api, m, "Start", () => m.Start(api));
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            ServerApi = api;
            ArsenalConfig.StartServerSide(api);
            foreach (IArsenalModule m in modules) Guard(api, m, "StartServerSide", () => m.StartServerSide(api));
            try { ArsenalCommands.Register(api); } // /arsenal kit (test kit, privilege "gamemode" like /giveitem)
            catch (Exception e) { api.Logger.Error("[ModernArsenal] Registering /arsenal failed: {0}", e); }
        }

        public override void StartClientSide(ICoreClientAPI api)
        {
            ClientApi = api;
            Shared.SafeRun.ResetAll();   // review-2026-12: circuit breakers tripped in an earlier world of this game process start fresh (singleplayer: the integrated server's too)
            ArsenalConfig.StartClientSide(api);
            ClientConfigUi.Start(api);   // per-player client config + .maconfig (must load before the modules read it)
            foreach (IArsenalModule m in modules) Guard(api, m, "StartClientSide", () => m.StartClientSide(api));
        }

        public override void Dispose()
        {
            foreach (IArsenalModule m in modules)
            {
                try { m.Dispose(); }
                catch (Exception e) { Api?.Logger.Error("[ModernArsenal] {0}.Dispose failed: {1}", m.GetType().Name, e); }
            }
            if (Api is ICoreServerAPI) ArsenalConfig.ServerStopped(); else if (Api is ICoreClientAPI capiC) { ClientConfigUi.Dispose(capiC); ArsenalConfig.ClientStopped(); }
            base.Dispose();
        }

        /// <summary>One broken module must not prevent the others from loading.</summary>
        private static void Guard(ICoreAPI api, IArsenalModule m, string phase, Action action)
        {
            try { action(); }
            catch (Exception e) { api.Logger.Error("[ModernArsenal] {0}.{1} failed: {2}", m.GetType().Name, phase, e); }
        }
    }
}
