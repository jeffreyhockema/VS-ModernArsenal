using System;

namespace ModernArsenal.Shared
{
    /// <summary>v052-heavy: barrel heat numbers of one gun (JSON <c>attributes.firearm.heat</c>, tools/datagen/gen-v052-heavy.js).</summary>
    public sealed class HeatSpec
    {
        /// <summary>Heat added per round (1.0 = the hottest a barrel gets).</summary>
        public float PerShot;
        /// <summary>Time constant of the exponential cooling, seconds (light barrels cool faster, the Lewis gun's radiator faster still).</summary>
        public float CoolSec = 60f;
        public bool Valid => PerShot > 0f && CoolSec > 0f;
    }

    /// <summary>
    /// v052-heavy: barrel heat, the source of the barrel smoke. Since v052-trim (2026-12-03, user decision) it is client-only bookkeeping with no
    /// gameplay effect at all: no rate of fire or jam change, no server option, nothing stored on the gun stack. Each client keeps a heat value at
    /// a moment for its own gun (its own shots) and for every other player (their shot packets), both on that client's own clock
    /// (<c>capi.ElapsedMilliseconds</c>, never a wall clock compared across machines). Between shots the heat decays exponentially:
    /// h(t) = h0 * exp(-(t - t0) / tau). Old stacks that still carry the pre-trim attributes <c>ma:heat</c> / <c>ma:heatT</c> are harmless:
    /// nothing reads them.
    /// </summary>
    public static class BarrelHeat
    {
        public const float Max = 1f;
        /// <summary>Smoke: wisps start at this heat and are full at <see cref="SmokeFull"/>.</summary>
        public const float SmokeStart = 0.10f, SmokeFull = 0.7f;

        /// <summary>Heat at <paramref name="now"/> from a value (h0 at t0, seconds of the same clock). A stamp in the future counts as "now".</summary>
        public static float Decay(float h0, double t0, double now, float coolSec)
        {
            if (!(h0 > 0f) || float.IsInfinity(h0)) return 0f;
            double dt = now - t0;
            if (double.IsNaN(dt) || dt < 0) dt = 0;
            double tau = Math.Max(1.0, coolSec);
            float h = (float)(Math.Min(h0, Max) * Math.Exp(-dt / tau));
            return h < 1e-4f ? 0f : h;
        }

        /// <summary>Heat after one more round fired at the given heat (clamped at <see cref="Max"/>).</summary>
        public static float AddShot(float h, float perShot)
        {
            if (float.IsNaN(h) || h < 0f) h = 0f;
            return Math.Min(Max, h + Math.Max(0f, perShot));
        }

        /// <summary>Smoke strength 0..1 for a heat value (client visuals).</summary>
        public static float SmokeStrength(float h)
        {
            if (!(h > SmokeStart)) return 0f;
            return Math.Min(1f, (h - SmokeStart) / (SmokeFull - SmokeStart));
        }

        /// <summary>
        /// How long the muzzle keeps trailing wisps after the last shot, seconds: a few seconds, longer the hotter
        /// (2 s just above the smoke start, 9 s at full heat).
        /// </summary>
        public static float SmokeSeconds(float h) => SmokeStrength(h) <= 0f ? 0f : 2f + 7f * SmokeStrength(h);
    }

    /// <summary>
    /// v052-trim: one barrel's heat on one client's clock (seconds): the value right after the last shot and when that shot was. No game
    /// objects, so the own gun and every other player's gun follow the same rules and the tests can drive it.
    /// </summary>
    public struct HeatTrack
    {
        /// <summary>Heat right after the last shot (0 = never fired).</summary>
        public float H;
        /// <summary>Time of the last shot (client clock, seconds).</summary>
        public double T;

        /// <summary>The heat now.</summary>
        public float At(double now, HeatSpec spec) => spec == null ? 0f : BarrelHeat.Decay(H, T, now, spec.CoolSec);

        /// <summary>A round was fired at <paramref name="now"/>: the barrel heats by one round on top of what is left.</summary>
        public void Shot(double now, HeatSpec spec)
        {
            if (spec == null || !spec.Valid) return;
            H = BarrelHeat.AddShot(At(now, spec), spec.PerShot);
            T = now;
        }

        /// <summary>Seconds since the last shot (<see cref="double.MaxValue"/> when the barrel never fired).</summary>
        public double SinceShot(double now) => H > 0f ? now - T : double.MaxValue;
    }
}
