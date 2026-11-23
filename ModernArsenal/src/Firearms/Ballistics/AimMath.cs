using System;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// Direction math shared by client (spread sampling) and server (spread clamping).
    /// VS pitch convention: level = PI, smaller = looking up. View vector = (-cos p * sin y, sin p, -cos p * cos y).
    /// </summary>
    public static class AimMath
    {
        public static Vec3d Forward(double pitch, double yaw)
        {
            double cp = Math.Cos(pitch), sp = Math.Sin(pitch), cy = Math.Cos(yaw), sy = Math.Sin(yaw);
            return new Vec3d(-cp * sy, sp, -cp * cy);
        }

        /// <summary>Screen-right vector for a yaw (horizontal; valid for the clamped VS pitch range).</summary>
        public static Vec3d Right(double yaw) => new Vec3d(-Math.Cos(yaw), 0, Math.Sin(yaw));

        public static Vec3d Cross(Vec3d a, Vec3d b) =>
            new Vec3d(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        public static double Dot(Vec3d a, Vec3d b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static Vec3d Normalized(Vec3d v)
        {
            double len = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
            return len < 1e-9 ? new Vec3d(0, 0, 1) : new Vec3d(v.X / len, v.Y / len, v.Z / len);
        }

        /// <summary>Builds an orthonormal (right, up) pair around <paramref name="forward"/>.</summary>
        public static void Basis(Vec3d forward, out Vec3d right, out Vec3d up)
        {
            Vec3d worldUp = Math.Abs(forward.Y) > 0.99 ? new Vec3d(1, 0, 0) : new Vec3d(0, 1, 0);
            right = Normalized(Cross(forward, worldUp));
            up = Normalized(Cross(right, forward));
        }

        /// <summary>Uniform random direction inside a cone of half-angle <paramref name="halfAngleDeg"/> around forward.</summary>
        public static Vec3d SampleCone(Vec3d forward, double halfAngleDeg, Random rand, double radialExp = 0.5)
        {
            if (halfAngleDeg <= 1e-4) return forward.Clone();
            Basis(forward, out Vec3d right, out Vec3d up);
            // sqrt for an even disc distribution (CoD-like: shots spread over the whole cone, not clumped at the centre)
            double a = halfAngleDeg * GameMath.DEG2RAD * (radialExp == 0.5 ? Math.Sqrt(rand.NextDouble()) : Math.Pow(rand.NextDouble(), radialExp));
            double t = rand.NextDouble() * Math.PI * 2;
            double sa = Math.Sin(a), ca = Math.Cos(a);
            double ct = Math.Cos(t), st = Math.Sin(t);
            return Normalized(new Vec3d(
                forward.X * ca + (right.X * ct + up.X * st) * sa,
                forward.Y * ca + (right.Y * ct + up.Y * st) * sa,
                forward.Z * ca + (right.Z * ct + up.Z * st) * sa));
        }

        /// <summary>v06r-security (SRV-2): <see cref="SampleCone"/> with the two uniform numbers given (deterministic: seeded shotgun patterns).</summary>
        public static Vec3d ConeDir(Vec3d forward, double halfAngleDeg, double u1, double u2, double radialExp)
        {
            if (halfAngleDeg <= 1e-4) return forward.Clone();
            Basis(forward, out Vec3d right, out Vec3d up);
            double a = halfAngleDeg * GameMath.DEG2RAD * (radialExp == 0.5 ? Math.Sqrt(u1) : Math.Pow(u1, radialExp));
            double t = u2 * Math.PI * 2;
            double sa = Math.Sin(a), ca = Math.Cos(a);
            double ct = Math.Cos(t), st = Math.Sin(t);
            return Normalized(new Vec3d(
                forward.X * ca + (right.X * ct + up.X * st) * sa,
                forward.Y * ca + (right.Y * ct + up.Y * st) * sa,
                forward.Z * ca + (right.Z * ct + up.Z * st) * sa));
        }

        public static double AngleDeg(Vec3d a, Vec3d b)
        {
            double d = GameMath.Clamp(Dot(Normalized(a), Normalized(b)), -1, 1);
            return Math.Acos(d) * GameMath.RAD2DEG;
        }

        /// <summary>Pulls <paramref name="dir"/> back onto the cone of <paramref name="maxDeg"/> around <paramref name="axis"/> if outside.</summary>
        public static Vec3d ClampToCone(Vec3d dir, Vec3d axis, double maxDeg)
        {
            dir = Normalized(dir);
            axis = Normalized(axis);
            double ang = AngleDeg(dir, axis);
            if (ang <= maxDeg || ang < 1e-6) return dir;
            // Slerp from axis towards dir by maxDeg/ang
            double t = maxDeg / ang;
            double omega = ang * GameMath.DEG2RAD;
            double so = Math.Sin(omega);
            if (so < 1e-6) return axis;
            double wa = Math.Sin((1 - t) * omega) / so, wb = Math.Sin(t * omega) / so;
            return Normalized(new Vec3d(axis.X * wa + dir.X * wb, axis.Y * wa + dir.Y * wb, axis.Z * wa + dir.Z * wb));
        }

        public static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }
}
