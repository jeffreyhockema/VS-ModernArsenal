using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    // 0.510 finish: the bench must not offer or charge a finish for guns that have no camo art (the 1915+ pack, by design).
    public class FinishGatingTests
    {
        [Fact]
        public void PackGunsTakeNoFinish()
        {
            foreach (string id in GunPackV06gTests.Pack) Assert.False(CamoUtil.CanFinishGun(id), id);
        }

        [Fact]
        public void ModernGunsTakeFinishes()
        {
            foreach (string id in new[] { "m1911", "m9", "deagle", "mp5", "ump45", "m4a1", "ak47", "scarh", "r870", "spas12", "m40a3", "barrett", "m249", "rpg7", "m79" })
                Assert.True(CamoUtil.CanFinishGun(id), id);
            Assert.False(CamoUtil.CanFinishGun(null));
        }
    }
}
