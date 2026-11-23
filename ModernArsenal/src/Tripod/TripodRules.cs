namespace ModernArsenal.Tripod
{
    /// <summary>What a right click on the tripod does.</summary>
    public enum TripodAction
    {
        None,
        /// <summary>Hand gun goes onto the pintle.</summary>
        MountGun,
        /// <summary>Sneak + empty hand: the gun comes off the tripod into the inventory.</summary>
        TakeGun,
        /// <summary>Sneak + empty hand on an empty tripod: the tripod is folded and picked up.</summary>
        PickUp,
        /// <summary>The player mans the mounted gun.</summary>
        Man,
        /// <summary>Someone else mans it (nothing can change).</summary>
        Busy,
        /// <summary>No room for a gunner behind the tripod.</summary>
        NoRoom,
        /// <summary>The held gun does not fit the pintle (only the M249).</summary>
        WrongGun,
        /// <summary>The feature is switched off on this server (only taking the gun / the tripod back still works).</summary>
        Disabled,
    }

    /// <summary>Inputs of <see cref="TripodRules.Resolve"/> (all state the decision needs; plain data so it is unit-testable).</summary>
    public struct TripodInput
    {
        public bool Enabled;
        public bool HasGun;
        /// <summary>A live operator (not stale) mans the tripod.</summary>
        public bool Manned;
        public bool Sneaking;
        public bool HandEmpty;
        /// <summary>The held item is a gun (any).</summary>
        public bool HandIsGun;
        /// <summary>The held item is a gun this tripod takes (the M249).</summary>
        public bool HandFits;
        /// <summary>The player is already mounted on something (a boat, another tripod).</summary>
        public bool PlayerMounted;
        public TripodStance Stance;
    }

    /// <summary>
    /// The interaction rules of the tripod, the same on client (prediction / help) and server (authority). One operator at a time;
    /// the gun is never moved while someone mans it; the tripod is only picked up empty. Pure (unit-tested).
    /// </summary>
    public static class TripodRules
    {
        public static TripodAction Resolve(in TripodInput i)
        {
            if (i.Sneaking)
            {
                // sneak + right click: take things apart (needs an empty hand, like the gun rack)
                if (!i.HandEmpty) return TripodAction.None;
                if (i.Manned) return TripodAction.Busy;
                return i.HasGun ? TripodAction.TakeGun : TripodAction.PickUp;
            }
            if (!i.HasGun)
            {
                if (!i.HandIsGun) return TripodAction.None;
                if (!i.Enabled) return TripodAction.Disabled;
                return i.HandFits ? TripodAction.MountGun : TripodAction.WrongGun;
            }
            if (i.Manned) return TripodAction.Busy;
            if (!i.Enabled) return TripodAction.Disabled;
            if (i.PlayerMounted) return TripodAction.None;
            return i.Stance == TripodStance.None ? TripodAction.NoRoom : TripodAction.Man;
        }

        /// <summary>
        /// Seat keys that end manning: sneak, any movement key and jump (the brief: "sneak or moving dismounts"). Action ids are
        /// <c>EnumEntityAction</c> values (Forward 0, Backward 1, Left 2, Right 3, Jump 4, Sneak 5).
        /// </summary>
        public static bool DismountsOn(int action) => action >= 0 && action <= 5;

        /// <summary>
        /// Watchdog rule: an operator stays valid while online, alive, mounted on this tripod and close to its seat (a teleport or a
        /// desync breaks it). Anything else clears the tripod so it can never stay locked to a ghost.
        /// </summary>
        public static bool OperatorValid(bool online, bool alive, bool mountedHere, double distToSeat, bool enabled)
            => enabled && online && alive && mountedHere && distToSeat <= 2.5;
    }
}
