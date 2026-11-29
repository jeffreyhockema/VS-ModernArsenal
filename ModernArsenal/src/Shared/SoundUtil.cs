using System.Collections.Concurrent;
using Vintagestory.API.Common;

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

        public static void ClearCache() => cache.Clear();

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
            volume *= SoundTuning.Factor(path);   // v052-soundtest: live gain of the sound test (1 unless a session is active)
            if (volume <= 0.001f) return;
            world.PlaySoundAt(loc, x, y, z, exceptPlayer, randomizePitch, range, volume);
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
            volume *= Config.ArsenalClientConfig.Current.WeaponVolume * SoundTuning.Factor(path);   // v052-soundtest
            if (volume <= 0.001f) return;
            try
            {
                Vintagestory.API.Client.ILoadedSound s = capi.World.LoadSound(new Vintagestory.API.Client.SoundParams
                {
                    Location = loc,
                    ShouldLoop = false,
                    RelativePosition = true,
                    Position = new Vintagestory.API.MathTools.Vec3f(),
                    DisposeOnFinish = true,
                    SoundType = EnumSoundType.Sound,
                    Volume = volume,
                    Range = 8f,
                });
                s?.Start();
            }
            catch (System.Exception e) { capi.Logger.Warning("[ModernArsenal] UI sound failed: {0}", e.Message); }
        }
    }
}
