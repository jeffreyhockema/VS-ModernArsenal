using System;
using System.Collections.Generic;

namespace ModernArsenal.Shared
{
    // v06-bayonet: pure rules of bayonet attachments and the bayonet thrust (no game types, unit-tested in BayonetRulesTests).

    /// <summary>One slot-blocking rule of an installed (or about to be installed) attachment.</summary>
    public readonly struct SlotBlock
    {
        public readonly string Slot;
        public readonly string[] Blocks;
        public SlotBlock(string slot, string[] blocks) { Slot = slot; Blocks = blocks; }
    }

    public static class BayonetRules
    {
        /// <summary>Attachment slot of bayonets.</summary>
        public const string Slot = "bayonet";
        /// <summary>Gore caliber profile of a stab (config/gore/calibers.json): small wound, no exit, never severs.</summary>
        public const string GoreProfile = "bayonet";

        // Defaults of the "bayonet" attachment attribute (every value can be set per bayonet item in its JSON).
        public const float DefaultDamage = 4.0f;       // steel spear in vanilla 1.22: attackpower 4.4 (iron 4.2, tin bronze 3.75), attackRange 3.5
        public const float DefaultReach = 2.8f;        // blocks from the eye (vanilla bare hand 2.5 sneak-less default, spear 3.5)
        public const float DefaultCooldownSec = 0.9f;
        public const int DefaultDamageTier = 4;        // armour tier of a steel blade (spear / sword class)
        public const float DefaultWearPerHit = 1f;

        public const float MinCooldownMult = 0.25f, MaxCooldownMult = 4f;
        /// <summary>The server accepts a thrust this much before the cooldown ends (client / server clock and latency jitter).</summary>
        public const long CooldownToleranceMs = 150;
        /// <summary>Extra reach (blocks) the server grants beyond the item's reach: network / pose lag.</summary>
        public const float ReachSlack = 0.35f;
        /// <summary>How long (ms) the third-person pose keeps the gun raised after a thrust.</summary>
        public const long PoseMs = 450;

        /// <summary>Can the bayonet <paramref name="gunIds"/> list (empty/null = any gun of the category) be fitted to <paramref name="gunId"/>?</summary>
        public static bool FitsGun(string[] compatibleGuns, string gunId)
        {
            if (compatibleGuns == null || compatibleGuns.Length == 0) return true;
            if (gunId == null) return false;
            return Array.IndexOf(compatibleGuns, gunId) >= 0;
        }

        /// <summary>
        /// Does fitting an attachment of <paramref name="newSlot"/> (blocking <paramref name="newBlocks"/>) clash with what is installed?
        /// Symmetric: the new attachment blocks an occupied slot, or an installed attachment blocks the new one's slot.
        /// Returns the clashing slot name, or null.
        /// </summary>
        public static string Conflict(string newSlot, string[] newBlocks, IReadOnlyList<SlotBlock> installed)
        {
            if (installed == null) return null;
            foreach (SlotBlock s in installed)
            {
                if (s.Slot == newSlot) continue;   // the slot being (re)filled itself is the occupied check's business
                if (newBlocks != null && Array.IndexOf(newBlocks, s.Slot) >= 0) return s.Slot;
                if (s.Blocks != null && Array.IndexOf(s.Blocks, newSlot) >= 0) return s.Slot;
            }
            return null;
        }

        /// <summary>Cooldown in ms for a thrust: item cooldown times the server multiplier (clamped).</summary>
        public static long CooldownMs(float cooldownSec, float cooldownMult)
        {
            float m = float.IsNaN(cooldownMult) ? 1f : Math.Clamp(cooldownMult, MinCooldownMult, MaxCooldownMult);
            return (long)Math.Round(Math.Max(0.1f, cooldownSec) * m * 1000f);
        }

        /// <summary>True when a thrust at <paramref name="nowMs"/> may be accepted (<paramref name="nextAllowedMs"/> = end of the last cooldown).</summary>
        public static bool CooldownReady(long nowMs, long nextAllowedMs) => nowMs + CooldownToleranceMs >= nextAllowedMs;

        /// <summary>Hit distance within the item reach (plus the lag slack)?</summary>
        public static bool InReach(double dist, float reach) => dist <= Math.Max(0.5f, reach) + ReachSlack;

        /// <summary>
        /// Final damage: base x server multiplier x the player's melee skill stat x (players: PlayerDamageMult). Never negative.
        /// </summary>
        public static float Damage(float baseDamage, float serverMult, float meleeStat, bool targetIsPlayer, float playerMult)
        {
            float d = baseDamage * Sane(serverMult, 1f) * Sane(meleeStat, 1f);
            if (targetIsPlayer) d *= Sane(playerMult, 1f);
            return Math.Max(0f, d);
        }

        /// <summary>Durability points the bayonet loses for one landed thrust (0 = no wear). wearMult 0 switches wear off.</summary>
        public static int Wear(float wearPerHit, float wearMult)
        {
            float w = wearPerHit * Sane(wearMult, 1f);
            return w <= 0f ? 0 : Math.Max(1, (int)Math.Round(w));
        }

        /// <summary>Remaining durability after wear (never below 0); max = the item's durability, remaining = current or -1 when untouched.</summary>
        public static int Remaining(int max, int current, int wear) => Math.Max(0, (current < 0 ? max : current) - Math.Max(0, wear));

        private static float Sane(float v, float fallback) => float.IsNaN(v) || float.IsInfinity(v) || v < 0f ? fallback : v;

        // ---------------------------------------------------------------- client animation curve

        /// <summary>
        /// First-person thrust profile over t in 0..1: 0 at rest, fast lunge to 1 at t = 0.28, back to 0 at t = 1 (slower recovery).
        /// Returns the forward offset factor (0..1).
        /// </summary>
        public static float ThrustCurve(float t)
        {
            if (t <= 0f || t >= 1f) return 0f;
            const float peak = 0.28f;
            if (t < peak) { float u = t / peak; return 1f - (1f - u) * (1f - u); }       // ease-out lunge
            float v = (t - peak) / (1f - peak);
            return 1f - v * v * (3f - 2f * v);                                           // smooth recovery
        }
    }
}
