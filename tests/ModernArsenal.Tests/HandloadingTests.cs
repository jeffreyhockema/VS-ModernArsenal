using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    public class CasingRulesTests
    {
        [Fact]
        public void ModesParseCaseInsensitivelyAndUnknownFallsBackToInventory()
        {
            Assert.Equal("inventory", CasingRules.ParseMode(" Inventory "));
            Assert.Equal("ground", CasingRules.ParseMode("GROUND"));
            Assert.Equal("off", CasingRules.ParseMode("off"));
            Assert.Null(CasingRules.ParseMode("floor"));
            Assert.Equal("inventory", CasingRules.NormalizeMode(null));
            Assert.Equal("inventory", CasingRules.NormalizeMode("bogus"));
        }

        [Fact]
        public void ChanceIsClampedAndNaNUsesTheDefault()
        {
            Assert.Equal(0f, CasingRules.NormalizeChance(-2f));
            Assert.Equal(1f, CasingRules.NormalizeChance(5f));
            Assert.Equal(CasingRules.DefaultChance, CasingRules.NormalizeChance(float.NaN));
            Assert.Equal(0.8f, CasingRules.DefaultChance);
        }

        [Fact]
        public void RollRecoversAboutTheConfiguredShare()
        {
            var rand = new Random(1234);
            int n = 20000, got = 0;
            for (int i = 0; i < n; i++) if (CasingRules.Roll(0.8f, rand.NextDouble())) got++;
            Assert.InRange(got, 15600, 16400);   // 80 % +- 2 %
        }

        [Fact]
        public void RollEdgesAreExact()
        {
            Assert.False(CasingRules.Roll(0f, 0.0));
            Assert.True(CasingRules.Roll(1f, 0.999999));
            Assert.True(CasingRules.Roll(0.5f, 0.49));
            Assert.False(CasingRules.Roll(0.5f, 0.5));
            Assert.True(CasingRules.Roll(float.NaN, 0.1));    // a broken value means the default 0.8
            Assert.False(CasingRules.Roll(float.NaN, 0.85));
        }
    }

    public class CasingLedgerTests
    {
        [Fact]
        public void FullAutoShotsBecomeOneBatchPerFlushInterval()
        {
            var l = new CasingLedger(500);
            for (int t = 0; t < 500; t += 75) l.Add("p1", "modernarsenal:casing-556", 1, t);   // 800 rpm: 7 shots in 0.45 s
            Assert.Empty(l.TakeDue(499));
            Assert.Equal(7, l.PendingCount("p1"));
            List<CasingBatch> due = l.TakeDue(500);
            Assert.Single(due);
            Assert.Equal(7, due[0].Count);
            Assert.Equal("modernarsenal:casing-556", due[0].Code);
            Assert.Equal(0, l.PendingCount("p1"));
            Assert.Empty(l.TakeDue(10000));
        }

        [Fact]
        public void BatchesAreSplitPerPlayerAndCaseCodeAndTimedFromTheFirstCase()
        {
            var l = new CasingLedger(500);
            l.Add("a", "modernarsenal:casing-9mm", 2, 0);
            l.Add("a", "modernarsenal:hull-12ga", 1, 300);
            l.Add("b", "modernarsenal:casing-9mm", 3, 200);
            List<CasingBatch> first = l.TakeDue(520);   // only player a is due (first case at 0)
            Assert.Equal(2, first.Count);
            Assert.All(first, b => Assert.Equal("a", b.Owner));
            Assert.Equal(2, first.Single(b => b.Code.EndsWith("casing-9mm")).Count);
            Assert.Equal(1, first.Single(b => b.Code.EndsWith("hull-12ga")).Count);
            Assert.Equal(3, l.PendingCount("b"));
            List<CasingBatch> second = l.TakeDue(700);
            Assert.Single(second);
            Assert.Equal("b", second[0].Owner);
        }

        [Fact]
        public void DropForgetsAndTakeAllFlushesEverything()
        {
            var l = new CasingLedger(500);
            l.Add("a", "x", 1, 0);
            l.Add("b", "x", 4, 0);
            l.Drop("a");
            Assert.Equal(0, l.PendingCount("a"));
            List<CasingBatch> all = l.TakeDue(1, all: true);
            Assert.Single(all);
            Assert.Equal(4, all[0].Count);
            Assert.Equal(0, l.Owners);
        }

        [Fact]
        public void IgnoresEmptyInput()
        {
            var l = new CasingLedger();
            l.Add(null, "x", 1, 0);
            l.Add("a", "", 1, 0);
            l.Add("a", "x", 0, 0);
            Assert.Equal(0, l.Owners);
            Assert.Equal(CasingLedger.DefaultFlushMs, l.FlushMs);
        }
    }

    /// <summary>Invariants of the generated handloading recipes (tools/datagen/gen-handloading.js output in the asset tree).</summary>
    public class HandloadingRecipeTests
    {
        private static string Assets()
        {
            for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(p)) return p;
            }
            throw new DirectoryNotFoundException("ModernArsenal/assets/modernarsenal not found above " + AppContext.BaseDirectory);
        }

        private static JObject Read(string path) => JObject.Parse(File.ReadAllText(path));

        private static List<(string file, JObject r)> GridRecipes()
        {
            var res = new List<(string, JObject)>();
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "recipes", "grid"), "*.json", SearchOption.AllDirectories))
            {
                JToken t = JToken.Parse(File.ReadAllText(f));
                if (t is JArray a) foreach (JObject o in a.OfType<JObject>()) res.Add((f, o));
                else if (t is JObject o) res.Add((f, o));
            }
            return res;
        }

        private static List<(string file, JObject r)> Reloads() =>
            GridRecipes().Where(x => Path.GetFileName(x.file).StartsWith("reload-", StringComparison.Ordinal)).ToList();

        private static JObject CasingIngredient(JObject r) =>
            ((JObject)r["ingredients"]).Properties().Select(p => (JObject)p.Value)
                .Single(i => Regex(i["code"]?.ToString()));

        private static bool Regex(string code) => code != null && (code.StartsWith("modernarsenal:casing-") || code.StartsWith("modernarsenal:hull-"));

        [Fact]
        public void EveryReloadableCaliberHasAReloadRecipeForItsStandardRound()
        {
            JObject ammo = Read(Path.Combine(Assets(), "itemtypes", "ammo.json"));
            var casingByCal = new Dictionary<string, string>();
            foreach (JProperty p in ((JObject)ammo["attributesByType"]).Properties())
            {
                JToken a = p.Value["ammo"];
                string casing = a?["casing"]?.ToString();
                if (casing != null) casingByCal[a["caliber"].ToString()] = casing;
            }
            Assert.Equal(8, casingByCal.Count);   // 9mm, .45, .50 AE, 5.56, 7.62x39, 7.62x51, .50 BMG, 12 ga (no rocket)
            Assert.DoesNotContain("rocket", casingByCal.Keys);
            List<(string file, JObject r)> reloads = Reloads();
            foreach (var kv in casingByCal)
            {
                string want = "modernarsenal:ammo-" + kv.Key;
                Assert.Contains(reloads, x => x.r["output"]["code"].ToString() == want && CasingIngredient(x.r)["code"].ToString() == kv.Value);
            }
            Assert.Contains(reloads, x => x.r["output"]["code"].ToString() == "modernarsenal:ammo-12ga-slug");
        }

        [Fact]
        public void YieldIsBelowTheCasesPutInAndNeedsOnePrimerPerRound()
        {
            List<(string file, JObject r)> reloads = Reloads();
            Assert.NotEmpty(reloads);
            foreach (var (file, r) in reloads)
            {
                int cases = (int?)CasingIngredient(r)["quantity"] ?? 1;
                int outQ = (int)r["output"]["quantity"];
                Assert.True(outQ < cases, file + ": yield must be below the cases");
                Assert.InRange(outQ, (int)Math.Floor(cases * 0.85), (int)Math.Ceiling(cases * 0.95));
                JObject primer = ((JObject)r["ingredients"]).Properties().Select(p => (JObject)p.Value).Single(i => i["code"]?.ToString() == "modernarsenal:primer");
                Assert.Equal(outQ, (int?)primer["quantity"] ?? 1);
                var tools = ((JObject)r["ingredients"]).Properties().Select(p => (JObject)p.Value).Where(i => (bool?)i["isTool"] == true).Select(i => i["code"].ToString()).ToList();
                Assert.Contains("modernarsenal:reloadingpress", tools);
                Assert.Contains("modernarsenal:bulletmould", tools);
            }
        }

        [Fact]
        public void NoTwoGridRecipesShareALayout()
        {
            string Key(JToken i) => i == null ? "_" : string.Join("|", i["type"], i["code"], i["tags"]?.ToString(Newtonsoft.Json.Formatting.None), i["allowedVariants"]?.ToString(Newtonsoft.Json.Formatting.None));
            var seen = new Dictionary<string, string>();
            foreach (var (file, r) in GridRecipes())
            {
                string pattern = r["ingredientPattern"]?.ToString();
                if (pattern == null) continue;
                var ings = (JObject)r["ingredients"];
                string sig = string.Join("/", pattern.Split(',', '\t').Select(row => string.Join(",", row.Select(c => c == '_' || c == ' ' ? "_" : Key(ings[c.ToString()])))));
                Assert.False(seen.ContainsKey(sig), "same layout: " + file + " and " + (seen.TryGetValue(sig, out string o) ? o : ""));
                seen[sig] = file;
            }
        }
    }
}
