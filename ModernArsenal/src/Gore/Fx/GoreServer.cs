using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Fx
{
    /// <summary>
    /// W1 OWNED. Server side of the gore FX pipeline: receives the <see cref="GoreShotContext"/> / <see cref="GoreExplosionContext"/>
    /// built by ShotResolver / Explosion, routes block hits to the targets service (W4) and entity hits to the body service (W3),
    /// then packs everything into ONE <see cref="GoreFxPacket"/> for the players in range. Works stand-alone: without a body
    /// service it estimates exit points itself and the clients draw sprays without wounds or severed parts.
    /// The server decides (exits, severed, gibbed); the clients only make cosmetic choices from <see cref="GoreFxPacket.Seed"/>.
    /// </summary>
    internal sealed class GoreServer
    {
        private readonly ICoreServerAPI sapi;
        private readonly IServerNetworkChannel channel;
        private readonly List<IServerPlayer> targets = new List<IServerPlayer>();

        public GoreServer(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            channel = sapi.Network.GetChannel(GoreIds.Channel);
        }

        private Action<GoreShotContext> shotHandler;
        private Action<GoreExplosionContext> explosionHandler;

        public void Start()
        {
            shotHandler = OnShot;
            explosionHandler = OnExplosion;
            GoreServerHooks.ShotHandler = shotHandler;
            // review-2026-12: += / -= (was =): the explosion hook is a multicast that W2's scorch listener (DecalNet) shares
            GoreServerHooks.ExplosionHandler += explosionHandler;
        }

        public void Stop()
        {
            // Only clear what is ours (a later server start in the same process re-sets them).
            if (GoreServerHooks.ShotHandler == shotHandler) GoreServerHooks.ShotHandler = null;
            if (explosionHandler != null) GoreServerHooks.ExplosionHandler -= explosionHandler;
            shotHandler = null;
            explosionHandler = null;
        }

        // ------------------------------------------------------------------ bullets

        private void OnShot(GoreShotContext ctx)
        {
            GoreServerConfig cfg = GoreSettings.Server;
            if (ctx == null || ctx.Stats == null) return;   // not gated on GoreEnabled: steel / gel / melon targets are not gore (the docs say so)
            CaliberProfile profile = CaliberProfileTable.Current.For(ctx.Stats.Base?.Caliber, ctx.Stats.Ammo?.Type);
            GoreMaterialTable materials = GoreMaterialTable.Current;
            if (Debug.Client.AutoShotSystem.Active)   // dev harness only: what the resolver handed over
                sapi.Logger.Notification("[ModernArsenal] gore ctx: entities {0} (accepted {1}), blocks {2}, caliber {3}", ctx.Entities.Count, ctx.Entities.FindAll(x => x.Accepted).Count, ctx.Blocks.Count, ctx.Stats.Base?.Caliber);

            IGoreTargetsServer tg = GoreServerServices.Targets;
            if (tg != null && ctx.Blocks.Count > 0)
            {
                // review-2026-12: once per shot (the targets group the pellets per block: one packet / ding per target per shot)
                try { tg.OnShot(ctx, profile); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gore-target", "Target hit handling failed", e); }
            }

            if (!cfg.GoreEnabled) return;   // everything below is blood, wounds and dismemberment

            IGoreBodyServer body = GoreServerServices.Body;
            var hits = new List<GoreHitFx>(ctx.Entities.Count);
            double pointBlank = cfg.PointBlankDistance;
            int woundsAdded = 0;
            foreach (GoreEntityHit eh in ctx.Entities)
            {
                if (eh.Entity == null || !(eh.Accepted || eh.Corpse) || eh.Pellets.Count == 0) continue;
                GoreMaterial mat = materials.Resolve(eh.Entity);
                if (mat == null) continue;

                GoreBodyOutcome outcome = GoreBodyOutcome.None;
                if (body != null)
                {
                    try { outcome = body.OnBulletHit(ctx, eh, profile, mat) ?? GoreBodyOutcome.None; }
                    catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gore-body", "Body damage handling failed (fx continues)", e); outcome = GoreBodyOutcome.None; }
                    woundsAdded += outcome.WoundsAdded;
                }

                int n = eh.Pellets.Count;
                var hf = new GoreHitFx
                {
                    EntityId = eh.Entity.EntityId,
                    Material = mat.Code,
                    Pellets = new float[n * 6],
                    PelletFlags = new byte[n],
                    Damage = eh.Damage,
                    PosX = eh.Entity.Pos.X, PosY = eh.Entity.Pos.InternalY, PosZ = eh.Entity.Pos.Z,
                };
                var exits = new List<float>();
                bool nextPenetrates = false;
                for (int i = 0; i < n; i++)
                {
                    GorePelletHit p = eh.Pellets[i];
                    int o = i * 6;
                    hf.Pellets[o] = (float)p.HitRel.X; hf.Pellets[o + 1] = (float)p.HitRel.Y; hf.Pellets[o + 2] = (float)p.HitRel.Z;
                    hf.Pellets[o + 3] = (float)p.Dir.X; hf.Pellets[o + 4] = (float)p.Dir.Y; hf.Pellets[o + 5] = (float)p.Dir.Z;
                    GorePelletFlags f = GorePelletFlags.None;
                    if (p.Head) f |= GorePelletFlags.Head;
                    if (ctx.ShooterPredicts && !eh.Corpse && p.PenetrationIndex == 0 && !(eh.Entity is EntityPlayer)) f |= GorePelletFlags.Predicted;
                    if (p.Distance < pointBlank) f |= GorePelletFlags.PointBlank;

                    Vec3d exit = outcome.Exits != null && i < outcome.Exits.Length ? outcome.Exits[i] : null;
                    if (exit == null && (outcome.Exits == null)) exit = EstimateExit(eh.Entity, p, profile, ctx, eh, i);
                    if (exit != null)
                    {
                        f |= GorePelletFlags.Exit;
                        exits.Add((float)exit.X); exits.Add((float)exit.Y); exits.Add((float)exit.Z);
                    }
                    hf.PelletFlags[i] = (byte)f;
                    nextPenetrates |= p.PenetrationIndex > 0;
                }
                if (exits.Count > 0) hf.Exits = exits.ToArray();

                GoreHitFlags flags = GoreHitFlags.None;
                if (eh.Killed) flags |= GoreHitFlags.Killed;
                if (eh.AnyHead) flags |= GoreHitFlags.Headshot;
                if (outcome.Gibbed) flags |= GoreHitFlags.Gibbed;
                if (outcome.HeadBurst) flags |= GoreHitFlags.HeadBurst;
                if (eh.Corpse) flags |= GoreHitFlags.Corpse;
                if (eh.Entity is EntityPlayer) flags |= GoreHitFlags.Player;
                hf.Flags = (byte)flags;
                if (outcome.Severed != null && outcome.Severed.Length > 0) hf.Severed = outcome.Severed;
                hits.Add(hf);
            }
            if (hits.Count == 0) return;

            var pkt = new GoreFxPacket
            {
                ShooterId = ctx.Shooter?.Entity?.EntityId ?? 0,
                Cause = (byte)GoreCause.Bullet,
                Seed = sapi.World.Rand.Next(),
                OriginX = ctx.Origin.X, OriginY = ctx.Origin.Y, OriginZ = ctx.Origin.Z,
                Caliber = (byte)profile.Class,
                Hits = hits.ToArray(),
            };
            Send(pkt, ctx.Origin, ctx.Shooter);
            if (Debug.Client.AutoShotSystem.Active)   // dev harness only: one line per gore shot so the screenshot runs can be checked against the server
                sapi.Logger.Notification("[ModernArsenal] gore shot: {0} entities, class {1}, killed {2}, head {3}, exits {4}, wounds +{5}", hits.Count, profile.Class, hits.Exists(h => (h.Flags & (byte)GoreHitFlags.Killed) != 0), hits.Exists(h => (h.Flags & (byte)GoreHitFlags.Headshot) != 0), hits.Exists(h => h.Exits != null), woundsAdded);
        }

        /// <summary>
        /// Exit estimate when no body service supplies one: the ray leaves the entity's selection box at the far side. The round exits
        /// when the body is thinner than the profile's ExitThickness along the shot (pistols only through thin parts), or when the same
        /// pellet went on into another entity (it penetrated this one).
        /// </summary>
        private static Vec3d EstimateExit(Entity e, GorePelletHit p, CaliberProfile profile, GoreShotContext ctx, GoreEntityHit eh, int idx)
        {
            if (profile.ExitThickness <= 0f) return null;
            Cuboidf sb = e.SelectionBox;
            if (sb == null) return null;
            double tExit = double.MaxValue;
            double hx = p.HitRel.X, hy = p.HitRel.Y, hz = p.HitRel.Z;
            Slab(hx, p.Dir.X, sb.X1, sb.X2, ref tExit);
            Slab(hy, p.Dir.Y, sb.Y1, sb.Y2, ref tExit);
            Slab(hz, p.Dir.Z, sb.Z1, sb.Z2, ref tExit);
            if (tExit == double.MaxValue || tExit < 0.02) return null;
            bool penetrated = false;
            foreach (GoreEntityHit other in ctx.Entities)
                foreach (GorePelletHit op in other.Pellets)
                    if (op.Pellet == p.Pellet && op.PenetrationIndex > p.PenetrationIndex) penetrated = true;
            if (!penetrated && tExit >= profile.ExitThickness) return null;
            return new Vec3d(hx + p.Dir.X * tExit, hy + p.Dir.Y * tExit, hz + p.Dir.Z * tExit);
        }

        private static void Slab(double h, double d, double lo, double hi, ref double tExit)
        {
            if (Math.Abs(d) < 1e-6) return;
            double t = ((d > 0 ? hi : lo) - h) / d;
            if (t > 1e-4 && t < tExit) tExit = t;
        }

        // ------------------------------------------------------------------ explosions

        private void OnExplosion(GoreExplosionContext ctx)
        {
            GoreServerConfig cfg = GoreSettings.Server;
            if (ctx == null) return;
            IGoreTargetsServer tg = GoreServerServices.Targets;
            if (tg != null)   // targets and scorch are not gore: they work with GoreEnabled false too
            {
                try { tg.OnExplosion(ctx); }
                catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gore-target-blast", "Target explosion handling failed", e); }
            }
            if (!cfg.GoreEnabled) return;

            IGoreBodyServer body = GoreServerServices.Body;
            GoreMaterialTable materials = GoreMaterialTable.Current;
            var hits = new List<GoreHitFx>(ctx.Entities.Count);
            foreach (GoreExplosionHit eh in ctx.Entities)
            {
                if (eh.Entity == null) continue;
                GoreMaterial mat = materials.Resolve(eh.Entity);
                if (mat == null) continue;
                GoreBodyOutcome outcome = GoreBodyOutcome.None;
                if (body != null)
                {
                    try { outcome = body.OnExplosionHit(ctx, eh, mat) ?? GoreBodyOutcome.None; }
                    catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gore-body-blast", "Body explosion handling failed (fx continues)", e); }
                }
                Entity ent = eh.Entity;
                Cuboidf sb = ent.SelectionBox;
                float midY = sb != null ? (sb.Y1 + sb.Y2) * 0.5f : 0.8f;
                double ex = ent.Pos.X - ctx.Center.X, ey = ent.Pos.InternalY + midY - ctx.Center.Y, ez = ent.Pos.Z - ctx.Center.Z;
                double len = Math.Sqrt(ex * ex + ey * ey + ez * ez);
                if (len < 1e-4) { ex = 0; ey = 1; ez = 0; len = 1; }
                ex /= len; ey /= len; ez /= len;
                GoreHitFlags flags = GoreHitFlags.None;
                if (eh.Killed) flags |= GoreHitFlags.Killed;
                if (outcome.Gibbed) flags |= GoreHitFlags.Gibbed;
                if (outcome.HeadBurst) flags |= GoreHitFlags.HeadBurst;
                if (ent is EntityPlayer) flags |= GoreHitFlags.Player;
                float strength = Math.Max(0.15f, eh.Falloff);
                hits.Add(new GoreHitFx
                {
                    EntityId = ent.EntityId,
                    Material = mat.Code,
                    // one "pellet" at the body centre flung away from the blast
                    Pellets = new[] { 0f, midY, 0f, (float)ex, (float)ey, (float)ez },
                    PelletFlags = new byte[] { (byte)(GorePelletFlags.Exit) },
                    Exits = new[] { 0f, midY, 0f },
                    Damage = eh.Damage,
                    Flags = (byte)flags,
                    Severed = outcome.Severed != null && outcome.Severed.Length > 0 ? outcome.Severed : null,
                    ImpulseX = (float)ex * strength, ImpulseY = (float)ey * strength, ImpulseZ = (float)ez * strength,
                    PosX = ent.Pos.X, PosY = ent.Pos.InternalY, PosZ = ent.Pos.Z,
                });
            }
            // Always send (even without entity hits): clients draw gib splats / the W1 part of the blast from it only when hits exist.
            if (hits.Count == 0) return;
            var pkt = new GoreFxPacket
            {
                ShooterId = ctx.Shooter?.EntityId ?? 0,
                Cause = (byte)GoreCause.Explosion,
                Seed = sapi.World.Rand.Next(),
                OriginX = ctx.Center.X, OriginY = ctx.Center.Y, OriginZ = ctx.Center.Z,
                Caliber = (byte)CaliberClass.Explosive,
                Radius = ctx.InjureRadius,
                Hits = hits.ToArray(),
            };
            Send(pkt, ctx.Center, null);
        }

        // ------------------------------------------------------------------ send

        /// <summary>To every playing player within FxBroadcastRange of the origin or of one of the hit entities (the shooter included).</summary>
        private void Send(GoreFxPacket pkt, Vec3d origin, IServerPlayer shooter)
        {
            float range = GoreSettings.Server.FxBroadcastRange;
            double r2 = (double)range * range;
            targets.Clear();
            foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
            {
                if (!(pl is IServerPlayer sp) || sp.Entity == null || sp.ConnectionState != EnumClientState.Playing) continue;
                bool near = sp == shooter || sp.Entity.Pos.SquareDistanceTo(origin) <= r2;
                if (!near && pkt.Hits != null)
                    foreach (GoreHitFx h in pkt.Hits)
                    {
                        // review-2026-12: dy too (a player far below / in another dimension band is not near)
                        double dx = sp.Entity.Pos.X - h.PosX, dy = sp.Entity.Pos.InternalY - h.PosY, dz = sp.Entity.Pos.Z - h.PosZ;
                        if (dx * dx + dy * dy + dz * dz <= r2) { near = true; break; }
                    }
                if (near) targets.Add(sp);
            }
            if (targets.Count > 0) channel.SendPacket(pkt, targets.ToArray());
        }
    }
}
