using System;
using System.IO;
using System.Linq;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-loudset: the A/B remap to the loud gunshot set and the layered playback math of the sound test.</summary>
    public class LoudSetTests
    {
        private static string SoundsDir()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                string probe = Path.Combine(dir, "ModernArsenal", "assets", "modernarsenal", "sounds");
                if (Directory.Exists(probe)) return probe;
                dir = Path.GetDirectoryName(dir);
            }
            throw new DirectoryNotFoundException("ModernArsenal/assets/modernarsenal/sounds not found above " + AppContext.BaseDirectory);
        }

        [Theory]
        [InlineData("modernarsenal:sounds/weapon/m4a1-fire", "modernarsenal:sounds/weapon/loud/m4a1-fire")]
        [InlineData("modernarsenal:sounds/weapon/m4a1-fire*", "modernarsenal:sounds/weapon/loud/m4a1-fire*")]
        [InlineData("modernarsenal:sounds/weapon/suppressed-rifle", "modernarsenal:sounds/weapon/loud/suppressed-rifle")]
        [InlineData("modernarsenal:sounds/weapon/distant-heavy", "modernarsenal:sounds/weapon/loud/distant-heavy")]
        [InlineData("modernarsenal:sounds/weapon/loud/m4a1-fire", null)]      // already set B
        [InlineData("modernarsenal:sounds/explosive/explosion", null)]        // not a weapon sound
        [InlineData("game:sounds/weapon/m4a1-fire", null)]                    // other domain
        [InlineData("sounds/weapon/m4a1-fire", null)]                         // no domain = "game"
        [InlineData("modernarsenal:sounds/weapon/", null)]
        [InlineData(null, null)]
        public void LoudPathMapsOnlyOurWeaponSounds(string path, string expected) => Assert.Equal(expected, SoundUtil.LoudPath(path));

        [Fact]
        public void LoudSetIsOffByDefault() => Assert.False(SoundUtil.LoudSet);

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

        [Fact]
        public void EveryLoudFileHasASetACounterpartAndEveryFireSoundHasALoudVersion()
        {
            string weapon = Path.Combine(SoundsDir(), "weapon"), loud = Path.Combine(weapon, "loud");
            Assert.True(Directory.Exists(loud), "sounds/weapon/loud/ missing (node tools/soundsrc/design-loud.js)");
            string[] b = Directory.GetFiles(loud, "*.ogg").Select(Path.GetFileName).ToArray();
            Assert.True(b.Length >= 80, "only " + b.Length + " set-B files");
            foreach (string f in b) Assert.True(File.Exists(Path.Combine(weapon, f)), "set-B file without a set-A file: " + f);
            Assert.Empty(Directory.GetDirectories(loud));
            foreach (string f in Directory.GetFiles(weapon, "*.ogg").Select(Path.GetFileName))
                if (f.Contains("-fire") || f.StartsWith("suppressed-") || f.StartsWith("distant-"))
                    Assert.True(File.Exists(Path.Combine(loud, f)), "no set-B version of " + f);
        }

        [Fact]
        public void LoudFilesKeepTheSoundTestKeyOfTheirSetASound()
        {
            // the sound-test gain is looked up with the path the game code asks for (set A), so a tuned gain applies to both sets
            Assert.Equal("weapon/m4a1-fire", SoundTuning.Key("modernarsenal:sounds/weapon/m4a1-fire"));
            Assert.Equal("weapon/loud/m4a1-fire", SoundTuning.Key(SoundUtil.LoudPath("modernarsenal:sounds/weapon/m4a1-fire")));
        }
    }
}
