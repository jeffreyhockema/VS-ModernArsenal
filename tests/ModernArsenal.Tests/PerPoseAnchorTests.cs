using System;
using System.IO;
using ModernArsenal.Firearms.Client.ViewModel;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v051-hands3: per-pose hand anchors (VmAnchor "ads" / "sprint" variants), ADS part offsets (VmAdsPart) and the per-gun
    /// adsFov / adsShoulder keys.</summary>
    public class PerPoseAnchorTests
    {
        private static VmAnchor Parse(string json) => VmAnchor.Parse(JObject.Parse(json));

        [Fact]
        public void AnchorWithoutVariantsResolvesToItself()
        {
            VmAnchor a = Parse("{ \"hand\": \"L\", \"pos\": [1, 2, 3], \"x\": [1, 0, 0], \"y\": [0, -1, 0] }");
            Assert.False(a.HasVariants);
            float[] p = new float[3], x = new float[3], y = new float[3];
            a.Resolve(1f, 1f, p, x, y);
            Assert.Equal(new float[] { 1, 2, 3 }, p);
            Assert.Equal(new float[] { 1, 0, 0 }, x);
            Assert.Equal(new float[] { 0, -1, 0 }, y);
        }

        [Fact]
        public void VariantsBlendHipToAdsThenToSprint()
        {
            VmAnchor a = Parse("{ \"hand\": \"L\", \"pos\": [0, 0, 0], \"x\": [1, 0, 0], \"y\": [0, 1, 0],"
                + " \"ads\": { \"pos\": [10, 0, 0], \"x\": [0, 0, 1] }, \"sprint\": { \"pos\": [0, 10, 0], \"y\": [0, 0, 1] } }");
            Assert.True(a.HasVariants);
            float[] p = new float[3], x = new float[3], y = new float[3];
            a.Resolve(0f, 0f, p, x, y);
            Assert.Equal(new float[] { 0, 0, 0 }, p);
            a.Resolve(0.5f, 0f, p, x, y);
            Assert.Equal(5f, p[0], 5);
            Assert.Equal(0.5f, x[0], 5); Assert.Equal(0.5f, x[2], 5);   // lerped, normalized by the solver
            Assert.Equal(1f, y[1], 5);                                  // the ads variant has no y: the anchor's own
            a.Resolve(1f, 1f, p, x, y);                                 // sprint wins over ads (applied last, like the gun pose)
            Assert.Equal(new float[] { 0, 10, 0 }, p);
            Assert.Equal(new float[] { 1, 0, 0 }, x);                   // the sprint variant has no x: the anchor's own
            Assert.Equal(new float[] { 0, 0, 1 }, y);
        }

        [Fact]
        public void VariantWithoutPosIsIgnored()
        {
            VmAnchor a = Parse("{ \"hand\": \"L\", \"pos\": [1, 2, 3], \"ads\": { \"x\": [0, 0, 1] } }");
            Assert.Null(a.Ads);
            Assert.False(a.HasVariants);
        }

        [Fact]
        public void AdsPartWeightIsZeroBelowFromAndOneAtFullAds()
        {
            var p = new VmAdsPart { From = 0.5f };
            Assert.Equal(0f, p.Weight(0.3f));
            Assert.Equal(0f, p.Weight(0.5f));
            Assert.Equal(0.5f, p.Weight(0.75f), 5);
            Assert.Equal(1f, p.Weight(1f), 5);
        }

        [Fact]
        public void LiveConfigHuntingRiflesCarryTheirAdsKeys()
        {
            var cfg = ViewModelConfig.FromJson(JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "config", "viewmodel.json"))));
            VmGunConfig g = cfg.ForId("marlin39a", "hunting");
            Assert.False(float.IsNaN(g.AdsFov));
            Assert.NotNull(g.AdsShoulder);
            Assert.True(g.AdsParts.ContainsKey("stock"));
            Assert.InRange(g.AdsClipDamp, 0.01f, 1f);
            Assert.True(g.Anchors["gripL"].Ads != null && g.Anchors["gripL"].Sprint != null);
            Assert.NotNull(g.Anchors["lever"].Ads);   // the lever anchor copies the firing grip with its variant
            VmGunConfig m4 = cfg.ForId("m4a1", "rifle");
            Assert.True(float.IsNaN(m4.AdsFov));      // guns without the key keep the global ADS FOV
            Assert.Null(m4.AdsShoulder);
            Assert.Equal(0f, m4.AdsClipDamp);
        }
    }
}
