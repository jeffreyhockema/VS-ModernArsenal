using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Targets
{
    /// <summary>Client particles / sprays of the targets (cosmetic, seeded by the packet). All entry points are called from guarded handlers.</summary>
    internal static class TargetFx
    {
        /// <summary>Bright sparks thrown back off a steel plate (full-bright quads).</summary>
        public static void Sparks(ICoreClientAPI capi, double x, double y, double z, float bx, float by, float bz, int count, ref GoreRng rng)
        {
            if (count <= 0) return;
            var p = new SimpleParticleProperties(count, count, ColorUtil.ToRgba(255, 255, 170, 50), new Vec3d(x, y, z), new Vec3d(x, y, z),
                new Vec3f(bx * 2.5f - 2.5f, by * 2.5f - 1.0f, bz * 2.5f - 2.5f), new Vec3f(bx * 2.5f + 2.5f, by * 2.5f + 3.0f, bz * 2.5f + 2.5f),
                0.35f, 0.7f, 0.03f, 0.07f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -255f),
                WithTerrainCollision = false,
                ShouldDieInLiquid = true,
            };
            capi.World.SpawnParticles(p);
        }

        /// <summary>A few droplets from a non-lethal hit (gel: pale amber, melon: red juice).</summary>
        public static void Droplets(ICoreClientAPI capi, double x, double y, double z, float bx, float by, float bz, bool gel, int count, ref GoreRng rng)
        {
            int color = gel ? ColorUtil.ToRgba(190, 240, 190, 90) : ColorUtil.ToRgba(255, 200, 40, 55);
            var p = new SimpleParticleProperties(count, count, color, new Vec3d(x, y, z), new Vec3d(x, y, z),
                new Vec3f(bx * 1.5f - 0.8f, by * 1.5f, bz * 1.5f - 0.8f), new Vec3f(bx * 1.5f + 0.8f, by * 1.5f + 1.2f, bz * 1.5f + 0.8f),
                0.5f, 1f, 0.03f, 0.07f, EnumParticleModel.Cube)
            { WithTerrainCollision = true, Bounciness = 0f, ShouldDieInLiquid = true };
            capi.World.SpawnParticles(p);
        }

        /// <summary>The burst: chunks, a juice / gel spray with splats (W1), mist and the sound. Needs no block entity (the block is already gone).</summary>
        public static void Burst(ICoreClientAPI capi, TargetFxPacket p)
        {
            bool gel = p.Kind == TargetKind.GelBurst;
            double cx = p.X + 0.5, cy = p.Y + p.Dim * 32768.0 + (gel ? 0.45 : 0.3), cz = p.Z + 0.5;   // v06r-client GORE-8: particles use InternalY
            var rng = new GoreRng(p.Seed);
            float size = GameMath.Clamp(p.Impulse, 0.6f, 3f);
            int level = (int)GoreSettings.EffectiveLevel;

            // chunks
            if (gel)
            {
                Chunks(capi, cx, cy, cz, ColorUtil.ToRgba(210, 238, 168, 58), (int)(48 * size), 0.1f, 0.26f, size);
                Chunks(capi, cx, cy, cz, ColorUtil.ToRgba(170, 255, 226, 140), (int)(24 * size), 0.06f, 0.14f, size);
            }
            else
            {
                Chunks(capi, cx, cy, cz, ColorUtil.ToRgba(255, 205, 45, 60), (int)(44 * size), 0.1f, 0.26f, size);   // red flesh
                Chunks(capi, cx, cy, cz, ColorUtil.ToRgba(255, 70, 130, 55), (int)(20 * size), 0.1f, 0.22f, size);     // green rind
                Chunks(capi, cx, cy, cz, ColorUtil.ToRgba(255, 236, 240, 205), (int)(12 * size), 0.07f, 0.14f, size);    // pith
            }
            // mist
            var mist = new SimpleParticleProperties(8, 14, gel ? ColorUtil.ToRgba(120, 240, 190, 90) : ColorUtil.ToRgba(130, 220, 60, 70),
                new Vec3d(cx - 0.15, cy - 0.1, cz - 0.15), new Vec3d(cx + 0.15, cy + 0.2, cz + 0.15), new Vec3f(-0.8f * size, 0.2f, -0.8f * size), new Vec3f(0.8f * size, 1.0f, 0.8f * size),
                0.5f, 0.05f, 0.35f, 0.9f, EnumParticleModel.Quad)
            { OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, -120f) };
            capi.World.SpawnParticles(mist);

            // spray + splats through the W1 pipeline (absent: the chunks above still show)
            IGoreFxClient fx = GoreClientServices.Fx;
            if (fx != null && level >= (int)GoreLevel.Reduced)
            {
                var dir = new Vec3d(p.DirX, p.DirY + 0.4, p.DirZ);
                double l = Math.Max(0.001, Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y + dir.Z * dir.Z));
                dir.X /= l; dir.Y /= l; dir.Z /= l;
                fx.Spray(new SprayRequest
                {
                    Origin = new Vec3d(cx, cy, cz), Dir = dir, ConeDeg = 75f, Material = gel ? "gel" : "juice", Color = 0,
                    Count = (int)(30 * size), Speed = 4.5f + 1.5f * size, Size = 0.07f, Splats = true, Seed = GoreRng.Mix(p.Seed, 7),
                });
            }
            TargetUtil.PlayAt(capi, gel ? GoreIds.SndGelBurst : GoreIds.SndMelonBurst, cx, cy, cz, 1f, 48f);
        }

        private static void Chunks(ICoreClientAPI capi, double x, double y, double z, int color, int count, float minSize, float maxSize, float power)
        {
            if (count <= 0) return;
            float v = 3.2f * (0.7f + 0.4f * power);
            var p = new SimpleParticleProperties(count, count, color, new Vec3d(x - 0.12, y - 0.1, z - 0.12), new Vec3d(x + 0.12, y + 0.15, z + 0.12),
                new Vec3f(-v, 1.2f, -v), new Vec3f(v, v * 1.4f, v), 1.1f, 0.8f, minSize, maxSize, EnumParticleModel.Cube)
            { WithTerrainCollision = true, Bounciness = 0.15f, ShouldDieInLiquid = true };
            capi.World.SpawnParticles(p);
        }
    }
}
