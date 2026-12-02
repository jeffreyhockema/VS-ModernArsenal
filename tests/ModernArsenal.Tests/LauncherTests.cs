using System;
using Vintagestory.API.Datastructures;
using Xunit;
using ModernArsenal.Launchers;
using ModernArsenal.Shared;

namespace ModernArsenal.Tests
{
    /// <summary>v06-launchers: the pure rules of the 40 mm launchers (Launchers/LauncherRules.cs).</summary>
    public class LauncherTests
    {
        // ---------------------------------------------------------------- arming distance (M406 / M551: 14-27 m)

        [Fact]
        public void Arming_distance_stays_in_the_fuze_window_and_is_deterministic()
        {
            double lo = double.MaxValue, hi = double.MinValue;
            for (long s = 0; s < 5000; s++)
            {
                double d = Arming.ArmDistance(s * 7919 + 13, 14, 27);
                Assert.InRange(d, 14.0, 27.0);
                lo = Math.Min(lo, d); hi = Math.Max(hi, d);
                Assert.Equal(d, Arming.ArmDistance(s * 7919 + 13, 14, 27));
            }
            Assert.True(lo < 15 && hi > 26, $"spread over the window ({lo:0.0}..{hi:0.0})");
        }

        [Fact]
        public void Arming_window_is_ordered_and_zero_arms_at_once()
        {
            Assert.InRange(Arming.ArmDistance(42, 27, 14), 14.0, 27.0);   // swapped bounds
            Assert.Equal(0.0, Arming.ArmDistance(42, 0, 0));
            Assert.True(Arming.IsArmed(0, 0));
        }

        [Theory]
        [InlineData(5, 14, false)]
        [InlineData(13.99, 14, false)]
        [InlineData(14, 14, true)]
        [InlineData(30, 27, true)]
        public void Inside_the_arming_distance_a_round_is_a_dud(double travelled, double arm, bool armed)
            => Assert.Equal(armed, Arming.IsArmed(travelled, arm));

        [Fact]
        public void Dud_hint_is_shown_once_per_player()
        {
            var told = new System.Collections.Generic.HashSet<string>();
            Assert.True(DudHint.ShouldShow(told, "a"));
            Assert.False(DudHint.ShouldShow(told, "a"));
            Assert.True(DudHint.ShouldShow(told, "b"));
            Assert.False(DudHint.ShouldShow(told, null));
            Assert.False(DudHint.ShouldShow(told, ""));
        }

        [Fact]
        public void Point_blank_shot_cannot_arm()
        {
            // a round fired at a wall 8 m away has flown about 8 m: below any arming distance of the window, so it never explodes in the shooter's face
            var s = new Grenade40State { Vx = 76 };
            while (s.X < 8) Grenade40Flight.StepOnce(ref s, Grenade40Flight.DefaultDragK, Grenade40Flight.Step);
            for (long seed = 0; seed < 200; seed++) Assert.False(Arming.IsArmed(s.Travelled, Arming.ArmDistance(seed, 14, 27)));
        }

        // ---------------------------------------------------------------- flight and the leaf sight

        [Fact]
        public void Max_range_matches_the_published_400_m()
        {
            double max = Grenade40Flight.MaxRange(76, Grenade40Flight.DefaultDragK, out double a);
            Assert.InRange(max, 380, 430);
            Assert.InRange(a * 180 / Math.PI, 35, 46);
        }

        [Theory]
        [InlineData(50)] [InlineData(100)] [InlineData(200)] [InlineData(350)]
        public void Leaf_angle_lands_the_grenade_at_the_set_range(int range)
        {
            double a = Grenade40Flight.LeafAngle(range);
            Assert.True(a > 0 && a < Math.PI / 4);
            Assert.InRange(Grenade40Flight.LandingRange(76, Grenade40Flight.DefaultDragK, a), range - 1.0, range + 1.0);
        }

        [Fact]
        public void Leaf_angle_rises_with_range_and_saturates_beyond_max()
        {
            double prev = 0;
            foreach (int r in LeafSight.Ranges) { double a = Grenade40Flight.LeafAngle(r); Assert.True(a > prev); prev = a; }
            Grenade40Flight.MaxRange(76, Grenade40Flight.DefaultDragK, out double maxA);
            Assert.Equal(maxA, Grenade40Flight.LeafAngle(5000), 6);
        }

        [Fact]
        public void Drag_slows_the_round_and_path_length_counts()
        {
            var s = new Grenade40State { Vx = 76 * Math.Cos(0.3), Vy = 76 * Math.Sin(0.3) };
            for (int i = 0; i < 60; i++) Grenade40Flight.StepOnce(ref s, Grenade40Flight.DefaultDragK, Grenade40Flight.Step);
            Assert.True(s.Speed < 76);
            Assert.True(s.Travelled > Math.Sqrt(s.X * s.X + s.Y * s.Y) - 1e-9);
        }

        [Fact]
        public void Leaf_sight_steps_and_clamps()
        {
            Assert.Equal(50, LeafSight.Ranges[0]);
            Assert.Equal(350, LeafSight.Ranges[LeafSight.Ranges.Length - 1]);
            Assert.Equal(125, LeafSight.Step(100, +1));
            Assert.Equal(75, LeafSight.Step(100, -1));
            Assert.Equal(350, LeafSight.Step(350, +1));
            Assert.Equal(50, LeafSight.Step(50, -1));
            Assert.Equal(LeafSight.Default, LeafSight.Resolve(110));   // not a leaf mark
        }

        // ---------------------------------------------------------------- fire modes with / without the M203

        private static readonly string[] M4 = { "auto", "burst", "semi" };

        [Fact]
        public void Modes_cycle_without_the_launcher()
        {
            Assert.Equal(3, GlModes.Count(3, false));
            Assert.Equal(1, GlModes.Next(0, 3, false));
            Assert.Equal(0, GlModes.Next(2, 3, false));
            for (int i = 0; i < 6; i++) Assert.NotEqual(GlModes.Gl, GlModes.ModeAt(M4, i, false));
            Assert.False(GlModes.ValidRequest(3, 3, false));
        }

        [Fact]
        public void Modes_cycle_through_gl_with_the_launcher()
        {
            Assert.Equal(4, GlModes.Count(3, true));
            int i = 0;
            var seen = new System.Collections.Generic.List<string>();
            for (int k = 0; k < 4; k++) { seen.Add(GlModes.ModeAt(M4, i, true)); i = GlModes.Next(i, 3, true); }
            Assert.Equal(new[] { "auto", "burst", "semi", "gl" }, seen);
            Assert.Equal(0, i);   // back to auto
            Assert.True(GlModes.ValidRequest(3, 3, true));
            Assert.False(GlModes.ValidRequest(4, 3, true));
            Assert.False(GlModes.ValidRequest(-1, 3, true));
        }

        [Fact]
        public void Stale_gl_index_without_the_launcher_falls_back_to_a_rifle_mode()
        {
            Assert.True(GlModes.IsGl(3, 3, true));
            Assert.False(GlModes.IsGl(3, 3, false));
            Assert.Equal("auto", GlModes.ModeAt(M4, 3, false));   // the launcher was removed while in GL mode
        }

        [Fact]
        public void Single_mode_gun_gets_a_second_mode_with_the_launcher()
        {
            string[] semi = { "semi" };
            Assert.Equal(GlModes.Gl, GlModes.ModeAt(semi, 1, true));
            Assert.Equal(1, GlModes.Next(0, 1, true));
            Assert.Equal(0, GlModes.Next(1, 1, true));
        }

        // ---------------------------------------------------------------- the M203's own round

        [Fact]
        public void Launcher_round_is_separate_from_the_rifle_magazine()
        {
            var a = new TreeAttribute();
            a.SetInt(ArsenalAttr.Ammo, 30);
            Assert.Equal(0, GlRounds.Loaded(a));
            Assert.True(GlRounds.Load(a, AmmoTypes.Fmj));
            Assert.Equal(1, GlRounds.Loaded(a));
            Assert.Equal(30, a.GetInt(ArsenalAttr.Ammo));
            Assert.False(GlRounds.Load(a, "buck4"));   // one round only
            Assert.Equal(AmmoTypes.Fmj, GlRounds.Take(a));
            Assert.Equal(0, GlRounds.Loaded(a));
            Assert.Null(GlRounds.Take(a));
            Assert.Equal(30, a.GetInt(ArsenalAttr.Ammo));
        }

        [Fact]
        public void Launcher_round_keeps_its_type_and_survives_mode_changes()
        {
            var a = new TreeAttribute();
            GlRounds.Load(a, "buck4");
            a.SetInt(ArsenalAttr.Mode, 3); a.SetInt(ArsenalAttr.Mode, 0); a.SetInt(ArsenalAttr.Mode, 3);   // GL -> auto -> GL
            Assert.Equal("buck4", GlRounds.LoadedType(a));
            Assert.Equal(1, GlRounds.Loaded(a));
        }

        [Fact]
        public void Selected_type_and_swap()
        {
            var a = new TreeAttribute();
            Assert.Equal(AmmoTypes.Fmj, GlRounds.SelectedType(a));
            GlRounds.SetSelected(a, "buck4");
            Assert.Equal("buck4", GlRounds.SelectedType(a));
            Assert.False(GlRounds.WantsSwap(a, "buck4"));   // empty: a plain load
            GlRounds.Load(a, AmmoTypes.Fmj);
            Assert.True(GlRounds.WantsSwap(a, "buck4"));
            Assert.False(GlRounds.WantsSwap(a, AmmoTypes.Fmj));
            GlRounds.SetSelected(a, AmmoTypes.Fmj);
            Assert.False(a.HasAttribute(LauncherIds.GlSelected));   // the default is not stored (stacks stay mergeable)
        }

        [Fact]
        public void Bad_values_are_clamped()
        {
            var a = new TreeAttribute();
            a.SetInt(LauncherIds.GlLoaded, 7);
            Assert.Equal(1, GlRounds.Loaded(a));
            a.SetString(LauncherIds.GlType, "nonsense");
            Assert.Equal(AmmoTypes.Fmj, GlRounds.LoadedType(a));
            Assert.Equal(0, GlRounds.Loaded(null));
        }

        [Fact]
        public void Config_sanitize_orders_the_arming_window()
        {
            var c = new LauncherConfig { ArmingMinM = 30, ArmingMaxM = 10, DamageMult = float.NaN }.Sanitize();
            Assert.Equal(30f, c.ArmingMinM);
            Assert.Equal(30f, c.ArmingMaxM);
            Assert.Equal(1f, c.DamageMult);
        }

        [Fact]
        public void Launcher_caliber_never_ejects_casings()
        {
            Assert.True(LauncherIds.IsLauncherCaliber("40mm"));
            Assert.True(LauncherIds.IsLauncherCaliber("40MM"));
            Assert.False(LauncherIds.IsLauncherCaliber("556"));
            Assert.False(new FirearmProps { Caliber = "40mm" }.EjectsCasings);
            Assert.True(new FirearmProps { Caliber = "556" }.EjectsCasings);
        }
    }
}
