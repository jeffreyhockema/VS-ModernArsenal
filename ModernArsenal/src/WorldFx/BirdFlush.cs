using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Feedback;
using ModernArsenal.Shared;

namespace ModernArsenal.WorldFx
{
    /// <summary>
    /// v052-world, CLIENT: an unsuppressed shot flushes birds out of a tree canopy near the shooter. Vintage Story 1.22.7 has no wild bird entity
    /// (the only bird is the chicken, which stays on the ground), so this is a purely visual and audible effect: a small flock of dark flapping
    /// specks bursts up out of the leaves and scatters away from the shot, with a wing-flutter and an alarm call from that spot and a few leaves
    /// shaken loose. Gates: <see cref="ArsenalClientConfig.BirdFlush"/>, an unsuppressed shot, leaf blocks open to the sky within
    /// <see cref="WorldFxRules.BirdRadius"/> of the shooter, never at night or in rain, never underground, a chance below one
    /// (<see cref="WorldFxRules.BirdChance"/>) and a per-area cooldown of <see cref="WorldFxRules.BirdCooldownMs"/> so a firefight does not loop it.
    /// No packet: the dice, the probes and the flock are seeded from the shot position (<see cref="WorldFxRules.FlushSeed"/>), so every client near the
    /// shot sees the same flock. A bird is a point with a heading, simulated here, drawn each tick as one short-lived quad particle that alternates
    /// between a wide and a narrow size (the wing beat).
    /// </summary>
    public sealed class BirdFlush
    {
        private struct Bird
        {
            public double X, Y, Z;
            public float Heading, Speed, Climb, Age, Delay, Turn, Size;
            public bool Alive;
        }

        private const int MaxBirds = 36;
        private const float Life = 4.8f;
        private const int TickMs = 40;

        private readonly ICoreClientAPI capi;
        private readonly BlockPos pos = new BlockPos(0);
        private readonly Bird[] birds = new Bird[MaxBirds];
        private readonly Dictionary<long, long> nextAllowed = new Dictionary<long, long>();
        private readonly SimpleParticleProperties speck;
        private readonly Random cosmetic = new Random();
        private long listenerId = -1;
        private int alive;
        private bool beat;

        public BirdFlush(ICoreClientAPI capi)
        {
            this.capi = capi;
            speck = new SimpleParticleProperties(1, 1, ColorUtil.ToRgba(255, 24, 22, 20), new Vec3d(), new Vec3d(), new Vec3f(), new Vec3f(), 0.075f, 0f, 0.2f, 0.3f, EnumParticleModel.Quad)
            { WithTerrainCollision = false, ShouldDieInLiquid = false, VertexFlags = 0 };
        }

        public int Alive => alive;

        /// <summary>A shot at <paramref name="shot"/> (the muzzle); <paramref name="loudness"/> 0..1. Returns true when a flock was started.</summary>
        public bool OnShot(Vec3d shot, float loudness, bool suppressed)
        {
            if (suppressed || shot == null || !ArsenalClientConfig.Current.BirdFlush) return false;
            IClientWorldAccessor w = capi.World;
            IBlockAccessor ba = w.BlockAccessor;
            if (w.Player?.Entity == null || w.Player.Entity.Pos.Dimension != 0) return false;
            int sx = (int)Math.Floor(shot.X), sy = (int)Math.Floor(shot.Y), sz = (int)Math.Floor(shot.Z);
            pos.Set(sx, sy, sz);
            // weather and daylight first (cheap), then underground
            if (!WeatherOk(shot, sx, sy, sz)) return false;
            if (ba.GetRainMapHeightAt(sx, sz) > sy + 40) return false;   // deep under a mountain: no canopy to speak of

            var rng = new Random(WorldFxRules.FlushSeed(shot.X, shot.Y, shot.Z, w.Calendar.TotalHours));
            if (rng.NextDouble() >= WorldFxRules.BirdChance(loudness)) return false;

            // probe the canopy: seeded columns in a 24 block disc; a column whose topmost rain-blocking block is leaves (the crown, open to the sky)
            // within 2 below to 22 above the muzzle counts (a crown under more canopy or a roof is not the top of its column)
            int hits = 0; double mx = 0, my = 0, mz = 0;
            double[] hx = new double[WorldFxRules.BirdProbes], hy = new double[WorldFxRules.BirdProbes], hz = new double[WorldFxRules.BirdProbes];
            for (int i = 0; i < WorldFxRules.BirdProbes; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2, r = WorldFxRules.BirdRadius * Math.Sqrt(rng.NextDouble());
                double x = shot.X + Math.Cos(a) * r, z = shot.Z + Math.Sin(a) * r;
                int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z);
                int top = ba.GetRainMapHeightAt(ix, iz);
                if (top < sy - 2 || top > sy + 22) continue;
                Block b = null;
                for (int dy = 0; dy >= -1 && (b == null || b.BlockMaterial != EnumBlockMaterial.Leaves); dy--)
                {
                    pos.Set(ix, top + dy, iz);
                    b = ba.GetBlock(pos);
                }
                if (b == null || b.Id == 0 || b.BlockMaterial != EnumBlockMaterial.Leaves) continue;
                hx[hits] = x; hy[hits] = top + 0.5; hz[hits] = z; hits++;
                mx += x; my += top + 0.5; mz += z;
            }
            if (hits < 3) return false;
            // the flush point: the probed leaf nearest to the centroid of the hits
            mx /= hits; my /= hits; mz /= hits;
            int best = 0; double bd = double.MaxValue;
            for (int i = 0; i < hits; i++) { double d = (hx[i] - mx) * (hx[i] - mx) + (hy[i] - my) * (hy[i] - my) + (hz[i] - mz) * (hz[i] - mz); if (d < bd) { bd = d; best = i; } }
            double fx = hx[best], fy = hy[best], fz = hz[best];

            long now = capi.ElapsedMilliseconds;
            long cell = WorldFxRules.CanopyCell(fx, fz);
            for (int ox = -1; ox <= 1; ox++) for (int oz = -1; oz <= 1; oz++)
                if (nextAllowed.TryGetValue(WorldFxRules.CanopyNeighbour(fx, fz, ox, oz), out long until) && !WorldFxRules.CooldownOver(until, now)) return false;
            if (nextAllowed.Count > 128) Prune(now);
            nextAllowed[cell] = now + WorldFxRules.BirdCooldownMs;

            int n = WorldFxRules.FlockSize(hits, WorldFxRules.BirdProbes, rng.NextDouble());
            Launch(rng, shot, fx, fy, fz, hx, hy, hz, hits, n);
            Sounds(fx, fy, fz);
            if (ShotFeedback.Trace) capi.Logger.Notification("[ModernArsenal] bird flush: {0} birds from {1:0.0},{2:0.0},{3:0.0} ({4} of {5} probes in leaves), {6:0} m from the shot, cooldown cell {7}", n, fx, fy, fz, hits, WorldFxRules.BirdProbes, Math.Sqrt((fx - shot.X) * (fx - shot.X) + (fz - shot.Z) * (fz - shot.Z)), cell);
            return true;
        }

        private bool WeatherOk(Vec3d shot, int x, int y, int z)
        {
            float day = 1f, rain = 0f;
            try { day = capi.World.Calendar.GetDayLightStrength(shot.X, shot.Z); } catch (Exception) { }
            try
            {
                ClimateCondition cc = capi.World.BlockAccessor.GetClimateAt(pos, EnumGetClimateMode.NowValues);
                if (cc != null) rain = cc.Rainfall;
            }
            catch (Exception) { }
            return WorldFxRules.BirdWeatherOk(day, rain);
        }

        private void Prune(long now)
        {
            var old = new List<long>();
            foreach (KeyValuePair<long, long> kv in nextAllowed) if (now >= kv.Value) old.Add(kv.Key);
            foreach (long k in old) nextAllowed.Remove(k);
            if (nextAllowed.Count > 512) nextAllowed.Clear();
        }

        private void Launch(Random rng, Vec3d shot, double fx, double fy, double fz, double[] hx, double[] hy, double[] hz, int hits, int n)
        {
            // away from the shot (horizontally); when the shooter is right under the canopy the flock goes any way
            double ax = fx - shot.X, az = fz - shot.Z;
            double baseHeading = ax * ax + az * az > 4 ? Math.Atan2(az, ax) : rng.NextDouble() * Math.PI * 2;
            int started = 0;
            for (int i = 0; i < n; i++)
            {
                int slot = -1;
                for (int k = 0; k < MaxBirds; k++) if (!birds[k].Alive) { slot = k; break; }
                if (slot < 0) break;
                int h = rng.Next(hits);
                ref Bird b = ref birds[slot];
                b.X = hx[h] + (rng.NextDouble() - 0.5); b.Y = hy[h] + 0.3; b.Z = hz[h] + (rng.NextDouble() - 0.5);
                b.Heading = (float)(baseHeading + (rng.NextDouble() - 0.5) * 2.4);   // +-69 degrees
                b.Speed = 5.5f + (float)rng.NextDouble() * 3.5f;
                b.Climb = 3.2f + (float)rng.NextDouble() * 2f;
                b.Turn = (float)((rng.NextDouble() - 0.5) * 0.9);
                b.Delay = (float)(rng.NextDouble() * 0.45);   // they do not all go at once
                b.Age = 0;
                b.Size = 0.85f + (float)rng.NextDouble() * 0.3f;
                b.Alive = true; alive++; started++;
            }
            if (started > 0 && listenerId < 0) listenerId = capi.Event.RegisterGameTickListener(Tick, TickMs);
            // a few leaves shaken loose where they took off
            try
            {
                pos.Set((int)Math.Floor(fx), (int)Math.Floor(fy), (int)Math.Floor(fz));
                Block lb = capi.World.BlockAccessor.GetBlock(pos);
                if (lb != null && lb.Id != 0) capi.World.SpawnCubeParticles(pos, new Vec3d(fx, fy, fz), 1.6f, 7, 0.45f, null, new Vec3f(0, -0.4f, 0));
            }
            catch (Exception) { }
        }

        private void Sounds(double fx, double fy, double fz)
        {
            // the wings a moment after the shot, the alarm call a little later; positional, from the canopy
            capi.Event.RegisterCallback(_ => SafeRun.Guard(capi.Logger, "client.birdflush", () =>
                { if (ShotFeedback.Trace) capi.Logger.Notification("[ModernArsenal] bird sound: wing flutter at {0:0},{1:0},{2:0}", fx, fy, fz); SoundUtil.PlayAt(capi.World, "modernarsenal:sounds/world/bird-flush", fx, fy, fz, null, 64f, 0.75f, true); }), 150);
            capi.Event.RegisterCallback(_ => SafeRun.Guard(capi.Logger, "client.birdflush", () =>
                { if (ShotFeedback.Trace) capi.Logger.Notification("[ModernArsenal] bird sound: alarm call at {0:0},{1:0},{2:0}", fx, fy + 1, fz); SoundUtil.PlayAt(capi.World, "modernarsenal:sounds/world/bird-alarm", fx, fy + 1, fz, null, 96f, 0.6f, true); }), 380 + cosmetic.Next(200));
        }

        private void Tick(float dt)
        {
            SafeRun.Guard(capi.Logger, "client.birdflush", () => Step(Math.Min(dt, 0.1f)));
        }

        private void Step(float dt)
        {
            if (alive == 0) { StopTicking(); return; }
            Vec3d cam = capi.World.Player?.Entity?.CameraPos;
            beat = !beat;
            for (int i = 0; i < MaxBirds; i++)
            {
                ref Bird b = ref birds[i];
                if (!b.Alive) continue;
                if (b.Delay > 0) { b.Delay -= dt; continue; }
                b.Age += dt;
                if (b.Age >= Life) { b.Alive = false; alive--; continue; }
                // out of the crown first (a climb that eases off), then level flight with a slow turn
                float t = b.Age / Life;
                b.Heading += b.Turn * dt;
                double hs = b.Speed * (0.6 + 0.4 * Math.Min(1f, b.Age / 0.6f));
                double vy = b.Climb * Math.Max(0.15, 1 - b.Age / 2.2f);
                b.X += Math.Cos(b.Heading) * hs * dt;
                b.Z += Math.Sin(b.Heading) * hs * dt;
                b.Y += vy * dt + (beat ? 0.04 : -0.04);
                double fade = t < 0.75f ? 1.0 : 1.0 - (t - 0.75f) / 0.25f;
                double distMul = 1.0;
                if (cam != null) { double dx = b.X - cam.X, dy = b.Y - cam.Y, dz = b.Z - cam.Z; distMul = Math.Max(1.0, Math.Min(3.0, 1.0 + Math.Sqrt(dx * dx + dy * dy + dz * dz) / 45.0)); }
                float s = (float)((beat ? 0.5 : 0.22) * b.Size * distMul * fade);
                if (s < 0.02f) continue;
                speck.MinPos.Set(b.X, b.Y, b.Z);
                speck.AddPos.Set(0, 0, 0);
                speck.MinSize = s; speck.MaxSize = s;
                capi.World.SpawnParticles(speck);
            }
            if (alive == 0) StopTicking();
        }

        private void StopTicking()
        {
            if (listenerId >= 0) { capi.Event.UnregisterGameTickListener(listenerId); listenerId = -1; }
        }

        public void Dispose()
        {
            StopTicking();
            for (int i = 0; i < MaxBirds; i++) birds[i].Alive = false;
            alive = 0;
        }
    }
}
