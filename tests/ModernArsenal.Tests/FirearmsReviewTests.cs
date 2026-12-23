using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;
using Xunit;

namespace ModernArsenal.Tests
{
    /// <summary>review-2026-12: the firearms fixes of the full code review.</summary>
    public class FirearmsReviewTests
    {
        // ------------------------------------------------------------------ VsFlightWorld.IsLoaded: dimension-aware heights

        [Fact]
        public void HeightsInTheAltWorldAreLocal()
        {
            const int maxY = 256;
            double y = 2 * BlockPos.DimensionBoundary + 100;   // dimension 2 (the Timeswitch alt world), local y 100
            Assert.Equal(VsFlightWorld.YBand.Chunk, VsFlightWorld.ClassifyY(y, maxY, out int dim, out int ly));
            Assert.Equal(2, dim);
            Assert.Equal(100, ly);
            // before the fix this was "out of the world" (y > maxY + 64), so every realistic bullet died after its first chord
        }

        [Fact]
        public void HeightBandsPerDimension()
        {
            const int maxY = 256;
            Assert.Equal(VsFlightWorld.YBand.Chunk, VsFlightWorld.ClassifyY(100.5, maxY, out int d0, out int l0));
            Assert.Equal(0, d0);
            Assert.Equal(100, l0);
            Assert.Equal(VsFlightWorld.YBand.Outside, VsFlightWorld.ClassifyY(-0.5, maxY, out _, out _));                   // below the floor
            Assert.Equal(VsFlightWorld.YBand.Sky, VsFlightWorld.ClassifyY(maxY + 10, maxY, out _, out _));                 // just above the build limit
            Assert.Equal(VsFlightWorld.YBand.Outside, VsFlightWorld.ClassifyY(maxY + 65, maxY, out _, out _));             // far above it
            double alt = 2 * BlockPos.DimensionBoundary;
            Assert.Equal(VsFlightWorld.YBand.Sky, VsFlightWorld.ClassifyY(alt + maxY + 10, maxY, out int d2, out _));
            Assert.Equal(2, d2);
            Assert.Equal(VsFlightWorld.YBand.Outside, VsFlightWorld.ClassifyY(alt + maxY + 65, maxY, out _, out _));
            Assert.Equal(VsFlightWorld.YBand.Chunk, VsFlightWorld.ClassifyY(alt + 0.25, maxY, out _, out int l2));           // the alt world's floor
            Assert.Equal(0, l2);
        }

        // ------------------------------------------------------------------ SafeRun.Warn: the first occurrence logs the stack trace

        private sealed class ListLogger : LoggerBase
        {
            public readonly List<string> Lines = new List<string>();
            protected override void LogImpl(EnumLogType logType, string format, params object[] args) => Lines.Add(string.Format(format, args));
        }

        [Fact]
        public void WarnLogsTheWholeExceptionOnce()
        {
            string key = "review-test:" + Guid.NewGuid();
            var log = new ListLogger();
            Exception ex;
            try { throw new InvalidOperationException("boom"); } catch (Exception e) { ex = e; }
            SafeRun.Warn(log, key, "Thing failed", ex);
            SafeRun.Warn(log, key, "Thing failed", ex);   // throttled: not logged within LogIntervalMs
            Assert.Single(log.Lines);
            Assert.Contains("InvalidOperationException", log.Lines[0]);
            Assert.Contains("boom", log.Lines[0]);
            Assert.Contains(nameof(WarnLogsTheWholeExceptionOnce), log.Lines[0]);   // the stack trace
        }
    }
}
