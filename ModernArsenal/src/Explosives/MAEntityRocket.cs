using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// RPG rocket. Physics (gravity, block collision) comes from the passivephysics behavior (entities/rocket.json,
    /// gravityFactor = "low gravity"). The SERVER decides everything gameplay related: it sweeps a ray from the previous to the
    /// current position every tick (the rocket moves ~1 block per tick, so plain collision callbacks would tunnel through
    /// entities), applies the 40 point direct hit and then the blast. The CLIENT only does the smoke trail and the looping sound.
    /// The trail is spawned per render frame from the drawn position (<see cref="RocketTrail"/>), not per game tick: the client Pos
    /// is interpolated in the render loop, so tick-time positions were up to a few blocks off the drawn rocket.
    /// </summary>
    public class MAEntityRocket : Entity
    {
        private const int LifetimeMs = 6000;      // self-destruct
        private const int ShooterGraceMs = 200;   // the muzzle is inside the shooter's hitbox
        private const string AttrFiredBy = "ma:firedBy";
        private const string AttrFiredByUid = "ma:firedByUid";

        // Tunables; entities/rocket.json "attributes" may override (blastInjureRadius, blastDamage, blastDestructionRadius, directDamage).
        private float directDamage = 40f, blastDamage = 30f, injureRadius = 5f, destructionRadius = 3f;

        private long launchMs;
        private bool exploded;
        private Entity firedBy;
        private Vec3d lastPos;
        private readonly Vec3d velocity = new Vec3d();   // last non-zero motion (collision zeroes Pos.Motion before we see it)

        // client only
        private ILoadedSound loopSound;
        private bool soundTried;
        private RocketTrail trail;

        public override bool IsInteractable => false;
        /// <summary>No sideways swivel from the shape renderer (it would bank the rocket in turns of the interpolated path).</summary>
        public override bool CanSwivel => false;

        /// <summary>Set by <see cref="ExplosivesApi.LaunchRocket"/> before the entity is spawned.</summary>
        public Entity FiredBy
        {
            get => firedBy;
            set
            {
                firedBy = value;
                if (value == null) return;
                WatchedAttributes.SetLong(AttrFiredBy, value.EntityId);
                if (value is EntityPlayer ep) WatchedAttributes.SetString(AttrFiredByUid, ep.PlayerUID);
            }
        }

        public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
        {
            base.Initialize(properties, api, InChunkIndex3d);
            launchMs = World.ElapsedMilliseconds - Attributes.GetLong("ma:rocketAgeMs", 0);   // a rocket whose chunk reloads keeps its age
            lastPos = Pos.XYZ.Clone();

            JsonObject at = properties?.Attributes;
            if (at != null)
            {
                directDamage = at["directDamage"].AsFloat(directDamage);
                blastDamage = at["blastDamage"].AsFloat(blastDamage);
                injureRadius = at["blastInjureRadius"].AsFloat(injureRadius);
                destructionRadius = at["blastDestructionRadius"].AsFloat(destructionRadius);
            }

            if (api is ICoreClientAPI capi)
            {
                trail = new RocketTrail(capi, this);
                capi.Event.RegisterRenderer(trail, EnumRenderStage.Opaque, "ma-rockettrail");
            }
        }

        private string FiredByUid => WatchedAttributes.GetString(AttrFiredByUid, null);

        /// <summary>Player owners resolve only while online (never a stale entity of a disconnected player); null otherwise.</summary>
        private Entity ResolveShooter()
        {
            string uid = FiredByUid;
            if (uid != null)
            {
                firedBy = Explosion.ResolveOnline(World, uid, null);
                return firedBy;
            }
            if (firedBy == null || !firedBy.Alive)
            {
                long id = WatchedAttributes.GetLong(AttrFiredBy, 0);
                if (id != 0) firedBy = World.GetEntityById(id) ?? firedBy;
            }
            return firedBy;
        }

        public override void OnGameTick(float dt)
        {
            base.OnGameTick(dt);
            if (ShouldDespawn || exploded) return;

            if (World.Side == EnumAppSide.Server)
            {
                // v06-reliability: an exception in a ticking entity would re-run every tick; a failing rocket is removed instead
                try { ServerTick(); }
                catch (Exception e)
                {
                    ModernArsenal.Shared.SafeRun.Warn(World.Logger, "server.rocket-tick", "Rocket tick failed, rocket removed", e);
                    exploded = true;
                    Die();
                }
            }
            else ClientTick();
        }

        // ------------------------------------------------------------------ server

        private void ServerTick()
        {
            Vec3d cur = Pos.XYZ;
            Vec3d m = Pos.Motion;
            if (m.LengthSq() > 1e-8) velocity.Set(m.X, m.Y, m.Z);

            Orient(velocity);

            long age = World.ElapsedMilliseconds - launchMs;
            Attributes.SetLong("ma:rocketAgeMs", age);
            if (age >= LifetimeMs) { Detonate(cur); return; }

            double vlen = velocity.Length();
            if (vlen < 1e-6) { Detonate(cur); return; }   // stopped dead (e.g. hit something the sweep missed)

            // Sweep previous -> current (+ a short look-ahead so we trigger just before touching the wall).
            Vec3d to = cur.AddCopy(velocity.X / vlen * 0.4, velocity.Y / vlen * 0.4, velocity.Z / vlen * 0.4);
            Entity shooter = ResolveShooter();
            bool grace = age < ShooterGraceMs;

            BlockSelection bsel = null;
            EntitySelection esel = null;
            World.RayTraceForSelection(lastPos, to, ref bsel, ref esel,
                Explosion.SolidFilter(World),
                e => e.EntityId != EntityId && e is EntityAgent && e.Alive && e.IsInteractable && !(grace && shooter != null && e.EntityId == shooter.EntityId));
            lastPos = cur.Clone();

            if (esel?.Entity != null)
            {
                Vec3d hit = esel.Position.AddCopy(esel.HitPosition);
                try { DirectHit(esel.Entity, shooter); }
                catch (Exception ex) { World.Logger.Warning("[ModernArsenal] Rocket direct hit failed: {0}", ex.Message); }
                Detonate(BackOff(hit), esel.Entity);
            }
            else if (bsel != null)
            {
                Vec3d hit = bsel.FullPosition.Clone();
                if (bsel.Face != null) hit.Add(bsel.Face.Normali.X * 0.2, bsel.Face.Normali.Y * 0.2, bsel.Face.Normali.Z * 0.2);
                Detonate(hit);
            }
        }

        /// <summary>Safety net: physics reported a collision the sweep did not catch.</summary>
        public override void OnCollided()
        {
            if (World.Side != EnumAppSide.Server || exploded || ShouldDespawn) return;
            if (World.ElapsedMilliseconds - launchMs < 50) return;   // spawned touching something; let the sweep decide
            Detonate(Pos.XYZ.Clone());
        }

        private Vec3d BackOff(Vec3d p)
        {
            double l = velocity.Length();
            if (l < 1e-6) return p;
            return p.AddCopy(-velocity.X / l * 0.2, -velocity.Y / l * 0.2, -velocity.Z / l * 0.2);
        }

        private void DirectHit(Entity target, Entity shooter)
        {
            var src = new DamageSource
            {
                Source = shooter is EntityPlayer ? EnumDamageSource.Player : EnumDamageSource.Entity,
                Type = EnumDamageType.PiercingAttack,
                SourceEntity = this,
                CauseEntity = target == shooter ? null : shooter,     // PvP rules (own rocket is never filtered)
                DamageTier = 3,
                KnockbackStrength = 1f,
                IgnoreInvFrames = true
            };
            float dmg = directDamage * Config.ArsenalConfig.Current.GlobalDamageMult
                        * (target is EntityPlayer ? Config.ArsenalConfig.Current.PlayerDamageMult : 1f)
                        * Shared.BossRules.Mult(target);   // v06-smallwins: BossDamageMult
            // Offline owner: no CauseEntity, so apply the PvP rule by hand. Own rocket always hurts the owner.
            if (shooter == null && FiredByUid != null && target is EntityPlayer tp && tp.PlayerUID != FiredByUid
                && !(Api as ICoreServerAPI).Server.Config.AllowPvP) return;
            if (target.ShouldReceiveDamage(src, dmg)) target.ReceiveDamage(src, dmg);
        }

        private void Detonate(Vec3d at, Entity directHit = null)
        {
            if (exploded) return;
            exploded = true;
            Pos.Motion.Set(0, 0, 0);
            try
            {
                Bridge.BridgeNoise.PushExplosion(World, at, Bridge.BridgeNoise.Blast.Rocket, Bridge.BridgeNoise.OwnerId(World, ResolveShooter(), FiredByUid), Code?.ToString() ?? "");   // v07-bridge
                Explosion.Do(World, at, injureRadius, blastDamage, destructionRadius, ResolveShooter(), this, null, FiredByUid, directHit);
            }
            catch (Exception e) { ModernArsenal.Shared.SafeRun.Warn(World.Logger, "server.rocket-blast", "Rocket explosion failed", e); }   // v06-reliability
            finally
            {
                Die();
            }
        }

        /// <summary>Nose points along the velocity (yaw + roll, pitch 0, like vanilla arrows; see <see cref="RocketGeometry"/>).
        /// The orientation syncs to clients with the position, where interpolateposition eases the drawn rotation towards it.</summary>
        private void Orient(Vec3d v)
        {
            if (!RocketGeometry.Orientation(v.X, v.Y, v.Z, out float yaw, out float roll)) return;
            Pos.Yaw = yaw;
            Pos.Roll = roll;
            Pos.Pitch = 0f;
        }

        // ------------------------------------------------------------------ client (visuals only)

        private void ClientTick()
        {
            var capi = Api as ICoreClientAPI;
            if (capi == null) return;
            Vec3d cur = Pos.XYZ;

            // looping hiss, started lazily so a missing asset only means "no sound"
            if (!soundTried)
            {
                soundTried = true; // never retry every tick
                try
                {
                    loopSound = capi.World.LoadSound(new SoundParams
                    {
                        Location = new AssetLocation("modernarsenal:sounds/explosive/rocket-loop"),
                        ShouldLoop = true,
                        Position = cur.ToVec3f(),
                        DisposeOnFinish = false,
                        Volume = 0.6f * ModernArsenal.Shared.SoundTuning.Factor("modernarsenal:sounds/explosive/rocket-loop"),
                        Range = 48f,
                        SoundType = EnumSoundType.Sound
                    });
                    loopSound?.Start();
                }
                catch (Exception) { /* no sound is acceptable */ }
            }
            else if (loopSound != null)
            {
                loopSound.SetPosition((float)cur.X, (float)cur.Y, (float)cur.Z);
            }
        }

        private void StopTrail()
        {
            if (trail == null) return;
            try { (Api as ICoreClientAPI)?.Event.UnregisterRenderer(trail, EnumRenderStage.Opaque); } catch (Exception) { }
            trail = null;
        }

        private void StopSound()
        {
            if (loopSound != null)
            {
                try { loopSound.Stop(); loopSound.Dispose(); } catch (Exception) { }
            }
            loopSound = null;
        }

        public override void OnEntityDespawn(EntityDespawnData despawn)
        {
            StopSound();
            StopTrail();
            base.OnEntityDespawn(despawn);
        }
    }
}
