using System;
using System.Globalization;
using System.Text;
using ModernArsenal.Config;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Builds the VTML stats panel text of the bench dialog.</summary>
    public static class GunStatsText
    {
        private const string Dim = "#b0b0b0";

        public static string Build(ItemStack gun, ItemStack kit, IWorldAccessor world)
        {
            var sb = new StringBuilder();
            if (gun == null)
            {
                sb.Append("<font color=\"" + Dim + "\">").Append(Lang.Get("modernarsenal:bench-no-gun")).Append("</font>");
                return sb.ToString();
            }

            FirearmStats cur = FirearmStats.Compute(gun, world);
            ItemStack bare = gun.Clone();
            bare.Attributes.RemoveAttribute(ArsenalAttr.Attach);
            FirearmStats bas = FirearmStats.Compute(bare, world);

            sb.Append("<strong>").Append(Escape(gun.GetName())).Append("</strong>\n");

            string pel = cur.Base.Pellets > 1 ? " x" + cur.Base.Pellets : "";
            Row(sb, "stat-damage", bas.Damage, cur.Damage, true, "0.0", pel);
            Row(sb, "stat-rpm", bas.Rpm, cur.Rpm, true, "0", "");
            Row(sb, "stat-mag", bas.MagSize, cur.MagSize, true, "0", "");
            Row(sb, "stat-hipspread", bas.HipSpread, cur.HipSpread, false, "0.0", "°");
            Row(sb, "stat-adsspread", bas.AdsSpread, cur.AdsSpread, false, "0.00", "°");
            Row(sb, "stat-recoil", bas.RecoilPitch, cur.RecoilPitch, false, "0.0", "°");
            // Realistic mode: the standard load's muzzle velocity (as the tooltip does); Range only means something for hitscan and launchers.
            Firearms.Ballistics.BallisticLoad std = cur.Base != null && !cur.Base.HasProjectile && ArsenalConfig.Current.RealisticBallistics ? Shared.Ballistics.StandardLoad(cur.Base.Caliber) : null;
            if (std != null && std.Valid)
                Row(sb, "stat-velocity", (float)Shared.Ballistics.MuzzleVelocity(cur.Base, std, bas.Suppressed), (float)Shared.Ballistics.MuzzleVelocity(cur.Base, std, cur.Suppressed), true, "0", " m/s");
            else
                Row(sb, "stat-range", bas.Range, cur.Range, true, "0", " m");
            Row(sb, "stat-zoom", bas.AdsZoom, cur.AdsZoom, true, "0.0", "x");
            Row(sb, "stat-noise", bas.NoiseRadius, cur.NoiseRadius, false, "0", " " + Lang.Get("modernarsenal:stat-unit-blocks"));   // same unit as the tooltip

            int max = gun.Collectible.GetMaxDurability(gun);
            int dur = gun.Collectible.GetRemainingDurability(gun);
            bool jammed = gun.Attributes.GetBool(ArsenalAttr.Jammed, false);
            bool durOn = ArsenalConfig.Current.EnableDurability;
            if (durOn)
            {
                string durCol = dur <= 0 ? MAItemAttachment.Bad : dur < max * 0.25f ? "#e0b050" : "#ffffff";
                // VTML drops a space between two font tags (even a no-break one), but keeps one between a closing tag and plain text:
                // the value's colour is the outer font, the dim label an inner one, so the space follows the label's closing tag
                sb.Append("<font color=\"" + durCol + "\"><font color=\"" + Dim + "\">").Append(Lang.Get("modernarsenal:stat-durability")).Append(":</font> ")
                  .Append(dur).Append(" / ").Append(max).Append("</font>");
            }
            if (durOn && dur <= 0) sb.Append("  <font color=\"" + MAItemAttachment.Bad + "\">").Append(Lang.Get("modernarsenal:hud-broken")).Append("</font>");
            else if (jammed) sb.Append(durOn ? "  " : "").Append("<font color=\"" + MAItemAttachment.Bad + "\">").Append(Lang.Get("modernarsenal:hud-jammed")).Append("</font>");

            if (gun.Attributes.GetBool(ArsenalAttr.Worn, false))
                sb.Append('\n').Append("<font color=\"#e0b050\">").Append(Lang.Get("modernarsenal:bench-worn")).Append("</font>");
            if (kit != null)
            {
                sb.Append('\n').Append("<font color=\"" + Dim + "\">")
                  .Append(Lang.Get("modernarsenal:kit-tt-uses", kit.Collectible.GetRemainingDurability(kit), kit.Collectible.GetMaxDurability(kit)))
                  .Append("</font>");
            }
            return sb.ToString();
        }

        private static void Row(StringBuilder sb, string key, float baseVal, float curVal, bool higherIsBetter, string fmt, string suffix)
        {
            sb.Append("<font color=\"" + Dim + "\">").Append(Lang.Get("modernarsenal:" + key)).Append(":</font> ");
            string b = baseVal.ToString(fmt, CultureInfo.InvariantCulture);
            string c = curVal.ToString(fmt, CultureInfo.InvariantCulture);
            if (Math.Abs(curVal - baseVal) < 0.0005f || b == c)
            {
                sb.Append(c).Append(suffix);
            }
            else
            {
                bool good = (curVal > baseVal) == higherIsBetter;
                sb.Append(b).Append(suffix).Append(" → ")
                  .Append("<font color=\"" + (good ? MAItemAttachment.Good : MAItemAttachment.Bad) + "\">").Append(c).Append(suffix).Append("</font>");
            }
            sb.Append('\n');
        }

        private static string Escape(string s)
        {
            return s?.Replace("<", "&lt;").Replace(">", "&gt;") ?? "";
        }
    }
}
