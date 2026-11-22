using System;
using System.IO;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Gore.Body;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using Xunit.Abstractions;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v0.500 PvP: the server bends a gun-holding player's UpperTorso with the look pitch like every client draws it
    /// (<see cref="TpAimFollow"/>), so a precise head hit lands where the shooter saw the head.
    /// </summary>
    public class AimBendTests
    {
        private readonly ITestOutputHelper log;
        public AimBendTests(ITestOutputHelper log) { this.log = log; }

        private static readonly string VsAssets = Environment.GetEnvironmentVariable("VS_ASSETS") ?? @"G:\Games\Vintagestory\assets";

        private static BodyShapeInfo Seraph()
        {
            const string rel = @"game\shapes\entity\humanoid\seraph-faceless.json";
            Shape s = JsonConvert.DeserializeObject<Shape>(File.ReadAllText(Path.Combine(VsAssets, rel)));
            s.ResolveReferences(null, rel);
            return BodyShapeInfo.For(null, s.Elements, s.Animations, null);
        }

        /// <summary>Model-space centre of an element's box under its matrix.</summary>
        private static Vec3d Centre(BodyShapeInfo info, float[] mats, string name)
        {
            int i = info.IndexByName[name];
            ShapeElement el = info.Elements[i];
            var c = new double[] { (el.To[0] - el.From[0]) / 32.0, (el.To[1] - el.From[1]) / 32.0, (el.To[2] - el.From[2]) / 32.0 };
            int o = i * 16;
            return new Vec3d(
                mats[o] * c[0] + mats[o + 4] * c[1] + mats[o + 8] * c[2] + mats[o + 12],
                mats[o + 1] * c[0] + mats[o + 5] * c[1] + mats[o + 9] * c[2] + mats[o + 13],
                mats[o + 2] * c[0] + mats[o + 6] * c[1] + mats[o + 10] * c[2] + mats[o + 14]);
        }

        private static float[] Bent(BodyShapeInfo info, double deg)
        {
            var mats = (float[])info.RestMats.Clone();
            Assert.True(AimBend.Apply(info, mats, info.IndexByName[AimBend.Torso], null, deg));
            return mats;
        }

        [Fact]
        public void NoBendChangesNothing()
        {
            BodyShapeInfo info = Seraph();
            float[] mats = Bent(info, 0);
            for (int i = 0; i < mats.Length; i++) Assert.Equal(info.RestMats[i], mats[i], 4);
        }

        [Fact]
        public void FullBendMovesTheHeadAndNotTheLegs()
        {
            BodyShapeInfo info = Seraph();
            Vec3d head0 = Centre(info, info.RestMats, "Head");
            float[] down = Bent(info, TpAimFollow.MaxDeg), up = Bent(info, -TpAimFollow.MaxDeg);
            Vec3d hd = Centre(info, down, "Head"), hu = Centre(info, up, "Head");
            log.WriteLine($"head rest {head0}, bent down {hd} ({hd.DistanceTo(head0):0.000} m), bent up {hu} ({hu.DistanceTo(head0):0.000} m)");
            // the 38 degree bend moves the head about as far as the review measured (0.25-0.3 m): far beyond the 0.08 m forgiveness
            Assert.InRange(hd.DistanceTo(head0), 0.2, 0.4);
            Assert.InRange(hu.DistanceTo(head0), 0.2, 0.4);
            // bending down and up move the head to opposite sides horizontally
            Assert.True((hd.X - head0.X) * (hu.X - head0.X) + (hd.Z - head0.Z) * (hu.Z - head0.Z) < 0);
            // the legs and the lower torso are not on the UpperTorso
            foreach (string leg in new[] { "LowerTorso", "UpperFootL", "UpperFootR" })
            {
                if (!info.IndexByName.ContainsKey(leg)) continue;
                Assert.True(Centre(info, down, leg).DistanceTo(Centre(info, info.RestMats, leg)) < 1e-4, leg);
            }
        }

        [Fact]
        public void TheBendFollowsTheClientRule()
        {
            Assert.Equal(0, TpAimFollow.BendDeg(Math.PI), 6);
            Assert.Equal(TpAimFollow.MaxDeg, TpAimFollow.BendDeg(Math.PI + 1.2), 4);
            Assert.Equal(-TpAimFollow.MaxDeg, TpAimFollow.BendDeg(Math.PI - 1.2), 4);
            Assert.Equal(10 * TpAimFollow.Follow, TpAimFollow.BendDeg(Math.PI + 10 * GameMath.DEG2RAD), 3);
        }
    }
}
