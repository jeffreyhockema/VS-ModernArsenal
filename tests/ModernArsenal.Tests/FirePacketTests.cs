using ModernArsenal.Firearms.Net;
using ModernArsenal.Firearms.Server;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>review-2026-12: what the server reads from a FirePacket (the aim line and the cone claim of server-decided spread).</summary>
    public class FirePacketTests
    {
        [Fact]
        public void TheAimLineAndConeAreRead()
        {
            var p = new FirePacket { Aim = new[] { 0f, 0f, 2f }, Cone = 1.5f, Dirs = new[] { 1f, 0f, 0f } };
            Vec3d aim = FirearmServer.ClaimedAim(p, out float claim);
            Assert.Equal(1.5f, claim);
            Assert.Equal(1.0, aim.Z, 12);   // normalised; the legacy Dirs are ignored when Aim is there
        }

        [Fact]
        public void OnlyTheFirstAimTripletIsRead()
        {
            var big = new float[3 * 100000];
            big[0] = 1; big[1] = 0.01f;
            Vec3d aim = FirearmServer.ClaimedAim(new FirePacket { Aim = big, Cone = 2f }, out float claim);
            Assert.Equal(2f, claim);
            Assert.True(aim.X > 0.99);
        }

        [Fact]
        public void ALegacyPacketClaimsNoCone()
        {
            // a client from before server-decided spread sends spread directions only: their mean is the aim line, the claimed cone is 0,
            // so the server's floor spread is applied on top (never "no spread")
            var p = new FirePacket { Dirs = new[] { 0f, 0f, 1f, float.NaN, 0f, 0f, 0.02f, 0f, 1f }, Cone = 0.5f };
            Vec3d aim = FirearmServer.ClaimedAim(p, out float claim);
            Assert.Equal(0f, claim);
            Assert.True(aim.Z > 0.999);
            Assert.True(aim.X > 0);   // the mean of the two valid triplets
        }

        [Fact]
        public void NoUsableDirectionGivesNull()
        {
            Assert.Null(FirearmServer.ClaimedAim(new FirePacket { Aim = new[] { float.NaN, 0f, 1f } }, out _));
            Assert.Null(FirearmServer.ClaimedAim(new FirePacket { Aim = new[] { 0f, 0f, 0f } }, out _));
            Assert.Null(FirearmServer.ClaimedAim(new FirePacket { Aim = new[] { 1f, 2f } }, out _));
            Assert.Null(FirearmServer.ClaimedAim(new FirePacket(), out float c));
            Assert.Equal(0f, c);
        }
    }
}
