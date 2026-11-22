using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// CLIENT: block-coloured debris + dust for a destroyed crater. Chosen over EntityBlockFalling / a custom entity because particles cost
    /// no entity ticks, no network entity spawns and cannot re-place blocks; each sample is one chunk-sized cube particle tinted from the block's
    /// real texture (GetRandomColor), launched outward and up, tumbling with terrain collision and bounce. Hard-capped per blast.
    /// </summary>
    public sealed class BlastDebrisFx
    {
        public const int MaxParticlesPerBlast = 320;
        private readonly ICoreClientAPI capi;
        private readonly Random rand = new Random();

        public BlastDebrisFx(ICoreClientAPI capi) { this.capi = capi; }

        public void Handle(BlastFxPacket p)
        {
            if (p?.Ids == null || p.Offs == null || p.Kinds == null) return;
            int n = Math.Min(p.Ids.Length, Math.Min(p.Kinds.Length, p.Offs.Length / 3));
            Vec3d center = new Vec3d(p.X, p.Y, p.Z);
            float power = Math.Max(1f, p.Power);
            int budget = MaxParticlesPerBlast;
            var bp = new BlockPos(0);
            for (int i = 0; i < n && budget > 0; i++)
            {
                Block block = capi.World.GetBlock(p.Ids[i]);
                if (block == null || block.Id == 0) continue;
                bp.Set((int)Math.Floor(p.X) + p.Offs[i * 3], (int)Math.Floor(p.Y) + p.Offs[i * 3 + 1], (int)Math.Floor(p.Z) + p.Offs[i * 3 + 2]);
                Vec3d at = new Vec3d(bp.X + 0.5, bp.Y + 0.5, bp.Z + 0.5);
                Vec3d dir = at.SubCopy(center);
                double len = Math.Max(0.5, dir.Length());
                dir.X /= len; dir.Y /= len; dir.Z /= len;
                bool chip = p.Kinds[i] == 1;

                int col = Color(block, bp);
                // chunks: big tumbling cubes thrown outward and up
                int chunks = chip ? 2 : 3 + rand.Next(3);
                float speed = (chip ? 3.5f : 6.5f + 2.2f * power) * (0.7f + (float)rand.NextDouble() * 0.6f);
                for (int k = 0; k < chunks && budget > 0; k++, budget--)
                {
                    float up = chip ? 2.5f : 5f + (float)rand.NextDouble() * (3.5f + 1.5f * power);
                    var props = new SimpleParticleProperties(1, 1, col, at.AddCopy(-0.3, -0.3, -0.3), at.AddCopy(0.3, 0.3, 0.3),
                        new Vec3f((float)dir.X * speed * 0.8f, up, (float)dir.Z * speed * 0.8f),
                        new Vec3f((float)dir.X * speed * 1.2f, up * 1.25f, (float)dir.Z * speed * 1.2f),
                        2.4f + (float)rand.NextDouble() * 1.8f, 1f, chip ? 0.14f : 0.5f, chip ? 0.26f : 0.95f, EnumParticleModel.Cube)
                    {
                        WithTerrainCollision = true,
                        Bounciness = 0.35f,
                        ShouldDieInLiquid = true,
                        SelfPropelled = false,
                        VertexFlags = 0
                    };
                    capi.World.SpawnParticles(props);
                }
                if (chip) continue;
                // dust: soft billowing puff in the block's colour (lightened)
                if (budget > 0 && (i & 1) == 0)
                {
                    int dust = Lighten(col);
                    // v06-feedback: round soft dust clouds instead of quads (the old branch below stays as the fallback)
                    Feedback.SoftSmoke soft = Feedback.SoftSmoke.Current;
                    if (soft != null && soft.Ready)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            float s0 = 0.5f + (float)rand.NextDouble() * 0.4f;
                            soft.Spawn(at.X + (rand.NextDouble() - 0.5) * 0.8, at.Y + (rand.NextDouble() - 0.3) * 0.8, at.Z + (rand.NextDouble() - 0.5) * 0.8,
                                (float)dir.X * 1.6f + (float)(rand.NextDouble() - 0.5) * 1.2f, 0.6f + (float)rand.NextDouble(), (float)dir.Z * 1.6f + (float)(rand.NextDouble() - 0.5) * 1.2f,
                                s0, s0 * 3f + 0.5f, 2.0f + (float)rand.NextDouble() * 1.2f, dust & 0xFFFFFF, 0.45f, 0.15f, 1.0f, 0.9f);
                        }
                        budget -= 4;
                        continue;
                    }
                    // many small faint quads, not a few big ones (big quads read as flat squares)
                    var d = new SimpleParticleProperties(3, 3, dust, at.AddCopy(-0.4, -0.3, -0.4), at.AddCopy(0.4, 0.5, 0.4),
                        new Vec3f((float)dir.X * 1.2f - 0.4f, 0.4f, (float)dir.Z * 1.2f - 0.4f), new Vec3f((float)dir.X * 2.4f + 0.4f, 1.8f, (float)dir.Z * 2.4f + 0.4f),
                        1.6f + (float)rand.NextDouble(), -0.02f, 0.3f, 0.6f, EnumParticleModel.Quad)
                    {
                        OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -100f),
                        SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 0.9f)
                    };
                    capi.World.SpawnParticles(d);
                    budget -= 4;
                }
            }
        }

        private int Color(Block block, BlockPos pos)
        {
            try { return block.GetRandomColor(capi, pos, BlockFacing.UP, rand.Next(64)) | unchecked((int)0xFF000000); }
            catch { return ColorUtil.ToRgba(255, 120, 100, 80); }
        }

        private static int Lighten(int argb)
        {
            int r = (argb >> 16) & 0xFF, g = (argb >> 8) & 0xFF, b = argb & 0xFF;
            r = Math.Min(255, (r * 3 + 255) / 4 - 10); g = Math.Min(255, (g * 3 + 255) / 4 - 10); b = Math.Min(255, (b * 3 + 255) / 4 - 10);
            return ColorUtil.ToRgba(110, Math.Max(r, 0), Math.Max(g, 0), Math.Max(b, 0));
        }
    }
}
