using System;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// Pure rules for material-based explosion damage to blocks (no engine calls, unit tested). All the strength decisions live HERE.
    /// Materials are matched by the NAME of EnumBlockMaterial so unknown / future materials (e.g. "Wool") fall into a sane tier.
    /// </summary>
    public static class BlastRules
    {
        public const string ModeOff = "off", ModeMaterial = "material", ModeAll = "all";

        public enum Tier { Immune, Hard, Medium, Soft, Never }

        /// <summary>v07-bridge: a block whose RockBlast resistance (Block.GetBlastResistance) reaches this is never destroyed, in "material" and "all" mode (another mod marks its protected blocks with 1,000,000; vanilla blocks stay far below).</summary>
        public const double BlastProofResistance = 1000f;

        /// <summary>v07-bridge: true for a block that no explosion of ours may destroy (NaN reads as not proof).</summary>
        public static bool IsBlastProof(double blastResistance) => blastResistance >= BlastProofResistance;

        /// <summary>Radius of the crater (blocks) for an explosive with the given destructionRadius (frag 2 -> 2.9, rocket 3 -> 4.35).</summary>
        public static float CraterRadius(float destructionRadius) => destructionRadius <= 0f ? 0f : destructionRadius * 1.45f;

        public static string NormalizeMode(string mode)
        {
            string m = (mode ?? "").Trim().ToLowerInvariant();
            return m == ModeOff || m == ModeAll ? m : ModeMaterial;
        }

        public static Tier TierOf(string material)
        {
            switch (material)
            {
                case "Air": case "Liquid": case "Water": case "Lava": case "Fire": case "Mantle": case "Meta": return Tier.Never;   // review-2026-12: Meta (colliders, spawners ...) must not break like soil
                case "Stone": case "Ore": case "Metal": return Tier.Immune;
                case "Brick": case "Ceramic": return Tier.Hard;
                case "Wood": case "Ice": return Tier.Medium;
                default: return Tier.Soft;   // Soil, Gravel, Sand, Snow, Plant, Leaves, Glass, Cloth, Wool, Other ...
            }
        }

        /// <summary>
        /// Probability (0..1) that a block of <paramref name="material"/> at <paramref name="dist"/> blocks from the centre is destroyed by an
        /// explosive of <paramref name="power"/> (its destructionRadius). Full chance in the core, falling off linearly to 0 at the tier's reach.
        /// <paramref name="resistance"/> is the block's own resistance (shortens the reach a little).
        /// </summary>
        public static float DestroyChance(string material, float resistance, float dist, float power, string mode)
        {
            mode = NormalizeMode(mode);
            if (mode == ModeOff || power <= 0f) return 0f;
            Tier tier = TierOf(material);
            if (tier == Tier.Never) return 0f;
            float radius = CraterRadius(power);
            float reach, peak;
            if (mode == ModeAll)
            {
                reach = tier == Tier.Immune || tier == Tier.Hard ? 0.85f : 1f; peak = 1f;
            }
            else
            {
                switch (tier)
                {
                    case Tier.Immune: return 0f;
                    case Tier.Hard: if (power < 2.5f) return 0f; reach = 0.3f; peak = 0.35f; break;   // only the core of an RPG blast
                    case Tier.Medium: reach = 0.8f; peak = 0.9f; break;
                    default: reach = 1f; peak = 1f; break;
                }
                reach /= 1f + 0.08f * Math.Max(0f, resistance - 2f);
            }
            float t = dist / radius;
            if (t >= reach) return 0f;
            float core = 0.55f * reach;
            if (t <= core) return peak;
            return peak * (1f - (t - core) / (reach - core));
        }

        /// <summary>Whether a destroyed block drops anything: configured chance, clamped to 0..1.</summary>
        public static float DropChance(float configured) => float.IsNaN(configured) ? 0.3f : Math.Max(0f, Math.Min(1f, configured));

        // v06r-security (SYS-1): exactly one drop path per destroyed block.
        /// <summary>Drop multiplier for the vanilla BreakBlock of a destroyed block that has a block entity: 1 when the drop roll succeeds, else 0.
        /// Blocks that ignore the multiplier (signs, torches, beds, chests) still drop once there, never twice.</summary>
        public static float EntityBreakMult(double roll, float chance) => chance > 0f && roll <= chance ? 1f : 0f;

        /// <summary>Whether the crater's merged drop roll handles this destroyed block: only blocks WITHOUT a block entity (BreakBlock drops the others).</summary>
        public static bool RollsMergedDrop(bool hasEntity) => !hasEntity;
    }
}
