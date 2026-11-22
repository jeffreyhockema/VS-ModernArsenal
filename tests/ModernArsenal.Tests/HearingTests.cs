using System;
using ModernArsenal.Audio;
using ModernArsenal.Config;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06-audio: the pure logic of ear ringing (adaptation curve), enclosure scoring and distant sound selection.</summary>
    public class HearingTests
    {
        // ---------------------------------------------------------------- adaptation

        [Fact]
        public void FirstShotRingsFullSecondHalfThirdNothing()
        {
            var a = new EarAdaptation();
            float s1 = a.OnShot(100.0), s2 = a.OnShot(100.2), s3 = a.OnShot(100.4);
            Assert.Equal(1f, s1, 3);
            Assert.InRange(s2, 0.45f, 0.55f);
            Assert.Equal(0f, s3);   // adapted: below MinStrength
        }

        [Fact]
        public void KeepsAdaptedWhileShooting()
        {
            var a = new EarAdaptation();
            double t = 0;
            a.OnShot(t); a.OnShot(t += 0.5); a.OnShot(t += 0.5);
            for (int i = 0; i < 120; i++) Assert.Equal(0f, a.OnShot(t += 0.5));   // a minute of fire stays silent
        }

        [Fact]
        public void RecoversAfterRoughlyFiftySeconds()
        {
            var a = new EarAdaptation();
            a.OnShot(0); a.OnShot(0.5); a.OnShot(1.0);   // fully adapted (exposure at the cap)
            Assert.Equal(0f, a.Peek(2.0), 1);
            Assert.InRange(a.Peek(1.0 + 25), 0.45f, 0.55f);   // 25 s: half strength
            Assert.True(a.Peek(1.0 + 45) > 0.85f);            // 45 s: nearly fresh
            Assert.Equal(1f, a.Peek(1.0 + 50), 2);            // 50 s: fully recovered
            Assert.Equal(1f, a.OnShot(1.0 + 60), 2);
        }

        [Fact]
        public void PeekDoesNotChangeState()
        {
            var a = new EarAdaptation();
            for (int i = 0; i < 5; i++) Assert.Equal(1f, a.Peek(10), 3);
            Assert.Equal(1f, a.OnShot(10), 3);
        }

        [Fact]
        public void ExposureNeverExceedsTheCapAndResetClears()
        {
            var a = new EarAdaptation();
            for (int i = 0; i < 50; i++) a.OnShot(i * 0.1);
            Assert.True(a.Exposure(5.0) <= EarAdaptation.MaxExposure + 1e-9);
            a.Reset();
            Assert.Equal(1f, a.Peek(5.0), 3);
        }

        [Fact]
        public void ClockGoingBackwardsDoesNotCrashOrGainRecovery()
        {
            var a = new EarAdaptation();
            a.OnShot(100); a.OnShot(100.1);
            Assert.True(a.Peek(50) < 0.6f);   // an earlier time stamp never recovers anything
        }

        // ---------------------------------------------------------------- loudness classes

        [Fact]
        public void LoudnessLadderPistolBelowRifleBelowBarrett()
        {
            float pistol = GunAcoustics.RingLoudness("pistol", "9mm", false);
            float smg = GunAcoustics.RingLoudness("smg", "9mm", false);
            float rifle = GunAcoustics.RingLoudness("rifle", "556", false);
            float shotgun = GunAcoustics.RingLoudness("shotgun", "12ga", false);
            float sniper = GunAcoustics.RingLoudness("sniper", "762x51", false);
            float barrett = GunAcoustics.RingLoudness("sniper", "50bmg", false);
            float rpg = GunAcoustics.RingLoudness("launcher", "", true);
            Assert.True(pistol < smg && smg < rifle && rifle < shotgun && shotgun < sniper && sniper < barrett);
            Assert.Equal(1f, rpg);
        }

        [Theory]
        [InlineData("pistol", "45acp", false, GunSoundClass.Pistol)]
        [InlineData("smg", "9mm", false, GunSoundClass.Pistol)]
        [InlineData("rifle", "762x39", false, GunSoundClass.Rifle)]
        [InlineData("shotgun", "12ga", false, GunSoundClass.Rifle)]
        [InlineData("sniper", "762x51", false, GunSoundClass.Rifle)]
        [InlineData("sniper", "50bmg", false, GunSoundClass.Heavy)]
        [InlineData("launcher", "", true, GunSoundClass.Heavy)]
        public void SoundClassOfGuns(string cat, string cal, bool proj, GunSoundClass expected)
            => Assert.Equal(expected, GunAcoustics.ClassOf(cat, cal, proj));

        // ---------------------------------------------------------------- ranges, delay, selection

        [Fact]
        public void NearAndDistantRanges()
        {
            Assert.InRange(GunAcoustics.NearRange(48f), 39f, 41f);     // pistol about 40 m
            Assert.InRange(GunAcoustics.NearRange(96f), 79f, 83f);     // rifle about 80 m
            Assert.Equal(240f, GunAcoustics.DistantRange(96f, 2.5f));  // 2.5x
            Assert.Equal(GunAcoustics.MaxDistantRange, GunAcoustics.DistantRange(200f, 4f));   // capped (packet fan-out stays bounded)
            Assert.Equal(96f, GunAcoustics.DistantRange(96f, 1f));     // 1 = no extension
            Assert.Equal(96f, GunAcoustics.DistantRange(96f, float.NaN));
        }

        [Fact]
        public void SpeedOfSoundDelay()
        {
            Assert.InRange(GunAcoustics.DelayMs(300, GunAcoustics.SpeedOfSound), 870, 880);   // about 0.9 s
            Assert.Equal(0, GunAcoustics.DelayMs(300, 0f));                                    // option off
            Assert.Equal(0, GunAcoustics.DelayMs(0, GunAcoustics.SpeedOfSound));
            Assert.Equal(GunAcoustics.MaxDelayMs, GunAcoustics.DelayMs(1e9, GunAcoustics.SpeedOfSound));
        }

        [Fact]
        public void ChoosesCloseDistantOrNothing()
        {
            float close = 96f, near = GunAcoustics.NearRange(close), far = GunAcoustics.DistantRange(close, 2.5f);
            Assert.Equal(ShotAudibility.Close, GunAcoustics.Choose(10, close, near, far));
            Assert.Equal(ShotAudibility.Close, GunAcoustics.Choose(near, close, near, far));
            Assert.Equal(ShotAudibility.Distant, GunAcoustics.Choose(near + 1, close, near, far));
            Assert.Equal(ShotAudibility.Distant, GunAcoustics.Choose(far, close, near, far));
            Assert.Equal(ShotAudibility.Silent, GunAcoustics.Choose(far + 1, close, near, far));
        }

        [Fact]
        public void NoDistantVariantMeansCloseOnlyWithinTheCloseRange()
        {
            // suppressed shot or option off: nearRange 0
            Assert.Equal(ShotAudibility.Close, GunAcoustics.Choose(15, 16f, 0f, 0f));
            Assert.Equal(ShotAudibility.Silent, GunAcoustics.Choose(17, 16f, 0f, 0f));
        }

        [Fact]
        public void DistantPathsPerClass()
        {
            Assert.EndsWith("distant-pistol", GunAcoustics.DistantPath(GunSoundClass.Pistol));
            Assert.EndsWith("distant-rifle", GunAcoustics.DistantPath(GunSoundClass.Rifle));
            Assert.EndsWith("distant-heavy", GunAcoustics.DistantPath(GunSoundClass.Heavy));
        }

        // ---------------------------------------------------------------- enclosure scoring

        private static float Room(float up, params float[] walls) => EnclosureScore.Score(up, walls, walls.Length);
        private static float[] Fill(float v) { var a = new float[8]; Array.Fill(a, v); return a; }

        [Fact]
        public void OpenAirIsNotEnclosed()
        {
            Assert.Equal(0f, EnclosureScore.Score(float.PositiveInfinity, Fill(2f), 8));   // walls but no roof (canyon)
            Assert.Equal(0f, EnclosureScore.Score(3f, Fill(float.PositiveInfinity), 8));   // roof but no walls (big roof in a field)
            Assert.False(EnclosureScore.IsEnclosed(EnclosureScore.Score(15f, Fill(2f), 8)));
        }

        [Fact]
        public void SmallRoomAndCaveAreEnclosed()
        {
            Assert.True(EnclosureScore.IsEnclosed(EnclosureScore.Score(3f, Fill(2.5f), 8)));
            Assert.True(EnclosureScore.Score(3f, Fill(2.5f), 8) > 0.7f);
            Assert.True(EnclosureScore.IsEnclosed(EnclosureScore.Score(5f, Fill(4f), 8)));
        }

        [Fact]
        public void TunnelWithOpenEndsIsEnclosed()
        {
            // 3-wide tunnel along x: along the axis open, sideways 1.5, diagonals about 2.1
            float[] s = { float.PositiveInfinity, 2.1f, 1.5f, 2.1f, float.PositiveInfinity, 2.1f, 1.5f, 2.1f };
            Assert.True(EnclosureScore.IsEnclosed(EnclosureScore.Score(3f, s, 8)));
        }

        [Fact]
        public void BigHallAndPorchAreNot()
        {
            Assert.False(EnclosureScore.IsEnclosed(EnclosureScore.Score(8f, Fill(12f), 8)));   // walls beyond 10 blocks
            float[] porch = { float.PositiveInfinity, float.PositiveInfinity, 1.5f, 2.1f, float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, 2.1f };
            Assert.False(EnclosureScore.IsEnclosed(EnclosureScore.Score(3f, porch, 8)));
        }

        [Fact]
        public void HigherCeilingScoresLower()
        {
            Assert.True(EnclosureScore.Score(3f, Fill(3f), 8) > EnclosureScore.Score(9f, Fill(3f), 8));
            Assert.Equal(0f, EnclosureScore.Score(EnclosureScore.MaxUp, Fill(3f), 8));
        }

        [Fact]
        public void NoiseMultiplier()
        {
            Assert.Equal(1f, EnclosureScore.NoiseMult(0f, 1.4f));
            Assert.Equal(1f, EnclosureScore.NoiseMult(0.3f, 1.4f));
            Assert.Equal(1.4f, EnclosureScore.NoiseMult(0.6f, 1.4f), 3);
            Assert.Equal(1.4f, EnclosureScore.NoiseMult(1f, 1.4f), 3);
            Assert.InRange(EnclosureScore.NoiseMult(0.45f, 1.4f), 1.15f, 1.25f);   // smooth in between
            Assert.Equal(1f, EnclosureScore.NoiseMult(1f, 1f));                      // option off
            Assert.Equal(4f, EnclosureScore.NoiseMult(1f, 99f), 3);                  // bounded
        }

        // ---------------------------------------------------------------- config

        [Fact]
        public void ServerConfigDefaultsAndSanitize()
        {
            var c = new ArsenalConfig();
            Assert.Equal(1.4f, c.EnclosedNoiseMult);
            Assert.True(c.DistantGunshots);
            Assert.True(c.SpeedOfSoundDelay);
            Assert.Equal(2.5f, c.DistantRangeMult);
            c.EnclosedNoiseMult = 99f; c.DistantRangeMult = float.NaN;
            c.Sanitize();
            Assert.Equal(4f, c.EnclosedNoiseMult);
            Assert.Equal(2.5f, c.DistantRangeMult);
            c.EnclosedNoiseMult = 0.2f; c.Sanitize();
            Assert.Equal(1f, c.EnclosedNoiseMult);
        }

        [Fact]
        public void ClientConfigClampsRingVolume()
        {
            var c = new ArsenalClientConfig();
            Assert.True(c.EarRinging);
            Assert.True(c.MuffleAudio);
            Assert.True(c.DistantGunshotSounds);
            c.EarRingingVolume = 7f; c.Clamp();
            Assert.Equal(1f, c.EarRingingVolume);
        }
    }
}
