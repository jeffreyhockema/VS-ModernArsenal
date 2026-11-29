using System.Collections.Concurrent;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// DESIGN section 9b sound rule: item JSON lists base names without a wildcard. If "&lt;path&gt;.ogg" exists play it,
    /// otherwise play "&lt;path&gt;*" (VS picks a random numbered variant, e.g. m4a1-fire1..3).
    /// The "sounds" asset category is Universal, so the check works on the server too. Results are cached.
    /// </summary>
    public static class SoundUtil
    {
        private static readonly ConcurrentDictionary<string, AssetLocation> cache = new ConcurrentDictionary<string, AssetLocation>();
        private static readonly AssetLocation None = new AssetLocation("modernarsenal", "__none__");

        /// <summary>"modernarsenal:sounds/weapon/m4a1-fire" -> playable location, or null for null/empty input or missing files.</summary>
        public static AssetLocation Resolve(ICoreAPI api, string path) => Resolve(api, path, true);

        /// <param name="warn">false: a missing file is expected (optional component sounds such as magout-rifle) and is not logged.</param>
        public static AssetLocation Resolve(ICoreAPI api, string path, bool warn)
        {
            if (string.IsNullOrEmpty(path) || api == null) return null;
            AssetLocation res = cache.GetOrAdd(path, p => Lookup(api, p, warn));
            return ReferenceEquals(res, None) ? null : res;
        }

        public static void ClearCache() { cache.Clear(); variants.Clear(); }

        // ---------------------------------------------------------------- v052-loudset: layered playback (sound test above 100 %)

        private static readonly ConcurrentDictionary<string, int> variants = new ConcurrentDictionary<string, int>();

        /// <summary>A wildcard location ("...m4a1-fire*") -> one concrete numbered file ("...m4a1-fire2"), picked at random among the
        /// existing numbered variants; any other location is returned unchanged.</summary>
        public static AssetLocation Concrete(ICoreAPI api, AssetLocation loc, System.Random rand)
        {
            if (loc == null || api == null || !loc.Path.EndsWith("*")) return loc;
            string basePath = loc.Path.Substring(0, loc.Path.Length - 1);
            int n = variants.GetOrAdd(loc.Domain + ":" + basePath, _ =>
            {
                int c = 0;
                while (c < 64 && api.Assets.Exists(new AssetLocation(loc.Domain, basePath + (c + 1) + ".ogg"))) c++;
                return c;
            });
            return n == 0 ? loc : new AssetLocation(loc.Domain, basePath + (1 + (rand ?? new System.Random()).Next(n)));
        }

        /// <summary>
        /// v052-loudset: plays <paramref name="loc"/> at <paramref name="volume"/>. A single voice cannot exceed volume 1, so when a
        /// sound-test gain above 100 % (<paramref name="factor"/> &gt; 1, session active) pushes the volume over 1, the sound plays as
        /// <see cref="SoundTuning.Voices"/> identical voices: one concrete variant file (the wildcard resolved once), one pitch, the same
        /// position, started together, each at volume / n ("layered preview", approximate). Otherwise exactly the plain
        /// <c>PlaySoundAt</c> call. Works on both sides (on the server the voices go out as n sound packets).
        /// </summary>
        public static void PlayLayeredAt(IWorldAccessor world, AssetLocation loc, double x, double y, double z, IPlayer exceptPlayer,
            bool randomizePitch, float range, float volume, float factor)
        {
            if (loc == null || world == null) return;
            if (!SoundTuning.Active || factor <= 1.0001f || volume <= 1.0001f)
            {
                world.PlaySoundAt(loc, x, y, z, exceptPlayer, randomizePitch, range, volume);
                return;
            }
            PlayVoices(world, loc, x, y, z, exceptPlayer, randomizePitch ? (float)world.Rand.NextDouble() * 0.5f + 0.75f : 1f, range, volume);
        }

        /// <summary>As <see cref="PlayLayeredAt(IWorldAccessor, AssetLocation, double, double, double, IPlayer, bool, float, float, float)"/> with a fixed pitch.</summary>
        public static void PlayLayeredAt(IWorldAccessor world, AssetLocation loc, double x, double y, double z, IPlayer exceptPlayer,
            float pitch, float range, float volume, float factor)
        {
            if (loc == null || world == null) return;
            if (!SoundTuning.Active || factor <= 1.0001f || volume <= 1.0001f)
            {
                world.PlaySoundAt(loc, x, y, z, exceptPlayer, pitch, range, volume);
                return;
            }
            PlayVoices(world, loc, x, y, z, exceptPlayer, pitch, range, volume);
        }

        private static void PlayVoices(IWorldAccessor world, AssetLocation loc, double x, double y, double z, IPlayer exceptPlayer, float pitch, float range, float volume)
        {
            int n = SoundTuning.Voices(volume);
            float per = SoundTuning.VoiceVolume(volume, n);
            AssetLocation file = Concrete(world.Api, loc, world.Rand);
            for (int i = 0; i < n; i++) world.PlaySoundAt(file, x, y, z, exceptPlayer, pitch, range, per);
            SoundTuning.Layered?.Invoke(SoundTuning.Key(loc), file.ToString(), n, per);
        }

        /// <summary>
        /// v052-loudset: a direct <c>PlaySoundAt</c> of a sound that is not resolved through <see cref="PlayAt"/> (vanilla block / effect
        /// sounds, holster, rack, bench, tripod): applies the sound-test gain and layers above 100 %. Outside a session the plain call.
        /// </summary>
        public static void PlayTunedAt(IWorldAccessor world, AssetLocation loc, double x, double y, double z, IPlayer exceptPlayer,
            bool randomizePitch, float range, float volume)
        {
            if (loc == null || world == null) return;
            float f = SoundTuning.Factor(loc);
            PlayLayeredAt(world, loc, x, y, z, exceptPlayer, randomizePitch, range, volume * f, f);
        }

        /// <summary>As the other overload, with a fixed pitch.</summary>
        public static void PlayTunedAt(IWorldAccessor world, AssetLocation loc, double x, double y, double z, IPlayer exceptPlayer,
            float pitch, float range, float volume)
        {
            if (loc == null || world == null) return;
            float f = SoundTuning.Factor(loc);
            PlayLayeredAt(world, loc, x, y, z, exceptPlayer, pitch, range, volume * f, f);
        }

        /// <summary>The entity overload (the engine plays it at half the selection box height).</summary>
        public static void PlayTunedAt(IWorldAccessor world, AssetLocation loc, Entity at, IPlayer exceptPlayer, bool randomizePitch, float range, float volume)
        {
            if (loc == null || world == null || at == null) return;
            float f = SoundTuning.Factor(loc);
            volume *= f;
            if (!SoundTuning.Active || f <= 1.0001f || volume <= 1.0001f) { world.PlaySoundAt(loc, at, exceptPlayer, randomizePitch, range, volume); return; }
            double dy = at.SelectionBox != null ? at.SelectionBox.Y2 / 2f : 0;
            PlayLayeredAt(world, loc, at.Pos.X, at.Pos.InternalY + dy, at.Pos.Z, exceptPlayer, randomizePitch, range, volume, f);
        }

        private static AssetLocation Lookup(ICoreAPI api, string path, bool warn)
        {
            if (path.EndsWith("*")) return new AssetLocation(path);

            var loc = new AssetLocation(path);
            var file = new AssetLocation(loc.Domain, loc.Path + ".ogg");
            if (api.Assets.Exists(file)) return loc;

            // Numbered variants: "<path>1.ogg" ... -> wildcard.
            var first = new AssetLocation(loc.Domain, loc.Path + "1.ogg");
            if (api.Assets.Exists(first)) return new AssetLocation(loc.Domain, loc.Path + "*");

            if (warn) api.Logger.Warning("[ModernArsenal] Sound not found: {0} (no .ogg and no numbered variants)", path);
            return None;
        }

        /// <summary>
        /// Plays a sound at a position. On the server pass <paramref name="exceptPlayer"/> = the shooter: the shooter's client plays
        /// its own copy instantly (prediction), everyone else in range receives it from the server.
        /// </summary>
        public static void PlayAt(IWorldAccessor world, string path, double x, double y, double z, IPlayer exceptPlayer = null,
            float range = 32f, float volume = 1f, bool randomizePitch = true)
        {
            AssetLocation loc = Resolve(world?.Api, path);
            if (loc == null) return;
            // Client side: the player's WeaponVolume option scales every gun sound (the server never plays them, see GunSoundPacket),
            // GunshotVolume (v051-loud) the shots and explosions on top.
            if (world.Side == EnumAppSide.Client) volume *= ClientVolume(path);
            float factor = SoundTuning.Factor(path);   // v052-soundtest: live gain of the sound test (1 unless a session is active)
            volume *= factor;
            if (volume <= 0.001f) return;
            PlayLayeredAt(world, loc, x, y, z, exceptPlayer, randomizePitch, range, volume, factor);   // v052-loudset: above 100 % as layered voices
        }

        // ---------------------------------------------------------------- v052-gunfire: gunfire with an explicit distance curve

        /// <summary>What one gunfire play did (sound-test trace and the AutoShot proof): layer, the played voices and their SoundParams.</summary>
        public sealed class GunfireTraceInfo
        {
            public string Layer, Path;
            public double Distance;
            public int Voices;
            public float VolumePerVoice;
            public Audio.GunAcoustics.GunfireCurve Curve;
            /// <summary>The first voice as the engine loaded it (its Params are the SoundParams OpenAL got); null when skipped.</summary>
            public Vintagestory.API.Client.ILoadedSound Sound;
            public string Skipped;
        }

        /// <summary>Observer of every gunfire play (set by a sound-test session; null otherwise).</summary>
        public static System.Action<GunfireTraceInfo> GunfireTrace;

        /// <summary>
        /// v052-gunfire, CLIENT: plays a gunfire sound (close shot, suppressed shot, distant layer) on its stretched distance curve
        /// (<see cref="Audio.GunAcoustics.Curve"/>). PlaySoundAt cannot do it: its only knob is the range, which sets the rolloff, the
        /// reference distance and the cut-off together. Here the voice is loaded with SoundParams Range (rolloff ln 100 / ln Range, as
        /// before), ReferenceDistance (old reference x 10/3) and the mod skips it beyond the curve's end, as the engine skips a PlaySoundAt
        /// beyond its range. Otherwise as <see cref="PlayAt"/>: WeaponVolume x GunshotVolume, the sound-test gain with layered voices above
        /// 100 %, the engine's random pitch (0.75..1.25), the sound slider at 0 plays nothing, under water the engine's low-pass.
        /// </summary>
        public static void PlayGunfireAt(Vintagestory.API.Client.ICoreClientAPI capi, string path, double x, double y, double z,
            Audio.GunAcoustics.GunfireCurve curve, float volume, bool randomizePitch, string layer)
        {
            if (capi?.World?.Player?.Entity == null) return;
            AssetLocation loc = Resolve(capi, path);
            if (loc == null) return;
            volume *= ClientVolume(path);
            float factor = SoundTuning.Factor(path);
            volume *= factor;
            var info = GunfireTrace == null ? null : new GunfireTraceInfo { Layer = layer, Path = path, Curve = curve };
            var me = capi.World.Player.Entity;
            double dx = me.Pos.X - x, dy = me.Pos.InternalY + me.LocalEyePos.Y - y, dz = me.Pos.Z - z;
            double d = System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (info != null) info.Distance = d;
            string skip = volume <= 0.001f ? "volume 0" : d > curve.End ? "beyond the curve end" : capi.Settings.Int["soundLevel"] <= 0 ? "sound level 0" : null;
            if (skip != null) { if (info != null) { info.Skipped = skip; GunfireTrace?.Invoke(info); } return; }

            int n = SoundTuning.Active && factor > 1.0001f ? SoundTuning.Voices(volume) : 1;
            float per = n > 1 ? SoundTuning.VoiceVolume(volume, n) : System.Math.Min(1f, volume);
            AssetLocation file = n > 1 ? Concrete(capi, loc, capi.World.Rand) : loc;   // one voice: the engine picks the variant, as PlaySoundAt does
            float pitch = randomizePitch ? (float)capi.World.Rand.NextDouble() * 0.5f + 0.75f : 1f;
            float lowPass = EyesInWater(capi) ? Audio.HearingClient.VanillaUnderwaterLowPass : 1f;
            Vintagestory.API.Client.ILoadedSound first = null;
            try
            {
                for (int i = 0; i < n; i++)
                {
                    Vintagestory.API.Client.ILoadedSound s = capi.World.LoadSound(new Vintagestory.API.Client.SoundParams
                    {
                        Location = file,
                        Position = new Vintagestory.API.MathTools.Vec3f((float)x, (float)y, (float)z),
                        RelativePosition = false,
                        ShouldLoop = false,
                        DisposeOnFinish = true,
                        SoundType = EnumSoundType.Sound,
                        Range = curve.Range,
                        ReferenceDistance = curve.ReferenceDistance,
                        Volume = per,
                        Pitch = pitch,
                        LowPassFilter = lowPass,
                    });
                    s?.Start();
                    first ??= s;
                }
            }
            catch (System.Exception e) { capi.Logger.Warning("[ModernArsenal] Gunfire sound failed: {0}", e.Message); return; }
            if (n > 1) SoundTuning.Layered?.Invoke(SoundTuning.Key(loc), file.ToString(), n, per);
            if (info != null) { info.Voices = n; info.VolumePerVoice = per; info.Sound = first; GunfireTrace?.Invoke(info); }
        }

        /// <summary>As the engine's EyesInWaterDepth() &gt; 0: a water block at the camera (eye) position.</summary>
        private static bool EyesInWater(Vintagestory.API.Client.ICoreClientAPI capi)
        {
            try
            {
                Entity e = capi.World.Player.Entity;
                var pos = new Vintagestory.API.MathTools.BlockPos((int)System.Math.Floor(e.Pos.X), (int)System.Math.Floor(e.Pos.InternalY + e.LocalEyePos.Y), (int)System.Math.Floor(e.Pos.Z));
                string lc = capi.World.BlockAccessor.GetBlock(pos, BlockLayersAccess.Fluid)?.LiquidCode;
                return lc == "water" || lc == "seawater" || lc == "saltwater";
            }
            catch (System.Exception) { return false; }
        }

        /// <summary>
        /// v051-loud: true for the sounds the GunshotVolume option scales: gunshots (`-fire`, `suppressed-*`, `distant-*`) and blasts
        /// (`explosive/explosion`, `explosive/flashbang`). Reloads, handling, casings, impacts and UI ticks are not blasts.
        /// </summary>
        public static bool IsBlast(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            int slash = path.LastIndexOf('/');
            string name = slash >= 0 ? path.Substring(slash + 1) : path;
            if (path.IndexOf("/weapon/", System.StringComparison.Ordinal) >= 0 || path.StartsWith("weapon/", System.StringComparison.Ordinal))
                return name.IndexOf("-fire", System.StringComparison.Ordinal) >= 0 || name.StartsWith("suppressed-", System.StringComparison.Ordinal)
                    || name.StartsWith("distant-", System.StringComparison.Ordinal);
            if (path.IndexOf("/explosive/", System.StringComparison.Ordinal) >= 0 || path.StartsWith("explosive/", System.StringComparison.Ordinal))
                return name.StartsWith("explosion", System.StringComparison.Ordinal) || name.StartsWith("flashbang", System.StringComparison.Ordinal);
            return false;
        }

        /// <summary>v052-gunfire: true for gunfire (the weapon/ fire, suppressed and distant shots), which plays on the stretched distance curve.</summary>
        public static bool IsGunfire(string path) => IsBlast(path) && (path.IndexOf("/weapon/", System.StringComparison.Ordinal) >= 0 || path.StartsWith("weapon/", System.StringComparison.Ordinal));

        /// <summary>Client volume factor of a Modern Arsenal sound: WeaponVolume, times GunshotVolume for blasts (<see cref="IsBlast"/>).</summary>
        public static float ClientVolume(string path)
        {
            Config.ArsenalClientConfig c = Config.ArsenalClientConfig.Current;
            return IsBlast(path) ? c.WeaponVolume * c.GunshotVolume : c.WeaponVolume;
        }

        /// <summary>
        /// Client only: a non-positional (listener-relative) UI sound such as the hitmarker tick. Scaled by <c>volume</c> and the
        /// WeaponVolume option; fire and forget.
        /// </summary>
        public static void PlayUi(Vintagestory.API.Client.ICoreClientAPI capi, string path, float volume)
        {
            AssetLocation loc = Resolve(capi, path);
            if (loc == null) return;
            float factor = SoundTuning.Factor(path);
            volume *= Config.ArsenalClientConfig.Current.WeaponVolume * factor;   // v052-soundtest
            if (volume <= 0.001f) return;
            try
            {
                // v052-loudset: above 100 % (sound-test gain) as n identical voices of one concrete file
                int n = SoundTuning.Active && factor > 1.0001f ? SoundTuning.Voices(volume) : 1;
                AssetLocation file = n > 1 ? Concrete(capi, loc, capi.World.Rand) : loc;
                float per = n > 1 ? SoundTuning.VoiceVolume(volume, n) : volume;
                var voices = new Vintagestory.API.Client.ILoadedSound[n];
                for (int i = 0; i < n; i++)
                    voices[i] = capi.World.LoadSound(new Vintagestory.API.Client.SoundParams
                    {
                        Location = file,
                        ShouldLoop = false,
                        RelativePosition = true,
                        Position = new Vintagestory.API.MathTools.Vec3f(),
                        DisposeOnFinish = true,
                        SoundType = EnumSoundType.Sound,
                        Volume = per,
                        Range = 8f,
                    });
                foreach (Vintagestory.API.Client.ILoadedSound s in voices) s?.Start();
                if (n > 1) SoundTuning.Layered?.Invoke(SoundTuning.Key(loc), file.ToString(), n, per);
            }
            catch (System.Exception e) { capi.Logger.Warning("[ModernArsenal] UI sound failed: {0}", e.Message); }
        }
    }
}
