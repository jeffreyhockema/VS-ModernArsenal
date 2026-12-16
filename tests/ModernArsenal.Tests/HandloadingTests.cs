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

    public class CaseWearTests
    {
        [Theory]
        [InlineData(10, 3, 4, 3)]
        [InlineData(8, 2, 3, 3)]
        [InlineData(5, 2, 2, 1)]
        [InlineData(6, 2, 2, 2)]
        [InlineData(4, 1, 2, 1)]
        public void TierLengthsSumToMaxReloads(int max, int l1, int l2, int l3)
        {
            int[] l = CaseWear.TierLengths(max);
            Assert.Equal(new[] { l1, l2, l3 }, l);
            Assert.Equal(max, l.Sum());
        }

        [Fact]
        public void FreshRoundsAlwaysLeaveAOnceFiredCase()
        {
            for (double r = 0; r < 1; r += 0.05) Assert.Equal(1, CaseWear.NextTier(0, 10, r));
        }

        [Fact]
        public void TiersOnlyAdvanceOneStepAndTiredCasesCanBecomeScrap()
        {
            Assert.Equal(1, CaseWear.NextTier(1, 10, 0.9));      // stays (roll above 1/3)
            Assert.Equal(2, CaseWear.NextTier(1, 10, 0.1));      // advances
            Assert.Equal(3, CaseWear.NextTier(2, 10, 0.0));
            Assert.Equal(CaseWear.Scrap, CaseWear.NextTier(3, 10, 0.0));
            Assert.Equal(3, CaseWear.NextTier(3, 10, 0.99));
            Assert.Equal("", CaseWear.Suffix(1));
            Assert.Equal("-worn", CaseWear.Suffix(2));
            Assert.Equal("-tired", CaseWear.Suffix(3));
            Assert.Equal("modernarsenal:casing-9mm-tired", CaseWear.CaseCode("modernarsenal:casing-9mm", 3));
        }

        [Theory]
        [InlineData(10)]
        [InlineData(8)]
        [InlineData(5)]
        [InlineData(4)]
        public void AverageCaseLifeIsMaxReloads(int max)
        {
            var rand = new Random(42);
            int n = 20000;
            double total = 0;
            for (int i = 0; i < n; i++)
            {
                int tier = 0, reloads = 0;
                while (true)
                {
                    tier = CaseWear.NextTier(tier, max, rand.NextDouble());   // fire a round
                    if (tier == CaseWear.Scrap) break;
                    reloads++;                                               // reload the recovered case
                }
                total += reloads;
            }
            Assert.InRange(total / n, max * 0.93, max * 1.07);
        }

        [Fact]
        public void NewLoadsAreInTheTypeOrder()
        {
            foreach (string t in new[] { "sub", "m193", "match", "plusp", "buck4", "brass" })
                Assert.True(AmmoTypes.OrderIndex(t) > AmmoTypes.OrderIndex("slug"), t);
            Assert.Equal("match", AmmoTypes.Normalize("MATCH"));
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

        /// <summary>v053-simpleammo: recipes/grid/simpleammo/ holds the class recipes, which only live in a Simple Ammo world (where the per-caliber ones are removed).</summary>
        internal static bool IsSimpleAmmoClassRecipe(string file) => file.Replace('\\', '/').Contains("/recipes/grid/simpleammo/");

        private static List<(string file, JObject r)> GridRecipes()
        {
            var res = new List<(string, JObject)>();
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "recipes", "grid"), "*.json", SearchOption.AllDirectories))
            {
                if (IsSimpleAmmoClassRecipe(f)) continue;   // v053-simpleammo: the class recipes of a Simple Ammo world (SimpleAmmoTests); the per-caliber chain is tested here
                JToken t = JToken.Parse(File.ReadAllText(f));
                if (t is JArray a) foreach (JObject o in a.OfType<JObject>()) res.Add((f, o));
                else if (t is JObject o) res.Add((f, o));
            }
            return res;
        }

        private static List<(string file, JObject r)> Reloads() =>
            GridRecipes().Where(x => Path.GetFileName(x.file).StartsWith("reload-", StringComparison.Ordinal)).ToList();

        /// <summary>0.510: the reload recipes of one press ("reloadingpress" or "crudepress").</summary>
        private static List<(string file, JObject r)> Reloads(string press) =>
            Reloads().Where(x => ((JObject)x.r["ingredients"]).Properties().Any(p => p.Value["code"]?.ToString() == "modernarsenal:" + press)).ToList();

        private static readonly string[] Presses = { "reloadingpress", "crudepress" };

        private static JObject CasingIngredient(JObject r) =>
            ((JObject)r["ingredients"]).Properties().Select(p => (JObject)p.Value)
                .Single(i => Regex(i["code"]?.ToString()));

        private static bool Regex(string code) => code != null && (code.StartsWith("modernarsenal:casing-") || code.StartsWith("modernarsenal:hull-"));

        private static readonly string[] Suffix = { "", "-worn", "-tired" };

        /// <summary>Ammo items that leave a case: code -> (caliber, once-fired case code).</summary>
        private static Dictionary<string, (string cal, string casing)> CasedAmmo()
        {
            JObject ammo = Read(Path.Combine(Assets(), "itemtypes", "ammo.json"));
            var res = new Dictionary<string, (string, string)>();
            foreach (JProperty p in ((JObject)ammo["attributesByType"]).Properties())
            {
                JToken a = p.Value["ammo"];
                string casing = a?["casing"]?.ToString();
                if (casing != null && (bool?)a["rimfire"] != true) res["modernarsenal:" + p.Name] = (a["caliber"].ToString(), casing);   // 0.510: the .22 LR case is recovered but not reloadable
            }
            return res;
        }

        [Fact]
        public void EveryCasedLoadHasAReloadRecipePerWearTierThatCarriesTheTier()
        {
            var cased = CasedAmmo();
            Assert.Equal(15, cased.Values.Select(v => v.cal).Distinct().Count());   // 9mm, .45, .50 AE, 5.56, 7.62x39, 7.62x51, .50 BMG, 12 ga, + v0.6: .30-30, .30-06, .357, + 0.520: .303, + 0.600.0-pre.1: 7.62x25, 7.62x54R, 7.92x57 (no rocket, no rimfire .22 LR)
            Assert.DoesNotContain("rocket", cased.Values.Select(v => v.cal));
            foreach (string press in Presses)   // 0.510: every reloadable load works in the iron press and in the crude press
            {
                List<(string file, JObject r)> reloads = Reloads(press);
                foreach (var kv in cased)
                    for (int t = 1; t <= 3; t++)
                    {
                        string wantCase = kv.Value.casing + Suffix[t - 1];
                        var hit = reloads.Where(x => x.r["output"]["code"].ToString() == kv.Key && CasingIngredient(x.r)["code"].ToString() == wantCase).ToList();
                        Assert.True(hit.Count == 1, press + " " + kv.Key + " tier " + t + ": expected one reload recipe, found " + hit.Count);
                        Assert.Equal(t, (int)hit[0].r["output"]["attributes"]["casetier"]);   // fired rounds return the case one tier older
                    }
            }
            List<(string file, JObject r)> all = Reloads();
            Assert.Equal(Reloads("reloadingpress").Count + Reloads("crudepress").Count, all.Count);
            Assert.Contains(all, x => x.r["output"]["code"].ToString() == "modernarsenal:ammo-12ga-slug");
        }

        [Fact]
        public void YieldIsBelowTheCasesFallsWithWearAndNeedsOnePrimerPerRound()
        {
            List<(string file, JObject r)> reloads = Reloads();
            Assert.NotEmpty(reloads);
            foreach (var (file, r) in reloads)
            {
                int cases = (int?)CasingIngredient(r)["quantity"] ?? 1;
                int outQ = (int)r["output"]["quantity"];
                Assert.True(outQ < cases, file + ": yield must be below the cases");
                Assert.InRange(outQ, (int)Math.Floor(cases * 0.6), cases - 1);
                JObject primer = ((JObject)r["ingredients"]).Properties().Select(p => (JObject)p.Value).Single(i => i["code"]?.ToString().StartsWith("modernarsenal:primer", StringComparison.Ordinal) == true);
                Assert.Equal(outQ, (int?)primer["quantity"] ?? 1);
                var tools = ((JObject)r["ingredients"]).Properties().Select(p => (JObject)p.Value).Where(i => (bool?)i["isTool"] == true).Select(i => i["code"].ToString()).ToList();
                Assert.True(tools.Contains("modernarsenal:reloadingpress") ^ tools.Contains("modernarsenal:crudepress"), file + ": one press");
                Assert.Contains("modernarsenal:bulletmould", tools);
            }
            // the split chance rises with the tier: the yield of one load never grows from once-fired to worn to tired (iron press);
            // the crude press always loads 5 (10 for pistol calibers) and needs more cases instead
            foreach (var g in Reloads("reloadingpress").GroupBy(x => x.r["output"]["code"].ToString()))
            {
                string baseCase = CasedAmmo()[g.Key].casing;
                var ys = Suffix.Select(sfx => (int)g.Single(x => CasingIngredient(x.r)["code"].ToString() == baseCase + sfx).r["output"]["quantity"]).ToList();
                Assert.True(ys[0] >= ys[1] && ys[1] >= ys[2] && ys[0] > ys[2], g.Key + " yields " + string.Join("/", ys));
            }
            foreach (var g in Reloads("crudepress").GroupBy(x => x.r["output"]["code"].ToString()))
            {
                string baseCase = CasedAmmo()[g.Key].casing;
                var cs = Suffix.Select(sfx => (int?)CasingIngredient(g.Single(x => CasingIngredient(x.r)["code"].ToString() == baseCase + sfx).r)["quantity"] ?? 1).ToList();
                int want = System.Text.RegularExpressions.Regex.IsMatch(g.Key, @"^modernarsenal:ammo-(9mm|45acp|50ae|357|762x25)(-|$)") ? 10 : 5;   // 0.600 pre.1: + 7.62x25 Tokarev
                Assert.True(g.All(x => (int)x.r["output"]["quantity"] == want), g.Key + ": the crude press loads " + want);
                Assert.True(cs[0] <= cs[1] && cs[1] <= cs[2] && cs[0] < cs[2], g.Key + " crude cases " + string.Join("/", cs));
            }
        }

        [Fact]
        public void PowderFollowsTheRealChargeInGrains()
        {
            JObject data = Read(Path.Combine(Assets(), "config", "ballistics", "loads.json"));
            double unit = (double)data["powderUnitGr"];
            Assert.Equal(100.0, unit);
            foreach (var (file, r) in Reloads())
            {
                string code = r["output"]["code"].ToString().Replace("modernarsenal:", "");
                double charge = (double)data["loads"][code]["powderGr"];
                bool bp = code.EndsWith("-bp", StringComparison.Ordinal);   // 0.510: black powder rounds take black powder, unit for unit
                JObject pw = ((JObject)r["ingredients"]).Properties().Select(p => (JObject)p.Value).Single(i => i["code"]?.ToString() == (bp ? "modernarsenal:blackpowder" : "game:blastingpowder"));
                int units = (int?)pw["quantity"] ?? 1;
                double grPerRound = units * unit / (int)r["output"]["quantity"];
                bool crude = Path.GetFileName(file).Contains("-crude");
                Assert.True(grPerRound / charge >= 0.7, file);
                Assert.True(grPerRound / charge <= (crude ? 2.2 : 1.5) || (crude && units == 1), file + ": " + grPerRound + " gr per round vs " + charge);   // 5 or 10 pistol rounds round up to one unit   // 0.600.0-pre.1: a crude batch of 5 takes the iron press floor in whole units, up to 2.2 x for the rifle and shotshell batches
            }
            // a .50 BMG round takes far more powder than a 9mm round
            double bmg = (double)data["loads"]["ammo-50bmg"]["powderGr"], nine = (double)data["loads"]["ammo-9mm"]["powderGr"];
            Assert.True(bmg / nine > 30);
        }

        [Fact]
        public void SteelCasedMilitary762x39IsScrapAndBrassCasedIsReloadable()
        {
            var cased = CasedAmmo();
            Assert.DoesNotContain("modernarsenal:ammo-762x39", cased.Keys);       // steel case, Berdan primer
            Assert.DoesNotContain("modernarsenal:ammo-762x39-ap", cased.Keys);
            Assert.DoesNotContain("modernarsenal:ammo-762x39-inc", cased.Keys);
            Assert.Contains("modernarsenal:ammo-762x39-brass", cased.Keys);
            Assert.Contains("modernarsenal:ammo-762x39-hp", cased.Keys);
            Assert.DoesNotContain(Reloads(), x => x.r["output"]["code"].ToString() == "modernarsenal:ammo-762x39");
            Assert.Contains(Reloads(), x => x.r["output"]["code"].ToString() == "modernarsenal:ammo-762x39-brass");
        }

        [Fact]
        public void MaxReloadsPerCaliberFollowRealWorldGuidance()
        {
            JObject cal = (JObject)Read(Path.Combine(Assets(), "config", "ballistics", "loads.json"))["calibers"];
            int Max(string c) => (int)cal[c]["maxReloads"];
            foreach (string c in new[] { "9mm", "45acp", "50ae" }) Assert.InRange(Max(c), 8, 10);   // pistol brass
            foreach (string c in new[] { "556", "762x39", "762x51" }) Assert.InRange(Max(c), 4, 6);   // rifle brass
            Assert.True(Max("50bmg") >= Max("762x51"));   // hardy
            Assert.True(Max("12ga") < Max("9mm"));         // shotgun hulls wear faster
            foreach (string c in new[] { "3030", "3006" }) Assert.InRange(Max(c), 4, 8);   // v0.6 rifle brass
            Assert.InRange(Max("357"), 8, 12);                                             // revolver brass
            Assert.False((bool)cal["22lr"]["caseReloadable"]);                             // rimfire
            // the ammo items carry the same number (read by the server's case wear)
            JObject ammo = Read(Path.Combine(Assets(), "itemtypes", "ammo.json"));
            foreach (JProperty p in ((JObject)ammo["attributesByType"]).Properties())
            {
                JToken a = p.Value["ammo"];
                if (a?["casing"] == null) continue;
                Assert.Equal(a["type"]?.ToString() == "38spl" ? 12 : Max(a["caliber"].ToString()), (int)a["reloads"]);   // v0.6: the .38 Special case family wears on its own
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
