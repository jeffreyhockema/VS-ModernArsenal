using System;
using System.Collections.Generic;
using ModernArsenal.Config;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.GameContent;

namespace ModernArsenal.Shared
{
    /// <summary>
    /// v0.700, CLIENT: the handbook shows only the rounds, cases, dies and primers this world uses. The items of the other ammo mode get no page, links to
    /// them open the page of the item that takes their place, and the guide pages that name calibers start with a note about the mode.
    /// The special loads and corroded rounds are left out the same way in a world without special ammunition.
    /// Both settings come from the world config (<see cref="SimpleAmmoRules.ActiveKey"/>, <see cref="ArsenalConfig.SpecialAmmoActiveKey"/>), which the client
    /// has before the handbook is built.
    /// </summary>
    public class SimpleAmmoHandbook : ModSystem
    {
        private const string LinkProtocol = "handbook", LinkPrefix = LinkProtocol + "://";
        private static readonly HashSet<string> NotePagesOn = new HashSet<string> { "modernarsenal-guide", "modernarsenal-ammo", "modernarsenal-handloading" };
        private static readonly HashSet<string> NotePagesOff = new HashSet<string> { "modernarsenal-ammo" };
        /// <summary>The guide pages that describe special loads or corroded rounds.</summary>
        private static readonly HashSet<string> NotePagesNoSpecial = new HashSet<string> { "modernarsenal-guide", "modernarsenal-ammo", "modernarsenal-handloading", "modernarsenal-rusted", "modernarsenal-hunting" };

        private ICoreClientAPI capi;
        private SimpleAmmoRules rules;
        private bool special = true;

        public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Client;

        public override void StartClientSide(ICoreClientAPI api)
        {
            capi = api;
            api.Event.BlockTexturesLoaded += Apply;   // items are there, the handbook (LevelFinalize) is not
            ModSystemSurvivalHandbook book = api.ModLoader.GetModSystem<ModSystemSurvivalHandbook>();
            if (book != null) book.OnInitCustomPages += AddNotes;
        }

        private void Apply()
        {
            try
            {
                SimpleAmmoData data = SimpleAmmoSystem.LoadData(capi);
                if (data == null || !capi.World.Config.HasAttribute(SimpleAmmoRules.ActiveKey)) return;   // an older server: the handbook stays complete
                rules = SimpleAmmoRules.Direct(data, capi.World.Config.GetBool(SimpleAmmoRules.ActiveKey, false));
                special = capi.World.Config.GetBool(ArsenalConfig.SpecialAmmoActiveKey, true);
                int hidden = 0;
                foreach (Item item in capi.World.Items)
                {
                    if (item?.Code == null || item.Code.Domain != ArsenalIds.ModId || !(rules.IsHiddenInHandbook(item.Code.Path) || (!special && PlainRound(item.Code.Path) != item.Code.Path))) continue;
                    JObject attr = (item.Attributes?.Token?.DeepClone() as JObject) ?? new JObject();   // a copy: variants may share the object
                    if (!(attr["handbook"] is JObject hb)) attr["handbook"] = hb = new JObject();
                    hb["exclude"] = true;
                    item.Attributes = new JsonObject(attr);
                    hidden++;
                }
                if (capi.LinkProtocols.TryGetValue(LinkProtocol, out Action<LinkTextComponent> open))
                    capi.RegisterLinkProtocol(LinkProtocol, link =>
                    {
                        if (link?.Href != null && link.Href.StartsWith(LinkPrefix, StringComparison.Ordinal))
                        {
                            string target = rules.HandbookTarget(link.Href.Substring(LinkPrefix.Length).Replace("\\", ""));
                            link.Href = LinkPrefix + (special ? target : PlainTarget(target));
                        }
                        open(link);
                    });
                capi.Logger.Notification("[ModernArsenal] Handbook: Simple Ammo {0}, {1} items this world does not use left out{2}.", rules.Enabled ? "on" : "off", hidden, special ? "" : " (no special ammunition)");
            }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Handbook: could not leave out the unused ammunition: {0}", e); }
        }

        /// <summary>"ammo-9mm-hp" and "ammocorroded-9mm" -> "ammo-9mm"; any other item path unchanged.</summary>
        internal static string PlainRound(string path)
        {
            if (path == null) return null;
            if (path.StartsWith(CorrodedRounds.ItemPrefix, StringComparison.Ordinal)) return "ammo-" + path.Substring(CorrodedRounds.ItemPrefix.Length);
            return ArsenalConfig.IsSpecialAmmoCode(path) ? path.Substring(0, path.IndexOf('-', "ammo-".Length)) : path;
        }

        /// <summary><see cref="PlainRound"/> for a handbook page code ("item-modernarsenal:ammo-9mm-hp").</summary>
        internal static string PlainTarget(string page)
        {
            const string own = "item-" + ArsenalIds.ModId + ":";
            return page != null && page.StartsWith(own, StringComparison.Ordinal) ? own + PlainRound(page.Substring(own.Length)) : page;
        }

        private void AddNotes(List<GuiHandbookPage> pages)
        {
            if (rules == null || pages == null) return;
            foreach (GuiHandbookPage p in pages)
            {
                if (!(p is GuiHandbookTextPage t)) continue;
                string notes = "";
                if ((rules.Enabled ? NotePagesOn : NotePagesOff).Contains(t.PageCode)) notes += Lang.Get("modernarsenal:handbook-simpleammo-note-" + (rules.Enabled ? "on" : "off")) + "<br><br>";
                if (!special && NotePagesNoSpecial.Contains(t.PageCode)) notes += Lang.Get("modernarsenal:handbook-specialammo-note-off") + "<br><br>";
                if (notes.Length == 0) continue;
                t.Text = notes + t.Text;
                t.Init(capi);   // builds the page text again
            }
        }

        public override void Dispose()
        {
            ModSystemSurvivalHandbook book = capi?.ModLoader.GetModSystem<ModSystemSurvivalHandbook>();
            if (book != null) book.OnInitCustomPages -= AddNotes;
            base.Dispose();
        }
    }
}
