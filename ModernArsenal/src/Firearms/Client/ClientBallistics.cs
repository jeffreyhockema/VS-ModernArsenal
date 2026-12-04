using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// CLIENT flights of the realistic ballistics mode: the local shooter's prediction (started on the trigger frame) and every other
    /// player's shot (started from <see cref="ShotFxPacket"/>), simulated with the same deterministic engine as the server, one chord
    /// ahead of real time. The streak follows the true curved path; impacts, penetration entry / exit holes, ricochet sparks and whines
    /// play at the moment the bullet gets there. Remote supersonic bullets passing close to the listener crack, subsonic ones whiz.
    /// The server's <see cref="ShotResultPacket"/> wins: a pellet that ended somewhere else on the server is redrawn there (an impact that
    /// matches is never drawn twice). Visual only: no gameplay effect.
    /// </summary>
    public sealed class ClientBallistics : IRenderer, IFlightListener
    {
        public const int MaxShots = 256;
        /// <summary>Dev harness (/mashot trail): draw the whole simulated path of every bullet, kept 8 s after it stops.</summary>
        public static volatile bool DebugTrail;
        /// <summary>Distances (m) from the listener's head at which a passing bullet cracks (supersonic) or whizzes (subsonic).</summary>
        public const double CrackRadius = 4.0, WhizRadius = 2.5;
        /// <summary>A server end further than this (m) from the predicted one is redrawn.</summary>
        public const double MismatchM = 1.5;
        public static readonly int TracerGlowColor = ColorUtil.ColorFromRgba(255, 50, 40, 255);   // red: US tracers
        public static readonly int TracerGreenColor = ColorUtil.ColorFromRgba(60, 255, 70, 255);   // Russian tracers
        public static readonly int TracerFireColor = ColorUtil.ColorFromRgba(255, 150, 30, 255);   // dragon's breath

        /// <summary>Line colour (RGBA int as the line renderer takes it) of a load's tracer colour name.</summary>
        public static int TracerLineColor(string name) => name == "green" ? TracerGreenColor : name == "fire" ? TracerFireColor : TracerGlowColor;
        private static int TracerParticleColor(string name) => name == "green" ? ColorUtil.ToRgba(255, 60, 255, 70) : name == "fire" ? ColorUtil.ToRgba(255, 255, 150, 30) : ColorUtil.ToRgba(255, 255, 50, 40);
        private const string Ctx = "client.ballistics";

        private enum FxKind : byte { Entity, Block, Exit, Ricochet, Crack, Whiz, Pass }

        private struct Fx
        {
            public double T;
            public FxKind Kind;
            public Vec3d Pos, Dir;
            public BlockPos Block;
            public BlockFacing Face;
            public Entity Entity;
            public bool Head;
            public int PenIndex;
            /// <summary>Pass: how far (m) the bullet missed the head (v052-underfire).</summary>
            public double Miss;
        }

        private sealed class Pellet
        {
            public readonly List<(double t, Vec3d p)> Path = new List<(double, Vec3d)>(16);
            public readonly List<Fx> Pending = new List<Fx>(2);
            public bool Ended;
            public double EndT = double.MaxValue;
            public Vec3d EndPos;
            public ShotHitType EndType;
            /// <summary>An impact (block stop or first body) was drawn at EndPos.</summary>
            public bool ImpactDrawn;
            public bool Corrected;
        }

        private sealed class Shot
        {
            public Flight F;
            public VsFlightWorld World;
            public double Start;
            public long ShooterId;
            public int ShotId;
            public bool Local;
            public bool Tracer;
            public string TracerColor = "";
            public Vec3d Origin, MuzzleOffset;
            public CaliberClass GoreCls;
            public Pellet[] P;
            public bool Heard;
            /// <summary>v052-underfire: this shot already suppressed the local player once.</summary>
            public bool Passed;
            public bool Done;
            public double DoneAt;
        }

        private readonly ICoreClientAPI capi;
        private readonly FirearmEffects fx;
        private readonly List<Shot> shots = new List<Shot>();
        private readonly SimpleParticleProperties sparks, glow;
        private readonly Random rand = new Random();
        private Shot cur;
        private long lastWhineMs;
        private readonly Action frame;
        private float frameDt;

        public double RenderOrder => 0.06;
        public int RenderRange => 999;
        public int Active => shots.Count;

        public ClientBallistics(ICoreClientAPI capi, FirearmEffects fx)
        {
            this.capi = capi;
            this.fx = fx;
            sparks = new SimpleParticleProperties(6, 6, ColorUtil.ToRgba(255, 255, 210, 120), new Vec3d(), new Vec3d(),
                new Vec3f(-2, -1, -2), new Vec3f(2, 3, 2), 0.25f, 1.2f, 0.05f, 0.1f, EnumParticleModel.Cube)
            {
                VertexFlags = 255,
                LightEmission = ColorUtil.ToRgba(255, 255, 200, 100),
                WithTerrainCollision = true,
                Bounciness = 0.4f,
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.05f),
            };
            glow = new SimpleParticleProperties(1, 0, ColorUtil.ToRgba(255, 255, 120, 60), new Vec3d(), new Vec3d(),
                new Vec3f(), new Vec3f(), 0.06f, 0f, 0.14f, 0.2f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                LightEmission = ColorUtil.ToRgba(255, 255, 120, 60),
                WithTerrainCollision = false,
            };
            frame = () => Frame(frameDt);
            capi.Event.RegisterRenderer(this, EnumRenderStage.Before, "modernarsenal-ballistics");
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Before);
            shots.Clear();
        }

        private double Now => capi.ElapsedMilliseconds / 1000.0;

        // ================================================================== starting flights

        /// <summary>The local shooter's predicted flight (same inputs the server gets).</summary>
        public void StartLocal(ShotBallistics sb, long shooterId, int seq, int seed, Vec3d origin, Vec3d[] wireDirs, double windX, double windZ,
            bool overPen, Vec3d muzzle, CaliberClass goreCls)
        {
            // v06r-security (BAL-7): seed = the predicted server seed (salt + shot index), no longer derived from seq
            Flight f = sb.CreateFlight(seed, shooterId, origin, wireDirs, windX, windZ, overPen);
            Add(new Shot { F = f, ShooterId = shooterId, ShotId = seq, Local = true, Tracer = sb.Tracer, TracerColor = sb.TracerColor, Origin = origin.Clone(),
                MuzzleOffset = muzzle.SubCopy(origin), GoreCls = goreCls }, wireDirs.Length);
        }

        /// <summary>Another player's shot. False when the packet's load is unknown here (the caller then draws nothing more).</summary>
        public bool StartRemote(ShotFxPacket p, Vec3d muzzle, CaliberClass goreCls)
        {
            BallisticLoad load = Shared.Ballistics.GetLoad(p.Load);
            if (load == null || p.Dirs == null || p.Dirs.Length < 3) return false;
            int n = p.Dirs.Length / 3;
            var dirs = new Vec3d[n];
            for (int i = 0; i < n; i++) dirs[i] = ShotBallistics.WireDir(p.Dirs[i * 3], p.Dirs[i * 3 + 1], p.Dirs[i * 3 + 2]);
            var origin = new Vec3d(p.OriginX, p.OriginY, p.OriginZ);
            FlightParams prm = Shared.Ballistics.Params(load);
            if (p.WindX != 0 || p.WindZ != 0) prm = prm.WithWind(p.WindX, 0, p.WindZ);
            Flight f = Flight.Create(prm, p.Seed, p.ShooterId, origin, dirs, p.V0);
            f.Construction = load.Construction;
            f.Hardness = load.Penetration;
            f.CanOverPenetrate = !p.NoOverPen;
            Add(new Shot { F = f, ShooterId = p.ShooterId, ShotId = p.ShotId, Local = false, Tracer = load.Tracer, TracerColor = load.TracerColor, Origin = origin,
                MuzzleOffset = muzzle.SubCopy(origin), GoreCls = goreCls }, n);
            return true;
        }

        private void Add(Shot s, int pellets)
        {
            System.Func<BlockPos, bool> glass = ArsenalConfig.Current.BulletsBreakGlass ? (pos => !Explosives.BlockDestruction.IsBlastProofAt(capi.World, pos)) : null;   // v051: predict the server's blast-proof glass rule
            s.World = new VsFlightWorld(capi.World, glass, s.ShooterId);
            s.Start = Now;
            s.P = new Pellet[pellets];
            for (int i = 0; i < pellets; i++) s.P[i] = new Pellet();
            if (shots.Count >= MaxShots) shots.RemoveAt(0);
            shots.Add(s);
            Step(s, BallisticSim.ChordTime);   // the first chord at once: point-blank impacts play this frame
            PlayDue(s, 0);
        }

        // ================================================================== frame

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (shots.Count == 0) return;
            frameDt = dt;
            SafeRun.Guard(capi.Logger, Ctx, frame, () => shots.Clear());
        }

        private void Frame(float dt)
        {
            vpoolUsed = 0;
            double now = Now;
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                Shot s = shots[i];
                double t = now - s.Start;
                if (!s.F.Done) Step(s, t + BallisticSim.ChordTime);
                PlayDue(s, t);
                DrawStreaks(s, t);
                if (!s.Done && s.F.Done && AllPlayed(s, t)) { s.Done = true; s.DoneAt = now; }
                // keep finished shots a little for the server's result packet
                if (s.Done && now - s.DoneAt > (DebugTrail ? 9.0 : 3.0)) shots.RemoveAt(i);
                else if (t > Flight.MaxTime + 5) shots.RemoveAt(i);
            }
        }

        private void Step(Shot s, double untilT)
        {
            cur = s;
            try { s.F.Advance(untilT, s.World, this); }
            finally { cur = null; }
        }

        private static bool AllPlayed(Shot s, double t)
        {
            foreach (Pellet p in s.P) if (p.Pending.Count > 0 || p.EndT > t) return false;
            return true;
        }

        private void PlayDue(Shot s, double t)
        {
            foreach (Pellet p in s.P)
            {
                for (int k = 0; k < p.Pending.Count; k++)
                {
                    Fx f = p.Pending[k];
                    if (f.T > t) continue;
                    p.Pending.RemoveAt(k--);
                    Play(s, p, f);
                }
            }
        }

        /// <summary>Streak of every pellet still in the air: from (t - streak time) to t along the recorded path, starting at the muzzle.</summary>
        private void DrawStreaks(Shot s, double t)
        {
            for (int i = 0; i < s.P.Length; i++)
            {
                Pellet p = s.P[i];
                if (DebugTrail && p.Path.Count >= 2 && t <= p.EndT + 8) { DrawTrail(s, p, Math.Min(t, p.EndT)); continue; }
                if (p.Path.Count < 2 || t > p.EndT + 0.02) continue;
                double head = Math.Min(t, p.EndT);
                double speed = s.F.Pellets[i].S.Speed;
                double span = s.Tracer ? 0.045 : LineFxRenderer.StreakLength / Math.Max(speed, 150);
                double tail = Math.Max(0, head - span);
                if (head <= tail) continue;
                Vec3d a = At(s, p, tail), b = At(s, p, head);
                int color = s.Tracer ? TracerLineColor(s.TracerColor) : FirearmEffects.TracerColor;
                // polyline through the path points between tail and head (curved arcs, ricochet corners)
                Vec3d prev = a;
                foreach (var (pt, pp) in p.Path)
                {
                    if (pt <= tail || pt >= head) continue;
                    Vec3d v = Visual(s, pp);
                    fx.Lines.AddSegment(prev, v, color);
                    prev = v;
                }
                fx.Lines.AddSegment(prev, b, color);
                if (s.Tracer && t < p.EndT)
                {
                    glow.Color = TracerParticleColor(s.TracerColor);
                    // a far tracer must still be a visible dot: grow the quad with the distance to the viewer (about 12 mrad)
                    EntityPos vp = capi.World.Player.Entity.Pos;
                    double gx = vp.X - b.X, gy = vp.Y - b.Y, gz = vp.Z - b.Z, gd = Math.Sqrt(gx * gx + gy * gy + gz * gz);
                    glow.MinSize = glow.MaxSize = (float)Math.Min(2.0, Math.Max(0.15, gd * 0.012));
                    glow.MinPos.Set(b.X, b.Y, b.Z);
                    glow.AddPos.Set(0, 0, 0);
                    capi.World.SpawnParticles(glow);
                }
            }
        }

        private void DrawTrail(Shot s, Pellet p, double head)
        {
            int color = ColorUtil.ColorFromRgba(255, 150, 40, 255);
            Vec3d prev = Visual(s, p.Path[0].p);
            foreach (var (pt, pp) in p.Path)
            {
                if (pt <= p.Path[0].t) continue;
                if (pt >= head) break;
                Vec3d v = Visual(s, pp);
                fx.Lines.AddSegment(prev, v, color);
                prev = v;
            }
            fx.Lines.AddSegment(prev, At(s, p, head), color);
        }

        /// <summary>Position at flight time t (linear between the recorded points).</summary>
        private Vec3d At(Shot s, Pellet p, double t)
        {
            var path = p.Path;
            if (t <= path[0].t) return Visual(s, path[0].p);
            for (int k = 1; k < path.Count; k++)
            {
                if (path[k].t < t) continue;
                var (t0, p0) = path[k - 1];
                var (t1, p1) = path[k];
                double u = t1 > t0 ? (t - t0) / (t1 - t0) : 1;
                return Visual(s, p0.X + (p1.X - p0.X) * u, p0.Y + (p1.Y - p0.Y) * u, p0.Z + (p1.Z - p0.Z) * u);
            }
            return Visual(s, path[path.Count - 1].p);
        }

        /// <summary>The bullet leaves the gun's muzzle, not the eye: the drawn path blends from the muzzle onto the real one over 12 m.</summary>
        private Vec3d Visual(Shot s, Vec3d p)
        {
            double d0 = p.DistanceTo(s.Origin);
            if (d0 >= 12) return p;   // the recorded point itself (no copy)
            return Visual(s, p.X, p.Y, p.Z);
        }

        // v0.500: the streak points of a frame come from a pool (a Vec3d per pellet per frame before); the line renderer keeps the
        // references until it draws this frame, and the pool is only reused from the next frame on (Frame resets it)
        private readonly List<Vec3d> vpool = new List<Vec3d>(64);
        private int vpoolUsed;

        private Vec3d Tmp(double x, double y, double z)
        {
            if (vpoolUsed == vpool.Count) vpool.Add(new Vec3d());
            return vpool[vpoolUsed++].Set(x, y, z);
        }

        private Vec3d Visual(Shot s, double x, double y, double z)
        {
            double dx = x - s.Origin.X, dy = y - s.Origin.Y, dz = z - s.Origin.Z;
            double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            double k = d >= 12 ? 0 : 1 - d / 12;
            return Tmp(x + s.MuzzleOffset.X * k, y + s.MuzzleOffset.Y * k, z + s.MuzzleOffset.Z * k);
        }

        // ================================================================== effects

        private void Play(Shot s, Pellet p, Fx f)
        {
            IClientWorldAccessor world = capi.World;
            switch (f.Kind)
            {
                case FxKind.Entity:
                    if (s.Local)
                    {
                        // only the first body of a pellet is predicted (the gore system draws the rest from the server)
                        if (f.PenIndex == 0 && f.Entity is not EntityPlayer && f.Entity != null)
                        {
                            if (!GoreClientHooks.PredictEntityHit(capi, f.Entity, f.Pos, f.Dir, s.GoreCls, f.Head)) fx.Blood(f.Pos, f.Dir, s.P.Length == 1);
                            fx.Shots.BodyHit(f.Entity, f.Pos, true);   // v06-feedback: quiet thud when the gore system plays no hit sound (only real MODEL hits reach here: a near miss through the hitbox is silent)
                        }
                    }
                    else if (!GoreClientHooks.HandlesObservedEntityHits) fx.Blood(f.Pos, f.Dir, s.P.Length == 1);
                    break;
                case FxKind.Block:
                    if (!GoreClientHooks.BlockImpact(capi, f.Pos, f.Dir, f.Block, f.Face, s.GoreCls)) fx.BlockImpact(f.Pos, f.Dir);
                    fx.Shots.FarImpact(f.Pos, f.Dir, f.Block, f.Face, s.GoreCls, s.P.Length);   // v06-feedback: distance-scaled puff, visible in a scope
                    if (f.Block != null && f.Face != null) fx.Shots.CloseImpact(f.Pos, f.Dir, f.Block, f.Face, s.GoreCls, s.P.Length);   // v052-underfire: fragments and a snap within 3 m
                    break;
                case FxKind.Exit:
                    // exit hole: debris thrown out of the far face, a decal on it
                    fx.BlockImpact(f.Pos, new Vec3d(-f.Dir.X, -f.Dir.Y, -f.Dir.Z));
                    if (f.Face != null) GoreClientHooks.BlockImpact(capi, f.Pos, new Vec3d(-f.Dir.X, -f.Dir.Y, -f.Dir.Z), f.Block, f.Face, s.GoreCls);
                    break;
                case FxKind.Ricochet:
                    sparks.MinPos.Set(f.Pos.X - 0.03, f.Pos.Y - 0.03, f.Pos.Z - 0.03);
                    sparks.AddPos.Set(0.06, 0.06, 0.06);
                    sparks.MinVelocity.Set((float)f.Dir.X * 3 - 1.5f, (float)f.Dir.Y * 3 - 0.5f, (float)f.Dir.Z * 3 - 1.5f);
                    sparks.AddVelocity.Set(3, 2.5f, 3);
                    world.SpawnParticles(sparks);
                    fx.BlockImpact(f.Pos, new Vec3d(-f.Dir.X, -f.Dir.Y, -f.Dir.Z));
                    long ms = capi.ElapsedMilliseconds;
                    if (ms - lastWhineMs > 120)
                    {
                        lastWhineMs = ms;
                        SoundUtil.PlayAt(world, "modernarsenal:sounds/weapon/ricochet", f.Pos.X, f.Pos.Y, f.Pos.Z, null, 40f, 0.8f);
                    }
                    break;
                case FxKind.Crack:
                    SoundUtil.PlayAt(world, "modernarsenal:sounds/weapon/bullet-crack", f.Pos.X, f.Pos.Y, f.Pos.Z, null, 16f, 0.7f);   // v051 sound: a 0.4 ms impulse with a peak as hot as a shot
                    break;
                case FxKind.Pass:
                    fx.Suppress.Pass(s.GoreCls, f.Miss);   // v052-underfire: someone else's bullet went by close
                    break;
                case FxKind.Whiz:
                    SoundUtil.PlayAt(world, "modernarsenal:sounds/weapon/bullet-whiz", f.Pos.X, f.Pos.Y, f.Pos.Z, null, 8f, 0.8f);
                    break;
            }
        }

        // ================================================================== server correction

        /// <summary>The server's real ends: redraw the pellets that ended noticeably elsewhere.</summary>
        public void OnResult(ShotResultPacket r)
        {
            if (r?.Ends == null || r.Types == null) return;
            Shot s = null;
            for (int i = shots.Count - 1; i >= 0; i--)
                if (shots[i].ShooterId == r.ShooterId && shots[i].ShotId == r.ShotId) { s = shots[i]; break; }
            if (s == null) return;
            var origin = new Vec3d(r.OriginX, r.OriginY, r.OriginZ);
            int n = Math.Min(s.P.Length, Math.Min(r.Types.Length, r.Ends.Length / 3));
            double t = Now - s.Start;
            int matched = 0, redrawn = 0;   // v06r-integration: AutoShot evidence for the seeded pellets (client prediction vs server)
            for (int i = 0; i < n; i++)
            {
                Pellet p = s.P[i];
                if (p.Corrected) continue;
                var type = (ShotHitType)r.Types[i];
                var end = new Vec3d(origin.X + r.Ends[i * 3], origin.Y + r.Ends[i * 3 + 1], origin.Z + r.Ends[i * 3 + 2]);
                bool match = p.Ended && p.EndPos != null && p.EndPos.DistanceTo(end) <= MismatchM && p.EndType == type;
                if (match) { matched++; continue; }
                if (!p.Ended && type == ShotHitType.None) continue;   // still flying here and nothing to show there
                p.Corrected = true;
                redrawn++;
                // stop our own version of this pellet and show the server's impact
                FlightPellet fp = s.F.Pellets[i];
                fp.Alive = false;
                p.Pending.RemoveAll(f => f.T > t && (f.Kind == FxKind.Block || f.Kind == FxKind.Entity || f.Kind == FxKind.Exit || f.Kind == FxKind.Ricochet));
                if (p.EndT > t) p.EndT = t;
                Vec3d dir = AimMath.Normalized(end.SubCopy(origin));
                if (type == ShotHitType.Block)
                {
                    BlockTraceResult bt = ShotTracer.TraceBlocks(capi.World, end.AddCopy(-dir.X * 0.5, -dir.Y * 0.5, -dir.Z * 0.5), dir, 0.8, null);
                    if (bt.BlockSel == null || !GoreClientHooks.BlockImpact(capi, end, dir, bt.BlockSel.Position, bt.BlockSel.Face, s.GoreCls)) fx.BlockImpact(end, dir);
                    if (bt.BlockSel != null) fx.Shots.FarImpact(end, dir, bt.BlockSel.Position, bt.BlockSel.Face, s.GoreCls, s.P.Length);   // v06-feedback
                    if (bt.BlockSel != null) fx.Shots.CloseImpact(end, dir, bt.BlockSel.Position, bt.BlockSel.Face, s.GoreCls, s.P.Length);   // v052-underfire
                }
                else if (type == ShotHitType.Entity && (s.Local || !GoreClientHooks.HandlesObservedEntityHits))
                {
                    fx.Blood(end, dir, n == 1);   // the gore system treats the shooter's first-body hits as predicted: draw it here
                }
            }
            if (Debug.Client.AutoShotSystem.Active && s.Local)   // v06r-integration: dev harness only
                capi.Logger.Notification("[ModernArsenal] shot result {0}: {1} of {2} pellet(s) matched the prediction, {3} redrawn", r.ShotId, matched, n, redrawn);
        }

        // ================================================================== flight events (cur = the shot being stepped)

        public void OnChord(Flight f, FlightPellet fp, in BulletState a, in BulletState b)
        {
            Shot s = cur;
            if (s == null) return;
            Pellet p = s.P[fp.Index];
            if (p.Path.Count == 0 || p.Path[p.Path.Count - 1].t < a.T - 1e-9) p.Path.Add((a.T, new Vec3d(a.X, a.Y, a.Z)));
            p.Path.Add((b.T, new Vec3d(b.X, b.Y, b.Z)));
            if (!s.Local && (!s.Heard || !s.Passed)) Listen(s, p, a, b);
        }

        /// <summary>Near miss of another player's bullet: a crack (supersonic) or a whiz (subsonic) once per shot.</summary>
        private void Listen(Shot s, Pellet p, in BulletState a, in BulletState b)
        {
            EntityPlayer me = capi.World?.Player?.Entity;
            if (me == null || me.EntityId == s.ShooterId) return;
            Vec3d ear = me.Pos.XYZ.Add(me.LocalEyePos);
            double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z;
            double len2 = dx * dx + dy * dy + dz * dz;
            if (len2 < 1e-9) return;
            double u = ((ear.X - a.X) * dx + (ear.Y - a.Y) * dy + (ear.Z - a.Z) * dz) / len2;
            if (u < 0 || u > 1) return;
            double cx = a.X + dx * u, cy = a.Y + dy * u, cz = a.Z + dz * u;
            double dist = Math.Sqrt((ear.X - cx) * (ear.X - cx) + (ear.Y - cy) * (ear.Y - cy) + (ear.Z - cz) * (ear.Z - cz));
            if (dist > CrackRadius) return;
            if (!s.Passed && dist < Suppression.PassRadius)   // v052-underfire: suppression, at the moment the bullet goes by (the crack follows with the sound delay)
            {
                s.Passed = true;
                p.Pending.Add(new Fx { T = a.T + (b.T - a.T) * u, Kind = FxKind.Pass, Pos = new Vec3d(cx, cy, cz), Miss = dist });
            }
            if (s.Heard) return;
            double speed = Math.Sqrt(a.Vx * a.Vx + a.Vy * a.Vy + a.Vz * a.Vz);
            bool supersonic = speed > s.F.Params.SpeedOfSound;
            if (!supersonic && dist > WhizRadius) return;
            s.Heard = true;
            double t = a.T + (b.T - a.T) * u + dist / 343.0;
            p.Pending.Add(new Fx { T = t, Kind = supersonic ? FxKind.Crack : FxKind.Whiz, Pos = new Vec3d(cx, cy, cz) });
        }

        public void OnGlass(Flight f, FlightPellet fp, List<BlockPos> glass, in BulletState at) { }

        private static Vec3d DirOf(in BulletState s)
        {
            double v = s.Speed;
            return v > 1e-6 ? new Vec3d(s.Vx / v, s.Vy / v, s.Vz / v) : new Vec3d(1, 0, 0);
        }

        public void OnEntity(Flight f, FlightPellet fp, FlightHit hit, in BulletState at, double energy, bool passes)
        {
            Shot s = cur;
            if (s == null || hit.Entity?.Entity == null) return;
            Pellet p = s.P[fp.Index];
            p.Pending.Add(new Fx { T = at.T, Kind = FxKind.Entity, Pos = hit.Point.Clone(), Dir = DirOf(at), Entity = hit.Entity.Entity,
                Head = ShotTracer.IsHeadshot(hit.Entity), PenIndex = fp.EntityHits - 1 });
            if (fp.EntityHits == 1 || !passes)
            {
                p.EndPos = hit.Point.Clone();
                p.EndType = ShotHitType.Entity;
                p.ImpactDrawn = true;
            }
        }

        public void OnBlock(Flight f, FlightPellet fp, FlightHit hit, in BulletState at, BlockEventKind kind)
        {
            Shot s = cur;
            if (s == null) return;
            Pellet p = s.P[fp.Index];
            Vec3d dir = DirOf(at);
            if (kind == BlockEventKind.Ricochet)
            {
                Vec3d n = hit.Face?.Normald ?? new Vec3d(0, 1, 0);
                p.Pending.Add(new Fx { T = at.T, Kind = FxKind.Ricochet, Pos = hit.Point.Clone(), Dir = n.Clone(), Block = hit.Pos, Face = hit.Face });
                return;
            }
            p.Pending.Add(new Fx { T = at.T, Kind = FxKind.Block, Pos = hit.Point.Clone(), Dir = dir, Block = hit.Pos, Face = hit.Face });
            if (kind == BlockEventKind.Stop)
            {
                p.EndPos = hit.Point.Clone();
                p.EndType = ShotHitType.Block;
            }
        }

        public void OnExit(Flight f, FlightPellet fp, FlightHit hit, in BulletState at)
        {
            Shot s = cur;
            if (s == null || hit.Exit == null) return;
            s.P[fp.Index].Pending.Add(new Fx { T = at.T, Kind = FxKind.Exit, Pos = hit.Exit.Clone(), Dir = DirOf(at), Block = hit.Pos, Face = hit.ExitFace });
        }

        public void OnEnd(Flight f, FlightPellet fp, FlightEnd why)
        {
            Shot s = cur;
            if (s == null) return;
            Pellet p = s.P[fp.Index];
            p.Ended = true;
            p.EndT = fp.S.T;
            if (why != FlightEnd.Block && why != FlightEnd.Entity)
            {
                p.EndPos = fp.Pos;
                p.EndType = ShotHitType.None;
            }
        }
    }
}
