using ModernArsenal.Firearms.Server;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.500: the server reads only as many direction triplets from a FirePacket as the shot has pellets.</summary>
    public class FirePacketTests
    {
        [Fact]
        public void WireFloatsReadsOnlyThePelletCount()
        {
            var raw = new float[3 * 100000];
            for (int i = 0; i < raw.Length; i += 3) { raw[i] = 1; raw[i + 1] = 0.01f; raw[i + 2] = 0; }
            var dirs = new[] { new Vec3d(1, 0.01f, 0).Normalize() };
            float[] w = FirearmServer.WireFloats(raw, dirs, 1);
            Assert.Equal(3, w.Length);
            Assert.Equal(1f, w[0]);
            Assert.Equal(0.01f, w[1]);
        }

        [Fact]
        public void AnInvalidTripletIsSkippedLikeParseDirs()
        {
            // two pellets: the first triplet is NaN (ParseDirs drops it and keeps the second); a third valid triplet beyond the pellet count is ignored
            float[] raw = { float.NaN, 0, 0, 0, 0, 1, 1, 0, 0 };
            var dirs = new[] { new Vec3d(0, 0, 1) };
            float[] w = FirearmServer.WireFloats(raw, dirs, 2);
            Assert.Equal(new[] { 0f, 0f, 1f }, w);
        }
    }
}
