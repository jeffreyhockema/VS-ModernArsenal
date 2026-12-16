using System.IO;
using ModernArsenal.Firearms.Client.ViewModel;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.600 fix2: per-attachment hip-pose offsets (viewmodel.json guns.&lt;id&gt;.attachHip, VmGunConfig.AttachHip / AddAttachHip,
    /// summed into VmMeshSet.HipOffset and added to the hip pose by ViewModelAnimator.ComputePose), and the M79 support hand's ADS variant.</summary>
    public class AttachHipTests
    {
        private static JObject Vm => JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "config", "viewmodel.json")));

        [Fact]
        public void OffsetsSumPerFittedAttachmentAndStayNullWithout()
        {
            var cfg = ViewModelConfig.FromJson(JObject.Parse(
                "{ \"guns\": { \"t\": { \"attachHip\": { \"attachment-a\": { \"pos\": [0.01, 0.02, 0], \"rot\": [1, 2, 3] }, \"attachment-b\": { \"rot\": [0, 1, 0] } } } } }"));
            VmGunConfig g = cfg.ForId("t", "rifle");
            Assert.Null(g.AddAttachHip(null, "attachment-c"));
            Assert.Null(g.AddAttachHip(null, null));
            VmPose s = g.AddAttachHip(null, "attachment-a");
            s = g.AddAttachHip(s, "attachment-b");
            Assert.Equal(new[] { 0.01f, 0.02f, 0f }, s.Pos);
            Assert.Equal(new[] { 1f, 3f, 3f }, s.Rot);
            Assert.Empty(cfg.ForId("u", "rifle").AttachHip);   // a gun without the key: no offsets
        }

        [Fact]
        public void LiveM4A1ShowsItsM203AtTheHipAndEveryKeyIsAnAttachment()
        {
            JObject vm = Vm;
            var cfg = ViewModelConfig.FromJson(vm);
            VmGunConfig m4 = cfg.ForId("m4a1", "rifle");
            Assert.True(m4.AttachHip.TryGetValue("attachment-m203", out VmPose o));
            Assert.True(o.Pos[1] > 0f, "the gun comes up so the launcher under the handguard is on screen");
            foreach (var gun in ((JObject)vm["guns"]).Properties())
                if (gun.Value["attachHip"] is JObject ah)
                    foreach (var p in ah.Properties())
                        Assert.True(File.Exists(Path.Combine(BTest.AssetDir(), "itemtypes", "attachment", p.Name.Replace("attachment-", "") + ".json")), gun.Name + ": " + p.Name);
        }

        [Fact]
        public void M79SupportHandHasAnAdsVariant()
        {
            VmGunConfig m79 = ViewModelConfig.FromJson(Vm).ForId("m79", "launcher");
            VmAnchor a = m79.Anchors["gripL"];
            Assert.NotNull(a.Ads);
            Assert.NotNull(a.Sprint);
            Assert.True(a.Ads.Pos[0] > a.Pos[0], "at ADS the hand slides forward along the forend, behind the receiver");
        }
    }
}
