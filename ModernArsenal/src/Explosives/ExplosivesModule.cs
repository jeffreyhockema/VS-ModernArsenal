using System;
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
            api.Network.RegisterChannel(ArsenalIds.ChannelExplosives).RegisterMessageType<FlashPacket>().RegisterMessageType<BlastFxPacket>().RegisterMessageType<SuppressPacket>();
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            serverSide = true;
            // The server pushes FlashPackets from Flashbang.Detonate. Here: a pulled pin must not outlive the player's session.
            sapi.Event.PlayerDisconnect += MAItemGrenade.OnPlayerLeft;
            sapi.Event.PlayerNowPlaying += MAItemGrenade.OnPlayerJoined;
            sapi.Event.RegisterGameTickListener(MAItemGrenade.ServerTick, 250);   // v06r-security (SYS-2): re-pin a grenade moved out of the hand
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            flash = new FlashEffect(capi);
            cookHud = new GrenadeCookHud(capi);
            debris = new BlastDebrisFx(capi);
            capi.Network.GetChannel(ArsenalIds.ChannelExplosives)
                .SetMessageHandler<FlashPacket>(p => { flash?.Trigger(p.Intensity, p.Duration); CameraShakeUtil.Add(capi, 0.2f * Math.Min(1f, Math.Max(0f, p.Intensity))); })   // v06-smallwins: the bang shakes a little
                .SetMessageHandler<SuppressPacket>(p => { try { if (p != null) Feedback.SuppressionFx.Current?.Blast(p.Amount); } catch (System.Exception e) { capi.Logger.Warning("[ModernArsenal] suppression failed: {0}", e.Message); } })   // v052-underfire
                .SetMessageHandler<BlastFxPacket>(p => { try { debris?.Handle(p); ShakeFromBlast(capi, p); } catch (System.Exception e) { capi.Logger.Warning("[ModernArsenal] blast fx failed: {0}", e.Message); } });
        }

        // v06-smallwins: block-destroying blasts shake the camera of players within 24 blocks (scaled by CameraShakeIntensity)
        private static void ShakeFromBlast(ICoreClientAPI capi, BlastFxPacket p)
        {
            var e = capi.World?.Player?.Entity;
            if (e == null || p == null) return;
            double dx = e.Pos.X - p.X, dy = e.Pos.Y - p.Y, dz = e.Pos.Z - p.Z;
            CameraShakeUtil.Add(capi, CameraShakeUtil.BlastStrength(p.Power, Math.Sqrt(dx * dx + dy * dy + dz * dz), 24.0));
        }

        public void Dispose()
        {
            debris = null;
            flash?.Dispose();
            flash = null;
            cookHud?.Dispose();
            cookHud = null;
            if (serverSide) { Flashbang.Dispose(); GrenadePins.Clear(); }   // v06r-security
            GrenadeProps.ClearCache();
        }
    }
}
