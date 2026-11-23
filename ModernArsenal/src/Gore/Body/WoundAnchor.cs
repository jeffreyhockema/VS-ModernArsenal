using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 (client). Places one wound decal on an animated body every frame (GORE_ARCHITECTURE §3.3):
    /// <c>EntityShapeRenderer.ModelMat * Joint[JointId] * T(shape offset) * Bind(element) * T(local) * faceBasis * R(rot) * S(size)</c>.
    /// v06p-gorefix: the joint matrix comes from THIS entity's animator (<see cref="PoseMatrices"/>), not from the element's
    /// <c>AnimModelMatrix</c>, which every entity of the same type shares (wounds floated above a corpse where a living creature of
    /// the same type would have stood). The element, its joint and <c>T(offset) * Bind * local</c> are resolved once and again
    /// whenever the animator instance changes (re-tesselation after a sever). Allocation-free per frame.
    /// </summary>
    internal sealed class WoundAnchor : IDecalAnchor
    {
        private readonly ICoreClientAPI capi;
        private readonly Entity entity;
        public readonly WoundRecord Record;
        private readonly float[] local = new float[16];
        private readonly float[] tmp = new float[16];
        private IAnimator cachedAnimator;
        private ElementPose pose;
        // v06p-gorefix: T(shape offset) * Bind(element) * local and the element's joint, resolved with the animator
        private readonly float[] boundLocal = new float[16];
        private readonly float[] bindTmp = new float[16];
        private int jointId;
        private bool hasBind;
        private bool dead;
        private readonly Vec3d position = new Vec3d();
        private long lastFrame = -1;

        public WoundAnchor(ICoreClientAPI capi, Entity entity, WoundRecord rec, GoreMaterial mat)
        {
            this.capi = capi;
            this.entity = entity;
            Record = rec;
            float size = rec.SizeBlocks;
            if (GoreSettings.EffectiveLevel == GoreLevel.Reduced) size *= 0.7f;
            float sx = size, sy = size;
            if (rec.Kind == WoundKind.Graze) { sx = size * 1.7f; sy = size * 0.75f; }
            // lift off the face a hair (more for big marks, they span more of a possibly uneven surface)
            float lift = 0.003f + 0.01f * Math.Min(1f, size);
            BodyMath.WoundLocal(local, rec.X, rec.Y, rec.Z, rec.Face, rec.RotDeg * GameMath.DEG2RAD, sx, sy, lift);
            // until the first matrix: the body's middle, not its feet. The attached-decal store culls by this point (frustum
            // sphere of 1.5 blocks) BEFORE it asks for the matrix, so a feet position that is off screen (close up, scoped, a big
            // bear) used to hide every new wound for good (v0.4 fix).
            Cuboidf sb = entity.SelectionBox;
            position.Set(entity.Pos.X, entity.Pos.InternalY + (sb != null ? (sb.Y1 + sb.Y2) * 0.5 : 0.5), entity.Pos.Z);
        }

        /// <summary>
        /// Culling point. Follows the entity every call unless this frame's wound matrix has just refreshed it: the matrix is only
        /// computed for wounds that survive the culling, so a wound that was off screen used to keep its old position while the
        /// creature walked away or turned, and stayed culled (invisible) after the camera came back.
        /// </summary>
        public Vec3d Position
        {
            get
            {
                if (lastFrame < 0 || capi.InWorldEllapsedMilliseconds - lastFrame > 60)
                {
                    Cuboidf sb = entity.SelectionBox;
                    position.Set(entity.Pos.X, entity.Pos.InternalY + (sb != null ? (sb.Y1 + sb.Y2) * 0.5 : 0.5), entity.Pos.Z);
                }
                return position;
            }
        }

        public bool Dead => dead || entity == null || entity.State == EnumEntityState.Despawned;

        public void Kill() => dead = true;

        public bool TryGetMatrix(float[] outMat16)
        {
            if (Dead || outMat16 == null || outMat16.Length < 16) return false;
            if (!(entity.Properties?.Client?.Renderer is EntityShapeRenderer esr) || !entity.IsRendered) return false;
            if (!GoreSettings.ShowWoundsOn(entity is EntityPlayer)) return false;
            if (Record.Kind == WoundKind.Stump && !GoreSettings.ShowDismemberment) return false;
            IClientPlayer me = capi.World.Player;
            if (me != null && entity == me.Entity && me.CameraMode == EnumCameraMode.FirstPerson) return false;
            ElementPose p = Pose();
            if (p?.ForElement == null) return false;
            float[] joints = PoseMatrices.Joints(cachedAnimator);
            if (joints != null ? !hasBind : p.AnimModelMatrix == null) return false;
            Vec3d cam = me?.Entity?.CameraPos;
            if (cam != null)
            {
                double dx = entity.Pos.X - cam.X, dy = entity.Pos.InternalY - cam.Y, dz = entity.Pos.Z - cam.Z;
                float lod = GoreSettings.LodDistance;
                if (dx * dx + dy * dy + dz * dz > lod * lod) return false;
            }
            if (joints != null)
            {
                // this entity's own joint matrix: what the GPU skins its mesh with this frame
                if (!PoseMatrices.Compose(joints, jointId, boundLocal, tmp)) return false;
                Mat4f.Mul(outMat16, esr.ModelMat, tmp);
            }
            else Compose(esr.ModelMat, p, outMat16);   // an animator without a joint array (none known on the client): pre-v06p path
            if (cam != null) position.Set(outMat16[12] + cam.X, outMat16[13] + cam.Y, outMat16[14] + cam.Z);
            lastFrame = capi.InWorldEllapsedMilliseconds;
            return true;
        }

        /// <summary>World position (InternalY) of the wound centre this frame; false when it is not placeable now.</summary>
        public bool TryGetWorldPoint(out Vec3d world)
        {
            world = position;
            if (lastFrame >= 0 && capi.InWorldEllapsedMilliseconds - lastFrame < 250) return true;
            return TryGetMatrix(tmpOut);
        }
        private readonly float[] tmpOut = new float[16];

        private ElementPose Pose()
        {
            IAnimator anim = entity.AnimManager?.Animator;
            if (!ReferenceEquals(anim, cachedAnimator))
            {
                cachedAnimator = anim;
                pose = anim?.GetPosebyName(Record.Element);
                ResolveBind();
            }
            return pose;
        }

        /// <summary>boundLocal = T(shape offset) * Bind(element) * local (the mesh is translated by the shape offset before skinning).</summary>
        private void ResolveBind()
        {
            hasBind = false;
            ShapeElement el = pose?.ForElement;
            if (el == null || !PoseMatrices.TryBind(el, bindTmp)) return;
            jointId = el.JointId;
            Mat4f.Mul(boundLocal, bindTmp, local);
            CompositeShape cs = entity.Properties?.Client?.Shape;
            boundLocal[12] += cs?.offsetX ?? 0; boundLocal[13] += cs?.offsetY ?? 0; boundLocal[14] += cs?.offsetZ ?? 0;
            hasBind = true;
        }

        /// <summary>Pre-v06p path (the shared AnimModelMatrix), only for an animator without a per-entity joint array.</summary>
        private void Compose(float[] modelMat, ElementPose p, float[] outMat)
        {
            CompositeShape cs = entity.Properties.Client.Shape;
            float ox = cs?.offsetX ?? 0, oy = cs?.offsetY ?? 0, oz = cs?.offsetZ ?? 0;
            Mat4f.Mul(tmp, p.AnimModelMatrix, local);
            if ((ox != 0 || oy != 0 || oz != 0) && p.ForElement?.inverseModelTransform != null)
            {
                // the mesh is translated by the shape offset before skinning: + linear(Anim * inverseRest) * offset
                float[] a = p.AnimModelMatrix, inv = p.ForElement.inverseModelTransform;
                Mat4f.Mul(outMat, a, inv);
                BodyMath.TransformVector(outMat, ox, oy, oz, out double tx, out double ty, out double tz);
                tmp[12] += (float)tx; tmp[13] += (float)ty; tmp[14] += (float)tz;
            }
            Mat4f.Mul(outMat, modelMat, tmp);
        }
    }
}
