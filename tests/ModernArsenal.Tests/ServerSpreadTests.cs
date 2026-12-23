using System;
using System.Collections.Generic;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>review-2026-12: server-decided spread (Firearms/Ballistics/ShotSpread.cs, FirearmServer.SpreadLimits).</summary>
    public class ServerSpreadTests
    {
        private static FirearmStats Stats(float hip = 3f, float ads = 0.6f, float adsTime = 0.3f)
            => new FirearmStats { HipSpread = hip, AdsSpread = ads, AdsTime = adsTime };

        private static readonly FirearmProps Rifle = new FirearmProps { MoveSpreadMult = 1.8f };
        private static readonly FirearmServer.StanceView Still = new FirearmServer.StanceView { TripodMult = 1f };

        private static double FloorOf(ShooterState st, long now, FirearmStats s, FirearmServer.StanceView v, double patternBase = 0)
        {
            FirearmServer.SpreadLimits(v, st, s, Rifle, now, false, patternBase, out double floor, out _, out _);
            return floor;
        }

        // ------------------------------------------------------------------ one formula on both sides

        [Fact]
        public void TheSharedConeIsTheClientFormula()
        {
            var r = new Random(4);
            for (int i = 0; i < 2000; i++)
            {
                float hip = (float)(r.NextDouble() * 9), ads = (float)(r.NextDouble() * 2), mm = 1f + (float)r.NextDouble() * 2, t = (float)r.NextDouble();
                float steady = 0.2f + (float)r.NextDouble() * 0.8f, bipod = 0.05f + (float)r.NextDouble() * 0.95f, bloom = (float)r.NextDouble() * 4, tripod = 0.05f + (float)r.NextDouble() * 1.95f;
                bool moving = r.Next(2) == 0;
                // FirearmClient.CurrentSpread before review-2026-12, verbatim
                float h = hip * (moving ? mm : 1f);
                float e = t * t * (3f - 2f * t);
                float old = (GameMath.Lerp(h, ads, e) * BipodRules.Steady(steady, bipod) + bloom * bipod) * tripod;
                Assert.Equal(old, ShotSpread.Cone(hip, ads, mm, moving, t, steady, bipod, bloom, tripod));
                // FirearmClient.LobSpread before review-2026-12
                Assert.Equal(GameMath.Lerp(h, ads, e) + bloom, ShotSpread.Cone(hip, ads, mm, moving, t, 1f, 1f, bloom, 1f));
            }
        }

        // ------------------------------------------------------------------ the seeded offset

        [Fact]
        public void TheSpreadComesFromTheSeed()
        {
            Vec3d aim = AimMath.Normalized(new Vec3d(0.3, -0.1, 1));
            Vec3d a = ShotSpread.Dir(aim, 3.0, 12345, 0), b = ShotSpread.Dir(aim, 3.0, 12345, 0);
            Assert.Equal(a.X, b.X); Assert.Equal(a.Y, b.Y); Assert.Equal(a.Z, b.Z);   // deterministic: the client predicts it exactly
            Assert.NotEqual(a.X, ShotSpread.Dir(aim, 3.0, 12346, 0).X);               // another shot index, another offset
            Assert.NotEqual(a.X, ShotSpread.Dir(aim, 3.0, 12345, 1).X);               // another pellet, another offset
            // not the pattern's draws (their own RNG event / channels)
            Assert.NotEqual(a.X, ShotPattern.Seeded(aim, 3.0, 12345, 0).X);
            // an even disc over the cone, like the old client sampling: every shot inside, RMS = cone / sqrt 2
            double ss = 0;
            for (int seed = 0; seed < 4000; seed++)
            {
                double ang = AimMath.AngleDeg(ShotSpread.Dir(aim, 3.0, seed, 0), aim);
                Assert.True(ang <= 3.0 + 1e-9);
                ss += ang * ang;
            }
            Assert.InRange(Math.Sqrt(ss / 4000) / (3.0 / Math.Sqrt(2)), 0.95, 1.05);
            // a patterned shell: the centre line is the shot's spread draw, the pellets the seeded pattern around it
            Vec3d[] shell = ShotSpread.ShotDirs(aim, 2.0, 1.5, 777, 9);
            Vec3d[] expect = ShotPattern.SeededPellets(ShotSpread.Dir(aim, 2.0, 777, 0), 1.5, 777, 9);
            for (int i = 0; i < 9; i++) Assert.Equal(expect[i].X, shell[i].X);
        }

        [Fact]
        public void HonestClaimsAreKeptAndOthersClamped()
        {
            Assert.Equal((double)1.25f, ShotSpread.ClampCone(1.25f, 1.25, 5));            // exactly at the floor
            Assert.Equal((double)1.24999f, ShotSpread.ClampCone(1.24999f, 1.25, 5));      // float rounding below it: kept
            Assert.Equal(1.25, ShotSpread.ClampCone(0f, 1.25, 5));                        // no spread claimed: the floor
            Assert.Equal(5.0, ShotSpread.ClampCone(80f, 1.25, 5));
            Assert.Equal(5.0, ShotSpread.ClampCone(float.NaN, 1.25, 5));
            Assert.Equal(5.0, ShotSpread.ClampCone(float.NegativeInfinity, 1.25, 5));
        }

        // ------------------------------------------------------------------ the server's floor

        [Fact]
        public void AZeroSpreadClaimGetsTheHipSpread()
        {
            var st = new ShooterState();
            FirearmStats s = Stats();
            double floor = FloorOf(st, 5000, s, Still);
            Assert.Equal(3.0, floor, 6);   // never aimed, standing: the hip cone
            double cone = ShotSpread.ClampCone(0f, floor, ShotSpread.Cap(s.HipSpread, s.AdsSpread, Rifle.MoveSpreadMult, 1f));
            Assert.Equal(floor, cone);
            Vec3d aim = new Vec3d(0, 0, 1);
            int off = 0;
            for (int seed = 0; seed < 100; seed++) if (AimMath.AngleDeg(ShotSpread.ShotDirs(aim, cone, 0, seed, 1)[0], aim) > 0.1) off++;
            Assert.True(off > 90);   // the bullet leaves the aim line: a client that removed its spread still shoots with it
        }

        [Fact]
        public void AnAdsClaimNeedsTheAdsTime()
        {
            var st = new ShooterState { AdsTimeSec = 1.0f };
            FirearmStats s = Stats(adsTime: 1.0f);   // a slow scope: 1 s to aim
            st.SetAds(true, 10000);
            double justPressed = FloorOf(st, 10000, s, Still);
            Assert.True(justPressed > 2.8);   // the blend may be at most the 150 ms grace in: nearly hip
            Assert.Equal(justPressed, ShotSpread.ClampCone(s.AdsSpread, justPressed, 20));   // an ADS claim is raised
            Assert.True(FloorOf(st, 10500, s, Still) > s.AdsSpread + 0.5);
            Assert.Equal(s.AdsSpread, FloorOf(st, 10000 + 1000 - ShotSpread.AdsGraceMs, s, Still), 5);   // aimed for the ADS time: the ADS cone
            // released: the client's blend falls 1.4 x faster than it rose, after the grace
            st.SetAds(false, 20000);
            Assert.Equal(s.AdsSpread, FloorOf(st, 20000 + ShotSpread.AdsGraceMs, s, Still), 5);
            Assert.Equal(3.0, FloorOf(st, 20000 + ShotSpread.AdsGraceMs + 720, s, Still), 5);
        }

        [Fact]
        public void TheStanceComesFromTheServersControls()
        {
            var st = new ShooterState();
            FirearmStats s = Stats();
            Assert.Equal(3.0 * 1.8, FloorOf(st, 5000, s, new FirearmServer.StanceView { TriesToMove = true, TripodMult = 1f }), 5);
            float crouch = CrouchAim.Factor(true, false, true, ArsenalConfig.Current.CrouchSpreadMult);
            Assert.Equal(3.0 * crouch, FloorOf(st, 5000, s, new FirearmServer.StanceView { Sneak = true, TripodMult = 1f }), 5);
            // the tripod's multiplier, no stance (a gunner neither moves nor crouches)
            Assert.Equal(3.0 * 0.35, FloorOf(st, 5000, s, new FirearmServer.StanceView { Manned = true, TriesToMove = true, TripodMult = 0.35f }), 5);
            // another mount: its keys are not the player's, so the best stance is assumed
            Assert.Equal(3.0 * CrouchAim.Normalize(ArsenalConfig.Current.CrouchSpreadMult), FloorOf(st, 5000, s, new FirearmServer.StanceView { Mounted = true, TriesToMove = true, TripodMult = 1f }), 5);
            // a standing bipod, and a moment after it folded
            st.Bipod = BipodRest.Ground;
            float bip = BipodRules.Blend(ArsenalConfig.Current.BipodSpreadMult, 1f);
            Assert.Equal(3.0 * Math.Min(1f, bip), FloorOf(st, 5000, s, Still), 5);
            st.Bipod = BipodRest.None; st.BipodFoldMs = 5000;
            Assert.Equal(3.0 * Math.Min(1f, bip), FloorOf(st, 5000 + FirearmServer.BipodSpreadGraceMs, s, Still), 5);
            Assert.Equal(3.0, FloorOf(st, 5001 + FirearmServer.BipodSpreadGraceMs, s, Still), 5);
        }

        [Fact]
        public void ThePatternedPointingFloorFollowsTheMix()
        {
            var st = new ShooterState();
            FirearmStats s = Stats(hip: 3f, ads: 1f);
            double baseDeg = ShotPattern.HalfAngleDeg(0.75, 1, 9);
            ShotPattern.Mix(0, 3.0, baseDeg, out double hipPointing, out _);
            Assert.Equal(hipPointing, FloorOf(st, 5000, s, Still, baseDeg), 5);   // hip: 60 % of the hip cone
        }

        // ------------------------------------------------------------------ honest play is never raised

        /// <summary>
        /// A simulated honest client (60 fps frames, ADS toggled at random, full auto at 1200 rpm so the bloom builds, the
        /// AdsController blend and the per-frame bloom decay) and a server that receives every event in order with 10 to 50 ms of
        /// latency jitter. Every shot's claimed cone must be at or above the server's floor, so its prediction is never overruled.
        /// </summary>
        [Fact]
        public void AnHonestClientIsNeverRaised()
        {
            var r = new Random(11);
            FirearmStats s = Stats(hip: 4f, ads: 0.8f, adsTime: 0.35f);
            var st = new ShooterState { AdsTimeSec = s.AdsTime };
            float t = 0f, bloom = 0f; bool target = false;
            long lastShot = -1000, lastArrival = 0;
            int shots = 0, raisedNever = 0;
            for (long c = 0; c < 120000; c += 16)
            {
                float dt = 0.016f;
                // AdsController.Update
                bool want = r.NextDouble() < 0.02 ? !target : target;
                bool edge = want != target;
                target = want;
                float rate = dt / s.AdsTime;
                if (target) t = Math.Min(1f, t + rate); else t = Math.Max(0f, t - rate * ShotSpread.AdsOutRate);
                bloom = ShotSpread.BloomDecay(bloom, dt);
                long Arrive() { lastArrival = Math.Max(lastArrival, c + 10 + r.Next(41)); return lastArrival; }   // ordered stream
                if (edge) st.SetAds(target, Arrive());
                if (c - lastShot >= 48 && r.NextDouble() < 0.7)
                {
                    lastShot = c;
                    float claim = ShotSpread.Cone(s.HipSpread, s.AdsSpread, 1.8f, false, t, 1f, 1f, bloom, 1f);
                    long now = Arrive();
                    FirearmServer.SpreadLimits(Still, st, s, Rifle, now, false, 0, out double floor, out double cap, out float tMax);
                    Assert.True(ShotSpread.ClampCone(claim, floor, cap) == claim, $"shot at {c} ms: claim {claim} raised to the floor {floor} (T {t}, bound {tMax}, bloom {bloom})");
                    raisedNever++;
                    st.Bloom.Shot(now, tMax > 0.5f, s.HipSpread);
                    bloom = ShotSpread.BloomAfterShot(bloom, t > 0.5f, s.HipSpread);
                    shots++;
                }
            }
            Assert.True(shots > 1000);
            Assert.Equal(shots, raisedNever);
        }

        [Fact]
        public void TheServerCountsTheBloomOfRapidFire()
        {
            var st = new ShooterState();
            long now = 0;
            for (int i = 0; i < 100; i++) { st.Bloom.Shot(now, false, 4f); now += 50; }   // 1200 rpm at the hip: +0.25 - 0.2 a shot
            Assert.InRange(st.Bloom.At(now), 4.5, 5.2);
            FirearmStats s = Stats(hip: 4f);
            Assert.True(FloorOf(st, now, s, Still) > 4f + 4f);   // the floor includes it (less the jitter slack)
            Assert.Equal(0f, st.Bloom.At(now + 5000));
        }
    }
}
