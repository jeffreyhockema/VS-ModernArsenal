using System;

namespace ModernArsenal.Audio
{
    /// <summary>
    /// v06-audio: "you get used to it". Pure model of the adaptation to loud enclosed gunfire.
    /// <para>
    /// An <c>exposure</c> value goes up by 1 with every loud enclosed shot (capped at <see cref="MaxExposure"/>) and falls linearly
    /// back to 0 at <see cref="DecayPerSecond"/>. The ring strength of a shot is <c>1 - exposure / 2</c>: the first shot (exposure 0)
    /// rings at full strength, the second (about 1) at half, the third (about 2) at nothing. With the cap at 2 and 0.04 per second it
    /// takes 50 s of no loud enclosed shots to be fully recovered (25 s: back to a half-strength ring); continuous shooting keeps you
    /// adapted. 50 s sits in the 45-60 s the design asked for: long enough that a firefight is not a tinnitus loop, short enough that
    /// the next room is a fresh shock. (Real recovery from a temporary threshold shift takes minutes to hours: gameplay over realism.)
    /// </para>
    /// </summary>
    public sealed class EarAdaptation
    {
        public const double MaxExposure = 2.0;
        public const double DecayPerSecond = 0.04;
        /// <summary>Ring strengths below this are not played (the third shot of a burst).</summary>
        public const float MinStrength = 0.15f;

        private double exposure;
        private double last = double.NegativeInfinity;

        /// <summary>Current exposure after decay (0 = fully recovered).</summary>
        public double Exposure(double now)
        {
            if (double.IsNegativeInfinity(last)) return 0;
            return Math.Max(0, exposure - Math.Max(0, now - last) * DecayPerSecond);
        }

        /// <summary>Ring strength (0..1) a loud enclosed shot at <paramref name="now"/> (seconds) would get, without changing state.</summary>
        public float Peek(double now) => (float)Math.Max(0, Math.Min(1, 1.0 - Exposure(now) / MaxExposure));

        /// <summary>Registers a loud enclosed shot and returns its ring strength: 0 when the ear is already adapted (below <see cref="MinStrength"/>).</summary>
        public float OnShot(double now)
        {
            double e = Exposure(now);
            float strength = (float)Math.Max(0, Math.Min(1, 1.0 - e / MaxExposure));
            exposure = Math.Min(MaxExposure, e + 1.0);
            last = now;
            return strength < MinStrength ? 0f : strength;
        }

        public void Reset() { exposure = 0; last = double.NegativeInfinity; }
    }
}
