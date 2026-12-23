using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using ModernArsenal.Gore.Shared;

namespace ModernArsenal.Gore.Decals
{
    /// <summary>
    /// Bullet impacts on blocks (hole decal + particles by block material: stone chips and dust, wood splinters, dirt puffs and
    /// clods, metal sparks, glass shards, snow, leaves) and explosion scorch marks. Replaces FirearmEffects.BlockImpact while the
    /// gore decals are loaded. The particle property objects are reused (SpawnParticles copies them at spawn time).
    /// </summary>
    public sealed class ImpactFx
    {
        private readonly ICoreClientAPI capi;
        private readonly GoreDecals decals;
        private readonly Random rand = new Random();
        private readonly SimpleParticleProperties debris, fine, puff, spark, shard, stick;
        private readonly BlockPos tmp = new BlockPos(0);

        public ImpactFx(ICoreClientAPI capi, GoreDecals decals)
        {
            this.capi = capi;
            this.decals = decals;
            debris = new SimpleParticleProperties(1, 1, -1, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 1.2f, 1f, 0.2f, 0.35f, EnumParticleModel.Cube)
            { WithTerrainCollision = true, Bounciness = 0.3f, ShouldDieInLiquid = true };
            fine = new SimpleParticleProperties(1, 1, -1, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.45f, 1f, 0.08f, 0.14f, EnumParticleModel.Cube)
            { WithTerrainCollision = true, Bounciness = 0.2f };
            // dust: fine translucent cubes (VS quad particles are untextured squares, which read as boxes, not dust)
            puff = new SimpleParticleProperties(1, 1, -1, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.9f, 0.12f, 0.05f, 0.1f, EnumParticleModel.Cube)
            {
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -160f),
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 0.05f),
                WindAffected = true,
                WindAffectednes = 0.3f,
                WithTerrainCollision = true,
            };
            spark = new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(255, 255, 214, 120), new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.28f, 0.8f, 0.07f, 0.14f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                LightEmission = ColorUtil.ToRgba(255, 255, 190, 90),
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.25f),
                WithTerrainCollision = true,
                Bounciness = 0.45f,
            };
            shard = new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(200, 215, 232, 240), new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 1.3f, 1f, 0.07f, 0.14f, EnumParticleModel.Cube)
            { VertexFlags = 70, WithTerrainCollision = true, Bounciness = 0.35f };
            stick = new SimpleParticleProperties(1, 1, -1, new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 1.4f, 0.9f, 0.11f, 0.11f, EnumParticleModel.Cube)
            { WithTerrainCollision = true, Bounciness = 0.15f };
        }

        // ------------------------------------------------------------------ bullet impacts

        public static float CaliberParticleMult(CaliberClass c)
        {
            switch (c)
            {
                case CaliberClass.Pistol: return 0.7f;
                case CaliberClass.Magnum: return 1.0f;
                case CaliberClass.Intermediate: return 0.9f;
                case CaliberClass.FullPower: return 1.2f;
                case CaliberClass.AntiMateriel: return 2.2f;
                case CaliberClass.Buckshot: return 0.4f;
                case CaliberClass.Slug: return 1.3f;
                case CaliberClass.Explosive: return 1.6f;
                default: return 0.9f;
            }
        }

        /// <summary>Hole diameter in blocks (before the material's holeScale).</summary>
        public static float HoleSize(CaliberClass c)
        {
            switch (c)
            {
                case CaliberClass.Pistol: return 0.20f;
                case CaliberClass.Magnum: return 0.26f;
                case CaliberClass.Intermediate: return 0.22f;
                case CaliberClass.FullPower: return 0.26f;
                case CaliberClass.AntiMateriel: return 0.42f;
                case CaliberClass.Buckshot: return 0.15f;
                case CaliberClass.Slug: return 0.32f;
                case CaliberClass.Explosive: return 0.5f;
                default: return 0.22f;
            }
        }

        /// <summary>Built-in fallback when materials.json has no row for this block material.</summary>
        private static string DefaultParticles(EnumBlockMaterial m, out string hole, out float holeScale)
        {
            holeScale = 1f;
            switch (m)
            {
                case EnumBlockMaterial.Stone: case EnumBlockMaterial.Ore: case EnumBlockMaterial.Brick: case EnumBlockMaterial.Ceramic: case EnumBlockMaterial.Mantle:
                    hole = "hole-stone"; return "chips";
                case EnumBlockMaterial.Wood: hole = "hole-wood"; return "splinters";
                case EnumBlockMaterial.Soil: case EnumBlockMaterial.Gravel: hole = "hole-dirt"; holeScale = 0.8f; return "dirt";
                case EnumBlockMaterial.Sand: hole = "hole-dirt"; holeScale = 0.6f; return "dirt";
                case EnumBlockMaterial.Snow: hole = "hole-snow"; holeScale = 0.7f; return "snow";
                case EnumBlockMaterial.Ice: hole = "hole-ice"; return "glass";
                case EnumBlockMaterial.Metal: hole = "hole-metal"; return "sparks";
                case EnumBlockMaterial.Glass: hole = "hole-glass"; return "glass";
                case EnumBlockMaterial.Cloth: hole = "hole-cloth"; return "dust";
                case EnumBlockMaterial.Leaves: case EnumBlockMaterial.Plant: hole = null; return "leaves";
                case EnumBlockMaterial.Water: case EnumBlockMaterial.Lava: hole = null; return "splash";
                default: hole = "hole-stone"; return "dust";
            }
        }

        /// <summary>v06-feedback: the particle style ("chips", "dirt", "splash"...) of a block material, with the materials.json override (for the far impact puffs).</summary>
        public static string StyleOf(EnumBlockMaterial mat)
        {
            string parts = DefaultParticles(mat, out _, out _);
            GoreBlockSurface surf = GoreMaterialTable.Current.Surface(mat);
            return surf?.Particles ?? parts;
        }

        public void BulletImpact(Vec3d hit, Vec3d dir, BlockPos pos, BlockFacing face, CaliberClass cal)
        {
            if (hit == null || dir == null || pos == null || face == null) return;
            Block block = capi.World.BlockAccessor.GetBlock(pos);
            if (block == null || block.Id == 0) return;
            // review-2026-12: target blocks steer their own marks (blocktypes/target/*.json): goreNoDecals = the block draws
            // its own hits (steel plate: swings and topples, a static hole would float), goreHole = the hole set to use
            JsonObject attrs = block.Attributes;
            if (attrs != null && attrs["goreNoDecals"].AsBool(false)) return;
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            double dist = cam == null ? 0 : cam.DistanceTo(hit);
            if (dist > GoreSettings.HoleDistance(GoreDecals.ViewDistance(capi))) return;   // v052-world: was a fixed 160 for hole AND debris; now only the debris keeps that cap (below)

            EnumBlockMaterial mat = block.BlockMaterial;
            GoreBlockSurface surf = GoreMaterialTable.Current.Surface(mat);
            string parts = DefaultParticles(mat, out string hole, out float holeScale);
            if (surf != null) { parts = surf.Particles ?? parts; hole = surf.Hole; holeScale = surf.HoleScale > 0 ? surf.HoleScale : 1f; }
            string attrHole = attrs?["goreHole"].AsString(null);
            if (!string.IsNullOrEmpty(attrHole)) { hole = attrHole; holeScale = 1f; }

            // hole decal (stretched into a skid at grazing angles)
            if (hole != null && GoreSettings.BulletHoles)
            {
                double dn = Math.Abs(dir.X * face.Normali.X + dir.Y * face.Normali.Y + dir.Z * face.Normali.Z);
                float graze = (float)GameMath.Clamp((0.5 - dn) / 0.4, 0, 1);
                var spec = new BlockDecalSpec
                {
                    Pos = pos,
                    Face = face,
                    Point = hit,
                    Size = HoleSize(cal) * holeScale * (0.85f + (float)rand.NextDouble() * 0.3f),
                    RotDeg = (float)rand.NextDouble() * 360f,
                    Kind = DecalKind.BulletHole,
                    Set = hole,
                    Variant = -1,
                    Seed = rand.Next(),
                    Stretch = 1f + graze * 0.9f,
                    StretchDir = new Vec3f((float)dir.X, (float)dir.Y, (float)dir.Z),
                };
                decals.AddBlockDecal(spec);
            }

            if (dist > 160) return;   // v052-world: the debris (and its LOD) stays within 160 m; the hole above reaches the loaded terrain

            // particles (LOD: fewer far away)
            float lodMult = dist < 16 ? 1f : dist < 48 ? 0.55f : 0.3f;
            float q = CaliberParticleMult(cal) * lodMult;
            double nx = face.Normali.X, ny = face.Normali.Y, nz = face.Normali.Z;
            // reflected direction, then a spray direction between the normal and the reflection
            double dd = dir.X * nx + dir.Y * ny + dir.Z * nz;
            double rx = dir.X - 2 * dd * nx, ry = dir.Y - 2 * dd * ny, rz = dir.Z - 2 * dd * nz;
            double sx = nx * 0.6 + rx * 0.4, sy = ny * 0.6 + ry * 0.4, sz = nz * 0.6 + rz * 0.4;
            double sl = Math.Sqrt(sx * sx + sy * sy + sz * sz);
            if (sl < 1e-6) { sx = nx; sy = ny; sz = nz; } else { sx /= sl; sy /= sl; sz /= sl; }
            // spawn point just in front of the face
            double hx = hit.X + nx * 0.04, hy = hit.Y + ny * 0.04, hz = hit.Z + nz * 0.04;
            int col = BlockColor(block, pos, face);

            switch (parts)
            {
                case "chips":
                    Debris(hx, hy, hz, sx, sy, sz, 2.5f, 5f, 1.6f, Count(7, q), col, 0.18f, 0.32f);
                    Debris(hx, hy, hz, sx, sy, sz, 2.5f, 5f, 1.6f, Count(4, q), BlockColor(block, pos, face), 0.15f, 0.28f);
                    Fine(hx, hy, hz, sx, sy, sz, 6f, 10f, 1.2f, Count(6, q), Shade(col, 1.15f));
                    Puff(hx, hy, hz, nx, ny, nz, Count(4, q), Mix(col, 0xB8B4AE, 0.45f), 140, 0.4f, 0.8f, 1.4f);
                    break;
                case "splinters":
                    Splinters(hx, hy, hz, sx, sy, sz, Count(6, q), block, pos, face);
                    Debris(hx, hy, hz, sx, sy, sz, 2f, 4.5f, 1.4f, Count(5, q), Shade(col, 1.1f), 0.12f, 0.22f);
                    Puff(hx, hy, hz, nx, ny, nz, Count(3, q), Mix(col, 0xC8B89A, 0.5f), 110, 0.3f, 0.6f, 1.0f);
                    break;
                case "dirt":
                    Debris(hx, hy, hz, sx * 0.6 + 0, sy * 0.6 + 0.6, sz * 0.6, 2f, 4f, 1.4f, Count(9, q), col, 0.2f, 0.38f);
                    Puff(hx, hy, hz, nx * 0.5, ny * 0.5 + 0.5, nz * 0.5, Count(6, q), Shade(col, 0.95f), 170, 0.5f, 1.0f, 1.8f);
                    break;
                case "sparks":
                    // (no flash quad: VS quad particles are flat squares; the glowing sparks carry the hit)
                    Sparks(hx, hy, hz, rx * 0.7 + nx * 0.3, ry * 0.7 + ny * 0.3, rz * 0.7 + nz * 0.3, Count(14, q));
                    Fine(hx, hy, hz, sx, sy, sz, 3f, 6f, 1f, Count(3, q), Shade(col, 0.8f));
                    Puff(hx, hy, hz, nx, ny, nz, Count(2, q), ColorUtil.ToRgba(255, 70, 68, 66), 90, 0.25f, 0.5f, 0.8f);
                    break;
                case "glass":
                    Shards(hx, hy, hz, sx, sy, sz, Count(12, q), mat == EnumBlockMaterial.Ice);
                    Puff(hx, hy, hz, nx, ny, nz, Count(2, q), ColorUtil.ToRgba(255, 225, 235, 240), 70, 0.25f, 0.5f, 0.8f);
                    break;
                case "snow":
                    Debris(hx, hy, hz, sx * 0.5, sy * 0.5 + 0.5, sz * 0.5, 1.5f, 3.5f, 1.4f, Count(8, q), ColorUtil.ToRgba(255, 240, 245, 250), 0.15f, 0.3f);
                    Puff(hx, hy, hz, nx * 0.5, ny * 0.5 + 0.5, nz * 0.5, Count(6, q), ColorUtil.ToRgba(255, 245, 248, 252), 190, 0.5f, 1.0f, 1.6f);
                    break;
                case "leaves":
                    Leaves(hx, hy, hz, sx, sy, sz, Count(8, q), col);
                    break;
                case "splash":
                    Debris(hx, hy, hz, nx * 0.3, 1, nz * 0.3, 2f, 4f, 1.2f, Count(10, q), Mix(col, 0xE6F0FA, 0.4f), 0.1f, 0.18f);
                    break;
                default: // dust
                    Debris(hx, hy, hz, sx, sy, sz, 1.8f, 3.5f, 1.4f, Count(5, q), col, 0.14f, 0.26f);
                    Puff(hx, hy, hz, nx, ny, nz, Count(4, q), Mix(col, 0xBEBAB2, 0.4f), 150, 0.4f, 0.8f, 1.3f);
                    break;
            }
        }

        private int Count(int n, float q) => Math.Max(1, (int)Math.Round(n * q * (0.8 + rand.NextDouble() * 0.4)));

        private int BlockColor(Block b, BlockPos pos, BlockFacing face)
        {
            int c;
            try { c = b.GetRandomColor(capi, pos, face); } catch (Exception) { c = ColorUtil.ToRgba(255, 128, 124, 120); }
            return (c & 0x00FFFFFF) | unchecked((int)0xFF000000);
        }

        private static int Shade(int c, float f)
        {
            int a = (c >> 24) & 255;
            int r = GameMath.Clamp((int)(((c >> 16) & 255) * f), 0, 255);
            int g = GameMath.Clamp((int)(((c >> 8) & 255) * f), 0, 255);
            int b = GameMath.Clamp((int)((c & 255) * f), 0, 255);
            return (a << 24) | (r << 16) | (g << 8) | b;
        }

        /// <summary>Mixes towards a 0xRRGGBB grey/tint (channel-order agnostic enough for greys).</summary>
        private static int Mix(int c, int rgb, float t)
        {
            int r = (int)(((c >> 16) & 255) * (1 - t) + ((rgb >> 16) & 255) * t);
            int g = (int)(((c >> 8) & 255) * (1 - t) + ((rgb >> 8) & 255) * t);
            int b = (int)((c & 255) * (1 - t) + (rgb & 255) * t);
            return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
        }

        private void Cone(SimpleParticleProperties p, double dx, double dy, double dz, float vmin, float vmax, float spread)
        {
            float mid = (vmin + vmax) * 0.5f, half = (vmax - vmin) * 0.5f;
            p.MinVelocity.Set((float)(dx * (mid - half)) - spread, (float)(dy * (mid - half)) - spread, (float)(dz * (mid - half)) - spread);
            p.AddVelocity.Set((float)(dx * half * 2) + spread * 2, (float)(dy * half * 2) + spread * 2, (float)(dz * half * 2) + spread * 2);
        }

        private void At(SimpleParticleProperties p, double x, double y, double z, double r)
        {
            p.MinPos.Set(x - r, y - r, z - r);
            p.AddPos.Set(r * 2, r * 2, r * 2);
        }

        private void Debris(double x, double y, double z, double dx, double dy, double dz, float vmin, float vmax, float spread, int n, int color, float smin, float smax)
        {
            // two half-batches with jittered directions read as a cone rather than a box
            for (int k = 0; k < 2; k++)
            {
                double jx = dx + (rand.NextDouble() - 0.5) * 0.5, jy = dy + (rand.NextDouble() - 0.5) * 0.5, jz = dz + (rand.NextDouble() - 0.5) * 0.5;
                At(debris, x, y, z, 0.03);
                Cone(debris, jx, jy, jz, vmin, vmax, spread * 0.5f);
                debris.Color = color;
                debris.MinSize = smin; debris.MaxSize = smax;
                debris.MinQuantity = Math.Max(1, n / 2); debris.AddQuantity = 0;
                debris.LifeLength = 0.9f + (float)rand.NextDouble() * 0.6f;
                capi.World.SpawnParticles(debris);
            }
        }

        private void Fine(double x, double y, double z, double dx, double dy, double dz, float vmin, float vmax, float spread, int n, int color)
        {
            At(fine, x, y, z, 0.02);
            Cone(fine, dx, dy, dz, vmin, vmax, spread);
            fine.Color = color;
            fine.MinQuantity = n; fine.AddQuantity = 0;
            capi.World.SpawnParticles(fine);
        }

        private void Puff(double x, double y, double z, double dx, double dy, double dz, int n, int color, int alpha, float smin, float smax, float speed)
        {
            // v06-feedback: round soft dust instead of translucent cubes (falls through to the cubes when the soft smoke is off)
            Feedback.SoftSmoke soft = Feedback.SoftSmoke.Current;
            if (soft != null && soft.Ready)
            {
                int cnt = Math.Min(3, Math.Max(1, (n + 1) / 2));
                for (int i = 0; i < cnt; i++)
                {
                    float s0 = 0.16f + 0.07f * smin + (float)rand.NextDouble() * 0.06f;
                    float sp = speed * (0.35f + (float)rand.NextDouble() * 0.45f);
                    soft.Spawn(x + dx * 0.05 + (rand.NextDouble() - 0.5) * 0.08, y + dy * 0.05 + (rand.NextDouble() - 0.5) * 0.08, z + dz * 0.05 + (rand.NextDouble() - 0.5) * 0.08,
                        (float)(dx * sp + (rand.NextDouble() - 0.5) * 0.5), (float)(dy * sp + (rand.NextDouble() - 0.5) * 0.4), (float)(dz * sp + (rand.NextDouble() - 0.5) * 0.5),
                        s0, s0 * 2.4f + 0.1f, 0.9f + (float)rand.NextDouble() * 0.6f, color & 0xFFFFFF, Math.Min(0.75f, (alpha + 40) / 255f * 0.62f), 0.1f, 2.0f, 0.8f);
                }
                return;
            }
            At(puff, x + dx * 0.05, y + dy * 0.05, z + dz * 0.05, 0.05);
            Cone(puff, dx, dy, dz, speed * 0.6f, speed * 1.6f, 0.45f);
            puff.Color = (color & 0x00FFFFFF) | (Math.Min(255, alpha + 40) << 24);
            puff.MinSize = 0.05f + smin * 0.05f; puff.MaxSize = 0.08f + smax * 0.06f;
            puff.MinQuantity = n * 3; puff.AddQuantity = n * 2;
            puff.LifeLength = 0.5f + (float)rand.NextDouble() * 0.5f;
            capi.World.SpawnParticles(puff);
        }

        private void Sparks(double x, double y, double z, double dx, double dy, double dz, int n)
        {
            for (int k = 0; k < 3; k++)
            {
                double jx = dx + (rand.NextDouble() - 0.5) * 0.9, jy = dy + (rand.NextDouble() - 0.5) * 0.9, jz = dz + (rand.NextDouble() - 0.5) * 0.9;
                At(spark, x, y, z, 0.02);
                Cone(spark, jx, jy, jz, 4f, 10f, 1.2f);
                spark.MinQuantity = Math.Max(1, n / 3); spark.AddQuantity = 0;
                spark.LifeLength = 0.18f + (float)rand.NextDouble() * 0.25f;
                spark.Color = k == 0 ? ColorUtil.ToRgba(255, 255, 238, 170) : ColorUtil.ToRgba(255, 255, 196, 90);
                capi.World.SpawnParticles(spark);
            }
        }

        private void Shards(double x, double y, double z, double dx, double dy, double dz, int n, bool ice)
        {
            for (int k = 0; k < 2; k++)
            {
                At(shard, x, y, z, 0.05);
                Cone(shard, dx + (rand.NextDouble() - 0.5) * 0.6, dy + (rand.NextDouble() - 0.5) * 0.6 + 0.2, dz + (rand.NextDouble() - 0.5) * 0.6, 1.5f, 4f, 1f);
                shard.Color = ice ? ColorUtil.ToRgba(210, 220, 236, 248) : ColorUtil.ToRgba(190, 214, 230, 236);
                shard.MinQuantity = Math.Max(1, n / 2); shard.AddQuantity = 0;
                capi.World.SpawnParticles(shard);
            }
        }

        /// <summary>Splinters: 3 cubes in a row with identical velocity and life move as one thin stick.</summary>
        private void Splinters(double x, double y, double z, double dx, double dy, double dz, int n, Block block, BlockPos pos, BlockFacing face)
        {
            for (int i = 0; i < n; i++)
            {
                double jx = dx + (rand.NextDouble() - 0.5) * 1.1, jy = dy + (rand.NextDouble() - 0.5) * 1.1 + 0.25, jz = dz + (rand.NextDouble() - 0.5) * 1.1;
                double jl = Math.Sqrt(jx * jx + jy * jy + jz * jz);
                if (jl < 1e-6) continue;
                jx /= jl; jy /= jl; jz /= jl;
                float sp = 2.5f + (float)rand.NextDouble() * 3.5f;
                // stick axis: random-ish, roughly perpendicular to the flight so it reads as a sliver
                double ax = rand.NextDouble() - 0.5, ay = rand.NextDouble() - 0.5, az = rand.NextDouble() - 0.5;
                double al = Math.Sqrt(ax * ax + ay * ay + az * az);
                if (al < 1e-6) { ax = 1; al = 1; }
                ax /= al; ay /= al; az /= al;
                int c = Shade(BlockColor(block, pos, face), 1.05f + (float)rand.NextDouble() * 0.2f);
                stick.Color = c;
                stick.MinSize = stick.MaxSize = 0.07f + (float)rand.NextDouble() * 0.04f;
                stick.LifeLength = 1.1f + (float)rand.NextDouble() * 0.6f;
                stick.MinVelocity.Set((float)(jx * sp), (float)(jy * sp), (float)(jz * sp));
                stick.AddVelocity.Set(0, 0, 0);
                stick.MinQuantity = 1; stick.AddQuantity = 0;
                int segs = 3 + rand.Next(2);
                for (int sgi = 0; sgi < segs; sgi++)
                {
                    double o = (sgi - segs * 0.5) * 0.028;
                    stick.MinPos.Set(x + ax * o, y + ay * o, z + az * o);
                    stick.AddPos.Set(0, 0, 0);
                    capi.World.SpawnParticles(stick);
                }
            }
        }

        private void Leaves(double x, double y, double z, double dx, double dy, double dz, int n, int color)
        {
            At(debris, x, y, z, 0.1);
            Cone(debris, dx * 0.4, dy * 0.4 + 0.2, dz * 0.4, 0.5f, 1.8f, 0.8f);
            debris.Color = color;
            debris.MinSize = 0.12f; debris.MaxSize = 0.22f;
            debris.MinQuantity = n; debris.AddQuantity = 0;
            debris.LifeLength = 1.6f;
            float g = debris.GravityEffect;
            debris.GravityEffect = 0.25f;
            debris.WindAffected = true; debris.WindAffectednes = 0.6f;
            capi.World.SpawnParticles(debris);
            debris.GravityEffect = g;
            debris.WindAffected = false;
        }

        // ------------------------------------------------------------------ explosions

        private static readonly double[] ScorchDirs = BuildDirs();

        private static double[] BuildDirs()
        {
            // straight down first (the big ground scorch), then the axes, then 8 diagonals (lower ones first)
            double[] d =
            {
                0, -1, 0,   1, 0, 0,  -1, 0, 0,   0, 0, 1,   0, 0, -1,   0, 1, 0,
                0.7, -0.7, 0,  -0.7, -0.7, 0,  0, -0.7, 0.7,  0, -0.7, -0.7,
                0.58, -0.58, 0.58,  -0.58, -0.58, 0.58,  0.58, -0.58, -0.58,  -0.58, -0.58, -0.58,
            };
            return d;
        }

        public void Explosion(Vec3d c, float radius, int seed)
        {
            if (c == null || !GoreSettings.BulletHoles) return;
            radius = GameMath.Clamp(radius <= 0 ? 4f : radius, 1f, 16f);
            float multR = CaliberProfileScorch();
            float range = Math.Max(1.5f, radius * multR + 1f);
            float big = GameMath.Clamp(radius * 0.5f, 1.0f, 3.2f);
            var rng = new GoreRng(seed);
            int placed = 0;
            IBlockAccessor ba = capi.World.BlockAccessor;
            for (int i = 0; i < ScorchDirs.Length / 3 && placed < 9; i++)
            {
                double dx = ScorchDirs[i * 3], dy = ScorchDirs[i * 3 + 1], dz = ScorchDirs[i * 3 + 2];
                float len = i == 0 ? range + 1.5f : range;
                BlockSelection bsel = null;
                EntitySelection esel = null;
                Vec3d to = new Vec3d(c.X + dx * len, c.Y + dy * len, c.Z + dz * len);
                capi.World.RayTraceForSelection(c, to, ref bsel, ref esel, (p, b) => (b.GetCollisionBoxes(ba, p)?.Length ?? 0) > 0, e => false);
                if (bsel?.Position == null || bsel.Face == null) continue;
                Vec3d hit = bsel.FullPosition;
                double dist = hit.DistanceTo(c);
                float t = (float)GameMath.Clamp(dist / len, 0, 1);
                float size = big * (i == 0 ? 1f : 0.55f) * (1f - 0.55f * t) * rng.Range(0.85f, 1.1f);
                if (size < 0.35f) continue;
                var spec = new BlockDecalSpec
                {
                    Pos = bsel.Position,
                    Face = bsel.Face,
                    Point = hit,
                    Size = size,
                    RotDeg = rng.Range(0f, 360f),
                    Kind = DecalKind.Scorch,
                    Set = "scorch",
                    Variant = -1,
                    Seed = GoreRng.Mix(seed, i),
                    Color = ColorUtil.ToRgba((int)(255 * (0.82f - 0.3f * t)), 235, 225, 215),   // soot: not pure black, softer further out
                };
                if (decals.AddBlockDecal(spec)) placed++;
            }
        }

        private static float CaliberProfileScorch()
        {
            try
            {
                float m = CaliberProfileTable.Current?.Explosive?.ScorchRadiusMult ?? 0f;
                if (m > 0) return m;
            }
            catch (Exception) { }
            return 0.6f;
        }
    }
}
