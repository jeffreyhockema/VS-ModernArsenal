using System.Collections.Generic;
using System.IO;
using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using ModernArsenal.Audio;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Onboarding;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06r-client: the pure parts of the client review fixes (CLI-2, CLI-4, CLI-14 / UI-8, GORE-8, key tips once).</summary>
    public class V06rClientTests
    {
        // ---------------------------------------------------------------- CLI-2: restore FOV and sensitivity independently

        [Fact]
        public void AdsRestoresOnlyTheValueThatStillHoldsOurWrite()
        {
            // another mod changed the FOV (70 -> 90) while we had written fov 30 / sens 13 (base 70 / 50)
            Assert.False(AdsController.ShouldRestore(90, 30, 70));   // FOV: not ours any more, left alone
            Assert.True(AdsController.ShouldRestore(13, 13, 50));    // sensitivity: still ours, restored (before the fix it stayed at 13)
        }

        [Fact]
        public void AdsDoesNotRewriteAValueItNeverChanged()
        {
            Assert.False(AdsController.ShouldRestore(70, 70, 70));
        }

        // ---------------------------------------------------------------- CLI-4: dimension aware probe position

        [Theory]
        [InlineData(100.5, 0, 100.5)]
        [InlineData(32768.0 + 100.5, 1, 100.5)]
        [InlineData(3 * 32768.0 + 7.0, 3, 7.0)]
        public void InternalYSplitsIntoDimensionAndLocalY(double internalY, int dim, double local)
        {
            double y = EnclosureProbe.SplitInternalY(internalY, out int d);
            Assert.Equal(dim, d);
            Assert.Equal(local, y, 6);
        }

        // ---------------------------------------------------------------- CLI-14 / UI-8: key conflicts

        private static KeyConflicts.Binding B(string code, int key, bool ctrl = false) => new KeyConflicts.Binding { Code = code, KeyCode = key, Ctrl = ctrl };

        [Fact]
        public void OurKeysIncludeTheZeroKeysAndTheHolsterKey()
        {
            Assert.Contains(FirearmClient.HotkeyZeroUp, KeyConflicts.OurCodes);
            Assert.Contains(FirearmClient.HotkeyZeroDown, KeyConflicts.OurCodes);
            Assert.Contains(Holster.HolsterClient.Hotkey, KeyConflicts.OurCodes);
        }

        [Fact]
        public void TwoOfOurKeysOnTheSameKeyClash()
        {
            var ours = new List<KeyConflicts.Binding> { B("reload", 5), B("inspect", 5), B("firemode", 6) };
            List<KeyConflicts.Clash> r = KeyConflicts.FindPure(ours, new List<KeyConflicts.Binding>());
            Assert.Single(r);
            Assert.True(r[0].OtherIsOurs);
            Assert.Equal("reload", r[0].OurCode);
            Assert.Equal("inspect", r[0].OtherCode);
        }

        [Fact]
        public void ModifiersDecideAClashAndUnboundKeysNeverClash()
        {
            var ours = new List<KeyConflicts.Binding> { B("a", 5), B("b", 5, ctrl: true), B("c", -1), B("d", -1) };
            var others = new List<KeyConflicts.Binding> { B("vanilla", 5), B("vanilla2", -1) };
            List<KeyConflicts.Clash> r = KeyConflicts.FindPure(ours, others);
            Assert.Single(r);
            Assert.Equal("a", r[0].OurCode);
            Assert.Equal("vanilla", r[0].OtherCode);
            Assert.False(r[0].OtherIsOurs);
        }

        // ---------------------------------------------------------------- GORE-8: dimension in the target FX packet

        [Fact]
        public void TargetFxPacketCarriesTheDimensionAndDefaultsToZero()
        {
            var p = new TargetFxPacket { X = 1, Y = 2, Z = 3, Dim = 4 };
            using var ms = new MemoryStream();
            ProtoBuf.Serializer.Serialize(ms, p);
            ms.Position = 0;
            Assert.Equal(4, ProtoBuf.Serializer.Deserialize<TargetFxPacket>(ms).Dim);

            // an old peer never writes member 14: it reads back as 0 (the normal world)
            var old = new TargetFxPacket { X = 1, Y = 2, Z = 3 };
            using var ms2 = new MemoryStream();
            ProtoBuf.Serializer.Serialize(ms2, old);
            ms2.Position = 0;
            Assert.Equal(0, ProtoBuf.Serializer.Deserialize<TargetFxPacket>(ms2).Dim);
        }

        // ---------------------------------------------------------------- key tips once

        private static JObject En()
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "ModernArsenal", "assets", "modernarsenal", "lang", "en.json"))) dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return JObject.Parse(File.ReadAllText(Path.Combine(dir, "ModernArsenal", "assets", "modernarsenal", "lang", "en.json")));
        }

        [Fact]
        public void EveryImportantTipShowsInTheMinimalHud()
        {
            foreach (string id in new[] { "firearm", "jam", "noammo", "bench", "rusted", "settings" })
                Assert.True(TipPolicy.MinimalHud(id), id);
            Assert.False(TipPolicy.MinimalHud("grenade"));
        }

        [Fact]
        public void EveryTipHasAnEnglishText()
        {
            JObject en = En();
            foreach (string id in TipPolicy.Ids)
                foreach (bool full in new[] { false, true })
                    Assert.True(en.ContainsKey(TipPolicy.TextKey(id, full)), id + " " + TipPolicy.TextKey(id, full));
        }

        [Fact]
        public void FirstGunTipNamesFireAimAmmoAndHolster()
        {
            string t = (string)En()[TipPolicy.TextKey("firearm", false)];
            Assert.Contains("Left click fires", t);
            Assert.Contains("right click aims", t);
            Assert.Contains("loaded by hand", t);   // 0.510: no factory ammo recipe any more
            Assert.Contains("bought", t);
            Assert.Contains("{3}", t);   // the holster key
        }
    }
}
