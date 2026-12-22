using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Gunsmith;
using ModernArsenal.Shared;

namespace ModernArsenal.Tripod
{
    /// <summary>
    /// Draws the moving part of a tripod (CLIENT, opaque pass): the cradle (pintle fork + T&amp;E screw, shapes/block/tripod-m192-cradle)
    /// and the mounted gun with its attachments and finish (the gun rack's composite mesh, AttachmentRenderer.GetRackMesh), turned
    /// to the gunner's clamped yaw / elevation about the pintle. The legs and head are the static block mesh.
    /// The local gunner in first person sees the view model instead (the world gun would sit under the camera).
    /// Per frame: no allocations (matrix and angles are fields; meshes are rebuilt only when the gun / atlas changes).
    /// </summary>
    public sealed class TripodGunRenderer : IRenderer, IDisposable
    {
        private readonly ICoreClientAPI capi;
        private readonly MABETripod be;
        private readonly Matrixf mat = new Matrixf();
        private MultiTextureMeshRef gunRef, cradleRef;
        private string gunKey;
        private int generation = -1;
        private bool dirty = true, cradleFailed, disposed;
        private double curYaw = double.NaN, curElev;
        private float frameDt;
        private readonly Action inner;   // cached: no closure per frame

        public double RenderOrder => 0.5;
        public int RenderRange => 64;

        public TripodGunRenderer(ICoreClientAPI capi, MABETripod be)
        {
            this.capi = capi;
            this.be = be;
            inner = () => Render(frameDt);
            capi.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "matripod");
        }

        public void MarkGunChanged() => dirty = true;

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (disposed) return;
            frameDt = dt;
            SafeRun.Guard(capi.Logger, "client.tripod.render", inner);
        }

        private void Render(float dt)
        {
            if (generation != AttachmentRenderer.Generation) { DisposeMeshes(); generation = AttachmentRenderer.Generation; dirty = true; cradleFailed = false; }
            if (dirty) RebuildGun();
            if (cradleRef == null && !cradleFailed) BuildCradle();

            // --- angles: the gunner's look, clamped to the M192's arc (remote gunners: their interpolated look, eased a little)
            TripodArc arc = be.Arc;
            EntityAgent op = be.MountedBy;
            EntityPlayer self = capi.World.Player?.Entity;
            double yaw = arc.CentreYaw, elev = 0;
            if (op != null)
            {
                yaw = arc.ClampYaw(op.Pos.Yaw);
                elev = arc.ElevationOf(op.Pos.Pitch);
            }
            if (double.IsNaN(curYaw) || op == self) { curYaw = yaw; curElev = elev; }
            else
            {
                double k = Math.Min(1.0, dt * 18.0);
                curYaw = TripodArc.Wrap2Pi(curYaw + TripodArc.AngleDiff(curYaw, yaw) * k);
                curElev += (elev - curElev) * k;
            }

            // review-2026-12: the world gun is hidden for its own gunner only while the view model really draws it
            // (not in vanilla immersive first person, nor after the view model has disabled itself)
            bool hideGun = op != null && op == self && capi.World.Player.CameraMode == EnumCameraMode.FirstPerson
                && (Firearms.Client.FirearmClient.Instance?.ViewModelActive ?? false);
            if (gunRef == null && cradleRef == null) return;

            IRenderAPI rpi = capi.Render;
            Vec3d cam = self?.CameraPos;
            if (cam == null) return;
            BlockPos pos = be.Pos;
            // review-2026-12: the engine ignores RenderRange, so cull here (distance, then frustum) before any GL work
            double cx = pos.X + 0.5, cy = pos.InternalY + 0.5, cz = pos.Z + 0.5;   // InternalY: CameraPos and the culler are in internal (dimension-encoded) world coordinates
            if (cam.SquareDistanceTo(cx, cy, cz) > 64.0 * 64.0) return;
            if (!rpi.DefaultFrustumCuller.SphereInFrustum(cx, cy, cz, 1.5)) return;
            rpi.GlDisableCullFace();
            rpi.GlToggleBlend(true);
            IStandardShaderProgram prog = rpi.PreparedStandardShader(pos.X, pos.Y, pos.Z);
            prog.ViewMatrix = rpi.CameraMatrixOriginf;
            prog.ProjectionMatrix = rpi.CurrentProjectionMatrix;

            // pivot = the pintle top; RotateY(yaw + PI) turns the north-authored frame (-Z forward) to the gun yaw, RotateX lifts the muzzle
            float a = (float)(curYaw + Math.PI), b = (float)curElev;
            double px = pos.X - cam.X + 0.5, py = pos.Y - cam.Y + TripodGeometry.PintleHeight, pz = pos.Z - cam.Z + 0.5;

            if (cradleRef != null)
            {
                prog.ModelMatrix = mat.Identity().Translate(px, py, pz).RotateY(a).RotateX(b)
                    .Translate(-0.5f, -(float)TripodGeometry.PintleHeight, -0.5f).Values;
                rpi.RenderMultiTextureMesh(cradleRef, "tex");
            }
            if (gunRef != null && !hideGun)
            {
                // item mesh: muzzle along +X, authored at 2x; RotateY(90) turns +X to -Z, the pins go onto the pintle
                float s = (float)TripodGeometry.GunScale;
                prog.ModelMatrix = mat.Identity().Translate(px, py, pz).RotateY(a).RotateX(b).RotateY(GameMath.PIHALF)
                    .Scale(s, s, s).Translate(-(float)(TripodGeometry.PinX / 16.0), -(float)(TripodGeometry.PinY / 16.0), -(float)(TripodGeometry.PinZ / 16.0)).Values;
                rpi.RenderMultiTextureMesh(gunRef, "tex");
            }
            prog.Stop();
        }

        private void RebuildGun()
        {
            dirty = false;
            ItemStack st = be.GunSlot?.Itemstack;
            string key = st?.Collectible?.Code == null ? null : st.Collectible.Code + "|" + AttachmentUtil.CacheKey(st) + CamoUtil.CacheKeySuffix(st);
            if (key == gunKey && (gunRef != null || key == null)) return;
            gunRef?.Dispose();
            gunRef = null;
            gunKey = key;
            if (st == null) return;
            MeshData m = AttachmentRenderer.GetRackMesh(capi, st);   // cached, block atlas, attachments + finish; not modified here
            if (m != null && m.VerticesCount > 0) gunRef = capi.Render.UploadMultiTextureMesh(m);
        }

        private void BuildCradle()
        {
            try
            {
                Shape shape = capi.Assets.TryGet(new AssetLocation(ArsenalIds.ModId, "shapes/block/tripod-m192-cradle.json"))?.ToObject<Shape>();
                if (shape == null || be.Block == null) { cradleFailed = true; return; }
                capi.Tesselator.TesselateShape(be.Block, shape, out MeshData m);
                if (m == null || m.VerticesCount == 0) { cradleFailed = true; return; }
                cradleRef = capi.Render.UploadMultiTextureMesh(m);
            }
            catch (Exception e)
            {
                cradleFailed = true;
                SafeRun.Warn(capi.Logger, "client.tripod.cradle", "Tripod cradle mesh failed", e);
            }
        }

        private void DisposeMeshes()
        {
            gunRef?.Dispose();
            gunRef = null;
            cradleRef?.Dispose();
            cradleRef = null;
            gunKey = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Opaque);
            DisposeMeshes();
        }
    }
}
