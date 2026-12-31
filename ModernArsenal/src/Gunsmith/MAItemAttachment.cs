using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ModernArsenal.Shared;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace ModernArsenal.Gunsmith
{
    /// <summary>Gun attachment: tooltip lists slot, compatible categories and modifiers.</summary>
    public class MAItemAttachment : Item
    {
        internal const string Good = "#7fd35f";
        internal const string Bad = "#e0624f";

        public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
        {
            base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
            AttachmentProps p = AttachmentProps.FromCollectible(this);
            if (!p.Valid) return;

            dsc.AppendLine();
            string eraLine = Shared.EraSystem.TooltipLine(this);   // v052-era
            if (eraLine != null) dsc.AppendLine("<font color=\"#e0b050\">" + eraLine + "</font>");
            dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-slot", Lang.Get("modernarsenal:attach-slot-" + p.Slot)));

            if (p.CompatibleGuns != null && p.CompatibleGuns.Length > 0)   // v06-bayonet: fits particular guns only
            {
                var gunNames = new List<string>();
                foreach (string g in p.CompatibleGuns) gunNames.Add(Lang.Get("modernarsenal:item-gun-" + g));
                dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-guns", string.Join(", ", gunNames)));
            }
            else if (p.Compatible != null && p.Compatible.Length > 0)
            {
                var names = new List<string>();
                foreach (string c in p.Compatible) names.Add(Lang.Get("modernarsenal:gun-category-" + c));
                dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-compat", string.Join(", ", names)));
            }
            if (p.ExcludeGuns != null && p.ExcludeGuns.Length > 0)   // 0.520: the laser does not fit the 1920s-30s guns
            {
                var notNames = new List<string>();
                foreach (string g in p.ExcludeGuns) notNames.Add(Lang.Get("modernarsenal:item-gun-" + g));
                dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-notguns", string.Join(", ", notNames)));
            }

            if (p.HasAdsZoom) dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-zoom", p.AdsZoom.ToString("0.#", CultureInfo.InvariantCulture)));
            if (p.ScopeOverlay) dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-overlay"));
            if (p.Suppressed) dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-suppressed"));
            if (p.Laser) dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-laser"));
            if (p.Bayonet != null)   // v06-bayonet
                dsc.AppendLine(Lang.Get("modernarsenal:attach-tt-bayonet",
                    p.Bayonet.Damage.ToString("0.0", CultureInfo.InvariantCulture), p.Bayonet.Reach.ToString("0.0", CultureInfo.InvariantCulture), p.Bayonet.CooldownSec.ToString("0.0", CultureInfo.InvariantCulture)));

            Mod(dsc, "attach-tt-hipspread", p.HipSpreadMult, false);
            Mod(dsc, "attach-tt-adsspread", p.AdsSpreadMult, false);
            Mod(dsc, "attach-tt-recoil", p.RecoilMult, false);
            if (p.MagSizes != null)   // v0.700: the real size for every gun it fits
            {
                var sizes = new List<string>();
                foreach (KeyValuePair<string, int> s in p.MagSizes) sizes.Add(Lang.Get("modernarsenal:item-gun-" + s.Key) + " " + s.Value.ToString(CultureInfo.InvariantCulture));
                dsc.AppendLine("<font color=\"" + Good + "\">" + Lang.Get("modernarsenal:attach-tt-magsizes", string.Join(", ", sizes)) + "</font>");
            }
            else Mod(dsc, "attach-tt-mag", p.MagMult, true);
            Mod(dsc, "attach-tt-reload", p.ReloadMult, false);   // v0.700: the drum never said it reloads slower
            Mod(dsc, "attach-tt-noise", p.NoiseMult, false);
            Mod(dsc, "attach-tt-damage", p.DamageMult, true);
            Mod(dsc, "attach-tt-range", p.RangeMult, true);
            Mod(dsc, "attach-tt-adstime", p.AdsTimeMult, false);
        }

        private static void Mod(StringBuilder dsc, string key, float mult, bool higherIsBetter)
        {
            if (Math.Abs(mult - 1f) < 0.005f) return;
            float pct = (mult - 1f) * 100f;
            bool good = (pct > 0) == higherIsBetter;
            string val = (pct > 0 ? "+" : "") + pct.ToString("0", CultureInfo.InvariantCulture) + "%";
            dsc.AppendLine("<font color=\"" + (good ? Good : Bad) + "\">" + Lang.Get("modernarsenal:" + key, val) + "</font>");
        }
    }
}
