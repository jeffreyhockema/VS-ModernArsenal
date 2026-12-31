using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Config;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Datastructures;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>config/realworld-ruinloot.json (loot for the Real World mod's ruins, contract version 1) and the world config keys that pass our options on.</summary>
    [Collection("ConfigWarnSink")]
    public class RealWorldLootTests
    {
        private static string Assets()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(p)) return p;
            }
            throw new DirectoryNotFoundException("assets");
        }

        private static T Read<T>(string file) => JsonConvert.DeserializeObject<T>(File.ReadAllText(Path.Combine(Assets(), "config", file)));
        private static RealWorldLootTable Table() => Read<RealWorldLootTable>("realworld-ruinloot.json");
        private static SimpleAmmoRules Ammo(bool simple) => SimpleAmmoRules.Direct(Read<SimpleAmmoData>("simpleammo.json"), simple);
        private static EraLimits Era(int cap)
        {
            EraData d = Read<EraData>("eras.json");
            d.CaliberGroups = Ammo(true).EraGroups();
            return EraLimits.Direct(d, cap);
        }

        // the kinds of the contract that this mod uses: the broad ones, then the uses that come beside them
        private static readonly string[] Kinds = { "home", "farm", "commercial", "civic", "industrial", "big",
            "gunshop", "outdoor", "police", "military" };

        [Fact]
        public void EveryEntryFitsTheContract()
        {
            RealWorldLootTable t = Table();
            Assert.Equal(1, t.Version);
            Assert.NotEmpty(t.Entries);
            HashSet<string> items = ItemCodes();
            Assert.All(t.Entries, e =>
            {
                Assert.StartsWith("modernarsenal:", e.Code);
                Assert.Contains(e.Code.Substring("modernarsenal:".Length), items);
                Assert.NotEmpty(e.Kinds);
                Assert.All(e.Kinds, k => Assert.Contains(k, Kinds));
                Assert.InRange(e.Chance, float.Epsilon, 1f);
                Assert.True(e.Min >= 1 && e.Max >= e.Min);
                Assert.NotEqual("", e.Group);
                bool gun = e.Group == "gun" || e.Group == "part";
                Assert.Equal(gun ? RealWorldLoot.GunMultKey : RealWorldLoot.AmmoMultKey, e.ScaleBy[0]);
                Assert.All(e.With, w =>
                {
                    Assert.Equal("gun", e.Group);
                    Assert.Contains(w.Code.Substring("modernarsenal:".Length), items);
                    Assert.Empty(w.Kinds);
                    Assert.Empty(w.With);
                    Assert.InRange(w.Chance, float.Epsilon, 1f);
                    Assert.True(w.Min >= 1 && w.Max >= w.Min);
                    Assert.Equal(new[] { RealWorldLoot.GunAmmoMultKey, RealWorldLoot.ItemKeyPrefix + w.Code.Substring("modernarsenal:".Length) }, w.ScaleBy);
                });
                if (e.Group != "part") Assert.Equal(RealWorldLoot.ItemKeyPrefix + e.Code.Substring("modernarsenal:".Length), e.ScaleBy[1]);
            });
            Assert.Equal(Kinds.OrderBy(k => k), t.Entries.SelectMany(e => e.Kinds).Distinct().OrderBy(k => k));
        }

        [Fact]
        public void EveryGunIsFoundSomewhere()
        {
            var found = Table().Entries.Select(e => e.Code).ToHashSet();
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes", "gun"), "*.json"))
                if (Path.GetFileNameWithoutExtension(f) != "sawnoff")   // v0.700: made at the bench only, no rusted version
                    Assert.Contains("modernarsenal:rustedgun-" + Path.GetFileNameWithoutExtension(f), found);
        }

        /// <summary>In every ammo mode a found gun has exactly one kind of rounds beside it, for its own caliber and always, and one kind of cases; the launchers have none.</summary>
        [Theory]
        [InlineData(true, false)]
        [InlineData(false, false)]
        [InlineData(true, true)]
        [InlineData(false, true)]
        public void EveryGunHasItsOwnRoundsBesideIt(bool types, bool simple)
        {
            var cfg = new ArsenalConfig { EnableAmmoTypes = types };
            SimpleAmmoRules ammo = Ammo(simple);
            RustedLootTable vessels = Read<RustedLootTable>("rustedloot.json");
            foreach (RealWorldLootEntry gun in Table().Entries.Where(e => e.Group == "gun"))
            {
                string id = gun.Code.Substring("modernarsenal:rustedgun-".Length);
                if (id == "rpg7" || id == "m79") { Assert.Empty(gun.With); continue; }
                string caliber = (string)JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "itemtypes", "gun", id + ".json")))["attributes"]["firearm"]["caliber"];
                List<RealWorldLootEntry> given = gun.With.Where(w => RealWorldLoot.Gives(w.Code, cfg, null, ammo)).ToList();
                RealWorldLootEntry rounds = Assert.Single(given, w => w.Group == "rounds");
                Assert.Equal("modernarsenal:" + (types ? "ammocorroded-" : "ammo-") + ammo.AmmoKey(caliber), rounds.Code);
                Assert.Equal(1f, rounds.Chance);
                RustedLootEntry vessel = vessels.Companions[gun.Code][0].Entries[0];
                Assert.Equal((vessel.Min, vessel.Max), (rounds.Min, rounds.Max));
                Assert.Equal(caliber == "12ga" ? "modernarsenal:hull-12ga" : "modernarsenal:casing-" + ammo.AmmoKey(caliber), Assert.Single(given, w => w.Group == "cases").Code);
            }
        }

        [Fact]
        public void PublicBuildingsHoldNoPoliceOrMilitaryGuns()
        {
            string[] guns = Table().Entries.Where(e => e.Group == "gun" && e.Kinds.Contains("civic")).Select(e => e.Code.Substring("modernarsenal:rustedgun-".Length)).OrderBy(g => g, StringComparer.Ordinal).ToArray();
            Assert.Equal(new[] { "m1911", "m9", "marlin336", "marlin39a", "model70", "r870", "sw27", "win21" }, guns);
        }

        /// <summary>The chance that a building of a kind gives something of a group, in a world with these settings (the first winner of a group is placed).</summary>
        private static double Rate(RealWorldLootTable t, string kind, string group, ArsenalConfig cfg, EraLimits era, SimpleAmmoRules ammo)
        {
            double none = 1;
            foreach (RealWorldLootEntry e in t.Entries.Where(e => e.Group == group && e.Kinds.Contains(kind) && RealWorldLoot.Gives(e.Code, cfg, era, ammo))) none *= 1 - e.Chance;
            return 1 - none;
        }

        [Theory]
        [InlineData("home", 0.002)]
        [InlineData("farm", 0.004)]
        [InlineData("commercial", 0.003)]
        [InlineData("civic", 0.001)]
        [InlineData("outdoor", 0.05)]
        [InlineData("gunshop", 0.15)]
        [InlineData("police", 0.1)]
        [InlineData("military", 0.1)]
        public void TheRatesAreTheSameInEveryAmmoMode(string kind, double gun)
        {
            RealWorldLootTable t = Table();
            foreach (bool simple in new[] { false, true })
                foreach (bool types in new[] { true, false })
                {
                    var cfg = new ArsenalConfig { EnableAmmoTypes = types };
                    double R(string group) => Rate(t, kind, group, cfg, null, Ammo(simple));
                    Assert.InRange(R("gun") / gun, 0.99, 1.01);
                    Assert.InRange(R("part") / gun, 0.99, 1.01);
                    Assert.InRange(R("rounds") / Math.Min(0.25, gun * 3), 0.99, 1.01);
                    Assert.InRange(R("cases") / Math.Min(0.25, gun * 1.2), 0.99, 1.01);
                    Assert.InRange(R("primers"), 0, gun * 0.8 * 1.01);
                }
        }

        [Fact]
        public void OnlyTheWorldsOwnAmmunitionIsGiven()
        {
            List<string> codes = Table().Entries.Select(e => e.Code.Substring("modernarsenal:".Length)).Distinct().ToList();
            List<string> Given(bool types, bool simple) => codes.Where(c => RealWorldLoot.Gives(c, new ArsenalConfig { EnableAmmoTypes = types }, null, Ammo(simple))).ToList();

            List<string> classic = Given(true, false);
            Assert.Contains("ammocorroded-9mm", classic);
            Assert.Contains("primer-largerifle", classic);
            Assert.DoesNotContain(classic, c => c.StartsWith("ammo-") || c.EndsWith("-pistol") || c.EndsWith("-rifle"));

            List<string> simple = Given(true, true);
            foreach (string c in new[] { "ammocorroded-pistol", "ammocorroded-rifle", "ammocorroded-12ga", "ammocorroded-22lr", "ammocorroded-50bmg", "casing-rifle", "primer-pistol", "hull-12ga" }) Assert.Contains(c, simple);
            foreach (string c in new[] { "ammocorroded-9mm", "casing-556" }) Assert.DoesNotContain(c, simple);

            Assert.Contains("ammo-9mm", Given(false, false));
            Assert.Contains("ammo-rifle", Given(false, true));
            Assert.DoesNotContain(Given(false, false), c => c.StartsWith("ammocorroded-"));
        }

        [Fact]
        public void TheKeysFollowTheServerOptions()
        {
            List<string> codes = Table().Codes();
            var world = new TreeAttribute();
            var cfg = new ArsenalConfig { RustedGunLootMult = 2f, RuinAmmoLootMult = 0.5f, DisabledGuns = new List<string> { "ak47" } };
            RealWorldLoot.WriteKeys(world, codes, cfg, Era(1945), Ammo(false));
            Assert.Equal(2f, world.GetFloat(RealWorldLoot.GunMultKey));
            Assert.Equal(1f, world.GetFloat(RealWorldLoot.AmmoMultKey));
            Assert.Equal(0.5f, world.GetFloat(RealWorldLoot.GunAmmoMultKey));   // beside a gun only the ammo multiplier counts
            float Item(string path) => world.GetFloat(RealWorldLoot.ItemKeyPrefix + path, 1f);
            Assert.Equal(0f, Item("rustedgun-ak47"));
            Assert.Equal(0f, Item("rustedgun-m4a1"));          // past 1945
            Assert.Equal(0f, Item("ammocorroded-556"));
            Assert.Equal(1f, Item("rustedgun-garand"));
            Assert.Equal(1f, Item("ammocorroded-3006"));
            Assert.Equal(1f, Item("rustedpart-barrel"));

            // the world config is saved with the world: an option set back leaves no stale 0 behind
            cfg.DisabledGuns.Clear();
            RealWorldLoot.WriteKeys(world, codes, cfg, null, Ammo(false));
            Assert.False(world.HasAttribute(RealWorldLoot.ItemKeyPrefix + "rustedgun-ak47"));
            Assert.False(world.HasAttribute(RealWorldLoot.ItemKeyPrefix + "rustedgun-m4a1"));

            cfg.RustedGunLoot = false;
            RealWorldLoot.WriteKeys(world, codes, cfg, null, Ammo(false));
            Assert.Equal(0f, world.GetFloat(RealWorldLoot.GunMultKey, 1f));
            Assert.Equal(0f, world.GetFloat(RealWorldLoot.AmmoMultKey, 1f));
        }

        /// <summary>Every item path of the mod's item files (files with at most one variant group).</summary>
        private static HashSet<string> ItemCodes()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes"), "*.json", SearchOption.AllDirectories))
            {
                JObject o = JObject.Parse(File.ReadAllText(f));
                var groups = (o["variantgroups"] ?? o["variantGroups"]) as JArray;
                if (groups == null || groups.Count == 0) set.Add((string)o["code"]);
                else if (groups.Count == 1) foreach (JToken s in groups[0]["states"]) set.Add((string)o["code"] + "-" + (string)s);
            }
            return set;
        }
    }
}
