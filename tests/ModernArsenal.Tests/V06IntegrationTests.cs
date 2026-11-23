using ModernArsenal.Audio;
using ModernArsenal.Firearms.Server;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06-integration: rules that join two streams.</summary>
    public class V06IntegrationTests
    {
        // v06-audio hearing for the v06-launchers 40 mm guns
        [Fact]
        public void FortyMillimetreLaunchersRingLessThanARifle()
        {
            float gl = GunAcoustics.RingLoudness("launcher", "40mm", false);
            Assert.True(gl < GunAcoustics.RingLoudness("rifle", "556", false));
            Assert.True(gl > GunAcoustics.RingLoudness("smg", "9mm", false));
            Assert.Equal(1f, GunAcoustics.RingLoudness("launcher", "rocket", true));   // the RPG-7 stays the loudest
            Assert.Equal(GunSoundClass.Rifle, GunAcoustics.ClassOf("launcher", "40mm", false));   // distant: the rolling crack, not the deep boom
        }

        // v06-reliability's 40/s GunActionPacket budget against the busiest honest second of the merged streams. Shots are FirePackets
        // with their own per-gun token bucket, so M4A1 / M249 full auto and the tripod (about 13 rounds/s) never touch this budget; only
        // key-driven actions do: ADS edges 4, reload + cancel 2, fire mode 3 (auto, burst, semi, GL), ammo type 2, zero / leaf steps 10,
        // bayonet 2 (0.9 s cooldown), M203 load 1 = 24 per second.
        [Fact]
        public void BusiestHonestActionMixStaysInsideTheBudget()
        {
            var st = new ShooterState();
            const int perSecond = 4 + 2 + 3 + 2 + 10 + 2 + 1;
            Assert.True(perSecond < ShooterState.MaxActionsPerSecond);
            for (int sec = 0; sec < 60; sec++)
                for (int i = 0; i < perSecond; i++)
                    Assert.True(st.AllowAction(sec * 1000L + i * (1000L / perSecond)));
        }
    }
}
