using System;
using Vintagestory.API.Client;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v06-smallwins: the ONE entry point for every camera shake Modern Arsenal causes (rocket backblast, nearby block-destroying
    /// blasts, flashbang bang). Scales by the client option <c>CameraShakeIntensity</c> (0..1, 0 = off). Gun recoil is not a shake.
    /// </summary>
    public static class CameraShakeUtil
    {
        /// <summary>Strength after the player's slider (pure; unit tested).</summary>
        public static float Scaled(float strength, float intensity)
        {
            if (!(strength > 0f)) return 0f;
            if (float.IsNaN(intensity)) intensity = 1f;
            return strength * Math.Min(1f, Math.Max(0f, intensity));
        }

        /// <summary>Strength of a blast felt <paramref name="dist"/> blocks away (linear falloff to nothing at <paramref name="range"/>).</summary>
        public static float BlastStrength(float power, double dist, double range)
        {
            if (dist >= range || range <= 0) return 0f;
            double k = 1.0 - dist / range;
            return (float)Math.Min(0.6, 0.12 * Math.Max(1f, power) * k * k);
        }

        public static void Add(ICoreClientAPI capi, float strength)
        {
            float s = Scaled(strength, Config.ArsenalClientConfig.Current.CameraShakeIntensity);
            if (s <= 0.001f) return;
            (capi?.World as IClientWorldAccessor)?.AddCameraShake(s);
        }
    }
}
