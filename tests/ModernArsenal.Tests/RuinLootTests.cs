using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Config;
using ModernArsenal.Restoration;
using Newtonsoft.Json;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.510 ruin loot: multipliers, the stack-randomizer weight maths, the generated loot tables and the bundles (matching rounds with a rusted gun).</summary>
    [Collection("ConfigWarnSink")]
    public class RuinLootTests
    {
        private static string Cfg(string file)
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal", "config", file);
                if (File.Exists(p)) return File.ReadAllText(p);
            }
            throw new FileNotFoundException(file);
        }

        [Fact]
        public void MultipliersFollowTheSwitches()
        {
            var c = new ArsenalConfig { RustedGunLoot = true, RustedGunLootMult = 2f, RuinAmmoLootMult = 0.5f };
            Assert.Equal(2f, RuinLootMath.Mult(c, "gun"));
            Assert.Equal(2f, RuinLootMath.Mult(c, "part"));
            Assert.Equal(1f, RuinLootMath.Mult(c, "ammo"));
            c.RuinAmmoLootMult = 0f;
            Assert.Equal(0f, RuinLootMath.Mult(c, "ammo"));
            Assert.Equal(2f, RuinLootMath.Mult(c, "gun"));
            c.RustedGunLoot = false;
            Assert.Equal(0f, RuinLootMath.Mult(c, "gun"));
            Assert.Equal(0f, RuinLootMath.Mult(c, "ammo"));
            Assert.Equal(0f, RuinLootMath.Mult(null, "ammo"));
            Assert.Equal(1f, new ArsenalConfig().RuinAmmoLootMult);
        }

        [Fact]
        public void WeightsGiveTheRequestedProbabilityAfterNormalising()
        {
            // existing weights sum 100; two entries wanting 2% and 3% per roll
            float[] w = RuinLootMath.WeightsFor(100f, new[] { 0.02f, 0.03f }, new[] { 1f, 1f });
            float total = 100f + w.Sum();
            Assert.Equal(0.02f, w[0] / total, 4);
            Assert.Equal(0.03f, w[1] / total, 4);
            // a multiplier of 2 doubles the probability, 0 removes the entry
            w = RuinLootMath.WeightsFor(100f, new[] { 0.02f, 0.03f }, new[] { 2f, 0f });
            total = 100f + w.Sum();
            Assert.Equal(0.04f, w[0] / total, 4);
            Assert.Equal(0f, w[1]);
            // a huge multiplier is capped at 50% of the roll in total
            w = RuinLootMath.WeightsFor(100f, new[] { 0.05f, 0.05f }, new[] { 20f, 20f });
            total = 100f + w.Sum();
            Assert.Equal(0.5f, w.Sum() / total, 4);
            Assert.All(RuinLootMath.WeightsFor(0f, new[] { 0.1f }, new[] { 1f }), x => Assert.Equal(0f, x));
        }

        [Fact]
        public void QuantityParamsAreAUniformRange()
        {
            RuinLootMath.QuantityParams(5, 15, out float avg, out float v);
            Assert.Equal(10f, avg); Assert.Equal(5f, v);
            RuinLootMath.QuantityParams(3, 3, out avg, out v);
            Assert.Equal(3f, avg); Assert.Equal(0f, v);
            RuinLootMath.QuantityParams(0, -2, out avg, out v);
            Assert.Equal(1f, avg); Assert.Equal(0f, v);
        }

        [Fact]
        public void ConfigKeyIsInTheSchemaAndClamped()
        {
            Assert.NotNull(ConfigSchema.Find("RuinAmmoLootMult"));
            var c = new ArsenalConfig { RuinAmmoLootMult = 999f };
            c.Sanitize();
            Assert.Equal(20f, c.RuinAmmoLootMult);
            c.RuinAmmoLootMult = float.NaN; c.Sanitize();
            Assert.Equal(1f, c.RuinAmmoLootMult);
        }

        [Fact]
        public void VesselTableWeightsTheStarterCaliberAndKeepsGunsRare()
        {
            RustedLootTable t = JsonConvert.DeserializeObject<RustedLootTable>(Cfg("rustedloot.json"));
            foreach (string type in new[] { "tool", "ore" })
            {
                List<RustedLootGroup> g = t.Vessels[type];
                RustedLootGroup ammo = g.Single(x => x.Name == "corroded ammo");
                float tot = ammo.Entries.Sum(e => e.Weight);
                RustedLootEntry r22 = ammo.Entries.Single(e => e.Code == "modernarsenal:ammocorroded-22lr");   // v051-bridge: loot rounds are the corroded rounds
                Assert.InRange(r22.Weight / tot, 0.30f, 0.40f);
                Assert.Equal(5, r22.Min); Assert.Equal(15, r22.Max);
                Assert.Contains(g, x => x.Name == "spent rimfire" && x.Entries.Single().Code == "modernarsenal:casing-22lr");
                Assert.Contains(g, x => x.Name == "primers" && x.Entries.All(e => e.Code.Contains(":primer")));
                Assert.All(g.Where(x => x.Name != "rusted gun" && x.Name != "rusted parts"), x => Assert.Equal("ammo", x.Kind));
            }
            Assert.Equal(0.045f, t.Vessels["tool"].Single(x => x.Name == "rusted gun").Chance);   // guns unchanged
            Assert.DoesNotContain(t.Vessels["ore"], x => x.Name == "rusted gun");
        }

        [Fact]
        public void EveryGunBringsMatchingRoundsExceptRocketsAndGrenades()
        {
            RustedLootTable t = JsonConvert.DeserializeObject<RustedLootTable>(Cfg("rustedloot.json"));
            var guns = t.Vessels["tool"].Single(x => x.Name == "rusted gun").Entries;
            Assert.True(t.Companions.TryGetValue("modernarsenal:rustedgun-marlin39a", out var marlin));
            Assert.Equal("modernarsenal:ammocorroded-22lr", marlin[0].Entries[0].Code);   // v051-bridge: the bundled rounds are corroded
            Assert.Equal("modernarsenal:casing-22lr", marlin[1].Entries[0].Code);
            Assert.Equal("modernarsenal:hull-12ga", t.Companions["modernarsenal:rustedgun-r870"][1].Entries[0].Code);
            foreach (RustedLootEntry gun in guns)
            {
                bool launcher = gun.Code.EndsWith("-rpg7") || gun.Code.EndsWith("-m79");
                Assert.Equal(!launcher, t.Companions.ContainsKey(gun.Code));
                if (launcher) continue;
                RustedLootGroup rounds = t.Companions[gun.Code][0];
                Assert.InRange(rounds.Chance, 0.7f, 0.85f);   // "about 70-85%"
                Assert.Equal("ammo", rounds.Kind);
                RustedLootEntry e = rounds.Entries.Single();
                Assert.InRange(e.Max, 1, 15);                  // at most one magazine, capped for big calibres
                Assert.True(e.Min <= e.Max);
            }
            Assert.Equal(2, t.Companions["modernarsenal:rustedgun-barrett"][0].Entries[0].Max);
            foreach (string part in new[] { "modernarsenal:rustedpart-mechanism", "modernarsenal:rustedpart-barrel" })
                Assert.InRange(t.Companions[part][0].Chance, 0.4f, 0.5f);
        }

        [Fact]
        public void ChestTableIsSmallAndStaysWithinItsCaps()
        {
            RuinLootTable t = JsonConvert.DeserializeObject<RuinLootTable>(Cfg("ruinloot.json"));
            Assert.Contains("resource", t.Randomizers.Keys);
            Assert.Contains("gear", t.Randomizers.Keys);
            foreach (var kv in t.Randomizers)
            {
                Assert.InRange(kv.Value.Sum(e => e.P), 0.01f, 0.25f);   // a few percent of a roll at most, never dominates vanilla
                Assert.All(kv.Value, e =>
                {
                    Assert.DoesNotContain("rustedgun-", e.Code);          // no whole guns in chests
                    Assert.True(e.Kind == "ammo" || e.Kind == "part");
                    Assert.True(e.Min >= 1 && e.Max >= e.Min && e.Max <= 20);
                });
            }
        }
    }
}
