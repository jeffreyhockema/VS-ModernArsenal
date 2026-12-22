using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Server;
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
        internal static readonly string[] OurCodes =
        {
            FirearmClient.HotkeyReload, FirearmClient.HotkeyFireMode, FirearmClient.HotkeyAmmoType, FirearmClient.HotkeyInspect, TestMenuIds.Hotkey,
            Debug.Client.SoundTestClient.HkPanel, Debug.Client.SoundTestClient.HkVolUp, Debug.Client.SoundTestClient.HkVolDown,   // v052-soundtest
            Debug.Client.SoundTestClient.HkNextSound, Debug.Client.SoundTestClient.HkPrevTest, Debug.Client.SoundTestClient.HkNextTest,
            FirearmClient.HotkeyBayonet,   // v06-bayonet (added at integration: V must report clashes too)
            Holster.HolsterClient.Hotkey,   // v06-holster
            FirearmClient.HotkeyZeroUp, FirearmClient.HotkeyZeroDown,   // v06r-client CLI-14 / UI-8: the adjustable-optic zero keys
            Config.GuiDialogClientConfig.Hotkey,   // v06r-integration: the settings dialog key (v06r-config; unbound by default, so it clashes only once bound)
        };

        /// <summary>v06r-integration: our keys that act at any time, not only while a firearm is held (they get their own conflict text).</summary>
        internal static bool ActsAlways(string code) => code == TestMenuIds.Hotkey || code == Config.GuiDialogClientConfig.Hotkey || code == Debug.Client.SoundTestClient.HkPanel;

        /// <summary>
        /// review-2026-12: the five keys that act only while a sound-test session runs (not while holding a firearm). They get their own conflict
        /// text, and players without the gamemode privilege (who can never start a session) are not told about them at all.
        /// </summary>
        internal static bool IsSoundTestSessionKey(string code) =>
            code == Debug.Client.SoundTestClient.HkVolUp || code == Debug.Client.SoundTestClient.HkVolDown || code == Debug.Client.SoundTestClient.HkNextSound
            || code == Debug.Client.SoundTestClient.HkPrevTest || code == Debug.Client.SoundTestClient.HkNextTest;

        public struct Clash
        {
            public string OurCode, OtherCode, OtherName, Key;
            /// <summary>v06r-client CLI-14: the other key is one of ours too (two Modern Arsenal keys on the same key).</summary>
            public bool OtherIsOurs;
        }

        /// <summary>A hotkey's mapping, reduced to what decides a clash. Pure data so the comparison is unit tested.</summary>
        internal struct Binding
        {
            public string Code;
            public int KeyCode;
            public bool Ctrl, Alt, Shift;
            public bool Same(Binding o) => KeyCode > 0 && KeyCode == o.KeyCode && Ctrl == o.Ctrl && Alt == o.Alt && Shift == o.Shift;   // v06r-integration: 0 = GlKeys.Unknown (unbound) never clashes
        }

        /// <summary>Pure clash search: ours against every other binding, and ours against each other (each pair once).</summary>
        internal static List<Clash> FindPure(IList<Binding> ours, IList<Binding> others)
        {
            var result = new List<Clash>();
            for (int i = 0; i < ours.Count; i++)
            {
                if (ours[i].KeyCode <= 0) continue;   // v06r-integration: unbound (GlKeys.Unknown = 0, e.g. the settings key)
                for (int j = i + 1; j < ours.Count; j++)
                    if (ours[i].Same(ours[j])) result.Add(new Clash { OurCode = ours[i].Code, OtherCode = ours[j].Code, OtherName = ours[j].Code, OtherIsOurs = true });
                foreach (Binding o in others)
                    if (ours[i].Same(o)) result.Add(new Clash { OurCode = ours[i].Code, OtherCode = o.Code, OtherName = o.Code });
            }
            return result;
        }

        /// <summary>All clashes right now (our hotkey vs. any other registered hotkey with the same key and modifiers).</summary>
        public static List<Clash> Find(ICoreClientAPI capi)
        {
            var ours = new HashSet<string>(OurCodes);
            var mine = new List<Binding>();
            var keyText = new Dictionary<string, string>();
            bool soundTester = capi.World?.Player?.HasPrivilege(Privilege.gamemode) == true;   // review-2026-12
            foreach (string code in OurCodes)
            {
                if (!soundTester && IsSoundTestSessionKey(code)) continue;
                KeyCombination m = capi.Input.GetHotKeyByCode(code)?.CurrentMapping;
                if (m == null || m.KeyCode <= 0) continue;   // v06r-integration: unbound
                mine.Add(new Binding { Code = code, KeyCode = m.KeyCode, Ctrl = m.Ctrl, Alt = m.Alt, Shift = m.Shift });
                keyText[code] = m.ToString();
            }
            var others = new List<Binding>();
            var names = new Dictionary<string, string>();
            foreach (KeyValuePair<string, HotKey> kv in capi.Input.HotKeys)
            {
                HotKey other = kv.Value;
                if (other == null || ours.Contains(kv.Key)) continue;
                KeyCombination m = other.CurrentMapping;
                if (m == null) continue;
                others.Add(new Binding { Code = kv.Key, KeyCode = m.KeyCode, Ctrl = m.Ctrl, Alt = m.Alt, Shift = m.Shift });
                names[kv.Key] = DisplayName(other);
            }
            List<Clash> result = FindPure(mine, others);
            for (int i = 0; i < result.Count; i++)
            {
                Clash c = result[i];
                c.Key = keyText[c.OurCode];
                if (c.OtherIsOurs) c.OtherName = Lang.Get(capi.Input.GetHotKeyByCode(c.OtherCode)?.Name ?? c.OtherCode);
                else c.OtherName = names[c.OtherCode];
                result[i] = c;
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
                // v06r-client CLI-14: our own clashes and the holster key (which also acts without a gun) get their own texts
                if (c.OtherIsOurs) print(Lang.Get("modernarsenal:keyconflict-own", c.Key, ourName, c.OtherName));
                else if (c.OurCode == Holster.HolsterClient.Hotkey) print(Lang.Get("modernarsenal:keyconflict-holster", c.Key, c.OtherName, ourName));
                else if (IsSoundTestSessionKey(c.OurCode)) print(Lang.Get("modernarsenal:keyconflict-soundtest", c.Key, c.OtherName, ourName));   // review-2026-12
                else if (ActsAlways(c.OurCode)) print(Lang.Get("modernarsenal:keyconflict-always", c.Key, c.OtherName, ourName));   // v06r-integration: F8 and the settings key
                else print(Lang.Get("modernarsenal:keyconflict", c.Key, c.OtherName, ourName));
            }
        }

        private static string Hash(List<Clash> clashes)
        {
            if (clashes.Count == 0) return "";
            var parts = new List<string>();
            foreach (Clash c in clashes) parts.Add(c.OurCode + "|" + c.OtherCode + "|" + c.Key);   // (a pre-0.6r hash differs once: the zero keys and own clashes are new)
            parts.Sort(StringComparer.Ordinal);
            using (SHA1 sha = SHA1.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join(";", parts))));
        }
    }
}
