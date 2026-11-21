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
        private SimpleParticleProperties smoke, fire;
        private Vec3d lastClientPos;

        public override bool IsInteractable => false;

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
            launchMs = World.ElapsedMilliseconds;
            lastPos = Pos.XYZ.Clone();

            JsonObject at = properties?.Attributes;
            if (at != null)
            {
                directDamage = at["directDamage"].AsFloat(directDamage);
                blastDamage = at["blastDamage"].AsFloat(blastDamage);
                injureRadius = at["blastInjureRadius"].AsFloat(injureRadius);
                destructionRadius = at["blastDestructionRadius"].AsFloat(destructionRadius);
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

            if (World.Side == EnumAppSide.Server) ServerTick();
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
                        * (target is EntityPlayer ? Config.ArsenalConfig.Current.PlayerDamageMult : 1f);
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
                Explosion.Do(World, at, injureRadius, blastDamage, destructionRadius, ResolveShooter(), this, null, FiredByUid, directHit);
            }
            finally
            {
                Die();
            }
        }

        /// <summary>Nose points along the velocity. Shape nose is +X; vanilla shapes render with yaw 0 = looking along -Z (same convention as EntityProjectile).</summary>
        private void Orient(Vec3d v)
        {
            double h = Math.Sqrt(v.X * v.X + v.Z * v.Z);
            double l = Math.Sqrt(h * h + v.Y * v.Y);
            if (l < 1e-6) return;
            Pos.Yaw = (float)(Math.PI + Math.Atan2(v.X, v.Z));
            Pos.Pitch = (float)Math.Asin(GameMath.Clamp(v.Y / l, -1, 1));   // sign verified in-game (see report)
        }

        // ------------------------------------------------------------------ client (visuals only)

        private void ClientTick()
        {
            var capi = Api as ICoreClientAPI;
            if (capi == null) return;

            // Direction from the actual position delta (client Pos.Motion is not reliable with interpolation).
            Vec3d cur = Pos.XYZ;
            Vec3d dir = null;
            if (lastClientPos != null)
            {
                dir = cur.SubCopy(lastClientPos);
                double l = dir.Length();
                if (l > 1e-4) { dir.X /= l; dir.Y /= l; dir.Z /= l; Orient(dir); }
                else dir = null;
            }
            lastClientPos = cur.Clone();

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
                        Volume = 0.6f,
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

            if (dir == null) return;
            if (smoke == null) InitParticles();

            Vec3d tail = cur.AddCopy(-dir.X * 0.45, -dir.Y * 0.45, -dir.Z * 0.45);
            smoke.MinPos.Set(tail.X - 0.05, tail.Y - 0.05, tail.Z - 0.05);
            smoke.AddPos.Set(0.1, 0.1, 0.1);
            capi.World.SpawnParticles(smoke);
            fire.MinPos.Set(tail.X, tail.Y, tail.Z);
            fire.MinVelocity.Set((float)(-dir.X * 1.5), (float)(-dir.Y * 1.5), (float)(-dir.Z * 1.5));
            fire.AddVelocity.Set(0.4f, 0.4f, 0.4f);
            capi.World.SpawnParticles(fire);
        }

        private void InitParticles()
        {
            smoke = new SimpleParticleProperties(2, 3, ColorUtil.ToRgba(150, 200, 200, 200),
                new Vec3d(), new Vec3d(), new Vec3f(-0.1f, 0.05f, -0.1f), new Vec3f(0.1f, 0.25f, 0.1f),
                1.4f, -0.01f, 0.35f, 0.8f, EnumParticleModel.Quad)
            {
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 1.8f),
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -150f),
                ShouldDieInLiquid = true
            };
            fire = new SimpleParticleProperties(1, 2, ColorUtil.ToRgba(255, 255, 170, 60),
                new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(),
                0.25f, 0f, 0.15f, 0.3f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.4f),
                ShouldDieInLiquid = true
            };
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
            base.OnEntityDespawn(despawn);
        }
    }
}
