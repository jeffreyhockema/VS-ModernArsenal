using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// v060-fix-back: the leather drawn with the worn gear (the sling strap round the chest and shoulder, the belt the holster hangs on).
    /// Pure geometry here (unit tested): straight runs of strap between two points in a body element's local frame (shape units), each a
    /// box of the strap's width and thickness turned to lie along the run, flat against the body (its thickness along the given outward
    /// normal). <see cref="Build"/> (client) tesselates them with vanilla belt leather at the vanilla clothing texel density.
    /// </summary>
    public static class StrapMesh
    {
        public struct Run
        {
            public Vec3d A, B, Normal;
            public double Width, Thickness;
            public bool Metal;
            public Run(Vec3d a, Vec3d b, Vec3d normal, double width, double thickness, bool metal = false)
            { A = a; B = b; Normal = normal; Width = width; Thickness = thickness; Metal = metal; }
        }

        /// <summary>
        /// The frame of a run (column-major 4x4, shape units): +X along A→B, +Z the outward normal made perpendicular to it, +Y their
        /// cross product (a proper rotation), origin at A. Null for a degenerate run.
        /// </summary>
        public static double[] Frame(Run r)
        {
            double[] d = { r.B.X - r.A.X, r.B.Y - r.A.Y, r.B.Z - r.A.Z };
            double len = Math.Sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]);
            if (len < 1e-6) return null;
            double[] x = { d[0] / len, d[1] / len, d[2] / len };
            double[] n = { r.Normal.X, r.Normal.Y, r.Normal.Z };
            double dn = n[0] * x[0] + n[1] * x[1] + n[2] * x[2];
            double[] z = { n[0] - dn * x[0], n[1] - dn * x[1], n[2] - dn * x[2] };
            double zl = Math.Sqrt(z[0] * z[0] + z[1] * z[1] + z[2] * z[2]);
            if (zl < 1e-6)
            {
                // the normal runs along the strap: any perpendicular will do
                double[] h = Math.Abs(x[1]) < 0.9 ? new double[] { 0, 1, 0 } : new double[] { 1, 0, 0 };
                double hd = h[0] * x[0] + h[1] * x[1] + h[2] * x[2];
                z = new[] { h[0] - hd * x[0], h[1] - hd * x[1], h[2] - hd * x[2] };
                zl = Math.Sqrt(z[0] * z[0] + z[1] * z[1] + z[2] * z[2]);
            }
            z = new[] { z[0] / zl, z[1] / zl, z[2] / zl };
            double[] y = { z[1] * x[2] - z[2] * x[1], z[2] * x[0] - z[0] * x[2], z[0] * x[1] - z[1] * x[0] };
            return new[] { x[0], x[1], x[2], 0, y[0], y[1], y[2], 0, z[0], z[1], z[2], 0, r.A.X, r.A.Y, r.A.Z, 1 };
        }

        public static double Length(Run r) => r.A.DistanceTo(r.B);

        /// <summary>A point of the run's frame (shape units) in the element frame.</summary>
        public static Vec3d Apply(double[] f, double x, double y, double z)
            => new Vec3d(f[0] * x + f[4] * y + f[8] * z + f[12], f[1] * x + f[5] * y + f[9] * z + f[13], f[2] * x + f[6] * y + f[10] * z + f[14]);

        /// <summary>
        /// The strap of the sling (config holster.strap), UpperTorso frame: over the right shoulder, across the chest to the left hip, round
        /// the left side; then straight up the back to the shoulder, or, with a gun on the sling, to its rear and front swivels.
        /// </summary>
        public static List<Run> SlingRuns(HolsterPlacement.StrapSpec s, Vec3d frontSwivel, Vec3d rearSwivel)
        {
            var runs = new List<Run>();
            Vec3d sb = V(s.ShoulderBack), sf = V(s.ShoulderFront), hf = V(s.HipFront), hb = V(s.HipBack);
            double w = s.Width, t = s.Thickness, e = t / 2;   // e: each run reaches half a thickness past its ends, closing the corners
            runs.Add(Extend(new Run(sb, sf, new Vec3d(0, 1, 0), w, t), e));
            runs.Add(Extend(new Run(sf, hf, new Vec3d(-1, 0, 0), w, t), e));
            runs.Add(Extend(new Run(hf, hb, new Vec3d(0, 0, 1), w, t), e));
            if (frontSwivel != null && rearSwivel != null)
            {
                runs.Add(Extend(new Run(sb, frontSwivel, new Vec3d(1, 0, 0), w, t), e));
                runs.Add(Extend(new Run(hb, rearSwivel, new Vec3d(1, 0, 0), w, t), e));
            }
            else runs.Add(Extend(new Run(hb, sb, new Vec3d(1, 0, 0), w, t), e));
            if (s.Buckle?.Size != null && s.Buckle.Size.Length >= 3)
            {
                double[] f = Frame(runs[1]);
                if (f != null)
                {
                    double at = e + GameMath.Clamp(s.Buckle.At, 0, 1) * Length(new Run(sf, hf, new Vec3d(-1, 0, 0), w, t));
                    double bl = s.Buckle.Size[0], bt = s.Buckle.Size[2], up = t / 2 + bt / 2;
                    runs.Add(new Run(Apply(f, at - bl / 2, 0, up), Apply(f, at + bl / 2, 0, up), new Vec3d(-1, 0, 0), s.Buckle.Size[1], bt, true));
                }
            }
            return runs;
        }

        /// <summary>The belt (config holster.belt), LowerTorso frame: a band round the element at the given height and distance, buckle in front.</summary>
        public static List<Run> BeltRuns(HolsterPlacement.BeltSpec b)
        {
            var runs = new List<Run>();
            if (b?.Size == null || b.Size.Length < 2 || b.Y == null || b.Y.Length < 2 || b.Out == null || b.Out.Length < 2) return runs;
            double dx = b.Size[0], dz = b.Size[1], o0 = b.Out[0], o1 = b.Out[1], oc = (o0 + o1) / 2, t = o1 - o0;
            double yc = (b.Y[0] + b.Y[1]) / 2, w = b.Y[1] - b.Y[0];
            // front and back run the full depth (covering the corners), the sides fit between them
            runs.Add(new Run(new Vec3d(-oc, yc, -o1), new Vec3d(-oc, yc, dz + o1), new Vec3d(-1, 0, 0), w, t));
            runs.Add(new Run(new Vec3d(dx + oc, yc, dz + o1), new Vec3d(dx + oc, yc, -o1), new Vec3d(1, 0, 0), w, t));
            runs.Add(new Run(new Vec3d(dx + o0, yc, -oc), new Vec3d(-o0, yc, -oc), new Vec3d(0, 0, -1), w, t));
            runs.Add(new Run(new Vec3d(-o0, yc, dz + oc), new Vec3d(dx + o0, yc, dz + oc), new Vec3d(0, 0, 1), w, t));
            if (b.Buckle?.Size != null && b.Buckle.Size.Length >= 3)
            {
                double bt = b.Buckle.Size[0], bw = b.Buckle.Size[1], bl = b.Buckle.Size[2], x = -o1 - bt / 2;
                runs.Add(new Run(new Vec3d(x, yc, dz / 2 - bl / 2), new Vec3d(x, yc, dz / 2 + bl / 2), new Vec3d(-1, 0, 0), bw, bt, true));
            }
            return runs;
        }

        private static Run Extend(Run r, double e)
        {
            double len = Length(r);
            if (len < 1e-6 || e <= 0) return r;
            double k = e / len;
            var d = new Vec3d((r.B.X - r.A.X) * k, (r.B.Y - r.A.Y) * k, (r.B.Z - r.A.Z) * k);
            return new Run(r.A.SubCopy(d), r.B.AddCopy(d), r.Normal, r.Width, r.Thickness, r.Metal);
        }

        private static Vec3d V(float[] a) => a == null || a.Length < 3 ? new Vec3d() : new Vec3d(a[0], a[1], a[2]);

        // ================================================================== client: tesselation

        /// <summary>
        /// One mesh (block units, element frame) of all runs. <paramref name="src"/> resolves the texture code "leather" (the gear item's
        /// belt texture); <paramref name="tex"/> gives the regions of that texture. Runs longer than the texture are split.
        /// </summary>
        public static MeshData Build(ICoreClientAPI capi, IList<Run> runs, ITexPositionSource src, HolsterPlacement.LeatherSpec tex)
        {
            MeshData all = null;
            int size = tex?.TexSize > 0 ? tex.TexSize : 16;
            double ppu = tex?.PxPerUnit > 0 ? tex.PxPerUnit : 2;
            double maxLen = size / ppu;
            foreach (Run r in runs)
            {
                double len = Length(r);
                if (len < 1e-4) continue;
                int pieces = Math.Max(1, (int)Math.Ceiling(len / maxLen - 1e-6));
                for (int i = 0; i < pieces; i++)
                {
                    double a = len * i / pieces, b = len * (i + 1) / pieces;
                    MeshData m = Piece(capi, r, a, b, src, tex, size, ppu, i);
                    if (m == null) continue;
                    if (all == null) all = m;
                    else all.AddMeshData(m);
                }
            }
            return all;
        }

        private static MeshData Piece(ICoreClientAPI capi, Run r, double a, double b, ITexPositionSource src, HolsterPlacement.LeatherSpec tex, int size, double ppu, int index)
        {
            double[] f = Frame(r);
            if (f == null) return null;
            double L = b - a, W = r.Width, T = r.Thickness;
            var el = new ShapeElement
            {
                Name = "strap" + index,
                From = new[] { 0.0, -W / 2, -T / 2 },
                To = new[] { L, W / 2, T / 2 },
                FacesResolved = new ShapeElementFace[6],
            };
            float[] band = Region(tex?.Band, 0, 2, 16, 6), edge = Region(tex?.Edge, 0, 0, 16, 2), metal = Region(tex?.Metal, 12, 12, 16, 16);
            // BlockFacing indices: north 0, east 1, south 2, west 3, up 4, down 5. Element axes: x along the run, y across, z thickness.
            for (int i = 0; i < 6; i++)
            {
                double du, dv;
                float[] reg;
                switch (i)
                {
                    case 0: case 2: du = L; dv = W; reg = r.Metal ? metal : band; break;   // the broad faces (outside / against the body)
                    case 4: case 5: du = L; dv = T; reg = r.Metal ? metal : edge; break;   // the edges
                    default: du = T; dv = W; reg = r.Metal ? metal : edge; break;          // the ends
                }
                float u0 = reg[0];
                float uw = (float)Math.Min(reg[2] - reg[0], Math.Max(0.5, du * ppu)), vh = (float)Math.Min(reg[3] - reg[1], Math.Max(0.5, dv * ppu));
                el.FacesResolved[i] = new ShapeElementFace { Texture = "leather", Uv = new[] { u0, reg[1], u0 + uw, reg[1] + vh } };
            }
            var shape = new Shape { Elements = new[] { el }, TextureWidth = size, TextureHeight = size };
            capi.Tesselator.TesselateShape("ma-gear-strap", shape, out MeshData m, src);
            if (m == null) return null;
            // run frame (shape units) -> element frame (blocks): rotate, move to A + x a, all / 16
            Vec3d o = Apply(f, a, 0, 0);
            var mat = new float[16];
            for (int k = 0; k < 12; k++) mat[k] = (float)f[k];
            mat[12] = (float)(o.X / 16); mat[13] = (float)(o.Y / 16); mat[14] = (float)(o.Z / 16); mat[15] = 1;
            m.MatrixTransform(mat);
            return m;
        }

        private static float[] Region(float[] r, float a, float b, float c, float d) => r != null && r.Length >= 4 ? r : new[] { a, b, c, d };
    }
}
