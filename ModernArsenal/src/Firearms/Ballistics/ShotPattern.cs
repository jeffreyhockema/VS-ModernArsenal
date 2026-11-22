using System;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// v0.5 shotgun pattern: where the pellets of ONE shell land around the shell's own centre line (barrel + choke + shot), kept
    /// apart from the pointing error (the hip / ADS cone = where the whole pattern is centred, a gameplay value).
    /// A pattern is described like shooters do, as inches of pattern DIAMETER per yard of range (the diameter of the circle that holds
    /// every pellet): cylinder bore ~1.0, improved cylinder ~0.9, modified ~0.75 (see docs/reports/v05-fixup.md for the sources).
    /// </summary>
    public static class ShotPattern
    {
        /// <summary>Half angle (degrees) of the pattern cone: the diameter grows by <paramref name="inPerYd"/> inches per yard.</summary>
        public static double HalfAngleDeg(double inPerYd, double mult, int pellets)
        {
            if (pellets <= 1 || inPerYd <= 0 || mult <= 0) return 0;   // a slug has no pattern
            double ratio = inPerYd * mult * 0.0254 / 0.9144;           // diameter / range
            return Math.Atan(ratio * 0.5) * GameMath.RAD2DEG;
        }

        /// <summary>A pellet direction inside the pattern cone, denser towards the centre (real patterns are centre-heavy).</summary>
        public static Vec3d Sample(Vec3d centre, double halfAngleDeg, Random rand)
        {
            if (halfAngleDeg <= 1e-6) return centre.Clone();
            return AimMath.SampleCone(centre, halfAngleDeg, rand, 0.65);
        }

        /// <summary>Pattern diameter in metres at a range (for tests and documentation).</summary>
        public static double DiameterAt(double halfAngleDeg, double rangeM) => 2 * rangeM * Math.Tan(halfAngleDeg * GameMath.DEG2RAD);
    }
}
