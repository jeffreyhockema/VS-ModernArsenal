using System;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-loudset: the layered playback math of the sound test (gains above 100 %). The loud set B was removed in v052-gunfire.</summary>
    public class LayeredPlaybackTests
    {
        [Theory]
        [InlineData(0.5f, 1, 0.5f)]
        [InlineData(1.0f, 1, 1.0f)]
        [InlineData(1.2f, 2, 0.6f)]
        [InlineData(2.0f, 2, 1.0f)]
        [InlineData(2.4f, 3, 0.8f)]
        [InlineData(3.0f, 3, 1.0f)]
        [InlineData(4.5f, 3, 1.0f)]   // at most MaxVoices, each clamped to 1 (what the engine would do anyway)
        public void LayeringUsesCeilOfTheVolumeVoicesAtAnEqualShare(float volume, int voices, float perVoice)
        {
            Assert.Equal(voices, SoundTuning.Voices(volume));
            Assert.Equal(perVoice, SoundTuning.VoiceVolume(volume, SoundTuning.Voices(volume)), 3);
            Assert.True(SoundTuning.VoiceVolume(volume, SoundTuning.Voices(volume)) <= 1f);
        }

        [Fact]
        public void LayeredLevelIsTheCoherentSum()
        {
            Assert.Equal(0.0, SoundTuning.LayeredDb(1f), 2);
            Assert.Equal(20 * Math.Log10(1.5), SoundTuning.LayeredDb(1.5f), 2);   // 2 voices at 0.75: +3.5 dB
            Assert.Equal(6.02, SoundTuning.LayeredDb(2f), 2);
            Assert.Equal(9.54, SoundTuning.LayeredDb(3f), 2);
            Assert.Equal(9.54, SoundTuning.LayeredDb(5f), 2);                      // capped at 3 voices at full volume
            Assert.Equal((int)SoundTuning.MaxGain, SoundTuning.MaxVoices);         // the slider's 300 % is reachable exactly
        }

    }
}
