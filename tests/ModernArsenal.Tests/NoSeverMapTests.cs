using System;
using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>Traders, villagers and "nosever" creatures must never be severed or gibbed: BodyShapeInfo marks a map NoDismember only when it has no parts AND gibChunks &lt;= 0.</summary>
    public class NoSeverMapTests
    {
        private static string PartsDir()
        {
            string d = AppContext.BaseDirectory;
            while (d != null && !Directory.Exists(Path.Combine(d, "ModernArsenal", "assets"))) d = Path.GetDirectoryName(d);
            Assert.NotNull(d);
            return Path.Combine(d, "ModernArsenal", "assets", "modernarsenal", "config", "gore", "parts");
        }

        [Theory]
        [InlineData("humanoid.json")]
        [InlineData("nosever.json")]
        public void Never_severed_families_have_zero_gib_chunks(string file)
        {
            JObject m = JObject.Parse(File.ReadAllText(Path.Combine(PartsDir(), file)));
            Assert.Empty((JArray)m["parts"]);
            Assert.Equal(0, (int)m["gibChunks"]);
        }

        [Fact]
        public void Humanoid_map_covers_trader_and_villager_shapes()
        {
            JObject m = JObject.Parse(File.ReadAllText(Path.Combine(PartsDir(), "humanoid.json")));
            string s = m["shapes"].ToString();
            Assert.Contains("trader-female", s);
            Assert.Contains("villager-male", s);
        }

        [Fact]
        public void Every_map_without_parts_is_never_gibbed()
        {
            foreach (string f in Directory.GetFiles(PartsDir(), "*.json"))
            {
                JObject m = JObject.Parse(File.ReadAllText(f));
                JArray parts = m["parts"] as JArray;
                if (parts != null && parts.Count == 0 && !Path.GetFileName(f).StartsWith("backrooms-"))
                    Assert.True((int)m["gibChunks"] <= 0, Path.GetFileName(f) + " has no parts but gibChunks > 0, so it would be gibbed");
            }
        }
    }
}
