using System;
using System.Collections.Generic;
using ModernArsenal.Audio;
using ModernArsenal.Debug.Client;
using ModernArsenal.Shared;
using Newtonsoft.Json;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-gunfire: the stretched gunfire distance curve, the hand-over, the per-gun distant trims and the sound-test baseline migration.</summary>
    public class GunfireCurveTests
    {
        private static double Db(double g) => 20 * Math.Log10(g);

        [Theory]
        [InlineData(16f)] [InlineData(48f)] [InlineData(64f)] [InlineData(80f)] [InlineData(128f)] [InlineData(160f)] [InlineData(320f)]
        public void NewGainAtDistanceEqualsOldGainAtThreeTenthsOfIt(float range)
        {
            GunAcoustics.GunfireCurve c = GunAcoustics.Curve(range);
            foreach (double oldD in new[] { 0.5, 2, 5, 10, 20, 30, 0.999 * range })
            {
                double d = oldD * GunAcoustics.DistanceStretch;
                if (d > c.End) continue;   // the 640 m cap
                Assert.Equal(GunAcoustics.EngineGain(range, oldD), GunAcoustics.Gain(c, d), 6);
            }
        }

        [Fact]
        public void LevelAt100mIsTheOldLevelAt30mAndAt33mTheOld10m()
        {
            foreach (float r in new[] { 48f, 64f, 80f, 128f, 160f })
            {
                GunAcoustics.GunfireCurve c = GunAcoustics.Curve(r);
                Assert.Equal(Db(GunAcoustics.EngineGain(r, 30)), Db(GunAcoustics.Gain(c, 100)), 4);
                Assert.Equal(Db(GunAcoustics.EngineGain(r, 10)), Db(GunAcoustics.Gain(c, 100.0 / 3.0)), 4);
            }
        }

        [Fact]
        public void TheCurveKeepsTheEngineRolloffAndAnExplicitReferenceDistance()
        {
            GunAcoustics.GunfireCurve rifle = GunAcoustics.Curve(128f);
            Assert.Equal(128f, rifle.Range);                                               // SoundParams.Range: the engine derives the same rolloff
            Assert.Equal((float)(Math.Log(100) / Math.Log(128)), rifle.Rolloff, 4);       // 0.949
            Assert.Equal((Math.Sqrt(128) - 2) * 10 / 3, rifle.ReferenceDistance, 3);       // 9.31 m -> 31.0 m
            Assert.NotEqual(3f, GunAcoustics.Curve(4f).ReferenceDistance);                 // 3 would mean "engine default" to LoadedSoundNative
            Assert.True(GunAcoustics.Curve(4f).ReferenceDistance >= 10f);
        }

        [Theory]
        [InlineData(16f, 53.3f)]     // suppressed
        [InlineData(48f, 160f)]      // .22
        [InlineData(64f, 213.3f)]    // pistol
        [InlineData(128f, 426.7f)]   // rifle
        [InlineData(160f, 533.3f)]   // sniper, launcher
        [InlineData(200f, 640f)]     // SMG distant layer: capped
        [InlineData(320f, 640f)]     // rifle distant layer: capped
        public void AudibleEndIsTheRangeStretchedUpToTheCap(float range, float end)
        {
            Assert.Equal(end, GunAcoustics.AudibleEnd(range), 1);
            Assert.Equal(end, GunAcoustics.Curve(range).End, 1);
            Assert.Equal(0, GunAcoustics.Gain(GunAcoustics.Curve(range), end + 1));
        }

        [Fact]
        public void HandOverIsTheOldNearRangeStretchedAndUsesTheNewCloseCap()
        {
            Assert.Equal(64f * 0.85f * 10f / 3f, GunAcoustics.HandOver(GunAcoustics.NearRange(64f), 64f), 2);      // pistol 181 m
            Assert.Equal(128f * 0.85f * 10f / 3f, GunAcoustics.HandOver(GunAcoustics.NearRange(128f), 128f), 2);  // rifle 363 m
            // a sniper's remote close range is no longer cut to 128: near 136 -> 453 m (was 128 for other players)
            Assert.Equal(160f, Math.Min(160f, GunAcoustics.MaxCloseRange));
            Assert.Equal(136f * 10f / 3f, GunAcoustics.HandOver(GunAcoustics.NearRange(160f), Math.Min(160f, GunAcoustics.MaxCloseRange)), 2);
            Assert.True(GunAcoustics.HandOver(GunAcoustics.NearRange(160f), 160f) < GunAcoustics.MaxAudibleDistance);
        }

        [Fact]
        public void ADistantTrimShiftsTheWholeCurveBeyondItsReferenceByExactlyTheTrim()
        {
            GunAcoustics.GunfireCurve a = GunAcoustics.Curve(320f), b = GunAcoustics.Curve(320f, 4.5f), c = GunAcoustics.Curve(320f, -2f);
            foreach (double d in new[] { 200.0, 363, 453, 600 })
            {
                Assert.Equal(4.5, Db(GunAcoustics.Gain(b, d)) - Db(GunAcoustics.Gain(a, d)), 3);
                Assert.Equal(-2.0, Db(GunAcoustics.Gain(c, d)) - Db(GunAcoustics.Gain(a, d)), 3);
            }
            Assert.Equal(a.End, b.End);
        }

        [Theory]
        [InlineData("modernarsenal:sounds/weapon/rpg7-fire", 4.5f)]
        [InlineData("modernarsenal:sounds/weapon/m79-fire*", -4.0f)]
        [InlineData("modernarsenal:sounds/weapon/marlin39a-fire", -4.5f)]
        [InlineData("weapon/m9-fire", -2.0f)]
        [InlineData("modernarsenal:sounds/weapon/m4a1-fire", 0f)]
        [InlineData(null, 0f)]
        public void DistantTrimIsLookedUpByTheCloseFireSound(string path, float trim) => Assert.Equal(trim, GunAcoustics.DistantTrimDb(path));

        [Theory]
        [InlineData("modernarsenal:sounds/weapon/m4a1-fire", true)]
        [InlineData("weapon/suppressed-rifle", true)]
        [InlineData("modernarsenal:sounds/weapon/distant-heavy", true)]
        [InlineData("modernarsenal:sounds/weapon/rpg7-fire", true)]
        [InlineData("modernarsenal:sounds/weapon/dryfire", false)]
        [InlineData("modernarsenal:sounds/weapon/reload-rifle", false)]
        [InlineData("modernarsenal:sounds/explosive/explosion", false)]   // a blast, but not on the gunfire curve
        [InlineData("modernarsenal:sounds/explosive/flashbang", false)]
        [InlineData(null, false)]
        public void OnlyFireSuppressedAndDistantShotsAreGunfire(string path, bool gunfire) => Assert.Equal(gunfire, SoundUtil.IsGunfire(path));

        // ---------------------------------------------------------------- sound-test baseline (part D)

        [Fact]
        public void GainsSavedBeforeTheBakeAreSupersededForGunfireOnly()
        {
            var f = new SoundTestFile();
            f.Gains["weapon/m4a1-fire"] = 3f;
            f.Gains["weapon/suppressed-rifle"] = 1.5f;
            f.Gains["weapon/distant-heavy"] = 2f;
            f.Gains["weapon/reload-rifle"] = 0.8f;
            f.Gains["weapon/dryfire"] = 1.2f;
            f.Gains["explosive/explosion"] = 1.1f;
            f.Gains["game:effect/anvilhit"] = 0.5f;
            Assert.Equal(3, SoundTestFile.MigrateBaseline(f));
            Assert.Equal(SoundTestFile.CurrentBaseline, f.GainBaseline);
            Assert.False(f.Gains.ContainsKey("weapon/m4a1-fire"));
            Assert.Equal(3f, f.SupersededGains["weapon/m4a1-fire"]);
            Assert.Equal(2f, f.SupersededGains["weapon/distant-heavy"]);
            Assert.Equal(new[] { "explosive/explosion", "game:effect/anvilhit", "weapon/dryfire", "weapon/reload-rifle" }, Sorted(f.Gains.Keys));
            Assert.Equal(0, SoundTestFile.MigrateBaseline(f));   // idempotent
        }

        [Fact]
        public void GainsSavedAfterTheBakeStay()
        {
            var f = new SoundTestFile { GainBaseline = SoundTestFile.CurrentBaseline };
            f.Gains["weapon/m4a1-fire"] = 1.2f;
            Assert.Equal(0, SoundTestFile.MigrateBaseline(f));
            Assert.Equal(1.2f, f.Gains["weapon/m4a1-fire"]);
        }

        [Fact]
        public void AnOldFileWithTheRemovedSetBFieldsStillLoads()
        {
            // a v052-loudset file: GunshotSet and PreferredSet are gone from the classes, no GainBaseline yet
            const string json = "{\"ModVersion\":\"0.520.0-pre.1\",\"GunshotSet\":\"B\",\"PreviewDistance\":3,\"Gains\":{\"weapon/m4a1-fire\":3.0,\"weapon/casing\":0.9}," +
                "\"Tests\":{\"m4a1\":{\"Rating\":4,\"Loudness\":-1,\"Notes\":\"ok\",\"Done\":true,\"PreferredSet\":\"A\"}}}";
            SoundTestFile f = JsonConvert.DeserializeObject<SoundTestFile>(json);
            Assert.Equal(0, f.GainBaseline);
            Assert.Equal(4, f.Tests["m4a1"].Rating);
            Assert.Equal(1, SoundTestFile.MigrateBaseline(f));
            Assert.Equal(new[] { "weapon/casing" }, Sorted(f.Gains.Keys));
            Assert.Equal(1f, SoundTuning.Get("weapon/m4a1-fire"));   // nothing was applied to the live table
        }

        private static string[] Sorted(IEnumerable<string> keys) { var l = new List<string>(keys); l.Sort(StringComparer.Ordinal); return l.ToArray(); }
    }
}
