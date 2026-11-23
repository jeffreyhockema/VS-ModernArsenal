using System.Globalization;
using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using ModernArsenal.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Launchers
{
    /// <summary>v06-launchers: tooltip lines of the M79, of an M4A1 with an M203, and of the 40 mm rounds.</summary>
    public static class LauncherTooltip
    {
        private static string L(string key, params object[] args) => Lang.Get("modernarsenal:" + key, args);

        /// <summary>The lobbed-grenade line (blast, radius, arming distance) from the entity's data.</summary>
        public static string GrenadeLine(IWorldAccessor world)
        {
            var at = world?.GetEntityType(new AssetLocation(LauncherIds.EntityCode))?.Attributes;
            float dmg = (at?["blastDamage"].AsFloat(26f) ?? 26f) * ArsenalConfig.Current.Launchers.DamageMult * ArsenalConfig.Current.ExplosionDamageMult * ArsenalConfig.Current.GlobalDamageMult;
            float r = at?["blastInjureRadius"].AsFloat(5f) ?? 5f;
            LauncherConfig lc = ArsenalConfig.Current.Launchers;
            CultureInfo ci = CultureInfo.InvariantCulture;
            return L("tooltip-40mm-he", dmg.ToString("0.#", ci), r.ToString("0.#", ci), lc.ArmingMinM.ToString("0", ci), lc.ArmingMaxM.ToString("0", ci));
        }

        /// <summary>Gun tooltip (after the loaded line): the M79's leaf sight and HE line, the M203's state on a host gun.</summary>
        public static void AppendGun(ItemStack stack, FirearmProps p, StringBuilder dsc, IWorldAccessor world)
        {
            if (LauncherIds.IsLauncherCaliber(p.Caliber))
            {
                if (LauncherUtil.FiresGrenade(stack, p, world)) dsc.AppendLine(GrenadeLine(world));
                dsc.AppendLine(L("tooltip-leaf", LauncherUtil.LeafRange(stack, false), LeafSight.Min, LeafSight.Max));
                dsc.AppendLine(L("tooltip-leaf-he"));   // v06r-gorebal BAL-1: buckshot ignores the leaf
                dsc.AppendLine(L("tooltip-40mm-noreload"));
                return;
            }
            if (!LauncherUtil.HasGl(stack, world)) return;
            var a = stack.Attributes;
            string state = GlRounds.Loaded(a) > 0 ? L("tooltip-gl-loaded", AmmoTypes.Tag(world, LauncherIds.Caliber, GlRounds.LoadedType(a))) : L("tooltip-gl-empty");
            dsc.AppendLine(L("tooltip-gl-fitted", state));
        }
    }
}
