using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using ModernArsenal.Audio;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms.Server
{
    /// <summary>v06-audio: the server half of "hearing and sound": distant gunshot fan-out and the enclosed-space noise radius.</summary>
    public partial class FirearmServer
    {
        private readonly EnclosureProbe noiseProbe = new EnclosureProbe();

        /// <summary>
        /// The fire sound for everyone except the shooter. One packet per listener carries the close sound, the distant variant and the
        /// ranges; the client picks by its own distance (and plays the distant one after the speed-of-sound delay). Unsuppressed shots reach
        /// DistantRangeMult times further (curve range cap 320 blocks, heard up to 640 on the v052-gunfire stretched curve); suppressed shots have no distant variant. Listeners are found with a squared
        /// distance test, no allocation beyond the target list.
        /// </summary>
        private void PlayShotRemote(string closePath, Vec3d origin, IServerPlayer shooter, FirearmProps props, FirearmStats stats, float range)
        {
            if (string.IsNullOrEmpty(closePath)) return;
            try
            {
                ArsenalConfig cfg = ArsenalConfig.Current;
                GunSoundClass cls = GunAcoustics.ClassOf(props.Category, props.Caliber, props.HasProjectile);
                GunSoundPacket pkt = ShotPacket(closePath, origin, props, stats.Suppressed, range, cfg, SoundUtil.Resolve(sapi, GunAcoustics.DistantPath(cls), false) != null);

                // v052-gunfire: everyone who can hear it on the stretched curve (GunAcoustics.AudibleEnd, at most 640 blocks) gets the packet
                float reach = GunAcoustics.AudibleEnd(Math.Max(pkt.DistantRange, Math.Min(range, GunAcoustics.MaxCloseRange)));
                float r2 = (reach + 4f) * (reach + 4f);
                var targets = new List<IServerPlayer>();
                foreach (IPlayer pl in sapi.World.AllOnlinePlayers)
                {
                    if (pl is not IServerPlayer sp || sp == shooter || sp.Entity == null) continue;
                    if (sp.ConnectionState != EnumClientState.Playing) continue;
                    if (sp.Entity.Pos.SquareDistanceTo(origin) <= r2) targets.Add(sp);
                }
                if (targets.Count == 0) return;
                channel.SendPacket(pkt, targets.ToArray());
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.gunsound", "Shot sound broadcast failed", e); }
        }

        /// <summary>
        /// The packet of a shot (pure; v052-gunfire: also the sound test's preview builds its shot with it, so a preview is the in-game
        /// path): the close sound and its range, and for an unsuppressed shot with a distant file the distant variant, its near range and
        /// its range (all in curve units; the client stretches them), the ear-ring loudness and the speed of sound.
        /// </summary>
        public static GunSoundPacket ShotPacket(string closePath, Vec3d origin, FirearmProps props, bool suppressed, float range, ArsenalConfig cfg, bool distantFileExists)
        {
            GunSoundClass cls = GunAcoustics.ClassOf(props.Category, props.Caliber, props.HasProjectile);
            string distantPath = null;
            float near = 0f, far = range;
            if (cfg.DistantGunshots && !suppressed && distantFileExists)
            {
                distantPath = GunAcoustics.DistantPath(cls);
                near = GunAcoustics.NearRange(range);
                far = GunAcoustics.DistantRange(range, cfg.DistantRangeMult);
                if (far <= near) { distantPath = null; near = 0f; far = range; }
            }
            return new GunSoundPacket
            {
                Path = closePath, X = origin.X, Y = origin.Y, Z = origin.Z, Range = range, Volume = 1f,
                NearRange = near, DistantPath = distantPath, DistantRange = far,
                Ring = suppressed ? 0f : GunAcoustics.RingLoudness(props.Category, props.Caliber, props.HasProjectile),
                SoundSpeed = cfg.SpeedOfSoundDelay ? GunAcoustics.SpeedOfSound : 0f,
            };
        }

        /// <summary>
        /// Noise radius after the enclosed-space rule: an unsuppressed shot fired in a cave, tunnel or small room carries
        /// EnclosedNoiseMult times further. Called inside the 0.5 s per-shooter noise throttle, so the world probe (at most about 190 block
        /// lookups, open sky exits at once) runs at most twice a second per shooter.
        /// </summary>
        private float EnclosedNoiseRadius(float radius, Vec3d origin, FirearmStats stats)
        {
            float mult = ArsenalConfig.Current.EnclosedNoiseMult;
            if (stats.Suppressed || !(mult > 1f)) return radius;
            try
            {
                float score = noiseProbe.Score(sapi.World.BlockAccessor, origin.X, origin.Y, origin.Z, Environment.TickCount64);
                return radius * EnclosureScore.NoiseMult(score, mult);
            }
            catch (Exception e) { SafeRun.Warn(sapi.Logger, "server.enclosure", "Enclosure probe failed", e); return radius; }
        }
    }
}
