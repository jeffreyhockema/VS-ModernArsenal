namespace ModernArsenal.Shared
{
    /// <summary>Timing constants shared by the firearm server and client (one definition, so the two sides cannot drift apart).</summary>
    public static class GunTiming
    {
        /// <summary>Delay of the legacy single pump/bolt cycle sound after the shot.</summary>
        public const float CycleSoundDelay = 0.3f;
        /// <summary>Bolt guns: the empty case leaves the port this fraction into the bolt-cycle clip (the bolt is all the way back, ~0.4 of bolt-cycle).</summary>
        public const float BoltCasingAt = 0.4f;
        /// <summary>Default time to clear a jam.</summary>
        public const int UnjamMs = 1000;
        /// <summary>Client-only pause after a burst, on top of one round interval.</summary>
        public const long BurstLockoutMs = 250;
        /// <summary>Pump rack after an empty shell reload (the view-model "pumpRack" clip length); firing waits for it.</summary>
        public const int PumpRackMs = 600;
        /// <summary>Time-based network jitter allowance of the server fire-rate limiter.</summary>
        public const double RateJitterSec = 0.25;
    }
}
