using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms
{
    /// <summary>Owner: CORE agent. Registers MAItemFirearm / MAItemAmmo, the modernarsenal-fire channel, server authority and client controller.</summary>
    public class FirearmsModule : IArsenalModule
    {
        private FirearmServer server;
        private FirearmClient client;
        private ICoreClientAPI clientApi;

        public void Start(ICoreAPI api)
        {
            api.RegisterItemClass("MAItemFirearm", typeof(MAItemFirearm));
            api.RegisterItemClass("MAItemAmmo", typeof(MAItemAmmo));

            // Same message types on both sides; handlers are attached in StartServerSide / StartClientSide.
            api.Network.RegisterChannel(ArsenalIds.ChannelFire)
                .RegisterMessageType<FirePacket>()
                .RegisterMessageType<GunActionPacket>()
                .RegisterMessageType<GunEventPacket>()
                .RegisterMessageType<HitConfirmPacket>()
                .RegisterMessageType<ShotFxPacket>()
                .RegisterMessageType<GunSoundPacket>()
                .RegisterMessageType<ShotResultPacket>();
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            Shared.BossRules.Load(sapi);   // v06-smallwins: config/bosses.json
            Shared.Ballistics.Load(sapi);   // config/ballistics/loads.json (both sides; singleplayer shares the table)
            server = new FirearmServer(sapi);
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            Shared.Ballistics.Load(capi);
            client = new FirearmClient(capi);
            capi.Event.LeaveWorld += EmptyLauncherMesh.Dispose;
            // A texture-atlas / shape reload invalidates the cached unloaded-launcher mesh (stale UVs otherwise).
            capi.Event.ReloadTextures += EmptyLauncherMesh.Dispose;
            capi.Event.ReloadShapes += EmptyLauncherMesh.Dispose;
            clientApi = capi;
        }

        public void Dispose()
        {
            server?.Dispose();
            server = null;
            if (client != null)
            {
                if (clientApi != null)
                {
                    clientApi.Event.LeaveWorld -= EmptyLauncherMesh.Dispose;
                    clientApi.Event.ReloadTextures -= EmptyLauncherMesh.Dispose;
                    clientApi.Event.ReloadShapes -= EmptyLauncherMesh.Dispose;
                    clientApi = null;
                }
                client.Dispose();
                client = null;
                EmptyLauncherMesh.Dispose();
            }
            SoundUtil.ClearCache();
        }
    }
}
