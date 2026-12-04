using System;
using System.Collections.Generic;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using ModernArsenal.Config;
using ModernArsenal.Firearms.Net;
using ModernArsenal.Shared;

namespace ModernArsenal.Audio
{
    /// <summary>
    /// v06-audio, CLIENT: everything the player hears of other people's (and their own) gunfire beyond the plain sound:
    /// <list type="bullet">
    /// <item>distant variants and the speed-of-sound delay for far remote shots (<see cref="OnGunSound"/>),</item>
    /// <item>ear ringing in enclosed spaces with adaptation (<see cref="OnLoudShot"/>), for the shooter and for players close to the muzzle,</item>
    /// <item>a short muffle of the other game sounds (<see cref="MuffleFor"/>), also used by the flashbang.</item>
    /// </list>
    /// Main thread only. All state is client-session local; nothing is written to the game settings, so a crash cannot leave anything behind.
    /// </summary>
    public static class HearingClient
    {
        /// <summary>Remote shots ring the ears only this close to the muzzle (blocks): "standing close in the same enclosed space".</summary>
        public const float RingRadius = 6f;
        public const string RingSound = "modernarsenal:sounds/weapon/ear-ring";
        /// <summary>Low-pass amount (0 = dead, 1 = none) for the muffle. NOTE: the engine shares ONE filter object whose strength is set by the first caller of SetLowPassfiltering in the process (vanilla underwater uses 0.06); we only switch it on and off per sound.</summary>
        private const float MuffleLowPass = VanillaUnderwaterLowPass;   // v06r-client CLI-6: the shared filter takes the gain of its FIRST caller, so use vanilla's value: it is then identical whoever creates it
        /// <summary>The gain vanilla sets on every sound while the eyes are under water (SystemSoundEngine).</summary>
        internal const float VanillaUnderwaterLowPass = 0.06f;
        private const string Ctx = "hearing";

        private static ICoreClientAPI api;
        private static readonly EarAdaptation adapt = new EarAdaptation();
        private static readonly EnclosureProbe probe = new EnclosureProbe();
        private static ILoadedSound ring;
        private static long muffleUntilMs;
        private static bool muffling;
        private static readonly Dictionary<ILoadedSound, float> muffled = new Dictionary<ILoadedSound, float>();
        private static FieldInfo activeSoundsField;
        private static bool activeSoundsLooked, muffleUnavailable;

        private static void Ensure(ICoreClientAPI capi)
        {
            if (ReferenceEquals(api, capi)) return;
            api = capi;
            adapt.Reset();
            ring = null;
            muffling = false;
            muffled.Clear();
            capi.Event.RegisterGameTickListener(OnTick, SafeRun.ErrorHandler(capi.Logger, Ctx), 100);
            capi.Event.LeaveWorld += Reset;
        }

        private static void Reset()
        {
            adapt.Reset();
            StopRing();
            if (muffling) EndMuffle();
            api = null;   // v06r-client CLI-8: do not keep the old world's client graph alive; Ensure re-binds on the next sound
        }

        // ------------------------------------------------------------------ remote gun sounds (distance, delay, ring)

        /// <summary>Handles a gun sound packet: close or distant variant by the listener's own distance, delayed by the speed of sound.</summary>
        public static void OnGunSound(ICoreClientAPI capi, GunSoundPacket pkt)
        {
            if (pkt == null) return;
            Ensure(capi);
            double d = ListenerDistance(capi, pkt.X, pkt.Y, pkt.Z);
            ShotPlayback heard = PlayShot(capi, pkt, d, false);
            WorldFx.WorldFxClient.OnRemoteShotHeard(capi, pkt, heard);   // v052-world: terrain echoes of a shot the player hears (v052-trim: timed from the delay used)
            if (pkt.Ring > 0f && d <= RingRadius) OnLoudShot(capi, pkt.Ring);
        }

        /// <summary>Distance from the listener (the camera at the player's eyes) to a point.</summary>
        public static double ListenerDistance(ICoreClientAPI capi, double x, double y, double z)
        {
            EntityPlayer me = capi.World?.Player?.Entity;
            if (me == null) return 0;
            double dx = me.Pos.X - x, dy = me.Pos.InternalY + me.LocalEyePos.Y - y, dz = me.Pos.Z - z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// The sound part of a packet for a listener at <paramref name="d"/>: the layer choice and the playback. Gunfire (SoundUtil.IsGunfire:
        /// fire, suppressed and distant shots) plays on the v052-gunfire stretched curve (GunAcoustics.Curve: the level at 100 m is the old
        /// level at 30 m), the hand-over and the audible ends stretched alike, the distant layer trimmed per gun (hand-over step within 2 dB).
        /// Other packet sounds (explosions, flashbangs, handling) keep the plain PlaySoundAt with their range. <paramref name="forceDistant"/>:
        /// the sound test's preview of a distant variant (plays the distant layer at any distance). Also the sound test's preview path for
        /// gun sounds, so a preview equals gameplay. Returns what was played (v052-trim): the layer, the delay it was started after
        /// (<see cref="GunAcoustics.LayerDelayMs"/>: the close layer at once) and the direct sound's gain at the listener.
        /// </summary>
        public static ShotPlayback PlayShot(ICoreClientAPI capi, GunSoundPacket pkt, double d, bool forceDistant)
        {
            ArsenalClientConfig cfg = ArsenalClientConfig.Current;
            if (!SoundUtil.IsGunfire(pkt.Path))
            {
                float range = Math.Min(pkt.Range, 128f);   // the pre-v052 rule for every non-gunfire packet sound (blasts, flashbangs, handling)
                if (d > range) return ShotPlayback.Silent;
                SoundUtil.PlayAt(capi.World, pkt.Path, pkt.X, pkt.Y, pkt.Z, null, range, pkt.Volume, !pkt.FixedPitch);
                return new ShotPlayback(ShotAudibility.Close, 0, pkt.Volume);
            }
            float closeRange = Math.Min(pkt.Range, GunAcoustics.MaxCloseRange);
            GunAcoustics.GunfireCurve close = GunAcoustics.Curve(closeRange);
            bool distantOk = (cfg.DistantGunshotSounds || forceDistant) && pkt.NearRange > 0f && !string.IsNullOrEmpty(pkt.DistantPath);
            GunAcoustics.GunfireCurve far = GunAcoustics.Curve(Math.Min(pkt.DistantRange, GunAcoustics.MaxDistantRange), GunAcoustics.DistantTrimDb(pkt.Path));
            ShotAudibility a = forceDistant && distantOk ? ShotAudibility.Distant
                : GunAcoustics.Choose(d, close.End, distantOk ? GunAcoustics.HandOver(pkt.NearRange, closeRange) : 0f, distantOk ? far.End : 0f);
            if (a == ShotAudibility.Close)
            {
                SoundUtil.PlayGunfireAt(capi, pkt.Path, pkt.X, pkt.Y, pkt.Z, close, pkt.Volume, !pkt.FixedPitch, "close");
                return new ShotPlayback(a, 0, (float)(pkt.Volume * GunAcoustics.Gain(close, d)));   // the close layer starts at once, whatever the distance
            }
            if (a == ShotAudibility.Distant)
            {
                string path = pkt.DistantPath;
                float vol = pkt.Volume;
                double x = pkt.X, y = pkt.Y, z = pkt.Z;
                int delay = GunAcoustics.LayerDelayMs(a, d, pkt.SoundSpeed);
                if (delay <= 0) SoundUtil.PlayGunfireAt(capi, path, x, y, z, far, vol, true, "distant");
                else capi.Event.RegisterCallback(_ => SafeRun.Guard(capi.Logger, Ctx, () => SoundUtil.PlayGunfireAt(capi, path, x, y, z, far, vol, true, "distant, delayed " + delay + " ms")), delay);
                return new ShotPlayback(a, delay, (float)(vol * GunAcoustics.Gain(far, d)));
            }
            SoundUtil.GunfireTrace?.Invoke(new SoundUtil.GunfireTraceInfo { Layer = "silent", Path = pkt.Path, Distance = d, Curve = distantOk ? far : close, Skipped = "beyond the audible end" });
            return ShotPlayback.Silent;
        }

        // ------------------------------------------------------------------ ear ringing

        /// <summary>The player's own unsuppressed shot (call after the fire sound started).</summary>
        public static void OnOwnShot(ICoreClientAPI capi, FirearmProps props, FirearmStats stats)
        {
            if (props == null || stats == null || stats.Suppressed) return;
            OnLoudShot(capi, GunAcoustics.RingLoudness(props.Category, props.Caliber, props.HasProjectile));
        }

        /// <summary>
        /// A loud unsuppressed report next to the listener. Cheap checks first; the enclosure probe runs at most once per shot (and is
        /// cached for half a second), adaptation decides whether this shot rings and how strongly.
        /// </summary>
        public static void OnLoudShot(ICoreClientAPI capi, float loudness)
        {
            ArsenalClientConfig cfg = ArsenalClientConfig.Current;
            if (!cfg.EarRinging || cfg.EarRingingVolume <= 0.001f || loudness <= 0f) return;
            Ensure(capi);
            EntityPlayer me = capi.World?.Player?.Entity;
            if (me == null || !me.Alive) return;
            long nowMs = capi.ElapsedMilliseconds;
            float score = probe.Score(capi.World.BlockAccessor, me.Pos.X, me.Pos.InternalY + me.LocalEyePos.Y, me.Pos.Z, nowMs);
            if (!EnclosureScore.IsEnclosed(score)) return;
            float strength = adapt.OnShot(nowMs / 1000.0);   // registers the shot even when the ear is adapted: continuous fire keeps you used to it
            if (strength <= 0f) return;
            float vol = cfg.EarRingingVolume * strength * (0.25f + 0.75f * GameMath.Clamp(loudness, 0f, 1f)) * (0.6f + 0.4f * Math.Min(1f, score / 0.8f));
            PlayRing(vol);
            if (cfg.MuffleAudio && strength * loudness >= 0.4f) MuffleFor(capi, 0.5f + 1.0f * strength * loudness);
        }

        private static void PlayRing(float volume)
        {
            try
            {
                StopRing();
                ring = api.World.LoadSound(new SoundParams
                {
                    Location = new AssetLocation(RingSound),
                    ShouldLoop = false,
                    DisposeOnFinish = true,
                    Volume = GameMath.Clamp(volume * ModernArsenal.Shared.SoundTuning.Factor(RingSound), 0f, 1f),
                    Range = 16f,
                    Position = new Vec3f(),
                    RelativePosition = true,   // relative to the listener
                    SoundType = EnumSoundType.Sound
                });
                ring?.Start();
            }
            catch (Exception) { ring = null; }
        }

        private static void StopRing()
        {
            if (ring == null) return;
            try { ring.Stop(); ring.Dispose(); } catch (Exception) { }
            ring = null;
        }

        // ------------------------------------------------------------------ muffle
        //
        // VS has no public "duck all audio" call. What exists: ILoadedSound.SetLowPassfiltering(0..1) on a single sound (vanilla uses it for
        // "head under water": it switches a shared OpenAL low-pass filter on or off per source) and the engine's list of playing sounds,
        // ClientMain.ActiveSounds, which is internal. We read that list by reflection (cached, optional: if the field is gone in a future
        // version the muffle silently turns off) and switch the filter on for every playing sound for a second or two, re-applying to sounds
        // that start meanwhile and restoring each sound's previous value at the end (so vanilla's underwater state is not disturbed).
        // Nothing is stored in the settings: a crash cannot leave anything muffled, unlike the FOV zoom.

        /// <summary>Muffles the other game sounds for <paramref name="seconds"/> (max 5). Needs the MuffleAudio option.</summary>
        public static void MuffleFor(ICoreClientAPI capi, float seconds)
        {
            if (muffleUnavailable || !ArsenalClientConfig.Current.MuffleAudio || seconds <= 0f) return;
            Ensure(capi);
            long until = capi.ElapsedMilliseconds + (long)(Math.Min(seconds, 5f) * 1000f);
            if (muffling) { muffleUntilMs = Math.Max(muffleUntilMs, until); return; }
            muffling = true;
            muffleUntilMs = until;
            ApplyMuffle();
        }

        private static Queue<ILoadedSound> ActiveSounds()
        {
            if (!activeSoundsLooked)
            {
                activeSoundsLooked = true;
                try { activeSoundsField = api.World.GetType().GetField("ActiveSounds", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); }
                catch (Exception) { activeSoundsField = null; }
                if (activeSoundsField == null || !typeof(Queue<ILoadedSound>).IsAssignableFrom(activeSoundsField.FieldType))
                {
                    activeSoundsField = null;
                    muffleUnavailable = true;
                    api.Logger.Notification("[ModernArsenal] Sound muffle unavailable (engine sound list not found); ear ringing and flashbangs will not muffle other sounds.");
                }
            }
            return activeSoundsField?.GetValue(api.World) as Queue<ILoadedSound>;
        }

        private static bool Ours(ILoadedSound s)
        {
            string p = s.Params?.Location?.Path;
            return p != null && (p.Contains("ear-ring") || p.Contains("tinnitus"));
        }

        private static void ApplyMuffle()
        {
            Queue<ILoadedSound> q = ActiveSounds();
            if (q == null) { muffling = false; return; }
            foreach (ILoadedSound s in q)
            {
                if (s == null || s.IsDisposed || muffled.ContainsKey(s) || Ours(s)) continue;
                muffled[s] = s.Params.LowPassFilter;
                s.SetLowPassfiltering(MuffleLowPass);
            }
        }

        private static void EndMuffle()
        {
            muffling = false;
            // v06r-client CLI-6: restore by vanilla's rule (under water 0.06, else 1), not each sound's saved value, which is stale after a dive or a surfacing.
            bool submerged = false;
            try { submerged = api?.World?.Player?.Entity?.IsEyesSubmerged() ?? false; } catch (Exception) { }
            float restore = submerged ? VanillaUnderwaterLowPass : 1f;
            foreach (KeyValuePair<ILoadedSound, float> kv in muffled)
            {
                try { if (!kv.Key.IsDisposed) kv.Key.SetLowPassfiltering(restore); } catch (Exception) { }
            }
            muffled.Clear();
        }

        private static void OnTick(float dt)
        {
            if (!muffling) return;
            if (api.ElapsedMilliseconds >= muffleUntilMs) { EndMuffle(); return; }
            ApplyMuffle();
        }
    }
}
