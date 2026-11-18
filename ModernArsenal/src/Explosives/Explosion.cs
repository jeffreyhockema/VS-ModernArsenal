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
            Entity shooter, Entity projectile = null, string soundPath = null, string shooterUid = null)
        {
            if (world == null || world.Side != EnumAppSide.Server) return;
            ArsenalConfig cfg = ArsenalConfig.Current;
            // A player-caused blast stays player-caused even when the player is offline (shooter == null, uid known).
            string uid = shooterUid ?? (shooter as EntityPlayer)?.PlayerUID;

            // 1) our own damage + knockback
            try { DamageEntities(world, pos, injureRadius, centerDamage * cfg.ExplosionDamageMult, shooter, projectile, uid); }
            catch (Exception e) { world.Logger.Error("[ModernArsenal] Explosion damage failed: {0}", e); }

            // 2) vanilla visuals + sound (+ blocks if allowed). injureRadius 0 => the engine damages nobody.
            bool destroy = cfg.ExplosionsDestroyBlocks && destructionRadius > 0f && BlocksAllowed(world, pos, shooter, uid);
            if (world is IServerWorldAccessor sw)
            {
                try
                {
                    sw.CreateExplosion(pos.AsBlockPos,
                        destroy ? EnumBlastType.RockBlast : EnumBlastType.EntityBlast, // EntityBlast: 12x resistance, radius 1 => breaks ~nothing
                        destroy ? Math.Max(1.0, destructionRadius) : 1.0,
                        0.0, 1f, uid);
                }
                catch (Exception e) { world.Logger.Error("[ModernArsenal] CreateExplosion failed: {0}", e); }
            }

            // 3) our own boom (layered over the vanilla small explosion sound)
            ExplosiveSounds.PlayAt(world, soundPath ?? DefaultSound, pos.X, pos.Y, pos.Z, 96f, 1f);
        }

        /// <summary>
        /// When a player caused the blast, destruction is refused inside land claims they cannot build in, and refused outright
        /// when that player is not online (the claim check cannot be made).
        /// </summary>
        private static bool BlocksAllowed(IWorldAccessor world, Vec3d pos, Entity shooter, string uid)
        {
            if (uid == null && !(shooter is EntityPlayer)) return true;
            IPlayer player = (shooter as EntityPlayer)?.Player;
            if (player == null) return false;
            return world.Claims.TestAccess(player, pos.AsBlockPos, EnumBlockAccessFlags.BuildOrBreak) == EnumWorldAccessResponse.Granted;
        }

        /// <summary>The thrower's entity, only when that player is online and playing; null otherwise (also for non-player owners without a cached entity).</summary>
        public static Entity ResolveOnline(IWorldAccessor world, string uid, Entity cached)
        {
            if (uid == null) return cached;
            if (world.PlayerByUid(uid) is IServerPlayer sp && sp.ConnectionState == EnumClientState.Playing && sp.Entity != null) return sp.Entity;
            return null;
        }

        private static void DamageEntities(IWorldAccessor world, Vec3d center, float radius, float centerDamage, Entity shooter, Entity projectile, string uid)
        {
            if (radius <= 0f || centerDamage <= 0f) return;
            Vec3d origin = center.AddCopy(0, 0.1, 0);

            Entity[] around = world.GetEntitiesAround(center, radius + 2f, radius + 2f, e => e.Alive && e.IsInteractable);
            foreach (Entity e in around)
            {
                if (e == projectile) continue;
                Cuboidf sb = e.SelectionBox;
                if (sb == null) continue;
                Cuboidd box = sb.ToDouble().Translate(e.Pos.X, e.Pos.Y, e.Pos.Z);
                double dist = box.ShortestDistanceFrom(center.X, center.Y, center.Z);
                if (dist >= radius) continue;

                // line of sight: any of centre / head / feet sample points must be unobstructed
                Vec3d mid = new Vec3d((box.X1 + box.X2) / 2, (box.Y1 + box.Y2) / 2, (box.Z1 + box.Z2) / 2);
                if (!HasLineOfSight(world, origin, mid)
                    && !HasLineOfSight(world, origin, new Vec3d(mid.X, box.Y2 - 0.1, mid.Z))
                    && !HasLineOfSight(world, origin, new Vec3d(mid.X, box.Y1 + 0.1, mid.Z))) continue;

                float falloff = 1f - (float)(dist / radius);   // linear: 1 at the blast, 0 at the edge
                float dmg = centerDamage * falloff * (e is EntityPlayer ? ArsenalConfig.Current.PlayerDamageMult : 1f);
                if (dmg < 0.05f) continue;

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
                    && !(world.Api as ICoreServerAPI).Server.Config.AllowPvP) continue;
                if (!e.ShouldReceiveDamage(src, dmg)) continue;
                e.ReceiveDamage(src, dmg);

                // Extra shove for non-players (player movement is client-authoritative, so only the built-in knockback applies to them).
                if (!(e is EntityPlayer) && e.Alive)
                {
                    Vec3d dir = mid.SubCopy(center);
                    double len = dir.Length();
                    if (len > 0.01)
                    {
                        double push = 0.5 * falloff / len;
                        e.Pos.Motion.Add(dir.X * push, Math.Abs(dir.Y * push) * 0.5 + 0.12 * falloff, dir.Z * push);
                    }
                }
            }
        }

        /// <summary>True when no collidable block lies on the segment. Liquids/plants (no collision boxes) do not block.</summary>
        public static bool HasLineOfSight(IWorldAccessor world, Vec3d from, Vec3d to)
        {
            BlockSelection bsel = null;
            EntitySelection esel = null;
            world.RayTraceForSelection(from, to, ref bsel, ref esel, SolidFilter(world), e => false);
            return bsel == null;
        }

        public static BlockFilter SolidFilter(IWorldAccessor world)
        {
            return (pos, block) =>
            {
                Cuboidf[] boxes = block.GetCollisionBoxes(world.BlockAccessor, pos);
                return boxes != null && boxes.Length > 0;
            };
        }
    }
}
