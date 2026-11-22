using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using ModernArsenal.Debug;
using ModernArsenal.Firearms.Client;

namespace ModernArsenal.Onboarding
{
    /// <summary>
    /// CLIENT. After joining, compares the key mapping of every Modern Arsenal hotkey with every other registered hotkey (vanilla and
    /// other mods) and prints one chat line per clash, telling the player how to rebind. A clash set is reported once: its hash is
    /// stored per player in the tips file, so a relog with the same clashes stays quiet and a new clash is reported again.
    /// Our handlers pass the key through when no gun is held, so a clash only matters while holding a firearm. Hotkeys that a mod
    /// implements with raw key events (not registered in <c>Input.HotKeys</c>, e.g. a "hold R" radial menu) cannot be detected.
    /// </summary>
    public static class KeyConflicts
    {
        private static readonly string[] OurCodes =
        {
            FirearmClient.HotkeyReload, FirearmClient.HotkeyFireMode, FirearmClient.HotkeyAmmoType, FirearmClient.HotkeyInspect, TestMenuIds.Hotkey,
            FirearmClient.HotkeyBayonet,   // v06-bayonet (added at integration: V must report clashes too)
            Holster.HolsterClient.Hotkey,   // v06-holster
        };

        public struct Clash
        {
            public string OurCode, OtherCode, OtherName, Key;
        }

        /// <summary>All clashes right now (our hotkey vs. any other registered hotkey with the same key and modifiers).</summary>
        public static List<Clash> Find(ICoreClientAPI capi)
        {
            var result = new List<Clash>();
            var ours = new HashSet<string>(OurCodes);
            foreach (string code in OurCodes)
            {
                KeyCombination mine = capi.Input.GetHotKeyByCode(code)?.CurrentMapping;
                if (mine == null || mine.KeyCode < 0) continue;
                foreach (KeyValuePair<string, HotKey> kv in capi.Input.HotKeys)
                {
                    HotKey other = kv.Value;
                    if (other == null || ours.Contains(kv.Key)) continue;
                    KeyCombination m = other.CurrentMapping;
                    if (m == null || m.KeyCode != mine.KeyCode || m.Ctrl != mine.Ctrl || m.Alt != mine.Alt || m.Shift != mine.Shift) continue;
                    result.Add(new Clash { OurCode = code, OtherCode = kv.Key, OtherName = DisplayName(other), Key = mine.ToString() });
                }
            }
            return result;
        }

        private static string DisplayName(HotKey k)
        {
            string name = string.IsNullOrEmpty(k.Name) ? k.Code : k.Name;
            string translated = Lang.Get(name);
            return string.IsNullOrEmpty(translated) ? name : translated;
        }

        /// <summary>Reports clashes (once per distinct clash set). <paramref name="print"/> shows a chat line, <paramref name="save"/> persists the hash.</summary>
        public static void CheckOnce(ICoreClientAPI capi, PlayerTips state, Action<string> print, Action save)
        {
            List<Clash> clashes = Find(capi);
            string hash = Hash(clashes);
            if (hash == state.ConflictHash) return;
            state.ConflictHash = hash;
            save();
            foreach (Clash c in clashes)
            {
                string ourName = Lang.Get(capi.Input.GetHotKeyByCode(c.OurCode)?.Name ?? c.OurCode);
                capi.Logger.Notification("[ModernArsenal] Hotkey conflict: [{0}] {1} and {2} ({3})", c.Key, c.OurCode, c.OtherCode, c.OtherName);
                print(Lang.Get("modernarsenal:keyconflict", c.Key, c.OtherName, ourName));
            }
        }

        private static string Hash(List<Clash> clashes)
        {
            if (clashes.Count == 0) return "";
            var parts = new List<string>();
            foreach (Clash c in clashes) parts.Add(c.OurCode + "|" + c.OtherCode + "|" + c.Key);
            parts.Sort(StringComparer.Ordinal);
            using (SHA1 sha = SHA1.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join(";", parts))));
        }
    }
}
