using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug
{
    /// <summary>
    /// What the test menu offers. Item lists are derived from the registered items (side independent), the creature list is a
    /// fixed table of vanilla entity codes (every one verified against assets/survival/entities; the server additionally checks
    /// each against the loaded entity types and only accepts codes from that table).
    /// </summary>
    public static class TestCatalog
    {
        public const string DummyCode = "modernarsenal:targetdummy";

        /// <summary>Test-menu creature codes in display order (threats first, then animals).</summary>
        public static readonly string[] Creatures =
        {
            "drifter-normal", "drifter-deep", "drifter-tainted", "drifter-corrupt", "drifter-nightmare", "drifter-double-headed",
            "locust-bronze", "locust-corrupt", "locust-corrupt-sawblade",
            "bowtorn-surface", "bowtorn-deep", "bowtorn-nightmare",
            "shiver-surface", "shiver-deep", "shiver-nightmare",
            "bell-normal",
            "wolf-eurasian-adult-male", "hyena-spotted-adult-male", "bear-brown-adult-male", "bear-polar-adult-male",
            "pig-eurasian-adult-male", "pig-warthog-adult-male", "sheep-bighorn-adult-male", "deer-whitetail-adult-male",
            "deer-moose-adult-male", "gazelle-thomson-adult-male", "chicken-hen", "fox-red-adult-male",
            "hare-european-adult-male", "raccoon-common-adult-male",
        };

        public static string CreatureLangKey(string code) => ArsenalIds.ModId + ":testmenu-creature-" + code;

        private static readonly string[] GunOrderTable =
        {
            "gun-m1911", "gun-m9", "gun-deagle", "gun-mp5", "gun-ump45", "gun-m4a1", "gun-ak47",
            "gun-scarh", "gun-r870", "gun-spas12", "gun-m40a3", "gun-barrett", "gun-m249", "gun-rpg7",
        };

        /// <summary>Calibers in a sensible display order (pistol to heavy to rocket).</summary>
        private static readonly string[] AmmoOrder = { "9mm", "45acp", "50ae", "556", "762x39", "762x51", "12ga", "50bmg", "rocket" };

        public static IEnumerable<Item> Guns(IWorldAccessor world) =>
            world.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && i.Code.Path.StartsWith(ArsenalIds.GunCodePrefix))
                .OrderBy(i => { int k = Array.IndexOf(GunOrderTable, i.Code.Path); return k < 0 ? 99 : k; })
                .ThenBy(i => i.Code.Path);

        public static IEnumerable<Item> Ammo(IWorldAccessor world) =>
            world.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && i.Code.Path.StartsWith("ammo-"))
                .OrderBy(i => { string rest = i.Code.Path.Substring(5); int dash = rest.IndexOf('-'); int k = Array.IndexOf(AmmoOrder, dash < 0 ? rest : rest.Substring(0, dash)); return (k < 0 ? 99 : k) * 10 + (dash < 0 ? 0 : AmmoTypes.OrderIndex(rest.Substring(dash + 1))); });

        public static IEnumerable<Item> Attachments(IWorldAccessor world) =>
            world.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && i.Code.Path.StartsWith(ArsenalIds.AttachmentCodePrefix))
                .OrderBy(i => i.Code.Path);

        /// <summary>True for the codes the GiveItem op accepts: this mod's guns, ammo, attachments, grenades, gun kit and bench, plus the vanilla linen sack.</summary>
        public static bool IsGiveable(AssetLocation code)
        {
            if (code == null) return false;
            if (code.Domain == "game" && code.Path == "linensack") return true;
            if (code.Domain != ArsenalIds.ModId) return false;
            string p = code.Path;
            return p.StartsWith(ArsenalIds.GunCodePrefix) || p.StartsWith("ammo-") || p.StartsWith(ArsenalIds.AttachmentCodePrefix)
                || p.StartsWith("grenade-") || p == "gunkit" || p.StartsWith("gunsmithbench-")
                || p.StartsWith("steeltarget-") || p == "geltarget" || p == "melontarget";   // gore targets (W4)
        }
    }
}
