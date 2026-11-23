namespace ModernArsenal.Onboarding
{
    /// <summary>
    /// v06r-client UX "key tips once": which one-time tips exist, which of them show even with the default minimal HUD, and which
    /// language key holds each text. Pure, so it is unit tested (tests/ModernArsenal.Tests/TipPolicyTests.cs).
    /// </summary>
    internal static class TipPolicy
    {
        public static readonly string[] Ids = { "firearm", "grenade", "jam", "noammo", "bench", "rusted", "settings" };

        /// <summary>True when the tip is shown once even in the minimal HUD (HudTextFull off). Only the grenade hint stays full-HUD only.</summary>
        public static bool MinimalHud(string id) => id != "grenade";

        /// <summary>Language key (without the mod domain) of a tip's text; <paramref name="full"/> = the full text HUD is on.</summary>
        public static string TextKey(string id, bool full)
        {
            switch (id)
            {
                case "firearm": return full ? "tip-firearm" : "tip-firearm-start";
                case "noammo": return "tip-noammo-gun";
                default: return "tip-" + id;
            }
        }
    }
}
