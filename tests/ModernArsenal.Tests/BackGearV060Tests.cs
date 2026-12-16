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
            foreach (float[] b in new[] { m4, big })
            {
                Assert.True(b[2] * 16f >= RackLayout.ZMin - 0.01f && b[5] * 16f <= RackLayout.ZMax + 0.01f, "gun off the pegs in depth");
            }
            // v060-fix2-rack: a pistol hangs on its longer hook, in front of every long gun
            Assert.True(ps[2] * 16f >= RackLayout.ZPistolFront - 0.01f && ps[5] * 16f <= RackLayout.ZMin + 0.01f, "pistol not in front of the long guns");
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

        // ------------------------------------------------------------------ v060-fix2-rack: arranged rows

        private static RackLayout.Fit[] Fits(params (float len, float h, bool pistol)[] g)
        {
            var f = new RackLayout.Fit[RackLayout.Slots];
            for (int i = 0; i < g.Length; i++) if (g[i].len > 0f) f[i] = RackLayout.Measure(Box(g[i].len, g[i].h, 2f), g[i].pistol);
            return f;
        }

        private static void AssertClear(RackLayout.Fit[] f, float[] rest, float overlap = 0f)
        {
            for (int i = 0; i < RackLayout.Slots; i++)
            {
                if (f[i] == null) continue;
                Assert.True(rest[i] + f[i].LoMin >= RackLayout.Bottom - 0.01f && rest[i] + f[i].HiMax <= RackLayout.Top + 0.01f, "gun " + i + " out of the block");
                for (int j = i + 1; j < RackLayout.Slots; j++)
                    if (f[j] != null) Assert.True(rest[i] - rest[j] >= RackLayout.Separation(f[i], f[j]) - overlap - 0.01f, "guns " + i + " and " + j + " touch");
            }
        }

        [Fact]
        public void Rack_Arrange_LoneGunStaysOnItsRow_TallNeighboursMoveApart()
        {
            // one gun alone keeps its nominal row
            RackLayout.Fit[] one = Fits((0f, 0f, false), (27f, 4f, false));
            Assert.Equal(RackLayout.PegTop[1] + RackLayout.PadHeight, RackLayout.Arrange(one)[1], 3);
            // three 7 u (3.9 rack u, 4.6 with pegs) guns cannot hang 3.6 u apart: they move apart, keep their order and stay inside the block
            RackLayout.Fit[] tall = Fits((27f, 7f, false), (27f, 7f, false), (27f, 7f, false));
            float[] r = RackLayout.Arrange(tall);
            for (int i = 1; i < 3; i++) Assert.True(r[i - 1] > r[i]);
            AssertClear(tall, r);
            // two tall pistols on the middle rows: both give way, evenly (the rows above and below are free)
            RackLayout.Fit[] two = Fits((0f, 0f, false), (8f, 9f, true), (8f, 9f, true));
            float[] r2 = RackLayout.Arrange(two);
            float up = r2[1] - (RackLayout.PegTop[1] + RackLayout.PadHeight), down = (RackLayout.PegTop[2] + RackLayout.PadHeight) - r2[2];
            Assert.True(up > 0.1f && down > 0.1f);
            Assert.Equal(up, down, 2);
            AssertClear(two, r2);
        }

        [Fact]
        public void Rack_Arrange_Overfull_OverlapsEvenly_InsideTheBlock()
        {
            // 4 x 8 rack u = 32 u of gun in a 16 u block: they must overlap, but stay inside and in order
            RackLayout.Fit[] f = Fits((27f, 14.5f, false), (27f, 14.5f, false), (27f, 14.5f, false), (27f, 14.5f, false));
            float[] r = RackLayout.Arrange(f);
            for (int i = 0; i < 4; i++) Assert.True(r[i] + f[i].LoMin >= RackLayout.Bottom - 0.01f && r[i] + f[i].HiMax <= RackLayout.Top + 0.01f);
            float d01 = r[0] - r[1], d12 = r[1] - r[2], d23 = r[2] - r[3];
            Assert.Equal(d01, d12, 2);
            Assert.Equal(d12, d23, 2);
        }

        [Fact]
        public void Rack_EmptyRowPegs_HiddenUnderAGun_SelectionBandsFollowTheGuns()
        {
            RackLayout.Fit[] f = Fits((27f, 12f, false), (0f, 0f, false), (0f, 0f, false), (0f, 0f, false));
            float[] r = RackLayout.Arrange(f);
            Assert.False(RackLayout.EmptyPegsClear(f, r, 1));   // a 6.6 u gun on row 0 covers row 1's pegs
            Assert.True(RackLayout.EmptyPegsClear(f, r, 3));
            var shown = new bool[4];
            for (int i = 1; i < 4; i++) shown[i] = RackLayout.EmptyPegsClear(f, r, i);
            float[,] b = RackLayout.Bands(f, r, shown);
            Assert.Equal(16f, b[0, 1], 3);
            Assert.True(b[1, 1] - b[1, 0] < 0.05f);                // hidden row: no band
            Assert.True(b[0, 0] <= r[0] + f[0].LoMin + 1f);         // gun 0's band reaches down to its bottom
            Assert.Equal(0f, b[3, 0], 3);
            Cuboidf[] boxes = RackLayout.SelectionBoxes(0f, b);
            Assert.Equal(RackLayout.Slots, boxes.Length);
        }

        [Fact]
        public void Rack_TakeAndPut_FollowTheAimedRow_ServerIndexChecked()
        {
            bool[] occ = { false, true, false, true };
            // take: the aimed row's gun, nothing from an aimed empty row, the top gun only for an index outside the rack
            Assert.Equal(1, RackLayout.TakeSlot(occ, 1));
            Assert.Equal(3, RackLayout.TakeSlot(occ, 3));
            Assert.Equal(-1, RackLayout.TakeSlot(occ, 0));
            Assert.Equal(-1, RackLayout.TakeSlot(occ, 2));
            foreach (int bad in new[] { -1, 4, 99, int.MinValue, int.MaxValue }) Assert.Equal(1, RackLayout.TakeSlot(occ, bad));
            Assert.Equal(-1, RackLayout.TakeSlot(new bool[4], 5));
            // put: the aimed empty row, else the nearest empty row (upper on a tie), never an occupied or out-of-rack slot
            Assert.Equal(0, RackLayout.PutSlot(occ, 0));
            Assert.Equal(2, RackLayout.PutSlot(occ, 2));
            Assert.Equal(0, RackLayout.PutSlot(occ, 1));   // tie between 0 and 2: the upper
            Assert.Equal(2, RackLayout.PutSlot(occ, 3));
            foreach (int bad in new[] { -1, 4, int.MinValue, int.MaxValue }) Assert.Equal(0, RackLayout.PutSlot(occ, bad));
            Assert.Equal(3, RackLayout.PutSlot(new[] { true, true, true, false }, 0));
            Assert.Equal(-1, RackLayout.PutSlot(new[] { true, true, true, true }, 2));
            Assert.Equal(-1, RackLayout.PutSlot(new[] { true, true, true, true }, 7));
        }

        [Fact]
        public void Rack_SelectionBoxes_KeepSlotOrder_ForShiftedOverfullAndPistolRacks()
        {
            // the client sends the box index and the server reads it as the slot: every arranged rack must give one box per slot, in slot
            // order top to bottom, each hung gun's box containing its own centre
            var racks = new[]
            {
                Fits((60f, 14f, false), (50f, 13f, false), (8f, 9f, true), (40f, 12f, false)),    // worst mix: tall guns + a pistol, overfull
                Fits((0f, 0f, false), (27f, 12f, false), (0f, 0f, false), (27f, 5f, false)),      // empty rows above and between
                Fits((8f, 9f, true), (8f, 9f, true), (8f, 9f, true), (8f, 9f, true)),             // pistols only
                Fits((27f, 14.5f, false), (27f, 14.5f, false), (27f, 14.5f, false), (8f, 9f, true)),
            };
            foreach (RackLayout.Fit[] f in racks)
            {
                float[] r = RackLayout.Arrange(f);
                var shown = new bool[4];
                for (int i = 0; i < 4; i++) shown[i] = f[i] == null && RackLayout.EmptyPegsClear(f, r, i);
                float[,] b = RackLayout.Bands(f, r, shown);
                Cuboidf[] boxes = RackLayout.SelectionBoxes(0f, b);
                Assert.Equal(RackLayout.Slots, boxes.Length);
                float prevBot = 16.01f;
                for (int i = 0; i < 4; i++)
                {
                    if (f[i] == null && !shown[i]) continue;
                    Assert.True(b[i, 1] - b[i, 0] > 0.15f, "slot " + i + " has no usable box");
                    Assert.True(b[i, 1] <= prevBot + 0.01f, "slot " + i + " box out of order");
                    prevBot = b[i, 0];
                    if (f[i] != null)
                    {
                        float c = r[i] + (f[i].LoMin + f[i].HiMax) / 2f;
                        Assert.True(c >= b[i, 0] - 0.25f && c <= b[i, 1] + 0.25f, "gun " + i + " centre outside its box");
                    }
                }
            }
        }

        [Fact]
        public void Rack_Pegs_UnderTheBody_NotUnderAMagazine()
        {
            // a 27 x 4 body with a 3 x 6 magazine hanging right where the nominal right peg would be
            MeshData gun = Box(27f, 4f, 2f);
            float magDx = RackLayout.PegCentreDx / RackLayout.WorldScale / 16f;   // block units in item-mesh space
            MeshData mag = Box(3f, 6f, 2f);
            mag.Translate(27f / 32f + magDx - 3f / 32f, -12f / 32f, 0f);   // GetCube spans translate .. translate + 2 x scale
            gun.AddMeshData(mag);
            RackLayout.Fit f = RackLayout.Measure(gun, false);
            Assert.Equal(2, f.PegDx.Length);
            Assert.True(f.PegDx[0] < -RackLayout.PegMinDx + 0.01f && f.PegDx[1] > RackLayout.PegMinDx - 0.01f);
            float magHalf = 1.5f * RackLayout.WorldScale + RackLayout.PegHalfW;
            Assert.True(Math.Abs(f.PegDx[1] - RackLayout.PegCentreDx) > magHalf - 0.01f, "right peg under the magazine: " + string.Join(",", f.PegDx));
            Assert.Equal(0f, f.PegRel[0], 2);   // both pads touch the body's underside (the rest line)
            Assert.Equal(0f, f.PegRel[1], 2);
            Assert.True(f.LoMin < -RackLayout.PegBelow - 1f);   // the magazine still counts in the outline
        }
    }
}
