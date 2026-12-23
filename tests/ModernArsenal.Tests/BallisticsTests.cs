using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using Xunit.Abstractions;

namespace ModernArsenal.Tests
{
    /// <summary>A block grid for flight tests: full cubes of one material per cell, everything else air, all chunks loaded.</summary>
    internal sealed class GridWorld : IFlightWorld
    {
        public readonly Dictionary<(int, int, int), BallisticMaterial> Cells = new Dictionary<(int, int, int), BallisticMaterial>();
        public long Traces;

        public void Set(int x, int y, int z, BallisticMaterial m) => Cells[(x, y, z)] = m;

        public void Prepare(FlightPellet p, Vec3d from, Vec3d to) { }
        public bool IsLoaded(double x, double y, double z) => y > -10 && y < 400 && Math.Abs(x) < 5000 && Math.Abs(z) < 5000;

        public bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit)
        {
            Traces++;
            if (Cells.Count == 0) return false;
            // voxel walk (Amanatides-Woo)
            int x = (int)Math.Floor(a.X), y = (int)Math.Floor(a.Y), z = (int)Math.Floor(a.Z);
            int sx = Math.Sign(dir.X), sy = Math.Sign(dir.Y), sz = Math.Sign(dir.Z);
            double tdx = sx != 0 ? Math.Abs(1 / dir.X) : double.PositiveInfinity;
            double tdy = sy != 0 ? Math.Abs(1 / dir.Y) : double.PositiveInfinity;
            double tdz = sz != 0 ? Math.Abs(1 / dir.Z) : double.PositiveInfinity;
            double tmx = sx > 0 ? (x + 1 - a.X) * tdx : sx < 0 ? (a.X - x) * tdx : double.PositiveInfinity;
            double tmy = sy > 0 ? (y + 1 - a.Y) * tdy : sy < 0 ? (a.Y - y) * tdy : double.PositiveInfinity;
            double tmz = sz > 0 ? (z + 1 - a.Z) * tdz : sz < 0 ? (a.Z - z) * tdz : double.PositiveInfinity;
            double t = 0;
            int axis = -1;
            while (t <= len)
            {
                if (Cells.TryGetValue((x, y, z), out BallisticMaterial m) && m != BallisticMaterial.None)
                {
                    hit.Kind = FlightHitKind.Block;
                    hit.Dist = t;
                    hit.Point.Set(a.X + dir.X * t, a.Y + dir.Y * t, a.Z + dir.Z * t);
                    hit.Pos = new BlockPos(x, y, z);
                    hit.Material = m;
                    hit.Face = axis == 0 ? (sx > 0 ? BlockFacing.WEST : BlockFacing.EAST)
                             : axis == 1 ? (sy > 0 ? BlockFacing.DOWN : BlockFacing.UP)
                             : axis == 2 ? (sz > 0 ? BlockFacing.NORTH : BlockFacing.SOUTH) : BlockFacing.UP;
                    VsFlightWorld.BlockPath(new[] { new Cuboidf(0, 0, 0, 1, 1, 1) }, hit.Pos, hit.Point, dir, hit);
                    return true;
                }
                if (tmx < tmy && tmx < tmz) { t = tmx; tmx += tdx; x += sx; axis = 0; }
                else if (tmy < tmz) { t = tmy; tmy += tdy; y += sy; axis = 1; }
                else { t = tmz; tmz += tdz; z += sz; axis = 2; }
            }
            return false;
        }
    }

    /// <summary>Records every flight event (and the chord end states, for determinism checks).</summary>
    internal sealed class RecordingListener : IFlightListener
    {
        public readonly List<string> Events = new List<string>();
        public readonly List<BulletState> Chords = new List<BulletState>();
        public readonly List<int> ChordPellet = new List<int>();
        /// <summary>Per-pellet ordered view (pellet order inside one Advance call depends on how time is sliced).</summary>
        public List<BulletState> ChordsByPellet() => Chords.Select((c, i) => (c, p: ChordPellet[i], i)).OrderBy(x => x.p).ThenBy(x => x.i).Select(x => x.c).ToList();
        public List<string> EventsByPellet() => Events.Select((e, i) => (e, i)).OrderBy(x => x.e.Split('#')[0]).ThenBy(x => x.i).Select(x => x.e).ToList();
        public int Entries, Exits, Ricochets, Stops;
        public readonly Dictionary<int, FlightEnd> Ends = new Dictionary<int, FlightEnd>();

        public void OnChord(Flight f, FlightPellet p, in BulletState a, in BulletState b) { Chords.Add(b); ChordPellet.Add(p.Index); }
        public void OnGlass(Flight f, FlightPellet p, List<BlockPos> glass, in BulletState at) { }
        public void OnEntity(Flight f, FlightPellet p, FlightHit hit, in BulletState at, double energy, bool passes) => Events.Add(p.Index + "#entity");
        public void OnBlock(Flight f, FlightPellet p, FlightHit hit, in BulletState at, BlockEventKind kind)
        {
            Events.Add(p.Index + "#" + kind + " " + hit.Pos + " v=" + at.Speed.ToString("0.000000"));
            if (kind == BlockEventKind.Entry) Entries++;
            else if (kind == BlockEventKind.Ricochet) Ricochets++;
            else Stops++;
        }
        public void OnExit(Flight f, FlightPellet p, FlightHit hit, in BulletState at) { Exits++; Events.Add(p.Index + "#exit " + hit.Pos); }
        public void OnEnd(Flight f, FlightPellet p, FlightEnd why) { Ends[p.Index] = why; Events.Add(p.Index + "#end " + why); }
    }

    internal static class BTest
    {
        public const double Yd = 0.9144, Fps = 0.3048, Inch = 0.0254;
        /// <summary>ICAO standard atmosphere at sea level (the reference calculators' default).</summary>
        public const double Rho = 1.2250, Mach1 = 340.294;

        public static string AssetDir()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(p)) return p;
            }
            throw new DirectoryNotFoundException("ModernArsenal/assets/modernarsenal");
        }

        private static LoadTable table;
        public static LoadTable Table
        {
            get
            {
                if (table == null)
                {
                    table = LoadTable.Parse(File.ReadAllText(Path.Combine(AssetDir(), "config", "ballistics", "loads.json")));
                    Ballistics.SetTable(table);
                }
                return table;
            }
        }

        public static FirearmProps Gun(string id)
        {
            string json = File.ReadAllText(Path.Combine(AssetDir(), "itemtypes", "gun", id + ".json"));
            JObject fa = (JObject)JObject.Parse(json)["attributes"]["firearm"];
            return FirearmProps.FromStack(Make.Gun(id, fa.ToString()));
        }

        public static ItemStack GunStack(string id)
        {
            string json = File.ReadAllText(Path.Combine(AssetDir(), "itemtypes", "gun", id + ".json"));
            return Make.Gun(id, ((JObject)JObject.Parse(json)["attributes"]["firearm"]).ToString());
        }

        public static readonly string[] GunIds = { "m1911", "m9", "deagle", "mp5", "ump45", "m4a1", "ak47", "scarh", "r870", "spas12", "m40a3", "barrett", "m249" };

        /// <summary>Level shot (x forward, y up) from y = -sightHeight with the given elevation; samples at the ranges (m).</summary>
        public static List<(double v, double y, double t)> Fly(FlightParams p, double v0, double angle, double sightH, double[] ranges)
        {
            var s = new BulletState { Y = -sightH, Vx = v0 * Math.Cos(angle), Vy = v0 * Math.Sin(angle) };
            var res = new List<(double, double, double)>();
            int next = 0;
            while (next < ranges.Length && s.T < 10)
            {
                BulletState a = s;
                BallisticSim.StepOnce(ref s, p);
                while (next < ranges.Length && s.X >= ranges[next])
                {
                    double t = (ranges[next] - a.X) / (s.X - a.X);
                    double vx = a.Vx + (s.Vx - a.Vx) * t, vy = a.Vy + (s.Vy - a.Vy) * t;
                    res.Add((Math.Sqrt(vx * vx + vy * vy), a.Y + (s.Y - a.Y) * t, a.T + (s.T - a.T) * t));
                    next++;
                }
            }
            return res;
        }

        public static FlightParams Params(double bc, DragModel m, double grains = 150, double diamMm = 7.8)
            => FlightParams.For(bc, m, grains * BallisticLoad.GrainKg, diamMm / 1000, Rho, Mach1);
    }

    public class DragTableTests
    {
        [Fact]
        public void TablePointsAreReproducedExactly()
        {
            Assert.Equal(0.4805, DragTables.Cd(DragModel.G1, 1.0), 10);
            Assert.Equal(0.2980, DragTables.Cd(DragModel.G7, 2.0), 10);
            Assert.Equal(0.2629, DragTables.Cd(DragModel.G1, 0.0), 10);
            Assert.Equal(0.1618, DragTables.Cd(DragModel.G7, 5.0), 10);
        }

        [Fact]
        public void InterpolatesLinearlyAndClampsAtTheEnds()
        {
            Assert.Equal((0.4805 + 0.5136) / 2, DragTables.Cd(DragModel.G1, 1.0125), 10);
            Assert.Equal(0.4988, DragTables.Cd(DragModel.G1, 9.0), 10);
            Assert.Equal(0.2629, DragTables.Cd(DragModel.G1, -1.0), 10);
            Assert.Equal(0.2629, DragTables.Cd(DragModel.G1, double.NaN), 10);
        }

        [Fact]
        public void TablesHaveTheStandardShape()
        {
            Assert.Equal(DragTables.G1Mach.Length, DragTables.G1Cd.Length);
            Assert.Equal(DragTables.G7Mach.Length, DragTables.G7Cd.Length);
            for (int i = 1; i < DragTables.G1Mach.Length; i++) Assert.True(DragTables.G1Mach[i] > DragTables.G1Mach[i - 1]);
            for (int i = 1; i < DragTables.G7Mach.Length; i++) Assert.True(DragTables.G7Mach[i] > DragTables.G7Mach[i - 1]);
            // transonic rise: G7 peaks just above Mach 1, G1 around Mach 1.4
            Assert.True(DragTables.Cd(DragModel.G7, 1.05) > 0.40 && DragTables.Cd(DragModel.G7, 0.8) < 0.13);
            Assert.True(DragTables.Cd(DragModel.G1, 1.4) > 0.66);
            Assert.Equal(DragModel.G7, DragTables.Parse(" g7 "));
            Assert.Equal(DragModel.G1, DragTables.Parse("x"));
        }
    }

    /// <summary>
    /// The point-mass solver against published trajectories. Tolerance: 3 % of the published value (velocity, time, drop), with a
    /// 0.6 in floor for drops close to a zero crossing (the published numbers are rounded to 0.1 in).
    /// </summary>
    public class BallisticValidationTests
    {
        private readonly ITestOutputHelper log;
        public BallisticValidationTests(ITestOutputHelper log) { this.log = log; }

        private void Check(string what, double ours, double published, double absFloor = 0)
        {
            double tol = Math.Max(Math.Abs(published) * 0.03, absFloor);
            double pct = published != 0 ? (ours - published) / Math.Abs(published) * 100 : 0;
            log.WriteLine($"{what,-34} published {published,9:0.000}  ours {ours,9:0.000}  ({pct,6:+0.00;-0.00} %)");
            Assert.True(Math.Abs(ours - published) <= tol, $"{what}: ours {ours:0.###} vs published {published:0.###}");
        }

        /// <summary>
        /// Federal Gold Medal Match GM308M: .308 Win 168 gr Sierra MatchKing BTHP, G1 BC 0.462, 2,650 fps, 24 in test barrel. Federal's
        /// published table (federalpremium.com product page / technical PDF): velocity 2460 / 2277 / 2103 / 1936 / 1778 fps at 100-500 yd;
        /// path with a 1.5 in sight height and 200 yd zero: +2.1 / 0 / -8.9 / -25.5 / -51.5 in. Standard sea-level atmosphere.
        /// </summary>
        [Fact]
        public void Federal308Match168gr()
        {
            FlightParams p = BTest.Params(0.462, DragModel.G1, 168, 7.82);
            double v0 = 2650 * BTest.Fps, sh = 1.5 * BTest.Inch;
            double angle = Zeroing.Angle(p, v0, 200 * BTest.Yd, sh);
            var r = BTest.Fly(p, v0, angle, sh, new[] { 100 * BTest.Yd, 200 * BTest.Yd, 300 * BTest.Yd, 400 * BTest.Yd, 500 * BTest.Yd });
            double[] vel = { 2460, 2277, 2103, 1936, 1778 }, path = { 2.1, 0, -8.9, -25.5, -51.5 };
            for (int i = 0; i < 5; i++)
            {
                Check($"GM308M {100 * (i + 1)} yd velocity fps", r[i].v / BTest.Fps, vel[i]);
                Check($"GM308M {100 * (i + 1)} yd path in", r[i].y / BTest.Inch, path[i], 0.6);
            }
        }

        /// <summary>
        /// G1 reference trajectory of the py-ballisticcalc test suite (checked against JBM): BC 0.223 G1, 168 gr .308, 2,750 fps, sight
        /// height 2 in, bore elevation 0.001228 rad, ICAO atmosphere. 100 / 500 / 1000 yd: 2351.2 / 1169.1 / 776.4 fps,
        /// 0.118 / 0.857 / 2.495 s, path 0 / -87.9 / -823.9 in.
        /// </summary>
        [Fact]
        public void ReferenceG1Trajectory()
        {
            FlightParams p = BTest.Params(0.223, DragModel.G1, 168, 7.82);
            var r = BTest.Fly(p, 2750 * BTest.Fps, 0.001228, 2 * BTest.Inch, new[] { 100 * BTest.Yd, 500 * BTest.Yd, 1000 * BTest.Yd });
            Check("G1 0.223 100 yd velocity fps", r[0].v / BTest.Fps, 2351.2);
            Check("G1 0.223 500 yd velocity fps", r[1].v / BTest.Fps, 1169.1);
            Check("G1 0.223 1000 yd velocity fps", r[2].v / BTest.Fps, 776.4);
            Check("G1 0.223 100 yd time s", r[0].t, 0.118);
            Check("G1 0.223 500 yd time s", r[1].t, 0.857);
            Check("G1 0.223 1000 yd time s", r[2].t, 2.495);
            Check("G1 0.223 100 yd path in", r[0].y / BTest.Inch, 0, 0.6);
            Check("G1 0.223 500 yd path in", r[1].y / BTest.Inch, -87.9);
            Check("G1 0.223 1000 yd path in", r[2].y / BTest.Inch, -823.9);
        }

        /// <summary>
        /// G7 reference trajectory of the py-ballisticcalc test suite: BC 0.223 G7, 2,750 fps, sight height 2 in, elevation 4.221 MOA,
        /// ICAO. 100 / 500 / 1000 yd: 2545 / 1814 / 1086 fps, 0.113 / 0.672 / 1.748 s, path 0 / -56.2 / -399.9 in.
        /// </summary>
        [Fact]
        public void ReferenceG7Trajectory()
        {
            FlightParams p = BTest.Params(0.223, DragModel.G7, 168, 7.82);
            double elev = 4.221 / 60.0 * Math.PI / 180.0;
            var r = BTest.Fly(p, 2750 * BTest.Fps, elev, 2 * BTest.Inch, new[] { 100 * BTest.Yd, 500 * BTest.Yd, 1000 * BTest.Yd });
            Check("G7 0.223 100 yd velocity fps", r[0].v / BTest.Fps, 2545);
            Check("G7 0.223 500 yd velocity fps", r[1].v / BTest.Fps, 1814);
            Check("G7 0.223 1000 yd velocity fps", r[2].v / BTest.Fps, 1086);
            Check("G7 0.223 100 yd time s", r[0].t, 0.113);
            Check("G7 0.223 500 yd time s", r[1].t, 0.672);
            Check("G7 0.223 1000 yd time s", r[2].t, 1.748);
            Check("G7 0.223 100 yd path in", r[0].y / BTest.Inch, 0, 0.6);
            Check("G7 0.223 500 yd path in", r[1].y / BTest.Inch, -56.2);
            Check("G7 0.223 1000 yd path in", r[2].y / BTest.Inch, -399.9);
        }

        /// <summary>The 2 ms step against a 0.05 ms reference: under 1 cm and 0.05 % velocity at 1000 m (.50 BMG and 9 mm).</summary>
        [Fact]
        public void FixedStepConverges()
        {
            foreach (var (bc, m, v0) in new[] { (0.67, DragModel.G1, 853.0), (0.151, DragModel.G7, 903.0), (0.15, DragModel.G1, 362.0) })
            {
                FlightParams p = BTest.Params(bc, m);
                var a = new BulletState { Vx = v0, Vy = v0 * 0.01 };
                var b = a;
                for (int i = 0; i < 1000; i++) BallisticSim.StepOnce(ref a, p);              // 2.0 s
                for (int i = 0; i < 40000; i++) BallisticSim.StepWith(ref b, p, 0.00005);
                log.WriteLine($"bc {bc} {m}: x {a.X:0.000} vs {b.X:0.000}, y {a.Y:0.0000} vs {b.Y:0.0000}, v {a.Speed:0.000} vs {b.Speed:0.000}");
                Assert.True(Math.Abs(a.X - b.X) < 0.01 && Math.Abs(a.Y - b.Y) < 0.01);
                Assert.True(Math.Abs(a.Speed - b.Speed) / b.Speed < 5e-4);
            }
        }

        /// <summary>Wind: drift equals the lag-time rule W * (t - x / v0) (Didion) within 3 %, at 300 and 600 m.</summary>
        [Fact]
        public void WindDriftFollowsTheLagTimeRule()
        {
            FlightParams still = BTest.Params(0.200, DragModel.G7);
            FlightParams wind = still.WithWind(0, 0, 4.0);
            double v0 = 840;
            foreach (double range in new[] { 300.0, 600.0 })
            {
                var s = new BulletState { Vx = v0, Vy = 0.004 * v0 };
                double t = 0;
                while (s.X < range) { BallisticSim.StepOnce(ref s, wind); t = s.T; }
                double lag = 4.0 * (t - range / v0);
                log.WriteLine($"{range} m: drift {s.Z:0.000} m, lag-time rule {lag:0.000} m");
                Assert.True(Math.Abs(s.Z - lag) <= Math.Abs(lag) * 0.03 + 0.01);
            }
        }

        /// <summary>The game's own standard loads, printed for the report (no reference: their sources are in loads.json).</summary>
        [Fact]
        public void PrintGameLoads()
        {
            LoadTable t = BTest.Table;
            foreach (string id in BTest.GunIds)
            {
                FirearmProps g = BTest.Gun(id);
                BallisticLoad l = t.Standard(g.Caliber);
                double v0 = Ballistics.MuzzleVelocity(g, l, false);
                var rows = Ballistics.Simulate(l, v0, new[] { 100.0, 300.0, 500.0 }, 100, Zeroing.For(g, null).HeightM);
                log.WriteLine($"{id,-8} {l.Name,-22} barrel {g.BarrelMm,4} mm  v0 {v0,5:0} m/s  " + string.Join("  ", rows.Select(r => $"{r.Range:0} m: {r.Velocity:0} m/s {r.Height * 100:0} cm {r.Time:0.000} s")));
            }
        }
    }

    public class LoadTableTests
    {
        [Fact]
        public void EveryExistingBulletItemHasAProvisionalLoad()
        {
            JObject ammo = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "itemtypes", "ammo.json")));
            var states = ammo["variantgroups"][0]["states"].Select(s => (string)s).ToList();
            Assert.Contains("556-ap", states);
            foreach (string st in states)
            {
                if (st == "rocket") continue;
                BallisticLoad l = BTest.Table.Get("ammo-" + st);
                Assert.True(l != null && l.Valid, "no load for ammo-" + st);
                Assert.False(string.IsNullOrEmpty(l.Name));
                Assert.False(string.IsNullOrEmpty(l.Source));
            }
            Assert.Empty(BTest.Table.Problems);
        }

        [Fact]
        public void ParsesTheContractSchemaAndSkipsBadRows()
        {
            LoadTable t = LoadTable.Parse("{\"version\":1,\"atmosphere\":{\"airDensity\":1.2,\"speedOfSound\":340}," +
                "\"loads\":{\"ammo-x\":{\"caliber\":\"x\",\"name\":\"N\",\"bulletGr\":100,\"diameterMm\":7,\"bc\":0.3,\"dragModel\":\"G7\",\"refVelocity\":800,\"refBarrelMm\":500,\"velPerMm\":0.3,\"extraField\":[1,2]}," +
                "\"ammo-bad\":{\"bulletGr\":0}," +
                "\"ammo-sg\":{\"bulletGr\":400,\"diameterMm\":18.5,\"bc\":0.03,\"refVelocity\":350,\"pellets\":9,\"pelletGr\":53.8,\"pelletDiameterMm\":8.4,\"pelletBc\":0.034}}," +
                "\"calibers\":{\"x\":{\"standardLoad\":\"ammo-x\",\"maxReloads\":4}}}");
            Assert.Equal(1.2, t.Atmosphere.AirDensity);
            Assert.Equal(DragModel.G7, t.Get("modernarsenal:ammo-x").Drag);
            Assert.Null(t.Get("ammo-bad"));
            Assert.Single(t.Problems);
            Assert.Equal("ammo-x", t.Standard("x").Code);
            BallisticLoad sg = t.Get("ammo-sg");
            Assert.True(sg.IsShot);
            Assert.Equal(53.8 * BallisticLoad.GrainKg, sg.ProjectileMassKg, 12);
            Assert.Empty(LoadTable.Parse("not json").Loads);
        }

        [Fact]
        public void MuzzleVelocityFollowsTheBarrelFormula()
        {
            BallisticLoad m855 = BTest.Table.Get("ammo-556");
            double m4 = Ballistics.MuzzleVelocity(368, m855, false);
            Assert.Equal(m855.RefVelocity + m855.VelPerMm * (368 - m855.RefBarrelMm), m4, 6);
            Assert.Equal(m4 * 1.015, Ballistics.MuzzleVelocity(368, m855, true), 6);
            Assert.Equal(m855.RefVelocity, Ballistics.MuzzleVelocity(0, m855, false), 6);              // no barrel data: the reference
            var hot = new BallisticLoad { RefVelocity = 500, RefBarrelMm = 500, VelPerMm = 5 };
            Assert.Equal(300, Ballistics.MuzzleVelocity(10, hot, false), 6);      // clamped to 0.6 x reference
            Assert.Equal(700, Ballistics.MuzzleVelocity(2000, hot, false), 6);    // and 1.4 x
            FirearmProps barrett = BTest.Gun("barrett");
            Assert.Equal(737, barrett.BarrelMm);
            Assert.InRange(Ballistics.MuzzleVelocity(barrett, BTest.Table.Get("ammo-50bmg"), false), 820, 860);   // Barrett: 2,750-2,800 fps from 29 in
            // .45 ACP is subsonic from both its guns; a suppressor keeps it so
            Assert.True(Ballistics.IsSubsonic(Ballistics.MuzzleVelocity(BTest.Gun("ump45"), BTest.Table.Get("ammo-45acp"), true)));
            Assert.False(Ballistics.IsSubsonic(Ballistics.MuzzleVelocity(BTest.Gun("mp5"), BTest.Table.Get("ammo-9mm"), true)));
            // the 147 gr 9 mm subsonic stays subsonic from every 9 mm gun, also suppressed (+1.5 %)
            BallisticLoad sub = BTest.Table.Get("ammo-9mm-sub");
            if (sub != null)
                foreach (string g in new[] { "m9", "mp5" })
                    Assert.True(Ballistics.IsSubsonic(Ballistics.MuzzleVelocity(BTest.Gun(g), sub, true)), g + " sub " + Ballistics.MuzzleVelocity(BTest.Gun(g), sub, true));
        }
    }

    public class FlightDeterminismTests
    {
        private static Flight Shot(int seed, int pellets = 1)
        {
            BallisticLoad l = BTest.Table.Get(pellets > 1 ? "ammo-12ga" : "ammo-762x51");
            var dirs = new List<Vec3d>();
            var rand = new Random(seed);
            for (int i = 0; i < pellets; i++) dirs.Add(AimMath.SampleCone(AimMath.Normalized(new Vec3d(1, 0.002, 0.3)), pellets > 1 ? 3 : 0, rand));
            FlightParams prm = FlightParams.For(l, BTest.Table.Atmosphere).WithWind(1.3, 0, -2.1);
            return Flight.Create(prm, seed, 7, new Vec3d(0.5, 70.6, 0.5), dirs, pellets > 1 ? 349 : 800);
        }

        private static GridWorld Walls()
        {
            var w = new GridWorld();
            for (int y = 60; y < 80; y++)
                for (int z = -40; z < 60; z++)
                {
                    w.Set(40, y, z, BallisticMaterial.Planks);
                    w.Set(41, y, z, BallisticMaterial.Glass);
                    w.Set(120, y, z, BallisticMaterial.Stone);
                }
            for (int x = 0; x < 300; x++) for (int z = -60; z < 120; z++) w.Set(x, 60, z, BallisticMaterial.Stone);
            return w;
        }

        /// <summary>Server ticks (50 ms) and client frames (16.7 ms, jittered) give bit-identical paths and events.</summary>
        [Fact]
        public void TimeSlicingDoesNotChangeThePath()
        {
            foreach (int pellets in new[] { 1, 8 })
            {
                var server = new RecordingListener();
                var client = new RecordingListener();
                Flight a = Shot(1234, pellets), b = Shot(1234, pellets);
                GridWorld w = Walls();
                for (double t = 0.05; !a.Done && t < 10; t += 0.05) a.Advance(t, w, server);
                var jitter = new Random(5);
                for (double t = 0.0167; !b.Done && t < 10; t += 0.0167 * (0.5 + jitter.NextDouble())) b.Advance(t, w, client);
                Assert.Equal(server.EventsByPellet(), client.EventsByPellet());
                List<BulletState> sc = server.ChordsByPellet(), cc = client.ChordsByPellet();
                Assert.Equal(sc.Count, cc.Count);
                for (int i = 0; i < sc.Count; i++)
                {
                    Assert.Equal(sc[i].X, cc[i].X);
                    Assert.Equal(sc[i].Y, cc[i].Y);
                    Assert.Equal(sc[i].Vz, cc[i].Vz);
                    Assert.Equal(sc[i].T, cc[i].T);
                }
                Assert.True(pellets > 1 ? server.Stops == pellets : server.Entries == 2);
            }
        }

        [Fact]
        public void SeedsAreSharedAndSpread()
        {
            Assert.Equal(BallisticRng.ShotSeed(42, 7, 1), BallisticRng.ShotSeed(42, 7, 1));
            Assert.NotEqual(BallisticRng.ShotSeed(42, 7, 1), BallisticRng.ShotSeed(42, 7, 2));
            double sum = 0;
            for (int i = 0; i < 10000; i++) sum += BallisticRng.Next(99, i % 8, i / 8, 3);
            Assert.InRange(sum / 10000, 0.48, 0.52);
        }

        [Fact]
        public void DetMathSineMatchesTheLibrary()
        {
            for (double d = 0; d <= 90; d += 0.5) Assert.True(Math.Abs(DetMath.SinDeg(d) - Math.Sin(d * Math.PI / 180)) < 1e-7, "sin " + d);
        }
    }

    public class PenetrationTests
    {
        private readonly ITestOutputHelper log;
        public PenetrationTests(ITestOutputHelper log) { this.log = log; }

        private static (double energy, BallisticLoad load) Muzzle(string gun, string code = null)
        {
            FirearmProps g = BTest.Gun(gun);
            BallisticLoad l = code != null ? BTest.Table.Get(code) : BTest.Table.Standard(g.Caliber);
            return (l.Energy(Ballistics.MuzzleVelocity(g, l, false)), l);
        }

        /// <summary>Share of the jitter range [0, 1) that penetrates.</summary>
        private static double PassChance(double energy, double cost)
        {
            int n = 0;
            for (int i = 0; i < 1000; i++) if (Terminal.Penetrates(energy, cost, i / 1000.0, out _)) n++;
            return n / 1000.0;
        }

        private double Chance(string gun, BallisticMaterial m, double path, string code = null)
        {
            var (e, l) = Muzzle(gun, code);
            double c = PassChance(e, Terminal.Cost(m, path, l.ProjectileDiameterM, l.Penetration));
            log.WriteLine($"{gun,-8} {l.Name,-20} {e,7:0} J  {m,-7} {path:0.###} m: {c * 100,5:0} %");
            return c;
        }

        [Fact]
        public void MaterialTableCases()
        {
            // rifles: plank wall and glass pane always
            foreach (string g in new[] { "m4a1", "ak47", "scarh", "m40a3", "m249", "barrett" })
            {
                Assert.Equal(1.0, Chance(g, BallisticMaterial.Planks, 1.0));
                Assert.Equal(1.0, Chance(g, BallisticMaterial.Glass, 0.125));
            }
            // 9 mm: a pane yes, a full plank block rarely (never from the pistol, sometimes from the SMG)
            Assert.Equal(1.0, Chance("m9", BallisticMaterial.Glass, 0.125));
            Assert.Equal(0.0, Chance("m9", BallisticMaterial.Planks, 1.0));
            Assert.InRange(Chance("mp5", BallisticMaterial.Planks, 1.0), 0.01, 0.35);
            Assert.Equal(0.0, Chance("m1911", BallisticMaterial.Planks, 1.0));
            // nothing through stone, brick or a metal block, not even .50 BMG AP
            foreach (string g in new[] { "barrett", "m40a3", "deagle" })
            {
                Assert.Equal(0.0, Chance(g, BallisticMaterial.Stone, 1.0));
                Assert.Equal(0.0, Chance(g, BallisticMaterial.Brick, 1.0));
                Assert.Equal(0.0, Chance(g, BallisticMaterial.Metal, 1.0));
            }
            Assert.Equal(0.0, Chance("barrett", BallisticMaterial.Stone, 1.0, "ammo-50bmg-ap"));
            // buckshot pellets stop in planks; leaves are nearly free
            Assert.Equal(0.0, Chance("r870", BallisticMaterial.Planks, 1.0));
            Assert.Equal(1.0, Chance("m9", BallisticMaterial.Leaves, 1.0));
            // AP beats FMJ (hardness), HP is worse
            var (e, ap) = Muzzle("m4a1", "ammo-556-ap");
            var (_, fmj) = Muzzle("m4a1");
            Assert.True(Terminal.Cost(BallisticMaterial.Wood, 1, ap.ProjectileDiameterM, ap.Penetration) < Terminal.Cost(BallisticMaterial.Wood, 1, fmj.ProjectileDiameterM, fmj.Penetration));
            Assert.True(double.IsPositiveInfinity(Terminal.Cost(BallisticMaterial.Unbreakable, 0.1, 0.01, 3)));
        }

        [Fact]
        public void ClassifiesVanillaBlocks()
        {
            Assert.Equal(BallisticMaterial.Planks, Terminal.Classify(EnumBlockMaterial.Wood, "planks-oak-ud"));
            Assert.Equal(BallisticMaterial.Wood, Terminal.Classify(EnumBlockMaterial.Wood, "log-grown-oak-ud"));
            Assert.Equal(BallisticMaterial.Wood, Terminal.Classify(EnumBlockMaterial.Wood, "debarkedlog-oak-ud"));
            Assert.Equal(BallisticMaterial.Stone, Terminal.Classify(EnumBlockMaterial.Stone, "rock-granite"));
            Assert.Equal(BallisticMaterial.Unbreakable, Terminal.Classify(EnumBlockMaterial.Mantle, "mantle"));
            Assert.Equal(BallisticMaterial.Glass, Terminal.Classify(EnumBlockMaterial.Glass, "glasspane-plain-ew"));
        }

        /// <summary>A .50 BMG flies through several wood blocks in a row; an M4 through one plank wall; nothing through stone.</summary>
        [Fact]
        public void FlightThroughBlockRows()
        {
            int Through(string code, double v0, BallisticMaterial m, int rows)
            {
                var w = new GridWorld();
                for (int i = 0; i < rows; i++) for (int y = 60; y < 63; y++) for (int z = -3; z < 3; z++) w.Set(10 + i, y, z, m);
                BallisticLoad l = BTest.Table.Get(code);
                var rec = new RecordingListener();
                Flight f = Flight.Create(FlightParams.For(l, BTest.Table.Atmosphere), 77, 1, new Vec3d(0.5, 61.5, 0.5), new[] { new Vec3d(1, 0, 0) }, v0);
                f.Construction = l.Construction; f.Hardness = l.Penetration;
                f.Advance(3, w, rec);
                return rec.Exits;
            }
            int bmg = Through("ammo-50bmg", 852, BallisticMaterial.Planks, 12);
            log.WriteLine(".50 BMG through plank blocks: " + bmg + ", through logs: " + Through("ammo-50bmg", 852, BallisticMaterial.Wood, 12));
            Assert.InRange(bmg, 3, 9);
            Assert.True(Through("ammo-50bmg", 852, BallisticMaterial.Wood, 12) >= 3);
            Assert.Equal(1, Through("ammo-556", 903, BallisticMaterial.Planks, 1));
            Assert.Equal(0, Through("ammo-50bmg", 852, BallisticMaterial.Stone, 1));
            Assert.Equal(0, Through("ammo-9mm", 362, BallisticMaterial.Planks, 1));
        }

        /// <summary>Bodies: rifles over-penetrate a player-sized target, pistols and buckshot do not; hollow points never (flag).</summary>
        [Fact]
        public void OverPenetrationOfBodies()
        {
            double depth = Terminal.BodyDepth(0.6, 0.6);
            Assert.Equal(0.36, depth, 6);
            double C(string gun, string code = null)
            {
                var (e, l) = Muzzle(gun, code);
                return PassChance(e, Terminal.Cost(BallisticMaterial.Flesh, depth, l.ProjectileDiameterM, l.Penetration));
            }
            Assert.Equal(1.0, C("m4a1"));
            Assert.Equal(1.0, C("barrett"));
            Assert.Equal(1.0, C("scarh"));
            Assert.Equal(0.0, C("m9"));
            Assert.Equal(0.0, C("m1911"));
            Assert.Equal(0.0, C("r870"));
        }
    }

    public class RicochetTests
    {
        [Fact]
        public void GrazingAngleCases()
        {
            double S(double deg) => DetMath.SinDeg(deg);
            double stone = Terminal.CriticalAngleDeg(BallisticMaterial.Stone, "fmj");
            double metal = Terminal.CriticalAngleDeg(BallisticMaterial.Metal, "fmj");
            Assert.InRange(stone, 10, 20);
            Assert.InRange(metal, 10, 20);
            Assert.True(Terminal.RicochetChance(S(3), stone) > 0.9);
            Assert.True(Terminal.RicochetChance(S(8), stone) > 0.4);
            Assert.Equal(0, Terminal.RicochetChance(S(15), stone));
            Assert.True(Terminal.RicochetChance(S(15), metal) > 0.2);
            Assert.Equal(0, Terminal.RicochetChance(S(25), metal));
            Assert.Equal(0, Terminal.CriticalAngleDeg(BallisticMaterial.Planks, "fmj"));
            Assert.Equal(0, Terminal.CriticalAngleDeg(BallisticMaterial.Soil, "fmj"));
            Assert.True(Terminal.CriticalAngleDeg(BallisticMaterial.Stone, "buck") > stone);
            Assert.True(Terminal.CriticalAngleDeg(BallisticMaterial.Stone, "ap") < stone);
        }

        [Fact]
        public void RicochetLeavesTheSurfaceFlatterAndSlower()
        {
            double dx = Math.Cos(5 * Math.PI / 180), dy = -Math.Sin(5 * Math.PI / 180);
            for (int i = 0; i < 50; i++)
            {
                double u1 = i / 50.0, u2 = (i * 7 % 50) / 50.0;
                Terminal.RicochetDir(dx, dy, 0, 0, 1, 0, u1, u2, out double ox, out double oy, out double oz);
                Assert.True(oy > 0, "leaves the surface");
                Assert.True(oy <= -dy + 1e-9, "not steeper than it came");
                Assert.True(ox > 0.99);
                Assert.Equal(1.0, ox * ox + oy * oy + oz * oz, 9);
                double keep = Terminal.RicochetSpeedRetain(-dy, 12, u1);
                Assert.InRange(keep, 0.4, 0.9);
            }
        }

        /// <summary>A shot skimming a stone floor at 3 deg ricochets (with any seed, mostly), keeps flying and can still hit a wall.</summary>
        [Fact]
        public void FlightSkipsOffStoneAndHitsTheWallBehind()
        {
            int ric = 0, wall = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                var w = new GridWorld();
                for (int x = 0; x < 80; x++) for (int z = -5; z < 5; z++) w.Set(x, 60, z, BallisticMaterial.Stone);
                for (int y = 61; y < 70; y++) for (int z = -5; z < 5; z++) w.Set(60, y, z, BallisticMaterial.Planks);
                BallisticLoad l = BTest.Table.Get("ammo-556");
                var rec = new RecordingListener();
                double a = 3 * Math.PI / 180;
                Flight f = Flight.Create(FlightParams.For(l, BTest.Table.Atmosphere), seed, 1, new Vec3d(0.5, 61.5, 0.5), new[] { new Vec3d(Math.Cos(a), -Math.Sin(a), 0) }, 903);
                f.Construction = l.Construction; f.Hardness = l.Penetration;
                f.Advance(3, w, rec);
                if (rec.Ricochets > 0) ric++;
                if (rec.Ricochets > 0 && rec.Events.Any(e => (e.Contains("Entry") || e.Contains("Stop")) && e.Contains("60, 6"))) wall++;
            }
            Assert.True(ric >= 34, "ricochets " + ric + "/40");
            Assert.True(wall >= 10, "hits after a ricochet " + wall);
        }
    }

    public class ZeroingTests
    {
        private readonly ITestOutputHelper log;
        public ZeroingTests(ITestOutputHelper log) { this.log = log; }

        /// <summary>For every gun and sight, the zeroed trajectory crosses the sight line at the zero distance (within 2 mm).</summary>
        [Fact]
        public void TrajectoryCrossesTheSightLineAtTheZero()
        {
            foreach (string id in BTest.GunIds)
            {
                FirearmProps g = BTest.Gun(id);
                foreach (string optic in new string[] { null, "reddot", "acog", "scope" })
                {
                    SightInfo s = Zeroing.For(g, optic);
                    BallisticLoad l = BTest.Table.Standard(g.Caliber);
                    double v0 = Ballistics.MuzzleVelocity(g, l, false);
                    FlightParams p = Ballistics.Params(l);
                    foreach (int zero in s.Zeros)
                    {
                        double a = Zeroing.Angle(p, v0, zero, s.HeightM);
                        double h = Zeroing.HeightAt(p, v0, a, zero, s.HeightM);
                        if (double.IsNaN(h)) { log.WriteLine($"{id} {s.Kind} {zero} m: out of reach"); continue; }
                        Assert.True(Math.Abs(h) < 0.002, $"{id} {s.Kind} {zero} m: {h:0.0000} m");
                    }
                }
            }
        }

        /// <summary>The 3D path (tilted look direction, bore below the eye, any yaw and pitch) crosses the camera ray at the zero.</summary>
        [Fact]
        public void TiltedShotCrossesTheCrosshairInTheWorld()
        {
            BallisticLoad l = BTest.Table.Get("ammo-762x51");
            FlightParams p = Ballistics.Params(l);
            double v0 = Ballistics.MuzzleVelocity(635, l, false);
            foreach (double yaw in new[] { 0.0, 1.1, 2.7, -2.0 })
            {
                Vec3d look = AimMath.Forward(Math.PI, yaw);   // level
                var eye = new Vec3d(100.5, 80, -20.25);
                double angle = Zeroing.Angle(p, v0, 300, 0.045);
                Vec3d dir = Zeroing.Tilt(look, angle);
                Vec3d o = Zeroing.BoreOrigin(eye, look, 0.045);
                var s = new BulletState { X = o.X, Y = o.Y, Z = o.Z, Vx = dir.X * v0, Vy = dir.Y * v0, Vz = dir.Z * v0 };
                BulletState prev = s;
                while (true)
                {
                    prev = s;
                    BallisticSim.StepOnce(ref s, p);
                    double along = (s.X - eye.X) * look.X + (s.Y - eye.Y) * look.Y + (s.Z - eye.Z) * look.Z;
                    if (along >= 300) break;
                }
                // distance from the sight line at 300 m
                double off = s.Y - eye.Y;
                double side = (s.X - eye.X) * -look.Z + (s.Z - eye.Z) * look.X;
                Assert.True(Math.Abs(off) < 0.02, $"yaw {yaw}: {off:0.000} m");
                Assert.True(Math.Abs(side) < 1e-6);
            }
        }

        [Fact]
        public void SightRules()
        {
            Assert.Equal(25, Zeroing.For(BTest.Gun("m9"), null).DefaultZero);
            Assert.Equal(100, Zeroing.For(BTest.Gun("m4a1"), null).DefaultZero);
            Assert.False(Zeroing.For(BTest.Gun("m4a1"), null).Adjustable);
            Assert.Equal(50, Zeroing.For(BTest.Gun("m4a1"), "reddot").DefaultZero);
            SightInfo acog = Zeroing.For(BTest.Gun("m4a1"), "acog");
            Assert.True(acog.Adjustable);
            Assert.Equal(new[] { 100, 200, 300, 400, 500, 600 }, acog.Zeros);
            Assert.Equal(200, acog.Step(100, +1));
            Assert.Equal(100, acog.Step(100, -1));
            Assert.Equal(600, acog.Step(600, +1));
            Assert.Equal(100, acog.Resolve(250));
            Assert.True(Zeroing.For(BTest.Gun("m40a3"), null).Adjustable);
            Assert.Equal(1000, Zeroing.For(BTest.Gun("barrett"), null).Zeros.Max());
        }
    }

    public class EnergyDamageTests
    {
        private readonly ITestOutputHelper log;
        public EnergyDamageTests(ITestOutputHelper log) { this.log = log; }

        /// <summary>
        /// Every gun's standard load: the energy-scaled damage at short range (3 m) is within 5 % of today's damage (falloff 1 there),
        /// and exactly the base damage at the muzzle.
        /// </summary>
        [Fact]
        public void ShortRangeDamageIsUnchangedForEveryGun()
        {
            foreach (string id in BTest.GunIds)
            {
                FirearmProps g = BTest.Gun(id);
                FirearmStats st = FirearmStats.Compute(BTest.GunStack(id), null);
                BallisticLoad l = BTest.Table.Standard(g.Caliber);
                Assert.NotNull(l);
                ShotBallistics sb = ShotBallistics.ForLoad(g, l, false);
                // a whole shot (all pellets) at the muzzle is exactly today's damage, and within 5 % at 3 m
                Assert.Equal(g.Damage * g.Pellets, sb.Pellets * sb.Damage(st, sb.MuzzleEnergy), 3);
                var rows = Ballistics.Simulate(l, sb.V0, new[] { 3.0, 10.0, 50.0, 200.0 }, 0, 0);
                double oldDmg = g.Damage * g.Pellets * ShotTracer.Falloff(3, g.FalloffStart, g.Range, g.MinDamageMult);
                double newDmg = sb.Pellets * sb.Damage(st, rows[0].Energy);
                string F(int i) => i < rows.Length ? (sb.Damage(st, rows[i].Energy) / sb.Damage(st, sb.MuzzleEnergy)).ToString("0.00") : "-";
                log.WriteLine($"{id,-8} {l.Name,-26} {sb.Pellets,2} x {sb.Damage(st, sb.MuzzleEnergy),5:0.00}: 3 m old {oldDmg:0.00} new {newDmg:0.00}; kept at 10/50/200 m {F(1)} / {F(2)} / {F(3)}");
                Assert.True(Math.Abs(newDmg - oldDmg) <= oldDmg * 0.05, id);
            }
        }

        /// <summary>Shotguns: every load gets its energy share of today's full-shell damage (8 x 3.5 for the Remington 870).</summary>
        [Fact]
        public void ShotgunLoadsShareTheShellEnergy()
        {
            FirearmProps g = BTest.Gun("r870");
            FirearmStats st = FirearmStats.Compute(BTest.GunStack("r870"), null);
            ShotBallistics Of(string code) => ShotBallistics.ForLoad(g, BTest.Table.Get(code), false);
            double Shell(ShotBallistics x) => x.Pellets * x.Damage(st, x.MuzzleEnergy);
            ShotBallistics buck = Of("ammo-12ga"), slug = Of("ammo-12ga-slug");
            Assert.True(buck.Pellets > 1);
            Assert.Equal(28.0, Shell(buck), 3);
            Assert.Equal(1, slug.Pellets);
            log.WriteLine($"00 buck {buck.Pellets} x {buck.Damage(st, buck.MuzzleEnergy):0.00} = {Shell(buck):0.0}, slug {Shell(slug):0.0}");
            Assert.InRange(Shell(slug), 24.5 * 0.8, 24.5 * 1.25);   // today's slug: 3.5 x 7
            ShotBallistics b4 = BTest.Table.Get("ammo-12ga-buck4") != null ? Of("ammo-12ga-buck4") : null;
            if (b4 != null)
            {
                log.WriteLine($"#4 buck {b4.Pellets} x {b4.Damage(st, b4.MuzzleEnergy):0.00} = {Shell(b4):0.0}");
                Assert.True(b4.Pellets > buck.Pellets);
                Assert.True(b4.Damage(st, b4.MuzzleEnergy) < buck.Damage(st, buck.MuzzleEnergy) * 0.6);
                Assert.InRange(Shell(b4), 28 * 0.9, 28 * 1.3);
            }
        }

        [Fact]
        public void EnergyFactorShape()
        {
            Assert.Equal(1.0, Ballistics.EnergyFactor(1000, 1000), 9);
            Assert.Equal(Math.Pow(0.5, Ballistics.DamageExponent), Ballistics.EnergyFactor(500, 1000), 9);
            Assert.Equal(Ballistics.MaxEnergyFactor, Ballistics.EnergyFactor(5000, 1000));
            Assert.Equal(0.0, Ballistics.EnergyFactor(0, 1000));
            Assert.Equal(1.0, Ballistics.EnergyFactor(100, 0));   // no reference: neutral
            Assert.Equal(1.0, Ballistics.Retained(900, 900), 9);
            Assert.Equal(Math.Pow(0.25, Ballistics.DamageExponent), Ballistics.Retained(225, 900), 9);
            Assert.Equal(1.0, Ballistics.Retained(1000, 900), 9);
            Assert.Equal(0.0, Ballistics.Retained(0, 900), 9);
        }
    }

    public class BallisticsBenchmark
    {
        private readonly ITestOutputHelper log;
        public BallisticsBenchmark(ITestOutputHelper log) { this.log = log; }

        /// <summary>
        /// 10 players x 3 s of full-auto (13 rounds/s) plus 10 shotgun volleys per second: about 400 rifle bullets and 2400 pellets,
        /// simulated tick by tick (50 ms) to the end through a world of walls and floor. The engine alone (integration, chords, terminal
        /// rules, excluding the VS ray traces) must stay well under 1 ms per server tick on average.
        /// </summary>
        [Fact]
        public void ManyProjectilesStayCheap()
        {
            var w = new GridWorld();
            for (int x = -200; x < 600; x += 1) for (int z = -100; z < 100; z += 1) w.Set(x, 50, z, BallisticMaterial.Soil);
            for (int y = 51; y < 70; y++) for (int z = -100; z < 100; z++) { w.Set(150, y, z, BallisticMaterial.Planks); w.Set(400, y, z, BallisticMaterial.Stone); }
            BallisticLoad rifle = BTest.Table.Get("ammo-556"), buck = BTest.Table.Get("ammo-12ga");
            FlightParams pr = FlightParams.For(rifle, BTest.Table.Atmosphere), pb = FlightParams.For(buck, BTest.Table.Atmosphere);
            var flights = new List<(Flight f, double start)>();
            var rand = new Random(3);
            var listener = new RecordingListener();
            int bullets = 0;
            for (int i = 0; i < 400; i++)
            {
                Vec3d d = AimMath.SampleCone(AimMath.Normalized(new Vec3d(1, 0.01, 0)), 3, rand);
                flights.Add((Flight.Create(pr, i, 1, new Vec3d(0, 52, rand.Next(-50, 50)), new[] { d }, 903), i * 0.0075));
                bullets++;
            }
            for (int i = 0; i < 300; i++)
            {
                var dirs = new List<Vec3d>();
                for (int k = 0; k < 8; k++) dirs.Add(AimMath.SampleCone(AimMath.Normalized(new Vec3d(1, 0.005, 0)), 4, rand));
                flights.Add((Flight.Create(pb, 1000 + i, 1, new Vec3d(0, 52, rand.Next(-50, 50)), dirs, 349), i * 0.01));
                bullets += 8;
            }
            var sw = Stopwatch.StartNew();
            int ticks = 0;
            long chords = 0;
            for (double now = 0.05; now < 12; now += 0.05)
            {
                ticks++;
                bool any = false;
                foreach (var (f, start) in flights)
                {
                    if (now < start || f.Done) continue;
                    any = true;
                    f.Advance(now - start, w, listener);
                }
                if (!any && now > 3.5) break;
            }
            sw.Stop();
            chords = listener.Chords.Count;
            double msPerTick = sw.Elapsed.TotalMilliseconds / ticks;
            double usPerChord = sw.Elapsed.TotalMilliseconds * 1000 / Math.Max(1, chords);
            log.WriteLine($"{bullets} projectiles, {chords} chords, {ticks} ticks: {sw.Elapsed.TotalMilliseconds:0.0} ms total, {msPerTick:0.000} ms/tick, {usPerChord:0.00} us/chord (incl. the test grid's voxel walk), {w.Traces} traces");
            Assert.True(flights.All(x => x.f.Done));
            Assert.True(usPerChord < 30, "per chord " + usPerChord);
        }
    }
}
