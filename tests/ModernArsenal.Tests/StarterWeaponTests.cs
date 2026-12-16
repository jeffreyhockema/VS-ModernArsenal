using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Config;
using ModernArsenal.Shared;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v053-worldopts: the world setting "Starter weapon" (config/starterweapons.json, worldconfig.json maStarterWeapon), the damage-pool kit formula,
    /// the era fallback with the same formula, the precedence of the server options StartingKit / StartingKitItems, and the world default of the arm style.
    /// </summary>
    [Collection("ConfigWarnSink")]
    public class StarterWeaponTests
    {
        private static string Root()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal"))) return d.FullName;
            throw new DirectoryNotFoundException("repo root");
        }
        private static string Assets() => Path.Combine(Root(), "ModernArsenal", "assets", "modernarsenal");

        private static StarterWeaponData Data() => JsonConvert.DeserializeObject<StarterWeaponData>(File.ReadAllText(Path.Combine(Assets(), "config", "starterweapons.json")));
        private static EraData Eras() => JsonConvert.DeserializeObject<EraData>(File.ReadAllText(Path.Combine(Assets(), "config", "eras.json")));
        private static EraLimits At(int cap) => EraLimits.Direct(Eras(), cap);

        /// <summary>The gun as the server reads it: attributes.firearm caliber, damage x pellets, magSize (null when there is no such gun).</summary>
        private static StarterGunStats Stats(string gunId)
        {
            string f = Path.Combine(Assets(), "itemtypes", "gun", gunId + ".json");
            if (!File.Exists(f)) return null;
            JObject fa = (JObject)JObject.Parse(File.ReadAllText(f))["attributes"]["firearm"];
            return new StarterGunStats { Caliber = (string)fa["caliber"], DamagePerShot = (float)fa["damage"] * Math.Max(1, (int?)fa["pellets"] ?? 1), MagSize = (int)fa["magSize"] };
        }
        private static bool Exists(string gunId) => Stats(gunId) != null;

        private static (int loaded, int loose, string ammo) KitOf(List<StartKitEntry> kit)
            => (kit[0].Loaded ?? 0, kit.Count > 1 ? kit[1].Quantity : 0, kit.Count > 1 ? kit[1].Code : null);

        // ---------------------------------------------------------------- data

        [Fact]
        public void DataListsTheApprovedGunsInOrderAndTheWorldDropdownMatchesIt()
        {
            StarterWeaponData d = Data();
            Assert.Equal(new[] { "marlin39a", "m1911", "sw27", "marlin336", "smle", "mosin", "kar98k", "win21", "r870" }, d.Weapons.Take(9));   // v053-54r: the Mosin after the SMLE; v053-mauser: the Kar98k after the Mosin
            Assert.Equal("marlin39a", d.Default);
            Assert.Equal(0.5f, d.Durability);
            Assert.Equal(360f, d.PoolRounds * d.PoolDamagePerShot, 3);
            Assert.Equal(d.Weapons.Count, d.Weapons.Distinct().Count());

            JObject wc = JObject.Parse(File.ReadAllText(Path.Combine(Root(), "ModernArsenal", "worldconfig.json")));
            JObject attr = (JObject)((JArray)wc["worldConfigAttributes"]).Single(a => (string)a["code"] == StarterWeapons.WorldKey);
            Assert.Equal("dropdown", (string)attr["dataType"]);
            Assert.Equal(d.Default, (string)attr["default"]);
            var values = attr["values"].Select(v => (string)v).ToList();
            Assert.Equal(d.Weapons.Concat(new[] { StarterWeapons.NoneValue }), values);   // the data order, then None last
            var names = attr["names"].Select(v => (string)v).ToList();
            Assert.Equal(values.Count, names.Count);
            JObject en = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "..", "game", "lang", "worldconfig-en.json")));
            Assert.NotNull(en["worldattribute-" + StarterWeapons.WorldKey]);
            Assert.NotNull(en["worldattribute-" + StarterWeapons.WorldKey + "-desc"]);
            foreach (string n in names) Assert.NotNull(en["worldconfig-" + StarterWeapons.WorldKey + "-" + n]);
        }

        [Fact]
        public void EveryModernArsenalWorldOptionSitsInTheModernArsenalTab()
        {
            JObject wc = JObject.Parse(File.ReadAllText(Path.Combine(Root(), "ModernArsenal", "worldconfig.json")));
            JObject en = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "..", "game", "lang", "worldconfig-en.json")));
            foreach (JToken a in (JArray)wc["worldConfigAttributes"]) Assert.Equal("modernarsenal", (string)a["category"]);
            Assert.Equal("Modern Arsenal", (string)en["worldconfig-category-modernarsenal"]);
            JObject arms = (JObject)((JArray)wc["worldConfigAttributes"]).Single(a => (string)a["code"] == ArsenalClientConfig.WorldArmsKey);
            Assert.Equal(new[] { "native", "gloved" }, arms["values"].Select(v => (string)v));
            Assert.Equal(ArsenalClientConfig.DefaultWorldArmsStyle, (string)arms["default"]);
            foreach (string n in arms["names"].Select(v => (string)v)) Assert.NotNull(en["worldconfig-" + ArsenalClientConfig.WorldArmsKey + "-" + n]);
        }

        [Fact]
        public void EveryListedStarterGunExistsHasAnEraYearAndItsStandardRound()
        {
            EraData eras = Eras();
            foreach (string g in Data().Weapons)
            {
                StarterGunStats s = Stats(g);
                Assert.True(s != null, g + ": no gun item");
                Assert.True(eras.Guns.ContainsKey(g), g + ": no year in eras.json");
                Assert.True(s.DamagePerShot > 0f && s.MagSize > 0, g);
                string ammo = File.ReadAllText(Path.Combine(Assets(), "itemtypes", "ammo.json"));
                Assert.Contains("\"" + s.Caliber + "\"", ammo);
            }
        }

        // ---------------------------------------------------------------- the damage-pool formula

        [Theory]
        [InlineData("marlin39a", 19, 100, "modernarsenal:ammo-22lr")]   // the old default kit, unchanged
        [InlineData("m1911", 7, 60, "modernarsenal:ammo-45acp")]        // 360 / 6
        [InlineData("sw27", 6, 46, "modernarsenal:ammo-357")]          // 360 / 7.8 = 46.2
        [InlineData("marlin336", 6, 40, "modernarsenal:ammo-3030")]    // 360 / 9
        [InlineData("smle", 10, 24, "modernarsenal:ammo-303")]         // 360 / 15: 10 + 24 = 34
        [InlineData("mosin", 5, 22, "modernarsenal:ammo-762x54r")]     // 360 / 16.3 = 22.1: 5 + 22 = 27
        [InlineData("kar98k", 5, 22, "modernarsenal:ammo-792x57")]     // 360 / 16.5 = 21.8: 5 + 22 = 27
        [InlineData("win21", 2, 13, "modernarsenal:ammo-12ga")]        // 360 / (3.5 x 8 pellets) = 12.9
        [InlineData("r870", 6, 13, "modernarsenal:ammo-12ga")]
        public void KitIsTheGunWithAFullMagazinePlusTheDamagePoolLoose(string gun, int loaded, int loose, string ammo)
        {
            List<StartKitEntry> kit = StarterWeapons.KitFor(Data(), gun, Stats(gun));
            Assert.Equal(2, kit.Count);
            Assert.Equal("modernarsenal:gun-" + gun, kit[0].Code);
            Assert.Equal(1, kit[0].Quantity);
            Assert.Equal(0.5f, kit[0].Durability);
            Assert.Equal((loaded, loose, ammo), KitOf(kit));
            Assert.Null(kit[1].Loaded);
            Assert.Null(kit[1].Durability);
        }

        [Fact]
        public void TheMarlinWorldKitIsExactlyTheOldDefaultKit()
        {
            List<StartKitEntry> kit = StarterWeapons.KitFor(Data(), "marlin39a", Stats("marlin39a"));
            Assert.Equal(StartKit.DefaultItems().Select(e => e.ToString()), kit.Select(e => e.ToString()));
            Assert.True(StartKit.IsOldDefault(kit));
        }

        [Fact]
        public void LooseRoundsRoundHalfAwayAndStayInRange()
        {
            var d = new StarterWeaponData();
            Assert.Equal(100, StarterWeapons.LooseRounds(d, 3.6f));
            Assert.Equal(1, StarterWeapons.LooseRounds(d, 10000f));          // never zero
            Assert.Equal(StartKit.MaxQuantity, StarterWeapons.LooseRounds(d, 0.01f));
            Assert.Equal(100, StarterWeapons.LooseRounds(d, 0f));            // unknown damage: the pool's round count
            Assert.Equal(100, StarterWeapons.LooseRounds(d, float.NaN));
            Assert.Equal(3, StarterWeapons.LooseRounds(new StarterWeaponData { PoolRounds = 5, PoolDamagePerShot = 1f }, 2f));   // 2.5 rounds up
            Assert.Equal(24, StarterWeapons.ScaleRounds(100, 3.6f, 15f));
            Assert.Equal(100, StarterWeapons.ScaleRounds(100, 0f, 15f));     // unknown: unchanged
        }

        // ---------------------------------------------------------------- the world value

        [Fact]
        public void WorldValueResolvesToAListedGunNoneOrTheDefault()
        {
            StarterWeaponData d = Data();
            var notes = new List<string>();
            Assert.Equal("smle", StarterWeapons.ResolveChoice(d, "smle", notes));
            Assert.Equal("smle", StarterWeapons.ResolveChoice(d, " SMLE ", notes));
            Assert.Equal("none", StarterWeapons.ResolveChoice(d, "none", notes));
            Assert.Equal("marlin39a", StarterWeapons.ResolveChoice(d, "", notes));      // worlds made before 0.600.0-pre.1 have no value
            Assert.Equal("marlin39a", StarterWeapons.ResolveChoice(d, null, notes));
            Assert.Empty(notes);
            Assert.Equal("marlin39a", StarterWeapons.ResolveChoice(d, "barrett", notes));   // not offered
            Assert.Single(notes);
        }

        [Fact]
        public void GunsWithoutAnItemAreSkippedAndTheDefaultIsGivenInstead()
        {
            StarterWeaponData d = Data();
            d.Weapons.Add("type99");   // a gun of another branch, appended to the list before its item exists (the Mosin was this example until it merged)
            var notes = new List<string>();
            List<StartKitEntry> kit = StarterWeapons.WorldKit(d, StarterWeapons.ResolveChoice(d, "type99"), Exists, Stats, null, notes, out string gun);
            Assert.Equal("marlin39a", gun);
            Assert.Equal((19, 100, "modernarsenal:ammo-22lr"), KitOf(kit));
            Assert.Single(notes);
            Assert.Contains("type99", notes[0]);
        }

        [Fact]
        public void NoneGivesNothing()
        {
            List<StartKitEntry> kit = StarterWeapons.WorldKit(Data(), "none", Exists, Stats, At(1918), null, out string gun);
            Assert.Empty(kit);
            Assert.Null(gun);
        }

        [Fact]
        public void DisabledChoiceFallsBackToTheDefaultAndAMissingDefaultGivesNothing()
        {
            var notes = new List<string>();
            List<StartKitEntry> kit = StarterWeapons.WorldKit(Data(), "r870", id => id != "r870", Stats, null, notes, out string gun);
            Assert.Equal("marlin39a", gun);
            Assert.Single(notes);
            kit = StarterWeapons.WorldKit(Data(), "r870", id => false, Stats, null, notes, out gun);
            Assert.Empty(kit);
            Assert.Null(gun);
        }

        // ---------------------------------------------------------------- era fallback (the approved "1918 kit" fix)

        [Theory]
        [InlineData("marlin39a")] [InlineData("m1911")] [InlineData("sw27")] [InlineData("marlin336")] [InlineData("win21")] [InlineData("r870")] [InlineData("smle")] [InlineData("mosin")] [InlineData("kar98k")]
        public void At1918EveryStarterBecomesTheSmleWithTenLoadedAndTwentyFourLoose(string choice)
        {
            var notes = new List<string>();
            List<StartKitEntry> kit = StarterWeapons.WorldKit(Data(), choice, Exists, Stats, At(1918), notes, out string gun);
            Assert.Equal("smle", gun);
            Assert.Equal("modernarsenal:gun-smle", kit[0].Code);
            Assert.Equal((10, 24, "modernarsenal:ammo-303"), KitOf(kit));
            Assert.Equal(34, KitOf(kit).loaded + KitOf(kit).loose);
            Assert.Equal(0.5f, kit[0].Durability);
            Assert.Equal(choice == "smle" ? 0 : 1, notes.Count);
        }

        [Fact]
        public void At1945OnlyThePostWarStartersFallBack()
        {
            foreach (string allowed in new[] { "marlin39a", "m1911", "sw27", "win21", "smle", "mosin", "kar98k" })
            {
                StarterWeapons.WorldKit(Data(), allowed, Exists, Stats, At(1945), null, out string g);
                Assert.Equal(allowed, g);
            }
            foreach (string late in new[] { "marlin336", "r870" })
            {
                List<StartKitEntry> kit = StarterWeapons.WorldKit(Data(), late, Exists, Stats, At(1945), null, out string g);
                Assert.Equal("smle", g);
                Assert.Equal((10, 24, "modernarsenal:ammo-303"), KitOf(kit));
            }
        }

        [Fact]
        public void ServerListUnderTheEraCapScalesTheRoundsToTheSameDamagePool()
        {
            var notes = new List<string>();
            List<StartKitEntry> r = StartKit.AdaptToEra(StartKit.DefaultItems(), At(1918), Exists, notes, id => Stats(id)?.DamagePerShot ?? 0f);
            Assert.Equal("modernarsenal:gun-smle", r[0].Code);
            Assert.Equal(10, StartKit.LoadedRounds(r[0].Loaded, Stats("smle").MagSize));   // 19 clamped to the magazine when the stack is built
            Assert.Equal("modernarsenal:ammo-303", r[1].Code);
            Assert.Equal(24, r[1].Quantity);                                                // not 100
            Assert.Single(notes);
        }

        // ---------------------------------------------------------------- precedence of the server options

        [Fact]
        public void ServerOptionsFollowTheWorldByDefaultAndAnExplicitValueWins()
        {
            Assert.Equal(StartKitSource.World, StarterWeapons.Source(true, null));
            Assert.Equal(StartKitSource.Server, StarterWeapons.Source(true, new List<StartKitEntry>()));                 // [] = an explicit empty kit
            Assert.Equal(StartKitSource.Server, StarterWeapons.Source(true, StartKit.DefaultItems()));
            Assert.Equal(StartKitSource.Off, StarterWeapons.Source(false, null));
            Assert.Equal(StartKitSource.Off, StarterWeapons.Source(false, StartKit.DefaultItems()));
        }

        [Fact]
        public void FreshConfigFollowsTheWorldSetting()
        {
            ArsenalConfig c = JsonConvert.DeserializeObject<ArsenalConfig>("{}").Sanitize();
            Assert.Null(c.StartingKitItems);
            Assert.Equal(3, c.ConfigVersion);
            Assert.Null(new ArsenalConfig().Sanitize().StartingKitItems);
            ArsenalConfig again = JsonConvert.DeserializeObject<ArsenalConfig>(JsonConvert.SerializeObject(c)).Sanitize();
            Assert.Null(again.StartingKitItems);
        }

        private const string OldDefaultList = "[{\"Code\":\"modernarsenal:gun-marlin39a\",\"Quantity\":1,\"Loaded\":19,\"Durability\":0.5},{\"Code\":\"modernarsenal:ammo-22lr\",\"Quantity\":100}]";

        [Fact]
        public void AFileWithTheOldDefaultListMovesToTheWorldSettingOnce()
        {
            ArsenalConfig c = JsonConvert.DeserializeObject<ArsenalConfig>("{\"ConfigVersion\":2,\"StartingKitItems\":" + OldDefaultList + "}").Sanitize();
            Assert.Null(c.StartingKitItems);
            Assert.Equal(3, c.ConfigVersion);
            // after the migration an admin who writes the same list on purpose keeps it
            ArsenalConfig later = JsonConvert.DeserializeObject<ArsenalConfig>("{\"ConfigVersion\":3,\"StartingKitItems\":" + OldDefaultList + "}").Sanitize();
            Assert.Equal(2, later.StartingKitItems.Count);
        }

        [Fact]
        public void AChangedServerListIsKeptAndWins()
        {
            ArsenalConfig c = JsonConvert.DeserializeObject<ArsenalConfig>("{\"ConfigVersion\":2,\"StartingKitItems\":[{\"Code\":\"modernarsenal:gun-marlin39a\",\"Quantity\":1,\"Loaded\":19,\"Durability\":0.5},{\"Code\":\"modernarsenal:ammo-22lr\",\"Quantity\":200}]}").Sanitize();
            Assert.Equal(2, c.StartingKitItems.Count);
            Assert.Equal(200, c.StartingKitItems[1].Quantity);
            Assert.Equal(StartKitSource.Server, StarterWeapons.Source(c.StartingKit, c.StartingKitItems));
            ArsenalConfig empty = JsonConvert.DeserializeObject<ArsenalConfig>("{\"ConfigVersion\":2,\"StartingKitItems\":[]}").Sanitize();
            Assert.Empty(empty.StartingKitItems);
        }

        // ---------------------------------------------------------------- first-person arms: the world default

        [Theory]
        [InlineData("world", "native", "native")]
        [InlineData("world", "gloved", "gloved")]
        [InlineData("world", null, "native")]          // an older server sends nothing
        [InlineData("world", "bogus", "native")]
        [InlineData("native", "gloved", "native")]     // the player's own choice wins
        [InlineData("gloved", "native", "gloved")]
        [InlineData("GLOVED", "native", "gloved")]
        public void ArmStyleFollowsTheWorldUnlessThePlayerChose(string setting, string world, string drawn)
            => Assert.Equal(drawn, ArsenalClientConfig.ResolveArmsStyle(setting, world));

        [Fact]
        public void ArmStyleDefaultsToTheWorldAndOldDefaultFilesMigrateOnce()
        {
            Assert.Equal("world", new ArsenalClientConfig().FpArmsStyle);
            Assert.Equal(new[] { "world", "native", "gloved" }, ArsenalClientConfig.FpArmsStyles);

            // a pre-0.600.0-pre.1 file: "native" was the default and was written to every file
            ArsenalClientConfig old = JsonConvert.DeserializeObject<ArsenalClientConfig>("{\"FpArmsStyle\":\"native\"}");
            Assert.True(old.Migrate());
            Assert.Equal("world", old.FpArmsStyle);
            Assert.Equal(1, old.ConfigVersion);
            Assert.False(old.Migrate());

            ArsenalClientConfig gloved = JsonConvert.DeserializeObject<ArsenalClientConfig>("{\"FpArmsStyle\":\"gloved\"}");
            gloved.Migrate();
            Assert.Equal("gloved", gloved.FpArmsStyle);   // never a default: an explicit choice

            // after the migration, native is an explicit choice and stays
            string json = JsonConvert.SerializeObject(old);
            Assert.Contains("\"ConfigVersion\":1", json);
            ArsenalClientConfig chose = JsonConvert.DeserializeObject<ArsenalClientConfig>(json.Replace("\"FpArmsStyle\":\"world\"", "\"FpArmsStyle\":\"native\""));
            Assert.False(chose.Migrate());
            Assert.Equal("native", chose.FpArmsStyle);
        }

        [Fact]
        public void ConfigVersionIsNotAClientSetting()
            => Assert.Null(ArsenalClientConfig.FindKey("ConfigVersion"));
    }
}
