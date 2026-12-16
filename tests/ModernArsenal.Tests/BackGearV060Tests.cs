using System;
using System.IO;
using ModernArsenal.Holster;
using ModernArsenal.Showcase;
using Newtonsoft.Json;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v060-fix-back: the drawn sling strap and holster belt (StrapMesh geometry, config) and the one world scale of the gun rack.</summary>
    public class BackGearV060Tests
    {
        private static HolsterPlacement Config()
            => JsonConvert.DeserializeObject<HolsterPlacement>(File.ReadAllText(Path.Combine(HolsterRulesTestsAssets(), "config", "holster.json")));

        private static string HolsterRulesTestsAssets()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                string p = Path.Combine(dir, "ModernArsenal", "assets", "modernarsenal");
                if (Directory.Exists(p)) return p;
            }
            throw new DirectoryNotFoundException("mod assets");
        }

        [Fact]
        public void GearConfig_HasStrapBeltAndLeather()
        {
            HolsterPlacement p = Config();
            Assert.NotNull(p.Strap);
            Assert.NotNull(p.Belt);
            Assert.NotNull(p.Leather);
            Assert.Equal("UpperTorso", p.Strap.Element);
            Assert.Equal("LowerTorso", p.Belt.Element);
            Assert.StartsWith("game:", p.Leather.Texture);
            Assert.Equal(4, p.Leather.Band.Length);
        }

        [Fact]
        public void Strap_RunsAreOutsideTheTorso_AndFramesAreOrthonormal()
        {
            HolsterPlacement.StrapSpec s = Config().Strap;
            foreach (bool gun in new[] { false, true })
            {
                var runs = gun ? StrapMesh.SlingRuns(s, new Vec3d(8, 4, 2), new Vec3d(8, 1, 5)) : StrapMesh.SlingRuns(s, null, null);
                Assert.True(runs.Count >= 4);
                foreach (StrapMesh.Run r in runs)
                {
                    double[] f = StrapMesh.Frame(r);
                    Assert.NotNull(f);
                    for (int a = 0; a < 3; a++)
                    {
                        Assert.Equal(1.0, Math.Sqrt(f[a * 4] * f[a * 4] + f[a * 4 + 1] * f[a * 4 + 1] + f[a * 4 + 2] * f[a * 4 + 2]), 3);
                        for (int b = a + 1; b < 3; b++)
                            Assert.Equal(0.0, f[a * 4] * f[b * 4] + f[a * 4 + 1] * f[b * 4 + 1] + f[a * 4 + 2] * f[b * 4 + 2], 3);
                    }
                    // the run's middle is not inside the UpperTorso box (local 0..5 x 0..5 x 0..6.2): the strap lies on the body, not in it
                    double mx = (r.A.X + r.B.X) / 2, my = (r.A.Y + r.B.Y) / 2, mz = (r.A.Z + r.B.Z) / 2;
                    bool inside = mx > 0.05 && mx < 4.95 && my > 0.05 && my < 4.95 && mz > 0.05 && mz < 6.15;
                    Assert.False(inside, "strap run inside the torso at " + mx + "," + my + "," + mz);
                }
            }
        }

        [Fact]
        public void Belt_GoesRoundTheLowerTorso()
        {
            HolsterPlacement.BeltSpec b = Config().Belt;
            var runs = StrapMesh.BeltRuns(b);
            Assert.Equal(5, runs.Count);   // front, back, two sides, buckle
            foreach (StrapMesh.Run r in runs)
            {
                double mx = (r.A.X + r.B.X) / 2, mz = (r.A.Z + r.B.Z) / 2;
                Assert.False(mx > 0 && mx < b.Size[0] && mz > 0 && mz < b.Size[1], "belt run inside the body");
            }
        }

        private static MeshData Box(float lenU, float hU, float wU)
            => CubeMeshUtil.GetCube(lenU / 32f, hU / 32f, wU / 32f, new Vec3f(0.5f, 0.5f, 0.5f));

        private static float[] Bounds(MeshData m)
        {
            var b = new[] { float.MaxValue, float.MaxValue, float.MaxValue, float.MinValue, float.MinValue, float.MinValue };
            for (int i = 0; i < m.VerticesCount; i++)
                for (int k = 0; k < 3; k++)
                {
                    b[k] = Math.Min(b[k], m.xyz[i * 3 + k]);
                    b[k + 3] = Math.Max(b[k + 3], m.xyz[i * 3 + k]);
                }
            return b;
        }

        [Fact]
        public void Rack_OneWorldScale_PistolsCentred_LongestCapped()
        {
            // an M4-sized box (27 shape units) and a pistol (7 u) at the same world scale; a 60 u gun capped at MaxLenLong
            float[] m4 = Bounds(RackLayout.Pose(Box(27f, 9.6f, 2.2f), 1, false, 0f));
            float[] ps = Bounds(RackLayout.Pose(Box(7f, 4.9f, 1.2f), 0, true, 0f));
            float[] big = Bounds(RackLayout.Pose(Box(60f, 8f, 3f), 2, false, 0f, true));
            Assert.Equal(27f * RackLayout.WorldScale, (m4[3] - m4[0]) * 16f, 2);
            Assert.Equal(7f * RackLayout.WorldScale, (ps[3] - ps[0]) * 16f, 2);
            Assert.Equal(RackLayout.MaxLenLong, (big[3] - big[0]) * 16f, 2);
            Assert.Equal(0.5f, (ps[0] + ps[3]) / 2f, 3);   // pistol centred on the middle hook
            Assert.Equal(0.5f, (m4[0] + m4[3]) / 2f, 3);
            foreach (float[] b in new[] { m4, ps, big })
            {
                Assert.True(b[2] * 16f >= RackLayout.ZMin - 0.01f && b[5] * 16f <= RackLayout.ZMax + 0.01f, "gun off the pegs in depth");
            }
        }

        [Fact]
        public void Rack_RowsAndNeighboursAlternateDepth()
        {
            Assert.NotEqual(RackLayout.IsBackRow(0, null), RackLayout.IsBackRow(1, null));
            Assert.NotEqual(RackLayout.IsBackRow(0, new BlockPos(0, 0, 0, 0)), RackLayout.IsBackRow(0, new BlockPos(1, 0, 0, 0)));
            float[] front = Bounds(RackLayout.Pose(Box(27f, 9.6f, 2.2f), 0, false, 0f, false));
            float[] back = Bounds(RackLayout.Pose(Box(27f, 9.6f, 2.2f), 1, false, 0f, true));
            Assert.True((back[2] + back[5]) / 2f > (front[2] + front[5]) / 2f + 0.5f / 16f);
        }
    }
}
