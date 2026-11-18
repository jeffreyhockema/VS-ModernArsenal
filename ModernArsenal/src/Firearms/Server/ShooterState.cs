using System;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>Per-player server-side firing state (never persisted; rebuilt on join).</summary>
    public class ShooterState
    {
        // --- fire-rate limiter (token bucket). The client fires at the gun's rpm; network jitter can bunch packets together,
        // so a few shots of credit are allowed. Credit refills at rpm * (1 + tolerance).
        public double Credit = MaxCredit;
        public long CreditMs;
        public const double MaxCredit = 2.0;
        public const double RateTolerance = 0.15;

        public long LastShotMs;
        public long LastNoiseMs = -100000;

        // --- reload
        public bool Reloading;
        public bool ReloadSingle;
        public long ReloadEndMs;
        public float ShellSeconds;
        public int ReloadSlot = -1;
        public int ReloadItemId;

        // --- unjam
        public bool Unjamming;
        public long UnjamEndMs;
        public int UnjamSlot = -1;

        // --- movement stats currently applied (only re-set on change, Stats.Set is replicated)
        public bool Ads;
        /// <summary>Third-person aim animation currently started for this player (null = none).</summary>
        public string AimAnim;
        /// <summary>Hold animation currently kept running by the server (FirearmServer.SetHoldAnimation).</summary>
        public string HoldAnim;
        public float AppliedAdsMod;
        public float AppliedHeldMod;

        public bool Busy => Reloading || Unjamming;

        /// <summary>Refills credit and tries to spend one shot.</summary>
        public bool TryConsumeShot(long nowMs, double intervalSec)
        {
            intervalSec = Math.Max(0.001, intervalSec);
            // Burst depth scales with the interval: fast guns may bunch two packets (jitter), bolt/pump/semi guns get ~1 shot.
            double maxCredit = 1.0 + Math.Min(MaxCredit - 1.0, 0.1 / intervalSec);
            double elapsed = Math.Max(0, (nowMs - CreditMs) / 1000.0);
            CreditMs = nowMs;
            Credit = Math.Min(maxCredit, Credit + elapsed / intervalSec * (1 + RateTolerance));
            if (Credit < 1.0) return false;
            Credit -= 1.0;
            return true;
        }

        public void CancelReload()
        {
            Reloading = false;
            ReloadSlot = -1;
        }

        public void CancelUnjam()
        {
            Unjamming = false;
            UnjamSlot = -1;
        }
    }
}
