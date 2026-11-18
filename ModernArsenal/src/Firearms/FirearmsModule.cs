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
                .RegisterMessageType<ShotFxPacket>();
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            server = new FirearmServer(sapi);
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            client = new FirearmClient(capi);
            capi.Event.LeaveWorld += EmptyLauncherMesh.Dispose;
        }

        public void Dispose()
        {
            server?.Dispose();
            server = null;
            if (client != null)
            {
                client.Dispose();
                client = null;
                EmptyLauncherMesh.Dispose();
            }
            SoundUtil.ClearCache();
        }
    }
}
