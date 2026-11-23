using System;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using ModernArsenal.Config;

namespace ModernArsenal.Debug
{
    public enum TestMenuModeKind { Off, Creative, Always }

    /// <summary>
    /// Who may use the test menu (config <c>TestMenuMode</c>): one check shared by the F8 hotkey, <c>/arsenal menu</c> and every server
    /// action. The gamemode privilege is always required on top (see <see cref="Check"/>). Works on both sides (IPlayer.WorldData).
    /// </summary>
    public static class TestMenuGate
    {
        /// <summary>
        /// Canonical spelling of a configured value ("off", "CREATIVE" ...). v06r-config (UI-1): anything unknown, empty or null means "Off"
        /// (fail closed; the default "Always" only applies when the key is missing, see ArsenalConfig.Sanitize, which also logs a warning).
        /// </summary>
        public static string Normalize(string value)
        {
            if (value != null)
            {
                string v = value.Trim();
                foreach (string n in Enum.GetNames(typeof(TestMenuModeKind)))
                    if (string.Equals(v, n, StringComparison.OrdinalIgnoreCase)) return n;
                if (string.Equals(v, "true", StringComparison.OrdinalIgnoreCase)) return "Creative";
                if (string.Equals(v, "false", StringComparison.OrdinalIgnoreCase)) return "Off";
            }
            return "Off";
        }

        /// <summary>True when <paramref name="value"/> is a spelling <see cref="Normalize"/> understands (Off, Creative, Always, true, false; any case).</summary>
        public static bool IsKnown(string value)
        {
            if (value == null) return false;
            string v = value.Trim();
            foreach (string n in Enum.GetNames(typeof(TestMenuModeKind)))
                if (string.Equals(v, n, StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(v, "false", StringComparison.OrdinalIgnoreCase);
        }

        public static TestMenuModeKind Mode(ArsenalConfig cfg)
        {
            Enum.TryParse(Normalize(cfg?.TestMenuMode), true, out TestMenuModeKind m);
            return m;
        }

        /// <summary>Null when the player may use the test menu now, otherwise the lang key (without domain) explaining why not.</summary>
        public static string Check(IPlayer player, ArsenalConfig cfg)
        {
            if (player == null) return "testmenu-noperm";
            if (!player.HasPrivilege(Privilege.gamemode)) return "testmenu-noperm";
            switch (Mode(cfg))
            {
                case TestMenuModeKind.Off: return "testmenu-disabled";
                case TestMenuModeKind.Creative:
                    return player.WorldData?.CurrentGameMode == EnumGameMode.Creative ? null : "testmenu-creative-only";
                default: return null;
            }
        }
    }
}
