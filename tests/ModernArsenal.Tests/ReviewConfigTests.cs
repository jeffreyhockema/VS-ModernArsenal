using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Admin;
using ModernArsenal.Bridge;
using ModernArsenal.Config;
using ModernArsenal.Debug;
using ModernArsenal.Debug.Client;
using ModernArsenal.Onboarding;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>review-2026-12: config / admin / debug fixes of the code review (disabled recipes on both sides, migrations, sound test, bridge self-test field).</summary>
    [Collection("ConfigWarnSink")]
    public class ReviewConfigTests
    {
        private static readonly object Gate = new object();

        private static List<string> Capture(Action act)
        {
            var log = new List<string>();
            lock (Gate)
            {
                Action<string> old = ConfigSanity.Warn;
                int tid = Environment.CurrentManagedThreadId;
                ConfigSanity.Warn = m => { if (Environment.CurrentManagedThreadId == tid) { lock (log) log.Add(m); } else old?.Invoke(m); };
                try { act(); } finally { ConfigSanity.Warn = old; }
            }
            return log;
        }

        private static ArsenalConfig LoadS(string json) => JsonConvert.DeserializeObject<ArsenalConfig>(json).Sanitize();

        // ---------------------------------------------------------------- disabled recipes

        private static GridRecipe Recipe(string output, bool enabled = true, bool show = true)
            => new GridRecipe { Output = new CraftingRecipeIngredient { Code = new AssetLocation(output) }, Enabled = enabled, ShowInCreatedBy = show };

        [Theory]
        [InlineData("modernarsenal:gun-barrett", true)]
        [InlineData("modernarsenal:gun-m4a1", false)]
        [InlineData("modernarsenal:ammo-556-ap", true)]    // special round while ammo types are off
        [InlineData("modernarsenal:ammo-556", false)]      // the standard round stays
        [InlineData("game:gun-barrett", false)]            // another domain is never ours
        [InlineData("modernarsenal:attachment-scope", false)]
        public void TheConfigSelectsTheRecipesToDisable(string output, bool disabled)
        {
            var cfg = new ArsenalConfig { DisabledGuns = new List<string> { "Barrett" }, EnableAmmoTypes = false };
            Assert.Equal(disabled, ArsenalConfig.DisablesRecipeFor(cfg, new AssetLocation(output)));
            Assert.False(ArsenalConfig.DisablesRecipeFor(cfg, null));
            Assert.False(ArsenalConfig.DisablesRecipeFor(new ArsenalConfig(), new AssetLocation("modernarsenal:ammo-556-ap")));   // ammo types on
        }

        [Fact]
        public void DisablingHidesInTheHandbookAndReEnablingRestoresOnlyOurOwn()
        {
            GridRecipe barrett = Recipe("modernarsenal:gun-barrett");
            GridRecipe m4 = Recipe("modernarsenal:gun-m4a1");
            GridRecipe patched = Recipe("modernarsenal:gun-mp5", enabled: false);   // "enabled": false from another mod or a patch
            GridRecipe hiddenAp = Recipe("modernarsenal:ammo-556-ap", show: false);
            var all = new List<GridRecipe> { barrett, m4, patched, hiddenAp, null };
            var ours = new Dictionary<GridRecipe, bool>(ReferenceEqualityComparer.Instance);

            var cfg = new ArsenalConfig { DisabledGuns = new List<string> { "barrett", "mp5" }, EnableAmmoTypes = false };
            ArsenalConfig.ApplyDisabledRecipes(all, cfg, ours, hideInHandbook: true);
            Assert.False(barrett.Enabled); Assert.False(barrett.ShowInCreatedBy);
            Assert.True(m4.Enabled); Assert.True(m4.ShowInCreatedBy);
            Assert.False(patched.Enabled);
            Assert.False(hiddenAp.Enabled);
            Assert.Equal(2, ours.Count);   // the patched recipe was not ours to disable

            ArsenalConfig.ApplyDisabledRecipes(all, cfg, ours, hideInHandbook: true);   // a second packet changes nothing
            Assert.Equal(2, ours.Count);

            ArsenalConfig.ApplyDisabledRecipes(all, new ArsenalConfig(), ours, hideInHandbook: true);   // everything allowed again
            Assert.True(barrett.Enabled); Assert.True(barrett.ShowInCreatedBy);
            Assert.True(hiddenAp.Enabled); Assert.False(hiddenAp.ShowInCreatedBy);   // its own value comes back
            Assert.False(patched.Enabled);   // the other mod's choice stays
            Assert.Empty(ours);
        }

        [Fact]
        public void TheServerPassLeavesTheHandbookFlag()
        {
            GridRecipe barrett = Recipe("modernarsenal:gun-barrett");
            var ours = new Dictionary<GridRecipe, bool>(ReferenceEqualityComparer.Instance);
            ArsenalConfig.ApplyDisabledRecipes(new[] { barrett }, new ArsenalConfig { DisabledGuns = new List<string> { "gun-barrett" } }, ours, hideInHandbook: false);
            Assert.False(barrett.Enabled);
            Assert.True(barrett.ShowInCreatedBy);
        }

        // ---------------------------------------------------------------- migrations

        [Fact]
        public void AHandWrittenFileWithoutVersionKeepsItsValues()
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = LoadS("{\"TestMenuMode\":\"Creative\",\"ExplosionBlockDamage\":\"all\",\"BossDamageMult\":0.5}"));
            Assert.Equal("Creative", c.TestMenuMode);
            Assert.Equal("all", c.ExplosionBlockDamage);
            Assert.Equal(0.5f, c.BossDamageMult);
            Assert.Equal(ArsenalConfig.CurrentConfigVersion, c.ConfigVersion);
            Assert.Empty(log);
        }

        [Fact]
        public void AFileFromBeforeVersionsIsStillMigratedAndEveryChangeIsLogged()
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = LoadS("{\"ExplosionsDestroyBlocks\":true,\"TestMenuMode\":\"Creative\",\"BossDamageMult\":0.5}"));
            Assert.Equal("all", c.ExplosionBlockDamage);
            Assert.Equal("Always", c.TestMenuMode);
            Assert.Equal(0.17f, c.BossDamageMult);
            Assert.Equal(ArsenalConfig.CurrentConfigVersion, c.ConfigVersion);
            Assert.Single(log, m => m.Contains("ExplosionBlockDamage \"material\" is now \"all\""));
            Assert.Single(log, m => m.Contains("TestMenuMode \"Creative\" is now \"Always\""));
            Assert.Single(log, m => m.Contains("BossDamageMult"));
            Assert.Empty(Capture(() => c.Sanitize()));   // migrated once: a second pass is silent
        }

        [Fact]
        public void AnUnchangedMigrationValueIsNotLogged()
        {
            var log = Capture(() => LoadS("{\"ExplosionsDestroyBlocks\":false}"));
            Assert.DoesNotContain(log, m => m.Contains("ExplosionBlockDamage"));
        }

        [Fact]
        public void TheOldDefaultKitMoveIsLogged()
        {
            const string old = "[{\"Code\":\"modernarsenal:gun-marlin39a\",\"Quantity\":1,\"Loaded\":19,\"Durability\":0.5},{\"Code\":\"modernarsenal:ammo-22lr\",\"Quantity\":100}]";
            var log = Capture(() => LoadS("{\"ConfigVersion\":2,\"StartingKitItems\":" + old + "}"));
            Assert.Single(log, m => m.Contains("StartingKitItems"));
        }

        [Theory]
        [InlineData("ExplosionMaxBlocks", 0f, 2000f)]
        [InlineData("RustedGunLootMult", 0f, 20f)]
        [InlineData("HitForgiveness", 0f, ArsenalConfig.MaxHitForgiveness)]
        [InlineData("EnclosedNoiseMult", 1f, 4f)]
        [InlineData("DistantRangeMult", 1f, 4f)]
        [InlineData("CasingRecoveryChance", 0f, 1f)]
        [InlineData("CrouchSpreadMult", Shared.CrouchAim.MinMult, Shared.CrouchAim.MaxMult)]
        [InlineData("BossDamageMult", 0f, 10f)]
        public void TheSchemaAloneSanitisesTheKeysThatLostTheirSecondClamp(string key, float min, float max)
        {
            ConfigOption o = ConfigSchema.Find(key);
            Assert.NotNull(o);
            Assert.False(o.Own);
            Assert.Equal(min, o.Min);
            Assert.Equal(max, o.Max);
            bool isInt = key == "ExplosionMaxBlocks";
            ArsenalConfig c = null;
            Capture(() => c = LoadS("{\"ConfigVersion\":3,\"" + key + "\":" + (isInt ? "99999" : "1e9") + "}"));
            Assert.Equal(max, Convert.ToSingle(ConfigSchema.ValueOf(c, key)));
            Capture(() => c = LoadS("{\"ConfigVersion\":3,\"" + key + "\":" + (isInt ? "-5" : "\"NaN\"") + "}"));
            Assert.Equal(isInt ? 0f : Convert.ToSingle(ConfigSchema.DefaultOf(key)), Convert.ToSingle(ConfigSchema.ValueOf(c, key)));
        }

        // ---------------------------------------------------------------- admin

        [Theory]
        [InlineData("EraLimit", true)]
        [InlineData("eralimit", true)]
        [InlineData("SimpleAmmo", true)]
        [InlineData("GlobalDamageMult", false)]
        [InlineData("DisabledGuns", false)]
        public void EraAndSimpleAmmoSayTheyNeedARestart(string key, bool restart) => Assert.Equal(restart, AdminCommands.TakesEffectOnRestart(key));

        // ---------------------------------------------------------------- sound test

        [Fact]
        public void OnlyTheVeryStackWrittenCountsAsTheSoundTests()
        {
            var item = new Item { Code = new AssetLocation("modernarsenal:gun-m4a1") };
            var written = new ItemStack(item);
            var sameCode = new ItemStack(item);
            var prev = new List<(int slot, ItemStack stack)> { (0, written) };
            Assert.True(TestMenuServer.SoundTestWrote(prev, 0, written));
            Assert.False(TestMenuServer.SoundTestWrote(prev, 0, sameCode));   // the player's own gun of the same code
            Assert.False(TestMenuServer.SoundTestWrote(prev, 1, written));    // moved to another slot: not where we wrote it
            Assert.False(TestMenuServer.SoundTestWrote(null, 0, written));
            Assert.False(TestMenuServer.SoundTestWrote(prev, 0, null));
        }

        [Fact]
        public void TheFiveSessionKeysAreTheSoundTestSessionKeys()
        {
            string[] session = { SoundTestClient.HkVolUp, SoundTestClient.HkVolDown, SoundTestClient.HkNextSound, SoundTestClient.HkPrevTest, SoundTestClient.HkNextTest };
            foreach (string k in session) { Assert.True(KeyConflicts.IsSoundTestSessionKey(k), k); Assert.Contains(k, KeyConflicts.OurCodes); }
            Assert.Equal(5, KeyConflicts.OurCodes.Count(KeyConflicts.IsSoundTestSessionKey));
            Assert.False(KeyConflicts.IsSoundTestSessionKey(SoundTestClient.HkPanel));   // the panel key acts at any time
        }

        // ---------------------------------------------------------------- test menu order

        private static string Assets()
        {
            for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(p)) return p;
            }
            throw new DirectoryNotFoundException("assets not found");
        }

        [Fact]
        public void TheTestMenuOrdersEveryGun()
        {
            string[] guns = Directory.GetFiles(Path.Combine(Assets(), "itemtypes", "gun"), "*.json").Select(f => "gun-" + Path.GetFileNameWithoutExtension(f)).ToArray();
            Assert.Equal(30, guns.Length);
            foreach (string g in guns) Assert.Contains(g, TestCatalog.GunOrderTable);
            Assert.Equal(TestCatalog.GunOrderTable.Length, TestCatalog.GunOrderTable.Distinct().Count());
        }

        [Fact]
        public void TheTestMenuOrdersEveryCaliber()
        {
            JObject ammo = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "itemtypes", "ammo.json")));
            var calibers = new HashSet<string>(ammo["variantgroups"][0]["states"].Select(s => ((string)s).Split('-')[0]));
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes", "simpleammo"), "ammo-*.json")) calibers.Add(Path.GetFileNameWithoutExtension(f).Split('-')[1]);
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes", "launcher"), "ammo-*.json")) calibers.Add(Path.GetFileNameWithoutExtension(f).Split('-')[1]);
            Assert.Contains("pistol", calibers);
            Assert.Contains("40mm", calibers);
            foreach (string c in calibers) Assert.Contains(c, TestCatalog.AmmoOrder);
        }

        // ---------------------------------------------------------------- bridge

        [Fact]
        public void OnlySelfTestNoiseCarriesTheSelftestField()
        {
            TreeAttribute real = BridgeNoise.BuildTree(1, 2, 3, 50f, false, BridgeNoise.KindShot, 7L, "modernarsenal:gun-m4a1");
            Assert.False(real.HasAttribute("selftest"));
            TreeAttribute test = BridgeNoise.BuildTree(0, 100, 0, 50f, true, BridgeNoise.KindShot, 0L, "modernarsenal:gun-m4a1", selfTest: true);
            Assert.True(test.GetBool("selftest"));
        }
    }
}
