using ModernArsenal.Firearms.Ballistics;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v07-bridge: pure rules of the corroded rounds (<c>modernarsenal:ammocorroded-&lt;caliber&gt;</c>), unit tested.
    /// They are a separate ammo TYPE ("old", tag "OLD") of the standard caliber, so N selects them like AP or HP. Usable in the matching guns,
    /// about 0.9x damage (data: attributes.ammo.damageMult), and each shot misfires with <see cref="DefaultMisfireChance"/>: the round is
    /// spent, no shot leaves the gun and it jams (R clears it, the normal jam path). The roll comes from the server-owned shot seed
    /// (<see cref="ShotSeq.PeekSeed"/>: per-gun salt + server-counted shot index), so the client predicts it exactly and cannot grind it.
    /// </summary>
    public static class CorrodedRounds
    {
        /// <summary>The ammo type id (see <see cref="AmmoTypes.Order"/>).</summary>
        public const string Type = "old";
        public const string ItemPrefix = "ammocorroded-";
        public const float DefaultMisfireChance = 0.15f;
        /// <summary>Flesh damage multiplier of the round (also written to the items by tools/datagen/gen-v07-bridge.js).</summary>
        public const float DamageMult = 0.9f;

        /// <summary>Calibers that have a corroded round (the bridge contract's list; the order is the display order).</summary>
        public static readonly string[] Calibers = { "9mm", "45acp", "22lr", "12ga", "357", "3030", "3006", "556", "762x39", "762x51", "50ae", "50bmg", "303", "762x25", "762x54r", "792x57" };   // appended only (the existing order stays): 0.520 .303 British; 0.600.0-pre.1 7.62x25 Tokarev (v053-ppsh), 7.62x54R (v053-54r), 7.92x57mm Mauser (v053-mauser)

        // RNG stream of the misfire roll (BallisticRng): event -11 / channel 11 are used by nothing else (flight uses events >= 0, the pattern -7)
        public const int RollEvent = -11, RollChannel = 11;

        public static bool IsCorroded(string type) => type == Type;

        public static string ItemPath(string caliber) => ItemPrefix + caliber;

        /// <summary>The loot code actually rolled: a corroded round becomes the standard round of its caliber while ammo types are disabled (the OLD type is inert then); every other code is unchanged.</summary>
        public static string LootCode(string code, bool ammoTypesEnabled)
        {
            if (ammoTypesEnabled || code == null) return code;
            int colon = code.IndexOf(':');
            string domain = colon >= 0 ? code.Substring(0, colon + 1) : "", path = colon >= 0 ? code.Substring(colon + 1) : code;
            return path.StartsWith(ItemPrefix, System.StringComparison.Ordinal) ? domain + "ammo-" + path.Substring(ItemPrefix.Length) : code;
        }

        /// <summary>Uniform [0,1) roll of the shot with this seed.</summary>
        public static double Roll(int shotSeed) => BallisticRng.Next(shotSeed, 0, RollEvent, RollChannel);

        /// <summary>True when the corroded round fired with <paramref name="shotSeed"/> misfires at <paramref name="chance"/> (0 = never, 1 = always).</summary>
        public static bool Misfires(int shotSeed, float chance)
        {
            if (float.IsNaN(chance) || chance <= 0f) return false;
            if (chance >= 1f) return true;
            return Roll(shotSeed) < chance;
        }

        /// <summary>The configured chance, clamped to 0..1 (NaN = default).</summary>
        public static float Sanitize(float chance) => float.IsNaN(chance) ? DefaultMisfireChance : System.Math.Max(0f, System.Math.Min(1f, chance));
    }
}
