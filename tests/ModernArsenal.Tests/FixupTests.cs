using System;
using System.Collections.Generic;
using System.Linq;
using ModernArsenal.Firearms.Ballistics;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using Xunit.Abstractions;

namespace ModernArsenal.Tests
{
    /// <summary>A GridWorld plus one body plane (x in [BodyX, BodyX+0.3]) that obeys the central rule ShotTracer.Reaches / EntityReach, as VsFlightWorld does.</summary>
    internal sealed class BodyWorld : IFlightWorld
    {
        public readonly GridWorld Blocks = new GridWorld();
        public double BodyX = 8;
        public void Prepare(FlightPellet p, Vec3d from, Vec3d to) { }
        public bool IsLoaded(double x, double y, double z) => Blocks.IsLoaded(x, y, z);
        public bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit)
        {
            var bh = new FlightHit();
            bool block = Blocks.Trace(p, a, dir, len, bh);
            var bt = new BlockTraceResult { Distance = block ? bh.Dist : len, BlockSel = block ? new BlockSelection() : null };
            double reach = ShotTracer.EntityReach(bt, len);
            double ed = (BodyX - a.X) / dir.X;
            if (dir.X > 0 && ed >= 0 && !p.HitEntities.Contains(0) && ShotTracer.Reaches(ed, reach))
            {
                hit.Kind = FlightHitKind.Entity;
                hit.Entity = new PreciseEntitySelection();
                hit.Dist = ed;
                hit.Point.Set(a.X + dir.X * ed, a.Y + dir.Y * ed, a.Z + dir.Z * ed);
                hit.Thickness = 0.3;
                return true;
            }
            if (!block) return false;
            hit.Kind = bh.Kind; hit.Dist = bh.Dist; hit.Point.Set(bh.Point.X, bh.Point.Y, bh.Point.Z); hit.Pos = bh.Pos; hit.Material = bh.Material;
            hit.Face = bh.Face; hit.PathLen = bh.PathLen; hit.Exit = bh.Exit; hit.ExitFace = bh.ExitFace; hit.CellExit = bh.CellExit;
            return true;
        }
    }

    public class FixupTests
    {
        private readonly ITestOutputHelper log;
        public FixupTests(ITestOutputHelper log) { this.log = log; }

        private static int EntityHits(string code, double v0, bool wall)
        {
            var w = new BodyWorld();
            if (wall) for (int y = 60; y < 63; y++) for (int z = -3; z < 3; z++) w.Blocks.Set(5, y, z, BallisticMaterial.Planks);
            BallisticLoad l = BTest.Table.Get(code);
            int n = 0;
            for (int seed = 1; seed <= 20; seed++)
            {
                var rec = new RecordingListener();
                Flight f = Flight.Create(FlightParams.For(l, BTest.Table.Atmosphere), seed, 1, new Vec3d(0.5, 61.5, 0.5), new[] { new Vec3d(1, 0, 0) }, v0);
                f.Construction = l.Construction; f.Hardness = l.Penetration;
                f.Advance(2, w, rec);
                n += rec.Events.Count(e => e.EndsWith("#entity"));
            }
            return n;
        }

        [Fact]
        public void BodyBehindAWallIsNotHitUnlessThePenetratingBulletGetsThrough()
        {
            Assert.Equal(20, EntityHits("ammo-9mm", 362, wall: false));   // open air: always hit
            Assert.Equal(0, EntityHits("ammo-9mm", 362, wall: true));     // a pistol stops in the planks: the body behind is NOT hit
            Assert.True(EntityHits("ammo-556", 903, wall: true) >= 15);   // a rifle passes the wall first, then the body behind is valid
        }

        [Fact]
        public void HitscanRuleCountsOnlyBodiesInFrontOfTheFirstBlock()
        {
            var wall = new BlockTraceResult { Distance = 5, BlockSel = new BlockSelection() };
            Assert.Equal(5, ShotTracer.EntityReach(wall, 100));
            Assert.False(ShotTracer.Reaches(8, ShotTracer.EntityReach(wall, 100)));   // body behind the wall
            Assert.True(ShotTracer.Reaches(3, ShotTracer.EntityReach(wall, 100)));    // body in front of it
            var open = new BlockTraceResult { Distance = 100, BlockSel = null };
            Assert.True(ShotTracer.Reaches(60, ShotTracer.EntityReach(open, 100)));
            Assert.False(ShotTracer.Reaches(101, ShotTracer.EntityReach(open, 100)));
        }

        [Theory]
        [InlineData(1.0, 1.0, 10, 0.25, 0.30)]    // cylinder, 10 m
        [InlineData(1.0, 1.0, 25, 0.65, 0.75)]    // cylinder, 25 m
        [InlineData(0.75, 1.0, 25, 0.47, 0.54)]   // modified, 25 m
        [InlineData(1.0, 1.15, 25, 0.76, 0.84)]   // #4 buck is 15 % wider
        public void PatternDiameterAtRange(double inPerYd, double mult, double range, double lo, double hi)
        {
            double half = ShotPattern.HalfAngleDeg(inPerYd, mult, 9);
            double d = ShotPattern.DiameterAt(half, range);
            log.WriteLine($"{inPerYd} in/yd x{mult}: {d:0.000} m at {range} m");
            Assert.InRange(d, lo, hi);
            // sampled pellets stay inside the pattern and fill most of it
            var rand = new Random(5);
            var centre = new Vec3d(1, 0, 0);
            double maxR = 0;
            for (int i = 0; i < 4000; i++)
            {
                Vec3d p = ShotPattern.Sample(centre, half, rand);
                maxR = Math.Max(maxR, AimMath.AngleDeg(p, centre));
            }
            Assert.InRange(maxR, half * 0.95, half * 1.0001);
        }

        [Fact]
        public void SlugHasNoPattern() => Assert.Equal(0, ShotPattern.HalfAngleDeg(1.0, 1.0, 1));
    }
}
