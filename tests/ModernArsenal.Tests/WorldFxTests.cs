using System;
using ModernArsenal.Gore.Shared;
using ModernArsenal.WorldFx;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-world: bird flush gating and seeding, the muzzle blast scale, the terrain echo model, the far bullet hole range.</summary>
    public class WorldFxTests
    {
        // ---------------------------------------------------------------- birds

        [Fact]
        public void FlushSeedIsTheSameNearTheShotAndInTheSameTimeBucket()
        {
            int a = WorldFxRules.FlushSeed(100.2, 70.1, 200.4, 5000.00001);
            int b = WorldFxRules.FlushSeed(100.9, 70.8, 200.9, 5000.00002);   // the other client: the origin differs a little (same 3 m cell, same 8 s bucket)
            Assert.Equal(a, b);
            Assert.NotEqual(a, WorldFxRules.FlushSeed(130.2, 70.1, 200.4, 5000.00001));   // another place
            Assert.NotEqual(a, WorldFxRules.FlushSeed(100.2, 70.1, 200.4, 5000.0 + 60.0 / 3600.0));   // a minute later
        }

        [Fact]
        public void BirdChanceIsBelowOneAndGrowsWithLoudness()
        {
            Assert.InRange(WorldFxRules.BirdChance(0.3f), 0.3f, 0.5f);
            Assert.True(WorldFxRules.BirdChance(1f) < 1f);
            Assert.True(WorldFxRules.BirdChance(1f) > WorldFxRules.BirdChance(0.3f));
            Assert.True(WorldFxRules.BirdChance(5f) < 1f);
        }

        [Fact]
        public void NoBirdsAtNightOrInRain()
        {
            Assert.True(WorldFxRules.BirdWeatherOk(0.9f, 0f));
            Assert.False(WorldFxRules.BirdWeatherOk(0.1f, 0f));
            Assert.False(WorldFxRules.BirdWeatherOk(0.9f, 0.6f));
        }

        [Fact]
        public void CanopyCooldownIsPerCellAndLastsMinutes()
        {
            Assert.Equal(WorldFxRules.CanopyCell(100.5, 200.5), WorldFxRules.CanopyCell(105.0, 207.0));   // same 16 m cell
            Assert.NotEqual(WorldFxRules.CanopyCell(100.5, 200.5), WorldFxRules.CanopyCell(130.0, 200.5));
            Assert.NotEqual(WorldFxRules.CanopyCell(-3, -3), WorldFxRules.CanopyCell(3, 3));
            Assert.True(WorldFxRules.BirdCooldownMs >= 3 * 60 * 1000);
            long next = 1000 + WorldFxRules.BirdCooldownMs;
            Assert.False(WorldFxRules.CooldownOver(next, 1000 + 10_000));
            Assert.True(WorldFxRules.CooldownOver(next, next));
        }

        [Fact]
        public void FlockSizeFollowsTheCanopy()
        {
            Assert.Equal(0, WorldFxRules.FlockSize(0, 144, 0.5));
            int thin = WorldFxRules.FlockSize(3, 144, 0.0), thick = WorldFxRules.FlockSize(40, 144, 1.0);
            Assert.InRange(thin, 3, 6);
            Assert.True(thick > thin);
            Assert.True(thick <= WorldFxRules.MaxFlock);
        }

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

        private static int Plan(EchoSurface[] s, double sx, double sz, bool suppressed, EchoPlan[] plans, float loud = 0.65f)
            => WorldFxRules.PlanEchoes(s, s.Length, sx, 70, sz, 0, 70, 0, loud, suppressed, plans);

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
            int n = WorldFxRules.PlanEchoes(s, 12, -100, 70, 0, 0, 70, 0, 0.65f, false, plans);
            Assert.Equal(1, n);
            Assert.InRange(plans[0].PathM, 299f, 301f);   // 200 m to the wall and 100 m back
            Assert.InRange(plans[0].DelayMs, 870, 880);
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
    
        [Fact]
        public void CanopyNeighbourZeroIsTheCellItself()
        {
            Assert.Equal(WorldFxRules.CanopyCell(100.3, 52.7), WorldFxRules.CanopyNeighbour(100.3, 52.7, 0, 0));
            Assert.NotEqual(WorldFxRules.CanopyCell(100.3, 52.7), WorldFxRules.CanopyNeighbour(100.3, 52.7, 1, 0));
        }
}
}
