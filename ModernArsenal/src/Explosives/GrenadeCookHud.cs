using System;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// CLIENT: small fuse bar under the crosshair while a grenade is being cooked (hold RMB). Fed from
    /// <see cref="MAItemGrenade.OnHeldInteractStep"/>; hides itself shortly after the last update, so a missed Stop can never leave it on screen.
    /// </summary>
    public class GrenadeCookHud : IRenderer
    {
        public static GrenadeCookHud Instance;

        private readonly ICoreClientAPI capi;
        private LoadedTexture white;
        private readonly Vec4f backTint = new Vec4f(0f, 0f, 0f, 0.55f), barTint = new Vec4f(1f, 1f, 0.1f, 1f);
        private float used, fuse;
        private long lastUpdateMs;
        private bool visible;

        public double RenderOrder => 0.97;
        public int RenderRange => 1;

        public GrenadeCookHud(ICoreClientAPI capi)
        {
            this.capi = capi;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Ortho, "ma-grenadecook");
            white = new LoadedTexture(capi, 0, 1, 1);
            try { capi.Render.LoadOrUpdateTextureFromRgba(new[] { -1 }, false, 0, ref white); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] cook hud texture: {0}", e.Message); }
            Instance = this;
        }

        public void Update(float secondsUsed, float fuseSeconds)
        {
            used = secondsUsed;
            fuse = fuseSeconds;
            lastUpdateMs = Environment.TickCount64;
            visible = fuseSeconds > 0f;
        }

        public void Hide() => visible = false;

        public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
        {
            if (!visible) return;
            if (Environment.TickCount64 - lastUpdateMs > 400) { visible = false; return; }
            if (white == null || white.TextureId == 0) return;

            float left = GameMath.Clamp(1f - used / fuse, 0f, 1f);
            float scale = RuntimeEnv.GUIScale;
            float w = 120f * scale, h = 8f * scale;
            float x = capi.Render.FrameWidth / 2f - w / 2f;
            float y = capi.Render.FrameHeight / 2f + 40f * scale;

            capi.Render.Render2DTexture(white.TextureId, x - 2, y - 2, w + 4, h + 4, 50f, backTint);
            // green -> red as the fuse runs down; blink in the last second
            float r = 1f - left, g = left * 0.9f + 0.1f;
            float a = (used > fuse - 1f && ((int)(used * 8f) & 1) == 0) ? 0.55f : 0.95f;
            barTint.X = r; barTint.Y = g; barTint.Z = 0.1f; barTint.W = a;
            capi.Render.Render2DTexture(white.TextureId, x, y, w * left, h, 51f, barTint);
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Ortho);
            white?.Dispose();
            white = null;
            if (Instance == this) Instance = null;
        }
    }
}
