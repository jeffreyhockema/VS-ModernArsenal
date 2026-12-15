using System.Collections.Generic;
using Cairo;
using ModernArsenal.Shared;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Registers bench block/BE, MAItemAttachment, MAItemGunKit; client side slot icons and mesh cache cleanup.</summary>
    public class GunsmithModule : IArsenalModule
    {
        public const string IconPrefix = "ma-";
        private static readonly string[] IconNames = { "optic", "muzzle", "magazine", "underbarrel", "bayonet", "gun", "kit" };

        private readonly Dictionary<string, ImageSurface> iconSurfaces = new Dictionary<string, ImageSurface>();
        private ICoreClientAPI clientApi;

        public void Start(ICoreAPI api)
        {
            api.RegisterBlockClass("MABlockGunsmithBench", typeof(MABlockGunsmithBench));
            api.RegisterBlockEntityClass("MABEGunsmithBench", typeof(MABEGunsmithBench));
            api.RegisterItemClass("MAItemAttachment", typeof(MAItemAttachment));
            api.RegisterItemClass("MAItemGunKit", typeof(MAItemGunKit));
            api.RegisterItemClass("MAItemGunPart", typeof(MAItemGunPart));   // v053-meteoric
        }

        public void StartServerSide(ICoreServerAPI sapi)
        {
        }

        public void StartClientSide(ICoreClientAPI capi)
        {
            clientApi = capi;
            foreach (string name in IconNames)
            {
                string n = name;
                capi.Gui.Icons.CustomIcons[IconPrefix + n] = (ctx, x, y, w, h, rgba) => DrawIcon(n, ctx, x, y, w, h);
            }
            // Atlas positions change on a texture reload and on leaving the world: drop cached composite meshes.
            capi.Event.LeaveWorld += AttachmentRenderer.Dispose;
            capi.Event.ReloadTextures += AttachmentRenderer.Dispose;
            capi.Event.ReloadShapes += AttachmentRenderer.Dispose;
        }

        private void DrawIcon(string name, Context ctx, int x, int y, float w, float h)
        {
            if (clientApi == null) return;
            if (!iconSurfaces.TryGetValue(name, out ImageSurface surf))
            {
                try
                {
                    surf = GuiElement.getImageSurfaceFromAsset(clientApi, new AssetLocation("modernarsenal:textures/gui/slot-" + name + ".png"));
                }
                catch
                {
                    surf = null;
                }
                iconSurfaces[name] = surf;
            }
            if (surf == null || surf.Width <= 0 || surf.Height <= 0) return;

            ctx.Save();
            ctx.Translate(x, y);
            ctx.Scale(w / surf.Width, h / surf.Height);
            ctx.SetSourceSurface(surf, 0, 0);
            ctx.PaintWithAlpha(0.55);
            ctx.Restore();
        }

        public void Dispose()
        {
            if (clientApi == null) return;   // server instance: nothing client-side to free (GL must stay on the render thread)
            clientApi.Event.LeaveWorld -= AttachmentRenderer.Dispose;
            clientApi.Event.ReloadTextures -= AttachmentRenderer.Dispose;
            clientApi.Event.ReloadShapes -= AttachmentRenderer.Dispose;
            AttachmentRenderer.Dispose();
            foreach (ImageSurface s in iconSurfaces.Values) s?.Dispose();
            iconSurfaces.Clear();
        }
    }
}
