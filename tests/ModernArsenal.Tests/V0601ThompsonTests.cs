using System;
using System.IO;
using System.Linq;
using ModernArsenal.Firearms.Client.ViewModel;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v0.700 (player report): the Thompson's drum stands across the gun (its round faces look fore and aft), and an empty box magazine holds the
    /// bolt open, so that reload has no cocking; the drum does not hold it, so the drum reload cocks first.
    /// </summary>
    public class V0601ThompsonTests
    {
        private const string Drum = "attachment-drum50";
        private static JObject Read(string rel) => JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), rel)));
        private static JObject Vm => Read("config/viewmodel.json");

        [Fact]
        public void TheDrumStandsAcrossTheGun()
        {
            var body = ((JArray)Read("shapes/item/attachment/drum50.json")["elements"]).Where(e => ((string)e["name"]).StartsWith("drum_body")).ToList();
            Assert.NotEmpty(body);
            double Size(int axis) => body.Max(e => (double)e["to"][axis]) - body.Min(e => (double)e["from"][axis]);
            Assert.InRange(Size(2) / 32 * 1000, 165, 177);      // 171 mm across, left to right
            Assert.InRange(Size(1) / 32 * 1000, 165, 177);      // and as tall
            Assert.True(Size(0) < Size(2) * 0.45, "thin along the bore: the flat faces look to the muzzle and the butt");
        }

        [Fact]
        public void OnlyTheBoxMagazineHoldsTheBoltOpen()
        {
            VmGunConfig g = ViewModelConfig.FromJson(Vm).ForId("thompson", "smg");
            Assert.True(g.EmptyLock["action"][0] < 0, "the knob stays back");
            Assert.True(g.HoldsOpen(null));
            Assert.True(g.HoldsOpen("attachment-extmag"));
            Assert.False(g.HoldsOpen(Drum));
            Assert.False(new VmGunConfig().HoldsOpen(null));   // a gun without an empty state
        }

        [Fact]
        public void OnlyTheDrumReloadCocksTheEmptyGun()
        {
            JObject vm = Vm, gun = (JObject)vm["guns"]["thompson"];
            bool Cocks(JToken clip) => ((JArray)vm["clips"][(string)clip]["events"]).Any(e => (string)e["sound"] == "charge");
            JToken drum = gun["attachClips"][Drum];
            Assert.False(Cocks(gun["clips"]["reloadEmpty"]));
            Assert.False(Cocks(gun["clips"]["reloadTactical"]));
            Assert.True(Cocks(drum["reloadEmpty"]));
            Assert.False(Cocks(drum["reloadTactical"]));
        }

        [Fact]
        public void NoHoldOpenNamesRealAttachments()
        {
            foreach (JProperty p in ((JObject)Vm["guns"]).Properties())
                if (p.Value["noHoldOpen"] is JArray list)
                    foreach (JToken code in list)
                        Assert.True(File.Exists(Path.Combine(BTest.AssetDir(), "itemtypes", "attachment", ((string)code).Replace("attachment-", "") + ".json")), p.Name + ": " + code);
        }
    }
}
