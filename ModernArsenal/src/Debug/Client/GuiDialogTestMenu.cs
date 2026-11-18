using System;
using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// The test / cheat menu (CLIENT). Five tabs: Weapons, Ammo and explosives, Attachments and gear, Targets and creatures, Utilities.
    /// Every click is one <see cref="TestMenuActionPacket"/>; the server validates the privilege and the parameters and answers with a
    /// <see cref="TestMenuReplyPacket"/> (toggle state and a feedback line, shown in the footer).
    /// Opened by a rebindable hotkey (F8 by default) or <c>/arsenal menu</c>; needs the gamemode privilege.
    /// </summary>
    public sealed class GuiDialogTestMenu : GuiDialog
    {
        private const double W = 640;
        private static readonly int[] Counts = { 1, 3, 5, 10 };
        private static readonly int[] Distances = { 5, 10, 20, 40 };
        private static readonly int[] ModeOrder = { CreatureMode.Inert, CreatureMode.Passive, CreatureMode.Normal, CreatureMode.Aggressive };
        private static readonly string[] ModeKeys = { "testmenu-mode-inert", "testmenu-mode-passive", "testmenu-mode-normal", "testmenu-mode-aggressive" };

        private readonly TestMenuClient client;
        private int tab;
        private int countIdx = 1, distIdx = 1, modeIdx = 2;
        private bool infAmmo, noDura, god;
        private string status = "";

        private List<CatalogEntry> guns, ammo, gear, creatures;
        private readonly List<GuiElementCatalog> catalogs = new List<GuiElementCatalog>();

        public override string ToggleKeyCombinationCode => TestMenuIds.Hotkey;
        public override bool PrefersUngrabbedMouse => true;

        public GuiDialogTestMenu(ICoreClientAPI capi, TestMenuClient client) : base(capi)
        {
            this.client = client;
        }

        private static string L(string key, params object[] args) => Lang.Get(ArsenalIds.ModId + ":" + key, args);

        public override bool TryOpen()
        {
            if (capi.World?.Player == null) return false;
            if (!capi.World.Player.HasPrivilege(Privilege.gamemode))
            {
                capi.TriggerIngameError(this, "nopermission", L("testmenu-noperm"));
                return false;
            }
            return base.TryOpen();
        }

        public override void OnGuiOpened()
        {
            base.OnGuiOpened();
            Compose();
            client.Send(TestOp.StateRequest);
        }

        public override void OnGuiClosed()
        {
            ClearHovers();
            base.OnGuiClosed();
        }

        /// <summary>Server reply: toggle state plus feedback line.</summary>
        public void OnReply(TestMenuReplyPacket p)
        {
            infAmmo = p.InfiniteAmmo;
            noDura = p.NoDurability;
            god = p.God;
            if (!string.IsNullOrEmpty(p.Message)) status = p.Message;
            if (!IsOpened() || SingleComposer == null) return;

            GuiElementSwitch s;
            if ((s = SingleComposer.GetSwitch("sw-ammo")) != null) s.SetValue(infAmmo);
            if ((s = SingleComposer.GetSwitch("sw-dura")) != null) s.SetValue(noDura);
            if ((s = SingleComposer.GetSwitch("sw-god")) != null) s.SetValue(god);
            SingleComposer.GetDynamicText("status")?.SetNewText(status);
        }

        // ---------------------------------------------------------------- layout

        private void ClearHovers()
        {
            foreach (GuiElementCatalog c in catalogs) c.ClearHover();
            catalogs.Clear();
        }

        private void Compose()
        {
            ClearHovers();
            BuildEntries();

            double tb = GuiStyle.TitleBarHeight;
            double contentTop = tb + 38;
            double h; // content height below the tab strip
            switch (tab)
            {
                case 0: h = 250; break;
                case 1: h = 250; break;
                case 2: h = 250; break;
                case 3: h = 395; break;
                default: h = 250; break;
            }

            ElementBounds inner = ElementBounds.Fixed(0, tb, W, 38 + h);
            ElementBounds bg = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bg.BothSizing = ElementSizing.FitToChildren;
            bg.WithChildren(inner);
            ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);

            GuiTab[] tabs =
            {
                new GuiTab { Name = L("testmenu-tab-weapons"), DataInt = 0 },
                new GuiTab { Name = L("testmenu-tab-ammo"), DataInt = 1 },
                new GuiTab { Name = L("testmenu-tab-gear"), DataInt = 2 },
                new GuiTab { Name = L("testmenu-tab-targets"), DataInt = 3 },
                new GuiTab { Name = L("testmenu-tab-utility"), DataInt = 4 },
            };

            GuiComposer c = capi.Gui.CreateCompo("matestmenu", dlg)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(L("testmenu-title"), () => TryClose())
                .BeginChildElements(bg)
                .AddHorizontalTabs(tabs, ElementBounds.Fixed(0, tb + 2, W, 28), OnTabClicked,
                    CairoFont.WhiteSmallText().WithWeight(Cairo.FontWeight.Bold), CairoFont.WhiteSmallText().WithWeight(Cairo.FontWeight.Bold), "tabs");

            switch (tab)
            {
                case 0: c = ComposeWeapons(c, contentTop); break;
                case 1: c = ComposeAmmo(c, contentTop); break;
                case 2: c = ComposeGear(c, contentTop); break;
                case 3: c = ComposeTargets(c, contentTop); break;
                default: c = ComposeUtility(c, contentTop); break;
            }

            c = c.AddDynamicText(status, CairoFont.WhiteSmallText().WithColor(new double[] { 0.85, 0.95, 0.75, 1 }),
                ElementBounds.Fixed(0, contentTop + h - 28, W, 26), "status")
                .EndChildElements();
            SingleComposer = c.Compose();
            SingleComposer.GetHorizontalTabs("tabs").activeElement = tab;
            SyncSwitches();
        }

        private void SyncSwitches()
        {
            GuiElementSwitch s;
            if ((s = SingleComposer.GetSwitch("sw-ammo")) != null) s.SetValue(infAmmo);
            if ((s = SingleComposer.GetSwitch("sw-dura")) != null) s.SetValue(noDura);
            if ((s = SingleComposer.GetSwitch("sw-god")) != null) s.SetValue(god);
        }

        private void OnTabClicked(int index)
        {
            tab = index;
            Compose();
        }

        private GuiComposer AddCatalog(GuiComposer c, ElementBounds bounds, List<CatalogEntry> entries, int cols, double cw, double ch, bool icons, Action<int, bool> onClick, string key)
        {
            var el = new GuiElementCatalog(capi, bounds, entries, cols, cw, ch, icons, onClick);
            catalogs.Add(el);
            return c.AddInteractiveElement(el, key);
        }

        private static ElementBounds Btn(double x, double y, double w) => ElementBounds.Fixed(x, y, w, 30);

        private GuiComposer Hint(GuiComposer c, double y, string text) =>
            c.AddStaticText(text, CairoFont.WhiteDetailText(), ElementBounds.Fixed(0, y, W, 22));

        // ---- tab 0
        private GuiComposer ComposeWeapons(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-guns"));
            c = AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), guns, 7, 88, 84, true, (i, shift) => client.Send(TestOp.GiveGun, guns[i].Id), "guns");
            double y = top + 26 + 2 * 84 + 14;
            return c.AddSmallButton(L("testmenu-btn-allguns"), () => Act(TestOp.GiveAllGuns), Btn(0, y, 200), EnumButtonStyle.Normal, "b-allguns")
                .AddSmallButton(L("testmenu-btn-refill"), () => Act(TestOp.RefillHeld), Btn(208, y, 200), EnumButtonStyle.Normal, "b-refill")
                .AddSmallButton(L("testmenu-btn-maxammo"), () => Act(TestOp.MaxAmmoHeld, null, 8), Btn(416, y, 200), EnumButtonStyle.Normal, "b-maxammo");
        }

        // ---- tab 1
        private GuiComposer ComposeAmmo(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-ammo"));
            return AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), ammo, 6, 102, 84, true,
                (i, shift) => client.Send(TestOp.GiveItem, ammo[i].Id, shift ? 4 : 1), "ammo");
        }

        // ---- tab 2
        private GuiComposer ComposeGear(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-gear"));
            c = AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), gear, 6, 102, 84, true,
                (i, shift) => client.Send(TestOp.GiveItem, gear[i].Id, 1), "gear");
            double y = top + 26 + 2 * 84 + 14;
            return c.AddSmallButton(L("testmenu-btn-bags"), () => Act(TestOp.EquipBags), Btn(0, y, 200), EnumButtonStyle.Normal, "b-bags")
                .AddSmallButton(L("testmenu-btn-kit"), () => Act(TestOp.FullKit), Btn(208, y, 200), EnumButtonStyle.Normal, "b-kit");
        }

        // ---- tab 3
        private GuiComposer ComposeTargets(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-creatures"));
            c = AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), creatures, 4, 154, 26, false,
                (i, shift) => client.Send(TestOp.SpawnCreature, creatures[i].Id, Counts[countIdx], Distances[distIdx], ModeOrder[modeIdx]), "creatures");

            int rowsUsed = (creatures.Count + 3) / 4;
            double y = top + 26 + rowsUsed * 26 + 14;
            c = c.AddSmallButton(L("testmenu-opt-count", Counts[countIdx]), () => { countIdx = (countIdx + 1) % Counts.Length; Compose(); return true; }, Btn(0, y, 196), EnumButtonStyle.Normal, "o-count")
                .AddSmallButton(L("testmenu-opt-distance", Distances[distIdx]), () => { distIdx = (distIdx + 1) % Distances.Length; Compose(); return true; }, Btn(204, y, 196), EnumButtonStyle.Normal, "o-dist")
                .AddSmallButton(L("testmenu-opt-mode", L(ModeKeys[modeIdx])), () => { modeIdx = (modeIdx + 1) % ModeKeys.Length; Compose(); return true; }, Btn(408, y, 208), EnumButtonStyle.Normal, "o-mode");
            y += 40;
            c = c.AddSmallButton(L("testmenu-btn-dummy"), () => Act(TestOp.SpawnDummy, null, 0, Distances[distIdx]), Btn(0, y, 196), EnumButtonStyle.Normal, "b-dummy")
                .AddSmallButton(L("testmenu-btn-clear"), () => Act(TestOp.ClearSpawned, null, 0), Btn(204, y, 196), EnumButtonStyle.Normal, "b-clear");
            y += 38;
            return c.AddStaticText(L("testmenu-hint-modes"), CairoFont.WhiteDetailText(), ElementBounds.Fixed(0, y, W, 44));
        }

        // ---- tab 4
        private GuiComposer ComposeUtility(GuiComposer c, double top)
        {
            double y = top + 6;
            c = AddSwitchRow(c, y, "sw-ammo", L("testmenu-toggle-ammo"), TestToggle.InfiniteAmmo);
            c = AddSwitchRow(c, y + 40, "sw-dura", L("testmenu-toggle-durability"), TestToggle.NoDurability);
            c = AddSwitchRow(c, y + 80, "sw-god", L("testmenu-toggle-god"), TestToggle.God);
            y += 134;
            return c.AddSmallButton(L("testmenu-btn-day"), () => Act(TestOp.SetTime, null, 0), Btn(0, y, 200), EnumButtonStyle.Normal, "b-day")
                .AddSmallButton(L("testmenu-btn-night"), () => Act(TestOp.SetTime, null, 1), Btn(208, y, 200), EnumButtonStyle.Normal, "b-night")
                .AddSmallButton(L("testmenu-btn-weather"), () => Act(TestOp.ClearWeather), Btn(416, y, 200), EnumButtonStyle.Normal, "b-weather");
        }

        private GuiComposer AddSwitchRow(GuiComposer c, double y, string key, string label, int toggle)
        {
            return c.AddSwitch(on => client.Send(TestOp.SetToggle, null, toggle, on ? 1 : 0), ElementBounds.Fixed(0, y, 30, 30), key)
                .AddStaticText(label, CairoFont.WhiteSmallText(), ElementBounds.Fixed(46, y + 4, 540, 26));
        }

        private bool Act(int op, string code = null, int a = 0, int b = 0)
        {
            client.Send(op, code, a, b);
            return true;
        }

        // ---------------------------------------------------------------- data

        private void BuildEntries()
        {
            if (guns != null) return;
            IWorldAccessor world = capi.World;

            guns = new List<CatalogEntry>();
            foreach (Item it in TestCatalog.Guns(world)) guns.Add(ItemEntry(new ItemStack(it), it.Code.Path));

            ammo = new List<CatalogEntry>();
            foreach (Item it in TestCatalog.Ammo(world)) ammo.Add(ItemEntry(new ItemStack(it), it.Code.ToString()));
            foreach (string kind in new[] { "frag", "flash" })
            {
                Item g = world.GetItem(new AssetLocation(ArsenalIds.ModId, "grenade-" + kind));
                if (g != null) ammo.Add(ItemEntry(new ItemStack(g), g.Code.ToString()));
            }

            gear = new List<CatalogEntry>();
            foreach (Item it in TestCatalog.Attachments(world)) gear.Add(ItemEntry(new ItemStack(it), it.Code.ToString()));
            Item kit = world.GetItem(new AssetLocation(ArsenalIds.ModId, "gunkit"));
            if (kit != null) gear.Add(ItemEntry(new ItemStack(kit), kit.Code.ToString()));
            Block bench = world.GetBlock(new AssetLocation(ArsenalIds.ModId, "gunsmithbench-north"));
            if (bench != null) gear.Add(ItemEntry(new ItemStack(bench), bench.Code.ToString()));
            Item sack = world.GetItem(new AssetLocation("game", "linensack"));
            if (sack != null) gear.Add(ItemEntry(new ItemStack(sack), sack.Code.ToString()));

            creatures = new List<CatalogEntry>();
            foreach (string code in TestCatalog.Creatures)
            {
                if (world.GetEntityType(new AssetLocation(code)) == null) continue; // not in this game version
                creatures.Add(new CatalogEntry { Id = code, Label = Lang.Get(TestCatalog.CreatureLangKey(code)) });
            }
        }

        private static CatalogEntry ItemEntry(ItemStack stack, string id)
        {
            return new CatalogEntry { Slot = new DummySlot(stack), Id = id, Label = stack.GetName() };
        }

        public override void Dispose()
        {
            ClearHovers();
            base.Dispose();
        }
    }
}
