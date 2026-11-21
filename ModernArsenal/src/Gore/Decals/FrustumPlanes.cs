using System;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>Six frustum planes in camera-relative world space, extracted from projection x camera-rotation (no allocation).</summary>
    public sealed class FrustumPlanes
    {
        private readonly float[] pv = new float[16];
        private readonly float[] pl = new float[24];

        public void Update(float[] projection, float[] viewOrigin)
        {
            Mat4f.Mul(pv, projection, viewOrigin);
            // column-major: row r = (m[r], m[4 + r], m[8 + r], m[12 + r])
            for (int p = 0; p < 6; p++)
            {
                int row = p >> 1;
                float sign = (p & 1) == 0 ? 1f : -1f;
                float a = pv[3] + sign * pv[row], b = pv[7] + sign * pv[4 + row], c = pv[11] + sign * pv[8 + row], d = pv[15] + sign * pv[12 + row];
                float len = (float)Math.Sqrt(a * a + b * b + c * c);
                if (len < 1e-9f) len = 1f;
                pl[p * 4] = a / len; pl[p * 4 + 1] = b / len; pl[p * 4 + 2] = c / len; pl[p * 4 + 3] = d / len;
            }
        }

        public bool Sphere(float x, float y, float z, float r)
        {
            for (int p = 0; p < 6; p++)
                if (pl[p * 4] * x + pl[p * 4 + 1] * y + pl[p * 4 + 2] * z + pl[p * 4 + 3] < -r) return false;
            return true;
        }
    }
}
