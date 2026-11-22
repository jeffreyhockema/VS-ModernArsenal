using System;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;
using Vintagestory.API.MathTools;
using Xunit;
using Xunit.Abstractions;

namespace ModernArsenal.Tests
{
    /// <summary>v0.500: hip-fired shotguns reliably hit up close; the aimed pattern stays the real, tight one.</summary>
    public class ShotgunHipTests
    {
        private readonly ITestOutputHelper log;
        public ShotgunHipTests(ITestOutputHelper log) { this.log = log; }

        /// <summary>Share of shells (out of n) that put at least <paramref name="need"/> pellets on a w x h target at range r, sampled like FirearmClient.FireOne.</summary>
        private static double HitShare(double spread, double adsW, double patternDeg, int pellets, double r, double w, double h, int need, int n, Random rand)
        {
            ShotPattern.Mix(adsW, spread, patternDeg, out double pointing, out double pattern);
            var aim = new Vec3d(1, 0, 0);
            int ok = 0;
            for (int s = 0; s < n; s++)
            {
                Vec3d centre = AimMath.SampleCone(aim, pointing, rand);
                int hits = 0;
                for (int i = 0; i < pellets; i++)
                {
                    Vec3d d = ShotPattern.Sample(centre, pattern, rand);
                    double y = d.Y / d.X * r, z = d.Z / d.X * r;
                    if (Math.Abs(y) <= h / 2 && Math.Abs(z) <= w / 2) hits++;
                }
                if (hits >= need) ok++;
            }
            return ok / (double)n;
        }

        [Theory]
        [InlineData("r870", 0.75)]
        [InlineData("spas12", 1.0)]
        public void HipFireAtFiveToEightMetresHitsADeer(string gun, double inPerYd)
        {
            FirearmProps g = BTest.Gun(gun);
            Assert.Equal(inPerYd, g.PatternInPerYd, 3);
            double pattern = ShotPattern.HalfAngleDeg(g.PatternInPerYd, 1, 9);
            var rand = new Random(17);
            foreach (double r in new[] { 5.0, 8.0 })
            {
                // a deer's side seen at hip height: about 0.9 m long and 0.5 m tall (the body box; the legs not counted)
                double hip = HitShare(g.HipSpread, 0, pattern, 9, r, 0.9, 0.5, 3, 4000, rand);
                log.WriteLine($"{gun} hip {g.HipSpread} deg, pattern {pattern:0.00} deg: {hip:P1} of shells put 3+ of 9 pellets on the body at {r} m");
                Assert.True(hip >= 0.95, gun + " at " + r + " m: " + hip);
            }
        }

        [Fact]
        public void AimedPatternIsUnchanged()
        {
            ShotPattern.Mix(1, 1.0, 0.6, out double pointing, out double pattern);
            Assert.Equal(1.0, pointing, 9);
            Assert.Equal(0.6, pattern, 9);
            ShotPattern.Mix(0, 3.0, 0.6, out pointing, out pattern);
            Assert.Equal(3.0 * ShotPattern.HipPointingShare, pointing, 9);
            Assert.Equal(0.6 * ShotPattern.HipPatternMult, pattern, 9);
            Assert.InRange(pointing, 1.5, 2.0);   // the review's target: 1.5-2 degrees of pointing error at the hip
        }
    }
}

namespace ModernArsenal.Tests
{
    /// <summary>v0.500: the fallback (box) headshot rule no longer makes most of a small quadruped a headshot.</summary>
    public class BoxHeadshotTests
    {
        [Fact]
        public void SmallQuadrupedOnlyTheTopFifth()
        {
            // a hare-like box 0.5 m tall, eyes at 0.35 m (70 % of the box)
            Assert.False(Firearms.Ballistics.ShotTracer.BoxHeadshot(0.2, 0, 0.5, 0.35));   // was a headshot (within 0.3 of the eyes)
            Assert.False(Firearms.Ballistics.ShotTracer.BoxHeadshot(0.35, 0, 0.5, 0.35));
            Assert.True(Firearms.Ballistics.ShotTracer.BoxHeadshot(0.45, 0, 0.5, 0.35));   // top 20 %
        }

        [Fact]
        public void UprightBodyKeepsANarrowEyeBand()
        {
            // a drifter-like box 1.8 m tall, eyes at 1.5 m (83 %)
            Assert.True(Firearms.Ballistics.ShotTracer.BoxHeadshot(1.6, 0, 1.8, 1.5));     // top 20 % (>= 1.44)
            Assert.True(Firearms.Ballistics.ShotTracer.BoxHeadshot(1.40, 0, 1.8, 1.5));    // within 0.15 of the eyes
            Assert.False(Firearms.Ballistics.ShotTracer.BoxHeadshot(1.30, 0, 1.8, 1.5));   // was a headshot with the 0.3 band
            Assert.False(Firearms.Ballistics.ShotTracer.BoxHeadshot(1.0, 0, 1.8, 1.5));
        }
    }
}
