using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Vintagestory.API.Common;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v052-soundtest: the live gain table of the in-game sound test (dev tool, <c>docs/DEVELOPMENT.md</c> "Sound test"). Maps a sound's
    /// BASE KEY to a gain factor (1 = unchanged): the key is the asset path without domain, the <c>sounds/</c> folder, numbered variant
    /// suffix and extension ("weapon/m1911-fire"); sounds of other domains keep their domain ("game:block/planks").
    /// <see cref="Factor"/> is 1 unless <see cref="Active"/> (a sound-test session is running AND "apply tuned volumes" is on), so
    /// players who never open the sound test hear exactly the shipped volumes. The table is process-wide static: in singleplayer the
    /// integrated server and the client share it; in multiplayer only the local client's own playback is affected (the server keeps
    /// its defaults). Reads are lock-free (copy-on-write dictionary).
    /// </summary>
    public static class SoundTuning
    {
        public const float MinGain = 0f, MaxGain = 3f;

        private static volatile Dictionary<string, float> gains = new Dictionary<string, float>();
        private static readonly ConcurrentDictionary<string, string> keyCache = new ConcurrentDictionary<string, string>();

        /// <summary>True while gains are applied to played sounds.</summary>
        public static volatile bool Active;

        /// <summary>Observer (sound-test session): called with (key, factor) every time a tuned sound is played while <see cref="Active"/>.</summary>
        public static Action<string, float> Played;

        /// <summary>
        /// Base key of a sound path or location string: "modernarsenal:sounds/weapon/m4a1-fire2.ogg" -> "weapon/m4a1-fire",
        /// "game:sounds/block/planks" -> "game:block/planks". Null for null / empty input.
        /// </summary>
        public static string Key(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            return keyCache.GetOrAdd(path, Compute);
        }

        public static string Key(AssetLocation loc) => loc == null ? null : Key(loc.ToString());

        private static string Compute(string path)
        {
            string domain = "modernarsenal", p = path;
            int colon = p.IndexOf(':');
            if (colon >= 0) { domain = p.Substring(0, colon); p = p.Substring(colon + 1); }
            if (p.StartsWith("sounds/", StringComparison.Ordinal)) p = p.Substring(7);
            if (p.EndsWith(".ogg", StringComparison.Ordinal)) p = p.Substring(0, p.Length - 4);
            p = p.TrimEnd('*');
            int end = p.Length;
            while (end > 0 && p[end - 1] >= '0' && p[end - 1] <= '9') end--;
            if (end > 0 && end < p.Length) p = p.Substring(0, end);
            return domain == "modernarsenal" ? p : domain + ":" + p;
        }

        /// <summary>Gain factor to multiply into a played sound's volume (1 while inactive or for an untuned sound).</summary>
        public static float Factor(string path)
        {
            if (!Active) return 1f;
            string key = Key(path);
            return FactorOfKey(key);
        }

        public static float Factor(AssetLocation loc) => Active && loc != null ? FactorOfKey(Key(loc)) : 1f;

        private static float FactorOfKey(string key)
        {
            if (key == null) return 1f;
            float f = gains.TryGetValue(key, out float g) ? g : 1f;
            Played?.Invoke(key, f);
            return f;
        }

        /// <summary>The stored gain of a key whether or not tuning is active (1 when none).</summary>
        public static float Get(string key) => key != null && gains.TryGetValue(key, out float g) ? g : 1f;

        public static void Set(string key, float gain)
        {
            if (string.IsNullOrEmpty(key)) return;
            gain = Math.Max(MinGain, Math.Min(MaxGain, gain));
            var copy = new Dictionary<string, float>(gains);
            if (Math.Abs(gain - 1f) < 0.0005f) copy.Remove(key); else copy[key] = gain;
            gains = copy;
        }

        public static void Replace(IDictionary<string, float> all)
        {
            var copy = new Dictionary<string, float>();
            if (all != null)
                foreach (KeyValuePair<string, float> kv in all)
                    if (!string.IsNullOrEmpty(kv.Key) && Math.Abs(kv.Value - 1f) >= 0.0005f) copy[kv.Key] = Math.Max(MinGain, Math.Min(MaxGain, kv.Value));
            gains = copy;
        }

        public static Dictionary<string, float> Snapshot() => new Dictionary<string, float>(gains);

        // ---------------------------------------------------------------- v052-loudset: layered playback above 100 %

        /// <summary>
        /// Most identical voices a layered play uses. A single Vintage Story sound is clamped to volume 1 (SoundParams.Volume and the
        /// OpenAL gain), so a gain above 100 % is played as n = ceil(volume) identical voices (same file, pitch, position, start) at
        /// volume / n each; in-phase copies add coherently (+6 dB for 2, +9.5 dB for 3), OpenAL Soft's output limiter catches overs.
        /// </summary>
        public const int MaxVoices = 3;

        /// <summary>Voices for a requested volume: 1 up to 1.0, else ceil(volume), at most <see cref="MaxVoices"/>.</summary>
        public static int Voices(float volume) => volume <= 1.0001f ? 1 : Math.Min(MaxVoices, (int)Math.Ceiling(volume - 0.0001f));

        /// <summary>Volume of each of <paramref name="voices"/> voices (volume / voices, at most 1).</summary>
        public static float VoiceVolume(float volume, int voices) => Math.Min(1f, Math.Max(0f, volume) / Math.Max(1, voices));

        /// <summary>Ideal level of a layered play relative to one voice at full volume, dB (20 log10 of the coherent sum).</summary>
        public static double LayeredDb(float volume) { int n = Voices(volume); return Db(n * VoiceVolume(volume, n)); }

        /// <summary>Observer (sound-test session): (key, played file, voices, volume per voice) for every layered play.</summary>
        public static Action<string, string, int, float> Layered;

        /// <summary>Gain as decibels (20 log10); -infinity for 0.</summary>
        public static double Db(float gain) => gain <= 0.00001f ? double.NegativeInfinity : 20.0 * Math.Log10(gain);

        public static string DbText(float gain)
        {
            double db = Db(gain);
            return double.IsNegativeInfinity(db) ? "-inf dB" : (db >= 0 ? "+" : "") + db.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " dB";
        }
    }
}
