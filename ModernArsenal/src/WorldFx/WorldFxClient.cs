using System;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using ModernArsenal.Audio;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.WorldFx
{
    /// <summary>
    /// v052-world, CLIENT: the entry points of the "world reacts" pack. A shot's visuals (the muzzle blast on the ground and the bird flush) run
    /// from <see cref="OnShot"/> on every client (the shooter's prediction and <c>ShotFxPacket</c> for the others); the terrain echoes run from the
    /// sound a client hears (<see cref="OnOwnShotHeard"/>, <see cref="OnRemoteShotHeard"/>). Everything is guarded: nothing throws into the shot code.
    /// </summary>
    public static class WorldFxClient
    {
        private const string Ctx = "client.worldfx";
        private static ICoreClientAPI api;
        private static MuzzleBlast blast;
        private static BirdFlush birds;
        private static TerrainEchoes echoes;

        public static BirdFlush Birds => birds;
        public static TerrainEchoes Echoes => echoes;
        public static MuzzleBlast Blast => blast;

        private static void Ensure(ICoreClientAPI capi)
        {
            if (ReferenceEquals(api, capi)) return;
            Reset();
            api = capi;
            blast = new MuzzleBlast(capi);
            birds = new BirdFlush(capi);
            echoes = new TerrainEchoes(capi);
            capi.Event.LeaveWorld += Reset;
        }

        private static void Reset()
        {
            birds?.Dispose();
            blast = null; birds = null; echoes = null; api = null;
        }

        /// <summary>A shot was fired at <paramref name="muzzle"/> pointing along <paramref name="dir"/> (own or observed).</summary>
        public static void OnShot(ICoreClientAPI capi, FirearmProps props, bool suppressed, Vec3d muzzle, Vec3d dir)
        {
            if (capi == null || props == null || muzzle == null) return;
            SafeRun.Guard(capi.Logger, Ctx, () =>
            {
                Ensure(capi);
                blast.OnShot(muzzle, dir, WorldFxRules.BlastPower(props.Category, props.Caliber, props.HasProjectile, suppressed));
                birds.OnShot(muzzle, GunAcoustics.RingLoudness(props.Category, props.Caliber, props.HasProjectile), suppressed);
            });
        }

        /// <summary>A launcher with a backblast (the RPG-7) was fired from <paramref name="launchPoint"/> along <paramref name="dir"/>.</summary>
        public static void OnBackblast(ICoreClientAPI capi, Vec3d launchPoint, Vec3d dir)
        {
            if (capi == null || launchPoint == null) return;
            SafeRun.Guard(capi.Logger, Ctx, () => { Ensure(capi); blast.Backblast(launchPoint, dir); });
        }

        /// <summary>The player's own shot (the sound was started right at the muzzle).</summary>
        public static void OnOwnShotHeard(ICoreClientAPI capi, FirearmProps props, bool suppressed, Vec3d muzzle)
        {
            if (capi == null || props == null || muzzle == null) return;
            SafeRun.Guard(capi.Logger, Ctx, () =>
            {
                Ensure(capi);
                int cls = (int)GunAcoustics.ClassOf(props.Category, props.Caliber, props.HasProjectile);
                echoes.OnShotHeard(muzzle.X, muzzle.Y, muzzle.Z, cls, GunAcoustics.RingLoudness(props.Category, props.Caliber, props.HasProjectile), suppressed);
            });
        }

        /// <summary>Another player's shot whose sound reached this client (<paramref name="audibility"/> is what <c>HearingClient.PlayShot</c> played).</summary>
        public static void OnRemoteShotHeard(ICoreClientAPI capi, GunSoundPacket pkt, ShotAudibility audibility)
        {
            if (capi == null || pkt == null || audibility == ShotAudibility.Silent || !SoundUtil.IsGunfire(pkt.Path)) return;
            SafeRun.Guard(capi.Logger, Ctx, () =>
            {
                Ensure(capi);
                bool suppressed = pkt.Ring <= 0f;
                int cls = WorldFxRules.EchoClass(pkt.DistantPath, pkt.Ring, pkt.Path, suppressed);
                echoes.OnShotHeard(pkt.X, pkt.Y, pkt.Z, cls, suppressed ? 0.3f : pkt.Ring, suppressed);
            });
        }
    }
}
