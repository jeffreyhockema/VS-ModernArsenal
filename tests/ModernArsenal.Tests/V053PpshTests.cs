using System.IO;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// 0.520 pre.4 (v053-ppsh): the 7.62x25mm Tokarev caliber (a small bottleneck pistol case: small pistol primer, its own case die, corroded rounds)
    /// and the PPSh-41 that fires it (1941, 71-round drum, about 1000 rounds a minute, automatic and single shots).
    /// </summary>
    public class V053PpshTests
    {
        private static JObject Read(string rel) => JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), rel)));

        [Fact]
        public void The762x25IsARealCaliberWithItsLoads()
        {
            foreach (string code in new[] { "ammo-762x25", "ammo-762x25-ap", "ammo-762x25-bp" }) Assert.NotNull(BTest.Table.Get(code));
            JObject c = (JObject)Read("config/ballistics/loads.json")["calibers"]["762x25"];
            Assert.NotNull(c);
            Assert.Equal("primer", (string)c["primer"]);   // small pistol primer, like the 9 mm
            Assert.Contains("762x25", CorrodedRounds.Calibers);
            Assert.True(File.Exists(Path.Combine(BTest.AssetDir(), "recipes", "smithing", "casedie-762x25.json")));
        }

        [Fact]
        public void TheTokarevIsFasterAndFlatterThanThe45AndThe9mm()
        {
            // the Type P ball leaves a short barrel at about 490 m/s, far faster than the 9 mm and the .45 ACP ball
            double tok = BTest.Table.Get("ammo-762x25").RefVelocity, nine = BTest.Table.Get("ammo-9mm").RefVelocity, fortyfive = BTest.Table.Get("ammo-45acp").RefVelocity;
            Assert.InRange(tok, 440.0, 520.0);
            Assert.True(tok > nine && tok > fortyfive);
        }

        [Fact]
        public void ThePpshIsA1941SmgWithA71RoundDrum()
        {
            JObject fa = (JObject)Read("itemtypes/gun/ppsh.json")["attributes"]["firearm"];
            Assert.Equal("762x25", (string)fa["caliber"]);
            Assert.Equal("smg", (string)fa["category"]);
            Assert.Equal(71, (int)fa["magSize"]);
            Assert.InRange((int)fa["rpm"], 900, 1100);
            Assert.Equal(1941, (int)Read("config/eras.json")["guns"]["ppsh"]["year"]);
        }
    }
}
