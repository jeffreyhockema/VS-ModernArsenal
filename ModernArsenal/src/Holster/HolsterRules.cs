using System;

namespace ModernArsenal.Holster
{
    /// <summary>What the active hotbar slot holds, as far as the holster key cares.</summary>
    public enum HeldKind { Empty, LongGun, Pistol, Other }

    /// <summary>A place an item moves from / to.</summary>
    public enum HolsterPlace { None, Sling, Holster, FreeSlot }

    public enum HolsterOutcome
    {
        /// <summary>The player owns no sling and no holster: the key is not ours.</summary>
        PassThrough,
        /// <summary>Nothing happens (soft fail sound); <see cref="HolsterPlan.Fail"/> says why.</summary>
        Fail,
        /// <summary>Execute the plan.</summary>
        Done,
    }

    public enum HolsterFail { None, NothingToDraw, NoRoom, Busy, Disabled }

    /// <summary>Everything the swap rules need to know (built by the server from the real inventory).</summary>
    public struct HolsterState
    {
        public bool HasSling, HasHolster;
        public bool SlingHasGun, HolsterHasGun;
        public HeldKind Held;
        /// <summary>A free bag slot (else a free other hotbar slot) can take the held item.</summary>
        public bool FreeSlotForHeld;
        /// <summary>The held item is a non-gun item in the middle of a use (eating, cooking a grenade, a bench or tool action).</summary>
        public bool HeldBusy;
    }

    /// <summary>
    /// Result of <see cref="HolsterRules.Plan"/>. The held item goes to <see cref="StowTo"/> (None = it stays / the hand is empty) and the
    /// gun at <see cref="DrawFrom"/> comes into the hand. <see cref="Swap"/>: hand and DrawFrom exchange (a full sling / holster).
    /// </summary>
    public struct HolsterPlan
    {
        public HolsterOutcome Outcome;
        public HolsterFail Fail;
        public HolsterPlace StowTo;
        public HolsterPlace DrawFrom;
        public bool Swap;

        public static HolsterPlan Pass() => new HolsterPlan { Outcome = HolsterOutcome.PassThrough };
        public static HolsterPlan Failed(HolsterFail why) => new HolsterPlan { Outcome = HolsterOutcome.Fail, Fail = why };
        public static HolsterPlan Do(HolsterPlace stowTo, HolsterPlace drawFrom, bool swap = false)
            => new HolsterPlan { Outcome = HolsterOutcome.Done, StowTo = stowTo, DrawFrom = drawFrom, Swap = swap };

        public override string ToString() => Outcome == HolsterOutcome.Done ? $"Done(stow {StowTo}, draw {DrawFrom}{(Swap ? ", swap" : "")})" : Outcome == HolsterOutcome.Fail ? "Fail(" + Fail + ")" : "PassThrough";
    }

    /// <summary>
    /// Pure rules of the holster key ("smart swap"), side independent and unit tested (tests/ModernArsenal.Tests/HolsterRulesTests.cs).
    /// DESIGN: docs/DESIGN.md "Slings and holsters"; report docs/reports/v06-holster.md.
    /// </summary>
    public static class HolsterRules
    {
        /// <summary>Base time until a drawn pistol can fire (seconds).</summary>
        public const float PistolDrawSeconds = 0.4f;
        /// <summary>Base time until a long gun brought around from the back can fire (seconds).</summary>
        public const float LongDrawSeconds = 0.8f;
        /// <summary>v052-gaps: the unscaled draw time of a gun of <paramref name="category"/> (what the third-person draw animation is authored for).</summary>
        public static float BaseDrawSeconds(string category, bool fitsHolster = false) => KindOf(category, fitsHolster) == HeldKind.Pistol ? PistolDrawSeconds : LongDrawSeconds;

        /// <summary>Server: minimum time between two accepted key presses (ms).</summary>
        public const long MinIntervalMs = 250;

        /// <summary>Gun class of a firearm category ("pistol" is a pistol; every other category, also future launchers, is a long gun).</summary>
        public static HeldKind KindOfCategory(string category)
        {
            if (category == null) return HeldKind.Other;
            return string.Equals(category.Trim(), "pistol", StringComparison.OrdinalIgnoreCase) ? HeldKind.Pistol : HeldKind.LongGun;
        }

        /// <summary>v0.700: as <see cref="KindOfCategory"/>, and a gun marked <c>fitsHolster</c> (the sawn-off shotgun) is carried like a pistol.</summary>
        public static HeldKind KindOf(string category, bool fitsHolster) => fitsHolster ? HeldKind.Pistol : KindOfCategory(category);

        public static HolsterPlan Plan(HolsterState s)
        {
            if (!s.HasSling && !s.HasHolster) return HolsterPlan.Pass();
            if (s.HeldBusy) return HolsterPlan.Failed(HolsterFail.Busy);

            // 1. a long gun in hand and a sling: sling it, draw the pistol (or swap with the slung gun when the sling is full)
            if (s.Held == HeldKind.LongGun && s.HasSling)
            {
                if (s.SlingHasGun) return HolsterPlan.Do(HolsterPlace.Sling, HolsterPlace.Sling, swap: true);
                return HolsterPlan.Do(HolsterPlace.Sling, s.HolsterHasGun ? HolsterPlace.Holster : HolsterPlace.None);
            }
            // 2. a pistol in hand and a holster: holster it, draw the long gun (or swap pistols)
            if (s.Held == HeldKind.Pistol && s.HasHolster)
            {
                if (s.HolsterHasGun) return HolsterPlan.Do(HolsterPlace.Holster, HolsterPlace.Holster, swap: true);
                return HolsterPlan.Do(HolsterPlace.Holster, s.SlingHasGun ? HolsterPlace.Sling : HolsterPlace.None);
            }
            // 3. anything else (also a gun without its own gear, or nothing): draw the long gun, else the pistol; the held item moves away
            HolsterPlace draw = s.SlingHasGun ? HolsterPlace.Sling : s.HolsterHasGun ? HolsterPlace.Holster : HolsterPlace.None;
            if (draw == HolsterPlace.None) return HolsterPlan.Failed(HolsterFail.NothingToDraw);
            if (s.Held == HeldKind.Empty) return HolsterPlan.Do(HolsterPlace.None, draw);
            if (!s.FreeSlotForHeld) return HolsterPlan.Failed(HolsterFail.NoRoom);
            return HolsterPlan.Do(HolsterPlace.FreeSlot, draw);
        }

        /// <summary>Seconds until the gun that came into the hand may fire (0 when nothing was drawn). <paramref name="mult"/> = HolsterDrawTimeMult (clamped 0..5).</summary>
        public static float DrawSeconds(HolsterPlan plan, float mult)
        {
            if (plan.Outcome != HolsterOutcome.Done || plan.DrawFrom == HolsterPlace.None) return 0f;
            float m = float.IsNaN(mult) ? 1f : Math.Clamp(mult, 0f, 5f);
            return (plan.DrawFrom == HolsterPlace.Holster ? PistolDrawSeconds : LongDrawSeconds) * m;
        }
    }
}
