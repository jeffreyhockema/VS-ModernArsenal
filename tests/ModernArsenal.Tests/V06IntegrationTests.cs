using ModernArsenal.Audio;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06-integration: rules that join two streams (here: v06-audio hearing for the v06-launchers 40 mm guns).</summary>
    public class V06IntegrationTests
    {
        [Fact]
        public void FortyMillimetreLaunchersRingLessThanARifle()
        {
            float gl = GunAcoustics.RingLoudness("launcher", "40mm", false);
            Assert.True(gl < GunAcoustics.RingLoudness("rifle", "556", false));
            Assert.True(gl > GunAcoustics.RingLoudness("smg", "9mm", false));
            Assert.Equal(1f, GunAcoustics.RingLoudness("launcher", "rocket", true));   // the RPG-7 stays the loudest
            Assert.Equal(GunSoundClass.Rifle, GunAcoustics.ClassOf("launcher", "40mm", false));   // distant: the rolling crack, not the deep boom
        }
    }
}
