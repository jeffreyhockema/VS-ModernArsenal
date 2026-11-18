using System;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// Draws the local player's first-person gun (body + moving parts) in the Opaque stage with its OWN projection
    /// (view-model FOV, independent of the world FOV and of the ADS zoom) and the pose computed by <see cref="ViewModelAnimator"/>.
    ///
    /// It reproduces what vanilla does for first-person held items (EntityPlayerShapeRenderer.DoRender3DOpaque + RenderItem,
    /// VS 1.22.7): Set3DProjection(zfar, fov) / Reset3DProjection, ModSystemFpHands.fpModeItemShader (the "standard" shader with
    /// ALLOWDEPTHOFFSET and depthOffset, so the gun never clips into walls) and the same uniforms. The model matrix is
    /// inverse(view) · eyeMatrix, so world-space normals, light direction and fog behave exactly like a vanilla held item.
    /// The vanilla held item is hidden in first person (MAItemFirearm.OnBeforeRender sets ModelRef = null; the FP hands are
    /// hidden through FpHandsHider). Third person is untouched.
    /// </summary>
    public class ViewModelRenderer : IRenderer
    {
        private readonly ICoreClientAPI capi;
        private readonly FirearmClient fc;
        private ModSystemFpHands fpHands;
        private bool fpHandsLooked;

        private readonly float[] invView = Mat4f.Create();
        private readonly float[] model = Mat4f.Create();
        private readonly Vec4f white = new Vec4f(1, 1, 1, 1);
        private readonly Vec4f noGlow = new Vec4f(0, 0, 0, 0);
        private Vec4f light = new Vec4f(1, 1, 1, 1);
        private long lightMs;

        public double RenderOrder => 0.42;
        public int RenderRange => 1;

        public ViewModelRenderer(ICoreClientAPI capi, FirearmClient fc)
        {
            this.capi = capi;
            this.fc = fc;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "modernarsenal-viewmodel");
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (!fc.ViewModelActive || fc.HideHeldGun || capi.HideGuis) return; // scope overlay up at full ADS: no gun
            ViewModelAnimator a = fc.VmAnim;
            VmMeshSet set = fc.VmSet;
            if (set?.Body == null || !a.HasPose) return;

            if (!fpHandsLooked)
            {
                fpHandsLooked = true;
                try { fpHands = capi.ModLoader.GetModSystem<ModSystemFpHands>(); } catch (Exception) { fpHands = null; }
            }

            IRenderAPI rapi = capi.Render;
            var ent = capi.World.Player.Entity;
            long nowMs = capi.ElapsedMilliseconds;
            if (nowMs - lightMs > 100 || lightMs == 0)
            {
                lightMs = nowMs;
                light = capi.World.BlockAccessor.GetLightRGBs((int)ent.Pos.X, (int)(ent.Pos.InternalY + ent.LocalEyePos.Y), (int)ent.Pos.Z) ?? light;
            }

            rapi.Set3DProjection(rapi.ShaderUniforms.ZFar, a.Fov * GameMath.DEG2RAD);
            IShaderProgram prog = fpHands?.fpModeItemShader;
            bool fpShader = prog != null;
            if (!fpShader) prog = rapi.StandardShader;
            prog.Use();
            if (fpShader)
            {
                prog.Uniform("depthOffset", -0.3f - GameMath.Max(0f, capi.Settings.Int["fieldOfView"] / 90f - 1f) / 2f);
                prog.Uniform("ssaoAttn", 1f);
            }
            prog.Uniform("dontWarpVertices", 1);
            prog.Uniform("addRenderFlags", 0);
            prog.Uniform("normalShaded", 1);
            prog.Uniform("tempGlowMode", 0);
            prog.Uniform("rgbaTint", white);
            prog.Uniform("alphaTest", 0.05f);
            prog.Uniform("damageEffect", 0f);
            prog.Uniform("overlayOpacity", 0f);
            prog.Uniform("averageColor", white);
            prog.Uniform("extraGlow", 0);
            prog.Uniform("rgbaAmbientIn", rapi.AmbientColor);
            prog.Uniform("rgbaLightIn", light);
            prog.Uniform("rgbaGlowIn", noGlow);
            prog.Uniform("rgbaFogIn", rapi.FogColor);
            prog.Uniform("fogMinIn", rapi.FogMin);
            prog.Uniform("fogDensityIn", rapi.FogDensity);
            prog.UniformMatrix("projectionMatrix", rapi.CurrentProjectionMatrix);
            prog.UniformMatrix("viewMatrix", rapi.CameraMatrixOriginf);
            Mat4f.Invert(invView, rapi.CameraMatrixOriginf);

            rapi.GlDisableCullFace();
            Draw(prog, set.Body, a.GunMat);
            for (int i = 0; i < a.PartCount; i++)
                if (!a.PartHidden[i] && set.PartRefs[i] != null) Draw(prog, set.PartRefs[i], a.PartMats[i]);
            rapi.GlEnableCullFace();

            prog.Stop();
            rapi.Reset3DProjection();
        }

        private void Draw(IShaderProgram prog, MultiTextureMeshRef mesh, float[] eyeMat)
        {
            Mat4f.Mul(model, invView, eyeMat);
            prog.UniformMatrix("modelMatrix", model);
            capi.Render.RenderMultiTextureMesh(mesh, "tex");
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Opaque);
        }
    }
}
