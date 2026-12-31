using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ModernArsenal.Firearms;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Gunsmith;
using ModernArsenal.Holster;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.700: the sawn-off Winchester 21 (cut at the bench), the TT-33, the MG 42 and the real extended magazine sizes.</summary>
    public class V0601GunsTests
    {
        private static JObject Read(string rel) => JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), rel)));
        private static JObject Gun(string id) => (JObject)Read("itemtypes/gun/" + id + ".json")["attributes"]["firearm"];
        private static IEnumerable<string> GunIds() => Directory.GetFiles(Path.Combine(BTest.AssetDir(), "itemtypes", "gun"), "*.json").Select(Path.GetFileNameWithoutExtension);

        /// <summary>A world that only knows the items it was given.</summary>
        public class ItemWorld : DispatchProxy
        {
            public Dictionary<string, Item> Known = new Dictionary<string, Item>();
            protected override object Invoke(MethodInfo m, object[] args)
            {
                if (m.Name == "GetItem" && args.Length == 1 && args[0] is AssetLocation a) return Known.TryGetValue(a.ToString(), out Item i) ? i : null;
                Type r = m.ReturnType;
                return r.IsValueType && r != typeof(void) ? Activator.CreateInstance(r) : null;
            }
            public static IWorldAccessor With(params Item[] items)
            {
                IWorldAccessor w = Create<IWorldAccessor, ItemWorld>();
                foreach (Item i in items) ((ItemWorld)(object)w).Known[i.Code.ToString()] = i;
                return w;
            }
        }

        private static ItemStack Real(string id) => Make.Gun(id, Gun(id).ToString(), (int)Read("itemtypes/gun/" + id + ".json")["durability"]);

        // ---------------------------------------------------------------- the cut

        [Fact]
        public void TheCutKeepsTheShellsTheWearAndTheMarksOfTheGun()
        {
            ItemStack gun = Real("win21"), target = Real("sawnoff");
            IWorldAccessor world = ItemWorld.With(target.Item);
            int max = gun.Collectible.Durability, newMax = target.Collectible.Durability;
            gun.Attributes.SetInt("durability", max / 2);
            gun.Attributes.SetInt(ArsenalAttr.Ammo, 2);
            gun.Attributes.SetBool(ArsenalAttr.Meteoric, true);

            Assert.True(SawOff.CanEver(gun));
            Assert.Null(SawOff.Problem(gun, world, true));
            ItemStack made = SawOff.Cut(gun, world);
            Assert.Equal("gun-sawnoff", made.Collectible.Code.Path);
            Assert.Equal(1, made.StackSize);
            Assert.InRange(made.Attributes.GetInt("durability"), newMax / 2 - 1, newMax / 2 + 1);
            Assert.Equal(2, made.Attributes.GetInt(ArsenalAttr.Ammo));
            Assert.True(MeteoricRules.IsMeteoric(made));
            Assert.Equal(max / 2, gun.Attributes.GetInt("durability"));   // the original stack is not touched
            Assert.False(SawOff.CanEver(made), "no second cut");
        }

        [Fact]
        public void TheCutSaysWhyNot()
        {
            ItemStack gun = Real("win21");
            IWorldAccessor world = ItemWorld.With(Real("sawnoff").Item);
            Assert.Equal("bench-err-no-gun", SawOff.Problem(null, world, true));
            Assert.Equal("bench-err-saw-nosaw", SawOff.Problem(gun, world, false));
            Assert.Equal("bench-err-saw-nogun", SawOff.Problem(Real("r870"), world, true));
            AttachmentUtil.SetAttachment(gun, "optic", Make.Attachment("reddot", "{\"slot\":\"optic\",\"compatible\":[\"shotgun\"]}"));
            Assert.Equal("bench-err-saw-attachments", SawOff.Problem(gun, world, true));
        }

        [Theory]
        [InlineData(100, 100, 50, 50)]
        [InlineData(50, 100, 50, 25)]
        [InlineData(1, 1000, 50, 1)]    // a working gun keeps working
        [InlineData(0, 1000, 50, 0)]    // a broken one stays broken
        [InlineData(500, 0, 50, 50)]    // durability switched off on the source
        public void TheConditionIsTheSameShare(int cur, int max, int newMax, int want) => Assert.Equal(want, SawOff.ScaleDurability(cur, max, newMax));

        [Fact]
        public void EverySawOffTargetExistsAndIsOnlyMadeAtTheBench()
        {
            var ids = GunIds().ToList();
            var cuts = ids.Where(i => Gun(i)["sawOff"] != null).ToList();
            Assert.Equal(new[] { "win21" }, cuts);
            string to = ((string)Gun("win21")["sawOff"]).Replace("modernarsenal:gun-", "");
            Assert.Contains(to, ids);
            Assert.False(File.Exists(Path.Combine(BTest.AssetDir(), "recipes", "grid", "gun-" + to + ".json")));
            Assert.False(File.Exists(Path.Combine(BTest.AssetDir(), "itemtypes", "rustedgun", to + ".json")));
        }

        [Fact]
        public void TheSawnOffIsAShorterRangedLouderHolsterGun()
        {
            JObject a = Gun("win21"), b = Gun("sawnoff");
            Assert.Equal((float)a["damage"], (float)b["damage"]);
            Assert.True((float)b["barrelMm"] < (float)a["barrelMm"] / 2);
            Assert.True((float)b["patternInPerYd"] > (float)a["patternInPerYd"]);
            Assert.True((float)b["range"] < (float)a["range"]);
            Assert.True((float)b["noiseRadius"] > (float)a["noiseRadius"]);
            Assert.Equal(HeldKind.Pistol, HolsterRules.KindOf("shotgun", (bool)b["fitsHolster"]));
            Assert.Equal(HeldKind.LongGun, HolsterRules.KindOf("shotgun", (bool?)a["fitsHolster"] ?? false));
            Assert.Equal(HolsterRules.PistolDrawSeconds, HolsterRules.BaseDrawSeconds("shotgun", true));
            Assert.Equal(new[] { "sawnoff" }, GunIds().Where(i => (bool?)Gun(i)["fitsHolster"] == true));
        }

        // ---------------------------------------------------------------- extended magazine

        [Fact]
        public void EveryGunTheExtendedMagazineFitsHasItsOwnSizeAndNoOther()
        {
            JObject att = (JObject)Read("itemtypes/attachment/extmag.json")["attributes"]["attachment"];
            ItemStack mag = Make.Attachment("extmag", att.ToString());
            var sizes = ((JObject)att["magSizes"]).Properties().ToDictionary(p => p.Name, p => (int)p.Value);
            var fits = GunIds().Where(i => AttachmentUtil.CanAttach(Real(i), mag, out _)).OrderBy(s => s).ToList();
            Assert.Equal(fits, sizes.Keys.OrderBy(s => s).ToList());
            foreach (string id in fits)
            {
                ItemStack gun = Real(id);
                int before = FirearmStats.Compute(gun, NullProxy.Create<IWorldAccessor>()).MagSize;
                float reload = FirearmStats.Compute(gun, NullProxy.Create<IWorldAccessor>()).ReloadTime;
                AttachmentUtil.SetAttachment(gun, "magazine", mag);
                FirearmStats s = FirearmStats.Compute(gun, NullProxy.Create<IWorldAccessor>());
                Assert.Equal(sizes[id], s.MagSize);
                Assert.True(s.MagSize > before, id);
                Assert.True(s.ReloadTime > reload, id + ": more rounds, a slower reload");
            }
            Assert.Equal(10, sizes["barrett"]);
        }

        // ---------------------------------------------------------------- TT-33, MG 42

        [Theory]
        [InlineData("tt33", "762x25", 8, "pistol")]
        [InlineData("mg42", "792x57", 50, "lmg")]
        public void TheNewGunsUseExistingCalibers(string id, string caliber, int mag, string category)
        {
            JObject g = Gun(id);
            Assert.Equal(caliber, (string)g["caliber"]);
            Assert.Equal(mag, (int)g["magSize"]);
            Assert.Equal(category, (string)g["category"]);
            Assert.Contains(GunIds(), i => i != id && (string)Gun(i)["caliber"] == caliber);
        }

        /// <summary>1200 rounds a minute is 50 ms a round, faster than a server tick (33 ms) can keep apart cleanly: rounds sent on the client's clock and handled at tick ends must all be accepted.</summary>
        [Fact]
        public void TheServerAcceptsAFullBeltAtTwelveHundredRoundsAMinute()
        {
            double interval = 60.0 / (float)Gun("mg42")["rpm"];
            Assert.Equal(0.05, interval, 4);
            var st = new ShooterState();
            int ok = 0;
            for (int i = 0; i < 50; i++)
            {
                double sent = 10000 + i * interval * 1000;
                long handled = (long)(Math.Ceiling(sent / 33.0) * 33.0);
                if (st.TryConsumeShot(handled, interval)) ok++;
            }
            Assert.Equal(50, ok);
            for (int i = 0; i < 200; i++) if (st.TryConsumeShot(20000, interval)) ok++;
            Assert.True(ok <= 53, "a flood in one tick is still refused");
        }

        [Fact]
        public void TheMg42HasABipodButDoesNotFitTheTripod()
        {
            Assert.NotNull(Gun("mg42")["bipod"]);
            string src = File.ReadAllText(Path.Combine(BTest.AssetDir(), "blocktypes", "tripod-m192.json"));
            Assert.DoesNotContain("mg42", src);
        }
    }
}
