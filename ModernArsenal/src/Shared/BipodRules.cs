using System;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v052-heavy: bipod geometry of one gun (JSON <c>attributes.firearm.bipod</c>, metres, measured on the shape by
    /// tools/datagen/gen-v052-heavy.js): <see cref="Fwd"/> from the shooter's eye to the leg hinge along the bore, <see cref="Drop"/>
    /// from the sight line down to the hinge, <see cref="Leg"/> from the hinge to the tip of a foot.
    /// </summary>
    public sealed class BipodSpec
    {
        public float Fwd, Drop, Leg;
        /// <summary>The legs for the third-person model (shape element names, hinge pivot in shape units, deployed fold / splay in degrees).</summary>
        public BipodLeg[] Legs = Array.Empty<BipodLeg>();
        public bool Valid => Fwd > 0.05f && Leg > 0.05f && !float.IsNaN(Drop);
    }

    /// <summary>v052-heavy: one bipod leg of the third-person model (the first-person one uses viewmodel.json bipodParts, same numbers).</summary>
    public sealed class BipodLeg
    {
        public string[] Elems = Array.Empty<string>();
        public float[] Pivot = new float[3];
        public float Fold, Splay;
    }

    /// <summary>Where the bipod rests (0 = folded). Stored as an int in the player's watched attribute <see cref="BipodRules.AttrKey"/>.</summary>
    public enum BipodRest { None = 0, Ledge = 1, Ground = 2 }

    /// <summary>The world as the bipod rules see it (the game: Firearms/BipodProbe.cs; tests: a table of columns).</summary>
    public interface IBipodProbe
    {
        /// <summary>
        /// Highest solid top at or below <paramref name="yTop"/> in the column of the square (x, z) +- <paramref name="half"/>, searched
        /// down to <paramref name="yTop"/> - <paramref name="depth"/>. NaN when there is none. <paramref name="blocked"/> is true when a
        /// solid box spans <paramref name="yTop"/> itself (the hinge would be inside a block).
        /// </summary>
        double HighestTop(double x, double z, double yTop, double depth, double half, out bool blocked);

        /// <summary>True when the straight line from a to b passes through no solid block.</summary>
        bool Clear(double ax, double ay, double az, double bx, double by, double bz);
    }

    /// <summary>
    /// v052-heavy: when a machine gun's bipod can stand (server-authoritative; the client runs the same rules only to predict the legs).
    /// The hinge is <see cref="BipodSpec.Fwd"/> ahead of the eye along the bore and <see cref="BipodSpec.Drop"/> under the sight line,
    /// both turned with the look pitch; the legs hang vertically from it. The bipod deploys when a solid top lies under the hinge,
    /// within reach of the legs: no lower than the hinge minus the full leg (plus a little play: the legs splay and the gun tilts), and
    /// no higher than the hinge minus the shortest useful leg (the yoke must clear it). Two rules, one per stance:
    /// <list type="bullet">
    /// <item><b>Ledge</b> (standing): eye 1.7 m, so the top must be about chest high (1.25 to 1.55 m for the three guns: a block and a
    /// slab, a wall top with the floor one step lower; a wooden fence only reaches the hinge when you stand pressed against it). A plain one-block wall is too low standing: crouch behind it.</item>
    /// <item><b>Ground</b> (sneaking, eye 0.8 x 1.7 = 1.36 m): a one-block rise in front of you, the top of a wall, a hill crest; the
    /// gun may point further down (prone-like positions) and the legs may splay a little more.</item>
    /// </list>
    /// Both need: ADS, standing still on the ground, the look pitch inside the rule's window, the hinge in free air with a clear line
    /// from the eye to it. A deployed bipod is kept with a little hysteresis (<see cref="KeepSlack"/>) so it does not flicker at an edge.
    /// </summary>
    public static class BipodRules
    {
        public const string AttrKey = "ma:bipod";

        /// <summary>Shortest useful leg below the hinge (legs nearly folded, the yoke just clears the surface), per rule.</summary>
        public const double LedgeLegMin = 0.04, GroundLegMin = 0.04;
        /// <summary>Extra reach beyond the measured leg: splayed / angled legs and a gun tilted on its legs.</summary>
        public const double LedgeLegPlay = 0.08, GroundLegPlay = 0.12;
        /// <summary>Look pitch window, degrees (positive = up).</summary>
        public const double LedgePitchMin = -25, LedgePitchMax = 25, GroundPitchMin = -35, GroundPitchMax = 25;
        /// <summary>Extra tolerance (m) while the bipod already stands.</summary>
        public const double KeepSlack = 0.05;
        /// <summary>How far ahead of the hinge the feet may stand (the legs lean a little forward): a second sample there.</summary>
        public const double FootAhead = 0.08;
        /// <summary>Half width of the foot footprint (m).</summary>
        public const double FootHalf = 0.06;
        /// <summary>The support must be at least this high above the shooter's feet (never "the floor you stand on").</summary>
        public const double MinAboveFeet = 0.3;

        /// <summary>Multipliers while deployed (defaults of the server options).</summary>
        public const float DefaultRecoilMult = 0.4f, DefaultSwayMult = 0.3f, DefaultSpreadMult = 0.7f;

        /// <summary>
        /// Look elevation in radians (0 = level, positive = up) from a VS entity pitch (<c>Pos.Pitch</c>: level = PI, smaller = looking up;
        /// view vector (-cos p sin y, sin p, -cos p cos y), Firearms/Ballistics/AimMath.Forward).
        /// </summary>
        public static double Elevation(double vsPitch)
        {
            double up = Math.PI - vsPitch;
            up = Math.IEEERemainder(up, 2 * Math.PI);
            return up;
        }

        /// <summary>World position of the hinge for an eye at (ex, ey, ez) looking along the VS yaw / pitch (<c>Pos.Yaw</c> / <c>Pos.Pitch</c>).</summary>
        public static void Hinge(BipodSpec s, double ex, double ey, double ez, double yaw, double pitch, out double hx, out double hy, out double hz)
        {
            // VS: forward = (cos(up) sin(yaw), sin(up), cos(up) cos(yaw)) with up = PI - Pos.Pitch (AimMath.Forward; yaw PI looks to -z)
            double up = Elevation(pitch);
            double cp = Math.Cos(up), sp = Math.Sin(up);
            double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
            // along the bore: fwd * (cp, sp); "down" of the gun frame: (sp * horizontal, -cp)
            double along = s.Fwd * cp + s.Drop * sp;
            hx = ex + fx * along;
            hz = ez + fz * along;
            hy = ey + s.Fwd * sp - s.Drop * cp;
        }

        /// <summary>
        /// The rule that holds the bipod, or None. <paramref name="sneaking"/> picks the rule (Ground when sneaking, Ledge standing).
        /// <paramref name="feetY"/> = the shooter's feet. <paramref name="keep"/> = the bipod already stands (hysteresis).
        /// </summary>
        public static BipodRest Evaluate(BipodSpec s, IBipodProbe probe, double ex, double ey, double ez, double feetY, double yaw, double pitch, bool sneaking, bool keep)
        {
            if (s == null || !s.Valid || probe == null) return BipodRest.None;
            if (double.IsNaN(ex + ey + ez + yaw + pitch)) return BipodRest.None;
            BipodRest rule = sneaking ? BipodRest.Ground : BipodRest.Ledge;
            double pitchDeg = Elevation(pitch) * 180.0 / Math.PI;
            double slackDeg = keep ? 3 : 0;
            double pMin = (rule == BipodRest.Ground ? GroundPitchMin : LedgePitchMin) - slackDeg;
            double pMax = (rule == BipodRest.Ground ? GroundPitchMax : LedgePitchMax) + slackDeg;
            if (pitchDeg < pMin || pitchDeg > pMax) return BipodRest.None;

            Hinge(s, ex, ey, ez, yaw, pitch, out double hx, out double hy, out double hz);
            if (!probe.Clear(ex, ey, ez, hx, hy, hz)) return BipodRest.None;   // aiming into a wall: the gun would be inside it

            double slack = keep ? KeepSlack : 0;
            double legMin = (rule == BipodRest.Ground ? GroundLegMin : LedgeLegMin) - slack;
            double legMax = s.Leg + (rule == BipodRest.Ground ? GroundLegPlay : LedgeLegPlay) + slack;
            double lo = Math.Max(hy - legMax, feetY + MinAboveFeet), hi = hy - legMin;
            if (hi < lo) return BipodRest.None;

            double ahx = Math.Sin(yaw) * FootAhead, ahz = Math.Cos(yaw) * FootAhead;
            for (int i = 0; i < 2; i++)
            {
                double x = hx + ahx * i, z = hz + ahz * i;
                double top = probe.HighestTop(x, z, hy, legMax + 0.05, FootHalf, out bool blocked);
                if (blocked) return BipodRest.None;   // the hinge itself would sit in a block
                if (!double.IsNaN(top) && top >= lo && top <= hi) return rule;
            }
            return BipodRest.None;
        }

        /// <summary>Multiplier that applies with deploy weight <paramref name="w"/> (0 = folded, 1 = deployed).</summary>
        public static float Blend(float mult, float w)
        {
            if (float.IsNaN(mult)) mult = 1f;
            w = w < 0f ? 0f : w > 1f ? 1f : w;
            return 1f + (mult - 1f) * w;
        }

        /// <summary>v052-fixes: the bipod REPLACES the crouch bonus while it is deployed (they used to multiply on the ground: spread 0.49, sway 0.21, but 0.7 / 0.3 on a ledge). <paramref name="bipodBlend"/> = <see cref="Blend"/> (1 when folded, so the crouch factor stays); the better of the two wins.</summary>
        public static float Steady(float crouchFactor, float bipodBlend) => bipodBlend < crouchFactor ? bipodBlend : crouchFactor;

        /// <summary>Deploy weight after <paramref name="dt"/> seconds (unfolds in 0.28 s, folds in 0.2 s).</summary>
        public static float StepWeight(float w, bool deployed, float dt)
        {
            if (float.IsNaN(w)) w = 0f;
            w += deployed ? dt / 0.28f : -dt / 0.2f;
            return w < 0f ? 0f : w > 1f ? 1f : w;
        }

        /// <summary>Eased leg angle weight (smooth start, a small settle at the end).</summary>
        public static float Ease(float w)
        {
            w = w < 0f ? 0f : w > 1f ? 1f : w;
            return w * w * (3f - 2f * w);
        }
    }
}
