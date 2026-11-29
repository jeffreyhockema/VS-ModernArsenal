using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// CLIENT: full-screen white overlay drawn at the Ortho stage plus the tinnitus sound. Purely visual; the server decided
    /// whether and how strongly this player was flashed. v06-audio: the other game sounds are muffled for a while (HearingClient.MuffleFor).
    /// </summary>
    public class FlashEffect : IRenderer
    {
        private readonly ICoreClientAPI capi;
        private float peak, duration, elapsed;
        private ILoadedSound ringing;
        private LoadedTexture white;
        private readonly Vec4f tint = new Vec4f(1f, 1f, 1f, 1f);
        /// <summary>Client flash options (the flash keys of the consolidated client config); never null.</summary>
        private ArsenalClientConfig cfg => ArsenalClientConfig.Current;

        private ArsenalClientConfig Cfg => ArsenalClientConfig.Current;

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
            float hold = cfg.ReducedFlash ? 0.05f : 0.2f;   // stays at peak for the first 20 % (5 % when reduced)
            if (t < hold) return peak;
            float k = 1f - (t - hold) / (1f - hold);
            return peak * k * k;                   // ease-out fade
        }

        public void Trigger(float intensity, float seconds)
        {
            ArsenalClientConfig c = Cfg;
            intensity = GameMath.Clamp(intensity, 0f, 1f);
            seconds = GameMath.Clamp(seconds, 0.2f, 6f);
            PlayRinging(intensity);
            ModernArsenal.Audio.HearingClient.MuffleFor(capi, Math.Min(seconds, 6f) * 0.8f * (0.4f + 0.6f * intensity));   // v06-audio: other game sounds are muffled while the ears ring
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
                    Volume = (0.25f + 0.75f * intensity) * ModernArsenal.Shared.SoundTuning.Factor("modernarsenal:sounds/explosive/tinnitus"),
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
            float lum = cfg.ReducedFlash ? 0.6f : 1f;   // one cached colour: no allocation per frame
            tint.X = lum; tint.Y = lum; tint.Z = lum; tint.W = a;
            capi.Render.Render2DTexture(white.TextureId, 0, 0, capi.Render.FrameWidth, capi.Render.FrameHeight, 200f, tint);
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
