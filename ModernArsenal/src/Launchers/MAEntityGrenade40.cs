using System;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Config;
using ModernArsenal.Explosives;

namespace ModernArsenal.Launchers
{
    /// <summary>
    /// v06-launchers: a flying 40 mm grenade (M406 HE from the M79 or the M203). The SERVER flies it with its own model
    /// (<see cref="Grenade40Flight"/>: real gravity and drag in m/s, fixed 1/60 s steps; the leaf sight uses the same model) and sweeps a
    /// ray along every step against blocks and creatures. On impact: armed (flown past its arming distance, <see cref="Arming"/>) =
    /// contact damage + the shared <see cref="Explosion"/> (PvP rules, claims and containers respected); not armed = a kinetic hit and the
    /// round breaks (a dud, no blast: the real M551 fuze behaviour, which also keeps the shooter safe). The client only draws it
    /// (interpolateposition) and a faint smoke trail. Not stored with the chunk: a grenade whose chunk unloads is simply gone.
    /// </summary>
    public class MAEntityGrenade40 : Entity
    {
        private const int ShooterGraceMs = 250;
        private const string AttrFiredBy = "ma:firedBy", AttrFiredByUid = "ma:firedByUid";

        private float blastDamage = 26f, injureRadius = 5f, destructionRadius = 1.5f, directDamage = 6f, dudDamage = 9f;
        private double dragK = Grenade40Flight.DefaultDragK;

        private Grenade40State st;
        private double armDistance = 20;
        private double accum;
        private long launchMs;
        private bool done, launched;
        private Entity firedBy;

        // client
        private double lastPuffMs;

        // v052-dud: players already shown the dud hint in this server session
        internal static readonly System.Collections.Generic.HashSet<string> dudHinted = new System.Collections.Generic.HashSet<string>();

        public override bool IsInteractable => false;
        public override bool CanSwivel => false;
        public override bool StoreWithChunk => false;
        public override bool ApplyGravity => false;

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

        private string FiredByUid => WatchedAttributes.GetString(AttrFiredByUid, null);

        public override void Initialize(EntityProperties properties, ICoreAPI api, long InChunkIndex3d)
        {
            base.Initialize(properties, api, InChunkIndex3d);
            JsonObject at = properties?.Attributes;
            if (at != null)
            {
                blastDamage = at["blastDamage"].AsFloat(blastDamage);
                injureRadius = at["blastInjureRadius"].AsFloat(injureRadius);
                destructionRadius = at["blastDestructionRadius"].AsFloat(destructionRadius);
                directDamage = at["directDamage"].AsFloat(directDamage);
                dudDamage = at["dudDamage"].AsFloat(dudDamage);
                dragK = at["dragK"].AsDouble(dragK);
            }
        }

        /// <summary>SERVER, before spawning: start state (velocity in m/s) and the round's arming distance.</summary>
        public void Launch(Entity shooter, Vec3d origin, Vec3d velocityMs, double armDistanceM)
        {
            FiredBy = shooter;
            st = new Grenade40State { X = origin.X, Y = origin.Y, Z = origin.Z, Vx = velocityMs.X, Vy = velocityMs.Y, Vz = velocityMs.Z };
            armDistance = armDistanceM;
            launched = true;
            Pos.SetPosWithDimension(origin);
            Pos.Motion.Set(velocityMs.X / 60.0, velocityMs.Y / 60.0, velocityMs.Z / 60.0);
            Orient();
        }

        public override void OnGameTick(float dt)
        {
            base.OnGameTick(dt);
            if (ShouldDespawn || done) return;
            if (World.Side == EnumAppSide.Server)
            {
                // v06-integration (v06-reliability pattern): an exception in a ticking entity would re-run every tick; a failing round is removed instead
                try { ServerTick(dt); }
                catch (Exception e)
                {
                    ModernArsenal.Shared.SafeRun.Warn(World.Logger, "server.grenade40-tick", "40mm grenade tick failed, round removed", e);
                    done = true;
                    Die(EnumDespawnReason.Expire);
                }
            }
            else ClientTick();
        }

        // ------------------------------------------------------------------ server

        private Entity ResolveShooter()
        {
            string uid = FiredByUid;
            if (uid != null) return firedBy = Explosion.ResolveOnline(World, uid, null);
            return firedBy;
        }

        private void ServerTick(float dt)
        {
            if (!launched) { done = true; Die(EnumDespawnReason.Expire); return; }   // spawned without Launch (e.g. /entity spawn): nothing to fly
            if (launchMs == 0) launchMs = World.ElapsedMilliseconds;
            long age = World.ElapsedMilliseconds - launchMs;
            if (age > Grenade40Flight.MaxTime * 1000 || st.Y < -64) { Finish(new Vec3d(st.X, st.Y, st.Z), null, Arming.IsArmed(st.Travelled, armDistance)); return; }

            accum += Math.Min(dt, 0.25f);
            Entity shooter = ResolveShooter();
            bool grace = age < ShooterGraceMs;
            int steps = 0;
            while (accum >= Grenade40Flight.Step && steps++ < 16)
            {
                accum -= Grenade40Flight.Step;
                var from = new Vec3d(st.X, st.Y, st.Z);
                Grenade40Flight.StepOnce(ref st, dragK, Grenade40Flight.Step);
                var to = new Vec3d(st.X, st.Y, st.Z);

                BlockSelection bsel = null;
                EntitySelection esel = null;
                World.RayTraceForSelection(from, to, ref bsel, ref esel, Explosion.SolidFilter(World),
                    e => e.EntityId != EntityId && e is EntityAgent && e.Alive && e.IsInteractable && !(grace && shooter != null && e.EntityId == shooter.EntityId));
                if (esel?.Entity != null)
                {
                    Vec3d hit = esel.Position.AddCopy(esel.HitPosition);
                    Finish(BackOff(hit), esel.Entity, Arming.IsArmed(TravelledAt(from, hit), armDistance));
                    return;
                }
                if (bsel != null)
                {
                    Vec3d hit = bsel.FullPosition.Clone();
                    if (bsel.Face != null) hit.Add(bsel.Face.Normali.X * 0.15, bsel.Face.Normali.Y * 0.15, bsel.Face.Normali.Z * 0.15);
                    Finish(hit, null, Arming.IsArmed(TravelledAt(from, hit), armDistance));
                    return;
                }
            }
            Pos.SetPosWithDimension(new Vec3d(st.X, st.Y, st.Z));   // review-2026-12: st.Y is the internal (dimension-encoded) Y; SetPos counted the dimension twice
            Pos.Motion.Set(st.Vx / 60.0, st.Vy / 60.0, st.Vz / 60.0);
            Orient();
        }

        /// <summary>Path length at the impact point (the step's start plus the part of the step flown).</summary>
        private double TravelledAt(Vec3d stepFrom, Vec3d hit)
        {
            double stepLen = Math.Sqrt((st.X - stepFrom.X) * (st.X - stepFrom.X) + (st.Y - stepFrom.Y) * (st.Y - stepFrom.Y) + (st.Z - stepFrom.Z) * (st.Z - stepFrom.Z));
            return st.Travelled - stepLen + Math.Min(stepLen, stepFrom.DistanceTo(hit));
        }

        private Vec3d BackOff(Vec3d p)
        {
            double l = st.Speed;
            if (l < 1e-6) return p;
            return p.AddCopy(-st.Vx / l * 0.15, -st.Vy / l * 0.15, -st.Vz / l * 0.15);
        }

        private void Finish(Vec3d at, Entity hitEntity, bool armed)
        {
            if (done) return;
            done = true;
            Pos.Motion.Set(0, 0, 0);
            LauncherConfig lc = ArsenalConfig.Current.Launchers;
            Entity shooter = ResolveShooter();
            try
            {
                if (hitEntity != null) ContactDamage(hitEntity, shooter, (armed ? directDamage : dudDamage) * lc.DamageMult, armed);
                if (armed)
                {
                    Bridge.BridgeNoise.PushExplosion(World, at, Bridge.BridgeNoise.Blast.Grenade40, Bridge.BridgeNoise.OwnerId(World, shooter, FiredByUid), "modernarsenal:ammo-40mm");   // v07-bridge: a dud pushes nothing
                    Explosion.Do(World, at, injureRadius, blastDamage * lc.DamageMult, destructionRadius * lc.BlockDamageRadiusMult, shooter, this, null, FiredByUid, hitEntity);
                }
                else
                {
                    // a dud: it breaks on impact (no item: a live round that never armed is not something to pick up again).
                    // v052-dud: a clear "that did not go off": a metallic clink (heard to 32 m, same server-to-clients path as the blasts) and a modest grey puff
                    ExplosiveSounds.PlayAt(World, "modernarsenal:sounds/explosive/grenade40-dud", at.X, at.Y, at.Z, 32f, 1f);
                    SpawnDudPuff(at);
                    HintShooter(shooter);
                }
            }
            catch (Exception e) { World.Logger.Warning("[ModernArsenal] 40mm grenade impact failed: {0}", e.Message); }
            finally { Die(EnumDespawnReason.Expire); }
        }

        /// <summary>A small grey dust puff that rises and thins out (about 22 particles over 1.6 s, clearly not a blast). SpawnParticles on the server reaches the clients.</summary>
        private void SpawnDudPuff(Vec3d at)
        {
            World.SpawnParticles(14, ColorUtil.ToRgba(190, 175, 175, 170), at.AddCopy(-0.15, -0.05, -0.15), at.AddCopy(0.15, 0.15, 0.15),
                new Vec3f(-0.5f, 0.2f, -0.5f), new Vec3f(0.5f, 0.9f, 0.5f), 1.6f, -0.02f, 0.7f, EnumParticleModel.Quad);
            World.SpawnParticles(8, ColorUtil.ToRgba(230, 70, 70, 66), at.AddCopy(-0.1, 0, -0.1), at.AddCopy(0.1, 0.2, 0.1),
                new Vec3f(-1.4f, 0.4f, -1.4f), new Vec3f(1.4f, 2.2f, 1.4f), 0.9f, 0.6f, 0.2f, EnumParticleModel.Cube);   // a few dark chips
        }

        /// <summary>The first dud of a player's session tells them why (the fuze arms after 14-27 m); later duds stay quiet.</summary>
        private void HintShooter(Entity shooter)
        {
            if (!(shooter is EntityPlayer ep) || !(World.PlayerByUid(ep.PlayerUID) is IServerPlayer sp)) return;
            if (!DudHint.ShouldShow(dudHinted, ep.PlayerUID)) return;
            LauncherConfig lc = ArsenalConfig.Current.Launchers;
            sp.SendMessage(GlobalConstants.GeneralChatGroup, Lang.GetL(sp.LanguageCode, "modernarsenal:grenade40-dud-hint",
                lc.ArmingMinM.ToString("0", System.Globalization.CultureInfo.InvariantCulture), lc.ArmingMaxM.ToString("0", System.Globalization.CultureInfo.InvariantCulture)), EnumChatType.Notification);
        }

        private void ContactDamage(Entity target, Entity shooter, float dmg, bool armed)
        {
            if (dmg <= 0f) return;
            var src = new DamageSource
            {
                Source = shooter is EntityPlayer ? EnumDamageSource.Player : EnumDamageSource.Entity,
                Type = EnumDamageType.BluntAttack,
                SourceEntity = this,
                CauseEntity = target == shooter ? null : shooter,   // PvP rules for other players; your own round always hits you
                DamageTier = armed ? 3 : 2,
                KnockbackStrength = 1f,
                IgnoreInvFrames = true,
            };
            dmg *= ArsenalConfig.Current.GlobalDamageMult * (target is EntityPlayer ? ArsenalConfig.Current.PlayerDamageMult : 1f)
                * Shared.BossRules.Mult(target);   // v06-integration: v06-smallwins BossDamageMult (the blast already gets it in Explosion.DamageOne)
            if (shooter == null && FiredByUid != null && target is EntityPlayer tp && tp.PlayerUID != FiredByUid
                && !((Api as ICoreServerAPI)?.Server.Config.AllowPvP ?? true)) return;
            if (target.ShouldReceiveDamage(src, dmg)) target.ReceiveDamage(src, dmg);
        }

        private void Orient()
        {
            double x = Pos.Motion.X, y = Pos.Motion.Y, z = Pos.Motion.Z;
            if (!RocketGeometry.Orientation(x, y, z, out float yaw, out float roll)) return;
            Pos.Yaw = yaw; Pos.Roll = roll; Pos.Pitch = 0f;
        }

        // ------------------------------------------------------------------ client: a faint smoke trail (a few particles per second)

        private void ClientTick()
        {
            if (!(Api is ICoreClientAPI capi)) return;
            double now = capi.ElapsedMilliseconds;
            if (now - lastPuffMs < 70) return;
            lastPuffMs = now;
            Vec3d p = Pos.XYZ;
            capi.World.SpawnParticles(1, ColorUtil.ToRgba(70, 200, 200, 200), p, p, new Vec3f(-0.05f, 0.02f, -0.05f), new Vec3f(0.05f, 0.08f, 0.05f), 1.4f, -0.01f, 0.5f, EnumParticleModel.Quad);
        }
    }
}
