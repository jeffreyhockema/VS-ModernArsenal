using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ModernArsenal.Bridge;
using ModernArsenal.Explosives;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Server;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v07-bridge: the cross-mod bridge (query tree, noise event), corroded rounds (misfire roll, pull-down, loot) and the blast guard.</summary>
    public class BridgeV07Tests
    {
        // ---------------------------------------------------------------- the query tree
        [Theory]
        [InlineData("m1911", "m1911")]
        [InlineData("gun-m1911", "m1911")]
        [InlineData("  GUN-Barrett ", "barrett")]
        [InlineData("modernarsenal:gun-m4a1", "m4a1")]
        [InlineData("Barrett", "barrett")]
        public void GunIdsAreNormalisedToTheIdOfGunDashId(string raw, string expected) => Assert.Equal(expected, BridgeRules.NormalizeGunId(raw));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("gun-")]
        public void EmptyGunIdsAreDropped(string raw) => Assert.Null(BridgeRules.NormalizeGunId(raw));

        [Fact]
        public void NormalizeAllKeepsOrderAndDropsDuplicatesAndBlanks()
            => Assert.Equal(new[] { "barrett", "m1911" }, BridgeRules.NormalizeAll(new List<string> { "Barrett", "gun-barrett", "", null, "gun-m1911" }));

        [Fact]
        public void TheTreeIsFilledWithEveryContractField()
        {
            var snap = new BridgeRules.Snapshot
            {
                Version = "0.510.0-pre.1", RustedLoot = true, LootMult = 1.5f, CorrodedAmmo = true, AmmoLootMult = 0.5f, AmmoTypesOn = false,
                DisabledGuns = new StringArrayAttribute(new[] { "m1911", "barrett" }),
                Calibers = new StringArrayAttribute(CorrodedRounds.Calibers),
            };
            var tree = new TreeAttribute();
            tree.SetInt("keep", 7);   // the sender's own entries stay
            BridgeRules.Fill(tree, snap);
            Assert.Equal(1, tree.GetInt("bridge"));
            Assert.Equal("0.510.0-pre.1", tree.GetString("version"));
            Assert.True(tree.GetBool("rustedLoot"));
            Assert.Equal(1.5f, tree.GetFloat("lootMult"));
            Assert.Equal(new[] { "m1911", "barrett" }, ((StringArrayAttribute)tree["disabledGuns"]).value);
            Assert.Equal(33, tree.GetInt("guns"));   // 0.600.0-pre.1: + PPSh-41, MP40, Mosin, SVD, Kar98k; 0.700.0-pre.1: + sawn-off, TT-33, MG 42
            Assert.Equal(16, ((StringArrayAttribute)tree["calibers"]).value.Length);   // v052-303: + .303; 0.600.0-pre.1: + 7.62x25, + 7.62x54R, + 7.92x57
            Assert.True(tree.GetBool("corrodedAmmo"));
            Assert.Equal(0.5f, tree.GetFloat("ammoLootMult"));   // 0.510 additions
            Assert.False(tree.GetBool("ammoTypes", true));
            Assert.Equal(7, tree.GetInt("keep"));
        }

        [Fact]
        public void AnEmptySnapshotStillAnswersAndNullsAreIgnored()
        {
            var tree = new TreeAttribute();
            BridgeRules.Fill(tree, new BridgeRules.Snapshot());
            Assert.Equal(1, tree.GetInt("bridge"));
            Assert.False(tree.GetBool("corrodedAmmo"));
            Assert.Equal(1f, tree.GetFloat("ammoLootMult"));   // defaults of the 0.510 additions = the config defaults
            Assert.True(tree.GetBool("ammoTypes"));
            BridgeRules.Fill(null, new BridgeRules.Snapshot());
            BridgeRules.Fill(tree, null);
        }

        [Fact]
        public void CalibersAreTheCorrodedItemsThatExistInContractOrder()
        {
            string[] paths = { "ammocorroded-556", "ammo-9mm", "ammocorroded-9mm", "gun-m4a1", "ammocorroded-bogus" };
            Assert.Equal(new[] { "9mm", "556" }, BridgeRules.CalibersFrom(paths));
            Assert.False(BridgeRules.AllCorroded(BridgeRules.CalibersFrom(paths)));
            Assert.True(BridgeRules.AllCorroded(BridgeRules.CalibersFrom(CorrodedRounds.Calibers.Select(CorrodedRounds.ItemPath))));
            Assert.Equal(16, CorrodedRounds.Calibers.Length);   // v052-303: "303" appended (additive); 0.600.0-pre.1: "762x25", then "762x54r", then "792x57"
            Assert.Equal("303", CorrodedRounds.Calibers[12]);
            Assert.Equal("762x25", CorrodedRounds.Calibers[13]);
            Assert.Equal("762x54r", CorrodedRounds.Calibers[14]);
            Assert.Equal("792x57", CorrodedRounds.Calibers[15]);
        }

        [Fact]
        public void TheDisabledListIsCachedUntilItChanges()
        {
            var cache = new BridgeRules.DisabledCache();
            var src = new List<string> { "GUN-M1911" };
            StringArrayAttribute a = cache.Get(src);
            Assert.Equal(new[] { "m1911" }, a.value);
            Assert.Same(a, cache.Get(src));   // no new allocation while unchanged
            src.Add("barrett");
            StringArrayAttribute b = cache.Get(src);
            Assert.NotSame(a, b);
            Assert.Equal(new[] { "m1911", "barrett" }, b.value);
            Assert.Empty(cache.Get(null).value);
        }

        // ---------------------------------------------------------------- the noise event
        [Fact]
        public void ExplosionRadiiFollowTheContractTimesNoiseRadiusMult()
        {
            Assert.Equal(64f, BridgeNoise.ExplosionRadius(BridgeNoise.Blast.Frag, 1f));
            Assert.Equal(48f, BridgeNoise.ExplosionRadius(BridgeNoise.Blast.Flash, 1f));
            Assert.Equal(72f, BridgeNoise.ExplosionRadius(BridgeNoise.Blast.Grenade40, 1f));
            Assert.Equal(90f, BridgeNoise.ExplosionRadius(BridgeNoise.Blast.Rocket, 1f));
            Assert.Equal(180f, BridgeNoise.ExplosionRadius(BridgeNoise.Blast.Rocket, 2f));
            Assert.Equal(0f, BridgeNoise.ExplosionRadius(BridgeNoise.Blast.Frag, -1f));
            Assert.Equal(0f, BridgeNoise.ExplosionRadius(BridgeNoise.Blast.Frag, float.NaN));
        }

        [Fact]
        public void ExplosionsAreKindExplosionAndFlashesAreKindFlash()
        {
            Assert.Equal("explosion", BridgeNoise.KindOf(BridgeNoise.Blast.Frag));
            Assert.Equal("explosion", BridgeNoise.KindOf(BridgeNoise.Blast.Rocket));
            Assert.Equal("explosion", BridgeNoise.KindOf(BridgeNoise.Blast.Grenade40));
            Assert.Equal("flash", BridgeNoise.KindOf(BridgeNoise.Blast.Flash));
        }

        [Fact]
        public void TheNoiseTreeCarriesEveryContractField()
        {
            TreeAttribute t = BridgeNoise.BuildTree(10.5, 64, -3.25, 120f, true, BridgeNoise.KindLaunch, 4242L, "modernarsenal:gun-m79");
            Assert.Equal(10.5, t.GetDouble("x"));
            Assert.Equal(64.0, t.GetDouble("y"));
            Assert.Equal(-3.25, t.GetDouble("z"));
            Assert.Equal(120f, t.GetFloat("radius"));
            Assert.True(t.GetBool("suppressed"));
            Assert.Equal("launch", t.GetString("kind"));
            Assert.Equal(4242L, t.GetLong("entityId"));
            Assert.Equal("modernarsenal:gun-m79", t.GetString("item"));
            Assert.Contains("kind=launch", BridgeNoise.Describe(t));
        }

        [Fact]
        public void TheShotRadiusIsTheOneNoiseAggroUsesAndSuppressedFlowsThrough()
        {
            // BridgeNoise.PushShot = NoiseAggro.RadiusOf + Push, shared by the real shot code and /arsenal noisetest
            FirearmStats st = FirearmStats.Compute(Make.Gun("m4a1", "{\"damage\":5,\"noiseRadius\":90}"), null);
            Assert.Equal(st.NoiseRadius, NoiseAggro.RadiusOf(st, null));
        }

        [Fact]
        public void NoisetestRejectsAnUnknownKindWithoutPushing()
        {
            IWorldAccessor world = DispatchProxy.Create<IWorldAccessor, NullProxy>();
            Assert.NotNull(BridgeTestCommand.Fire(world, new Vec3d(0, 0, 0), "banana", false, 0));
            Assert.Null(BridgeNoise.Last);
        }

        // ---------------------------------------------------------------- corroded rounds
        [Fact]
        public void TheMisfireRollIsDeterministicFromTheServerSeed()
        {
            int seed = BallisticRng.ShotSeed(77L, 123456, 9);   // shooter, server salt, server shot index
            double a = CorrodedRounds.Roll(seed);
            Assert.Equal(a, CorrodedRounds.Roll(seed));
            Assert.InRange(a, 0.0, 1.0);
            Assert.Equal(CorrodedRounds.Misfires(seed, 0.15f), CorrodedRounds.Misfires(seed, 0.15f));
            Assert.NotEqual(CorrodedRounds.Roll(BallisticRng.ShotSeed(77L, 123456, 10)), a);   // the next shot rolls again
        }

        [Fact]
        public void TheMisfireRateMatchesTheChanceAndTheEdgesAreExact()
        {
            int n = 40000, hit = 0;
            for (int i = 0; i < n; i++) if (CorrodedRounds.Misfires(BallisticRng.ShotSeed(5L, 99, i), CorrodedRounds.DefaultMisfireChance)) hit++;
            Assert.InRange(hit / (double)n, 0.14, 0.16);
            Assert.False(CorrodedRounds.Misfires(1, 0f));
            Assert.False(CorrodedRounds.Misfires(1, float.NaN));
            Assert.True(CorrodedRounds.Misfires(1, 1f));
            Assert.Equal(CorrodedRounds.DefaultMisfireChance, CorrodedRounds.Sanitize(float.NaN));
            Assert.Equal(1f, CorrodedRounds.Sanitize(7f));
            Assert.Equal(0f, CorrodedRounds.Sanitize(-1f));
        }

        [Fact]
        public void TheOldTypeIsKnownAndFliesLikeTheStandardLoad()
        {
            Assert.Equal("old", AmmoTypes.Normalize("OLD"));
            Assert.True(CorrodedRounds.IsCorroded(AmmoTypes.Normalize("old")));
            Assert.Equal("ammo-9mm", Ballistics.AmmoCode("9mm", "old"));
            Assert.Equal("ammo-9mm-hp", Ballistics.AmmoCode("9mm", "hp"));
        }

        [Fact]
        public void CorrodedLootBecomesPlainRoundsWhenAmmoTypesAreOff()
        {
            Assert.Equal("modernarsenal:ammocorroded-9mm", CorrodedRounds.LootCode("modernarsenal:ammocorroded-9mm", true));
            Assert.Equal("modernarsenal:ammo-9mm", CorrodedRounds.LootCode("modernarsenal:ammocorroded-9mm", false));
            Assert.Equal("modernarsenal:casing-9mm", CorrodedRounds.LootCode("modernarsenal:casing-9mm", false));
            Assert.Null(CorrodedRounds.LootCode(null, false));
        }

        // ---------------------------------------------------------------- the pull-down recipes (generated: tools/datagen/gen-v07-bridge.js)
        private static string Assets()
        {
            for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string p = Path.Combine(d.FullName, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(p)) return p;
            }
            throw new DirectoryNotFoundException("assets not found");
        }

        private static JObject Pull(string cal) => JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "recipes", "grid", "pulldown", cal + ".json")));

        [Theory]
        [InlineData("9mm", 1, 1, "casing-9mm-worn")]
        [InlineData("45acp", 1, 2, "casing-45acp-worn")]
        [InlineData("357", 1, 1, "casing-357-worn")]
        [InlineData("3030", 1, 1, "casing-3030-worn")]
        [InlineData("3006", 1, 1, "casing-3006-worn")]
        [InlineData("556", 1, 1, "casing-556-worn")]
        [InlineData("762x51", 1, 1, "casing-762x51-worn")]
        [InlineData("50ae", 1, 2, "casing-50ae-worn")]
        [InlineData("50bmg", 1, 4, "casing-50bmg-worn")]
        [InlineData("12ga", 1, 3, "hull-12ga-worn")]   // exception: a worn HULL
        public void NormalCalibersGiveOneWornCasingAndLeadByBulletWeight(string cal, int roundsIn, int lead, string returned)
        {
            JObject r = Pull(cal);
            Assert.Equal("game:metalbit-lead", (string)r["output"]["code"]);
            Assert.Equal(lead, (int)r["output"]["quantity"]);
            JToken round = r["ingredients"]["R"];
            Assert.Equal("modernarsenal:ammocorroded-" + cal, (string)round["code"]);
            Assert.Equal(roundsIn, (int?)round["quantity"] ?? 1);
            Assert.Equal("modernarsenal:" + returned, (string)round["returnedStack"]["code"]);
            Assert.True((bool)r["ingredients"]["K"]["isTool"]);
        }

        [Fact]
        public void TheRimfireGivesLeadAndItsSpentRimfireCasesFromFourRounds()
        {
            // v051-bridge: the .22 LR gives back its four spent rimfire cases (casing-22lr: never reloadable, they melt down to brass), not a reloadable case
            JObject r = Pull("22lr");
            Assert.Equal(4, (int)r["ingredients"]["R"]["quantity"]);
            Assert.Equal("modernarsenal:casing-22lr", (string)r["ingredients"]["R"]["returnedStack"]["code"]);
            Assert.Equal(4, (int)r["ingredients"]["R"]["returnedStack"]["quantity"]);
            Assert.Equal(1, (int)r["output"]["quantity"]);
            Assert.Equal("game:metalbit-lead", (string)r["output"]["code"]);
        }

        [Fact]
        public void ThePulledRimfireCaseIsNeverAnIngredientOfALoadingRecipe()
        {
            string grid = Path.Combine(Assets(), "recipes", "grid");
            foreach (string f in Directory.GetFiles(grid, "*.json", SearchOption.AllDirectories))
            {
                if (f.Contains(Path.DirectorySeparatorChar + "pulldown" + Path.DirectorySeparatorChar)) continue;
                Assert.DoesNotContain("modernarsenal:casing-22lr", File.ReadAllText(f));
            }
        }

        [Fact]
        public void APullDownGivesComponentsNeverACartridge()
        {
            // 0.510 ammo chain: no recipe makes a finished round; the pull-down gives lead and a case (or scrap), nothing else
            foreach (string c in CorrodedRounds.Calibers)
            {
                JObject r = Pull(c);
                Assert.Equal("game:metalbit-lead", (string)r["output"]["code"]);
                string ret = (string)r["ingredients"]["R"]["returnedStack"]?["code"];
                Assert.True(ret == null || ret.StartsWith("modernarsenal:casing-") || ret.StartsWith("modernarsenal:hull-") || ret == "game:metalbit-iron", c + ": " + ret);
                Assert.Equal(2, ((JObject)r["ingredients"]).Count);   // round + knife only
            }
        }

        [Fact]
        public void TheSteelCasedRoundGivesLeadPlusScrapAndNoCasing()
        {
            JObject r = Pull("762x39");
            Assert.Equal("game:metalbit-iron", (string)r["ingredients"]["R"]["returnedStack"]["code"]);
            Assert.Equal("game:metalbit-lead", (string)r["output"]["code"]);
        }

        [Fact]
        public void EveryCorrodedCaliberHasARecipeAndALootEntry()
        {
            string loot = File.ReadAllText(Path.Combine(Assets(), "config", "rustedloot.json"));
            foreach (string c in CorrodedRounds.Calibers)
            {
                Assert.True(File.Exists(Path.Combine(Assets(), "recipes", "grid", "pulldown", c + ".json")), c);
                Assert.Contains("modernarsenal:ammocorroded-" + c, loot);
            }
            Assert.DoesNotContain("\"modernarsenal:ammo-9mm\"", loot);   // the corroded ammo group switched over
        }

        [Fact]
        public void EveryRoundInRuinLootIsACorrodedRoundThatExists()
        {
            // v051-bridge: vessels, the gun / part bundles (companions) and the chest lists all give corroded rounds; every caliber they use has its item
            JObject items = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "itemtypes", "ammocorroded.json")));
            var states = new HashSet<string>(items["variantgroups"][0]["states"].Select(s => (string)s));
            var codes = new List<string>();
            JObject vessels = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "config", "rustedloot.json")));
            foreach (JToken e in vessels.SelectTokens("$..entries[*].code")) codes.Add((string)e);
            JObject chests = JObject.Parse(File.ReadAllText(Path.Combine(Assets(), "config", "ruinloot.json")));
            foreach (JToken e in chests.SelectTokens("$.randomizers.*[*].code")) codes.Add((string)e);
            Assert.Contains("modernarsenal:ammocorroded-22lr", codes);
            Assert.Equal("modernarsenal:ammocorroded-22lr", (string)vessels["companions"]["modernarsenal:rustedgun-marlin39a"][0]["entries"][0]["code"]);   // a rusted 39A brings corroded .22
            int rounds = 0;
            foreach (string code in codes)
            {
                string path = code.Substring(code.IndexOf(':') + 1);
                Assert.False(path.StartsWith("ammo-", StringComparison.Ordinal), code);   // no plain round left in the loot
                if (!path.StartsWith(CorrodedRounds.ItemPrefix, StringComparison.Ordinal)) continue;
                rounds++;
                string cal = path.Substring(CorrodedRounds.ItemPrefix.Length);
                Assert.Contains(cal, CorrodedRounds.Calibers);
                Assert.Contains(cal, states);
                Assert.Equal("modernarsenal:ammo-" + cal, CorrodedRounds.LootCode(code, false));   // and the plain round exists to fall back to
                Assert.True(File.ReadAllText(Path.Combine(Assets(), "itemtypes", "ammo.json")).Contains("\"ammo-" + cal + "\""), cal);
            }
            Assert.True(rounds > 30, rounds.ToString());
        }

        // ---------------------------------------------------------------- the blast guard
        [Theory]
        [InlineData(1000.0, true)]
        [InlineData(1000000.0, true)]
        [InlineData(999.99, false)]
        [InlineData(0.0, false)]
        [InlineData(50.0, false)]
        [InlineData(double.NaN, false)]
        public void ABlockWithRockBlastResistanceOfAThousandIsNeverDestroyed(double resistance, bool proof)
            => Assert.Equal(proof, BlastRules.IsBlastProof(resistance));

        [Fact]
        public void TheProtectedBlockStaysWhateverTheMaterialSaysInBothModes()
        {
            // the guard is a separate gate in front of DestroyChance, so even a soft material (full chance) is spared by it
            Assert.True(BlastRules.DestroyChance("Soil", 1f, 0f, 3f, BlastRules.ModeMaterial) > 0f);
            Assert.True(BlastRules.DestroyChance("Soil", 1f, 0f, 3f, BlastRules.ModeAll) > 0f);
            Assert.True(BlastRules.IsBlastProof(1_000_000));
        }
    }
}
