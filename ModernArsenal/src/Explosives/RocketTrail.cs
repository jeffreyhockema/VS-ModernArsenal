using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Explosives
{
    /// <summary>
    /// Pure rocket geometry shared by the server (orientation) and the client trail. The flight shape (shapes/entity/rocket.json,
    /// tools/modelgen/pg7.js) has its nose on +X and is centred on the entity's rotation pivot. EntityShapeRenderer rotates a
    /// non-agent entity by Roll about Z first, then by Yaw + 90 degrees about Y, then by Pitch about the WORLD X axis; so the nose is
    /// aimed with Yaw (heading) and Roll (climb) and Pitch stays 0, exactly like vanilla arrows (EntityProjectile.SetRotation).
    /// </summary>
    public static class RocketGeometry
    {
        /// <summary>Distance from the rotation pivot (flight body centre) back to the tail nozzle / tracer, blocks (950 mm body / 2).</summary>
        public const double TailOffset = 0.475;
        /// <summary>Height of the rotation pivot above Pos (EntityShapeRenderer: half the selection box height; hitbox 0.2).</summary>
        public const double PivotHeight = 0.1;

        /// <summary>Yaw and roll that point the nose along (x, y, z). False for a zero vector.</summary>
        public static bool Orientation(double x, double y, double z, out float yaw, out float roll)
        {
            yaw = roll = 0f;
            double l = Math.Sqrt(x * x + y * y + z * z);
            if (l < 1e-9) return false;
            yaw = (float)(Math.PI + Math.Atan2(x, z));
            roll = (float)Math.Asin(Math.Max(-1.0, Math.Min(1.0, y / l)));
            return true;
        }

        /// <summary>Unit nose direction the renderer draws for this yaw / roll (pitch 0).</summary>
        public static void NoseDir(float yaw, float roll, out double x, out double y, out double z)
        {
            double th = yaw + Math.PI / 2, cr = Math.Cos(roll);
            x = cr * Math.Cos(th);
            y = Math.Sin(roll);
            z = -cr * Math.Sin(th);
        }
    }

    /// <summary>
    /// Client-only smoke trail and motor flame of one rocket. Runs every RENDER FRAME (Opaque stage, after the interpolateposition
    /// behaviour moved Pos for this frame in the Before stage), so it reads the exact position and orientation the shape is drawn
    /// with: the nozzle point is the drawn tail. Smoke puffs are laid at a fixed spacing along the nozzle's path since the previous
    /// frame (same density at any frame rate and speed), the flame sits on the nozzle and inherits the rocket's speed so it stays
    /// attached between particle ticks. Note: the engine multiplies a particle's LifeLength by 5 (ParticlePoolQuads), so 0.016 is
    /// ~80 ms and the smoke's 0.9 is ~4.5 s.
    /// </summary>
    internal sealed class RocketTrail : IRenderer
    {
        private const double Spacing = 0.3;         // blocks between smoke puffs (~107 puffs/s at 32 b/s)
        private const int MaxPuffsPerFrame = 12;    // a long hitch never spawns a burst
        private const double MaxGap = 6.0;          // larger jumps (teleport, first sync) restart the trail

        private readonly ICoreClientAPI capi;
        private readonly MAEntityRocket rocket;
        private readonly SimpleParticleProperties smoke, flame, glow;
        private readonly Vec3d prev = new Vec3d(), nozzle = new Vec3d();
        private readonly System.Random rand = new System.Random();   // v06-feedback
        private bool hasPrev;
        private double carry, speed;

        public double RenderOrder => 0.5;
        public int RenderRange => 9999;

        public RocketTrail(ICoreClientAPI capi, MAEntityRocket rocket)
        {
            this.capi = capi;
            this.rocket = rocket;
            // Many small faint puffs (like the muzzle smoke): the quad particle has no round texture, so the old few big opaque
            // puffs (size 0.9-1.4 growing to ~4) stacked into flat white squares along the flight path and over the impact.
            smoke = new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(75, 205, 205, 205),
                new Vec3d(), new Vec3d(), new Vec3f(-0.12f, 0.04f, -0.12f), new Vec3f(0.24f, 0.24f, 0.24f),
                0.8f, -0.01f, 0.35f, 0.6f, EnumParticleModel.Quad)
            {
                AddQuantity = 1,
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, 1.5f),
                OpacityEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -75f),
                ShouldDieInLiquid = true,
                WithTerrainCollision = false
            };
            flame = new SimpleParticleProperties(2, 3, ColorUtil.ToRgba(255, 255, 180, 70),
                new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(),
                0.016f, 0f, 0.55f, 0.85f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                SizeEvolve = new EvolvingNatFloat(EnumTransformFunction.LINEAR, -0.5f),
                ShouldDieInLiquid = true,
                WithTerrainCollision = false
            };
            glow = new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(255, 255, 240, 200),
                new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(),
                0.01f, 0f, 0.4f, 0.5f, EnumParticleModel.Quad)
            {
                VertexFlags = 255,
                ShouldDieInLiquid = true,
                WithTerrainCollision = false
            };
        }

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (!rocket.Alive || rocket.ShouldDespawn || capi.IsGamePaused) return;
            var pos = rocket.Pos;
            RocketGeometry.NoseDir(pos.Yaw, pos.Roll, out double dx, out double dy, out double dz);
            nozzle.Set(pos.X - dx * RocketGeometry.TailOffset,
                       pos.InternalY + RocketGeometry.PivotHeight - dy * RocketGeometry.TailOffset,
                       pos.Z - dz * RocketGeometry.TailOffset);

            if (!hasPrev)
            {
                prev.Set(nozzle); hasPrev = true; carry = 0;
                return;
            }
            double sx = nozzle.X - prev.X, sy = nozzle.Y - prev.Y, sz = nozzle.Z - prev.Z;
            double len = Math.Sqrt(sx * sx + sy * sy + sz * sz);
            if (len > MaxGap) { prev.Set(nozzle); carry = 0; return; }
            if (dt > 1e-4f) speed = speed <= 0 ? len / dt : speed + (len / dt - speed) * Math.Min(1.0, dt * 8);

            // smoke: one puff every Spacing blocks along prev -> nozzle (puffs stay where they were laid, like real exhaust smoke)
            if (len > 1e-6)
            {
                int n = 0;
                // v06-feedback: round soft smoke (bigger puffs, wider spacing) when the soft smoke renderer is available
                Feedback.SoftSmoke soft = Feedback.SoftSmoke.Current;
                bool useSoft = soft != null && soft.Ready;
                double spacing = useSoft ? 0.8 : Spacing;   // v06-visual: fewer, bigger, denser puffs (about 150/s, life ~3 s: bounded by the 640 ring)
                double d = spacing - carry;
                for (; d <= len && n < MaxPuffsPerFrame; d += spacing, n++)
                {
                    double f = d / len;
                    if (useSoft)
                    {
                        float s0 = 0.45f + (float)rand.NextDouble() * 0.15f;
                        soft.Spawn(prev.X + sx * f + (rand.NextDouble() - 0.5) * 0.12, prev.Y + sy * f + (rand.NextDouble() - 0.5) * 0.12, prev.Z + sz * f + (rand.NextDouble() - 0.5) * 0.12,
                            (float)(rand.NextDouble() - 0.5) * 0.3f, 0.1f + (float)rand.NextDouble() * 0.15f, (float)(rand.NextDouble() - 0.5) * 0.3f,
                            s0, s0 * 3.4f + 0.5f, 2.4f + (float)rand.NextDouble() * 0.8f, 0xC8C8C8, 0.6f, 0.1f, 0.9f, 0.9f);   // v06-visual: alpha 0.32 -> 0.6
                        continue;
                    }
                    smoke.MinPos.Set(prev.X + sx * f - 0.1, prev.Y + sy * f - 0.1, prev.Z + sz * f - 0.1);
                    smoke.AddPos.Set(0.2, 0.2, 0.2);
                    capi.World.SpawnParticles(smoke);
                }
                carry = n >= MaxPuffsPerFrame ? 0 : len - (d - spacing);
            }

            // motor flame + hot core on the nozzle, moving with the rocket (slightly slower: a short tongue trails the nozzle)
            float vx = (float)(dx * speed), vy = (float)(dy * speed), vz = (float)(dz * speed);
            flame.MinPos.Set(nozzle.X - 0.03, nozzle.Y - 0.03, nozzle.Z - 0.03);
            flame.AddPos.Set(0.06, 0.06, 0.06);
            flame.MinVelocity.Set(vx * 0.85f - 0.2f, vy * 0.85f - 0.2f, vz * 0.85f - 0.2f);
            flame.AddVelocity.Set(0.4f, 0.4f, 0.4f);
            capi.World.SpawnParticles(flame);
            glow.MinPos.Set(nozzle.X, nozzle.Y, nozzle.Z);
            glow.MinVelocity.Set(vx, vy, vz);
            capi.World.SpawnParticles(glow);

            prev.Set(nozzle);
        }

        public void Dispose() { }
    }
}
