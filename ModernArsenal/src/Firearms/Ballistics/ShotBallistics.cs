using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// Everything a simulated shot needs that both sides derive the same way: the load of the loaded ammo, the gun's muzzle velocity
    /// (barrel length, suppressor), the flight constants and the damage reference energy. <see cref="For"/> returns null when
    /// realistic ballistics are off or the load has no data (the shot then falls back to hitscan).
    /// </summary>
    public sealed class ShotBallistics
    {
        public BallisticLoad Load;
        public double V0;
        public FlightParams Params;
        /// <summary>E_ref of the damage formula (J per projectile of the gun's standard load).</summary>
        public double RefEnergy;
        /// <summary>Muzzle energy of one projectile of this load from this gun (J).</summary>
        public double MuzzleEnergy;
        /// <summary>Projectiles per shot: the load's pellets for shot (00 buck 9, #4 buck 27), else 1.</summary>
        public int Pellets = 1;
        /// <summary>Damage of one projectile at the muzzle as a multiple of the stats' base damage (Shared.Ballistics.MuzzleDamageScale x the construction multiplier).</summary>
        public double DamageScale = 1;
        public bool Tracer => Load.Tracer;
        public string TracerColor => Load.TracerColor;
        public bool Subsonic => Shared.Ballistics.IsSubsonic(V0);

        public static ShotBallistics For(FirearmProps props, FirearmStats stats)
        {
            if (props == null || stats == null || props.HasProjectile || !ArsenalConfig.Current.RealisticBallistics) return null;
            BallisticLoad load = Shared.Ballistics.GetLoad(props.Caliber, stats.Ammo?.LoadType ?? stats.Ammo?.Type) ?? Shared.Ballistics.StandardLoad(props.Caliber);
            return ForLoad(props, load, stats.Suppressed);
        }

        public static ShotBallistics ForLoad(FirearmProps props, BallisticLoad load, bool suppressed)
        {
            if (load == null || !load.Valid) return null;
            double v0 = Shared.Ballistics.MuzzleVelocity(props, load, suppressed);
            return new ShotBallistics
            {
                Load = load,
                V0 = (float)v0,   // the packets carry a float: every side uses the same rounded value
                Params = Shared.Ballistics.Params(load),
                RefEnergy = Shared.Ballistics.ReferenceEnergy(props, load),
                MuzzleEnergy = load.Energy((float)v0),
                Pellets = load.IsShot ? load.Pellets : 1,
                DamageScale = Shared.Ballistics.MuzzleDamageScale(props, load, (float)v0) * Shared.Ballistics.ConstructionMult(load.Construction),
            };
        }

        /// <summary>
        /// Damage of one projectile arriving with <paramref name="impactJ"/>: the stats' damage WITHOUT the ammo type's damageMult (energy
        /// and construction replace it in this mode) x <see cref="DamageScale"/> x (E_impact / E_muzzle)^k.
        /// </summary>
        public float Damage(FirearmStats stats, double impactJ)
        {
            float mult = stats.Ammo?.DamageMult ?? 1f;
            double baseDmg = mult > 1e-4f ? stats.Damage / mult : stats.Damage;
            return (float)(baseDmg * DamageScale * Shared.Ballistics.Retained(impactJ, MuzzleEnergy));
        }

        /// <summary>
        /// v06g-loads: wound factor 0..1 of ONE representative pellet (birdshot) that hit a body <paramref name="thicknessM"/> thick with <paramref name="impactJ"/>:
        /// the energy it brings over the energy needed to cross the body (<see cref="Terminal.Cost"/> x <see cref="Terminal.ShotFleshScale"/>), so a pellet that
        /// cannot get through a deer does a fraction of the damage of the same energy in a hare. Other loads: 1 (their energy share is already the damage).
        /// </summary>
        public double WoundFactor(double impactJ, double thicknessM)
        {
            if (Load == null || !Load.IsRepresentative) return 1;
            double cost = Terminal.Cost(BallisticMaterial.Flesh, thicknessM, Load.ProjectileDiameterM, Load.Penetration) * Terminal.ShotFleshScale;
            if (!(cost > 0)) return 1;
            double f = impactJ / cost;
            return f >= 1 ? 1 : f;
        }

        /// <summary>A direction as it travels in the packets (float xyz), normalised: the value every side simulates.</summary>
        public static Vec3d WireDir(float x, float y, float z) => AimMath.Normalized(new Vec3d(x, y, z));

        public Flight CreateFlight(int seed, long shooterId, Vec3d origin, IList<Vec3d> dirs, double windX, double windZ, bool canOverPenetrate)
        {
            FlightParams p = windX != 0 || windZ != 0 ? Params.WithWind(windX, 0, windZ) : Params;
            Flight f = Flight.Create(p, seed, shooterId, origin, dirs, V0);
            f.Construction = Load.Construction;
            f.Hardness = Load.Penetration;
            if (Load.IsRepresentative) f.MinEnergyJ = Math.Max(Flight.MinEnergy, Flight.RepresentativePelletMinEnergy);   // v06r-gorebal: birdshot pellets stop at ~80 m
            f.CanOverPenetrate = canOverPenetrate;
            return f;
        }
    }

    /// <summary>
    /// The gentle world wind for bullets: the VS wind at the shooter (IBlockAccessor.GetWindSpeedAt, the same wind that bends grass and
    /// moves clouds, slowly varying with the weather) mapped to 0..6 m/s horizontally. Constant over one shot. Off with BallisticWind false.
    /// </summary>
    public static class BallisticWind
    {
        public const double MaxMs = 6.0;
        /// <summary>m/s per unit of VS wind speed (VS wind is about 0..1, more in storms).</summary>
        public const double Scale = 6.0;

        public static void Sample(IWorldAccessor world, Vec3d pos, out double wx, out double wz)
        {
            wx = wz = 0;
            if (world == null || pos == null || !ArsenalConfig.Current.BallisticWind) return;
            Vec3d w;
            try { w = world.BlockAccessor.GetWindSpeedAt(pos); }
            catch (Exception) { return; }
            if (w == null) return;
            Map(w.X, w.Z, out wx, out wz);
        }

        /// <summary>VS wind vector (horizontal part) to m/s, capped at <see cref="MaxMs"/>.</summary>
        public static void Map(double vsX, double vsZ, out double wx, out double wz)
        {
            wx = vsX * Scale; wz = vsZ * Scale;
            if (double.IsNaN(wx) || double.IsNaN(wz)) { wx = wz = 0; return; }
            double s = Math.Sqrt(wx * wx + wz * wz);
            if (s > MaxMs) { wx *= MaxMs / s; wz *= MaxMs / s; }
            // packets carry floats: round here so the shooter's prediction and the server use the same value
            wx = (float)wx; wz = (float)wz;
        }
    }
}
