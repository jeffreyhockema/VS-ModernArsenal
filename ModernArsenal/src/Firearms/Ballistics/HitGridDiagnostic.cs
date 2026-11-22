using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using ModernArsenal.Gore.Body;

namespace ModernArsenal.Firearms.Ballistics
{
    /// <summary>
    /// v0.5 diagnostic (pure math): a regular grid of parallel rays from 7 directions at one prepared body, each tested the 0.4 way
    /// (selection box, headshot = top 20 % of the box or +-0.3 of the eye height) and the precise way (<see cref="EntityHitTest.Narrow"/>,
    /// headshot = the model's head zone). Used by <c>/arsenal hittest</c> (live pose) and the unit tests (rest pose).
    /// </summary>
    internal sealed class HitGridDiagnostic
    {
        public sealed class DirStats
        {
            public string Name;
            public int Rays;
            /// <summary>Rays crossing the selection box: what counted as a hit before 0.5.</summary>
            public int BoxHits;
            /// <summary>Rays striking the model exactly / only within the forgiveness margin.</summary>
            public int ModelHits, MarginHits;
            /// <summary>Box hits that miss the model (they now fly on), model hits outside the selection box (now hittable).</summary>
            public int Rejected, OutsideBox;
            /// <summary>Headshots: by the box rule (on box hits), by part (on model hits), box-rule headshots that are not head hits.</summary>
            public int BoxHeads, PartHeads, FalseBoxHeads;
            public readonly Dictionary<string, int> Parts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        public double MicrosPerTest;
        public int Tests;

        /// <param name="sx1">selection box (relative to entity.Pos)</param>
        /// <param name="eye">eye height (the box rule's second test)</param>
        public List<DirStats> Run(BodyShapeInfo info, ElementRaycast ray, bool[] skip, double sx1, double sy1, double sz1, double sx2, double sy2, double sz2, double eye, double yaw, int n, float margin)
        {
            var res = new List<DirStats>();
            double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
            var dirs = new List<(string, double, double, double)>
            {
                ("front", -fx, 0, -fz), ("back", fx, 0, fz), ("left", -fz, 0, fx), ("right", fz, 0, -fx),
                ("top", 0, -1, 0), ("front-high", -fx * 0.8, -0.6, -fz * 0.8), ("rear-quarter", (fx - fz) * 0.66, -0.35, (fz + fx) * 0.66),
            };
            n = Math.Max(2, n);
            double cx = (sx1 + sx2) * 0.5, cy = (sy1 + sy2) * 0.5, cz = (sz1 + sz2) * 0.5;
            // the grid covers the selection box and a margin around it (the model may stick out of the box)
            double diag = Math.Sqrt((sx2 - sx1) * (sx2 - sx1) + (sy2 - sy1) * (sy2 - sy1) + (sz2 - sz1) * (sz2 - sz1)) + 0.6;
            double ysize = sy2 - sy1;
            long ticks = 0;
            Tests = 0;
            foreach ((string name, double ddx, double ddy, double ddz) in dirs)
            {
                double dx = ddx, dy = ddy, dz = ddz;
                BodyMath.Normalize(ref dx, ref dy, ref dz);
                double ux, uy, uz;
                if (Math.Abs(dy) > 0.9) { ux = 1; uy = 0; uz = 0; } else { ux = -dz; uy = 0; uz = dx; }
                BodyMath.Normalize(ref ux, ref uy, ref uz);
                double vx = dy * uz - dz * uy, vy = dz * ux - dx * uz, vz = dx * uy - dy * ux;
                var st = new DirStats { Name = name };
                double half = diag * 0.5;
                for (int a = 0; a < n; a++)
                    for (int c = 0; c < n; c++)
                    {
                        double su = -half + (a + 0.5) * (2 * half / n), sv = -half + (c + 0.5) * (2 * half / n);
                        double ox = cx + ux * su + vx * sv - dx * (diag + 2), oy = cy + uy * su + vy * sv - dy * (diag + 2), oz = cz + uz * su + vz * sv - dz * (diag + 2);
                        st.Rays++;
                        bool boxHit = RayGridDiagnostic.RayBox(ox, oy, oz, dx, dy, dz, sx1, sy1, sz1, sx2, sy2, sz2, out double tb);
                        bool boxHead = false;
                        if (boxHit)
                        {
                            st.BoxHits++;
                            double y = oy + dy * tb;
                            boxHead = (ysize > 0.2 && y >= sy1 + 0.8 * ysize) || (eye > 0.2 && Math.Abs(y - eye) < 0.3);
                            if (boxHead) st.BoxHeads++;
                        }
                        long t0 = Stopwatch.GetTimestamp();
                        bool model = EntityHitTest.Narrow(info, ray, skip, ox, oy, oz, dx, dy, dz, 2 * diag + 6, margin, out EntityModelHit h);
                        ticks += Stopwatch.GetTimestamp() - t0;
                        Tests++;
                        if (model)
                        {
                            if (h.Kind == EntityHitKind.Margin) st.MarginHits++; else st.ModelHits++;
                            if (!boxHit) st.OutsideBox++;
                            if (h.Head) st.PartHeads++;
                            string key = (h.Part ?? "torso") + (h.Head ? "*" : "");
                            st.Parts[key] = st.Parts.TryGetValue(key, out int k) ? k + 1 : 1;
                        }
                        else if (boxHit) st.Rejected++;
                        if (boxHead && !(model && h.Head)) st.FalseBoxHeads++;
                    }
                res.Add(st);
            }
            MicrosPerTest = Tests == 0 ? 0 : ticks * 1e6 / Stopwatch.Frequency / Tests;
            return res;
        }

        public static string Format(string label, List<DirStats> stats, bool parts, double microsPerTest)
        {
            var sb = new StringBuilder();
            sb.Append(label).Append('\n');
            int bh = 0, mh = 0, mg = 0, rj = 0, ob = 0, bhd = 0, phd = 0, fbh = 0;
            foreach (DirStats s in stats)
            {
                bh += s.BoxHits; mh += s.ModelHits; mg += s.MarginHits; rj += s.Rejected; ob += s.OutsideBox; bhd += s.BoxHeads; phd += s.PartHeads; fbh += s.FalseBoxHeads;
                sb.AppendFormat("  {0,-12} box hits {1,4} | model hits {2,4} (+{3} margin) | box-only rejected {4,4} ({5,5:0.0}%) | model outside box {6,3} | heads: box rule {7,3}, by part {8,3}, false box heads {9,3}\n",
                    s.Name, s.BoxHits, s.ModelHits, s.MarginHits, s.Rejected, s.BoxHits == 0 ? 0 : 100.0 * s.Rejected / s.BoxHits, s.OutsideBox, s.BoxHeads, s.PartHeads, s.FalseBoxHeads);
                if (parts && s.Parts.Count > 0)
                {
                    var l = new List<string>();
                    foreach (KeyValuePair<string, int> kv in s.Parts) l.Add(kv.Key + " " + kv.Value);
                    sb.Append("      parts (* = headshot zone): ").Append(string.Join(", ", l)).Append('\n');
                }
            }
            sb.AppendFormat("  TOTAL        box hits {0} | model hits {1} (+{2} margin) | rejected {3} ({4:0.0}%) | outside box {5} | heads: box {6}, part {7}, false box heads {8} | narrow test {9:0.0} us/ray",
                bh, mh, mg, rj, bh == 0 ? 0 : 100.0 * rj / bh, ob, bhd, phd, fbh, microsPerTest);
            return sb.ToString();
        }
    }
}
