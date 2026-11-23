using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// SERVER side of the flashbang: computes per-player intensity (distance x facing, line of sight required) and sends a
    /// <see cref="FlashPacket"/>; stuns nearby mobs.
    ///
    /// Mob stun approach: stop all running AI tasks, zero the controls, set walkspeed to 0 through the additive stat
    /// ("walkspeed" -1 => multiplier 0) and veto every new task via AiTaskManager.OnShouldExecuteTask until the timer ends.
    /// Limitations: a "seekEntity" Notify bypasses the veto (we never send one) and other mods' notifications could still act.
    /// </summary>
    public static class Flashbang
    {
        private const string StunStat = "mastun";
        private static readonly Dictionary<long, long> stunnedUntil = new Dictionary<long, long>();

        public static void Dispose() => stunnedUntil.Clear();

        public static void Detonate(IWorldAccessor world, Vec3d pos, GrenadeProps props, Entity shooter, string shooterUid = null)
        {
            ICoreServerAPI sapi = world.Api as ICoreServerAPI;
            if (sapi == null) return;
            // v06r-security (SYS-3): the same PvP / privilege / game-mode rules as every other damage path. An offline thrower is resolved by uid.
            string uid = shooterUid ?? (shooter as EntityPlayer)?.PlayerUID;
            IPlayer thrower = (shooter as EntityPlayer)?.Player ?? (uid != null ? world.PlayerByUid(uid) : null);
            bool byPlayer = uid != null || shooter is EntityPlayer;
            bool allowPvp = sapi.Server.Config.AllowPvP;
            bool canAttackPlayers = thrower == null || thrower.HasPrivilege(Privilege.attackplayers);
            bool canAttackCreatures = thrower == null || thrower.HasPrivilege(Privilege.attackcreatures);

            ExplosiveSounds.PlayAt(world, props.SoundExplode ?? "modernarsenal:sounds/explosive/flashbang", pos.X, pos.Y, pos.Z, 64f, 1f, false);

            // bright burst for everybody (client particles via the server API: only stock provider types are allowed)
            try
            {
                world.SpawnParticles(new SimpleParticleProperties(20, 30, ColorUtil.ToRgba(255, 255, 255, 240),
                    pos.Clone(), pos.Clone(), new Vec3f(-3, -1, -3), new Vec3f(3, 3, 3), 0.3f, 0f, 0.3f, 0.7f, EnumParticleModel.Quad)
                { VertexFlags = 255, SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.8f) });
            }
            catch (Exception) { /* cosmetic */ }

            IServerNetworkChannel channel = sapi.Network.GetChannel(ArsenalIds.ChannelExplosives);

            // ---- players
            foreach (IPlayer p in world.AllOnlinePlayers)
            {
                var sp = p as IServerPlayer;
                Entity pe = sp?.Entity;
                if (pe == null || !pe.Alive) continue;
                if (sp.ConnectionState != EnumClientState.Playing) continue;
                bool self = (uid != null && sp.PlayerUID == uid) || (shooter != null && pe == shooter);
                if (!FlashRules.AffectsPlayer(self, sp.WorldData?.CurrentGameMode ?? EnumGameMode.Survival, byPlayer, allowPvp, canAttackPlayers)) continue;   // v06r-security (SYS-3)

                Vec3d eye = pe.Pos.XYZ.Add(pe.LocalEyePos);
                Vec3d toFlash = pos.SubCopy(eye);
                double dist = toFlash.Length();
                if (dist > props.FlashRadius) continue;
                if (dist > 0.5 && !Explosion.HasLineOfSight(world, pos, eye, true)) continue;

                // Intensity = distance falloff (1 at the bomb, 0.3 at the edge) x facing (looking at it 1.0, away 0.3).
                float distFactor = 1f - 0.7f * (float)(dist / props.FlashRadius);
                float facing = 1f;
                if (dist > 0.01)
                {
                    Vec3d look = Vec3d.Zero.AheadCopy(1.0, pe.Pos.Pitch, pe.Pos.Yaw);
                    double dot = look.X * toFlash.X / dist + look.Y * toFlash.Y / dist + look.Z * toFlash.Z / dist;
                    facing = 0.3f + 0.7f * GameMath.Clamp((float)(dot + 0.25) / 1.25f, 0f, 1f);
                }
                float intensity = GameMath.Clamp(distFactor * facing, 0f, 1f);
                if (intensity < 0.05f) continue;

                channel.SendPacket(new FlashPacket
                {
                    Intensity = intensity,
                    Duration = props.FlashDuration * (0.4f + 0.6f * intensity)
                }, sp);
            }

            // ---- mobs
            if (ArsenalConfig.Current.FlashbangAffectsMobs && props.StunRadius > 0f && props.StunTime > 0f
                && FlashRules.AffectsMobs(byPlayer, canAttackCreatures))   // v06r-security (SYS-3): attackcreatures, as vanilla ShouldReceiveDamage
            {
                Entity[] mobs = world.GetEntitiesAround(pos, props.StunRadius, props.StunRadius,
                    e => e is EntityAgent && !(e is EntityPlayer) && e.Alive);
                foreach (Entity e in mobs)
                {
                    Vec3d c = e.Pos.XYZ.AddCopy(0, e.SelectionBox != null ? e.SelectionBox.Y2 * 0.5 : 0.5, 0);
                    if (c.DistanceTo(pos) > props.StunRadius) continue;
                    if (!Explosion.HasLineOfSight(world, pos, c, true)) continue;
                    Stun(sapi, (EntityAgent)e, props.StunTime);
                }
            }
        }

        private static void Stun(ICoreServerAPI sapi, EntityAgent agent, float seconds)
        {
            long now = sapi.World.ElapsedMilliseconds;
            if (stunnedUntil.TryGetValue(agent.EntityId, out long until) && until > now) return;   // already stunned
            stunnedUntil[agent.EntityId] = now + (long)(seconds * 1000);

            AiTaskManager tm = agent.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager;
            ActionBoolReturn<IAiTask> veto = t => false;
            try
            {
                if (tm != null)
                {
                    tm.StopTasks();
                    tm.OnShouldExecuteTask += veto;
                }
                agent.Controls.StopAllMovement();
                agent.Stats.Set("walkspeed", StunStat, -1f, false);
            }
            catch (Exception e)
            {
                sapi.Logger.Warning("[ModernArsenal] Could not stun {0}: {1}", agent.Code, e.Message);
            }

            sapi.Event.RegisterCallback(dt =>
            {
                try
                {
                    stunnedUntil.Remove(agent.EntityId);
                    if (tm != null) tm.OnShouldExecuteTask -= veto;
                    agent.Stats?.Remove("walkspeed", StunStat);
                }
                catch (Exception) { /* entity may be gone */ }
            }, (int)(seconds * 1000));
        }
    }

    /// <summary>v06r-security (SYS-3): who a flashbang may affect. Pure, unit tested. Mirrors vanilla EntityPlayer / EntityAgent.ShouldReceiveDamage.</summary>
    public static class FlashRules
    {
        /// <param name="self">the target is the thrower (your own flash always affects you, like frag self-damage)</param>
        /// <param name="byPlayer">a player threw it (online or offline); PvP rules apply to other players only then</param>
        /// <param name="canAttackPlayers">the thrower has the attackplayers privilege (true when it cannot be resolved)</param>
        public static bool AffectsPlayer(bool self, EnumGameMode targetMode, bool byPlayer, bool allowPvp, bool canAttackPlayers)
        {
            if (targetMode == EnumGameMode.Creative || targetMode == EnumGameMode.Spectator) return false;
            if (self || !byPlayer) return true;
            return allowPvp && canAttackPlayers;
        }

        public static bool AffectsMobs(bool byPlayer, bool canAttackCreatures) => !byPlayer || canAttackCreatures;
    }
}
