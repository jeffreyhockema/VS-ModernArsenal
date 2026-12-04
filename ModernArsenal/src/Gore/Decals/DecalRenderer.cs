using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;
using ModernArsenal.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// Draws all decals in AfterOIT (order <see cref="GoreIds.RenderOrderDecals"/>, before vanilla's block cracks) with the
    /// madecal shader: the static block-decal mesh (one draw, rebuilt only on change) and the per-frame attached-decal mesh (one
    /// draw). Alpha blended, depth tested, no depth writes (stacked decals never fight each other; newer ones draw on top).
    /// If the shader fails to compile or load, ONE Warning is logged and decals stay off (impact particles still work);
    /// a successful shader reload (.reload shaders) turns them back on.
    /// </summary>
    public sealed class DecalRenderer : IRenderer
    {
        private readonly ICoreClientAPI capi;
        private readonly BlockDecalStore blocks;
        private readonly AttachedDecalStore attached;
        private readonly DecalAtlas atlas;
        private readonly FrustumPlanes frustum = new FrustumPlanes();
        private IShaderProgram prog;
        private bool shaderOk, warned;
        private readonly Vec3f originVec = new Vec3f(), zeroVec = new Vec3f();
        private long baseMs = -1;

        public double RenderOrder => GoreIds.RenderOrderDecals;
        public int RenderRange => 0;
        public bool ShaderOk => shaderOk;
        public float Now { get; private set; }
        /// <summary>Static mesh rebuilds and dynamic quads (for .madecals stats).</summary>
        public int Frames { get; private set; }
        /// <summary>1 = draw every decal quad solid magenta, no fades (dev: MA_DECAL_DEBUG=1).</summary>
        public static int DebugMode = Environment.GetEnvironmentVariable("MA_DECAL_DEBUG") == "1" ? 1 : 0;

        public DecalRenderer(ICoreClientAPI capi, BlockDecalStore blocks, AttachedDecalStore attached, DecalAtlas atlas)
        {
            this.capi = capi;
            this.blocks = blocks;
            this.attached = attached;
            this.atlas = atlas;
        }

        /// <summary>Client seconds since the world was joined (the time base of every decal: birth, life).</summary>
        public float Clock()
        {
            long ms = capi.InWorldEllapsedMilliseconds;
            if (baseMs < 0) baseMs = ms;
            return (ms - baseMs) / 1000f;
        }

        public bool LoadShader()
        {
            bool ok = false;
            try
            {
                IShaderProgram p = capi.Shader.NewShaderProgram();
                p.VertexShader = capi.Shader.NewShader(EnumShaderType.VertexShader);
                p.FragmentShader = capi.Shader.NewShader(EnumShaderType.FragmentShader);
                p.AssetDomain = ArsenalIds.ModId;
                capi.Shader.RegisterFileShaderProgram(GoreIds.DecalShaderName, p);
                ok = p.Compile() && !p.LoadError;
                prog = p;
            }
            catch (Exception e)
            {
                ok = false;
                if (!warned) capi.Logger.Warning("[ModernArsenal] Decal shader '{0}' failed to load: {1}", GoreIds.DecalShaderName, e.Message);
                warned = true;
            }
            if (!ok && !warned)
            {
                warned = true;
                capi.Logger.Warning("[ModernArsenal] Decal shader '{0}' did not compile; bullet holes, splats and scorch marks are disabled (impact particles still work).", GoreIds.DecalShaderName);
            }
            if (ok && !shaderOk && warned) capi.Logger.Notification("[ModernArsenal] Decal shader reloaded; decals are back on.");
            if (ok) warned = false;
            shaderOk = ok;
            return true;   // never fail the game's shader reload because of us
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            Frames++;
            EntityPlayer plr = capi.World?.Player?.Entity;
            if (plr == null) return;
            float now = Now = Clock();
            Vec3d cam = plr.CameraPos;
            blocks.Update(dt, now, cam.X, cam.Y, cam.Z);
            if (!shaderOk || prog == null || prog.Disposed || atlas.TextureId == 0) return;

            IRenderAPI r = capi.Render;
            float lod = GoreSettings.LodDistance;
            frustum.Update(r.CurrentProjectionMatrix, r.CameraMatrixOriginf);
            int dynIdx = attached.Fill(now, cam.X, cam.Y, cam.Z, lod, frustum);
            int staticIdx = blocks.IndexCount;
            if (staticIdx == 0 && dynIdx == 0) return;
            if (GoreDecals.Trace && Frames % 240 == 0 && Frames < 240 * 12)
                capi.Logger.Notification("[ModernArsenal] decal frame: static idx {0}, dyn idx {1}, active shader {2}, tex {3}, origin {4:0},{5:0},{6:0}, now {7:0.0}",
                    staticIdx, dynIdx, r.CurrentActiveShader?.PassName ?? "-", atlas.TextureId, blocks.OriginX, blocks.OriginY, blocks.OriginZ, now);
            if (r.CurrentActiveShader != null) return;   // never steal another renderer's program

            bool used = false;
            try
            {
                prog.Use();
                used = true;
                prog.Uniform("rgbaFogIn", r.FogColor);
                prog.Uniform("rgbaAmbientIn", r.AmbientColor);
                prog.Uniform("fogDensityIn", r.FogDensity);
                prog.Uniform("fogMinIn", r.FogMin);
                prog.UniformMatrix("projectionMatrix", r.CurrentProjectionMatrix);
                prog.UniformMatrix("modelViewMatrix", r.CameraMatrixOriginf);
                prog.Uniform("nowSec", now);
                prog.Uniform("lodDist", Math.Max(lod, 16f));
                prog.Uniform("holeLodDist", Math.Max(GoreSettings.HoleDistance(GoreDecals.ViewDistance(capi)), 16f));   // v052-world: bullet holes fade out much further than blood
                prog.Uniform("debugMode", DebugMode);
                prog.BindTexture2D("decalTex", atlas.TextureId, 0);   // unit 0: leaves the active texture unit at 0 for vanilla code

                r.GlToggleBlend(true, EnumBlendMode.Standard);
                r.GLDepthMask(false);
                r.GlDisableCullFace();

                if (staticIdx > 0 && blocks.MeshRef != null)
                {
                    originVec.Set((float)(blocks.OriginX - cam.X), (float)(blocks.OriginY - cam.Y), (float)(blocks.OriginZ - cam.Z));
                    prog.Uniform("origin", originVec);
                    prog.Uniform("pullBase", 0.0005f);
                    prog.Uniform("pullScale", 0.00035f);
                    r.RenderMesh(blocks.MeshRef);
                }
                if (dynIdx > 0 && attached.MeshRef != null)
                {
                    prog.Uniform("origin", zeroVec);
                    prog.Uniform("pullBase", 0.004f);
                    prog.Uniform("pullScale", 0.0006f);
                    r.RenderMesh(attached.MeshRef);
                }
            }
            finally
            {
                r.GLDepthMask(true);
                r.GlEnableCullFace();
                r.GlToggleBlend(true, EnumBlendMode.Standard);
                if (used) prog.Stop();
            }
        }

        public void Dispose()
        {
            // the program belongs to the shader registry (disposed on reload / exit)
        }
    }
}
