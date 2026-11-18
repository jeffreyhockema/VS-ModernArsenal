using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Screen-space overlays (Ortho stage): the sniper/scope overlay (square texture centred, black bars on the sides) and the
    /// hitmarker flash at the crosshair (white = hit, red = headshot, 0.15 s). Textures are loaded lazily; a missing texture just
    /// skips that overlay.
    /// </summary>
    public class OverlayRenderer : IRenderer
    {
        private static readonly AssetLocation ScopeTex = new AssetLocation("modernarsenal:textures/gui/scope-overlay.png");
        private static readonly AssetLocation HitTex = new AssetLocation("modernarsenal:textures/gui/hitmarker.png");
        private static readonly AssetLocation KillTex = new AssetLocation("modernarsenal:textures/gui/killmarker.png");
        private const float HitmarkerSeconds = 0.15f, KillSeconds = 0.35f;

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
        private readonly System.Collections.Generic.Dictionary<string, LoadedTexture> overrides = new System.Collections.Generic.Dictionary<string, LoadedTexture>();

        public double RenderOrder => 0.9;
        public int RenderRange => 0;

        public OverlayRenderer(ICoreClientAPI capi)
        {
            this.capi = capi;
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
            if (ScopeAlpha <= 0.01f && hitLeft <= 0f) return;
            EnsureTextures();
            int w = capi.Render.FrameWidth, h = capi.Render.FrameHeight;

            LoadedTexture scopeTex = ScopeTexOverride != null ? Override(ScopeTexOverride) : scope;
            if (ScopeAlpha > 0.01f && scopeTex != null && scopeTex.TextureId != 0)
            {
                float size = h;
                float x0 = (w - size) / 2f;
                var tint = new Vec4f(1, 1, 1, ScopeAlpha);
                capi.Render.Render2DTexture(scopeTex.TextureId, x0, 0, size, size, 40f, tint);
                // Black bars left/right of the square overlay.
                if (x0 > 0 && white != null && white.TextureId != 0)
                {
                    var black = new Vec4f(0, 0, 0, ScopeAlpha);
                    capi.Render.Render2DTexture(white.TextureId, 0, 0, x0 + 1, h, 40f, black);
                    capi.Render.Render2DTexture(white.TextureId, x0 + size - 1, 0, x0 + 1, h, 40f, black);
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
                    float s = (float)(28 * RuntimeEnvScale()) * hitScale * (hitKill ? 1.5f : hitHead ? 1.25f : 1f) * pop;
                    var col = hitKill ? new Vec4f(1f, 0.1f, 0.08f, a) : hitHead ? new Vec4f(1f, 0.55f, 0.1f, a) : new Vec4f(1f, 1f, 1f, a);
                    capi.Render.Render2DTexture(tex.TextureId, (w - s) / 2f, (h - s) / 2f, s, s, 60f, col);
                }
            }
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
            scope?.Dispose();
            foreach (LoadedTexture t in overrides.Values) t?.Dispose();
            hit?.Dispose();
            kill?.Dispose();
            white?.Dispose();
        }
    }
}
