using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using ModernArsenal.Config;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// Numbers of one ammo type, read from the ammo item's <c>attributes.ammo</c> (data driven, see tools/datagen/ammo-types.js):
    /// <c>caliber, type, tag, tier, damageMult, armouredMult, rangeMult, spreadMult, minDamageMult, pellets, penetrates, incendiary</c>.
    /// <c>tier</c> is the final DamageSource.DamageTier of a shot with this ammo (VS armour loses protection for every tier above its own).
    /// </summary>
    public sealed class AmmoProps
    {
        public string Caliber = "";
        public string Type = AmmoTypes.Fmj;
        public string Tag = "FMJ";
        public int Tier = 3;
        public float DamageMult = 1f;
        /// <summary>Extra damage multiplier against armoured targets (AP above 1, HP below 1).</summary>
        public float ArmouredMult = 1f;
        public float RangeMult = 1f;
        public float SpreadMult = 1f;
        /// <summary>Shotgun pattern width multiplier (#4 buck 1.15, wider than 00).</summary>
        public float PatternMult = 1f;
        /// <summary>0 = keep the value of the stats.</summary>
        public float MinDamageMult = 0f;
        /// <summary>0 = the gun's own pellet count; 1 = slug.</summary>
        public int Pellets = 0;
        public bool Penetrates = true;
        public bool Incendiary = false;
        /// <summary>Case life in reloads (data: attributes.ammo.reloads), 0 = no case.</summary>
        public int Reloads = 0;
        /// <summary>Real load name, muzzle velocity (m/s) and muzzle energy (J) for the tooltip (data: ballistics-data.js).</summary>
        public string LoadName = "";
        public int V0 = 0;
        public int EnergyJ = 0;
        /// <summary>0.510: a black powder load (data: attributes.ammo.blackPowder): heavy muzzle smoke, a tooltip line.</summary>
        public bool BlackPowder = false;
        /// <summary>v053-simpleammo: a class round (data: attributes.ammo.simpleClass): it fires as the gun's own load (<see cref="ForGun"/>).</summary>
        public bool ClassRound = false;
        /// <summary>v053-simpleammo: the armour tier step of a class load over the gun's standard round (data: attributes.ammo.tierDelta), used when the gun's caliber has no load of the type.</summary>
        public int TierDelta = 0;
        /// <summary>v053-simpleammo: the ammo type whose ballistic load is fired (loads.json "ammo-&lt;caliber&gt;-&lt;LoadType&gt;"). Equals <see cref="Type"/> except for a class round fired as another native load (rifle HP in a .30-30: "tip").</summary>
        public string LoadType = AmmoTypes.Fmj;

        public static readonly AmmoProps Default = new AmmoProps();

        private static readonly ConcurrentDictionary<string, AmmoProps> cache = new ConcurrentDictionary<string, AmmoProps>();

        /// <summary>Props of the round a gun of (caliber, type) takes in this world (the class round in a Simple Ammo world); an unknown pair yields the neutral defaults (never null).</summary>
        public static AmmoProps Get(IWorldAccessor world, string caliber, string type)
        {
            if (world == null || string.IsNullOrEmpty(caliber)) return Default;
            type = AmmoTypes.Normalize(type);
            string key = AmmoUtil.AmmoKey(caliber) + "|" + type;
            if (cache.TryGetValue(key, out AmmoProps hit)) return hit;
            Item item = AmmoUtil.AmmoItem(world, caliber, type);
            if (item == null) return Default;   // items are not registered yet: do not cache
            AmmoProps p = FromItem(item, caliber, type);
            cache[key] = p;
            return p;
        }

        /// <summary>
        /// v053-simpleammo: the numbers a gun of <paramref name="caliber"/> fires a round of <paramref name="type"/> with. Classic world (or a caliber whose class keeps
        /// its own items): the round's own props (<see cref="Get"/>). Simple Ammo world: the class round is fired as the gun's OWN load, so the gun's stats
        /// dominate: the first native load of the type chain (<see cref="SimpleAmmoRules.TypeChain"/>: hp, then tip) with all its numbers (armour tier, damage,
        /// range, the ballistic load); a type the caliber never had fires the gun's standard load with the class load's own multipliers and its armour tier step
        /// over the gun's standard round. <see cref="Type"/> stays the loaded (class) type; <see cref="LoadType"/> names the ballistic load.
        /// </summary>
        public static AmmoProps ForGun(IWorldAccessor world, string caliber, string type)
        {
            SimpleAmmoRules sa = SimpleAmmoRules.Active;
            if (world == null || string.IsNullOrEmpty(caliber) || sa == null || !sa.Enabled || !sa.HasClassItems(caliber)) return Get(world, caliber, type);
            type = AmmoTypes.Normalize(type);
            string key = "gun|" + caliber + "|" + type;
            if (cache.TryGetValue(key, out AmmoProps hit)) return hit;
            if (world.Items.Count == 0) return Get(world, caliber, type);   // items are not registered yet: do not cache
            AmmoProps p = null;
            foreach (string t in sa.TypeChain(type))
            {
                Item native = AmmoUtil.AmmoItemOf(world, caliber, t);
                if (native == null) continue;
                p = FromItem(native, caliber, t);
                p.Type = type;
                p.LoadType = t;
                break;
            }
            if (p == null)
            {
                AmmoProps cls = Get(world, caliber, type);
                Item std = AmmoUtil.AmmoItemOf(world, caliber, AmmoTypes.Fmj);
                if (cls == Default || std == null) return cls;
                AmmoProps baseRound = FromItem(std, caliber, AmmoTypes.Fmj);
                p = (AmmoProps)cls.MemberwiseClone();
                p.Caliber = caliber;
                p.Type = type;
                p.LoadType = AmmoTypes.Fmj;
                p.Tier = baseRound.Tier + cls.TierDelta;
                p.Reloads = baseRound.Reloads;
                p.LoadName = baseRound.LoadName; p.V0 = baseRound.V0; p.EnergyJ = baseRound.EnergyJ;
            }
            cache[key] = p;
            return p;
        }

        public static AmmoProps FromItem(Item item, string caliber, string type)
        {
            var p = new AmmoProps { Caliber = caliber, Type = type, LoadType = type, Tag = type.ToUpperInvariant() };
            JsonObject j = item?.Attributes?["ammo"];
            if (j == null || !j.Exists) return p;
            p.Tag = j["tag"].AsString(p.Tag);
            p.Tier = j["tier"].AsInt(p.Tier);
            p.DamageMult = Math.Max(0f, j["damageMult"].AsFloat(1f));
            p.ArmouredMult = Math.Max(0f, j["armouredMult"].AsFloat(1f));
            p.RangeMult = Math.Max(0.05f, j["rangeMult"].AsFloat(1f));
            p.SpreadMult = Math.Max(0f, j["spreadMult"].AsFloat(1f));
            p.PatternMult = Math.Max(0f, j["patternMult"].AsFloat(1f));
            p.MinDamageMult = Math.Max(0f, j["minDamageMult"].AsFloat(0f));
            p.Pellets = Math.Max(0, j["pellets"].AsInt(0));
            p.Penetrates = j["penetrates"].AsBool(true);
            p.Incendiary = j["incendiary"].AsBool(false);
            p.Reloads = Math.Max(0, j["reloads"].AsInt(0));
            p.LoadName = j["load"].AsString("");
            p.V0 = Math.Max(0, j["v0"].AsInt(0));
            p.EnergyJ = Math.Max(0, j["energyJ"].AsInt(0));
            p.BlackPowder = j["blackPowder"].AsBool(false);
            p.ClassRound = j["simpleClass"].AsBool(false);   // v053-simpleammo
            p.TierDelta = j["tierDelta"].AsInt(0);
            return p;
        }

        /// <summary>Clears the cache (config / asset reload).</summary>
        public static void ClearCache() => cache.Clear();
    }

    /// <summary>Ammo type ids, ordering and the server switch.</summary>
    public static class AmmoTypes
    {
        public const string Fmj = "fmj";
        /// <summary>Canonical order used by the cycle key and the HUD.</summary>
        public static readonly string[] Order = { "fmj", "ap", "hp", "inc", "slug", "sub", "m193", "match", "plusp", "buck4", "brass", "38spl", "bird", "tip", BlackPowder, CorrodedRounds.Type };   // v06g-loads: .38 Special in the .357, 12 ga birdshot, polymer-tip .30-30; 0.510: black powder, then the v07-bridge corroded rounds "old" (appended: saves keep their indices)

        /// <summary>0.510: the black powder handload type of every reloadable caliber (and the .22 LR).</summary>
        public const string BlackPowder = "bp";

        /// <summary>True for the black powder type ("bp") or a black powder ammo / load code ("ammo-9mm-bp", "modernarsenal:ammo-9mm-bp").</summary>
        public static bool IsBlackPowder(string typeOrCode)
            => !string.IsNullOrEmpty(typeOrCode) && (string.Equals(typeOrCode, BlackPowder, StringComparison.OrdinalIgnoreCase) || typeOrCode.EndsWith("-" + BlackPowder, StringComparison.OrdinalIgnoreCase));

        public static bool Enabled => ArsenalConfig.Current.EnableAmmoTypes;

        public static string Normalize(string type)
        {
            if (string.IsNullOrEmpty(type)) return Fmj;
            type = type.ToLowerInvariant();
            return Array.IndexOf(Order, type) >= 0 ? type : Fmj;
        }

        public static int OrderIndex(string type) => Math.Max(0, Array.IndexOf(Order, Normalize(type)));

        private static readonly ConcurrentDictionary<string, string[]> typesByCaliber = new ConcurrentDictionary<string, string[]>();

        /// <summary>v06r-gorebal BAL-5: forgets the per-caliber type lists (they are keyed by caliber string and would outlive a session).</summary>
        public static void ClearCache() => typesByCaliber.Clear();

        /// <summary>All types that exist as items for a caliber (canonical order; just "fmj" when ammo types are disabled).</summary>
        public static string[] TypesFor(IWorldAccessor world, string caliber)
        {
            if (!Enabled || world == null || string.IsNullOrEmpty(caliber)) return new[] { Fmj };
            caliber = AmmoUtil.AmmoKey(caliber);   // v053-simpleammo: the class's loads in a Simple Ammo world
            if (typesByCaliber.TryGetValue(caliber, out string[] hit)) return hit;
            var list = new List<string>();
            foreach (Item item in world.Items)
            {
                if (item?.Code == null || item.Code.Domain != ArsenalIds.ModId || !(item.Code.Path.StartsWith("ammo-", StringComparison.Ordinal) || item.Code.Path.StartsWith(CorrodedRounds.ItemPrefix, StringComparison.Ordinal))) continue;   // v07-bridge: corroded rounds are the "old" type
                JsonObject j = item.Attributes?["ammo"];
                if (j == null || !j.Exists || !string.Equals(j["caliber"].AsString(null), caliber, StringComparison.OrdinalIgnoreCase)) continue;
                string t = Normalize(j["type"].AsString(Fmj));
                if (!list.Contains(t)) list.Add(t);
            }
            if (list.Count == 0) list.Add(Fmj);
            list.Sort((a, b) => OrderIndex(a).CompareTo(OrderIndex(b)));
            string[] arr = list.ToArray();
            if (world.Items.Count > 0) typesByCaliber[caliber] = arr;
            return arr;
        }

        /// <summary>Short display tag ("AP", "SLUG", "BUCK") of a caliber's type.</summary>
        public static string Tag(IWorldAccessor world, string caliber, string type) => AmmoProps.Get(world, caliber, type).Tag;
    }
}
