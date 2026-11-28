using System.Collections.Generic;
using ModernArsenal.Config;
using ModernArsenal.Debug;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Restoration;
using ModernArsenal.Shared;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    public class FirearmPropsTests
    {
        [Fact]
        public void CategoryDefaultsApplyWhenJsonOmitsValues()
        {
            FirearmProps p = FirearmProps.FromStack(Make.Gun("t-pistol", "{\"category\":\"pistol\",\"caliber\":\"9mm\"}"));
            Assert.True(p.Valid);
            Assert.Equal("t-pistol", p.GunId);
            Assert.Equal(64f, p.SoundRange);   // v051-loud: was 48
            Assert.True(p.IsPistol);
            Assert.Equal(0.15f, p.AdsTime, 3);
        }

        [Fact]
        public void ShotgunDefaultsToShellByShellReload()
        {
            FirearmProps p = FirearmProps.FromStack(Make.Gun("t-sg", "{\"category\":\"shotgun\"}"));
            Assert.True(p.ReloadsSingly);
            Assert.Equal(0.2f, p.MinDamageMult, 3);
        }

        [Fact]
        public void SoundRangeGrowsWithClass()
        {
            float R(string cat) => FirearmProps.FromStack(Make.Gun("r-" + cat, "{\"category\":\"" + cat + "\"}")).SoundRange;
            Assert.True(R("pistol") < R("smg"));
            Assert.True(R("smg") < R("rifle"));
            Assert.True(R("rifle") < R("sniper"));
            Assert.True(FirearmProps.SuppressedSoundRange < R("pistol"));
            // v051-loud: the "battle" category (Garand, SCAR-H) has no case of its own and gets the rifle range from the field default
            Assert.Equal(R("rifle"), R("battle"));
            Assert.True(R("sniper") <= R("launcher"));
        }

        [Theory]   // v051-loud: which sounds the GunshotVolume option scales
        [InlineData("modernarsenal:sounds/weapon/m4a1-fire", true)]
        [InlineData("modernarsenal:sounds/weapon/marlin39a-fire*", true)]
        [InlineData("modernarsenal:sounds/weapon/suppressed-pistol", true)]
        [InlineData("modernarsenal:sounds/weapon/distant-rifle", true)]
        [InlineData("modernarsenal:sounds/explosive/explosion", true)]
        [InlineData("modernarsenal:sounds/explosive/flashbang", true)]
        [InlineData("modernarsenal:sounds/weapon/reload-rifle", false)]
        [InlineData("modernarsenal:sounds/weapon/magin-rifle", false)]
        [InlineData("modernarsenal:sounds/weapon/firemode", false)]
        [InlineData("modernarsenal:sounds/weapon/casing", false)]
        [InlineData("modernarsenal:sounds/weapon/hitmarker", false)]
        [InlineData("modernarsenal:sounds/explosive/pin", false)]
        [InlineData("modernarsenal:sounds/explosive/rocket-loop", false)]
        [InlineData("modernarsenal:sounds/gore/headshot-burst", false)]
        [InlineData("", false)]
        public void GunshotVolumeScalesShotsAndBlastsOnly(string path, bool blast)
        {
            Assert.Equal(blast, ModernArsenal.Shared.SoundUtil.IsBlast(path));
        }

        [Fact]
        public void ValuesAreClamped()
        {
            FirearmProps p = FirearmProps.FromStack(Make.Gun("t-clamp", "{\"rpm\":-5,\"magSize\":0,\"pellets\":0,\"range\":40,\"falloffStart\":900,\"tacticalReloadMult\":0.01}"));
            Assert.Equal(1f, p.Rpm);
            Assert.Equal(1, p.MagSize);
            Assert.Equal(1, p.Pellets);
            Assert.Equal(40f, p.FalloffStart);   // never beyond range
            Assert.Equal(0.3f, p.TacticalReloadMult, 3);
        }

        [Fact]
        public void LowLaunchSpeedIsTreatedAsLegacyPlaceholder()
        {
            Assert.Equal(32f, FirearmProps.FromStack(Make.Gun("t-l1", "{\"launchSpeed\":2}")).LaunchSpeed);
            Assert.Equal(40f, FirearmProps.FromStack(Make.Gun("t-l2", "{\"launchSpeed\":40}")).LaunchSpeed);
        }

        [Fact]
        public void ModeAtWrapsStaleIndexes()
        {
            FirearmProps p = FirearmProps.FromStack(Make.Gun("t-modes", "{\"fireModes\":[\"semi\",\"burst\",\"auto\"]}"));
            Assert.Equal("semi", p.ModeAt(0));
            Assert.Equal("auto", p.ModeAt(2));
            Assert.Equal("semi", p.ModeAt(3));
            Assert.Equal("auto", p.ModeAt(-1));
        }

        [Fact]
        public void TacticalReloadIsShorterOnlyForMagazineGuns()
        {
            FirearmProps mag = FirearmProps.FromStack(Make.Gun("t-mag", "{\"category\":\"rifle\",\"magSize\":30}"));
            Assert.Equal(2f, mag.MagReloadSeconds(2f, 0));
            Assert.Equal(1.6f, mag.MagReloadSeconds(2f, 5), 3);
            FirearmProps sg = FirearmProps.FromStack(Make.Gun("t-shell", "{\"category\":\"shotgun\",\"magSize\":6}"));
            Assert.Equal(2f, sg.MagReloadSeconds(2f, 3));
        }

        [Fact]
        public void NotAGunYieldsInvalidDefaults()
        {
            var item = Make.ItemOf("ammo-9mm", "{}");
            Assert.False(FirearmProps.FromCollectible(item).Valid);
            Assert.False(FirearmProps.FromCollectible(null).Valid);
        }
    }

    public class FirearmStatsTests
    {
        private static readonly IWorldAccessor World = NullProxy.Create<IWorldAccessor>();

        [Fact]
        public void BaseValuesPassThroughWithDefaultConfig()
        {
            ItemStack gun = Make.Gun("s-base", "{\"category\":\"rifle\",\"damage\":10,\"rpm\":600,\"magSize\":30,\"range\":100,\"falloffStart\":50}");
            FirearmStats s = FirearmStats.Compute(gun, null);
            Assert.Equal(10f, s.Damage, 3);
            Assert.Equal(30, s.MagSize);
            Assert.False(s.Suppressed);
            Assert.Equal(0.1f, s.SecondsPerRound, 3);
        }

        [Fact]
        public void AttachmentsScaleStats()
        {
            ItemStack gun = Make.Gun("s-att", "{\"category\":\"rifle\",\"damage\":10,\"magSize\":30,\"noiseRadius\":56,\"adsZoom\":1.3,\"attachmentSlots\":[\"muzzle\",\"magazine\",\"optic\"]}");
            ItemStack sup = Make.Attachment("sup", "{\"slot\":\"muzzle\",\"compatible\":[\"rifle\"],\"suppressed\":true,\"noiseMult\":0.25,\"damageMult\":0.9}");
            ItemStack mag = Make.Attachment("extmag", "{\"slot\":\"magazine\",\"compatible\":[\"rifle\"],\"magMult\":1.5}");
            ItemStack scope = Make.Attachment("scope", "{\"slot\":\"optic\",\"compatible\":[\"rifle\"],\"adsZoom\":4,\"scopeOverlay\":true}");
            Assert.True(AttachmentUtil.CanAttach(gun, sup, out _));
            AttachmentUtil.SetAttachment(gun, "muzzle", sup);
            AttachmentUtil.SetAttachment(gun, "magazine", mag);
            AttachmentUtil.SetAttachment(gun, "optic", scope);
            FirearmStats s = FirearmStats.Compute(gun, World);
            Assert.True(s.Suppressed);
            Assert.Equal(14f, s.NoiseRadius, 3);
            Assert.Equal(9f, s.Damage, 3);
            Assert.Equal(45, s.MagSize);
            Assert.Equal(4f, s.AdsZoom, 3);
            Assert.True(s.ScopeOverlay);
        }

        [Fact]
        public void IntegralScopeKeepsOwnZoom()
        {
            ItemStack gun = Make.Gun("s-int", "{\"category\":\"rifle\",\"adsZoom\":2,\"integralScope\":true}");
            FirearmStats s = FirearmStats.Compute(gun, World);
            Assert.Equal(2f, s.AdsZoom, 3);
        }

        [Fact]
        public void RangeAndFalloffStayConsistent()
        {
            ItemStack gun = Make.Gun("s-range", "{\"range\":30,\"falloffStart\":30}");
            FirearmStats s = FirearmStats.Compute(gun, null);
            Assert.True(s.FalloffStart <= s.Range);
            Assert.True(s.Rpm >= 1f);
        }

        [Fact]
        public void ProjectileGunsUseTierThree()
        {
            ItemStack gun = Make.Gun("s-rocket", "{\"category\":\"launcher\",\"projectile\":\"modernarsenal:rocket\"}");
            Assert.Equal(3, FirearmStats.Compute(gun, World).DamageTier);
        }
    }

    public class FalloffTests
    {
        [Theory]
        [InlineData(0, 1f)]
        [InlineData(50, 1f)]
        [InlineData(75, 0.75f)]
        [InlineData(100, 0.5f)]
        [InlineData(500, 0.5f)]
        public void LinearBetweenStartAndRange(double dist, float expected)
            => Assert.Equal(expected, ShotTracer.Falloff(dist, 50f, 100f, 0.5f), 3);

        [Fact]
        public void NoFalloffWhenRangeIsNotBeyondStart()
            => Assert.Equal(1f, ShotTracer.Falloff(500, 100f, 100f, 0.2f));
    }

    public class JamFormulaTests
    {
        private static readonly FirearmProps Props = new FirearmProps { Reliability = 1f };

        private static ItemStack GunWithDurability(int max, int remaining)
        {
            ItemStack g = Make.Gun("j-" + max + "-" + remaining, "{}", max);
            g.Attributes.SetInt("durability", remaining);
            return g;
        }

        [Fact]
        public void PristineGunJamsAtBaseRate()
            => Assert.Equal(0.002f, GunStackUtil.JamChance(GunWithDurability(100, 100), Props), 5);

        [Fact]
        public void WearRaisesChanceQuadratically()
        {
            float half = GunStackUtil.JamChance(GunWithDurability(100, 50), Props);
            Assert.Equal(0.002f + 0.06f * 0.25f, half, 5);
            float empty = GunStackUtil.JamChance(GunWithDurability(100, 0), Props);
            Assert.Equal(0.062f, empty, 5);
        }

        [Fact]
        public void LowReliabilityJamsMoreAndIsFloored()
        {
            ItemStack g = GunWithDurability(100, 100);
            Assert.Equal(0.004f, GunStackUtil.JamChance(g, new FirearmProps { Reliability = 0.5f }), 5);
            Assert.Equal(0.04f, GunStackUtil.JamChance(g, new FirearmProps { Reliability = 0.01f }), 5);   // floor 0.05
        }

        [Fact]
        public void RestoredGunsGetTheWornBonus()
        {
            ItemStack g = GunWithDurability(100, 100);
            g.Attributes.SetBool(ArsenalAttr.Worn, true);
            Assert.Equal(0.002f + GunStackUtil.WornJamBonus, GunStackUtil.JamChance(g, Props), 5);
        }

        [Fact]
        public void NoDurabilityMeansNoWear()
            => Assert.Equal(0.002f, GunStackUtil.JamChance(Make.Gun("j-nodur", "{}"), Props), 5);
    }

    public class ArsenalConfigTests
    {
        [Fact]
        public void SanitizeNormalisesGunOverrides()
        {
            var cfg = new ArsenalConfig();
            cfg.GunOverrides = new Dictionary<string, Dictionary<string, float>>
            {
                ["gun-M4A1"] = new Dictionary<string, float> { ["Damage"] = 7f },
                ["bad"] = null,
            };
            cfg.Sanitize();
            Assert.True(cfg.TryGetOverride("m4a1", "damage", out float v));
            Assert.Equal(7f, v);
            Assert.True(cfg.TryGetOverride("M4A1", "DAMAGE", out _));
            Assert.False(cfg.TryGetOverride("bad", "damage", out _));
            Assert.False(cfg.TryGetOverride("m4a1", "rpm", out _));
        }

        [Fact]
        public void SanitizeFixesNullsAndClampsLootMult()
        {
            var cfg = new ArsenalConfig { DisabledGuns = null, GunOverrides = null, Gore = null, RustedGunLootMult = float.NaN };
            cfg.Sanitize();
            Assert.NotNull(cfg.DisabledGuns);
            Assert.NotNull(cfg.GunOverrides);
            Assert.NotNull(cfg.Gore);
            Assert.Equal(1f, cfg.RustedGunLootMult);   // v06r-config: NaN is invalid, the default (1) is used
            cfg.RustedGunLootMult = 99f; cfg.Sanitize();
            Assert.Equal(20f, cfg.RustedGunLootMult);
            cfg.RustedGunLootMult = -3f; cfg.Sanitize();
            Assert.Equal(1f, cfg.RustedGunLootMult);   // negative is invalid too (0 is the way to switch the loot off)
        }

        [Theory]
        [InlineData("barrett", true)]
        [InlineData("BARRETT", true)]
        [InlineData("m4a1", false)]
        public void IsGunDisabledIsCaseInsensitiveAndConfigPrefixIsIgnored(string id, bool expected)
        {
            var cfg = new ArsenalConfig { DisabledGuns = new List<string> { "  Gun-Barrett ", "", null } };
            Assert.Equal(expected, cfg.IsGunDisabled(id));
        }

        [Fact]
        public void LegacyEnableTestMenuConverts()
        {
            var on = JsonConvert.DeserializeObject<ArsenalConfig>("{\"EnableTestMenu\":true}").Sanitize();
            Assert.Equal("Always", on.TestMenuMode);   // legacy true = the old default, migrated to the 0.500 default
            Assert.Null(on.EnableTestMenu);
            var off = JsonConvert.DeserializeObject<ArsenalConfig>("{\"EnableTestMenu\":false}").Sanitize();
            Assert.Equal("Off", off.TestMenuMode);
        }

        [Theory]
        [InlineData("always", "Always")]
        [InlineData(" OFF ", "Off")]
        [InlineData("true", "Creative")]
        [InlineData("false", "Off")]
        [InlineData("nonsense", "Off")]   // v06r-config (UI-1): unknown means Off (fail closed)
        [InlineData(null, "Off")]
        [InlineData("creative", "Creative")]
        public void TestMenuModeNormalises(string input, string expected)
            => Assert.Equal(expected, TestMenuGate.Normalize(input));

        [Fact]
        public void TestMenuDefaultsOnAndMigratesOldDefault()
        {
            Assert.Equal("Always", new ArsenalConfig().Sanitize().TestMenuMode);
            Assert.Equal("Always", JsonConvert.DeserializeObject<ArsenalConfig>("{\"ConfigVersion\":1,\"TestMenuMode\":\"Creative\"}").Sanitize().TestMenuMode);
            Assert.Equal("Off", JsonConvert.DeserializeObject<ArsenalConfig>("{\"ConfigVersion\":1,\"TestMenuMode\":\"Off\"}").Sanitize().TestMenuMode);
            Assert.Equal("Creative", JsonConvert.DeserializeObject<ArsenalConfig>("{\"ConfigVersion\":2,\"TestMenuMode\":\"Creative\"}").Sanitize().TestMenuMode);
        }

        [Fact]
        public void GoreServerConfigClamps()
        {
            var g = new GoreServerConfig { MaxGoreLevel = 9, MaxGibs = -4, SeverChanceMult = float.NaN, DecalLifetime = 0f, FxBroadcastRange = 1000f }.Sanitize();
            Assert.Equal(2, g.MaxGoreLevel);
            Assert.Equal(0, g.MaxGibs);
            Assert.Equal(1f, g.SeverChanceMult);
            Assert.Equal(1f, g.DecalLifetime);
            Assert.Equal(256f, g.FxBroadcastRange);
        }
    }

    public class ClientConfigTests
    {
        [Fact]
        public void ClampBoundsEveryRange()
        {
            var c = new ArsenalClientConfig
            {
                AdsSensitivityMult = 99f, AdsZoomStrength = -1f, WeaponVolume = 5f, GunshotVolume = -2f, HudCorner = 9, HudScale = 0.1f,
                ViewModelFov = 10f, GoreLevel = 7, GoreLodDistance = 1f, FlashMaxOpacity = 0f, MaxDecalsClient = 99999,
            };
            c.Clamp();
            Assert.Equal(3f, c.AdsSensitivityMult);
            Assert.Equal(0f, c.AdsZoomStrength);
            Assert.Equal(1f, c.WeaponVolume);
            Assert.Equal(0f, c.GunshotVolume);   // v051-loud
            Assert.Equal(3, c.HudCorner);
            Assert.Equal(0.6f, c.HudScale, 3);
            Assert.Equal(0f, c.ViewModelFov);   // v06r-config (UI-6): 1..29 means default, like the 0..90 controls show
            Assert.Equal(2, c.GoreLevel);
            Assert.Equal(8f, c.GoreLodDistance);
            Assert.Equal(0.05f, c.FlashMaxOpacity, 3);
            Assert.Equal(2000, c.MaxDecalsClient);
        }

        [Fact]
        public void ViewModelFovZeroMeansDefault()
        {
            var c = new ArsenalClientConfig { ViewModelFov = -5f };
            c.Clamp();
            Assert.Equal(0f, c.ViewModelFov);
        }

        [Fact]
        public void KeysAreFoundCaseInsensitively()
        {
            Assert.NotNull(ArsenalClientConfig.FindKey("goreLEVEL"));
            Assert.Null(ArsenalClientConfig.FindKey("NoSuchOption"));
        }
    }

    public class AmmoTests
    {
        [Theory]
        [InlineData("AP", "ap")]
        [InlineData("hp", "hp")]
        [InlineData("", "fmj")]
        [InlineData(null, "fmj")]
        [InlineData("tracer", "fmj")]
        public void NormalizeFallsBackToFmj(string input, string expected)
            => Assert.Equal(expected, AmmoTypes.Normalize(input));

        [Fact]
        public void OrderIndexFollowsCanonicalOrder()
        {
            Assert.Equal(0, AmmoTypes.OrderIndex("fmj"));
            Assert.True(AmmoTypes.OrderIndex("ap") < AmmoTypes.OrderIndex("hp"));
            Assert.True(AmmoTypes.OrderIndex("inc") < AmmoTypes.OrderIndex("slug"));
            Assert.Equal(0, AmmoTypes.OrderIndex("bogus"));
        }

        [Fact]
        public void AmmoPropsReadTheItemAttributes()
        {
            var item = Make.ItemOf("ammo-556-ap", "{\"ammo\":{\"caliber\":\"556\",\"type\":\"ap\",\"tag\":\"AP\",\"tier\":4,\"damageMult\":0.9,\"armouredMult\":1.4,\"rangeMult\":1.1,\"penetrates\":true,\"incendiary\":false}}");
            AmmoProps p = AmmoProps.FromItem(item, "556", "ap");
            Assert.Equal(4, p.Tier);
            Assert.Equal("AP", p.Tag);
            Assert.Equal(0.9f, p.DamageMult, 3);
            Assert.Equal(1.4f, p.ArmouredMult, 3);
        }

        [Fact]
        public void AmmoPropsDefaultsWhenAttributesMissing()
        {
            AmmoProps p = AmmoProps.FromItem(Make.ItemOf("ammo-x", "{}"), "x", "hp");
            Assert.Equal(3, p.Tier);
            Assert.Equal("HP", p.Tag);
            Assert.Equal(1f, p.DamageMult);
        }

        [Fact]
        public void CaliberAndTypeOfStack()
        {
            var st = new ItemStack(Make.ItemOf("ammo-9mm-hp", "{\"ammo\":{\"caliber\":\"9mm\",\"type\":\"hp\"}}"));
            Assert.Equal("9mm", AmmoUtil.CaliberOf(st));
            Assert.Equal("hp", AmmoUtil.TypeOf(st));
            Assert.Null(AmmoUtil.CaliberOf(new ItemStack(Make.ItemOf("x", "{}"))));
        }
    }

    public class AttachmentRuleTests
    {
        private static ItemStack Rifle(string slots = "[\"optic\",\"muzzle\"]", string id = "a-rifle")
            => Make.Gun(id, "{\"category\":\"rifle\",\"attachmentSlots\":" + slots + "}");

        [Fact]
        public void FittingAttachmentIsAccepted()
        {
            var att = Make.Attachment("sup1", "{\"slot\":\"muzzle\",\"compatible\":[\"rifle\",\"pistol\"]}");
            Assert.True(AttachmentUtil.CanAttach(Rifle(), att, out string reason));
            Assert.Null(reason);
        }

        [Fact]
        public void WrongCategoryIsIncompatible()
        {
            var att = Make.Attachment("sup2", "{\"slot\":\"muzzle\",\"compatible\":[\"pistol\"]}");
            Assert.False(AttachmentUtil.CanAttach(Rifle(), att, out string reason));
            Assert.Equal(ArsenalIds.LangAttachErrIncompatible, reason);
        }

        [Fact]
        public void MissingSlotIsRejected()
        {
            var att = Make.Attachment("grip", "{\"slot\":\"underbarrel\",\"compatible\":[\"rifle\"]}");
            Assert.False(AttachmentUtil.CanAttach(Rifle(), att, out string reason));
            Assert.Equal(ArsenalIds.LangAttachErrSlot, reason);
        }

        [Fact]
        public void IntegralScopeBlocksOptics()
        {
            var gun = Make.Gun("a-integral", "{\"category\":\"rifle\",\"attachmentSlots\":[\"optic\"],\"integralScope\":true}");
            var att = Make.Attachment("red", "{\"slot\":\"optic\",\"compatible\":[\"rifle\"]}");
            Assert.False(AttachmentUtil.CanAttach(gun, att, out string reason));
            Assert.Equal(ArsenalIds.LangAttachErrSlot, reason);
        }

        [Fact]
        public void OccupiedSlotIsRejectedUntilRemoved()
        {
            var gun = Rifle();
            var att = Make.Attachment("sup3", "{\"slot\":\"muzzle\",\"compatible\":[\"rifle\"]}");
            AttachmentUtil.SetAttachment(gun, "muzzle", att);
            Assert.False(AttachmentUtil.CanAttach(gun, att, out string reason));
            Assert.Equal(ArsenalIds.LangAttachErrOccupied, reason);
            AttachmentUtil.SetAttachment(gun, "muzzle", null);
            Assert.False(AttachmentUtil.HasAnyAttachment(gun));
            Assert.True(AttachmentUtil.CanAttach(gun, att, out _));
        }

        [Fact]
        public void NonAttachmentIsIncompatible()
        {
            var junk = new ItemStack(Make.ItemOf("junk", "{}"));
            Assert.False(AttachmentUtil.CanAttach(Rifle(), junk, out string reason));
            Assert.Equal(ArsenalIds.LangAttachErrIncompatible, reason);
        }

        [Fact]
        public void CacheKeyFollowsSlotOrder()
        {
            var gun = Rifle("[\"optic\",\"muzzle\",\"underbarrel\"]", "a-rifle3");
            AttachmentUtil.SetAttachment(gun, "underbarrel", Make.Attachment("foregrip", "{\"slot\":\"underbarrel\"}"));
            AttachmentUtil.SetAttachment(gun, "optic", Make.Attachment("acog", "{\"slot\":\"optic\"}"));
            Assert.Equal("acog|||foregrip", AttachmentUtil.CacheKey(gun));
            Assert.Equal("", AttachmentUtil.CacheKey(Rifle()));
        }
    }

    public class RestoreRulesTests
    {
        [Fact]
        public void MechanismTiersAreChecked()
        {
            var steelOnly = new RustedProps { MechTiers = new[] { "steel" } };
            var ironPart = new ItemStack(Make.ItemOf("gunpart-mechanism-iron", "{}"));
            var steelPart = new ItemStack(Make.ItemOf("gunpart-mechanism-steel", "{}"));
            var rustPart = new ItemStack(Make.ItemOf("rustedpart-mechanism", "{}"));
            Assert.False(RestoreRules.MechanismOk(ironPart, steelOnly));
            Assert.True(RestoreRules.MechanismOk(steelPart, steelOnly));
            Assert.False(RestoreRules.MechanismOk(rustPart, steelOnly));   // a rusted mechanism counts as iron
            Assert.True(RestoreRules.MechanismOk(rustPart, new RustedProps()));
        }

        [Fact]
        public void BarrelKindMustMatch()
        {
            var p = new RustedProps { Barrel = "barrellong", BarrelTiers = new[] { "iron", "steel" } };
            Assert.True(RestoreRules.BarrelOk(new ItemStack(Make.ItemOf("gunpart-barrellong-steel", "{}")), p));
            Assert.False(RestoreRules.BarrelOk(new ItemStack(Make.ItemOf("gunpart-barrelshort-steel", "{}")), p));
            Assert.True(RestoreRules.BarrelOk(new ItemStack(Make.ItemOf("rustedpart-barrel", "{}")), p));
            var tube = new RustedProps { Barrel = "launchtube" };
            Assert.False(RestoreRules.BarrelOk(new ItemStack(Make.ItemOf("rustedpart-barrel", "{}")), tube));
        }

        [Fact]
        public void FitsKindRejectsForeignItems()
        {
            Assert.False(RestoreRules.FitsKind(null, PartKind.Fat));
            Assert.False(RestoreRules.FitsKind(new ItemStack(Make.ItemOf("fat", "{}")), PartKind.Fat));   // modernarsenal:fat is not game:fat
            Assert.False(RestoreRules.FitsKind(new ItemStack(Make.ItemOf("gunpart-barrellong-iron", "{}")), PartKind.Mechanism));
        }

        [Fact]
        public void ValidateRejectsNonRustedGun()
            => Assert.Equal("bench-err-restore-no-gun", RestoreRules.Validate(new ItemStack(Make.ItemOf("gun-x", "{}")), null, null, null, null));
    }

    public class GoreTableTests
    {
        private static GoreMaterialTable Table()
        {
            var t = new GoreMaterialTable();
            t.Materials["blood"] = new GoreMaterial { Code = "blood" };
            t.Materials["ichor"] = new GoreMaterial { Code = "ichor" };
            t.Rules.Add(new GoreEntityRule { Match = "game:drifter-*", Material = "ichor" });
            t.Rules.Add(new GoreEntityRule { Match = "game:*", Material = "blood" });
            t.Rules.Add(new GoreEntityRule { Match = "game:chicken-*", Ignore = true });
            return t;
        }

        [Fact]
        public void FirstMatchingRuleWins()
        {
            var t = Table();
            Assert.Equal("ichor", t.RuleFor(new AssetLocation("game:drifter-normal")).Material);
            Assert.Equal("blood", t.RuleFor(new AssetLocation("game:wolf-male")).Material);
            Assert.Equal("blood", t.RuleFor(new AssetLocation("game:chicken-hen")).Material);   // "game:*" is listed before the chicken rule
        }

        [Fact]
        public void UnmatchedEntityHasNoRuleAndRepeatLookupsAreStable()
        {
            var t = Table();
            Assert.Null(t.RuleFor(new AssetLocation("other:thing")));
            Assert.Null(t.RuleFor(new AssetLocation("other:thing")));
            Assert.Null(t.RuleFor(null));
            Assert.Same(t.Get("blood"), t.Get("blood"));
            Assert.Null(t.Get("nope"));
        }

        [Fact]
        public void CaliberLookupOrderTypeThenCaliberThenNeutral()
        {
            var t = new CaliberProfileTable();
            t.Profiles["12ga"] = new CaliberProfile { Code = "12ga", SprayScale = 1f };
            t.Profiles["12ga-slug"] = new CaliberProfile { Code = "12ga-slug", SprayScale = 2f };
            t.Profiles["556"] = new CaliberProfile { Code = "556" };
            Assert.Equal("12ga-slug", t.For("12ga", "slug").Code);
            Assert.Equal("12ga", t.For("12ga", "buck").Code);
            Assert.Equal("12ga", t.For("12ga", null).Code);
            Assert.Equal("556", t.For("556", "ap").Code);
            Assert.Same(CaliberProfileTable.Neutral, t.For("unknown", "fmj"));
            Assert.Same(CaliberProfileTable.Neutral, t.For(null, null));
        }

        [Fact]
        public void CaliberLookupIsCaseInsensitive()
        {
            var t = new CaliberProfileTable();
            t.Profiles["9MM"] = new CaliberProfile { Code = "9MM" };
            Assert.Equal("9MM", t.For("9mm", null).Code);
        }
    }

    public class ArmsConfigTests
    {
        [Fact]
        public void CategoryArmScaleFallsBackToHandScale()
        {
            var c = new ModernArsenal.Firearms.Client.ViewModel.VmArmsConfig();
            c.Parse(Newtonsoft.Json.Linq.JObject.Parse("{\"categories\":{\"pistol\":{\"handScale\":0.85,\"armScale\":0.7},\"smg\":{\"handScale\":0.9}}}"), (k, m) => { });
            Assert.Equal(0.85f, c.ForCategory("pistol").HandScale, 3);
            Assert.Equal(0.7f, c.ForCategory("pistol").ArmGirth, 3);
            Assert.Equal(0.9f, c.ForCategory("smg").ArmGirth, 3);
            Assert.Equal(1f, c.ForCategory("rifle").ArmGirth, 3);
        }
    }
}

namespace ModernArsenal.Tests
{
    public class GivePlacementTests
    {
        [Theory]
        [InlineData("gunpart-grip")] [InlineData("gunpart-barrelheavy-steel")] [InlineData("rustedpart-barrel")] [InlineData("rustedgun-ak47")]
        [InlineData("casing-9mm")] [InlineData("hull-12ga")] [InlineData("primer")] [InlineData("primer-largerifle")] [InlineData("primer-50bmg")] [InlineData("bulletmould")] [InlineData("gunrack-north")]
        public void PartsAndMiscItemsAreGiveableAndGoToTheBackpack(string path)
        {
            Assert.True(TestCatalog.IsGiveable(new Vintagestory.API.Common.AssetLocation("modernarsenal", path)));
            Assert.False(GivePlacement.PrefersHotbar(false, path));
        }

        [Fact]
        public void UnknownCodesAreStillRejected()
        {
            Assert.False(TestCatalog.IsGiveable(new Vintagestory.API.Common.AssetLocation("modernarsenal", "targetdummy")));
            Assert.False(TestCatalog.IsGiveable(new Vintagestory.API.Common.AssetLocation("game", "gunpart-grip")));
            Assert.True(TestCatalog.IsGiveable(new Vintagestory.API.Common.AssetLocation("game", "blastingpowder")));
            Assert.True(TestCatalog.IsGiveable(new Vintagestory.API.Common.AssetLocation("game", "metalbit-lead")));
            Assert.False(TestCatalog.IsGiveable(new Vintagestory.API.Common.AssetLocation("game", "metalbit-gold")));
        }

        [Fact]
        public void GunsAndGrenadesPreferHotbar()
        {
            Assert.True(GivePlacement.PrefersHotbar(true, "gun-ak"));
            Assert.True(GivePlacement.PrefersHotbar(false, "grenade-frag"));
        }

        [Fact]
        public void AmmoAttachmentsAndBlocksPreferBackpack()
        {
            Assert.False(GivePlacement.PrefersHotbar(false, "ammo-9mm"));
            Assert.False(GivePlacement.PrefersHotbar(false, "gunkit"));
            Assert.False(GivePlacement.PrefersHotbar(false, null));
        }

        [Fact]
        public void OrderFallsBackToTheOtherArea()
        {
            Assert.Equal(new[] { GivePlacement.Area.Hotbar, GivePlacement.Area.Backpack }, GivePlacement.Order(true));
            Assert.Equal(new[] { GivePlacement.Area.Backpack, GivePlacement.Area.Hotbar }, GivePlacement.Order(false));
        }
    }
}
