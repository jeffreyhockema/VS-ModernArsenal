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
            if (LoudSet && api.Side == EnumAppSide.Client)   // v052-loudset: A/B test of the loud gunshot set (sound-test session only)
            {
                string lp = LoudPath(path);
                if (lp != null)
                {
                    AssetLocation l = cache.GetOrAdd(lp, p => LookupLoud(api, p));
                    if (!ReferenceEquals(l, None)) return l;
                }
            }
            AssetLocation res = cache.GetOrAdd(path, p => Lookup(api, p, warn));
            return ReferenceEquals(res, None) ? null : res;
        }

        public static void ClearCache() { cache.Clear(); variants.Clear(); }

        // ---------------------------------------------------------------- v052-loudset: set B and layered playback

        /// <summary>
        /// v052-loudset: true while a sound-test session plays the experimental loud gunshot set B (client only, set by
        /// <c>SoundTestClient</c>). Then a weapon sound (sounds folder weapon/NAME of this mod) resolves to weapon/loud/NAME when
        /// that file (or its numbered variants) exists; everything else, and every sound outside a session, plays set A.
        /// </summary>
        public static volatile bool LoudSet;

        public const string LoudFolder = "loud/";

        /// <summary>
        /// "modernarsenal:sounds/weapon/m4a1-fire" -> "modernarsenal:sounds/weapon/loud/m4a1-fire" (a trailing "*" is kept). Null for
        /// paths of other domains (or without one), outside sounds/weapon/, in a sub-folder of it, or already in loud/.
        /// </summary>
        public static string LoudPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int colon = path.IndexOf(':');
            if (colon <= 0 || path.Substring(0, colon) != ArsenalIds.ModId) return null;
            const string weapon = "sounds/weapon/";
            string p = path.Substring(colon + 1);
            if (!p.StartsWith(weapon, System.StringComparison.Ordinal)) return null;
            string rest = p.Substring(weapon.Length);
            if (rest.Length == 0 || rest.IndexOf('/') >= 0) return null;
            return ArsenalIds.ModId + ":" + weapon + LoudFolder + rest;
        }

        private static AssetLocation LookupLoud(ICoreAPI api, string path)
        {
            string p = path.TrimEnd('*');
            var loc = new AssetLocation(p);
            if (!path.EndsWith("*") && api.Assets.Exists(new AssetLocation(loc.Domain, loc.Path + ".ogg"))) return loc;
            if (api.Assets.Exists(new AssetLocation(loc.Domain, loc.Path + "1.ogg"))) return new AssetLocation(loc.Domain, loc.Path + "*");
            return None;
        }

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
