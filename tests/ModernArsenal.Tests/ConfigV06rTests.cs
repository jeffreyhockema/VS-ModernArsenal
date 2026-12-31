using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ModernArsenal.Config;
using ModernArsenal.Debug;
using Newtonsoft.Json;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06r-config: one sanitising helper (NaN / Infinity / negative), the option table, TestMenuMode fail-closed, presets, the grouped listing.</summary>
    [Collection("ConfigWarnSink")]
    public class ConfigV06rTests
    {
        private static readonly object Gate = new object();

        /// <summary>Runs <paramref name="act"/> with a capturing warning sink (the sink is a static, so the collection is not parallel).</summary>
        private static List<string> Capture(Action act)
        {
            var log = new List<string>();
            lock (Gate)
            {
                Action<string> old = ConfigSanity.Warn;
                // v051: keep only this thread's warnings. Other classes (BlastRules, Hearing, Logic) sanitize configs in parallel outside
                // this collection; their warnings sometimes landed in this sink and made the counts flaky.
                int tid = Environment.CurrentManagedThreadId;
                ConfigSanity.Warn = m => { if (Environment.CurrentManagedThreadId == tid) { lock (log) log.Add(m); } else old?.Invoke(m); };
                try { act(); } finally { ConfigSanity.Warn = old; }
            }
            return log;
        }

        private static ArsenalConfig Load(string json) => JsonConvert.DeserializeObject<ArsenalConfig>(json);

        // ---------------------------------------------------------------- helper

        [Theory]
        [InlineData(float.NaN, 1f)]
        [InlineData(float.PositiveInfinity, 1f)]
        [InlineData(float.NegativeInfinity, 1f)]
        [InlineData(-0.5f, 1f)]       // negative where the range starts at 0: invalid, the default (not 0)
        [InlineData(1e9f, 10f)]       // too large: clamped
        [InlineData(0f, 0f)]
        [InlineData(2.5f, 2.5f)]
        public void FixTurnsInvalidIntoDefaultThenClamps(float v, float expected)
            => Assert.Equal(expected, ConfigSanity.Fix(v, 0f, 10f, 1f));

        [Fact]
        public void ClientStyleKeepsNegativesAsClamp() => Assert.Equal(0.6f, ConfigSanity.Fix(-3f, 0.6f, 2f, 1f, false));

        [Fact]
        public void FloatLogsOnlyWhenChanged()
        {
            var log = Capture(() =>
            {
                Assert.Equal(1f, ConfigSanity.Float("X", 1f, 0f, 10f, 1f));
                Assert.Equal(1f, ConfigSanity.Float("X", float.NaN, 0f, 10f, 1f));
            });
            Assert.Single(log);
            Assert.Contains("X", log[0]);
            Assert.Contains("NaN", log[0]);
        }

        // ---------------------------------------------------------------- server

        [Theory]
        [InlineData("GlobalDamageMult")]
        [InlineData("PlayerDamageMult")]
        [InlineData("HeadshotMult")]
        [InlineData("PlayerHeadshotMult")]
        [InlineData("RecoilMult")]
        [InlineData("SpreadMult")]
        [InlineData("ReloadTimeMult")]
        [InlineData("NoiseRadiusMult")]
        [InlineData("ExplosionDamageMult")]
        [InlineData("DurabilityMult")]
        [InlineData("BayonetDamageMult")]
        public void NanAndNegativeBecomeTheDefaultWithOneWarning(string key)
        {
            float def = (float)typeof(ArsenalConfig).GetField(key).GetValue(new ArsenalConfig());
            foreach (string bad in new[] { "\"NaN\"", "\"Infinity\"", "-3" })
            {
                ArsenalConfig c = null;
                var log = Capture(() => c = Load("{\"" + key + "\":" + bad + ",\"ConfigVersion\":2}").Sanitize());
                Assert.Equal(def, (float)typeof(ArsenalConfig).GetField(key).GetValue(c));
                Assert.Single(log, m => m.Contains(key + " "));
            }
        }

        [Fact]
        public void HugeValuesAreClampedToTheDocumentedRange()
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = Load("{\"GlobalDamageMult\":1e9,\"DurabilityMult\":1e9,\"ConfigVersion\":2}").Sanitize());
            Assert.Equal(10f, c.GlobalDamageMult);
            Assert.Equal(100f, c.DurabilityMult);
            Assert.Equal(2, log.Count);
        }

        [Fact]
        public void ValidConfigProducesNoWarnings()
        {
            var log = Capture(() => new ArsenalConfig().Sanitize());
            Assert.Empty(log);
        }

        [Fact]
        public void GoreFloatsAreSanitisedToo()
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = Load("{\"ConfigVersion\":2,\"Gore\":{\"GibLifetimeSeconds\":\"NaN\",\"FxBroadcastRange\":\"Infinity\",\"DecalLifetime\":\"NaN\",\"PointBlankDistance\":\"NaN\"}}").Sanitize());
            Assert.Equal(120f, c.Gore.GibLifetimeSeconds);
            Assert.Equal(96f, c.Gore.FxBroadcastRange);
            Assert.Equal(60f, c.Gore.DecalLifetime);
            Assert.Equal(2.5f, c.Gore.PointBlankDistance);
            Assert.Equal(4, log.Count);
            Assert.All(log, m => Assert.Contains("Gore.", m));
        }

        [Fact]
        public void GunOverridesAreSanitisedAndUnknownKeysWarn()
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = Load("{\"ConfigVersion\":2,\"GunOverrides\":{\"m4a1\":{\"rpm\":\"NaN\",\"damage\":-4,\"hipSpread\":2.5,\"bogus\":1},\"gun-ak47\":{\"rpm\":0}}}").Sanitize());
            Assert.False(c.TryGetOverride("m4a1", "rpm", out _));          // NaN: no default exists, the override is dropped
            Assert.True(c.TryGetOverride("m4a1", "damage", out float d)); Assert.Equal(0f, d);   // negative: floored at 0
            Assert.True(c.TryGetOverride("m4a1", "hipSpread", out float hs)); Assert.Equal(2.5f, hs);
            Assert.True(c.TryGetOverride("ak47", "rpm", out float rpm)); Assert.Equal(1f, rpm);  // rpm at least 1
            Assert.Contains(log, m => m.Contains("bogus") && m.Contains("unknown key"));
            Assert.Contains(log, m => m.Contains("m4a1.rpm"));
            Assert.Contains(log, m => m.Contains("m4a1.damage"));
            Assert.Contains(log, m => m.Contains("ak47.rpm"));
        }

        // ---------------------------------------------------------------- TestMenuMode (UI-1)

        [Theory]
        [InlineData("none")]
        [InlineData("disabled")]
        [InlineData("0")]
        [InlineData("Creatve")]
        [InlineData("")]
        public void UnknownTestMenuModeMeansOffWithAWarning(string value)
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = Load("{\"ConfigVersion\":2,\"TestMenuMode\":\"" + value + "\"}").Sanitize());
            Assert.Equal("Off", c.TestMenuMode);
            Assert.Single(log, m => m.Contains("TestMenuMode"));
        }

        [Fact]
        public void TestMenuDefaultAndMigrationStay()
        {
            ArsenalConfig a = null, b = null, n = null;
            var log = Capture(() =>
            {
                a = new ArsenalConfig().Sanitize();                                            // the default stays "Always"
                b = Load("{\"ConfigVersion\":1,\"TestMenuMode\":\"Creative\"}").Sanitize();     // the migration stays
                n = Load("{\"ConfigVersion\":2,\"TestMenuMode\":null}").Sanitize();             // a null value is "missing": the default
            });
            Assert.Equal("Always", a.TestMenuMode);
            Assert.Equal("Always", b.TestMenuMode);
            Assert.Equal("Always", n.TestMenuMode);
            Assert.DoesNotContain(log, m => m.Contains("is not Off, Creative or Always"));
            // review-2026-12: the migration of b is logged, once
            Assert.Single(log, m => m.Contains("TestMenuMode \"Creative\" is now \"Always\""));
        }

        [Fact]
        public void KnownSpellingsStayRecognised()
        {
            foreach (string s in new[] { "Off", "creative", " ALWAYS ", "true", "false" }) Assert.True(TestMenuGate.IsKnown(s));
            Assert.False(TestMenuGate.IsKnown("nope"));
            Assert.False(TestMenuGate.IsKnown(null));
        }

        // ---------------------------------------------------------------- M203 reload floor

        [Theory]
        [InlineData(2.6f, 1f, 2.6f)]
        [InlineData(2.6f, 0f, 0.05f)]
        [InlineData(2.6f, -1f, 0.05f)]
        [InlineData(2.6f, float.NaN, 2.6f)]
        [InlineData(2.6f, float.PositiveInfinity, 2.6f)]
        public void LauncherReloadHasAFloor(float baseSec, float mult, float expected)
            => Assert.Equal(expected, ConfigSanity.ReloadSeconds(baseSec, mult), 4);

        // ---------------------------------------------------------------- client

        [Fact]
        public void ClientClampReplacesNanWithDefaults()
        {
            var c = new ArsenalClientConfig { AdsSensitivityMult = float.NaN, HudScale = float.PositiveInfinity, GoreLodDistance = float.NaN, FlashMaxOpacity = float.NaN, AdsZoomStrength = float.NaN };
            var log = Capture(() => c.Clamp());
            Assert.Equal(1f, c.AdsSensitivityMult);
            Assert.Equal(1f, c.HudScale);
            Assert.Equal(64f, c.GoreLodDistance);
            Assert.Equal(0.95f, c.FlashMaxOpacity);
            Assert.Equal(1f, c.AdsZoomStrength);
            Assert.Equal(5, log.Count);
        }

        [Fact]
        public void ClientClampStillClampsNegativesAndHugeValues()
        {
            var c = new ArsenalClientConfig { HudScale = -5f, AdsSensitivityMult = 99f };
            Capture(() => c.Clamp());
            Assert.Equal(0.6f, c.HudScale);
            Assert.Equal(3f, c.AdsSensitivityMult);
        }

        [Theory]
        [InlineData(0f, 0f)]
        [InlineData(10f, 0f)]      // UI-6: 1..29 means "default", exactly what a 0..90 control shows
        [InlineData(29f, 0f)]
        [InlineData(30f, 30f)]
        [InlineData(55f, 55f)]
        [InlineData(500f, 90f)]
        [InlineData(float.NaN, 0f)]
        public void ViewModelFovRange(float v, float expected)
        {
            var c = new ArsenalClientConfig { ViewModelFov = v };
            Capture(() => c.Clamp());
            Assert.Equal(expected, c.ViewModelFov);
        }

        [Fact]
        public void VisualSoundCuesAreOffByDefault() => Assert.False(new ArsenalClientConfig().VisualSoundCues);

        // v052-nativearms: the first-person arm style; v053-worldopts: "world" is the default (draws native unless the world says gloved), unknown values fall back to it, case is ignored
        [Theory]
        [InlineData(null, "world")]
        [InlineData("", "world")]
        [InlineData("Gloved", "gloved")]
        [InlineData(" native ", "native")]
        [InlineData("fingers", "world")]
        public void FpArmsStyleIsSanitised(string v, string expected)
        {
            var c = new ArsenalClientConfig { FpArmsStyle = v };
            Capture(() => c.Clamp());
            Assert.Equal(expected, c.FpArmsStyle);
            Assert.Equal(expected != "gloved", c.NativeArms);   // the world default is native
        }

        [Fact]
        public void FpArmsStyleDefaultsToWorldAndStaysOutOfTheFile()
        {
            Assert.Equal("world", new ArsenalClientConfig().FpArmsStyle);
            string json = Newtonsoft.Json.JsonConvert.SerializeObject(new ArsenalClientConfig());
            Assert.Contains("\"FpArmsStyle\"", json);
            Assert.DoesNotContain("\"NativeArms\"", json);
        }

        // ---------------------------------------------------------------- option table

        private static readonly HashSet<string> NotOptions = new HashSet<string> { "ConfigVersion", "ExplosionsDestroyBlocks", "EnableTestMenu", "Gore", "Launchers", "Tripod", "WorldSpecialAmmo" /* v0.700: a world setting, not in the file */ };

        [Fact]
        public void EveryServerOptionIsInTheTable()
        {
            var missing = new List<string>();
            foreach (FieldInfo f in typeof(ArsenalConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (NotOptions.Contains(f.Name)) continue;
                if (ConfigSchema.Find(f.Name) == null) missing.Add(f.Name);
            }
            foreach (string nested in new[] { "Gore", "Launchers", "Tripod" })
            {
                FieldInfo nf = typeof(ArsenalConfig).GetField(nested);
                foreach (FieldInfo f in nf.FieldType.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (ConfigSchema.Find(nested + "." + f.Name) == null) missing.Add(nested + "." + f.Name);
            }
            Assert.Empty(missing);
        }

        [Fact]
        public void EveryTableEntryResolvesToAFieldAndIsInASection()
        {
            foreach (ConfigOption o in ConfigSchema.Options)
            {
                Assert.True(ConfigSchema.TryGetField(new ArsenalConfig(), o.Path, out _, out _), o.Path);
                Assert.Contains(o.Section, ConfigSchema.Sections);
                if (o.HasRange) Assert.True(o.Min <= o.Max, o.Path);
            }
        }

        [Fact]
        public void DefaultsLieInsideTheirRange()
        {
            foreach (ConfigOption o in ConfigSchema.Options.Where(x => x.HasRange))
            {
                float def = Convert.ToSingle(ConfigSchema.DefaultOf(o.Path));
                Assert.InRange(def, o.Min, o.Max);
            }
        }

        // ---------------------------------------------------------------- presets

        [Fact]
        public void PresetValuesAreValidAndInRange()
        {
            foreach (string name in ConfigPresets.Names)
            {
                Assert.True(ConfigPresets.TryGet(name, out ConfigPresets.Change[] changes));
                var c = new ArsenalConfig();
                foreach (ConfigPresets.Change ch in changes)
                {
                    Assert.True(ConfigSchema.TryGetField(c, ch.Path, out object owner, out FieldInfo f), ch.Path);
                    object v = f.FieldType == typeof(bool) ? (object)bool.Parse(ch.Value) : float.Parse(ch.Value, System.Globalization.CultureInfo.InvariantCulture);
                    f.SetValue(owner, v);
                }
                var log = Capture(() => c.Sanitize());
                Assert.Empty(log);   // the preset never asks for a value the sanitiser would change
            }
        }

        [Fact]
        public void PlanShowsOnlyRealChanges()
        {
            ConfigPresets.TryGet("pvp", out var changes);
            var plan = ConfigPresets.Plan(changes, p => p == "PlayerDamageMult" ? "0.5" : "1");
            Assert.False(plan.Single(s => s.Path == "PlayerDamageMult").Differs);   // already 0.5
            Assert.True(plan.Single(s => s.Path == "PlayerHeadshotMult").Differs);
            Assert.Equal("1", plan.Single(s => s.Path == "PlayerHeadshotMult").From);
            Assert.False(ConfigPresets.TryGet("nope", out _));
            Assert.True(ConfigPresets.SameValue("1.0", "1"));
            Assert.True(ConfigPresets.SameValue("True", "true"));
        }

        // ---------------------------------------------------------------- listing

        private static string Fmt(string key, params object[] a) => a.Length == 0 ? key : key + "[" + string.Join("|", a) + "]";

        [Fact]
        public void ListingGroupsBySectionWithValueDefaultAndRange()
        {
            var c = new ArsenalConfig { GlobalDamageMult = 2f, EnableJamming = false };
            string text = ConfigListing.Build(c, Fmt);
            Assert.Contains("admin-sec-damage", text);
            Assert.Contains("admin-sec-gore", text);
            Assert.Contains("GlobalDamageMult = 2 *  (admin-opt-default-range[1|0..10])", text);   // changed: starred, with default and range
            Assert.Contains("EnableJamming = false *  (admin-opt-default[true])", text);
            Assert.Contains("Gore.MaxGibs = 30  (admin-opt-default-range[30|0..200])", text);
            Assert.True(text.IndexOf("admin-sec-damage", StringComparison.Ordinal) < text.IndexOf("admin-sec-gore", StringComparison.Ordinal));
            string one = ConfigListing.Build(c, Fmt, "tripod");
            Assert.Contains("Tripod.SpreadMult", one);
            Assert.DoesNotContain("GlobalDamageMult", one);
            Assert.True(ConfigListing.IsSection("Gore"));
            Assert.False(ConfigListing.IsSection("GlobalDamageMult"));
        }

        [Fact]
        public void DisabledFeaturesListsOnlyWhatIsOff()
        {
            Assert.Empty(ConfigListing.DisabledFeatures(new ArsenalConfig()));
            var c = new ArsenalConfig { EnableJamming = false, ExplosionBlockDamage = "off", TestMenuMode = "Off" };
            c.Gore.GoreEnabled = false;
            var off = ConfigListing.DisabledFeatures(c);
            Assert.Contains("EnableJamming", off);
            Assert.Contains("Gore.GoreEnabled", off);
            Assert.Contains("ExplosionBlockDamage=off", off);
            Assert.Contains("TestMenuMode=Off", off);
            Assert.DoesNotContain("EnableDurability", off);
        }

        // ---------------------------------------------------------------- 0.600.0-pre.1: BossDamageMult default 0.5 -> 0.17 (ConfigVersion 3)

        private static ArsenalConfig LoadS(string json) => JsonConvert.DeserializeObject<ArsenalConfig>(json).Sanitize();

        [Fact]
        public void OldFileWithTheOldBossDefaultFollowsTheNewDefault()
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = LoadS("{\"BossDamageMult\":0.5,\"ConfigVersion\":2}"));
            Assert.Equal(0.17f, c.BossDamageMult);
            Assert.Equal(3, c.ConfigVersion);
            Assert.Single(log, m => m.Contains("BossDamageMult"));
            Assert.Equal(0.17f, LoadS("{\"BossDamageMult\":0.5,\"ExplosionsDestroyBlocks\":false}").BossDamageMult);   // no version, legacy key: a file from before 0.4
        }

        [Fact]
        public void OldFileWithTheOldHardcoreValueFollowsTheNewPreset()
        {
            Assert.Equal(0.12f, LoadS("{\"BossDamageMult\":0.35,\"ConfigVersion\":2}").BossDamageMult);
        }

        [Fact]
        public void OldFileWithACustomBossValueKeepsIt()
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = LoadS("{\"BossDamageMult\":0.8,\"ConfigVersion\":2}"));
            Assert.Equal(0.8f, c.BossDamageMult);
            Assert.Equal(3, c.ConfigVersion);
            Assert.DoesNotContain(log, m => m.Contains("BossDamageMult"));
        }

        [Fact]
        public void NewFileGetsTheNewDefault()
        {
            Assert.Equal(0.17f, new ArsenalConfig().Sanitize().BossDamageMult);
            Assert.Equal(0.17f, LoadS("{\"ConfigVersion\":3}").BossDamageMult);
        }

        [Fact]
        public void NewFileWithADeliberateOldValueIsNotMigrated()
        {
            ArsenalConfig c = null;
            var log = Capture(() => c = LoadS("{\"BossDamageMult\":0.5,\"ConfigVersion\":3}"));
            Assert.Equal(0.5f, c.BossDamageMult);
            Assert.DoesNotContain(log, m => m.Contains("BossDamageMult"));
            Assert.Equal(0.35f, LoadS("{\"BossDamageMult\":0.35,\"ConfigVersion\":3}").BossDamageMult);
            Assert.Equal(0.5f, c.Sanitize().BossDamageMult);   // a second load (reloadconfig) keeps it too
        }
    }
}
