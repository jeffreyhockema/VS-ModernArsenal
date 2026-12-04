using System;
using Vintagestory.API.Common;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Shared
{
    /// <summary>A small fixed-window rate cap: at most <c>max</c> events in any window of <c>windowS</c> seconds (no allocation).</summary>
    public sealed class RateCap
    {
        private readonly double[] stamps;
        private readonly double windowS, minGapS;
        private int head, count;
        private double last = double.NegativeInfinity;

        public RateCap(int max, double windowS, double minGapS = 0.0)
        {
            stamps = new double[Math.Max(1, max)];
            this.windowS = windowS;
            this.minGapS = minGapS;
        }

        /// <summary>True (and the event is counted) when it fits the cap; <paramref name="now"/> in seconds.</summary>
        public bool TryTake(double now)
        {
            if (now - last < minGapS) return false;
            while (count > 0 && now - stamps[head] > windowS) { head = (head + 1) % stamps.Length; count--; }
            if (count >= stamps.Length) return false;
            stamps[(head + count) % stamps.Length] = now;
            count++;
            last = now;
            return true;
        }

        public void Reset() { head = count = 0; last = double.NegativeInfinity; }
    }

    /// <summary>
    /// v052-underfire: the pure rules of the "under fire" pack, kept free of game state so they are unit tested.
    /// (1) Close impacts: which bullet strikes throw fragments at the player, and the per-second caps.
    /// (2) Brass by surface: which landing sound a case gets from the block it lands on, and the voice gate that keeps full auto
    /// and belt-fed guns from stacking dozens of voices.
    /// (v052-trim, 2026-12-03: the suppression effect, the pack's third part, was removed by the user's decision.)
    /// </summary>
    public static class CloseImpactRules
    {
        /// <summary>A strike this close (m) to the camera counts as a close impact.</summary>
        public const double Radius = 3.0;
        public const int MaxPerSecond = 6, MaxSnapsPerSecond = 4;

        public static bool Applies(double distToCamera) => distToCamera >= 0.0 && distToCamera <= Radius;

        /// <summary>Fragments thrown by one strike (0 to 5): the soft piles and sparks give a few, a shotgun volley fewer per pellet.</summary>
        public static int Fragments(string style, int pelletsInShot, double dist)
        {
            int n;
            switch (style)
            {
                case "dirt": n = 4; break;
                case "splinters": n = 4; break;
                case "chips": n = 4; break;
                case "sparks": n = 3; break;
                case "snow": n = 4; break;
                case "splash": n = 5; break;
                case "glass": n = 3; break;
                default: return 0;
            }
            if (pelletsInShot > 4) n = Math.Max(1, n / 2);
            if (dist > 2.0) n = Math.Max(1, n - 1);
            return n;
        }

        /// <summary>Extra bright sparks on top of the fragments (stone chips and metal).</summary>
        public static int Sparks(string style) => style == "sparks" ? 4 : style == "chips" ? 2 : 0;

        /// <summary>Sparks actually drawn: with ReducedFlash at most 2 (and the caller drops their light), as the bayonet's block sparks (v052-trim).</summary>
        public static int ShownSparks(int sparks, bool reducedFlash) => sparks <= 0 ? 0 : reducedFlash ? Math.Min(sparks, 2) : sparks;

        /// <summary>How hard a bullet of this caliber class snaps (a pistol round less than a rifle round, a .50 BMG most; one buckshot pellet barely).</summary>
        public static float CaliberWeight(CaliberClass c)
        {
            switch (c)
            {
                case CaliberClass.Pistol: return 0.6f;
                case CaliberClass.Magnum: return 0.85f;
                case CaliberClass.Intermediate: return 1.0f;
                case CaliberClass.FullPower: return 1.25f;
                case CaliberClass.AntiMateriel: return 1.7f;
                case CaliberClass.Buckshot: return 0.3f;
                case CaliberClass.Slug: return 1.0f;
                case CaliberClass.Explosive: return 1.2f;
                default: return 0.8f;
            }
        }

        /// <summary>Volume factor of the snap by caliber class (a pistol round snaps less than a rifle round).</summary>
        public static float SnapVolume(CaliberClass c, int pelletsInShot) =>
            Math.Min(1.2f, 0.45f * CaliberWeight(c)) * (pelletsInShot > 4 ? 0.6f : 1f);
    }

    /// <summary>The landing sound classes of an ejected case or hull.</summary>
    public enum BrassSurface : byte { Hard, Wood, Soft, Water }

    /// <summary>Brass by surface: the surface class of a block material and the voice gate for fast-firing guns.</summary>
    public static class BrassRules
    {
        /// <summary>Reach of a landing sound (m, its sound range): a case further from the camera than this is never offered to the voice gate (v052-trim).</summary>
        public const double HearRange = 14.0;

        /// <summary>True when a case landing at this offset from the camera (m) can be heard.</summary>
        public static bool InEarshot(double dx, double dy, double dz)
        {
            double d2 = dx * dx + dy * dy + dz * dz;
            return d2 <= HearRange * HearRange;   // NaN compares false: not heard
        }

        /// <summary>Stone, metal, ceramic, glass (and ore, brick, ice, mantle) ring; wood ticks; soil, sand, grass, snow, cloth and leaves thud; water plops.</summary>
        public static BrassSurface Classify(EnumBlockMaterial m)
        {
            switch (m)
            {
                case EnumBlockMaterial.Stone: case EnumBlockMaterial.Ore: case EnumBlockMaterial.Brick: case EnumBlockMaterial.Ceramic:
                case EnumBlockMaterial.Mantle: case EnumBlockMaterial.Metal: case EnumBlockMaterial.Glass: case EnumBlockMaterial.Ice:
                    return BrassSurface.Hard;
                case EnumBlockMaterial.Wood:
                    return BrassSurface.Wood;
                case EnumBlockMaterial.Water: case EnumBlockMaterial.Lava:
                    return BrassSurface.Water;
                default:
                    return BrassSurface.Soft;   // soil, gravel, sand, snow, plants, leaves, cloth
            }
        }

        /// <summary>Sound base path (no extension; numbered variants are picked by the engine) for a surface; hulls use their own hollow sounds, water has one plop.</summary>
        public static string SoundFor(BrassSurface s, bool hull)
        {
            switch (s)
            {
                case BrassSurface.Hard: return hull ? "modernarsenal:sounds/weapon/hull-clack" : "modernarsenal:sounds/weapon/brass-ring";
                case BrassSurface.Wood: return hull ? "modernarsenal:sounds/weapon/hull-tock" : "modernarsenal:sounds/weapon/brass-tick";
                case BrassSurface.Water: return "modernarsenal:sounds/weapon/brass-plop";
                default: return hull ? "modernarsenal:sounds/weapon/hull-dull" : "modernarsenal:sounds/weapon/brass-thud";
            }
        }

        /// <summary>Volume factor by surface (a ring carries, a thud on grass is faint, a plop is small).</summary>
        public static float VolumeFor(BrassSurface s) => s == BrassSurface.Hard ? 0.8f : s == BrassSurface.Wood ? 0.75f : s == BrassSurface.Water ? 0.6f : 0.55f;
    }

    /// <summary>
    /// Decides which ejected cases get a landing voice. Every case is offered; at most <see cref="MaxVoices"/> voices are alive at once
    /// (a voice counts for <see cref="VoiceLifeS"/>), two voices are at least <see cref="MinGapS"/> apart, and the rate of the last second
    /// thins the cases: up to 4 per second all play, 5 to 8 one in two, 9 to 14 one in three, more one in four.
    /// </summary>
    public sealed class BrassVoiceGate
    {
        public const int MaxVoices = 3;
        public const double VoiceLifeS = 0.5, MinGapS = 0.07, RateWindowS = 1.0;
        private readonly double[] offers = new double[32];
        private readonly double[] voices = new double[MaxVoices];
        private int offerHead, offerCount, voiceCount, counter;

        /// <summary>The thinning step for a rate in cases per second: 1 = every case plays.</summary>
        public static int KeepEvery(int casesPerSecond) => casesPerSecond <= 4 ? 1 : casesPerSecond <= 8 ? 2 : casesPerSecond <= 14 ? 3 : 4;

        /// <summary>Offers one case at time <paramref name="now"/> (seconds); true = play its landing sound.</summary>
        public bool Offer(double now)
        {
            while (offerCount > 0 && now - offers[offerHead] > RateWindowS) { offerHead = (offerHead + 1) % offers.Length; offerCount--; }
            if (offerCount == offers.Length) { offerHead = (offerHead + 1) % offers.Length; offerCount--; }
            offers[(offerHead + offerCount) % offers.Length] = now;
            offerCount++;
            int keep = KeepEvery(offerCount);
            counter++;
            if (keep > 1 && counter % keep != 0) return false;
            int alive = 0;
            double newest = double.NegativeInfinity;
            for (int i = 0; i < voiceCount; i++) { if (now - voices[i] <= VoiceLifeS) voices[alive++] = voices[i]; }
            voiceCount = alive;
            for (int i = 0; i < voiceCount; i++) newest = Math.Max(newest, voices[i]);
            if (voiceCount >= MaxVoices || now - newest < MinGapS) return false;
            voices[voiceCount++] = now;
            return true;
        }
    }
}
