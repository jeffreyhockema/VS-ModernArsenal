using System.Collections.Concurrent;
using Vintagestory.API.Server;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// Test-menu cheat flags that gameplay code has to honour (infinite ammo, no durability loss). Written by the test menu's
    /// server handler (Debug/TestMenuServer), read from the firearm server code with a one-line check, e.g.
    /// <c>if (!ArsenalTestHooks.InfiniteAmmo(player)) SetAmmo(...)</c>.
    ///
    /// SERVER ONLY: the client never reads or writes these (the client dialog keeps its own mirrored copy, sent by the server).
    /// The flags are per player UID and live only in memory (a server restart clears them, and so does TestMenuServer.Dispose when a singleplayer world closes). In singleplayer the static is
    /// shared with the client thread, but only the server code touches it, and the dictionary is thread-safe.
    /// </summary>
    public static class ArsenalTestHooks
    {
        public const int FlagInfiniteAmmo = 1;
        public const int FlagNoDurability = 2;
        public const int FlagGod = 4;

        private static readonly ConcurrentDictionary<string, int> flags = new ConcurrentDictionary<string, int>();

        /// <summary>True when the player enabled "Infinite ammo" in the test menu: shots do not consume rounds.</summary>
        public static bool InfiniteAmmo(IServerPlayer player) => Has(player?.PlayerUID, FlagInfiniteAmmo) && StillAllowed(player);

        /// <summary>True when the player enabled "No durability loss" in the test menu: shots do not wear the gun.</summary>
        public static bool NoDurabilityLoss(IServerPlayer player) => Has(player?.PlayerUID, FlagNoDurability) && StillAllowed(player);

        /// <summary>
        /// The flags are re-checked against the test menu gate every time they are used: setting TestMenuMode to Off (or revoking the
        /// gamemode privilege) must stop the cheats at once, not at the player's next menu action.
        /// </summary>
        public static bool StillAllowed(IServerPlayer player) => player != null && Debug.TestMenuGate.Check(player, Config.ArsenalConfig.Current) == null;

        public static bool Has(string uid, int flag) => uid != null && flags.TryGetValue(uid, out int f) && (f & flag) != 0;

        public static int Get(string uid) => uid != null && flags.TryGetValue(uid, out int f) ? f : 0;

        public static void Set(string uid, int flag, bool on)
        {
            if (uid == null) return;
            flags.AddOrUpdate(uid, on ? flag : 0, (_, f) => on ? (f | flag) : (f & ~flag));
        }

        public static void Clear() => flags.Clear();
    }
}
