using System.Collections.Generic;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>v0.500: case wear of the rounds in a gun per round, not one tier for the whole magazine.</summary>
    public class LoadedRoundsTests
    {
        [Fact]
        public void OneTiredRoundDoesNotMarkTheMagazine()
        {
            var runs = LoadedRounds.Read(null, 0, 0);
            LoadedRounds.Append(runs, 0, 29);
            LoadedRounds.Append(runs, 3, 1);
            Assert.Equal(new[] { 29, 0, 0, 1 }, LoadedRounds.PerTier(runs));
            // first in, first fired: 29 factory cases, then the tired one
            for (int i = 0; i < 29; i++) Assert.Equal(0, LoadedRounds.TakeFront(runs));
            Assert.Equal(3, LoadedRounds.TakeFront(runs));
            Assert.Empty(runs);
        }

        [Fact]
        public void RunsRoundTripThroughTheAttributeAndFactoryOnlyIsAbsent()
        {
            var runs = new List<(int tier, int count)>();
            LoadedRounds.Append(runs, 0, 10);
            Assert.Null(LoadedRounds.Write(runs));   // all factory: the attribute is removed, guns stay clean
            LoadedRounds.Append(runs, 2, 5);
            LoadedRounds.Append(runs, 2, 3);          // merged
            LoadedRounds.Append(runs, 1, 2);
            int[] flat = LoadedRounds.Write(runs);
            Assert.Equal(new[] { 0, 10, 2, 8, 1, 2 }, flat);
            Assert.Equal(runs, LoadedRounds.Read(flat, 0, 20));
        }

        [Fact]
        public void TheAmmoCountIsTheTruth()
        {
            int[] flat = { 1, 5, 2, 5 };
            // two rounds fired by a path that does not track tiers: dropped from the front
            Assert.Equal(new List<(int, int)> { (1, 3), (2, 5) }, LoadedRounds.Read(flat, 0, 8));
            // rounds added without tiers (creative, test kit): factory rounds at the back
            Assert.Equal(new List<(int, int)> { (1, 5), (2, 5), (0, 2) }, LoadedRounds.Read(flat, 0, 12));
            Assert.Empty(LoadedRounds.Read(flat, 0, 0));
        }

        [Fact]
        public void LegacyGunsKeepTheirSingleTier()
        {
            Assert.Equal(new List<(int, int)> { (2, 30) }, LoadedRounds.Read(null, 2, 30));
            Assert.Equal(new List<(int, int)> { (0, 30) }, LoadedRounds.Read(null, 0, 30));
        }

        [Fact]
        public void SurplusComesFromTheBackPerTier()
        {
            var runs = new List<(int tier, int count)> { (0, 20), (1, 6), (3, 4) };
            List<(int tier, int count)> surplus = LoadedRounds.TakeBack(runs, 7);   // 30-round mag replaced by a 23-round one
            Assert.Equal(new[] { 0, 3, 0, 4 }, LoadedRounds.PerTier(surplus));
            Assert.Equal(new List<(int, int)> { (0, 20), (1, 3) }, runs);
            Assert.Equal(23, LoadedRounds.Count(runs));
        }
    }
}
