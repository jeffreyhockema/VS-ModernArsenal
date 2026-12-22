using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// SERVER flights of the realistic ballistics mode: every shot (every pellet) is a <see cref="Flight"/> on a tick list (no entities).
    /// A shot is advanced at once by <see cref="HeadStart"/> (close targets are hit with no added delay, like before), then by real
    /// time on every server tick, so a 500 m shot lands about 0.6 s after the trigger. Damage, gore, the hit marker and glass are
    /// applied per batch (the hits of one shot found in one tick: shotgun pellets that arrive together still sum into ONE
    /// ReceiveDamage per entity). When the last pellet stops, the real end points go to the shooter and the observers
    /// (<see cref="ShotResultPacket"/>) so their own simulations can be corrected.
    /// </summary>
    public sealed class ServerBallistics : IFlightListener
    {
        /// <summary>Flight time simulated immediately when the shot arrives (covers part of the shooter's latency).</summary>
        public const double HeadStart = 0.03;
        /// <summary>Hard cap of shots in flight; above it the oldest is finished at once.</summary>
        public const int MaxActive = 2048;
        private const string CtxTick = "server.ballistics-tick";

        private sealed class Run
        {
            public IServerPlayer Player;
            public FirearmStats Stats;
            public ShotBallistics Sb;
            public Flight F;
            public VsFlightWorld World;
            public long StartMs;
            public Vec3d Origin;
            public int ShotId;
            public IServerPlayer[] Audience;
            public Vec3d[] Ends;
            public ShotHitType[] Types;
            // --- current batch
            public Dictionary<long, ShotResolver.Accum> Acc;
            public Gore.Shared.GoreShotContext Gore;
            public HashSet<BlockPos> Glass;
            // v06-smallwins: creatures this shot already startled (near miss)
            public HashSet<long> Startled;
        }

        private readonly ICoreServerAPI sapi;
        private readonly IServerNetworkChannel channel;
        private readonly List<Run> active = new List<Run>();
        private readonly List<Run> finished = new List<Run>();
        private long tickId;
        private Run cur;

        /// <summary>Shots in flight (for /arsenal status).</summary>
        public int ActiveCount => active.Count;
        /// <summary>Shots in flight on this server (/arsenal status).</summary>
        public static int InFlight { get; private set; }
        /// <summary>Simulated shots since the server started (for /arsenal status).</summary>
        public long Shots { get; private set; }

        public ServerBallistics(ICoreServerAPI sapi, IServerNetworkChannel channel)
        {
            this.sapi = sapi;
            this.channel = channel;
            tickId = sapi.Event.RegisterGameTickListener(OnTick, SafeRun.ErrorHandler(sapi.Logger, CtxTick), 20);
            if (Debug.Client.AutoShotSystem.Active) Flight.DebugLog = m => sapi.Logger.Notification("[ModernArsenal] ballistic " + m);
        }

        public void Dispose()
        {
            if (tickId != 0) sapi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            active.Clear();
            InFlight = 0;
            Flight.DebugLog = null;
        }

        /// <summary>
        /// Starts a simulated shot. <paramref name="dirs"/> are the final (wire) directions; <paramref name="audience"/> gets the
        /// result packet (the shooter is added). Returns false when nothing could be simulated.
        /// </summary>
        public bool Fire(IServerPlayer player, FirearmStats stats, ShotBallistics sb, Vec3d origin, Vec3d[] dirs, int shotId, int seed,
            double windX, double windZ, IServerPlayer[] audience)
        {
            if (player?.Entity == null || sb == null || dirs == null || dirs.Length == 0) return false;
            ArsenalConfig cfg = ArsenalConfig.Current;
            System.Func<BlockPos, bool> glassRule = null;
            if (cfg.BulletsBreakGlass)
            {
                IWorldAccessor world = sapi.World;
                glassRule = pos => (world.Claims == null
                    || world.Claims.TestAccess(player, pos, EnumBlockAccessFlags.BuildOrBreak) == EnumWorldAccessResponse.Granted)
                    && !Explosives.BlockDestruction.IsBlastProofAt(world, pos);   // v051: blast-proof glass (Backrooms) stays solid
            }
            var run = new Run
            {
                Player = player,
                Stats = stats,
                Sb = sb,
                F = sb.CreateFlight(seed, player.Entity.EntityId, origin, dirs, windX, windZ, stats.Ammo?.Penetrates ?? true),
                World = new VsFlightWorld(sapi.World, glassRule, player.Entity.EntityId),
                StartMs = sapi.World.ElapsedMilliseconds,
                Origin = origin.Clone(),
                ShotId = shotId,
                Audience = audience,
                Ends = new Vec3d[dirs.Length],
                Types = new ShotHitType[dirs.Length],
            };
            Shots++;
            Step(run, HeadStart);
            if (run.F.Done) Finish(run);
            else
            {
                if (active.Count >= MaxActive)
                {
                    Run oldest = active[0];
                    active.RemoveAt(0);
                    Step(oldest, Flight.MaxTime + 1);
                    Finish(oldest);
                }
                active.Add(run);
                InFlight = active.Count;
            }
            return true;
        }

        private void OnTick(float dt)
        {
            if (active.Count == 0) return;
            long now = sapi.World.ElapsedMilliseconds;
            finished.Clear();
            for (int i = 0; i < active.Count; i++)
            {
                Run r = active[i];
                if (r.Player?.Entity == null || r.Player.ConnectionState != EnumClientState.Playing) { finished.Add(r); continue; }
                try
                {
                    Step(r, (now - r.StartMs) / 1000.0 + HeadStart);
                }
                catch (Exception e)
                {
                    SafeRun.Warn(sapi.Logger, "server.ballistics", "A bullet flight failed (dropped)", e);
                    foreach (FlightPellet p in r.F.Pellets) p.Alive = false;
                }
                if (r.F.Done) { finished.Add(r); Finish(r); }
            }
            if (finished.Count > 0) active.RemoveAll(finished.Contains);
            InFlight = active.Count;
        }

        /// <summary>Simulates up to flight time <paramref name="t"/>, then applies what that batch hit.</summary>
        private void Step(Run r, double t)
        {
            cur = r;
            try { r.F.Advance(t, r.World, this); }
            finally { cur = null; }
            Flush(r);
        }

        private void Flush(Run r)
        {
            if (r.Acc == null && r.Gore == null && r.Glass == null) return;
            var outcome = new ShotOutcome();
            if (r.Acc != null && r.Acc.Count > 0)
            {
                try { ShotResolver.ApplyDamage(sapi, r.Player, r.Stats, r.Acc.Values, r.Gore, outcome); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.ballistics-damage", "Bullet damage failed", e); }
            }
            if (r.Gore != null)
            {
                try { Gore.Shared.GoreServerHooks.Shot(r.Gore); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.ballistics-gore", "Gore hand-off failed", e); }
            }
            if (r.Glass != null) ShotResolver.BreakGlass(sapi, r.Player, r.Glass);
            if (outcome.AnyHit && r.Player.ConnectionState == EnumClientState.Playing)
                channel.SendPacket(new HitConfirmPacket { Headshot = outcome.AnyHeadshot, Kill = outcome.AnyKill }, r.Player);
            r.Acc = null;
            r.Gore = null;
            r.Glass = null;
        }

        private void Finish(Run r)
        {
            // gore corpse pass along the straight origin -> end rays (dead bodies never stop a round; visuals only)
            if (Gore.Shared.GoreServerHooks.Active && Gore.Shared.GoreSettings.Server.GoreEnabled)   // review-2026-12: corpses are gore only
            {
                try
                {
                    var g = Gore.Fx.ShotGoreContext.Begin(sapi, r.Player, r.Stats, r.Origin);
                    if (g != null)
                    {
                        var dirs = new Vec3d[r.Ends.Length];
                        var outcome = new ShotOutcome { Ends = new Vec3d[r.Ends.Length], Types = r.Types };
                        for (int i = 0; i < dirs.Length; i++)
                        {
                            Vec3d e = r.Ends[i] ?? r.F.Pellets[i].Pos;
                            outcome.Ends[i] = e;
                            dirs[i] = AimMath.Normalized(e.SubCopy(r.Origin));
                        }
                        Gore.Fx.ShotGoreContext.CorpsePass(sapi.World, g, r.Origin, dirs, outcome, r.Player.Entity?.EntityId ?? 0);
                        if (g.Entities.Count > 0) Gore.Shared.GoreServerHooks.Shot(g);
                    }
                }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gore-corpses", "Gore corpse pass failed", e); }
            }
            SendResult(r);
        }

        private void SendResult(Run r)
        {
            try
            {
                int n = r.Ends.Length;
                var pkt = new ShotResultPacket
                {
                    ShooterId = r.Player.Entity?.EntityId ?? 0,
                    ShotId = r.ShotId,
                    OriginX = r.Origin.X, OriginY = r.Origin.Y, OriginZ = r.Origin.Z,
                    Ends = new float[n * 3],
                    Types = new byte[n],
                };
                for (int i = 0; i < n; i++)
                {
                    Vec3d e = r.Ends[i] ?? r.F.Pellets[i].Pos;
                    pkt.Ends[i * 3] = (float)(e.X - r.Origin.X);
                    pkt.Ends[i * 3 + 1] = (float)(e.Y - r.Origin.Y);
                    pkt.Ends[i * 3 + 2] = (float)(e.Z - r.Origin.Z);
                    pkt.Types[i] = (byte)r.Types[i];
                }
                var to = new List<IServerPlayer>();
                if (r.Player.ConnectionState == EnumClientState.Playing) to.Add(r.Player);
                if (r.Audience != null)
                    foreach (IServerPlayer p in r.Audience) if (p != null && p != r.Player && p.ConnectionState == EnumClientState.Playing) to.Add(p);
                if (to.Count > 0) channel.SendPacket(pkt, to.ToArray());
                if (Debug.Client.AutoShotSystem.Active)   // dev harness: where each pellet really ended
                    for (int i = 0; i < n; i++)
                    {
                        FlightPellet fp = r.F.Pellets[i];
                        Vec3d e = r.Ends[i] ?? fp.Pos;
                        sapi.Logger.Notification("[ModernArsenal] ballistic shot {0} pellet {1}: {2} at ({3:0.000}, {4:0.000}, {5:0.000}) dist {6:0.0} m, t {7:0.000} s, v {8:0} m/s, v0 {9:0}, {10} ricochet(s), {11} block penetration(s), {12} body hit(s), {13}",
                            r.ShotId, i, r.Types[i], e.X, e.Y, e.Z, e.DistanceTo(r.Origin), fp.S.T, fp.S.Speed, r.Sb.V0, fp.Ricochets, fp.Penetrations, fp.EntityHits, fp.End);
                    }
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.ballistics-result", "Shot result packet failed", e); }
        }

        // ================================================================== flight events (cur = the run being stepped)

        public void OnChord(Flight f, FlightPellet p, in BulletState a, in BulletState b)
        {
            // v06-smallwins: near-miss startle, on the entity candidates the flight already gathered for this pellet (no extra lookup)
            Run r = cur;
            if (r == null || !(p.Candidates is Entity[] cands) || cands.Length == 0) return;
            ArsenalConfig cfg = ArsenalConfig.Current;
            if (!cfg.NearMissStartles || !(cfg.NoiseScaresAnimals || cfg.NoiseAttractsMobs)) return;
            r.Startled ??= new HashSet<long>();
            try
            {
                NoiseScare.CheckChord(sapi.World, r.Player.Entity, cands, p.HitEntities, r.Startled, a.X, a.Y, a.Z, b.X, b.Y, b.Z, cfg.NoiseAttractsMobs, cfg.NoiseScaresAnimals);
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.nearmiss", "Near-miss check failed", e); }
        }

        public void OnGlass(Flight f, FlightPellet p, List<BlockPos> glass, in BulletState at)
        {
            Run r = cur;
            if (r == null) return;
            foreach (BlockPos g in glass) (r.Glass ??= new HashSet<BlockPos>()).Add(g.Copy());
        }

        private Gore.Shared.GoreShotContext GoreOf(Run r)
        {
            if (r.Gore == null && Gore.Shared.GoreServerHooks.Active) r.Gore = Gore.Fx.ShotGoreContext.Begin(sapi, r.Player, r.Stats, r.Origin);
            return r.Gore;
        }

        public void OnEntity(Flight f, FlightPellet p, FlightHit hit, in BulletState at, double energy, bool passes)
        {
            Run r = cur;
            EntitySelection esel = hit.Entity;
            Entity target = esel?.Entity;
            if (r == null || target == null) return;
            ArsenalConfig cfg = ArsenalConfig.Current;
            bool head = cfg.EnableHeadshots && ShotTracer.IsHeadshot(esel);
            float dmg = r.Sb.Damage(r.Stats, energy)   // energy and construction (Shared.Ballistics), no distance falloff
                        * (float)r.Sb.WoundFactor(energy, hit.Thickness)   // v06g-loads: representative birdshot pellets (1 for every other load)
                        * (head ? ShotResolver.HeadshotFactor(r.Stats.HeadshotMult, target, cfg) : 1f);
            r.Acc ??= new Dictionary<long, ShotResolver.Accum>();
            if (!r.Acc.TryGetValue(target.EntityId, out ShotResolver.Accum a))
            {
                a = new ShotResolver.Accum { Entity = target, HitRel = esel.HitPosition.Clone() };
                r.Acc[target.EntityId] = a;
            }
            a.Damage += dmg;
            a.Head |= head;
            double sp = at.Speed;
            var dir = sp > 1e-6 ? new Vec3d(at.Vx / sp, at.Vy / sp, at.Vz / sp) : new Vec3d(1, 0, 0);
            Gore.Shared.GoreShotContext g = GoreOf(r);
            if (g != null) Gore.Fx.ShotGoreContext.Pellet(g, target, esel, hit.Point.Clone(), dir, head, p.EntityHits - 1, at.Dist, p.Index, dmg);
            if (p.EntityHits == 1 || !passes)
            {
                r.Ends[p.Index] = hit.Point.Clone();
                r.Types[p.Index] = ShotHitType.Entity;
            }
        }

        public void OnBlock(Flight f, FlightPellet p, FlightHit hit, in BulletState at, BlockEventKind kind)
        {
            Run r = cur;
            if (r == null || hit.BlockSel == null) return;
            Gore.Shared.GoreShotContext g = GoreOf(r);
            if (g != null)
            {
                double sp = at.Speed;
                var dir = sp > 1e-6 ? new Vec3d(at.Vx / sp, at.Vy / sp, at.Vz / sp) : new Vec3d(1, 0, 0);
                Gore.Fx.ShotGoreContext.Block(g, new BlockTraceResult { BlockSel = hit.BlockSel, End = hit.Point.Clone(), Distance = at.Dist }, dir, p.Index);
            }
            if (kind == BlockEventKind.Stop)
            {
                r.Ends[p.Index] = hit.Point.Clone();
                r.Types[p.Index] = ShotHitType.Block;   // also after flying through a body: the wall is where it ended
            }
        }

        public void OnExit(Flight f, FlightPellet p, FlightHit hit, in BulletState at) { }

        public void OnEnd(Flight f, FlightPellet p, FlightEnd why)
        {
            Run r = cur;
            if (r == null) return;
            if (why != FlightEnd.Block && why != FlightEnd.Entity)
            {
                r.Ends[p.Index] = p.Pos;
                r.Types[p.Index] = ShotHitType.None;
            }
        }
    }
}
