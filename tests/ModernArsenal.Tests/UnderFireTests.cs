using System;
using System.IO;
using System.Linq;
using ModernArsenal.Config;
using ModernArsenal.Explosives;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;
using ProtoBuf;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-underfire: suppression, close impacts and brass by surface (the pure rules in Shared/UnderFire.cs), the blast packet size and the defaults.</summary>
    public class UnderFireTests
    {
        // ---------------------------------------------------------------- suppression

        [Fact]
        public void DecayHasAThreeSecondHalfLife()
        {
            Assert.Equal(0.5f, Suppression.Decay(1f, 3f), 3);
            Assert.Equal(0.25f, Suppression.Decay(1f, 6f), 3);
            float v = 0.8f;
            for (int i = 0; i < 300; i++) v = Suppression.Decay(v, 0.01f);   // 3 s in 10 ms steps
            Assert.Equal(0.4f, v, 2);
            Assert.Equal(0f, Suppression.Decay(0f, 1f));
            Assert.Equal(0.7f, Suppression.Decay(0.7f, 0f));
            Assert.Equal(0f, Suppression.Decay(0.01f, 30f));   // fully gone, not a forever-tiny tail
        }

        [Fact]
        public void CombineSaturatesBelowOne()
        {
            Assert.Equal(0.3f, Suppression.Combine(0f, 0.3f), 4);
            float v = 0f;
            for (int i = 0; i < 50; i++) v = Suppression.Combine(v, 0.3f);
            Assert.InRange(v, 0.99f, 1f);
            Assert.Equal(1f, Suppression.Combine(2f, 3f));
            Assert.True(Suppression.Combine(0.5f, 0.3f) > 0.5f);
        }

        [Fact]
        public void CloserPassesAndBiggerCalibersAddMore()
        {
            foreach (CaliberClass c in new[] { CaliberClass.Pistol, CaliberClass.Intermediate, CaliberClass.FullPower, CaliberClass.AntiMateriel })
            {
                float prev = float.MaxValue;
                for (double d = 0; d < Suppression.PassRadius; d += 0.25)
                {
                    float a = Suppression.PassAmount(c, d);
                    Assert.True(a > 0f && a <= prev, c + " at " + d);
                    prev = a;
                }
                Assert.Equal(0f, Suppression.PassAmount(c, Suppression.PassRadius));
                Assert.Equal(0f, Suppression.PassAmount(c, 10));
            }
            Assert.True(Suppression.PassAmount(CaliberClass.AntiMateriel, 1) > Suppression.PassAmount(CaliberClass.FullPower, 1));
            Assert.True(Suppression.PassAmount(CaliberClass.FullPower, 1) > Suppression.PassAmount(CaliberClass.Intermediate, 1));
            Assert.True(Suppression.PassAmount(CaliberClass.Intermediate, 1) > Suppression.PassAmount(CaliberClass.Pistol, 1));
            Assert.True(Suppression.PassAmount(CaliberClass.Buckshot, 0.2) < Suppression.PassAmount(CaliberClass.Pistol, 0.2));
            Assert.InRange(Suppression.PassAmount(CaliberClass.Intermediate, 0.3), 0.2f, 0.4f);   // one close rifle round: a clear but modest jolt
        }

        [Fact]
        public void ABurstBuildsUpAndDecaysAway()
        {
            float v = 0f;
            for (int i = 0; i < 6; i++) v = Suppression.Combine(v, Suppression.PassAmount(CaliberClass.Intermediate, 0.8));
            Assert.InRange(v, 0.6f, 0.95f);
            Assert.True(Suppression.Decay(v, 9f) < v * 0.15f);
        }

        [Fact]
        public void BlastAmountFollowsTheInjureRadius()
        {
            Assert.Equal(0.9f, Suppression.BlastAmount(2, 4, true), 3);          // inside the injure radius
            Assert.Equal(0.9f, Suppression.BlastAmount(4, 4, true), 3);
            float a = Suppression.BlastAmount(7, 4, true), b = Suppression.BlastAmount(9, 4, true);
            Assert.True(a < 0.9f && a > b && b > 0f);
            Assert.Equal(0f, Suppression.BlastAmount(4 + 8, 4, true));            // injure + max(6, 2 x injure) = 12
            Assert.Equal(0f, Suppression.BlastAmount(50, 4, true));
            Assert.Equal(Suppression.BlastAmount(7, 4, true) * 0.5f, Suppression.BlastAmount(7, 4, false), 4);   // no line of sight: half
            Assert.True(Suppression.BlastAmount(3, 0, true) > 0f);                 // a no-injury blast still rattles at 3 m
            Assert.Equal(0f, Suppression.BlastAmount(6, 0, true));
            Assert.True(Suppression.BlastReach(4) >= 4 + 8);                       // the server's search radius covers the whole falloff
            Assert.True(Suppression.BlastReach(0) >= 6);
        }

        [Fact]
        public void FlinchNeverExceedsOneAndAHalfDegrees()
        {
            foreach (float amount in new[] { 0.01f, 0.2f, 0.5f, 1f, 5f })
                foreach (float effect in new[] { 0f, 0.5f, 1f, 3f })
                    foreach (float shake in new[] { 0f, 0.5f, 1f, 3f })
                        foreach (float ads in new[] { 0f, 0.5f, 1f })
                        {
                            float d = Suppression.FlinchDegrees(amount, effect, shake, ads);
                            Assert.InRange(d, 0f, Suppression.MaxFlinchDeg);
                        }
            Assert.Equal(0f, Suppression.FlinchDegrees(0.5f, 0f, 1f, 0f));      // SuppressionEffect 0: no flinch
            Assert.Equal(0f, Suppression.FlinchDegrees(0.5f, 1f, 0f, 0f));      // CameraShakeIntensity 0: no flinch
            Assert.Equal(0f, Suppression.FlinchDegrees(0f, 1f, 1f, 0f));
            Assert.Equal(Suppression.FlinchDegrees(0.5f, 1f, 1f, 0f) * 0.5f, Suppression.FlinchDegrees(0.5f, 1f, 0.5f, 0f), 4);   // the shake slider scales it
            Assert.True(Suppression.FlinchDegrees(0.5f, 1f, 1f, 1f) < Suppression.FlinchDegrees(0.5f, 1f, 1f, 0f));   // eased while aiming
            Assert.Equal(1.5f, Suppression.FlinchDegrees(1f, 1f, 1f, 0f), 3);
            Assert.True(Suppression.FlinchDegrees(0.3f, float.NaN, float.NaN, 0f) > 0f);   // NaN settings fall back to 1
        }

        [Fact]
        public void FlinchCurveRisesFastAndReturnsToZeroWithinAQuarterSecond()
        {
            Assert.Equal(0f, Suppression.FlinchCurve(0));
            Assert.Equal(0f, Suppression.FlinchCurve(-1));
            Assert.Equal(1f, Suppression.FlinchCurve(Suppression.FlinchRiseSeconds), 3);
            Assert.Equal(0f, Suppression.FlinchCurve(Suppression.FlinchSeconds));
            Assert.Equal(0f, Suppression.FlinchCurve(1));
            float prevUp = -1f;
            for (double t = 0.001; t <= Suppression.FlinchRiseSeconds; t += 0.002) { float c = Suppression.FlinchCurve(t); Assert.True(c >= prevUp); prevUp = c; }
            float prevDown = 2f;
            for (double t = Suppression.FlinchRiseSeconds; t < Suppression.FlinchSeconds; t += 0.005) { float c = Suppression.FlinchCurve(t); Assert.InRange(c, 0f, 1f); Assert.True(c <= prevDown + 1e-6); prevDown = c; }
            Assert.InRange(Suppression.FlinchCurve(0.2), 0f, 0.15f);   // nearly back by 0.2 s
        }

        [Fact]
        public void VignetteScalesWithValueAndSettings()
        {
            Assert.Equal(0f, Suppression.VignetteAlpha(0f, 1f, false));
            Assert.Equal(0.65f, Suppression.VignetteAlpha(1f, 1f, false), 4);
            Assert.Equal(0f, Suppression.VignetteAlpha(1f, 0f, false));
            Assert.Equal(0.325f, Suppression.VignetteAlpha(0.5f, 1f, false), 4);
            Assert.Equal(0.325f, Suppression.VignetteAlpha(1f, 0.5f, false), 4);
            Assert.True(Suppression.VignetteAlpha(1f, 1f, true) < Suppression.VignetteAlpha(1f, 1f, false));   // ReducedFlash dims it
            Assert.True(Suppression.DesaturateAlpha(1f, 1f, false) < Suppression.VignetteAlpha(1f, 1f, false));
            // the shown value rises quickly (slowly with ReducedFlash) and never overshoots
            Assert.Equal(1f, Suppression.Shown(0f, 1f, 0.2f, false));
            Assert.Equal(0.5f, Suppression.Shown(0f, 1f, 0.06f, false), 3);
            Assert.True(Suppression.Shown(0f, 1f, 0.06f, true) < 0.2f);
            Assert.Equal(0.3f, Suppression.Shown(0.8f, 0.3f, 0.016f, false));   // falling: follows the real value
        }

        [Fact]
        public void SegmentDistanceFindsTheClosestPointOfAShot()
        {
            // a shot along +x from 40 m away, passing 0.8 m beside the head at the origin
            double d = Suppression.SegmentDistance(-40, 0, 0.8, 40, 0, 0.8, 0, 0, 0, out double u);
            Assert.Equal(0.8, d, 6);
            Assert.Equal(0.5, u, 6);
            // a shot that ends before it gets there: the end point is the closest
            d = Suppression.SegmentDistance(-40, 0, 0.8, -10, 0, 0.8, 0, 0, 0, out u);
            Assert.Equal(Math.Sqrt(100 + 0.64), d, 6);
            Assert.Equal(1.0, u, 6);
            // behind the muzzle
            d = Suppression.SegmentDistance(5, 0, 0, 40, 0, 0, 0, 0, 0, out u);
            Assert.Equal(5.0, d, 6);
            Assert.Equal(0.0, u, 6);
            Assert.Equal(3.0, Suppression.SegmentDistance(1, 1, 1, 1, 1, 1, 1, 4, 1, out _), 6);   // a zero-length segment
        }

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
        public void SuppressPacketIsTiny()
        {
            using var ms = new MemoryStream();
            Serializer.Serialize(ms, new SuppressPacket { Amount = 0.73f });
            Assert.True(ms.Length <= 8, "SuppressPacket " + ms.Length + " B");
            ms.SetLength(0);
            Serializer.Serialize(ms, new SuppressPacket { Amount = 1f });
            Assert.True(ms.Length <= 8);
        }

        [Fact]
        public void NewClientSettingsDefaultOnAndSanitise()
        {
            var c = new ArsenalClientConfig();
            Assert.Equal(1f, c.SuppressionEffect);
            Assert.True(c.CloseImpactEffects);
            Assert.True(c.BrassSurfaceSounds);
            c.SuppressionEffect = 7f; c.Clamp();
            Assert.Equal(1f, c.SuppressionEffect);
            c.SuppressionEffect = -1f; c.Clamp();
            Assert.Equal(0f, c.SuppressionEffect);
            c.SuppressionEffect = float.NaN; c.Clamp();
            Assert.Equal(1f, c.SuppressionEffect);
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
