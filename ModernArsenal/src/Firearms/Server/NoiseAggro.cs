using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// Gunfire noise: hostile creatures within the noise radius start seeking the shooter.
    /// Uses vanilla's own herd-alarm path: <c>entity.Notify("seekEntity", shooter)</c>, which makes an idle AiTaskSeekEntity start
    /// immediately. Notify bypasses ShouldExecute, so eligibility is checked with the task's public IsTargetableEntity (honours the
    /// creature's target codes, the world's creatureHostility setting, game mode, ...). Throttled by the caller (0.5 s per shooter).
    /// </summary>
    public static class NoiseAggro
    {
        /// <summary>Noise radius (blocks) of a suppressed SUBSONIC shot (realistic ballistics): no supersonic crack, so only the action is heard.</summary>
        public const float SubsonicSuppressedRadius = 6f;

        /// <summary>The shot's noise radius: the gun's (with attachments and config), or the small subsonic-suppressed radius.</summary>
        public static float RadiusOf(ModernArsenal.Shared.FirearmStats stats, ModernArsenal.Firearms.Ballistics.ShotBallistics b)
        {
            if (stats.Suppressed && b != null && b.Subsonic)
                return System.Math.Min(stats.NoiseRadius, SubsonicSuppressedRadius * ModernArsenal.Config.ArsenalConfig.Current.NoiseRadiusMult);
            return stats.NoiseRadius;
        }

        /// <summary>v06-smallwins: <paramref name="seek"/> = hostile creatures turn towards the shooter (NoiseAttractsMobs), <paramref name="flee"/> = prey flees (NoiseScaresAnimals).</summary>
        public static void Alert(IWorldAccessor world, EntityAgent shooter, Vec3d origin, float radius, bool seek = true, bool flee = false)
        {
            if (shooter == null || radius < 1f) return;
            Entity[] around = world.GetEntitiesAround(origin, radius, radius * 0.5f,
                e => e is EntityAgent && e.Alive && !(e is EntityPlayer) && e.EntityId != shooter.EntityId);

            int handled = 0;
            foreach (Entity e in around)
            {
                if (++handled > NoiseScare.MaxPerSweep) break;
                // Foreign AI tasks run here: one bad creature must not abort the shot (a throw would disconnect the shooter).
                try
                {
                    NoiseScare.React(world, e, shooter, radius, seek, flee);   // v06-smallwins: hostile -> seek (as before), prey -> flee
                }
                catch (Exception ex)
                {
                    ModernArsenal.Shared.SafeRun.Warn(world.Logger, "noise:" + e?.Code, "Noise alert for " + e?.Code + " failed", ex);
                }
            }
        }
    }
}
