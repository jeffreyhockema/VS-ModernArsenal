using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.700: the extended magazine wears each gun's own longer magazine in place of the normal one, and muzzle and laser are smaller on pistols.</summary>
    public class V0601AttachmentLookTests
    {
        private static JObject Read(string rel) => JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), rel)));
        private static JObject Att(string id) => (JObject)Read("itemtypes/attachment/" + id + ".json")["attributes"]["attachment"];
        private static AttachmentProps Props(string id) => AttachmentProps.FromStack(Make.Attachment(id, Att(id).ToString()));

        private static IEnumerable<JObject> Elements(JToken list)
        {
            if (list == null) yield break;
            foreach (JObject e in list.OfType<JObject>())
            {
                yield return e;
                foreach (JObject c in Elements(e["children"])) yield return c;
            }
        }

        [Fact]
        public void EveryGunWithAnExtendedMagazineSizeHasItsOwnModelAndHidesItsNormalMagazine()
        {
            AttachmentProps p = Props("extmag");
            Assert.Equal(p.MagSizes.Keys.OrderBy(k => k), p.GunModels.Keys.OrderBy(k => k));
            foreach (string gun in p.MagSizes.Keys)
            {
                AttachmentGunModel m = p.ModelFor(gun);
                Assert.True(m != null, gun);
                Assert.StartsWith("modernarsenal:item/gunmag/", m.Shape);
                JObject shape = Read("shapes/" + m.Shape.Substring("modernarsenal:".Length) + ".json"), gunShape = Read("shapes/item/gun/" + gun + ".json");
                Assert.NotEmpty(Elements(shape["elements"]));
                var names = new HashSet<string>(Elements(gunShape["elements"]).Select(e => (string)e["name"]));
                foreach (string h in p.HideFor(gun)) Assert.True(names.Contains(h), gun + " has no element " + h);
                // the faces use the gun's own texture keys
                var keys = new HashSet<string>(((JObject)gunShape["textures"]).Properties().Select(t => t.Name));
                foreach (JObject e in Elements(shape["elements"]))
                    foreach (JProperty f in ((JObject)e["faces"]).Properties())
                        Assert.True(keys.Contains(((string)f.Value["texture"]).TrimStart('#')), gun + ": texture " + f.Value["texture"]);
            }
        }

        [Fact]
        public void AGunOfAnotherModKeepsTheMagazineItem()
        {
            AttachmentProps p = Props("extmag");
            Assert.Null(p.ModelFor("othermodgun"));
            Assert.Null(p.ModelFor(null));
            Assert.Empty(p.HideFor("othermodgun"));
            Assert.Equal(new[] { "mag", "mag_base", "mag_rib" }.OrderBy(x => x), Props("drum50").HideFor("thompson").OrderBy(x => x));
        }

        [Theory]
        [InlineData("suppressor")]
        [InlineData("laser")]
        public void PistolAttachmentsAreSmaller(string id)
        {
            AttachmentProps p = Props(id);
            Assert.InRange(p.ScaleFor("pistol"), 0.5f, 0.95f);
            Assert.Equal(1f, p.ScaleFor("rifle"));
            Assert.Equal(1f, p.ScaleFor(null));
        }
    }
}
