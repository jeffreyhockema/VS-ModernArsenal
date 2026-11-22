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
    /// v0.500 critical regression: in realistic mode a creature further than 20-45 m in OPEN AIR was never hit. The flight gathered its
    /// entity candidates only on the first chord (46 ms of flight) and after a contact, and the other tests' worlds had an empty
    /// <see cref="IFlightWorld.Prepare"/>, so none of them noticed. <see cref="CandidateWorld"/> behaves like VsFlightWorld: a body can only
    /// be struck while it is in the pellet's own candidate list, built by Prepare from the same volume (<see cref="ShotTracer.CandidateVolume"/>).
    /// </summary>
    public class OpenAirRangeTests
    {
        private readonly ITestOutputHelper log;
        public OpenAirRangeTests(ITestOutputHelper log) { this.log = log; }

        private sealed class Body
        {
            public EntityAgent E;
            public Cuboidd Box;
            /// <summary>Feet position (what GetEntitiesAround measures).</summary>
            public Vec3d Feet => new Vec3d((Box.X1 + Box.X2) / 2, Box.Y1, (Box.Z1 + Box.Z2) / 2);
        }

        /// <summary>Open air, no blocks; bodies are hit only through the per-pellet candidates that Prepare filters by the prepared span.</summary>
        private sealed class CandidateWorld : IFlightWorld
        {
            public readonly List<Body> Bodies = new List<Body>();
            public int Prepares;
            public double LongestPrepare;

            public void Prepare(FlightPellet p, Vec3d from, Vec3d to)
            {
                Prepares++;
                double len = from.DistanceTo(to);
                LongestPrepare = Math.Max(LongestPrepare, len);
                if (len < 0.05) { p.Candidates = Array.Empty<Body>(); return; }
                var dir = new Vec3d((to.X - from.X) / len, (to.Y - from.Y) / len, (to.Z - from.Z) / len);
                ShotTracer.CandidateVolume(from, dir, len + 2.0, out Vec3d mid, out double r);   // as VsFlightWorld -> ShotTracer.Candidates
                p.Candidates = Bodies.Where(b =>
                {
                    Vec3d f = b.Feet;
                    double dx = f.X - mid.X, dz = f.Z - mid.Z;
                    return dx * dx + dz * dz <= r * r && Math.Abs(f.Y - mid.Y) <= r;
                }).ToArray();
            }

            public bool IsLoaded(double x, double y, double z) => y > -10 && y < 400 && Math.Abs(x) < 5000 && Math.Abs(z) < 5000;

            public bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit)
            {
                if (!(p.Candidates is Body[] cands)) return false;
                double best = double.MaxValue;
                Body hitBody = null;
                foreach (Body b in cands)
                {
                    if (p.HitEntities.Contains(b.E.EntityId)) continue;
                    if (VsFlightWorld.Slab(a.X, a.Y, a.Z, dir, b.Box.X1, b.Box.Y1, b.Box.Z1, b.Box.X2, b.Box.Y2, b.Box.Z2, out double t0, out _, out _)
                        && t0 >= 0 && t0 <= len && t0 < best) { best = t0; hitBody = b; }
                }
                if (hitBody == null) return false;
                hit.Kind = FlightHitKind.Entity;
                hit.Dist = best;
                hit.Point.Set(a.X + dir.X * best, a.Y + dir.Y * best, a.Z + dir.Z * best);
                hit.Entity = new EntitySelection { Entity = hitBody.E, HitPosition = new Vec3d() };
                hit.Thickness = Terminal.BodyDepth(hitBody.Box.X2 - hitBody.Box.X1, hitBody.Box.Z2 - hitBody.Box.Z1);
                return true;
            }
        }

        private sealed class Hits : IFlightListener
        {
            public readonly List<(int pellet, long id, double dist)> Bodies = new List<(int, long, double)>();
            public void OnChord(Flight f, FlightPellet p, in BulletState a, in BulletState b) { }
            public void OnGlass(Flight f, FlightPellet p, List<BlockPos> glass, in BulletState at) { }
            public void OnEntity(Flight f, FlightPellet p, FlightHit hit, in BulletState at, double energy, bool passes)
                => Bodies.Add((p.Index, hit.Entity.Entity.EntityId, at.Dist));
            public void OnBlock(Flight f, FlightPellet p, FlightHit hit, in BulletState at, BlockEventKind kind) { }
            public void OnExit(Flight f, FlightPellet p, FlightHit hit, in BulletState at) { }
            public void OnEnd(Flight f, FlightPellet p, FlightEnd why) { }
        }

        private static readonly Vec3d Origin = new Vec3d(0.5, 100.0, 0.5);

        /// <summary>A deer-sized box standing where the free-flight path of <paramref name="dir"/> crosses the downrange distance <paramref name="range"/>.</summary>
        private static Body BodyOnPath(ShotBallistics sb, Vec3d dir, double range, long id)
        {
            var s = new BulletState { X = Origin.X, Y = Origin.Y, Z = Origin.Z, Vx = dir.X * sb.V0, Vy = dir.Y * sb.V0, Vz = dir.Z * sb.V0 };
            double h = Math.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
            BallisticSim.Fly(s, sb.Params, 5, st => { s = st; return (st.X - Origin.X) * dir.X / h + (st.Z - Origin.Z) * dir.Z / h < range; });
            Assert.True((s.X - Origin.X) * dir.X / h + (s.Z - Origin.Z) * dir.Z / h >= range, "the round must reach " + range + " m");
            // centred on the path (the box is 1.4 m tall: the bullet crosses it 0.7 m above the feet)
            return new Body { E = new EntityAgent { EntityId = id }, Box = new Cuboidd(s.X - 0.45, s.Y - 0.7, s.Z - 0.45, s.X + 0.45, s.Y + 0.7, s.Z + 0.45) };
        }

        private static ShotBallistics Load(string gun, string load) => ShotBallistics.ForLoad(BTest.Gun(gun), BTest.Table.Get(load), false);

        /// <summary>The server: <see cref="ServerBallistics.HeadStart"/> at once, then a tick every 20 ms (its tick listener) to the real time + head start.</summary>
        private static void ServerSchedule(Flight f, IFlightWorld w, IFlightListener l)
        {
            f.Advance(ServerBallistics.HeadStart, w, l);
            for (int k = 1; !f.Done && k < 1000; k++) f.Advance(k * 0.020 + ServerBallistics.HeadStart, w, l);
        }

        /// <summary>The shooter's client (ClientBallistics): one chord at once, then every frame (60 fps) to the frame time + one chord.</summary>
        private static void ClientSchedule(Flight f, IFlightWorld w, IFlightListener l)
        {
            f.Advance(BallisticSim.ChordTime, w, l);
            for (int k = 1; !f.Done && k < 3000; k++) f.Advance(k / 60.0 + BallisticSim.ChordTime, w, l);
        }

        public static IEnumerable<object[]> Cases()
        {
            foreach (var (gun, load) in new[] { ("m9", "ammo-9mm"), ("mp5", "ammo-9mm"), ("m4a1", "ammo-556"), ("m40a3", "ammo-762x51") })
                foreach (double range in new[] { 60.0, 100.0, 200.0, 300.0 })
                    foreach (bool server in new[] { true, false })
                        yield return new object[] { gun, load, range, server };
        }

        /// <summary>One round, level, at a body standing in the open on its path: it must strike it on the server and on the client.</summary>
        [Theory]
        [MemberData(nameof(Cases))]
        public void OpenAirBodyFarAwayIsHit(string gun, string load, double range, bool server)
        {
            ShotBallistics sb = Load(gun, load);
            Vec3d dir = AimMath.Normalized(new Vec3d(1, 0.004, 0.35));
            var w = new CandidateWorld();
            w.Bodies.Add(BodyOnPath(sb, dir, range, 777));
            var l = new Hits();
            Flight f = sb.CreateFlight(99, 1, Origin, new[] { dir }, 0, 0, true);
            if (server) ServerSchedule(f, w, l); else ClientSchedule(f, w, l);
            log.WriteLine($"{gun} {load} v0 {sb.V0:0} at {range} m ({(server ? "server" : "client")}): {l.Bodies.Count} hit(s), {w.Prepares} prepares, longest {w.LongestPrepare:0.0} m");
            Assert.True(f.Done);
            Assert.Single(l.Bodies);
            Assert.Equal(777, l.Bodies[0].id);
            Assert.InRange(l.Bodies[0].dist, range - 2, range * 1.02 + 2);
        }

        /// <summary>A shotgun shot: every pellet has its own candidates (they used to share one field: each pellet's Prepare overwrote the others').</summary>
        [Fact]
        public void PelletsKeepTheirOwnCandidates()
        {
            ShotBallistics sb = Load("r870", "ammo-12ga");
            // two pellets 40 degrees apart, each with a body on its own path 30 m out
            Vec3d d0 = AimMath.Normalized(new Vec3d(1, 0, -0.36)), d1 = AimMath.Normalized(new Vec3d(1, 0, 0.36));
            foreach (bool server in new[] { true, false })
            {
                var w = new CandidateWorld();
                w.Bodies.Add(BodyOnPath(sb, d0, 30, 10));
                w.Bodies.Add(BodyOnPath(sb, d1, 30, 11));
                var l = new Hits();
                Flight f = sb.CreateFlight(5, 1, Origin, new[] { d0, d1 }, 0, 0, false);
                if (server) ServerSchedule(f, w, l); else ClientSchedule(f, w, l);
                Assert.Contains((0, 10L), l.Bodies.Select(b => (b.pellet, b.id)));
                Assert.Contains((1, 11L), l.Bodies.Select(b => (b.pellet, b.id)));
            }
        }

        /// <summary>A long advance (a server stall, the MaxActive flush: Step(oldest, MaxTime + 1)) still hits far bodies, with bounded lookups.</summary>
        [Fact]
        public void OneLongAdvanceHitsFarBodiesWithBoundedLookups()
        {
            ShotBallistics sb = Load("barrett", "ammo-50bmg");
            Vec3d dir = AimMath.Normalized(new Vec3d(1, 0.002, 0));
            var w = new CandidateWorld();
            w.Bodies.Add(BodyOnPath(sb, dir, 450, 900));
            var l = new Hits();
            Flight f = sb.CreateFlight(7, 1, Origin, new[] { dir }, 0, 0, true);
            f.Advance(Flight.MaxTime + 1, w, l);
            log.WriteLine($"{w.Prepares} prepares, longest {w.LongestPrepare:0.0} m");
            Assert.Contains(900L, l.Bodies.Select(b => b.id));
            Assert.True(w.LongestPrepare <= sb.V0 * (Flight.MaxPrepareSpan + BallisticSim.ChordTime) + 1, "one lookup covered " + w.LongestPrepare + " m");
        }
    }
}
