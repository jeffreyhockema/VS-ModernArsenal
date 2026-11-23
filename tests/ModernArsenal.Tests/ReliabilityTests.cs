using ModernArsenal.Firearms.Server;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.6 reliability: the per-player GunActionPacket flood guard.</summary>
    public class ReliabilityTests
    {
        [Fact]
        public void ActionBudgetAllowsHonestRatesAndDropsFloods()
        {
            var st = new ShooterState();
            int allowed = 0;
            for (int i = 0; i < 300; i++) if (st.AllowAction(10_000)) allowed++;   // 300 packets in one millisecond window
            Assert.Equal(ShooterState.MaxActionsPerSecond, allowed);
        }

        [Fact]
        public void ActionBudgetRefillsEverySecond()
        {
            var st = new ShooterState();
            for (int i = 0; i < 100; i++) st.AllowAction(5_000);
            Assert.False(st.AllowAction(5_900));
            Assert.True(st.AllowAction(6_000));   // a new one-second window
        }

        [Fact]
        public void HonestAdsReloadTrafficIsNeverDropped()
        {
            var st = new ShooterState();
            // ~10 packets per second (ADS edges, reload, fire mode) for a minute
            for (long t = 0; t < 60_000; t += 100) Assert.True(st.AllowAction(t));
        }
    }
}
