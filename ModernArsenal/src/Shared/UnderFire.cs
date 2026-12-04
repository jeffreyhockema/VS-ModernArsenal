using System;
using Vintagestory.API.Common;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v052-underfire: the pure rules of the "under fire" pack, kept free of game state so they are unit tested.
    /// (1) Suppression: a 0..1 value that builds when someone else's bullet passes close or an explosion goes off near the player and
    /// decays with a 3 s half-life; it only drives client visuals (a vignette and a short camera flinch), never spread or real aim.
    /// (2) Close impacts: which bullet strikes throw fragments at the player, and the per-second caps.
    /// (3) Brass by surface: which landing sound a case gets from the block it lands on, and the voice gate that keeps full auto
    /// and belt-fed guns from stacking dozens of voices.
    /// </summary>
    public static class Suppression
    {
        public const double HalfLifeS = 3.0;
        /// <summary>A bullet passing within this distance (m) of the head suppresses; the effect fades to nothing at the edge.</summary>
        public const double PassRadius = 3.0;
        public const float MaxFlinchDeg = 1.5f;
        public const double FlinchSeconds = 0.25, FlinchRiseSeconds = 0.04;
        /// <summary>At most this many flinches a second (a burst keeps the vignette but not a machine-gun shake).</summary>
        public const double MinFlinchGapS = 0.18;

        /// <summary>The value after <paramref name="dt"/> seconds of decay (half-life 3 s).</summary>
        public static float Decay(float value, float dt)
        {
            if (!(value > 0f)) return 0f;
            if (!(dt > 0f)) return value;
            float v = value * (float)Math.Pow(0.5, dt / HalfLifeS);
            return v < 0.002f ? 0f : v;
        }

        /// <summary>Several sources saturate instead of adding up past 1.</summary>
        public static float Combine(float value, float add)
        {
            value = Clamp01(value); add = Clamp01(add);
            return 1f - (1f - value) * (1f - add);
        }

        /// <summary>How much a bullet of this caliber class suppresses (a pistol round less than a rifle round, a .50 BMG most; one buckshot pellet barely).</summary>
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

        /// <summary>What one bullet passing <paramref name="missDist"/> m from the head adds: about 0.3 for a rifle round at arm's length, less further out, 0 beyond 3 m.</summary>
        public static float PassAmount(CaliberClass c, double missDist)
        {
            if (!(missDist < PassRadius)) return 0f;
            double k = 1.0 - Math.Max(0.0, missDist) / PassRadius;
            return Clamp01((float)(0.30 * CaliberWeight(c) * Math.Pow(k, 1.3)));
        }

        /// <summary>
        /// What a blast adds, by the distance to it relative to its injure radius: full-ish inside the injure radius, fading to nothing
        /// six blocks (or twice the injure radius) beyond it; half as much without line of sight (around a corner).
        /// </summary>
        public static float BlastAmount(double dist, double injureRadius, bool lineOfSight)
        {
            double inj = Math.Max(0.0, injureRadius);
            double span = Math.Max(6.0, inj * 2.0);
            double a;
            if (dist <= inj) a = 0.9;
            else if (dist >= inj + span) a = 0.0;
            else a = 0.9 * Math.Pow(1.0 - (dist - inj) / span, 1.3);
            if (!lineOfSight) a *= 0.5;
            return Clamp01((float)a);
        }

        /// <summary>Farthest a blast can matter (m): the server only looks at players this close.</summary>
        public static double BlastReach(double injureRadius) => Math.Max(0.0, injureRadius) * 3.0 + 6.0;

        /// <summary>
        /// Peak camera flinch (degrees, 0 to 1.5) of one event of strength <paramref name="amount"/>: scaled by the SuppressionEffect and
        /// CameraShakeIntensity settings and eased while aiming (a scope magnifies the kick).
        /// </summary>
        public static float FlinchDegrees(float amount, float effect, float shake, float adsT)
        {
            if (!(amount > 0f)) return 0f;
            float e = Clamp01(float.IsNaN(effect) ? 1f : effect), s = Clamp01(float.IsNaN(shake) ? 1f : shake);
            float ads = 1f - 0.65f * Clamp01(adsT);
            float deg = (0.35f + 1.15f * Clamp01(amount)) * e * s * ads;
            return Math.Min(MaxFlinchDeg, Math.Max(0f, deg));
        }

        /// <summary>The flinch's shape over its 0.25 s: a quick rise to 1 (0.04 s) and an eased return to 0; 0 outside the window.</summary>
        public static float FlinchCurve(double t)
        {
            if (!(t > 0.0) || t >= FlinchSeconds) return 0f;
            if (t < FlinchRiseSeconds) { double u = t / FlinchRiseSeconds; return (float)(u * u * (3 - 2 * u)); }
            double w = (t - FlinchRiseSeconds) / (FlinchSeconds - FlinchRiseSeconds);
            return (float)(0.5 * (1.0 + Math.Cos(Math.PI * w)));
        }

        /// <summary>Peak opacity of the dark edge vignette for a suppression value (0.65 at full effect and full suppression).</summary>
        public static float VignetteAlpha(float value, float effect, bool reducedFlash)
        {
            float a = 0.65f * Clamp01(value) * Clamp01(float.IsNaN(effect) ? 1f : effect);
            return reducedFlash ? a * 0.7f : a;
        }

        /// <summary>Peak opacity of the grey edge layer that desaturates the screen edges a little (0.28 at full effect and full suppression).</summary>
        public static float DesaturateAlpha(float value, float effect, bool reducedFlash) => VignetteAlpha(value, effect, reducedFlash) * (0.28f / 0.65f);

        /// <summary>The value shown on screen follows the real one: it rises in 0.12 s (0.45 s with ReducedFlash) and falls with the decay itself.</summary>
        public static float Shown(float shown, float target, float dt, bool reducedFlash)
        {
            if (target <= shown) return target;
            float rate = reducedFlash ? 1f / 0.45f : 1f / 0.12f;
            return Math.Min(target, shown + rate * dt);
        }

        /// <summary>
        /// Closest approach of the segment a to b to the point e (all in m): <c>u</c> is the position along the segment (0..1, clamped) and the
        /// result the distance. The shot of an instant (non-simulated) bullet is the segment from the muzzle to where it ended.
        /// </summary>
        public static double SegmentDistance(double ax, double ay, double az, double bx, double by, double bz, double ex, double ey, double ez, out double u)
        {
            double dx = bx - ax, dy = by - ay, dz = bz - az, len2 = dx * dx + dy * dy + dz * dz;
            u = len2 < 1e-9 ? 0.0 : ((ex - ax) * dx + (ey - ay) * dy + (ez - az) * dz) / len2;
            u = Math.Min(1.0, Math.Max(0.0, u));
            double cx = ax + dx * u, cy = ay + dy * u, cz = az + dz * u;
            return Math.Sqrt((ex - cx) * (ex - cx) + (ey - cy) * (ey - cy) + (ez - cz) * (ez - cz));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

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

    /// <summary>Close impacts: which bullet strikes near the player throw fragments and snap.</summary>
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

        /// <summary>Volume factor of the snap by caliber class (a pistol round snaps less than a rifle round).</summary>
        public static float SnapVolume(CaliberClass c, int pelletsInShot) =>
            Math.Min(1.2f, 0.45f * Suppression.CaliberWeight(c)) * (pelletsInShot > 4 ? 0.6f : 1f);
    }

    /// <summary>The landing sound classes of an ejected case or hull.</summary>
    public enum BrassSurface : byte { Hard, Wood, Soft, Water }

    /// <summary>Brass by surface: the surface class of a block material and the voice gate for fast-firing guns.</summary>
    public static class BrassRules
    {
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
