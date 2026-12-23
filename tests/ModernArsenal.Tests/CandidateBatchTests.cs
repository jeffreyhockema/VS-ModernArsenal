using System;
using System.Collections.Generic;
using System.Linq;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Server;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Xunit;
using Xunit.Abstractions;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// review-2026-12 (perf): realistic shots make one entity lookup per shot and advance instead of one per pellet (<see cref="CandidateBatch"/>,
    /// <see cref="CandidateBatcher{T}"/>). The candidates every pellet gets must stay exactly what its own lookup returned before; the fake world
    /// below walks "chunks" and range-tests like VS's GetEntitiesAround, so the per-pellet and the batched worlds can be compared lookup for lookup.
    /// </summary>
    public class CandidateBatchTests
    {
        private readonly ITestOutputHelper log;
        public CandidateBatchTests(ITestOutputHelper log) { this.log = log; }

        // ================================================================== pure geometry

        [Fact]
        public void PelletVolumeIsBitForBitTheOldLookupVolume()
        {
            var rand = new Random(4);
            for (int i = 0; i < 5000; i++)
            {
                var from = new Vec3d(512000 + rand.NextDouble() * 200, 90 + rand.NextDouble() * 40, 512000 + rand.NextDouble() * 200);
                double s = i % 50 == 0 ? 0.03 : rand.NextDouble() * 120;
                var to = from.AddCopy((rand.NextDouble() - 0.5) * s, (rand.NextDouble() - 0.5) * s * 0.2, (rand.NextDouble() - 0.5) * s);

                bool any = CandidateBatch.PelletVolume(from.X, from.Y, from.Z, to.X, to.Y, to.Z, out CandidateCylinder c);
                // the old VsFlightWorld.Prepare -> ShotTracer.Candidates path
                double len = from.DistanceTo(to);
                Assert.Equal(len >= 0.05, any);
                if (!any) continue;
                var dir = new Vec3d((to.X - from.X) / len, (to.Y - from.Y) / len, (to.Z - from.Z) / len);
                ShotTracer.CandidateVolume(from, dir, len + 2.0, out Vec3d mid, out double r);
                Assert.Equal(mid.X, c.X); Assert.Equal(mid.Y, c.Y); Assert.Equal(mid.Z, c.Z);
                Assert.Equal(r, c.H); Assert.Equal(r, c.V);
            }
        }

        private static CandidateCylinder[] Pattern(int n, double spreadM, int seed, double reach = 14.0)
        {
            var rand = new Random(seed);
            var cyls = new CandidateCylinder[n];
            for (int i = 0; i < n; i++)
            {
                double x0 = 1000 + 30, y0 = 100 + (rand.NextDouble() - 0.5) * spreadM, z0 = 1000 + (rand.NextDouble() - 0.5) * spreadM;
                Assert.True(CandidateBatch.PelletVolume(x0, y0, z0, x0 + reach, y0 - 0.05, z0 + (rand.NextDouble() - 0.5) * spreadM * 0.5, out cyls[i]));
            }
            return cyls;
        }

        [Fact]
        public void UnionContainsEveryMember()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                int n = 2 + seed % 30;
                CandidateCylinder[] cyls = Pattern(n, 0.2 + seed * 0.3, seed);
                var member = Enumerable.Repeat(true, n).ToArray();
                if (seed % 3 == 0) member[seed % n] = false;   // with a gap too
                CandidateCylinder u = CandidateBatch.Union(cyls, n, member);
                for (int i = 0; i < n; i++) if (member[i]) Assert.True(CandidateBatch.Contains(u, cyls[i]), "seed " + seed + " member " + i);
            }
        }

        [Fact]
        public void TightPatternSharesOneLookup()
        {
            // 24 birdshot pellets 30 m out, 1 m pattern: one cylinder for all, barely bigger than one pellet's
            CandidateCylinder[] cyls = Pattern(24, 1.0, 1);
            var member = new bool[24];
            Assert.Equal(24, CandidateBatch.Choose(cyls, 24, member, out CandidateCylinder shared));
            Assert.All(member, m => Assert.True(m));
            Assert.True(CandidateBatch.ChunkCost(shared) <= 2 * CandidateBatch.ChunkCost(cyls[0]), "shared walks " + CandidateBatch.ChunkCost(shared) + " chunks, one pellet " + CandidateBatch.ChunkCost(cyls[0]));
        }

        [Fact]
        public void FarOutliersLookUpOnTheirOwn()
        {
            // 9 buckshot pellets together and 3 far away in different directions (a lookup around all would walk hundreds of chunks): the 9 share
            CandidateCylinder[] core = Pattern(9, 0.6, 2);
            var cyls = new CandidateCylinder[12];
            Array.Copy(core, cyls, 9);
            Assert.True(CandidateBatch.PelletVolume(1600, 100, 1600, 1614, 100, 1614, out cyls[9]));
            Assert.True(CandidateBatch.PelletVolume(400, 100, 1600, 386, 100, 1614, out cyls[10]));
            Assert.True(CandidateBatch.PelletVolume(1600, 100, 400, 1614, 100, 386, out cyls[11]));
            var member = new bool[12];
            Assert.Equal(9, CandidateBatch.Choose(cyls, 12, member, out CandidateCylinder shared));
            for (int i = 0; i < 12; i++) Assert.Equal(i < 9, member[i]);
            for (int i = 9; i < 12; i++) Assert.False(CandidateBatch.Contains(shared, cyls[i]));
        }

        [Fact]
        public void TwoDivergentPelletsDoNotShare()
        {
            var cyls = new CandidateCylinder[2];
            Assert.True(CandidateBatch.PelletVolume(1000, 100, 1000, 1014, 100, 1000, out cyls[0]));
            Assert.True(CandidateBatch.PelletVolume(1000, 100, 1300, 1014, 100, 1314, out cyls[1]));
            Assert.Equal(0, CandidateBatch.Choose(cyls, 2, new bool[2], out _));
        }

        // ================================================================== a fake world with VS's lookup rules

        private sealed class Body
        {
            public long Id;
            public double FX, FY, FZ;   // feet (what GetEntitiesAround measures)
            public Cuboidd Box;
            public bool Gone;           // stopped qualifying (dead) after a lookup
        }

        private sealed class Grid
        {
            private readonly Dictionary<(int, int, int), List<Body>> chunks = new Dictionary<(int, int, int), List<Body>>();
            public int Lookups;

            public void Add(Body b)
            {
                var key = ((int)(b.FX / 32.0), (int)(b.FY / 32.0), (int)(b.FZ / 32.0));
                if (!chunks.TryGetValue(key, out var l)) chunks[key] = l = new List<Body>();
                l.Add(b);
            }

            public static bool InRange(Body b, Vec3d mid, float hrSq, float vr)
            {
                double dx = b.FX - mid.X, dz = b.FZ - mid.Z;
                if (dx * dx + dz * dz > hrSq) return false;
                return Math.Abs(b.FY - mid.Y) <= vr;
            }

            /// <summary>As GameMain.GetEntitiesAround: chunk range by truncation, x / y / z nested, filter then range with the float ranges.</summary>
            public Body[] Around(Vec3d pos, float horRange, float vertRange)
            {
                Lookups++;
                int x0 = (int)((pos.X - horRange) / 32.0), x1 = (int)((pos.X + horRange) / 32.0);
                int y0 = (int)((pos.Y - vertRange) / 32.0), y1 = (int)((pos.Y + vertRange) / 32.0);
                int z0 = (int)((pos.Z - horRange) / 32.0), z1 = (int)((pos.Z + horRange) / 32.0);
                float hrSq = horRange * horRange;
                var list = new List<Body>();
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                        for (int z = z0; z <= z1; z++)
                            if (chunks.TryGetValue((x, y, z), out var l))
                                foreach (Body b in l) if (!b.Gone && InRange(b, pos, hrSq, vertRange)) list.Add(b);
                return list.ToArray();
            }
        }

        /// <summary>Open air; bodies are struck only through the pellet's own candidates. <see cref="Batched"/>: the new shared lookup, else the old one per pellet.</summary>
        private sealed class World : IFlightWorld
        {
            public readonly Grid G;
            public readonly bool Batched;
            private readonly CandidateBatcher<Body> batcher;
            /// <summary>Every Prepare: pellet, flight time and the candidate ids in order.</summary>
            public readonly List<string> Prepares = new List<string>();

            public World(Grid g, bool batched)
            {
                G = g;
                Batched = batched;
                batcher = new CandidateBatcher<Body>(c => g.Around(new Vec3d(c.X, c.Y, c.Z), (float)c.H, (float)c.V), (b, mid, hrSq, vr) => !b.Gone && Grid.InRange(b, mid, hrSq, vr));
            }

            public void Prepare(FlightPellet p, Vec3d from, Vec3d to)
            {
                Body[] cands;
                if (Batched) cands = batcher.Candidates(ref p.CandidateScratch, from.X, from.Y, from.Z, to.X, to.Y, to.Z);
                else
                {
                    // the old VsFlightWorld.Prepare -> ShotTracer.Candidates
                    double len = from.DistanceTo(to);
                    if (len < 0.05) cands = Array.Empty<Body>();
                    else
                    {
                        var dir = new Vec3d((to.X - from.X) / len, (to.Y - from.Y) / len, (to.Z - from.Z) / len);
                        ShotTracer.CandidateVolume(from, dir, len + 2.0, out Vec3d mid, out double r);
                        cands = G.Around(mid, (float)r, (float)r);
                    }
                }
                p.Candidates = cands;
                Prepares.Add(p.Index + "@" + p.S.T.ToString("R") + ":" + string.Join(",", cands.Select(b => b.Id)));
            }

            public void PrepareBatch(FlightSegment[] segs, int count) { if (Batched) batcher.Begin(segs, count); }
            public void EndBatch() { if (Batched) batcher.End(); }

            public bool IsLoaded(double x, double y, double z) => y > 10 && y < 400;

            public bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit)
            {
                if (!(p.Candidates is Body[] cands)) return false;
                double best = double.MaxValue;
                Body hitBody = null;
                foreach (Body b in cands)
                {
                    if (p.HitEntities.Contains(b.Id)) continue;
                    if (VsFlightWorld.Slab(a.X, a.Y, a.Z, dir, b.Box.X1, b.Box.Y1, b.Box.Z1, b.Box.X2, b.Box.Y2, b.Box.Z2, out double t0, out _, out _)
                        && t0 >= 0 && t0 <= len && t0 < best) { best = t0; hitBody = b; }
                }
                if (hitBody == null) return false;
                hit.Kind = FlightHitKind.Entity;
                hit.Dist = best;
                hit.Point.Set(a.X + dir.X * best, a.Y + dir.Y * best, a.Z + dir.Z * best);
                hit.Entity = new EntitySelection { Entity = new EntityAgent { EntityId = hitBody.Id }, HitPosition = new Vec3d() };
                hit.Thickness = Terminal.BodyDepth(hitBody.Box.X2 - hitBody.Box.X1, hitBody.Box.Z2 - hitBody.Box.Z1);
                return true;
            }
        }

        private sealed class Log : IFlightListener
        {
            public readonly List<string> Events = new List<string>();
            public void OnChord(Flight f, FlightPellet p, in BulletState a, in BulletState b) { }
            public void OnGlass(Flight f, FlightPellet p, List<BlockPos> glass, in BulletState at) { }
            public void OnEntity(Flight f, FlightPellet p, FlightHit hit, in BulletState at, double energy, bool passes)
                => Events.Add("hit " + p.Index + " " + hit.Entity.Entity.EntityId + " " + at.Dist.ToString("R") + " " + passes);
            public void OnBlock(Flight f, FlightPellet p, FlightHit hit, in BulletState at, BlockEventKind kind) { }
            public void OnExit(Flight f, FlightPellet p, FlightHit hit, in BulletState at) { }
            public void OnEnd(Flight f, FlightPellet p, FlightEnd why) => Events.Add("end " + p.Index + " " + why + " " + p.S.Dist.ToString("R"));
        }

        private static readonly Vec3d Origin = new Vec3d(1000.5, 100.0, 1000.5);

        /// <summary>Rabbit-to-deer sized bodies scattered over the first 70 m around the line of fire (some in the pattern, some beside it).</summary>
        private static Grid Field(int seed)
        {
            var g = new Grid();
            var rand = new Random(seed);
            for (int i = 0; i < 60; i++)
            {
                double d = 3 + rand.NextDouble() * 70, side = (rand.NextDouble() - 0.5) * (2 + d * 0.15), w = 0.2 + rand.NextDouble() * 0.5, h = 0.3 + rand.NextDouble() * 1.2;
                double fx = Origin.X + d, fz = Origin.Z + side, fy = Origin.Y - h * (0.2 + rand.NextDouble() * 0.6);
                g.Add(new Body { Id = 100 + i, FX = fx, FY = fy, FZ = fz, Box = new Cuboidd(fx - w, fy, fz - w, fx + w, fy + h, fz + w) });
            }
            return g;
        }

        private static Vec3d[] Dirs(int n, double halfAngleDeg, int seed)
        {
            var rand = new Random(seed);
            var dirs = new Vec3d[n];
            double t = Math.Tan(halfAngleDeg * Math.PI / 180);
            for (int i = 0; i < n; i++)
            {
                double a = rand.NextDouble() * Math.PI * 2, r = Math.Sqrt(rand.NextDouble()) * t;
                dirs[i] = AimMath.Normalized(new Vec3d(1, 0.01 + r * Math.Sin(a), r * Math.Cos(a)));
            }
            return dirs;
        }

        private static void Run(Flight f, IFlightWorld w, IFlightListener l, bool server)
        {
            if (server)
            {
                f.Advance(ServerBallistics.HeadStart, w, l);
                for (int k = 1; !f.Done && k < 1000; k++) f.Advance(k * 0.020 + ServerBallistics.HeadStart, w, l);
            }
            else
            {
                f.Advance(BallisticSim.ChordTime, w, l);
                for (int k = 1; !f.Done && k < 3000; k++) f.Advance(k / 60.0 + BallisticSim.ChordTime, w, l);
            }
        }

        public static IEnumerable<object[]> Shots()
        {
            foreach (string load in new[] { "ammo-12ga-bird", "ammo-12ga-buck4", "ammo-12ga", "ammo-12ga-slug" })
                foreach (bool server in new[] { true, false })
                    yield return new object[] { load, server };
        }

        /// <summary>The same shot through the old per-pellet lookups and the new shared one: identical candidates at every Prepare, identical hits, far fewer lookups.</summary>
        [Theory]
        [MemberData(nameof(Shots))]
        public void BatchedLookupsGiveIdenticalResults(string load, bool server)
        {
            ShotBallistics sb = ShotBallistics.ForLoad(BTest.Gun("r870"), BTest.Table.Get(load), false);
            int pellets = Math.Max(1, sb.Pellets);
            int oldLookups = 0, newLookups = 0, hits = 0;
            for (int seed = 0; seed < 4; seed++)
            {
                Vec3d[] dirs = Dirs(pellets, pellets > 1 ? 1.2 + seed : 0.1, seed);
                var oldW = new World(Field(seed), false);
                var newW = new World(Field(seed), true);
                var oldL = new Log();
                var newL = new Log();
                Run(sb.CreateFlight(seed, 1, Origin, dirs, 0, 0, true), oldW, oldL, server);
                Run(sb.CreateFlight(seed, 1, Origin, dirs, 0, 0, true), newW, newL, server);
                Assert.Equal(oldW.Prepares, newW.Prepares);
                Assert.Equal(oldL.Events, newL.Events);
                oldLookups += oldW.G.Lookups;
                newLookups += newW.G.Lookups;
                hits += newL.Events.Count(e => e.StartsWith("hit"));
            }
            log.WriteLine($"{load} ({pellets} pellet(s), {(server ? "server" : "client")}): {oldLookups} lookups per pellet -> {newLookups} batched, {hits} body hits");
            Assert.True(hits > 0, "the field must be struck");
            if (pellets == 1) Assert.Equal(oldLookups, newLookups);   // slugs and rifles: exactly as before
            // shot (24-27 pellets): a tenth or less; 00 buck (9 pellets, flies 400 m+ and spreads wide in these patterns): well under half
            else Assert.True(newLookups * (pellets >= 20 ? 5 : 2) <= oldLookups, $"{newLookups} batched lookups vs {oldLookups}");
        }

        [Fact]
        public void NarrowingDropsWhatStoppedQualifyingAndReusesThePelletsArray()
        {
            var g = new Grid();
            var bodies = new List<Body>();
            for (int i = 0; i < 6; i++)
            {
                var b = new Body { Id = i, FX = 1010 + i * 3, FY = 100, FZ = 1000.5 + (i % 2 == 0 ? 0 : 23.5) };
                bodies.Add(b);
                g.Add(b);
            }
            var batcher = new CandidateBatcher<Body>(c => g.Around(new Vec3d(c.X, c.Y, c.Z), (float)c.H, (float)c.V), (b, mid, hrSq, vr) => !b.Gone && Grid.InRange(b, mid, hrSq, vr));
            // two pellets 11.5 m apart in z, bodies in two rows 23.5 m apart: the shared lookup sees all six, the first pellet only its row
            var segs = new[]
            {
                new FlightSegment { X0 = 1005, Y0 = 100, Z0 = 1000.5, X1 = 1030, Y1 = 100, Z1 = 1000.5 },
                new FlightSegment { X0 = 1005, Y0 = 100, Z0 = 1012, X1 = 1030, Y1 = 100, Z1 = 1012 },
            };
            batcher.Begin(segs, 2);
            Assert.Equal(1, g.Lookups);
            object scratch = null;
            Body[] a = batcher.Candidates(ref scratch, segs[0].X0, segs[0].Y0, segs[0].Z0, segs[0].X1, segs[0].Y1, segs[0].Z1);
            Assert.Equal(new long[] { 0, 2, 4 }, a.Select(b => b.Id));
            Assert.Same(scratch, a);
            bodies[2].Gone = true;   // died from another pellet's hit since the shared lookup
            Body[] again = batcher.Candidates(ref scratch, segs[0].X0, segs[0].Y0, segs[0].Z0, segs[0].X1, segs[0].Y1, segs[0].Z1);
            Assert.Equal(new long[] { 0, 4 }, again.Select(b => b.Id));
            Body[] third = batcher.Candidates(ref scratch, segs[0].X0, segs[0].Y0, segs[0].Z0, segs[0].X1, segs[0].Y1, segs[0].Z1);
            Assert.Same(again, third);   // same count: the pellet's array is reused, nothing allocated
            Assert.Equal(1, g.Lookups);
            batcher.End();
            // outside a batch: a lookup of its own, as before
            batcher.Candidates(ref scratch, segs[0].X0, segs[0].Y0, segs[0].Z0, segs[0].X1, segs[0].Y1, segs[0].Z1);
            Assert.Equal(2, g.Lookups);
        }
    }
}
