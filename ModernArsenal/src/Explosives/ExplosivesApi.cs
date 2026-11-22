using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Explosives
{
    /// <summary>Cross-module contract. Called by the core (RPG-7) on the SERVER.</summary>
    public static class ExplosivesApi
    {
        /// <summary>Speed clamp (blocks/s) so a bad config can neither make a hitscan nor a snail.</summary>
        private const float MinSpeed = 5f, MaxSpeed = 120f;

        /// <param name="shooter">the firing entity (player)</param>
        /// <param name="origin">muzzle position, world space</param>
        /// <param name="dir">launch direction (normalised here)</param>
        /// <param name="speed">launch speed in BLOCKS PER SECOND (converted to motion units = blocks per 1/60 s here)</param>
        public static void LaunchRocket(EntityAgent shooter, Vec3d origin, Vec3d dir, float speed)
        {
            IWorldAccessor world = shooter?.World;
            if (world == null || world.Side != EnumAppSide.Server || origin == null || dir == null) return;

            EntityProperties type = world.GetEntityType(new AssetLocation("modernarsenal:rocket"));
            if (type == null)
            {
                world.Logger.Warning("[ModernArsenal] Entity modernarsenal:rocket not found; rocket not launched.");
                return;
            }
            Entity e = world.ClassRegistry.CreateEntity(type);
            if (!(e is MAEntityRocket rocket))
            {
                world.Logger.Warning("[ModernArsenal] modernarsenal:rocket is not an MAEntityRocket (check entities/rocket.json class).");
                return;
            }

            Vec3d d = dir.Clone();
            double len = d.Length();
            if (len < 1e-6) return;
            d.X /= len; d.Y /= len; d.Z /= len;

            double motion = GameMath.Clamp(speed, MinSpeed, MaxSpeed) / 60.0;   // blocks/s -> blocks per 1/60 s

            rocket.FiredBy = shooter;
            rocket.Pos.SetPosWithDimension(origin);
            rocket.Pos.Motion.Set(d.X * motion, d.Y * motion, d.Z * motion);
            if (RocketGeometry.Orientation(d.X, d.Y, d.Z, out float yaw, out float roll)) { rocket.Pos.Yaw = yaw; rocket.Pos.Roll = roll; rocket.Pos.Pitch = 0f; }
            rocket.World = world;
            world.SpawnPriorityEntity(rocket);
        }
    }
}
