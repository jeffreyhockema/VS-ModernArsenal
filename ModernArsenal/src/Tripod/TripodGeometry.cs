using System;

namespace ModernArsenal.Tripod
{
    /// <summary>How the gunner stands behind the tripod (decided once, when he mans it).</summary>
    public enum TripodStance : byte
    {
        /// <summary>No room behind the tripod.</summary>
        None = 0,
        /// <summary>Fighting position: the tripod stands on a parapet / firing step one block above the gunner, who stands behind it.</summary>
        Emplaced = 1,
        /// <summary>The tripod stands on the gunner's own floor: he sits on the ground behind it.</summary>
        Ground = 2,
    }

    /// <summary>
    /// Geometry of the M192 with an M249 on its pintle (pure math, unit-tested; tools/datagen/gen-v06-tripod.js builds the shapes from
    /// the same numbers: keep them in sync). Block frame: the shapes are authored facing north (front leg toward -Z), 16 units per block.
    /// The gun mesh is the item mesh (shape units / 16, muzzle along +X, authored at 2x: drawn at <see cref="GunScale"/> = true size).
    ///
    /// Real numbers: M192 height on level 25.9 cm, extended length 80.6 cm (Valor data sheet); M249 on the M122A1 tripod: 16 inches
    /// (41 cm) to the gun (FM 3-22.68 Table 1-1). The M249's front mounting pins (between the handguard and the bipod) sit in the
    /// pintle and the hole above the trigger guard is pinned to the traversing and elevating mechanism (FM 3-22.68 1-18).
    /// </summary>
    public static class TripodGeometry
    {
        /// <summary>Item shapes are modelled at 2x; 0.5 draws them at true size.</summary>
        public const double GunScale = 0.5;
        /// <summary>Height of the gun's front mounting pins (the pintle top) above the tripod's floor, blocks (bore at ~0.43 m).</summary>
        public const double PintleHeight = 0.40;
        /// <summary>The M249's front mounting pins in its shape (units): just behind the bipod pivot, under the gas tube.</summary>
        public const double PinX = 25.0, PinY = 5.75, PinZ = 8.0;
        /// <summary>Butt pad centre and the sight line height (rear sight leaf top / front post) in the M249 shape, units.</summary>
        public const double ButtX = 0.4, ButtY = 3.5, SightY = 8.9;

        /// <summary>
        /// The gunner's body origin behind the pintle (blocks, along the gun / to its left). The existing third-person aim pose
        /// (tools/tppose/gen-tppose.js LONG.aim: butt pad 0.07 in front of and 0.115 right of the body origin) is reused: with the
        /// body here the shouldered stock of the pose lands on the tripod gun's butt pad.
        /// </summary>
        public const double BodyBack = (PinX - ButtX) / 32.0 + 0.07, BodySide = 0.115;
        /// <summary>Emplaced: the aim pose shoulders the stock 1.475 above the feet; the butt pad is ~1.33 above the gunner's floor, so the feet sit slightly low (a scrape / firing step). Ground: on the floor.</summary>
        public const double EmplacedFeet = -0.12, GroundFeet = 0.0;
        /// <summary>Camera height above the feet: Emplaced = the sight line (1.50 above the floor), Ground = a seated gunner hunched over the gun.</summary>
        public const double GroundEye = 0.80;

        public static double SightHeight => PintleHeight + (SightY - PinY) / 32.0;

        /// <summary>Feet height above the TRIPOD block's floor for a stance (Emplaced: the gunner stands one block lower).</summary>
        public static double FeetY(TripodStance s) => s == TripodStance.Emplaced ? -1.0 + EmplacedFeet : GroundFeet;

        /// <summary>LocalEyePos.Y of the seated gunner (relative to his feet).</summary>
        public static double EyeHeight(TripodStance s) => s == TripodStance.Emplaced ? SightHeight + 1.0 - EmplacedFeet : GroundEye;

        /// <summary>
        /// Decides the stance from the blocks behind the tripod (the column on the gunner's side): free = no collision box,
        /// solid = something to stand on. Emplaced needs two free blocks (at the tripod's level and one below) over a floor two
        /// below; Ground needs a free block at the tripod's level over a floor.
        /// </summary>
        public static TripodStance StanceFor(bool freeAtLevel, bool freeBelow, bool solidBelow, bool solidTwoBelow)
        {
            if (!freeAtLevel) return TripodStance.None;
            if (freeBelow && solidTwoBelow) return TripodStance.Emplaced;
            if (solidBelow) return TripodStance.Ground;
            return TripodStance.None;
        }

        /// <summary>
        /// Gunner's feet position relative to the tripod block's origin (x, y, z in blocks) for a gun yaw: behind the pintle along
        /// the gun, so he swings around the pintle with the traverse like a real gunner shifting behind the T&amp;E.
        /// </summary>
        public static void SeatOffset(double gunYaw, TripodStance stance, out double x, out double y, out double z)
        {
            double fx = Math.Sin(gunYaw), fz = Math.Cos(gunYaw);   // forward (AimMath.Forward at level)
            double rx = -Math.Cos(gunYaw), rz = Math.Sin(gunYaw);  // screen right (AimMath.Right)
            x = 0.5 - fx * BodyBack - rx * BodySide;
            z = 0.5 - fz * BodyBack - rz * BodySide;
            y = FeetY(stance);
        }

        /// <summary>
        /// A point of the mounted gun's shape (units) in block-relative world coordinates (blocks from the tripod block origin) for
        /// a gun yaw / elevation (radians, + = up). Same transform as the renderer: pins on the pintle, +X of the shape along the gun.
        /// </summary>
        public static void GunPoint(double sx, double sy, double sz, double gunYaw, double elevation, out double x, out double y, out double z)
        {
            // gun frame: forward along the barrel, up, right (blocks)
            double f = (sx - PinX) / 16.0 * GunScale, u = (sy - PinY) / 16.0 * GunScale, side = (sz - PinZ) / 16.0 * GunScale;
            double ce = Math.Cos(elevation), se = Math.Sin(elevation);
            double fw = f * ce - u * se;      // pitched about the gun's lateral axis
            double up = f * se + u * ce;
            double fx = Math.Sin(gunYaw), fz = Math.Cos(gunYaw);
            // shape +Z is the gun's right side? The item shapes are symmetric about z = 8 except for small parts; +Z maps to the
            // gun's right when the muzzle points +X with Y up (right = forward x up = +X x +Y = +Z).
            double rx = -Math.Cos(gunYaw), rz = Math.Sin(gunYaw);
            x = 0.5 + fx * fw + rx * side;
            z = 0.5 + fz * fw + rz * side;
            y = PintleHeight + up;
        }
    }
}
