using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;


namespace ModernArsenal.Explosives
{
    /// <summary>
    /// v06r-security (SYS-2). SERVER: which grenade stack each thrower pulled the pin of. A cook belongs to THAT stack only while it is
    /// still in the active hotbar slot. A grenade that leaves the hand without a server cancel (moved in the inventory GUI, which cancels
    /// only on the client) is re-pinned: it never detonates, and the pulled state never carries over to the next grenade.
    /// </summary>
    public static class GrenadePins
    {
        public enum Outcome { Nothing, RePin, Explode, DropLive }

        /// <summary>Pure rule: what a pulled pin turns into when it is resolved without a normal throw.
        /// <paramref name="sameStackInHand"/>: the pulled stack itself is still in the active slot.</summary>
        public static Outcome Resolve(bool pulled, bool sameStackInHand, float fuseRemaining)
        {
            if (!pulled) return Outcome.Nothing;
            if (!sameStackInHand) return Outcome.RePin;
            return fuseRemaining <= 0.05f ? Outcome.Explode : Outcome.DropLive;
        }

        private static readonly Dictionary<long, (Entity entity, ItemStack stack)> pulled = new Dictionary<long, (Entity, ItemStack)>();

        public static int Count => pulled.Count;

        public static void Track(Entity byEntity, ItemStack stack)
        {
            if (byEntity == null || stack == null) return;
            pulled[byEntity.EntityId] = (byEntity, stack);
        }

        public static void Untrack(Entity byEntity)
        {
            if (byEntity != null) pulled.Remove(byEntity.EntityId);
        }

        /// <summary>True when <paramref name="slot"/> still holds the very stack whose pin <paramref name="byEntity"/> pulled.</summary>
        public static bool IsPulledStack(Entity byEntity, ItemSlot slot)
        {
            if (byEntity == null || slot?.Itemstack == null) return false;
            return pulled.TryGetValue(byEntity.EntityId, out var e) && ReferenceEquals(e.stack, slot.Itemstack);
        }

        /// <summary>SERVER tick (250 ms): a pulled stack that is no longer in the active slot is re-pinned at once. Usually iterates nothing.</summary>
        public static void Tick(Action<Entity> rePin)
        {
            if (pulled.Count == 0) return;
            List<long> drop = null;
            foreach (var kv in pulled)
            {
                try
                {
                    Entity ent = kv.Value.entity;
                    if (ent == null || !ent.Alive || ent.State == EnumEntityState.Despawned) { (drop ??= new List<long>()).Add(kv.Key); continue; }
                    if (!(ent is EntityPlayer ep) || !(ep.Player is IServerPlayer sp) || sp.ConnectionState != EnumClientState.Playing) continue;
                    ItemSlot slot = sp.InventoryManager?.ActiveHotbarSlot;
                    if (!ReferenceEquals(slot?.Itemstack, kv.Value.stack)) (drop ??= new List<long>()).Add(kv.Key);
                }
                catch (Exception) { (drop ??= new List<long>()).Add(kv.Key); }
            }
            if (drop == null) return;
            foreach (long id in drop)
            {
                if (!pulled.TryGetValue(id, out var e)) continue;
                pulled.Remove(id);
                try { rePin(e.entity); } catch (Exception) { }
            }
        }

        public static void Clear() => pulled.Clear();
    }
}
