using System;
using System.Collections.Generic;
using System.IO;
using ModernArsenal.Gore.Body;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using Xunit.Abstractions;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v0.4 gore: the pure body math behind wound placement (ray vs. posed element boxes) on the real vanilla shapes, rest pose.
    /// The grid test is the offline half of /arsenal gore raygrid: every ray that crosses a creature's hitbox must leave a mark
    /// that a player can see (on a drawn side that faces the shooter, not buried inside another element).
    /// </summary>
    public class GoreRaycastTests
    {
        private readonly ITestOutputHelper output;
        public GoreRaycastTests(ITestOutputHelper output) { this.output = output; }

        private static readonly string VsAssets = Environment.GetEnvironmentVariable("VS_ASSETS") ?? @"G:\Games\Vintagestory\assets";
        private static readonly string ModAssets = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "ModernArsenal", "assets", "modernarsenal"));

        public static IEnumerable<object[]> Bodies()
        {
            yield return new object[] { "boar", @"survival\shapes\entity\animal\mammal\hooved\pig\eurasian\adult.json", 1.1f, 0.99f, 0.8f, false };
            yield return new object[] { "polarbear", @"survival\shapes\entity\animal\mammal\bear\polar-adult.json", 1.05f, 2.1f, 2.9f, false };
            yield return new object[] { "wolf", @"survival\shapes\entity\animal\mammal\wolf\eurasian-adult.json", 1.05f, 1.2f, 1.0f, false };
            yield return new object[] { "deer", @"survival\shapes\entity\animal\mammal\hooved\deer\whitetail\adult.json", 1.05f, 1.1f, 1.1f, false };
            yield return new object[] { "drifter", @"survival\shapes\entity\lore\drifter\surface.json", 1f, 0.6f, 1.3f, false };
            yield return new object[] { "player", @"game\shapes\entity\humanoid\seraph-faceless.json", 1f, 0.6f, 1.85f, true };
            yield return new object[] { "dummy", "MOD:shapes/entity/targetdummy.json", 1f, 1f, 1.95f, false };
        }

        private static Shape LoadShape(string rel)
        {
            string path = rel.StartsWith("MOD:") ? Path.Combine(ModAssets, rel.Substring(4).Replace('/', Path.DirectorySeparatorChar)) : Path.Combine(VsAssets, rel);
            Shape s = JsonConvert.DeserializeObject<Shape>(File.ReadAllText(path));
            s.ResolveReferences(null, rel);
            return s;
        }

        /// <summary>Rest pose + model matrix of one body, prepared for casting (entity-relative space).</summary>
        private static (BodyShapeInfo, ElementRaycast) Prepare(Shape s, float size, float hitH, bool player, float yaw)
        {
            BodyShapeInfo info = BodyShapeInfo.For(null, s.Elements, s.Animations, null);
            var model = new float[16];
            BodyMath.ModelMatrix(model, player, yaw, 0f, 0f, 0f, 0f, 0f, size, hitH);
            var ray = new ElementRaycast();
            ray.Prepare(info, info.RestMats, model, 0, 0, 0);
            return (info, ray);
        }

        [Theory]
        [MemberData(nameof(Bodies))]
        public void EveryHitboxHitLeavesAVisibleMark(string name, string shape, float size, float hitW, float hitH, bool player)
        {
            Shape s = LoadShape(shape);
            var grid = new RayGridDiagnostic();
            double worst = 1;
            foreach (float yaw in new[] { 0f, 0.7f, 2.4f })
            {
                (BodyShapeInfo info, ElementRaycast ray) = Prepare(s, size, hitH, player, yaw);
                Assert.Equal("shape", info.FaceSource);
                List<RayGridDiagnostic.DirStats> st = grid.Run(info, ray, null, -hitW / 2, 0, -hitW / 2, hitW / 2, hitH, hitW / 2, yaw, 16);
                output.WriteLine(RayGridDiagnostic.Format(name + " yaw " + yaw, st, yaw == 0f));
                foreach (RayGridDiagnostic.DirStats d in st)
                {
                    Assert.True(d.BoxHits > 0, name + " " + d.Name + ": no ray crossed the hitbox");
                    Assert.Equal(d.BoxHits, d.Marks);   // every hit leaves a mark
                    worst = Math.Min(worst, d.Rate);
                }
            }
            output.WriteLine(name + ": worst direction visible rate " + (worst * 100).ToString("0.0") + "%");
            Assert.True(worst > 0.95, name + ": a direction is below 95 % visible marks (" + (worst * 100).ToString("0.0") + "%)");
        }

        [Fact]
        public void RotatedScaledChildElementIsHitOnTheSideFacingTheRay()
        {
            // parent at the origin, child rotated 45 degrees around Y about its centre and scaled 2x in X
            var child = new ShapeElement
            {
                Name = "child", From = new double[] { 4, 4, 4 }, To = new double[] { 8, 8, 8 },
                RotationOrigin = new double[] { 6, 6, 6 }, RotationY = 45, ScaleX = 2,
            };
            var parent = new ShapeElement { Name = "parent", From = new double[] { 0, 0, 0 }, To = new double[] { 2, 2, 2 }, Children = new[] { child } };
            Faces(parent); Faces(child);
            var s = new Shape { Elements = new[] { parent } };
            BodyShapeInfo info = BodyShapeInfo.For(null, s.Elements, null, null);
            var ray = new ElementRaycast();
            var ident = new float[16];
            Mat4f.Identity(ident);
            ray.Prepare(info, info.RestMats, ident, 0, 0, 0);
            int ci = info.IndexByName["child"];
            // centre of the child in model space (rotation origin) is (6,6,6)/16; shoot along -X at its height
            double cy = 6 / 16.0, cz = 6 / 16.0;
            Assert.True(ray.Cast(info, 3, cy, cz, -1, 0, 0, 10, null, 0f, out ElementHit h));
            Assert.Equal(ci, h.Element);
            // the hit point must lie on the box surface, and the side's world normal must face the ray
            var m = new float[16];
            ray.WorldMatrix(ci, m);
            float[] n = BodyMath.FaceN[h.Face];
            BodyMath.TransformVector(m, n[0], n[1], n[2], out double nx, out double ny, out double nz);
            Assert.True(nx > 0.3, "the struck side must face +X (towards the shooter), was " + nx.ToString("0.00"));
            ray.ToWorld(ci, h.LX, h.LY, h.LZ, out double wx, out double wy, out double wz);
            Assert.Equal(h.WX, wx, 4); Assert.Equal(h.WY, wy, 4); Assert.Equal(h.WZ, wz, 4);
            // and it agrees with the legacy slab test on a closed box
            Assert.True(ray.CastLegacy(info, 3, cy, cz, -1, 0, 0, 10, null, 0f, out ElementHit l));
            Assert.Equal(h.Element, l.Element);
            Assert.Equal(h.T, l.T, 4);
            Assert.Equal(h.Face, l.Face);
        }

        [Fact]
        public void DisabledSideIsShotThroughToTheNextDrawnSide()
        {
            // a front box whose +X side is not drawn, a back box behind it: the ray from +X must stop on the back box... unless
            // the front box's -X side (drawn, but facing away) would be hit from inside: it must not be.
            var front = new ShapeElement { Name = "front", From = new double[] { 8, 0, 0 }, To = new double[] { 12, 4, 4 } };
            var back = new ShapeElement { Name = "back", From = new double[] { 0, 0, 0 }, To = new double[] { 4, 4, 4 } };
            Faces(front); Faces(back);
            front.FacesResolved[1] = null;   // east (+X) side not drawn
            var s = new Shape { Elements = new[] { front, back } };
            BodyShapeInfo info = BodyShapeInfo.For(null, s.Elements, null, null);
            Assert.Equal(0x3F & ~(1 << 1), info.FaceMask[info.IndexByName["front"]]);
            var ray = new ElementRaycast();
            var ident = new float[16];
            Mat4f.Identity(ident);
            ray.Prepare(info, info.RestMats, ident, 0, 0, 0);
            Assert.True(ray.Cast(info, 2, 0.125, 0.125, -1, 0, 0, 10, null, 0f, out ElementHit h));
            Assert.Equal(info.IndexByName["back"], h.Element);
            Assert.Equal(1, h.Face);   // the back box's east side
            // v0.3 stopped on the hidden side
            Assert.True(ray.CastLegacy(info, 2, 0.125, 0.125, -1, 0, 0, 10, null, 0f, out ElementHit l));
            Assert.Equal(info.IndexByName["front"], l.Element);
        }

        [Fact]
        public void RayBesideAThinPostSnapsToTheSideFacingTheShooter()
        {
            Shape s = LoadShape("MOD:shapes/entity/targetdummy.json");
            (BodyShapeInfo info, ElementRaycast ray) = Prepare(s, 1f, 1.95f, false, 0f);
            // the post is 3/16 wide in the middle; a ray from the front (-Z travel at yaw 0 -> from +Z) 0.2 blocks to the side of it
            double y = 8 / 16.0;
            Assert.True(ray.Cast(info, 0.2, y, 3, 0, 0, -1, 6, null, RayGridDiagnostic.SnapDistance, out ElementHit h));
            Assert.True(h.Near);
            Assert.Equal("post", info.Elements[h.Element].Name);
            var m = new float[16];
            ray.WorldMatrix(h.Element, m);
            float[] n = BodyMath.FaceN[h.Face];
            BodyMath.TransformVector(m, n[0], n[1], n[2], out double nx, out double ny, out double nz);
            Assert.True(nz > 0.9, "snapped mark must face the shooter (+Z), normal z was " + nz.ToString("0.00"));
            // v0.3: the closest-box fallback put it on the post's side (edge-on to the shooter)
            Assert.True(ray.CastLegacy(info, 0.2, y, 3, 0, 0, -1, 6, null, 0.25f, out ElementHit l));
            ray.WorldMatrix(l.Element, m);
            n = BodyMath.FaceN[l.Face];
            BodyMath.TransformVector(m, n[0], n[1], n[2], out _, out _, out double lz);
            Assert.True(lz < 0.5);
        }

        [Fact]
        public void FaceMasksComeFromTheShapeAndFromNamedAssetMasks()
        {
            Shape s = LoadShape(@"survival\shapes\entity\animal\mammal\bear\polar-adult.json");
            BodyShapeInfo info = BodyShapeInfo.For(null, s.Elements, s.Animations, null);
            int body = info.IndexByName["body"];
            Assert.Equal(0x3F & ~(1 << 5), info.FaceMask[body]);   // the bear's body has no bottom (a separate plane draws it)
            var masks = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
            ShapeFaceMasks.Walk(s.Elements, masks);
            Assert.Equal(info.FaceMask[body], masks["body"]);
        }

        private static void Faces(ShapeElement el)
        {
            el.FacesResolved = new ShapeElementFace[6];
            for (int i = 0; i < 6; i++) el.FacesResolved[i] = new ShapeElementFace { Texture = "t", Enabled = true, Uv = new float[] { 0, 0, 1, 1 } };
        }
    }
}

namespace ModernArsenal.Tests
{
    /// <summary>v0.4 head rules: which rounds may burst a head (calibers.json HeadBurst* through BodyServer.HeadBurstRoll).</summary>
    public class GoreHeadBurstTests
    {
        private static readonly Dictionary<string, ModernArsenal.Gore.Shared.CaliberProfile> Profiles = Load();

        private static Dictionary<string, ModernArsenal.Gore.Shared.CaliberProfile> Load()
        {
            string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "ModernArsenal", "assets", "modernarsenal", "config", "gore", "calibers.json"));
            var f = JsonConvert.DeserializeObject<ModernArsenal.Gore.Shared.CaliberProfilesFile>(File.ReadAllText(path));
            return f.Profiles;
        }

        private static double Rate(string cal, float dist, int pellets, float mult = 1f)
        {
            var r = new Random(1234);
            int n = 0;
            for (int i = 0; i < 4000; i++) if (BodyServer.HeadBurstRoll(Profiles[cal], dist, pellets, mult, r)) n++;
            return n / 4000.0;
        }

        [Theory]
        [InlineData("9mm")] [InlineData("45acp")] [InlineData("9mm-hp")] [InlineData("556")] [InlineData("556-ap")] [InlineData("762x39")] [InlineData("762x39-hp")]
        public void HandgunAndIntermediateRoundsNeverBurstAHead(string cal)
        {
            Assert.Equal(0, Rate(cal, 0.5f, 1));
            Assert.Equal(0, Rate(cal, 5f, 1));
        }

        [Fact]
        public void AntiMaterielAlwaysBurstsADirectHeadHit()
        {
            Assert.Equal(1, Rate("50bmg", 1f, 1));
            Assert.Equal(1, Rate("50bmg", 60f, 1));
            Assert.Equal(0, Rate("50bmg", 10f, 1, mult: 0f));   // SeverChanceMult 0 turns it off
            Assert.Equal(0, Rate("50bmg", 10f, 0));             // no pellet in the head element: never
        }

        [Fact]
        public void DesertEagleOnlyAtPointBlank()
        {
            Assert.Equal(1, Rate("50ae", 2f, 1));
            Assert.Equal(0, Rate("50ae", 4f, 1));
        }

        [Fact]
        public void FullPowerRifleIsAModestCloseRangeChance()
        {
            double near = Rate("762x51", 5f, 1);
            Assert.InRange(near, 0.18, 0.32);
            Assert.Equal(0, Rate("762x51", 12f, 1));
        }

        [Fact]
        public void BuckshotNeedsSeveralPelletsInTheHeadAndCloseRange()
        {
            Assert.Equal(0, Rate("12ga", 1f, 2));
            Assert.Equal(1, Rate("12ga", 1f, 3));
            Assert.InRange(Rate("12ga", 2.5f, 4), 0.2, 0.4);
            Assert.Equal(0, Rate("12ga", 5f, 6));
        }

        [Fact]
        public void SlugBurstsAtPointBlankAndSometimesCloser()
        {
            Assert.Equal(1, Rate("12ga-slug", 2f, 1));
            Assert.InRange(Rate("12ga-slug", 5f, 1), 0.2, 0.4);
            Assert.Equal(0, Rate("12ga-slug", 8f, 1));
        }
    }
}
