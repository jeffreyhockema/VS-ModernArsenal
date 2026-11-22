using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>
    /// v06-smallwins: what a creature does about a shooter. Used by the gunfire noise (<see cref="NoiseAggro"/>) and by the near-miss
    /// startle (a simulated bullet that passes close to a creature without hitting it).
    /// Hostile creatures (those with an AiTaskSeekEntity that accepts the shooter as a target) turn towards the shooter through vanilla's
    /// herd-alarm path (<c>Notify("seekEntity")</c>), as before. Every other creature that has a vanilla flee behaviour
    /// (<see cref="AiTaskFleeEntity"/>: deer, sheep, pigs, chickens, hares, foxes, goats ... also those that only flee when hurt)
    /// is told to flee through the task's own public <c>InstaFleeFrom(shooter)</c>, the same call the task makes when its creature is hurt
    /// (it bypasses the execution chance, daylight and emotion-state preconditions, so a "flee only when hurt" creature runs too).
    /// All of it runs foreign AI code: callers wrap every creature in try/catch.
    /// </summary>
    public static class NoiseScare
    {
        /// <summary>A bullet this close (blocks, centre of the creature to the bullet's path) startles it.</summary>
        public const double NearMissRadius = 1.5;
        /// <summary>Per creature: no new flee order within this time (the AI keeps running for seconds anyway).</summary>
        public const long FleeCooldownMs = 2500;
        /// <summary>Hard cap of creatures handled per noise sweep.</summary>
        public const int MaxPerSweep = 64;
        /// <summary>Range handed to the creature's own target test for a near miss (it still applies its seeking rules).</summary>
        public const float NearMissRange = 48f;

        private static readonly Dictionary<long, long> lastFlee = new Dictionary<long, long>();

        public enum Reaction { None, Seek, Flee }

        /// <summary>
        /// The creature reacts to <paramref name="shooter"/>: hostile -> seek (when <paramref name="seek"/>), prey -> flee (when
        /// <paramref name="flee"/>). A hostile creature never flees from this. Returns what happened.
        /// </summary>
        public static Reaction React(IWorldAccessor world, Entity e, EntityAgent shooter, float range, bool seek, bool flee)
        {
            if (e == null || shooter == null || !e.Alive || e == shooter || e is EntityPlayer) return Reaction.None;
            AiTaskManager tm = e.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager;
            if (tm == null) return Reaction.None;

            foreach (AiTaskSeekEntity s in tm.GetTasks<AiTaskSeekEntity>())
            {
                if (!s.IsTargetableEntity(shooter, range)) continue;
                // hostile to the shooter: it turns towards the shooter or (option off) ignores the noise; it does not flee from it
                if (!seek) return Reaction.None;
                e.Notify("seekEntity", shooter);
                return Reaction.Seek;
            }
            if (!flee || !CanBeScared(e, shooter)) return Reaction.None;

            long now = world.ElapsedMilliseconds;
            if (lastFlee.TryGetValue(e.EntityId, out long t) && now - t < FleeCooldownMs) return Reaction.None;
            foreach (AiTaskFleeEntity f in tm.GetTasks<AiTaskFleeEntity>())
            {
                f.InstaFleeFrom(shooter);
                Remember(e.EntityId, now);
                return Reaction.Flee;
            }
            return Reaction.None;
        }

        /// <summary>Pure policy: fish (they flee underwater anyway), traders and villagers (they must stay at their stalls) and spectating shooters never scare.</summary>
        public static bool CanBeScared(Entity e, EntityAgent shooter)
        {
            if (e is EntityFish) return false;
            if (shooter is EntityPlayer sp && sp.Player?.WorldData?.CurrentGameMode == EnumGameMode.Spectator) return false;
            return !IsStationary(e?.Code?.Path);
        }

        /// <summary>Traders and villagers (humanoid NPCs that stay put).</summary>
        public static bool IsStationary(string codePath)
            => codePath != null && (codePath.StartsWith("trader-", StringComparison.Ordinal) || codePath.StartsWith("villager", StringComparison.Ordinal));

        private static void Remember(long id, long now)
        {
            if (lastFlee.Count > 256)
            {
                var old = new List<long>();
                foreach (var kv in lastFlee) if (now - kv.Value > 10000) old.Add(kv.Key);
                foreach (long k in old) lastFlee.Remove(k);
                if (lastFlee.Count > 1024) lastFlee.Clear();
            }
            lastFlee[id] = now;
        }

        internal static void Reset() => lastFlee.Clear();

        // ------------------------------------------------------------------ near miss

        /// <summary>Squared distance from point (px,py,pz) to the segment a-b.</summary>
        public static double SegmentDistSq(double ax, double ay, double az, double bx, double by, double bz, double px, double py, double pz)
        {
            double dx = bx - ax, dy = by - ay, dz = bz - az;
            double len2 = dx * dx + dy * dy + dz * dz;
            double t = len2 > 1e-12 ? ((px - ax) * dx + (py - ay) * dy + (pz - az) * dz) / len2 : 0;
            t = t < 0 ? 0 : t > 1 ? 1 : t;
            double cx = ax + dx * t - px, cy = ay + dy * t - py, cz = az + dz * t - pz;
            return cx * cx + cy * cy + cz * cz;
        }

        /// <summary>
        /// One bullet chord a-b against the entity candidates the ballistics already gathered: every living creature (not the shooter,
        /// not in <paramref name="skip"/> = bodies the bullet hit, not in <paramref name="done"/> = already startled by this shot) whose
        /// centre is within <see cref="NearMissRadius"/> of the chord is startled once. Cheap: a few multiplications per candidate.
        /// </summary>
        public static void CheckChord(IWorldAccessor world, EntityAgent shooter, Entity[] candidates, ICollection<long> skip, HashSet<long> done,
            double ax, double ay, double az, double bx, double by, double bz, bool seek, bool flee)
        {
            if (candidates == null || candidates.Length == 0 || shooter == null) return;
            double r2 = NearMissRadius * NearMissRadius;
            foreach (Entity e in candidates)
            {
                if (e == null || !e.Alive || e is EntityPlayer || !(e is EntityAgent) || e.EntityId == shooter.EntityId) continue;
                if (skip != null && skip.Contains(e.EntityId)) continue;
                if (done.Contains(e.EntityId)) continue;
                Cuboidf sb = e.SelectionBox;
                double cy = e.Pos.Y + (sb != null ? (sb.Y1 + sb.Y2) * 0.5 : 0.5);
                if (SegmentDistSq(ax, ay, az, bx, by, bz, e.Pos.X, cy, e.Pos.Z) > r2) continue;
                done.Add(e.EntityId);
                // Foreign AI tasks run here: one bad creature must not abort the flight.
                try { React(world, e, shooter, NearMissRange, seek, flee); }
                catch (Exception ex) { ModernArsenal.Shared.SafeRun.Warn(world.Logger, "nearmiss:" + e.Code, "Near-miss startle of " + e.Code + " failed", ex); }
            }
        }
    }
}
