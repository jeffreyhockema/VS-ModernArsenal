using System;
using System.Collections.Generic;
using System.IO;
using ModernArsenal.Firearms.Ballistics;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// v0.500 re-take: "the target dummy behind planks / glass shows no holes". The flight engine does strike a body behind a block it
    /// penetrated (first body of the pellet, so the server gives it penetration index 0 and the gore system places its wound). The
    /// holes were missing for two other reasons: the dummy showed its flank to the player it was spawned for (see
    /// <see cref="DummyBoardFacesThePlayerItWasSpawnedFor"/>), and hip fire (Barrett ~12 degrees, M4 ~3.5 degrees of spread) missed it.
    /// </summary>
    public class WallThenBodyTests
    {
        /// <summary>A <see cref="GridWorld"/> plus one box-shaped body (world box), traced like VsFlightWorld: the nearer contact wins.</summary>
        private sealed class WallAndBodyWorld : IFlightWorld
        {
            public readonly GridWorld Grid = new GridWorld();
            public EntityAgent Body;
            public Cuboidd Box;

            public void Prepare(FlightPellet p, Vec3d from, Vec3d to) { }
            public bool IsLoaded(double x, double y, double z) => Grid.IsLoaded(x, y, z);

            public bool Trace(FlightPellet p, Vec3d a, Vec3d dir, double len, FlightHit hit)
            {
                bool block = Grid.Trace(p, a, dir, len, hit);
                double reach = block ? hit.Dist : len;
                if (Body != null && !p.HitEntities.Contains(Body.EntityId)
                    && VsFlightWorld.Slab(a.X, a.Y, a.Z, dir, Box.X1, Box.Y1, Box.Z1, Box.X2, Box.Y2, Box.Z2, out double t0, out _, out _)
                    && t0 >= 0 && t0 <= reach)
                {
                    hit.Reset();
                    hit.Kind = FlightHitKind.Entity;
                    hit.Dist = t0;
                    hit.Point.Set(a.X + dir.X * t0, a.Y + dir.Y * t0, a.Z + dir.Z * t0);
                    hit.Entity = new EntitySelection { Entity = Body, HitPosition = new Vec3d() };
                    hit.Thickness = Terminal.BodyDepth(Box.X2 - Box.X1, Box.Z2 - Box.Z1);
                    return true;
                }
                return block;
            }
        }

        private sealed class Listener : IFlightListener
        {
            public readonly List<string> Events = new List<string>();
            public int BodyHitsAfterExit = -1;
            private bool exited;
            public void OnChord(Flight f, FlightPellet p, in BulletState a, in BulletState b) { }
            public void OnGlass(Flight f, FlightPellet p, List<BlockPos> glass, in BulletState at) { }
            public void OnEntity(Flight f, FlightPellet p, FlightHit hit, in BulletState at, double energy, bool passes)
            {
                Events.Add("entity " + (p.EntityHits - 1));
                if (exited) BodyHitsAfterExit = Math.Max(BodyHitsAfterExit, 0) + 1;
            }
            public void OnBlock(Flight f, FlightPellet p, FlightHit hit, in BulletState at, BlockEventKind kind) => Events.Add("block " + kind);
            public void OnExit(Flight f, FlightPellet p, FlightHit hit, in BulletState at) { exited = true; Events.Add("exit"); }
            public void OnEnd(Flight f, FlightPellet p, FlightEnd why) => Events.Add("end " + why);
        }

        private static Listener Fire(string load, double v0, BallisticMaterial wall)
        {
            var w = new WallAndBodyWorld();
            for (int y = 60; y < 63; y++) for (int z = -1; z < 2; z++) w.Grid.Set(4, y, z, wall);   // a wall one block thick, 4 ahead
            w.Body = new EntityAgent { EntityId = 4242 };
            w.Box = new Cuboidd(6.0, 60.0, 0.2, 6.4, 61.9, 0.8);                                     // the dummy, 2 blocks behind it
            BallisticLoad l = BTest.Table.Get(load);
            var rec = new Listener();
            Flight f = Flight.Create(FlightParams.For(l, BTest.Table.Atmosphere), 11, 1, new Vec3d(0.5, 61.2, 0.5), new[] { new Vec3d(1, 0, 0) }, v0);
            f.Construction = l.Construction; f.Hardness = l.Penetration;
            f.Advance(3, w, rec);
            return rec;
        }

        [Fact]
        public void BmgThroughPlanksStrikesTheBodyBehind()
        {
            Listener r = Fire("ammo-50bmg", 852, BallisticMaterial.Planks);
            Assert.Contains("exit", r.Events);
            Assert.Equal(1, r.BodyHitsAfterExit);
            Assert.Contains("entity 0", r.Events);   // first body of the pellet: penetration index 0 for the gore context
        }

        [Fact]
        public void RifleThroughPlanksStrikesTheBodyBehind()
        {
            Listener r = Fire("ammo-556", 903, BallisticMaterial.Planks);
            Assert.Contains("exit", r.Events);
            Assert.Equal(1, r.BodyHitsAfterExit);
        }

        /// <summary>
        /// The real cause of "no holes on the dummy": its shape had the target board on the north / south faces, but entity shapes
        /// face local -X (the renderer and BodyMath turn the model by the yaw + 90 degrees; checked in game: a round fired by the player
        /// the dummy was spawned for struck the west face of its arm). So the dummy showed its flank to that player, the rounds hit the
        /// arm and the side of the torso, and anyone looking at the board saw no holes. tools/testmenu/gen-dummy.js now puts the board
        /// and the face on the west / east sides.
        /// </summary>
        [Theory]
        [InlineData(0.0, -6.0)]
        [InlineData(6.0, 0.0)]
        [InlineData(-4.0, 3.0)]
        [InlineData(2.0, 5.0)]
        public void DummyBoardFacesThePlayerItWasSpawnedFor(double toPlayerX, double toPlayerZ)
        {
            JObject shape = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "shapes", "entity", "targetdummy.json")));
            JToken torso = null;
            foreach (JToken el in shape["elements"]) if ((string)el["name"] == "torso") torso = el;
            Assert.NotNull(torso);
            Assert.Equal("#target", (string)torso["faces"]["west"]["texture"]);   // the board on local -X
            JObject ent = JObject.Parse(File.ReadAllText(Path.Combine(BTest.AssetDir(), "entities", "targetdummy.json")));
            float ry = (float?)ent["client"]?["shape"]?["rotateY"] ?? 0f;
            // the test menu / AutoShot spawn rule: yaw = atan2(player.X - x, player.Z - z)
            float yaw = (float)Math.Atan2(toPlayerX, toPlayerZ);
            var m = new float[16];
            ModernArsenal.Gore.Body.BodyMath.ModelMatrix(m, false, yaw, 0f, 0f, 0f, ry, 0f, 1f, 1.95f);
            ModernArsenal.Gore.Body.BodyMath.TransformVector(m, -1, 0, 0, out double nx, out double ny, out double nz);
            double len = Math.Sqrt(toPlayerX * toPlayerX + toPlayerZ * toPlayerZ);
            Assert.Equal(toPlayerX / len, nx, 3);
            Assert.Equal(0.0, ny, 3);
            Assert.Equal(toPlayerZ / len, nz, 3);
        }

        [Fact]
        public void PistolStopsInThePlanksAndNeverReachesTheBody()
        {
            Listener r = Fire("ammo-9mm", 362, BallisticMaterial.Planks);
            Assert.DoesNotContain("exit", r.Events);
            Assert.Equal(-1, r.BodyHitsAfterExit);
        }
    }
}
