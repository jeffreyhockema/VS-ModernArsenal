using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Screen-space overlays (Ortho stage): the sniper/scope overlay (square texture centred, black bars on the sides), the red-dot
    /// reticle, and the hitmarker at the crosshair (white = hit, orange = headshot, 0.15 s; red kill marker, 0.35 s). Textures are
    /// loaded lazily; a missing texture just skips that overlay.
    /// </summary>
    public class OverlayRenderer : IRenderer
    {
        private static readonly AssetLocation ScopeTex = new AssetLocation("modernarsenal:textures/gui/scope-overlay.png");
        private static readonly AssetLocation HitTex = new AssetLocation("modernarsenal:textures/gui/hitmarker.png");
        private static readonly AssetLocation KillTex = new AssetLocation("modernarsenal:textures/gui/killmarker.png");
        private const float HitmarkerSeconds = 0.15f, KillSeconds = 0.35f;
        /// <summary>v0.600: the hit / headshot marker 28 -> 36 px (with the outlined texture): the marker read as part of the crosshair and vanished on bright targets.</summary>
        private const float HitmarkerPx = 36f;

        private readonly ICoreClientAPI capi;
        private LoadedTexture scope, hit, kill, white;
        private bool texturesTried;
        private float hitLeft;
        private bool hitHead, hitKill;
        private float hitTotal = HitmarkerSeconds, hitScale = 1f;

        /// <summary>Scope overlay opacity 0..1, set by the controller every frame.</summary>
        public float ScopeAlpha;
        /// <summary>Optional optic overlay texture instead of the scope (view-model adsOverlay, e.g. the RPG-7 PGO-7); null = scope.</summary>
        public string ScopeTexOverride;
        /// <summary>Red-dot reticle (r, g, b, dotPx, glowPx) and its opacity 0..1, set by the controller every frame.</summary>
        public float[] DotSpec;
        public float DotAlpha;
        private LoadedTexture dotTex;
        private readonly System.Collections.Generic.Dictionary<string, LoadedTexture> overrides = new System.Collections.Generic.Dictionary<string, LoadedTexture>();
        /// <summary>v0.600: the vanilla crosshair is hidden while a scope overlay is drawn (the reticle is the aim point).</summary>
        private readonly CrosshairHider crosshair;

        public double RenderOrder => 0.9;
        public int RenderRange => 0;

        // review-2026-12: guarded like the other renderers (an exception escaping the Ortho stage is fatal on the client)
        private const string Ctx = "client.overlay";
        private readonly Action frame, onTrip;
        private float frameDt;

        public OverlayRenderer(ICoreClientAPI capi)
        {
            this.capi = capi;
            crosshair = new CrosshairHider(capi);
            frame = () => Frame(frameDt);
            onTrip = () => { ScopeAlpha = 0f; DotAlpha = 0f; hitLeft = 0f; crosshair.Set(false); };
            ModernArsenal.Shared.SafeRun.Reset(Ctx);
            capi.Event.RegisterRenderer(this, EnumRenderStage.Ortho, "modernarsenal-overlay");
        }

        /// <summary>Hit = white X ticks; headshot = larger, orange-red; kill = a big red full X (longer). Scale comes from the client config.</summary>
        public void ShowHitmarker(bool headshot, bool killed, float scale)
        {
            hitKill = killed;
            hitHead = headshot;
            hitTotal = killed ? KillSeconds : HitmarkerSeconds;
            hitLeft = hitTotal;
            hitScale = scale;
        }

        private void EnsureTextures()
        {
            if (texturesTried) return;
            texturesTried = true;
            scope = new LoadedTexture(capi);
            hit = new LoadedTexture(capi);
            try { capi.Render.GetOrLoadTexture(ScopeTex, ref scope); } catch (Exception e) { capi.Logger.Warning("[ModernArsenal] {0}: {1}", ScopeTex, e.Message); }
            // IRenderAPI.RenderRectangle only draws an OUTLINE; a 1x1 white texture tinted black fills the scope side bars.
            white = new LoadedTexture(capi, 0, 1, 1);
            try { capi.Render.LoadOrUpdateTextureFromRgba(new[] { -1 }, false, 0, ref white); } catch (Exception e) { capi.Logger.Warning("[ModernArsenal] white texture: {0}", e.Message); }
            kill = new LoadedTexture(capi);
            try { capi.Render.GetOrLoadTexture(KillTex, ref kill); } catch (Exception e) { capi.Logger.Warning("[ModernArsenal] {0}: {1}", KillTex, e.Message); }
            try { capi.Render.GetOrLoadTexture(HitTex, ref hit); } catch (Exception e) { capi.Logger.Warning("[ModernArsenal] {0}: {1}", HitTex, e.Message); }
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            frameDt = dt;
            ModernArsenal.Shared.SafeRun.Guard(capi.Logger, Ctx, frame, onTrip);
        }

        private void Frame(float dt)
        {
            // runs before the engine's crosshair (Ortho order 1.02); iron sights and red dots keep the crosshair as before
            crosshair.Set(ScopeAlpha > 0.01f);
            if (ScopeAlpha <= 0.01f && hitLeft <= 0f && DotAlpha <= 0.01f) return;
            EnsureTextures();
            int w = capi.Render.FrameWidth, h = capi.Render.FrameHeight;
            if (DotAlpha > 0.01f && DotSpec != null) DrawDot(w, h);

            LoadedTexture scopeTex = ScopeTexOverride != null ? Override(ScopeTexOverride) : scope;
            if (ScopeAlpha > 0.01f && scopeTex != null && scopeTex.TextureId != 0)
            {
                float size = h;
                float x0 = (w - size) / 2f;
                capi.Render.Render2DTexture(scopeTex.TextureId, x0, 0, size, size, 40f, Tint(1, 1, 1, ScopeAlpha));
                // Black bars left/right of the square overlay.
                if (x0 > 0 && white != null && white.TextureId != 0)
                {
                    capi.Render.Render2DTexture(white.TextureId, 0, 0, x0 + 1, h, 40f, Tint(0, 0, 0, ScopeAlpha));
                    capi.Render.Render2DTexture(white.TextureId, x0 + size - 1, 0, x0 + 1, h, 40f, Tint(0, 0, 0, ScopeAlpha));
                }
            }

            if (hitLeft > 0f)
            {
                hitLeft -= dt;
                LoadedTexture tex = hitKill && kill != null && kill.TextureId != 0 ? kill : hit;
                if (tex != null && tex.TextureId != 0)
                {
                    float a = GameMath.Clamp(hitLeft / hitTotal, 0f, 1f);
                    float pop = hitKill ? 1f + 0.35f * (1f - a) * (1f - a) : 1f;   // the kill marker grows slightly as it fades
                    float s = (float)((hitKill ? 28f * 1.5f : HitmarkerPx * (hitHead ? 1.25f : 1f)) * RuntimeEnvScale()) * hitScale * pop;   // the kill marker keeps its size
                    Vec4f col = hitKill ? Tint(1f, 0.1f, 0.08f, a) : hitHead ? Tint(1f, 0.55f, 0.1f, a) : Tint(1f, 1f, 1f, a);
                    capi.Render.Render2DTexture(tex.TextureId, (w - s) / 2f, (h - s) / 2f, s, s, 60f, col);
                }
            }
        }

        // one tint reused by every 2D draw of the frame (Render2DTexture reads it at once): no Vec4f per draw per frame (v0.500)
        private readonly Vec4f tint = new Vec4f();
        private Vec4f Tint(float r, float g, float b, float a) { tint.Set(r, g, b, a); return tint; }

        /// <summary>Soft round white blob (alpha falloff), tinted at draw time: the core and the bloom of the reticle.</summary>
        private void DrawDot(int w, int h)
        {
            if (dotTex == null)
            {
                dotTex = new LoadedTexture(capi, 0, 64, 64);
                int[] px = new int[64 * 64];
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float d = (float)Math.Sqrt((x - 31.5) * (x - 31.5) + (y - 31.5) * (y - 31.5)) / 32f;
                        float a = d >= 1f ? 0f : (float)Math.Pow(1f - d, 2.2);
                        px[y * 64 + x] = (((int)(a * 255f)) << 24) | 0xFFFFFF;
                    }
                try { capi.Render.LoadOrUpdateTextureFromRgba(px, false, 0, ref dotTex); } catch (Exception e) { capi.Logger.Warning("[ModernArsenal] dot texture: {0}", e.Message); }
            }
            if (dotTex.TextureId == 0) return;
            float sc = h / 1080f;
            float glow = DotSpec[4] * sc * 1.6f, core = DotSpec[3] * sc * 1.6f;
            float cx = w / 2f, cy = h / 2f;
            Vec4f cg = Tint(DotSpec[0], DotSpec[1], DotSpec[2], 0.55f * DotAlpha);
            capi.Render.Render2DTexture(dotTex.TextureId, cx - glow / 2f, cy - glow / 2f, glow, glow, 45f, cg);
            float mid = core * 2.6f;
            capi.Render.Render2DTexture(dotTex.TextureId, cx - mid / 2f, cy - mid / 2f, mid, mid, 46f, cg);
            Vec4f cm = Tint(DotSpec[0], DotSpec[1] * 0.6f + 0.2f, DotSpec[2] * 0.6f + 0.2f, 0.95f * DotAlpha);
            capi.Render.Render2DTexture(dotTex.TextureId, cx - core / 2f, cy - core / 2f, core, core, 47f, cm);
            capi.Render.Render2DTexture(dotTex.TextureId, cx - core / 2f, cy - core / 2f, core, core, 48f, cm);
        }

        private LoadedTexture Override(string path)
        {
            if (overrides.TryGetValue(path, out LoadedTexture t)) return t;
            t = new LoadedTexture(capi);
            try { capi.Render.GetOrLoadTexture(new AssetLocation(path), ref t); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] {0}: {1}", path, e.Message); }
            overrides[path] = t;
            return t;
        }

        private static double RuntimeEnvScale()
        {
            try { return Math.Max(1.0, Vintagestory.API.Config.RuntimeEnv.GUIScale); } catch { return 1.0; }
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Ortho);
            crosshair.Dispose();
            scope?.Dispose();
            foreach (LoadedTexture t in overrides.Values) t?.Dispose();
            hit?.Dispose();
            kill?.Dispose();
            white?.Dispose();
            dotTex?.Dispose();
        }
    }
}
