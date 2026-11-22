using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Explosives
{
    /// <summary>Registers MAItemGrenade, MAEntityRocket, MAEntityGrenade and the modernarsenal-explosives channel (flashbang effect).</summary>
    public class ExplosivesModule : IArsenalModule
    {
        private FlashEffect flash;
        private GrenadeCookHud cookHud;
        private BlastDebrisFx debris;
        private bool serverSide;

        public void Start(ICoreAPI api)
        {
            api.RegisterItemClass("MAItemGrenade", typeof(MAItemGrenade));
            api.RegisterEntity("MAEntityRocket", typeof(MAEntityRocket));
            api.RegisterEntity("MAEntityGrenade", typeof(MAEntityGrenade));
            api.Network.RegisterChannel(ArsenalIds.ChannelExplosives).RegisterMessageType<FlashPacket>().RegisterMessageType<BlastFxPacket>();
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            serverSide = true;
            // The server pushes FlashPackets from Flashbang.Detonate. Here: a pulled pin must not outlive the player's session.
            sapi.Event.PlayerDisconnect += MAItemGrenade.OnPlayerLeft;
            sapi.Event.PlayerNowPlaying += MAItemGrenade.OnPlayerJoined;
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            flash = new FlashEffect(capi);
            cookHud = new GrenadeCookHud(capi);
            debris = new BlastDebrisFx(capi);
            capi.Network.GetChannel(ArsenalIds.ChannelExplosives)
                .SetMessageHandler<FlashPacket>(p => flash?.Trigger(p.Intensity, p.Duration))
                .SetMessageHandler<BlastFxPacket>(p => { try { debris?.Handle(p); } catch (System.Exception e) { capi.Logger.Warning("[ModernArsenal] blast fx failed: {0}", e.Message); } });
        }

        public void Dispose()
        {
            debris = null;
            flash?.Dispose();
            flash = null;
            cookHud?.Dispose();
            cookHud = null;
            if (serverSide) Flashbang.Dispose();
            GrenadeProps.ClearCache();
        }
    }
}
