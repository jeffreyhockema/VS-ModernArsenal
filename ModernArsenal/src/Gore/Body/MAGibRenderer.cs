using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Body
{
    /// <summary>
    /// W3 (client). Draws a <see cref="MAEntityGib"/>: its mesh (built once by <see cref="GibMeshBuilder"/>) with the standard
    /// shader in the entity atlas, lit from the block light at the piece, in the opaque and shadow passes.
    /// Motion is cosmetic and local: the piece tumbles while it flies (angular velocity from the gib seed), and when it comes to
    /// rest it rolls onto its broadest side and its lowest vertex is put on the ground (no floating limbs). When the server flags
    /// it as rotting it sinks and shrinks away. A stump cap decal (W2) sits on the cut end of severed parts.
    /// </summary>
    public sealed class MAGibRenderer : EntityRenderer
    {
        private MultiTextureMeshRef meshRef;
        private GibMesh mesh;
        private bool built, buildFailed;
        private bool builtAsBundle;
        private readonly float[] modelMat = Mat4f.Create();
        private readonly float[] tmpMat = new float[16];
        private readonly float[] q = { 0, 0, 0, 1 }, qRest = { 0, 0, 0, 1 }, qTmp = new float[4], qStep = new float[4];
        private float angSpeed;
        private float axX, axY, axZ;
        private readonly Vec3d lerpPos = new Vec3d();
        private readonly Vec3d lastPos = new Vec3d();
        private float still, settleT, airTime;
        private bool settled, landedOnce;
        private float restY, curY;
        private float fadeT;
        private float scale = 1f;
        private float boxH = 0.2f;
        private Vec4f lightRgbs = new Vec4f(1, 1, 1, 1);
        private static readonly Vec4f NoGlow = new Vec4f(0, 0, 0, 0);
        private float lightAccum = 1f;
        private GibCapAnchor cap;
        private int capHandle;
        private bool renderedThisFrame;

        public MAGibRenderer(Entity entity, ICoreClientAPI api) : base(entity, api)
        {
            float[] q0 = (entity.WatchedAttributes[MAEntityGib.AttrQuat] as FloatArrayAttribute)?.value;
            if (q0 != null && q0.Length == 4) { q[0] = q0[0]; q[1] = q0[1]; q[2] = q0[2]; q[3] = q0[3]; BodyMath.QuatNormalize(q); }
            scale = GameMath.Clamp(entity.WatchedAttributes.GetFloat(MAEntityGib.AttrScale, 1f), 0.1f, 4f);
            float[] box = (entity.WatchedAttributes[MAEntityGib.AttrBox] as FloatArrayAttribute)?.value;
            if (box != null && box.Length >= 2) boxH = box[1];
            var rng = new GoreRng(entity.WatchedAttributes.GetInt(GoreIds.AttrGibSeed));
            axX = rng.NextSigned(); axY = rng.NextSigned(); axZ = rng.NextSigned();
            angSpeed = rng.Range(5f, 13f);
            lerpPos.Set(entity.Pos.X, entity.Pos.InternalY, entity.Pos.Z);
            lastPos.Set(lerpPos);
            curY = boxH * 0.5f;
        }

        private void EnsureMesh()
        {
            bool bundle = GoreSettings.EffectiveLevel != GoreLevel.Full;
            if (built && bundle == builtAsBundle) return;
            if (buildFailed && bundle == builtAsBundle) return;
            DisposeMesh();
            built = true;
            builtAsBundle = bundle;
            try
            {
                mesh = GibMeshBuilder.Build(capi, entity, bundle);
                if (mesh?.Mesh == null) { buildFailed = true; return; }
                meshRef = capi.Render.UploadMultiTextureMesh(mesh.Mesh);
                if (mesh.IsPart && !bundle) RegisterCap();
            }
            catch (Exception e)
            {
                buildFailed = true;
                SafeRun.Warn(capi.Logger, "client.gore-gibmesh", "Gore: a gib mesh could not be built (drawn as nothing)", e);
            }
        }

        private void RegisterCap()
        {
            IGoreDecals decals = GoreClientServices.Decals;
            if (decals == null || mesh?.CapLocal == null) return;
            GoreMaterial mat = GoreMaterialTable.Current.Get(entity.WatchedAttributes.GetString(GoreIds.AttrGibMaterial)) ?? GoreMaterialTable.Current.Get("blood");
            string ws = mat?.WoundSet ?? "flesh";
            // review-2026-12: the body client's cached atlas index (this re-parsed decalatlas.json for every part gib)
            DecalAtlasIndex idx = BodyClient.Instance?.AtlasIndex ?? DecalAtlasIndex.Load(capi);
            string set = idx.VariantCount("stump-" + ws) > 0 ? "stump-" + ws : idx.VariantCount("wound-" + ws) > 0 ? "wound-" + ws : "stump-flesh";
            cap = new GibCapAnchor(this);
            try { capHandle = decals.AddAttached(cap, new AttachedDecalSpec { Set = set, Variant = entity.WatchedAttributes.GetInt(GoreIds.AttrGibSeed) & 7, Color = ColorUtil.WhiteArgb }); }
            catch (Exception) { capHandle = 0; }
        }

        public override void BeforeRender(float dt)
        {
            renderedThisFrame = false;
            if (capi.IsGamePaused) return;
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            if (cam == null) return;
            double dx = entity.Pos.X - cam.X, dy = entity.Pos.InternalY - cam.Y, dz = entity.Pos.Z - cam.Z;
            if (dx * dx + dy * dy + dz * dz > 64 * 64) return;
            EnsureMesh();
            Simulate(dt);
        }

        private void Simulate(float dt)
        {
            dt = Math.Min(dt, 0.1f);
            // smooth the interpolated position a little (like EntityItemRenderer)
            lerpPos.X += (entity.Pos.X - lerpPos.X) * Math.Min(1, 22 * dt);
            lerpPos.Y += (entity.Pos.InternalY - lerpPos.Y) * Math.Min(1, 22 * dt);
            lerpPos.Z += (entity.Pos.Z - lerpPos.Z) * Math.Min(1, 22 * dt);
            double moved = Math.Abs(entity.Pos.X - lastPos.X) + Math.Abs(entity.Pos.InternalY - lastPos.Y) + Math.Abs(entity.Pos.Z - lastPos.Z);
            double fall = lastPos.Y - entity.Pos.InternalY;
            lastPos.Set(entity.Pos.X, entity.Pos.InternalY, entity.Pos.Z);
            airTime += dt;
            still = moved < 0.004 ? still + dt : 0;
            bool resting = airTime > 0.3f && (still > 0.15f || (entity.OnGround && moved < 0.02));
            if (!settled && resting)
            {
                settled = true;
                settleT = 0;
                ComputeRest();
                if (!landedOnce)
                {
                    landedOnce = true;
                    OnLanded();
                }
            }
            else if (settled && moved > 0.06)
            {
                settled = false;   // knocked again (explosion): tumble a bit
                angSpeed = Math.Max(angSpeed * 0.5f, 3f);
                airTime = 0.2f;
            }

            if (!settled)
            {
                BodyMath.QuatAxisAngle(axX, axY, axZ, angSpeed * dt, qStep);
                BodyMath.QuatMul(qStep, q, qTmp);
                Array.Copy(qTmp, q, 4);
                BodyMath.QuatNormalize(q);
                curY += (boxH * 0.5f - curY) * Math.Min(1, 10 * dt);
            }
            else
            {
                settleT += dt;
                float t = Math.Min(1f, 8f * dt);
                BodyMath.QuatSlerp(q, qRest, t, qTmp);
                Array.Copy(qTmp, q, 4);
                curY += (restY - curY) * Math.Min(1, 8 * dt);
            }
            if (entity.WatchedAttributes.GetBool(MAEntityGib.AttrFade)) fadeT = Math.Min(MAEntityGib.FadeSeconds, fadeT + dt);
        }

        /// <summary>Resting orientation: the down axis is one of the two SHORT box axes (the long one lies flat), lowest vertex on the ground.</summary>
        private void ComputeRest()
        {
            if (mesh == null) { Array.Copy(q, qRest, 4); restY = boxH * 0.5f; return; }
            float ex = mesh.MaxX - mesh.MinX, ey = mesh.MaxY - mesh.MinY, ez = mesh.MaxZ - mesh.MinZ;
            float emax = Math.Max(ex, Math.Max(ey, ez));
            if (emax < 1e-4f) emax = 1;
            // world down in mesh space
            float[] inv = { -q[0], -q[1], -q[2], q[3] };
            BodyMath.QuatRotate(inv, 0, -1, 0, out float dx, out float dy, out float dz);
            // the piece comes to rest on the box side that points most downwards, preferring broad sides (a short extent along
            // the down axis = low and stable): a limb lies flat, a head lies on its side, nothing stands on its end
            float best = float.MinValue; float bx = 0, by = -1, bz = 0;
            for (int a = 0; a < 3; a++)
            {
                float ext = (a == 0 ? ex : a == 1 ? ey : ez) / emax;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    float vx = a == 0 ? sg : 0, vy = a == 1 ? sg : 0, vz = a == 2 ? sg : 0;
                    float score = (vx * dx + vy * dy + vz * dz) - 1.5f * ext;
                    if (score > best) { best = score; bx = vx; by = vy; bz = vz; }
                }
            }
            // world direction of the chosen axis now, and the shortest arc that turns it straight down
            BodyMath.QuatRotate(q, bx, by, bz, out float wx, out float wy, out float wz);
            float cx = wy * 0 - wz * -1, cy = wz * 0 - wx * 0, cz = wx * -1 - wy * 0;   // cross(w, down)
            float dot = -wy;
            float ang = (float)Math.Acos(GameMath.Clamp(dot, -1f, 1f));
            if (cx * cx + cy * cy + cz * cz < 1e-8f) { cx = 1; cy = 0; cz = 0; }
            BodyMath.QuatAxisAngle(cx, cy, cz, ang, qStep);
            BodyMath.QuatMul(qStep, q, qRest);
            BodyMath.QuatNormalize(qRest);
            // lowest vertex of the mesh in that orientation
            float minY = float.MaxValue;
            float[] xyz = mesh.Mesh.xyz;
            int n = mesh.Mesh.VerticesCount;
            for (int i = 0; i < n; i++)
            {
                BodyMath.QuatRotate(qRest, xyz[i * 3], xyz[i * 3 + 1], xyz[i * 3 + 2], out _, out float ry, out _);
                if (ry < minY) minY = ry;
            }
            restY = minY == float.MaxValue ? boxH * 0.5f : -minY * scale + 0.002f;
        }

        private void OnLanded()
        {
            if (GoreSettings.EffectiveLevel == GoreLevel.Off) return;
            try
            {
                // head-burst bits: a tiny splat, no thud each (several land at once)
                bool bit = (entity as MAEntityGib)?.IsBurstBit == true;
                if (!bit) SoundUtil.PlayAt(capi.World, GoreIds.SndGibLand, entity.Pos.X, entity.Pos.InternalY, entity.Pos.Z, null, 16f, 0.6f, true);
                IGoreFxClient fx = GoreClientServices.Fx;
                if (fx != null && mesh != null && !builtAsBundle)
                {
                    fx.Spray(new SprayRequest
                    {
                        Origin = new Vec3d(entity.Pos.X, entity.Pos.InternalY + 0.05, entity.Pos.Z),
                        Dir = new Vec3d(0, 1, 0),
                        ConeDeg = 70,
                        Material = entity.WatchedAttributes.GetString(GoreIds.AttrGibMaterial) ?? "blood",
                        Count = bit ? 2 : 5,
                        Speed = 1.2f,
                        Size = bit ? 0.045f : 0.06f,
                        Splats = true,
                        Seed = entity.WatchedAttributes.GetInt(GoreIds.AttrGibSeed),
                    });
                }
            }
            catch (Exception e) { SafeRun.Warn(capi.Logger, "client.gore-gibland", "Gore: gib landing fx failed", e); }
        }

        public override void DoRender3DOpaque(float dt, bool isShadowPass)
        {
            if (meshRef == null || meshRef.Disposed) return;
            if (isShadowPass && !entity.IsRendered) return;
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            if (cam == null) return;
            BuildModelMatrix(cam);
            IRenderAPI rapi = capi.Render;
            if (isShadowPass)
            {
                float[] mvp = Mat4f.Mul(tmpMat, rapi.CurrentModelviewMatrix, modelMat);
                Mat4f.Mul(mvp, rapi.CurrentProjectionMatrix, mvp);
                rapi.CurrentActiveShader.UniformMatrix("mvpMatrix", mvp);
                rapi.CurrentActiveShader.Uniform("origin", 0f, 0f, 0f);
                rapi.RenderMultiTextureMesh(meshRef, "tex2d");
                return;
            }
            lightAccum += dt;
            if (lightAccum > 0.2f)
            {
                lightAccum = 0;
                BlockPos bp = entity.Pos.AsBlockPos;
                lightRgbs = capi.World.BlockAccessor.GetLightRGBs(bp.X, bp.InternalY, bp.Z);
            }
            IStandardShaderProgram prog = rapi.StandardShader;
            prog.Use();
            prog.RgbaTint = ColorUtil.WhiteArgbVec;
            prog.DontWarpVertices = 0;
            prog.NormalShaded = 1;
            prog.AlphaTest = 0.05f;
            prog.DamageEffect = 0;
            prog.AddRenderFlags = 0;
            prog.OverlayOpacity = 0;
            prog.ExtraGlow = 0;
            prog.RgbaAmbientIn = rapi.AmbientColor;
            prog.RgbaLightIn = lightRgbs;
            prog.RgbaGlowIn = NoGlow;
            prog.RgbaFogIn = rapi.FogColor;
            prog.FogMinIn = rapi.FogMin;
            prog.FogDensityIn = rapi.FogDensity;
            prog.ExtraGodray = 0;
            prog.ProjectionMatrix = rapi.CurrentProjectionMatrix;
            prog.ViewMatrix = rapi.CameraMatrixOriginf;
            prog.ModelMatrix = modelMat;
            rapi.RenderMultiTextureMesh(meshRef, "tex");
            prog.Stop();
            renderedThisFrame = true;
        }

        private void BuildModelMatrix(Vec3d cam)
        {
            float fade = fadeT / MAEntityGib.FadeSeconds;
            float s = scale * (1f - 0.85f * fade);
            float y = curY - 0.15f * fade;
            Mat4f.Identity(modelMat);
            Mat4f.Translate(modelMat, modelMat, (float)(lerpPos.X - cam.X), (float)(lerpPos.Y - cam.Y) + y, (float)(lerpPos.Z - cam.Z));
            // quaternion -> rotation matrix
            Mat4f.FromQuat(tmpMat, q);
            Mat4f.Mul(modelMat, modelMat, tmpMat);
            Mat4f.Scale(modelMat, modelMat, s, s, s);
        }

        internal bool CapMatrix(float[] outMat)
        {
            if (!renderedThisFrame || mesh?.CapLocal == null || fadeT > 0.2f || !GoreSettings.ShowDismemberment) return false;
            Mat4f.Mul(outMat, modelMat, mesh.CapLocal);
            return true;
        }

        internal Vec3d CapPosition => lerpPos;
        internal bool CapDead => entity.State == EnumEntityState.Despawned || meshRef == null;

        private void DisposeMesh()
        {
            if (capHandle > 0)
            {
                try { GoreClientServices.Decals?.RemoveAttached(capHandle); } catch (Exception) { }
                capHandle = 0;
            }
            cap?.Kill();
            cap = null;
            meshRef?.Dispose();
            meshRef = null;
            mesh = null;
        }

        public override void Dispose()
        {
            DisposeMesh();
        }

        /// <summary>The stump cap on the gib's cut end, positioned from the renderer's matrix of this frame.</summary>
        private sealed class GibCapAnchor : IDecalAnchor
        {
            private MAGibRenderer r;
            public GibCapAnchor(MAGibRenderer r) { this.r = r; }
            public void Kill() => r = null;
            public bool TryGetMatrix(float[] outMat16) => r != null && r.CapMatrix(outMat16);
            public Vec3d Position => r?.CapPosition ?? new Vec3d();
            public bool Dead => r == null || r.CapDead;
        }
    }
}
