using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Ballistics;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>v06r-security (SRV-2): helpers of the server-derived shotgun pattern (see Shared.ShotSeq and ShotPattern.Seeded).</summary>
    public partial class FirearmServer
    {
        /// <summary>After ADS ends the client's pattern opens over the ADS blend; the aimed claim is still accepted this long.</summary>
        public const long AdsPatternGraceMs = 500;

        /// <summary>A shell whose pellets both sides derive from the shot seed: several pellets and a real pattern.</summary>
        internal static bool PatternSeeded(int pellets, double patternBaseDeg) => pellets >= 2 && patternBaseDeg > 0;

        internal static bool AimedForPattern(ShooterState st, long now) => st.Ads || now - st.AdsOffMs <= AdsPatternGraceMs;

        /// <summary>Server-placed pellets around <paramref name="mean"/> (a packet that did not send one direction per pellet).</summary>
        private Vec3d[] ResampleCone(Vec3d mean, double coneDeg, int pellets)
        {
            var dirs = new Vec3d[pellets];
            for (int i = 0; i < pellets; i++) dirs[i] = AimMath.SampleCone(mean, coneDeg, sapi.World.Rand);
            return dirs;
        }
    }
}
