using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Debug.Client;

namespace ModernArsenal.Debug
{
    /// <summary>
    /// Wires the test menu: the <c>modernarsenal-testmenu</c> channel (both sides), the target dummy entity class, the server
    /// handler and the client dialog. Each side owns its own state (one module instance per side, no statics shared between them).
    /// </summary>
    public sealed class TestMenuModule : IArsenalModule
    {
        private TestMenuServer server;
        private TestMenuClient client;

        public void Start(ICoreAPI api)
        {
            api.RegisterEntity("MAEntityTargetDummy", typeof(MAEntityTargetDummy));
            api.Network.RegisterChannel(TestMenuIds.Channel)
                .RegisterMessageType<TestMenuActionPacket>()
                .RegisterMessageType<TestMenuReplyPacket>()
                .RegisterMessageType<TestMenuOpenPacket>()
                .RegisterMessageType<DummyHitPacket>();
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            // EnableTestMenu = false (ModConfig) skips the server side entirely; changing it needs a restart
            if (Config.ArsenalConfig.Current.EnableTestMenu) server = new TestMenuServer(sapi);
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            client = new TestMenuClient(capi);
        }

        public void Dispose()
        {
            server?.Dispose();
            server = null;
            client?.Dispose();
            client = null;
        }
    }
}
