using System;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Feedback
{
    /// <summary>
    /// v052-underfire: client side of suppression. A 0..1 value builds when someone else's bullet passes close (<see cref="Pass"/>, from
    /// the client's own deterministic flight simulation of the shot or from the instant-shot packet) or an explosion goes off near the
    /// player (<see cref="Blast"/>, from the server's <c>SuppressPacket</c>), and decays with a 3 s half-life (<see cref="Suppression"/>).
    /// It drives (1) a dark vignette with a grey edge layer (a slight desaturation of the screen edges) drawn at the Ortho stage and
    /// (2) a short camera flinch: a kick of at most 1.5 degrees that returns within 0.25 s. The flinch moves the look direction like
    /// the recoil does and gives back exactly what it took (the net change is zero), it never changes spread or the shot the server
    /// simulates. Settings: SuppressionEffect (0 = off), CameraShakeIntensity (scales the flinch), ReducedFlash (softer, slower vignette).
    /// Client only, main thread only. No allocation per frame.
    /// </summary>
    public sealed class SuppressionFx : IRenderer
    {
        /// <summary>The running instance (the explosives channel handler reaches it here); null off the client.</summary>
        public static SuppressionFx Current { get; private set; }

        private const float PitchMin = 1.5857964f, PitchMax = 4.697389f;   // the engine's look limits (see RecoilController)
        private const int MaxFlinches = 3;

        private readonly ICoreClientAPI capi;
        private readonly Random rand = new Random();
        private LoadedTexture edge;
        private readonly Vec4f dark = new Vec4f(0.02f, 0.02f, 0.03f, 0f), grey = new Vec4f(0.55f, 0.56f, 0.58f, 0f);
        private float value, shown;
        private double lastFlinchT = double.NegativeInfinity;
        private long lastDrawLog;

        // active flinches: peak radians (pitch, yaw), age seconds
        private readonly float[] fp = new float[MaxFlinches], fy = new float[MaxFlinches], fage = new float[MaxFlinches];
        private int fcount;
        private float peakPitch, peakYaw, pitch0;   // dev harness log only
        private float appliedPitch, appliedYaw;   // what the flinch has moved the look by so far (radians, pitch positive = down)

        /// <summary>Set every frame by the gun controller: 0..1 how far the held gun is aimed down sights (eases the flinch).</summary>
        public float AdsT;

        public double RenderOrder => 0.97;
        public int RenderRange => 1;

        /// <summary>The current suppression value 0..1 (tests and the AutoShot log).</summary>
        public float Value => value;

        public SuppressionFx(ICoreClientAPI capi)
        {
            this.capi = capi;
            Current = this;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Before, "ma-suppress-flinch");
            capi.Event.RegisterRenderer(this, EnumRenderStage.Ortho, "ma-suppress-vignette");
            capi.Event.LeaveWorld += Reset;
            edge = new LoadedTexture(capi, 0, 1, 1);   // a 1x1 white texture tinted per band (the scope bars do the same; a 64x64 alpha ramp texture drew nothing in game)
            try { capi.Render.LoadOrUpdateTextureFromRgba(new[] { -1 }, false, 0, ref edge); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] suppression vignette texture: {0}", e.Message); }
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Before);
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Ortho);
            capi.Event.LeaveWorld -= Reset;
            edge?.Dispose();
            edge = null;
            if (Current == this) Current = null;
        }

        private double Now => capi.ElapsedMilliseconds / 1000.0;

        /// <summary>A bullet of another player passed <paramref name="missDist"/> m from the head.</summary>
        public void Pass(Gore.Shared.CaliberClass cal, double missDist)
        {
            float a = Suppression.PassAmount(cal, missDist);
            if (a > 0f) Add(a, "bullet pass " + missDist.ToString("0.00") + " m, " + cal);
        }

        /// <summary>A blast went off near the player (the server worked the strength out from its injure radius and the distance).</summary>
        public void Blast(float amount) { if (amount > 0f) Add(amount, "blast"); }

        private void Add(float amount, string why)
        {
            ArsenalClientConfig cfg = ArsenalClientConfig.Current;
            if (cfg.SuppressionEffect <= 0.001f) return;
            value = Suppression.Combine(value, amount);
            float deg = Suppression.FlinchDegrees(amount, cfg.SuppressionEffect, cfg.CameraShakeIntensity, AdsT);
            bool flinched = false;
            double now = Now;
            if (deg > 0.01f && now - lastFlinchT >= Suppression.MinFlinchGapS && fcount < MaxFlinches)
            {
                lastFlinchT = now;
                float rad = deg * GameMath.DEG2RAD;
                fp[fcount] = rad * 0.8f;                                  // the head dips
                fy[fcount] = rad * 0.6f * (rand.Next(2) == 0 ? -1f : 1f); // and turns a little
                fage[fcount] = 0f;
                if (fcount == 0 && capi.World?.Player?.Entity != null) { pitch0 = capi.World.Player.Entity.Pos.Pitch; peakPitch = 0f; peakYaw = 0f; }
                fcount++;
                flinched = true;
            }
            if (Debug.Client.AutoShotSystem.Active)
                capi.Logger.Notification("[ModernArsenal] suppression +{0:0.00} ({1}) -> {2:0.00}, flinch {3:0.00} deg{4}", amount, why, value, flinched ? deg : 0f, flinched ? "" : " (skipped)");
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (stage == EnumRenderStage.Before) { Flinch(Math.Min(dt, 0.1f)); return; }
            if (value <= 0f && shown <= 0f) return;
            ArsenalClientConfig cfg = ArsenalClientConfig.Current;
            float d = Math.Min(dt, 0.1f);
            value = Suppression.Decay(value, d);
            shown = Suppression.Shown(shown, value, d, cfg.ReducedFlash);
            if (cfg.SuppressionEffect <= 0.001f) { value = 0f; shown = 0f; return; }
            float da = Suppression.VignetteAlpha(shown, cfg.SuppressionEffect, cfg.ReducedFlash);
            if (Debug.Client.AutoShotSystem.Active && capi.ElapsedMilliseconds - lastDrawLog > 400) { lastDrawLog = capi.ElapsedMilliseconds; capi.Logger.Notification("[ModernArsenal] vignette: value {0:0.00} shown {1:0.00} alpha {2:0.00} texture {3}", value, shown, da, edge?.TextureId ?? -1); }
            if (da <= 0.004f || edge == null || edge.TextureId == 0) return;
            float w = capi.Render.FrameWidth, h = capi.Render.FrameHeight;
            Bands(w, h, grey, Suppression.DesaturateAlpha(shown, cfg.SuppressionEffect, cfg.ReducedFlash), 38f, 0.16f);
            Bands(w, h, dark, da, 39f, 0.30f);
        }

        private const int BandCount = 9;

        /// <summary>Stepped edge gradient: BandCount rings from the screen edge inward over <paramref name="depth"/> of the short side, each lighter than the one outside it (alpha follows (1 - t)^1.6, so it is strongest at the edge).</summary>
        private void Bands(float w, float h, Vec4f color, float alpha, float z, float depth)
        {
            if (alpha <= 0.003f) return;
            float step = Math.Min(w, h) * depth / BandCount;
            for (int k = 0; k < BandCount; k++)
            {
                float t = (k + 0.5f) / BandCount;
                color.W = alpha * (float)Math.Pow(1f - t, 1.6);
                float o = k * step, inner = o + step;
                capi.Render.Render2DTexture(edge.TextureId, 0, o, w, step, z, color);                 // bottom
                capi.Render.Render2DTexture(edge.TextureId, 0, h - inner, w, step, z, color);         // top
                capi.Render.Render2DTexture(edge.TextureId, o, inner, step, h - 2f * inner, z, color);          // left
                capi.Render.Render2DTexture(edge.TextureId, w - inner, inner, step, h - 2f * inner, z, color);  // right
            }
        }

        /// <summary>Moves the look by the flinch curve and gives it all back: the offset of each flinch follows <see cref="Suppression.FlinchCurve"/> and is gone after 0.25 s.</summary>
        private void Flinch(float dt)
        {
            if (fcount == 0 && appliedPitch == 0f && appliedYaw == 0f) return;
            var ent = capi.World?.Player?.Entity;
            if (ent == null || !capi.Input.MouseGrabbed) { if (fcount == 0) { appliedPitch = 0f; appliedYaw = 0f; } return; }   // a GUI is open: do not fight it
            float wantP = 0f, wantY = 0f;
            for (int i = 0; i < fcount; i++)
            {
                fage[i] += dt;
                float c = Suppression.FlinchCurve(fage[i]);
                wantP += fp[i] * c;
                wantY += fy[i] * c;
                if (fage[i] >= (float)Suppression.FlinchSeconds) { fp[i] = fp[fcount - 1]; fy[i] = fy[fcount - 1]; fage[i] = fage[fcount - 1]; fcount--; i--; }
            }
            bool ending = fcount == 0;
            if (ending) { wantP = 0f; wantY = 0f; }   // exact return
            float dP = wantP - appliedPitch, dY = wantY - appliedYaw;
            if (Math.Abs(dP) < 1e-6f && Math.Abs(dY) < 1e-6f) return;
            float before = ent.Pos.Pitch;
            ent.Pos.Pitch = GameMath.Clamp(before + dP, PitchMin, PitchMax);
            capi.Input.MousePitch = ent.Pos.Pitch;
            appliedPitch += ent.Pos.Pitch - before;   // what really moved (a clamp at the look limit takes less, and gives back less)
            if (dY != 0f)
            {
                capi.Input.MouseYaw += dY;
                ent.Pos.Yaw = capi.Input.MouseYaw;
                appliedYaw += dY;
            }
            peakPitch = Math.Max(peakPitch, Math.Abs(appliedPitch)); peakYaw = Math.Max(peakYaw, Math.Abs(appliedYaw));
            if (ending && Debug.Client.AutoShotSystem.Active)
                capi.Logger.Notification("[ModernArsenal] flinch finished: peak {0:0.00} deg pitch, {1:0.00} deg yaw; look pitch changed by {2:0.0000} deg in total, left over {3:0.0000} / {4:0.0000} deg",
                    peakPitch * GameMath.RAD2DEG, peakYaw * GameMath.RAD2DEG, (ent.Pos.Pitch - pitch0) * GameMath.RAD2DEG, appliedPitch * GameMath.RAD2DEG, appliedYaw * GameMath.RAD2DEG);
        }

        private void Reset()
        {
            value = 0f; shown = 0f; fcount = 0; appliedPitch = 0f; appliedYaw = 0f; lastFlinchT = double.NegativeInfinity;
        }
    }
}
