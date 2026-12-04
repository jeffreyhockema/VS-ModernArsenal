using System;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v052-gapfix: the view comes off a full-screen scope while a bolt (or lever, pump) is worked, so the first-person cycle is not
    /// hidden under the overlay. Pure timing: the client only caps the ADS blend (<see cref="OffScopeAds"/>) between the shot and
    /// <see cref="ReturnLeadMs"/> before the cycle ends; the gun cannot fire during the cycle anyway (the client holds the trigger until
    /// cycleUntilMs and the server enforces an interval of at least CycleTime), so nothing about the gameplay changes.
    /// </summary>
    public static class ScopeCycle
    {
        /// <summary>ADS blend (0 hip, 1 aimed) held during the cycle: the gun stays near the shoulder, the overlay (fully gone below 0.45) and most of the zoom are off.</summary>
        public const float OffScopeAds = 0.15f;
        /// <summary>The ADS blend moves this much faster than the gun's own ADS time while coming off and going back (the overlay fades out in about 0.1 s).</summary>
        public const float SpeedUp = 1f / 0.6f;
        /// <summary>A cycle shorter than this (after the return lead) does not come off the scope: the off-scope part would be a blink.</summary>
        public const float MinOffSeconds = 0.2f;

        /// <summary>Effective ADS time (seconds from hip to full ADS) used while the scope-cycle logic is active.</summary>
        public static float AdsTime(float adsTime) => Math.Max(0.01f, adsTime) / SpeedUp;

        /// <summary>Milliseconds before the end of the cycle at which the view starts going back so that the scope is up again when the bolt is closed.</summary>
        public static long ReturnLeadMs(float adsTime) => (long)Math.Ceiling((1f - OffScopeAds) * AdsTime(adsTime) * 1000f);

        /// <summary>True when a cycle of <paramref name="cycleSeconds"/> is long enough to come off the scope for.</summary>
        public static bool Applies(float cycleSeconds, float adsTime)
            => cycleSeconds - ReturnLeadMs(adsTime) / 1000f >= MinOffSeconds;

        /// <summary>True while the view should be off the scope: from the shot until the return lead before <paramref name="cycleEndMs"/>.</summary>
        public static bool OffScope(long nowMs, long cycleEndMs, float adsTime) => nowMs < cycleEndMs - ReturnLeadMs(adsTime);
    }
}
