using System;

namespace ModernArsenal.Audio
{
    /// <summary>Which recording family a gun's shot belongs to (distant variant and ear-ring loudness).</summary>
    public enum GunSoundClass { Pistol, Rifle, Heavy }

    /// <summary>What a listener hears of a remote shot.</summary>
    public enum ShotAudibility { Silent, Close, Distant }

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
        /// <summary>Hard cap of the distant audible range (blocks): keeps the packet fan-out bounded.</summary>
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

        /// <summary>Range (blocks) within which the close sound is used: pistol 64 -> 54, rifle 128 -> 109, sniper 160 -> 136 (the client caps the close range at 128; v051-loud ranges).</summary>
        public static float NearRange(float soundRange) => Math.Max(8f, soundRange * NearFraction);

        /// <summary>Audible range of the distant variant: the close range times <paramref name="mult"/> (about 2.5), capped.</summary>
        public static float DistantRange(float soundRange, float mult)
        {
            if (!(mult > 1f)) return soundRange;
            return Math.Min(MaxDistantRange, Math.Max(soundRange, soundRange * Math.Min(mult, 4f)));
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
