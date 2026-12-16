using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.600 fix2: the M79 leaf sight at its real place (the ADS sight point on the ladder) and the M203's folding leaf sight,
    /// a mounted-only part of the attachment shape (item shape "ignoreElements": hidden on the loose item, drawn on the gun by
    /// ViewModelMeshes / AttachmentRenderer).</summary>
    public class LauncherSightTests
    {
        private static JObject Asset(params string[] p) => JObject.Parse(File.ReadAllText(Path.Combine(new[] { BTest.AssetDir() }.Concat(p).ToArray())));

        private static IEnumerable<JObject> Elements(JToken els)
        {
            foreach (JObject e in els ?? new JArray())
            {
                yield return e;
                foreach (JObject c in Elements(e["children"])) yield return c;
            }
        }

        [Fact]
        public void M79SightPointSitsOnTheLeafLadder()
        {
            JObject shape = Asset("shapes", "item", "gun", "m79.json");
            JObject rail = Elements(shape["elements"]).Single(e => (string)e["name"] == "barrel_leaf_l");
            float x0 = (float)rail["from"][0], x1 = (float)rail["to"][0];
            JArray sight = (JArray)Asset("config", "viewmodel.json")["guns"]["m79"]["sight"];
            Assert.InRange((float)sight[0], x0, x1);
            Assert.True(x0 >= 17.5f, "the leaf stands in front of the forend's rear end, where the real one is (was at x 14.25)");
            JArray optic = (JArray)Asset("config", "mountpoints", "m79.json")["optic"];
            Assert.Equal((float)sight[0], (float)optic[0]);
        }

        [Fact]
        public void M203LeafSightIsMountedOnlyAndOnTheRailTop()
        {
            JObject shape = Asset("shapes", "item", "attachment", "m203.json");
            var leaf = Elements(shape["elements"]).Where(e => ((string)e["name"]).StartsWith("m203_leaf")).ToList();
            Assert.NotEmpty(leaf);
            JObject item = Asset("itemtypes", "attachment", "m203.json");
            var ignore = ((JArray)item["shape"]["ignoreElements"]).Select(t => (string)t).ToList();
            Assert.Equal(leaf.Select(e => (string)e["name"]).OrderBy(n => n), ignore.OrderBy(n => n));
            // everything above the mount origin is the leaf sight (the launcher itself hangs under the handguard)
            foreach (JObject e in Elements(shape["elements"]))
                if ((float)e["to"][1] > 0.001f) Assert.StartsWith("m203_leaf", (string)e["name"]);
        }
    }
}
