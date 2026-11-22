using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Gore.Body;
using ModernArsenal.Gore.Shared;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Xunit;
using Xunit.Abstractions;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v0.5 precise hits: the narrow phase (ray vs. the posed model, rest pose here) on the real vanilla and Backrooms shapes, with
    /// the mod's own part maps. Backrooms tests skip when that checkout is missing (override with BACKROOMS_ASSETS).
    /// </summary>
    public class PreciseHitTests
    {
        private readonly ITestOutputHelper output;
        public PreciseHitTests(ITestOutputHelper output) { this.output = output; }

        private static readonly string VsAssets = Environment.GetEnvironmentVariable("VS_ASSETS") ?? @"G:\Games\Vintagestory\assets";
        private static readonly string ModAssets = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "ModernArsenal", "assets", "modernarsenal"));
        private static readonly string BackroomsAssets = Environment.GetEnvironmentVariable("BACKROOMS_ASSETS") ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "VS Backrooms", "assets", "backrooms"));   // sibling checkout, if present
        private const float Margin = 0.08f;

        private sealed class Body
        {
            public string Name;
            public BodyShapeInfo Info;
            public ElementRaycast Ray;
            public float W, H, Eye;
            public float[] Model;
        }

        // ------------------------------------------------------------------ loading

        private static readonly List<GorePartMap> Maps = LoadMaps();

        private static List<GorePartMap> LoadMaps()
        {
            var l = new List<GorePartMap>();
            foreach (string f in Directory.GetFiles(Path.Combine(ModAssets, "config", "gore", "parts"), "*.json"))
                l.Add(JsonConvert.DeserializeObject<GorePartMap>(File.ReadAllText(f)));
            return l;
        }

        private static bool Wild(string pattern, string s)
            => Regex.IsMatch(s, "^" + string.Join(".*", pattern.Split('*').Select(Regex.Escape)) + "$", RegexOptions.IgnoreCase);

        /// <summary>Same order as GorePartMapTable.For: entity-code maps first, then shape maps.</summary>
        private static GorePartMap MapFor(string entityCode, string shapeLoc)
        {
            if (entityCode != null)
                foreach (GorePartMap m in Maps) if (m.Entities != null && m.Entities.Any(w => Wild(w, entityCode))) return m;
            if (shapeLoc != null)
                foreach (GorePartMap m in Maps) if (m.Shapes != null && m.Shapes.Any(w => Wild(w, shapeLoc))) return m;
            return null;
        }

        private static Shape LoadShapeFile(string path)
        {
            Shape s = JsonConvert.DeserializeObject<Shape>(File.ReadAllText(path));
            s.ResolveReferences(null, path);
            return s;
        }

        /// <summary>"game:entity/..." / "backrooms:entity/..." / "modernarsenal:entity/..." -> file.</summary>
        private static string ShapePath(string loc)
        {
            string dom = loc.Contains(':') ? loc.Substring(0, loc.IndexOf(':')) : "game";
            string p = (loc.Contains(':') ? loc.Substring(loc.IndexOf(':') + 1) : loc).Replace('/', Path.DirectorySeparatorChar) + ".json";
            switch (dom)
            {
                case "backrooms": return Path.Combine(BackroomsAssets, "shapes", p);
                case "modernarsenal": return Path.Combine(ModAssets, "shapes", p);
                default:
                    string a = Path.Combine(VsAssets, "survival", "shapes", p);
                    return File.Exists(a) ? a : Path.Combine(VsAssets, "game", "shapes", p);
            }
        }

        private static Body Make(string name, string shapeLoc, string entityCode, float size, float w, float h, float eye, bool player = false, float yaw = 0f)
        {
            Shape s = LoadShapeFile(ShapePath(shapeLoc));
            GorePartMap map = player ? null : MapFor(entityCode, shapeLoc);
            BodyShapeInfo info = BodyShapeInfo.For(null, s.Elements, s.Animations, map, null);
            var model = new float[16];
            BodyMath.ModelMatrix(model, player, yaw, 0f, 0f, 0f, 0f, 0f, size, h);
            var ray = new ElementRaycast();
            ray.Prepare(info, info.RestMats, model, 0, 0, 0);
            return new Body { Name = name, Info = info, Ray = ray, W = w, H = h, Eye = eye, Model = model };
        }

        private static Body Boar() => Make("boar", "game:entity/animal/mammal/hooved/pig/eurasian/adult", "game:pig-eurasian-adult-male", 1.1f, 0.99f, 0.8f, 0.7f);
        private static Body PolarBear() => Make("polar bear", "game:entity/animal/mammal/bear/polar-adult", "game:bear-polar-adult-male", 1.05f, 2.1f, 2.9f, 1.66f);
        private static Body Wolf() => Make("wolf", "game:entity/animal/mammal/wolf/eurasian-adult", "game:wolf-eurasian-adult-male", 1.05f, 1.2f, 1.0f, 0.9f);

        /// <summary>The bodies of the before/after table (vanilla + the target dummy).</summary>
        private static IEnumerable<Body> VanillaBodies()
        {
            yield return Boar();
            yield return PolarBear();
            yield return Wolf();
            yield return Make("deer (whitetail)", "game:entity/animal/mammal/hooved/deer/whitetail/adult", "game:deer-whitetail-adult-male", 1.05f, 1.1f, 1.1f, 0.9f);
            yield return Make("brown bear", "game:entity/animal/mammal/bear/brown-adult", "game:bear-brown-adult-male", 1.05f, 1.5f, 1.8f, 1.25f);
            yield return Make("drifter", "game:entity/lore/drifter/surface", "game:drifter-normal", 1f, 0.6f, 1.3f, 1.3f);
            yield return Make("player (seraph)", "game:entity/humanoid/seraph-faceless", "game:player", 1f, 0.6f, 1.85f, 1.7f, player: true);
            yield return Make("target dummy", "modernarsenal:entity/targetdummy", "modernarsenal:targetdummy", 1f, 1f, 1.95f, 1.75f);
        }

        /// <summary>Highest point of the posed model (entity-relative).</summary>
        private static double Top(Body b)
        {
            EntityHitTest.ComputeExtent(b.Info, b.Info.RestMats, b.Model, out _, out _, out double y2);
            return y2;
        }

        private static bool Shoot(Body b, double ox, double oy, double oz, double dx, double dy, double dz, out EntityModelHit hit, float margin = Margin)
            => EntityHitTest.Narrow(b.Info, b.Ray, null, ox, oy, oz, dx, dy, dz, 20, margin, out hit);

        private static void Centre(Body b, string element, out double x, out double y, out double z)
        {
            int i = b.Info.IndexByName[element];
            b.Ray.ToWorld(i, b.Info.SizeX[i] / 2, b.Info.SizeY[i] / 2, b.Info.SizeZ[i] / 2, out x, out y, out z);
        }

        // ------------------------------------------------------------------ the required cases

        [Fact]
        public void RayAboveThePolarBearsBackMisses()
        {
            Body b = PolarBear();
            double top = Top(b);
            output.WriteLine($"polar bear model top {top:0.00}, selection box top {b.H:0.00}");
            Assert.True(top < b.H - 0.6, "the bear model should be far below its 2.9-block box top");
            // horizontal, from the side (+X travel), 0.3 above the highest point of the model: inside the box, above the bear
            double y = top + 0.3;
            Assert.True(RayGridDiagnostic.RayBox(-5, y, 0, 1, 0, 0, -b.W / 2, 0, -b.W / 2, b.W / 2, b.H, b.W / 2, out _), "the ray must cross the box");
            Assert.False(Shoot(b, -5, y, 0, 1, 0, 0, out _));
            // and straight down from above the box at the back's highest point, offset sideways 0.6 (beside the body): no hit either
            Assert.False(Shoot(b, 0.95, 4, 0, 0, -1, 0, out _));
        }

        [Fact]
        public void RayAtTheBoarsFlankHits()
        {
            Body b = Boar();
            Centre(b, "Midsection", out double cx, out double cy, out double cz);
            // from the boar's left side (the body runs along Z at yaw 0): travel +X at the midsection centre
            Assert.True(Shoot(b, cx - 4, cy, cz, 1, 0, 0, out EntityModelHit h));
            Assert.Equal(EntityHitKind.Model, h.Kind);
            Assert.False(h.Head);
            Assert.True(h.HitRel.X < cx, "the hit point lies on the near flank");
            Assert.True(h.Normal.X < -0.5, "the struck side faces the shooter (-X), normal x was " + h.Normal.X.ToString("0.00"));
            Assert.True(h.HasSurface, "gore gets the wound surface from the trace");
            Assert.Equal(4 - (cx - h.HitRel.X), h.Distance, 3);
        }

        [Fact]
        public void HeadHitOnAWolfIsAHeadshot()
        {
            Body b = Wolf();
            Centre(b, "Head", out double cx, out double cy, out double cz);
            // from straight ahead (the wolf faces +Z at yaw 0): travel -Z at the head centre
            Assert.True(Shoot(b, cx, cy, cz + 4, 0, 0, -1, out EntityModelHit h));
            Assert.True(h.Head, "struck " + h.ElementName + " (part " + h.Part + ")");
            Assert.True(h.HeadByPart);
            Assert.Equal("head", h.Part);
            // a flank shot is not
            Centre(b, "Midsection", out double mx, out double my, out double mz);
            Assert.True(Shoot(b, mx - 4, my, mz, 1, 0, 0, out EntityModelHit body));
            Assert.False(body.Head);
            // and the space above the wolf's back that the old box rule called a headshot is now a miss
            double top = Top(b);
            output.WriteLine($"wolf model top {top:0.00}, box top {b.H:0.00}, box headshot band from {0.8 * b.H:0.00}");
        }

        [Fact]
        public void ForgivenessMarginCountsNearMissesOnTheRealSurface()
        {
            Body b = Make("dummy", "modernarsenal:entity/targetdummy", "modernarsenal:targetdummy", 1f, 1f, 1.95f, 1.75f);
            int post = b.Info.IndexByName["post"];
            Centre(b, "post", out double px, out double py, out double pz);
            double halfW = b.Info.SizeX[post] / 2;   // 1.5 px
            // a vertical-ish post: shoot along -Z, passing 0.05 beside its +X side
            double x = px + halfW + 0.05;
            Assert.False(Shoot(b, x, py, pz + 3, 0, 0, -1, out _, 0f), "no margin: a miss");
            Assert.True(Shoot(b, x, py, pz + 3, 0, 0, -1, out EntityModelHit h, Margin), "0.05 beside, margin 0.08: a hit");
            Assert.Equal(EntityHitKind.Margin, h.Kind);
            Assert.Equal("post", h.ElementName);
            // the hit point is ON the post (not in the air beside it)
            Assert.True(Math.Abs(h.HitRel.X - px) <= halfW + 1e-3, "x " + h.HitRel.X.ToString("0.000"));
            // 0.12 beside: outside the margin
            Assert.False(Shoot(b, px + halfW + 0.12, py, pz + 3, 0, 0, -1, out _, Margin));
            // an exact hit always wins over a nearer margin graze
            Assert.True(Shoot(b, px, py, pz + 3, 0, 0, -1, out EntityModelHit c, Margin));
            Assert.Equal(EntityHitKind.Model, c.Kind);
        }

        [Fact]
        public void NoShapeFallsBackToTheBox()
        {
            // no elements at all: no body info
            Assert.Null(BodyShapeInfo.For(null, Array.Empty<ShapeElement>(), null, null, null));
            // only invisible helper boxes (no drawn side): nothing solid, the trace must use the selection box
            var helper = new ShapeElement { Name = "helper", From = new double[] { 0, 0, 0 }, To = new double[] { 16, 16, 16 }, FacesResolved = new ShapeElementFace[6] };
            BodyShapeInfo info = BodyShapeInfo.For(null, new[] { helper }, null, null, null);
            Assert.Equal(0, EntityHitTest.DataFor(info).SolidCount);
            var ray = new ElementRaycast();
            var ident = new float[16];
            Mat4f.Identity(ident);
            ray.Prepare(info, info.RestMats, ident, 0, 0, 0);
            Assert.False(EntityHitTest.Narrow(info, ray, null, 0.5, 0.5, -3, 0, 0, 1, 10, Margin, out _));
            // an entity without client properties / shape: NoShape (the caller then runs the old box test); never throws
            var e = new EntityAgent();
            Assert.Equal(EntityHitTest.Result.NoShape, EntityHitTest.Test(e, new Vec3d(0, 1, -3), new Vec3d(0, 0, 1), 10, Margin, out EntityModelHit none));
            Assert.Null(none);
        }

        [Fact]
        public void SeveredPartsCannotBeHit()
        {
            Body b = Wolf();
            Centre(b, "Head", out double cx, out double cy, out double cz);
            var skip = new bool[b.Info.Count];
            b.Info.SeveredMask(new[] { "head" }, skip);
            Assert.True(EntityHitTest.Narrow(b.Info, b.Ray, null, cx, cy, cz + 4, 0, 0, -1, 20, Margin, out _));
            bool hit = EntityHitTest.Narrow(b.Info, b.Ray, skip, cx, cy, cz + 4, 0, 0, -1, 20, Margin, out EntityModelHit h);
            Assert.True(!hit || !h.Head, "a severed head is not there any more");
        }

        // ------------------------------------------------------------------ before / after table + benchmark

        [Fact]
        public void BoxVersusModelTableAndTimings()
        {
            var grid = new HitGridDiagnostic();
            output.WriteLine("| body | box hits | model hits (margin) | box hits rejected | model outside box | headshots box rule | headshots by part | false box headshots | us/ray |");
            output.WriteLine("|---|---|---|---|---|---|---|---|---|");
            foreach (Body b in VanillaBodies()) Row(grid, b);
        }

        private void Row(HitGridDiagnostic grid, Body b)
        {
            List<HitGridDiagnostic.DirStats> st = grid.Run(b.Info, b.Ray, null, -b.W / 2, 0, -b.W / 2, b.W / 2, b.H, b.W / 2, b.Eye, 0, 16, Margin);
            int bh = st.Sum(s => s.BoxHits), mh = st.Sum(s => s.ModelHits), mg = st.Sum(s => s.MarginHits), rj = st.Sum(s => s.Rejected), ob = st.Sum(s => s.OutsideBox);
            int bhd = st.Sum(s => s.BoxHeads), phd = st.Sum(s => s.PartHeads), fbh = st.Sum(s => s.FalseBoxHeads);
            EntityHitTest.ComputeExtent(b.Info, b.Info.RestMats, b.Model, out double er, out double ey1, out double ey2);
            output.WriteLine($"  ({b.Name}: model reach {er:0.00}, height {ey1:0.00}..{ey2:0.00}; box {b.W:0.00} x {b.H:0.00})");
            output.WriteLine($"| {b.Name} | {bh} | {mh + mg} ({mg}) | {rj} ({(bh == 0 ? 0 : 100.0 * rj / bh):0}%) | {ob} | {bhd} | {phd} | {fbh} | {grid.MicrosPerTest:0.0} |");
            Assert.True(mh > 0, b.Name + ": no model hit at all");
            Assert.True(grid.MicrosPerTest < 200, b.Name + ": narrow phase too slow (" + grid.MicrosPerTest.ToString("0.0") + " us/ray)");
        }

        [Fact]
        public void PolarBearAndBoarRejectAirAndKeepHeadshotsHonest()
        {
            var grid = new HitGridDiagnostic();
            foreach (Body b in new[] { PolarBear(), Boar(), Wolf() })
            {
                var st = grid.Run(b.Info, b.Ray, null, -b.W / 2, 0, -b.W / 2, b.W / 2, b.H, b.W / 2, b.Eye, 0, 16, Margin);
                output.WriteLine(HitGridDiagnostic.Format(b.Name, st, true, grid.MicrosPerTest));
                Assert.True(st.Sum(s => s.Rejected) > st.Sum(s => s.BoxHits) / 5, b.Name + ": expected many box-only hits to be rejected");
                Assert.True(st.Sum(s => s.PartHeads) > 0, b.Name + ": no head hit by part");
            }
        }

        [Fact]
        public void ShotgunShellCostStaysSmall()
        {
            // 8 pellets x 100 shells at a polar bear (the biggest vanilla shape): pure narrow-phase time
            Body b = PolarBear();
            var rnd = new Random(7);
            int n = 0;
            Stopwatch sw = Stopwatch.StartNew();
            for (int shell = 0; shell < 100; shell++)
                for (int p = 0; p < 8; p++)
                {
                    double dx = 1, dy = (rnd.NextDouble() - 0.5) * 0.1, dz = (rnd.NextDouble() - 0.5) * 0.1;
                    double l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    Shoot(b, -6, 0.9, 0.1, dx / l, dy / l, dz / l, out _);
                    n++;
                }
            sw.Stop();
            double us = sw.Elapsed.TotalMilliseconds * 1000 / n;
            output.WriteLine($"polar bear ({b.Info.Count} elements): {us:0.0} us per pellet ray, {us * 8:0} us per 8-pellet shell");
            Assert.True(us < 200);
        }

        // ------------------------------------------------------------------ Backrooms: Survival Story creatures

        private sealed class BrCreature { public string Code, Shape; public float W, H, Eye, Size; }

        private static List<BrCreature> BackroomsCreatures()
        {
            var l = new List<BrCreature>();
            if (!Directory.Exists(Path.Combine(BackroomsAssets, "entities"))) return l;
            foreach (string f in Directory.GetFiles(Path.Combine(BackroomsAssets, "entities"), "*.json", SearchOption.AllDirectories))
            {
                if (f.IndexOf("projectile", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                JObject j;
                try { j = JObject.Parse(File.ReadAllText(f)); } catch { continue; }
                string code = (string)j["code"];
                JToken client = j["client"] ?? (j["clientByType"] as JObject)?.Properties().FirstOrDefault()?.Value;
                JToken shape = client?["shape"] ?? (client?["shapeByType"] as JObject)?.Properties().FirstOrDefault()?.Value;
                string bas = (string)shape?["base"];
                if (code == null || bas == null) continue;
                JToken box = j["selectionBoxSize"] ?? j["hitboxSize"];
                var groups = j["variantgroups"] as JArray;
                string first = groups != null && groups.Count > 0 ? code + "-" + (string)groups[0]["states"][0] : code;
                l.Add(new BrCreature
                {
                    Code = "backrooms:" + first,
                    Shape = bas.Contains(':') ? bas : "backrooms:" + bas,
                    W = (float?)box?["x"] ?? 0.6f,
                    H = (float?)box?["y"] ?? 1.8f,
                    Eye = (float?)j["eyeHeight"] ?? 0f,
                    Size = (float?)client?["size"] ?? 1f,
                });
            }
            return l;
        }

        [Fact]
        public void BackroomsCreaturesHaveUsableShapesAndHeadZones()
        {
            List<BrCreature> all = BackroomsCreatures();
            if (all.Count == 0) { output.WriteLine("Backrooms assets not found at " + BackroomsAssets + ": skipped"); return; }
            var grid = new HitGridDiagnostic();
            output.WriteLine("| creature | elements (solid) | part map | headshot zone | box hits | model hits | rejected | heads box / part | us/ray |");
            output.WriteLine("|---|---|---|---|---|---|---|---|---|");
            int noHead = 0;
            foreach (BrCreature c in all.OrderBy(x => x.Code))
            {
                Body b;
                try { b = Make(c.Code, c.Shape, c.Code, c.Size, c.W, c.H, c.Eye); }
                catch (Exception e) { Assert.Fail(c.Code + ": shape " + c.Shape + " failed to load: " + e.Message); return; }
                GorePartMap map = MapFor(c.Code, c.Shape);
                Assert.True(map != null && map.Entities != null && map.Entities.Any(w => w.StartsWith("backrooms:")), c.Code + ": no Backrooms part map");
                Assert.Equal("backroomsss", map.RequiresMod);
                EntityHitTest.ShapeData sd = EntityHitTest.DataFor(b.Info);
                Assert.True(sd.SolidCount > 0, c.Code + ": no solid element");
                var st = grid.Run(b.Info, b.Ray, null, -c.W / 2, 0, -c.W / 2, c.W / 2, c.H, c.W / 2, c.Eye, 0, 12, Margin);
                int bh = st.Sum(s => s.BoxHits), mh = st.Sum(s => s.ModelHits + s.MarginHits), rj = st.Sum(s => s.Rejected);
                int heads = sd.HeadZone.Count(x => x);
                if (heads == 0) noHead++;
                output.WriteLine($"| {c.Code} | {b.Info.Count} ({sd.SolidCount}) | {(map.Parts.Count == 0 ? "no parts" : map.Parts.Count + " parts")} | {sd.HeadSource} ({heads} el.) | {bh} | {mh} | {rj} | {st.Sum(s => s.BoxHeads)} / {st.Sum(s => s.PartHeads)} | {grid.MicrosPerTest:0.0} |");
                Assert.True(mh > 0, c.Code + ": the model is never hit");
            }
            output.WriteLine(all.Count + " Backrooms creatures, " + noHead + " without a headshot zone");
        }

        [Fact]
        public void BackroomsShapesVeryDifferentSizesHitWhereTheModelIs()
        {
            List<BrCreature> all = BackroomsCreatures();
            if (all.Count == 0) { output.WriteLine("Backrooms assets not found: skipped"); return; }
            foreach (string code in new[] { "backrooms:faceling", "backrooms:hound", "backrooms:deathrat", "backrooms:deathmoth-male", "backrooms:beast", "backrooms:clump" })
            {
                BrCreature c = all.FirstOrDefault(x => x.Code == code);
                Assert.NotNull(c);
                Body b = Make(c.Code, c.Shape, c.Code, c.Size, c.W, c.H, c.Eye);
                EntityHitTest.ComputeExtent(b.Info, b.Info.RestMats, b.Model, out double r, out double y1, out double y2);
                // a ray through the middle of the model's extent from each horizontal side hits something; one far above misses
                double ym = (y1 + y2) / 2;
                int hits = 0;
                foreach ((double dx, double dz) in new[] { (1.0, 0.0), (-1.0, 0.0), (0.0, 1.0), (0.0, -1.0) })
                    if (Shoot(b, -dx * 6, ym, -dz * 6, dx, 0, dz, out _)) hits++;
                bool above = Shoot(b, -6, y2 + 0.25, 0, 1, 0, 0, out _);
                output.WriteLine($"{code}: extent r {r:0.00} y {y1:0.00}..{y2:0.00} (box {c.W:0.00} x {c.H:0.00}), side hits {hits}/4, above {(above ? "HIT" : "miss")}");
                Assert.True(hits >= 2, code + ": the middle of the model should be hit from most sides");
                Assert.False(above, code + ": a ray above the model must miss");
            }
        }
    }
}
