using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// Shared explosion. Entity damage is done HERE (vanilla CreateExplosion has no CauseEntity and would bypass PvP);
    /// the vanilla call is used only for visuals/sound/(optional) block damage with injureRadius = 0.
    /// </summary>
    public static class Explosion
    {
        public const string DefaultSound = "modernarsenal:sounds/explosive/explosion";

        /// <summary>SERVER only.</summary>
        /// <param name="shooter">responsible entity (PvP rules apply through DamageSource.CauseEntity); may be null</param>
        /// <param name="projectile">the physical source (rocket/grenade); may be null</param>
        public static void Do(IWorldAccessor world, Vec3d pos, float injureRadius, float centerDamage, float destructionRadius,
            Entity shooter, Entity projectile = null, string soundPath = null, string shooterUid = null, Entity directHit = null)
        {
            if (world == null || world.Side != EnumAppSide.Server) return;
            ArsenalConfig cfg = ArsenalConfig.Current;
            // A player-caused blast stays player-caused even when the player is offline (shooter == null, uid known).
            string uid = shooterUid ?? (shooter as EntityPlayer)?.PlayerUID;

            // gore system (damage visuals): null (and free) when nobody listens
            Gore.Shared.GoreExplosionContext gore = Gore.Fx.ExplosionGoreContext.Begin(world, pos, injureRadius, centerDamage, shooter, projectile);

            // 1) our own damage + knockback
            try { DamageEntities(world, pos, injureRadius, centerDamage * cfg.ExplosionDamageMult * cfg.GlobalDamageMult, shooter, projectile, uid, gore); }
            catch (Exception e) { world.Logger.Warning("[ModernArsenal] Explosion damage failed: {0}", e.Message); }
            if (gore != null) { Gore.Fx.ExplosionGoreContext.AddDirectHit(gore, directHit); Gore.Shared.GoreServerHooks.Explosion(gore); }

            BlastSuppression.Notify(world, pos, injureRadius, shooter);   // v052-underfire: players near the blast are suppressed (visual only)

            // 2) vanilla visuals + sound (+ blocks if allowed). injureRadius 0 => the engine damages nobody.
            string blockMode = BlastRules.NormalizeMode(cfg.ExplosionBlockDamage);
            // "all": the vanilla RockBlast (whole-blast land-claim check, and no blast at all when it reaches a reinforced block or a protected container). "material": our own per-block crater below; the vanilla call stays cosmetic.
            bool destroy = blockMode == BlastRules.ModeAll && destructionRadius > 0f && BlocksAllowed(world, pos, shooter, uid, destructionRadius)
                && !(world is IServerWorldAccessor psw && BlockDestruction.BlastReachesProtected(psw, pos, destructionRadius, cfg.ExplosionProtectContainers));
            if (world is IServerWorldAccessor sw)
            {
                try
                {
                    sw.CreateExplosion(pos.AsBlockPos,
                        destroy ? EnumBlastType.RockBlast : EnumBlastType.EntityBlast, // EntityBlast: 12x resistance, radius 1 => breaks ~nothing
                        destroy ? Math.Max(1.0, destructionRadius) : 1.0,
                        0.0, 1f, uid);
                }
                catch (Exception e) { world.Logger.Warning("[ModernArsenal] CreateExplosion failed: {0}", e.Message); }
            }

            if (blockMode == BlastRules.ModeMaterial && destructionRadius > 0f && world is IServerWorldAccessor msw)
            {
                try { BlockDestruction.Apply(msw, pos, destructionRadius, shooter, uid); }
                catch (Exception e) { world.Logger.Warning("[ModernArsenal] Block destruction failed: {0}", e.Message); }
            }

            // 3) our own boom (layered over the vanilla small explosion sound)
            ExplosiveSounds.PlayAt(world, soundPath ?? DefaultSound, pos.X, pos.Y, pos.Z, 96f, 1f);
        }

        /// <summary>
        /// Destruction is refused when ANY land claim intersecting the blast cube (vanilla rays reach 1.2 x radius) denies the
        /// player who caused it, and refused for any claim when the cause is not an online player (the check cannot be made).
        /// </summary>
        private static bool BlocksAllowed(IWorldAccessor world, Vec3d pos, Entity shooter, string uid, float radius)
        {
            int r = (int)Math.Ceiling(radius * 1.2f) + 1;
            BlockPos c = pos.AsBlockPos;
            var box = new Cuboidi(c.X - r, c.Y - r, c.Z - r, c.X + r, c.Y + r, c.Z + r);
            IPlayer player = (shooter as EntityPlayer)?.Player;
            bool playerCaused = uid != null || shooter is EntityPlayer;
            if (playerCaused && player == null) return false;
            foreach (LandClaim claim in world.Claims.All.ToArray())
            {
                if (!claim.Intersects(box)) continue;
                if (!playerCaused) return false;
                if (claim.TestPlayerAccess(player, EnumBlockAccessFlags.BuildOrBreak) == EnumPlayerAccessResult.Denied) return false;
            }
            return true;
        }

        /// <summary>The thrower's entity, only when that player is online and playing; null otherwise (also for non-player owners without a cached entity).</summary>
        public static Entity ResolveOnline(IWorldAccessor world, string uid, Entity cached)
        {
            if (uid == null) return cached;
            if (world.PlayerByUid(uid) is IServerPlayer sp && sp.ConnectionState == EnumClientState.Playing && sp.Entity != null) return sp.Entity;
            return null;
        }

        private static void DamageEntities(IWorldAccessor world, Vec3d center, float radius, float centerDamage, Entity shooter, Entity projectile, string uid, Gore.Shared.GoreExplosionContext gore = null)
        {
            if (radius <= 0f || centerDamage <= 0f) return;
            Vec3d origin = center.AddCopy(0, 0.1, 0);

            Entity[] around = world.GetEntitiesAround(center, radius + 2f, radius + 2f, e => e.Alive && e.IsInteractable);
            bool warned = false;
            foreach (Entity e in around)
            {
                // players still joining have no initialised animation manager: damaging them throws in vanilla health code
                if (e is EntityPlayer jp && !(jp.Player is IServerPlayer jsp && jsp.ConnectionState == EnumClientState.Playing)) continue;
                try { DamageOne(world, e, center, origin, radius, centerDamage, shooter, projectile, uid, gore); }
                catch (Exception ex)
                {
                    if (!warned) { warned = true; world.Logger.Warning("[ModernArsenal] Explosion damage on {0} failed: {1}", e.Code, ex.Message); }
                }
            }
        }

        private static void DamageOne(IWorldAccessor world, Entity e, Vec3d center, Vec3d origin, float radius, float centerDamage, Entity shooter, Entity projectile, string uid, Gore.Shared.GoreExplosionContext gore = null)
        {
            {
                if (e == projectile) return;
                Cuboidf sb = e.SelectionBox;
                if (sb == null) return;
                Cuboidd box = sb.ToDouble().Translate(e.Pos.X, e.Pos.Y, e.Pos.Z);
                double dist = box.ShortestDistanceFrom(center.X, center.Y, center.Z);
                if (dist >= radius) return;

                // line of sight: any of centre / head / feet sample points must be unobstructed
                Vec3d mid = new Vec3d((box.X1 + box.X2) / 2, (box.Y1 + box.Y2) / 2, (box.Z1 + box.Z2) / 2);
                if (!HasLineOfSight(world, origin, mid)
                    && !HasLineOfSight(world, origin, new Vec3d(mid.X, box.Y2 - 0.1, mid.Z))
                    && !HasLineOfSight(world, origin, new Vec3d(mid.X, box.Y1 + 0.1, mid.Z))) return;

                float falloff = 1f - (float)(dist / radius);   // linear: 1 at the blast, 0 at the edge
                float dmg = centerDamage * falloff * (e is EntityPlayer ? ArsenalConfig.Current.PlayerDamageMult : 1f) * Shared.BossRules.Mult(e);   // v06-smallwins: BossDamageMult
                if (dmg < 0.05f) return;

                var src = new DamageSource
                {
                    Source = EnumDamageSource.Explosion,
                    Type = EnumDamageType.BluntAttack,
                    SourceEntity = projectile,
                    // Required so PvP rules / privileges apply to OTHER players. Your own blast always hurts you (like vanilla bombs).
                    CauseEntity = e == shooter ? null : shooter,
                    SourcePos = center.Clone(),
                    KnockbackStrength = 1.5f * falloff + 0.3f,
                    IgnoreInvFrames = true
                };
                // Offline owner: no CauseEntity to filter on, so apply the PvP rule by hand (other players only).
                if (shooter == null && uid != null && e is EntityPlayer pt && pt.PlayerUID != uid
                    && !(world.Api as ICoreServerAPI).Server.Config.AllowPvP) return;
                if (!e.ShouldReceiveDamage(src, dmg)) return;
                bool wasAlive = e.Alive;
                bool accepted = e.ReceiveDamage(src, dmg);
                if (gore != null && accepted) Gore.Fx.ExplosionGoreContext.Record(gore, e, dmg, falloff, dist, wasAlive);

                // Extra shove for non-players (player movement is client-authoritative, so only the built-in knockback applies to them).
                if (!(e is EntityPlayer) && e.Alive)
                {
                    Vec3d dir = mid.SubCopy(center);
                    double len = dir.Length();
                    if (len > 0.01)
                    {
                        double push = 0.5 * falloff / len * GameMath.Clamp(1f - (e.Properties?.KnockbackResistance ?? 0f), 0f, 1f);
                        if (push <= 0) return;
                        e.Pos.Motion.Add(dir.X * push, Math.Abs(dir.Y * push) * 0.5 + 0.12 * falloff, dir.Z * push);
                    }
                }
            }
        }

        /// <summary>True when no collidable block lies on the segment. Liquids/plants (no collision boxes) do not block.</summary>
        public static bool HasLineOfSight(IWorldAccessor world, Vec3d from, Vec3d to, bool seeThrough = false)
        {
            BlockSelection bsel = null;
            EntitySelection esel = null;
            world.RayTraceForSelection(from, to, ref bsel, ref esel, SolidFilter(world, seeThrough), e => false);
            return bsel == null;
        }

        public static BlockFilter SolidFilter(IWorldAccessor world, bool seeThrough = false)
        {
            return (pos, block) =>
            {
                if (seeThrough && (block.BlockMaterial == EnumBlockMaterial.Glass || block.BlockMaterial == EnumBlockMaterial.Leaves
                    || block.BlockMaterial == EnumBlockMaterial.Plant)) return false;
                Cuboidf[] boxes = block.GetCollisionBoxes(world.BlockAccessor, pos);
                return boxes != null && boxes.Length > 0;
            };
        }
    }
}
