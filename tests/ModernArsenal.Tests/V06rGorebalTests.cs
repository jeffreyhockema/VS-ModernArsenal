using System;
using System.Collections.Generic;
using System.IO;
using ModernArsenal.Firearms;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06r-gorebal: M576 zero (BAL-1), glass behaviour (BAL-2), shots-to-kill box width (BAL-3), caches (BAL-5), birdshot clarity.</summary>
    public class V06rGorebalTests
    {
        // ------------------------------------------------------------ BAL-1
        [Fact]
        public void PelletLauncherLoadIgnoresTheLeafAndUsesA25mZero()
        {
            Assert.Equal(25, Zeroing.ShotZero(true, true, 300));
            Assert.Equal(300, Zeroing.ShotZero(true, false, 300));    // HE keeps the leaf
            Assert.Equal(100, Zeroing.ShotZero(false, true, 100));    // a shotgun keeps its own zero
        }

        [Fact]
        public void M576AtLeaf300WouldFlyOverACloseTargetButNowDoesNot()
        {
            BallisticLoad buck = M576();
            FlightParams prm = Ballistics.Params(buck);
            double leaf = Zeroing.Angle(prm, 269, 300, 0), fixedZero = Zeroing.Angle(prm, 269, Zeroing.PelletLauncherZeroM, 0);
            double over15 = Zeroing.HeightAt(prm, 269, leaf, 15, 0), now15 = Zeroing.HeightAt(prm, 269, fixedZero, 15, 0);
            Assert.True(over15 > 1.0, "leaf 300: " + over15);       // the review: about +1.3 m at 15 m
            Assert.InRange(Math.Abs(now15), 0, 0.1);                 // 25 m zero: within 10 cm at 15 m
        }

        private static BallisticLoad M576()
        {
            var extra = LoadTable.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "config", "ballistics", "loads-40mm.json")));
            return extra.Get("ammo-40mm-buck4");
        }

        // ------------------------------------------------------------ BAL-2
        /// <summary>A pane (glass cell) at <see cref="PaneAt"/> metres on +X, nothing else.</summary>
        private sealed class PaneWorld : IFlightWorld
        {
            public double PaneAt = 5;
            public void Prepare(FlightPellet p, Vec3d from, Vec3d to) { }
            public bool IsLoaded(double x, double y, double z) => true;
            public bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit)
            {
                double t = PaneAt - a.X;
                if (t < 0 || t > len + 0.5) return false;
                hit.Glass = new List<BlockPos> { new BlockPos((int)PaneAt, 60, 0) };
                hit.GlassDist = t;
                return false;
            }
        }

        private sealed class EndListener : IFlightListener
        {
            public int Glass; public FlightEnd End; public double EndX;
            public void OnChord(Flight f, FlightPellet p, in BulletState a, in BulletState b) { }
            public void OnGlass(Flight f, FlightPellet p, List<BlockPos> glass, in BulletState at) => Glass++;
            public void OnEntity(Flight f, FlightPellet p, FlightHit hit, in BulletState at, double energy, bool passes) { }
            public void OnBlock(Flight f, FlightPellet p, FlightHit hit, in BulletState at, BlockEventKind kind) { }
            public void OnExit(Flight f, FlightPellet p, FlightHit hit, in BulletState at) { }
            public void OnEnd(Flight f, FlightPellet p, FlightEnd why) { End = why; EndX = p.S.X; }
        }

        private static EndListener ShootPane(string gun, string load)
        {
            ShotBallistics sb = ShotBallistics.ForLoad(BTest.Gun(gun), BTest.Table.Get(load), false);
            Flight f = sb.CreateFlight(3, 1, new Vec3d(0.2, 61, 0.5), new[] { new Vec3d(1, 0, 0) }, 0, 0, false);
            var l = new EndListener();
            f.Advance(0.05, new PaneWorld(), l);
            return l;
        }

        [Fact]
        public void BirdshotThatCannotCrossAPaneLeavesItIntactAndStopsAtIt()
        {
            EndListener l = ShootPane("r870", "ammo-12ga-bird");
            Assert.Equal(0, l.Glass);                  // the pane is not reported (the server only breaks reported panes)
            Assert.Equal(FlightEnd.Spent, l.End);
            Assert.InRange(l.EndX, 4.9, 5.3);          // at the pane, not a chord (about 5.9 m) beyond it
        }

        [Fact]
        public void ARifleBulletBreaksThePaneAndFliesOn()
        {
            EndListener l = ShootPane("m4a1", "ammo-556");
            Assert.Equal(1, l.Glass);
            Assert.NotEqual(FlightEnd.Spent, l.End);
        }

        // ------------------------------------------------------------ BAL-3
        [Fact]
        public void ShotsToKillBoxOfThePolarBearIsItsSelectionBox()
        {
            JObject o = JObject.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "tools", "datagen", "creature-hp.json")));
            Assert.Equal(2.1, (double)o["box"]["bear"], 2);
            Assert.Equal(1.2, (double)o["box"]["wolf"], 2);
        }

        private static string RepoRoot()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "tools", "datagen"))) return d.FullName;
            throw new DirectoryNotFoundException("repo root");
        }

        // ------------------------------------------------------------ BAL-5
        [Fact]
        public void StaticCachesCanBeClearedBetweenSessions()
        {
            FirearmsModule.ClearStaticCaches();
            FirearmsModule.ClearStaticCaches();   // idempotent, no world needed
        }

        // ------------------------------------------------------------ birdshot clarity
        [Fact]
        public void NegligibleDamageIsBelowFiveHundredthsOfAnHp()
        {
            Assert.True(ShotResolver.IsNegligible(0.01f));
            Assert.True(ShotResolver.IsNegligible(0.049f));
            Assert.False(ShotResolver.IsNegligible(0.05f));
            Assert.False(ShotResolver.IsNegligible(1f));
        }

        [Fact]
        public void BirdshotPelletsStopAtAboutEightyMetresOtherLoadsUnchanged()
        {
            foreach (string g in new[] { "r870", "spas12", "win21" })
            {
                ShotBallistics sb = ShotBallistics.ForLoad(BTest.Gun(g), BTest.Table.Get("ammo-12ga-bird"), false);
                Flight f = sb.CreateFlight(1, 1, new Vec3d(0, 61, 0), new[] { new Vec3d(1, 0, 0) }, 0, 0, false);
                Assert.Equal(Flight.RepresentativePelletMinEnergy, f.MinEnergyJ);
                var l = new EndListener();
                f.Advance(Flight.MaxTime, new PaneWorld { PaneAt = 1e9 }, l);
                Assert.Equal(FlightEnd.Spent, l.End);
                Assert.InRange(l.EndX, 70, 95);
            }
            foreach (string load in new[] { "ammo-12ga", "ammo-12ga-slug" })
            {
                ShotBallistics sb = ShotBallistics.ForLoad(BTest.Gun("r870"), BTest.Table.Get(load), false);
                Assert.Equal(Flight.MinEnergy, sb.CreateFlight(1, 1, new Vec3d(0, 61, 0), new[] { new Vec3d(1, 0, 0) }, 0, 0, false).MinEnergyJ);
            }
        }

        /// <summary>A hare-sized body at <see cref="At"/> metres on +X.</summary>
        private sealed class BodyWorld : IFlightWorld
        {
            public double At;
            public readonly EntityAgent Body = new EntityAgent { EntityId = 9 };
            public void Prepare(FlightPellet p, Vec3d from, Vec3d to) { }
            public bool IsLoaded(double x, double y, double z) => true;
            public bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit)
            {
                double t = At - a.X;
                if (p.HitEntities.Contains(9) || t < 0 || t > len) return false;
                hit.Kind = FlightHitKind.Entity; hit.Dist = t;
                hit.Point.Set(a.X + dir.X * t, a.Y, a.Z);
                hit.Entity = new EntitySelection { Entity = Body, HitPosition = new Vec3d() };
                hit.Thickness = Terminal.BodyDepth(0.75, 0.75);
                return true;
            }
        }

        private sealed class EnergyListener : IFlightListener
        {
            public double Energy = -1;
            public void OnChord(Flight f, FlightPellet p, in BulletState a, in BulletState b) { }
            public void OnGlass(Flight f, FlightPellet p, List<BlockPos> glass, in BulletState at) { }
            public void OnEntity(Flight f, FlightPellet p, FlightHit hit, in BulletState at, double energy, bool passes) => Energy = energy;
            public void OnBlock(Flight f, FlightPellet p, FlightHit hit, in BulletState at, BlockEventKind kind) { }
            public void OnExit(Flight f, FlightPellet p, FlightHit hit, in BulletState at) { }
            public void OnEnd(Flight f, FlightPellet p, FlightEnd why) { }
        }

        /// <summary>The proof that the shorter pellet life changes no damage in realistic range: the energy (hence the damage) at a body 10, 20, 40 and 60 m away is exactly what the old limit gave.</summary>
        [Theory]
        [InlineData("r870", 10)] [InlineData("r870", 20)] [InlineData("r870", 40)] [InlineData("r870", 60)]
        [InlineData("spas12", 10)] [InlineData("spas12", 20)] [InlineData("spas12", 40)] [InlineData("spas12", 60)]
        [InlineData("win21", 10)] [InlineData("win21", 20)] [InlineData("win21", 40)] [InlineData("win21", 60)]
        public void BirdshotEnergyAtSmallGameIsIdenticalWithTheOldAndTheNewLimit(string gun, double range)
        {
            ShotBallistics sb = ShotBallistics.ForLoad(BTest.Gun(gun), BTest.Table.Get("ammo-12ga-bird"), false);
            double[] e = new double[2];
            for (int k = 0; k < 2; k++)
            {
                Flight f = sb.CreateFlight(1, 1, new Vec3d(0, 61, 0), new[] { new Vec3d(1, 0, 0) }, 0, 0, false);
                if (k == 1) f.MinEnergyJ = Flight.MinEnergy;   // the old limit
                var l = new EnergyListener();
                f.Advance(Flight.MaxTime, new BodyWorld { At = range }, l);
                e[k] = l.Energy;
            }
            Assert.True(e[0] > Flight.RepresentativePelletMinEnergy, "energy at " + range + " m: " + e[0]);
            Assert.Equal(e[1], e[0]);
        }
    }
}
