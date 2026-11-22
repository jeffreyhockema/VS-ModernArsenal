using System;

namespace ModernArsenal.Audio
{
    /// <summary>
    /// v06-audio: pure scoring of "how enclosed is this spot" from a few ray distances (the world sampling is in <see cref="EnclosureProbe"/>).
    /// Score 0 = open air, 1 = a small sealed room. It needs a ceiling (a roof within 12 blocks) AND nearby walls: a tunnel (two close
    /// walls, two open ends) scores about 0.63, a cave pocket or a 5x5 room 0.7-0.9, a covered porch with one wall 0.3, a canyon without
    /// a roof 0, a big hall (walls beyond 10 blocks) 0.
    /// </summary>
    public static class EnclosureScore
    {
        public const float MaxUp = 12f;
        public const float MaxSide = 10f;
        /// <summary>Score at which a spot counts as enclosed.</summary>
        public const float Enclosed = 0.35f;

        /// <param name="up">Distance to the ceiling in blocks (float.PositiveInfinity or more than <see cref="MaxUp"/>: none).</param>
        /// <param name="side">Distances to the first wall along the horizontal directions (more than <see cref="MaxSide"/>: open).</param>
        public static float Score(float up, float[] side, int count)
        {
            if (!(up < MaxUp) || count <= 0) return 0f;
            float ceiling = up <= 6f ? 1f : 1f - (up - 6f) / (MaxUp - 6f);
            float walls = 0f;
            for (int i = 0; i < count; i++)
            {
                float d = side[i];
                if (d < MaxSide) walls += 1f - 0.8f * Math.Max(0f, d) / MaxSide;
            }
            walls /= count;
            return Math.Max(0f, Math.Min(1f, ceiling * walls));
        }

        public static bool IsEnclosed(float score) => score >= Enclosed;

        /// <summary>Noise radius multiplier: 1 in the open, up to <paramref name="enclosedMult"/> inside (smooth between score 0.3 and 0.6, so a doorway does not flip it).</summary>
        public static float NoiseMult(float score, float enclosedMult)
        {
            if (!(enclosedMult > 1f)) return 1f;
            float t = Math.Max(0f, Math.Min(1f, (score - 0.3f) / 0.3f));
            return 1f + (Math.Min(enclosedMult, 4f) - 1f) * t;
        }
    }
}
