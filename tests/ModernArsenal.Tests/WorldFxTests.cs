using System;
using ModernArsenal.Audio;
using ModernArsenal.Gore.Shared;
using ModernArsenal.WorldFx;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-world: the muzzle blast scale, the terrain echo model, the far bullet hole range. (v052-trim: the bird flush tests went with the effect.)</summary>
    public class WorldFxTests
    {
        // ---------------------------------------------------------------- muzzle blast

        [Fact]
        public void BlastPowerOrderAndSuppressor()
        {
            float r22 = WorldFxRules.BlastPower("rifle", "22lr", false, false);
            float pistol = WorldFxRules.BlastPower("pistol", "45acp", false, false);
            float rifle = WorldFxRules.BlastPower("rifle", "556", false, false);
            float lmg = WorldFxRules.BlastPower("lmg", "556", false, false);
            float barrett = WorldFxRules.BlastPower("sniper", "50bmg", false, false);
            float rpg = WorldFxRules.BlastPower("launcher", "rocket", true, false);
            Assert.True(r22 < pistol && pistol < rifle && rifle < lmg && lmg <= barrett);
            Assert.Equal(1f, barrett);
            Assert.Equal(1f, rpg);
            Assert.True(WorldFxRules.BlastPower("launcher", "40mm", true, false) < 0.5f);
            Assert.True(WorldFxRules.BlastPower("rifle", "556", false, true) < rifle * 0.4f);
        }

        [Fact]
        public void BlastReachProximityAndCount()
        {
            Assert.Equal(1f, WorldFxRules.Proximity(0f), 3);
            Assert.InRange(WorldFxRules.Proximity(WorldFxRules.BlastReach), 0.34f, 0.36f);
            Assert.Equal(0f, WorldFxRules.Proximity(WorldFxRules.BlastReach + 0.01f));
            Assert.Equal(0, WorldFxRules.BlastCount(1f, 0f));
            int small = WorldFxRules.BlastCount(0.12f, 1f), big = WorldFxRules.BlastCount(1f, 1f);
            Assert.InRange(small, 1, 6);
            Assert.InRange(big, 18, 26);
            Assert.True(WorldFxRules.BlastCount(1f, 0.4f) < big);
        }

        // ---------------------------------------------------------------- echoes

        private static EchoSurface Wall(float range, float az, double lx, double lz, float wall = 1f, bool foliage = false)
        {
            double a = az * Math.PI / 180.0;
            return new EchoSurface { Azimuth = az, Range = range, Wall = wall, Foliage = foliage, X = lx + Math.Cos(a) * range, Y = 70, Z = lz + Math.Sin(a) * range };
        }

        /// <summary>The player's own shot (or one whose direct sound started at once at full gain).</summary>
        private static int Plan(EchoSurface[] s, double sx, double sz, bool suppressed, EchoPlan[] plans, float loud = 0.65f, int directDelayMs = 0, float directGain = 1f)
            => WorldFxRules.PlanEchoes(s, s.Length, sx, 70, sz, 0, 70, 0, loud, suppressed, directDelayMs, directGain, plans);

        [Fact]
        public void OpenPlainHasNoEchoes()
        {
            var s = new EchoSurface[12];   // every ray open
            Assert.Equal(0, Plan(s, 0, 0, false, new EchoPlan[5]));
        }

        [Fact]
        public void CliffEchoDelayIsTheRoundTripOverTheSpeedOfSound()
        {
            var s = new EchoSurface[12];
            s[3] = Wall(171.5f, 90, 0, 0);   // a cliff 171.5 m away: 343 m round trip for the shooter standing at the listener
            var plans = new EchoPlan[5];
            int n = Plan(s, 0, 0, false, plans);
            Assert.Equal(1, n);
            Assert.InRange(plans[0].DelayMs, 995, 1005);   // 343 m / 343 m/s = 1 s
            Assert.InRange(plans[0].Gain, WorldFxRules.MinEchoGain, 0.7f);
        }

        [Fact]
        public void ValleyGivesSeveralDistinctEchoesAndTheStrongestFirst()
        {
            var s = new EchoSurface[12];
            s[0] = Wall(60f, 0, 0, 0);     // 350 ms
            s[4] = Wall(130f, 120, 0, 0);  // 760 ms
            s[8] = Wall(250f, 240, 0, 0);  // 1460 ms
            s[9] = Wall(252f, 270, 0, 0);  // within 120 ms of the previous one: merged
            var plans = new EchoPlan[5];
            int n = Plan(s, 0, 0, false, plans);
            Assert.Equal(3, n);
            Assert.True(plans[0].Gain >= plans[1].Gain && plans[1].Gain >= plans[2].Gain);
            for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) Assert.True(Math.Abs(plans[i].DelayMs - plans[j].DelayMs) >= WorldFxRules.MinEchoSeparationMs);
        }

        [Fact]
        public void SuppressedShotsEchoVeryLittle()
        {
            var s = new EchoSurface[12];
            s[0] = Wall(60f, 0, 0, 0); s[4] = Wall(130f, 120, 0, 0);
            var loud = new EchoPlan[5]; var quiet = new EchoPlan[5];
            Plan(s, 0, 0, false, loud);
            int n = Plan(s, 0, 0, true, quiet);
            Assert.True(n <= 1);
            Assert.True(quiet[0].Gain <= loud[0].Gain * WorldFxRules.SuppressedEchoScale * 1.01f);
        }

        [Fact]
        public void ForestGivesADiffuseShortTailNotWalls()
        {
            var s = new EchoSurface[12];
            for (int i = 0; i < 8; i++) s[i] = Wall(18f + i * 3, i * 30, 0, 0, 0.1f, true);   // trees around: trunks, no big wall
            var plans = new EchoPlan[5];
            int n = Plan(s, 0, 0, false, plans);
            Assert.Equal(1, n);
            Assert.Equal(-1, plans[0].Surface);
            Assert.InRange(plans[0].DelayMs, 80, 400);   // short
        }

        [Fact]
        public void NearSurfaceMergesWithTheDirectSoundAndSmallWallsDoNotEcho()
        {
            var s = new EchoSurface[12];
            s[0] = Wall(6f, 0, 0, 0);               // 12 m of extra path: part of the direct sound
            s[1] = Wall(150f, 30, 0, 0, 0.25f);     // a trunk or a rock, not a wall
            Assert.Equal(0, Plan(s, 0, 0, false, new EchoPlan[5]));
        }

        [Fact]
        public void RemoteShotEchoPathUsesTheSourceAndTheListener()
        {
            var s = new EchoSurface[12];
            s[0] = Wall(100f, 0, 0, 0);   // the surface is at (100, 70, 0); the shooter 100 m behind the listener on the other side
            var plans = new EchoPlan[5];
            // the distant layer delayed by the speed of sound (100 m: 292 ms): the echo follows it by the extra 200 m (583 ms)
            int delayed = GunAcoustics.LayerDelayMs(ShotAudibility.Distant, 100, GunAcoustics.SpeedOfSound);
            Assert.InRange(delayed, 290, 293);
            int n = Plan(s, -100, 0, false, plans, directDelayMs: delayed, directGain: 0.4f);
            Assert.Equal(1, n);
            Assert.InRange(plans[0].PathM, 299f, 301f);   // 200 m to the wall and 100 m back
            Assert.InRange(plans[0].DelayMs, 870, 880);   // 300 m / 343 m/s after the shot: right, because the direct sound was delayed too
        }

        [Fact]
        public void EchoOfAnUndelayedCloseLayerFollowsByTheExtraPathOnly()
        {
            // v052-trim: HearingClient.PlayShot starts the close layer at once at any distance, and the distant layer at once when SpeedOfSoundDelay
            // is off; the echoes were scheduled as if the direct sound came after distance / 343 m/s, so they came late (here by 292 ms)
            Assert.Equal(0, GunAcoustics.LayerDelayMs(ShotAudibility.Close, 100, GunAcoustics.SpeedOfSound));
            Assert.Equal(0, GunAcoustics.LayerDelayMs(ShotAudibility.Distant, 300, 0f));    // delay option off: the server sends speed 0
            Assert.Equal(0, GunAcoustics.LayerDelayMs(ShotAudibility.Distant, 5, GunAcoustics.SpeedOfSound));   // under 30 ms: played at once
            Assert.Equal(0, GunAcoustics.LayerDelayMs(ShotAudibility.Silent, 500, GunAcoustics.SpeedOfSound));
            var s = new EchoSurface[12];
            s[0] = Wall(100f, 0, 0, 0);
            var plans = new EchoPlan[5];
            int n = Plan(s, -100, 0, false, plans, directDelayMs: GunAcoustics.LayerDelayMs(ShotAudibility.Close, 100, GunAcoustics.SpeedOfSound), directGain: 0.4f);
            Assert.Equal(1, n);
            Assert.InRange(plans[0].DelayMs, 580, 586);   // (300 - 100) m / 343 m/s after the shot, which is when the close layer started
            Assert.Equal(WorldFxRules.EchoDelayMs(300f, 100.0, 0), plans[0].DelayMs);
            Assert.Equal(1000, WorldFxRules.EchoDelayMs(343f, 0.0, 0));   // the own shot: the whole round trip
        }

        [Fact]
        public void AnEchoIsNeverLouderThanHalfTheDirectSound()
        {
            var s = new EchoSurface[12];
            s[0] = Wall(30f, 0, 0, 0);   // a near cliff behind a listener far from the shooter: a strong reflection
            var loud = new EchoPlan[5]; var capped = new EchoPlan[5];
            Assert.Equal(1, Plan(s, 0, 0, false, loud));
            Assert.True(loud[0].Gain > 0.2f);
            // a remote shot whose direct sound arrives at gain 0.12: the echo is held at 0.06
            int n = Plan(s, 0, 0, false, capped, directGain: 0.12f);
            Assert.Equal(1, n);
            Assert.Equal(0.06f, capped[0].Gain, 4);
            Assert.True(capped[0].Gain <= WorldFxRules.MaxEchoToDirect * 0.12f + 1e-6f);
            // so quiet that the cap pushes it under the audible floor: no echo at all
            Assert.Equal(0, Plan(s, 0, 0, false, new EchoPlan[5], directGain: 0.05f));
            Assert.Equal(0.3f, WorldFxRules.CapEchoGain(0.3f, float.NaN));   // a NaN direct gain caps nothing below 0.5
        }

        [Fact]
        public void StrongestThreeWinEvenWhenTheyComeLast()
        {
            // v052-trim: four weak walls fill the candidate list first, then two strong ones: they must replace the weakest (before, they were dropped)
            var s = new EchoSurface[12];
            s[0] = Wall(80f, 0, 0, 0, 0.6f);
            s[1] = Wall(110f, 30, 0, 0, 0.6f);
            s[2] = Wall(140f, 60, 0, 0, 0.6f);
            s[3] = Wall(170f, 90, 0, 0, 0.6f);
            s[4] = Wall(20f, 120, 0, 0, 1f);
            s[5] = Wall(50f, 150, 0, 0, 1f);
            var plans = new EchoPlan[5];
            int n = Plan(s, 0, 0, false, plans);
            Assert.Equal(3, n);
            Assert.Equal(4, plans[0].Surface);   // the strongest first
            Assert.Equal(5, plans[1].Surface);
            Assert.Equal(0, plans[2].Surface);   // then the strongest of the weak walls
            Assert.True(plans[0].Gain >= plans[1].Gain && plans[1].Gain >= plans[2].Gain);
        }

        [Fact]
        public void OnlyLeavesAreForestWoodIsAWall()
        {
            Assert.True(WorldFxRules.IsFoliage(EnumBlockMaterial.Leaves));
            Assert.False(WorldFxRules.IsFoliage(EnumBlockMaterial.Wood));    // plank walls and log cabins echo like rock
            Assert.False(WorldFxRules.IsFoliage(EnumBlockMaterial.Plant));
            Assert.False(WorldFxRules.IsFoliage(EnumBlockMaterial.Stone));
        }

        [Fact]
        public void EchoClassFromThePacket()
        {
            Assert.Equal(0, WorldFxRules.EchoClass("modernarsenal:sounds/weapon/distant-pistol", 0.35f, "x", false));
            Assert.Equal(1, WorldFxRules.EchoClass("modernarsenal:sounds/weapon/distant-rifle", 0.65f, "x", false));
            Assert.Equal(2, WorldFxRules.EchoClass("modernarsenal:sounds/weapon/distant-heavy", 1f, "x", false));
            Assert.Equal(0, WorldFxRules.EchoClass(null, 0.3f, "x", false));
            Assert.Equal(2, WorldFxRules.EchoClass(null, 1f, "x", false));
            Assert.Equal(0, WorldFxRules.EchoClass(null, 0f, "modernarsenal:sounds/weapon/suppressed-pistol", true));
            Assert.Equal(1, WorldFxRules.EchoClass(null, 0f, "modernarsenal:sounds/weapon/suppressed-rifle", true));
        }

        [Fact]
        public void RayBudgetIsFixed()
        {
            Assert.True(WorldFxRules.EchoRays >= 8 && WorldFxRules.EchoRays <= 12);
            Assert.True(WorldFxRules.MaxRaysPerSecond >= WorldFxRules.EchoRays);
            Assert.True(WorldFxRules.MaxEchoVoices <= 8);
            Assert.True(WorldFxRules.EchoScanRange >= 300f);
        }

        // ---------------------------------------------------------------- far bullet holes

        [Fact]
        public void BulletHolesReachTheLoadedTerrainNotTheGoreLodDistance()
        {
            float lod = GoreSettings.LodDistance;   // 64 by default: what the holes were limited to before
            Assert.True(GoreSettings.HoleDistance(256f) >= 256f);
            Assert.True(GoreSettings.HoleDistance(128f) >= 128f);
            Assert.Equal(GoreSettings.MaxHoleRange, GoreSettings.HoleDistance(5000f));
            Assert.True(GoreSettings.HoleDistance(16f) >= lod);   // never below the gore LOD distance
        }
    }
}
