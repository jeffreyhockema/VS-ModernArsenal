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

        public static void Detonate(IWorldAccessor world, Vec3d pos, GrenadeProps props, Entity shooter)
        {
            ICoreServerAPI sapi = world.Api as ICoreServerAPI;
            if (sapi == null) return;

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
            if (ArsenalConfig.Current.FlashbangAffectsMobs && props.StunRadius > 0f && props.StunTime > 0f)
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
}
