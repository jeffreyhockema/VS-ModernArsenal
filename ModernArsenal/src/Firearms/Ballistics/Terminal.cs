using System;
using Vintagestory.API.Common;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>What a bullet strikes, for penetration and ricochet (derived from the VS block material plus the block code).</summary>
    public enum BallisticMaterial : byte
    {
        None = 0,
        Leaves, Plant, Cloth, Snow, Glass, Planks, Wood, Ice, Soil, Gravel, Sand, Brick, Ceramic, Stone, Ore, Metal, Flesh, Other, Unbreakable,
    }

    /// <summary>
    /// Terminal ballistics against blocks and bodies: energy-based penetration and ricochets. Pure functions (no world access),
    /// deterministic (only + - * / and Math.Sqrt) so server and clients agree. Scale: 1 block = 1 m of material, but the table is
    /// calibrated for GAMEPLAY on that scale: a plank block plays as a plank wall (rifles go through, a 9 mm rarely), a log as a
    /// heavier timber, stone and metal stop everything. See docs/reports/v05-ballistics.md for the worked numbers.
    /// </summary>
    public static class Terminal
    {
        /// <summary>Reference bullet diameter of the resistance table (7.62 mm): the cost scales with the frontal area (d / 7.62 mm)^2.</summary>
        public const double RefDiameterM = 0.00762;
        /// <summary>Energy kept after exiting a block / body (yaw and deformation on top of the material work).</summary>
        public const double ExitRetain = 0.85;
        /// <summary>Random spread of a penetration cost: x (1 - CostJitter .. 1 + CostJitter).</summary>
        public const double CostJitter = 0.2;
        /// <summary>Flesh: J per metre of body (7.62 mm reference) and the share of the selection box width a bullet crosses.</summary>
        public const double FleshResistance = 2200;
        /// <summary>v06g-loads: wound depth of representative shot (birdshot): its pellets are too small to reach the vitals of a big animal, so the flesh cost of the whole body is only this share of the bullet table (see ShotBallistics.WoundFactor).</summary>
        public const double ShotFleshScale = 0.032;
        public const double BodyDepthShare = 0.6;
        public const int MaxRicochets = 2;
        public const int MaxBlockPenetrations = 12;

        // ================================================================== THE resistance table

        /// <summary>
        /// THE material table: energy (J) a 7.62 mm reference bullet spends per metre of the material (other calibres scale with the
        /// frontal area, hard AP cores divide by their penetration factor). Tuned so that, through ONE full block:
        /// rifles pass planks and glass, a 9 mm passes a pane but rarely a plank block, a .50 BMG passes several wood blocks, nothing
        /// passes stone, brick or metal. Infinity = never.
        /// </summary>
        public static double Resistance(BallisticMaterial m)
        {
            switch (m)
            {
                case BallisticMaterial.None: return 0;
                case BallisticMaterial.Leaves: return 30;
                case BallisticMaterial.Plant: return 20;
                case BallisticMaterial.Cloth: return 120;
                case BallisticMaterial.Snow: return 400;
                case BallisticMaterial.Glass: return 300;
                case BallisticMaterial.Planks: return 450;
                case BallisticMaterial.Wood: return 900;
                case BallisticMaterial.Ice: return 2200;
                case BallisticMaterial.Other: return 3000;
                case BallisticMaterial.Soil: return 6000;
                case BallisticMaterial.Gravel: return 9000;
                case BallisticMaterial.Sand: return 9000;
                case BallisticMaterial.Ceramic: return 15000;
                case BallisticMaterial.Brick: return 20000;
                case BallisticMaterial.Stone: return 60000;
                case BallisticMaterial.Ore: return 60000;
                case BallisticMaterial.Metal: return 120000;
                case BallisticMaterial.Flesh: return FleshResistance;
                default: return double.PositiveInfinity;
            }
        }

        /// <summary>Maps a VS block to the table. Wood: logs are timber, everything else made of wood (planks, doors, fences) planks.</summary>
        public static BallisticMaterial Classify(EnumBlockMaterial mat, string codePath)
        {
            switch (mat)
            {
                case EnumBlockMaterial.Air: return BallisticMaterial.None;
                case EnumBlockMaterial.Leaves: return BallisticMaterial.Leaves;
                case EnumBlockMaterial.Plant: return BallisticMaterial.Plant;
                case EnumBlockMaterial.Cloth: return BallisticMaterial.Cloth;
                case EnumBlockMaterial.Snow: return BallisticMaterial.Snow;
                case EnumBlockMaterial.Glass: return BallisticMaterial.Glass;
                case EnumBlockMaterial.Wood:
                    return codePath != null && (codePath.StartsWith("log", StringComparison.Ordinal) || codePath.Contains("-log-") || codePath.StartsWith("debarkedlog", StringComparison.Ordinal))
                        ? BallisticMaterial.Wood : BallisticMaterial.Planks;
                case EnumBlockMaterial.Ice: return BallisticMaterial.Ice;
                case EnumBlockMaterial.Soil: return BallisticMaterial.Soil;
                case EnumBlockMaterial.Gravel: return BallisticMaterial.Gravel;
                case EnumBlockMaterial.Sand: return BallisticMaterial.Sand;
                case EnumBlockMaterial.Ceramic: return BallisticMaterial.Ceramic;
                case EnumBlockMaterial.Brick: return BallisticMaterial.Brick;
                case EnumBlockMaterial.Stone: return BallisticMaterial.Stone;
                case EnumBlockMaterial.Ore: return BallisticMaterial.Ore;
                case EnumBlockMaterial.Metal: return BallisticMaterial.Metal;
                case EnumBlockMaterial.Mantle:
                case EnumBlockMaterial.Meta: return BallisticMaterial.Unbreakable;
                default: return BallisticMaterial.Other;
            }
        }

        /// <summary>Area factor of a bullet against the 7.62 mm reference.</summary>
        public static double AreaFactor(double diameterM)
        {
            double r = diameterM / RefDiameterM;
            return r > 0 ? r * r : 1;
        }

        /// <summary>Energy (J) to cross <paramref name="pathM"/> of the material (before the random jitter).</summary>
        public static double Cost(BallisticMaterial m, double pathM, double diameterM, double hardness)
        {
            if (pathM <= 0) return 0;
            double r = Resistance(m);
            if (double.IsPositiveInfinity(r)) return double.PositiveInfinity;
            return r * pathM * AreaFactor(diameterM) / (hardness > 0.05 ? hardness : 0.05);
        }

        /// <summary>Jittered cost for a uniform random number <paramref name="u"/> in [0, 1).</summary>
        public static double Jitter(double cost, double u) => cost * (1 - CostJitter + 2 * CostJitter * u);

        /// <summary>
        /// Penetration: true when <paramref name="energy"/> beats the jittered cost; <paramref name="residual"/> is the energy kept
        /// after exiting (0 when it stops).
        /// </summary>
        public static bool Penetrates(double energy, double cost, double u, out double residual)
        {
            double c = Jitter(cost, u);
            if (!(energy > c)) { residual = 0; return false; }
            residual = (energy - c) * ExitRetain;
            return residual > 0;
        }

        /// <summary>Path a bullet takes through a body: the selection box's narrow horizontal side x <see cref="BodyDepthShare"/>, 0.12..1.2 m.</summary>
        public static double BodyDepth(double boxXSize, double boxZSize)
        {
            double w = Math.Min(boxXSize, boxZSize) * BodyDepthShare;
            return w < 0.12 ? 0.12 : w > 1.2 ? 1.2 : w;
        }

        // ================================================================== ricochets

        /// <summary>
        /// Critical grazing angle (degrees between the path and the surface) below which a bullet may skip off: stone 12, brick and
        /// ceramic 10, ore 12, metal 18 (steel targets included), ice 8, everything else 0 (never). The construction scales it: round
        /// buckshot skips easily (x1.3), hard AP cores dig in (x0.75), soft hollow points break up (x0.85).
        /// </summary>
        public static double CriticalAngleDeg(BallisticMaterial m, string construction)
        {
            double b;
            switch (m)
            {
                case BallisticMaterial.Stone: case BallisticMaterial.Ore: b = 12; break;
                case BallisticMaterial.Brick: case BallisticMaterial.Ceramic: b = 10; break;
                case BallisticMaterial.Metal: b = 18; break;
                case BallisticMaterial.Ice: b = 8; break;
                case BallisticMaterial.Unbreakable: b = 12; break;
                default: return 0;
            }
            switch (construction)
            {
                case "buck": return b * 1.3;
                case "slug": return b * 1.1;
                case "sp": return b * 0.9;   // v06g-loads: soft points
                case "ap": case "apinc": return b * 0.75;
                case "hp": return b * 0.85;
                default: return b;
            }
        }

        /// <summary>
        /// Chance of a ricochet at a grazing angle with sine <paramref name="sinGrazing"/> (|dir . normal|): 1 at 0 deg, falling to 0 at the
        /// critical angle (1 - (s / s_crit)^2).
        /// </summary>
        public static double RicochetChance(double sinGrazing, double criticalDeg)
        {
            if (criticalDeg <= 0) return 0;
            double sc = DetMath.SinDeg(criticalDeg);
            if (sinGrazing >= sc) return 0;
            double r = sinGrazing / sc;
            return 1 - r * r;
        }

        /// <summary>Share of the speed kept by a ricochet: 0.45 near the critical angle up to 0.85 at a pure graze, +-0.05 random.</summary>
        public static double RicochetSpeedRetain(double sinGrazing, double criticalDeg, double u)
        {
            double sc = DetMath.SinDeg(Math.Max(criticalDeg, 0.5));
            double r = Math.Min(1, sinGrazing / sc);
            return 0.45 + 0.4 * (1 - r) + (u - 0.5) * 0.1;
        }

        /// <summary>
        /// Reflected direction (unit) of a ricochet: the normal component is flipped and scaled by 0.3..0.9 (bullets leave flatter
        /// than they came, and never below 0.5 deg), plus up to +-2.5 deg of sideways scatter. dir and n are unit vectors, n against dir.
        /// </summary>
        public static void RicochetDir(double dx, double dy, double dz, double nx, double ny, double nz, double u1, double u2,
            out double ox, out double oy, out double oz)
        {
            double dn = dx * nx + dy * ny + dz * nz;          // < 0: the bullet moves into the surface
            if (dn > 0) { nx = -nx; ny = -ny; nz = -nz; dn = -dn; }
            double tx = dx - dn * nx, ty = dy - dn * ny, tz = dz - dn * nz;   // tangential part
            double tl = Math.Sqrt(tx * tx + ty * ty + tz * tz);
            if (tl < 1e-9) { ox = nx; oy = ny; oz = nz; return; }
            double k = 0.3 + 0.6 * u1;
            double nOut = Math.Max(-dn * k, 0.0087 * tl);   // sin(0.5 deg)
            // sideways: s = n x t (unit)
            double sx = ny * tz - nz * ty, sy = nz * tx - nx * tz, sz = nx * ty - ny * tx;
            double sl = Math.Sqrt(sx * sx + sy * sy + sz * sz);
            double side = (u2 - 0.5) * 0.087 * tl / (sl > 1e-9 ? sl : 1);
            ox = tx + nx * nOut + sx * side;
            oy = ty + ny * nOut + sy * side;
            oz = tz + nz * nOut + sz * side;
            double l = Math.Sqrt(ox * ox + oy * oy + oz * oz);
            ox /= l; oy /= l; oz /= l;
        }

        /// <summary>
        /// Small random deflection of a penetrating bullet: up to <paramref name="maxRad"/> (radians, small-angle) in a random direction
        /// around dir. Unit in, unit out.
        /// </summary>
        public static void Deflect(ref double dx, ref double dy, ref double dz, double maxRad, double u1, double u2)
        {
            // basis perpendicular to dir (sqrt only)
            double ax = Math.Abs(dy) < 0.9 ? 0 : 1, ay = Math.Abs(dy) < 0.9 ? 1 : 0;
            double px = dy * 0 - dz * ay, py = dz * ax - dx * 0, pz = dx * ay - dy * ax;   // dir x a
            double pl = Math.Sqrt(px * px + py * py + pz * pz);
            px /= pl; py /= pl; pz /= pl;
            double qx = dy * pz - dz * py, qy = dz * px - dx * pz, qz = dx * py - dy * px;   // dir x p
            double a = (u1 * 2 - 1) * maxRad, b = (u2 * 2 - 1) * maxRad;
            dx += px * a + qx * b; dy += py * a + qy * b; dz += pz * a + qz * b;
            double l = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            dx /= l; dy /= l; dz /= l;
        }
    }

    /// <summary>Deterministic trigonometry for the shared simulation (Math.Sin may differ in the last bit between platforms).</summary>
    public static class DetMath
    {
        public const double Deg2Rad = 0.017453292519943295;

        /// <summary>sin of an angle in degrees, |deg| up to 90 (Taylor series to x^11, error below 1e-8).</summary>
        public static double SinDeg(double deg)
        {
            double x = deg * Deg2Rad, x2 = x * x;
            return x * (1 - x2 / 6 * (1 - x2 / 20 * (1 - x2 / 42 * (1 - x2 / 72 * (1 - x2 / 110)))));
        }
    }
}
