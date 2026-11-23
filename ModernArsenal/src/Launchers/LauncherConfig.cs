using System;

namespace ModernArsenal.Launchers
{
    /// <summary>
    /// v06-launchers: server options of the 40 mm launchers (the "Launchers" block of ModConfig/modernarsenal.json, synced with the rest).
    /// DisabledGuns also accepts "m79" and "m203".
    /// </summary>
    public class LauncherConfig
    {
        /// <summary>Master switch: false = neither the M79 nor the M203 can fire (the M203 can still be fitted; its GL mode refuses).</summary>
        public bool Enabled = true;
        /// <summary>Multiplies the blast, contact and dud damage of 40 mm grenades (on top of GlobalDamageMult; blast damage also takes ExplosionDamageMult, contact and dud damage do not).</summary>
        public float DamageMult = 1f;
        /// <summary>Multiplies the crater (destruction) radius of an M406 (block damage still follows ExplosionBlockDamage).</summary>
        public float BlockDamageRadiusMult = 1f;
        /// <summary>Fuze arming distance, metres (M406 / M551: 14-27 m). Inside it the round does not explode: it hits and breaks.</summary>
        public float ArmingMinM = 14f;
        public float ArmingMaxM = 27f;

        public LauncherConfig Sanitize()
        {
            DamageMult = Clamp(DamageMult, 0f, 10f, 1f);
            BlockDamageRadiusMult = Clamp(BlockDamageRadiusMult, 0f, 3f, 1f);
            ArmingMinM = Clamp(ArmingMinM, 0f, 100f, 14f);
            ArmingMaxM = Clamp(ArmingMaxM, 0f, 100f, 27f);
            if (ArmingMaxM < ArmingMinM) ArmingMaxM = ArmingMinM;
            return this;
        }

        private static float Clamp(float v, float lo, float hi, float def) => float.IsNaN(v) || float.IsInfinity(v) ? def : Math.Max(lo, Math.Min(hi, v));
    }
}
