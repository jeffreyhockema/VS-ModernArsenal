using System;
using System.Collections.Generic;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06-smallwins: crouch aim factor, camera shake scaling, boss patterns, near-miss geometry, and the shots-to-kill damage chain.</summary>
    public class V06SmallWinsTests
    {
        // ---------------------------------------------------------------- crouch
        [Fact]
        public void CrouchFactor_StandingAndAirborneHaveNoBonus()
        {
            Assert.Equal(1f, CrouchAim.Factor(false, false, true, 0.7f));
            Assert.Equal(1f, CrouchAim.Factor(true, false, false, 0.7f));
        }

        [Fact]
        public void CrouchFactor_StillGetsFullBonus_WalkingGetsHalf()
        {
            Assert.Equal(0.7f, CrouchAim.Factor(true, false, true, 0.7f), 4);
            Assert.Equal(0.85f, CrouchAim.Factor(true, true, true, 0.7f), 4);
        }

        [Fact]
        public void CrouchFactor_ClampsBadConfig()
        {
            Assert.Equal(CrouchAim.MinMult, CrouchAim.Factor(true, false, true, 0f));
            Assert.Equal(1f, CrouchAim.Factor(true, false, true, 5f));
            Assert.Equal(CrouchAim.DefaultMult, CrouchAim.Factor(true, false, true, float.NaN));
        }

        // ---------------------------------------------------------------- camera shake
        [Fact]
        public void CameraShake_ScalesAndClamps()
        {
            Assert.Equal(0f, CameraShakeUtil.Scaled(0.5f, 0f));
            Assert.Equal(0.25f, CameraShakeUtil.Scaled(0.5f, 0.5f), 5);
            Assert.Equal(0.5f, CameraShakeUtil.Scaled(0.5f, 9f), 5);   // never above the full strength
            Assert.Equal(0.5f, CameraShakeUtil.Scaled(0.5f, float.NaN), 5);
            Assert.Equal(0f, CameraShakeUtil.Scaled(-1f, 1f));
        }

        [Fact]
        public void BlastShake_FallsOffWithDistance()
        {
            float near = CameraShakeUtil.BlastStrength(3f, 2, 24), far = CameraShakeUtil.BlastStrength(3f, 20, 24);
            Assert.True(near > far && far > 0f);
            Assert.Equal(0f, CameraShakeUtil.BlastStrength(3f, 30, 24));
            Assert.True(CameraShakeUtil.BlastStrength(50f, 0, 24) <= 0.6f);
        }

        // ---------------------------------------------------------------- bosses
        [Theory]
        [InlineData("eidolon-immobilized", true)]
        [InlineData("erel-pristine", true)]
        [InlineData("erel-corrupted", true)]
        [InlineData("drifter-double-headed", true)]
        [InlineData("shiver-deepsplit", true)]
        [InlineData("drifter-normal", false)]
        [InlineData("bear-polar-adult-male", false)]
        [InlineData("wolf-eurasian-adult-male", false)]
        public void BossPatterns(string code, bool boss) => Assert.Equal(boss, BossRules.Matches(code, BossRules.DefaultPatterns));

        // ---------------------------------------------------------------- near miss
        [Fact]
        public void SegmentDistance_Basics()
        {
            // segment along +x from 0 to 10, point 1 m above its middle
            Assert.Equal(1.0, Math.Sqrt(NoiseScare.SegmentDistSq(0, 0, 0, 10, 0, 0, 5, 1, 0)), 6);
            // beyond the end: distance to the end point
            Assert.Equal(3.0, Math.Sqrt(NoiseScare.SegmentDistSq(0, 0, 0, 10, 0, 0, 13, 0, 0)), 6);
            // degenerate segment
            Assert.Equal(5.0, Math.Sqrt(NoiseScare.SegmentDistSq(1, 1, 1, 1, 1, 1, 1, 1, 6)), 6);
        }

        [Theory]
        [InlineData("trader-male", true)]
        [InlineData("villager-male", true)]
        [InlineData("deer-redbrocket-adult-male", false)]
        [InlineData("chicken-hen", false)]
        public void StationaryNpcsDoNotBolt(string code, bool stationary) => Assert.Equal(stationary, NoiseScare.IsStationary(code));

        // ---------------------------------------------------------------- shots-to-kill damage chain (pinned to tools/datagen/gen-v06-smallwins.js)
        // Damage of one projectile at range = gun damage x DamageScale x (E(range) / E_muzzle)^0.6; the generator's table (JS solver) gives
        // m4a1 5.71 @100 m, barrett 42.2 @100 m, r870 1.59 per pellet @100 m. The C# simulator must agree within 3 %.
        [Theory]
        [InlineData("m4a1", 100, 5.71)]
        [InlineData("barrett", 100, 42.18)]
        [InlineData("m40a3", 50, 26.46)]
        [InlineData("r870", 100, 1.59)]
        public void DamageAtRange_MatchesTheGeneratedTable(string gunId, double range, double expected)
        {
            LoadTable t = BTest.Table;
            FirearmProps gun = BTest.Gun(gunId);
            BallisticLoad std = Ballistics.StandardLoad(gun.Caliber);
            ShotBallistics sb = ShotBallistics.ForLoad(gun, std, false);
            TrajectoryPoint[] pts = Ballistics.Simulate(std, sb.V0, new[] { range }, 0, 0);
            Assert.Single(pts);
            double dmg = gun.Damage * sb.DamageScale * Ballistics.Retained(pts[0].Energy, sb.MuzzleEnergy);
            Assert.InRange(dmg, expected * 0.97, expected * 1.03);
        }
    }
}
