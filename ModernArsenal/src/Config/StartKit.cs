using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Vintagestory.API.Common;

namespace ModernArsenal.Config
{
    /// <summary>One line of the starting kit (<see cref="ArsenalConfig.StartingKitItems"/>).</summary>
    public class StartKitEntry
    {
        /// <summary>Item or block code ("modernarsenal:gun-m1911"); without a domain the mod's own domain is used.</summary>
        public string Code = "";
        /// <summary>How many (1..1000); split into stacks of the item's max stack size.</summary>
        public int Quantity = 1;
        /// <summary>Guns only: rounds pre-loaded (standard ammo, capped to the magazine). Absent = empty gun.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public int? Loaded;
        /// <summary>Items with durability: fraction left, 0..1. Absent = full.</summary>
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public float? Durability;

        public override string ToString() =>
            Code + " x" + Quantity + (Loaded.HasValue ? " loaded " + Loaded.Value : "") + (Durability.HasValue ? " dur " + Durability.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "");
    }

    /// <summary>Pure logic of the starting kit (0.510): entry validation, code parsing, stack splitting and the saved set of UIDs that already got a kit.</summary>
    public static class StartKit
    {
        public const string SaveKey = "modernarsenal:startkit";
        public const int MaxQuantity = 1000;

        /// <summary>The default kit: a Marlin 39A (.22 LR) at half durability with a full tube of 19 rounds, plus one full stack of 100 loose rounds (119 in all).</summary>
        public static List<StartKitEntry> DefaultItems() => new List<StartKitEntry>
        {
            new StartKitEntry { Code = Shared.ArsenalIds.ModId + ":gun-marlin39a", Quantity = 1, Loaded = 19, Durability = 0.5f },
            new StartKitEntry { Code = Shared.ArsenalIds.ModId + ":ammo-22lr", Quantity = 100 },
        };

        /// <summary>
        /// Cleans a configured list: null list = default kit, null / blank-code entries dropped, quantity clamped to 1..1000, loaded
        /// clamped to >= 0, durability NaN / Infinity dropped and the rest clamped to 0..1. <paramref name="warn"/> gets one line per fix.
        /// An explicitly empty list stays empty (a kit of nothing).
        /// </summary>
        public static List<StartKitEntry> Sanitize(List<StartKitEntry> items, Action<string> warn = null)
        {
            if (items == null) return DefaultItems();
            var result = new List<StartKitEntry>();
            foreach (StartKitEntry e in items)
            {
                if (e == null || string.IsNullOrWhiteSpace(e.Code)) { warn?.Invoke("[ModernArsenal] StartingKitItems: an entry without a Code was removed."); continue; }
                e.Code = e.Code.Trim();
                e.Quantity = Math.Max(1, Math.Min(MaxQuantity, e.Quantity));
                if (e.Loaded.HasValue && e.Loaded.Value < 0) e.Loaded = 0;
                if (e.Durability.HasValue)
                {
                    float d = e.Durability.Value;
                    e.Durability = float.IsNaN(d) || float.IsInfinity(d) ? (float?)null : Math.Max(0f, Math.Min(1f, d));
                }
                result.Add(e);
            }
            return result;
        }

        /// <summary>"gun-m1911" or "modernarsenal:gun-m1911" or "game:apple" as an asset location (lower case); null when blank or malformed.</summary>
        public static AssetLocation ParseCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            string c = code.Trim().ToLowerInvariant();
            int colon = c.IndexOf(':');
            string domain = colon < 0 ? Shared.ArsenalIds.ModId : c.Substring(0, colon);
            string path = colon < 0 ? c : c.Substring(colon + 1);
            if (domain.Length == 0 || path.Length == 0 || path.IndexOf(':') >= 0 || path.IndexOf(' ') >= 0) return null;
            return new AssetLocation(domain, path);
        }

        /// <summary>Stack sizes for <paramref name="quantity"/> items of max stack size <paramref name="maxStack"/> (57 of 64 = one stack; 130 of 64 = 64, 64, 2).</summary>
        public static List<int> SplitQuantity(int quantity, int maxStack)
        {
            var sizes = new List<int>();
            int max = Math.Max(1, maxStack);
            quantity = Math.Max(0, Math.Min(MaxQuantity, quantity));
            while (quantity > 0) { int n = Math.Min(max, quantity); sizes.Add(n); quantity -= n; }
            return sizes;
        }

        /// <summary>Durability points left for a fraction of <paramref name="max"/>: rounded, at least 1 (a kit never hands out a broken gun), at most max.</summary>
        public static int DurabilityPoints(float fraction, int max)
        {
            if (max <= 0) return 0;
            if (float.IsNaN(fraction)) fraction = 1f;
            return Math.Max(1, Math.Min(max, (int)Math.Round(max * Math.Max(0f, Math.Min(1f, fraction)), MidpointRounding.AwayFromZero)));
        }

        /// <summary>Rounds that end up in the gun: requested, never more than the magazine, never negative.</summary>
        public static int LoadedRounds(int? requested, int magSize) => Math.Max(0, Math.Min(requested ?? 0, Math.Max(0, magSize)));

        // ---------------------------------------------------------------- the saved set of UIDs

        /// <summary>The set as UTF-8 JSON (a sorted array of strings, no BOM). Stored with <c>SaveGame.StoreData(SaveKey, bytes)</c>.</summary>
        public static byte[] SerializeUids(IEnumerable<string> uids)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (uids != null) foreach (string u in uids) if (!string.IsNullOrEmpty(u)) set.Add(u);
            var list = new List<string>(set);
            list.Sort(StringComparer.Ordinal);
            return new UTF8Encoding(false).GetBytes(JsonConvert.SerializeObject(list));
        }

        /// <summary>The saved set. null data = nothing saved yet (an empty set); unreadable data = null (the caller gives no kits rather than a second kit to everyone).</summary>
        public static HashSet<string> ParseUids(byte[] data)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (data == null || data.Length == 0) return set;
            try
            {
                List<string> list = JsonConvert.DeserializeObject<List<string>>(new UTF8Encoding(false).GetString(data));
                if (list == null) return null;
                foreach (string u in list) if (!string.IsNullOrEmpty(u)) set.Add(u);
                return set;
            }
            catch (Exception) { return null; }
        }
    }
}
