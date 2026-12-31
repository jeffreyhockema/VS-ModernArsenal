using System;
using System.Collections.Generic;
using Vintagestory.API.Datastructures;
using ModernArsenal.Shared;

namespace ModernArsenal.Bridge
{
    /// <summary>
    /// v07-bridge: pure rules of the cross-mod bridge (docs/API_NOTES.md, "Bridge for other mods"). No engine calls except the attribute
    /// trees, so everything here is unit tested. The two public events are <c>modernarsenal:bridge</c> (a query: the sender passes a fresh
    /// TreeAttribute and we fill it) and <c>modernarsenal:noise</c> (we push, see <see cref="BridgeNoise"/>).
    /// </summary>
    public static class BridgeRules
    {
        public const string EventBridge = "modernarsenal:bridge";
        public const string EventNoise = "modernarsenal:noise";
        /// <summary>Contract version written to "bridge".</summary>
        public const int ContractVersion = 1;
        /// <summary>"guns" in the reply: the number of firearms of the mod (a contract constant; the guns are fixed content).</summary>
        public const int GunCount = 33;   // 0.520: the Lewis gun, the Lee-Enfield SMLE (v052-303); 0.600.0-pre.1: the PPSh-41 (v053-ppsh), the MP40 (v053-mp40), the Mosin-Nagant and the SVD (v053-54r), the Kar98k (v053-mauser); 0.700.0-pre.1: the sawn-off Model 21, the TT-33, the MG 42

        /// <summary>Disabled-gun id as the contract wants it: the id of <c>gun-&lt;id&gt;</c> ("m1911", "barrett"), lower case, no domain.</summary>
        public static string NormalizeGunId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string id = raw.Trim().ToLowerInvariant();
            int colon = id.IndexOf(':');
            if (colon >= 0) id = id.Substring(colon + 1);
            if (id.StartsWith(ArsenalIds.GunCodePrefix, StringComparison.Ordinal)) id = id.Substring(ArsenalIds.GunCodePrefix.Length);
            return id.Length == 0 ? null : id;
        }

        /// <summary>The normalised, distinct ids of a DisabledGuns list (order kept).</summary>
        public static string[] NormalizeAll(IList<string> source)
        {
            if (source == null || source.Count == 0) return Array.Empty<string>();
            var list = new List<string>(source.Count);
            foreach (string s in source)
            {
                string id = NormalizeGunId(s);
                if (id != null && !list.Contains(id)) list.Add(id);
            }
            return list.ToArray();
        }

        /// <summary>The state the reply is filled from (built by <see cref="BridgeSystem"/>; plain data so tests need no game).</summary>
        public sealed class Snapshot
        {
            public string Version = "";
            public bool RustedLoot;
            public float LootMult;
            public StringArrayAttribute DisabledGuns = new StringArrayAttribute(Array.Empty<string>());
            public StringArrayAttribute Calibers = new StringArrayAttribute(Array.Empty<string>());
            public bool CorrodedAmmo;
            /// <summary>0.510 (additive, still contract 1): RuinAmmoLootMult, the extra multiplier on loose ruin ammunition, cases and primers.</summary>
            public float AmmoLootMult = 1f;
            /// <summary>0.510 (additive, still contract 1): EnableAmmoTypes. False = the corroded rounds (type OLD) are inert; give plain ammo-&lt;caliber&gt; instead.</summary>
            public bool AmmoTypesOn = true;
            /// <summary>v053-simpleammo (additive, still contract 1): the world uses class rounds (Simple Ammo).</summary>
            public bool SimpleAmmo;
            /// <summary>v053-simpleammo (additive, still contract 1): the calibers / classes a loot giver should use for ammo-, ammocorroded- and casing- items in THIS world (= Calibers in a classic world).</summary>
            public StringArrayAttribute AmmoCalibers = new StringArrayAttribute(Array.Empty<string>());
        }

        /// <summary>Fills the query tree in place (the sender's own tree). Allocates nothing beyond the tree's own entries.</summary>
        public static void Fill(ITreeAttribute t, Snapshot s)
        {
            if (t == null || s == null) return;
            t.SetInt("bridge", ContractVersion);
            t.SetString("version", s.Version ?? "");
            t.SetBool("rustedLoot", s.RustedLoot);
            t.SetFloat("lootMult", s.LootMult);
            t["disabledGuns"] = s.DisabledGuns;
            t.SetInt("guns", GunCount);
            t["calibers"] = s.Calibers;
            t.SetBool("corrodedAmmo", s.CorrodedAmmo);
            // 0.510 additions (backward compatible: no field renamed or removed, "bridge" stays 1)
            t.SetFloat("ammoLootMult", s.AmmoLootMult);
            t.SetBool("ammoTypes", s.AmmoTypesOn);
            // v053-simpleammo additions (backward compatible). In a Simple Ammo world "corrodedAmmo" is false, so a reader from before this version gives no
            // per-caliber corroded rounds the guns of that world do not take; "calibers" keeps listing the registered per-caliber items.
            t.SetBool("simpleAmmo", s.SimpleAmmo);
            t["ammoCalibers"] = s.AmmoCalibers;
        }

        /// <summary>
        /// v053-simpleammo: the corroded-round keys a loot giver should use in this world: in a Simple Ammo world every caliber mapped to the key of its class
        /// ("9mm" and "45acp" give "pistol"; .22 LR, 12 gauge and .50 BMG stay), in order of first appearance and only when <c>ammocorroded-&lt;key&gt;</c> is
        /// registered (<paramref name="itemPaths"/>); in a classic world <paramref name="calibers"/> unchanged.
        /// </summary>
        public static string[] AmmoCalibers(string[] calibers, SimpleAmmoRules rules, IEnumerable<string> itemPaths)
        {
            if (calibers == null) return Array.Empty<string>();
            if (rules == null || !rules.Enabled) return calibers;
            var have = new HashSet<string>(StringComparer.Ordinal);
            if (itemPaths != null) foreach (string p in itemPaths) if (p != null && p.StartsWith(CorrodedRounds.ItemPrefix, StringComparison.Ordinal)) have.Add(p.Substring(CorrodedRounds.ItemPrefix.Length));
            var list = new List<string>();
            foreach (string c in calibers)
            {
                string k = rules.AmmoKey(c);
                if (k != null && have.Contains(k) && !list.Contains(k)) list.Add(k);
            }
            return list.ToArray();
        }

        /// <summary>The corroded-ammo calibers that exist, in contract order, from the item paths of the registered ammocorroded items.</summary>
        public static string[] CalibersFrom(IEnumerable<string> itemPaths)
        {
            var have = new HashSet<string>();
            if (itemPaths != null)
                foreach (string p in itemPaths)
                    if (p != null && p.StartsWith(CorrodedRounds.ItemPrefix, StringComparison.Ordinal)) have.Add(p.Substring(CorrodedRounds.ItemPrefix.Length));
            var list = new List<string>();
            foreach (string c in CorrodedRounds.Calibers) if (have.Contains(c)) list.Add(c);
            return list.ToArray();
        }

        /// <summary>True only when every caliber of the contract has its corroded round.</summary>
        public static bool AllCorroded(string[] calibers) => calibers != null && calibers.Length == CorrodedRounds.Calibers.Length;

        /// <summary>The cached normalised list stays valid while the source list has the same raw entries (no allocation when unchanged).</summary>
        public sealed class DisabledCache
        {
            private string[] raw = Array.Empty<string>();
            private StringArrayAttribute cached = new StringArrayAttribute(Array.Empty<string>());

            public StringArrayAttribute Get(IList<string> source)
            {
                if (!SameAs(source))
                {
                    raw = source == null ? Array.Empty<string>() : new List<string>(source).ToArray();
                    cached = new StringArrayAttribute(NormalizeAll(raw));
                }
                return cached;
            }

            private bool SameAs(IList<string> source)
            {
                int n = source?.Count ?? 0;
                if (n != raw.Length) return false;
                for (int i = 0; i < n; i++) if (!string.Equals(source[i], raw[i], StringComparison.Ordinal)) return false;
                return true;
            }
        }
    }
}
