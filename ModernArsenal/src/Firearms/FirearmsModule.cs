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
                .RegisterMessageType<ShotResultPacket>()
                .RegisterMessageType<BayonetImpactPacket>();   // v052-gaps (keep last: message ids follow the order)
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
            ClearStaticCaches();   // v06r-gorebal BAL-5
            Shared.BossRules.Load(sapi);   // v06-smallwins: config/bosses.json
            Shared.Ballistics.Load(sapi);   // config/ballistics/loads.json (both sides; singleplayer shares the table)
            server = new FirearmServer(sapi);
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            ClearStaticCaches();   // v06r-gorebal BAL-5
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
            ClearStaticCaches();   // v06r-gorebal BAL-5
        }

        /// <summary>v06r-gorebal BAL-5: the string-keyed static caches (ammo props, per-caliber types, launcher projectiles) live as long as the process: drop them when a session starts or ends.</summary>
        internal static void ClearStaticCaches()
        {
            AmmoProps.ClearCache();
            AmmoTypes.ClearCache();
            Launchers.LauncherUtil.ClearCache();
            TpPose.ClearCache();   // review-2026-12: "animation missing" must not outlive the world that had the replaced player model
        }
    }
}
