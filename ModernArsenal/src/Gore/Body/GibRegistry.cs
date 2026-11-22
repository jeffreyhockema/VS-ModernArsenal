using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 (server). Server-wide cap of loaded gib entities (GoreServerConfig.MaxGibs, oldest removed first). Gibs register
    /// themselves when they are initialized (fresh spawn or loaded from the save) and unregister on despawn / unload.
    /// </summary>
    internal sealed class GibRegistry
    {
        private readonly ICoreServerAPI sapi;
        private readonly LinkedList<long> order = new LinkedList<long>();
        private readonly Dictionary<long, LinkedListNode<long>> nodes = new Dictionary<long, LinkedListNode<long>>();
        /// <summary>Short-lived cosmetic pieces (head-burst bits): removed before any harvestable gib when the cap is reached.</summary>
        private readonly HashSet<long> transient = new HashSet<long>();

        public static GibRegistry Current { get; private set; }

        public GibRegistry(ICoreServerAPI sapi)
        {
            this.sapi = sapi;
            Current = this;
        }

        public int Count => nodes.Count;

        public void Add(Entity gib, bool isTransient = false)
        {
            if (gib == null || nodes.ContainsKey(gib.EntityId)) return;
            nodes[gib.EntityId] = order.AddLast(gib.EntityId);
            if (isTransient) transient.Add(gib.EntityId);
            int cap = Math.Max(0, GoreSettings.Server.MaxGibs);
            int guard = 0;
            while (nodes.Count > cap && order.First != null && guard++ < 64)
            {
                long oldest = order.First.Value;
                if (transient.Count > 0)
                {
                    // the oldest transient bit goes first (harvestable pieces stay as long as possible)
                    for (LinkedListNode<long> n = order.First; n != null; n = n.Next)
                        if (transient.Contains(n.Value)) { oldest = n.Value; break; }
                }
                Remove(oldest);
                try
                {
                    Entity e = sapi.World.GetEntityById(oldest);
                    // a harvestable piece pushed out by the cap gives its share back as items on the ground (burst bits have none)
                    if (e is MAEntityGib eg && !eg.IsBurstBit) eg.DropHarvestOnGround();
                    if (e != null && e.State != EnumEntityState.Despawned) sapi.World.DespawnEntity(e, new EntityDespawnData { Reason = EnumDespawnReason.Expire });
                }
                catch (Exception ex) { SafeRun.Warn(sapi.Logger, "server.gore-gibcap", "Gore: removing the oldest gib failed", ex); }
            }
        }

        public void Remove(long id)
        {
            if (nodes.TryGetValue(id, out LinkedListNode<long> n))
            {
                order.Remove(n);
                nodes.Remove(id);
                transient.Remove(id);
            }
        }

        public IEnumerable<long> Ids => nodes.Keys;

        public void Dispose()
        {
            order.Clear();
            nodes.Clear();
            transient.Clear();
            if (Current == this) Current = null;
        }
    }
}
