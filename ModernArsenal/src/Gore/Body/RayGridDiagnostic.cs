using System;
using System.Collections.Generic;
using System.Text;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// v0.4 diagnostic (pure math, no game state): fires a regular grid of parallel rays at a body from several directions, the way
    /// bullets reach it (only rays that cross the selection box count, exactly like the shot tracer), and runs each through the
    /// wound placement raycast. Per direction it counts how many rays crossed the hitbox, how many got a mark, and how many of
    /// those marks a player can actually see: the mark sits on a DRAWN side, that side faces the shooter, and the point is not
    /// buried inside another element. Used by <c>/arsenal gore raygrid</c> (live server pose) and by the unit tests (vanilla
    /// shapes, rest pose). Both the v0.3 (<see cref="ElementRaycast.CastLegacy"/>) and the current raycast are measured.
    /// </summary>
    internal sealed class RayGridDiagnostic
    {
        public sealed class DirStats
        {
            public string Name;
            public int Rays, BoxHits;
            public int LegacyMarks, LegacyVisible, LegacyHiddenSide, LegacyBuried, LegacyAway;
            public int Marks, Visible, Snapped, HiddenSide, Buried, Away;
            /// <summary>Visible marks of real hits at a grazing angle (drawn as stretched grazes, seen nearly edge-on).</summary>
            public int Grazes, LegacyGrazes;
            public readonly Dictionary<string, int> Elements = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            /// <summary>A few examples of marks that are not visible with the current raycast (element/side, why).</summary>
            public readonly List<string> Misses = new List<string>();

            public double LegacyRate => BoxHits == 0 ? 1 : (double)LegacyVisible / BoxHits;
            public double Rate => BoxHits == 0 ? 1 : (double)Visible / BoxHits;
        }

        /// <summary>The bullet path's snap distance (blocks): a ray through the hitbox always finds a side within this.</summary>
        public const float SnapDistance = 3f;

        private string lastInside;

        private static string FaceName(int f) => f switch { 0 => "N", 1 => "E", 2 => "S", 3 => "W", 4 => "U", _ => "D" };

        /// <summary>
        /// <paramref name="ray"/> must be prepared for this body (entity-relative space). Box = selection box relative to
        /// entity.Pos. <paramref name="yaw"/> = entity yaw (forward = (sin yaw, 0, cos yaw)), used for the direction names.
        /// </summary>
        public List<DirStats> Run(BodyShapeInfo info, ElementRaycast ray, bool[] skip, double x1, double y1, double z1, double x2, double y2, double z2, double yaw, int n)
        {
            var res = new List<DirStats>();
            double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
            // ray directions (where the bullet travels): from the front means it travels backwards along -forward
            var dirs = new List<(string, double, double, double)>
            {
                ("front", -fx, 0, -fz), ("back", fx, 0, fz), ("left", -fz, 0, fx), ("right", fz, 0, -fx),
                ("top", 0, -1, 0), ("front-high", -fx * 0.8, -0.6, -fz * 0.8), ("rear-quarter", (fx - fz) * 0.66, -0.35, (fz + fx) * 0.66),
            };
            n = Math.Max(2, n);
            double cx = (x1 + x2) * 0.5, cy = (y1 + y2) * 0.5, cz = (z1 + z2) * 0.5;
            double diag = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1) + (z2 - z1) * (z2 - z1));
            foreach ((string name, double ddx, double ddy, double ddz) in dirs)
            {
                double dx = ddx, dy = ddy, dz = ddz;
                BodyMath.Normalize(ref dx, ref dy, ref dz);
                // two axes across the ray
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
                        if (!RayBox(ox, oy, oz, dx, dy, dz, x1, y1, z1, x2, y2, z2, out double tb)) continue;
                        st.BoxHits++;
                        // exactly like BodyServer.OnBulletHit: start 3 blocks before the hitbox point, 6 blocks long
                        double hx = ox + dx * tb, hy = oy + dy * tb, hz = oz + dz * tb;
                        double sx = hx - dx * 3, sy = hy - dy * 3, sz = hz - dz * 3;
                        if (ray.CastLegacy(info, sx, sy, sz, dx, dy, dz, 6, skip, 0.25f, out ElementHit lh))
                        {
                            st.LegacyMarks++;
                            switch (Classify(info, ray, lh, dx, dy, dz, skip))
                            {
                                case 4: st.LegacyVisible++; st.LegacyGrazes++; break;
                                case 0: st.LegacyVisible++; break;
                                case 1: st.LegacyHiddenSide++; break;
                                case 2: st.LegacyAway++; break;
                                default: st.LegacyBuried++; break;
                            }
                        }
                        if (ray.Cast(info, sx, sy, sz, dx, dy, dz, 6, skip, SnapDistance, out ElementHit h))
                        {
                            st.Marks++;
                            if (h.Near) st.Snapped++;
                            string el = info.Elements[h.Element].Name ?? "?";
                            st.Elements[el] = st.Elements.TryGetValue(el, out int k) ? k + 1 : 1;
                            int cls = Classify(info, ray, h, dx, dy, dz, skip);
                            switch (cls)
                            {
                                case 4: st.Visible++; st.Grazes++; break;
                                case 0: st.Visible++; break;
                                case 1: st.HiddenSide++; break;
                                case 2: st.Away++; break;
                                default: st.Buried++; break;
                            }
                            if (cls != 0 && cls != 4 && st.Misses.Count < 6)
                                st.Misses.Add(el + "/" + FaceName(h.Face) + (h.Near ? " snapped" : "") + (cls == 1 ? " hidden side" : cls == 2 ? " edge-on" : " inside " + lastInside));
                        }
                    }
                res.Add(st);
            }
            return res;
        }

        /// <summary>
        /// 0 visible, 4 visible graze (a real hit within 10 degrees of edge-on: drawn stretched along the side), 1 on a side that
        /// is not drawn, 2 on a side facing away from the shooter (or a snapped mark seen edge-on), 3 buried in another element.
        /// </summary>
        private int Classify(BodyShapeInfo info, ElementRaycast ray, in ElementHit h, double dx, double dy, double dz, bool[] skip)
        {
            int f = h.Face;
            if (info.FaceMask != null && (info.FaceMask[h.Element] & (1 << f)) == 0) return 1;
            ray.WorldNormal(h.Element, f, out double nx, out double ny, out double nz);
            double facing = -(nx * dx + ny * dy + nz * dz);
            if (facing <= 0 || (h.Near && facing < 0.17)) return 2;
            ray.ToWorld(h.Element, h.LX, h.LY, h.LZ, out double wx, out double wy, out double wz);
            const double lift = 0.012;
            wx += nx * lift; wy += ny * lift; wz += nz * lift;
            for (int i = 0; i < info.Count; i++)
            {
                if (i == h.Element || !ray.Valid(i) || (skip != null && skip[i]) || (info.FaceMask != null && info.FaceMask[i] == 0)) continue;
                if (ray.Inside(info, i, wx, wy, wz, 0.002)) { lastInside = info.Elements[i].Name; return 3; }
            }
            return facing < 0.17 ? 4 : 0;
        }

        /// <summary>Ray vs. axis-aligned box, entry parameter (0 when the origin is inside).</summary>
        public static bool RayBox(double ox, double oy, double oz, double dx, double dy, double dz, double x1, double y1, double z1, double x2, double y2, double z2, out double t)
        {
            double tmin = 0, tmax = double.MaxValue;
            t = 0;
            if (!Slab(ox, dx, x1, x2, ref tmin, ref tmax)) return false;
            if (!Slab(oy, dy, y1, y2, ref tmin, ref tmax)) return false;
            if (!Slab(oz, dz, z1, z2, ref tmin, ref tmax)) return false;
            t = tmin;
            return true;
        }

        private static bool Slab(double o, double d, double a, double b, ref double tmin, ref double tmax)
        {
            if (Math.Abs(d) < 1e-12) return o >= a && o <= b;
            double t1 = (a - o) / d, t2 = (b - o) / d;
            if (t1 > t2) { double t = t1; t1 = t2; t2 = t; }
            if (t1 > tmin) tmin = t1;
            if (t2 < tmax) tmax = t2;
            return tmin <= tmax;
        }

        public static string Format(string label, List<DirStats> stats, bool elements)
        {
            var sb = new StringBuilder();
            sb.Append(label).Append('\n');
            int bh = 0, lv = 0, v = 0;
            foreach (DirStats s in stats)
            {
                bh += s.BoxHits; lv += s.LegacyVisible; v += s.Visible;
                sb.AppendFormat("  {0,-12} hitbox {1,4} | v0.3: marks {2,4} visible {3,4} ({4,5:0.0}%) hidden-side {5} away {6} buried {7} | now: marks {8,4} visible {9,4} ({10,5:0.0}%) snapped {11} grazes {15} hidden-side {12} away {13} buried {14}\n",
                    s.Name, s.BoxHits, s.LegacyMarks, s.LegacyVisible, s.LegacyRate * 100, s.LegacyHiddenSide, s.LegacyAway, s.LegacyBuried,
                    s.Marks, s.Visible, s.Rate * 100, s.Snapped, s.HiddenSide, s.Away, s.Buried, s.Grazes);
                if (elements && s.Elements.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (KeyValuePair<string, int> kv in s.Elements) parts.Add(kv.Key + " " + kv.Value);
                    sb.Append("      elements: ").Append(string.Join(", ", parts)).Append('\n');
                }
                if (elements && s.Misses.Count > 0) sb.Append("      not visible: ").Append(string.Join("; ", s.Misses)).Append('\n');
            }
            sb.AppendFormat("  TOTAL        hitbox {0,4} | v0.3 visible {1:0.0}% | now visible {2:0.0}%", bh, bh == 0 ? 100 : 100.0 * lv / bh, bh == 0 ? 100 : 100.0 * v / bh);
            return sb.ToString();
        }
    }
}
