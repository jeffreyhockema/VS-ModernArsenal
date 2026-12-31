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

        /// <summary>Guns in display order: pistols, SMGs, rifles, battle rifles, hunting guns, shotguns, sniper rifles, machine guns, launchers. review-2026-12: all of them (a unit test checks every gun item is listed).</summary>
        internal static readonly string[] GunOrderTable =
        {
            "gun-m1911", "gun-tt33", "gun-m9", "gun-sw27", "gun-deagle",
            "gun-mp40", "gun-mp5", "gun-ppsh", "gun-thompson", "gun-ump45",
            "gun-m4a1", "gun-ak47",
            "gun-scarh", "gun-garand", "gun-kar98k", "gun-mosin", "gun-smle",
            "gun-marlin39a", "gun-marlin336", "gun-model70",
            "gun-r870", "gun-spas12", "gun-win21", "gun-sawnoff",
            "gun-m40a3", "gun-svd", "gun-barrett",
            "gun-bar", "gun-lewis", "gun-mg42", "gun-m249",
            "gun-m79", "gun-rpg7",
        };

        /// <summary>Calibers in a sensible display order (pistol to rifle to heavy to rocket; the Simple Ammo classes after their group). review-2026-12: every caliber (a unit test checks).</summary>
        internal static readonly string[] AmmoOrder =
        {
            "22lr", "9mm", "762x25", "45acp", "357", "50ae", "pistol",
            "556", "762x39", "3030", "762x51", "3006", "303", "762x54r", "792x57", "rifle",
            "12ga", "50bmg", "40mm", "rocket",
        };

        public static IEnumerable<Item> Guns(IWorldAccessor world) =>
            world.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && i.Code.Path.StartsWith(ArsenalIds.GunCodePrefix))
                .OrderBy(i => { int k = Array.IndexOf(GunOrderTable, i.Code.Path); return k < 0 ? 99 : k; })
                .ThenBy(i => i.Code.Path);

        public static IEnumerable<Item> Ammo(IWorldAccessor world) =>
            world.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && (i.Code.Path.StartsWith("ammo-") || i.Code.Path.StartsWith(CorrodedRounds.ItemPrefix)))   // v07-bridge: + the corroded rounds, after the standard ones
                .OrderBy(i => i.Code.Path.StartsWith(CorrodedRounds.ItemPrefix) ? 1 : 0)
                .ThenBy(i => { string rest = i.Code.Path.Substring(i.Code.Path.IndexOf('-') + 1); int dash = rest.IndexOf('-'); int k = Array.IndexOf(AmmoOrder, dash < 0 ? rest : rest.Substring(0, dash)); return (k < 0 ? 99 : k) * 100 + (dash < 0 ? 0 : AmmoTypes.OrderIndex(rest.Substring(dash + 1))); });   // review-2026-12: x100 (AmmoTypes.Order has 16 entries; x10 let a caliber's late types sort into the next caliber)

        public static IEnumerable<Item> Attachments(IWorldAccessor world) =>
            world.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && i.Code.Path.StartsWith(ArsenalIds.AttachmentCodePrefix))
                .OrderBy(i => i.Code.Path);

        /// <summary>Gun parts shown in the test menu's Parts tab: every gunpart variant, the rusted parts and the gun kit.</summary>
        public static IEnumerable<Item> Parts(IWorldAccessor world)
        {
            var parts = world.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && (i.Code.Path.StartsWith("gunpart-") || i.Code.Path.StartsWith("rustedpart-")));
            return parts.OrderBy(i => PartRank(i.Code.Path)).ThenBy(i => i.Code.Path);
        }

        private static readonly string[] PartOrder =
        {
            "gunpart-barrelshort", "gunpart-barrellong", "gunpart-barrelheavy", "gunpart-receiversmall", "gunpart-receiverlarge",
            "gunpart-mechanism", "gunpart-launchtube", "gunpart-stock", "gunpart-grip", "gunpart-lens", "rustedpart-",
        };

        private static int PartRank(string path)
        {
            for (int i = 0; i < PartOrder.Length; i++) if (path.StartsWith(PartOrder[i], StringComparison.Ordinal)) return i;
            return PartOrder.Length;
        }

        /// <summary>Misc items for the Misc tab: handloading tools and components, spent casings, rusted guns, the gun rack.</summary>
        public static IEnumerable<Item> MiscItems(IWorldAccessor world) =>
            world.Items.Where(i => i?.Code != null && i.Code.Domain == ArsenalIds.ModId && IsMiscPath(i.Code.Path))
                .OrderBy(i => i.Code.Path.StartsWith("rustedgun-") ? 1 : 0).ThenBy(i => i.Code.Path);

        public static bool IsMiscPath(string p) =>
            p.StartsWith("rustedgun-") || p.StartsWith("casing-") || p.StartsWith("hull-") || p.StartsWith("primer") || p == "primingcompound"
            || p == "bulletmould" || p == "reloadingpress"
            || p == "crudepress" || p == "blackpowder" || p.StartsWith("casedie-");   // 0.510: crude press, black powder, case dies

        /// <summary>True for the codes the GiveItem op accepts: this mod's guns, ammo, attachments, grenades, gun kit and bench, gun parts, rusted parts and guns, handloading items, gun rack, plus the vanilla linen sack, blasting powder and lead bits (handloading inputs).</summary>
        public static bool IsGiveable(AssetLocation code)
        {
            if (code == null) return false;
            if (code.Domain == "game" && (code.Path == "linensack" || code.Path == "blastingpowder" || code.Path == "metalbit-lead")) return true;   // + handloading inputs
            if (code.Domain != ArsenalIds.ModId) return false;
            string p = code.Path;
            return p.StartsWith(ArsenalIds.GunCodePrefix) || p.StartsWith("ammo-") || p.StartsWith(CorrodedRounds.ItemPrefix) || p.StartsWith(ArsenalIds.AttachmentCodePrefix)
                || p.StartsWith("grenade-") || p == "gunkit" || p.StartsWith("gunsmithbench-")
                || p.StartsWith("gunpart-") || p.StartsWith("rustedpart-") || IsMiscPath(p) || p.StartsWith("gunrack-")   // parts + misc tabs
                || p.StartsWith("steeltarget-") || p == "geltarget" || p == "melontarget"   // gore targets (W4)
                || p == "gunsling" || p == "gunholster"   // v06-holster
                || p.StartsWith("tripod-");   // v06-tripod: M192 tripod (gear tab)
        }
    }
}
