using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Showcase
{
    /// <summary>Gun racks (wall display). Registered in ModernArsenalSystem. (Finish / camo lives in Shared/CamoUtil + Gunsmith.)</summary>
    public class ShowcaseModule : IArsenalModule
    {
        private ICoreClientAPI clientApi;

        public void Start(ICoreAPI api)
        {
            api.RegisterBlockClass("MABlockGunRack", typeof(MABlockGunRack));
            api.RegisterBlockEntityClass("MABEGunRack", typeof(MABEGunRack));
            api.RegisterBlockEntityClass("MABELeanedGun", typeof(MABELeanedGun));
            api.RegisterCollectibleBehaviorClass(MABehaviorLeanable.Code, typeof(MABehaviorLeanable));
        }

        public void StartServerSide(ICoreServerAPI sapi) { }

        public void StartClientSide(ICoreClientAPI capi)
        {
            clientApi = capi;
            // Rack meshes hold atlas positions: rebuild them after a texture reload (AttachmentRenderer's own caches are dropped by GunsmithModule).
            capi.Event.ReloadTextures += OnReload;
            capi.Event.LeaveWorld += MABEGunRack.ForgetAll;
        }

        private void OnReload()
        {
            SafeRun.Guard(clientApi.Logger, "client.rack.reload", MABEGunRack.RebuildAll);
        }

        public void Dispose()
        {
            if (clientApi == null) return;
            clientApi.Event.ReloadTextures -= OnReload;
            clientApi.Event.LeaveWorld -= MABEGunRack.ForgetAll;
            MABEGunRack.ForgetAll();
        }
    }
}
