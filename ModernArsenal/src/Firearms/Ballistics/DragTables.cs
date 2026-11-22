using System;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>Standard projectile drag function of a load: G1 (flat base, sporting / pistol / shot) or G7 (long boat-tail, modern rifle).</summary>
    public enum DragModel : byte
    {
        G1 = 1,
        G7 = 7,
    }

    /// <summary>
    /// The standard G1 and G7 drag tables: drag coefficient (Cd) of the standard projectile against Mach number.
    ///
    /// SOURCE: the US Army Ballistic Research Laboratory (BRL, Aberdeen Proving Ground) standard drag functions, in the tabulation
    /// distributed with JBM Ballistics and the open-source py-ballisticcalc library (py_ballisticcalc/drag_tables.py, TableG1 / TableG7,
    /// github.com/o-murphy/py-ballisticcalc), which is itself checked against JBM. See also R. L. McCoy, "Modern Exterior Ballistics"
    /// (Schiffer, 1999), ch. 2, and B. Litz, "Applied Ballistics for Long Range Shooting", appendix (G7). The numbers are copied
    /// verbatim (do not edit them by hand); a ballistic coefficient (BC, lb/in^2) from loads.json scales them as in every point-mass solver:
    /// <c>a_drag = rho * Cd(M) * v^2 * pi / (8 * 703.0696 kg/m^2 * BC)</c> (the standard projectile is 1 lb, 1 in).
    ///
    /// Pure arithmetic only (no transcendental functions) so the server and every client compute bit-identical values.
    /// </summary>
    public static class DragTables
    {
        /// <summary>G1: Mach numbers (79 points).</summary>
        public static readonly double[] G1Mach =
        {
            0.00, 0.05, 0.10, 0.15, 0.20, 0.25, 0.30, 0.35, 0.40, 0.45, 0.50, 0.55, 0.60, 0.70, 0.725, 0.75, 0.775, 0.80, 0.825, 0.85,
            0.875, 0.90, 0.925, 0.95, 0.975, 1.0, 1.025, 1.05, 1.075, 1.10, 1.125, 1.15, 1.20, 1.25, 1.30, 1.35, 1.40, 1.45, 1.50, 1.55,
            1.60, 1.65, 1.70, 1.75, 1.80, 1.85, 1.90, 1.95, 2.00, 2.05, 2.10, 2.15, 2.20, 2.25, 2.30, 2.35, 2.40, 2.45, 2.50, 2.60, 2.70,
            2.80, 2.90, 3.00, 3.10, 3.20, 3.30, 3.40, 3.50, 3.60, 3.70, 3.80, 3.90, 4.00, 4.20, 4.40, 4.60, 4.80, 5.00
        };

        /// <summary>G1: drag coefficient at the Mach number of the same index.</summary>
        public static readonly double[] G1Cd =
        {
            0.2629, 0.2558, 0.2487, 0.2413, 0.2344, 0.2278, 0.2214, 0.2155, 0.2104, 0.2061, 0.2032, 0.2020, 0.2034, 0.2165, 0.2230, 0.2313,
            0.2417, 0.2546, 0.2706, 0.2901, 0.3136, 0.3415, 0.3734, 0.4084, 0.4448, 0.4805, 0.5136, 0.5427, 0.5677, 0.5883, 0.6053, 0.6191,
            0.6393, 0.6518, 0.6589, 0.6621, 0.6625, 0.6607, 0.6573, 0.6528, 0.6474, 0.6413, 0.6347, 0.6280, 0.6210, 0.6141, 0.6072, 0.6003,
            0.5934, 0.5867, 0.5804, 0.5743, 0.5685, 0.5630, 0.5577, 0.5527, 0.5481, 0.5438, 0.5397, 0.5325, 0.5264, 0.5211, 0.5168, 0.5133,
            0.5105, 0.5084, 0.5067, 0.5054, 0.5040, 0.5030, 0.5022, 0.5016, 0.5010, 0.5006, 0.4998, 0.4995, 0.4992, 0.4990, 0.4988
        };

        /// <summary>G7: Mach numbers (84 points).</summary>
        public static readonly double[] G7Mach =
        {
            0.00, 0.05, 0.10, 0.15, 0.20, 0.25, 0.30, 0.35, 0.40, 0.45, 0.50, 0.55, 0.60, 0.65, 0.70, 0.725, 0.75, 0.775, 0.80, 0.825,
            0.85, 0.875, 0.90, 0.925, 0.95, 0.975, 1.0, 1.025, 1.05, 1.075, 1.10, 1.125, 1.15, 1.20, 1.25, 1.30, 1.35, 1.40, 1.50, 1.55,
            1.60, 1.65, 1.70, 1.75, 1.80, 1.85, 1.90, 1.95, 2.00, 2.05, 2.10, 2.15, 2.20, 2.25, 2.30, 2.35, 2.40, 2.45, 2.50, 2.55, 2.60,
            2.65, 2.70, 2.75, 2.80, 2.85, 2.90, 2.95, 3.00, 3.10, 3.20, 3.30, 3.40, 3.50, 3.60, 3.70, 3.80, 3.90, 4.00, 4.20, 4.40, 4.60,
            4.80, 5.00
        };

        /// <summary>G7: drag coefficient at the Mach number of the same index.</summary>
        public static readonly double[] G7Cd =
        {
            0.1198, 0.1197, 0.1196, 0.1194, 0.1193, 0.1194, 0.1194, 0.1194, 0.1193, 0.1193, 0.1194, 0.1193, 0.1194, 0.1197, 0.1202, 0.1207,
            0.1215, 0.1226, 0.1242, 0.1266, 0.1306, 0.1368, 0.1464, 0.1660, 0.2054, 0.2993, 0.3803, 0.4015, 0.4043, 0.4034, 0.4014, 0.3987,
            0.3955, 0.3884, 0.3810, 0.3732, 0.3657, 0.3580, 0.3440, 0.3376, 0.3315, 0.3260, 0.3209, 0.3160, 0.3117, 0.3078, 0.3042, 0.3010,
            0.2980, 0.2951, 0.2922, 0.2892, 0.2864, 0.2835, 0.2807, 0.2779, 0.2752, 0.2725, 0.2697, 0.2670, 0.2643, 0.2615, 0.2588, 0.2561,
            0.2533, 0.2506, 0.2479, 0.2451, 0.2424, 0.2368, 0.2313, 0.2258, 0.2205, 0.2154, 0.2106, 0.2060, 0.2017, 0.1975, 0.1935, 0.1861,
            0.1793, 0.1730, 0.1672, 0.1618
        };

        /// <summary>pi / (8 * 703.0696): converts a BC in lb/in^2 to the SI drag constant (multiply by rho, divide by BC).</summary>
        public static readonly double BcToSi = Math.PI / (8.0 * (0.45359237 / 0.00064516));

        /// <summary>Linear interpolation in the table of <paramref name="model"/> (clamped to the table ends).</summary>
        public static double Cd(DragModel model, double mach)
        {
            double[] xs, ys;
            if (model == DragModel.G7) { xs = G7Mach; ys = G7Cd; }
            else { xs = G1Mach; ys = G1Cd; }
            if (!(mach > xs[0])) return ys[0];   // also NaN
            int last = xs.Length - 1;
            if (mach >= xs[last]) return ys[last];
            int lo = 0, hi = last;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (xs[mid] <= mach) lo = mid; else hi = mid;
            }
            double t = (mach - xs[lo]) / (xs[hi] - xs[lo]);
            return ys[lo] + (ys[hi] - ys[lo]) * t;
        }

        /// <summary>"G7" / "g7" -> G7, anything else G1.</summary>
        public static DragModel Parse(string name)
            => name != null && name.Trim().Equals("G7", StringComparison.OrdinalIgnoreCase) ? DragModel.G7 : DragModel.G1;
    }
}
