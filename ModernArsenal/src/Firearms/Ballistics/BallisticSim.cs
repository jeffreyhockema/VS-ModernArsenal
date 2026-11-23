using System;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>Point-mass state of one projectile (world coordinates, m and m/s; Y is up). T = flight time (s), Dist = path length (m).</summary>
    public struct BulletState
    {
        public double X, Y, Z;
        public double Vx, Vy, Vz;
        public double T;
        public double Dist;

        public double Speed => Math.Sqrt(Vx * Vx + Vy * Vy + Vz * Vz);
    }

    /// <summary>Constant inputs of one projectile's flight.</summary>
    public sealed class FlightParams
    {
        /// <summary>rho * pi / (8 * 703.07 * BC): drag deceleration = K * Cd(M) * |v_air| * v_air.</summary>
        public double K;
        public DragModel Model = DragModel.G1;
        public double SpeedOfSound = 343.0;
        public double Gravity = BallisticSim.Gravity;
        /// <summary>Air motion (m/s, world axes). The drag acts on the velocity relative to the air: this IS the lag-time wind drift.</summary>
        public double WindX, WindY, WindZ;
        /// <summary>Projectile mass (kg) and diameter (m): energy, penetration.</summary>
        public double MassKg = 0.008;
        public double DiameterM = 0.009;

        public static FlightParams For(double bc, DragModel model, double massKg, double diameterM, double airDensity, double speedOfSound)
        {
            return new FlightParams
            {
                K = bc > 0 ? airDensity * DragTables.BcToSi / bc : 0,
                Model = model,
                SpeedOfSound = speedOfSound > 1 ? speedOfSound : 343.0,
                MassKg = massKg,
                DiameterM = diameterM,
            };
        }

        public static FlightParams For(BallisticLoad load, BallisticAtmosphere atm)
            => For(load.ProjectileBc, load.ProjectileDrag, load.ProjectileMassKg, load.ProjectileDiameterM, atm.AirDensity, atm.SpeedOfSound);

        public FlightParams WithWind(double wx, double wy, double wz)
        {
            var p = (FlightParams)MemberwiseClone();
            p.WindX = wx; p.WindY = wy; p.WindZ = wz;
            return p;
        }

        public double Energy(double speed) => 0.5 * MassKg * speed * speed;
    }

    /// <summary>
    /// The deterministic integrator shared by the server (authoritative) and every client (prediction / remote visuals).
    /// Fixed step <see cref="Step"/>, explicit midpoint (RK2) method; only + - * / and Math.Sqrt (IEEE exact), so the same inputs give
    /// bit-identical states on every machine, however the caller slices time (server ticks vs. client frames): callers always advance
    /// in whole steps counted from the launch.
    /// </summary>
    public static class BallisticSim
    {
        public const double Gravity = 9.81;
        /// <summary>Integration step, s (2 ms: 1.8 m at 900 m/s; error against a 0.1 ms reference is below 1 mm at 1000 m).</summary>
        public const double Step = 0.002;
        /// <summary>Steps per collision segment ("chord"): 8 x 2 ms = 16 ms, 14 m at 900 m/s. The chord's sagitta is under 1 mm.</summary>
        public const int ChordSteps = 8;
        public const double ChordTime = Step * ChordSteps;

        public static void Accel(FlightParams p, double vx, double vy, double vz, out double ax, out double ay, out double az)
        {
            double rx = vx - p.WindX, ry = vy - p.WindY, rz = vz - p.WindZ;
            double s = Math.Sqrt(rx * rx + ry * ry + rz * rz);
            double f = p.K * DragTables.Cd(p.Model, s / p.SpeedOfSound) * s;
            ax = -f * rx;
            ay = -f * ry - p.Gravity;
            az = -f * rz;
        }

        /// <summary>One fixed step (midpoint method).</summary>
        public static void StepOnce(ref BulletState s, FlightParams p) => StepWith(ref s, p, Step);

        /// <summary>One step of an arbitrary size (convergence tests only; the game always uses <see cref="Step"/>).</summary>
        public static void StepWith(ref BulletState s, FlightParams p, double h)
        {
            double h2 = h * 0.5;
            Accel(p, s.Vx, s.Vy, s.Vz, out double ax, out double ay, out double az);
            double mx = s.Vx + ax * h2, my = s.Vy + ay * h2, mz = s.Vz + az * h2;
            Accel(p, mx, my, mz, out double bx, out double by, out double bz);
            double dx = mx * h, dy = my * h, dz = mz * h;
            s.X += dx; s.Y += dy; s.Z += dz;
            s.Vx += bx * h; s.Vy += by * h; s.Vz += bz * h;
            s.T += h;
            s.Dist += Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// Free flight (no collisions) until <paramref name="maxT"/> or the horizontal distance from the start reaches
        /// <paramref name="maxRange"/>; <paramref name="sample"/> is called after every step (return false to stop).
        /// </summary>
        public static BulletState Fly(BulletState s, FlightParams p, double maxT, System.Func<BulletState, bool> sample = null)
        {
            int n = (int)Math.Ceiling(maxT / Step);
            for (int i = 0; i < n; i++)
            {
                StepOnce(ref s, p);
                if (sample != null && !sample(s)) break;
            }
            return s;
        }
    }

    /// <summary>Deterministic random numbers (SplitMix64) for penetration, deflection and ricochets: same seed on server and client.</summary>
    public static class BallisticRng
    {
        public static ulong Mix(ulong z)
        {
            z += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>Uniform [0, 1) for (seed, pellet, event, channel).</summary>
        public static double Next(int seed, int pellet, int evt, int channel)
        {
            ulong h = Mix((ulong)(uint)seed ^ ((ulong)(uint)pellet << 32));
            h = Mix(h ^ ((ulong)(uint)evt * 0x100000001B3UL) ^ ((ulong)(uint)channel << 48));
            return (h >> 11) * (1.0 / 9007199254740992.0);
        }

        /// <summary>The shot seed both sides derive from the shooter and the client's fire sequence number.</summary>
        public static int ShotSeed(long shooterEntityId, int seq)
            => (int)(Mix((ulong)shooterEntityId * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)seq) & 0x7FFFFFFF);

        /// <summary>v06r-security (BAL-7): the shot seed from the gun's server-drawn salt and its server-counted shot index
        /// (<see cref="Shared.ShotSeq"/>); the client can no longer choose it through its Seq.</summary>
        public static int ShotSeed(long shooterEntityId, int salt, int shotIndex)
            => (int)(Mix(Mix((ulong)shooterEntityId * 0x9E3779B97F4A7C15UL ^ ((ulong)(uint)salt << 32)) ^ (ulong)(uint)shotIndex) & 0x7FFFFFFF);
    }
}
