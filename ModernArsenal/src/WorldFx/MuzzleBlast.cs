using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Feedback;

namespace ModernArsenal.WorldFx
{
    /// <summary>
    /// v052-world, CLIENT: the muzzle blast on the ground. When the muzzle is within <see cref="WorldFxRules.BlastReach"/> of a surface (firing
    /// crouched, from a ledge, over snow or water) the blast kicks up the material of the block under or in front of it: dust on soil, sand and
    /// gravel, a snow puff on snow, grass and leaf bits on grass and leaves, a ring of spray on water. Scaled by the gun's power
    /// (<see cref="WorldFxRules.BlastPower"/>), a suppressor takes it down to a third. The RPG-7 also throws a backblast cloud from the ground
    /// behind the shooter. Runs from the shot packet on every client (the shooter's prediction and <c>ShotFxPacket</c> for the others), so
    /// everybody sees it. Setting MuzzleBlastDust. Main thread only; at most one blast per 50 ms.
    /// </summary>
    public sealed class MuzzleBlast
    {
        private enum Kind { None, Dust, Snow, Grass, Water, Rock }

        private readonly ICoreClientAPI capi;
        private readonly Random rand = new Random();
        private readonly BlockPos pos = new BlockPos(0);
        private readonly SimpleParticleProperties droplet, quadDust;
        private long lastMs = -1000;

        public MuzzleBlast(ICoreClientAPI capi)
        {
            this.capi = capi;
            droplet = new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(230, 205, 225, 240), new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.7f, 1f, 0.04f, 0.08f, EnumParticleModel.Cube)
            { ShouldDieInLiquid = true, WithTerrainCollision = false };
            quadDust = new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(150, 150, 140, 125), new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 1.0f, -0.02f, 0.2f, 0.4f, EnumParticleModel.Quad)
            { OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -150f), SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 0.8f) };
        }

        /// <summary>A shot: the muzzle blast, from the surface under or in front of the muzzle. Returns the kind name or null (for the log / tests).</summary>
        public string OnShot(Vec3d muzzle, Vec3d dir, float power)
        {
            if (!ArsenalClientConfig.Current.MuzzleBlastDust || power <= 0.02f || muzzle == null || dir == null) return null;
            long now = capi.ElapsedMilliseconds;
            if (now - lastMs < 50) return null;

            // two short probes: straight down, and along the barrel (a ledge, a wall, a bank in front of the muzzle)
            Kind kind = Kind.None; double dist = double.MaxValue, hx = 0, hy = 0, hz = 0, nx = 0, ny = 1, nz = 0;
            Block hb = null; int bx = 0, by = 0, bz = 0;
            Probe(muzzle, 0, -1, 0, WorldFxRules.BlastReach, ref kind, ref dist, ref hx, ref hy, ref hz, ref hb, ref bx, ref by, ref bz, ref nx, ref ny, ref nz);
            Probe(muzzle, dir.X, dir.Y, dir.Z, WorldFxRules.BlastReach, ref kind, ref dist, ref hx, ref hy, ref hz, ref hb, ref bx, ref by, ref bz, ref nx, ref ny, ref nz);
            if (kind == Kind.None) return null;

            float prox = WorldFxRules.Proximity((float)dist);
            int n = WorldFxRules.BlastCount(power, prox);
            if (n <= 0) return null;
            lastMs = now;
            Spawn(kind, hx, hy, hz, nx, ny, nz, hb, bx, by, bz, n, power, 1f, 0.0, 0.0);
            if (ShotFeedback.Trace) capi.Logger.Notification("[ModernArsenal] muzzle blast: {0} {1} at {2:0.00} m, power {3:0.00}, {4} particles", kind, hb?.Code, dist, power, n);
            return kind.ToString();
        }

        /// <summary>The RPG backblast: material thrown up from the ground behind the shooter (<paramref name="eye"/> = the launch point, <paramref name="dir"/> = the launch direction).</summary>
        public string Backblast(Vec3d eye, Vec3d dir)
        {
            if (!ArsenalClientConfig.Current.MuzzleBlastDust || eye == null || dir == null) return null;
            double hl = Math.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
            double bxd = hl > 1e-4 ? -dir.X / hl : 0, bzd = hl > 1e-4 ? -dir.Z / hl : 0;   // horizontally backwards
            var from = new Vec3d(eye.X + bxd * 1.2, eye.Y, eye.Z + bzd * 1.2);
            Kind kind = Kind.None; double dist = double.MaxValue, hx = 0, hy = 0, hz = 0, nx = 0, ny = 1, nz = 0;
            Block hb = null; int bx = 0, by = 0, bz = 0;
            Probe(from, 0, -1, 0, WorldFxRules.BackblastGround, ref kind, ref dist, ref hx, ref hy, ref hz, ref hb, ref bx, ref by, ref bz, ref nx, ref ny, ref nz);
            if (kind == Kind.None) return null;
            lastMs = capi.ElapsedMilliseconds;
            Spawn(kind, hx, hy, hz, nx, ny, nz, hb, bx, by, bz, 22, 1f, 1.9f, bxd, bzd);
            if (ShotFeedback.Trace) capi.Logger.Notification("[ModernArsenal] backblast on the ground: {0} {1} {2:0.00} m below the launch point behind the shooter", kind, hb?.Code, dist);
            return kind.ToString();
        }

        // ------------------------------------------------------------------ probing

        /// <summary>Marches a short ray in 0.1 block steps; the first water surface or solid block closer than the best so far replaces it.</summary>
        private void Probe(Vec3d o, double dx, double dy, double dz, float reach, ref Kind kind, ref double best, ref double hx, ref double hy, ref double hz,
            ref Block hb, ref int hbx, ref int hby, ref int hbz, ref double nx, ref double ny, ref double nz)
        {
            IBlockAccessor ba = capi.World.BlockAccessor;
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-6) return;
            dx /= len; dy /= len; dz /= len;
            for (double t = 0.05; t <= reach && t < best; t += 0.1)
            {
                double x = o.X + dx * t, y = o.Y + dy * t, z = o.Z + dz * t;
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
                pos.Set(ix, iy, iz);
                Block fl = ba.GetBlock(pos, BlockLayersAccess.Fluid);
                if (fl != null && fl.Id != 0 && fl.IsLiquid())
                {
                    double top = iy + Math.Max(0.4, Math.Min(1.0, fl.LiquidLevel / 8.0));
                    if (y <= top)
                    {
                        kind = Kind.Water; best = t; hx = x; hy = top; hz = z; hb = fl; hbx = ix; hby = iy; hbz = iz; nx = 0; ny = 1; nz = 0;
                        return;
                    }
                }
                Block b = ba.GetBlock(pos);
                if (b == null || b.Id == 0 || b.CollisionBoxes == null || b.CollisionBoxes.Length == 0) continue;
                // it hit a solid block; the surface normal is the direction back along the ray, snapped to the dominant axis
                kind = KindOf(b); best = t; hx = x; hy = y; hz = z; hb = b; hbx = ix; hby = iy; hbz = iz;
                double ax = Math.Abs(dx), ay = Math.Abs(dy), az = Math.Abs(dz);
                nx = ny = nz = 0;
                if (ay >= ax && ay >= az) ny = -Math.Sign(dy); else if (ax >= az) nx = -Math.Sign(dx); else nz = -Math.Sign(dz);
                return;
            }
        }

        private static Kind KindOf(Block b)
        {
            string code = b.Code?.Path ?? "";
            switch (b.BlockMaterial)
            {
                case EnumBlockMaterial.Snow: case EnumBlockMaterial.Ice: return b.BlockMaterial == EnumBlockMaterial.Snow ? Kind.Snow : Kind.Rock;
                case EnumBlockMaterial.Leaves: case EnumBlockMaterial.Plant: return Kind.Grass;
                case EnumBlockMaterial.Soil:
                    return code.IndexOf("grass", StringComparison.Ordinal) >= 0 ? Kind.Grass : Kind.Dust;
                case EnumBlockMaterial.Sand: case EnumBlockMaterial.Gravel: return Kind.Dust;
                default: return code.IndexOf("snow", StringComparison.Ordinal) >= 0 ? Kind.Snow : Kind.Rock;
            }
        }

        // ------------------------------------------------------------------ spawning

        private static int Rgb(int argb) => argb & 0xFFFFFF;

        private static int Lerp(int rgb, int to, float t)
        {
            int r = (int)(((rgb >> 16) & 255) * (1 - t) + ((to >> 16) & 255) * t), g = (int)(((rgb >> 8) & 255) * (1 - t) + ((to >> 8) & 255) * t), b = (int)((rgb & 255) * (1 - t) + (to & 255) * t);
            return (r << 16) | (g << 8) | b;
        }

        private int ColorOf(Block b, int x, int y, int z)
        {
            try { pos.Set(x, y, z); return Rgb(b.GetRandomColor(capi, pos, BlockFacing.UP)); }
            catch (Exception) { return 0x8C8070; }
        }

        /// <param name="size">1 = a muzzle blast, about 1.9 for the backblast cloud.</param>
        /// <param name="backX">Backblast: the horizontal direction the cloud is thrown (0 for a muzzle blast, which spreads in a ring).</param>
        private void Spawn(Kind kind, double hx, double hy, double hz, double nx, double ny, double nz, Block b, int bx, int by, int bz, int n, float power, float size, double backX, double backZ)
        {
            SoftSmoke soft = SoftSmoke.Current;
            bool softOk = soft != null && soft.Ready;
            float speed = (0.7f + 2.3f * power) * (size > 1f ? 1.6f : 1f);
            // tangent frame of the surface: a floor spreads in a ring, a wall sprays away from itself and sideways
            double t1x, t1y, t1z, t2x, t2y, t2z;
            if (Math.Abs(ny) > 0.5) { t1x = 1; t1y = 0; t1z = 0; t2x = 0; t2y = 0; t2z = 1; }
            else { t1x = 0; t1y = 1; t1z = 0; t2x = nz != 0 ? 1 : 0; t2y = 0; t2z = nz != 0 ? 0 : 1; }
            double ox = hx + nx * 0.06, oy = hy + ny * 0.06, oz = hz + nz * 0.06;

            if (kind == Kind.Water)
            {
                int ring = Math.Max(6, Math.Min(18, n + 4));
                for (int i = 0; i < ring; i++)
                {
                    double a = (i + rand.NextDouble() * 0.6) * Math.PI * 2 / ring;
                    double sp = speed * (0.55 + rand.NextDouble() * 0.5);
                    droplet.MinPos.Set(ox + Math.Cos(a) * 0.15 * size, oy, oz + Math.Sin(a) * 0.15 * size);
                    droplet.AddPos.Set(0, 0, 0);
                    droplet.MinVelocity.Set((float)(Math.Cos(a) * sp + backX * speed * 0.5), (float)(0.9 + rand.NextDouble() * 1.4 * (0.5 + power)), (float)(Math.Sin(a) * sp + backZ * speed * 0.5));
                    droplet.AddVelocity.Set(0, 0, 0);
                    droplet.MinSize = 0.04f * size; droplet.MaxSize = 0.085f * size;
                    droplet.LifeLength = 0.6f + (float)rand.NextDouble() * 0.4f;
                    capi.World.SpawnParticles(droplet);
                }
                SpawnPuffs(softOk, soft, Math.Max(2, n / 3), ox, oy + 0.05, oz, nx, ny, nz, t1x, t1y, t1z, t2x, t2y, t2z, speed * 0.45f, 0xE6EEF4, 0.34f, 0.12f * size, 0.8f);
                return;
            }

            int rgb;
            float alpha, s0, life;
            int puffs = Math.Max(2, n / 2);
            switch (kind)
            {
                case Kind.Snow: rgb = 0xF2F6FA; alpha = 0.6f; s0 = 0.16f; life = 1.4f; puffs = (int)(puffs * 1.4f) + 1; break;
                case Kind.Grass: rgb = Lerp(ColorOf(b, bx, by, bz), 0x8FA070, 0.3f); alpha = 0.3f; s0 = 0.12f; life = 0.8f; puffs = Math.Max(1, puffs / 2); break;
                case Kind.Rock: rgb = Lerp(ColorOf(b, bx, by, bz), 0xB8B4AE, 0.5f); alpha = 0.32f; s0 = 0.12f; life = 0.9f; puffs = Math.Max(1, puffs / 2); break;
                default: rgb = Lerp(ColorOf(b, bx, by, bz), 0xB0A590, 0.25f); alpha = 0.5f; s0 = 0.15f; life = 1.2f; break;   // soil, sand, gravel
            }
            SpawnPuffs(softOk, soft, puffs, ox, oy, oz, nx, ny, nz, t1x, t1y, t1z, t2x, t2y, t2z, speed, rgb, alpha, s0 * size, life * (size > 1f ? 1.7f : 1f), backX, backZ);

            // bits: tinted by the block (SpawnCubeParticles samples its texture): clods and grit, grass and leaf bits, snow flakes
            if (kind != Kind.Snow || n > 4)
            {
                int bits = Math.Max(2, (int)Math.Round(n * (kind == Kind.Grass ? 0.9 : kind == Kind.Rock ? 0.3 : 0.55)));
                try
                {
                    pos.Set(bx, by, bz);
                    capi.World.SpawnCubeParticles(pos, new Vec3d(ox, oy, oz), 0.14f * size, bits, 0.35f + 0.15f * power, null,
                        new Vec3f((float)(nx * 1.6 + backX * speed * 0.6), (float)(ny * 1.6 + 0.4), (float)(nz * 1.6 + backZ * speed * 0.6)));
                }
                catch (Exception) { }
            }
        }

        private void SpawnPuffs(bool softOk, SoftSmoke soft, int count, double ox, double oy, double oz, double nx, double ny, double nz,
            double t1x, double t1y, double t1z, double t2x, double t2y, double t2z, float speed, int rgb, float alpha, float s0, float life, double backX = 0, double backZ = 0)
        {
            for (int i = 0; i < count; i++)
            {
                double a = (i + rand.NextDouble() * 0.7) * Math.PI * 2 / count;
                double ca = Math.Cos(a), sa = Math.Sin(a);
                float sp = speed * (0.4f + (float)rand.NextDouble() * 0.6f);
                float vx = (float)((t1x * ca + t2x * sa) * sp + nx * speed * 0.35 + backX * speed * 0.9);
                float vy = (float)((t1y * ca + t2y * sa) * sp + ny * speed * 0.45 + 0.2);
                float vz = (float)((t1z * ca + t2z * sa) * sp + nz * speed * 0.35 + backZ * speed * 0.9);
                float sz = s0 * (0.8f + (float)rand.NextDouble() * 0.5f);
                if (softOk)
                    soft.Spawn(ox, oy, oz, vx, vy, vz, sz, sz * 3.6f + 0.2f, life * (0.8f + (float)rand.NextDouble() * 0.5f), rgb, alpha, 0.05f, 2.2f, 0.7f, 1.0f);
                else
                {
                    quadDust.MinPos.Set(ox, oy, oz);
                    quadDust.AddPos.Set(0.05, 0.02, 0.05);
                    quadDust.MinVelocity.Set(vx, vy, vz);
                    quadDust.AddVelocity.Set(0.2f, 0.2f, 0.2f);
                    quadDust.Color = ColorUtil.ToRgba((int)(alpha * 255), (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
                    quadDust.MinSize = sz; quadDust.MaxSize = sz * 1.5f;
                    capi.World.SpawnParticles(quadDust);
                }
            }
        }
    }
}
