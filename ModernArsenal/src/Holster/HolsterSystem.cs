using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// v06-holster: slings and holsters (bag-slot gear, the draw / stow key, guns drawn on the body). Its own mod system, so wiring it
    /// touches no shared file; it runs right after ModernArsenalSystem (config and firearm code are up by then).
    /// </summary>
    public sealed class HolsterSystem : ModSystem
    {
        public const string Channel = "modernarsenal-holster";

        private HolsterServer server;
        private HolsterClient client;
        private SlungGunRenderer renderer;

        public override double ExecuteOrder() => 0.12;

        public override void Start(ICoreAPI api)
        {
            api.RegisterCollectibleBehaviorClass(MABehaviorGunBag.Code, typeof(MABehaviorGunBag));
            api.Network.RegisterChannel(Channel)
                .RegisterMessageType<HolsterRequestPacket>()
                .RegisterMessageType<HolsterResultPacket>();
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            try { server = new HolsterServer(api); }
            catch (Exception e) { api.Logger.Error("[ModernArsenal] Holster server failed to start: {0}", e); }
            try { HolsterDevCommand.Register(api); }   // only with MA_AUTOSHOT (screenshot harness)
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] /maholster not registered: {0}", e.Message); }
        }

        public override void StartClientSide(ICoreClientAPI api)
        {
            try { client = new HolsterClient(api); }
            catch (Exception e) { api.Logger.Error("[ModernArsenal] Holster key failed to start: {0}", e); }
            try { renderer = new SlungGunRenderer(api); }
            catch (Exception e) { api.Logger.Error("[ModernArsenal] Slung gun renderer failed to start: {0}", e); }
        }

        public override void Dispose()
        {
            try { server?.Dispose(); } catch (Exception) { /* shutting down */ }
            try { client?.Dispose(); } catch (Exception) { /* shutting down */ }
            try { renderer?.Dispose(); } catch (Exception) { /* shutting down */ }
            server = null; client = null; renderer = null;
            base.Dispose();
        }
    }
}
