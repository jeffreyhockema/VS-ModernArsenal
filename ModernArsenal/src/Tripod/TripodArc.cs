using System;

namespace ModernArsenal.Tripod
{
    /// <summary>
    /// Traverse / elevation limits of the M192 Lightweight Ground Mount (pure math, unit-tested). VS angles: yaw 0 = +Z (south),
    /// PI/2 = +X (east), PI = -Z (north); entity pitch PI = level, smaller = looking up (Forward() in Firearms/Ballistics/AimMath).
    ///
    /// Real limits (docs/reports/v06-tripod.md): the M192 data sheet (Valor Tactical, the designer, "M192 with MWO kit") gives
    /// TRAVERSE total range 0-900 mils and ELEVATION &amp; DEPRESSION total range 0-510 mils (6400 mils = 360 degrees). 900 mils
    /// centred on the front leg = +-450 mils = +-25.3 degrees (the older M122's traversing bar was graduated 450 mils left / 425
    /// right of centre, FM 3-22.68 1-18). The 510 mils are split -200 mils depression (the M122's controlled depression,
    /// FM 3-22.68 Table 1-1) and +310 mils elevation: -11.25 / +17.4 degrees.
    /// </summary>
    public readonly struct TripodArc
    {
        public const float DefaultTraverseDeg = 25.3f;    // half of 900 mils
        public const float DefaultElevationDeg = 17.4f;   // +310 mils
        public const float DefaultDepressionDeg = 11.25f; // -200 mils
        private const double TwoPi = Math.PI * 2;

        /// <summary>Yaw the front leg points to (radians, VS convention).</summary>
        public readonly double CentreYaw;
        /// <summary>Half traverse, elevation and depression in radians (all &gt;= 0).</summary>
        public readonly double HalfTraverse, MaxElevation, MaxDepression;

        public TripodArc(double centreYaw, double traverseDeg, double elevationDeg, double depressionDeg)
        {
            CentreYaw = Wrap2Pi(centreYaw);
            HalfTraverse = Clamp(traverseDeg, 0, 180) * Math.PI / 180;
            MaxElevation = Clamp(elevationDeg, 0, 85) * Math.PI / 180;
            MaxDepression = Clamp(depressionDeg, 0, 85) * Math.PI / 180;
        }

        public static TripodArc Default(double centreYaw) => new TripodArc(centreYaw, DefaultTraverseDeg, DefaultElevationDeg, DefaultDepressionDeg);

        /// <summary>The yaw of a horizontal facing: north PI, east PI/2, south 0, west 3PI/2 (matches AimMath.Forward).</summary>
        public static double YawOfFacing(string side)
        {
            switch (side)
            {
                case "north": return Math.PI;
                case "east": return Math.PI / 2;
                case "west": return Math.PI * 1.5;
                default: return 0;   // south
            }
        }

        /// <summary>The horizontal facing (north/east/south/west) a look yaw points to most.</summary>
        public static string FacingOfYaw(double yaw)
        {
            double y = Wrap2Pi(yaw);
            int q = (int)Math.Round(y / (Math.PI / 2)) & 3;   // 0 south, 1 east, 2 north, 3 west
            return q == 0 ? "south" : q == 1 ? "east" : q == 2 ? "north" : "west";
        }

        /// <summary>Signed shortest angle from a to b (radians, -PI..PI).</summary>
        public static double AngleDiff(double a, double b)
        {
            double d = (b - a) % TwoPi;
            if (d > Math.PI) d -= TwoPi;
            if (d < -Math.PI) d += TwoPi;
            return d;
        }

        public static double Wrap2Pi(double a)
        {
            if (double.IsNaN(a) || double.IsInfinity(a)) return 0;
            a %= TwoPi;
            return a < 0 ? a + TwoPi : a;
        }

        /// <summary>Yaw clamped into the traverse arc (result in 0..2PI).</summary>
        public double ClampYaw(double yaw)
        {
            if (double.IsNaN(yaw) || double.IsInfinity(yaw)) return CentreYaw;
            double d = Clamp(AngleDiff(CentreYaw, yaw), -HalfTraverse, HalfTraverse);
            return Wrap2Pi(CentreYaw + d);
        }

        /// <summary>Entity pitch (PI = level, smaller = up) clamped to the elevation / depression limits.</summary>
        public double ClampPitch(double pitch)
        {
            if (double.IsNaN(pitch) || double.IsInfinity(pitch)) return Math.PI;
            return Clamp(pitch, Math.PI - MaxElevation, Math.PI + MaxDepression);
        }

        /// <summary>Elevation (radians, + = up) of an entity pitch, clamped.</summary>
        public double ElevationOf(double pitch) => Math.PI - ClampPitch(pitch);

        /// <summary>
        /// True when the direction (any length) lies inside the arc, widened by <paramref name="toleranceDeg"/> (server check of a
        /// shot's mean direction: lag and the gun's own spread make a few degrees of slack fair).
        /// </summary>
        public bool Contains(double dx, double dy, double dz, double toleranceDeg)
        {
            double h = Math.Sqrt(dx * dx + dz * dz);
            if (double.IsNaN(h) || h + Math.Abs(dy) < 1e-9) return false;
            double tol = Math.Max(0, toleranceDeg) * Math.PI / 180;
            double yaw = Math.Atan2(dx, dz);
            double elev = Math.Atan2(dy, h);
            if (Math.Abs(AngleDiff(CentreYaw, yaw)) > HalfTraverse + tol) return false;
            return elev <= MaxElevation + tol && elev >= -MaxDepression - tol;
        }

        private static double Clamp(double v, double lo, double hi) => v < lo ? lo : v > hi ? hi : v;
    }
}
