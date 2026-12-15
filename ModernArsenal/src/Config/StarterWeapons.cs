using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace ModernArsenal.Config
{
    /// <summary>v053-worldopts: <c>config/starterweapons.json</c>, the choices of the world setting "Starter weapon" and the kit rules.</summary>
    public class StarterWeaponData
    {
        /// <summary>The gun used when the world value is missing or unusable (the old default kit's gun).</summary>
        [JsonProperty("default")] public string Default = "marlin39a";
        /// <summary>Durability of the starter gun, fraction 0..1 (the rusted "worn" flag is never set).</summary>
        [JsonProperty("durability")] public float Durability = 0.5f;
        /// <summary>The damage pool of the loose rounds: <see cref="PoolRounds"/> rounds of <see cref="PoolDamagePerShot"/> (the default kit: 100 .22 LR at 3.6).</summary>
        [JsonProperty("poolRounds")] public int PoolRounds = 100;
        [JsonProperty("poolDamagePerShot")] public float PoolDamagePerShot = 3.6f;
        /// <summary>The gun ids offered, in the order of the Create World dropdown ("none" is built in and not listed).</summary>
        [JsonProperty("weapons")] public List<string> Weapons = new List<string>();
    }

    /// <summary>What the kit needs to know of a gun, read from its item (firearm caliber, damage x pellets, magazine size).</summary>
    public class StarterGunStats
    {
        public string Caliber;
        /// <summary>Damage of one round as fired: the gun's damage x its pellets (a shotgun shell counts all its pellets).</summary>
        public float DamagePerShot;
        public int MagSize;
    }

    /// <summary>Where the starting kit comes from (<see cref="StarterWeapons.Source"/>).</summary>
    public enum StartKitSource { Off, Server, World }

    /// <summary>
    /// v053-worldopts. The world setting "Starter weapon" (<c>maStarterWeapon</c> in worldconfig.json, Create World screen, Modern Arsenal tab) and its
    /// kit rules, as pure logic:
    /// <list type="bullet">
    /// <item>The kit of a starter gun: the gun at <see cref="StarterWeaponData.Durability"/> with a full magazine of standard rounds, plus
    /// <c>loose = round(poolRounds x poolDamagePerShot / damagePerShot)</c> standard rounds of its caliber (at least 1). The magazine is not taken out of the pool:
    /// every gun comes ready to fire, as the default Marlin 39A always came with its 19-round tube full on top of its 100 loose rounds, so the formula gives
    /// the old default kit exactly (19 + 100) and every other gun the same damage in its pouch (Lee-Enfield SMLE: 10 + 24).</item>
    /// <item>Precedence (as the era limit: the server option follows the world by default, an explicit server value wins): <c>StartingKit</c> false = no kit;
    /// <c>StartingKitItems</c> null (the default) = the world setting; a list = that list, whatever the world says.</item>
    /// </list>
    /// </summary>
    public static class StarterWeapons
    {
        public const string WorldKey = "maStarterWeapon";
        public const string NoneValue = "none";
        public const string DataAsset = "modernarsenal:config/starterweapons.json";

        /// <summary>The data the server loaded (null until then; the defaults of <see cref="StarterWeaponData"/> with the Marlin 39A alone are used).</summary>
        public static StarterWeaponData Current;

        public static StarterWeaponData Fallback() => new StarterWeaponData { Weapons = new List<string> { "marlin39a" } };

        private static string Norm(string s) => (s ?? "").Trim().ToLowerInvariant();

        private static float PoolOf(StarterWeaponData d)
        {
            float pool = (d?.PoolRounds ?? 100) * (d?.PoolDamagePerShot ?? 3.6f);
            return float.IsNaN(pool) || float.IsInfinity(pool) || pool <= 0f ? 360f : pool;
        }

        private static int ClampRounds(double v) => (int)Math.Max(1, Math.Min(StartKit.MaxQuantity, Math.Round(v, MidpointRounding.AwayFromZero)));

        /// <summary>Loose rounds of a starter gun: round(pool / damagePerShot), 1..1000. An unknown damage (0, negative, NaN) gives the pool's round count.</summary>
        public static int LooseRounds(StarterWeaponData d, float damagePerShot)
        {
            if (float.IsNaN(damagePerShot) || float.IsInfinity(damagePerShot) || damagePerShot <= 0f) return ClampRounds(d?.PoolRounds ?? 100);
            return ClampRounds(PoolOf(d) / damagePerShot);
        }

        /// <summary>The era fallback: <paramref name="quantity"/> rounds at <paramref name="fromDamage"/> as rounds at <paramref name="toDamage"/> with the same damage in all (1..1000); unchanged when either damage is unknown.</summary>
        public static int ScaleRounds(int quantity, float fromDamage, float toDamage)
        {
            if (quantity <= 0) return quantity;
            if (float.IsNaN(fromDamage) || float.IsNaN(toDamage) || float.IsInfinity(fromDamage) || float.IsInfinity(toDamage) || fromDamage <= 0f || toDamage <= 0f) return quantity;
            return ClampRounds((double)quantity * fromDamage / toDamage);
        }

        /// <summary>
        /// The world value as a choice: a gun id of the list, or <see cref="NoneValue"/>. Blank = the default gun. A value that is not in the list (a world made
        /// with a gun this version lacks, a typo through /worldconfig) = the default gun, with a note.
        /// </summary>
        public static string ResolveChoice(StarterWeaponData d, string world, List<string> notes = null)
        {
            d = d ?? Fallback();
            string v = Norm(world);
            string def = Norm(d.Default);
            if (v.Length == 0) return def;
            if (v == NoneValue) return NoneValue;
            foreach (string w in d.Weapons) if (Norm(w) == v) return v;
            notes?.Add("the world setting " + WorldKey + " \"" + world + "\" is not a starter weapon of this version: the " + def + " instead");
            return def;
        }

        /// <summary>The kit of one starter gun: the gun (1, full magazine, the data's durability) and its loose standard rounds by the damage pool.</summary>
        public static List<StartKitEntry> KitFor(StarterWeaponData d, string gunId, StarterGunStats stats)
        {
            d = d ?? Fallback();
            var kit = new List<StartKitEntry>();
            if (string.IsNullOrEmpty(gunId) || stats == null) return kit;
            float dur = float.IsNaN(d.Durability) ? 0.5f : Math.Max(0f, Math.Min(1f, d.Durability));
            kit.Add(new StartKitEntry { Code = Shared.ArsenalIds.ModId + ":" + Shared.ArsenalIds.GunCodePrefix + Norm(gunId), Quantity = 1, Loaded = Math.Max(0, stats.MagSize), Durability = dur });
            if (!string.IsNullOrEmpty(stats.Caliber))
                kit.Add(new StartKitEntry { Code = Shared.ArsenalIds.ModId + ":ammo-" + Norm(stats.Caliber), Quantity = LooseRounds(d, stats.DamagePerShot) });
            return kit;
        }

        /// <summary>
        /// The kit of the world setting. <paramref name="choice"/> comes from <see cref="ResolveChoice"/>. <paramref name="usable"/>: the gun item exists and
        /// is not in DisabledGuns; <paramref name="stats"/> reads the gun (null = unknown). An unusable choice becomes the default gun; a gun past the era
        /// cap becomes the first allowed gun of the era's starter fallback (<see cref="StartKit.EraFallback"/>), and the kit is built for that gun with the
        /// same pool formula (so the 1918 kit is a Lee-Enfield SMLE with 10 + 24 rounds). <paramref name="finalGun"/> = the gun actually given (null = none).
        /// </summary>
        public static List<StartKitEntry> WorldKit(StarterWeaponData d, string choice, Func<string, bool> usable, Func<string, StarterGunStats> stats,
            Shared.EraLimits era, List<string> notes, out string finalGun)
        {
            d = d ?? Fallback();
            finalGun = null;
            string gun = Norm(choice);
            if (gun.Length == 0 || gun == NoneValue) return new List<StartKitEntry>();
            if (usable != null && !usable(gun))
            {
                string def = Norm(d.Default);
                if (def == gun || (usable != null && !usable(def))) { notes?.Add("the starter weapon " + gun + " is missing or disabled on this server and so is the default " + def + ": no gun"); return new List<StartKitEntry>(); }
                notes?.Add("the starter weapon " + gun + " is missing or disabled on this server: the " + def + " instead");
                gun = def;
            }
            if (era != null && era.HasCap && era.IsGunBlocked(gun))
            {
                string fb = StartKit.EraFallback(era, usable);
                if (fb == null) { notes?.Add("the " + gun + " is past the era limit " + era.Cap + " and no fallback gun is allowed: no gun"); return new List<StartKitEntry>(); }
                notes?.Add("the " + gun + " is past the era limit " + era.Cap + ": the kit gives the " + fb + " instead");
                gun = fb;
            }
            StarterGunStats s = stats?.Invoke(gun);
            if (s == null) { notes?.Add("the " + gun + " could not be read: no gun"); return new List<StartKitEntry>(); }
            finalGun = gun;
            return KitFor(d, gun, s);
        }

        /// <summary>Precedence of the server options over the world setting: StartingKit false = off; StartingKitItems set (not null) = the server's list; else the world setting.</summary>
        public static StartKitSource Source(bool startingKit, List<StartKitEntry> serverItems)
            => !startingKit ? StartKitSource.Off : serverItems != null ? StartKitSource.Server : StartKitSource.World;
    }
}
