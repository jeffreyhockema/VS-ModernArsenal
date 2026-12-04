using System;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using ModernArsenal.Audio;
using ModernArsenal.Config;
using ModernArsenal.Feedback;
using ModernArsenal.Shared;

namespace ModernArsenal.WorldFx
{
    /// <summary>
    /// v052-world, CLIENT: echoes from the terrain. After a shot the local player hears (their own, or another player's that reaches them), a
    /// fixed fan of <see cref="WorldFxRules.EchoRays"/> rays (12 azimuths, raised 3 and 8 degrees alternately) from the listener finds big surfaces
    /// within <see cref="WorldFxRules.EchoScanRange"/>: cliffs, hillsides, large structures. The fan is cached and cast again only when the
    /// listener moved <see cref="WorldFxRules.RescanMoveM"/> or the cache is 20 s old, under a budget of <see cref="WorldFxRules.MaxRaysPerSecond"/>
    /// rays per second. <see cref="WorldFxRules.PlanEchoes"/> turns the surfaces into at most three distinct echoes (the strongest; one, very
    /// quiet, for a suppressed shot): a quieter, duller copy of the distant layer (<c>sounds/world/echo-*</c>) from the direction of the surface,
    /// started after the direct sound (the delay <c>HearingClient.PlayShot</c> really used) plus the extra reflected path (shooter to surface to
    /// listener, minus the direct path) over 343 m/s, and never above half the direct sound's gain. A valley gives several echoes, an open plain none, a forest a
    /// diffuse short tail. In an enclosed space (the cave reverb's own test, <see cref="EnclosureScore.Enclosed"/>) there is no terrain echo.
    /// Setting TerrainEchoes. Main thread only.
    /// </summary>
    public sealed class TerrainEchoes
    {
        private readonly ICoreClientAPI capi;
        private readonly EnclosureProbe probe = new EnclosureProbe();
        private readonly BlockPos pos = new BlockPos(0);
        private readonly EchoSurface[] surfaces = new EchoSurface[WorldFxRules.EchoRays];
        private readonly EchoPlan[] plans = new EchoPlan[WorldFxRules.MaxEchoesPerShot + 2];
        private readonly long[] voiceEnd = new long[WorldFxRules.MaxEchoVoices];
        private readonly Random rand = new Random();
        private readonly StringBuilder log = new StringBuilder(512);
        private bool scanned;
        private double scanX, scanY, scanZ;
        private long scanAtMs;
        private double tokens = WorldFxRules.MaxRaysPerSecond;
        private long tokenAtMs;
        private long lastSetMs = -100000;
        /// <summary>Rays cast since the world was joined (the budget test and the log read it).</summary>
        public int RaysCast { get; private set; }

        public TerrainEchoes(ICoreClientAPI capi)
        {
            this.capi = capi;
            tokenAtMs = capi.ElapsedMilliseconds;
        }

        /// <summary>
        /// A shot the player heard (own or remote). <paramref name="cls"/> picks the echo file (0 pistol, 1 rifle, 2 heavy), <paramref name="loudness"/> 0..1,
        /// <paramref name="directDelayMs"/> and <paramref name="directGain"/>: when and how loud the direct sound was played (0 and 1 for the own shot).
        /// Returns the number of echoes scheduled.
        /// </summary>
        public int OnShotHeard(double sx, double sy, double sz, int cls, float loudness, bool suppressed, int directDelayMs, float directGain)
        {
            if (!ArsenalClientConfig.Current.TerrainEchoes) return 0;
            EntityPlayerRef(out double lx, out double ly, out double lz, out bool ok);
            if (!ok) return 0;
            long now = capi.ElapsedMilliseconds;
            if (now - lastSetMs < WorldFxRules.EchoSetCooldownMs) return 0;
            IBlockAccessor ba = capi.World.BlockAccessor;

            // the cave reverb owns enclosed spaces: no terrain echo on top of it
            float enclosure = probe.Score(ba, lx, ly, lz, now);
            if (EnclosureScore.IsEnclosed(enclosure)) { if (ShotFeedback.Trace) capi.Logger.Notification("[ModernArsenal] echoes: none, the listener is enclosed (score {0:0.00})", enclosure); return 0; }

            Refill(now);
            bool rescanned = false;
            double mx = lx - scanX, my = ly - scanY, mz = lz - scanZ;
            bool stale = !scanned || mx * mx + my * my + mz * mz > WorldFxRules.RescanMoveM * WorldFxRules.RescanMoveM || now - scanAtMs > WorldFxRules.RescanMaxAgeMs;
            if (stale && tokens >= WorldFxRules.EchoRays) { Scan(lx, ly, lz, now); rescanned = true; }
            if (!scanned) return 0;   // no budget yet and nothing cached

            int n = WorldFxRules.PlanEchoes(surfaces, surfaces.Length, sx, sy, sz, lx, ly, lz, loudness, suppressed, directDelayMs, directGain, plans);
            lastSetMs = now;
            int scheduled = 0;
            for (int i = 0; i < n; i++)
            {
                if (Schedule(plans[i], cls, now)) scheduled++;
            }
            if (ShotFeedback.Trace) Report(sx, sy, sz, lx, ly, lz, cls, suppressed, n, scheduled, rescanned);
            return scheduled;
        }

        private void EntityPlayerRef(out double x, out double y, out double z, out bool ok)
        {
            x = y = z = 0; ok = false;
            var me = capi.World?.Player?.Entity;
            if (me == null || !me.Alive || me.Pos.Dimension != 0) return;
            x = me.Pos.X; y = me.Pos.Y + me.LocalEyePos.Y; z = me.Pos.Z; ok = true;
        }

        private void Refill(long now)
        {
            tokens = Math.Min(WorldFxRules.MaxRaysPerSecond, tokens + (now - tokenAtMs) / 1000.0 * WorldFxRules.MaxRaysPerSecond);
            tokenAtMs = now;
        }

        // ------------------------------------------------------------------ the ray fan

        private bool Solid(IBlockAccessor ba, int x, int y, int z, out Block b)
        {
            pos.Set(x, y, z);
            b = ba.GetBlock(pos);
            return b != null && b.Id != 0 && ((b.CollisionBoxes != null && b.CollisionBoxes.Length > 0) || b.BlockMaterial == EnumBlockMaterial.Leaves);
        }

        private bool Solid(IBlockAccessor ba, double x, double y, double z) => Solid(ba, (int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z), out _);

        private void Scan(double lx, double ly, double lz, long now)
        {
            IBlockAccessor ba = capi.World.BlockAccessor;
            tokens -= WorldFxRules.EchoRays;
            RaysCast += WorldFxRules.EchoRays;
            for (int i = 0; i < WorldFxRules.EchoRays; i++)
            {
                double az = i * (2 * Math.PI / WorldFxRules.EchoRays);
                double pitch = (i % 2 == 0 ? 3.0 : 8.0) * Math.PI / 180.0;
                double dx = Math.Cos(az) * Math.Cos(pitch), dy = Math.Sin(pitch), dz = Math.Sin(az) * Math.Cos(pitch);
                EchoSurface s = new EchoSurface { Azimuth = (float)(az * 180 / Math.PI) };
                for (double d = 2.0; d <= WorldFxRules.EchoScanRange; d += 1.0)
                {
                    double x = lx + dx * d, y = ly + dy * d, z = lz + dz * d;
                    int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
                    if (!Solid(ba, ix, iy, iz, out Block hit)) continue;
                    s.Range = (float)d;
                    s.X = lx + dx * (d - 0.5); s.Y = ly + dy * (d - 0.5); s.Z = lz + dz * (d - 0.5);
                    EnumBlockMaterial m = hit.BlockMaterial;
                    s.Foliage = WorldFxRules.IsFoliage(m);   // v052-trim: leaves only; wood (plank walls, log cabins, trunks) counts as a wall and needs the wall score like rock
                    s.Wall = WallScore(ba, ix, iy, iz);
                    break;
                }
                surfaces[i] = s;
            }
            scanned = true; scanX = lx; scanY = ly; scanZ = lz; scanAtMs = now;
        }

        /// <summary>How big and flat the surface around the hit block is: a patch +-6 blocks across and up/down along the surface; floors and ceilings do not echo.</summary>
        private float WallScore(IBlockAccessor ba, int hx, int hy, int hz)
        {
            // the surface normal: the sum of the directions of the open neighbours
            double nx = 0, ny = 0, nz = 0;
            if (!Solid(ba, hx + 1, hy, hz, out _)) nx += 1;
            if (!Solid(ba, hx - 1, hy, hz, out _)) nx -= 1;
            if (!Solid(ba, hx, hy + 1, hz, out _)) ny += 1;
            if (!Solid(ba, hx, hy - 1, hz, out _)) ny -= 1;
            if (!Solid(ba, hx, hy, hz + 1, out _)) nz += 1;
            if (!Solid(ba, hx, hy, hz - 1, out _)) nz -= 1;
            double nl = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (nl < 1e-6) return 0f;
            nx /= nl; ny /= nl; nz /= nl;
            if (Math.Abs(ny) > 0.93) return 0f;   // flat ground or a ceiling
            // in-surface axes: t1 horizontal, t2 up the slope
            double t1x = nz, t1z = -nx, tl = Math.Sqrt(t1x * t1x + t1z * t1z);
            if (tl < 1e-6) return 0f;
            t1x /= tl; t1z /= tl;
            double t2x = ny * t1z, t2y = nz * t1x - nx * t1z, t2z = -ny * t1x;   // cross(n, t1) with t1 = (t1x, 0, t1z)
            double cx = hx + 0.5, cy = hy + 0.5, cz = hz + 0.5;
            int horiz = 0, vert = 0;
            double[] offs = { -6, -3, 3, 6 };
            for (int k = 0; k < 4; k++)
            {
                double o = offs[k];
                if (SolidBehind(ba, cx + t1x * o, cy, cz + t1z * o, nx, ny, nz)) horiz++;
                if (SolidBehind(ba, cx + t2x * o, cy + t2y * o, cz + t2z * o, nx, ny, nz)) vert++;
            }
            return Math.Min(horiz, vert) / 4f;
        }

        /// <summary>Solid at the point, or 1.5 / 3 blocks behind it (into the surface): tolerant of bumps in a rock face.</summary>
        private bool SolidBehind(IBlockAccessor ba, double x, double y, double z, double nx, double ny, double nz)
            => Solid(ba, x, y, z) || Solid(ba, x - nx * 1.5, y - ny * 1.5, z - nz * 1.5) || Solid(ba, x - nx * 3, y - ny * 3, z - nz * 3);

        // ------------------------------------------------------------------ playing

        private bool Schedule(EchoPlan p, int cls, long now)
        {
            int slot = -1;
            for (int i = 0; i < voiceEnd.Length; i++) if (voiceEnd[i] <= now) { slot = i; break; }
            if (slot < 0) return false;   // the voice budget is used up
            ArsenalClientConfig c = ArsenalClientConfig.Current;
            string path = WorldFxRules.EchoFiles[Math.Max(0, Math.Min(2, cls))];
            float vol = Math.Min(1f, p.Gain * c.WeaponVolume * c.GunshotVolume * SoundTuning.Factor(path));
            if (vol <= 0.004f) return false;   // inaudible: never takes a voice
            voiceEnd[slot] = now + p.DelayMs + 3500;   // v052-trim: reserved only for an echo that really plays
            float pitch = p.Pitch * (0.96f + (float)rand.NextDouble() * 0.08f);
            bool diffuse = p.Surface < 0;
            double ex = diffuse ? 0 : surfaces[p.Surface].X, ey = diffuse ? 0 : surfaces[p.Surface].Y, ez = diffuse ? 0 : surfaces[p.Surface].Z;
            capi.Event.RegisterCallback(_ => SafeRun.Guard(capi.Logger, "client.echoes", () => Play(path, ex, ey, ez, diffuse, vol, pitch)), Math.Max(1, p.DelayMs));
            return true;
        }

        private void Play(string path, double x, double y, double z, bool diffuse, float vol, float pitch)
        {
            if (capi.World?.Player?.Entity == null || capi.Settings.Int["soundLevel"] <= 0) return;
            AssetLocation loc = SoundUtil.Resolve(capi, path);
            if (loc == null) return;
            // no distance rolloff of its own (the gain already holds the whole reflected path): a reference distance beyond the scan range
            ILoadedSound s = capi.World.LoadSound(new SoundParams
            {
                Location = loc,
                Position = diffuse ? new Vec3f() : new Vec3f((float)x, (float)y, (float)z),
                RelativePosition = diffuse,
                ShouldLoop = false,
                DisposeOnFinish = true,
                SoundType = EnumSoundType.Sound,
                Range = 640f,
                ReferenceDistance = 600f,
                Volume = vol,
                Pitch = pitch,
            });
            s?.Start();
            if (ShotFeedback.Trace) capi.Logger.Notification("[ModernArsenal] echo voice: {0} volume {1:0.000} pitch {2:0.00} {3} -> {4}", path, vol, pitch, diffuse ? "diffuse (listener relative)" : "from " + x.ToString("0") + "," + y.ToString("0") + "," + z.ToString("0"), s == null ? "not loaded" : "started");
        }

        private void Report(double sx, double sy, double sz, double lx, double ly, double lz, int cls, bool suppressed, int n, int scheduled, bool rescanned)
        {
            log.Clear();
            double direct = WorldFxRules.Dist(sx, sy, sz, lx, ly, lz);
            log.Append("[ModernArsenal] echoes: listener ").Append(lx.ToString("0.0")).Append(',').Append(ly.ToString("0.0")).Append(',').Append(lz.ToString("0.0"))
               .Append(", shot ").Append(direct.ToString("0.0")).Append(" m away, ").Append(cls == 0 ? "pistol" : cls == 1 ? "rifle" : "heavy").Append(suppressed ? " suppressed" : "")
               .Append(rescanned ? ", rays cast (" + RaysCast + " so far)" : ", cached fan");
            int hits = 0;
            for (int i = 0; i < surfaces.Length; i++) if (surfaces[i].Range > 0) hits++;
            log.Append(": ").Append(hits).Append(" of ").Append(surfaces.Length).Append(" rays hit [");
            for (int i = 0; i < surfaces.Length; i++)
            {
                EchoSurface s = surfaces[i];
                log.Append(i > 0 ? "; " : "").Append(s.Azimuth.ToString("0")).Append("deg ");
                if (s.Range <= 0) log.Append("open");
                else log.Append(s.Range.ToString("0")).Append(" m wall ").Append(s.Wall.ToString("0.00")).Append(s.Foliage ? " foliage" : "");
            }
            log.Append("]. ").Append(n).Append(" echo(es), ").Append(scheduled).Append(" scheduled");
            for (int i = 0; i < n; i++)
            {
                EchoPlan p = plans[i];
                log.Append(i == 0 ? ": " : "; ");
                if (p.Surface < 0) log.Append("diffuse forest tail");
                else log.Append("surface ").Append(surfaces[p.Surface].Azimuth.ToString("0")).Append("deg ").Append(surfaces[p.Surface].Range.ToString("0")).Append(" m");
                log.Append(" path ").Append(p.PathM.ToString("0")).Append(" m delay ").Append(p.DelayMs).Append(" ms gain ").Append(p.Gain.ToString("0.000")).Append(" pitch ").Append(p.Pitch.ToString("0.00"));
            }
            capi.Logger.Notification("{0}", log.ToString());
        }
    }
}
