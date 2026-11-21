using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client.ViewModel
{
    /// <summary>
    /// First-person muzzle flash: a camera-facing star plus two crossed side flames along the barrel, drawn additively (glow
    /// blend, bloom glow level) at the drawn muzzle of the view model for ~3 frames, one random variant and roll per shot.
    /// It replaces the square flash particles in first person (FirearmEffects skips them near the camera while this is on);
    /// smoke, sparks of light (MuzzleLights), casings and third-person / other players' flashes are unchanged.
    /// Texture: textures/effect/muzzleflash.png (tools/shapepreview/fxgen.js). Drawn in AfterOIT with the view-model projection
    /// and the same fp item shader / depth offset as the gun, so the gun correctly hides the part of the flash behind it.
    /// config/viewmodel.json "flashSprite": false turns it off (the particle flash is then used again).
    /// </summary>
    public class MuzzleFlashFx : IRenderer
    {
        public static bool Enabled = true;
        private static MuzzleFlashFx instance;

        private readonly ICoreClientAPI capi;
        private readonly FirearmClient fc;
        private ModSystemFpHands fpHands;
        private bool looked;
        private int texId;
        private readonly MeshRef[] front = new MeshRef[2], sideA = new MeshRef[2], sideB = new MeshRef[2];
        private double age = 10;
        private int variant;
        private float roll, size, length, life = 0.05f;
        private int errors, shown = 99;

        private readonly float[] invView = Mat4f.Create(), model = Mat4f.Create(), eye = Mat4f.Create(), basis = Mat4f.Create();
        private readonly float[] vin = new float[4], vout = new float[4];
        private readonly Vec4f white = new Vec4f(1, 1, 1, 1), tint = new Vec4f(1, 1, 1, 1), noGlow = new Vec4f(0, 0, 0, 0);
        private readonly Vec3f ambient = new Vec3f(1, 1, 1);
        private readonly Random rand = new Random();

        public double RenderOrder => 0.5;
        public int RenderRange => 1;

        public MuzzleFlashFx(ICoreClientAPI capi, FirearmClient fc)
        {
            this.capi = capi;
            this.fc = fc;
            instance = this;
            capi.Event.RegisterRenderer(this, EnumRenderStage.AfterOIT, "modernarsenal-vmflash");
        }

        /// <summary>A local shot: start a flash at the view-model muzzle (no-op when the view model is not drawn).</summary>
        public static void Trigger(bool big, float intensity = 1f) => instance?.Start(big, intensity);

        /// <summary>True when the sprite will draw the local first-person flash (the particle flash is skipped then).</summary>
        public static bool Handles => Enabled && instance != null && instance.fc.ViewModelActive && !instance.fc.HideHeldGun;

        private float intensity = 1f;

        private void Start(bool big, float inten)
        {
            if (!Enabled || inten <= 0.001f) return;
            intensity = inten;
            age = 0;
            shown = 0;
            variant = rand.Next(2);
            roll = (float)(rand.NextDouble() * Math.PI * 2);
            float j = 0.85f + (float)rand.NextDouble() * 0.3f;
            size = (big ? 0.22f : 0.16f) * j * (0.4f + 0.6f * inten);   // MuzzleFlashIntensity
            length = (big ? 0.46f : 0.34f) * j;
            life = big ? 0.065f : 0.05f;
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            // Always show at least two frames at full strength, even after a long frame (screenshot, hitch, low fps).
            if (age >= life && shown >= 2) return;
            double a0 = age;
            age += dt;
            shown++;
            if (!Enabled || !fc.ViewModelActive || fc.HideHeldGun || !fc.VmAnim.HasPose || fc.HeldProps == null) return;
            if (capi.HideGuis && !(VmDebug.Enabled && VmDebug.DrawWithHiddenGui)) return;
            IRenderAPI r = capi.Render;
            IShaderProgram prog = null;
            bool proj = false, blend = false;
            try
            {
                if (!EnsureResources()) return;
                GunMounts mounts = fc.Mounts.Get(fc.HeldProps);
                Vec3f mz = mounts?.Muzzle;
                if (mz == null) return;
                float k = shown <= 2 ? 1f : (float)Math.Max(0, 1 - a0 / life);   // fade
                float[] G = fc.VmAnim.GunMat;

                // muzzle in eye space + the barrel basis (gun-local X = muzzle direction)
                vin[0] = mz.X / 16f; vin[1] = mz.Y / 16f; vin[2] = mz.Z / 16f; vin[3] = 1f;
                Mat4f.MulWithVec4(G, vin, vout);
                float px = vout[0], py = vout[1], pz = vout[2];
                Axis(G, 1, 0, 0, out float fx, out float fy, out float fz);
                Axis(G, 0, 1, 0, out float ux, out float uy, out float uz);
                Axis(G, 0, 0, 1, out float rx, out float ry, out float rz);

                r.Set3DProjection(r.ShaderUniforms.ZFar, fc.VmAnim.Fov * GameMath.DEG2RAD);
                proj = true;
                prog = fpHands?.fpModeItemShader ?? r.StandardShader;
                prog.Use();
                if (fpHands?.fpModeItemShader != null)
                {
                    prog.Uniform("depthOffset", -0.3f - GameMath.Max(0f, capi.Settings.Int["fieldOfView"] / 90f - 1f) / 2f);
                    prog.Uniform("ssaoAttn", 0f);
                }
                float ki = k * intensity;
                tint.Set(ki, ki, ki, ki);
                prog.Uniform("rgbaTint", tint);
                prog.Uniform("rgbaAmbientIn", ambient);
                prog.Uniform("rgbaLightIn", white);
                prog.Uniform("rgbaGlowIn", noGlow);
                prog.Uniform("rgbaFogIn", r.FogColor);
                prog.Uniform("fogMinIn", 0f);   // minimum fog AMOUNT (not a distance): 0 = the flash is never fogged
                prog.Uniform("fogDensityIn", 0f);
                prog.Uniform("dontWarpVertices", 1);
                prog.Uniform("addRenderFlags", 0);
                prog.Uniform("normalShaded", 0);
                prog.Uniform("tempGlowMode", 0);
                prog.Uniform("alphaTest", 0.01f);
                prog.Uniform("damageEffect", 0f);
                prog.Uniform("overlayOpacity", 0f);
                prog.Uniform("averageColor", white);
                prog.Uniform("extraGlow", 255);
                prog.Uniform("shadowIntensity", 0f);
                prog.UniformMatrix("projectionMatrix", r.CurrentProjectionMatrix);
                prog.UniformMatrix("viewMatrix", r.CameraMatrixOriginf);
                prog.BindTexture2D("tex", texId, 0);
                Mat4f.Invert(invView, r.CameraMatrixOriginf);

                r.GlToggleBlend(true, EnumBlendMode.Glow);
                blend = true;
                r.GLDepthMask(false);
                r.GlDisableCullFace();

                // side flames: basis (F, U, R) at the muzzle, scaled length x width
                float w = size * 0.9f;
                Mat4f.Identity(basis);
                basis[0] = fx * length; basis[1] = fy * length; basis[2] = fz * length;
                basis[4] = ux * w; basis[5] = uy * w; basis[6] = uz * w;
                basis[8] = rx * w; basis[9] = ry * w; basis[10] = rz * w;
                basis[12] = px; basis[13] = py; basis[14] = pz;
                Draw(prog, sideA[variant], basis);
                Draw(prog, sideB[variant], basis);

                // front star: camera-facing (eye-space XY plane) at the muzzle, random roll, slightly ahead of the crown
                Mat4f.Identity(eye);
                Mat4f.Translate(eye, eye, px + fx * 0.012f, py + fy * 0.012f, pz + fz * 0.012f);
                Mat4f.RotateZ(eye, eye, roll);
                float s = size * (0.75f + 0.25f * k);
                Mat4f.Scale(eye, eye, s, s, s);
                Draw(prog, front[variant], eye);
                errors = 0;
            }
            catch (Exception e)
            {
                if (++errors == 1 || errors % 200 == 0) SafeRun.Warn(capi.Logger, "client.vmflash", "First-person muzzle flash failed", e);
                if (errors > SafeRun.TripAfter) Enabled = false;
            }
            finally
            {
                try
                {
                    if (blend)
                    {
                        r.GlToggleBlend(true, EnumBlendMode.Standard);
                        r.GLDepthMask(true);
                        r.GlEnableCullFace();
                    }
                    prog?.Stop();
                    if (proj) r.Reset3DProjection();
                }
                catch (Exception) { }
            }
        }

        private void Axis(float[] m, float x, float y, float z, out float ax, out float ay, out float az)
        {
            ax = m[0] * x + m[4] * y + m[8] * z;
            ay = m[1] * x + m[5] * y + m[9] * z;
            az = m[2] * x + m[6] * y + m[10] * z;
            float l = (float)Math.Sqrt(ax * ax + ay * ay + az * az);
            if (l > 1e-6f) { ax /= l; ay /= l; az /= l; }
        }

        private void Draw(IShaderProgram prog, MeshRef mesh, float[] eyeMat)
        {
            Mat4f.Mul(model, invView, eyeMat);
            prog.UniformMatrix("modelMatrix", model);
            capi.Render.RenderMesh(mesh);
        }

        private bool EnsureResources()
        {
            if (!looked)
            {
                looked = true;
                try { fpHands = capi.ModLoader.GetModSystem<ModSystemFpHands>(); } catch (Exception) { fpHands = null; }
                texId = capi.Render.GetOrLoadTexture(new AssetLocation(ArsenalIds.ModId, "textures/effect/muzzleflash.png"));
                for (int v = 0; v < 2; v++)
                {
                    // atlas 256x64: tiles 0,1 = star, 2,3 = side flame
                    float u0 = v * 0.25f, u1 = u0 + 0.25f, s0 = (2 + v) * 0.25f, s1 = s0 + 0.25f;
                    front[v] = Quad(-0.5f, -0.5f, 0, 0.5f, -0.5f, 0, 0.5f, 0.5f, 0, -0.5f, 0.5f, 0, u0, u1);
                    sideA[v] = Quad(0, -0.5f, 0, 1, -0.5f, 0, 1, 0.5f, 0, 0, 0.5f, 0, s0, s1);   // in the barrel's up plane
                    sideB[v] = Quad(0, 0, -0.5f, 1, 0, -0.5f, 1, 0, 0.5f, 0, 0, 0.5f, s0, s1);   // in the barrel's side plane
                }
            }
            return texId > 0;
        }

        private MeshRef Quad(float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz, float dx, float dy, float dz, float u0, float u1)
        {
            var m = new MeshData(4, 6, false, true, true, true);
            int c = ColorUtil.WhiteArgb;
            m.AddVertexWithFlags(ax, ay, az, u0, 1, c, 0);
            m.AddVertexWithFlags(bx, by, bz, u1, 1, c, 0);
            m.AddVertexWithFlags(cx, cy, cz, u1, 0, c, 0);
            m.AddVertexWithFlags(dx, dy, dz, u0, 0, c, 0);
            m.AddIndices(0, 1, 2, 0, 2, 3);
            return capi.Render.UploadMesh(m);
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.AfterOIT);
            foreach (MeshRef mr in front) mr?.Dispose();
            foreach (MeshRef mr in sideA) mr?.Dispose();
            foreach (MeshRef mr in sideB) mr?.Dispose();
            if (instance == this) instance = null;
        }
    }
}
