using System;
using System.IO;
using System.Linq;
using ModernArsenal.Firearms.Client;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v060-fix-items: ejected case meshes (CasingFx): caliber -> case shape, the shapes on disk, the bounce.</summary>
    public class CasingFxTests
    {
        private static string FxDir => Path.Combine(BTest.AssetDir(), "shapes", "item", "casing", "fx");

        [Theory]
        [InlineData("9mm", "pistol", "9mm")]
        [InlineData("45acp", "smg", "45acp")]
        [InlineData("556", "rifle", "556")]
        [InlineData("50BMG", "sniper", "50bmg")]
        [InlineData("762x54r", "rifle", "762x54r")]
        [InlineData("12ga", "shotgun", "12ga")]
        [InlineData("pistol", "pistol", "9mm")]      // Simple Ammo class names
        [InlineData("rifle", "rifle", "556")]
        [InlineData("10ga", "shotgun", "12ga")]
        [InlineData("", "smg", "9mm")]
        [InlineData("4.6x30", "rifle", "556")]       // unknown: the fallback
        [InlineData(null, null, "556")]
        public void Caliber_maps_to_a_case(string caliber, string category, string expected)
        {
            Assert.Equal(expected, CasingFxRules.ShapeFor(caliber, category));
        }

        [Theory]
        [InlineData("40mm", "launcher")]
        [InlineData("rocket", "launcher")]
        [InlineData("anything", "launcher")]
        public void Launchers_throw_no_case(string caliber, string category)
        {
            Assert.Null(CasingFxRules.ShapeFor(caliber, category));
            Assert.Equal(-1, CasingFxRules.ShapeIndexFor(caliber, category));
        }

        [Fact]
        public void Every_case_shape_exists_and_every_fx_shape_is_used()
        {
            foreach (string s in CasingFxRules.Shapes)
                Assert.True(File.Exists(Path.Combine(FxDir, s + ".json")), "missing fx shape " + s);
            string[] onDisk = Directory.GetFiles(FxDir, "*.json").Select(Path.GetFileNameWithoutExtension).ToArray();
            foreach (string f in onDisk) Assert.Contains(f, CasingFxRules.Shapes);
        }

        [Fact]
        public void Every_gun_caliber_has_its_own_case()
        {
            // the calibers the guns declare (itemtypes): each one has a case shape of its own, launchers none
            string items = Path.Combine(BTest.AssetDir(), "itemtypes");
            var cals = Directory.GetFiles(items, "*.json", SearchOption.AllDirectories)
                .Where(p => !p.Contains("simpleammo"))
                .SelectMany(p => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(p), "\"caliber\"\\s*:\\s*\"([^\"]+)\"").Select(m => m.Groups[1].Value))
                .Distinct().ToArray();
            Assert.NotEmpty(cals);
            foreach (string c in cals)
            {
                if (c == "40mm" || c == "rocket") { Assert.Null(CasingFxRules.ShapeFor(c, "launcher")); continue; }
                Assert.Equal(c.ToLowerInvariant(), CasingFxRules.ShapeFor(c, "rifle"));
            }
        }

        [Fact]
        public void A_case_bounces_a_couple_of_times_then_rests()
        {
            // a case falling ~1.4 blocks hits at ~8.6 blocks/s (gravity 24, 2.6 up at the start)
            float v = (float)Math.Sqrt(2.6 * 2.6 + 2 * CasingFxRules.Gravity * 1.4);
            int bounces = 0;
            while (CasingFxRules.Bounce(v, bounces, out float up))
            {
                Assert.True(up < v);
                Assert.True(up > 0);
                v = up;   // comes back down at the speed it went up
                bounces++;
                Assert.True(bounces <= CasingFxRules.MaxBounces);
            }
            Assert.InRange(bounces, 1, CasingFxRules.MaxBounces);
            Assert.False(CasingFxRules.Bounce(CasingFxRules.RestSpeed * 0.5f, 0, out _));
            Assert.False(CasingFxRules.Bounce(50f, CasingFxRules.MaxBounces, out _));
        }

        [Fact]
        public void Snap_lays_a_case_on_a_face()
        {
            Assert.Equal(0f, CasingFxRules.Snap(0.4f, (float)Math.PI), 4);
            Assert.Equal((float)Math.PI, CasingFxRules.Snap(2.9f, (float)Math.PI), 4);
            Assert.Equal((float)(-Math.PI / 2), CasingFxRules.Snap(-1.3f, (float)(Math.PI / 2)), 4);
        }

        [Fact]
        public void Cases_are_a_little_above_true_size()
        {
            Assert.InRange(CasingFxRules.Scale / CasingFxRules.TrueScale, 1.2f, 1.4f);
        }
    }
}
