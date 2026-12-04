using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms;

namespace ModernArsenal.Tripod
{
    /// <summary>
    /// The only surface the firearm code uses to fire a gun that lives in a tripod's block entity (v06-tripod hooks in
    /// Firearms/Server/FirearmServer.cs, Firearms/Client/FirearmClient.cs and Firearms/MAItemFirearm.cs, each marked
    /// "// v06-tripod"). The firing pipeline is keyed to "the held gun's slot" and to the slot number the packets carry: while a
    /// player mans a tripod, the tripod's gun slot replaces the active hotbar slot and the packets carry <see cref="MountSlot"/>
    /// instead of a hotbar index. Everything else (timing, ammo, reloads from the player's inventory, jams, durability, FX,
    /// sounds, the server's validation) is the normal pipeline.
    /// </summary>
    public static class TripodHooks
    {
        /// <summary>Pseudo hotbar slot number of a manned tripod's gun in FirePacket / GunActionPacket / GunEventPacket.</summary>
        public const int MountSlot = 200;

        /// <summary>The tripod this entity mans, or null (cheap: one type test).</summary>
        public static MABETripod MannedTripod(Entity e)
        {
            if (e is not EntityAgent ag || ag.MountedOn is not MABETripod be) return null;
            return be.IsOperator(ag) ? be : null;
        }

        /// <summary>The slot of the gun this entity mans on a tripod, or null (then the active hotbar slot is the held gun).</summary>
        public static ItemSlot MannedGunSlot(Entity e)
        {
            MABETripod be = MannedTripod(e);
            ItemSlot s = be?.GunSlot;
            return s?.Itemstack?.Collectible is MAItemFirearm ? s : null;
        }

        /// <summary>Server: true when a shot's mean direction leaves the tripod's traverse / elevation arc (the shot is rejected).</summary>
        public static bool OutsideArc(Entity shooter, Vec3d meanDir)
        {
            MABETripod be = MannedTripod(shooter);
            if (be == null || meanDir == null) return false;
            return !be.Arc.Contains(meanDir.X, meanDir.Y, meanDir.Z, 4.0);
        }

        /// <summary>Client: spread multiplier of the held gun (1 unless the player mans a tripod).</summary>
        public static float SpreadMult(Entity e) => MannedTripod(e) != null ? TripodConfig.Current.Spread : 1f;

        /// <summary>Client: recoil multiplier of the held gun (1 unless the player mans a tripod).</summary>
        public static float RecoilMult(Entity e) => MannedTripod(e) != null ? TripodConfig.Current.Recoil : 1f;

        /// <summary>
        /// World position of a point of the gun this entity mans (shape units, e.g. the mount points' muzzle / eject; effects:
        /// flash, tracer start, casings). False when not manning.
        /// </summary>
        public static bool TryGunPoint(Entity e, Vec3f shapePoint, out Vec3d world)
        {
            world = null;
            MABETripod be = MannedTripod(e);
            if (be == null || shapePoint == null) return false;
            world = be.GunPointWorld(shapePoint.X, shapePoint.Y, shapePoint.Z);
            return true;
        }

        /// <summary>
        /// v052-gapfix: the line of the mounted gun: the world position of <paramref name="muzzle"/> and the unit direction the barrel points
        /// (the clamped yaw / elevation of the cradle, which can differ from the gunner's look at the edge of the arc). False when not manning.
        /// </summary>
        public static bool TryGunLine(Entity e, Vec3f muzzle, out Vec3d start, out Vec3d dir)
        {
            start = null; dir = null;
            MABETripod be = MannedTripod(e);
            if (be == null || muzzle == null) return false;
            start = be.GunPointWorld(muzzle.X, muzzle.Y, muzzle.Z);
            Vec3d back = be.GunPointWorld(muzzle.X - 8f, muzzle.Y, muzzle.Z);   // shape units, the barrel runs along +X
            double dx = start.X - back.X, dy = start.Y - back.Y, dz = start.Z - back.Z, l = System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (l < 1e-6) return false;
            dir = new Vec3d(dx / l, dy / l, dz / l);
            return true;
        }

        /// <summary>
        /// Third-person pose of a gunner (both sides pick the gun's TpPose from these flags). Fighting position: always the aim pose,
        /// which shoulders the tripod gun (the seat is placed for it). Ground: the gunner sits and the gun is low, so the hold
        /// (low ready) pose is kept even while firing / aiming: its hands come closest to the low gun.
        /// </summary>
        public static void GunnerPose(Entity e, ref bool aiming, ref bool fired)
        {
            MABETripod be = MannedTripod(e);
            if (be == null) return;
            if (be.Stance == TripodStance.Ground) { aiming = false; fired = false; }
            else aiming = true;
        }

        /// <summary>Right clicks on a tripod are block interactions (mount / man / take), never ADS.</summary>
        public static bool IsTripod(Block b) => b is MABlockTripod;
    }
}
