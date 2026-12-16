using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// v060-fix-items: ejected cases as small textured meshes of the gun's caliber (shotgun: a red hull), instead of the flat brass cube
    /// particle. A fixed pool (<see cref="CasingFxRules.PoolSize"/>, the oldest case is reused) of cases that fly with gravity and tumble,
    /// bounce a couple of times on the blocks' collision boxes, then lie flat on a face, rest a few seconds and shrink away; a case that
    /// reaches a liquid is gone. One mesh per caliber (the fx shapes of tools/modelgen-misc.js, in the item atlas), built on first use and
    /// dropped on leave world / texture or shape reload; one draw call per live case with the standard shader, lit by the block light at
    /// the case. Client main thread only. A shape that cannot be loaded makes <see cref="Spawn"/> return false (the caller falls back to
    /// the old particle).
    /// </summary>
    public sealed class CasingFx : IRenderer
    {
        private const string Ctx = "client.casingfx";
        private const float MaxStep = 0.15f;      // blocks per physics sub-step (no tunnelling through slabs)
        private const double SpawnRange = 64;     // cases of far-away shooters are not worth a draw call

        private sealed class Case
        {
            public bool Alive, Resting;
            public int Shape;
            public long Seq;
            public double X, Y, Z, RestY;
            public float Vx, Vy, Vz;
            public float Yaw, Pitch, Roll, YawRate, PitchRate, RollRate, TargetPitch, TargetRoll;
            public float Half;
            public int Bounces;
            public float Age, RestAge, LightT;
            public readonly Vec4f Light = new Vec4f(1, 1, 1, 1);
        }

        private sealed class CaseMesh
        {
            public MultiTextureMeshRef Ref;
            public float HalfY, HalfZ;
        }

        private readonly ICoreClientAPI capi;
        private readonly Random rand = new Random();
        private readonly Case[] pool = new Case[CasingFxRules.PoolSize];
        private readonly CaseMesh[] meshes = new CaseMesh[CasingFxRules.Shapes.Length];
        private readonly bool[] failed = new bool[CasingFxRules.Shapes.Length];
        private readonly float[] modelMat = Mat4f.Create();
        private readonly BlockPos bp = new BlockPos(0, 0, 0);
        private static readonly Vec4f NoGlow = new Vec4f(0, 0, 0, 0);
        private readonly Action frame;
        private readonly Action onTrip;
        private float frameDt;
        private int live;
        private long seq;

        public double RenderOrder => 0.5;
        public int RenderRange => 999;

        public CasingFx(ICoreClientAPI capi)
        {
            this.capi = capi;
            for (int i = 0; i < pool.Length; i++) pool[i] = new Case();
            SafeRun.Reset(Ctx);
            frame = Frame;
            onTrip = Clear;
            capi.Event.RegisterRenderer(this, EnumRenderStage.Opaque, "modernarsenal-casingfx");
            capi.Event.LeaveWorld += OnLeaveWorld;
            capi.Event.ReloadShapes += DisposeMeshes;
            capi.Event.ReloadTextures += DisposeMeshes;
        }

        /// <summary>
        /// Throws one case of shape <paramref name="shape"/> (<see cref="CasingFxRules.ShapeIndexFor"/>) from <paramref name="pos"/> with the
        /// velocity given (blocks/s); <paramref name="yaw"/> is the shooter's yaw (the case leaves roughly parallel to the barrel).
        /// False when the mesh effect cannot draw it (missing shape, tripped renderer): the caller shows the old particle.
        /// </summary>
        public bool Spawn(Vec3d pos, float vx, float vy, float vz, double yaw, int shape)
        {
            if (shape < 0) return true;   // nothing to throw (launchers)
            if (shape >= meshes.Length || SafeRun.IsTripped(Ctx)) return false;
            try
            {
                Vec3d cam = capi.World?.Player?.Entity?.CameraPos;
                if (cam != null && cam.SquareDistanceTo(pos) > SpawnRange * SpawnRange) return true;
                CaseMesh m = EnsureMesh(shape);
                if (m == null) return false;

                Case c = null;
                for (int i = 0; i < pool.Length; i++)
                {
                    Case p = pool[i];
                    if (!p.Alive) { c = p; break; }
                    if (c == null || p.Seq < c.Seq) c = p;   // all alive: the oldest is reused
                }
                if (!c.Alive) live++;
                c.Alive = true;
                c.Resting = false;
                c.Shape = shape;
                c.Seq = ++seq;
                c.X = pos.X; c.Y = pos.Y; c.Z = pos.Z;
                c.Vx = vx; c.Vy = vy; c.Vz = vz;
                c.Yaw = (float)(yaw + GameMath.PIHALF + (rand.NextDouble() - 0.5) * 0.6);   // mesh +X (mouth) roughly along the barrel
                c.Pitch = (float)((rand.NextDouble() - 0.5) * 0.6);
                c.Roll = (float)(rand.NextDouble() * GameMath.TWOPI);
                c.PitchRate = (float)((rand.NextDouble() < 0.5 ? -1 : 1) * (12 + rand.NextDouble() * 12));   // end over end
                c.YawRate = (float)((rand.NextDouble() - 0.5) * 8);
                c.RollRate = (float)((rand.NextDouble() - 0.5) * 16);
                c.Half = Math.Max(m.HalfY, m.HalfZ);
                c.Bounces = 0;
                c.Age = c.RestAge = 0;
                c.LightT = 0;
                UpdateLight(c);
                return true;
            }
            catch (Exception e)
            {
                SafeRun.Warn(capi.Logger, Ctx + ".spawn", "Casing mesh could not be spawned (particle instead)", e);
                return false;
            }
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (live <= 0) return;
            frameDt = dt;
            SafeRun.Guard(capi.Logger, Ctx, frame, onTrip);
        }

        private void Frame()
        {
            Vec3d cam = capi.World?.Player?.Entity?.CameraPos;
            if (cam == null) return;
            if (!capi.IsGamePaused)
            {
                float dt = Math.Min(frameDt, 0.1f);
                for (int i = 0; i < pool.Length; i++) if (pool[i].Alive) Simulate(pool[i], dt);
            }
            if (live <= 0) return;

            IRenderAPI rapi = capi.Render;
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
            prog.RgbaGlowIn = NoGlow;
            prog.RgbaFogIn = rapi.FogColor;
            prog.FogMinIn = rapi.FogMin;
            prog.FogDensityIn = rapi.FogDensity;
            prog.ExtraGodray = 0;
            prog.ProjectionMatrix = rapi.CurrentProjectionMatrix;
            prog.ViewMatrix = rapi.CameraMatrixOriginf;
            try
            {
                for (int i = 0; i < pool.Length; i++)
                {
                    Case c = pool[i];
                    if (!c.Alive) continue;
                    CaseMesh m = EnsureMesh(c.Shape);
                    if (m == null || m.Ref == null || m.Ref.Disposed) continue;
                    float s = CasingFxRules.Scale;
                    double y = c.Y;
                    float fadeAt = CasingFxRules.RestSeconds;
                    if (c.Resting && c.RestAge > fadeAt)
                    {
                        float f = GameMath.Clamp((c.RestAge - fadeAt) / CasingFxRules.FadeSeconds, 0f, 1f);
                        s *= 1f - f;
                        y -= c.Half * f;   // shrinks into the ground
                    }
                    if (s <= 0.001f) continue;
                    Mat4f.Identity(modelMat);
                    Mat4f.Translate(modelMat, modelMat, (float)(c.X - cam.X), (float)(y - cam.Y), (float)(c.Z - cam.Z));
                    Mat4f.RotateY(modelMat, modelMat, c.Yaw);
                    Mat4f.RotateZ(modelMat, modelMat, c.Pitch);
                    Mat4f.RotateX(modelMat, modelMat, c.Roll);
                    Mat4f.Scale(modelMat, modelMat, s, s, s);
                    prog.ModelMatrix = modelMat;
                    prog.RgbaLightIn = c.Light;
                    rapi.RenderMultiTextureMesh(m.Ref, "tex");
                }
            }
            finally
            {
                prog.Stop();
            }
        }

        private void Simulate(Case c, float dt)
        {
            c.Age += dt;
            if (c.Age > CasingFxRules.MaxLifeSeconds) { Kill(c); return; }
            if (c.Resting)
            {
                c.RestAge += dt;
                if (c.RestAge > CasingFxRules.RestSeconds + CasingFxRules.FadeSeconds) { Kill(c); return; }
                float k = Math.Min(1f, 14f * dt);
                c.Pitch += (c.TargetPitch - c.Pitch) * k;
                c.Roll += (c.TargetRoll - c.Roll) * k;
                c.Y += (c.RestY - c.Y) * k;
                c.LightT -= dt;
                if (c.LightT <= 0) { UpdateLight(c); c.LightT = 1.5f; }
                return;
            }

            c.Vy -= CasingFxRules.Gravity * dt;
            float dist = (float)Math.Sqrt(c.Vx * c.Vx + c.Vy * c.Vy + c.Vz * c.Vz) * dt;
            int n = GameMath.Clamp((int)Math.Ceiling(dist / MaxStep), 1, 8);
            float h = dt / n;
            for (int step = 0; step < n && c.Alive && !c.Resting; step++)
            {
                double nx = c.X + c.Vx * h;
                if (Solid(nx, c.Y, c.Z, out _)) c.Vx = -c.Vx * 0.3f; else c.X = nx;
                double nz = c.Z + c.Vz * h;
                if (Solid(c.X, c.Y, nz, out _)) c.Vz = -c.Vz * 0.3f; else c.Z = nz;
                double ny = c.Y + c.Vy * h;
                if (c.Vy <= 0)
                {
                    if (Solid(c.X, ny - c.Half, c.Z, out double top))
                    {
                        c.Y = top + c.Half;
                        c.Vx *= CasingFxRules.GroundFriction;
                        c.Vz *= CasingFxRules.GroundFriction;
                        if (CasingFxRules.Bounce(-c.Vy, c.Bounces, out float up))
                        {
                            c.Vy = up;
                            c.Bounces++;
                            c.PitchRate = -c.PitchRate * 0.6f + (float)((rand.NextDouble() - 0.5) * 6);
                            c.YawRate *= 0.6f;
                            c.RollRate *= 0.5f;
                        }
                        else Rest(c, top);
                    }
                    else c.Y = ny;
                }
                else if (Solid(c.X, ny + c.Half, c.Z, out _)) c.Vy = 0;
                else c.Y = ny;
                if (c.Alive && InLiquid(c.X, c.Y, c.Z)) Kill(c);
            }
            if (!c.Alive) return;
            if (!c.Resting)
            {
                c.Yaw += c.YawRate * dt;
                c.Pitch += c.PitchRate * dt;
                c.Roll += c.RollRate * dt;
            }
            c.LightT -= dt;
            if (c.LightT <= 0) { UpdateLight(c); c.LightT = 0.2f; }
            if (c.Y < -16) Kill(c);
        }

        /// <summary>Comes to rest on <paramref name="top"/>: long axis level, a flat face down, the lowest face on the surface.</summary>
        private void Rest(Case c, double top)
        {
            c.Resting = true;
            c.Vx = c.Vy = c.Vz = 0;
            c.RestAge = 0;
            c.TargetPitch = CasingFxRules.Snap(c.Pitch, GameMath.PI);
            c.TargetRoll = CasingFxRules.Snap(c.Roll, GameMath.PIHALF);
            long quarter = (long)Math.Round(c.TargetRoll / GameMath.PIHALF);
            CaseMesh m = meshes[c.Shape];
            float down = m == null ? c.Half : ((quarter & 1) == 0 ? m.HalfY : m.HalfZ);
            c.RestY = top + down + 0.002;
            UpdateLight(c);
            c.LightT = 1.5f;
        }

        /// <summary>True when the point is inside a collision box of its block; <paramref name="top"/> is that box's top (world Y).</summary>
        private bool Solid(double x, double y, double z, out double top)
        {
            top = 0;
            bp.Set((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            IBlockAccessor ba = capi.World.BlockAccessor;
            Block b = ba.GetBlock(bp);
            if (b == null || b.Id == 0) return false;
            Cuboidf[] boxes = b.GetCollisionBoxes(ba, bp);
            if (boxes == null) return false;
            double lx = x - bp.X, ly = y - bp.Y, lz = z - bp.Z;
            for (int i = 0; i < boxes.Length; i++)
            {
                Cuboidf box = boxes[i];
                if (box == null) continue;
                if (lx >= box.X1 && lx <= box.X2 && ly >= box.Y1 && ly <= box.Y2 && lz >= box.Z1 && lz <= box.Z2)
                {
                    top = bp.Y + box.Y2;
                    return true;
                }
            }
            return false;
        }

        private bool InLiquid(double x, double y, double z)
        {
            bp.Set((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z));
            Block f = capi.World.BlockAccessor.GetBlock(bp, BlockLayersAccess.Fluid);
            return f != null && f.Id != 0 && f.IsLiquid();
        }

        private void UpdateLight(Case c)
        {
            Vec4f l = capi.World.BlockAccessor.GetLightRGBs((int)Math.Floor(c.X), (int)Math.Floor(c.Y), (int)Math.Floor(c.Z));
            if (l != null) c.Light.Set(l.R, l.G, l.B, l.A);
        }

        private void Kill(Case c)
        {
            if (!c.Alive) return;
            c.Alive = false;
            live--;
        }

        private CaseMesh EnsureMesh(int shape)
        {
            CaseMesh m = meshes[shape];
            if (m != null) return m;
            if (failed[shape]) return null;
            string name = CasingFxRules.Shapes[shape];
            try
            {
                Shape sh = Shape.TryGet(capi, new AssetLocation(ArsenalIds.ModId, "shapes/item/casing/fx/" + name + ".json"));
                if (sh == null) { Fail(shape, "shape modernarsenal:shapes/item/casing/fx/" + name + ".json not found", null); return null; }
                capi.Tesselator.TesselateShape("ma-casing " + name, sh, out MeshData md, new ShapeItemAtlasSource(capi, sh));
                if (md == null || md.VerticesCount == 0) { Fail(shape, "empty mesh for " + name, null); return null; }
                float hy = 0, hz = 0;
                float[] xyz = md.xyz;
                for (int i = 0; i < md.VerticesCount; i++)
                {
                    hy = Math.Max(hy, Math.Abs(xyz[i * 3 + 1]));
                    hz = Math.Max(hz, Math.Abs(xyz[i * 3 + 2]));
                }
                m = new CaseMesh
                {
                    Ref = capi.Render.UploadMultiTextureMesh(md),
                    HalfY = hy * CasingFxRules.Scale,
                    HalfZ = hz * CasingFxRules.Scale,
                };
                meshes[shape] = m;
                return m;
            }
            catch (Exception e)
            {
                Fail(shape, "case mesh " + name + " could not be built", e);
                return null;
            }
        }

        private void Fail(int shape, string why, Exception e)
        {
            failed[shape] = true;
            SafeRun.Warn(capi.Logger, Ctx + ".mesh." + shape, "Ejected cases: " + why + " (plain particle instead)", e);
        }

        private void DisposeMeshes()
        {
            for (int i = 0; i < meshes.Length; i++)
            {
                meshes[i]?.Ref?.Dispose();
                meshes[i] = null;
                failed[i] = false;
            }
        }

        private void Clear()
        {
            for (int i = 0; i < pool.Length; i++) pool[i].Alive = false;
            live = 0;
        }

        private void OnLeaveWorld()
        {
            Clear();
            DisposeMeshes();
        }

        public void Dispose()
        {
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Opaque);
            capi.Event.LeaveWorld -= OnLeaveWorld;
            capi.Event.ReloadShapes -= DisposeMeshes;
            capi.Event.ReloadTextures -= DisposeMeshes;
            Clear();
            DisposeMeshes();
        }

        /// <summary>The shape's own texture codes resolved in the item atlas (inserted on first use, like vanilla BlockEntityDisplay).</summary>
        private sealed class ShapeItemAtlasSource : ITexPositionSource
        {
            private readonly ICoreClientAPI capi;
            private readonly Shape shape;

            public ShapeItemAtlasSource(ICoreClientAPI capi, Shape shape)
            {
                this.capi = capi;
                this.shape = shape;
            }

            public TextureAtlasPosition this[string textureCode]
            {
                get
                {
                    ITextureAtlasAPI atlas = capi.ItemTextureAtlas;
                    if (textureCode == null || shape.Textures == null || !shape.Textures.TryGetValue(textureCode, out AssetLocation loc) || loc == null)
                        return atlas.UnknownTexturePosition;
                    TextureAtlasPosition pos = atlas[loc];
                    if (pos == null && !atlas.GetOrInsertTexture(loc, out _, out pos)) return atlas.UnknownTexturePosition;
                    return pos ?? atlas.UnknownTexturePosition;
                }
            }

            public Size2i AtlasSize => capi.ItemTextureAtlas.Size;
        }
    }
}
