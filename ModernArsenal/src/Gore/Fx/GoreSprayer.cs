using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Fx
{
    /// <summary>
    /// W1 OWNED. Client particle sprays (droplets, mist, glints, sparks, chunks) and the landing prediction that turns a few
    /// representative droplets into surface splats (<see cref="IGoreDecals"/>). Every shape comes from a <see cref="GoreRng"/> seeded
    /// by the packet, so two clients draw the same spray. The <see cref="SimpleParticleProperties"/> objects are created once and
    /// mutated per spawn (the engine reads them synchronously inside SpawnParticles): no allocation per spray.
    /// Cone sprays are built from many small streams (SimpleParticleProperties only has a box velocity distribution): each stream
    /// is one SpawnParticles call with its own direction.
    /// </summary>
    internal sealed class GoreSprayer
    {
        /// <summary>Particle gravity: GravityEffect 1 = 0.3 * 40 = 12 blocks/s^2 (ParticlePoolQuads.cs).</summary>
        private const float G = 12f;

        private readonly ICoreClientAPI capi;
        private readonly SimpleParticleProperties drop, mist, glint, spark, chunk, dust, fine;
        private readonly Vec3d pos = new Vec3d();
        private readonly BlockPos bp = new BlockPos(0, 0, 0, 0);
        private readonly Vec3d hitPoint = new Vec3d();
        private readonly Vec3d tmpDir = new Vec3d();

        // per-spray scratch (set by Begin)
        private float level01;          // 1 Full, 0.35 Reduced
        private bool reduced;
        private GoreMaterial mat;
        private int cFluid, cDark;
        private float lod;

        public GoreSprayer(ICoreClientAPI capi)
        {
            this.capi = capi;
            // droplets: tiny fast cubes pulled down by gravity, die on the ground (WithTerrainCollision: they stop where they land)
            drop = new SimpleParticleProperties(1, 2, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.8f, 1f, 0.08f, 0.16f, EnumParticleModel.Cube)
            { ShouldDieInLiquid = true, Bounciness = 0f, WithTerrainCollision = true };
            // NOTE: a particle size of 1 is about 0.35 blocks across (measured in game), so the sizes below are 2-3x the block sizes wanted.
            // thin mist: soft quads that grow and fade
            mist = new SimpleParticleProperties(1, 1, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.4f, 0.05f, 0.12f, 0.3f, EnumParticleModel.Quad)
            {
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -170f),
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 0.22f),
                WithTerrainCollision = false,
            };
            // fine spray: very small quads, many, short (the "pink mist" of a high velocity hit)
            fine = new SimpleParticleProperties(2, 3, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.35f, 0.3f, 0.05f, 0.1f, EnumParticleModel.Quad)
            {
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -300f),
                WithTerrainCollision = false,
            };
            glint = new SimpleParticleProperties(1, 1, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.5f, -0.05f, 0.045f, 0.085f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                LightEmission = ColorUtil.ToRgba(255, 90, 230, 255),
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -400f),
                WithTerrainCollision = false,
            };
            spark = new SimpleParticleProperties(1, 1, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.28f, 0.6f, 0.06f, 0.11f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                LightEmission = ColorUtil.ToRgba(255, 255, 170, 70),
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.1f),
                WithTerrainCollision = false,
            };
            chunk = new SimpleParticleProperties(1, 1, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 1.1f, 1.1f, 0.14f, 0.26f, EnumParticleModel.Cube)
            { Bounciness = 0.15f, WithTerrainCollision = true };
            dust = new SimpleParticleProperties(1, 1, 0, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.5f, 0.1f, 0.25f, 0.5f, EnumParticleModel.Quad)
            {
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -180f),
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 0.7f),
                WithTerrainCollision = false,
            };
        }

        // ================================================================== setup

        /// <summary>Distance / level scaling for a spray at <paramref name="at"/> (0 = skip). Sets the per-spray colours.</summary>
        public float Begin(GoreMaterial m, Vec3d at, GoreLevel level)
        {
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            double d2 = cam != null ? cam.SquareDistanceTo(at) : 0;
            float lodDist = GoreSettings.LodDistance;
            if (d2 > (double)lodDist * lodDist) return 0f;
            lod = d2 < 256 ? 1f : d2 < 2304 ? 0.5f : 0.25f;
            reduced = level == GoreLevel.Reduced;
            level01 = reduced ? 0.35f : 1f;
            mat = m;
            float dim = reduced ? 0.62f : 1f;
            cFluid = Rgb(m?.Fluid, dim, 255);
            cDark = Rgb(m?.FluidDark ?? m?.Fluid, dim, 255);
            return lod * level01;
        }

        private static int Rgb(int[] c, float k, int a)
        {
            if (c == null || c.Length < 3) return ColorUtil.ToRgba(a, 120, 8, 10);
            return ColorUtil.ToRgba(a, Math.Min(255, (int)(c[0] * k)), Math.Min(255, (int)(c[1] * k)), Math.Min(255, (int)(c[2] * k)));
        }

        private int Vary(int[] c, ref GoreRng rng, bool dark, int alpha)
        {
            float k = (reduced ? 0.62f : 1f) * (0.8f + rng.NextFloat() * 0.4f);
            int[] src = dark ? (mat?.FluidDark ?? mat?.Fluid) : mat?.Fluid;
            return Rgb(src ?? c, k, alpha);
        }

        // ================================================================== directions

        /// <summary>A random unit vector inside a cone around <paramref name="ax"/> (half angle coneDeg).</summary>
        public static void ConeDir(ref GoreRng rng, double ax, double ay, double az, float coneDeg, out float dx, out float dy, out float dz)
        {
            double l = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (l < 1e-6) { ax = 0; ay = 1; az = 0; l = 1; }
            ax /= l; ay /= l; az /= l;
            // any vector not parallel to the axis -> orthonormal basis
            double ux, uy, uz;
            if (Math.Abs(ay) < 0.9) { ux = az; uy = 0; uz = -ax; } else { ux = 0; uy = -az; uz = ay; }
            double ul = Math.Sqrt(ux * ux + uy * uy + uz * uz);
            ux /= ul; uy /= ul; uz /= ul;
            double vx = ay * uz - az * uy, vy = az * ux - ax * uz, vz = ax * uy - ay * ux;
            double a = coneDeg * GameMath.DEG2RAD * Math.Pow(rng.NextFloat(), 0.65);
            double phi = rng.NextFloat() * Math.PI * 2.0;
            double sa = Math.Sin(a), ca = Math.Cos(a), cp = Math.Cos(phi), sp = Math.Sin(phi);
            dx = (float)(ax * ca + (ux * cp + vx * sp) * sa);
            dy = (float)(ay * ca + (uy * cp + vy * sp) * sa);
            dz = (float)(az * ca + (uz * cp + vz * sp) * sa);
        }

        // ================================================================== primitives

        /// <summary>Count after scaling: at least 1 while the scale is positive (so a far hit still shows something).</summary>
        private static int N(float count, float scale) => scale <= 0f ? 0 : Math.Max(1, (int)Math.Round(count * scale));

        private void SpawnDrop(Vec3d p, float vx, float vy, float vz, int color, float sizeMin, float sizeMax, float lifeMin, float life, int qty, float jitter, ref GoreRng rng, bool exact = false)
        {
            drop.MinPos = p;
            drop.AddPos.Set(0.04, 0.04, 0.04);
            drop.MinVelocity.Set(vx, vy, vz);
            drop.AddVelocity.Set(jitter, jitter, jitter);
            drop.Color = color;
            drop.MinSize = sizeMin; drop.MaxSize = sizeMax;
            drop.LifeLength = lifeMin + (life - lifeMin) * rng.NextFloat();
            drop.MinQuantity = qty; drop.AddQuantity = exact ? 0 : 1;
            capi.World.SpawnParticles(drop);
        }

        private void SpawnMist(Vec3d p, float vx, float vy, float vz, float sizeMin, float sizeMax, float life, int alpha, float spread, int qty = 1, bool exact = false)
        {
            if (mat != null && !mat.Mist) return;
            mist.MinPos = p;
            mist.AddPos.Set(spread, spread, spread);
            mist.MinVelocity.Set(vx, vy, vz);
            mist.AddVelocity.Set(0.35f, 0.35f, 0.35f);
            mist.Color = Rgb(mat?.Fluid, reduced ? 0.6f : 0.95f, alpha);
            mist.MinSize = sizeMin; mist.MaxSize = sizeMax;
            mist.LifeLength = life;
            mist.MinQuantity = qty; mist.AddQuantity = exact ? 0 : qty;
            mist.OpacityEvolve = Fade(alpha / life);
            capi.World.SpawnParticles(mist);
        }

        /// <summary>Linear fade-out (EvolvingNatFloat is a struct: no allocation).</summary>
        private static EvolvingNatFloat Fade(float slopePerSec) => new EvolvingNatFloat(EnumTransformFunction.LINEAR, -slopePerSec);

        private void SpawnFine(Vec3d p, float vx, float vy, float vz, int qty, float spread, int color, bool exact = false)
        {
            fine.MinPos = p;
            fine.AddPos.Set(spread, spread, spread);
            fine.MinVelocity.Set(vx, vy, vz);
            fine.AddVelocity.Set(1.2f, 1.2f, 1.2f);
            fine.Color = color;
            fine.MinQuantity = qty; fine.AddQuantity = exact ? 0 : qty;
            capi.World.SpawnParticles(fine);
        }

        private void SpawnGlint(Vec3d p, float vx, float vy, float vz)
        {
            glint.MinPos = p;
            glint.AddPos.Set(0.05, 0.05, 0.05);
            glint.MinVelocity.Set(vx, vy + 0.3f, vz);
            glint.AddVelocity.Set(0.4f, 0.4f, 0.4f);
            int[] g = mat?.Glint;
            glint.Color = g != null && g.Length >= 3 ? ColorUtil.ToRgba(255, g[0], g[1], g[2]) : ColorUtil.ToRgba(255, 90, 230, 255);
            glint.LightEmission = glint.Color;
            capi.World.SpawnParticles(glint);
        }

        private void SpawnSpark(Vec3d p, float vx, float vy, float vz)
        {
            spark.MinPos = p;
            spark.AddPos.Set(0.04, 0.04, 0.04);
            spark.MinVelocity.Set(vx, vy, vz);
            spark.AddVelocity.Set(0.8f, 0.8f, 0.8f);
            spark.Color = ColorUtil.ToRgba(255, 255, 200, 90);
            capi.World.SpawnParticles(spark);
        }

        private void SpawnChunk(Vec3d p, float vx, float vy, float vz, int color, float sizeMin, float sizeMax)
        {
            chunk.MinPos = p;
            chunk.AddPos.Set(0.06, 0.06, 0.06);
            chunk.MinVelocity.Set(vx, vy, vz);
            chunk.AddVelocity.Set(0.5f, 0.5f, 0.5f);
            chunk.Color = color;
            chunk.MinSize = sizeMin; chunk.MaxSize = sizeMax;
            capi.World.SpawnParticles(chunk);
        }

        /// <summary>Soft grey puff (gore Off, and the dust of any hit on a non-fluid body).</summary>
        public void DustPuff(Vec3d p, Vec3d dir, int shade, int alpha, float size)
        {
            // v06-feedback: fur / dust puff as round soft smoke (the quad particles below are the fallback)
            Feedback.SoftSmoke soft = Feedback.SoftSmoke.Current;
            if (soft != null && soft.Ready)
            {
                int rgb = (Math.Max(0, Math.Min(255, shade)) << 16) | (Math.Max(0, Math.Min(255, shade - 6)) << 8) | Math.Max(0, Math.Min(255, shade - 14));
                for (int i = 0; i < 3; i++)
                {
                    float s0 = size * (0.9f + 0.25f * i);
                    soft.Spawn(p.X + (i - 1) * 0.04, p.Y + 0.02 * i, p.Z + (1 - i) * 0.04,
                        (float)-dir.X * 0.6f + (i - 1) * 0.25f, 0.2f + 0.1f * i, (float)-dir.Z * 0.6f + (1 - i) * 0.25f,
                        s0, s0 * 2.6f + 0.1f, 0.8f + 0.15f * i, rgb, Math.Min(0.7f, alpha / 255f * 0.8f), 0.12f, 2.0f, 0.8f);
                }
                return;
            }
            dust.MinPos = p;
            dust.AddPos.Set(0.08, 0.08, 0.08);
            dust.MinVelocity.Set((float)-dir.X * 0.6f - 0.15f, 0.1f, (float)-dir.Z * 0.6f - 0.15f);
            dust.AddVelocity.Set(0.3f, 0.5f, 0.3f);
            dust.Color = ColorUtil.ToRgba(alpha, shade, shade - 6, shade - 14);
            dust.MinSize = size; dust.MaxSize = size * 1.6f;
            dust.MinQuantity = 3; dust.AddQuantity = 2;
            capi.World.SpawnParticles(dust);
        }

        // ================================================================== debris of non-fluid materials

        /// <summary>Splinters / scrap / chips + sparks for a hit on a body without fluid (dummy, locust shell, golems).</summary>
        private void Debris(Vec3d p, Vec3d dir, float scale, ref GoreRng rng, bool exit)
        {
            string kind = mat?.Debris;
            if (kind == null) return;
            int n = N(exit ? 16 : 12, scale);
            int c1, c2;
            switch (kind)
            {
                case "splinters": c1 = ColorUtil.ToRgba(255, 176, 138, 92); c2 = ColorUtil.ToRgba(255, 128, 96, 60); break;
                case "scrap": c1 = ColorUtil.ToRgba(255, 120, 118, 112); c2 = ColorUtil.ToRgba(255, 74, 70, 64); break;
                default: c1 = ColorUtil.ToRgba(255, 140, 140, 136); c2 = ColorUtil.ToRgba(255, 96, 96, 92); break;
            }
            if (mat.DebrisColor != null && mat.DebrisColor.Length >= 3)
            {
                c1 = ColorUtil.ToRgba(255, mat.DebrisColor[0], mat.DebrisColor[1], mat.DebrisColor[2]);
                int[] dk = mat.DebrisColorDark != null && mat.DebrisColorDark.Length >= 3 ? mat.DebrisColorDark : mat.DebrisColor;
                c2 = ColorUtil.ToRgba(255, dk[0], dk[1], dk[2]);
            }
            for (int i = 0; i < n; i++)
            {
                ConeDir(ref rng, exit ? dir.X : -dir.X, exit ? dir.Y : -dir.Y, exit ? dir.Z : -dir.Z, 38f, out float dx, out float dy, out float dz);
                float sp = rng.Range(2.5f, 6f);
                SpawnChunk(p, dx * sp, dy * sp + 0.6f, dz * sp, (i & 1) == 0 ? c1 : c2, kind == "splinters" ? 0.12f : 0.14f, kind == "splinters" ? 0.26f : 0.3f);
            }
            if (mat.Sparks)
            {
                int ns = N(exit ? 10 : 7, scale);
                for (int i = 0; i < ns; i++)
                {
                    ConeDir(ref rng, -dir.X, -dir.Y, -dir.Z, 55f, out float dx, out float dy, out float dz);
                    float sp = rng.Range(3f, 8f);
                    SpawnSpark(p, dx * sp, dy * sp, dz * sp);
                }
            }
            DustPuff(p, dir, 150, 110, 0.18f);
        }

        // ================================================================== fluid sprays

        /// <summary>
        /// A hit spray around <paramref name="p"/>. <paramref name="axis"/> is the direction the spray travels (entry: against the shot,
        /// exit: along the shot). <paramref name="streams"/> before scaling; predicts landing spots for the first few streams.
        /// </summary>
        private void Fluid(Vec3d p, Vec3d axis, float coneDeg, int streams, float speedMin, float speedMax, float sizeScale, float scale, int predict, ref GoreRng rng, float splatSize, bool ground, bool exact = false)
        {
            int ns = N(streams, scale);
            for (int i = 0; i < ns; i++)
            {
                ConeDir(ref rng, axis.X, axis.Y, axis.Z, coneDeg, out float dx, out float dy, out float dz);
                float sp = rng.Range(speedMin, speedMax);
                float vx = dx * sp, vy = dy * sp, vz = dz * sp;
                bool dk = rng.NextFloat() < 0.35f;
                int col = Vary(null, ref rng, dk, 255);
                float s = rng.Range(0.09f, 0.19f) * sizeScale;
                SpawnDrop(p, vx, vy, vz, col, s, s * 1.4f, 0.5f, 1.25f, 1, 0.3f, ref rng, exact);
                if (mat.Glint != null && rng.NextFloat() < mat.GlintChance * (reduced ? 0.3f : 1f)) SpawnGlint(p, vx * 0.8f, vy * 0.8f, vz * 0.8f);
                if (i < predict) Predict(p, vx, vy, vz, splatSize, ref rng, ground);
            }
        }

        /// <summary>Bullet entry: a spray back towards the shooter plus a puff of mist; high velocity rounds add the fine pink mist.</summary>
        public void Entry(Vec3d p, Vec3d shotDir, float sprayScale, bool head, ref GoreRng rng, GoreMaterial m, GoreLevel level)
        {
            float k = Begin(m, p, level);
            if (k <= 0f) return;
            if (m.Fluid == null) { Debris(p, shotDir, k * sprayScale, ref rng, false); return; }
            float sc = k * Math.Max(0.5f, sprayScale);
            var back = tmpDir; back.Set(-shotDir.X, -shotDir.Y, -shotDir.Z);
            // slightly offset out of the body so the spray does not start inside the entity box
            pos.Set(p.X + back.X * 0.04, p.Y + back.Y * 0.04, p.Z + back.Z * 0.04);
            // particle budget (docs/PERFORMANCE.md B6): a rifle hit (entry + exit) stays <= 60 at Full. Few, big droplets (exact counts, 1.4x size) plus mist.
            Fluid(pos, back, 34f, head ? 15 : 10, 2.2f, 7.5f, (1f + 0.25f * (sprayScale - 1f)) * 1.4f, sc, reduced ? 1 : 3, ref rng, 0.22f * sprayScale, false, true);
            if (!reduced)
            {
                SpawnMist(pos, (float)back.X * 1.3f, (float)back.Y * 1.3f + 0.1f, (float)back.Z * 1.3f, 0.09f, 0.2f * Math.Max(0.8f, sprayScale), 0.34f, 95, 0.07f, N(4, lod), true);
                if (lod >= 0.5f)
                    SpawnFine(pos, (float)back.X * 3.5f, (float)back.Y * 3.5f, (float)back.Z * 3.5f, N(3 * Math.Max(0.7f, sprayScale), lod), 0.07f, Rgb(mat.Fluid, 1.25f, 190), true);
            }
            if (m.Sparks) Debris(p, shotDir, k * sprayScale, ref rng, false);
        }

        /// <summary>Exit: the bigger, forward spray (1.6x droplets) with mist and the wall splats behind the target.</summary>
        public void Exit(Vec3d p, Vec3d shotDir, float sprayScale, ref GoreRng rng, GoreMaterial m, GoreLevel level)
        {
            float k = Begin(m, p, level);
            if (k <= 0f || reduced) return;   // Reduced: no exit sprays
            if (m.Fluid == null) { Debris(p, shotDir, k * sprayScale, ref rng, true); return; }
            float sc = k * Math.Max(0.6f, sprayScale);
            pos.Set(p.X + shotDir.X * 0.05, p.Y + shotDir.Y * 0.05, p.Z + shotDir.Z * 0.05);
            Fluid(pos, shotDir, 28f, 14, 2.5f, 9.5f, (1.15f + 0.2f * (sprayScale - 1f)) * 1.5f, sc, 6, ref rng, 0.3f * sprayScale, true, true);
            SpawnMist(pos, (float)shotDir.X * 2f, (float)shotDir.Y * 2f + 0.1f, (float)shotDir.Z * 2f, 0.1f, 0.26f * Math.Max(0.9f, sprayScale), 0.45f, 105, 0.12f, N(6, lod), true);
            SpawnMist(pos, (float)shotDir.X * 0.9f, (float)shotDir.Y * 0.9f + 0.15f, (float)shotDir.Z * 0.9f, 0.09f, 0.18f, 0.4f, 75, 0.12f, N(3, lod), true);
            if (lod >= 0.5f) SpawnFine(pos, (float)shotDir.X * 4f, (float)shotDir.Y * 4f, (float)shotDir.Z * 4f, N(4, lod), 0.1f, Rgb(mat.Fluid, 1.25f, 190), true);
            // the fast jet: a few thin high-speed streams that carry on to the wall behind the target (splats there)
            if (sprayScale >= 0.9f) Fluid(pos, shotDir, 11f, 5, 9.5f, 15f, 1.2f, sc, 4, ref rng, 0.34f * sprayScale, true, true);
            // a few heavier gobbets (darker, slower): the meat of a through-and-through
            int ng = N(3, sc);
            for (int i = 0; i < ng; i++)
            {
                ConeDir(ref rng, shotDir.X, shotDir.Y, shotDir.Z, 24f, out float gx, out float gy, out float gz);
                float gs = rng.Range(2f, 5f);
                SpawnChunk(pos, gx * gs, gy * gs, gz * gs, Vary(null, ref rng, true, 255), 0.12f, 0.2f);
            }
            if (m.Sparks) Debris(p, shotDir, k * sprayScale, ref rng, true);
        }

        /// <summary>Headshot: a radial burst plus an upward fountain, chunks and a mist cloud (Full level only).</summary>
        public void HeadBurst(Vec3d p, Vec3d shotDir, float sprayScale, ref GoreRng rng, GoreMaterial m, GoreLevel level)
        {
            float k = Begin(m, p, level);
            if (k <= 0f || reduced) return;
            if (m.Fluid == null) { Debris(p, shotDir, k * 1.5f, ref rng, false); return; }
            float sc = k * Math.Max(0.8f, sprayScale);
            // radial (a wide sphere biased along the shot) and upward
            Fluid(p, shotDir, 80f, 36, 2f, 8.5f, 1.25f, sc, 5, ref rng, 0.32f * sprayScale, false);
            tmpDir.Set(0, 1, 0);
            Fluid(p, tmpDir, 38f, 18, 3f, 8.5f, 1.2f, sc, 3, ref rng, 0.3f * sprayScale, false);
            // chunks (skull / meat): darker, bigger cubes
            int nc = N(5, sc);
            for (int i = 0; i < nc; i++)
            {
                ConeDir(ref rng, shotDir.X * 0.6, shotDir.Y * 0.6 + 0.5, shotDir.Z * 0.6, 55f, out float dx, out float dy, out float dz);
                float sp = rng.Range(2.5f, 6.5f);
                SpawnChunk(p, dx * sp, dy * sp, dz * sp, Vary(null, ref rng, true, 255), 0.14f, 0.26f);
            }
            for (int i = 0; i < 4; i++)
            {
                ConeDir(ref rng, shotDir.X, shotDir.Y + 0.4, shotDir.Z, 55f, out float dx, out float dy, out float dz);
                SpawnMist(p, dx * 1.6f, dy * 1.6f, dz * 1.6f, 0.08f, 0.2f, 0.6f, 100, 0.18f, N(11, lod));
            }
            SpawnFine(p, 0f, 1.8f, 0f, N(10, lod), 0.16f, Rgb(mat.Fluid, 1.25f, 190));
        }

        /// <summary>A large-calibre kill: one extra mist cloud around the body.</summary>
        public void KillCloud(Vec3d p, float sprayScale, ref GoreRng rng, GoreMaterial m, GoreLevel level)
        {
            float k = Begin(m, p, level);
            if (k <= 0f || reduced || m.Fluid == null) return;
            int n = N(4, k * sprayScale);
            for (int i = 0; i < n; i++)
            {
                float a = rng.NextFloat() * 6.2831f;
                SpawnMist(p, (float)Math.Cos(a) * 0.9f, rng.Range(0.1f, 0.7f), (float)Math.Sin(a) * 0.9f, 0.07f, 0.16f, 0.6f, 70, 0.28f, N(4, lod));
                SpawnFine(p, (float)Math.Cos(a) * 1.8f, rng.Range(0.2f, 1.4f), (float)Math.Sin(a) * 1.8f, N(8, lod), 0.2f, Rgb(mat.Fluid, 1f, 200));
            }
        }

        /// <summary>A gib / blast burst: radial droplets and chunks flung along the blast impulse, splats around.</summary>
        public void GibBurst(Vec3d p, float ix, float iy, float iz, float sprayScale, ref GoreRng rng, GoreMaterial m, GoreLevel level)
        {
            float k = Begin(m, p, level);
            if (k <= 0f || reduced) return;
            if (m.Fluid == null) { tmpDir.Set(ix, iy + 0.5, iz); Debris(p, tmpDir, k * 2f, ref rng, true); return; }
            float sc = k * Math.Max(1f, sprayScale);
            tmpDir.Set(ix, iy + 0.35, iz);
            Fluid(p, tmpDir, 85f, 26, 2.5f, 9f, 1.3f, sc, 8, ref rng, 0.4f, true);
            int nc = N(10, sc);
            for (int i = 0; i < nc; i++)
            {
                ConeDir(ref rng, ix, iy + 0.6, iz, 80f, out float dx, out float dy, out float dz);
                float sp = rng.Range(2f, 8f);
                SpawnChunk(p, dx * sp, dy * sp, dz * sp, Vary(null, ref rng, (i & 1) == 0, 255), 0.14f, 0.32f);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = rng.NextFloat() * 6.2831f;
                SpawnMist(p, (float)Math.Cos(a) * 1.4f, rng.Range(0.2f, 1.2f), (float)Math.Sin(a) * 1.4f, 0.1f, 0.28f, 0.8f, 100, 0.32f, N(12, lod));
            }
        }

        /// <summary>One burst of a stump fountain (the caller schedules ~8 of these over 1.2 s).</summary>
        public void FountainBurst(Vec3d p, Vec3d outDir, float strength, ref GoreRng rng, GoreMaterial m, GoreLevel level)
        {
            float k = Begin(m, p, level);
            if (k <= 0f || reduced || m.Fluid == null) return;
            tmpDir.Set(outDir.X, outDir.Y + 0.55, outDir.Z);
            Fluid(p, tmpDir, 22f, 6, 2.5f, 6.5f * strength, 1.1f, k, 2, ref rng, 0.25f, true);
            SpawnMist(p, (float)outDir.X * 0.6f, 0.9f, (float)outDir.Z * 0.6f, 0.07f, 0.15f, 0.35f, 85, 0.06f, N(5, lod));
        }

        /// <summary>The public spray request (stumps of W3, gibs landing, melon juice of W4): a cone of droplets with optional splats.</summary>
        public void Generic(Vec3d origin, Vec3d dir, float coneDeg, int count, float speed, float size, bool splats, ref GoreRng rng, GoreMaterial m, GoreLevel level)
        {
            float k = Begin(m, origin, level);
            if (k <= 0f) return;
            if (m.Fluid == null) { Debris(origin, dir, k, ref rng, true); return; }
            float sp = speed <= 0f ? 5f : speed;
            Fluid(origin, dir, coneDeg <= 0f ? 30f : coneDeg, Math.Max(1, count), sp * 0.45f, sp * 1.1f, size <= 0f ? 1f : Math.Max(0.6f, size / 0.05f), k, splats ? 4 : 0, ref rng, 0.25f, true);
        }

        /// <summary>A short flesh / metal hit puff for corpses (small, no splats).</summary>
        public void CorpseHit(Vec3d p, Vec3d shotDir, float sprayScale, ref GoreRng rng, GoreMaterial m, GoreLevel level)
        {
            float k = Begin(m, p, level);
            if (k <= 0f) return;
            if (m.Fluid == null) { Debris(p, shotDir, k * 0.7f, ref rng, false); return; }
            var back = tmpDir; back.Set(-shotDir.X, -shotDir.Y, -shotDir.Z);
            Fluid(p, back, 34f, 4, 1.5f, 4f, 1f, k * Math.Max(0.5f, sprayScale) * 0.7f, 1, ref rng, 0.2f, false);
        }

        // ================================================================== landing prediction -> splat decals

        private bool Solid(int x, int y, int z, out Block block)
        {
            bp.Set(x, y, z);
            block = capi.World.BlockAccessor.GetBlock(bp);
            if (block == null || block.Id == 0) return false;
            Cuboidf[] boxes = block.CollisionBoxes;
            return boxes != null && boxes.Length > 0;
        }

        /// <summary>
        /// Integrates one representative droplet (start p, velocity v blocks/s, gravity <see cref="G"/>) in 0.05 s steps for at most
        /// 1.5 s and sticks a splat decal where it first enters a solid block. At most ~30 block lookups per call.
        /// </summary>
        private void Predict(Vec3d p, float vx, float vy, float vz, float size, ref GoreRng rng, bool ground)
        {
            IGoreDecals decals = GoreClientServices.Decals;
            if (decals == null || mat == null || !mat.Splats || mat.Fluid == null) return;
            const float dt = 0.05f;
            double x = p.X, y = p.Y, z = p.Z;
            float vvy = vy;
            for (int step = 1; step <= 30; step++)
            {
                double nx = x + vx * dt, nz = z + vz * dt;
                double ny = y + vvy * dt - 0.5 * G * dt * dt;
                vvy -= G * dt;
                int cx = (int)Math.Floor(nx), cy = (int)Math.Floor(ny), cz = (int)Math.Floor(nz);
                int px = (int)Math.Floor(x), py = (int)Math.Floor(y), pz = (int)Math.Floor(z);
                if ((cx != px || cy != py || cz != pz) && Solid(cx, cy, cz, out Block b))
                {
                    GoreBlockSurface surf = GoreMaterialTable.Current.Surface(b.BlockMaterial);
                    if (surf != null && !surf.AcceptsSplats) return;
                    // the plane crossed last (largest t) is the face the droplet entered through
                    bool mx = nx > x, my = ny > y, mz = nz > z;
                    double tx = cx != px ? ((mx ? cx : cx + 1) - x) / (nx - x) : -1;
                    double ty = cy != py ? ((my ? cy : cy + 1) - y) / (ny - y) : -1;
                    double tz = cz != pz ? ((mz ? cz : cz + 1) - z) / (nz - z) : -1;
                    BlockFacing face;
                    double t;
                    if (tx >= ty && tx >= tz) { face = mx ? BlockFacing.WEST : BlockFacing.EAST; t = tx; }
                    else if (ty >= tz) { face = my ? BlockFacing.DOWN : BlockFacing.UP; t = ty; }
                    else { face = mz ? BlockFacing.NORTH : BlockFacing.SOUTH; t = tz; }
                    t = GameMath.Clamp(t, 0.0, 1.0);
                    hitPoint.Set(x + (nx - x) * t, y + (ny - y) * t, z + (nz - z) * t);
                    var spec = new BlockDecalSpec
                    {
                        Pos = new BlockPos(cx, cy, cz, 0),
                        Face = face,
                        Point = hitPoint.Clone(),
                        Size = size * rng.Range(0.55f, 1.15f),
                        RotDeg = rng.Range(0f, 360f),
                        Kind = DecalKind.Splat,
                        Set = SplatSet(),
                        Variant = -1,
                        Seed = (int)rng.NextUInt(),
                        Color = reduced ? ColorUtil.ToRgba(190, 150, 150, 150) : ColorUtil.ToRgba(240, 255, 255, 255),
                        Lifetime = reduced ? 15f : 0f,
                        Delay = (step - 1 + (float)t) * dt,
                        Stretch = 1f,
                    };
                    // oblique impact -> elongated splat along the flight direction projected onto the face
                    float cosI = Math.Abs(face.Normali.X * vx + face.Normali.Y * vvy + face.Normali.Z * vz) / Math.Max(0.01f, (float)Math.Sqrt(vx * vx + vvy * vvy + vz * vz));
                    if (cosI < 0.85f)
                    {
                        spec.Stretch = Math.Min(2.4f, 1f / Math.Max(0.42f, cosI));
                        spec.StretchDir = new Vec3f(vx, vvy, vz);
                    }
                    bool added = spec.Size > 0.01f && decals.AddBlockDecal(in spec);
                    if (Debug.Client.AutoShotSystem.Active)   // dev harness only
                        capi.Logger.Notification("[ModernArsenal] gore splat {0} {1} {2} size {3:0.00} delay {4:0.00} added={5}", spec.Set, spec.Pos, face, spec.Size, spec.Delay, added);
                    // on a wall: now and then a run-down streak below the splat (blood runs with gravity)
                    if (!reduced && face.IsHorizontal && size >= 0.25f && rng.NextFloat() < 0.35f)
                    {
                        var run = spec;
                        run.Kind = DecalKind.Smear;
                        run.Set = "smear-" + SetSuffix();
                        run.Size = spec.Size * 0.8f;
                        run.Stretch = 2.6f;
                        run.StretchDir = new Vec3f(0, -1, 0);
                        run.Point = hitPoint.AddCopy(0, -spec.Size * 0.45, 0);
                        run.Delay = spec.Delay + 1.2f;
                        run.GrowSeconds = 5f;
                        decals.AddBlockDecal(in run);
                    }
                    return;
                }
                x = nx; y = ny; z = nz;
            }
        }

        private string SetSuffix()
        {
            string s = mat?.SplatSet;
            if (string.IsNullOrEmpty(s)) return "blood";
            return s.StartsWith("splat-", StringComparison.OrdinalIgnoreCase) ? s.Substring(6) : s;
        }

        private string SplatSet() => "splat-" + SetSuffix();

        /// <summary>The set names of the trail decals for a material ("drip-blood", "pool-blood").</summary>
        public static string SuffixOf(GoreMaterial m)
        {
            string s = m?.SplatSet;
            if (string.IsNullOrEmpty(s)) return "blood";
            return s.StartsWith("splat-", StringComparison.OrdinalIgnoreCase) ? s.Substring(6) : s;
        }

        // ================================================================== drip particle

        /// <summary>A single falling drop from a wound (trails).</summary>
        public void Drip(Vec3d p, GoreMaterial m, ref GoreRng rng, GoreLevel level)
        {
            if (m?.Fluid == null) return;
            mat = m; reduced = level == GoreLevel.Reduced;
            int col = Vary(null, ref rng, false, 255);
            SpawnDrop(p, rng.Range(-0.2f, 0.2f), -0.2f, rng.Range(-0.2f, 0.2f), col, 0.09f, 0.14f, 0.8f, 1.2f, 1, 0.05f, ref rng);
        }
    }
}
