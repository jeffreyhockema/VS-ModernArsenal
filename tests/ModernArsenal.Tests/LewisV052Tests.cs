using System.IO;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    // 0.520: the Lewis gun loads from the generated JSON with the data of tools/datagen/v052-guns.json, takes no finish, has no
    // attachment slots, and its view-model entry wires the pan clips (the "shot" role turns the drum one symmetry step per round).
    public class LewisV052Tests
    {
        [Fact]
        public void LewisLoadsWithItsRow()
        {
            FirearmProps p = BTest.Gun("lewis");
            Assert.NotNull(p);
            Assert.Equal("lmg", p.Category);
            Assert.Equal("303", p.Caliber);   // v052-303: the British Mk I in .303 British (was the U.S. M1917 in .30-06)
            Assert.NotNull(BTest.Table.Get("ammo-" + p.Caliber));
            Assert.Equal(47, p.MagSize);
            Assert.Equal(667f, p.BarrelMm);
            Assert.Equal(new[] { "auto" }, p.FireModes);
            Assert.False(p.NeedsCycle);
            Assert.False(p.ReloadsSingly);
            Assert.Empty(p.AttachmentSlots);
        }

        [Fact]
        public void LewisTakesNoFinish() => Assert.False(CamoUtil.CanFinishGun("lewis"));

        [Fact]
        public void LewisIsNotARevolverOrEnbloc()
        {
            FirearmProps p = BTest.Gun("lewis");
            Assert.False(GunActions.IsRevolver(p));   // the "shot" clip is played through the generic branch, without the hammer sound
            Assert.False(GunActions.IsEnbloc(p));
        }

        [Fact]
        public void ViewModelWiresThePanClips()
        {
            string file = Path.Combine(BTest.AssetDir(), "config", "viewmodel.json");
            JObject vm = JObject.Parse(File.ReadAllText(file));
            JObject g = (JObject)vm["guns"]["lewis"];
            Assert.NotNull(g);
            foreach (string role in new[] { "reloadEmpty", "reloadTactical", "unjam", "shot" })
            {
                string clip = (string)g["clips"][role];
                Assert.False(string.IsNullOrEmpty(clip), role);
                Assert.NotNull(vm["clips"][clip]);
            }
            Assert.Equal("mag", (string)g["parents"]["drum"]);
            // the drum is 16-sided: a 22.5 degree step per shot maps it onto itself, so the clip can end by snapping back
            JArray drum = (JArray)vm["clips"][(string)g["clips"]["shot"]]["parts"]["drum"];
            Assert.Equal(-22.5, (double)drum[drum.Count - 1]["rot"][1], 3);
        }
    }
}
