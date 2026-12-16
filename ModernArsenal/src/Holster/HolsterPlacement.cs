using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Holster
{
    /// <summary>
    /// v06-holster: where slung / holstered guns sit on the body, from <c>config/holster.json</c> (written by
    /// tools/datagen/gen-v06-holster.js; tools/shapepreview/render-holster.js renders the same numbers offline). Pure math, unit tested.
    /// </summary>
    public sealed class HolsterPlacement
    {
        public sealed class Spot
        {
            [JsonProperty("attachPoint")] public string AttachPoint;
            [JsonProperty("fallbackAttachPoint")] public string FallbackAttachPoint;
            /// <summary>Shape units in the attachment point's frame.</summary>
            [JsonProperty("pos")] public float[] Pos = { 0, 0, 0 };
            [JsonProperty("fallbackPos")] public float[] FallbackPos;
            /// <summary>Direction of the gun's +X (muzzle) and +Y (top) in the attachment point's frame.</summary>
            [JsonProperty("barrel")] public float[] Barrel = { 1, 0, 0 };
            [JsonProperty("up")] public float[] Up = { 0, 1, 0 };
            [JsonProperty("categoryPos")] public Dictionary<string, float[]> CategoryPos;
            [JsonProperty("holsterShape")] public string HolsterShape;
            [JsonProperty("holsterRef")] public float[] HolsterRef;
            [JsonProperty("holsterScale")] public float HolsterScale = 0.88f;
        }

        [JsonProperty("sling")] public Spot Sling = DefaultSling();
        [JsonProperty("holster")] public Spot Holster = DefaultHolster();

        /// <summary>v060-fix-back: the texture of the drawn leather (strap, belt): a gear item texture code and its regions (pixels).</summary>
        public sealed class LeatherSpec
        {
            [JsonProperty("texture")] public string Texture;
            [JsonProperty("texSize")] public int TexSize = 16;
            [JsonProperty("pxPerUnit")] public float PxPerUnit = 2f;
            [JsonProperty("band")] public float[] Band;
            [JsonProperty("edge")] public float[] Edge;
            [JsonProperty("metal")] public float[] Metal;
        }

        public sealed class BuckleSpec
        {
            [JsonProperty("at")] public double At = 0.4;
            [JsonProperty("size")] public double[] Size;
        }

        /// <summary>v060-fix-back: the sling strap, in the element frame of <see cref="Element"/> (shape units); swivels as fractions along the gun.</summary>
        public sealed class StrapSpec
        {
            [JsonProperty("element")] public string Element = "UpperTorso";
            [JsonProperty("width")] public double Width = 0.9;
            [JsonProperty("thickness")] public double Thickness = 0.3;
            [JsonProperty("shoulderBack")] public float[] ShoulderBack;
            [JsonProperty("shoulderFront")] public float[] ShoulderFront;
            [JsonProperty("hipFront")] public float[] HipFront;
            [JsonProperty("hipBack")] public float[] HipBack;
            [JsonProperty("frontSwivel")] public double FrontSwivel = 0.7;
            [JsonProperty("rearSwivel")] public double RearSwivel = 0.1;
            [JsonProperty("buckle")] public BuckleSpec Buckle;
        }

        /// <summary>v060-fix-back: the belt the holster hangs on, round <see cref="Element"/> (size x / z, height y from..to, out from..to off the body).</summary>
        public sealed class BeltSpec
        {
            [JsonProperty("element")] public string Element = "LowerTorso";
            [JsonProperty("size")] public double[] Size;
            [JsonProperty("y")] public double[] Y;
            [JsonProperty("out")] public double[] Out;
            [JsonProperty("buckle")] public BuckleSpec Buckle;
        }

        [JsonProperty("leather")] public LeatherSpec Leather;
        [JsonProperty("strap")] public StrapSpec Strap;
        [JsonProperty("belt")] public BeltSpec Belt;

        /// <summary>A gun's swivel point (mesh units, blocks): a fraction along it (butt 0, muzzle 1), mid height, on its -z side (the side
        /// the sling's local matrix turns toward the back).</summary>
        public static double[] SwivelPoint(double[] bounds, double along)
        {
            if (bounds == null) return null;
            return new[] { bounds[0] + (bounds[3] - bounds[0]) * along, (bounds[1] + bounds[4]) / 2, bounds[2] };
        }

        private static Spot DefaultSling() => new Spot
        {
            AttachPoint = "Back", Pos = new[] { 1.55f, -0.4f, 0f }, Barrel = new[] { 0f, 0.766f, -0.643f }, Up = new[] { 0f, 0.643f, 0.766f },
        };

        private static Spot DefaultHolster() => new Spot
        {
            AttachPoint = "MaHolster", FallbackAttachPoint = "Back", FallbackPos = new[] { -2.4f, -6.6f, -3.9f },
            Barrel = new[] { -0.208f, -0.978f, 0f }, Up = new[] { -0.978f, 0.208f, 0f }, HolsterRef = new[] { 2f, 6f, 8f },
        };

        public static HolsterPlacement Load(ICoreAPI api)
        {
            try
            {
                IAsset a = api.Assets.TryGet(new AssetLocation("modernarsenal", "config/holster.json"));
                HolsterPlacement p = a?.ToObject<HolsterPlacement>();
                if (p != null) { p.Sling ??= DefaultSling(); p.Holster ??= DefaultHolster(); return p; }
            }
            catch (Exception e) { api.Logger.Warning("[ModernArsenal] config/holster.json unreadable, using defaults: {0}", e.Message); }
            return new HolsterPlacement();
        }

        /// <summary>
        /// Local matrix (column major, block units) of an item mesh in an attachment point's frame:
        /// T(pos / 16) * B(barrel, up) * S(scale) * T(-refPoint), where refPoint is in mesh units (blocks) and B maps the mesh's +X to
        /// <paramref name="barrel"/> and +Y to the part of <paramref name="up"/> perpendicular to it (+Z = X x Y, a proper rotation).
        /// </summary>
        public static float[] LocalMatrix(float[] pos, float[] barrel, float[] up, float scale, double[] refPoint)
        {
            double[] x = Norm(barrel, 1, 0, 0);
            double[] u = Norm(up, 0, 1, 0);
            double d = x[0] * u[0] + x[1] * u[1] + x[2] * u[2];
            double[] y = { u[0] - d * x[0], u[1] - d * x[1], u[2] - d * x[2] };
            double yl = Math.Sqrt(y[0] * y[0] + y[1] * y[1] + y[2] * y[2]);
            if (yl < 1e-6) y = Math.Abs(x[1]) < 0.9 ? new double[] { 0, 1, 0 } : new double[] { 1, 0, 0 };   // degenerate input: any perpendicular
            y = Norm(y);
            double[] z = { x[1] * y[2] - x[2] * y[1], x[2] * y[0] - x[0] * y[2], x[0] * y[1] - x[1] * y[0] };
            double s = scale;
            var m = new float[16];
            // R * S, then the translation = pos/16 - R*S*ref
            for (int i = 0; i < 3; i++) { m[i] = (float)(x[i] * s); m[4 + i] = (float)(y[i] * s); m[8 + i] = (float)(z[i] * s); }
            double rx = refPoint?[0] ?? 0, ry = refPoint?[1] ?? 0, rz = refPoint?[2] ?? 0;
            for (int i = 0; i < 3; i++)
            {
                double p = (pos != null && pos.Length > i ? pos[i] : 0) / 16.0;
                m[12 + i] = (float)(p - (m[i] * rx + m[4 + i] * ry + m[8 + i] * rz));
            }
            m[15] = 1f;
            return m;
        }

        public static float[] Add(float[] a, float[] b)
        {
            if (b == null) return a;
            var r = new float[3];
            for (int i = 0; i < 3; i++) r[i] = (a != null && a.Length > i ? a[i] : 0) + (b.Length > i ? b[i] : 0);
            return r;
        }

        private static double[] Norm(float[] v, double dx, double dy, double dz)
        {
            if (v == null || v.Length < 3) return new[] { dx, dy, dz };
            return Norm(new double[] { v[0], v[1], v[2] }, dx, dy, dz);
        }

        private static double[] Norm(double[] v, double dx = 1, double dy = 0, double dz = 0)
        {
            double l = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
            if (l < 1e-9 || double.IsNaN(l)) return new[] { dx, dy, dz };
            return new[] { v[0] / l, v[1] / l, v[2] / l };
        }

        /// <summary>Axis-aligned bounds (mesh units) of a vertex array (x,y,z triplets); null when empty.</summary>
        public static double[] Bounds(float[] xyz, int vertexCount)
        {
            if (xyz == null || vertexCount <= 0) return null;
            double[] b = { double.MaxValue, double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, double.MinValue };
            int n = Math.Min(vertexCount, xyz.Length / 3);
            for (int v = 0; v < n; v++)
                for (int i = 0; i < 3; i++)
                {
                    double c = xyz[v * 3 + i];
                    if (c < b[i]) b[i] = c;
                    if (c > b[3 + i]) b[3 + i] = c;
                }
            return b;
        }

        /// <summary>Long guns hang by their centre; pistols by the rear top of the slide (so every pistol sits in the holster the same way).</summary>
        public static double[] RefPoint(double[] bounds, bool pistol)
        {
            if (bounds == null) return new double[] { 0.5, 0.25, 0.5 };
            double cz = (bounds[2] + bounds[5]) / 2;
            return pistol ? new[] { bounds[0], bounds[4], cz } : new[] { (bounds[0] + bounds[3]) / 2, (bounds[1] + bounds[4]) / 2, cz };
        }

        /// <summary>Applies a column-major matrix to a point (tests, preview parity).</summary>
        public static Vec3d Transform(float[] m, double x, double y, double z)
            => new Vec3d(m[0] * x + m[4] * y + m[8] * z + m[12], m[1] * x + m[5] * y + m[9] * z + m[13], m[2] * x + m[6] * y + m[10] * z + m[14]);
    }
}
