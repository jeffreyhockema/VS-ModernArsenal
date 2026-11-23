using System;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v06g-loads: representative-pellet birdshot (24 simulated pellets for 394 real ones), soft-point constructions and the new ammo order.</summary>
    public class BirdshotV06gTests
    {
        private static BallisticLoad Bird => BTest.Table.Get("ammo-12ga-bird");

        [Fact]
        public void BirdLoadIsRepresentative()
        {
            Assert.NotNull(Bird);
            Assert.True(Bird.IsShot);
            Assert.True(Bird.IsRepresentative);
            Assert.Equal(24, Bird.Pellets);
            Assert.Equal(394, Bird.RealPellets);
            Assert.InRange(Bird.RepK, 16.3, 16.5);
            Assert.InRange(Bird.PelletGr, 20.4, 20.6);
        }

        [Fact]
        public void RepresentativePelletKeepsTheRealSectionalDensity()
        {
            double sdRep = (Bird.PelletGr / 7000) / Math.Pow(Bird.PelletDiameterMm / 25.4, 2);
            double sdReal = (Bird.PelletGr / Bird.RepK / 7000) / Math.Pow(Bird.RealPelletDiameterMm / 25.4, 2);
            Assert.InRange(sdRep / sdReal, 0.99, 1.01);
            Assert.InRange(Bird.PelletBc, 0.0102, 0.0112);   // 0.0107: sectional density / 1.85
        }

        [Fact]
        public void PelletKeepsItsSpeedLikeARealOne()
        {
            // one real #7.5 pellet at 1200 fps: published 614 fps and 0.163 s at 45 yd (shot ballistics reference), the solver gives 606 fps, 0.169 s
            var rows = Ballistics.Simulate(Bird, 1200 * BTest.Fps, new[] { 45 * BTest.Yd }, 0, 0);
            Assert.Single(rows);
            Assert.InRange(rows[0].Velocity / BTest.Fps, 614 * 0.97, 614 * 1.03);
        }

        [Fact]
        public void ShellDamageIsBelowAFullBuckshotShell()
        {
            FirearmProps gun = BTest.Gun("r870");
            double v0 = Ballistics.MuzzleVelocity(gun, Bird, false);
            double scale = Ballistics.MuzzleDamageScale(gun, Bird, v0) * Ballistics.ConstructionMult(Bird.Construction);
            double shell = 3.5 * scale * Bird.Pellets;   // every pellet at the muzzle, no wound factor
            Assert.InRange(shell, 18, 28);                // 00 buck: 8 x 3.5 = 28
        }

        [Fact]
        public void HareDiesAndDeerOnlyScratchedAt20m()
        {
            FirearmProps gun = BTest.Gun("r870");
            ShotBallistics sb = ShotBallistics.ForLoad(gun, Bird, false);
            var rows = Ballistics.Simulate(Bird, sb.V0, new[] { 20.0 }, 0, 0);
            double e = rows[0].Energy;
            double perPellet = 3.5 * sb.DamageScale * Ballistics.Retained(e, sb.MuzzleEnergy);
            // v06g-gunpack: body depths from the REAL vanilla hitboxes: Terminal.BodyDepth(box x, box z) = 0.6 x width; hare hitboxSize 0.75 -> 0.45 m (3 HP), deer default 0.9 -> 0.54 m (21 HP), whitetail 1.1 -> 0.66 m
            double hare = perPellet * sb.WoundFactor(e, Terminal.BodyDepth(0.75, 0.75)) * 24, deer = perPellet * sb.WoundFactor(e, Terminal.BodyDepth(0.9, 0.9)) * 24;   // all 24 pellets hit
            double whitetail = perPellet * sb.WoundFactor(e, Terminal.BodyDepth(1.1, 1.1)) * 24;
            Assert.True(hare > 3 * 1.5, "all pellets on a hare (3 HP, R870 470 mm barrel): dead with margin for a few missed pellets: " + hare);
            Assert.InRange(deer / 21.0, 0.10, 0.25);       // 21 HP deer: under a quarter of its health even with every pellet
            Assert.True(whitetail < deer);
        }

        [Fact]
        public void WoundFactorIsOneForBuckAndSlug()
        {
            FirearmProps gun = BTest.Gun("r870");
            Assert.Equal(1.0, ShotBallistics.ForLoad(gun, BTest.Table.Get("ammo-12ga"), false).WoundFactor(100, 0.3));
            Assert.Equal(1.0, ShotBallistics.ForLoad(gun, BTest.Table.Get("ammo-12ga-slug"), false).WoundFactor(100, 0.3));
        }

        [Fact]
        public void SoftPointConstructionIsBetweenFmjAndHollowPoint()
        {
            Assert.True(Ballistics.ConstructionMult("sp") > Ballistics.ConstructionMult("fmj"));
            Assert.True(Ballistics.ConstructionMult("sp") < Ballistics.ConstructionMult("hp"));
            Assert.True(Terminal.CriticalAngleDeg(BallisticMaterial.Stone, "sp") < Terminal.CriticalAngleDeg(BallisticMaterial.Stone, "fmj"));
        }

        [Fact]
        public void NewAmmoTypesAreInTheCanonicalOrder()
        {
            foreach (string t in new[] { "38spl", "bird", "tip" }) Assert.Equal(t, AmmoTypes.Normalize(t));
            Assert.True(AmmoTypes.OrderIndex("38spl") > AmmoTypes.OrderIndex("brass"));
        }
    }
}
