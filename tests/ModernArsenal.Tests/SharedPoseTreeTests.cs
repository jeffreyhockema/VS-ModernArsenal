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
    /// v06p-gorefix ("blood spots floating above a bear corpse"). Animators loaded through vanilla's AnimationCache share ONE
    /// ElementPose tree per entity type, so ElementPose.AnimModelMatrix holds the pose of whichever entity of that type was animated
    /// last. <see cref="PoseMatrices"/> rebuilds an entity's element matrices from its own joint array (what the GPU skins with).
    /// The animators here are real vanilla ClientAnimators over the vanilla bear and wolf shapes, set up exactly like
    /// AnimationCache.InitManager does for a second entity of a cached type.
    /// </summary>
    public class SharedPoseTreeTests
    {
        private readonly ITestOutputHelper log;
        public SharedPoseTreeTests(ITestOutputHelper log) { this.log = log; }

        private static readonly string VsAssets = Environment.GetEnvironmentVariable("VS_ASSETS") ?? @"G:\Games\Vintagestory\assets";

        private static Shape LoadShape(string rel)
        {
            string path = Path.Combine(VsAssets, "survival", "shapes", rel.Replace('/', Path.DirectorySeparatorChar) + ".json");
            Shape s = JsonConvert.DeserializeObject<Shape>(File.ReadAllText(path));
            s.ResolveReferences(null, path);
            s.InitForAnimations(NullProxy.Create<ILogger>(), rel, "head");
            return s;
        }

        /// <summary>The first animator of a type (builds the pose tree that the cache keeps) and one that shares it (a cache hit).</summary>
        private static (ClientAnimator first, ClientAnimator second) CachedPair(Shape s)
        {
            var first = new ClientAnimator(() => 1.0, s.Animations, s.Elements, s.JointsById);
            var second = new ClientAnimator(() => 1.0, first.RootPoses, s.Animations, s.Elements, s.JointsById);
            return (first, second);
        }

        /// <summary>An animator with its own pose tree (the reference: what the entity alone would compute).</summary>
        private static ClientAnimator Private(Shape s) => new ClientAnimator(() => 1.0, s.Animations, s.Elements, s.JointsById);

        private static Dictionary<string, AnimationMetaData> Play(string code)
        {
            var d = new Dictionary<string, AnimationMetaData>(StringComparer.OrdinalIgnoreCase);
            if (code != null) d[code] = new AnimationMetaData { Code = code, Animation = code }.Init();
            return d;
        }

        /// <summary>Runs an animation for a few seconds of game time (the bear's die animation holds its last frame).</summary>
        private static void Run(ClientAnimator a, Dictionary<string, AnimationMetaData> anims, int frames = 240)
        {
            for (int i = 0; i < frames; i++) a.OnFrame(anims, 1f / 30f);
        }

        private static Vec3d Centre(float[] m, int off, ShapeElement el)
        {
            double cx = (el.To[0] - el.From[0]) / 32.0, cy = (el.To[1] - el.From[1]) / 32.0, cz = (el.To[2] - el.From[2]) / 32.0;
            return new Vec3d(
                m[off] * cx + m[off + 4] * cy + m[off + 8] * cz + m[off + 12],
                m[off + 1] * cx + m[off + 5] * cy + m[off + 9] * cz + m[off + 13],
                m[off + 2] * cx + m[off + 6] * cy + m[off + 10] * cz + m[off + 14]);
        }

        private static float[] Flat(ClientAnimator a, BodyShapeInfo info)
        {
            var mats = new float[info.Count * 16];
            var flat = new List<ElementPose>();
            void Walk(List<ElementPose> ps) { if (ps == null) return; foreach (ElementPose p in ps) { flat.Add(p); Walk(p.ChildElementPoses); } }
            Walk(a.RootPoses);
            Assert.Equal(info.Count, flat.Count);
            for (int i = 0; i < flat.Count; i++) Array.Copy(flat[i].AnimModelMatrix, 0, mats, i * 16, 16);
            return mats;
        }

        [Theory]
        [InlineData("entity/animal/mammal/bear/brown-adult", "die", "idle")]
        [InlineData("entity/animal/mammal/wolf/eurasian-adult", "death", "idle")]
        [InlineData("entity/animal/mammal/hooved/deer/whitetail/adult", "die", "idle")]
        public void CorpseKeepsItsOwnPoseWhileALivingOneSharesTheTree(string shape, string dieAnim, string liveAnim)
        {
            Shape s = LoadShape(shape);
            BodyShapeInfo info = BodyShapeInfo.For(null, s.Elements, s.Animations, null, null);
            (ClientAnimator corpse, ClientAnimator living) = CachedPair(s);
            ClientAnimator reference = Private(s);
            Run(corpse, Play(dieAnim));
            Run(reference, Play(dieAnim));
            // the frame order of SystemRenderEntities: the corpse first, then the living one of the same type
            Run(living, Play(liveAnim), 1);

            var own = new float[info.Count * 16];
            Assert.True(PoseMatrices.FillAll(corpse, info, own, new List<ElementPose>(), new float[16]));
            float[] truth = Flat(reference, info);
            float[] shared = Flat(corpse, info);

            double worstOwn = 0, worstShared = 0;
            string worstName = null;
            for (int i = 0; i < info.Count; i++)
            {
                ShapeElement el = info.Elements[i];
                if (el.From == null || el.To == null) continue;
                Vec3d t = Centre(truth, i * 16, el);
                double dOwn = Centre(own, i * 16, el).DistanceTo(t), dShared = Centre(shared, i * 16, el).DistanceTo(t);
                worstOwn = Math.Max(worstOwn, dOwn);
                if (dShared > worstShared) { worstShared = dShared; worstName = el.Name; }
            }
            log.WriteLine($"{shape}: per-entity pose off by at most {worstOwn:0.00000} blocks; the shared tree (the living one's {liveAnim}) by {worstShared:0.000} blocks ({worstName})");
            // the bug: the shared tree now holds the living creature's pose, far from where the corpse is drawn
            Assert.True(worstShared > 0.3, "the shared pose tree should hold the living creature's pose");
            // the fix: the corpse's own joint matrices give exactly its drawn pose
            Assert.True(worstOwn < 1e-3, "per-entity matrices must match the corpse's own pose");
        }

        [Fact]
        public void NotYetAnimatedGivesTheRestPose()
        {
            Shape s = LoadShape("entity/animal/mammal/bear/brown-adult");
            BodyShapeInfo info = BodyShapeInfo.For(null, s.Elements, s.Animations, null, null);
            ClientAnimator a = Private(s);
            // no animation has run: the animator reports its default pose (identity joints) = the rest pose the mesh was built in
            var own = new float[info.Count * 16];
            Assert.True(PoseMatrices.FillAll(a, info, own, new List<ElementPose>(), new float[16]));
            for (int i = 0; i < info.Count; i++)
            {
                ShapeElement el = info.Elements[i];
                if (el.From == null || el.To == null) continue;
                Assert.True(Centre(own, i * 16, el).DistanceTo(Centre(info.RestMats, i * 16, el)) < 1e-3, el.Name);
            }
        }

        [Fact]
        public void ComposeIsJointTimesBindAndRejectsBadSlots()
        {
            var rnd = new Random(7);
            var joints = new float[16 * 3];
            for (int j = 0; j < 3; j++)
            {
                float[] m = Mat4f.Create();
                Mat4f.RotateY(m, m, (float)rnd.NextDouble() * 3f);
                Mat4f.Translate(m, m, (float)rnd.NextDouble(), (float)rnd.NextDouble(), (float)rnd.NextDouble());
                Array.Copy(m, 0, joints, j * 16, 16);
            }
            float[] bind = Mat4f.Create();
            Mat4f.RotateX(bind, bind, 0.7f);
            Mat4f.Translate(bind, bind, 0.2f, 0.5f, -0.3f);
            var got = new float[16];
            Assert.True(PoseMatrices.Compose(joints, 2, bind, got));
            var j2 = new float[16];
            Array.Copy(joints, 32, j2, 0, 16);
            float[] want = Mat4f.Mul(new float[16], j2, bind);
            for (int i = 0; i < 16; i++) Assert.Equal(want[i], got[i], 5);
            // out of range, negative, or a slot that was never computed (zeroed array): no matrix
            Assert.False(PoseMatrices.Compose(joints, 3, bind, got));
            Assert.False(PoseMatrices.Compose(joints, -1, bind, got));
            Assert.False(PoseMatrices.Compose(new float[32], 1, bind, got));
            Assert.False(PoseMatrices.Compose(null, 0, bind, got));
        }
    }
}
