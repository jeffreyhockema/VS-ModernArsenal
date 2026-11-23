using System;
using System.Globalization;

namespace ModernArsenal.Config
{
    /// <summary>
    /// v06r-config: the ONE sanitising helper for config numbers (server <see cref="ArsenalConfig"/>, gore, client
    /// <see cref="ArsenalClientConfig"/>). NaN or Infinity becomes the default; a negative value where the documented range starts at 0 or
    /// above is invalid and also becomes the default (decided at the review: not "0"); everything else is clamped to the range.
    /// Every corrected value is reported through <see cref="Warn"/> (one line per corrected key and load; after the correction the stored
    /// value is valid, so the next pass is silent).
    /// </summary>
    public static class ConfigSanity
    {
        /// <summary>Where warnings go. Set to the logger at start (server and client); a no-op by default (tests replace it).</summary>
        public static Action<string> Warn = _ => { };

        public static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        /// <summary>M203 / M79 reload seconds: base x ReloadTimeMult, never below 0.05 s (an instant reload) and never NaN (the base is used then).</summary>
        public static float ReloadSeconds(float baseSeconds, float mult)
        {
            float s = baseSeconds * mult;
            if (!IsFinite(s)) s = baseSeconds;
            return Math.Max(0.05f, s);
        }

        /// <summary>The sanitised value without any logging.</summary>
        public static float Fix(float v, float lo, float hi, float def, bool negativeIsInvalid = true)
        {
            if (!IsFinite(v) || (negativeIsInvalid && lo >= 0f && v < 0f)) return def;
            return Math.Max(lo, Math.Min(hi, v));
        }

        /// <summary>Sanitises <paramref name="v"/> and logs when it had to be changed. <paramref name="name"/> is the config key.</summary>
        public static float Float(string name, float v, float lo, float hi, float def, bool negativeIsInvalid = true)
        {
            float r = Fix(v, lo, hi, def, negativeIsInvalid);
            if (!r.Equals(v)) Report(name, Show(v), Show(lo) + ".." + Show(hi), Show(r));
            return r;
        }

        public static int Int(string name, int v, int lo, int hi, int def, bool negativeIsInvalid = false)
        {
            int r = negativeIsInvalid && lo >= 0 && v < 0 ? def : Math.Max(lo, Math.Min(hi, v));
            if (r != v) Report(name, v.ToString(CultureInfo.InvariantCulture), lo + ".." + hi, r.ToString(CultureInfo.InvariantCulture));
            return r;
        }

        public static void Report(string name, string was, string range, string now)
        {
            try { Warn?.Invoke(string.Format(CultureInfo.InvariantCulture, "[ModernArsenal] Config: {0} = {1} is not valid (allowed {2}); using {3}.", name, was, range, now)); }
            catch (Exception) { }
        }

        public static string Show(float f)
        {
            if (float.IsNaN(f)) return "NaN";
            if (float.IsPositiveInfinity(f)) return "Infinity";
            if (float.IsNegativeInfinity(f)) return "-Infinity";
            return f.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
