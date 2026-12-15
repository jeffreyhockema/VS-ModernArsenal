using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Shared;

namespace ModernArsenal.Firearms
{
    /// <summary>Ammo item ("MAItemAmmo"): caliber + the guns that fire it in the tooltip.</summary>
    public class MAItemAmmo : Item
    {
        private string usedBy;

        /// <summary>Ammo type, armour tier and what the type changes (only lines that differ from the standard round).</summary>
        private static void AppendTypeInfo(ItemStack stack, string caliber, StringBuilder dsc, IWorldAccessor world)
        {
            string type = AmmoUtil.TypeOf(stack);
            AmmoProps a = AmmoProps.FromItem(stack.Collectible as Item, caliber, type);
            CultureInfo ci = CultureInfo.InvariantCulture;
            string L(string key, params object[] args) => Lang.Get("modernarsenal:" + key, args);
            if (a.LoadName.Length > 0 && a.V0 > 0) dsc.AppendLine(L("tooltip-ammoload", a.LoadName, a.V0, a.EnergyJ));   // "<load> - <v0> m/s - <energy> J" (data: loads.json)
            if (a.ClassRound) dsc.AppendLine(L("tooltip-simpleammo-fires"));   // v053-simpleammo: no load of its own; the armour tier is the gun's
            int caseTier = AmmoUtil.CaseTierOf(stack);
            if (caseTier > 0) dsc.AppendLine(L("tooltip-reloaded", L("casetier-" + caseTier)));
            dsc.AppendLine(L("tooltip-ammotype", a.Tag));
            if (!a.ClassRound) dsc.AppendLine(L("tooltip-ammotier", a.Tier));
            // realistic ballistics: damage follows the impact energy and construction, range the real flight; the hitscan multipliers do nothing (v0.500)
            bool hitscan = !Config.ArsenalConfig.Current.RealisticBallistics;
            if (hitscan && Math.Abs(a.DamageMult - 1f) > 0.01f) dsc.AppendLine(L("tooltip-ammodamage", a.DamageMult.ToString("0.##", ci)));
            if (Math.Abs(a.ArmouredMult - 1f) > 0.01f) dsc.AppendLine(L("tooltip-ammoarmoured", a.ArmouredMult.ToString("0.##", ci)));
            bool grenade = Launchers.LauncherIds.IsLauncherCaliber(caliber);   // v06-launchers: 40 mm rounds
            if (grenade)
            {
                if (Launchers.LauncherUtil.ProjectileOf(world, caliber, type) != null) dsc.AppendLine(Launchers.LauncherTooltip.GrenadeLine(world));
                dsc.AppendLine(L("tooltip-40mm-noreload"));
                if (a.Pellets > 1) dsc.AppendLine(L("tooltip-leaf-he"));   // v06r-gorebal BAL-1
            }
            if (type == CorrodedRounds.Type) dsc.AppendLine(L("tooltip-ammo-corroded", Math.Round(Config.ArsenalConfig.Current.CorrodedMisfireChance * 100f), Math.Round(a.DamageMult * 100f)));   // v07-bridge
            if (type == "bird") dsc.AppendLine(L("tooltip-ammo-smallgame"));   // v06r-gorebal: birdshot clarity
            if (a.Pellets == 1 && !grenade) dsc.AppendLine(L("tooltip-ammoslug"));
            if (hitscan && Math.Abs(a.RangeMult - 1f) > 0.01f) dsc.AppendLine(L("tooltip-ammorange", a.RangeMult.ToString("0.##", ci)));
            if (Math.Abs(a.SpreadMult - 1f) > 0.01f) dsc.AppendLine(L("tooltip-ammospread", a.SpreadMult.ToString("0.##", ci)));
            if (!a.Penetrates) dsc.AppendLine(L("tooltip-ammonopen"));
            if (a.Incendiary) dsc.AppendLine(L("tooltip-ammoincendiary"));
            if (a.BlackPowder) dsc.AppendLine(L("tooltip-ammo-blackpowder"));   // 0.510
            if (type != AmmoTypes.Fmj && !AmmoTypes.Enabled) dsc.AppendLine("<font color=\"#ff5040\">" + L("tooltip-ammodisabled") + "</font>");
        }

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            string caliber = AmmoUtil.CaliberOf(inSlot?.Itemstack);
            if (caliber == null) return;

            dsc.AppendLine(Lang.Get("modernarsenal:tooltip-caliber", FirearmClient.CaliberName(caliber)));
            string inactive = SimpleAmmoSystem.TooltipLine(this);   // v053-simpleammo: a round of the other ammo mode
            if (inactive != null) dsc.AppendLine("<font color=\"#ff9040\">" + inactive + "</font>");
            AppendTypeInfo(inSlot.Itemstack, caliber, dsc, world);

            SimpleAmmoRules sa = SimpleAmmoRules.Active;
            string built = usedBy;
            if (built == null)
            {
                // Built once: item list is static after load. A class round ("rifle") is fired by every gun of its class.
                bool classKey = sa != null && sa.IsClassKey(caliber);
                var names = new List<string>();
                foreach (Item item in world.Items)
                {
                    if (item is not MAItemFirearm) continue;
                    FirearmProps p = FirearmProps.FromCollectible(item);
                    if (!p.Valid) continue;
                    bool fires = classKey ? string.Equals(sa.ClassOf(p.Caliber)?.Key, caliber, System.StringComparison.OrdinalIgnoreCase) : string.Equals(p.Caliber, caliber, System.StringComparison.OrdinalIgnoreCase);
                    if (fires) names.Add(new ItemStack(item).GetName());
                }
                built = string.Join(", ", names);
                if (sa != null) usedBy = built;   // before the server's ammo mode is known the class rounds have no guns yet: try again later
            }
            if (built.Length > 0) dsc.AppendLine(Lang.Get("modernarsenal:tooltip-usedby", built));
        }
    }
}
