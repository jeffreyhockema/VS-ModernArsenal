using System.Collections.Generic;
using System.Linq;
using ModernArsenal.Config;
using Newtonsoft.Json;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.510 starting kit: entry validation, code parsing, stack splitting, durability, the saved UID set, config round trip.</summary>
    [Collection("ConfigWarnSink")]
    public class StartKitTests
    {
        [Fact]
        public void DefaultKitIsAMarlin39AAtHalfWithAFullTubePlusOneStackLoose()
        {
            List<StartKitEntry> d = StartKit.DefaultItems();
            Assert.Equal(2, d.Count);
            Assert.Equal("modernarsenal:gun-marlin39a", d[0].Code);
            Assert.Equal(1, d[0].Quantity);
            Assert.Equal(19, d[0].Loaded);
            Assert.Equal(0.5f, d[0].Durability);
            Assert.Equal("modernarsenal:ammo-22lr", d[1].Code);
            Assert.Equal(100, d[1].Quantity);
            Assert.Equal(119, d[0].Loaded + d[1].Quantity);
        }

        [Fact]
        public void SanitizeFixesBadEntries()
        {
            var warn = new List<string>();
            var items = new List<StartKitEntry>
            {
                null,
                new StartKitEntry { Code = "  " },
                new StartKitEntry { Code = " game:apple ", Quantity = -4, Loaded = -2, Durability = 7f },
                new StartKitEntry { Code = "x", Quantity = 99999, Durability = float.NaN },
            };
            List<StartKitEntry> r = StartKit.Sanitize(items, warn.Add);
            Assert.Equal(2, r.Count);
            Assert.Equal(2, warn.Count);
            Assert.Equal("game:apple", r[0].Code);
            Assert.Equal(1, r[0].Quantity);
            Assert.Equal(0, r[0].Loaded);
            Assert.Equal(1f, r[0].Durability);
            Assert.Equal(StartKit.MaxQuantity, r[1].Quantity);
            Assert.Null(r[1].Durability);
        }

        [Fact]
        public void NullListIsTheDefaultButEmptyStaysEmpty()
        {
            Assert.Equal(2, StartKit.Sanitize(null).Count);
            Assert.Empty(StartKit.Sanitize(new List<StartKitEntry>()));
        }

        [Theory]
        [InlineData("modernarsenal:gun-m1911", "modernarsenal", "gun-m1911")]
        [InlineData("gun-m1911", "modernarsenal", "gun-m1911")]
        [InlineData(" Game:Apple ", "game", "apple")]
        public void ParseCodeAccepts(string code, string domain, string path)
        {
            var loc = StartKit.ParseCode(code);
            Assert.NotNull(loc);
            Assert.Equal(domain, loc.Domain);
            Assert.Equal(path, loc.Path);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(":x")]
        [InlineData("a:")]
        [InlineData("a:b:c")]
        [InlineData("has space")]
        public void ParseCodeRejects(string code) => Assert.Null(StartKit.ParseCode(code));

        [Fact]
        public void SplitQuantity()
        {
            Assert.Equal(new[] { 57 }, StartKit.SplitQuantity(57, 64));
            Assert.Equal(new[] { 64, 64, 2 }, StartKit.SplitQuantity(130, 64));
            Assert.Equal(new[] { 1, 1, 1 }, StartKit.SplitQuantity(3, 1));
            Assert.Empty(StartKit.SplitQuantity(0, 64));
            Assert.Equal(new[] { 1, 1 }, StartKit.SplitQuantity(2, 0));   // bad max stack: one each
        }

        [Theory]
        [InlineData(0.5f, 800, 400)]
        [InlineData(1f, 800, 800)]
        [InlineData(0f, 800, 1)]       // never broken
        [InlineData(3f, 800, 800)]
        [InlineData(0.5f, 0, 0)]       // no durability item
        [InlineData(0.5f, 3, 2)]       // 1.5 rounds up
        public void DurabilityPoints(float f, int max, int expected) => Assert.Equal(expected, StartKit.DurabilityPoints(f, max));

        [Theory]
        [InlineData(7, 7, 7)]
        [InlineData(30, 7, 7)]
        [InlineData(-1, 7, 0)]
        public void LoadedRoundsAreCappedToTheMagazine(int req, int mag, int expected) => Assert.Equal(expected, StartKit.LoadedRounds(req, mag));

        [Fact]
        public void UnloadedGunHasZeroRounds() => Assert.Equal(0, StartKit.LoadedRounds(null, 7));

        [Fact]
        public void UidSetRoundTripsWithoutBom()
        {
            byte[] bytes = StartKit.SerializeUids(new[] { "b", "a", "a", "", null });
            Assert.NotEqual(0xEF, bytes[0]);
            Assert.Equal("[\"a\",\"b\"]", System.Text.Encoding.UTF8.GetString(bytes));
            HashSet<string> back = StartKit.ParseUids(bytes);
            Assert.True(back.SetEquals(new[] { "a", "b" }));
        }

        [Fact]
        public void UidSetMissingIsEmptyAndGarbageIsNull()
        {
            Assert.Empty(StartKit.ParseUids(null));
            Assert.Empty(StartKit.ParseUids(new byte[0]));
            Assert.Null(StartKit.ParseUids(new byte[] { 1, 2, 3, 250 }));
            Assert.Null(StartKit.ParseUids(System.Text.Encoding.UTF8.GetBytes("{\"a\":1}")));
        }

        [Fact]
        public void ConfigFileListReplacesTheDefaultInsteadOfExtendingIt()
        {
            var cfg = JsonConvert.DeserializeObject<ArsenalConfig>("{\"StartingKitItems\":[{\"Code\":\"game:apple\",\"Quantity\":3}]}").Sanitize();
            Assert.Single(cfg.StartingKitItems);
            Assert.Equal(3, cfg.StartingKitItems[0].Quantity);
        }

        [Fact]
        public void MissingKeyFollowsTheWorldAndAListSurvivesAJsonRoundTrip()
        {
            var cfg = JsonConvert.DeserializeObject<ArsenalConfig>("{}").Sanitize();
            Assert.True(cfg.StartingKit);
            Assert.Null(cfg.StartingKitItems);   // v053-worldopts: null = the world setting "Starter weapon"
            cfg.StartingKitItems = StartKit.DefaultItems();
            var again = JsonConvert.DeserializeObject<ArsenalConfig>(JsonConvert.SerializeObject(cfg)).Sanitize();
            Assert.Equal(2, again.StartingKitItems.Count);
            Assert.Equal(0.5f, again.StartingKitItems[0].Durability);
            Assert.Null(again.StartingKitItems[1].Loaded);
        }
    }
}
