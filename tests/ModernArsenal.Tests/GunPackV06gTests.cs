using System;
using System.Linq;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    // v06g-gunpack: the 8 guns of the "1915+" pack load from the generated JSON; the new action / reloadType strings (lever, break,
    // revolver, enbloc) are tolerated by the current C# (they behave like semi / magazine until phase 2b); the hunting category has defaults.
    public class GunPackV06gTests
    {
        public static readonly string[] Pack = { "marlin39a", "win21", "sw27", "model70", "marlin336", "thompson", "garand", "bar" };

        [Fact]
        public void EveryPackGunLoadsAndHasAKnownCaliber()
        {
            foreach (string id in Pack)
            {
                FirearmProps p = BTest.Gun(id);
                Assert.NotNull(p);
                Assert.Contains(p.Caliber, new[] { "22lr", "12ga", "357", "3006", "3030", "45acp" });
                Assert.NotNull(BTest.Table.Get("ammo-" + p.Caliber));   // the standard load exists in the ballistics table
                Assert.True(p.BarrelMm > 100, id);
            }
        }

        [Fact]
        public void NewActionStringsAreTolerated()
        {
            Assert.Equal("lever", BTest.Gun("marlin39a").Action);
            Assert.Equal("lever", BTest.Gun("marlin336").Action);
            Assert.Equal("break", BTest.Gun("win21").Action);
            Assert.Equal("revolver", BTest.Gun("sw27").Action);
            Assert.True(BTest.Gun("marlin336").NeedsCycle);    // v06g-mech: the lever cycles like a pump
            Assert.True(BTest.Gun("model70").NeedsCycle);      // a real bolt
            Assert.True(BTest.Gun("marlin39a").ReloadsSingly && BTest.Gun("marlin336").ReloadsSingly && BTest.Gun("model70").ReloadsSingly);   // tube / internal magazines
            Assert.True(BTest.Gun("sw27").ReloadsSingly);      // v06g-mech: revolver and break-open load round by round (staged)
            Assert.True(BTest.Gun("win21").ReloadsSingly);
            Assert.False(BTest.Gun("garand").ReloadsSingly);   // en-bloc: a whole clip
            Assert.Equal("enbloc", BTest.Gun("garand").ReloadType);
        }

        [Fact]
        public void HuntingCategoryHasItsOwnDefaults()
        {
            FirearmProps p = BTest.Gun("model70");
            Assert.Equal("hunting", p.Category);
            Assert.Equal(0.65f, p.AdsMoveSpeedMult);
            Assert.Equal(0.27f, p.AdsTime);
            Assert.False(p.IsPistol);
        }

        [Fact]
        public void TheRevolverIsAPistolForHolstersAndTheMarlinsAreNot()
        {
            Assert.True(BTest.Gun("sw27").IsPistol);
            Assert.False(BTest.Gun("marlin39a").IsPistol);
            Assert.False(BTest.Gun("garand").IsPistol);
        }

        [Fact]
        public void TheRimfireLeavesNoCasing()
        {
            Assert.True(BTest.Table.Get("ammo-22lr") != null);
            Assert.False(AmmoTypes.Order.Contains("22lr"));
            Assert.Equal(new[] { "38spl", "bird", "tip", "bp", "old" }, AmmoTypes.Order.Skip(AmmoTypes.Order.Length - 5).ToArray());   // appended at the END so saves keep their indices (0.510: + black powder, then the v07-bridge corroded rounds)
        }
    }
}
