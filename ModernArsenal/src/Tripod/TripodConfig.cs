using System;

namespace ModernArsenal.Tripod
{
    /// <summary>
    /// Server options of the tripod (ArsenalConfig.Tripod, synced to clients with the rest of the config). Every getter clamps, so a
    /// hand-edited file can never produce NaN or absurd limits.
    /// </summary>
    public class TripodConfig
    {
        /// <summary>Off: tripods can still be placed, broken and emptied, but nobody can mount a gun on one or man it.</summary>
        public bool Enabled = true;
        /// <summary>Spread on the tripod relative to shoulder fire (hip and ADS cones and bloom). 0.35 by default.</summary>
        public float SpreadMult = 0.35f;
        /// <summary>Camera recoil on the tripod relative to shoulder fire. 0.3 by default.</summary>
        public float RecoilMult = 0.3f;
        /// <summary>Half traverse in degrees (M192: 900 mils total = +-25.3).</summary>
        public float TraverseDeg = TripodArc.DefaultTraverseDeg;
        /// <summary>Elevation / depression limits in degrees (M192: 510 mils total, split +17.4 / -11.25).</summary>
        public float ElevationDeg = TripodArc.DefaultElevationDeg;
        public float DepressionDeg = TripodArc.DefaultDepressionDeg;

        internal static readonly TripodConfig Defaults = new TripodConfig();

        private static float C(float v, float lo, float hi, float def) => float.IsNaN(v) || float.IsInfinity(v) ? def : Math.Max(lo, Math.Min(hi, v));

        public float Spread => C(SpreadMult, 0.05f, 2f, 0.35f);
        public float Recoil => C(RecoilMult, 0f, 2f, 0.3f);

        public TripodArc ArcFor(double centreYaw) =>
            new TripodArc(centreYaw, C(TraverseDeg, 1f, 90f, TripodArc.DefaultTraverseDeg), C(ElevationDeg, 0f, 60f, TripodArc.DefaultElevationDeg),
                C(DepressionDeg, 0f, 60f, TripodArc.DefaultDepressionDeg));

        /// <summary>The current config's tripod section (never null).</summary>
        public static TripodConfig Current => Config.ArsenalConfig.Current?.Tripod ?? Defaults;
    }
}
