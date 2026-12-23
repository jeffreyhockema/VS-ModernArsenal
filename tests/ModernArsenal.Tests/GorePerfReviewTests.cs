using System.Collections.Generic;
using System.IO;
using ModernArsenal.Config;
using ModernArsenal.Gore.Body;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Gore.Targets;
using Vintagestory.API.MathTools;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>
    /// review-2026-12 (gore perf): the bounded LRU and the keys of the gib mesh caches, one target reaction per shot (grouping,
    /// summing, the client's way back to per-pellet values), the appended TargetFxPacket members and the lower MaxDecals ceiling.
    /// </summary>
    public class GorePerfReviewTests
    {
        // ------------------------------------------------ GoreLru

        [Fact]
        public void Lru_stays_within_its_capacity_and_drops_the_least_recently_used()
        {
            var lru = new GoreLru<string, int>(3);
            lru.Put("a", 1); lru.Put("b", 2); lru.Put("c", 3);
            Assert.True(lru.TryGet("a", out int a));   // a is now the most recent
            Assert.Equal(1, a);
            lru.Put("d", 4);                            // b goes
            Assert.Equal(3, lru.Count);
            Assert.False(lru.ContainsKey("b"));
            Assert.True(lru.ContainsKey("a"));
            Assert.True(lru.ContainsKey("c"));
            Assert.True(lru.ContainsKey("d"));
            for (int i = 0; i < 100; i++) lru.Put("k" + i, i);
            Assert.Equal(3, lru.Count);
        }

        [Fact]
        public void Lru_replaces_a_value_and_clears()
        {
            var lru = new GoreLru<string, int>(2);
            lru.Put("a", 1);
            lru.Put("a", 5);
            Assert.Equal(1, lru.Count);
            Assert.True(lru.TryGet("a", out int v));
            Assert.Equal(5, v);
            Assert.False(lru.TryGet(null, out _));
            lru.Put(null, 3);                           // ignored
            Assert.Equal(1, lru.Count);
            lru.Clear();
            Assert.Equal(0, lru.Count);
            Assert.False(lru.TryGet("a", out _));
            Assert.Equal(1, new GoreLru<int, int>(0).Capacity);   // at least one entry
        }

        // ------------------------------------------------ gib mesh cache keys

        [Theory]
        [InlineData(0)]
        [InlineData(15)]
        [InlineData(16)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        [InlineData(int.MaxValue)]
        public void Burst_variant_is_always_in_range(int seed)
        {
            int v = GibMeshBuilder.BurstVariant(seed);
            Assert.InRange(v, 0, GibMeshBuilder.BurstVariants - 1);
        }

        [Fact]
        public void Burst_keys_share_a_shape_per_variant_and_skin_keys_carry_the_creature()
        {
            int n = GibMeshBuilder.BurstVariants;
            Assert.Equal(GibMeshBuilder.BurstKey("flesh", 3, "game:wolf-male", 0), GibMeshBuilder.BurstKey("flesh", 3 + n, "game:bear", 2));
            Assert.NotEqual(GibMeshBuilder.BurstKey("flesh", 3, null, 0), GibMeshBuilder.BurstKey("bone", 3, null, 0));
            Assert.NotEqual(GibMeshBuilder.BurstKey("flesh", 3, null, 0), GibMeshBuilder.BurstKey("flesh", 4, null, 0));
            Assert.NotEqual(GibMeshBuilder.BurstKey("skin", 3, "game:wolf-male", 0), GibMeshBuilder.BurstKey("skin", 3, "game:bear", 0));
            Assert.NotEqual(GibMeshBuilder.BurstKey("skin", 3, "game:wolf-male", 0), GibMeshBuilder.BurstKey("skin", 3, "game:wolf-male", 1));
        }

        [Fact]
        public void Part_and_chunk_keys_separate_every_input()
        {
            string k = GibMeshBuilder.PartKey("game:wolf-male", 0, "body/neck/head", "skin=12;");
            Assert.NotEqual(k, GibMeshBuilder.PartKey("game:wolf-female", 0, "body/neck/head", "skin=12;"));
            Assert.NotEqual(k, GibMeshBuilder.PartKey("game:wolf-male", 1, "body/neck/head", "skin=12;"));
            Assert.NotEqual(k, GibMeshBuilder.PartKey("game:wolf-male", 0, "body/legFL", "skin=12;"));
            Assert.NotEqual(k, GibMeshBuilder.PartKey("game:wolf-male", 0, "body/neck/head", "skin=13;"));
            Assert.NotEqual(GibMeshBuilder.ChunkKey("modernarsenal:shapes/entity/gore/chunk-flesh-0.json"), GibMeshBuilder.ChunkKey("modernarsenal:shapes/entity/gore/chunk-bone-0.json"));
            Assert.NotEqual(GibMeshBuilder.ChunkKey("x"), GibMeshBuilder.BurstKey("x", 0, null, 0));
        }

        [Fact]
        public void Gib_caches_are_bounded_and_clear()
        {
            Assert.InRange(GibMeshBuilder.ChunkCacheSize, 8, 256);
            Assert.InRange(GibMeshBuilder.BurstCacheSize, GibMeshBuilder.BurstVariants, 512);
            Assert.InRange(GibMeshBuilder.PartCacheSize, 8, 256);
            GibMeshBuilder.ClearCaches();
            Assert.Equal((0, 0, 0), GibMeshBuilder.CacheCounts());
        }

        // ------------------------------------------------ one reaction per target per shot

        private static GoreBlockHit Hit(int x, int y, int z, int pellet, double dist, int dim = 0)
            => new GoreBlockHit { Pos = new BlockPos(x, y, z, dim), HitWorld = new Vec3d(x + 0.5, y + 0.5, z + 0.5), Dir = new Vec3d(0, 0, 1), Pellet = pellet, Distance = dist };

        [Fact]
        public void Block_hits_of_a_shot_are_grouped_per_block_in_shot_order()
        {
            var hits = new List<GoreBlockHit>();
            for (int i = 0; i < 9; i++) hits.Add(i % 3 == 2 ? Hit(5, 4, 5, i, 10 + i) : Hit(1, 2, 3, i, 10 + i));
            hits.Add(new GoreBlockHit { Pos = null, Pellet = 9 });        // dropped
            hits.Add(Hit(1, 2, 3, 10, 9, dim: 1));                        // same xyz, other dimension: its own group
            List<List<GoreBlockHit>> g = TargetUtil.GroupByBlock(hits);
            Assert.Equal(3, g.Count);
            Assert.Equal(6, g[0].Count);
            Assert.Equal(3, g[1].Count);
            Assert.Single(g[2]);
            Assert.Equal(new[] { 0, 1, 3, 4, 6, 7 }, g[0].ConvertAll(h => h.Pellet).ToArray());
            Assert.Empty(TargetUtil.GroupByBlock(null));
            // a second shot is grouped on its own (nothing carries over between calls)
            Assert.Single(TargetUtil.GroupByBlock(new List<GoreBlockHit> { Hit(1, 2, 3, 0, 5) })[0]);
        }

        [Fact]
        public void Buckshot_on_a_plate_is_one_summed_impulse_and_does_not_topple_by_its_sum()
        {
            var onPlate = new bool[9];
            var dist = new double[9];
            for (int i = 0; i < 9; i++) { onPlate[i] = true; dist[i] = 12 - i * 0.1; }
            TargetUtil.SteelShot s = TargetUtil.SummarizeSteel(onPlate, dist, 4f, 30f);
            Assert.Equal(36f, s.Impulse, 4);
            Assert.Equal(9, s.PlateHits);
            Assert.Equal(8, s.Main);          // the nearest pellet
            Assert.False(s.Topple);           // per-pellet rule: 4 < 30
            // the client gets the old per-pellet value back, and the same swing nine single kicks gave
            float pellet = TargetUtil.PelletImpulse(s.Impulse, 9, s.PlateHits);
            Assert.Equal(4f, pellet, 4);
            Assert.Equal(9f, TargetUtil.ShotKick(pellet, 9), 4);
            Assert.Equal(TargetUtil.MaxShotKick, TargetUtil.ShotKick(pellet, 30), 4);
        }

        [Fact]
        public void Stand_pellets_ping_at_fifteen_percent_and_the_main_hit_prefers_the_plate()
        {
            var onPlate = new[] { false, true, false, true };
            var dist = new[] { 5.0, 9.0, 4.0, 8.0 };
            TargetUtil.SteelShot s = TargetUtil.SummarizeSteel(onPlate, dist, 10f, 30f);
            Assert.Equal(10f * 2 + 1.5f * 2, s.Impulse, 4);
            Assert.Equal(2, s.PlateHits);
            Assert.Equal(3, s.Main);          // nearest ON the plate, not the nearer stand hit
            Assert.Equal(10f, TargetUtil.PelletImpulse(s.Impulse, 4, 2), 4);

            TargetUtil.SteelShot stand = TargetUtil.SummarizeSteel(new[] { false, false }, new[] { 7.0, 6.0 }, 50f, 30f);
            Assert.Equal(1, stand.Main);
            Assert.False(stand.Topple);       // the stand never topples
            Assert.Equal(0f, TargetUtil.ShotKick(50f, 0));

            TargetUtil.SteelShot slug = TargetUtil.SummarizeSteel(new[] { true }, new[] { 3.0 }, 39f, 30f);
            Assert.True(slug.Topple);
            Assert.Equal(39f, TargetUtil.PelletImpulse(slug.Impulse, 1, 1), 4);
            Assert.Equal(39f, TargetUtil.PelletImpulse(39f, 0, 0), 4);   // an older server: Hits 0 = one pellet
        }

        [Fact]
        public void Steel_sparks_grow_with_pellets_but_are_capped()
        {
            Assert.Equal(18, TargetUtil.SteelSparks(true, 100f, 9));
            int one = TargetUtil.SteelSparks(false, 4f, 1);
            int nine = TargetUtil.SteelSparks(false, 36f, 9);
            Assert.True(nine > one);
            Assert.True(TargetUtil.SteelSparks(false, 1000f, 50) <= 6 + 12 + 8);
        }

        [Fact]
        public void Fruit_counts_every_pellet_and_bursts_once()
        {
            int hits = 0;
            Assert.False(TargetUtil.FruitBursts(ref hits, 3, 2, heavy: false));
            Assert.Equal(2, hits);
            Assert.True(TargetUtil.FruitBursts(ref hits, 3, 1, heavy: false));   // the next shot uses up the budget
            int h2 = 0;
            Assert.True(TargetUtil.FruitBursts(ref h2, 3, 9, heavy: false));     // far buckshot: 9 pellets in one shot
            int h3 = 0;
            Assert.True(TargetUtil.FruitBursts(ref h3, 3, 1, heavy: true));      // a rifle round / close buckshot
        }

        [Fact]
        public void TargetFxPacket_carries_hits_and_marks_and_old_packets_read_as_one_pellet()
        {
            var p = new TargetFxPacket { X = 1, Y = 2, Z = 3, Hits = 9, Marks = new[] { 0.5f, 0.6f, 0.45f, 0.4f, 0.7f, 0.45f } };
            using var ms = new MemoryStream();
            ProtoBuf.Serializer.Serialize(ms, p);
            ms.Position = 0;
            TargetFxPacket back = ProtoBuf.Serializer.Deserialize<TargetFxPacket>(ms);
            Assert.Equal(9, back.Hits);
            Assert.Equal(p.Marks, back.Marks);

            using var ms2 = new MemoryStream();
            ProtoBuf.Serializer.Serialize(ms2, new TargetFxPacket { X = 1 });
            ms2.Position = 0;
            TargetFxPacket old = ProtoBuf.Serializer.Deserialize<TargetFxPacket>(ms2);
            Assert.Equal(0, old.Hits);
            Assert.Null(old.Marks);
        }

        // ------------------------------------------------ MaxDecals ceiling

        [Fact]
        public void MaxDecals_ceiling_is_600()
        {
            ConfigOption o = System.Array.Find(ConfigSchema.Options, x => x.Path == "Gore.MaxDecals");
            Assert.NotNull(o);
            Assert.Equal(600f, o.Max);
            Assert.Equal(600, new GoreServerConfig { MaxDecals = 2000 }.Sanitize().MaxDecals);
            Assert.Equal(200, new GoreServerConfig().Sanitize().MaxDecals);
        }
    }
}
