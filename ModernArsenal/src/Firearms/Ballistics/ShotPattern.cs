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

        /// <summary>Hip fire (v0.500): the pattern grows to this multiple of the gun's real (ADS) pattern ...</summary>
        public const double HipPatternMult = 3.5;
        /// <summary>... and the pointing error of the whole shell shrinks to this share of the hip cone.</summary>
        public const double HipPointingShare = 0.6;

        /// <summary>
        /// Splits a shotgun's cone between pointing error and pattern. Aimed (<paramref name="adsWeight"/> 1) it is the real tight pattern
        /// placed by the ADS cone. At the hip the tight clump used to land anywhere inside the 3 degree hip cone (1 m off at 10 m), so a
        /// hip shot at a creature 6 m away was all or nothing; now part of the hip cone widens the pattern instead (R870: 1.8 degrees of
        /// pointing, a 2.1 degree pattern), so close hip fire reliably lands some pellets. <paramref name="spread"/> is the current cone
        /// (hip / ADS blend, moving, bloom), <paramref name="patternDeg"/> the gun's pattern (<see cref="HalfAngleDeg"/>).
        /// </summary>
        public static void Mix(double adsWeight, double spread, double patternDeg, out double pointingDeg, out double patternOutDeg)
        {
            double hip = 1 - Math.Max(0, Math.Min(1, adsWeight));
            pointingDeg = spread * (1 + (HipPointingShare - 1) * hip);
            patternOutDeg = patternDeg * (1 + (HipPatternMult - 1) * hip);
        }

        // ---- v06r-security (SRV-2): server-derived pellets. The client sends only the shell's centre line and the pattern size it used;
        // both sides place every pellet from the shot seed (server-owned, Shared.ShotSeq), so a modified client cannot stack pellets.

        /// <summary>RNG event / channels of the pattern draws (the flight uses events counted from 0 and channels 0..7).</summary>
        public const int SeedEvent = -7, SeedChannelR = 8, SeedChannelT = 9;

        /// <summary>Pellet <paramref name="pellet"/> of a seeded shell: the same centre-heavy distribution as <see cref="Sample"/>.</summary>
        public static Vec3d Seeded(Vec3d centre, double halfAngleDeg, int seed, int pellet)
        {
            if (halfAngleDeg <= 1e-6) return centre.Clone();
            return AimMath.ConeDir(centre, halfAngleDeg,
                BallisticRng.Next(seed, pellet, SeedEvent, SeedChannelR), BallisticRng.Next(seed, pellet, SeedEvent, SeedChannelT), 0.65);
        }

        /// <summary>All pellets of a seeded shell.</summary>
        public static Vec3d[] SeededPellets(Vec3d centre, double halfAngleDeg, int seed, int pellets)
        {
            var dirs = new Vec3d[Math.Max(1, pellets)];
            for (int i = 0; i < dirs.Length; i++) dirs[i] = Seeded(centre, halfAngleDeg, seed, i);
            return dirs;
        }

        /// <summary>
        /// SERVER: the pattern half angle to use for a client's claim. Aimed (<paramref name="aimed"/>: the server saw ADS, or it ended
        /// moments ago) the claim may be anything from the real pattern to the hip pattern; at the hip it must be the hip pattern. An
        /// honest claim (within float rounding) is returned unchanged, so the client's own pellets match bit for bit.
        /// </summary>
        public static double ClampClaim(float claim, double baseDeg, bool aimed)
        {
            double hi = baseDeg * HipPatternMult, lo = aimed ? baseDeg : hi;
            if (float.IsNaN(claim) || float.IsInfinity(claim)) return hi;
            if (claim < lo * (1 - 1e-5)) return lo;
            if (claim > hi * (1 + 1e-5)) return hi;
            return claim;
        }

        /// <summary>Pattern diameter in metres at a range (for tests and documentation).</summary>
        public static double DiameterAt(double halfAngleDeg, double rangeM) => 2 * rangeM * Math.Tan(halfAngleDeg * GameMath.DEG2RAD);
    }
}
