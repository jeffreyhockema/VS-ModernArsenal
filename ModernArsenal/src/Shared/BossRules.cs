using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Util;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v06-smallwins: which creatures are bosses, for the server option <c>BossDamageMult</c> (all Modern Arsenal damage to a boss is
    /// scaled by it). The code patterns come from <c>config/bosses.json</c> (written by tools/datagen/gen-v06-smallwins.js from the vanilla
    /// entities that carry the "boss" tag plus the rare-storm bosses); built-in defaults when the file is missing. Results are cached per
    /// entity type.
    /// </summary>
    public static class BossRules
    {
        public const string ConfigPath = "config/bosses.json";
        public static readonly string[] DefaultPatterns = { "eidolon-*", "erel-*", "drifter-double-headed", "shiver-deepsplit" };

        private sealed class BossFile { public string[] patterns = Array.Empty<string>(); }

        private static string[] patterns = DefaultPatterns;
        private static readonly Dictionary<string, bool> cache = new Dictionary<string, bool>();

        /// <summary>Loads config/bosses.json (server start). Never throws.</summary>
        public static void Load(ICoreAPI api)
        {
            lock (cache)
            {
                cache.Clear();
                patterns = DefaultPatterns;
                try
                {
                    IAsset a = api?.Assets.TryGet(new AssetLocation(ArsenalIds.ModId, ConfigPath));
                    string[] p = a?.ToObject<BossFile>()?.patterns;
                    if (p != null && p.Length > 0) patterns = p;
                }
                catch (Exception e) { api?.Logger.Warning("[ModernArsenal] Could not read {0}: {1}", ConfigPath, e.Message); }
            }
        }

        /// <summary>Pure: does a creature code path ("eidolon-immobilized") match one of the patterns?</summary>
        public static bool Matches(string codePath, IEnumerable<string> pats)
        {
            if (string.IsNullOrEmpty(codePath) || pats == null) return false;
            foreach (string p in pats) if (!string.IsNullOrEmpty(p) && WildcardUtil.Match(p, codePath)) return true;
            return false;
        }

        public static bool IsBoss(Entity e)
        {
            string path = e?.Code?.Path;
            if (path == null) return false;
            lock (cache)
            {
                if (cache.TryGetValue(path, out bool b)) return b;
                return cache[path] = Matches(path, patterns);
            }
        }

        /// <summary>Damage multiplier for a target: <see cref="Config.ArsenalConfig.BossDamageMult"/> for bosses, else 1.</summary>
        public static float Mult(Entity e)
        {
            float m = Config.ArsenalConfig.Current.BossDamageMult;
            return m != 1f && IsBoss(e) ? m : 1f;
        }
    }
}
