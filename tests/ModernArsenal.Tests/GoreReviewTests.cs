using System;
using System.IO;
using Newtonsoft.Json.Linq;
using ModernArsenal.Gore.Body;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>review-2026-12 (gore): the harvest dupe rule, the calendar-based gib age and the materials.json block rows.</summary>
    public class GoreReviewTests
    {
        // ------------------------------------------------ harvest dupe (BodyServer.CutShare)

        [Fact]
        public void Cut_off_an_unopened_carcass_takes_the_part_share()
        {
            Assert.Equal(0.08f, BodyServer.CutShare(0.08f, 1f, dropsGenerated: false), 5);
        }

        [Fact]
        public void Cut_never_takes_more_than_the_carcass_has_left()
        {
            Assert.Equal(0.03f, BodyServer.CutShare(0.08f, 0.03f, dropsGenerated: false), 5);
            Assert.Equal(0f, BodyServer.CutShare(0.08f, 0f, dropsGenerated: false));
            Assert.Equal(0f, BodyServer.CutShare(-0.2f, 1f, dropsGenerated: false));
        }

        [Fact]
        public void Cut_off_an_opened_carcass_is_cosmetic()
        {
            // the items already sit in the harvest inventory: a share would be a fresh roll on top (the dupe)
            Assert.Equal(0f, BodyServer.CutShare(0.08f, 1f, dropsGenerated: true));
            Assert.Equal(0f, BodyServer.CutShare(0.5f, 0.4f, dropsGenerated: true));
        }

        // ------------------------------------------------ gib age on the calendar (MAEntityGib)

        [Fact]
        public void Gib_age_counts_real_seconds_from_the_calendar()
        {
            // vanilla default: 60 x 0.5 = 30 in-game seconds per real second, so 120 real s = 1 in-game hour
            Assert.Equal(120f, MAEntityGib.AgeSeconds(101.0, 100.0, 60f, 0.5f), 3);
            Assert.Equal(0f, MAEntityGib.AgeSeconds(100.0, 100.0, 60f, 0.5f), 5);
        }

        [Fact]
        public void Gib_unloaded_past_its_lifetime_is_old_on_reload()
        {
            // spawned, chunk unloaded, back 5 in-game hours later: far over the 120 s default lifetime
            Assert.True(MAEntityGib.AgeSeconds(105.0, 100.0, 60f, 0.5f) > 120f);
        }

        [Fact]
        public void Legacy_gib_keeps_its_saved_age()
        {
            // a gib saved before the calendar age: its spawn time is derived from the old loaded-tick age once
            double born = MAEntityGib.BornHours(200.0, 45f, 60f, 0.5f);
            Assert.Equal(45f, MAEntityGib.AgeSeconds(200.0, born, 60f, 0.5f), 3);
            Assert.Equal(200.0, MAEntityGib.BornHours(200.0, 0f, 60f, 0.5f), 9);
        }

        [Fact]
        public void Gib_age_survives_a_zero_time_speed()
        {
            float age = MAEntityGib.AgeSeconds(100.5, 100.0, 0f, 0.5f);
            Assert.False(float.IsNaN(age) || float.IsInfinity(age));
        }

        // ------------------------------------------------ materials.json block rows match EnumBlockMaterial

        [Fact]
        public void Materials_block_rows_are_real_block_materials()
        {
            string d = AppContext.BaseDirectory;
            while (d != null && !Directory.Exists(Path.Combine(d, "ModernArsenal", "assets"))) d = Path.GetDirectoryName(d);
            Assert.NotNull(d);
            JObject m = JObject.Parse(File.ReadAllText(Path.Combine(d, "ModernArsenal", "assets", "modernarsenal", "config", "gore", "materials.json")));
            foreach (JProperty row in ((JObject)m["blocks"]).Properties())
                Assert.True(Enum.TryParse(row.Name, false, out Vintagestory.API.Common.EnumBlockMaterial _), "not an EnumBlockMaterial: " + row.Name);
            Assert.NotNull(m["blocks"]["Water"]);
        }
    }
}
