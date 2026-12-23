using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Ballistics
{
    public enum FlightHitKind : byte { None = 0, Block = 1, Entity = 2 }

    /// <summary>Why a pellet stopped.</summary>
    public enum FlightEnd : byte
    {
        Flying = 0,
        /// <summary>Stopped in a block (no penetration, no ricochet).</summary>
        Block = 1,
        /// <summary>Stopped in a body.</summary>
        Entity = 2,
        /// <summary>Too slow / too little energy.</summary>
        Spent = 3,
        /// <summary>Distance or time cap.</summary>
        Range = 4,
        /// <summary>Flew into an unloaded chunk or out of the world.</summary>
        Unloaded = 5,
    }

    /// <summary>What a pellet does at a block contact.</summary>
    public enum BlockEventKind : byte
    {
        Stop = 0,
        /// <summary>Entry of a penetration (an exit follows).</summary>
        Entry = 1,
        Ricochet = 2,
    }

    /// <summary>Nearest contact on one chord (filled by <see cref="IFlightWorld.Trace"/>).</summary>
    public sealed class FlightHit
    {
        public FlightHitKind Kind;
        /// <summary>Distance from the chord start to the contact.</summary>
        public double Dist;
        public Vec3d Point = new Vec3d();

        // --- block
        public BlockPos Pos;
        public BlockFacing Face;
        public BallisticMaterial Material;
        public string BlockCode;
        public BlockSelection BlockSel;
        /// <summary>Path length through the block's collision boxes along the chord direction (m).</summary>
        public double PathLen;
        /// <summary>Where the bullet leaves the collision boxes, and through which face.</summary>
        public Vec3d Exit;
        public BlockFacing ExitFace;
        /// <summary>Where the bullet leaves the block's cell (the next trace starts just past it).</summary>
        public Vec3d CellExit;

        // --- entity
        public EntitySelection Entity;
        /// <summary>Path through the body (m), see <see cref="Terminal.BodyDepth"/>.</summary>
        public double Thickness;

        /// <summary>Breakable glass blocks the chord crossed before the contact (or along the whole chord when clear).</summary>
        public List<BlockPos> Glass;
        /// <summary>v06r-gorebal BAL-2: distance from the chord start to the farthest pane in <see cref="Glass"/> (the energy test happens there).</summary>
        public double GlassDist;

        public void Reset()
        {
            Kind = FlightHitKind.None;
            Dist = 0;
            Pos = null; Face = null; BlockSel = null; BlockCode = null; Material = BallisticMaterial.None;
            PathLen = 0; Exit = null; ExitFace = null; CellExit = null;
            Entity = null; Thickness = 0;
            Glass = null; GlassDist = 0;
        }
    }

    /// <summary>World queries of a flight (server: authoritative world; client: the local copy). Implemented by <see cref="VsFlightWorld"/>.</summary>
    public interface IFlightWorld
    {
        /// <summary>
        /// Called before a run of chords of one pellet: entity candidates for the straight segment from -> to (keep them per pellet, in
        /// <see cref="FlightPellet.Candidates"/>). Called again whenever the pellet flies past the prepared stretch or touches something.
        /// </summary>
        void Prepare(FlightPellet p, Vec3d from, Vec3d to);
        /// <summary>
        /// review-2026-12 (perf): called by <see cref="Flight.Advance"/> before it steps the pellets, when two or more of them will
        /// <see cref="Prepare"/> on their first chord: <paramref name="segs"/>[0 .. count) are exactly the stretches they will pass. A world may make
        /// one lookup for all of them and answer this advance's Prepare calls from it (each pellet must still get exactly its own candidates).
        /// <see cref="EndBatch"/> follows when the advance is over. Default: nothing (every Prepare looks up on its own).
        /// </summary>
        void PrepareBatch(FlightSegment[] segs, int count) { }
        /// <summary>The advance that <see cref="PrepareBatch"/> was for is over: drop the shared lookup (the world moves on).</summary>
        void EndBatch() { }
        /// <summary>Nearest block or entity on [a, a + dir * len] (entities in p.HitEntities are skipped). False when clear.</summary>
        bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit);
        bool IsLoaded(double x, double y, double z);
    }

    /// <summary>Flight events, in time order per pellet. The server applies damage / gore; clients draw.</summary>
    public interface IFlightListener
    {
        /// <summary>The pellet moved from a to b (straight chord; also the part of a chord up to a contact).</summary>
        void OnChord(Flight f, FlightPellet p, in BulletState a, in BulletState b);
        /// <summary>Breakable glass crossed on the last chord.</summary>
        void OnGlass(Flight f, FlightPellet p, List<BlockPos> glass, in BulletState at);
        /// <summary>Struck a body. <paramref name="passes"/>: it over-penetrates and flies on.</summary>
        void OnEntity(Flight f, FlightPellet p, FlightHit hit, in BulletState at, double energy, bool passes);
        void OnBlock(Flight f, FlightPellet p, FlightHit hit, in BulletState at, BlockEventKind kind);
        /// <summary>Left a block it penetrated (exit hole).</summary>
        void OnExit(Flight f, FlightPellet p, FlightHit hit, in BulletState at);
        void OnEnd(Flight f, FlightPellet p, FlightEnd why);
    }

    /// <summary>One projectile of a flight (a shotgun shot has one per pellet).</summary>
    public sealed class FlightPellet
    {
        public int Index;
        public BulletState S;
        public bool Alive = true;
        public FlightEnd End;
        /// <summary>Contacts so far (seeds the random numbers of the next one).</summary>
        public int Events;
        public int Ricochets, Penetrations, EntityHits;
        public readonly HashSet<long> HitEntities = new HashSet<long>();
        /// <summary>Entity candidates are gathered again before the next chord (after a contact; see also <see cref="PreparedUntil"/>).</summary>
        public bool NeedPrepare = true;
        /// <summary>Flight time up to which the last <see cref="IFlightWorld.Prepare"/> covers this pellet's path; a chord that ends later prepares again.</summary>
        public double PreparedUntil;
        /// <summary>The world's entity candidates for this pellet (VsFlightWorld: an Entity[]). Per pellet: each pellet gets exactly its own set (review-2026-12: pellets that see the same bodies may be handed the same read-only array; never write into it).</summary>
        public object Candidates;
        /// <summary>review-2026-12: the world's reusable array for this pellet's <see cref="Candidates"/> (VsFlightWorld: narrowed from a shot's shared lookup).</summary>
        public object CandidateScratch;
        /// <summary>Free use by the server / client (gore index, visual path ...).</summary>
        public object Tag;
        public Vec3d Pos => new Vec3d(S.X, S.Y, S.Z);
    }

    /// <summary>
    /// The shared flight engine: point-mass integration (<see cref="BallisticSim"/>) in fixed chords, collision per chord through
    /// <see cref="IFlightWorld"/>, then energy-based penetration, over-penetration and ricochets (<see cref="Terminal"/>). Same code and
    /// inputs on server and client = same path; the world (entity positions, broken glass) is the only thing that can differ, and
    /// the server's result wins (see the client reconciliation).
    /// </summary>
    public sealed class Flight
    {
        public const double MaxDistance = 1500;
        public const double MaxTime = 8;
        public const double MinSpeed = 45;
        public const double MinEnergy = 3;
        /// <summary>
        /// v06r-gorebal (birdshot clarity): a representative birdshot pellet (24 simulated for 394 real) is dropped below this energy (J), which the
        /// pellet reaches at about 80 m (shotguns of 470-710 mm barrels, #7.5 at 1200 fps). Past it a pellet can do only about 0.05 HP even to the
        /// smallest game (damage table in docs/reports/v06r-gorebal.md), which the shot feedback treats as no hit, so simulating it only costs CPU.
        /// </summary>
        public const double RepresentativePelletMinEnergy = 8;
        public const int MaxEvents = 32;
        /// <summary>
        /// Longest flight time (s) one entity candidate lookup covers. Long advances (a server stall, the MaxActive flush) prepare again
        /// every span instead of querying a radius of kilometres; normally every tick / frame prepares its own short stretch.
        /// </summary>
        public const double MaxPrepareSpan = 0.25;
        /// <summary>Dev harness only: one line per contact (null = off).</summary>
        public static System.Action<string> DebugLog;

        public int Seed;
        public long ShooterId;
        public FlightParams Params;
        /// <summary>Hardness factor of the load (loads.json "penetration").</summary>
        public double Hardness = 1;
        public string Construction = "fmj";
        /// <summary>Energy (J) under which a pellet ends as Spent (<see cref="MinEnergy"/>, higher for birdshot: <see cref="RepresentativePelletMinEnergy"/>).</summary>
        public double MinEnergyJ = MinEnergy;
        /// <summary>Over-penetration of bodies allowed (false for hollow points: the ammo's penetrates:false flag).</summary>
        public bool CanOverPenetrate = true;
        public FlightPellet[] Pellets;
        /// <summary>Free use by the owner.</summary>
        public object Tag;

        public bool Done
        {
            get
            {
                foreach (FlightPellet p in Pellets) if (p.Alive) return false;
                return true;
            }
        }

        private readonly FlightHit hit = new FlightHit();

        /// <summary>A flight from <paramref name="origin"/>, one pellet per unit direction, all at <paramref name="v0"/>.</summary>
        public static Flight Create(FlightParams prm, int seed, long shooterId, Vec3d origin, IList<Vec3d> dirs, double v0)
        {
            var f = new Flight { Params = prm, Seed = seed, ShooterId = shooterId, Pellets = new FlightPellet[dirs.Count] };
            for (int i = 0; i < dirs.Count; i++)
            {
                Vec3d d = dirs[i];
                f.Pellets[i] = new FlightPellet
                {
                    Index = i,
                    S = new BulletState { X = origin.X, Y = origin.Y, Z = origin.Z, Vx = d.X * v0, Vy = d.Y * v0, Vz = d.Z * v0 },
                };
            }
            return f;
        }

        private double U(FlightPellet p, int channel) => BallisticRng.Next(Seed, p.Index, p.Events, channel);

        /// <summary>Advances every live pellet chord by chord while its flight time is below <paramref name="untilT"/>.</summary>
        public void Advance(double untilT, IFlightWorld world, IFlightListener listener)
        {
            // review-2026-12 (perf): the stretches the pellets prepare on their first chord go to the world at once, so a shotgun shot makes one
            // entity lookup per advance (server tick / client frame) instead of one per pellet (birdshot: 24)
            int batched = CollectBatch(untilT);
            if (batched >= 2) world.PrepareBatch(batch, batched);
            try
            {
                foreach (FlightPellet p in Pellets)
                {
                    while (p.Alive && p.S.T < untilT) Chord(p, untilT, world, listener);
                }
            }
            finally
            {
                if (batched >= 2) world.EndBatch();
            }
        }

        private FlightSegment[] batch;
        private readonly Vec3d prepFrom = new Vec3d(), prepTo = new Vec3d();

        /// <summary>The prepare segments of the live pellets whose first chord before <paramref name="untilT"/> prepares (exactly what <see cref="Chord"/> will pass).</summary>
        private int CollectBatch(double untilT)
        {
            if (Pellets.Length < 2) return 0;
            int n = 0;
            foreach (FlightPellet p in Pellets)
            {
                if (!p.Alive || !(p.S.T < untilT) || !NeedsPrepare(p, p.S)) continue;
                batch ??= new FlightSegment[Pellets.Length];
                BulletState a = p.S;
                double span = PrepareSpan(a, untilT);
                batch[n++] = new FlightSegment { X0 = a.X, Y0 = a.Y, Z0 = a.Z, X1 = a.X + a.Vx * span, Y1 = a.Y + a.Vy * span, Z1 = a.Z + a.Vz * span };
            }
            return n;
        }

        private static bool NeedsPrepare(FlightPellet p, in BulletState a) => p.NeedPrepare || a.T + BallisticSim.ChordTime > p.PreparedUntil;

        /// <summary>Flight time one prepare covers from state <paramref name="a"/>: up to untilT plus one chord, at most <see cref="MaxPrepareSpan"/> plus one chord.</summary>
        private static double PrepareSpan(in BulletState a, double untilT) => Math.Min(Math.Max(untilT - a.T, 0), MaxPrepareSpan) + BallisticSim.ChordTime;

        private void Chord(FlightPellet p, double untilT, IFlightWorld world, IFlightListener l)
        {
            BulletState a = p.S, b = a;
            for (int k = 0; k < BallisticSim.ChordSteps; k++) BallisticSim.StepOnce(ref b, Params);

            if (NeedsPrepare(p, a))
            {
                // one candidate lookup for what this pellet can reach before untilT plus one chord (at most MaxPrepareSpan): straight-line
                // estimate. v0.500 fix: this used to run only on the first chord and after a contact, so in open air the candidates of the
                // first 46 ms (20-45 m) were all a bullet ever had, and every body further away was flown through.
                double span = PrepareSpan(a, untilT);
                prepFrom.Set(a.X, a.Y, a.Z);   // review-2026-12: reused (the worlds read them during the call only)
                prepTo.Set(a.X + a.Vx * span, a.Y + a.Vy * span, a.Z + a.Vz * span);
                world.Prepare(p, prepFrom, prepTo);
                p.NeedPrepare = false;
                p.PreparedUntil = a.T + span;
            }

            double sx = b.X - a.X, sy = b.Y - a.Y, sz = b.Z - a.Z;
            double len = Math.Sqrt(sx * sx + sy * sy + sz * sz);
            if (len < 1e-9) { Finish(p, FlightEnd.Spent, l); return; }
            var dir = new Vec3d(sx / len, sy / len, sz / len);
            var start = new Vec3d(a.X, a.Y, a.Z);

            hit.Reset();
            bool any = world.Trace(p, start, dir, len, hit);

            if (hit.Glass != null && hit.Glass.Count > 0)
            {
                // v06r-gorebal BAL-2 ("glass behaviour"): the energy test and a stop happen AT the pane (not at the contact or the chord end),
                // and a round that cannot get through leaves the pane intact (OnGlass is only reported for a pane the round passed)
                double reach = any ? Math.Min(hit.Dist, len) : len;
                double gd = hit.GlassDist > 0 ? Math.Min(hit.GlassDist, reach) : reach;
                BulletState g = Lerp(a, b, gd / len, start, dir, gd);
                double e = Params.Energy(g.Speed);
                double cost = Terminal.Cost(BallisticMaterial.Glass, 0.1 * hit.Glass.Count, Params.DiameterM, Hardness);
                if (!(e > cost))
                {
                    p.S = g;
                    l.OnChord(this, p, a, g);
                    Finish(p, FlightEnd.Spent, l);
                    return;
                }
                l.OnGlass(this, p, hit.Glass, g);
                double keep = Math.Sqrt((e - cost) / e);
                b.Vx *= keep; b.Vy *= keep; b.Vz *= keep;
            }

            if (!any)
            {
                l.OnChord(this, p, a, b);
                p.S = b;
                CheckEnd(p, world, l);
                return;
            }

            BulletState h = Lerp(a, b, hit.Dist / len, start, dir, hit.Dist);
            l.OnChord(this, p, a, h);
            p.S = h;
            p.NeedPrepare = true;
            double speed = h.Speed;
            double energy = Params.Energy(speed);

            if (hit.Kind == FlightHitKind.Entity)
            {
                long id = hit.Entity?.Entity?.EntityId ?? 0;
                p.HitEntities.Add(id);
                p.EntityHits++;
                bool passes = false;
                double residual = 0;
                if (CanOverPenetrate)
                {
                    double cost = Terminal.Cost(BallisticMaterial.Flesh, hit.Thickness, Params.DiameterM, Hardness);
                    passes = Terminal.Penetrates(energy, cost, U(p, 0), out residual);
                }
                l.OnEntity(this, p, hit, h, energy, passes);
                p.Events++;
                if (!passes) { Finish(p, FlightEnd.Entity, l); return; }
                SetSpeed(ref p.S, speed, Math.Sqrt(residual / energy) * speed);
                Deflect(p, 0.02, ref p.S);
                CheckEnd(p, world, l);
                return;
            }

            // --- block contact: ricochet, penetration or stop
            p.Events++;
            Vec3d n = hit.Face?.Normald;
            double crit = Terminal.CriticalAngleDeg(hit.Material, Construction);
            if (n != null && crit > 0 && p.Ricochets < Terminal.MaxRicochets)
            {
                double sinG = Math.Abs(dir.X * n.X + dir.Y * n.Y + dir.Z * n.Z);
                double chance = Terminal.RicochetChance(sinG, crit);
                if (chance > 0 && U(p, 1) < chance)
                {
                    l.OnBlock(this, p, hit, h, BlockEventKind.Ricochet);
                    Terminal.RicochetDir(dir.X, dir.Y, dir.Z, n.X, n.Y, n.Z, U(p, 2), U(p, 3), out double ox, out double oy, out double oz);
                    double v = speed * Terminal.RicochetSpeedRetain(sinG, crit, U(p, 4));
                    p.Ricochets++;
                    p.S.X = hit.Point.X + n.X * 0.01; p.S.Y = hit.Point.Y + n.Y * 0.01; p.S.Z = hit.Point.Z + n.Z * 0.01;
                    p.S.Vx = ox * v; p.S.Vy = oy * v; p.S.Vz = oz * v;
                    CheckEnd(p, world, l);
                    return;
                }
            }

            double blockCost = Terminal.Cost(hit.Material, hit.PathLen, Params.DiameterM, Hardness);
            DebugLog?.Invoke("pellet " + p.Index + " block " + hit.Pos + " " + hit.BlockCode + " " + hit.Material + " face " + hit.Face + " path " + hit.PathLen.ToString("0.000") + " cost " + blockCost.ToString("0") + " E " + energy.ToString("0") + " at " + hit.Point + " dist " + h.Dist.ToString("0.00"));
            if (hit.PathLen <= 1e-6 && hit.CellExit != null)
            {
                // selection box without collision on this line (a fence post's gap): fly on through the cell at no cost
                MoveTo(ref p.S, hit.CellExit, dir, 0.002);
                if (p.Events >= MaxEvents) Finish(p, FlightEnd.Block, l); else CheckEnd(p, world, l);
                return;
            }
            if (p.Penetrations < Terminal.MaxBlockPenetrations && hit.Exit != null && Terminal.Penetrates(energy, blockCost, U(p, 5), out double res))
            {
                l.OnBlock(this, p, hit, h, BlockEventKind.Entry);
                p.Penetrations++;
                double v = Math.Sqrt(res / energy) * speed;
                BulletState ex = p.S;
                ex.X = hit.Exit.X; ex.Y = hit.Exit.Y; ex.Z = hit.Exit.Z;
                ex.Dist += hit.Point.DistanceTo(hit.Exit);
                SetSpeed(ref ex, speed, v);
                // deflection grows as the bullet is nearly stopped (0.6 deg .. 3.5 deg)
                double maxRad = 0.01 + 0.05 * Math.Min(1, blockCost / Math.Max(energy, 1));
                Deflect(p, maxRad, ref ex);
                l.OnExit(this, p, hit, ex);
                Vec3d cont = hit.CellExit ?? hit.Exit;
                double evx = ex.Vx, evy = ex.Vy, evz = ex.Vz, es = Math.Sqrt(evx * evx + evy * evy + evz * evz);
                MoveTo(ref ex, cont, new Vec3d(evx / es, evy / es, evz / es), 0.002);
                p.S = ex;
                if (p.Events >= MaxEvents) Finish(p, FlightEnd.Block, l); else CheckEnd(p, world, l);
                return;
            }
            l.OnBlock(this, p, hit, h, BlockEventKind.Stop);
            Finish(p, FlightEnd.Block, l);
        }

        private void Deflect(FlightPellet p, double maxRad, ref BulletState s)
        {
            double v = s.Speed;
            if (v < 1e-6) return;
            double dx = s.Vx / v, dy = s.Vy / v, dz = s.Vz / v;
            Terminal.Deflect(ref dx, ref dy, ref dz, maxRad, U(p, 6), U(p, 7));
            s.Vx = dx * v; s.Vy = dy * v; s.Vz = dz * v;
        }

        private static void SetSpeed(ref BulletState s, double from, double to)
        {
            double k = from > 1e-9 ? to / from : 0;
            s.Vx *= k; s.Vy *= k; s.Vz *= k;
        }

        private static void MoveTo(ref BulletState s, Vec3d at, Vec3d dir, double past)
        {
            double nx = at.X + dir.X * past, ny = at.Y + dir.Y * past, nz = at.Z + dir.Z * past;
            double dx = nx - s.X, dy = ny - s.Y, dz = nz - s.Z;
            s.Dist += Math.Sqrt(dx * dx + dy * dy + dz * dz);
            s.X = nx; s.Y = ny; s.Z = nz;
        }

        private static BulletState Lerp(in BulletState a, in BulletState b, double t, Vec3d start, Vec3d dir, double dist)
        {
            if (t < 0) t = 0; else if (t > 1) t = 1;
            return new BulletState
            {
                X = start.X + dir.X * dist, Y = start.Y + dir.Y * dist, Z = start.Z + dir.Z * dist,
                Vx = a.Vx + (b.Vx - a.Vx) * t, Vy = a.Vy + (b.Vy - a.Vy) * t, Vz = a.Vz + (b.Vz - a.Vz) * t,
                T = a.T + (b.T - a.T) * t,
                Dist = a.Dist + dist,
            };
        }

        private void CheckEnd(FlightPellet p, IFlightWorld world, IFlightListener l)
        {
            BulletState s = p.S;
            double v = s.Speed;
            if (v < MinSpeed || Params.Energy(v) < MinEnergyJ) Finish(p, FlightEnd.Spent, l);
            else if (s.Dist > MaxDistance || s.T > MaxTime) Finish(p, FlightEnd.Range, l);
            else if (!world.IsLoaded(s.X, s.Y, s.Z)) Finish(p, FlightEnd.Unloaded, l);
        }

        private void Finish(FlightPellet p, FlightEnd why, IFlightListener l)
        {
            if (!p.Alive) return;
            p.Alive = false;
            p.End = why;
            l.OnEnd(this, p, why);
        }
    }
}
