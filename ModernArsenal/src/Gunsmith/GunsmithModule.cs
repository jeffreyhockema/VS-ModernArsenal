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
        public const string OffSuffix = "-off";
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
                capi.Gui.Icons.CustomIcons[IconPrefix + n] = (ctx, x, y, w, h, rgba) => DrawIcon(n, ctx, x, y, w, h, rgba, false);
                // v060: the same silhouette with a red cross over it, for attachment slots the gun on the bench does not have
                capi.Gui.Icons.CustomIcons[IconPrefix + n + OffSuffix] = (ctx, x, y, w, h, rgba) => DrawIcon(n, ctx, x, y, w, h, rgba, true);
            }
            // Atlas positions change on a texture reload and on leaving the world: drop cached composite meshes.
            capi.Event.LeaveWorld += AttachmentRenderer.Dispose;
            capi.Event.ReloadTextures += AttachmentRenderer.Dispose;
            capi.Event.ReloadShapes += AttachmentRenderer.Dispose;
        }

        /// <summary>The slot PNG is only a mask: filled with the colour the slot grid passes (vanilla hints: black at 0.2), a bit stronger since ours are filled shapes.</summary>
        private void DrawIcon(string name, Context ctx, int x, int y, float w, float h, double[] rgba, bool crossed)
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
            double r = 0, g = 0, b = 0, a = 0.2;
            if (rgba != null && rgba.Length >= 4) { r = rgba[0]; g = rgba[1]; b = rgba[2]; a = rgba[3]; }
            ctx.SetSourceRGBA(r, g, b, System.Math.Min(1.0, a * 1.8));   // 0.36 for the vanilla 0.2 hint alpha
            ctx.MaskSurface(surf, 0, 0);
            if (crossed)
            {
                ctx.SetSourceRGBA(0.62, 0.12, 0.10, 0.85);
                ctx.LineWidth = surf.Width * 0.07;
                ctx.LineCap = LineCap.Round;
                double m = surf.Width * 0.14, e = surf.Width - m, eh = surf.Height - m;
                ctx.MoveTo(m, m); ctx.LineTo(e, eh);
                ctx.MoveTo(e, m); ctx.LineTo(m, eh);
                ctx.Stroke();
            }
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
