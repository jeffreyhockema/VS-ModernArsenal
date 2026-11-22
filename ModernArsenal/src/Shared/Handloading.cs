using System;
using System.Collections.Generic;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// Pure rules of the spent-case recovery (handloading, 0.4): config normalisation and the per-shot recovery roll.
    /// No game state, so the unit tests cover it directly. The server side is <c>Firearms/Server/CasingRecovery</c>.
    /// </summary>
    public static class CasingRules
    {
        public const string ModeInventory = "inventory";
        public const string ModeGround = "ground";
        public const string ModeOff = "off";
        public const float DefaultChance = 0.8f;

        /// <summary>"inventory", "ground" or "off" (case-insensitive, trimmed); anything else is null.</summary>
        public static string ParseMode(string text)
        {
            switch ((text ?? "").Trim().ToLowerInvariant())
            {
                case ModeInventory: return ModeInventory;
                case ModeGround: return ModeGround;
                case ModeOff: return ModeOff;
                default: return null;
            }
        }

        /// <summary>The mode a config value means: an unknown or empty value falls back to the default ("inventory").</summary>
        public static string NormalizeMode(string text) => ParseMode(text) ?? ModeInventory;

        /// <summary>Clamps the chance to 0..1; NaN / infinity become the default.</summary>
        public static float NormalizeChance(float chance)
        {
            if (float.IsNaN(chance) || float.IsInfinity(chance)) return DefaultChance;
            return Math.Max(0f, Math.Min(1f, chance));
        }

        /// <summary>True when the case of one shot is recovered. <paramref name="rand01"/> is a uniform sample in [0, 1).</summary>
        public static bool Roll(float chance, double rand01)
        {
            chance = NormalizeChance(chance);
            if (chance <= 0f) return false;
            if (chance >= 1f) return true;
            return rand01 < chance;
        }
    }

    /// <summary>One flushed batch: <see cref="Count"/> cases of item <see cref="Code"/> for player <see cref="Owner"/>.</summary>
    public readonly struct CasingBatch
    {
        public readonly string Owner;
        public readonly string Code;
        public readonly int Count;

        public CasingBatch(string owner, string code, int count) { Owner = owner; Code = code; Count = count; }

        public override string ToString() => Owner + ":" + Code + "x" + Count;
    }

    /// <summary>
    /// Accumulates recovered cases per player and releases them in batches, so full-auto fire costs one inventory update (or one
    /// dropped item entity) per player and case type every <see cref="FlushMs"/> instead of one per shot. A player's batch is due
    /// <see cref="FlushMs"/> after the first case that started it. Not thread-safe (server main thread only).
    /// </summary>
    public sealed class CasingLedger
    {
        public const long DefaultFlushMs = 500;

        private sealed class Pending
        {
            public long FirstMs;
            public readonly Dictionary<string, int> Counts = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        private readonly Dictionary<string, Pending> pending = new Dictionary<string, Pending>(StringComparer.Ordinal);

        public long FlushMs { get; }

        public CasingLedger(long flushMs = DefaultFlushMs) { FlushMs = Math.Max(0, flushMs); }

        /// <summary>Number of players with cases waiting.</summary>
        public int Owners => pending.Count;

        /// <summary>Adds <paramref name="count"/> cases of <paramref name="code"/> for <paramref name="owner"/>.</summary>
        public void Add(string owner, string code, int count, long nowMs)
        {
            if (string.IsNullOrEmpty(owner) || string.IsNullOrEmpty(code) || count <= 0) return;
            if (!pending.TryGetValue(owner, out Pending p))
            {
                p = new Pending { FirstMs = nowMs };
                pending[owner] = p;
            }
            p.Counts.TryGetValue(code, out int have);
            p.Counts[code] = have + count;
        }

        /// <summary>Cases waiting for one player (all codes).</summary>
        public int PendingCount(string owner)
        {
            if (owner == null || !pending.TryGetValue(owner, out Pending p)) return 0;
            int n = 0;
            foreach (int c in p.Counts.Values) n += c;
            return n;
        }

        /// <summary>
        /// Removes and returns every batch that is due at <paramref name="nowMs"/> (or every batch when <paramref name="all"/>).
        /// Batches come out per player and case code, in a stable order (owner, then code).
        /// </summary>
        public List<CasingBatch> TakeDue(long nowMs, bool all = false)
        {
            var res = new List<CasingBatch>();
            if (pending.Count == 0) return res;
            List<string> due = null;
            foreach (KeyValuePair<string, Pending> kv in pending)
                if (all || nowMs - kv.Value.FirstMs >= FlushMs) (due ??= new List<string>()).Add(kv.Key);
            if (due == null) return res;
            due.Sort(StringComparer.Ordinal);
            foreach (string owner in due)
            {
                var codes = new List<string>(pending[owner].Counts.Keys);
                codes.Sort(StringComparer.Ordinal);
                foreach (string code in codes) res.Add(new CasingBatch(owner, code, pending[owner].Counts[code]));
                pending.Remove(owner);
            }
            return res;
        }

        /// <summary>Forgets a player's waiting cases (disconnect / death: the brass is lost).</summary>
        public void Drop(string owner)
        {
            if (owner != null) pending.Remove(owner);
        }

        public void Clear() => pending.Clear();
    }
}
