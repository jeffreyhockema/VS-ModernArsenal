using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Shared
{
    // FROZEN CONTRACT: the server-side data the gun / explosion code hands to the gore system, and the service slots the
    // workstreams fill. Flow (docs/GORE_ARCHITECTURE.md §6.1):
    //   ShotResolver.Resolve (W1 edit) --builds--> GoreShotContext --GoreServerHooks.Shot--> W1 GoreServer
    //       -> once per shot: GoreServerServices.Targets.OnShot (W4), the pellets grouped per target block (steel plate, gel, melon)
    //       -> per entity hit: GoreServerServices.Body.OnBulletHit (W3) -> GoreBodyOutcome (wounds, severed, gibbed)
    //       -> W1 builds one GoreFxPacket and sends it to players in range.
    //   Explosion.Do (W1 edit) --> GoreExplosionContext --GoreServerHooks.Explosion--> same pattern (OnExplosionHit / OnExplosion).

    /// <summary>One pellet that struck one entity.</summary>
    public sealed class GorePelletHit
    {
        /// <summary>World hit point (InternalY).</summary>
        public Vec3d HitWorld;
        /// <summary>Hit point relative to entity.Pos (X, InternalY, Z) = EntitySelection.HitPosition.</summary>
        public Vec3d HitRel;
        /// <summary>Normalized shot direction.</summary>
        public Vec3d Dir;
        public bool Head;
        /// <summary>0 = first entity on this pellet's path, 1+ = after penetrating others.</summary>
        public int PenetrationIndex;
        /// <summary>Distance from the shot origin.</summary>
        public double Distance;
        /// <summary>Index of the pellet in the shot (0..pellets-1).</summary>
        public int Pellet;
        /// <summary>Damage this pellet contributed (before player / armour multipliers).</summary>
        public float Damage;
        /// <summary>
        /// v0.5 precise hits: the bullet trace's model hit (struck element, side, surface point), or null (box hit / PreciseHits
        /// off). The body code places the wound from it directly instead of raycasting again.
        /// </summary>
        public ModernArsenal.Firearms.Ballistics.EntityModelHit Model;
    }

    public sealed class GoreEntityHit
    {
        public Entity Entity;
        public readonly List<GorePelletHit> Pellets = new List<GorePelletHit>();
        /// <summary>Total damage passed to ReceiveDamage (0 for corpse hits).</summary>
        public float Damage;
        /// <summary>ReceiveDamage returned true (false: PvP off, invulnerable, creative...). Rejected hits get no gore.</summary>
        public bool Accepted;
        public bool WasAlive;
        public bool Killed;
        /// <summary>The entity was already dead (traced by the gore corpse pass, no damage dealt).</summary>
        public bool Corpse;
        public bool AnyHead
        {
            get { foreach (GorePelletHit p in Pellets) if (p.Head) return true; return false; }
        }
    }

    public sealed class GoreBlockHit
    {
        public BlockPos Pos;
        public BlockFacing Face;
        /// <summary>World hit point on the block face.</summary>
        public Vec3d HitWorld;
        public Vec3d Dir;
        public int Pellet;
        public double Distance;
    }

    public sealed class GoreShotContext
    {
        public ICoreServerAPI Sapi;
        public IServerPlayer Shooter;
        /// <summary>The computed stats of the shot (Caliber via Stats.Base.Caliber, ammo type via Stats.Ammo.Type, Damage, Pellets, Penetration).</summary>
        public FirearmStats Stats;
        public Vec3d Origin;
        public readonly List<GoreEntityHit> Entities = new List<GoreEntityHit>();
        public readonly List<GoreBlockHit> Blocks = new List<GoreBlockHit>();
        /// <summary>Per pellet: true when the shooter's client predicted an entity hit FX on it (it always does for non-players).</summary>
        public bool ShooterPredicts = true;
    }

    public sealed class GoreExplosionHit
    {
        public Entity Entity;
        public float Damage;
        /// <summary>1 at the blast centre, 0 at the edge (Explosion.DamageOne).</summary>
        public float Falloff;
        public double Distance;
        public bool WasAlive;
        public bool Killed;
        /// <summary>The rocket itself struck this entity (MAEntityRocket direct hit).</summary>
        public bool Direct;
    }

    public sealed class GoreExplosionContext
    {
        public ICoreServerAPI Sapi;
        public Vec3d Center;
        /// <summary>Dimension of the blast (the rocket's or the shooter's); block scans must look there, not in dimension 0.</summary>
        public int Dimension;
        public float InjureRadius;
        public float CenterDamage;
        /// <summary>Responsible entity (may be null), and the rocket / grenade (may be null).</summary>
        public Entity Shooter;
        public Entity Projectile;
        public readonly List<GoreExplosionHit> Entities = new List<GoreExplosionHit>();
    }

    /// <summary>What the body system did to one entity (W3 -> W1, packed into GoreHitFx).</summary>
    public sealed class GoreBodyOutcome
    {
        public static readonly GoreBodyOutcome None = new GoreBodyOutcome();
        public string[] Severed;
        public bool Gibbed;
        /// <summary>v0.4: a head burst this event (the head is in Severed too; clients add the big burst spray).</summary>
        public bool HeadBurst;
        public int WoundsAdded;
        /// <summary>Per pellet (same order as GoreEntityHit.Pellets): the round exited; exit point relative to entity.Pos (null = no exit).</summary>
        public Vec3d[] Exits;
    }

    /// <summary>W3 implements (server). Called once per hit entity, AFTER damage was applied, on the server main thread.</summary>
    public interface IGoreBodyServer
    {
        /// <summary>Places wounds (WatchedAttributes), decides exits, severing and gibbing, spawns gib entities, adjusts the harvest share.</summary>
        GoreBodyOutcome OnBulletHit(GoreShotContext shot, GoreEntityHit hit, CaliberProfile profile, GoreMaterial material);
        GoreBodyOutcome OnExplosionHit(GoreExplosionContext blast, GoreExplosionHit hit, GoreMaterial material);
    }

    /// <summary>W4 implements (server). Reactive targets (steel plate, gel, melon, dummy reset).</summary>
    public interface IGoreTargetsServer
    {
        /// <summary>
        /// review-2026-12: ONE shot's block hits (<see cref="GoreShotContext.Blocks"/>), called once per shot. The pellets that struck the
        /// same reactive block are handed to it together (one packet, one ding per target per shot; was one per pellet). Hits of
        /// separate shots are never merged.
        /// </summary>
        void OnShot(GoreShotContext shot, CaliberProfile profile);
        /// <summary>An explosion happened (targets in range topple / burst).</summary>
        void OnExplosion(GoreExplosionContext blast);
    }

    /// <summary>Implemented by block entities (or blocks) that react to bullets; W4's targets implement it, W4's IGoreTargetsServer routes to it.</summary>
    public interface IShotReactive
    {
        /// <summary>Every pellet of one shot that struck this block, in pellet order (at least one).</summary>
        void OnShotHits(GoreShotContext shot, IReadOnlyList<GoreBlockHit> hits, CaliberProfile profile);
    }

    /// <summary>Implemented by block entities that react to explosions in range.</summary>
    public interface IExplosionReactive
    {
        /// <param name="strength">0..1 (1 at the centre) at this block.</param>
        void OnExplosionNear(GoreExplosionContext blast, float strength);
    }

    /// <summary>SERVER service slots (set in the workstream modules' StartServerSide, cleared in Dispose). Null = feature absent.</summary>
    public static class GoreServerServices
    {
        public static IGoreBodyServer Body;
        public static IGoreTargetsServer Targets;
    }

    /// <summary>
    /// SERVER entry points called by the gun / explosion code (W1 edits ShotResolver and Explosion to call these). The handlers
    /// are set by W1's GoreServer. Never throws: every call is guarded (SafeRun.Warn), a broken gore system never breaks a shot.
    /// </summary>
    public static class GoreServerHooks
    {
        public static Action<GoreShotContext> ShotHandler;
        public static Action<GoreExplosionContext> ExplosionHandler;

        /// <summary>True when somebody listens (the gun code skips building the context otherwise). Not tied to GoreEnabled: the same context feeds the steel / gel / melon targets, which are not gore.</summary>
        public static bool Active => ShotHandler != null;

        public static void Shot(GoreShotContext ctx)
        {
            Action<GoreShotContext> h = ShotHandler;
            if (h == null || ctx == null) return;
            try { h(ctx); }
            catch (Exception e) { SafeRun.Warn(ctx.Sapi?.Logger, GoreIds.CtxServerShot, "Gore shot handling failed (shot unaffected)", e); }
        }

        /// <summary>
        /// review-2026-12: every listener of the multicast (W1 gore, W2 scorch marks) runs in its own try, so a throw in one never
        /// silences the others (scorch marks are not gore and must not depend on W1).
        /// </summary>
        public static void Explosion(GoreExplosionContext ctx)
        {
            Action<GoreExplosionContext> h = ExplosionHandler;
            if (h == null || ctx == null) return;
            foreach (Delegate d in h.GetInvocationList())
            {
                try { ((Action<GoreExplosionContext>)d)(ctx); }
                catch (Exception e) { SafeRun.Warn(ctx.Sapi?.Logger, GoreIds.CtxServerExplosion, "Gore explosion handling failed (blast unaffected)", e); }
            }
        }
    }
}
