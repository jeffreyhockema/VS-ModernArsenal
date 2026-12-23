using System;
using Vintagestory.API.Common;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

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
        public const long RejectReplyMs = 100;
        public const double RateTolerance = 0.15;

        public long LastShotMs;
        /// <summary>v06-bayonet: the next bayonet thrust is allowed from this time (server clock, ms).</summary>
        public long BayonetNextMs;
        /// <summary>v052-gaps: the third-person stab animation runs until this time (server clock, ms; TpPose.StabMs after an accepted thrust).</summary>
        public long StabUntilMs = -100000;
        public long LastNoiseMs = -100000;
        /// <summary>Firing is not allowed before this time (pump rack after an empty shell reload).</summary>
        public long NoFireUntilMs;

        // --- burst enforcement (server side of the client's burst lockout)
        public int BurstShots;
        public long BurstLastMs;

        // --- coalesced reject replies: a spamming client gets at most one event per RejectReplyMs instead of a stack resync per packet
        public int RejectSeq = -1;
        public GunEvent RejectEvent;
        public long LastRejectSentMs = -100000;
        public long LastDisabledMsgMs = -100000;

        // --- reload
        public bool Reloading;
        public bool ReloadSingle;
        public long ReloadEndMs;
        public float ShellSeconds;
        public int ReloadSlot = -1;
        /// <summary>The stack the reload was started for (reference identity: another gun dragged into the slot cancels it).</summary>
        public ItemStack ReloadStack;
        /// <summary>The magazine / tube was empty when the reload started (decides whether a pump rack follows).</summary>
        public bool ReloadFromEmpty;
        /// <summary>Ammo type this reload loads (decided at the start from the selected type; may have fallen back to another one).</summary>
        public string ReloadType = AmmoTypes.Fmj;
        /// <summary>The loaded rounds are of another type: they are returned to the inventory when the first new round is loaded.</summary>
        public bool ReloadSwap;
        // v06g-mech: staged reloads (break-open, revolver, top-loaded bolt; FirearmServer.Actions.cs) and the en-bloc clip ejection
        public ReloadStage MechStage;
        /// <summary>The player fired / cancelled during the open: no more rounds go in, the action closes.</summary>
        public bool MechFinish;
        /// <summary>Seconds the next StartReload adds (the partial en-bloc clip was ejected first).</summary>
        public float MechExtraSec;
        /// <summary>v06r-dataqol: the running staged reload only clears the fired cases (no ammunition to load, nothing is inserted).</summary>
        public bool MechOpenOnly;

        // --- unjam
        public bool Unjamming;
        public long UnjamEndMs;
        public int UnjamSlot = -1;
        public ItemStack UnjamStack;

        // --- movement stats currently applied (only re-set on change, Stats.Set is replicated)
        public bool Ads;
        /// <summary>v06r-security (SRV-2): when ADS last ended (server ms): the shotgun pattern may still be the aimed one for a moment.</summary>
        public long AdsOffMs = -100000;
        /// <summary>Pose animation (hold / aim / sprint / reload, TpPose) currently kept running by the server (FirearmServer.SetHoldAnimation).</summary>
        public string HoldAnim;
        /// <summary>v052-gaps: playback speed for the pose PoseFor chose (a draw follows HolsterDrawTimeMult; 1 otherwise).</summary>
        public float PoseSpeed = 1f;
        public float AppliedAdsMod;
        public float AppliedHeldMod;

        public bool Busy => Reloading || Unjamming;

        // --- review-2026-12: server-decided spread (Firearms/Ballistics/ShotSpread.cs, FirearmServer.Seeded.cs)
        /// <summary>Upper bound of the client's ADS blend, from the ADS edges.</summary>
        public readonly Ballistics.ShotSpread.AdsBound AdsBlend = new Ballistics.ShotSpread.AdsBound();
        /// <summary>The bloom counted from the shots the server accepted.</summary>
        public readonly Ballistics.ShotSpread.BloomTracker Bloom = new Ballistics.ShotSpread.BloomTracker();
        /// <summary>ADS time (s) of the gun last fired or aimed: the blend's rate between two ADS edges.</summary>
        public float AdsTimeSec = 0.3f;
        /// <summary>When the bipod last folded (server ms): the client's spread weight follows the fold a moment later.</summary>
        public long BipodFoldMs = -100000;

        /// <summary>Every change of <see cref="Ads"/> goes through here (the aimed-pattern grace and the ADS blend bound follow it).</summary>
        public void SetAds(bool ads, long nowMs)
        {
            if (Ads && !ads) AdsOffMs = nowMs;   // v06r-security (SRV-2): aimed-pattern grace
            Ads = ads;
            AdsBlend.Edge(ads, nowMs, AdsTimeSec);
        }

        // v052-heavy: the bipod as the server decided it (mirrored in the player's watched attribute ma:bipod) and when it last checked
        public BipodRest Bipod;
        public long BipodCheckMs = -100000;

        // v06-reliability: GunActionPacket flood guard. Honest clients send a few per second at most (ADS edges, reload, fire mode);
        // a modified client could spam ADS / CycleAmmo / FireMode and force a pose update or a slot sync per packet.
        public const int MaxActionsPerSecond = 40;
        private long actionWindowMs;
        private int actionCount;

        /// <summary>True when this action packet is within the per-second budget (fixed one-second window).</summary>
        public bool AllowAction(long nowMs)
        {
            if (nowMs - actionWindowMs >= 1000) { actionWindowMs = nowMs; actionCount = 0; }
            return ++actionCount <= MaxActionsPerSecond;
        }

        /// <summary>Refills credit and tries to spend one shot.</summary>
        public bool TryConsumeShot(long nowMs, double intervalSec)
        {
            intervalSec = Math.Max(0.001, intervalSec);
            // Burst depth scales with the interval: fast guns may bunch two packets (jitter), bolt/pump/semi guns get ~1 shot.
            // The jitter allowance is time based (a fixed 0.1/interval rejected legit shots of slow guns under ordinary lag); the depth
            // stays below 2 so a same-tick double tap is still refused. Sustained rate is unchanged.
            // Very fast guns (<= 120 ms) may get up to 3 rounds in one server tick: a low-fps client fires several rounds per frame.
            double jitter = GunTiming.RateJitterSec / intervalSec;
            double maxCredit = intervalSec <= 0.12 ? 1.0 + Math.Min(2.0, jitter) : 1.0 + Math.Clamp(jitter, 0.1, 0.95);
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
            MechStage = ReloadStage.None;   // v06g-mech
            MechFinish = false;
            MechOpenOnly = false;   // v06r-dataqol
            ReloadStack = null;
        }

        public void CancelUnjam()
        {
            Unjamming = false;
            UnjamSlot = -1;
            UnjamStack = null;
        }
    }
}
