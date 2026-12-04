using System.IO;
using ModernArsenal.Firearms;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Holster;
using ModernArsenal.Shared;
using Newtonsoft.Json.Linq;
using ProtoBuf;
using Vintagestory.API.Common;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v052-gaps: third-person stab / draw pose choice, draw speed, the server draw-pose window and the bayonet block hit rules.</summary>
    public class V052GapsTests
    {
        private static string AssetsDir()
        {
            string dir = System.AppContext.BaseDirectory;
            while (dir != null)
            {
                string probe = Path.Combine(dir, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(probe)) return probe;
                dir = Path.GetDirectoryName(dir);
            }
            throw new DirectoryNotFoundException("ModernArsenal/assets/modernarsenal not found");
        }

        private static FirearmProps Rifle(bool actions = true) => new FirearmProps
        {
            Valid = true, GunId = "ak47", Category = "rifle",
            HoldAnimation = "ma-hold-rifle", AimAnimation = "ma-aim-rifle", SprintAnimation = "ma-sprint-rifle", ReloadAnimation = "ma-reload-rifle",
            StabAnimation = actions ? "ma-stab-rifle" : null, DrawAnimation = actions ? "ma-draw-rifle" : null,
        };

        [Fact]
        public void PoseSelectPriorities()
        {
            FirearmProps p = Rifle();
            Assert.Equal("ma-hold-rifle", TpPose.Select(p, false, false, false, false, false, false));
            Assert.Equal("ma-stab-rifle", TpPose.Select(p, true, true, true, false, true, false));       // the stab wins over aim and sprint
            Assert.Equal("ma-draw-rifle", TpPose.Select(p, true, false, false, false, true, true));      // the draw wins over the stab
            Assert.Equal("ma-reload-rifle", TpPose.Select(p, true, false, false, true, true, true));     // a reload wins over everything
            Assert.Equal("ma-sprint-rifle", TpPose.Select(p, false, false, true, false, false, false));
            Assert.Equal("ma-aim-rifle", TpPose.Select(p, false, true, true, false, false, false));
            Assert.Null(TpPose.Select(null, false, false, false, false, true, true));
        }

        [Fact]
        public void PoseSelectWithoutActionAnimationsFallsBack()
        {
            FirearmProps p = Rifle(false);
            Assert.Equal("ma-aim-rifle", TpPose.Select(p, false, false, false, false, true, false));     // a stab raises the gun, as before
            Assert.Equal("ma-hold-rifle", TpPose.Select(p, false, false, false, false, false, true));    // no draw animation: the hold pose
            // the old overload is the new one without actions
            Assert.Equal(TpPose.Select(Rifle(), true, false, false, false), TpPose.Select(Rifle(), true, false, false, false, false, false));
        }

        [Theory]
        [InlineData(0.8f, 0.8f, 1f)]
        [InlineData(0.8f, 1.6f, 0.5f)]
        [InlineData(0.4f, 0.2f, 2f)]
        [InlineData(0.8f, 0f, 1f)]        // HolsterDrawTimeMult 0: no window, speed irrelevant
        [InlineData(0.8f, 100f, 0.2f)]    // clamped
        [InlineData(0.8f, 0.05f, 8f)]
        [InlineData(0f, 1f, 1f)]
        [InlineData(0.8f, float.NaN, 1f)]
        public void DrawSpeedFollowsTheDrawTime(float baseSec, float actualSec, float expected)
            => Assert.Equal(expected, TpPose.DrawSpeed(baseSec, actualSec), 3);

        [Fact]
        public void BaseDrawSecondsByCategory()
        {
            Assert.Equal(HolsterRules.PistolDrawSeconds, HolsterRules.BaseDrawSeconds("pistol"));
            Assert.Equal(HolsterRules.LongDrawSeconds, HolsterRules.BaseDrawSeconds("rifle"));
            Assert.Equal(HolsterRules.LongDrawSeconds, HolsterRules.BaseDrawSeconds("lmg"));
        }

        [Fact]
        public void ServerDrawPoseCoversTheWindowMinusToleranceOfTheDrawnStackOnly()
        {
            var drawn = new ItemStack();
            var other = new ItemStack();
            const string uid = "v052-gaps-test";
            try
            {
                HolsterHooks.SetServerDraw(uid, 1800, drawn, 1000);
                Assert.True(HolsterHooks.ServerDrawPose(uid, 1000, drawn, out float sec));
                Assert.Equal(0.8f, sec, 3);
                Assert.True(HolsterHooks.ServerDrawPose(uid, 1699, drawn, out _));      // v052-fixes: the last 100 ms (the lockout tolerance) belong to a thrust, not the draw pose
                Assert.False(HolsterHooks.ServerDrawPose(uid, 1750, drawn, out _));
                Assert.False(HolsterHooks.ServerDrawing(uid, 1750, drawn));             // (same tolerance as the pose)
                Assert.False(HolsterHooks.ServerDrawPose(uid, 1800, drawn, out _));
                Assert.False(HolsterHooks.ServerDrawPose(uid, 1200, other, out _));     // another gun in the hand
                HolsterHooks.SetServerDraw(uid, 1800, drawn);                            // no start time: no draw pose
                Assert.False(HolsterHooks.ServerDrawPose(uid, 1200, drawn, out _));
                Assert.True(HolsterHooks.ServerDrawing(uid, 1200, drawn));
            }
            finally { HolsterHooks.ClearServer(uid); }
            Assert.False(HolsterHooks.ServerDrawPose(uid, 1200, drawn, out _));
        }

        [Theory]
        [InlineData("Wood", BayonetImpact.Wood)]
        [InlineData("Plant", BayonetImpact.Wood)]
        [InlineData("Soil", BayonetImpact.Soft)]
        [InlineData("Sand", BayonetImpact.Soft)]
        [InlineData("Gravel", BayonetImpact.Soft)]
        [InlineData("Snow", BayonetImpact.Soft)]
        [InlineData("Leaves", BayonetImpact.Soft)]
        [InlineData("Cloth", BayonetImpact.Soft)]
        [InlineData("Other", BayonetImpact.Soft)]
        [InlineData("SomethingModded", BayonetImpact.Soft)]
        [InlineData("Stone", BayonetImpact.Stone)]
        [InlineData("Ore", BayonetImpact.Stone)]
        [InlineData("Brick", BayonetImpact.Stone)]
        [InlineData("Ceramic", BayonetImpact.Stone)]
        [InlineData("Glass", BayonetImpact.Stone)]
        [InlineData("Ice", BayonetImpact.Stone)]
        [InlineData("Mantle", BayonetImpact.Stone)]
        [InlineData("Metal", BayonetImpact.Metal)]
        [InlineData("Air", BayonetImpact.None)]
        [InlineData("Liquid", BayonetImpact.None)]
        [InlineData("Lava", BayonetImpact.None)]
        [InlineData("Fire", BayonetImpact.None)]
        [InlineData(null, BayonetImpact.None)]
        public void ImpactClassOfMaterial(string material, BayonetImpact expected) => Assert.Equal(expected, BayonetRules.ImpactOf(material));

        [Fact]
        public void EveryGameMaterialHasAClassAndSparksOnlyOnHardOnes()
        {
            foreach (EnumBlockMaterial m in System.Enum.GetValues(typeof(EnumBlockMaterial)))
            {
                BayonetImpact k = BayonetRules.ImpactOf(m.ToString());
                Assert.Equal(k == BayonetImpact.None, BayonetRules.ImpactSound(k) == null);
                Assert.Equal(k == BayonetImpact.Stone || k == BayonetImpact.Metal, BayonetRules.Sparks(k));
            }
            Assert.Equal(BayonetImpact.Wood, BayonetRules.ImpactOf(EnumBlockMaterial.Wood.ToString()));
        }

        [Fact]
        public void ImpactSoundsExist()
        {
            string dir = Path.Combine(AssetsDir(), "sounds");
            foreach (BayonetImpact k in new[] { BayonetImpact.Wood, BayonetImpact.Soft, BayonetImpact.Stone, BayonetImpact.Metal })
            {
                string rel = BayonetRules.ImpactSound(k).Substring("modernarsenal:sounds/".Length);
                int n = 0;
                while (File.Exists(Path.Combine(dir, rel + (n + 1) + ".ogg"))) n++;
                Assert.InRange(n, 2, 4);   // 2 to 4 variants
            }
        }

        [Fact]
        public void BlockHitWear()
        {
            Assert.Equal(1, BayonetRules.BlockWear(1f, 1f, true));
            Assert.Equal(0, BayonetRules.BlockWear(1f, 1f, false));
            Assert.Equal(0, BayonetRules.BlockWear(1f, 0f, true));   // BayonetWearMult 0: no wear at all
            Assert.Equal(BayonetRules.Wear(2f, 1.5f), BayonetRules.BlockWear(2f, 1.5f, true));
        }

        [Fact]
        public void ImpactPacketIsSmall()
        {
            var pkt = new BayonetImpactPacket { X = 512345.31, Y = 121.72, Z = 498765.5, BlockX = 512345, BlockY = 121, BlockZ = 498765, Face = 5, Kind = (int)BayonetImpact.Stone };
            using var ms = new MemoryStream();
            Serializer.Serialize(ms, pkt);
            Assert.True(ms.Length <= 48, ms.Length + " B");
        }

        [Fact]
        public void StabWindowCoversTheAnimation() => Assert.InRange(TpPose.StabMs, 400, 900);

        [Theory]
        [InlineData(HolsterPlace.None, HolsterPlace.Sling, TpPose.StowLong)]
        [InlineData(HolsterPlace.None, HolsterPlace.Holster, TpPose.StowPistol)]
        [InlineData(HolsterPlace.None, HolsterPlace.FreeSlot, null)]
        [InlineData(HolsterPlace.None, HolsterPlace.None, null)]
        [InlineData(HolsterPlace.Sling, HolsterPlace.Holster, null)]   // a swap: the drawn gun's draw pose plays instead
        [InlineData(HolsterPlace.Holster, HolsterPlace.Sling, null)]
        [InlineData(HolsterPlace.Sling, HolsterPlace.None, null)]
        public void StowMotionOnlyForAPureStow(HolsterPlace drawFrom, HolsterPlace stowTo, string want)
            => Assert.Equal(want, TpPose.StowFor(drawFrom, stowTo));

        [Fact]
        public void HolsterResultCarriesTheStowPlace()
        {
            using var ms = new MemoryStream();
            Serializer.Serialize(ms, new HolsterResultPacket { Ok = true, Stow = (int)HolsterPlace.Holster });
            ms.Position = 0;
            var back = Serializer.Deserialize<HolsterResultPacket>(ms);
            Assert.Equal((int)HolsterPlace.Holster, back.Stow);
            Assert.Equal(0, back.DrawMs);
        }

        // VS reads all three axes of a key group once one is set (Animation.lerpKeyFrameElement); a key with offsetX/Y but no
        // offsetZ threw "Nullable object must have a value" on every server tick while the stab played (AutoShot round 1)
        [Fact]
        public void EveryThirdPersonKeySetsWholeAxisGroups()
        {
            var patch = JArray.Parse(File.ReadAllText(Path.Combine(AssetsDir(), "patches", "player-tppose.json")));
            string[][] groups = { new[] { "offsetX", "offsetY", "offsetZ" }, new[] { "rotationX", "rotationY", "rotationZ" }, new[] { "stretchX", "stretchY", "stretchZ" } };
            int keys = 0;
            foreach (var op in patch)
            {
                if (op["value"]?["keyframes"] is not JArray kfs) continue;
                foreach (var kf in kfs)
                    foreach (var el in ((JObject)kf["elements"]).Properties())
                    {
                        var k = (JObject)el.Value; keys++;
                        foreach (var g in groups)
                        {
                            int n = 0; foreach (var a in g) if (k[a] != null) n++;
                            Assert.True(n == 0 || n == 3, $"{op["value"]["code"]} frame {kf["frame"]} {el.Name} sets {n} of {g[0]}..");
                        }
                    }
            }
            Assert.True(keys > 500);
        }
    }
}
