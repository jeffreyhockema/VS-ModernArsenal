using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v053-meteoric: iron-tier gun parts smithed from meteoric iron are the IRON items with the ma:meteoric mark. They count as iron
    /// everywhere (recipes, restoration, era), and a gun built or restored from meteoric metal parts only carries the mark (a look, no stat).
    /// </summary>
    [Collection("ConfigWarnSink")]
    public class MeteoricV053Tests
    {
        private static string Assets()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal"))) return Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal");
            throw new DirectoryNotFoundException("repo root");
        }

        private static readonly string[] IronParts = { "barrelshort", "barrellong", "receiversmall", "receiverlarge", "mechanism" };

        private static ItemStack Part(string path, bool meteoric = false)
        {
            var st = new ItemStack(Make.ItemOf(path, "{}"));
            if (meteoric) MeteoricRules.Mark(st, true);
            return st;
        }

        // ---------------------------------------------------------------- part -> gun mark

        [Theory]
        [InlineData("gunpart-mechanism-iron", true)]
        [InlineData("gunpart-barrelshort-steel", true)]
        [InlineData("gunpart-barrelheavy-steel", true)]
        [InlineData("gunpart-receiverlarge-iron", true)]
        [InlineData("gunpart-launchtube-steel", true)]
        [InlineData("rustedpart-mechanism", true)]
        [InlineData("gunpart-stock", false)]
        [InlineData("gunpart-grip", false)]
        [InlineData("gunpart-lens", false)]
        [InlineData("gun-m1911", false)]
        public void MetalPartsAreTheBarrelsReceiversMechanismsAndRustedParts(string path, bool metal) => Assert.Equal(metal, MeteoricRules.IsMetalPartPath(path));

        [Fact]
        public void AGunBuiltOnlyFromMeteoricMetalPartsIsMeteoric()
        {
            // M1911A1: short barrel, small receiver, mechanism, grip
            Assert.True(MeteoricRules.BuiltFromMeteoric(new[] { Part("gunpart-barrelshort-iron", true), Part("gunpart-receiversmall-iron", true), Part("gunpart-mechanism-iron", true), Part("gunpart-grip") }));
        }

        [Fact]
        public void OnePlainSteelOrRustedMetalPartMakesAPlainGun()
        {
            Assert.False(MeteoricRules.BuiltFromMeteoric(new[] { Part("gunpart-barrelshort-iron"), Part("gunpart-receiversmall-iron", true), Part("gunpart-mechanism-iron", true) }));
            Assert.False(MeteoricRules.BuiltFromMeteoric(new[] { Part("gunpart-barrelshort-steel"), Part("gunpart-receiversmall-iron", true), Part("gunpart-mechanism-iron", true) }));
            Assert.False(MeteoricRules.BuiltFromMeteoric(new[] { Part("rustedpart-mechanism"), Part("gunpart-barrelshort-iron", true) }));
        }

        [Fact]
        public void NoMetalPartsOrNothingIsNotMeteoric()
        {
            Assert.False(MeteoricRules.BuiltFromMeteoric(new[] { Part("gunpart-stock", true), Part("gunpart-grip") }));
            Assert.False(MeteoricRules.BuiltFromMeteoric(new ItemStack[0]));
            Assert.False(MeteoricRules.BuiltFromMeteoric(null));
            Assert.False(MeteoricRules.BuiltFromMeteoric(new ItemStack[] { null, null }));
        }

        [Fact]
        public void CraftingCarriesTheMarkFromThePartsToTheGun()
        {
            ItemStack gun = Make.Gun("m1911", "{}");
            ItemSlot[] grid = { new DummySlot(Part("gunpart-barrelshort-iron", true)), new DummySlot(Part("gunpart-receiversmall-iron", true)), new DummySlot(), new DummySlot(Part("gunpart-mechanism-iron", true)), new DummySlot(Part("gunpart-grip")) };
            MeteoricRules.ApplyToCrafted(grid, gun);
            Assert.True(MeteoricRules.IsMeteoric(gun));

            ItemStack plain = Make.Gun("m1911", "{}");
            grid[0] = new DummySlot(Part("gunpart-barrelshort-iron"));
            MeteoricRules.ApplyToCrafted(grid, plain);
            Assert.False(MeteoricRules.IsMeteoric(plain));
            Assert.False(plain.Attributes.HasAttribute(ArsenalAttr.Meteoric));   // a plain gun gets no attribute at all (stacks and saves unchanged)
        }

        [Fact]
        public void TheMarkSurvivesAnAttributeCopyAndCanBeCleared()
        {
            ItemStack gun = Make.Gun("r870", "{}");
            MeteoricRules.Mark(gun, true);
            ItemStack copy = gun.Clone();   // bench repair edits the same stack; a clone (inventory moves, racks) keeps the tree
            Assert.True(MeteoricRules.IsMeteoric(copy));
            MeteoricRules.Mark(copy, false);
            Assert.False(MeteoricRules.IsMeteoric(copy));
            Assert.True(MeteoricRules.IsMeteoric(gun));
        }

        [Fact]
        public void TheLookIsPartOfTheMeshCacheKeyNextToTheFinish()
        {
            ItemStack gun = Make.Gun("m1911", "{}");
            Assert.Equal("", CamoUtil.CacheKeySuffix(gun));
            MeteoricRules.Mark(gun, true);
            Assert.Equal("|met", CamoUtil.CacheKeySuffix(gun));
            gun.Attributes.SetString(ArsenalAttr.Camo, "woodland");
            Assert.Equal("|camo=woodland|met", CamoUtil.CacheKeySuffix(gun));
        }

        // ---------------------------------------------------------------- restoration: a meteoric part is an iron part

        private static RustedProps Props(string gun, bool ironTier, string barrel = "barrelshort")
        {
            string tiers = ironTier ? "[\"iron\",\"steel\"]" : "[\"steel\"]";
            Item it = Make.ItemOf("rustedgun-" + gun, "{\"rusted\":{\"gun\":\"modernarsenal:gun-" + gun + "\",\"barrel\":\"" + barrel + "\",\"mechTiers\":" + tiers + ",\"barrelTiers\":" + tiers + "}}");
            return RustedProps.FromStack(new ItemStack(it));
        }

        [Fact]
        public void RestorationTakesMeteoricPartsForIronTierGunsOnly()
        {
            RustedProps iron = Props("m1911", true), steel = Props("m9", false);
            ItemStack mech = Part("gunpart-mechanism-iron", true), barrel = Part("gunpart-barrelshort-iron", true);
            Assert.True(RestoreRules.MechanismOk(mech, iron));
            Assert.True(RestoreRules.BarrelOk(barrel, iron));
            Assert.False(RestoreRules.MechanismOk(mech, steel));   // steel guns still need steel
            Assert.False(RestoreRules.BarrelOk(barrel, steel));
            Assert.False(RestoreRules.BarrelOk(Part("gunpart-barrellong-iron", true), iron));   // the barrel type still matters
        }

        [Fact]
        public void ARestoredGunIsMeteoricOnlyWhenMechanismAndBarrelBothAre()
        {
            Assert.True(MeteoricRules.BuiltFromMeteoric(new[] { Part("gunpart-mechanism-iron", true), Part("gunpart-barrelshort-iron", true) }));
            Assert.False(MeteoricRules.BuiltFromMeteoric(new[] { Part("rustedpart-mechanism"), Part("gunpart-barrelshort-iron", true) }));
            Assert.False(MeteoricRules.BuiltFromMeteoric(new[] { Part("gunpart-mechanism-iron", true), Part("gunpart-barrelshort-steel") }));
        }

        // ---------------------------------------------------------------- data

        [Fact]
        public void EveryIronPartHasAMeteoricSmithingTwinThatMakesTheMarkedIronItem()
        {
            string dir = Path.Combine(Assets(), "recipes", "smithing");
            foreach (string part in IronParts)
            {
                JObject iron = JObject.Parse(File.ReadAllText(Path.Combine(dir, "gunpart-" + part + ".json")));
                JObject met = JObject.Parse(File.ReadAllText(Path.Combine(dir, "gunpart-" + part + "-meteoric.json")));
                Assert.Contains("iron", iron["ingredient"]["allowedVariants"].Select(v => (string)v));
                Assert.DoesNotContain("meteoriciron", iron["ingredient"]["allowedVariants"].Select(v => (string)v));   // no gunpart-*-meteoriciron item is ever made
                Assert.Equal("game:ingot-meteoriciron", (string)met["ingredient"]["code"]);
                Assert.Equal("modernarsenal:gunpart-" + part + "-iron", (string)met["output"]["code"]);
                Assert.True((bool)met["output"]["attributes"][ArsenalAttr.Meteoric]);
                Assert.True(JToken.DeepEquals(iron["pattern"], met["pattern"]), part + ": the meteoric recipe is the iron one's shape");
                Assert.NotEqual((string)iron["code"], (string)met["code"]);
            }
            // steel-only parts have none
            Assert.False(File.Exists(Path.Combine(dir, "gunpart-barrelheavy-meteoric.json")));
            Assert.False(File.Exists(Path.Combine(dir, "gunpart-launchtube-meteoric.json")));
        }

        [Fact]
        public void TheGunPartItemHasNoMeteoricVariantAndUsesThePartClass()
        {
            JObject gp = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "itemtypes", "gunpart.json")));
            Assert.Equal("MAItemGunPart", (string)gp["class"]);
            Assert.DoesNotContain(gp["variantgroups"][0]["states"].Select(s => (string)s), s => s.Contains("meteoric"));
        }

        [Fact]
        public void TheEraFilterTreatsAMeteoricPartRecipeExactlyLikeTheIronOne()
        {
            List<EraRecipe> recipes = EraTests.RealRecipes(out Dictionary<EraRecipe, string> files);
            EraData d = EraTests.Data();
            foreach (int cap in d.Tiers.Concat(new[] { 1918, 1930, 1945, 1970 }))
            {
                EraLimits era = EraLimits.Build(d, cap, recipes);
                foreach (string part in IronParts)
                {
                    EraRecipe met = recipes.Single(r => files[r].Replace('\\', '/') == "recipes/smithing/gunpart-" + part + "-meteoric.json");
                    EraRecipe iron = recipes.Single(r => files[r].Replace('\\', '/') == "recipes/smithing/gunpart-" + part + ".json" && r.Output == "gunpart-" + part + "-iron");
                    Assert.Equal(iron.Output, met.Output);
                    Assert.Equal(era.IsRecipeBlocked(iron), era.IsRecipeBlocked(met));
                }
            }
        }

        [Fact]
        public void EveryIronTierGunHasAMeteoricDetailAtlasAndOnlyMetalIsRetextured()
        {
            string grid = Path.Combine(Assets(), "recipes", "grid");
            string tex = Path.Combine(Assets(), "textures", "item", "gun", "meteoric");
            var ironGuns = new List<string>();
            foreach (string f in Directory.GetFiles(grid, "gun-*.json"))
            {
                JObject r = JObject.Parse(File.ReadAllText(f));
                bool iron = ((JObject)r["ingredients"]).Properties().Any(p => ((string)p.Value["code"] ?? "").Contains(":gunpart-") && (p.Value["allowedVariants"] as JArray)?.Any(v => (string)v == "iron") == true);
                if (iron) ironGuns.Add(Path.GetFileNameWithoutExtension(f).Substring(4));
            }
            Assert.Equal(new[] { "m1911", "marlin39a", "r870", "sw27", "tt33", "win21" }, ironGuns.OrderBy(s => s).ToArray());   // sw27: iron tier since 0.600.0-pre.1 (v053-balance)
            ironGuns.Add("sawnoff");   // v0.700: a Model 21 cut down keeps its meteoric mark
            foreach (string g in ironGuns) Assert.True(File.Exists(Path.Combine(tex, g + ".png")), g + ": no meteoric detail atlas");
            foreach (string f in Directory.GetFiles(tex, "mat-*.png"))
            {
                string mat = Path.GetFileNameWithoutExtension(f).Substring(4);
                Assert.DoesNotMatch("wood|polymer|rubber|leather|paint|brass|copper|glass|olive|tan|bakelite", mat);
            }
        }

        [Fact]
        public void TheLangKeysExist()
        {
            JObject en = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "lang", "en.json")));
            foreach (string k in new[] { "gunpart-meteoric-name", "gunpart-meteoric-tt", "tooltip-meteoric" }) Assert.NotNull(en[k]);
            Assert.Contains("{0}", (string)en["gunpart-meteoric-name"]);
        }
    }
}
