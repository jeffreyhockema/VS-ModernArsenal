using System;
using Vintagestory.API.Common;

namespace ModernArsenal.Shared
{
    /// <summary>v052-heavy: barrel heat numbers of one gun (JSON <c>attributes.firearm.heat</c>, tools/datagen/gen-v052-heavy.js).</summary>
    public sealed class HeatSpec
    {
        /// <summary>Heat added per round (1.0 = the hottest a barrel gets).</summary>
        public float PerShot;
        /// <summary>Time constant of the exponential cooling, seconds (light barrels cool faster, the Lewis gun's radiator faster still).</summary>
        public float CoolSec = 60f;
        /// <summary>True for the guns whose rate of fire and jam chance follow the heat (BAR, Lewis, M249).</summary>
        public bool Lmg;
        public bool Valid => PerShot > 0f && CoolSec > 0f;
    }

    /// <summary>
    /// v052-heavy: barrel heat. Every gun stack keeps its heat as a value at a moment (<see cref="AttrHeat"/> at <see cref="AttrTime"/>,
    /// real seconds of <see cref="Clock"/>), written by the server on every shot: no ticking, and the heat survives switching guns, racks
    /// and slings (it just keeps cooling). Between shots the heat decays exponentially: h(t) = h0 * exp(-(t - t0) / tau).
    /// Gameplay (LMGs only, server options <c>EnableBarrelHeat</c>, <c>BarrelHeatMaxRateLoss</c>, <c>BarrelHeatMaxJamMult</c>):
    /// above <see cref="Threshold"/> the cyclic rate falls linearly to (1 - maxLoss) at full heat and the jam chance rises to maxJam x.
    /// The client reads the same attributes (and adds the shots it has not yet seen acknowledged) for the smoke and for its rate prediction.
    /// </summary>
    public static class BarrelHeat
    {
        public const string AttrHeat = "ma:heat", AttrTime = "ma:heatT";
        /// <summary>Heat where the LMG penalties start (below it a barrel is warm, not hot).</summary>
        public const float Threshold = 0.35f;
        public const float Max = 1f;
        /// <summary>Default server options.</summary>
        public const float DefaultMaxRateLoss = 0.15f, DefaultMaxJamMult = 2f;
        /// <summary>Smoke: wisps start at this heat and are full at <see cref="SmokeFull"/>.</summary>
        public const float SmokeStart = 0.10f, SmokeFull = 0.7f;

        /// <summary>Wall-clock seconds (survives server restarts, the same scale on every machine).</summary>
        public static double Clock() => (DateTime.UtcNow - Epoch).TotalSeconds;
        private static readonly DateTime Epoch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>Heat at <paramref name="now"/> from a stored value (h0 at t0). A stamp in the future (clock change) counts as "now".</summary>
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
        public static float AddShot(float h, float perShot, float gainMult)
        {
            if (float.IsNaN(h) || h < 0f) h = 0f;
            float g = Math.Max(0f, perShot) * (float.IsNaN(gainMult) ? 1f : Math.Max(0f, gainMult));
            return Math.Min(Max, h + g);
        }

        /// <summary>0 at or below the threshold, 1 at full heat.</summary>
        public static float Excess(float h)
        {
            if (!(h > Threshold)) return 0f;
            return Math.Min(1f, (h - Threshold) / (Max - Threshold));
        }

        /// <summary>Multiplier on the time between rounds (1 = cold; 1 / (1 - maxLoss) at full heat).</summary>
        public static float IntervalMult(float h, float maxRateLoss)
        {
            float loss = Clamp(maxRateLoss, 0f, 0.5f) * Excess(h);
            return 1f / (1f - loss);
        }

        /// <summary>Multiplier on the jam chance (1 = cold; maxJam at full heat).</summary>
        public static float JamMult(float h, float maxJamMult) => 1f + (Clamp(maxJamMult, 1f, 5f) - 1f) * Excess(h);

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

        /// <summary>Glow 0..1 of a very hot barrel (only above 0.75 heat; client visuals, LMGs).</summary>
        public static float Glow(float h) => h <= 0.75f ? 0f : Math.Min(1f, (h - 0.75f) / 0.25f);

        private static float Clamp(float v, float lo, float hi) => float.IsNaN(v) ? lo : v < lo ? lo : v > hi ? hi : v;

        // ---------------------------------------------------------------- stack access (both sides)

        /// <summary>Cooling time constant with the server option BarrelHeatCoolingMult (2 = cools twice as fast).</summary>
        public static float CoolSec(HeatSpec spec, float coolMult) => spec.CoolSec / Clamp(coolMult, 0.1f, 10f);

        /// <summary>Current heat of a gun stack (0 when it never fired or has no heat spec).</summary>
        public static float Get(ItemStack stack, HeatSpec spec, double now, float coolMult = 1f)
        {
            if (stack?.Attributes == null || spec == null || !spec.Valid) return 0f;
            float h0 = stack.Attributes.GetFloat(AttrHeat, 0f);
            if (!(h0 > 0f)) return 0f;
            return Decay(h0, stack.Attributes.GetDouble(AttrTime, now), now, CoolSec(spec, coolMult));
        }

        /// <summary>Server: one round fired. Writes the new heat and the stamp (the caller marks the slot dirty).</summary>
        public static float OnShot(ItemStack stack, HeatSpec spec, double now, float gainMult, float coolMult = 1f)
        {
            if (stack?.Attributes == null || spec == null || !spec.Valid) return 0f;
            float h = AddShot(Get(stack, spec, now, coolMult), spec.PerShot, gainMult);
            stack.Attributes.SetFloat(AttrHeat, (float)Math.Round(h, 4));
            stack.Attributes.SetDouble(AttrTime, Math.Round(now, 2));
            return h;
        }
    }
}
