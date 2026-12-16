using System.IO;
using System.Linq;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v060-fix-items: the first-person hold of the non-gun items (attributes.maFpHand, FpHeldItemsSystem).</summary>
    public class FpHeldItemsTests
    {
        private static readonly JObject Tf = JObject.Parse(@"{ ""translation"": { ""x"": -0.4, ""y"": -0.25, ""z"": -0.16 },
            ""rotation"": { ""x"": 146.76, ""y"": 174.87, ""z"": 109.24 }, ""origin"": { ""x"": 0.52, ""y"": 0.39, ""z"": 0.5 }, ""scale"": 2.5 }");

        [Fact]
        public void Pick_reads_every_field()
        {
            var tf = FpHeldItemsSystem.Pick(new JObject { ["*"] = Tf }, "primer");
            Assert.NotNull(tf);
            Assert.Equal(-0.4f, tf.Translation.X, 3);
            Assert.Equal(-0.16f, tf.Translation.Z, 3);
            Assert.Equal(174.87f, tf.Rotation.Y, 2);
            Assert.Equal(0.39f, tf.Origin.Y, 3);
            Assert.Equal(2.5f, tf.ScaleXYZ.X, 3);
            Assert.Equal(2.5f, tf.ScaleXYZ.Z, 3);
        }

        [Fact]
        public void Pick_prefers_the_own_code_then_star()
        {
            var own = (JObject)Tf.DeepClone(); own["scale"] = 4;
            var map = new JObject { ["ammo-9mm"] = own, ["*"] = Tf };
            Assert.Equal(4f, FpHeldItemsSystem.Pick(map, "ammo-9mm").ScaleXYZ.X, 3);
            Assert.Equal(2.5f, FpHeldItemsSystem.Pick(map, "ammo-556").ScaleXYZ.X, 3);
            Assert.Null(FpHeldItemsSystem.Pick(new JObject { ["ammo-9mm"] = Tf }, "ammo-556"));
            Assert.Null(FpHeldItemsSystem.Pick(null, "x"));
        }

        [Fact]
        public void Missing_fields_keep_the_defaults()
        {
            var tf = FpHeldItemsSystem.Pick(new JObject { ["*"] = new JObject { ["scale"] = 2 } }, "x");
            Assert.Equal(0f, tf.Translation.X);
            Assert.Equal(0.5f, tf.Origin.X);
            Assert.Equal(2f, tf.ScaleXYZ.Y);
        }

        /// <summary>Every non-gun, non-grenade item file resolves a first-person hold for each of its codes (the generators all write it).</summary>
        [Fact]
        public void Every_misc_item_has_a_first_person_hold()
        {
            string root = Path.Combine(BTest.AssetDir(), "itemtypes");
            var missing = new System.Collections.Generic.List<string>();
            foreach (string f in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(root, f).Replace('\\', '/');
                if (rel.StartsWith("gun/") || rel.StartsWith("rustedgun/") || rel == "grenade.json") continue;
                var o = JObject.Parse(File.ReadAllText(f));
                if ((string)o["class"] == "MAItemFirearm") continue;
                string code = (string)o["code"];
                var codes = new System.Collections.Generic.List<string> { code };
                if (o["variantgroups"] is JArray vg)
                    foreach (JObject g in vg) codes = codes.SelectMany(c => ((JArray)g["states"]).Select(s => c + "-" + (string)s)).ToList();
                var map = o["attributes"]?["maFpHand"] as JObject;
                foreach (string c in codes) if (FpHeldItemsSystem.Pick(map, c) == null) missing.Add(rel + ":" + c);
            }
            Assert.True(missing.Count == 0, "no maFpHand: " + string.Join(", ", missing.Take(20)));
        }
    }
}
