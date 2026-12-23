using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Fx
{
    /// <summary>
    /// W1 OWNED. Builds the <see cref="GoreShotContext"/> for ShotResolver.Resolve (the resolver only calls these small static
    /// methods, so the edit in the hot file stays tiny). <see cref="Begin"/> returns null when nobody listens: the resolver then does
    /// no gore work at all and allocates nothing.
    /// </summary>
    public static class ShotGoreContext
    {
        public static GoreShotContext Begin(ICoreServerAPI sapi, IServerPlayer shooter, FirearmStats stats, Vec3d origin)
        {
            if (!GoreServerHooks.Active) return null;
            return new GoreShotContext { Sapi = sapi, Shooter = shooter, Stats = stats, Origin = origin.Clone() };
        }

        private static GoreEntityHit Find(GoreShotContext ctx, Entity e)
        {
            List<GoreEntityHit> l = ctx.Entities;
            for (int i = 0; i < l.Count; i++) if (l[i].Entity == e) return l[i];
            return null;
        }

        /// <summary>One pellet struck <paramref name="target"/> (called per penetration step).</summary>
        public static void Pellet(GoreShotContext ctx, Entity target, EntitySelection esel, Vec3d hitWorld, Vec3d dir, bool head, int penetrationIndex, double dist, int pellet, float dmg)
        {
            GoreEntityHit h = Find(ctx, target);
            if (h == null)
            {
                h = new GoreEntityHit { Entity = target, WasAlive = target.Alive };
                ctx.Entities.Add(h);
            }
            h.Pellets.Add(new GorePelletHit
            {
                HitWorld = hitWorld.Clone(),
                HitRel = esel.HitPosition.Clone(),
                Dir = dir.Clone(),
                Head = head,
                PenetrationIndex = penetrationIndex,
                Distance = dist,
                Pellet = pellet,
                Damage = dmg,
                Model = (esel as PreciseEntitySelection)?.Model,
            });
        }

        /// <summary>A pellet stopped on a block (no entity on that ray, or it flew on through the bodies).</summary>
        public static void Block(GoreShotContext ctx, BlockTraceResult bt, Vec3d dir, int pellet)
        {
            if (bt?.BlockSel == null) return;
            ctx.Blocks.Add(new GoreBlockHit
            {
                Pos = bt.BlockSel.Position.Copy(),
                Face = bt.BlockSel.Face,
                HitWorld = bt.End.Clone(),
                Dir = dir.Clone(),
                Pellet = pellet,
                Distance = bt.Distance,
            });
        }

        /// <summary>The damage result of one entity (after ReceiveDamage). Rejected hits (PvP off, invulnerable) get no gore.</summary>
        public static void Result(GoreShotContext ctx, Entity target, float dmg, bool accepted, bool wasAlive)
        {
            GoreEntityHit h = Find(ctx, target);
            if (h == null) return;
            h.Damage = dmg;
            h.Accepted = accepted;
            h.WasAlive = wasAlive;
            h.Killed = accepted && wasAlive && !target.Alive;
        }

        private static bool IsCorpse(Entity e)
        {
            if (e == null || e.Alive || !e.IsInteractable || e is EntityItem || e is EntityPlayer) return false;
            if (e.State == EnumEntityState.Despawned || !(e is EntityAgent)) return false;
            return GoreMaterialTable.Current.Resolve(e) != null;
        }

        /// <summary>
        /// Dead bodies on the pellet rays (up to where the round ended): gore only, no damage, they never stop the round. One
        /// <see cref="GoreEntityHit"/> with <c>Corpse = true</c> per body.
        /// </summary>
        public static void CorpsePass(IWorldAccessor world, GoreShotContext ctx, Vec3d origin, Vec3d[] dirs, ShotOutcome outcome, long shooterId)
        {
            if (outcome?.Ends == null || dirs == null) return;
            // review-2026-12: corpses only matter for gore (W1 drops the result when it is off), and nobody sees a corpse spray
            // beyond FxBroadcastRange: no chunk scan at all when gore is off, and the scan never reaches past that range
            GoreServerConfig cfg = GoreSettings.Server;
            if (!cfg.GoreEnabled) return;
            double range = Math.Max(1.0, cfg.FxBroadcastRange);
            double widest = 0;
            for (int i = 0; i < dirs.Length; i++)
                if (outcome.Ends[i] != null) widest = Math.Max(widest, Math.Min(range, origin.DistanceTo(outcome.Ends[i])));
            if (widest <= 0.1) return;
            var mean = new Vec3d();
            foreach (Vec3d d in dirs) mean.Add(d);
            double ml = mean.Length();
            if (ml < 1e-6) return;
            mean.X /= ml; mean.Y /= ml; mean.Z /= ml;
            double spread = 0;
            foreach (Vec3d d in dirs) spread = Math.Max(spread, d.SubCopy(mean.X, mean.Y, mean.Z).Length());
            double len = widest + spread * widest + 1.0;
            Vec3d mid = origin.AddCopy(mean.X * len * 0.5, mean.Y * len * 0.5, mean.Z * len * 0.5);
            float r = (float)(len * 0.5 + 4.0);
            Entity[] bodies = world.GetEntitiesAround(mid, r, r, IsCorpse);
            if (bodies.Length == 0) return;

            for (int i = 0; i < dirs.Length; i++)
            {
                if (outcome.Ends[i] == null) continue;
                double maxDist = Math.Min(range, origin.DistanceTo(outcome.Ends[i]));
                EntitySelection esel = ShotTracer.TraceEntity(world, origin, dirs[i], maxDist, shooterId, null, bodies);
                if (esel?.Entity == null) continue;
                Entity body = esel.Entity;
                GoreEntityHit h = Find(ctx, body);
                if (h == null)
                {
                    h = new GoreEntityHit { Entity = body, Corpse = true, WasAlive = false };
                    ctx.Entities.Add(h);
                }
                Vec3d hit = ShotTracer.HitPoint(esel);
                h.Pellets.Add(new GorePelletHit
                {
                    HitWorld = hit,
                    HitRel = esel.HitPosition.Clone(),
                    Dir = dirs[i].Clone(),
                    Head = ShotTracer.IsHeadshot(esel),
                    PenetrationIndex = 0,
                    Distance = origin.DistanceTo(hit),
                    Pellet = i,
                    Damage = 0f,
                    Model = (esel as PreciseEntitySelection)?.Model,
                });
            }
        }
    }

    /// <summary>W1 OWNED. The <see cref="GoreExplosionContext"/> helpers for Explosion.Do (same idea as <see cref="ShotGoreContext"/>).</summary>
    public static class ExplosionGoreContext
    {
        public static GoreExplosionContext Begin(IWorldAccessor world, Vec3d pos, float radius, float centerDamage, Entity shooter, Entity projectile)
        {
            if (!GoreServerHooks.Active || !(world.Api is ICoreServerAPI sapi)) return null;
            return new GoreExplosionContext { Sapi = sapi, Center = pos.Clone(), Dimension = (projectile ?? shooter)?.Pos?.Dimension ?? 0, InjureRadius = radius, CenterDamage = centerDamage, Shooter = shooter, Projectile = projectile };
        }

        public static void Record(GoreExplosionContext ctx, Entity e, float dmg, float falloff, double dist, bool wasAlive)
        {
            foreach (GoreExplosionHit x in ctx.Entities) if (x.Entity == e) return;
            ctx.Entities.Add(new GoreExplosionHit { Entity = e, Damage = dmg, Falloff = falloff, Distance = dist, WasAlive = wasAlive, Killed = wasAlive && !e.Alive, Direct = e == ctx.Projectile });
        }

        /// <summary>The rocket direct hit was applied before the blast (it may have killed the entity, which the blast then skips).</summary>
        public static void AddDirectHit(GoreExplosionContext ctx, Entity directHit)
        {
            if (directHit == null) return;
            foreach (GoreExplosionHit x in ctx.Entities) if (x.Entity == directHit) { x.Direct = true; return; }
            ctx.Entities.Add(new GoreExplosionHit { Entity = directHit, Damage = 0f, Falloff = 1f, Distance = 0, WasAlive = true, Killed = !directHit.Alive, Direct = true });
        }
    }
}
