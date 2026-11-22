using System;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3. Small allocation-free matrix helpers (column-major float[16], the Mat4f layout) shared by the server raycast, the
    /// wound anchors and the gib meshes.
    /// </summary>
    internal static class BodyMath
    {
        /// <summary>
        /// The entity model matrix WITHOUT the camera translation, built like EntityShapeRenderer.loadModelMatrix (creatures) or
        /// EntityPlayerShapeRenderer.loadModelMatrixForPlayer (players, body yaw, no pitch). Maps shape model space (block units,
        /// origin at the shape's (0,0,0)) to world space relative to entity.Pos. Step pitch / swivel / water bobbing are
        /// client-only cosmetics and are left out.
        /// </summary>
        public static void EntityModelMatrix(Entity e, float[] m)
        {
            CompositeShape cs = e.Properties?.Client?.Shape;
            float rx = cs?.rotateX ?? 0f, ry = cs?.rotateY ?? 0f, rz = cs?.rotateZ ?? 0f;
            float size = e.Properties?.Client?.Size ?? 1f;
            if (e is EntityPlayer ep) ModelMatrix(m, true, ep.BodyYaw, 0f, e.Pos.Roll, rx, ry, rz, size, 0f);
            else ModelMatrix(m, false, e.Pos.Yaw, e.Pos.Pitch, e.Pos.Roll, rx, ry, rz, size, e.SelectionBox?.Y2 ?? 1f);
        }

        /// <summary>
        /// The pure part of <see cref="EntityModelMatrix(Entity, float[])"/> (unit tests, the raygrid diagnostic): yaw / pitch / roll
        /// in radians, the shape's rotateX/Y/Z in degrees, the client size and the selection box height.
        /// </summary>
        public static void ModelMatrix(float[] m, bool player, float yaw, float pitch, float roll, float rx, float ry, float rz, float size, float y2)
        {
            Mat4f.Identity(m);
            if (player)
            {
                Mat4f.RotateX(m, m, roll + rx * GameMath.DEG2RAD);
                Mat4f.RotateY(m, m, yaw + (90f + ry) * GameMath.DEG2RAD);
                Mat4f.RotateZ(m, m, rz * GameMath.DEG2RAD);
            }
            else
            {
                Mat4f.Translate(m, m, 0f, y2 / 2f, 0f);
                Mat4f.RotateX(m, m, pitch + rx * GameMath.DEG2RAD);
                Mat4f.RotateY(m, m, yaw + (ry + 90f) * GameMath.DEG2RAD);
                Mat4f.RotateZ(m, m, roll + rz * GameMath.DEG2RAD);
                Mat4f.Translate(m, m, 0f, -y2 / 2f, 0f);
            }
            Mat4f.Scale(m, m, size, size, size);
            Mat4f.Translate(m, m, -0.5f, 0f, -0.5f);
        }

        /// <summary>out = m * (x, y, z, 1)</summary>
        public static void TransformPoint(float[] m, double x, double y, double z, out double ox, out double oy, out double oz)
        {
            ox = m[0] * x + m[4] * y + m[8] * z + m[12];
            oy = m[1] * x + m[5] * y + m[9] * z + m[13];
            oz = m[2] * x + m[6] * y + m[10] * z + m[14];
        }

        /// <summary>out = m * (x, y, z, 0)</summary>
        public static void TransformVector(float[] m, double x, double y, double z, out double ox, out double oy, out double oz)
        {
            ox = m[0] * x + m[4] * y + m[8] * z;
            oy = m[1] * x + m[5] * y + m[9] * z;
            oz = m[2] * x + m[6] * y + m[10] * z;
        }

        /// <summary>Unit quad basis per BlockFacing index (0 N -Z, 1 E +X, 2 S +Z, 3 W -X, 4 U +Y, 5 D -Y): tangent U, tangent V, normal N (right-handed, U x V = N).</summary>
        public static readonly float[][] FaceU =
        {
            new[] { -1f, 0f, 0f }, new[] { 0f, 0f, -1f }, new[] { 1f, 0f, 0f }, new[] { 0f, 0f, 1f }, new[] { 1f, 0f, 0f }, new[] { 1f, 0f, 0f },
        };
        public static readonly float[][] FaceV =
        {
            new[] { 0f, 1f, 0f }, new[] { 0f, 1f, 0f }, new[] { 0f, 1f, 0f }, new[] { 0f, 1f, 0f }, new[] { 0f, 0f, -1f }, new[] { 0f, 0f, 1f },
        };
        public static readonly float[][] FaceN =
        {
            new[] { 0f, 0f, -1f }, new[] { 1f, 0f, 0f }, new[] { 0f, 0f, 1f }, new[] { -1f, 0f, 0f }, new[] { 0f, 1f, 0f }, new[] { 0f, -1f, 0f },
        };

        /// <summary>Face index from the slab axis (0 x, 1 y, 2 z) and side (false = min plane, true = max plane).</summary>
        public static int FaceOf(int axis, bool max)
        {
            switch (axis)
            {
                case 0: return max ? 1 : 3;
                case 1: return max ? 4 : 5;
                default: return max ? 2 : 0;
            }
        }

        /// <summary>
        /// The constant local part of a wound matrix: T(point + normal * lift) * basis(face) * Rz(rot) * S(sx, sy, 1). Maps the unit
        /// quad (XY in [-0.5, 0.5], facing +Z) onto the element face in element-local block units.
        /// </summary>
        public static void WoundLocal(float[] o, float x, float y, float z, int face, float rotRad, float sx, float sy, float lift)
        {
            face = GameMath.Clamp(face, 0, 5);
            float[] u = FaceU[face], v = FaceV[face], n = FaceN[face];
            float c = (float)Math.Cos(rotRad), s = (float)Math.Sin(rotRad);
            // rotated tangents (columns 0 and 1), scaled
            float ux = (u[0] * c + v[0] * s) * sx, uy = (u[1] * c + v[1] * s) * sx, uz = (u[2] * c + v[2] * s) * sx;
            float vx = (-u[0] * s + v[0] * c) * sy, vy = (-u[1] * s + v[1] * c) * sy, vz = (-u[2] * s + v[2] * c) * sy;
            o[0] = ux; o[1] = uy; o[2] = uz; o[3] = 0f;
            o[4] = vx; o[5] = vy; o[6] = vz; o[7] = 0f;
            o[8] = n[0]; o[9] = n[1]; o[10] = n[2]; o[11] = 0f;
            o[12] = x + n[0] * lift; o[13] = y + n[1] * lift; o[14] = z + n[2] * lift; o[15] = 1f;
        }

        /// <summary>Removes the scale from the upper 3x3 (columns normalized, then re-orthogonalized) and writes a unit quaternion (x, y, z, w).</summary>
        public static void RotationToQuat(float[] m, float[] q)
        {
            double ax = m[0], ay = m[1], az = m[2];
            double bx = m[4], by = m[5], bz = m[6];
            Normalize(ref ax, ref ay, ref az);
            // b orthogonal to a
            double d = ax * bx + ay * by + az * bz;
            bx -= ax * d; by -= ay * d; bz -= az * d;
            Normalize(ref bx, ref by, ref bz);
            double cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
            // rotation matrix columns a, b, c -> quaternion
            double m00 = ax, m10 = ay, m20 = az, m01 = bx, m11 = by, m21 = bz, m02 = cx, m12 = cy, m22 = cz;
            double tr = m00 + m11 + m22, qw, qx, qy, qz;
            if (tr > 0)
            {
                double S = Math.Sqrt(tr + 1.0) * 2;
                qw = 0.25 * S; qx = (m21 - m12) / S; qy = (m02 - m20) / S; qz = (m10 - m01) / S;
            }
            else if (m00 > m11 && m00 > m22)
            {
                double S = Math.Sqrt(1.0 + m00 - m11 - m22) * 2;
                qw = (m21 - m12) / S; qx = 0.25 * S; qy = (m01 + m10) / S; qz = (m02 + m20) / S;
            }
            else if (m11 > m22)
            {
                double S = Math.Sqrt(1.0 + m11 - m00 - m22) * 2;
                qw = (m02 - m20) / S; qx = (m01 + m10) / S; qy = 0.25 * S; qz = (m12 + m21) / S;
            }
            else
            {
                double S = Math.Sqrt(1.0 + m22 - m00 - m11) * 2;
                qw = (m10 - m01) / S; qx = (m02 + m20) / S; qy = (m12 + m21) / S; qz = 0.25 * S;
            }
            double l = Math.Sqrt(qx * qx + qy * qy + qz * qz + qw * qw);
            if (l < 1e-9) { q[0] = 0; q[1] = 0; q[2] = 0; q[3] = 1; return; }
            q[0] = (float)(qx / l); q[1] = (float)(qy / l); q[2] = (float)(qz / l); q[3] = (float)(qw / l);
        }

        public static void Normalize(ref double x, ref double y, ref double z)
        {
            double l = Math.Sqrt(x * x + y * y + z * z);
            if (l < 1e-12) { x = 1; y = 0; z = 0; return; }
            x /= l; y /= l; z /= l;
        }

        /// <summary>Quaternion (x, y, z, w) multiply: o = a * b. o may alias neither input.</summary>
        public static void QuatMul(float[] a, float[] b, float[] o)
        {
            o[0] = a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1];
            o[1] = a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0];
            o[2] = a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3];
            o[3] = a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2];
        }

        public static void QuatNormalize(float[] q)
        {
            float l = (float)Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
            if (l < 1e-9f) { q[0] = q[1] = q[2] = 0f; q[3] = 1f; return; }
            q[0] /= l; q[1] /= l; q[2] /= l; q[3] /= l;
        }

        /// <summary>Axis-angle quaternion (axis need not be normalized).</summary>
        public static void QuatAxisAngle(float ax, float ay, float az, float rad, float[] q)
        {
            float l = (float)Math.Sqrt(ax * ax + ay * ay + az * az);
            if (l < 1e-9f) { q[0] = q[1] = q[2] = 0f; q[3] = 1f; return; }
            float s = (float)Math.Sin(rad * 0.5f) / l;
            q[0] = ax * s; q[1] = ay * s; q[2] = az * s; q[3] = (float)Math.Cos(rad * 0.5f);
        }

        public static void QuatSlerp(float[] a, float[] b, float t, float[] o)
        {
            float d = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3];
            float sgn = 1f;
            if (d < 0) { d = -d; sgn = -1f; }
            float k0, k1;
            if (d > 0.9995f) { k0 = 1 - t; k1 = t; }
            else
            {
                float th = (float)Math.Acos(d), st = (float)Math.Sin(th);
                k0 = (float)Math.Sin((1 - t) * th) / st; k1 = (float)Math.Sin(t * th) / st;
            }
            for (int i = 0; i < 4; i++) o[i] = a[i] * k0 + b[i] * k1 * sgn;
            QuatNormalize(o);
        }

        /// <summary>Rotates vector v by unit quaternion q.</summary>
        public static void QuatRotate(float[] q, float vx, float vy, float vz, out float ox, out float oy, out float oz)
        {
            float x = q[0], y = q[1], z = q[2], w = q[3];
            // t = 2 * cross(q.xyz, v)
            float tx = 2f * (y * vz - z * vy), ty = 2f * (z * vx - x * vz), tz = 2f * (x * vy - y * vx);
            ox = vx + w * tx + (y * tz - z * ty);
            oy = vy + w * ty + (z * tx - x * tz);
            oz = vz + w * tz + (x * ty - y * tx);
        }

        /// <summary>Stochastic rounding (expected value preserved).</summary>
        public static int StochasticRound(double v, Random rand)
        {
            if (v <= 0) return 0;
            int n = (int)Math.Floor(v);
            if (rand.NextDouble() < v - n) n++;
            return n;
        }
    }
}
