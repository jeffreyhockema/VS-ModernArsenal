using System;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Dynamic muzzle-flash light: a short-lived point light at the muzzle for every unsuppressed shot (own and other players').
    /// VS 1.22.7 has a real dynamic-light API: <c>IRenderAPI.AddPointLight(IPointLight)</c> / <c>RemovePointLight</c> (vanilla uses it
    /// for lightning). Every frame SystemRenderPlayerEffects copies the registered lights (plus light-emitting entities) into the
    /// shader uniforms, up to the player's "max dynamic lights" graphics setting (default 10; 0 = off), and the chunk, entity,
    /// standard and particle shaders light their vertices with them (fogandlight.vsh getPointLightRgbv). So terrain, creatures and
    /// our own first-person gun (standard shader) are lit by it.
    /// Colour encoding (decompiled AddPointLight(Vec3f, Vec3d) + the shader): the uniform gets (Color.Z, Color.Y, Color.X) as RGB,
    /// the shader uses normalize(rgb) as the colour and length(rgb) as the range in blocks (capped at 25), and the light is
    /// stronger when the sun light at the vertex is low. The range is faded to 0 over the flash life, then the light is removed.
    /// A small fixed pool (no allocation per shot); the oldest light is recycled when all are busy.
    /// </summary>
    public class MuzzleLights : IRenderer
    {
        private sealed class Light : IPointLight
        {
            public Vec3f Color { get; set; } = new Vec3f();
            public Vec3d Pos { get; set; } = new Vec3d();
            public double Born;
            public float Range;
            public bool Added;
        }

        private const int Pool = 6;
        /// <summary>Seconds a flash light lives (it fades linearly).</summary>
        public const float Life = 0.075f;
        // Warm muzzle-flash colour (r, g, b), normalized by the shader anyway.
        private const float R = 1f, G = 0.68f, B = 0.32f;

        private readonly ICoreClientAPI capi;
        private readonly Light[] lights = new Light[Pool];
        private double time;
        private readonly Action frame, onTrip;
        private float dtNow;

        public bool Enabled = true;
        public double RenderOrder => 0.01;
        public int RenderRange => 0;

        public MuzzleLights(ICoreClientAPI capi)
        {
            this.capi = capi;
            for (int i = 0; i < Pool; i++) lights[i] = new Light();
            frame = () => Tick(dtNow);
            onTrip = RemoveAll;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Before, "modernarsenal-muzzlelights");
        }

        /// <summary>Starts a flash light at <paramref name="pos"/> (world). big = sniper / shotgun / LMG / launcher.</summary>
        public void Flash(Vec3d pos, bool big, float intensity = 1f)
        {
            if (!Enabled || pos == null || intensity <= 0.001f) return;
            try
            {
                Light l = lights[0];
                for (int i = 0; i < Pool; i++)
                {
                    if (!lights[i].Added) { l = lights[i]; break; }
                    if (lights[i].Born < l.Born) l = lights[i];
                }
                l.Pos.Set(pos.X, pos.Y, pos.Z);
                l.Range = (big ? 9f : 6.5f) * (0.3f + 0.7f * intensity);
                l.Born = time;
                SetColor(l, 1f);
                if (!l.Added) { capi.Render.AddPointLight(l); l.Added = true; }
            }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.muzzlelight", "Muzzle light failed", e); }
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            dtNow = dt;
            SafeRun.Guard(capi.Logger, "client.muzzlelights", frame, onTrip);
        }

        private void Tick(float dt)
        {
            time += dt;
            for (int i = 0; i < Pool; i++)
            {
                Light l = lights[i];
                if (!l.Added) continue;
                float k = 1f - (float)((time - l.Born) / Life);
                if (k <= 0f || !Enabled)
                {
                    capi.Render.RemovePointLight(l);
                    l.Added = false;
                    continue;
                }
                SetColor(l, k);
            }
        }

        private static void SetColor(Light l, float k)
        {
            // Range shrinks with the fade (the shader derives the range from the vector length).
            float len = l.Range * Math.Max(0.05f, k);
            float n = (float)Math.Sqrt(R * R + G * G + B * B);
            l.Color.Set(B / n * len, G / n * len, R / n * len);   // stored as (b, g, r): the engine swaps to rgb
        }

        private void RemoveAll()
        {
            foreach (Light l in lights)
            {
                if (!l.Added) continue;
                try { capi.Render.RemovePointLight(l); } catch (Exception) { }
                l.Added = false;
            }
        }

        public void Dispose()
        {
            RemoveAll();
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Before);
        }
    }
}
