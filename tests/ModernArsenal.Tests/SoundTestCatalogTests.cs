using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Debug;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-soundtest: the sound test catalog covers every sound of the mod, and the gain table keys behave.</summary>
    public class SoundTestCatalogTests
    {
        private static string AssetsDir()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null)
            {
                string probe = Path.Combine(dir, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(probe)) return probe;
                dir = Path.GetDirectoryName(dir);
            }
            throw new DirectoryNotFoundException("ModernArsenal/assets/modernarsenal not found above " + AppContext.BaseDirectory);
        }

        [Fact]
        public void EverySoundFileIsCoveredByATestOrExcludedWithAReason()
        {
            string soundsDir = Path.Combine(AssetsDir(), "sounds");
            var bases = new SortedSet<string>();
            foreach (string f in Directory.GetFiles(soundsDir, "*.ogg", SearchOption.AllDirectories))
            {
                string rel = f.Substring(soundsDir.Length + 1).Replace(Path.DirectorySeparatorChar, '/');
                if (rel.StartsWith("weapon/" + SoundUtil.LoudFolder)) continue;   // v052-loudset: set B files are the A/B variants of covered sounds (LoudSetTests)
                bases.Add(SoundTuning.Key("modernarsenal:sounds/" + rel));
            }
            Assert.True(bases.Count > 100);

            var covered = new HashSet<string>(SoundTestCatalog.Tests.SelectMany(t => t.Sounds));
            var missing = bases.Where(b => !covered.Contains(b) && !SoundTestCatalog.Excluded.ContainsKey(b)).ToList();
            Assert.True(missing.Count == 0, "sounds without a sound test: " + string.Join(", ", missing));
            foreach (var kv in SoundTestCatalog.Excluded) Assert.False(string.IsNullOrWhiteSpace(kv.Value), "exclusion without a reason: " + kv.Key);
        }

        [Fact]
        public void EveryTestSoundOfThisModExists()
        {
            string soundsDir = Path.Combine(AssetsDir(), "sounds");
            foreach (SoundTest t in SoundTestCatalog.Tests)
                foreach (string s in t.Sounds.Where(s => s.IndexOf(':') < 0))
                    Assert.True(Directory.GetFiles(Path.Combine(soundsDir, Path.GetDirectoryName(s) ?? ""), Path.GetFileName(s) + "*.ogg").Length > 0, t.Id + ": no file for " + s);
        }

        [Fact]
        public void TestsAreWellFormed()
        {
            var ids = new HashSet<string>();
            foreach (SoundTest t in SoundTestCatalog.Tests)
            {
                Assert.True(ids.Add(t.Id), "duplicate test id " + t.Id);
                Assert.InRange(t.Sounds.Length, 1, SoundTestCatalog.MaxSoundsPerTest);
                Assert.Equal(t.Sounds.Length, t.Sounds.Distinct().Count());
                Assert.InRange(t.Loadout.Length, 1, 10);   // the hotbar
                Assert.False(string.IsNullOrEmpty(t.Group));
            }
            Assert.InRange(SoundTestCatalog.Tests.Length, 30, 60);
        }

        [Fact]
        public void EveryGunHasATestAndEveryTestTextExistsInEnglish()
        {
            string lang = File.ReadAllText(Path.Combine(AssetsDir(), "lang", "en.json"));
            foreach (string gunFile in Directory.GetFiles(Path.Combine(AssetsDir(), "itemtypes", "gun"), "*.json"))
            {
                string gun = Path.GetFileNameWithoutExtension(gunFile);
                Assert.True(SoundTestCatalog.Tests.Any(t => t.Loadout.Any(l => l.Kind == LoadoutKind.Gun && l.Code == "gun-" + gun)), "no test equips gun " + gun);
            }
            foreach (SoundTest t in SoundTestCatalog.Tests)
            {
                Assert.Contains("\"" + t.TitleKey + "\"", lang);
                Assert.Contains("\"" + t.HelpKey + "\"", lang);
                Assert.Contains("\"soundtest-group-" + t.Group + "\"", lang);
            }
            foreach (var v in SoundTestCatalog.Vanilla) Assert.Contains("\"soundtest-van-" + v.label + "\"", lang);
        }

        [Theory]
        [InlineData("modernarsenal:sounds/weapon/m4a1-fire2.ogg", "weapon/m4a1-fire")]
        [InlineData("modernarsenal:sounds/weapon/m4a1-fire*", "weapon/m4a1-fire")]
        [InlineData("sounds/weapon/casing", "weapon/casing")]
        [InlineData("game:sounds/effect/squish1", "game:effect/squish")]
        [InlineData("game:sounds/block/heavymetal-hit", "game:block/heavymetal-hit")]
        public void SoundKeysDropDomainFolderVariantAndExtension(string path, string key) => Assert.Equal(key, SoundTuning.Key(path));

        [Fact]
        public void GainsApplyOnlyWhileActive()
        {
            bool was = SoundTuning.Active;
            try
            {
                SoundTuning.Set("weapon/test-gain", 1.5f);
                SoundTuning.Active = false;
                Assert.Equal(1f, SoundTuning.Factor("modernarsenal:sounds/weapon/test-gain2"));
                SoundTuning.Active = true;
                Assert.Equal(1.5f, SoundTuning.Factor("modernarsenal:sounds/weapon/test-gain2"));
                Assert.Equal(1f, SoundTuning.Factor("modernarsenal:sounds/weapon/other"));
                SoundTuning.Set("weapon/test-gain", 1f);
                Assert.Equal(1f, SoundTuning.Factor("modernarsenal:sounds/weapon/test-gain"));
                Assert.Equal("+6.0 dB", SoundTuning.DbText(2f));
                Assert.Equal("-inf dB", SoundTuning.DbText(0f));
            }
            finally { SoundTuning.Active = was; SoundTuning.Set("weapon/test-gain", 1f); }
        }

        [Fact]
        public void TheSoundTestKeysAreCheckedForConflicts()
        {
            Assert.Contains(Debug.Client.SoundTestClient.HkPanel, ModernArsenal.Onboarding.KeyConflicts.OurCodes);
            Assert.Contains(Debug.Client.SoundTestClient.HkNextTest, ModernArsenal.Onboarding.KeyConflicts.OurCodes);
            Assert.True(ModernArsenal.Onboarding.KeyConflicts.ActsAlways(Debug.Client.SoundTestClient.HkPanel));
        }
    }
}
