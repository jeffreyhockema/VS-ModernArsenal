using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// 0.520 (user decision 2026-12-04): the laser sight fits the M249 and no longer fits the 1920s-30s guns (Thompson, Winchester
    /// Model 21, S&amp;W Model 27; attachment.excludeGuns). A laser already fitted on one of them comes off and is given back
    /// (AttachmentMigration.TakeOffRetired, called by the server when the gun is held and by the Gunsmith Bench).
    /// </summary>
    public class LaserFitTests
    {
        private static readonly IWorldAccessor NoWorld = NullProxy.Create<IWorldAccessor>();

        private static JObject Asset(params string[] parts) => JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), Path.Combine(parts))));

        /// <summary>The laser exactly as generated (itemtypes/attachment/laser.json).</summary>
        private static ItemStack Laser() => Make.Attachment("laser", Asset("itemtypes", "attachment", "laser.json")["attributes"]["attachment"].ToString());

        private static ItemStack Reddot() => Make.Attachment("reddot", "{\"slot\":\"optic\",\"compatible\":[\"smg\",\"lmg\"],\"adsZoom\":1.6}");

        private static ItemStack GunLike(string id) =>
            Make.Gun(id, Asset("itemtypes", "gun", id + ".json")["attributes"]["firearm"].ToString());

        [Fact]
        public void GeneratedLaserFitsTheM249AndExcludesTheOldGuns()
        {
            JObject att = (JObject)Asset("itemtypes", "attachment", "laser.json")["attributes"]["attachment"];
            Assert.Contains("lmg", att["compatible"].ToObject<string[]>());
            Assert.Equal(new[] { "thompson", "win21", "sw27" }, att["excludeGuns"].ToObject<string[]>());
            Assert.True((bool)att["laser"]);
        }

        [Fact]
        public void TheLaserFitsExactlyTheModernGunsWithAnUnderbarrelSlot()
        {
            var fits = new List<string>();
            foreach (string f in Directory.GetFiles(Path.Combine(BTest.AssetDir(), "itemtypes", "gun"), "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(f);
                ItemStack gun = GunLike(id);
                if (AttachmentUtil.CanAttach(gun, Laser(), out _, NoWorld)) fits.Add(id);
            }
            fits.Sort();
            Assert.Contains("m249", fits);
            Assert.Contains("m4a1", fits);
            Assert.Contains("m1911", fits);
            foreach (string old in new[] { "thompson", "win21", "sw27", "bar", "lewis", "garand", "smle", "mp40" }) Assert.DoesNotContain(old, fits);
        }

        [Fact]
        public void ExcludedGunsRefuseTheLaserButKeepTheirOtherUnderbarrelAttachments()
        {
            ItemStack thompson = GunLike("thompson");
            Assert.False(AttachmentUtil.CanAttach(thompson, Laser(), out string reason, NoWorld));
            Assert.Equal(ArsenalIds.LangAttachErrIncompatible, reason);
            ItemStack foregrip = Make.Attachment("foregrip", "{\"slot\":\"underbarrel\",\"compatible\":[\"smg\",\"rifle\",\"battle\",\"lmg\",\"shotgun\"],\"recoilMult\":0.75}");
            Assert.True(AttachmentUtil.CanAttach(thompson, foregrip, out reason, NoWorld), reason);
            // the revolver lost the slot that only took the laser
            Assert.DoesNotContain("underbarrel", Asset("itemtypes", "gun", "sw27.json")["attributes"]["firearm"]["attachmentSlots"].ToObject<string[]>());
        }

        [Fact]
        public void ExcludeRuleIsCaseInsensitiveAndEmptyMeansNone()
        {
            Assert.True(AttachmentProps.Excludes(new[] { "thompson" }, "Thompson"));
            Assert.False(AttachmentProps.Excludes(new[] { "thompson" }, "m249"));
            Assert.False(AttachmentProps.Excludes(null, "thompson"));
            Assert.False(AttachmentProps.Excludes(new string[0], "thompson"));
            Assert.False(AttachmentProps.Excludes(new[] { "thompson" }, null));
            var p = AttachmentProps.FromStack(Laser());
            Assert.False(p.FitsGun("sw27"));
            Assert.True(p.FitsGun("m249"));
        }

        [Fact]
        public void AnOldSaveLaserComesOffTheThompsonAndTheOpticStays()
        {
            ItemStack gun = GunLike("thompson");
            AttachmentUtil.SetAttachment(gun, ArsenalAttr.SlotOptic, Reddot());
            AttachmentUtil.SetAttachment(gun, ArsenalAttr.SlotUnderbarrel, Laser());   // as an older version fitted it
            Assert.True(FirearmStats.Compute(gun, NoWorld).Laser);

            List<ItemStack> back = AttachmentMigration.TakeOffRetired(gun, NoWorld);
            Assert.NotNull(back);
            ItemStack only = Assert.Single(back);
            Assert.Equal("attachment-laser", only.Collectible.Code.Path);
            Assert.Equal(1, only.StackSize);
            Assert.Null(AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotUnderbarrel, NoWorld));
            Assert.NotNull(AttachmentUtil.GetAttachment(gun, ArsenalAttr.SlotOptic, NoWorld));
            Assert.False(FirearmStats.Compute(gun, NoWorld).Laser);
            Assert.Null(AttachmentMigration.TakeOffRetired(gun, NoWorld));   // once only
        }

        [Fact]
        public void AGunWithOnlyTheLaserEndsAttributeIdenticalToAPlainGun()
        {
            ItemStack gun = GunLike("sw27");
            gun.Attributes.GetOrAddTreeAttribute(ArsenalAttr.Attach).SetItemstack(ArsenalAttr.SlotUnderbarrel, Laser());   // the slot no longer exists on the gun
            Assert.NotNull(AttachmentMigration.TakeOffRetired(gun, NoWorld));
            Assert.False(gun.Attributes.HasAttribute(ArsenalAttr.Attach));
            Assert.Equal("", AttachmentUtil.CacheKey(gun));
        }

        [Fact]
        public void LegalGunsAreNeverTouched()
        {
            ItemStack m249 = GunLike("m249");
            AttachmentUtil.SetAttachment(m249, ArsenalAttr.SlotUnderbarrel, Laser());
            Assert.Null(AttachmentMigration.TakeOffRetired(m249, NoWorld));
            Assert.True(FirearmStats.Compute(m249, NoWorld).Laser);
            Assert.Null(AttachmentMigration.TakeOffRetired(GunLike("thompson"), NoWorld));   // nothing fitted
            Assert.Null(AttachmentMigration.TakeOffRetired(null, NoWorld));
        }

        [Fact]
        public void HandbookListsTheLaserOnTheM249AndNotOnTheOldGuns()
        {
            JObject en = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "lang", "en.json")));
            Assert.Contains("attachment-laser", (string)en["handbook-extra-slots-m249"]);
            foreach (string g in new[] { "thompson", "win21", "sw27" }) Assert.DoesNotContain("attachment-laser", (string)en["handbook-extra-slots-" + g]);
            Assert.Contains("not the Thompson", (string)en["handbook-bench-text"]);
            Assert.False(string.IsNullOrEmpty((string)en["attach-tt-notguns"]));
            Assert.False(string.IsNullOrEmpty((string)en["attachment-retired"]));
        }
    }
}
