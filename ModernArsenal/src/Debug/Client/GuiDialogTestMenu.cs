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
    /// The test / cheat menu (CLIENT). Seven tabs: Weapons, Ammo and explosives, Attachments and gear, Gun parts, Misc items, Targets and creatures, Utilities.
    /// Every click is one <see cref="TestMenuActionPacket"/>; the server validates the privilege and the parameters and answers with a
    /// <see cref="TestMenuReplyPacket"/> (toggle state and a feedback line, shown in the footer).
    /// Opened by a rebindable hotkey (F8 by default) or <c>/arsenal menu</c>; needs the gamemode privilege.
    /// </summary>
    public sealed class GuiDialogTestMenu : GuiDialog
    {
        private const double MaxW = 700, MinW = 480;
        /// <summary>Content width of the current layout (shrinks on small windows / large GUI scale).</summary>
        private double W = MaxW;
        /// <summary>Vertical layout factor (cell heights) so the tallest tab fits the window.</summary>
        private double K = 1;
        private static readonly int[] Counts = { 1, 3, 5, 10 };
        private static readonly int[] Distances = { 5, 10, 20, 40 };
        private static readonly int[] ModeOrder = { CreatureMode.Inert, CreatureMode.Passive, CreatureMode.Normal, CreatureMode.Aggressive };
        private static readonly string[] ModeKeys = { "testmenu-mode-inert", "testmenu-mode-passive", "testmenu-mode-normal", "testmenu-mode-aggressive" };

        private readonly TestMenuClient client;
        private int tab;
        private int countIdx = 1, distIdx = 1, modeIdx = 2;
        private bool infAmmo, noDura, god;
        private string status = "";

        private List<CatalogEntry> guns, ammo, gear, parts, misc, creatures;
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
            string why = TestMenuGate.Check(capi.World.Player, Config.ArsenalConfig.Current);   // privilege + TestMenuMode (server setting)
            if (why != null)
            {
                // F8 is bound for everybody: a player without the gamemode privilege never meant to use the menu, so no toast for them
                if (!capi.World.Player.HasPrivilege(Privilege.gamemode)) return false;
                capi.TriggerIngameError(this, "nopermission", L(why));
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

        /// <summary>Switches to a tab (0 weapons, 1 ammo, 2 gear, 3 gun parts, 4 misc, 5 targets, 6 utilities); used by the AutoShot harness.</summary>
        public void ShowTab(int index)
        {
            tab = Math.Clamp(index, 0, 6);
            status = "";
            if (IsOpened()) Compose();
        }

        /// <summary>Server reply: toggle state plus feedback line.</summary>
        public void OnReply(TestMenuReplyPacket p, bool showMessage = true)
        {
            infAmmo = p.InfiniteAmmo;
            noDura = p.NoDurability;
            god = p.God;
            if (showMessage && !string.IsNullOrEmpty(p.Message)) status = p.Message;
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
            ChooseLayout(contentTop);
            double h = Bottom(tab, K) + 8 + 26; // content height below the tab strip: last element, a gap, then the status line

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
                new GuiTab { Name = L("testmenu-tab-parts"), DataInt = 3 },
                new GuiTab { Name = L("testmenu-tab-misc"), DataInt = 4 },
                new GuiTab { Name = L("testmenu-tab-targets"), DataInt = 5 },
                new GuiTab { Name = L("testmenu-tab-utility"), DataInt = 6 },
            };

            GuiComposer c = capi.Gui.CreateCompo("matestmenu", dlg)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(L("testmenu-title"), () => TryClose())
                .BeginChildElements(bg)
                .AddHorizontalTabs(tabs, ElementBounds.Fixed(0, tb + 2, W, 28), OnTabClicked,
                    CairoFont.WhiteSmallText().WithFontSize(13f).WithWeight(Cairo.FontWeight.Bold), CairoFont.WhiteSmallText().WithFontSize(13f).WithWeight(Cairo.FontWeight.Bold), "tabs");

            switch (tab)
            {
                case 0: c = ComposeWeapons(c, contentTop); break;
                case 1: c = ComposeAmmo(c, contentTop); break;
                case 2: c = ComposeGear(c, contentTop); break;
                case 3: c = ComposeParts(c, contentTop); break;
                case 4: c = ComposeMisc(c, contentTop); break;
                case 5: c = ComposeTargets(c, contentTop); break;
                default: c = ComposeUtility(c, contentTop); break;
            }

            // the status line sits BELOW the last element of the tab (every Compose* is laid out from the same Bottom() numbers)
            c = c.AddDynamicText(status, CairoFont.WhiteSmallText().WithColor(new double[] { 0.85, 0.95, 0.75, 1 }),
                ElementBounds.Fixed(0, contentTop + Bottom(tab, K) + 8, W, 26), "status")
                .EndChildElements();
            SingleComposer = c.Compose();
            SingleComposer.GetHorizontalTabs("tabs").activeElement = tab;
            SyncSwitches();
            ApplyPrivilegeState();
        }

        // ---- layout numbers (unscaled px, relative to contentTop). Bottom() is the single source for every tab's height.
        private int Rows(List<CatalogEntry> list, int cols) => Math.Max(1, (list.Count + cols - 1) / cols);
        private double CellH(double k) => Math.Round(84 * k);
        private double CreatureCellH(double k) => Math.Round(26 * k);
        private const double HintH = 48, Gap = 14, BtnH = 30;

        private double Bottom(int t, double k)
        {
            switch (t)
            {
                case 0: return 26 + Rows(guns, 7) * CellH(k) + Gap + BtnH;
                case 1: return 26 + Rows(ammo, 6) * CellH(k);
                case 2: return 26 + Rows(gear, 6) * CellH(k) + Gap + BtnH;
                case 3: return 26 + Rows(parts, 6) * CellH(k);
                case 4: return 26 + Rows(misc, 6) * CellH(k);
                case 5: return 26 + Rows(creatures, 6) * CreatureCellH(k) + 12 + BtnH + 8 + BtnH + 8 + BtnH + 8 + HintH;
                default: return 6 + 134 + BtnH + 8 + BtnH;
            }
        }

        /// <summary>Picks the width and the vertical factor so the tallest tab still fits the window at the current GUI scale.</summary>
        private void ChooseLayout(double contentTop)
        {
            double scale = 1;
            try { scale = Math.Max(1.0, RuntimeEnv.GUIScale); } catch (Exception) { }
            double availW = capi.Render.FrameWidth / scale - 2 * GuiStyle.ElementToDialogPadding - 40;
            double availH = capi.Render.FrameHeight / scale - 2 * GuiStyle.ElementToDialogPadding - 30;
            W = Math.Clamp(Math.Floor(availW), MinW, MaxW);
            K = 1;
            for (double k = 1; k >= 0.7; k -= 0.05)
            {
                K = k;
                double worst = 0;
                for (int t = 0; t < 7; t++) worst = Math.Max(worst, Bottom(t, k));
                if (contentTop + worst + 8 + 26 <= availH) break;
            }
        }

        /// <summary>Time and weather need the same privileges as vanilla /time and /weather: the buttons are greyed out without them.</summary>
        private void ApplyPrivilegeState()
        {
            IPlayer pl = capi.World?.Player;
            if (pl == null) return;
            bool time = pl.HasPrivilege(Privilege.time), weather = pl.HasPrivilege(Privilege.controlserver);
            GuiElementTextButton b;
            if ((b = SingleComposer.GetButton("b-day")) != null) b.Enabled = time;
            if ((b = SingleComposer.GetButton("b-night")) != null) b.Enabled = time;
            if ((b = SingleComposer.GetButton("b-weather")) != null) b.Enabled = weather;
        }

        private bool BackwardsKey() => capi.Input.KeyboardKeyState[(int)GlKeys.ShiftLeft] || capi.Input.KeyboardKeyState[(int)GlKeys.ShiftRight];
        private int Step(int idx, int len) => BackwardsKey() ? (idx + len - 1) % len : (idx + 1) % len;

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
            status = "";   // an old result must not look like the result of the new tab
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
            double cw = Math.Floor(W / 7);
            c = AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), guns, 7, cw, CellH(K), true, (i, shift) => client.Send(TestOp.GiveGun, guns[i].Id), "guns");
            double y = top + 26 + Rows(guns, 7) * CellH(K) + Gap;
            double bw = Math.Floor((W - 16) / 3);
            return c.AddSmallButton(L("testmenu-btn-allguns"), () => Act(TestOp.GiveAllGuns), Btn(0, y, bw), EnumButtonStyle.Normal, "b-allguns")
                .AddSmallButton(L("testmenu-btn-refill"), () => Act(TestOp.RefillHeld), Btn(bw + 8, y, bw), EnumButtonStyle.Normal, "b-refill")
                .AddSmallButton(L("testmenu-btn-maxammo"), () => Act(TestOp.MaxAmmoHeld, null, 8), Btn(2 * (bw + 8), y, bw), EnumButtonStyle.Normal, "b-maxammo");
        }

        // ---- tab 1
        private GuiComposer ComposeAmmo(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-ammo"));
            return AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), ammo, 6, Math.Floor(W / 6), CellH(K), true,
                (i, shift) => client.Send(TestOp.GiveItem, ammo[i].Id, shift ? 4 : 1), "ammo");
        }

        // ---- tab 2
        private GuiComposer ComposeGear(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-gear"));
            c = AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), gear, 6, Math.Floor(W / 6), CellH(K), true,
                (i, shift) => client.Send(TestOp.GiveItem, gear[i].Id, 1), "gear");
            double y = top + 26 + Rows(gear, 6) * CellH(K) + Gap;
            double bw = Math.Floor((W - 16) / 3);
            return c.AddSmallButton(L("testmenu-btn-bags"), () => Act(TestOp.EquipBags), Btn(0, y, bw), EnumButtonStyle.Normal, "b-bags")
                .AddSmallButton(L("testmenu-btn-kit"), () => Act(TestOp.FullKit), Btn(bw + 8, y, bw), EnumButtonStyle.Normal, "b-kit");
        }

        // ---- tab 3: gun parts (click = one stack; non-wieldable, so it lands in the backpack)
        private GuiComposer ComposeParts(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-parts"));
            return AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), parts, 6, Math.Floor(W / 6), CellH(K), true,
                (i, shift) => client.Send(TestOp.GiveItem, parts[i].Id, 1), "parts");
        }

        // ---- tab 4: handloading items, spent casings, rusted guns, gun rack
        private GuiComposer ComposeMisc(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-misc"));
            return AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), misc, 6, Math.Floor(W / 6), CellH(K), true,
                (i, shift) => client.Send(TestOp.GiveItem, misc[i].Id, 1), "misc");
        }

        // ---- tab 5
        private GuiComposer ComposeTargets(GuiComposer c, double top)
        {
            c = Hint(c, top, L("testmenu-hint-creatures"));
            c = AddCatalog(c, ElementBounds.Fixed(0, top + 26, 0, 0), creatures, 6, Math.Floor(W / 6), CreatureCellH(K), false,
                (i, shift) => client.Send(TestOp.SpawnCreature, creatures[i].Id, Counts[countIdx], Distances[distIdx], ModeOrder[modeIdx]), "creatures");

            double y = top + 26 + Rows(creatures, 6) * CreatureCellH(K) + 12;
            double bw = Math.Floor((W - 16) / 3);
            c = c.AddSmallButton(L("testmenu-opt-count", Counts[countIdx]), () => { countIdx = Step(countIdx, Counts.Length); Compose(); return true; }, Btn(0, y, bw), EnumButtonStyle.Normal, "o-count")
                .AddSmallButton(L("testmenu-opt-distance", Distances[distIdx]), () => { distIdx = Step(distIdx, Distances.Length); Compose(); return true; }, Btn(bw + 8, y, bw), EnumButtonStyle.Normal, "o-dist")
                .AddSmallButton(L("testmenu-opt-mode", L(ModeKeys[modeIdx])), () => { modeIdx = Step(modeIdx, ModeKeys.Length); Compose(); return true; }, Btn(2 * (bw + 8), y, bw), EnumButtonStyle.Normal, "o-mode");
            y += BtnH + 8;
            c = c.AddSmallButton(L("testmenu-btn-dummy"), () => Act(TestOp.SpawnDummy, null, 0, Distances[distIdx]), Btn(0, y, bw), EnumButtonStyle.Normal, "b-dummy")
                .AddSmallButton(L("testmenu-btn-clear"), () => ClearClicked(), Btn(bw + 8, y, bw), EnumButtonStyle.Normal, "b-clear");
            y += BtnH + 8;
            // Gore targets (W4): give the target blocks, place them and shoot.
            c = c.AddSmallButton(L("testmenu-btn-steel"), () => Act(TestOp.GiveItem, "steeltarget-north", 1), Btn(0, y, bw), EnumButtonStyle.Normal, "b-steel")
                .AddSmallButton(L("testmenu-btn-gel"), () => Act(TestOp.GiveItem, "geltarget", 1), Btn(bw + 8, y, bw), EnumButtonStyle.Normal, "b-gel")
                .AddSmallButton(L("testmenu-btn-melon"), () => Act(TestOp.GiveItem, "melontarget", 1), Btn(2 * (bw + 8), y, bw), EnumButtonStyle.Normal, "b-melon");
            y += BtnH + 8;
            return c.AddStaticText(L("testmenu-hint-modes"), CairoFont.WhiteDetailText(), ElementBounds.Fixed(0, y, W, HintH));
        }

        /// <summary>Clear spawned: only your own test entities within 128 blocks; shift-click clears everyone's.</summary>
        private bool ClearClicked()
        {
            bool all = BackwardsKey();
            client.Send(TestOp.ClearSpawned, null, all ? 0 : 128, all ? 1 : 0);
            return true;
        }

        // ---- tab 6
        private GuiComposer ComposeUtility(GuiComposer c, double top)
        {
            double y = top + 6;
            c = AddSwitchRow(c, y, "sw-ammo", L("testmenu-toggle-ammo"), TestToggle.InfiniteAmmo);
            c = AddSwitchRow(c, y + 40, "sw-dura", L("testmenu-toggle-durability"), TestToggle.NoDurability);
            c = AddSwitchRow(c, y + 80, "sw-god", L("testmenu-toggle-god"), TestToggle.God);
            y += 134;
            double bw = Math.Floor((W - 16) / 3);
            c = c.AddSmallButton(L("testmenu-btn-day"), () => Act(TestOp.SetTime, null, 0), Btn(0, y, bw), EnumButtonStyle.Normal, "b-day")
                .AddSmallButton(L("testmenu-btn-night"), () => Act(TestOp.SetTime, null, 1), Btn(bw + 8, y, bw), EnumButtonStyle.Normal, "b-night")
                .AddSmallButton(L("testmenu-btn-weather"), () => Act(TestOp.ClearWeather), Btn(2 * (bw + 8), y, bw), EnumButtonStyle.Normal, "b-weather");
            // v052-soundtest: the sound test panel (also on its own hotkey)
            return c.AddSmallButton(L("soundtest-open"), () => { TryClose(); client.SoundTest?.OpenPanel(); return true; }, Btn(0, y + BtnH + 8, bw), EnumButtonStyle.Normal, "b-soundtest");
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
            Block tripod = world.GetBlock(new AssetLocation(ArsenalIds.ModId, "tripod-m192-north"));   // v06-tripod
            if (tripod != null) gear.Add(ItemEntry(new ItemStack(tripod), tripod.Code.ToString()));
            Item sack = world.GetItem(new AssetLocation("game", "linensack"));
            if (sack != null) gear.Add(ItemEntry(new ItemStack(sack), sack.Code.ToString()));
            foreach (string g in new[] { "gunsling", "gunholster" })   // v06-holster: sling and holster
            {
                Item gi = world.GetItem(new AssetLocation(ArsenalIds.ModId, g));
                if (gi != null) gear.Add(ItemEntry(new ItemStack(gi), gi.Code.ToString()));
            }

            parts = new List<CatalogEntry>();
            foreach (Item it in TestCatalog.Parts(world)) parts.Add(ItemEntry(new ItemStack(it), it.Code.ToString()));
            if (kit != null) parts.Add(ItemEntry(new ItemStack(kit), kit.Code.ToString()));

            misc = new List<CatalogEntry>();
            foreach (Item it in TestCatalog.MiscItems(world)) misc.Add(ItemEntry(new ItemStack(it), it.Code.ToString()));
            foreach (string vanilla in new[] { "blastingpowder", "metalbit-lead" })   // vanilla inputs, so testers can try handloading
            {
                Item vi = world.GetItem(new AssetLocation("game", vanilla));
                if (vi != null) misc.Add(ItemEntry(new ItemStack(vi), vi.Code.ToString()));
            }
            Block rack = world.GetBlock(new AssetLocation(ArsenalIds.ModId, "gunrack-north"));
            if (rack != null) misc.Add(ItemEntry(new ItemStack(rack), rack.Code.ToString()));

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
