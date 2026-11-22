using System;
using ModernArsenal.Explosives;
using Xunit;

namespace ModernArsenal.Tests
{
    public class RocketGeometryTests
    {
        [Theory]
        [InlineData(1, 0, 0)]
        [InlineData(0, 0, 1)]
        [InlineData(-1, 0, 0)]
        [InlineData(0, 0, -1)]
        [InlineData(0.6, 0.3, -0.7)]
        [InlineData(-0.2, -0.5, 0.4)]
        [InlineData(0.3, 0.9, 0.1)]
        public void NoseFollowsTheVelocity(double x, double y, double z)
        {
            Assert.True(RocketGeometry.Orientation(x, y, z, out float yaw, out float roll));
            RocketGeometry.NoseDir(yaw, roll, out double nx, out double ny, out double nz);
            double l = Math.Sqrt(x * x + y * y + z * z);
            Assert.Equal(x / l, nx, 4);
            Assert.Equal(y / l, ny, 4);
            Assert.Equal(z / l, nz, 4);
        }

        [Fact]
        public void ZeroVelocityKeepsTheOrientation()
        {
            Assert.False(RocketGeometry.Orientation(0, 0, 0, out _, out _));
        }
    }
}
