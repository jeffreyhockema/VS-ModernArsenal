using System;
using ModernArsenal.Tripod;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06-tripod: M192 arc clamping, interaction / mount rules, stance and seat geometry, config clamping.</summary>
    public class TripodTests
    {
        private const double Deg = Math.PI / 180;
        private const double MilDeg = 360.0 / 6400.0;

        // ------------------------------------------------------------------ arc

        [Fact]
        public void DefaultLimitsAreTheM192Mils()
        {
            Assert.Equal(450 * MilDeg, TripodArc.DefaultTraverseDeg, 1);    // 900 mils total traverse
            Assert.Equal(310 * MilDeg, TripodArc.DefaultElevationDeg, 1);   // 510 mils = +310 ...
            Assert.Equal(200 * MilDeg, TripodArc.DefaultDepressionDeg, 2);  // ... and -200
        }

        [Theory]
        [InlineData("north", Math.PI)]
        [InlineData("east", Math.PI / 2)]
        [InlineData("south", 0.0)]
        [InlineData("west", Math.PI * 1.5)]
        public void FacingYawRoundTrip(string side, double yaw)
        {
            Assert.Equal(yaw, TripodArc.YawOfFacing(side), 6);
            Assert.Equal(side, TripodArc.FacingOfYaw(yaw));
            Assert.Equal(side, TripodArc.FacingOfYaw(yaw + 0.6));   // 34 degrees off still the same quadrant
            Assert.Equal(side, TripodArc.FacingOfYaw(yaw - 0.6 + 4 * Math.PI));
        }

        [Fact]
        public void YawInsideTheArcIsKept()
        {
            var arc = TripodArc.Default(Math.PI);   // facing north
            Assert.Equal(Math.PI + 10 * Deg, arc.ClampYaw(Math.PI + 10 * Deg), 6);
            Assert.Equal(Math.PI - 25 * Deg, arc.ClampYaw(Math.PI - 25 * Deg), 6);
        }

        [Fact]
        public void YawOutsideTheArcIsClampedToTheNearEdge()
        {
            var arc = TripodArc.Default(Math.PI);
            double half = TripodArc.DefaultTraverseDeg * Deg;
            Assert.Equal(Math.PI + half, arc.ClampYaw(Math.PI + 80 * Deg), 6);
            Assert.Equal(Math.PI - half, arc.ClampYaw(Math.PI - 80 * Deg), 6);
            Assert.Equal(Math.PI + half, arc.ClampYaw(Math.PI + 179 * Deg), 6);   // just short of the back: still the near edge
        }

        [Fact]
        public void YawClampWrapsAroundZero()
        {
            var arc = TripodArc.Default(0);   // facing south: the arc spans 0
            double half = TripodArc.DefaultTraverseDeg * Deg;
            Assert.Equal(2 * Math.PI - 10 * Deg, arc.ClampYaw(-10 * Deg), 6);          // negative yaw normalised
            Assert.Equal(2 * Math.PI - 10 * Deg, arc.ClampYaw(2 * Math.PI - 10 * Deg), 6);
            Assert.Equal(2 * Math.PI - half, arc.ClampYaw(2 * Math.PI - 60 * Deg), 6);
            Assert.Equal(half, arc.ClampYaw(70 * Deg), 6);
            Assert.Equal(0, arc.ClampYaw(double.NaN), 6);
        }

        [Fact]
        public void PitchIsClampedToElevationAndDepression()
        {
            var arc = TripodArc.Default(0);
            // entity pitch: PI = level, smaller = up
            Assert.Equal(Math.PI, arc.ClampPitch(Math.PI), 6);
            Assert.Equal(Math.PI - TripodArc.DefaultElevationDeg * Deg, arc.ClampPitch(Math.PI - 60 * Deg), 6);
            Assert.Equal(Math.PI + TripodArc.DefaultDepressionDeg * Deg, arc.ClampPitch(Math.PI + 60 * Deg), 6);
            Assert.Equal(10 * Deg, arc.ElevationOf(Math.PI - 10 * Deg), 6);
            Assert.Equal(-TripodArc.DefaultDepressionDeg * Deg, arc.ElevationOf(Math.PI + 45 * Deg), 6);
        }

        [Fact]
        public void ContainsChecksTraverseElevationAndTolerance()
        {
            var arc = TripodArc.Default(Math.PI);   // north = -Z
            Assert.True(arc.Contains(0, 0, -1, 0));
            Assert.True(arc.Contains(Math.Sin(-20 * Deg) * -1, 0, -Math.Cos(20 * Deg), 0));
            Assert.False(arc.Contains(1, 0, 0, 4));          // east: 90 degrees off
            Assert.False(arc.Contains(0, 0, 1, 4));          // behind
            double e = 20 * Deg;                              // above +17.4
            Assert.False(arc.Contains(0, Math.Sin(e), -Math.Cos(e), 1));
            Assert.True(arc.Contains(0, Math.Sin(e), -Math.Cos(e), 4));   // within the server's 4 degree tolerance
            double d = -14 * Deg;                             // below -11.25
            Assert.False(arc.Contains(0, Math.Sin(d), -Math.Cos(d), 2));
            Assert.False(arc.Contains(0, 0, 0, 10));          // degenerate
        }

        // ------------------------------------------------------------------ rules

        private static TripodInput In(bool gun = true, bool manned = false, bool sneak = false, bool empty = true, bool isGun = false, bool fits = false,
            bool mounted = false, TripodStance stance = TripodStance.Ground, bool enabled = true)
            => new TripodInput { Enabled = enabled, HasGun = gun, Manned = manned, Sneaking = sneak, HandEmpty = empty, HandIsGun = isGun, HandFits = fits, PlayerMounted = mounted, Stance = stance };

        [Fact]
        public void MountingTheGun()
        {
            Assert.Equal(TripodAction.MountGun, TripodRules.Resolve(In(gun: false, empty: false, isGun: true, fits: true)));
            Assert.Equal(TripodAction.WrongGun, TripodRules.Resolve(In(gun: false, empty: false, isGun: true, fits: false)));
            Assert.Equal(TripodAction.None, TripodRules.Resolve(In(gun: false, empty: false)));     // a torch: nothing
            Assert.Equal(TripodAction.None, TripodRules.Resolve(In(gun: false, empty: true)));      // empty tripod, empty hand
            Assert.Equal(TripodAction.Disabled, TripodRules.Resolve(In(gun: false, empty: false, isGun: true, fits: true, enabled: false)));
        }

        [Fact]
        public void ManningTheGun()
        {
            Assert.Equal(TripodAction.Man, TripodRules.Resolve(In()));
            Assert.Equal(TripodAction.Man, TripodRules.Resolve(In(empty: false, isGun: true, fits: true)));   // a second M249 in hand: man, not swap
            Assert.Equal(TripodAction.Man, TripodRules.Resolve(In(stance: TripodStance.Emplaced)));
            Assert.Equal(TripodAction.NoRoom, TripodRules.Resolve(In(stance: TripodStance.None)));
            Assert.Equal(TripodAction.Busy, TripodRules.Resolve(In(manned: true)));                  // one operator at a time
            Assert.Equal(TripodAction.None, TripodRules.Resolve(In(mounted: true)));                 // already on a boat / tripod
            Assert.Equal(TripodAction.Disabled, TripodRules.Resolve(In(enabled: false)));
        }

        [Fact]
        public void TakingThingsApartNeedsSneakAndAnEmptyHand()
        {
            Assert.Equal(TripodAction.TakeGun, TripodRules.Resolve(In(sneak: true)));
            Assert.Equal(TripodAction.PickUp, TripodRules.Resolve(In(gun: false, sneak: true)));
            Assert.Equal(TripodAction.None, TripodRules.Resolve(In(sneak: true, empty: false, isGun: true, fits: true)));
            Assert.Equal(TripodAction.Busy, TripodRules.Resolve(In(sneak: true, manned: true)));     // never pull the gun from under a gunner
            // switched off: the gun and the tripod can still be recovered
            Assert.Equal(TripodAction.TakeGun, TripodRules.Resolve(In(sneak: true, enabled: false)));
            Assert.Equal(TripodAction.PickUp, TripodRules.Resolve(In(gun: false, sneak: true, enabled: false)));
        }

        [Theory]
        [InlineData(0, true)]   // forward
        [InlineData(1, true)]   // backward
        [InlineData(2, true)]   // left
        [InlineData(3, true)]   // right
        [InlineData(4, true)]   // jump
        [InlineData(5, true)]   // sneak
        [InlineData(6, false)]  // sprint alone
        [InlineData(9, false)]  // LMB: fires
        [InlineData(10, false)] // RMB: aims
        [InlineData(15, false)] // in-world LMB
        [InlineData(-1, false)]
        public void DismountKeys(int action, bool dismounts) => Assert.Equal(dismounts, TripodRules.DismountsOn(action));

        [Fact]
        public void OperatorWatchdog()
        {
            Assert.True(TripodRules.OperatorValid(true, true, true, 0.1, true));
            Assert.False(TripodRules.OperatorValid(false, true, true, 0.1, true));   // disconnected
            Assert.False(TripodRules.OperatorValid(true, false, true, 0.1, true));   // dead
            Assert.False(TripodRules.OperatorValid(true, true, false, 0.1, true));   // mount lost
            Assert.False(TripodRules.OperatorValid(true, true, true, 9, true));      // teleported away
            Assert.False(TripodRules.OperatorValid(true, true, true, 0.1, false));   // feature switched off
        }

        // ------------------------------------------------------------------ geometry

        [Theory]
        [InlineData(true, true, false, true, TripodStance.Emplaced)]   // parapet: room at the tripod's level and below, floor two below
        [InlineData(true, false, true, false, TripodStance.Ground)]    // same floor
        [InlineData(true, true, true, true, TripodStance.Emplaced)]    // impossible combo resolves to emplaced first
        [InlineData(false, true, true, true, TripodStance.None)]       // wall behind the tripod
        [InlineData(true, true, false, false, TripodStance.None)]      // a drop behind it
        public void StanceFromTheColumnBehind(bool freeAt, bool freeBelow, bool solidBelow, bool solidTwo, TripodStance want)
            => Assert.Equal(want, TripodGeometry.StanceFor(freeAt, freeBelow, solidBelow, solidTwo));

        [Theory]
        [InlineData("north")]
        [InlineData("east")]
        [InlineData("south")]
        [InlineData("west")]
        public void GunnerSitsBehindThePintle(string side)
        {
            double yaw = TripodArc.YawOfFacing(side);
            TripodGeometry.SeatOffset(yaw, TripodStance.Ground, out double x, out double y, out double z);
            double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
            double along = (x - 0.5) * fx + (z - 0.5) * fz;
            Assert.Equal(-TripodGeometry.BodyBack, along, 6);                          // behind, opposite to the muzzle
            Assert.Equal(TripodGeometry.BodyBack * TripodGeometry.BodyBack + TripodGeometry.BodySide * TripodGeometry.BodySide,
                (x - 0.5) * (x - 0.5) + (z - 0.5) * (z - 0.5), 6);
            Assert.Equal(0, y, 6);
            Assert.InRange(TripodGeometry.BodyBack, 0.6, 1.2);                          // in the block behind (gunner column)
            TripodGeometry.SeatOffset(yaw, TripodStance.Emplaced, out _, out double ye, out _);
            Assert.True(ye < -1 && ye > -1.3);                                           // one block lower, feet a little in the scrape
        }

        [Fact]
        public void SeatSwingsAroundThePintleWithTheTraverse()
        {
            double c = Math.PI;   // north
            TripodGeometry.SeatOffset(c - 20 * Deg, TripodStance.Ground, out double xa, out _, out double za);
            TripodGeometry.SeatOffset(c + 20 * Deg, TripodStance.Ground, out double xb, out _, out double zb);
            Assert.True(Math.Abs(xa - xb) > 0.4);                                        // the gunner shifts sideways
            Assert.Equal(Math.Sqrt((xa - 0.5) * (xa - 0.5) + (za - 0.5) * (za - 0.5)), Math.Sqrt((xb - 0.5) * (xb - 0.5) + (zb - 0.5) * (zb - 0.5)), 6);
        }

        [Fact]
        public void GunPointsFollowYawAndElevation()
        {
            // the pins sit on the pintle whatever the angles
            TripodGeometry.GunPoint(TripodGeometry.PinX, TripodGeometry.PinY, TripodGeometry.PinZ, 1.3, 0.2, out double px, out double py, out double pz);
            Assert.Equal(0.5, px, 6); Assert.Equal(TripodGeometry.PintleHeight, py, 6); Assert.Equal(0.5, pz, 6);

            // muzzle of the M249 (shape x 33): 8 units ahead of the pins = 0.25 m at true size, toward the yaw
            TripodGeometry.GunPoint(33, TripodGeometry.PinY, TripodGeometry.PinZ, Math.PI, 0, out double mx, out double my, out double mz);
            Assert.Equal(0.5, mx, 6); Assert.Equal(0.5 - 0.25, mz, 6); Assert.Equal(TripodGeometry.PintleHeight, my, 6);
            TripodGeometry.GunPoint(33, TripodGeometry.PinY, TripodGeometry.PinZ, Math.PI / 2, 0, out mx, out _, out mz);
            Assert.Equal(0.75, mx, 6); Assert.Equal(0.5, mz, 6);                          // east = +X

            // elevation lifts the muzzle and drops the butt
            TripodGeometry.GunPoint(33, TripodGeometry.PinY, TripodGeometry.PinZ, Math.PI, 15 * Deg, out _, out double up, out _);
            TripodGeometry.GunPoint(TripodGeometry.ButtX, TripodGeometry.ButtY, TripodGeometry.PinZ, Math.PI, 15 * Deg, out _, out double butt, out _);
            Assert.True(up > TripodGeometry.PintleHeight + 0.05);
            Assert.True(butt < TripodGeometry.PintleHeight - 0.2);

            // shape +Z is the gun's right side
            TripodGeometry.GunPoint(TripodGeometry.PinX, TripodGeometry.PinY, TripodGeometry.PinZ + 2, Math.PI, 0, out double rx, out _, out _);
            Assert.True(rx > 0.5);   // north-facing gun: its right side is east
        }

        [Fact]
        public void EyeHeights()
        {
            // emplaced: the camera is on the sight line, one block above the gunner's floor + the gun's sight height
            double fromFloor = TripodGeometry.EyeHeight(TripodStance.Emplaced) + (TripodGeometry.FeetY(TripodStance.Emplaced) + 1.0);
            Assert.Equal(1.0 + TripodGeometry.SightHeight, fromFloor, 6);
            Assert.InRange(TripodGeometry.EyeHeight(TripodStance.Emplaced), 1.5, 1.75);   // a standing gunner's eye (vanilla 1.7)
            Assert.InRange(TripodGeometry.EyeHeight(TripodStance.Ground), 0.6, 0.9);      // seated
            Assert.InRange(TripodGeometry.SightHeight, 0.45, 0.55);                       // bore ~0.43 m (FM 3-22.68: 16 in)
        }

        // ------------------------------------------------------------------ config

        [Fact]
        public void ConfigClamps()
        {
            var c = new TripodConfig { SpreadMult = float.NaN, RecoilMult = -3f, TraverseDeg = 500f, ElevationDeg = float.PositiveInfinity, DepressionDeg = -5f };
            Assert.Equal(0.35f, c.Spread);
            Assert.Equal(0f, c.Recoil);
            TripodArc arc = c.ArcFor(0);
            Assert.Equal(90 * Deg, arc.HalfTraverse, 6);
            Assert.Equal(TripodArc.DefaultElevationDeg * Deg, arc.MaxElevation, 5);
            Assert.Equal(0, arc.MaxDepression, 6);
            var d = new TripodConfig();
            Assert.Equal(0.35f, d.Spread);
            Assert.Equal(0.3f, d.Recoil);
        }
    }
}
