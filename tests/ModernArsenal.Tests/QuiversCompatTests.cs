using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    // 0.520 soft compatibility with Quivers and Sheaths Fork (patches/compat-quiversfork.json, tools/datagen/gen-v052-compat.js).
    // Fails when a gun item was added without re-running the generator, or when a patch loses its dependsOn (it would then error without the other mod).
    public class QuiversCompatTests
    {
        private static string ModAssets([System.Runtime.CompilerServices.CallerFilePath] string here = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "ModernArsenal", "assets", "modernarsenal"));

        private static JArray Patch() => JArray.Parse(File.ReadAllText(Path.Combine(ModAssets(), "patches", "compat-quiversfork.json")));

        [Fact]
        public void EveryOpDependsOnQuiversFork()
        {
            foreach (JToken op in Patch())
            {
                JArray dep = (JArray)op["dependsOn"];
                Assert.NotNull(dep);
                Assert.Contains(dep, d => (string)d["modid"] == "quiversfork");
            }
        }

        [Fact]
        public void EveryGunItemIsTaggedAndGivenASheathShape()
        {
            JArray patch = Patch();
            foreach (string f in Directory.GetFiles(Path.Combine(ModAssets(), "itemtypes", "gun"), "*.json"))
            {
                string file = "modernarsenal:itemtypes/gun/" + Path.GetFileName(f);
                var mine = patch.Where(o => (string)o["file"] == file).ToList();
                Assert.True(mine.Any(o => (string)o["path"] == "/tags"), file + ": no tag op (re-run tools/datagen/gen-v052-compat.js)");
                Assert.True(mine.Any(o => (string)o["path"] == "/attributes/InSheathVariantCodeByType"), file + ": no sheath shape op");
                string cat = (string)JObject.Parse(File.ReadAllText(f))["attributes"]["firearm"]["category"];
                string tag = (string)mine.First(o => (string)o["path"] == "/tags")["value"][0];
                Assert.Equal(cat == "pistol" ? "pistol" : "firearm", tag);
            }
        }

        [Fact]
        public void AmmoWildcardsCoverEveryCartridgeButNoRocketOr40mm()
        {
            JArray patch = Patch();
            string dir = Path.Combine(ModAssets(), "itemtypes");
            JObject ammo = JObject.Parse(File.ReadAllText(Path.Combine(dir, "ammo.json")));
            var states = ammo["variantgroups"].First(g => (string)g["code"] == "caliber")["states"].Select(v => (string)v).ToList();
            foreach (string target in new[] { "pouch-firearms", "bandolier" })
            {
                JObject op = patch.Cast<JObject>().Single(o => ((string)o["file"]).Contains(target) && ((string)o["path"]).EndsWith("canHoldWildcards"));
                string[] wild = op["value"].Select(v => (string)v).ToArray();
                bool Fits(string code) => wild.Any(w => Vintagestory.API.Util.WildcardUtil.Match(w, code));
                foreach (string s in states)
                    Assert.Equal(s != "rocket", Fits("modernarsenal:ammo-" + s));
                Assert.False(Fits("modernarsenal:ammo-40mm"));
                Assert.False(Fits("modernarsenal:ammo-40mm-buck4"));
                Assert.True(Fits("modernarsenal:ammocorroded-9mm"));
            }
        }
    }
}
