using System;
using System.Collections.Generic;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// Case wear of the rounds in a gun (v0.500): runs of (tier, count) in firing order (the first run fires first: rounds fire in the
    /// order they were loaded). One worn round no longer marks the whole magazine: 29 factory rounds and 1 tired one stay 29 + 1, each
    /// shot leaves the case of its own round, and a type swap or unload returns every tier as its own stack. Pure list logic; the stack
    /// attribute (<see cref="ArsenalAttr.LoadedTiers"/>) is read and written by <see cref="GunStackUtil"/>.
    /// </summary>
    public static class LoadedRounds
    {
        /// <summary>
        /// The runs of a gun holding <paramref name="ammo"/> rounds, from the stored flat list (tier, count, tier, count ...; null when
        /// absent). Guns from before v0.500 have only one tier for all rounds (<paramref name="legacyTier"/>). The ammo count is the truth:
        /// rounds counted but not in the list (loaded by a path that does not track tiers: creative, test kits) are factory rounds at the end;
        /// rounds in the list beyond the count are dropped from the front (they were fired).
        /// </summary>
        public static List<(int tier, int count)> Read(int[] flat, int legacyTier, int ammo)
        {
            var runs = new List<(int tier, int count)>();
            if (ammo <= 0) return runs;
            if (flat == null) { Append(runs, legacyTier, ammo); return runs; }
            for (int i = 0; i + 1 < flat.Length; i += 2) Append(runs, flat[i], flat[i + 1]);
            int sum = Count(runs);
            if (sum > ammo) TakeFront(runs, sum - ammo);
            else if (sum < ammo) Append(runs, 0, ammo - sum);
            return runs;
        }

        /// <summary>The flat attribute value of the runs; null when every round is factory ammo (the attribute is then removed).</summary>
        public static int[] Write(List<(int tier, int count)> runs)
        {
            bool worn = false;
            foreach (var r in runs) if (r.count > 0 && r.tier > 0) worn = true;
            if (!worn) return null;
            var flat = new List<int>(runs.Count * 2);
            foreach (var r in runs)
            {
                if (r.count <= 0) continue;
                flat.Add(r.tier);
                flat.Add(r.count);
            }
            return flat.ToArray();
        }

        public static int Count(List<(int tier, int count)> runs)
        {
            int n = 0;
            foreach (var r in runs) n += r.count;
            return n;
        }

        /// <summary>Adds rounds that fire after the ones already loaded (merged into the last run when it has the same tier).</summary>
        public static void Append(List<(int tier, int count)> runs, int tier, int count)
        {
            if (count <= 0) return;
            tier = Math.Max(0, Math.Min(CaseWear.MaxTier, tier));
            int last = runs.Count - 1;
            if (last >= 0 && runs[last].tier == tier) runs[last] = (tier, runs[last].count + count);
            else runs.Add((tier, count));
        }

        /// <summary>Tier of the round that fires next (0 when empty).</summary>
        public static int Next(List<(int tier, int count)> runs) => runs.Count > 0 ? runs[0].tier : 0;

        /// <summary>Removes the next <paramref name="count"/> rounds to fire (one per shot); returns the tier of the first one.</summary>
        public static int TakeFront(List<(int tier, int count)> runs, int count = 1)
        {
            int first = Next(runs);
            while (count > 0 && runs.Count > 0)
            {
                int n = Math.Min(count, runs[0].count);
                count -= n;
                if (n >= runs[0].count) runs.RemoveAt(0);
                else runs[0] = (runs[0].tier, runs[0].count - n);
            }
            return first;
        }

        /// <summary>Removes the last <paramref name="count"/> rounds loaded (a smaller magazine fitted: the surplus); returns them per run.</summary>
        public static List<(int tier, int count)> TakeBack(List<(int tier, int count)> runs, int count)
        {
            var taken = new List<(int tier, int count)>();
            while (count > 0 && runs.Count > 0)
            {
                int last = runs.Count - 1;
                int n = Math.Min(count, runs[last].count);
                count -= n;
                taken.Add((runs[last].tier, n));
                if (n >= runs[last].count) runs.RemoveAt(last);
                else runs[last] = (runs[last].tier, runs[last].count - n);
            }
            return taken;
        }

        /// <summary>The counts per tier (index 0..MaxTier) of some runs: what goes back to the inventory as one stack per tier.</summary>
        public static int[] PerTier(List<(int tier, int count)> runs)
        {
            var per = new int[CaseWear.MaxTier + 1];
            foreach (var r in runs) per[Math.Max(0, Math.Min(CaseWear.MaxTier, r.tier))] += r.count;
            return per;
        }
    }
}
