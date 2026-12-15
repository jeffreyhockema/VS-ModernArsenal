using System;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Shared;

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
    /// Light: like EntityShapeRenderer.BeforeRender, the brighter of the block light at the feet and one block above, sampled
    /// every frame, eased over ~0.15 s so walking past a torch does not pop, plus the muzzle-flash light pulse while firing.
    /// The vanilla held item is hidden in first person (MAItemFirearm.OnBeforeRender sets ModelRef = null; the FP hands are
    /// hidden through FpHandsHider). Third person is untouched.
    /// Exceptions never escape (client renderers are not guarded by VS): the GL state is restored in finally, the error is
    /// logged as a throttled warning, and after repeated failures the custom renderer switches itself off for the session.
    /// </summary>
    public class ViewModelRenderer : IRenderer
    {
        private const string GuardKey = "client.viewmodel.render";
        private readonly ICoreClientAPI capi;
        private readonly FirearmClient fc;
        private ModSystemFpHands fpHands;
        private bool fpHandsLooked;

        private readonly float[] invView = Mat4f.Create();
        private readonly float[] model = Mat4f.Create();
        private readonly Vec4f white = new Vec4f(1, 1, 1, 1);
        private readonly Vec4f noGlow = new Vec4f(0, 0, 0, 0);
        private readonly Vec4f light = new Vec4f(1, 1, 1, 1);
        private readonly Vec4f lightOut = new Vec4f(1, 1, 1, 1);
        private readonly Vec4f tint = new Vec4f(1, 1, 1, 1);
        private float minLight;
        private OutfitSampler outfit;
        private readonly GrenadeViewModel grenade;
        private bool haveLight;
        private int errors;
        private long lastErrLog = -100000;

        /// <summary>Muzzle-flash light pulse added to the gun's own light (set by FirearmEffects; decays here). 0..1.</summary>
        public static float FlashPulse;
        public static readonly Vec4f FlashColor = new Vec4f(1f, 0.78f, 0.45f, 1f);

        /// <summary>True after repeated render failures: the caller falls back to the vanilla held-item path.</summary>
        public static bool Disabled { get; private set; }

        public double RenderOrder => 0.42;
        public int RenderRange => 1;

        public ViewModelRenderer(ICoreClientAPI capi, FirearmClient fc)
        {
            this.capi = capi;
            this.fc = fc;
            Disabled = false;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "modernarsenal-viewmodel");
            try { grenade = fc.VmAnim.Cfg != null ? new GrenadeViewModel(capi, fc.VmAnim.Cfg) : null; }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Grenade view model not available: {0}", e.Message); grenade = null; }
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (Disabled) return;
            FlashPulse = Math.Max(0f, FlashPulse - dt / 0.07f);
            if (capi.HideGuis && !(VmDebug.Enabled && VmDebug.DrawWithHiddenGui)) return;
            ViewModelAnimator a;
            VmMeshSet set;
            if (fc.ViewModelActive && !fc.HideHeldGun) { a = fc.VmAnim; set = fc.VmSet; }   // scope overlay up at full ADS: no gun
            else if (grenade != null && GrenadeViewModel.Active && !fc.ViewModelActive) { a = grenade.Anim; set = grenade.Set; }
            else return;
            if (set?.Body == null || !a.HasPose) return;

            IRenderAPI rapi = capi.Render;
            IShaderProgram prog = null;
            bool projSet = false, cullOff = false;
            try
            {
                if (!fpHandsLooked)
                {
                    fpHandsLooked = true;
                    try { fpHands = capi.ModLoader.GetModSystem<ModSystemFpHands>(); } catch (Exception) { fpHands = null; }
                }

                minLight = Pick(VmDebug.LightMin, a.Cfg?.LightMin ?? 0f);
                UpdateLight(dt, a.Cfg);

                rapi.Set3DProjection(rapi.ShaderUniforms.ZFar, a.Fov * GameMath.DEG2RAD);
                projSet = true;
                prog = fpHands?.fpModeItemShader;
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
                ViewModelConfig cfg = a.Cfg;
                float exposure = Pick(VmDebug.LightExposure, cfg?.LightExposure ?? 1f);
                float shadowK = Pick(VmDebug.LightShadow, cfg?.LightShadow ?? 1f);
                tint.Set(exposure, exposure, exposure, 1f);
                prog.Uniform("rgbaTint", tint);
                prog.Uniform("shadowIntensity", rapi.ShaderUniforms.DropShadowIntensity * shadowK);
                prog.Uniform("alphaTest", 0.05f);
                prog.Uniform("damageEffect", 0f);
                prog.Uniform("overlayOpacity", 0f);
                prog.Uniform("averageColor", white);
                prog.Uniform("extraGlow", 0);
                prog.Uniform("rgbaAmbientIn", rapi.AmbientColor);
                prog.Uniform("rgbaLightIn", lightOut);
                prog.Uniform("rgbaGlowIn", noGlow);
                prog.Uniform("rgbaFogIn", rapi.FogColor);
                prog.Uniform("fogMinIn", rapi.FogMin);
                prog.Uniform("fogDensityIn", rapi.FogDensity);
                prog.UniformMatrix("projectionMatrix", rapi.CurrentProjectionMatrix);
                prog.UniformMatrix("viewMatrix", rapi.CameraMatrixOriginf);
                Mat4f.Invert(invView, rapi.CameraMatrixOriginf);

                rapi.GlDisableCullFace();
                cullOff = true;
                if (!a.GunHidden)
                {
                    Draw(prog, set.Body, a.GunMat);
                    for (int i = 0; i < a.PartCount; i++)
                        if (!a.PartHidden[i] && set.PartRefs[i] != null) Draw(prog, set.PartRefs[i], a.PartMats[i]);
                }
                DrawArms(prog, a);
                errors = 0;
            }
            catch (Exception e)
            {
                errors++;
                long now = capi.ElapsedMilliseconds;
                if (errors == 1 || now - lastErrLog > 10000)
                {
                    lastErrLog = now;
                    capi.Logger.Warning("[ModernArsenal] {0} failed ({1}x): {2}", GuardKey, errors, e);
                }
                if (errors >= SafeRun.TripAfter)
                {
                    Disabled = true;
                    capi.Logger.Warning("[ModernArsenal] First-person view model disabled for this session after repeated errors; using the vanilla held item.");
                }
            }
            finally
            {
                try
                {
                    if (cullOff) rapi.GlEnableCullFace();
                    prog?.Stop();
                    if (projSet) rapi.Reset3DProjection();
                }
                catch (Exception) { /* nothing more we can do */ }
            }
        }

        /// <summary>Vanilla entity light rule (feet and feet + 1, the brighter one), eased; plus the muzzle-flash pulse.</summary>
        private static float Pick(float dbg, float cfg) => VmDebug.Enabled && !float.IsNaN(dbg) ? dbg : cfg;

        private void UpdateLight(float dt, ViewModelConfig cfg)
        {
            var ent = capi.World.Player.Entity;
            int x = (int)Math.Floor(ent.Pos.X), y = (int)Math.Floor(ent.Pos.InternalY), z = (int)Math.Floor(ent.Pos.Z);
            Vec4f a = capi.World.BlockAccessor.GetLightRGBs(x, y, z);
            Vec4f b = capi.World.BlockAccessor.GetLightRGBs(x, y + 1, z);
            Vec4f want = a == null ? b : (b != null && b.W > a.W ? b : a);
            if (want != null)
            {
                if (!haveLight) { light.Set(want.R, want.G, want.B, want.A); haveLight = true; }
                else
                {
                    float k = GameMath.Clamp(dt / 0.15f, 0f, 1f);
                    light.R += (want.R - light.R) * k;
                    light.G += (want.G - light.G) * k;
                    light.B += (want.B - light.B) * k;
                    light.A += (want.A - light.A) * k;
                }
            }
            float f = FlashPulse * FlashPulse;
            lightOut.R = Math.Min(1.2f, light.R + FlashColor.R * f * 0.9f);
            lightOut.G = Math.Min(1.2f, light.G + FlashColor.G * f * 0.9f);
            lightOut.B = Math.Min(1.2f, light.B + FlashColor.B * f * 0.9f);
            lightOut.A = light.A;
            // Minimum light (block-light floor), so the gun stays readable in deep darkness.
            // Effective brightness as the shader sees it (fogandlight.vsh applyLight): max(sun level * ambient, block light).
            Vec3f amb = capi.Render.AmbientColor;
            float lum = Math.Max(lightOut.A * (amb.X + amb.Y + amb.Z) / 3f, (lightOut.R + lightOut.G + lightOut.B) / 3f);
            if (minLight > 0f && lum < minLight)
            {
                float add = minLight - lum;
                lightOut.R += add; lightOut.G += add; lightOut.B += add;
            }
        }

        /// <summary>
        /// True when the first-person gloved arms are drawn: the rig is posed, viewmodel.json arms.enabled, and the vanilla FP hands are
        /// hidden (the player's KeepFpHands option keeps the vanilla hands instead and switches our arms off).
        /// </summary>
        public static bool ArmsVisible { get; private set; }
        /// <summary>v052-nativearms: true when the arms drawn this frame are the Native style (blocky VS arms in the character's own clothes).</summary>
        public static bool NativeArmsDrawn { get; private set; }

        private void DrawArms(IShaderProgram prog, ViewModelAnimator a)
        {
            ArmsSolver arms = a.Arms;
            NativeArmsDrawn = false;
            ArmsVisible = arms != null && arms.Active && !Config.ArsenalClientConfig.Current.KeepFpHands && capi.Settings.Bool["hideFpHands"];
            if (!ArmsVisible) return;
            outfit ??= new OutfitSampler(capi);
            double now = capi.ElapsedMilliseconds / 1000.0;
            float ex = Pick(VmDebug.LightExposure, a.Cfg?.LightExposure ?? 1f) * a.Cfg.Arms.Exposure;
            if (Config.ArsenalClientConfig.Current.NativeArms)
            {
                // v052-nativearms: the Native style (the default): upper arm, forearm and block hand per arm, posed by the same IK bones
                MultiTextureMeshRef[][] nrefs = NativeArmsMeshes.Get(capi, arms.Rig, a.Cfg.Arms, outfit, now);
                if (nrefs != null)
                {
                    tint.Set(ex, ex, ex, 1f);
                    prog.Uniform("rgbaTint", tint);
                    ArmsRig rig = arms.Rig;
                    for (int h = 0; h < 2; h++)
                    {
                        MultiTextureMeshRef[] arm = nrefs[h];
                        float[][] mats = arms.Mats[h];
                        if (arm == null) continue;
                        if (arm[0] != null) Draw(prog, arm[0], mats[rig.Upper]);
                        if (arm[1] != null) Draw(prog, arm[1], mats[rig.Fore]);
                        if (arm[2] != null) Draw(prog, arm[2], mats[rig.Hand]);
                    }
                    NativeArmsDrawn = true;
                    return;
                }
                // no native meshes (logged once): the gloved arms below
            }
            ArmsOutfit o = outfit.Get(a.Cfg.Arms, now);
            MultiTextureMeshRef[] refs = ArmsMeshes.Get(capi, arms.Rig, o);
            if (refs == null) { ArmsVisible = false; return; }
            tint.Set(ex, ex, ex, 1f);
            prog.Uniform("rgbaTint", tint);
            for (int h = 0; h < 2; h++)
            {
                float[][] mats = arms.Mats[h];
                for (int b = 0; b < refs.Length; b++) if (refs[b] != null) Draw(prog, refs[b], mats[b]);
            }
        }

        private void Draw(IShaderProgram prog, MultiTextureMeshRef mesh, float[] eyeMat)
        {
            Mat4f.Mul(model, invView, eyeMat);
            prog.UniformMatrix("modelMatrix", model);
            capi.Render.RenderMultiTextureMesh(mesh, "tex");
        }

        public void Dispose()
        {
            grenade?.Dispose();
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Opaque);
        }
    }
}
