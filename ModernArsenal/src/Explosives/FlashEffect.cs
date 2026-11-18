using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Explosives
{
    /// <summary>Client-only accessibility settings (ModConfig/modernarsenal-client.json).</summary>
    public class FlashClientConfig
    {
        public const string FileName = "modernarsenal-client.json";
        /// <summary>Highest overlay opacity (0.05..1). Lower it to keep flashbangs from whiting the screen out completely.</summary>
        public float FlashMaxOpacity = 0.95f;
        /// <summary>Grey overlay (60 %) with a longer, gentler fade instead of pure white.</summary>
        public bool ReducedFlash = false;
    }

    /// <summary>
    /// CLIENT: full-screen white overlay drawn at the Ortho stage plus the tinnitus sound. Purely visual; the server decided
    /// whether and how strongly this player was flashed. Muffling vanilla sounds is not possible with the public API, so skipped.
    /// </summary>
    public class FlashEffect : IRenderer
    {
        private readonly ICoreClientAPI capi;
        private float peak, duration, elapsed;
        private ILoadedSound ringing;
        private LoadedTexture white;
        private FlashClientConfig cfg;

        /// <summary>Client flash options; never null (defaults when the file is missing or unreadable).</summary>
        private FlashClientConfig Cfg
        {
            get
            {
                if (cfg != null) return cfg;
                try
                {
                    cfg = capi.LoadModConfig<FlashClientConfig>(FlashClientConfig.FileName);
                    if (cfg == null) { cfg = new FlashClientConfig(); capi.StoreModConfig(cfg, FlashClientConfig.FileName); }
                }
                catch (Exception e)
                {
                    capi.Logger.Warning("[ModernArsenal] client flash config: {0}", e.Message);
                    cfg ??= new FlashClientConfig();
                }
                cfg.FlashMaxOpacity = GameMath.Clamp(cfg.FlashMaxOpacity, 0.05f, 1f);
                return cfg;
            }
        }

        public double RenderOrder => 0.99;   // on top of most HUD
        public int RenderRange => 1;

        public FlashEffect(ICoreClientAPI capi)
        {
            this.capi = capi;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Ortho, "ma-flash");
            capi.Event.LeaveWorld += Reset;
            // IRenderAPI.RenderRectangle only draws an outline: fill the screen with a tinted 1x1 white texture instead.
            white = new LoadedTexture(capi, 0, 1, 1);
            try { capi.Render.LoadOrUpdateTextureFromRgba(new[] { -1 }, false, 0, ref white); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] flash white texture: {0}", e.Message); }
        }

        /// <summary>Current overlay alpha (0..1).</summary>
        private float Alpha()
        {
            if (peak <= 0f || duration <= 0f) return 0f;
            float t = elapsed / duration;
            if (t >= 1f) return 0f;
            float hold = cfg != null && cfg.ReducedFlash ? 0.05f : 0.2f;   // stays at peak for the first 20 % (5 % when reduced)
            if (t < hold) return peak;
            float k = 1f - (t - hold) / (1f - hold);
            return peak * k * k;                   // ease-out fade
        }

        public void Trigger(float intensity, float seconds)
        {
            FlashClientConfig c = Cfg;
            intensity = GameMath.Clamp(intensity, 0f, 1f);
            seconds = GameMath.Clamp(seconds, 0.2f, 6f);
            PlayRinging(intensity);
            if (c.ReducedFlash) seconds = Math.Min(seconds * 1.5f, 6f);
            intensity = Math.Min(intensity, c.FlashMaxOpacity);
            // a weaker second flash must not shorten a stronger one that is still running
            if (intensity < Alpha()) return;
            peak = intensity;
            duration = seconds;
            elapsed = 0f;
        }

        private void PlayRinging(float intensity)
        {
            try
            {
                StopRinging();
                ringing = capi.World.LoadSound(new SoundParams
                {
                    Location = new AssetLocation("modernarsenal:sounds/explosive/tinnitus"),
                    ShouldLoop = false,
                    DisposeOnFinish = true,
                    Volume = 0.25f + 0.75f * intensity,
                    Range = 16f,
                    Position = new Vec3f(),
                    RelativePosition = true,   // relative to the listener: otherwise the source sits at world (0,0,0)
                    SoundType = EnumSoundType.Sound
                });
                ringing?.Start();
            }
            catch (Exception) { ringing = null; }
        }

        private void StopRinging()
        {
            if (ringing == null) return;
            try { ringing.Stop(); ringing.Dispose(); } catch (Exception) { }
            ringing = null;
        }

        public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
        {
            if (peak <= 0f) return;
            elapsed += deltaTime;
            float a = Alpha();
            if (a <= 0.005f)
            {
                peak = 0f;
                return;
            }
            if (white == null || white.TextureId == 0) return;
            capi.Render.Render2DTexture(white.TextureId, 0, 0, capi.Render.FrameWidth, capi.Render.FrameHeight, 200f, cfg != null && cfg.ReducedFlash ? new Vec4f(0.6f, 0.6f, 0.6f, a) : new Vec4f(1f, 1f, 1f, a));
        }

        private void Reset()
        {
            peak = 0f;
            StopRinging();
        }

        public void Dispose()
        {
            capi.Event.LeaveWorld -= Reset;
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Ortho);
            StopRinging();
            white?.Dispose();
            white = null;
        }
    }
}
