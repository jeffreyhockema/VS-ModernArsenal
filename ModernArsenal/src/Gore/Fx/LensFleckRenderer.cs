using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Fx
{
    /// <summary>
    /// W1 OWNED. Soft red smears on the scope lens while the scope overlay is up (after a point-blank kill while aiming). Ortho stage,
    /// order 0.91 (after the vanilla-style overlay renderer at 0.9). The 2x2 texture <c>textures/gore/lensflecks.png</c> is cut into
    /// four small textures once; each smear is one of them, placed inside the scope circle, slowly running down and drying.
    /// </summary>
    internal sealed class LensFleckRenderer : IRenderer
    {
        public const float LifeSeconds = 10f;
        private const int Max = 5;

        private readonly ICoreClientAPI capi;
        private readonly LoadedTexture[] quad = new LoadedTexture[4];
        private bool looked, ready;
        private bool active;
        private float age;
        private float tr, tg, tb;
        private readonly float[] fx = new float[Max], fy = new float[Max], fs = new float[Max];
        private readonly int[] ft = new int[Max];
        private int count;
        private readonly Vec4f color = new Vec4f(1, 1, 1, 1);

        public double RenderOrder => 0.91;
        public int RenderRange => 1;

        public LensFleckRenderer(ICoreClientAPI capi)
        {
            this.capi = capi;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Ortho, "modernarsenal-lensflecks");
            capi.Event.LeaveWorld += Wipe;
        }

        public void Wipe() { active = false; count = 0; }

        /// <summary>2-5 smears; only drawn while the scope overlay hides the gun. Needs the BloodOnGun option and gore level Full.</summary>
        public void Splash(GoreMaterial m, ref GoreRng rng, float scale)
        {
            if (!GoreSettings.BloodOnGun || m?.Fluid == null || m.Fluid.Length < 3) return;
            FirearmClient fc = FirearmClient.Instance;
            if (fc == null || fc.Ads.T < 0.3f) return;   // only while aiming: otherwise there is no lens to splash
            if (!Ensure()) return;
            count = Math.Min(Max, 2 + rng.Next(3) + (scale > 1.5f ? 1 : 0));
            for (int i = 0; i < count; i++)
            {
                // inside the scope circle (radius ~ 0.4 of the frame height around the centre)
                float a = rng.NextFloat() * 6.2832f, rr = (float)Math.Sqrt(rng.NextFloat()) * 0.36f;
                fx[i] = 0.5f + (float)Math.Cos(a) * rr * 0.56f;   // x as a fraction of the width: the circle is a fraction of the height
                fy[i] = 0.5f + (float)Math.Sin(a) * rr;
                fs[i] = rng.Range(0.22f, 0.4f);
                ft[i] = rng.Next(4);
            }
            tr = Math.Min(1.2f, m.Fluid[0] / 140f);
            tg = Math.Min(1.2f, m.Fluid[1] / 50f);
            tb = Math.Min(1.2f, m.Fluid[2] / 55f);
            age = 0f;
            active = true;
        }

        private bool Ensure()
        {
            if (looked) return ready;
            looked = true;
            try
            {
                var loc = new AssetLocation(ArsenalIds.ModId, GoreIds.LensFleckTexture);
                IAsset a = capi.Assets.TryGet(loc);
                if (a == null) return false;
                BitmapRef bmp = a.ToBitmap(capi);
                if (bmp == null) return false;
                try
                {
                    int w = bmp.Width, h = bmp.Height, hw = w / 2, hh = h / 2;
                    int[] px = bmp.Pixels;
                    if (px == null || px.Length < w * h) return false;
                    var part = new int[hw * hh];
                    for (int q = 0; q < 4; q++)
                    {
                        int ox = (q & 1) * hw, oy = (q >> 1) * hh;
                        for (int y = 0; y < hh; y++) Array.Copy(px, (oy + y) * w + ox, part, y * hw, hw);
                        quad[q] = new LoadedTexture(capi) { Width = hw, Height = hh };
                        capi.Render.LoadOrUpdateTextureFromBgra(part, true, 0, ref quad[q]);
                    }
                    ready = true;
                }
                finally { bmp.Dispose(); }
            }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.lensflecks", "Lens flecks could not be prepared", e); ready = false; }
            return ready;
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (!active) return;
            age += dt;
            FirearmClient fc = FirearmClient.Instance;
            if (age > LifeSeconds || fc == null || !GoreSettings.BloodOnGun) { Wipe(); return; }
            if (!fc.HideHeldGun) return;   // only on the scope overlay
            try
            {
                IRenderAPI r = capi.Render;
                float W = r.FrameWidth, H = r.FrameHeight;
                float dry = GameMath.Clamp(age / 3f, 0f, 1f);
                float fade = age < LifeSeconds - 2f ? 1f : Math.Max(0f, (LifeSeconds - age) / 2f);
                float dk = 1f - 0.45f * dry;
                color.Set(tr * dk, tg * dk, tb * dk, 0.9f * fade);
                float run = Math.Min(0.05f, age * 0.006f);   // slowly runs down the glass
                for (int i = 0; i < count; i++)
                {
                    float s = fs[i] * H;
                    r.Render2DTexture(quad[ft[i]].TextureId, fx[i] * W - s * 0.5f, (fy[i] + run) * H - s * 0.5f, s, s, 52f, color);
                }
            }
            catch (Exception e)
            {
                SafeRun.Warn(capi.Logger, "client.lensflecks.draw", "Lens flecks failed", e);
                Wipe();
            }
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Ortho);
            capi.Event.LeaveWorld -= Wipe;
            for (int i = 0; i < quad.Length; i++)
                if (quad[i] != null) { try { quad[i].Dispose(); } catch (Exception) { } quad[i] = null; }
        }
    }
}
