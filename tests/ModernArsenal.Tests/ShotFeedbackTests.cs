using ModernArsenal.Feedback;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06-feedback: the distance rules of the far impact puffs (a miss at 200 m must stay visible, the particle budget stays bounded).</summary>
    public class ShotFeedbackTests
    {
        [Fact]
        public void PuffGrowsWithDistanceButNeverBelowTheBase()
        {
            Assert.Equal(0.3f, ShotFeedback.PuffSize(10, 0.3f));
            Assert.True(ShotFeedback.PuffSize(200, 0.3f) > 1.3f);          // ~7 mrad: 1.4 blocks at 200 m
            Assert.True(ShotFeedback.PuffSize(400, 0.3f) > ShotFeedback.PuffSize(200, 0.3f));
        }

        [Fact]
        public void PuffLingersLongerFarAwayWithACap()
        {
            Assert.InRange(ShotFeedback.PuffLife(0), 0.99f, 1.01f);
            Assert.True(ShotFeedback.PuffLife(200) > ShotFeedback.PuffLife(50));
            Assert.Equal(3f, ShotFeedback.PuffLife(5000), 3);
        }

        [Fact]
        public void PuffAlphaStaysBelowOpaque()
        {
            Assert.True(ShotFeedback.PuffAlpha(20) < ShotFeedback.PuffAlpha(300));
            Assert.True(ShotFeedback.PuffAlpha(5000) <= 0.85f);
        }

        [Fact]
        public void PelletsOfOneBurstMergeWithinAGrowingRadius()
        {
            Assert.True(ShotFeedback.MergeRadius(200) > ShotFeedback.MergeRadius(20));
            Assert.True(ShotFeedback.MergeRadius(0) >= 1.0);
        }
    }
}
