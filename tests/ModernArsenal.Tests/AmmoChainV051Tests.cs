using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// 0.510 ammunition chain (tools/datagen/gen-handloading.js, docs/reports/v051-ammo.md): no grid recipe makes a finished cartridge, case dies
    /// draw new cases from brass by real case mass, melting never yields more brass than drawing cost, the crude press loads 5 (10 for pistol calibers) with about 10 % of
    /// the cases crushed, black powder rounds deal about 0.82 x the damage of the standard load, and the .22 LR case has a single tier.
    /// </summary>
    public class AmmoChainV051Tests
    {
        private static string Assets() => BTest.AssetDir();
        private static JObject Read(string rel) => JObject.Parse(File.ReadAllText(Path.Combine(Assets(), rel)));

        private static List<(string file, JObject r)> Grid()
        {
            var res = new List<(string, JObject)>();
            foreach (string f in Directory.GetFiles(Path.Combine(Assets(), "recipes", "grid"), "*.json", SearchOption.AllDirectories))
            {
                if (HandloadingRecipeTests.IsSimpleAmmoClassRecipe(f)) continue;   // v053-simpleammo: the class recipes of a Simple Ammo world (SimpleAmmoTests); the per-caliber chain is tested here
                JToken t = JToken.Parse(File.ReadAllText(f));
                if (t is JArray a) foreach (JObject o in a.OfType<JObject>()) res.Add((f, o));
                else if (t is JObject o) res.Add((f, o));
            }
            return res;
        }

        private static IEnumerable<JObject> Ings(JObject r) => ((JObject)r["ingredients"]).Properties().Select(p => (JObject)p.Value);
        private static int Qty(JObject i) => (int?)i["quantity"] ?? 1;
        private static readonly string[] Cartridges = { "9mm", "45acp", "50ae", "556", "762x39", "762x51", "12ga", "50bmg", "22lr", "3030", "3006", "357" };

        [Fact]
        public void NoGridRecipeMakesAFactoryCartridge()
        {
            foreach (var (file, r) in Grid())
            {
                string outCode = r["output"]["code"].ToString().Replace("modernarsenal:", "");
                string cal = Cartridges.FirstOrDefault(c => outCode == "ammo-" + c || outCode.StartsWith("ammo-" + c + "-", StringComparison.Ordinal));
                if (cal == null) continue;
                string name = Path.GetFileName(file);
                // a cartridge only comes from a press (reload-*), the rimfire die (rimfire-*) or the steel-case die (steelcase-*)
                Assert.True(name.StartsWith("reload-") || name.StartsWith("rimfire-") || name.StartsWith("steelcase-"), name + " makes " + outCode);
                bool hasCase = Ings(r).Any(i => i["code"]?.ToString().StartsWith("modernarsenal:casing-") == true || i["code"]?.ToString().StartsWith("modernarsenal:hull-") == true);
                bool hasDie = Ings(r).Any(i => i["code"]?.ToString().StartsWith("modernarsenal:casedie-") == true);
                Assert.True(hasCase || hasDie, name + ": a case or a die");
                Assert.Contains(Ings(r), i => i["code"]?.ToString() == "game:blastingpowder" || i["code"]?.ToString() == "modernarsenal:blackpowder");
            }
            // rockets, 40 mm rounds and grenades keep their recipes
            foreach (string keep in new[] { "ammo-rocket", "ammo-40mm", "grenade-frag", "grenade-flash" })
                Assert.Contains(Grid(), x => x.r["output"]["code"].ToString() == "modernarsenal:" + keep);
        }

        [Fact]
        public void EveryCartridgeItemStillHasARecipe()
        {
            JObject ammo = Read("itemtypes/ammo.json");
            var made = new HashSet<string>(Grid().Select(x => x.r["output"]["code"].ToString()));
            foreach (string state in ammo["variantgroups"][0]["states"].Select(s => s.ToString()))
                if (state != "rocket") Assert.Contains("modernarsenal:ammo-" + state, made);
        }

        /// <summary>The die recipes: brass in, once-fired-tier cases out; .50 BMG brass costs far more per case than pistol brass.</summary>
        private static Dictionary<string, (double unitsPerCase, int outQ, string brass)> Draws()
        {
            var res = new Dictionary<string, (double, int, string)>();
            foreach (var (file, r) in Grid().Where(x => Path.GetFileName(x.file).StartsWith("draw-")))
            {
                JObject die = Ings(r).Single(i => (bool?)i["isTool"] == true);
                Assert.StartsWith("modernarsenal:casedie-", die["code"].ToString());
                Assert.Equal(1, (int)die["toolDurabilityCost"]);
                JObject brass = Ings(r).Single(i => i["code"].ToString() == "game:ingot-brass" || i["code"].ToString() == "game:metalbit-brass");
                double units = Qty(brass) * (brass["code"].ToString() == "game:ingot-brass" ? 100.0 : 5.0);   // crucible units: an ingot is 100, a bit 5
                string outCode = r["output"]["code"].ToString();
                Assert.DoesNotMatch("-(worn|tired)$", outCode);   // new cases are the best tier
                int q = (int)r["output"]["quantity"];
                res[outCode] = (units / q, q, brass["code"].ToString());
            }
            return res;
        }

        [Fact]
        public void CaseDiesDrawNewCasesFromBrassByRealCaseMass()
        {
            var d = Draws();
            Assert.Equal(16, d.Count);   // 15 brass case families (v052-303: + .303; 0.600.0-pre.1: + 7.62x25, + 7.62x54R, + 7.92x57) + 12 gauge hulls
            Assert.All(d.Values, v => Assert.InRange(v.outQ, 8, 64));
            double nine = d["modernarsenal:casing-9mm"].unitsPerCase, bmg = d["modernarsenal:casing-50bmg"].unitsPerCase;
            Assert.True(bmg > 10 * nine, $".50 BMG {bmg:0.0} vs 9mm {nine:0.0} units of brass per case");
            Assert.True(d["modernarsenal:casing-762x51"].unitsPerCase > d["modernarsenal:casing-556"].unitsPerCase);
            Assert.True(d["modernarsenal:casing-3006"].unitsPerCase > d["modernarsenal:casing-3030"].unitsPerCase);
            Assert.True(d["modernarsenal:casing-45acp"].unitsPerCase > nine);
            // the iron press's reload recipes take exactly these once-fired cases
            var reloadCases = new HashSet<string>(Grid().Where(x => Path.GetFileName(x.file).StartsWith("reload-")).SelectMany(x => Ings(x.r)).Select(i => i["code"]?.ToString() ?? ""));
            foreach (string c in d.Keys) Assert.Contains(c, reloadCases);
            // the dies are smithed on the anvil from iron or steel
            foreach (string cal in new[] { "9mm", "45acp", "50ae", "556", "762x39", "762x51", "50bmg", "12ga", "22lr", "3030", "3006", "357", "303", "762x25", "762x54r", "792x57" })
            {
                JObject s = Read($"recipes/smithing/casedie-{cal}.json");
                Assert.Equal("modernarsenal:casedie-" + cal, s["output"]["code"].ToString());
                Assert.Contains("iron", s["ingredient"]["allowedVariants"].Select(x => x.ToString()));
                Assert.DoesNotContain("copper", s["ingredient"]["allowedVariants"].Select(x => x.ToString()));
            }
            JObject dieItem = Read("itemtypes/handloading/casedie.json");
            Assert.InRange((int)dieItem["durability"], 100, 1000);
        }

        [Fact]
        public void MeltingCasesNeverGivesMoreBrassThanDrawingThemCost()
        {
            var d = Draws();
            JObject melt = (JObject)Read("itemtypes/handloading/casing.json")["combustiblePropsByType"];
            Assert.Contains(melt.Properties(), p => p.Name == "casing-22lr");
            Assert.True(melt.Properties().Count() >= 12);
            // the .22 LR: the rimfire die puts its brass bits into its 60 rounds
            JObject rim = Grid().Single(x => Path.GetFileName(x.file) == "rimfire-22lr.json").r;
            double rimUnitsPerCase = Qty(Ings(rim).Single(i => i["code"].ToString() == "game:metalbit-brass")) * 5.0 / (int)rim["output"]["quantity"];
            foreach (JProperty p in melt.Properties())
            {
                JObject c = (JObject)p.Value;
                Assert.Equal("game:ingot-brass", c["smeltedStack"]["code"].ToString());
                Assert.InRange((double)c["meltingPoint"], 900, 1300);   // brass (920 C, vanilla) melts on a charcoal fire (1300 C)
                double meltUnits = 100.0 / (int)c["smeltedRatio"];   // vanilla crucible: stackSize / smeltedRatio x 100 units
                string onceFired = "modernarsenal:" + System.Text.RegularExpressions.Regex.Replace(p.Name, "-tired$", "");
                double drawUnits = p.Name == "casing-22lr" ? rimUnitsPerCase : d[onceFired].unitsPerCase;
                Assert.True(meltUnits <= drawUnits, $"{p.Name}: melting gives {meltUnits:0.000} units, drawing cost {drawUnits:0.000}");
                Assert.True(p.Name == "casing-22lr" || p.Name.EndsWith("-tired"), p.Name + ": only worn-out and rimfire cases melt");
            }
        }

        [Fact]
        public void TheCrudePressLoadsFiveOrTenAndCrushesAboutOneCaseInTen()
        {
            JObject split = (JObject)Read("config/ballistics/loads.json")["calibers"];
            JObject press = Read("itemtypes/handloading/crudepress.json");
            Assert.InRange((int)press["durability"], 20, 30);   // about 25 crafts
            var crude = Grid().Where(x => Path.GetFileName(x.file).StartsWith("reload-") && Path.GetFileName(x.file).Contains("-crude")).ToList();
            var iron = Grid().Where(x => Path.GetFileName(x.file).StartsWith("reload-") && !Path.GetFileName(x.file).Contains("-crude")).ToList();
            Assert.Equal(iron.Count, crude.Count);
            double lossSum = 0; int n = 0;
            foreach (var (file, r) in crude)
            {
                int outQty = (int)r["output"]["quantity"];
                Assert.Equal(IsPistolRound(r["output"]["code"].ToString()) ? 10 : 5, outQty);
                JObject cases = Ings(r).Single(i => i["code"].ToString().StartsWith("modernarsenal:casing-") || i["code"].ToString().StartsWith("modernarsenal:hull-"));
                int c = Qty(cases);
                // the twin iron recipe shows the normal split of this tier: (iron yield / iron cases) is the share that survives the iron press
                string twin = file.Replace("-crude.json", ".json");
                JObject ir = iron.Single(x => x.file == twin).r;
                double survive = (double)(int)ir["output"]["quantity"] / Qty(Ings(ir).Single(i => i["code"].ToString() == cases["code"].ToString()));
                double crush = 1 - outQty / (c * survive);   // the extra loss the crude press adds on top of the normal split
                lossSum += crush; n++;
                Assert.InRange(crush, -0.05, 0.3);
                Assert.Contains(Ings(r), i => i["code"]?.ToString() == "modernarsenal:crudepress" && (bool?)i["isTool"] == true);
                // the pistol crude batches never spend less powder per round than the iron press (whole units round up)
                Assert.True(!IsPistolRound(r["output"]["code"].ToString()) || PowderGrPerRound(r) >= PowderGrPerRound(ir) - 1e-9, file + ": crude powder per round below the iron press");
            }
            Assert.InRange(lossSum / n, 0.05, 0.16);   // about 10 % on average (deterministic expected yield, rounded to whole cases)
        }

        /// <summary>Pistol calibers (9mm, .45 ACP, .50 AE, .357 / .38 Spl) load 10 rounds per crude craft, rifle and shotgun 5.</summary>
        private static bool IsPistolRound(string code) => System.Text.RegularExpressions.Regex.IsMatch(code, @"^modernarsenal:ammo-(9mm|45acp|50ae|357|762x25)(-|$)");   // 0.600 pre.1: the 7.62x25 Tokarev is a pistol case

        private static double PowderGrPerRound(JObject r)
        {
            JObject pw = Ings(r).Single(i => i["code"]?.ToString() == "game:blastingpowder" || i["code"]?.ToString() == "modernarsenal:blackpowder");
            return ((int?)pw["quantity"] ?? 1) * 100.0 / (int)r["output"]["quantity"];
        }

        [Fact]
        public void BlackPowderIsSaltpeterSulfurAndCharcoal()
        {
            JObject r = Grid().Single(x => x.r["output"]["code"].ToString() == "modernarsenal:blackpowder").r;
            var codes = Ings(r).Select(i => i["code"].ToString()).OrderBy(s => s).ToArray();
            Assert.Equal(new[] { "game:charcoal", "game:powder-sulfur", "game:saltpeter" }, codes);
            Assert.True((bool)r["shapeless"]);
            JObject crude = Grid().Single(x => x.r["output"]["code"].ToString() == "modernarsenal:crudepress").r;
            Assert.DoesNotContain(Ings(crude), i => i["code"].ToString().Contains("gunpart") || (i["allowedVariants"]?.Any(v => v.ToString() == "iron") ?? false));   // copper age: no anvil part, no iron
        }

        private static readonly (string cal, string gun, string baseLoad)[] BpGuns =
        {
            ("9mm", "m9", "ammo-9mm"), ("45acp", "m1911", "ammo-45acp"), ("50ae", "deagle", "ammo-50ae"), ("556", "m4a1", "ammo-556"),
            ("762x39", "ak47", "ammo-762x39-brass"), ("762x51", "scarh", "ammo-762x51"), ("50bmg", "barrett", "ammo-50bmg"), ("22lr", "marlin39a", "ammo-22lr"),
            ("3030", "marlin336", "ammo-3030"), ("3006", "model70", "ammo-3006"), ("357", "sw27", "ammo-357"), ("12ga", "r870", "ammo-12ga"),
        };

        [Fact]
        public void BlackPowderRoundsDealPoint82ToPoint65OfTheStandardLoadAtTheMuzzle()
        {
            LoadTable t = BTest.Table;
            foreach (var (cal, gun, baseCode) in BpGuns)
            {
                FirearmProps props = BTest.Gun(gun);
                BallisticLoad bp = t.Get("ammo-" + cal + "-bp"), std = t.Get(baseCode);
                Assert.NotNull(bp); Assert.NotNull(std);
                ShotBallistics sBp = ShotBallistics.ForLoad(props, bp, false), sStd = ShotBallistics.ForLoad(props, std, false);
                // the energy model normalises to the caliber's STANDARD load, so a black powder round deals less even at its own muzzle
                // (DamageScale), and its retained-energy factor there is 1
                double ratio = sBp.DamageScale / sStd.DamageScale;
                // pistol calibers and the .22 LR: 0.85 x velocity -> 0.82 x damage; rifle calibers: 0.70 x -> 0.65 x; 12 gauge shot: 0.9 x -> 0.81 x
                bool pistol = cal is "9mm" or "45acp" or "50ae" or "357" or "22lr";
                if (pistol || cal == "12ga") Assert.InRange(ratio, 0.78, 0.86);
                else Assert.InRange(ratio, 0.61, 0.69);
                double vf = cal == "12ga" ? 0.9 : pistol ? 0.85 : 0.70;
                Assert.InRange(sBp.V0 / sStd.V0, vf - 0.04, vf + 0.04);
                Assert.Equal(sBp.V0 < Shared.Ballistics.SubsonicLimit, sBp.Subsonic);   // the subsonic flag (no crack) follows the new muzzle velocity
                Assert.Equal(1.0, Ballistics.Retained(sBp.MuzzleEnergy, sBp.MuzzleEnergy), 6);
                Assert.True(sBp.V0 < sStd.V0 * 0.92, cal + ": slower");
                Assert.Equal(std.Construction, bp.Construction);
                Assert.Equal(std.BulletGr, bp.BulletGr, 3);
            }
        }

        [Fact]
        public void BlackPowderIsItsOwnAmmoTypeWithSmoke()
        {
            Assert.Equal(new[] { "bp", "old" }, AmmoTypes.Order.Skip(AmmoTypes.Order.Length - 2).ToArray());   // v051-bridge: the corroded rounds' "old" is appended after black powder
            Assert.Equal("bp", AmmoTypes.Normalize("BP"));
            Assert.True(AmmoTypes.IsBlackPowder("bp"));
            Assert.True(AmmoTypes.IsBlackPowder("ammo-9mm-bp"));
            Assert.True(AmmoTypes.IsBlackPowder("modernarsenal:ammo-12ga-bp"));
            Assert.False(AmmoTypes.IsBlackPowder("ammo-9mm"));
            Assert.False(AmmoTypes.IsBlackPowder(null));
            JObject ammo = (JObject)Read("itemtypes/ammo.json")["attributesByType"];
            foreach (var (cal, _, _) in BpGuns)
            {
                JToken a = ammo["ammo-" + cal + "-bp"]?["ammo"];
                Assert.NotNull(a);
                Assert.True((bool)a["blackPowder"]);
                // the hitscan-mode equivalent follows the caliber class like the realistic model: rifle 0.65x / range 0.70x,
                // pistol (and .22) 0.82x / 0.85x, 12 gauge 0.81x / 0.90x
                bool rifle = cal is "556" or "762x39" or "762x51" or "50bmg" or "3030" or "3006";
                if (rifle) { Assert.InRange((double)a["damageMult"], 0.61, 0.69); Assert.Equal(0.7, (double)a["rangeMult"], 3); }
                else { Assert.InRange((double)a["damageMult"], 0.78, 0.86); Assert.InRange((double)a["rangeMult"], 0.84, 0.91); }
            }
        }

        [Fact]
        public void TheRimfireCaseIsRecoveredWithOneTierAndNeverReloaded()
        {
            JObject ammo = (JObject)Read("itemtypes/ammo.json")["attributesByType"];
            foreach (string t in new[] { "22lr", "22lr-hp", "22lr-sub", "22lr-bp" })
            {
                JToken a = ammo["ammo-" + t]["ammo"];
                Assert.Equal("modernarsenal:casing-22lr", a["casing"].ToString());
                Assert.True((bool)a["rimfire"]);
                Assert.Equal(0, (int)a["reloads"]);
            }
            for (int tier = 0; tier <= 3; tier++)
                for (double r = 0; r < 1; r += 0.1) Assert.Equal(1, CaseWear.NextTierOrSingle(tier, 0, r));   // always the one tier, never scrap
            Assert.Equal(CaseWear.NextTier(2, 10, 0.05), CaseWear.NextTierOrSingle(2, 10, 0.05));   // reloadable cases: unchanged
            Assert.DoesNotContain(Grid(), x => Ings(x.r).Any(i => i["code"]?.ToString() == "modernarsenal:casing-22lr"));   // no recipe takes a .22 case
            JObject casing = Read("itemtypes/handloading/casing.json");
            Assert.Contains("22lr", casing["variantgroups"][0]["states"].Select(s => s.ToString()));
            Assert.DoesNotContain("22lr-worn", casing["variantgroups"][0]["states"].Select(s => s.ToString()));
        }
    }
}
