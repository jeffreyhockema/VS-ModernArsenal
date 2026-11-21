using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Firearms.Client.ViewModel;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Fx
{
    /// <summary>
    /// W1 OWNED. Blood flecks on the first-person gun after a point-blank kill. The flecks are small camera-independent quads laid on
    /// the view-model body mesh (positions picked on random triangles that face up or back at the shooter, stored in gun-local space
    /// through the mesh built once per splash) and drawn with the gun matrix at AfterOIT (order 0.52, after the muzzle flash), using
    /// the same shader / projection set-up as <see cref="MuzzleFlashFx"/>. They darken as they dry over 3 s and are wiped on
    /// reload, inspect, holster or after <see cref="LifeSeconds"/>. Needs gore level Full and the BloodOnGun option.
    /// </summary>
    internal sealed class GunFleckRenderer : IRenderer
    {
        public const float LifeSeconds = 8f;
        private const int MaxFlecks = 16;

        private readonly ICoreClientAPI capi;
        private ModSystemFpHands fpHands;
        private bool looked;
        private int texId;
        private MeshRef mesh;
        private VmMeshSet laidOn;
        private bool active;
        private float age;
        private float tr, tg, tb;
        private int errors, tries;

        private readonly float[] invView = Mat4f.Create(), model = Mat4f.Create();
        private readonly Vec4f white = new Vec4f(1, 1, 1, 1), noGlow = new Vec4f(0, 0, 0, 0), tint = new Vec4f(1, 1, 1, 1), light = new Vec4f(1, 1, 1, 1);
        private readonly MeshData scratch = new MeshData(MaxFlecks * 4, MaxFlecks * 6, false, true, true, true);

        public double RenderOrder => GoreIds.RenderOrderGunFlecks;
        public int RenderRange => 1;
        public bool Active => active;

        public GunFleckRenderer(ICoreClientAPI capi)
        {
            this.capi = capi;
            capi.Event.RegisterRenderer(this, EnumRenderStage.AfterOIT, "modernarsenal-gunflecks");
            capi.Event.LeaveWorld += Wipe;
        }

        public void Wipe()
        {
            active = false;
            laidOn = null;
            if (mesh != null) { try { mesh.Dispose(); } catch (Exception) { } mesh = null; }
        }

        // ------------------------------------------------------------------ splash

        /// <summary>Lays 5-10 flecks on the held gun's body mesh (fluid-coloured, wet at first).</summary>
        public void Splash(GoreMaterial m, ref GoreRng rng, float scale)
        {
            if (!GoreSettings.BloodOnGun || m?.Fluid == null || m.Fluid.Length < 3) return;
            FirearmClient fc = FirearmClient.Instance;
            VmMeshSet set = fc?.VmSet;
            if (set?.BodyXyz == null || set.BodyIdx == null || !fc.ViewModelActive) return;
            if (!EnsureTexture()) return;
            int want = Math.Min(MaxFlecks, Math.Max(6, (int)Math.Round(rng.Range(8f, 13f) * Math.Min(1.4f, scale))));
            float[] xyz = set.BodyXyz;
            int[] idx = set.BodyIdx;
            int tc = idx.Length / 3;
            if (tc <= 0) return;

            // gun centre and size (for outward normals and the fleck size)
            float minx = float.MaxValue, miny = float.MaxValue, minz = float.MaxValue, maxx = float.MinValue, maxy = float.MinValue, maxz = float.MinValue;
            for (int i = 0; i + 2 < xyz.Length; i += 3)
            {
                minx = Math.Min(minx, xyz[i]); maxx = Math.Max(maxx, xyz[i]);
                miny = Math.Min(miny, xyz[i + 1]); maxy = Math.Max(maxy, xyz[i + 1]);
                minz = Math.Min(minz, xyz[i + 2]); maxz = Math.Max(maxz, xyz[i + 2]);
            }
            float cx = (minx + maxx) * 0.5f, cy = (miny + maxy) * 0.5f, cz = (minz + maxz) * 0.5f;
            float diag = (float)Math.Sqrt((maxx - minx) * (maxx - minx) + (maxy - miny) * (maxy - miny) + (maxz - minz) * (maxz - minz));
            float unit = Math.Max(0.3f, diag) / 0.8f;

            scratch.Clear();
            int placed = 0, attempts = 0;
            while (placed < want && attempts++ < 160)
            {
                int t = rng.Next(tc);
                int i0 = idx[t * 3] * 3, i1 = idx[t * 3 + 1] * 3, i2 = idx[t * 3 + 2] * 3;
                if (i0 + 2 >= xyz.Length || i1 + 2 >= xyz.Length || i2 + 2 >= xyz.Length) continue;
                float e1x = xyz[i1] - xyz[i0], e1y = xyz[i1 + 1] - xyz[i0 + 1], e1z = xyz[i1 + 2] - xyz[i0 + 2];
                float e2x = xyz[i2] - xyz[i0], e2y = xyz[i2 + 1] - xyz[i0 + 1], e2z = xyz[i2 + 2] - xyz[i0 + 2];
                float nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x;
                float area2 = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (area2 < 2e-5f) continue;
                nx /= area2; ny /= area2; nz /= area2;
                float u = rng.NextFloat(), v = rng.NextFloat();
                if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                float px = xyz[i0] + e1x * u + e2x * v, py = xyz[i0 + 1] + e1y * u + e2y * v, pz = xyz[i0 + 2] + e1z * u + e2z * v;
                // outward: away from the gun centre
                if ((px - cx) * nx + (py - cy) * ny + (pz - cz) * nz < 0f) { nx = -nx; ny = -ny; nz = -nz; }
                // gun-local X is the barrel direction: the shooter looks along +X, so faces towards -X and up are the visible ones
                float vis = -0.55f * nx + 0.9f * ny + 0.3f * Math.Abs(nz);
                if (vis < 0.25f) continue;

                float size = rng.Range(0.03f, 0.075f) * unit;
                // tangent frame
                float tx, ty, tz;
                if (Math.Abs(ny) < 0.9f) { tx = nz; ty = 0; tz = -nx; } else { tx = 0; ty = -nz; tz = ny; }
                float tl = (float)Math.Sqrt(tx * tx + ty * ty + tz * tz);
                tx /= tl; ty /= tl; tz /= tl;
                float bx = ny * tz - nz * ty, by = nz * tx - nx * tz, bz = nx * ty - ny * tx;
                float rot = rng.NextFloat() * 6.2832f, cr = (float)Math.Cos(rot), sr = (float)Math.Sin(rot);
                float ax = tx * cr + bx * sr, ay = ty * cr + by * sr, az = tz * cr + bz * sr;
                float cx2 = bx * cr - tx * sr, cy2 = by * cr - ty * sr, cz2 = bz * cr - tz * sr;
                float off = 0.0022f + placed * 0.00012f;
                float ox = px + nx * off, oy = py + ny * off, oz = pz + nz * off;
                int cell = rng.Next(16);
                float u0 = (cell & 3) * 0.25f, v0 = (cell >> 2) * 0.25f, u1 = u0 + 0.25f, v1 = v0 + 0.25f;
                float hx = size * 0.5f;
                int col = ColorUtil.WhiteArgb;
                scratch.AddVertexWithFlags(ox - ax * hx - cx2 * hx, oy - ay * hx - cy2 * hx, oz - az * hx - cz2 * hx, u0, v1, col, 0);
                scratch.AddVertexWithFlags(ox + ax * hx - cx2 * hx, oy + ay * hx - cy2 * hx, oz + az * hx - cz2 * hx, u1, v1, col, 0);
                scratch.AddVertexWithFlags(ox + ax * hx + cx2 * hx, oy + ay * hx + cy2 * hx, oz + az * hx + cz2 * hx, u1, v0, col, 0);
                scratch.AddVertexWithFlags(ox - ax * hx + cx2 * hx, oy - ay * hx + cy2 * hx, oz - az * hx + cz2 * hx, u0, v0, col, 0);
                int b0 = placed * 4;
                scratch.AddIndices(b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3);
                placed++;
            }
            if (placed == 0) return;
            if (mesh != null) { try { mesh.Dispose(); } catch (Exception) { } mesh = null; }
            mesh = capi.Render.UploadMesh(scratch);
            laidOn = set;
            // the textures are drawn red: tint so the result is the fluid colour (blood (120,8,10) -> tint ~(0.86, 0.27, 0.29))
            tr = Math.Min(1.2f, m.Fluid[0] / 140f);
            tg = Math.Min(1.2f, m.Fluid[1] / 50f);
            tb = Math.Min(1.2f, m.Fluid[2] / 55f);
            age = 0f;
            active = true;
        }

        private bool EnsureTexture()
        {
            if (!looked)
            {
                looked = true;
                try { fpHands = capi.ModLoader.GetModSystem<ModSystemFpHands>(); } catch (Exception) { fpHands = null; }
                if (capi.Assets.Exists(new AssetLocation(ArsenalIds.ModId, GoreIds.GunFleckTexture)))
                    texId = capi.Render.GetOrLoadTexture(new AssetLocation(ArsenalIds.ModId, GoreIds.GunFleckTexture));
            }
            return texId > 0;
        }

        // ------------------------------------------------------------------ render

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (!active) return;
            age += dt;
            FirearmClient fc = FirearmClient.Instance;
            if (age > LifeSeconds || fc == null || !GoreSettings.BloodOnGun || fc.VmSet != laidOn) { Wipe(); return; }
            if (!fc.ViewModelActive || fc.HideHeldGun || !fc.VmAnim.HasPose || mesh == null) return;
            if (capi.HideGuis && !(VmDebug.Enabled && VmDebug.DrawWithHiddenGui)) return;
            IRenderAPI r = capi.Render;
            IShaderProgram prog = null;
            bool proj = false, blend = false;
            try
            {
                float dry = GameMath.Clamp(age / 3f, 0f, 1f);
                float fade = age < LifeSeconds - 1.5f ? 1f : Math.Max(0f, (LifeSeconds - age) / 1.5f);
                float dk = 1f - 0.5f * dry;
                tint.Set(tr * dk, tg * dk, tb * dk, 0.92f * fade);
                UpdateLight();

                r.Set3DProjection(r.ShaderUniforms.ZFar, fc.VmAnim.Fov * GameMath.DEG2RAD);
                proj = true;
                prog = fpHands?.fpModeItemShader ?? r.StandardShader;
                prog.Use();
                if (fpHands?.fpModeItemShader != null)
                {
                    prog.Uniform("depthOffset", -0.3f - GameMath.Max(0f, capi.Settings.Int["fieldOfView"] / 90f - 1f) / 2f);
                    prog.Uniform("ssaoAttn", 0f);
                }
                prog.Uniform("rgbaTint", tint);
                prog.Uniform("rgbaAmbientIn", r.AmbientColor);
                prog.Uniform("rgbaLightIn", light);
                prog.Uniform("rgbaGlowIn", noGlow);
                prog.Uniform("rgbaFogIn", r.FogColor);
                prog.Uniform("fogMinIn", 0f);
                prog.Uniform("fogDensityIn", 0f);
                prog.Uniform("dontWarpVertices", 1);
                prog.Uniform("addRenderFlags", 0);
                prog.Uniform("normalShaded", 0);
                prog.Uniform("tempGlowMode", 0);
                prog.Uniform("alphaTest", 0.01f);
                prog.Uniform("damageEffect", 0f);
                prog.Uniform("overlayOpacity", 0f);
                prog.Uniform("averageColor", white);
                prog.Uniform("extraGlow", 0);
                prog.Uniform("shadowIntensity", 0f);
                prog.UniformMatrix("projectionMatrix", r.CurrentProjectionMatrix);
                prog.UniformMatrix("viewMatrix", r.CameraMatrixOriginf);
                prog.BindTexture2D("tex", texId, 0);
                Mat4f.Invert(invView, r.CameraMatrixOriginf);
                Mat4f.Mul(model, invView, fc.VmAnim.GunMat);
                prog.UniformMatrix("modelMatrix", model);

                r.GlToggleBlend(true, EnumBlendMode.Standard);
                blend = true;
                r.GLDepthMask(false);
                r.GlDisableCullFace();
                r.RenderMesh(mesh);
                errors = 0;
            }
            catch (Exception e)
            {
                if (++errors == 1 || errors % 200 == 0) SafeRun.Warn(capi.Logger, "client.gunflecks", "Blood flecks on the gun failed", e);
                if (errors > SafeRun.TripAfter) Wipe();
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

        private void UpdateLight()
        {
            if ((tries++ & 7) != 0) return;
            var ent = capi.World.Player?.Entity;
            if (ent == null) return;
            int x = (int)Math.Floor(ent.Pos.X), y = (int)Math.Floor(ent.Pos.InternalY), z = (int)Math.Floor(ent.Pos.Z);
            Vec4f a = capi.World.BlockAccessor.GetLightRGBs(x, y, z);
            Vec4f b = capi.World.BlockAccessor.GetLightRGBs(x, y + 1, z);
            Vec4f want = a == null ? b : (b != null && b.W > a.W ? b : a);
            if (want != null) light.Set(want.R, want.G, want.B, want.A);
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.AfterOIT);
            capi.Event.LeaveWorld -= Wipe;
            Wipe();
        }
    }
}
