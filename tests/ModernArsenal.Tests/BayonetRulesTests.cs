using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06-bayonet: bayonet fit rules (per gun, muzzle conflict), thrust cooldown / reach / damage / wear, the lunge curve.</summary>
    public class BayonetRulesTests
    {
        private const string Ak = "{\"category\":\"rifle\",\"attachmentSlots\":[\"optic\",\"muzzle\",\"bayonet\"]}";
        private const string Bay6 = "{\"slot\":\"bayonet\",\"compatible\":[\"rifle\"],\"compatibleGuns\":[\"ak47\"],\"blocksSlots\":[\"muzzle\"],\"bayonet\":{\"damage\":4.0,\"reach\":2.9,\"cooldown\":0.9}}";
        private const string Supp = "{\"slot\":\"muzzle\",\"compatible\":[\"rifle\"],\"suppressed\":true}";

        [Fact]
        public void BayonetFitsOnlyItsOwnGun()
        {
            var ak = Make.Gun("ak47", Ak);
            var m4 = Make.Gun("m4a1", Ak);
            var bay = Make.Attachment("bayonet-6kh2", Bay6);
            Assert.True(AttachmentUtil.CanAttach(ak, bay, out _));
            Assert.False(AttachmentUtil.CanAttach(m4, bay, out string reason));
            Assert.Equal(ArsenalIds.LangAttachErrIncompatible, reason);
        }

        [Fact]
        public void GunWithoutBayonetSlotRefusesIt()
        {
            var scar = Make.Gun("ak47", "{\"category\":\"rifle\",\"attachmentSlots\":[\"optic\",\"muzzle\"]}");
            Assert.False(AttachmentUtil.CanAttach(scar, Make.Attachment("bayonet-6kh2", Bay6), out string reason));
            Assert.Equal(ArsenalIds.LangAttachErrSlot, reason);
        }

        [Fact]
        public void BayonetAndSuppressorExcludeEachOther()
        {
            var bay = Make.Attachment("bayonet-6kh2", Bay6);
            var sup = Make.Attachment("suppressor", Supp);

            var withSupp = Make.Gun("ak47", Ak);
            AttachmentUtil.SetAttachment(withSupp, "muzzle", sup);
            Assert.False(AttachmentUtil.CanAttach(withSupp, bay, out string r1));
            Assert.Equal(ArsenalIds.LangAttachErrConflict, r1);

            var withBay = Make.Gun("ak47", Ak);
            AttachmentUtil.SetAttachment(withBay, "bayonet", bay);
            Assert.False(AttachmentUtil.CanAttach(withBay, sup, out string r2));
            Assert.Equal(ArsenalIds.LangAttachErrConflict, r2);

            // an optic does not care about the bayonet
            var red = Make.Attachment("reddot", "{\"slot\":\"optic\",\"compatible\":[\"rifle\"]}");
            Assert.True(AttachmentUtil.CanAttach(withBay, red, out _));
        }

        [Fact]
        public void CacheKeyHasASegmentForTheBayonet()
        {
            var gun = Make.Gun("ak47", Ak);
            AttachmentUtil.SetAttachment(gun, "bayonet", Make.Attachment("bayonet-6kh2", Bay6));
            Assert.Equal("|||" + "|bayonet-6kh2", AttachmentUtil.CacheKey(gun));
        }

        [Fact]
        public void PropsReadTheBayonetBlock()
        {
            AttachmentProps p = AttachmentProps.FromStack(Make.Attachment("bayonet-6kh2", Bay6));
            Assert.NotNull(p.Bayonet);
            Assert.Equal(4.0f, p.Bayonet.Damage);
            Assert.Equal(2.9f, p.Bayonet.Reach);
            Assert.Equal(0.9f, p.Bayonet.CooldownSec);
            Assert.Equal(new[] { "ak47" }, p.CompatibleGuns);
            Assert.Null(AttachmentProps.FromStack(Make.Attachment("suppressor", Supp)).Bayonet);
        }

        // v06-integration: the one gun-restriction rule (attachment.compatibleGuns), shared by the bayonets and the M203
        [Fact]
        public void FitsGunRules()
        {
            Assert.True(AttachmentProps.FitsGun(null, "anything"));
            Assert.True(AttachmentProps.FitsGun(new string[0], "anything"));
            Assert.True(AttachmentProps.FitsGun(new[] { "ak47" }, "ak47"));
            Assert.True(AttachmentProps.FitsGun(new[] { "M4A1" }, "m4a1"));   // case-insensitive (the M203 rule was)
            Assert.False(AttachmentProps.FitsGun(new[] { "ak47" }, "m4a1"));
            Assert.False(AttachmentProps.FitsGun(new[] { "ak47" }, null));
        }

        [Fact]
        public void ConflictIsSymmetricAndSkipsItsOwnSlot()
        {
            var installed = new[] { new SlotBlock("muzzle", null), new SlotBlock("optic", null) };
            Assert.Equal("muzzle", BayonetRules.Conflict("bayonet", new[] { "muzzle" }, installed));
            Assert.Null(BayonetRules.Conflict("underbarrel", null, installed));
            var withBay = new[] { new SlotBlock("bayonet", new[] { "muzzle" }) };
            Assert.Equal("bayonet", BayonetRules.Conflict("muzzle", null, withBay));
            Assert.Null(BayonetRules.Conflict("bayonet", new[] { "muzzle" }, withBay));   // replacing the bayonet itself
            Assert.Null(BayonetRules.Conflict("muzzle", null, null));
        }

        [Fact]
        public void CooldownIsClampedAndHasLagTolerance()
        {
            Assert.Equal(900, BayonetRules.CooldownMs(0.9f, 1f));
            Assert.Equal(225, BayonetRules.CooldownMs(0.9f, 0f));       // multiplier clamped to 0.25
            Assert.Equal(3600, BayonetRules.CooldownMs(0.9f, 100f));    // ... and to 4
            Assert.Equal(900, BayonetRules.CooldownMs(0.9f, float.NaN));
            Assert.True(BayonetRules.CooldownReady(1000, 1100));        // 100 ms early: inside the 150 ms tolerance
            Assert.False(BayonetRules.CooldownReady(1000, 1200));
        }

        [Fact]
        public void ReachHasSlack()
        {
            Assert.True(BayonetRules.InReach(2.8, 2.8f));
            Assert.True(BayonetRules.InReach(2.8 + BayonetRules.ReachSlack - 0.001, 2.8f));
            Assert.False(BayonetRules.InReach(3.4, 2.8f));
        }

        [Fact]
        public void DamageScalesAndNeverGoesNegative()
        {
            Assert.Equal(4.0f, BayonetRules.Damage(4f, 1f, 1f, false, 2f), 3);          // the player multiplier only applies to players
            Assert.Equal(8.0f, BayonetRules.Damage(4f, 1f, 1f, true, 2f), 3);
            Assert.Equal(6.0f, BayonetRules.Damage(4f, 1.5f, 1f, false, 1f), 3);
            Assert.Equal(4.8f, BayonetRules.Damage(4f, 1f, 1.2f, false, 1f), 3);        // the melee skill stat
            Assert.Equal(0f, BayonetRules.Damage(4f, 0f, 1f, false, 1f));
            Assert.Equal(4f, BayonetRules.Damage(4f, float.NaN, -1f, false, 1f), 3);    // garbage multipliers fall back to 1
        }

        [Fact]
        public void WearAndRemaining()
        {
            Assert.Equal(1, BayonetRules.Wear(1f, 1f));
            Assert.Equal(0, BayonetRules.Wear(1f, 0f));
            Assert.Equal(3, BayonetRules.Wear(1f, 3f));
            Assert.Equal(1, BayonetRules.Wear(0.2f, 1f));                               // any positive wear costs at least one point
            Assert.Equal(449, BayonetRules.Remaining(450, -1, 1));                      // untouched item: current -1 means "full"
            Assert.Equal(0, BayonetRules.Remaining(450, 1, 5));
        }

        [Fact]
        public void ThrustCurveRisesFastAndReturnsToRest()
        {
            Assert.Equal(0f, BayonetRules.ThrustCurve(0f));
            Assert.Equal(0f, BayonetRules.ThrustCurve(1f));
            Assert.Equal(0f, BayonetRules.ThrustCurve(-0.5f));
            Assert.Equal(1f, BayonetRules.ThrustCurve(0.28f), 3);
            Assert.True(BayonetRules.ThrustCurve(0.14f) > 0.7f);                        // fast out
            Assert.True(BayonetRules.ThrustCurve(0.64f) < BayonetRules.ThrustCurve(0.28f));
            for (float t = 0f; t <= 1f; t += 0.05f) Assert.InRange(BayonetRules.ThrustCurve(t), 0f, 1f);
        }
    }
}
