using System;
using System.Collections.Generic;

namespace ModernArsenal.Gore.Shared
{
    /// <summary>
    /// review-2026-12: a small bounded LRU map (the gib mesh caches). Not thread-safe by itself: the caller locks (the gib meshes are
    /// built on the client main thread, the lock only guards against a stray caller). Values are kept until evicted or cleared;
    /// <see cref="Capacity"/> is fixed at construction.
    /// </summary>
    internal sealed class GoreLru<TKey, TValue>
    {
        private readonly Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>> map;
        private readonly LinkedList<KeyValuePair<TKey, TValue>> order = new LinkedList<KeyValuePair<TKey, TValue>>();

        public int Capacity { get; }
        public int Count => map.Count;

        public GoreLru(int capacity, IEqualityComparer<TKey> comparer = null)
        {
            Capacity = Math.Max(1, capacity);
            map = new Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>>(comparer ?? EqualityComparer<TKey>.Default);
        }

        /// <summary>Looks up a value and marks it as the most recently used.</summary>
        public bool TryGet(TKey key, out TValue value)
        {
            if (key != null && map.TryGetValue(key, out var node))
            {
                if (node != order.First) { order.Remove(node); order.AddFirst(node); }
                value = node.Value.Value;
                return true;
            }
            value = default;
            return false;
        }

        /// <summary>Adds or replaces a value (most recently used); the least recently used entry goes when over capacity.</summary>
        public void Put(TKey key, TValue value)
        {
            if (key == null) return;
            if (map.TryGetValue(key, out var old)) { order.Remove(old); map.Remove(key); }
            var node = order.AddFirst(new KeyValuePair<TKey, TValue>(key, value));
            map[key] = node;
            while (map.Count > Capacity)
            {
                var last = order.Last;
                order.RemoveLast();
                map.Remove(last.Value.Key);
            }
        }

        public bool ContainsKey(TKey key) => key != null && map.ContainsKey(key);

        public void Clear()
        {
            map.Clear();
            order.Clear();
        }
    }
}
