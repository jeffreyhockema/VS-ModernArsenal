using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>
    /// Draws the plate of a steel target with a client-side damped pendulum (omega 9 rad/s, zeta 0.12) around the hinge at the
    /// bottom of the plate. Hits kick it, a knock-down makes it fall to ~78 degrees and bounce, a reset swings it back up.
    /// Purely cosmetic (the server only keeps the Down state). Allocation free per frame.
    /// </summary>
    public sealed class SteelPlateRenderer : IRenderer, IDisposable
    {
        private const float W0 = 9f, Zeta = 0.12f, FallAngle = 1.36f, MaxSwing = 0.6f;
        /// <summary>review-2026-12: no draw beyond this distance (blocks) from the camera (RenderRange is not read by the engine).</summary>
        private const double CullDistance = 128.0;

        private readonly ICoreClientAPI capi;
        private readonly BlockPos pos;
        private readonly float rotYRad;
        private readonly float pivotX, pivotY, pivotZ;
        private readonly int texId;
        private MeshRef meshRef;
        private readonly Matrixf mat = new Matrixf();

        private float theta, omega;
        private int downDir;

        public double RenderOrder => GoreIds.RenderOrderTargets;
        public int RenderRange => 64;
        public float Theta => theta;
        public bool IsDown => downDir != 0;

        public SteelPlateRenderer(ICoreClientAPI capi, BlockPos pos, MeshData mesh, float rotYDeg, float[] pivotUnits, int texId)
        {
            this.capi = capi;
            this.pos = pos.Copy();
            this.texId = texId;
            rotYRad = rotYDeg * GameMath.DEG2RAD;
            pivotX = pivotUnits[0] / 16f; pivotY = pivotUnits[1] / 16f; pivotZ = pivotUnits[2] / 16f;
            if (mesh != null) meshRef = capi.Render.UploadMesh(mesh);
        }

        /// <summary>Adds angular velocity (rad/s); positive leans the plate towards block-local +Z.</summary>
        public void Kick(float impulse)
        {
            if (downDir != 0) return;
            omega += impulse;
        }

        /// <param name="dir">0 up, +1 / -1 knocked down towards local +Z / -Z.</param>
        /// <param name="snap">true: jump to the final pose (chunk load), false: animate.</param>
        public void SetDown(int dir, bool snap)
        {
            downDir = dir;
            if (snap) { theta = dir * FallAngle; omega = 0f; }
            else if (dir != 0 && Math.Abs(omega) < 1f) omega = dir * 1.5f;
        }

        public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
        {
            if (meshRef == null) return;
            float dt = GameMath.Clamp(deltaTime, 0f, 0.05f);
            Step(dt);

            IRenderAPI rpi = capi.Render;
            Vec3d cam = capi.World.Player?.Entity?.CameraPos; if (cam == null) return;   // v06r-gorebal GORE-7
            // review-2026-12: distance + frustum early-out (the swing above keeps stepping). Camera and frustum use InternalY.
            double cx = pos.X + 0.5 - cam.X, cy = pos.InternalY + 0.5 - cam.Y, cz = pos.Z + 0.5 - cam.Z;
            if (cx * cx + cy * cy + cz * cz > CullDistance * CullDistance) return;
            if (!rpi.DefaultFrustumCuller.SphereInFrustum(pos.X + 0.5, pos.InternalY + 0.5, pos.Z + 0.5, 1.0)) return;
            rpi.GlDisableCullFace();
            rpi.GlToggleBlend(false);
            IStandardShaderProgram prog = rpi.PreparedStandardShader(pos.X, pos.InternalY, pos.Z, null);
            prog.Tex2D = texId;
            FillPlateMatrix(mat, cam);
            prog.ModelMatrix = mat.Values;
            prog.ViewMatrix = rpi.CameraMatrixOriginf;
            prog.ProjectionMatrix = rpi.CurrentProjectionMatrix;
            rpi.RenderMesh(meshRef);
            prog.Stop();
        }

        private void Step(float dt)
        {
            if (dt <= 0f) return;
            if (downDir != 0)
            {
                float target = downDir * FallAngle;
                omega += downDir * 22f * dt;                       // gravity-like pull towards the fall side
                theta += omega * dt;
                if (theta * downDir >= FallAngle)
                {
                    theta = target;
                    omega = omega * downDir > 0 ? -omega * 0.28f : omega;
                    if (Math.Abs(omega) < 0.7f) omega = 0f;
                }
                return;
            }
            float acc = -W0 * W0 * theta - 2f * Zeta * W0 * omega;
            omega += acc * dt;
            theta += omega * dt;
            if (theta > MaxSwing) { theta = MaxSwing; omega = -Math.Abs(omega) * 0.4f; }
            else if (theta < -MaxSwing) { theta = -MaxSwing; omega = Math.Abs(omega) * 0.4f; }
            if (Math.Abs(theta) < 0.0008f && Math.Abs(omega) < 0.004f) { theta = 0f; omega = 0f; }
        }

        /// <summary>Camera-relative model matrix of the swinging plate (shape space to world). Anchors append their own transform.</summary>
        public void FillPlateMatrix(Matrixf m, Vec3d cam)
        {
            m.Identity();
            m.Translate((float)(pos.X - cam.X), (float)(pos.InternalY - cam.Y), (float)(pos.Z - cam.Z));   // review-2026-12: InternalY (camera space)
            m.Translate(0.5f, 0f, 0.5f);
            m.RotateY(rotYRad);
            m.Translate(-0.5f, 0f, -0.5f);
            m.Translate(pivotX, pivotY, pivotZ);
            m.RotateX(theta);
            m.Translate(-pivotX, -pivotY, -pivotZ);
        }

        public void Dispose()
        {
            meshRef?.Dispose();
            meshRef = null;
        }
    }
}
