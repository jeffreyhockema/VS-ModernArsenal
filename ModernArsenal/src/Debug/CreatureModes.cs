using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace ModernArsenal.Debug
{
    /// <summary>
    /// SERVER side behaviour modes of test-spawned creatures. The mode is stored on the entity (<see cref="TestMenuIds.AttrMode"/>,
    /// persisted with the entity), so it survives a save/load: entities are re-adopted from the spawn/load events.
    ///
    /// Inert:      every AI task is vetoed (OnShouldExecuteTask, OnExecuteTask) and stopped the moment it starts (covers Notify-started
    ///             tasks such as gunfire alerts and retaliation), movement controls are cleared and walkspeed is zeroed
    ///             (additive stat -1, the same approach as the flashbang stun). It stands still and can be killed.
    /// Passive:    vanilla AI, but aggressive tasks (seek, melee, throw, turret, stay-in-range) that target a player are vetoed or
    ///             stopped on start.
    /// Normal:     untouched vanilla behaviour (only marked as test-spawned).
    /// Aggressive: like Normal, plus once per second, a creature without an active attack task is pointed at the player it was spawned
    ///             for (<c>Notify("seekEntity")</c> after the task's own IsTargetableEntity check, the same mechanism as the gunfire
    ///             noise aggro). Survival players only: vanilla never targets creative/spectator players or when the world's
    ///             creature hostility is passive/off.
    ///
    /// Hooks are attached lazily from a 500 ms tick, because the task manager may not exist yet when the load event fires.
    /// All state is per server instance (no statics).
    /// </summary>
    public sealed class CreatureModes : IDisposable
    {
        private const string InertStat = "matestinert";
        private const double AggroRange = 80.0;
        private const long AggroIntervalMs = 1000;

        private sealed class Tracked
        {
            public Entity Entity;
            public int Mode;
            public AiTaskManager Tm;
            public bool Hooked;
            public bool Applied;
            public long NextAggroMs;
            public ActionBoolReturn<IAiTask> ShouldExecute;
            public AiTaskManager.OnExecuteTaskDelegate Execute;
            public Action<IAiTask> Started;
        }

        private readonly ICoreServerAPI sapi;
        private readonly Dictionary<long, Tracked> tracked = new Dictionary<long, Tracked>();
        private readonly List<long> scratch = new List<long>();
        private long tickId;

        public CreatureModes(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            sapi.Event.OnEntitySpawn += OnEntityAppeared;
            sapi.Event.OnEntityLoaded += OnEntityAppeared;
            sapi.Event.OnEntityDespawn += OnEntityGone;
            tickId = sapi.Event.RegisterGameTickListener(Tick, ex => sapi.Logger.Warning("[ModernArsenal] creature mode tick: {0}", ex.Message), 500);
        }

        public static string ModeName(int mode)
        {
            switch (mode)
            {
                case CreatureMode.Inert: return "inert";
                case CreatureMode.Passive: return "passive";
                case CreatureMode.Aggressive: return "aggressive";
                default: return "normal";
            }
        }

        private static int ModeOf(string name)
        {
            switch (name)
            {
                case "inert": return CreatureMode.Inert;
                case "passive": return CreatureMode.Passive;
                case "aggressive": return CreatureMode.Aggressive;
                default: return CreatureMode.Normal;
            }
        }

        /// <summary>Marks the entity (persisted attributes). Call BEFORE spawning; <see cref="Track"/> after.</summary>
        public static void Mark(Entity e, int mode, string ownerUid)
        {
            e.Attributes.SetBool(TestMenuIds.AttrSpawned, true);
            e.Attributes.SetString(TestMenuIds.AttrMode, ModeName(mode));
            if (ownerUid != null) e.Attributes.SetString(TestMenuIds.AttrOwner, ownerUid);
        }

        public void Track(Entity e)
        {
            if (e == null || e.Attributes == null || !e.Attributes.GetBool(TestMenuIds.AttrSpawned)) return;
            string name = e.Attributes.GetString(TestMenuIds.AttrMode, null);
            if (name == null) return;
            int mode = ModeOf(name);
            if (mode == CreatureMode.Normal) return; // nothing to enforce
            if (tracked.ContainsKey(e.EntityId)) return;
            tracked[e.EntityId] = new Tracked { Entity = e, Mode = mode };
        }

        /// <summary>Tries to point an aggressive creature at its owner right now. Returns true when it started to seek the player.</summary>
        public bool EngageNow(Entity e)
        {
            if (e == null || !tracked.TryGetValue(e.EntityId, out Tracked t) || t.Mode != CreatureMode.Aggressive) return false;
            t.Tm ??= e.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager;   // freshly spawned: the 500 ms tick has not filled it yet
            return t.Tm != null && TryAggro(t);
        }

        private void OnEntityAppeared(Entity e) => Track(e);

        private void OnEntityGone(Entity e, EntityDespawnData data)
        {
            if (e != null) tracked.Remove(e.EntityId);
        }

        private void Tick(float dt)
        {
            if (tracked.Count == 0) return;
            long now = sapi.World.ElapsedMilliseconds;
            scratch.Clear();
            // snapshot: vanilla task code reached from Enforce can spawn/despawn entities and so modify `tracked`
            foreach (KeyValuePair<long, Tracked> kv in new List<KeyValuePair<long, Tracked>>(tracked))
            {
                Tracked t = kv.Value;
                if (!t.Entity.Alive || !sapi.World.LoadedEntities.ContainsKey(kv.Key)) { scratch.Add(kv.Key); continue; }
                try { Enforce(t, now); }
                catch (Exception ex)
                {
                    sapi.Logger.Warning("[ModernArsenal] Test creature mode failed for {0}: {1}", t.Entity.Code, ex.Message);
                    scratch.Add(kv.Key); // do not retry (and do not spam)
                }
            }
            foreach (long id in scratch) tracked.Remove(id);
        }

        private void Enforce(Tracked t, long now)
        {
            if (!t.Hooked)
            {
                t.Tm = t.Entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager;
                if (t.Tm == null) return; // not initialised yet (or no AI at all); try again next tick
                Hook(t);
            }

            switch (t.Mode)
            {
                case CreatureMode.Inert:
                    if (!t.Applied)
                    {
                        t.Applied = true;
                        t.Tm.StopTasks();
                        if (t.Entity is EntityAgent agent)
                        {
                            agent.Controls.StopAllMovement();
                            agent.Stats.Set("walkspeed", InertStat, -1f, false);
                        }
                    }
                    break;

                case CreatureMode.Passive:
                    foreach (IAiTask task in t.Tm.ActiveTasksBySlot)
                    {
                        if (task != null && Vetoes(t.Mode, task)) t.Tm.StopTask(task.Slot);
                    }
                    break;

                case CreatureMode.Aggressive:
                    if (now >= t.NextAggroMs)
                    {
                        t.NextAggroMs = now + AggroIntervalMs;
                        if (!HasActiveAttack(t.Tm)) TryAggro(t);
                    }
                    break;
            }
        }

        private void Hook(Tracked t)
        {
            t.Hooked = true;
            if (t.Mode != CreatureMode.Inert && t.Mode != CreatureMode.Passive) return;
            int mode = t.Mode;
            AiTaskManager tm = t.Tm;
            t.ShouldExecute = task => !Vetoes(mode, task);
            t.Execute = (toExecute, active) => !Vetoes(mode, toExecute);
            t.Started = task => { if (Vetoes(mode, task)) tm.StopTask(task.Slot); };
            tm.OnShouldExecuteTask += t.ShouldExecute;
            tm.OnExecuteTask += t.Execute;
            tm.OnTaskStarted += t.Started;
        }

        private static bool Vetoes(int mode, IAiTask task)
        {
            if (mode == CreatureMode.Inert) return true;
            // a bell's alarm summons non-passive drifters and has no player target to test
            if (task != null && task.GetType().Name.StartsWith("AiTaskBellAlarm")) return true;
            // Passive: only attack-type tasks that have picked a player as their target.
            return IsAttackTask(task) && task is AiTaskBaseTargetable bt && bt.TargetEntity is EntityPlayer;
        }

        private static bool IsAttackTask(IAiTask task)
        {
            return task is AiTaskSeekEntity || task is AiTaskMeleeAttack || task is AiTaskThrowAtEntity
                || task is AiTaskTurretMode || task is AiTaskStayInRange;
        }

        private static bool HasActiveAttack(AiTaskManager tm)
        {
            foreach (IAiTask task in tm.ActiveTasksBySlot)
            {
                if (task != null && IsAttackTask(task) && task is AiTaskBaseTargetable bt && bt.TargetEntity != null && bt.TargetEntity.Alive) return true;
            }
            return false;
        }

        private bool TryAggro(Tracked t)
        {
            if (t.Tm == null) return false;
            string uid = t.Entity.Attributes.GetString(TestMenuIds.AttrOwner, null);
            Entity player = uid == null ? null : sapi.World.PlayerByUid(uid)?.Entity;
            if (player == null || !player.Alive || player.Pos.Dimension != t.Entity.Pos.Dimension) return false;
            if (player.Pos.SquareDistanceTo(t.Entity.Pos) > AggroRange * AggroRange) return false;

            foreach (AiTaskSeekEntity seek in t.Tm.GetTasks<AiTaskSeekEntity>())
            {
                if (!seek.IsTargetableEntity(player, (float)AggroRange)) continue;
                t.Entity.Notify("seekEntity", player);
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            sapi.Event.OnEntitySpawn -= OnEntityAppeared;
            sapi.Event.OnEntityLoaded -= OnEntityAppeared;
            sapi.Event.OnEntityDespawn -= OnEntityGone;
            if (tickId != 0) sapi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            tracked.Clear();
        }
    }
}
