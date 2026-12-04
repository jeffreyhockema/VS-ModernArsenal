using System;
using System.IO;
using System.Linq;
using ModernArsenal.Config;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-underfire: close impacts and brass by surface (the pure rules in Shared/UnderFire.cs) and the defaults. (v052-trim: the suppression tests went with the effect.)</summary>
    public class UnderFireTests
    {
        // ---------------------------------------------------------------- rate caps

        [Fact]
        public void RateCapLimitsEventsPerWindowAndSpacing()
        {
            var cap = new RateCap(3, 1.0);
            Assert.True(cap.TryTake(0.0)); Assert.True(cap.TryTake(0.1)); Assert.True(cap.TryTake(0.2));
            Assert.False(cap.TryTake(0.3));
            Assert.False(cap.TryTake(0.99));
            Assert.True(cap.TryTake(1.05));   // the first slot expired
            var spaced = new RateCap(100, 1.0, 0.08);
            Assert.True(spaced.TryTake(0)); Assert.False(spaced.TryTake(0.05)); Assert.True(spaced.TryTake(0.09));
            int taken = 0;
            var six = new RateCap(CloseImpactRules.MaxPerSecond, 1.0);
            for (int i = 0; i < 100; i++) if (six.TryTake(i * 0.01)) taken++;   // 100 impacts in one second
            Assert.Equal(CloseImpactRules.MaxPerSecond, taken);
        }

        // ---------------------------------------------------------------- close impacts

        [Fact]
        public void CloseImpactsApplyWithinThreeMetres()
        {
            Assert.True(CloseImpactRules.Applies(0.4));
            Assert.True(CloseImpactRules.Applies(3.0));
            Assert.False(CloseImpactRules.Applies(3.01));
            Assert.False(CloseImpactRules.Applies(-1));
            foreach (string s in new[] { "dirt", "splinters", "chips", "sparks", "snow", "splash", "glass" })
            {
                int n = CloseImpactRules.Fragments(s, 1, 1.0);
                Assert.InRange(n, 1, 5);
                Assert.True(CloseImpactRules.Fragments(s, 9, 1.0) <= n);   // a shotgun volley throws fewer per pellet
            }
            Assert.Equal(0, CloseImpactRules.Fragments("dust", 1, 1.0));    // plain dust / cloth / leaves: nothing thrown
            Assert.Equal(0, CloseImpactRules.Fragments("leaves", 1, 1.0));
            Assert.True(CloseImpactRules.Sparks("sparks") > CloseImpactRules.Sparks("chips") && CloseImpactRules.Sparks("chips") > 0);
            Assert.Equal(0, CloseImpactRules.Sparks("dirt"));
            Assert.True(CloseImpactRules.SnapVolume(CaliberClass.FullPower, 1) > CloseImpactRules.SnapVolume(CaliberClass.Pistol, 1));
            Assert.True(CloseImpactRules.SnapVolume(CaliberClass.Buckshot, 9) < CloseImpactRules.SnapVolume(CaliberClass.Buckshot, 1) + 1e-6);
        }

        // ---------------------------------------------------------------- brass by surface

        [Fact]
        public void SurfacesMapToTheRightLandingSound()
        {
            foreach (var m in new[] { EnumBlockMaterial.Stone, EnumBlockMaterial.Metal, EnumBlockMaterial.Ceramic, EnumBlockMaterial.Glass, EnumBlockMaterial.Brick, EnumBlockMaterial.Ore, EnumBlockMaterial.Ice })
                Assert.Equal(BrassSurface.Hard, BrassRules.Classify(m));
            Assert.Equal(BrassSurface.Wood, BrassRules.Classify(EnumBlockMaterial.Wood));
            foreach (var m in new[] { EnumBlockMaterial.Soil, EnumBlockMaterial.Sand, EnumBlockMaterial.Gravel, EnumBlockMaterial.Snow, EnumBlockMaterial.Plant, EnumBlockMaterial.Leaves, EnumBlockMaterial.Cloth })
                Assert.Equal(BrassSurface.Soft, BrassRules.Classify(m));
            Assert.Equal(BrassSurface.Water, BrassRules.Classify(EnumBlockMaterial.Water));
            // every (surface, hull) pair has a distinct sound where the design says so, and a hull never plays the brass file on a dry surface
            Assert.Equal(4, Enum.GetValues(typeof(BrassSurface)).Cast<BrassSurface>().Select(s => BrassRules.SoundFor(s, false)).Distinct().Count());
            Assert.NotEqual(BrassRules.SoundFor(BrassSurface.Hard, false), BrassRules.SoundFor(BrassSurface.Hard, true));
            Assert.NotEqual(BrassRules.SoundFor(BrassSurface.Wood, false), BrassRules.SoundFor(BrassSurface.Wood, true));
            Assert.NotEqual(BrassRules.SoundFor(BrassSurface.Soft, false), BrassRules.SoundFor(BrassSurface.Soft, true));
            Assert.Equal(BrassRules.SoundFor(BrassSurface.Water, false), BrassRules.SoundFor(BrassSurface.Water, true));
            foreach (BrassSurface s in Enum.GetValues(typeof(BrassSurface))) Assert.InRange(BrassRules.VolumeFor(s), 0.3f, 1f);
        }

        [Fact]
        public void EveryLandingSoundHasItsVariantFiles()
        {
            string dir = Path.Combine(AssetsDir(), "sounds", "weapon");
            foreach (BrassSurface s in Enum.GetValues(typeof(BrassSurface)))
                foreach (bool hull in new[] { false, true })
                {
                    string baseName = BrassRules.SoundFor(s, hull).Substring("modernarsenal:sounds/weapon/".Length);
                    Assert.False(File.Exists(Path.Combine(dir, baseName + ".ogg")), baseName + ": a plain file would hide the variants");
                    string[] files = Directory.GetFiles(dir, baseName + "*.ogg");
                    Assert.InRange(files.Length, 2, 4);
                    foreach (string f in files) Assert.Matches("^[0-9]$", Path.GetFileNameWithoutExtension(f).Substring(baseName.Length));
                }
            Assert.InRange(Directory.GetFiles(dir, "impact-snap*.ogg").Length, 2, 4);
            // no new base is a prefix of an older one (the engine resolves "<base>*")
            string[] names = Directory.GetFiles(dir, "*.ogg").Select(f => Path.GetFileNameWithoutExtension(f).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9')).Distinct().ToArray();
            foreach (string a in new[] { "casing", "hull-eject", "brass-ring", "brass-tick", "brass-thud", "brass-plop", "hull-clack", "hull-tock", "hull-dull", "impact-snap" })
                Assert.Single(names, n => n.StartsWith(a, StringComparison.Ordinal));
        }

        [Fact]
        public void VoiceGateKeepsEveryCaseAtASlowRate()
        {
            var g = new BrassVoiceGate();
            for (int i = 0; i < 12; i++) Assert.True(g.Offer(i * 0.4), "case " + i);   // 2.5 per second (a hunting rifle, a pump gun)
        }

        [Fact]
        public void VoiceGateCapsConcurrentVoicesAndThinsFullAuto()
        {
            // an M249 at ~13 rounds a second for 10 s: far fewer voices than cases, never more than 3 alive at once, at least 70 ms apart
            var g = new BrassVoiceGate();
            var played = new System.Collections.Generic.List<double>();
            int cases = 0;
            for (double t = 0; t < 10; t += 1.0 / 13) { cases++; if (g.Offer(t)) played.Add(t); }
            Assert.InRange(played.Count, 10, cases / 2);
            for (int i = 0; i < played.Count; i++)
            {
                int alive = played.Count(x => x <= played[i] && played[i] - x <= BrassVoiceGate.VoiceLifeS);
                Assert.True(alive <= BrassVoiceGate.MaxVoices, "alive " + alive + " at " + played[i]);
                if (i > 0) Assert.True(played[i] - played[i - 1] >= BrassVoiceGate.MinGapS - 1e-9);
            }
            // a belt of 30 cases in a second (a minigun-like burst) still plays only a handful
            g = new BrassVoiceGate();
            int burst = 0;
            for (int i = 0; i < 30; i++) if (g.Offer(100 + i / 30.0)) burst++;
            Assert.InRange(burst, 3, 8);
        }

        [Fact]
        public void VoiceGateThinningStepsGrowWithTheRate()
        {
            Assert.Equal(1, BrassVoiceGate.KeepEvery(1));
            Assert.Equal(1, BrassVoiceGate.KeepEvery(4));
            Assert.Equal(2, BrassVoiceGate.KeepEvery(5));
            Assert.Equal(2, BrassVoiceGate.KeepEvery(8));
            Assert.Equal(3, BrassVoiceGate.KeepEvery(9));
            Assert.Equal(3, BrassVoiceGate.KeepEvery(14));
            Assert.Equal(4, BrassVoiceGate.KeepEvery(15));
            Assert.Equal(4, BrassVoiceGate.KeepEvery(100));
        }

        // ---------------------------------------------------------------- packet and defaults

        [Fact]
        public void NewClientSettingsDefaultOnAndSanitise()
        {
            var c = new ArsenalClientConfig();
            Assert.True(c.CloseImpactEffects);
            Assert.True(c.BrassSurfaceSounds);
            // v052-trim: the suppression setting is gone (an old client file that still has it loads: unknown fields are ignored)
            Assert.Null(typeof(ArsenalClientConfig).GetField("SuppressionEffect"));
            var old = Newtonsoft.Json.JsonConvert.DeserializeObject<ArsenalClientConfig>("{\"SuppressionEffect\": 0.4, \"BirdFlush\": false, \"CloseImpactEffects\": false}");
            Assert.False(old.CloseImpactEffects);
        }

        // ---------------------------------------------------------------- v052-trim fixes

        [Fact]
        public void CloseImpactSparksFollowReducedFlash()
        {
            Assert.Equal(4, CloseImpactRules.ShownSparks(CloseImpactRules.Sparks("sparks"), false));
            Assert.True(CloseImpactRules.ShownSparks(CloseImpactRules.Sparks("sparks"), true) < CloseImpactRules.Sparks("sparks"));   // fewer
            Assert.InRange(CloseImpactRules.ShownSparks(CloseImpactRules.Sparks("sparks"), true), 1, 2);
            Assert.Equal(0, CloseImpactRules.ShownSparks(0, true));
            Assert.Equal(1, CloseImpactRules.ShownSparks(1, true));
        }

        [Fact]
        public void OnlyCasesInEarshotReachTheVoiceGate()
        {
            Assert.True(BrassRules.InEarshot(1, -1.4, 0.5));          // the player's own case at the feet
            Assert.True(BrassRules.InEarshot(10, 0, 9));               // 13.5 m: still heard
            Assert.False(BrassRules.InEarshot(40, 0, 0));              // a machine gunner 40 m away: never takes a voice
            Assert.False(BrassRules.InEarshot(double.NaN, 0, 0));
            Assert.Equal(14.0, BrassRules.HearRange);                  // the landing sound's range in FirearmEffects.PlayLanding
        }

        [Fact]
        public void CaliberWeightOrdersTheSnap()
        {
            Assert.True(CloseImpactRules.CaliberWeight(CaliberClass.AntiMateriel) > CloseImpactRules.CaliberWeight(CaliberClass.FullPower));
            Assert.True(CloseImpactRules.CaliberWeight(CaliberClass.FullPower) > CloseImpactRules.CaliberWeight(CaliberClass.Intermediate));
            Assert.True(CloseImpactRules.CaliberWeight(CaliberClass.Intermediate) > CloseImpactRules.CaliberWeight(CaliberClass.Pistol));
            Assert.True(CloseImpactRules.CaliberWeight(CaliberClass.Buckshot) < CloseImpactRules.CaliberWeight(CaliberClass.Pistol));
        }

        private static string AssetsDir()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                string probe = Path.Combine(dir, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(probe)) return probe;
                dir = Path.GetDirectoryName(dir);
            }
            throw new DirectoryNotFoundException("ModernArsenal/assets/modernarsenal not found above " + AppContext.BaseDirectory);
        }
    }
}
