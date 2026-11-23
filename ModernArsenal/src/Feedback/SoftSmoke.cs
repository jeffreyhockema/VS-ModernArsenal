using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Ballistics;
using ModernArsenal.Shared;

namespace ModernArsenal.Feedback
{
    /// <summary>
    /// v06-feedback: soft round smoke and dust. The vanilla particle system has no round particle (a Quad particle is one
    /// camera-facing square with feathered edges and no texture: see API_NOTES "v06 feedback"), so this is our own tiny billboard
    /// renderer: a ring pool of puffs (<see cref="MaxPuffs"/>), simulated on the CPU (velocity relaxing toward the local wind plus
    /// a little buoyancy, growth, fade) and drawn as ONE dynamic mesh per frame in AfterOIT with the masmoke shader (round puff
    /// with a lumpy outline, fog, no depth writes). Lit once at spawn (block light and sun) and tinted by the current ambient light
    /// every frame. If the shader does not compile <see cref="Ready"/> stays false and callers draw the old quad particles.
    /// Client only, main thread only. Never throws out of the render callback (guarded).
    /// </summary>
    public sealed class SoftSmoke : IRenderer
    {
        public const int MaxPuffs = 640;
        private const string ShaderName = "masmoke";
        private const string Ctx = "client.softsmoke";

        /// <summary>The client's instance (null before the world is joined / on the server).</summary>
        public static SoftSmoke Current { get; private set; }

        private struct Puff
        {
            public double X, Y, Z;
            public float Vx, Vy, Vz;
            public float Age, Life, S0, S1;
            public float R, G, B, A;
            public float Drag, Rise, WindK;
            public float LightR, LightG, LightB, Sun;
            public float Rot;
            public float LightMul;   // v06-visual: 0.72 for smoke (vs a bright sky), 1.0 for impact dust (vs the ground it hits)
            public bool Alive;
        }

        private readonly ICoreClientAPI capi;
        private readonly Puff[] puffs = new Puff[MaxPuffs];
        private readonly Random rand = new Random();
        private int cursor;
        private int alive;
        private IShaderProgram prog;
        private bool shaderOk, warned;
        private MeshData mesh;
        private MeshRef meshRef;
        private double camX, camY, camZ;
        private double windT = -10;
        private double windX, windZ;
        private double clock;
        private int traceN;
        private readonly Action frame;
        private float frameDt;
        private readonly ActionBoolReturn reload;
        // camera basis of the frame (world space), for the billboards
        private float rx, ry, rz, ux, uy, uz;

        public double RenderOrder => 0.93;
        public int RenderRange => 0;
        /// <summary>True when the shader compiled and soft smoke can be drawn (callers fall back to vanilla quads otherwise).</summary>
        public bool Ready => shaderOk && Config.ArsenalClientConfig.Current.SoftSmoke;
        public int Alive => alive;

        public SoftSmoke(ICoreClientAPI capi)
        {
            this.capi = capi;
            frame = () => Frame(frameDt);
            LoadShader();
            reload = () => { LoadShader(); return true; };
            capi.Event.ReloadShader += reload;
            capi.Event.RegisterRenderer(this, EnumRenderStage.AfterOIT, "modernarsenal-softsmoke");
            Current = this;
        }

        private bool LoadShader()
        {
            bool ok = false;
            try
            {
                IShaderProgram p = capi.Shader.NewShaderProgram();
                p.VertexShader = capi.Shader.NewShader(EnumShaderType.VertexShader);
                p.FragmentShader = capi.Shader.NewShader(EnumShaderType.FragmentShader);
                p.AssetDomain = ArsenalIds.ModId;
                capi.Shader.RegisterFileShaderProgram(ShaderName, p);
                ok = p.Compile() && !p.LoadError;
                IShaderProgram old = prog;
                prog = p;
                if (old != null && !ReferenceEquals(old, p)) old.Dispose();   // v06r-client CLI-13 (idempotent: the engine already disposed it on a shader reload)
            }
            catch (Exception e)
            {
                ok = false;
                if (!warned) capi.Logger.Warning("[ModernArsenal] Soft smoke shader failed to load: {0} (the old square smoke is used)", e.Message);
                warned = true;
            }
            if (!ok && !warned) { warned = true; capi.Logger.Warning("[ModernArsenal] Soft smoke shader did not compile; the old square smoke is used."); }
            if (ok) warned = false;
            shaderOk = ok;
            return true;   // never fail the game's shader reload because of us
        }

        // ------------------------------------------------------------------ spawning

        /// <summary>
        /// One puff. <paramref name="rgb"/> = 0xRRGGBB, <paramref name="alpha"/> 0..1 peak opacity (fades linearly to 0 over the life
        /// after a short fade in), sizes are the diameter in blocks at birth and death, <paramref name="rise"/> blocks/s^2 up,
        /// <paramref name="drag"/> 1/s (how fast the velocity relaxes toward the wind), <paramref name="windK"/> 0..1 how much of
        /// the wind it follows. Lit from the block light / sun at the spawn point.
        /// </summary>
        public void Spawn(double x, double y, double z, float vx, float vy, float vz, float size0, float size1, float life,
            int rgb, float alpha, float rise = 0.12f, float drag = 1.4f, float windK = 0.7f, float lightMul = 0.72f)
        {
            if (life <= 0.01f || alpha <= 0.005f) return;
            int slot = Alloc();
            ref Puff p = ref puffs[slot];
            p.X = x; p.Y = y; p.Z = z;
            p.Vx = vx; p.Vy = vy; p.Vz = vz;
            p.Age = 0; p.Life = life; p.S0 = size0; p.S1 = size1;
            p.R = ((rgb >> 16) & 255) / 255f; p.G = ((rgb >> 8) & 255) / 255f; p.B = (rgb & 255) / 255f;
            p.A = Math.Min(1f, alpha);
            p.Drag = drag; p.Rise = rise; p.WindK = windK; p.LightMul = lightMul;
            p.Rot = (float)(rand.NextDouble() * Math.PI * 2);
            SampleLight(x, y, z, ref p);
            if (!p.Alive) { p.Alive = true; alive++; }
        }

        private int Alloc()
        {
            for (int i = 0; i < MaxPuffs; i++)
            {
                int s = (cursor + i) % MaxPuffs;
                if (!puffs[s].Alive) { cursor = (s + 1) % MaxPuffs; return s; }
            }
            int o = cursor;   // full: overwrite the next in the ring (the oldest by construction)
            cursor = (cursor + 1) % MaxPuffs;
            return o;
        }

        private void SampleLight(double x, double y, double z, ref Puff p)
        {
            p.LightR = p.LightG = p.LightB = 0; p.Sun = 1;
            try
            {
                int l = capi.World.BlockAccessor.GetLightRGBsAsInt((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
                p.LightR = (l & 255) / 255f; p.LightG = ((l >> 8) & 255) / 255f; p.LightB = ((l >> 16) & 255) / 255f;
                p.Sun = ((l >> 24) & 255) / 255f;
            }
            catch (Exception) { }
        }

        /// <summary>Wind in blocks/s at the camera (refreshed twice a second), the same VS wind that bends grass.</summary>
        public void WindNow(out double wx, out double wz)
        {
            wx = windX; wz = windZ;
        }

        // ------------------------------------------------------------------ frame

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (alive == 0 || capi.IsGamePaused) return;
            frameDt = dt;
            SafeRun.Guard(capi.Logger, Ctx, frame, Clear);
        }

        private void Clear()
        {
            for (int i = 0; i < MaxPuffs; i++) puffs[i].Alive = false;
            alive = 0;
        }

        private void Frame(float dt)
        {
            EntityPlayerRef(out Vec3d cam);
            if (cam == null) return;
            camX = cam.X; camY = cam.Y; camZ = cam.Z;
            if (dt > 0.1f) dt = 0.1f;
            clock += dt;
            if (clock - windT > 0.5) { windT = clock; SampleWind(cam); }
            Vec3f amb = capi.Render.AmbientColor;
            float ambient = amb == null ? 1f : Math.Max(amb.X, Math.Max(amb.Y, amb.Z));

            IRenderAPI r = capi.Render;
            if (mesh == null) BuildMesh();
            Basis(r);

            int n = 0;
            float[] xyz = mesh.xyz; float[] uvs = mesh.Uv; byte[] col = mesh.Rgba;
            for (int i = 0; i < MaxPuffs; i++)
            {
                ref Puff p = ref puffs[i];
                if (!p.Alive) continue;
                p.Age += dt;
                if (p.Age >= p.Life) { p.Alive = false; alive--; continue; }
                // motion: relax toward the wind, buoyancy
                float k = 1f - (float)Math.Exp(-p.Drag * dt);
                p.Vx += ((float)windX * p.WindK - p.Vx) * k;
                p.Vz += ((float)windZ * p.WindK - p.Vz) * k;
                p.Vy += (0f - p.Vy) * k + p.Rise * dt;
                p.X += p.Vx * dt; p.Y += p.Vy * dt; p.Z += p.Vz * dt;
                if (!shaderOk || !Config.ArsenalClientConfig.Current.SoftSmoke) continue;

                float t = p.Age / p.Life;
                float size = p.S0 + (p.S1 - p.S0) * (1f - (1f - t) * (1f - t));   // fast expansion, then slow
                float fade = (t < 0.08f ? t / 0.08f : 1f) * (1f - t);
                float a = p.A * fade;
                double dx = p.X - camX, dy = p.Y - camY, dz = p.Z - camZ;
                double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (dist < 0.35) continue;
                if (dist < 1.6) a *= (float)((dist - 0.35) / 1.25);   // never a wall of grey over the sights
                if (a < 0.004f) continue;
                float lr = Math.Min(1f, Math.Max(p.LightR, p.Sun * ambient)), lg = Math.Min(1f, Math.Max(p.LightG, p.Sun * ambient)), lb = Math.Min(1f, Math.Max(p.LightB, p.Sun * ambient));
                // x0.72: the engine's post pass brightens the unlit-looking output (checked in game: 0xB9 grey came out near white against the sky)
                lr = (0.1f + 0.9f * lr) * p.LightMul; lg = (0.1f + 0.9f * lg) * p.LightMul; lb = (0.1f + 0.9f * lb) * p.LightMul;
                byte cr = (byte)(Math.Min(1f, p.R * lr) * 255f), cg = (byte)(Math.Min(1f, p.G * lg) * 255f), cb = (byte)(Math.Min(1f, p.B * lb) * 255f), ca = (byte)(Math.Min(1f, a) * 255f);

                float h = size * 0.5f;
                float cs = (float)Math.Cos(p.Rot), sn = (float)Math.Sin(p.Rot);
                // corner offsets in the camera plane, rotated by p.Rot
                float ax = (rx * cs + ux * sn) * h, ay = (ry * cs + uy * sn) * h, az = (rz * cs + uz * sn) * h;      // "right"
                float bx = (-rx * sn + ux * cs) * h, by = (-ry * sn + uy * cs) * h, bz = (-rz * sn + uz * cs) * h;   // "up"
                float px = (float)dx, py = (float)dy, pz = (float)dz;
                int v = n * 4;
                Put(xyz, uvs, col, v, px - ax - bx, py - ay - by, pz - az - bz, 0, 0, cr, cg, cb, ca);
                Put(xyz, uvs, col, v + 1, px + ax - bx, py + ay - by, pz + az - bz, 1, 0, cr, cg, cb, ca);
                Put(xyz, uvs, col, v + 2, px + ax + bx, py + ay + by, pz + az + bz, 1, 1, cr, cg, cb, ca);
                Put(xyz, uvs, col, v + 3, px - ax + bx, py - ay + by, pz - az + bz, 0, 1, cr, cg, cb, ca);
                n++;
            }
            if (ShotFeedback.Trace && (++traceN % 30) == 0) capi.Logger.Notification("[ModernArsenal] softsmoke: alive {0}, drawn {1}, shader {2}", alive, n, shaderOk);
            if (n == 0 || !shaderOk || prog == null || prog.Disposed) return;
            if (r.CurrentActiveShader != null)   // never steal another renderer's program
            {
                if (ShotFeedback.Trace && traceN % 30 == 0) capi.Logger.Notification("[ModernArsenal] softsmoke: skipped, active shader {0}", r.CurrentActiveShader.PassName);
                return;
            }

            mesh.VerticesCount = n * 4;
            mesh.IndicesCount = n * 6;
            r.UpdateMesh(meshRef, mesh);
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
                prog.Uniform("debugMode", ShotFeedback.TraceLevel >= 2 ? ShotFeedback.TraceLevel - 1 : 0);
                r.GlToggleBlend(true, EnumBlendMode.Standard);
                r.GLDepthMask(false);
                r.GlDisableCullFace();
                r.RenderMesh(meshRef);
            }
            finally
            {
                r.GLDepthMask(true);
                r.GlEnableCullFace();
                r.GlToggleBlend(true, EnumBlendMode.Standard);
                if (used) prog.Stop();
                mesh.VerticesCount = MaxPuffs * 4;
                mesh.IndicesCount = MaxPuffs * 6;
            }
        }

        private static void Put(float[] xyz, float[] uv, byte[] col, int v, float x, float y, float z, float u, float w, byte r, byte g, byte b, byte a)
        {
            xyz[v * 3] = x; xyz[v * 3 + 1] = y; xyz[v * 3 + 2] = z;
            uv[v * 2] = u; uv[v * 2 + 1] = w;
            col[v * 4] = r; col[v * 4 + 1] = g; col[v * 4 + 2] = b; col[v * 4 + 3] = a;
        }

        private void EntityPlayerRef(out Vec3d cam) => cam = capi.World?.Player?.Entity?.CameraPos;

        private void Basis(IRenderAPI r)
        {
            // camera right / up in world space from the view matrix (CameraMatrixOriginf is column-major: rows of the rotation = right, up, forward)
            float[] m = r.CameraMatrixOriginf;
            rx = m[0]; ry = m[4]; rz = m[8];
            ux = m[1]; uy = m[5]; uz = m[9];
        }

        private void SampleWind(Vec3d cam)
        {
            windX = windZ = 0;
            try
            {
                Vec3d w = capi.World.BlockAccessor.GetWindSpeedAt(cam);
                if (w == null) return;
                // blocks/s: the VS wind is about 0..1 (more in storms); a clearly visible but gentle drift
                windX = Math.Max(-3, Math.Min(3, w.X * 2.2)); windZ = Math.Max(-3, Math.Min(3, w.Z * 2.2));
                if (double.IsNaN(windX) || double.IsNaN(windZ)) windX = windZ = 0;
            }
            catch (Exception) { }
        }

        private void BuildMesh()
        {
            int cv = MaxPuffs * 4, ci = MaxPuffs * 6;
            mesh = new MeshData(cv, ci, false, true, true, false);
            for (int i = 0; i < MaxPuffs; i++)
            {
                int v = i * 4, o = i * 6;
                mesh.Indices[o] = v; mesh.Indices[o + 1] = v + 1; mesh.Indices[o + 2] = v + 2;
                mesh.Indices[o + 3] = v; mesh.Indices[o + 4] = v + 2; mesh.Indices[o + 5] = v + 3;
            }
            mesh.VerticesCount = cv;
            mesh.IndicesCount = ci;
            meshRef = capi.Render.UploadMesh(mesh);
        }

        public void Dispose()
        {
            if (Current == this) Current = null;
            capi.Event.ReloadShader -= reload;
            capi.Event.UnregisterRenderer(this, EnumRenderStage.AfterOIT);
            meshRef?.Dispose();
            meshRef = null;
            try { prog?.Dispose(); } catch (Exception) { }   // v06r-client CLI-13: one GL program per world join otherwise
            prog = null;
        }
    }
}
