using System;
using System.Collections.Generic;

namespace ModernArsenal.Audio
{
    /// <summary>Which recording family a gun's shot belongs to (distant variant and ear-ring loudness).</summary>
    public enum GunSoundClass { Pistol, Rifle, Heavy }

    /// <summary>What a listener hears of a remote shot.</summary>
    public enum ShotAudibility { Silent, Close, Distant }

    /// <summary>
    /// v052-trim: what <c>HearingClient.PlayShot</c> actually played of a remote shot: the layer, the delay it was started after (ms; 0 = at once)
    /// and the direct sound's linear gain at the listener (packet volume x the layer's curve gain at the distance). The terrain echoes are timed and
    /// capped from it.
    /// </summary>
    public readonly struct ShotPlayback
    {
        public readonly ShotAudibility Layer;
        public readonly int DelayMs;
        public readonly float Gain;
        public ShotPlayback(ShotAudibility layer, int delayMs, float gain) { Layer = layer; DelayMs = delayMs; Gain = gain; }
        public static readonly ShotPlayback Silent = new ShotPlayback(ShotAudibility.Silent, 0, 0f);
    }

    /// <summary>
    /// v06-audio: pure rules of the hearing system (no game objects, unit-tested): sound class of a gun, how loud its report rings the
    /// ears, near range, distant range and the speed-of-sound delay. Server and client both use it.
    /// </summary>
    public static class GunAcoustics
    {
        /// <summary>Speed of sound in air at about 20 C (m/s); one block is one metre.</summary>
        public const float SpeedOfSound = 343f;
        /// <summary>Longest delay ever scheduled (ms); a 320 m shot needs 933 ms.</summary>
        public const int MaxDelayMs = 3000;
        /// <summary>Cap of the distant layer's curve range (blocks; its rolloff and reference come from it). v052-gunfire: no longer the
        /// audible end, which is <see cref="AudibleEnd"/> (up to <see cref="MaxAudibleDistance"/>).</summary>
        public const float MaxDistantRange = 320f;
        /// <summary>The close sound plays up to this fraction of the gun's sound range; beyond it the distant variant takes over.</summary>
        public const float NearFraction = 0.85f;

        public const string DistantPistol = "modernarsenal:sounds/weapon/distant-pistol";
        public const string DistantRifle = "modernarsenal:sounds/weapon/distant-rifle";
        public const string DistantHeavy = "modernarsenal:sounds/weapon/distant-heavy";

        /// <summary>Pistols and SMGs: dull pop; rifles, shotguns, LMG, .308 sniper: rolling crack; Barrett (.50 BMG) and launchers: deep boom.</summary>
        public static GunSoundClass ClassOf(string category, string caliber, bool hasProjectile)
        {
            if (hasProjectile || string.Equals(caliber, "50bmg", StringComparison.OrdinalIgnoreCase)) return GunSoundClass.Heavy;
            if (string.Equals(caliber, "22lr", StringComparison.OrdinalIgnoreCase)) return GunSoundClass.Pistol;   // v06g-gunpack: a .22 LR carbine is a dull pop from afar
            switch (category)
            {
                case "pistol":
                case "smg": return GunSoundClass.Pistol;
                default: return GunSoundClass.Rifle;
            }
        }

        public static string DistantPath(GunSoundClass c) => c == GunSoundClass.Pistol ? DistantPistol : c == GunSoundClass.Rifle ? DistantRifle : DistantHeavy;

        /// <summary>
        /// Loudness 0..1 of the report for ear ringing: pistol .35, SMG .4, rifle .65, shotgun .7, sniper .85, Barrett and launchers 1.
        /// (Peak levels of real reports: .22 about 140 dB SPL, 9 mm 160, 5.56 rifle 165, .50 BMG and rockets 170+; the scale is perceptual, not linear.)
        /// </summary>
        public static float RingLoudness(string category, string caliber, bool hasProjectile)
        {
            // v06-integration: the 40 mm launchers (M79, M203) are low-pressure "thoomp" guns, quieter than a rifle (their fire sound is levelled below the rifle class too)
            if (string.Equals(caliber, "40mm", StringComparison.OrdinalIgnoreCase)) return 0.5f;
            if (hasProjectile || string.Equals(caliber, "50bmg", StringComparison.OrdinalIgnoreCase)) return 1f;
            if (string.Equals(caliber, "22lr", StringComparison.OrdinalIgnoreCase)) return 0.3f;   // v06g-gunpack: rimfire, about 140 dB (the pistol is .35)
            switch (category)
            {
                case "pistol": return 0.35f;
                case "smg": return 0.4f;
                case "shotgun": return 0.7f;
                case "sniper": return 0.85f;
                default: return 0.65f;
            }
        }

        /// <summary>Close-layer range in curve units (blocks before the v052-gunfire stretch): pistol 64 -> 54, rifle 128 -> 109, sniper 160 -> 136.
        /// The listener distance of the hand-over is this times <see cref="DistanceStretch"/> (<see cref="HandOver"/>).</summary>
        public static float NearRange(float soundRange) => Math.Max(8f, soundRange * NearFraction);

        /// <summary>Audible range of the distant variant: the close range times <paramref name="mult"/> (about 2.5), capped.</summary>
        public static float DistantRange(float soundRange, float mult)
        {
            if (!(mult > 1f)) return soundRange;
            return Math.Min(MaxDistantRange, Math.Max(soundRange, soundRange * Math.Min(mult, 4f)));
        }

        // ------------------------------------------------------------------ v052-gunfire: the distance curve of gunfire

        /// <summary>
        /// Distance stretch of every gunfire sound (close, suppressed, distant): gain_new(d) = gain_old(d / stretch), i.e. the level at 100 m is
        /// the old level at 30 m, at 33 m the old 10 m. With the engine's exponent model that is exact for a source with the SAME rolloff
        /// (the same SoundParams.Range) and a reference distance times the stretch, cut off at the range times the stretch.
        /// </summary>
        public const float DistanceStretch = 10f / 3f;

        /// <summary>Furthest a gunshot is heard (blocks, any layer): bounds the packet fan-out and the speed-of-sound delay (1.9 s).</summary>
        public const float MaxAudibleDistance = 640f;

        /// <summary>Sanity cap of a remote shot's close range from the packet (the largest category range, sniper / launcher). Was 128 before
        /// v052-gunfire, which gave other players' sniper, Barrett and RPG shots a different curve from the shooter's own.</summary>
        public const float MaxCloseRange = 160f;

        /// <summary>The engine's rolloff for a sound range (LoadedSoundNative: -ln(0.01) / ln(Range)).</summary>
        public static float EngineRolloff(float range) => (float)(-Math.Log(0.009999999776482582) / Math.Log(Math.Max(1.001f, range)));

        /// <summary>The engine's reference distance when SoundParams.ReferenceDistance is left at its default 3: max(3, sqrt(range) - 2).</summary>
        public static float EngineReference(float range) => (float)Math.Max(3.0, Math.Pow(range, 0.5) - 2.0);

        /// <summary>Linear gain of the OLD path: PlaySoundAt(range) (exponent distance clamped, skipped beyond range).</summary>
        public static double EngineGain(float range, double d)
        {
            if (d > range) return 0;
            double r = EngineReference(range);
            return Math.Pow(Math.Max(d, r) / r, -EngineRolloff(range));
        }

        /// <summary>The SoundParams of one gunfire voice: Range (sets the rolloff), ReferenceDistance (never the engine default 3) and the audible end.</summary>
        public readonly struct GunfireCurve
        {
            public readonly float Range, ReferenceDistance, End;
            public GunfireCurve(float range, float referenceDistance, float end) { Range = range; ReferenceDistance = referenceDistance; End = end; }
            public float Rolloff => EngineRolloff(Range);
            public override string ToString() => string.Format(System.Globalization.CultureInfo.InvariantCulture, "range {0:0} (rolloff {1:0.000}), ref {2:0.0} m, end {3:0} m", Range, Rolloff, ReferenceDistance, End);
        }

        /// <summary>
        /// The stretched curve of a gunfire sound with the given (gameplay) sound range: same rolloff, reference x stretch, audible to
        /// range x stretch (at most <see cref="MaxAudibleDistance"/>). <paramref name="trimDb"/> moves the whole curve up or down beyond its
        /// reference distance by scaling the reference (exact for d &gt;= reference; used for the distant layer's hand-over match).
        /// </summary>
        public static GunfireCurve Curve(float range, float trimDb = 0f)
        {
            range = Math.Max(4f, range);
            float k = EngineRolloff(range);
            double r = EngineReference(range) * DistanceStretch * Math.Pow(10.0, trimDb / (20.0 * k));
            return new GunfireCurve(range, (float)r, AudibleEnd(range));
        }

        /// <summary>Listener distance up to which a sound of this range is played (range x stretch, capped).</summary>
        public static float AudibleEnd(float range) => Math.Min(MaxAudibleDistance, Math.Max(4f, range) * DistanceStretch);

        /// <summary>Linear gain of the NEW path at listener distance <paramref name="d"/> (0 beyond the end).</summary>
        public static double Gain(GunfireCurve c, double d)
        {
            if (d > c.End) return 0;
            return Math.Pow(Math.Max(d, c.ReferenceDistance) / c.ReferenceDistance, -c.Rolloff);
        }

        /// <summary>Listener distance of the close-to-distant hand-over for a packet's near range and close range.</summary>
        public static float HandOver(float nearRange, float closeRange) => Math.Min(nearRange, closeRange) * DistanceStretch;

        /// <summary>
        /// Per-gun trim (dB) of the distant layer so the near-to-distant step at the hand-over stays within 2 dB (measured file levels,
        /// <c>node tools/soundsrc/gunfire-curve.js --check</c>; docs/reports/v052-gunfire.md). Keyed by the close fire sound's base path.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, float> DistantTrims = new Dictionary<string, float>
        {
            { "weapon/m79-fire", -4.0f },   // the M79 / M203 thoomp (baked to the pistol level) is louder than the rolling distant crack it hands over to
            { "weapon/m9-fire", -2.0f },    // the quietest pistol report handing over to the distant pop
            { "weapon/marlin39a-fire", -4.5f },   // the .22 (baked 1.5 LU under the pistols) hands over to the pistols' distant pop
            { "weapon/rpg7-fire", 4.5f },   // the launch is far louder than any distant boom (was -3.2 dB before, -4.7 after the bake)
        };

        /// <summary>The distant trim (dB) for a close fire sound path ("modernarsenal:sounds/weapon/m79-fire" or a base key); 0 when none.</summary>
        public static float DistantTrimDb(string closePath)
        {
            if (string.IsNullOrEmpty(closePath)) return 0f;
            string p = closePath;
            int colon = p.IndexOf(':');
            if (colon >= 0) p = p.Substring(colon + 1);
            if (p.StartsWith("sounds/", StringComparison.Ordinal)) p = p.Substring(7);
            p = p.TrimEnd('*');
            return DistantTrims.TryGetValue(p, out float t) ? t : 0f;
        }

        /// <summary>Below this many ms the distant layer is started at once instead of through a callback.</summary>
        public const int MinScheduledDelayMs = 30;

        /// <summary>
        /// v052-trim: the delay (ms) <c>HearingClient.PlayShot</c> starts a layer after: the close layer at once, the distant layer after the speed-of-sound
        /// delay (none with the delay off, <paramref name="soundSpeed"/> 0, or below <see cref="MinScheduledDelayMs"/>).
        /// </summary>
        public static int LayerDelayMs(ShotAudibility layer, double distance, float soundSpeed)
        {
            if (layer != ShotAudibility.Distant) return 0;
            int d = DelayMs(distance, soundSpeed);
            return d < MinScheduledDelayMs ? 0 : d;
        }

        /// <summary>Travel time of sound over <paramref name="distance"/> blocks in ms (0 when the delay is off).</summary>
        public static int DelayMs(double distance, float speed)
        {
            if (!(speed > 1f) || !(distance > 0)) return 0;
            double ms = distance / speed * 1000.0;
            return (int)Math.Min(MaxDelayMs, ms);
        }

        /// <summary>
        /// Which sound a listener at <paramref name="distance"/> gets. <paramref name="nearRange"/> &lt;= 0 means the shot has no distant variant
        /// (suppressed, option off): then only the close sound within <paramref name="closeRange"/>.
        /// </summary>
        public static ShotAudibility Choose(double distance, float closeRange, float nearRange, float distantRange)
        {
            if (nearRange <= 0f) return distance <= closeRange ? ShotAudibility.Close : ShotAudibility.Silent;
            if (distance <= nearRange) return ShotAudibility.Close;
            return distance <= distantRange ? ShotAudibility.Distant : ShotAudibility.Silent;
        }
    }
}
