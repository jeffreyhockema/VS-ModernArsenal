using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Bridge;
using ModernArsenal.Config;
using ModernArsenal.Shared;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Datastructures;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v053-simpleammo: the "Simple Ammo" world setting (config/simpleammo.json, SimpleAmmoRules, the class items and recipes of tools/datagen/gen-simpleammo.js).</summary>
    [Collection("ConfigWarnSink")]
    public class SimpleAmmoTests
    {
        private static string Root()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal"))) return d.FullName;
            throw new DirectoryNotFoundException("repo root");
        }
        private static string Assets() => Path.Combine(Root(), "ModernArsenal", "assets", "modernarsenal");

        private static readonly Lazy<SimpleAmmoData> data = new Lazy<SimpleAmmoData>(() => JsonConvert.DeserializeObject<SimpleAmmoData>(File.ReadAllText(Path.Combine(Assets(), "config", "simpleammo.json"))));
        private static SimpleAmmoData Data() => data.Value;
        private static SimpleAmmoRules On() => SimpleAmmoRules.Direct(Data(), true);
        private static SimpleAmmoRules Off() => SimpleAmmoRules.Direct(Data(), false);

        private static string Path0(string code) { int c = code.IndexOf(':'); string d = c < 0 ? "modernarsenal" : code.Substring(0, c); return d == "modernarsenal" ? code.Substring(c + 1) : null; }

        /// <summary>The mod's grid and smithing recipes as the filters see them (as EraTests reads them), with the file each came from.</summary>
        private static readonly Lazy<List<(EraRecipe r, string file)>> recipes = new Lazy<List<(EraRecipe, string)>>(() =>
        {
            var list = new List<(EraRecipe, string)>();
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "recipes"), "*.json", SearchOption.AllDirectories))
            {
                JToken root = JToken.Parse(File.ReadAllText(f));
                foreach (JToken r in root is JArray a ? a.ToList() : new List<JToken> { root })
                {
                    var ings = new List<JToken>();
                    if (r["ingredients"] is JObject io) ings.AddRange(io.Properties().Select(x => x.Value));
                    else if (r["ingredients"] is JArray ia) ings.AddRange(ia);
                    if (r["ingredient"] != null) ings.Add(r["ingredient"]);
                    string outCode = (string)(r["output"]?["code"]);
                    var er = new EraRecipe { Output = outCode == null ? null : Path0(outCode) };
                    foreach (JToken ing in ings)
                    {
                        string code = (string)ing["code"];
                        string p = code == null ? null : Path0(code);
                        if (p == null) continue;
                        var allowed = ing["allowedVariants"] as JArray;
                        er.Inputs.Add(p.Contains('*') && allowed != null && allowed.Count > 0 ? allowed.Select(v => p.Replace("*", (string)v)).ToArray() : new[] { p });
                    }
                    list.Add((er, Path.GetRelativePath(Assets(), f).Replace('\\', '/')));
                }
            }
            return list;
        });

        private static List<string> GunCalibers()
        {
            var cals = new List<string>();
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes", "gun"), "*.json"))
                cals.Add((string)JObject.Parse(File.ReadAllText(f))["attributes"]["firearm"]["caliber"]);
            return cals;
        }

        private static HashSet<string> AmmoStates()
        {
            JObject o = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "itemtypes", "ammo.json")));
            return new HashSet<string>(o["variantgroups"][0]["states"].Select(s => "ammo-" + (string)s));
        }

        // ---------------------------------------------------------------- the data

        [Fact]
        public void EveryGunCaliberIsInAClassOrExplicitlyUnchanged()
        {
            Assert.Empty(On().Unmapped(GunCalibers()));
            // the eras table names the same calibers (and stays covered when a gun branch adds one there first)
            JObject eras = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "config", "eras.json")));
            Assert.Empty(On().Unmapped(((JObject)eras["guns"]).Properties().Select(p => (string)p.Value["caliber"])));
            Assert.Empty(On().Unmapped(new[] { "40mm" }));   // the M203 attachment
        }

        [Fact]
        public void TheClassesAreTheOnesTheUserChose()
        {
            SimpleAmmoRules r = On();
            Assert.Equal("22", r.ClassIdOf("22lr"));
            foreach (string c in new[] { "9mm", "45acp", "357", "50ae", "762x25" }) Assert.Equal("pistol", r.ClassIdOf(c));
            foreach (string c in new[] { "556", "762x39", "762x51", "3006", "3030", "303", "762x54r", "792x57" }) Assert.Equal("rifle", r.ClassIdOf(c));
            Assert.Equal("shotgun", r.ClassIdOf("12ga"));
            foreach (string c in new[] { "50bmg", "40mm", "rocket" }) { Assert.Null(r.ClassIdOf(c)); Assert.Contains(c, Data().Unchanged); }
            Assert.Equal("pistol", r.ClassIdOf("38spl"));   // the .38 Special case is .357 brass
        }

        [Fact]
        public void ACaliberNoGunFiresYetIsAlreadyMapped()
        {
            // the v053 gun streams add 762x25, 762x54r and 792x57 at the same time: no change here when they land
            Assert.Equal("pistol", On().AmmoKey("762x25"));
            Assert.Equal("rifle", On().AmmoKey("762x54r"));
            Assert.Equal("rifle", On().AmmoKey("792x57"));
            Assert.Equal("ammo-rifle-ap", On().ConvertCode("ammo-792x57-ap"));
            Assert.Null(On().ClassIdOf("999x99"));
            Assert.Equal("999x99", On().AmmoKey("999x99"));   // an unknown caliber is never remapped
        }

        // ---------------------------------------------------------------- the mode

        [Theory]
        [InlineData(0, false, false)]
        [InlineData(0, true, true)]
        [InlineData(1, false, true)]    // the server option wins
        [InlineData(-1, true, false)]
        [InlineData(5, false, true)]
        [InlineData(-7, true, false)]
        public void ModeIsResolvedFromTheServerOptionAndTheWorldSetting(int configured, bool world, bool expected)
            => Assert.Equal(expected, SimpleAmmoRules.ResolveMode(configured, world));

        [Fact]
        public void TheWorldSettingIsFixedWhenTheWorldIsCreated()
        {
            Assert.True(SimpleAmmoRules.FixedWorldSetting(null, true));      // first start: the world config
            Assert.False(SimpleAmmoRules.FixedWorldSetting(false, true));    // a later /worldconfig change does not switch the world
            Assert.True(SimpleAmmoRules.FixedWorldSetting(true, false));
        }

        [Theory]
        [InlineData(null, true, false, true)]     // new world, nothing set (a server that does not fill in the defaults): on
        [InlineData(true, true, false, true)]
        [InlineData(false, true, false, false)]   // new world, switched off on the Create World screen
        [InlineData(null, false, false, true)]    // the mod added to an existing world: nothing to convert, on
        [InlineData(false, false, false, false)]
        [InlineData(null, false, true, false)]    // a world played with the mod before the option existed keeps its calibers
        [InlineData(true, false, true, false)]    // the same after the world was edited in the menu, which fills in the new default
        public void FirstStartUsesTheDefaultButNeverSwitchesAWorldThatHadTheMod(bool? worldConfig, bool isNew, bool hadMod, bool expected)
            => Assert.Equal(expected, SimpleAmmoRules.FirstWorldSetting(worldConfig, isNew, hadMod));

        [Theory]
        [InlineData("ammo-9mm", true, false)]
        [InlineData("ammo-3006-bp", true, false)]
        [InlineData("casing-38spl", true, false)]
        [InlineData("casing-556-worn", true, false)]
        [InlineData("casedie-303", true, false)]
        [InlineData("primer-largerifle", true, false)]
        [InlineData("ammo-pistol", false, true)]
        [InlineData("casedie-rifle", false, true)]
        [InlineData("primer-rifle", false, true)]
        [InlineData("ammo-22lr", false, false)]
        [InlineData("ammo-12ga-slug", false, false)]
        [InlineData("primer-50bmg", false, false)]
        [InlineData("gun-m9", false, false)]
        public void HandbookLeavesOutTheOtherModesItems(string path, bool hiddenWhenOn, bool hiddenWhenOff)
        {
            Assert.Equal(hiddenWhenOn, On().IsHiddenInHandbook(path));
            Assert.Equal(hiddenWhenOff, Off().IsHiddenInHandbook(path));
        }

        [Theory]
        [InlineData("item-modernarsenal:ammo-9mm", "item-modernarsenal:ammo-pistol")]
        [InlineData("item-modernarsenal:ammo-556-inc", "item-modernarsenal:ammo-rifle-inc")]
        [InlineData("item-modernarsenal:primer", "item-modernarsenal:primer-pistol")]
        [InlineData("item-modernarsenal:ammo-12ga", "item-modernarsenal:ammo-12ga")]
        [InlineData("modernarsenal-ammo", "modernarsenal-ammo")]
        [InlineData("item-game:ingot-iron", "item-game:ingot-iron")]
        public void HandbookLinksGoToTheItemThisWorldUses(string page, string target)
        {
            Assert.Equal(target, On().HandbookTarget(page));
            Assert.Equal(page, Off().HandbookTarget(page));
            Assert.Equal("modernarsenal-simpleammo", Off().HandbookTarget("item-modernarsenal:ammo-pistol"));
        }

        /// <summary>v0.700: every handbook link to a left-out item must land on an item that has a page.</summary>
        [Fact]
        public void NoHandbookLinkEndsOnALeftOutItem()
        {
            string en = File.ReadAllText(Path.Combine(Root(), "ModernArsenal", "assets", "modernarsenal", "lang", "en.json"));
            var links = System.Text.RegularExpressions.Regex.Matches(en, @"handbook://(item-modernarsenal:[a-z0-9-]+)").Select(m => m.Groups[1].Value).Distinct().ToList();
            Assert.True(links.Count > 100);
            string prefix = "item-modernarsenal:";
            foreach (SimpleAmmoRules r in new[] { On(), Off() })
                foreach (string t in links.Select(r.HandbookTarget).Where(t => t.StartsWith(prefix)))
                {
                    Assert.False(r.IsHiddenInHandbook(t.Substring(prefix.Length)), t);
                    Assert.Contains("\"" + t.Replace(prefix, "item-") + "\"", en);
                }
        }

        [Fact]
        public void ServerOptionDefaultsToFollowingTheWorldIsInTheSchemaAndRoundTrips()
        {
            var c = new ArsenalConfig();
            Assert.Equal(0, c.SimpleAmmo);
            c.SimpleAmmo = 1;
            Assert.Equal(1, JsonConvert.DeserializeObject<ArsenalConfig>(JsonConvert.SerializeObject(c)).SimpleAmmo);
            ConfigOption o = ConfigSchema.Options.Single(x => x.Path == "SimpleAmmo");
            Assert.Equal(-1f, o.Min);
            Assert.Equal(1f, o.Max);
        }

        [Fact]
        public void WorldConfigOffersTheOptionOnByDefault()
        {
            JObject wc = JObject.Parse(File.ReadAllText(Path.Combine(Root(), "ModernArsenal", "worldconfig.json")));
            JToken a = wc["worldConfigAttributes"].Single(x => (string)x["code"] == SimpleAmmoRules.WorldKey);
            Assert.Equal("bool", (string)a["dataType"]);
            Assert.Equal("true", (string)a["default"]);   // v0.700
            JObject en = JObject.Parse(File.ReadAllText(Path.Combine(Root(), "ModernArsenal", "assets", "game", "lang", "worldconfig-en.json")));
            Assert.NotNull(en["worldattribute-maSimpleAmmo"]);
            Assert.NotNull(en["worldattribute-maSimpleAmmo-desc"]);
        }

        // ---------------------------------------------------------------- the mapping

        [Theory]
        [InlineData("556", "rifle")]
        [InlineData("3006", "rifle")]
        [InlineData("9mm", "pistol")]
        [InlineData("50ae", "pistol")]
        [InlineData("22lr", "22lr")]     // its own class: unchanged items
        [InlineData("12ga", "12ga")]
        [InlineData("50bmg", "50bmg")]
        [InlineData("40mm", "40mm")]
        [InlineData("rocket", "rocket")]
        public void AGunTakesItsClassRoundInASimpleAmmoWorld(string caliber, string key)
        {
            Assert.Equal(key, On().AmmoKey(caliber));
            Assert.Equal(caliber, Off().AmmoKey(caliber));   // classic world: every caliber its own
        }

        [Theory]
        [InlineData("modernarsenal:ammo-9mm", "modernarsenal:ammo-pistol")]
        [InlineData("modernarsenal:ammo-9mm-hp", "modernarsenal:ammo-pistol-hp")]
        [InlineData("modernarsenal:ammo-45acp-plusp", "modernarsenal:ammo-pistol")]       // no class +P: the standard round
        [InlineData("modernarsenal:ammo-357-38spl", "modernarsenal:ammo-pistol")]
        [InlineData("modernarsenal:ammo-3030-tip", "modernarsenal:ammo-rifle-hp")]        // the polymer tip is the rifle class's HP fallback
        [InlineData("modernarsenal:ammo-556-m193", "modernarsenal:ammo-rifle")]
        [InlineData("modernarsenal:ammo-762x51-match", "modernarsenal:ammo-rifle-match")]
        [InlineData("modernarsenal:ammocorroded-303", "modernarsenal:ammocorroded-rifle")]
        [InlineData("modernarsenal:casing-3006-worn", "modernarsenal:casing-rifle-worn")]
        [InlineData("modernarsenal:casing-38spl", "modernarsenal:casing-pistol")]
        [InlineData("modernarsenal:casing-45acp-tired", "modernarsenal:casing-pistol-tired")]
        [InlineData("modernarsenal:primer", "modernarsenal:primer-pistol")]
        [InlineData("modernarsenal:primer-largepistol", "modernarsenal:primer-pistol")]
        [InlineData("modernarsenal:primer-smallrifle", "modernarsenal:primer-rifle")]
        [InlineData("modernarsenal:primer-largerifle", "modernarsenal:primer-rifle")]
        [InlineData("modernarsenal:primer-shotshell", "modernarsenal:primer-shotshell")]  // unchanged classes keep their items
        [InlineData("modernarsenal:ammo-22lr-hp", "modernarsenal:ammo-22lr-hp")]
        [InlineData("modernarsenal:casing-22lr", "modernarsenal:casing-22lr")]
        [InlineData("modernarsenal:ammocorroded-12ga", "modernarsenal:ammocorroded-12ga")]
        [InlineData("modernarsenal:hull-12ga", "modernarsenal:hull-12ga")]
        [InlineData("modernarsenal:ammo-50bmg-ap", "modernarsenal:ammo-50bmg-ap")]
        [InlineData("modernarsenal:ammo-40mm", "modernarsenal:ammo-40mm")]
        [InlineData("modernarsenal:rustedgun-m4a1", "modernarsenal:rustedgun-m4a1")]
        [InlineData("modernarsenal:ammo-rifle-ap", "modernarsenal:ammo-rifle-ap")]       // already a class round
        [InlineData("game:ammo-9mm", "game:ammo-9mm")]                                   // other domains never
        [InlineData("ammo-9mm-sub", "ammo-pistol-sub")]                                  // a bare path
        public void LootAndTradeCodesBecomeClassItemsInASimpleAmmoWorld(string code, string expected)
        {
            Assert.Equal(expected, On().ConvertCode(code));
            Assert.Equal(code, Off().ConvertCode(code));
        }

        [Fact]
        public void EveryConvertedLootCodeExistsAsAnItem()
        {
            var items = ItemCodes();
            foreach (string f in new[] { "ruinloot.json", "rustedloot.json" })
                foreach (string code in Codes(File.ReadAllText(Path.Combine(Assets(), "config", f))))
                {
                    string c = On().ConvertCode(code);
                    if (Path0(c) is string p && (p.StartsWith("ammo") || p.StartsWith("casing") || p.StartsWith("primer"))) Assert.True(items.Contains(p), f + ": " + code + " -> " + c + " is no item");
                }
        }

        private static IEnumerable<string> Codes(string json) => System.Text.RegularExpressions.Regex.Matches(json, "\"(modernarsenal:[a-z0-9-]+)\"").Select(m => m.Groups[1].Value).Distinct();

        /// <summary>Every item path of the mod's item files (variant states expanded for the files with one variant group).</summary>
        private static HashSet<string> ItemCodes()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes"), "*.json", SearchOption.AllDirectories))
            {
                JObject o = JObject.Parse(File.ReadAllText(f));
                string code = (string)o["code"];
                var groups = (o["variantgroups"] ?? o["variantGroups"]) as JArray;
                if (groups == null || groups.Count == 0) set.Add(code);
                else if (groups.Count == 1) foreach (JToken s in groups[0]["states"]) set.Add(code + "-" + (string)s);
            }
            return set;
        }

        // ---------------------------------------------------------------- the class items

        [Fact]
        public void EveryClassHasItsRoundsCasesDiePrimerAndCorrodedRound()
        {
            var items = ItemCodes();
            foreach (SimpleAmmoClass c in Data().Classes.Values.Where(c => c.Reference != null))
            {
                foreach (string t in c.Types) Assert.Contains(t == "fmj" ? "ammo-" + c.Key : "ammo-" + c.Key + "-" + t, items);
                foreach (string s in new[] { "", "-worn", "-tired" }) Assert.Contains("casing-" + c.Key + s, items);
                Assert.Contains("casedie-" + c.Key, items);
                Assert.Contains("ammocorroded-" + c.Key, items);
                Assert.Contains(c.Primer, items);
                // the class item carries the class key, the type and its armour tier step; no load of its own
                JObject ap = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "itemtypes", "simpleammo", "ammo-" + c.Key + ".json")));
                Assert.Equal(c.Key, (string)ap["attributes"]["ammo"]["caliber"]);
                Assert.True((bool)ap["attributes"]["ammo"]["simpleClass"]);
                Assert.Null(ap["attributes"]["ammo"]["load"]);
                Assert.Equal("modernarsenal:casing-" + c.Key, (string)ap["attributes"]["ammo"]["casing"]);
            }
        }

        [Fact]
        public void EveryClassLoadCanBeHandloadedInBothPressesFromEveryWearTier()
        {
            var outputs = recipes.Value.Where(x => x.file.StartsWith("recipes/grid/simpleammo/")).Select(x => x.r.Output).ToList();
            foreach (SimpleAmmoClass c in Data().Classes.Values.Where(c => c.Reference != null))
            {
                foreach (string t in c.Types)
                    Assert.Equal(6, outputs.Count(o => o == (t == "fmj" ? "ammo-" + c.Key : "ammo-" + c.Key + "-" + t)));
                Assert.Contains("casing-" + c.Key, outputs);   // drawn in the class die
                Assert.Contains(c.Primer, outputs);
                Assert.Contains(recipes.Value, x => x.r.Output == "casedie-" + c.Key && x.file.StartsWith("recipes/smithing/"));
            }
        }

        // ---------------------------------------------------------------- the recipes of each mode

        private static SimpleAmmoRules Built(bool on) => SimpleAmmoRules.Build(Data(), on, recipes.Value.Select(x => x.r));

        [Fact]
        public void ASimpleAmmoWorldMakesOnlyClassRoundsForThePistolAndRifleGuns()
        {
            SimpleAmmoRules r = Built(true);
            var live = recipes.Value.Where(x => !r.IsRecipeInactive(x.r)).ToList();
            var dead = recipes.Value.Where(x => r.IsRecipeInactive(x.r)).ToList();
            foreach ((EraRecipe er, string file) in live)
            {
                string cal = SimpleAmmoRules.CaliberOfPath(er.Output);
                if (cal != null) Assert.False(r.HasClassItems(cal) && !r.IsClassKey(cal), file + " makes a per-caliber item of a class");
            }
            Assert.All(recipes.Value.Where(x => x.file.StartsWith("recipes/grid/simpleammo/") || x.file.EndsWith("casedie-pistol.json") || x.file.EndsWith("casedie-rifle.json")), x => Assert.False(r.IsRecipeInactive(x.r), x.file));
            // the .22, the shotgun and the .50 BMG keep their own handloading
            Assert.Contains(live, x => x.r.Output == "ammo-22lr");
            Assert.Contains(live, x => x.r.Output == "ammo-12ga-slug");
            Assert.Contains(live, x => x.r.Output == "ammo-50bmg-ap");
            Assert.Contains(live, x => x.r.Output == "hull-12ga");
            Assert.Contains(dead, x => x.r.Output == "ammo-556-ap");
            Assert.Contains(dead, x => x.r.Output == "casing-303");
            Assert.Contains(dead, x => x.r.Output == "casedie-45acp");
            Assert.Contains(dead, x => x.r.Output == "ammo-762x39" && x.file.Contains("steelcase"));
            // the per-size pistol and rifle primers only served the per-caliber reloads; the tools, compound and powder stay
            Assert.Equal(new[] { "primer", "primer-largepistol", "primer-largerifle", "primer-smallrifle" }, r.DerivedInactive.ToArray());
            foreach (string keep in new[] { "primer-shotshell", "primer-50bmg", "primingcompound", "reloadingpress", "crudepress", "bulletmould", "blackpowder", "casedie-22lr", "casedie-12ga", "casedie-50bmg" })
                Assert.False(r.IsInactive(keep), keep);
        }

        [Fact]
        public void AClassicWorldMakesNoClassItemAndLosesNothing()
        {
            SimpleAmmoRules r = Built(false);
            Assert.Empty(r.DerivedInactive);
            foreach ((EraRecipe er, string file) in recipes.Value)
            {
                bool classFile = file.StartsWith("recipes/grid/simpleammo/") || file.EndsWith("casedie-pistol.json") || file.EndsWith("casedie-rifle.json");
                Assert.True(classFile == r.IsRecipeInactive(er), file);
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void NoTwoLiveGridRecipesOfAModeShareALayout(bool on)
        {
            // the class primer recipe is the same craft as the per-size primer it replaces: only one of the two lives in a world
            SimpleAmmoRules r = Built(on);
            string Key(JToken i) => i == null ? "_" : string.Join("|", i["type"], i["code"], i["tags"]?.ToString(Formatting.None), i["allowedVariants"]?.ToString(Formatting.None));
            var seen = new Dictionary<string, string>();
            foreach (var (er, file) in recipes.Value.Where(x => x.file.StartsWith("recipes/grid/") && !r.IsRecipeInactive(x.r)).GroupBy(x => x.file).Select(g => g.First()))
            {
                JToken root = JToken.Parse(File.ReadAllText(Path.Combine(Assets(), file)));
                foreach (JObject rec in root is JArray a ? a.OfType<JObject>().ToList() : new List<JObject> { (JObject)root })
                {
                    string pattern = rec["ingredientPattern"]?.ToString();
                    if (pattern == null) continue;
                    var ings = (JObject)rec["ingredients"];
                    string sig = string.Join("/", pattern.Split(',', '\t').Select(row => string.Join(",", row.Select(c => c == '_' || c == ' ' ? "_" : Key(ings[c.ToString()])))));
                    Assert.False(seen.ContainsKey(sig), "same layout: " + file + " and " + (seen.TryGetValue(sig, out string o) ? o : ""));
                    seen[sig] = file;
                }
            }
        }

        // ---------------------------------------------------------------- ballistics: the gun's own load

        /// <summary>
        /// The design: a class round fires as the gun's own load. For every caliber of a class and every class load: the first native load of the type chain, or
        /// (none) the gun's standard load with the class load's multipliers. A rifle FMJ round is 5.56 M855 in the M4A1 and .30-06 M2 ball in the Garand.
        /// </summary>
        [Fact]
        public void AClassRoundFiresAsTheGunsOwnLoad()
        {
            HashSet<string> native = AmmoStates();
            JObject loads = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "config", "ballistics", "loads.json")));
            var loadCodes = new HashSet<string>(((JObject)loads["loads"]).Properties().Select(p => p.Name));
            SimpleAmmoRules r = On();
            string Resolve(string cal, string type) => r.TypeChain(type).Select(t => t == "fmj" ? "ammo-" + cal : "ammo-" + cal + "-" + t).FirstOrDefault(native.Contains);
            Assert.Equal("ammo-556", Resolve("556", "fmj"));
            Assert.Equal("ammo-3006", Resolve("3006", "fmj"));
            Assert.Equal("ammo-3030-tip", Resolve("3030", "hp"));
            Assert.Equal("ammo-762x51-match", Resolve("762x51", "match"));
            Assert.Null(Resolve("45acp", "ap"));     // never had one: the .45's standard load with the class AP's tier step and multipliers
            Assert.Null(Resolve("303", "inc"));
            foreach (SimpleAmmoClass c in Data().Classes.Values.Where(c => c.Reference != null))
                foreach (string cal in c.Calibers.Where(cal => native.Contains("ammo-" + cal)))
                {
                    Assert.Contains("ammo-" + cal, loadCodes);   // every gun of the class has its standard load to fall back on
                    foreach (string t in c.Types) { string hit = Resolve(cal, t); if (hit != null) Assert.Contains(hit, loadCodes); }
                }
        }

        [Fact]
        public void TheTypeChainAndTheReverseMappingAgree()
        {
            SimpleAmmoRules r = On();
            SimpleAmmoClass rifle = r.ClassOf("556");
            Assert.Equal(new[] { "hp", "tip" }, r.TypeChain("hp").ToArray());
            Assert.Equal(new[] { "ap" }, r.TypeChain("ap").ToArray());
            Assert.Equal("hp", r.ClassType(rifle, "tip"));
            Assert.Equal("fmj", r.ClassType(rifle, "m193"));
            Assert.Equal("fmj", r.ClassType(rifle, "brass"));
            Assert.Equal("old", r.ClassType(rifle, "old"));
            Assert.Equal("ap", r.ClassType(rifle, "ap"));
        }

        // ---------------------------------------------------------------- the era limit: a class is there when any allowed gun uses it

        [Fact]
        public void AClassAppearsWithTheEarliestGunOfAnyOfItsCalibers()
        {
            EraData era = JsonConvert.DeserializeObject<EraData>(File.ReadAllText(Path.Combine(Assets(), "config", "eras.json")));
            era.CaliberGroups = On().EraGroups();
            EraLimits e1918 = EraLimits.Direct(era, 1918);
            Assert.Equal(1915, e1918.CaliberYear("rifle"));    // the Lewis gun (.303)
            Assert.Equal(1924, e1918.CaliberYear("pistol"));   // the M1911A1
            Assert.False(e1918.IsBlocked("ammo-rifle-ap"));
            Assert.False(e1918.IsBlocked("casing-rifle"));
            Assert.True(e1918.IsBlocked("ammo-pistol"));
            Assert.True(e1918.IsBlocked("casedie-pistol"));
            Assert.False(EraLimits.Direct(era, 1945).IsBlocked("ammocorroded-pistol"));
        }

        // ---------------------------------------------------------------- starting kit, bridge

        [Fact]
        public void TheDefaultStartingKitIsUnchangedAndOtherKitsGetClassRounds()
        {
            List<StartKitEntry> kit = StartKit.DefaultItems();
            Assert.Same(kit, StartKit.AdaptToSimpleAmmo(kit, Off()));
            List<StartKitEntry> same = StartKit.AdaptToSimpleAmmo(kit, On());
            Assert.Equal(kit.Select(e => e.Code), same.Select(e => e.Code));   // the Marlin 39A and its .22 LR
            var era1918 = new List<StartKitEntry> { new StartKitEntry { Code = "modernarsenal:gun-smle", Quantity = 1, Loaded = 10 }, new StartKitEntry { Code = "modernarsenal:ammo-303", Quantity = 100 } };
            List<StartKitEntry> res = StartKit.AdaptToSimpleAmmo(era1918, On());
            Assert.Equal("modernarsenal:gun-smle", res[0].Code);
            Assert.Equal("modernarsenal:ammo-rifle", res[1].Code);
            Assert.Equal(100, res[1].Quantity);
        }

        [Fact]
        public void TheBridgeNamesTheCorrodedRoundsOfThisWorld()
        {
            string[] cals = CorrodedRounds.Calibers;
            var paths = cals.Select(CorrodedRounds.ItemPath).Concat(new[] { "ammocorroded-pistol", "ammocorroded-rifle" }).ToList();
            Assert.Equal(cals, BridgeRules.AmmoCalibers(cals, Off(), paths));
            Assert.Equal(cals, BridgeRules.AmmoCalibers(cals, null, paths));
            Assert.Equal(new[] { "pistol", "22lr", "12ga", "rifle", "50bmg" }, BridgeRules.AmmoCalibers(cals, On(), paths));
            // additive contract fields
            var tree = new TreeAttribute();
            BridgeRules.Fill(tree, new BridgeRules.Snapshot { SimpleAmmo = true, AmmoCalibers = new StringArrayAttribute(new[] { "pistol" }) });
            Assert.True(tree.GetBool("simpleAmmo"));
            Assert.Equal(new[] { "pistol" }, (tree["ammoCalibers"] as StringArrayAttribute).value);
            Assert.Equal(BridgeRules.ContractVersion, tree.GetInt("bridge"));
        }

        [Fact]
        public void TheQuiversCompatHoldsTheClassRounds()
        {
            string json = File.ReadAllText(Path.Combine(Assets(), "patches", "compat-quiversfork.json"));
            Assert.Contains("modernarsenal:ammo-pistol*", json);
            Assert.Contains("modernarsenal:ammo-rifle*", json);
        }

        [Fact]
        public void TradersSellTheClassRoundsWhereTheyWouldSellACalibers()
        {
            JArray ops = JArray.Parse(File.ReadAllText(Path.Combine(Assets(), "patches", "traders-simpleammo.json")));
            var codes = ops.Select(o => (string)o["value"]["code"]).ToList();
            Assert.Contains("modernarsenal:ammo-pistol", codes);
            Assert.Contains("modernarsenal:ammo-rifle", codes);
            Assert.All(codes, c => Assert.True(On().IsClassKey(SimpleAmmoRules.CaliberOfPath(Path0(c))), c));
            Assert.All(codes, c => Assert.True(Off().IsDirectlyInactive(Path0(c)), c));   // a classic world's trader filter drops them
        }
    }
}
