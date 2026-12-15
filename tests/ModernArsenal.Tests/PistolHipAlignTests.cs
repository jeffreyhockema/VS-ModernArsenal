using System;
using System.Collections.Generic;
using System.IO;
using ModernArsenal.Firearms.Client.ViewModel;
using Newtonsoft.Json.Linq;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06p-pistols: hand-normalized pistol hip pose (HipGripAlign) and the per-grip trigger-off pose / "grip" clips (ArmsConfig).</summary>
    public class PistolHipAlignTests
    {
        // ------------------------------------------------------------------ pure helpers
        [Fact]
        public void HandIsThePalmCentreAlongX()
        {
            float[] h = HipGripAlign.Hand(new float[] { 1, 2, 3 }, new float[] { 2, 0, 0 }, 0.5f);   // x is normalized
            Assert.Equal(1f + 1.65f * 0.5f, h[0], 5);
            Assert.Equal(2f, h[1], 5);
            Assert.Equal(3f, h[2], 5);
            Assert.Equal(new float[] { 1, 2, 3 }, HipGripAlign.Hand(new float[] { 1, 2, 3 }, null, 1f));
            Assert.Null(HipGripAlign.Hand(null, new float[] { 1, 0, 0 }, 1f));
        }

        [Fact]
        public void HipPointKeepsTheReferenceHandToSightOffset()
        {
            float[] refHand = { -0.3f, 1.9f, 7.7f }, refSight = { 3.7f, 4.94f, 8f }, hand = { 0.3f, 2.2f, 7.9f };
            float[] p = HipGripAlign.HipPoint(hand, refHand, refSight);
            for (int i = 0; i < 3; i++) Assert.Equal(refSight[i] - refHand[i], p[i] - hand[i], 5);
            // the reference gun itself: hip point == its sight
            float[] self = HipGripAlign.HipPoint(refHand, refHand, refSight);
            for (int i = 0; i < 3; i++) Assert.Equal(refSight[i], self[i], 5);
            Assert.Null(HipGripAlign.HipPoint(hand, null, refSight));
        }

        [Fact]
        public void BlendGoesFromHipPointToSightWithAds()
        {
            float[] hip = { 16, 32, 48 }, sight = { 0.5f, 0.25f, 0.5f };
            HipGripAlign.Blend(hip, sight, 0f, out float x, out float y, out float z);
            Assert.Equal(1f, x, 6); Assert.Equal(2f, y, 6); Assert.Equal(3f, z, 6);
            HipGripAlign.Blend(hip, sight, 1f, out x, out y, out z);
            Assert.Equal(sight[0], x); Assert.Equal(sight[1], y); Assert.Equal(sight[2], z);   // ADS: exactly the sight
            HipGripAlign.Blend(hip, sight, 0.5f, out x, out _, out _);
            Assert.Equal(0.75f, x, 6);
            HipGripAlign.Blend(null, sight, 0f, out x, out y, out z);                             // no hipAlign: the sight, always
            Assert.Equal(sight[0], x); Assert.Equal(sight[1], y); Assert.Equal(sight[2], z);
        }

        [Fact]
        public void ResolveReportsAMissingReference()
        {
            var guns = JObject.Parse("{ \"a\": { \"sight\": [1, 2, 3] }, \"b\": { \"sight\": [1, 2, 3], \"anchors\": { \"gripR\": { \"pos\": [0, 0, 0], \"x\": [1, 0, 0] } } } }");
            Assert.Null(HipGripAlign.Resolve("zz", new float[3], null, 1f, guns, null, null, out string err));
            Assert.Contains("unknown", err);
            Assert.Null(HipGripAlign.Resolve("a", new float[3], null, 1f, guns, null, null, out err));
            Assert.NotNull(err);
            float[] p = HipGripAlign.Resolve("b", new float[] { 1, 1, 1 }, new float[] { 1, 0, 0 }, 1f, guns, null, null, out err);
            Assert.Null(err);
            Assert.Equal(new float[] { 2, 3, 4 }, p);
            Assert.Null(HipGripAlign.Resolve(null, new float[3], null, 1f, guns, null, null, out err));
            Assert.Null(err);
        }

        // ------------------------------------------------------------------ the shipped config
        private static readonly JObject Vm = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "config", "viewmodel.json")));

        private static string Category(string id)
        {
            string f = Path.Combine(BTest.AssetDir(), "itemtypes", "gun", id + ".json");
            return File.Exists(f) ? (string)JObject.Parse(File.ReadAllText(f))["attributes"]?["firearm"]?["category"] : null;
        }

        private static IEnumerable<(string id, string cat)> Guns()
        {
            foreach (var p in ((JObject)Vm["guns"]).Properties())
            {
                string c = Category(p.Name);
                if (c != null) yield return (p.Name, c);
            }
        }

        /// <summary>Eye-space firing-hand point of a gun at a pose (ViewModelAnimator.ComputePose without motion / clip / kick).</summary>
        private static float[] EyeHand(VmGunConfig g, VmPose pose, float adsE)
        {
            float[] sight = { g.Sight[0] / 16f, g.Sight[1] / 16f, g.Sight[2] / 16f };
            HipGripAlign.Blend(g.HipPoint, sight, adsE, out float sx, out float sy, out float sz);
            float px = pose.Pos[0] * (1 - adsE), py = pose.Pos[1] * (1 - adsE), pz = pose.Pos[2] + (g.AdsDist - pose.Pos[2]) * adsE;
            float[] M = Mat4f.Create();
            Mat4f.Translate(M, M, px, py, -pz);
            Mat4f.RotateY(M, M, 90f * GameMath.DEG2RAD);
            Mat4f.RotateY(M, M, pose.Rot[1] * (1 - adsE) * GameMath.DEG2RAD);
            Mat4f.RotateZ(M, M, pose.Rot[2] * (1 - adsE) * GameMath.DEG2RAD);
            Mat4f.RotateX(M, M, pose.Rot[0] * (1 - adsE) * GameMath.DEG2RAD);
            Mat4f.Scale(M, M, g.Scale, g.Scale, g.Scale);
            Mat4f.Translate(M, M, -sx, -sy, -sz);
            VmAnchor a = g.Anchors["gripR"];
            float[] h = HipGripAlign.Hand(a.Pos, a.X, g.Arms.HandScale);
            float[] o = Mat4f.MulWithVec4(M, new[] { h[0] / 16f, h[1] / 16f, h[2] / 16f, 1f });
            return new[] { o[0], o[1], o[2] };
        }

        private static float Dist(float[] a, float[] b) => (float)Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));

        [Fact]
        public void EveryPistolHoldsItsFiringHandWhereTheM1911Does()
        {
            var cfg = ViewModelConfig.FromJson(Vm);
            VmGunConfig r = cfg.ForId("m1911", "pistol");
            Assert.Equal("m1911", r.HipAlign);
            float[] refHip = EyeHand(r, r.Hip, 0f), refSprint = EyeHand(r, r.Sprint, 0f);
            int n = 0;
            foreach (var (id, cat) in Guns())
            {
                if (cat != "pistol") continue;
                VmGunConfig g = cfg.ForId(id, cat);
                Assert.NotNull(g.HipPoint);
                Assert.True(Dist(EyeHand(g, g.Hip, 0f), refHip) < 1e-4f, id + " hip hand off by " + Dist(EyeHand(g, g.Hip, 0f), refHip));
                Assert.True(Dist(EyeHand(g, g.Sprint, 0f), refSprint) < 1e-4f, id + " sprint hand");
                // ADS keeps placing the sight on the view axis at adsDist: the hip point has blended out completely
                HipGripAlign.Blend(g.HipPoint, new[] { g.Sight[0] / 16f, g.Sight[1] / 16f, g.Sight[2] / 16f }, 1f, out float sx, out float sy, out float sz);
                Assert.Equal(g.Sight[0] / 16f, sx); Assert.Equal(g.Sight[1] / 16f, sy); Assert.Equal(g.Sight[2] / 16f, sz);
                n++;
            }
            Assert.True(n >= 4, "expected the four pistols, got " + n);
        }

        [Fact]
        public void WithoutAlignmentTheM9AndDeagleHandsWereCentimetresOff()
        {
            // documents the bug the user saw (poses placed the sight): M9 hands ~6 cm further out, Deagle ~4 cm closer
            var cfg = ViewModelConfig.FromJson(Vm);
            VmGunConfig r = cfg.ForId("m1911", "pistol");
            float[] refHip = EyeHand(r, r.Hip, 0f);
            foreach (string id in new[] { "m9", "deagle" })
            {
                VmGunConfig g = cfg.ForId(id, "pistol");
                float[] keep = g.HipPoint;
                g.HipPoint = null;
                Assert.True(Dist(EyeHand(g, g.Hip, 0f), refHip) > 0.03f, id);
                g.HipPoint = keep;
            }
        }

        [Fact]
        public void OnlyPistolsAreAligned()
        {
            var cfg = ViewModelConfig.FromJson(Vm);
            foreach (var (id, cat) in Guns())
            {
                VmGunConfig g = cfg.ForId(id, cat);
                if (cat == "pistol") Assert.NotNull(g.HipPoint);
                else Assert.Null(g.HipPoint);
            }
        }

        [Fact]
        public void GunCanOptOutOfItsCategoryAlignment()
        {
            var o = (JObject)Vm.DeepClone();
            ((JObject)o["guns"]["m9"])["hipAlign"] = JValue.CreateNull();
            var cfg = ViewModelConfig.FromJson(o);
            Assert.Null(cfg.ForId("m9", "pistol").HipPoint);
            Assert.NotNull(cfg.ForId("deagle", "pistol").HipPoint);
        }

        // ------------------------------------------------------------------ fingers (S&W Model 27 fire pose)
        [Fact]
        public void PistolGripHasItsOwnTriggerOffPose()
        {
            var cfg = ViewModelConfig.FromJson(Vm);
            Assert.Equal("pistolTriggerOff", cfg.Arms.OffPose("pistolTrigger"));
            Assert.Equal("triggerOff", cfg.Arms.OffPose("trigger"));     // rifles: unchanged
            Assert.Equal("triggerOff", cfg.Arms.OffPose(null));
            Assert.Equal("triggerOff", cfg.Arms.OffPose("nope"));
            Assert.Null(cfg.Arms.Pose("pistolTriggerOff").Off);         // "off" is not inherited through "base"
            // pistolTriggerOff = the pistol thumb (along the frame), the index off the trigger like triggerOff
            float[] p = cfg.Arms.Pose("pistolTriggerOff").V, pt = cfg.Arms.Pose("pistolTrigger").V, off = cfg.Arms.Pose("triggerOff").V;
            for (int i = 0; i < 4; i++) Assert.Equal(pt[i], p[i]);       // thumb
            for (int i = 4; i < 8; i++) Assert.Equal(off[i], p[i]);      // index
        }

        [Fact]
        public void RevolverShotIsAGripClip()
        {
            var cfg = ViewModelConfig.FromJson(Vm);
            VmClip c = cfg.Clip(cfg.ForId("sw27", "pistol").ClipName("shot"));
            Assert.NotNull(c);
            Assert.True(c.Grip);
            Assert.Null(c.HandsR);
            foreach (var p in ((JObject)Vm["clips"]).Properties())
                if (p.Name != "revolver-shot" && p.Name != "lewis-shot" && p.Name != "ppsh-shot" && p.Name != "mp40-shot") Assert.False(cfg.Clip(p.Name).Grip, p.Name);   // 0.520: the Lewis pan step is the second parts-only shot clip; 0.520.0-pre.4: the PPSh bolt (cocking handle) and the MP40 cocking handle
        }
    }
}
