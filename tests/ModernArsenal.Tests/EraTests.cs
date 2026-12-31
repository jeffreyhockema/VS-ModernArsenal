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
    /// <summary>v052-era: the "Gun era" cap (config/eras.json, worldconfig.json, EraLimits, the starting kit under a cap).</summary>
    [Collection("ConfigWarnSink")]
    public class EraTests
    {
        private static string Root()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal"))) return d.FullName;
            throw new DirectoryNotFoundException("repo root");
        }
        private static string Assets() => Path.Combine(Root(), "ModernArsenal", "assets", "modernarsenal");

        private static readonly Lazy<EraData> data = new Lazy<EraData>(() => JsonConvert.DeserializeObject<EraData>(File.ReadAllText(Path.Combine(Assets(), "config", "eras.json"))));
        internal static EraData Data() => data.Value;

        private static string Path0(string code) { int c = code.IndexOf(':'); string d = c < 0 ? "modernarsenal" : code.Substring(0, c); return d == "modernarsenal" ? code.Substring(c + 1) : null; }

        private static string[] Alternatives(JToken ing)
        {
            string code = (string)ing["code"];
            if (code == null) return null;
            string p = Path0(code);
            if (p == null) return null;
            var allowed = ing["allowedVariants"] as JArray;
            if (p.Contains('*') && allowed != null && allowed.Count > 0) return allowed.Select(v => p.Replace("*", (string)v)).ToArray();
            return new[] { p };
        }

        /// <summary>The mod's grid and smithing recipes as the era filter sees them (placeholder outputs expanded over the ingredient's variants like the game's loader).</summary>
        private static readonly Lazy<(List<EraRecipe>, Dictionary<EraRecipe, string>)> real = new Lazy<(List<EraRecipe>, Dictionary<EraRecipe, string>)>(() => { var l = Load(out var f); return (l, f); });
        internal static List<EraRecipe> RealRecipes(out Dictionary<EraRecipe, string> files) { files = real.Value.Item2; return real.Value.Item1; }

        private static List<EraRecipe> Load(out Dictionary<EraRecipe, string> files)
        {
            var list = new List<EraRecipe>();
            files = new Dictionary<EraRecipe, string>();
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
                    string outPath = outCode == null ? null : Path0(outCode);
                    var outs = new List<string>();
                    if (outPath != null && outPath.Contains('{'))
                    {
                        JToken named = ings.FirstOrDefault(i => (string)i["name"] != null && outPath.Contains("{" + (string)i["name"] + "}"));
                        var vars = (named?["allowedVariants"] as JArray)?.Select(v => (string)v).ToList() ?? new List<string>();
                        foreach (string v in vars) outs.Add(outPath.Replace("{" + (string)named["name"] + "}", v));
                    }
                    else outs.Add(outPath);
                    foreach (string o in outs)
                    {
                        var er = new EraRecipe { Output = o };
                        foreach (JToken ing in ings) { string[] alt = Alternatives(ing); if (alt != null) er.Inputs.Add(alt); }
                        list.Add(er);
                        files[er] = Path.GetRelativePath(Assets(), f);
                    }
                }
            }
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes", "rustedgun"), "*.json"))   // restoring a rusted gun counts as a use of its parts
            {
                JObject o = JObject.Parse(File.ReadAllText(f));
                JToken rusted = o["attributes"]["rusted"];
                var er = EraRecipe.Restoration(((string)o["code"]).Substring("rustedgun-".Length), rusted["mechTiers"]?.Select(t => (string)t).ToArray(), (string)rusted["barrel"], rusted["barrelTiers"]?.Select(t => (string)t).ToArray());
                list.Add(er);
                files[er] = Path.GetRelativePath(Assets(), f);
            }
            return list;
        }

        private static EraLimits At(int cap) => EraLimits.Build(Data(), cap, RealRecipes(out _));

        // ---------------------------------------------------------------- the cap value

        [Theory]
        [InlineData(0, "0", 0)]
        [InlineData(0, "", 0)]
        [InlineData(0, null, 0)]
        [InlineData(0, "1945", 1945)]
        [InlineData(0, " 1970 ", 1970)]
        [InlineData(0, "banana", 0)]
        [InlineData(0, "-5", 0)]
        [InlineData(1918, "1990", 1918)]     // the server option wins
        [InlineData(-1, "1945", 0)]          // -1 = no limit whatever the world says
        [InlineData(1500, "0", 1500)]
        [InlineData(500, "0", 0)]            // not a year
        [InlineData(99999, "0", 3000)]
        public void CapIsResolvedFromTheServerOptionAndTheWorldSetting(int configured, string world, int expected)
            => Assert.Equal(expected, EraLimits.ResolveCap(configured, world));

        [Fact]
        public void ServerOptionDefaultsToFollowingTheWorldAndRoundTrips()
        {
            var c = new ArsenalConfig();
            Assert.Equal(0, c.EraLimit);
            c.EraLimit = 1945;
            Assert.Equal(1945, JsonConvert.DeserializeObject<ArsenalConfig>(JsonConvert.SerializeObject(c)).EraLimit);
        }

        // ---------------------------------------------------------------- the data

        [Fact]
        public void EveryGunItemHasAYearAndItsCaliberMatches()
        {
            EraData d = Data();
            var ids = new List<string>();
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes", "gun"), "*.json"))
            {
                JObject o = JObject.Parse(File.ReadAllText(f));
                string id = ((string)o["code"]).Substring("gun-".Length);
                ids.Add(id);
                Assert.True(d.Guns.ContainsKey(id), "config/eras.json has no entry for gun " + id);
                Assert.True(d.Guns[id].Year > 1850 && d.Guns[id].Year < 2030, id + " year");
                Assert.Equal((string)o["attributes"]["firearm"]["caliber"], d.Guns[id].Caliber);
            }
            foreach (string id in d.Guns.Keys) Assert.Contains(id, ids);   // no entry for a gun that does not exist
        }

        [Fact]
        public void EveryAttachmentAndGrenadeHasAYear()
        {
            EraData d = Data();
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "itemtypes", "attachment"), "*.json"))
            {
                string id = ((string)JObject.Parse(File.ReadAllText(f))["code"]).Substring("attachment-".Length);
                Assert.True(d.Attachments.ContainsKey(id), "config/eras.json has no entry for attachment " + id);
            }
            foreach (var a in d.Attachments) foreach (string g in a.Value.Fits) Assert.True(d.Guns.ContainsKey(g), a.Key + " fits unknown gun " + g);
            Assert.True(d.Items.ContainsKey("grenade-frag"));
            Assert.True(d.Items.ContainsKey("grenade-flash"));
            foreach (string g in d.StarterFallback) Assert.True(d.Guns.ContainsKey(g), "starterFallback: unknown gun " + g);
        }

        [Fact]
        public void WorldSettingTiersMatchTheDataAndAreTranslated()
        {
            EraData d = Data();
            JObject wc = JObject.Parse(File.ReadAllText(Path.Combine(Root(), "ModernArsenal", "worldconfig.json")));
            JObject attr = (JObject)((JArray)wc["worldConfigAttributes"]).Single(a => (string)a["code"] == EraSystem.WorldKey);
            Assert.Equal("dropdown", (string)attr["dataType"]);
            Assert.Equal("0", (string)attr["default"]);
            var values = attr["values"].Select(v => (string)v).ToList();
            Assert.Equal(new[] { "0" }.Concat(d.Tiers.Select(t => t.ToString())), values);
            var names = attr["names"].Select(v => (string)v).ToList();
            Assert.Equal(values.Count, names.Count);
            foreach (string lang in new[] { "en", "de", "es-es", "es-419", "fr", "pl", "pt-br", "ru", "zh-cn" })
            {
                JObject l = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "..", "game", "lang", "worldconfig-" + lang + ".json")));
                Assert.NotNull(l["worldattribute-" + EraSystem.WorldKey]);
                Assert.NotNull(l["worldattribute-" + EraSystem.WorldKey + "-desc"]);
                foreach (string n in names) Assert.NotNull(l["worldconfig-" + EraSystem.WorldKey + "-" + n]);
            }
        }

        [Fact]
        public void EveryTierAllowsAtLeastOneGunAndTheTiersAreStrictlyAscending()
        {
            EraData d = Data();
            Assert.Equal(d.Tiers.OrderBy(t => t).Distinct().ToList(), d.Tiers);
            int previous = 0;
            foreach (int tier in d.Tiers)
            {
                int n = d.Guns.Values.Count(g => g.Year <= tier);
                Assert.True(n > previous, "tier " + tier + " adds no gun");
                previous = n;
            }
        }

        // ---------------------------------------------------------------- years and the filter

        [Fact]
        public void NoCapBlocksNothing()
        {
            EraLimits none = At(0);
            Assert.False(none.HasCap);
            foreach (string g in Data().Guns.Keys) { Assert.False(none.IsBlocked("gun-" + g)); Assert.False(none.IsGunBlocked(g)); }
            Assert.False(none.IsBlocked("attachment-acog"));
            Assert.Empty(none.DerivedBlocked);
            Assert.False(EraLimits.Direct(Data(), 0).IsBlocked("gun-scarh"));
        }

        [Theory]
        [InlineData(1918, "gun-lewis", false)]
        [InlineData(1918, "gun-smle", false)]
        [InlineData(1918, "gun-bar", false)]
        [InlineData(1918, "gun-m1911", true)]
        [InlineData(1918, "rustedgun-m1911", true)]
        [InlineData(1918, "rustedgun-smle", false)]
        [InlineData(1945, "gun-marlin39a", false)]
        [InlineData(1945, "gun-marlin336", true)]
        [InlineData(1945, "modernarsenal:gun-ak47", true)]
        [InlineData(1945, "game:gun-ak47", false)]       // another domain is never ours
        [InlineData(1970, "gun-mp5", false)]
        [InlineData(1970, "gun-spas12", true)]
        [InlineData(1990, "gun-m9", false)]
        [InlineData(1990, "gun-m4a1", true)]
        [InlineData(1990, "grenade-flash", false)]
        [InlineData(1970, "grenade-flash", true)]
        [InlineData(1970, "grenade-frag", false)]
        [InlineData(1945, "grenade-frag", true)]
        [InlineData(1945, "gun-mp40", false)]           // 0.600 pre.1: the MP40 (1940)
        [InlineData(1925, "gun-mp40", true)]
        [InlineData(1925, "rustedgun-mp40", true)]       // not in loot past the cap (as rustedgun-m1911 at 1918)
        public void GunsAndGrenadesFollowTheirYear(int cap, string code, bool blocked) => Assert.Equal(blocked, At(cap).IsBlocked(code));

        [Theory]
        [InlineData(1918, "ammo-303", false)]
        [InlineData(1918, "ammo-303-ap", false)]
        [InlineData(1918, "ammocorroded-3006", false)]
        [InlineData(1918, "ammo-45acp", true)]            // the first .45 gun is the 1924 M1911A1
        [InlineData(1918, "ammo-22lr", true)]
        [InlineData(1918, "casing-22lr", true)]
        [InlineData(1945, "ammo-22lr", false)]
        [InlineData(1945, "casing-38spl", false)]         // the .357 revolver fires .38 Special (1935)
        [InlineData(1945, "ammo-357-38spl", false)]
        [InlineData(1945, "ammo-762x39", true)]
        [InlineData(1945, "hull-12ga-worn", false)]       // the Winchester Model 21 (1931) fires 12 gauge
        [InlineData(1970, "ammo-40mm", false)]            // the M79 (1961)
        [InlineData(1945, "ammo-40mm", true)]
        [InlineData(1945, "ammo-rocket", true)]
        [InlineData(1970, "ammo-556", true)]              // the M249 (1984) is the first 5.56 gun
        [InlineData(1990, "ammo-556", false)]
        [InlineData(1990, "casedie-762x51", true)]        // M40A3 2001 and SCAR-H 2007
        [InlineData(1900, "gunpart-lens", true)]          // only the optics use lenses, the first is the 1908 scope
        [InlineData(1918, "gunpart-lens", false)]
        [InlineData(1900, "gunpart-grip", true)]          // every gun uses a grip: none is allowed before 1915
        [InlineData(1918, "gunpart-grip", false)]
        [InlineData(1945, "ammo-9mm", false)]            // 0.600 pre.1: the MP40 (1940) is the first 9 mm gun (was the MP5, 1966)
        [InlineData(1925, "ammo-9mm", true)]
        public void AmmunitionPartsAndToolsThatOnlyServeCappedGunsAreBlocked(int cap, string code, bool blocked) => Assert.Equal(blocked, At(cap).IsBlocked(code));

        [Theory]
        [InlineData(1925, "attachment-drum50", true)]     // the drum is 1921 but it fits only the Thompson (1928)
        [InlineData(1945, "attachment-drum50", false)]
        [InlineData(1945, "attachment-scope", false)]
        [InlineData(1918, "attachment-scope", false)]
        [InlineData(1918, "attachment-suppressor", false)]
        [InlineData(1918, "attachment-extmag", true)]
        [InlineData(1970, "attachment-bayonet-6kh2", false)]
        [InlineData(1945, "attachment-bayonet-6kh2", true)]
        [InlineData(1990, "attachment-m203", true)]       // fits the M4A1 only (1994)
        [InlineData(1990, "attachment-reddot", false)]
        [InlineData(1990, "attachment-acog", true)]
        [InlineData(1970, "attachment-laser", true)]
        public void AttachmentsFollowTheirYearAndNeverPrecedeTheirGun(int cap, string code, bool blocked) => Assert.Equal(blocked, At(cap).IsBlocked(code));

        [Fact]
        public void EveryGunRecipeIsBlockedExactlyWhenTheGunIsPastTheCap()
        {
            EraData d = Data();
            List<EraRecipe> recipes = RealRecipes(out _);
            Assert.Equal(d.Guns.Count - 1, recipes.Count(r => r.Output != null && r.Output.StartsWith("gun-")));   // v0.700: the sawn-off has no recipe, it is a Model 21 cut down at the bench
            foreach (int cap in new[] { 1900, 1918, 1930, 1945, 1970, 1990, 2030 })
            {
                EraLimits era = EraLimits.Build(d, cap, recipes);
                foreach (EraRecipe r in recipes.Where(r => r.Output != null && r.Output.StartsWith("gun-")))
                    Assert.Equal(d.Guns[r.Output.Substring(4)].Year > cap, era.IsRecipeBlocked(r));
            }
        }

        [Fact]
        public void AnAllowedGunNeverNeedsABlockedPartAndABlockedItemIsNeverMadeByAnAllowedRecipe()
        {
            EraData d = Data();
            List<EraRecipe> recipes = RealRecipes(out Dictionary<EraRecipe, string> files);
            foreach (int cap in d.Tiers.Concat(new[] { 1930 }))
            {
                EraLimits era = EraLimits.Build(d, cap, recipes);
                foreach (EraRecipe r in recipes)
                {
                    if (era.IsRecipeBlocked(r)) continue;
                    // an allowed recipe: its output is allowed, and every ingredient has at least one allowed alternative
                    if (r.Output != null) Assert.False(era.IsBlocked(r.Output), files[r] + " makes the blocked " + r.Output + " at " + cap);
                    foreach (string[] slot in r.Inputs) Assert.Contains(slot, alt => !era.IsBlocked(alt) || alt.Contains('*'));
                    // a gun recipe's concrete parts are all allowed
                    if (r.Output != null && r.Output.StartsWith("gun-"))
                        foreach (string[] slot in r.Inputs) foreach (string alt in slot) Assert.False(era.IsBlocked(alt), r.Output + " needs the blocked " + alt + " at " + cap);
                }
            }
        }

        [Fact]
        public void TheEarliestTierKeepsTheRecipesOfItsGunsWorkable()
        {
            EraLimits era = At(1918);
            List<EraRecipe> recipes = RealRecipes(out Dictionary<EraRecipe, string> files);
            var allowedGuns = recipes.Where(r => r.Output != null && r.Output.StartsWith("gun-") && !era.IsRecipeBlocked(r)).Select(r => r.Output).OrderBy(s => s).ToList();
            Assert.Equal(new[] { "gun-bar", "gun-lewis", "gun-smle" }, allowedGuns);
            // the .303 and .30-06 handloading chains survive, the .22 and 12 gauge chains do not
            Assert.Contains(recipes, r => r.Output == "ammo-303" && !era.IsRecipeBlocked(r));
            Assert.Contains(recipes, r => r.Output == "ammo-3006-ap" && !era.IsRecipeBlocked(r));
            Assert.DoesNotContain(recipes, r => r.Output != null && r.Output.StartsWith("ammo-22lr") && !era.IsRecipeBlocked(r));
            Assert.DoesNotContain(recipes, r => r.Output != null && r.Output.StartsWith("ammo-12ga") && !era.IsRecipeBlocked(r));
            Assert.DoesNotContain(recipes, r => r.Output != null && r.Output.StartsWith("attachment-acog") && !era.IsRecipeBlocked(r));
            Assert.DoesNotContain(recipes, r => r.Output == "grenade-frag" && !era.IsRecipeBlocked(r));
            // the shared tools and the parts of the allowed guns stay
            Assert.False(era.IsBlocked("reloadingpress"));
            Assert.False(era.IsBlocked("bulletmould"));
            Assert.False(era.IsBlocked("gunpart-mechanism-iron"));
            Assert.False(era.IsBlocked("gunpart-barrellong-steel"));
            Assert.False(era.IsBlocked("primer-largerifle"));
            Assert.True(era.IsBlocked("primer-shotshell"));
            // the pull-down of a blocked caliber's corroded round is gone, the .303 one stays
            Assert.Contains(recipes, r => r.Output == null && r.Inputs.Any(s => s.Contains("ammocorroded-303")) && !era.IsRecipeBlocked(r));
            Assert.Contains(recipes, r => r.Output == null && r.Inputs.Any(s => s.Contains("ammocorroded-12ga")) && era.IsRecipeBlocked(r));
        }

        [Fact]
        public void BuildingTheFilterIsFast()
        {
            List<EraRecipe> recipes = RealRecipes(out _);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            EraLimits.Build(Data(), 1945, recipes);
            Assert.True(sw.ElapsedMilliseconds < 1500, "Build took " + sw.ElapsedMilliseconds + " ms");
        }

        [Fact]
        public void PartsForRestoringARustedGunPastTheCapStayCraftable()
        {
            foreach (int cap in Data().Tiers)
            {
                EraLimits era = At(cap);
                List<EraRecipe> recipes = RealRecipes(out _);
                // every rusted gun is restorable, so its mechanism and barrel parts are never blocked, whatever the gun's year
                foreach (EraRecipe r in recipes.Where(r => r.Output != null && r.Output.StartsWith("restore-")))
                {
                    Assert.False(era.IsRecipeBlocked(r), r.Output + " at " + cap);
                    foreach (string[] slot in r.Inputs) foreach (string alt in slot) Assert.False(era.IsBlocked(alt), alt + " at " + cap);
                }
                // yet the capped gun's own recipe stays removed, and so does its new rusted loot
                if (cap < 1961) { Assert.True(era.IsGunBlocked("m79")); Assert.True(era.IsBlocked("rustedgun-m79")); Assert.True(era.IsRecipeBlocked(recipes.First(r => r.Output == "gun-m79"))); }
            }
            Assert.False(At(1918).IsBlocked("gunpart-launchtube-steel"));
            Assert.False(At(1918).IsBlocked("gunpart-mechanism-steel"));
        }

        [Fact]
        public void OtherDomainsAndUnknownItemsAreNeverBlocked()
        {
            EraLimits era = At(1918);
            Assert.False(era.IsBlocked("game:ingot-iron"));
            Assert.False(era.IsBlocked("gunkit"));
            Assert.False(era.IsBlocked("gunsling"));
            Assert.False(era.IsBlocked("gun-notaguninthedata"));
            Assert.False(era.IsBlocked(null));
            Assert.False(era.IsBlocked(""));
            Assert.False(era.IsGunBlocked("notagun"));
        }

        [Theory]
        [InlineData("gunpart-barrelshort-*", "gunpart-barrelshort-iron", true)]
        [InlineData("gunpart-barrelshort-*", "gunpart-barrellong-iron", false)]
        [InlineData("gunpart-grip", "gunpart-grip", true)]
        [InlineData("gunpart-grip", "gunpart-grip-x", false)]
        public void WildcardMatching(string pattern, string path, bool expected) => Assert.Equal(expected, EraLimits.Matches(pattern, path));

        [Fact]
        public void ADeadEndItemIsOnlyBlockedWhenEveryRecipeThatUsesItIsDead()
        {
            // a toy graph: widget -> old gun and new gun; sprocket -> new gun only; gadget -> nothing
            var data = new EraData();
            data.Guns["old"] = new EraGunData { Year = 1900, Caliber = "a" };
            data.Guns["new"] = new EraGunData { Year = 1990, Caliber = "b" };
            var recipes = new List<EraRecipe>
            {
                new EraRecipe { Output = "gun-old", Inputs = { new[] { "widget" } } },
                new EraRecipe { Output = "gun-new", Inputs = { new[] { "widget" }, new[] { "sprocket" } } },
                new EraRecipe { Output = "widget", Inputs = { new[] { "ore" } } },
                new EraRecipe { Output = "sprocket", Inputs = { new[] { "ore" } } },
                new EraRecipe { Output = "gadget", Inputs = { new[] { "ore" } } },
            };
            EraLimits era = EraLimits.Build(data, 1950, recipes);
            Assert.True(era.IsBlocked("gun-new"));
            Assert.False(era.IsBlocked("gun-old"));
            Assert.False(era.IsBlocked("widget"));   // the old gun still needs it
            Assert.True(era.IsBlocked("sprocket"));  // only the new gun does
            Assert.False(era.IsBlocked("gadget"));   // used by nothing: not a gun part
            Assert.False(era.IsBlocked("ore"));      // the ore is used by the allowed widget
            Assert.True(era.IsRecipeBlocked(recipes[3]));   // making a sprocket needs nothing blocked but its output is
            Assert.False(era.IsRecipeBlocked(recipes[2]));
            Assert.Equal(new[] { "sprocket" }, era.DerivedBlocked);
        }

        // ---------------------------------------------------------------- the starting kit

        private static bool AllUsable(string id) => true;

        [Fact]
        public void DefaultKitIsUntouchedWhenTheMarlinIsAllowed()
        {
            foreach (int cap in new[] { 0, 1945, 1970, 1990 })
            {
                List<StartKitEntry> kit = StartKit.DefaultItems();
                var notes = new List<string>();
                List<StartKitEntry> r = StartKit.AdaptToEra(kit, At(cap), AllUsable, notes);
                Assert.Equal(kit.Select(e => e.ToString()), r.Select(e => e.ToString()));
                Assert.Empty(notes);
            }
        }

        [Fact]
        public void DefaultKitFallsBackToTheSmleWithPointThreeOhThreeRoundsUnderThe1918Cap()
        {
            var notes = new List<string>();
            List<StartKitEntry> r = StartKit.AdaptToEra(StartKit.DefaultItems(), At(1918), AllUsable, notes);
            Assert.Equal(2, r.Count);
            Assert.Equal("modernarsenal:gun-smle", r[0].Code);
            Assert.Equal(19, r[0].Loaded);            // clamped to the SMLE's 10-round magazine when the stack is built
            Assert.Equal(0.5f, r[0].Durability);
            Assert.Equal("modernarsenal:ammo-303", r[1].Code);
            Assert.Equal(100, r[1].Quantity);
            Assert.Single(notes);
            Assert.Contains("marlin39a", notes[0]);
            Assert.Contains("smle", notes[0]);
        }

        [Fact]
        public void KitSkipsTheGunWhenNoFallbackIsAllowedOrUsableAndDropsItsRounds()
        {
            // the first fallback is disabled by the server: the next one is used
            List<StartKitEntry> r = StartKit.AdaptToEra(StartKit.DefaultItems(), At(1918), id => id != "smle", null);
            Assert.Equal("modernarsenal:gun-bar", r[0].Code);
            Assert.Equal("modernarsenal:ammo-3006", r[1].Code);
            // nothing usable: the gun goes, and the .22 rounds (past the cap too) go with it
            var notes = new List<string>();
            r = StartKit.AdaptToEra(StartKit.DefaultItems(), At(1918), id => false, notes);
            Assert.Empty(r);
            Assert.Equal(2, notes.Count);
        }

        [Fact]
        public void KitDropsOtherCappedItemsButKeepsForeignOnes()
        {
            var kit = new List<StartKitEntry>
            {
                new StartKitEntry { Code = "game:apple", Quantity = 3 },
                new StartKitEntry { Code = "modernarsenal:attachment-acog", Quantity = 1 },
                new StartKitEntry { Code = "modernarsenal:ammo-303-ap", Quantity = 10 },
                new StartKitEntry { Code = "gun-thompson", Quantity = 1, Loaded = 20 },
            };
            List<StartKitEntry> r = StartKit.AdaptToEra(kit, At(1945), AllUsable, null);
            Assert.Equal(new[] { "game:apple", "modernarsenal:ammo-303-ap", "gun-thompson" }, r.Select(e => e.Code));
            Assert.Same(kit, StartKit.AdaptToEra(kit, At(0), AllUsable, null));
            Assert.Null(StartKit.AdaptToEra(null, At(1945), AllUsable, null));
        }
    }
}
