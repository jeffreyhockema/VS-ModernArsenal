using Newtonsoft.Json;
using Xunit;
using ModernArsenal.Config;
using ModernArsenal.Explosives;

namespace ModernArsenal.Tests
{
    public class BlastRulesTests
    {
        [Theory]
        [InlineData("Stone")] [InlineData("Ore")] [InlineData("Metal")] [InlineData("Mantle")] [InlineData("Water")] [InlineData("Air")]
        public void Hard_materials_never_break_in_material_mode(string m)
        {
            foreach (float d in new[] { 0f, 0.5f, 1.5f, 3f })
                Assert.Equal(0f, BlastRules.DestroyChance(m, 5f, d, 3f, "material"));
        }

        [Fact]
        public void Soil_breaks_in_core_and_falls_off()
        {
            Assert.Equal(1f, BlastRules.DestroyChance("Soil", 2f, 0.5f, 3f, "material"));
            float mid = BlastRules.DestroyChance("Soil", 2f, 3.5f, 3f, "material");
            Assert.InRange(mid, 0.01f, 0.99f);
            Assert.Equal(0f, BlastRules.DestroyChance("Soil", 2f, BlastRules.CraterRadius(3f) + 0.1f, 3f, "material"));
        }

        [Fact]
        public void Bigger_power_reaches_further()
        {
            Assert.True(BlastRules.DestroyChance("Soil", 2f, 3.2f, 3f, "material") > BlastRules.DestroyChance("Soil", 2f, 3.2f, 2f, "material"));
        }

        [Fact]
        public void Wood_breaks_near_the_blast_only()
        {
            Assert.True(BlastRules.DestroyChance("Wood", 3f, 1f, 2f, "material") > 0.8f);
            Assert.Equal(0f, BlastRules.DestroyChance("Wood", 3f, BlastRules.CraterRadius(2f) * 0.9f, 2f, "material"));
        }

        [Fact]
        public void Brick_only_at_rocket_core_with_low_chance()
        {
            Assert.Equal(0f, BlastRules.DestroyChance("Brick", 3f, 0.5f, 2f, "material"));   // frag grenade: never
            float core = BlastRules.DestroyChance("Ceramic", 3f, 0.5f, 3f, "material");
            Assert.InRange(core, 0.1f, 0.4f);
            Assert.Equal(0f, BlastRules.DestroyChance("Brick", 3f, 2.5f, 3f, "material"));
        }

        [Theory]
        [InlineData("Sand")] [InlineData("Gravel")] [InlineData("Snow")] [InlineData("Leaves")] [InlineData("Plant")] [InlineData("Glass")] [InlineData("Cloth")] [InlineData("Wool")]
        public void Soft_materials_break(string m) => Assert.Equal(1f, BlastRules.DestroyChance(m, 1f, 0.5f, 3f, "material"));

        [Fact]
        public void Off_never_and_all_includes_stone_but_not_mantle()
        {
            Assert.Equal(0f, BlastRules.DestroyChance("Soil", 1f, 0f, 3f, "off"));
            Assert.True(BlastRules.DestroyChance("Stone", 5f, 0.5f, 3f, "all") > 0f);
            Assert.Equal(0f, BlastRules.DestroyChance("Mantle", 5f, 0.5f, 3f, "all"));
        }

        [Theory]
        [InlineData(null, "material")] [InlineData("", "material")] [InlineData("OFF", "off")] [InlineData(" All ", "all")] [InlineData("bogus", "material")]
        public void Mode_normalises(string input, string expected) => Assert.Equal(expected, BlastRules.NormalizeMode(input));

        [Fact]
        public void Drop_chance_is_clamped() { Assert.Equal(1f, BlastRules.DropChance(5f)); Assert.Equal(0f, BlastRules.DropChance(-1f)); Assert.Equal(0.3f, BlastRules.DropChance(float.NaN)); }

        // ---- config migration
        private static ArsenalConfig Load(string json) => JsonConvert.DeserializeObject<ArsenalConfig>(json).Sanitize();

        [Fact]
        public void Old_default_file_becomes_material()
        {
            var c = Load("{\"ExplosionsDestroyBlocks\": false, \"GlobalDamageMult\": 1.0}");
            Assert.Equal("material", c.ExplosionBlockDamage);
            Assert.Equal(3, c.ConfigVersion);   // v053-worldopts: 3
            Assert.Null(c.ExplosionsDestroyBlocks);
            Assert.DoesNotContain("ExplosionsDestroyBlocks", JsonConvert.SerializeObject(c));
        }

        [Fact]
        public void Old_true_file_becomes_all() => Assert.Equal("all", Load("{\"ExplosionsDestroyBlocks\": true}").ExplosionBlockDamage);

        [Fact]
        public void New_file_keeps_explicit_off()
        {
            var c = Load("{\"ConfigVersion\": 1, \"ExplosionBlockDamage\": \"off\"}");
            Assert.Equal("off", c.ExplosionBlockDamage);
            // and survives a save/load round trip
            Assert.Equal("off", Load(JsonConvert.SerializeObject(c)).ExplosionBlockDamage);
        }

        [Fact]
        public void Fresh_config_defaults_to_material() => Assert.Equal("material", new ArsenalConfig().Sanitize().ExplosionBlockDamage);
    }
}

namespace ModernArsenal.Tests
{
    public class ClaimCoverTests
    {
        [Fact]
        public void Claim_covers_blocks_on_its_min_faces_and_one_block_wide_claims()
        {
            var big = new Vintagestory.API.Common.LandClaim();
            big.Areas.Add(new Vintagestory.API.MathTools.Cuboidi(10, 20, 30, 15, 25, 35));
            Assert.True(BlockDestruction.ClaimCovers(big, new Vintagestory.API.MathTools.BlockPos(10, 20, 30)));   // min corner
            Assert.True(BlockDestruction.ClaimCovers(big, new Vintagestory.API.MathTools.BlockPos(12, 22, 32)));
            Assert.False(BlockDestruction.ClaimCovers(big, new Vintagestory.API.MathTools.BlockPos(15, 22, 32)));  // max is exclusive
            Assert.False(BlockDestruction.ClaimCovers(big, new Vintagestory.API.MathTools.BlockPos(9, 22, 32)));
            Assert.False(BlockDestruction.ClaimCovers(null, new Vintagestory.API.MathTools.BlockPos(10, 20, 30)));
        }

        [Fact]
        public void Meta_material_is_never_destroyed()
        {
            Assert.Equal(BlastRules.Tier.Never, BlastRules.TierOf("Meta"));
            Assert.Equal(0f, BlastRules.DestroyChance("Meta", 1f, 0.5f, 3f, "all"));
        }
    }
}
