using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-fixes: pure logic of the post-review fixes (the rest is server / client wiring, covered in game).</summary>
    public class V052FixesTests
    {
        [Fact]
        public void BipodReplacesTheCrouchFactorInsteadOfStacking()
        {
            float crouch = CrouchAim.Factor(true, false, true, CrouchAim.DefaultMult);
            // folded: the crouch factor alone
            Assert.Equal(crouch, BipodRules.Steady(crouch, BipodRules.Blend(BipodRules.DefaultSwayMult, 0f)), 4);
            // deployed on the ground, crouched: sway 0.3 (not 0.7 x 0.3), spread 0.7 (not 0.49)
            Assert.Equal(0.3f, BipodRules.Steady(crouch, BipodRules.Blend(BipodRules.DefaultSwayMult, 1f)), 4);
            Assert.Equal(0.7f, BipodRules.Steady(crouch, BipodRules.Blend(BipodRules.DefaultSpreadMult, 1f)), 4);
            // same value as on a ledge (standing: no crouch factor)
            Assert.Equal(BipodRules.Steady(1f, 0.3f), BipodRules.Steady(crouch, 0.3f), 4);
            // a weak bipod never makes a crouched shooter worse
            Assert.Equal(crouch, BipodRules.Steady(crouch, 1f), 4);
            // continuous while the legs unfold
            float prev = crouch;
            for (float w = 0f; w <= 1f; w += 0.1f)
            {
                float s = BipodRules.Steady(crouch, BipodRules.Blend(BipodRules.DefaultSwayMult, w));
                Assert.True(s <= prev + 1e-5f);
                prev = s;
            }
        }
    }
}
