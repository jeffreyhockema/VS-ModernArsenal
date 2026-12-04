using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>Laser sight beams for the local player and for other nearby players holding a gun with a laser attachment.</summary>
    public partial class FirearmClient
    {
        private const double LaserRange = 48;
        private const float OtherLaserScanRange = 64f;

        private readonly List<long> otherLasers = new List<long>();
        /// <summary>v0.500: the laser traces (block + precise entity) run at most every <see cref="LaserTraceMs"/> per beam; in between the
        /// dot stays at the traced distance along the current aim line, so it never trails the crosshair.</summary>
        private const long LaserTraceMs = 50;
        private readonly Dictionary<long, (long ms, double dist)> laserDist = new Dictionary<long, (long, double)>();
        private SimpleParticleProperties laserDot;

        /// <summary>Every 500 ms: which other players currently hold a laser gun (FirearmStats.Compute is too costly per frame).</summary>
        private void RefreshOtherLasers(float dt)
        {
            otherLasers.Clear();
            IClientPlayer me = capi.World?.Player;
            if (me?.Entity == null) return;
            float r2 = OtherLaserScanRange * OtherLaserScanRange;
            foreach (IPlayer pl in capi.World.AllOnlinePlayers)
            {
                if (pl == me || pl.Entity is not EntityAgent agent || !agent.Alive) continue;
                if (agent.Pos.SquareDistanceTo(me.Entity.Pos.XYZ) > r2) continue;
                ItemStack held = (Tripod.TripodHooks.MannedGunSlot(agent) ?? agent.RightHandItemSlot)?.Itemstack;   // v052-gapfix: a gunner on a tripod holds the tripod gun
                if (held?.Collectible is not MAItemFirearm) continue;
                if (!AttachmentUtil.HasAnyAttachment(held)) continue;
                if (FirearmStats.Compute(held, capi.World).Laser) otherLasers.Add(agent.EntityId);
            }
        }

        private void DrawLasers(IClientPlayer plr)
        {
            EntityPlayer ent = plr.Entity;
            if (props != null && stats != null && stats.Laser && ent.Alive)
            {
                Vec3d eye = ent.Pos.XYZ.Add(ent.LocalEyePos);
                Vec3d fwd = AimMath.Forward(ent.Pos.Pitch, ent.Pos.Yaw);
                GunMounts m = Mounts.Get(props);
                bool fp = plr.CameraMode == EnumCameraMode.FirstPerson;
                if (!fp && Tripod.TripodHooks.TryGunLine(ent, m.Muzzle, out Vec3d tStart, out Vec3d tDir))   // v052-gapfix: third person on a tripod: from the mounted gun along its barrel
                {
                    // one trace per frame along the barrel (the eye ray must not fill the shared distance cache first: the dot sat at the eye distance)
                    Vec3d end = LaserEnd(tStart, tDir, ent.EntityId, withEntities: true);
                    Fx.Lines.AddLaser(tStart, end, FirearmEffects.LaserColor);
                    SpawnDot(end, tDir);
                }
                else
                {
                    // The dot sits where the crosshair points; the beam starts at the gun.
                    Vec3d end = LaserEnd(eye, fwd, ent.EntityId, withEntities: true);
                    Vec3d start = GunPointWorld(m, eye, ent.Pos.Pitch, ent.Pos.Yaw, m.Muzzle, fp).Add(0, fp && ViewModelActive ? -0.012 : -0.03, 0);
                    Fx.Lines.AddLaser(start, end, FirearmEffects.LaserColor);
                    SpawnDot(end, fwd);
                }
            }

            if (otherLasers.Count == 0) return;
            foreach (long id in otherLasers)
            {
                if (capi.World.GetEntityById(id) is not EntityAgent other || !other.Alive) continue;
                FirearmProps op = FirearmProps.FromStack((Tripod.TripodHooks.MannedGunSlot(other) ?? other.RightHandItemSlot)?.Itemstack);
                if (!op.Valid) continue;
                if (Tripod.TripodHooks.TryGunLine(other, Mounts.Get(op).Muzzle, out Vec3d gStart, out Vec3d gDir))   // v052-gapfix: another player manning a tripod
                {
                    Vec3d gEnd = LaserEnd(gStart, gDir, other.EntityId, withEntities: false);
                    Fx.Lines.AddLaser(gStart, gEnd, FirearmEffects.LaserColor);
                    SpawnDot(gEnd, gDir);
                    continue;
                }
                Vec3d eye = other.Pos.XYZ.Add(other.LocalEyePos);
                Vec3d fwd = AimMath.Forward(other.Pos.Pitch, other.Pos.Yaw);
                Vec3d end = LaserEnd(eye, fwd, other.EntityId, withEntities: false);
                Vec3d start = MountPoints.ToWorld(Mounts.Get(op), eye, other.Pos.Pitch, other.Pos.Yaw, Mounts.Get(op).Muzzle, false, 0f);
                Fx.Lines.AddLaser(start, end, FirearmEffects.LaserColor);
                SpawnDot(end, fwd);
            }
        }

        private Vec3d LaserEnd(Vec3d eye, Vec3d fwd, long ownerId, bool withEntities)
        {
            long now = capi.ElapsedMilliseconds;
            if (!laserDist.TryGetValue(ownerId, out var c) || now - c.ms >= LaserTraceMs || now < c.ms)
            {
                BlockTraceResult bt = ShotTracer.TraceBlocks(capi.World, eye, fwd, LaserRange, null);
                double dist = bt.Distance;
                if (withEntities)
                {
                    EntitySelection es = ShotTracer.TraceEntity(capi.World, eye, fwd, bt.Distance, ownerId, null);
                    if (es != null) dist = eye.DistanceTo(ShotTracer.HitPoint(es));
                }
                if (laserDist.Count > 64) laserDist.Clear();
                c = (now, dist);
                laserDist[ownerId] = c;
            }
            return eye.AddCopy(fwd.X * c.dist, fwd.Y * c.dist, fwd.Z * c.dist);
        }

        private void SpawnDot(Vec3d at, Vec3d fwd)
        {
            laserDot ??= new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(255, 255, 40, 40), new Vec3d(), new Vec3d(),
                new Vec3f(), new Vec3f(), 0.04f, 0f, 0.1f, 0.12f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                WithTerrainCollision = false,
            };
            laserDot.MinPos = at.AddCopy(-fwd.X * 0.03, -fwd.Y * 0.03, -fwd.Z * 0.03);
            capi.World.SpawnParticles(laserDot);
        }
    }
}
