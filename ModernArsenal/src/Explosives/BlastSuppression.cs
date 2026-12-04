using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// v052-underfire, SERVER: after an explosion, every player close enough (<see cref="Suppression.BlastReach"/> from its injure radius) gets a
    /// tiny <see cref="SuppressPacket"/> with the suppression the blast adds (distance relative to the injure radius, halved without line of
    /// sight). The player who caused the blast is skipped (your own shots never suppress you). The client effect is visual only. Never throws.
    /// </summary>
    public static class BlastSuppression
    {
        public static void Notify(IWorldAccessor world, Vec3d pos, float injureRadius, Entity shooter)
        {
            try
            {
                if (!(world?.Api is ICoreServerAPI sapi) || pos == null) return;
                double reach = Suppression.BlastReach(injureRadius), r2 = reach * reach;
                IServerNetworkChannel ch = null;
                foreach (IPlayer p in world.AllOnlinePlayers)
                {
                    if (!(p is IServerPlayer sp) || sp.ConnectionState != EnumClientState.Playing || sp.Entity == null) continue;
                    if (shooter != null && sp.Entity.EntityId == shooter.EntityId) continue;
                    if (sp.Entity.Pos.SquareDistanceTo(pos) > r2) continue;
                    Vec3d eye = sp.Entity.Pos.XYZ.Add(sp.Entity.LocalEyePos);
                    double dist = eye.DistanceTo(pos);
                    bool los = dist < 1.0 || Explosion.HasLineOfSight(world, pos, eye, true);
                    float amount = Suppression.BlastAmount(dist, injureRadius, los);
                    if (amount < 0.02f) continue;
                    ch ??= sapi.Network.GetChannel(ArsenalIds.ChannelExplosives);
                    ch.SendPacket(new SuppressPacket { Amount = amount }, sp);
                }
            }
            catch (Exception e) { SafeRun.Warn(world?.Logger, "server.blast-suppress", "Blast suppression failed", e); }
        }
    }
}
