using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Config;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.700: the world setting "Special ammunition" (maSpecialAmmo) and the shorter handbook (tools/datagen/handbook-layout.js).</summary>
    [Collection("ConfigWarnSink")]
    public class SpecialAmmoWorldTests
    {
        private static string Mod()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "ModernArsenal", "worldconfig.json"))) return Path.Combine(d.FullName, "ModernArsenal");
            throw new DirectoryNotFoundException("ModernArsenal");
        }
        private static JObject Json(params string[] path) => JObject.Parse(File.ReadAllText(Path.Combine(new[] { Mod() }.Concat(path).ToArray())));

        [Fact]
        public void TheOptionIsOnTheCreateWorldScreenAndOnByDefault()
        {
            JToken a = Json("worldconfig.json")["worldConfigAttributes"].Single(x => (string)x["code"] == ArsenalConfig.SpecialAmmoWorldKey);
            Assert.Equal("bool", (string)a["dataType"]);
            Assert.Equal("true", (string)a["default"]);
            Assert.Equal("modernarsenal", (string)a["category"]);
        }

        [Fact]
        public void EveryWorldOptionHasANameAndDescriptionInEveryLanguage()
        {
            List<string> codes = Json("worldconfig.json")["worldConfigAttributes"].Select(x => (string)x["code"]).ToList();
            string[] files = Directory.GetFiles(Path.Combine(Mod(), "assets", "game", "lang"), "worldconfig-*.json");
            Assert.Equal(9, files.Length);
            foreach (string f in files)
            {
                JObject l = JObject.Parse(File.ReadAllText(f));
                foreach (string c in codes)
                {
                    Assert.False(string.IsNullOrWhiteSpace((string)l["worldattribute-" + c]), f + " " + c);
                    Assert.False(string.IsNullOrWhiteSpace((string)l["worldattribute-" + c + "-desc"]), f + " " + c + "-desc");
                }
            }
        }

        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        public void SpecialAmmoNeedsTheServerOptionAndTheWorldSetting(bool server, bool world, bool on)
        {
            Assert.Equal(on, new ArsenalConfig { EnableAmmoTypes = server, WorldSpecialAmmo = world }.AmmoTypesOn);
        }

        [Fact]
        public void TheWorldSettingNeverReachesTheConfigFile()
        {
            string json = JsonConvert.SerializeObject(new ArsenalConfig { WorldSpecialAmmo = false });
            Assert.DoesNotContain("WorldSpecialAmmo", json);
            Assert.DoesNotContain("AmmoTypesOn", json);
            Assert.True(JObject.Parse(json).Value<bool>("EnableAmmoTypes"));
        }

        [Theory]
        [InlineData("ammo-pistol-hp", true)]
        [InlineData("ammo-9mm-bp", true)]
        [InlineData("ammo-12ga-slug", true)]
        [InlineData("ammo-pistol", false)]
        [InlineData("casing-9mm", false)]
        [InlineData("gun-m9", false)]
        public void OnlySpecialLoadsLoseTheirRecipe(string output, bool lost)
        {
            var code = new AssetLocation("modernarsenal", output);
            Assert.Equal(lost, ArsenalConfig.DisablesRecipeFor(new ArsenalConfig { WorldSpecialAmmo = false }, code));
            Assert.False(ArsenalConfig.DisablesRecipeFor(new ArsenalConfig(), code));
        }

        [Fact]
        public void RuinsGivePlainRoundsInsteadOfCorrodedOnes()
        {
            var off = new ArsenalConfig { WorldSpecialAmmo = false };
            Assert.True(RealWorldLoot.Gives("modernarsenal:ammo-9mm", off, null, null));
            Assert.False(RealWorldLoot.Gives("modernarsenal:ammocorroded-9mm", off, null, null));
        }

        [Theory]
        [InlineData("ammo-9mm-hp", "ammo-9mm")]
        [InlineData("ammocorroded-9mm", "ammo-9mm")]
        [InlineData("ammo-rocket", "ammo-rocket")]
        [InlineData("casing-9mm", "casing-9mm")]
        public void TheHandbookShowsThePlainRound(string path, string plain)
        {
            Assert.Equal(plain, SimpleAmmoHandbook.PlainRound(path));
            Assert.Equal("item-modernarsenal:" + plain, SimpleAmmoHandbook.PlainTarget("item-modernarsenal:" + path));
            Assert.Equal("item-" + path, SimpleAmmoHandbook.PlainTarget("item-" + path));   // another mod's page
        }

        [Fact]
        public void EveryGuidePageHasItsTextAndEveryGuideLinkAPage()
        {
            List<JObject> pages = Directory.GetFiles(Path.Combine(Mod(), "assets", "modernarsenal", "config", "handbook"), "*.json").Select(f => JObject.Parse(File.ReadAllText(f))).ToList();
            Assert.Equal(14, pages.Count);
            var codes = new HashSet<string>(pages.Select(p => (string)p["pageCode"]));
            foreach (string f in Directory.GetFiles(Path.Combine(Mod(), "assets", "modernarsenal", "lang"), "*.json"))
            {
                JObject l = JObject.Parse(File.ReadAllText(f));
                foreach (JObject p in pages)
                    foreach (string k in new[] { "title", "text" })
                        Assert.False(string.IsNullOrWhiteSpace((string)l[((string)p[k]).Replace("modernarsenal:", "")]), f + " " + p["pageCode"] + " " + k);
                foreach (JProperty t in l.Properties())
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches((string)t.Value, "handbook://(modernarsenal-[a-z0-9]+)"))
                        Assert.True(codes.Contains(m.Groups[1].Value), f + " " + t.Name + " -> " + m.Groups[1].Value);
            }
        }
    }
}
