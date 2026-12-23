using System.IO;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Gore.Shared;
using ProtoBuf;
using Xunit;
using Xunit.Abstractions;

namespace ModernArsenal.Tests
{
    /// <summary>Network budget (docs/PERFORMANCE.md): bytes on the wire per shot, measured as protobuf size of representative packets.</summary>
    public class PacketBudgetTests
    {
        private readonly ITestOutputHelper log;
        public PacketBudgetTests(ITestOutputHelper log) { this.log = log; }

        private static int Size<T>(T msg)
        {
            using var ms = new MemoryStream();
            Serializer.Serialize(ms, msg);
            return (int)ms.Length;
        }

        /// <summary>Gun core per shot: FirePacket (client -> server) + ShotFxPacket (server -> nearby clients) + HitConfirmPacket (server -> shooter).</summary>
        [Fact]
        public void GunCoreRifleShotStaysUnder300Bytes()
        {
            var fire = new FirePacket { Seq = 1234, OriginX = 512345.25, OriginY = 120.5, OriginZ = 498765.75, Aim = new float[] { 0.1f, -0.02f, 0.99f }, Cone = 0.6f, Ads = true, HotbarSlot = 3 };   // review-2026-12: aim line + cone
            var fx = new ShotFxPacket { ShooterId = 987654321L, ItemId = 4711, OriginX = 512345.25, OriginY = 121.9, OriginZ = 498765.75, Ends = new float[] { 512400f, 122f, 498800f }, HitTypes = new byte[] { 1 }, Suppressed = false };
            var hit = new HitConfirmPacket { Headshot = true, Kill = true };
            int a = Size(fire), b = Size(fx), c = Size(hit);
            log.WriteLine($"FirePacket {a} B, ShotFxPacket {b} B, HitConfirmPacket {c} B, total {a + b + c} B");
            Assert.True(a + b + c <= 300, $"gun core per shot {a + b + c} B");
        }

        /// <summary>A shotgun volley: 8 pellets in one ShotFxPacket plus one fire packet.</summary>
        [Fact]
        public void ShotgunVolleyBudget()
        {
            var fire = new FirePacket { Seq = 1234, OriginX = 512345.25, OriginY = 120.5, OriginZ = 498765.75, Aim = new float[] { 0.1f, -0.02f, 0.99f }, Cone = 1.8f, Pattern = 2.1f, Ads = false, HotbarSlot = 1 };   // the pellets come from the seed
            var fx = new ShotFxPacket { ShooterId = 987654321L, ItemId = 4711, OriginX = 512345.25, OriginY = 121.9, OriginZ = 498765.75, Ends = new float[24], HitTypes = new byte[8] };
            int total = Size(fire) + Size(fx);
            log.WriteLine($"shotgun volley (8 pellets): {total} B");
            Assert.True(total <= 450, $"shotgun volley {total} B");
        }

        /// <summary>Realistic ballistics: the launch packet (directions, v0, load, seed, wind) plus the end-of-flight result, rifle and 9-pellet buckshot.</summary>
        [Fact]
        public void BallisticShotPackets()
        {
            var fx = new ShotFxPacket { ShooterId = 987654321L, ItemId = 4711, OriginX = 512345.25, OriginY = 121.9, OriginZ = 498765.75, Ends = new float[0], HitTypes = new byte[0], Ballistic = true, ShotId = 1234, Dirs = new float[] { 0.1f, -0.02f, 0.99f }, V0 = 879f, Load = "ammo-556", Seed = 123456789, WindX = 1.5f, WindZ = -2.25f };
            var res = new ShotResultPacket { ShooterId = 987654321L, ShotId = 1234, OriginX = 512345.25, OriginY = 121.9, OriginZ = 498765.75, Ends = new float[] { 55f, 1f, 35f }, Types = new byte[] { 1 } };
            int rifle = Size(fx) + Size(res);
            fx.Dirs = new float[27]; fx.Load = "ammo-12ga";
            res.Ends = new float[27]; res.Types = new byte[9];
            int buck = Size(fx) + Size(res);
            log.WriteLine($"ballistic rifle shot {rifle} B (fx + result), 00 buck {buck} B");
            Assert.True(rifle <= 200 && buck <= 400);
        }

        /// <summary>Gore extra (server -> nearby clients) for a rifle hit on one entity, with and without a sever.</summary>
        [Fact]
        public void GoreFxPacketSizes()
        {
            var hit = new GoreHitFx { EntityId = 123456789L, Material = "blood", Pellets = new float[] { 0.1f, 1.2f, 0.3f }, PelletFlags = new byte[] { 1 }, Exits = new float[] { 0.1f, 1.2f, 0.9f }, Damage = 7.5f, Flags = 1, ImpulseX = 0.1f, ImpulseY = 0.05f, ImpulseZ = 0.4f, PosX = 512345.5, PosY = 120.0, PosZ = 498765.5 };
            var pkt = new GoreFxPacket { ShooterId = 987654321L, Cause = 1, Seed = 99, OriginX = 512345.25, OriginY = 121.9, OriginZ = 498765.75, Caliber = 3, Hits = new[] { hit } };
            int plain = Size(pkt);
            hit.Severed = new[] { "ArmR", "HandR" };
            int sever = Size(pkt);
            log.WriteLine($"GoreFxPacket one hit: {plain} B, with sever: {sever} B");
            Assert.True(plain < 250 && sever < 300);
        }
    }
}
