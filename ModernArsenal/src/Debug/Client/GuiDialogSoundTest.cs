using System;
using System.Collections.Generic;
using System.Globalization;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// v052-soundtest: the sound test panel (CLIENT). Left: the scrollable test list; right: instructions, equip / setup, one row per
    /// sound (select, gain slider, dB, preview), preview distance, ratings, notes and the vanilla comparison sounds. All state lives in
    /// <see cref="SoundTestClient"/> and is saved on every change. Opened with K (rebindable) or from the F8 test menu.
    /// </summary>
    public sealed class GuiDialogSoundTest : GuiDialog
    {
        private readonly SoundTestClient st;
        private GuiElementTestList list;
        private readonly List<TestListRow> rows = new List<TestListRow>();
        private bool composing;

        internal SoundTestClient Client => st;

        public override string ToggleKeyCombinationCode => SoundTestClient.HkPanel;
        public override bool PrefersUngrabbedMouse => true;

        public GuiDialogSoundTest(ICoreClientAPI capi, SoundTestClient st) : base(capi)
        {
            this.st = st;
        }

        private static string L(string key, params object[] args) => Lang.Get(ArsenalIds.ModId + ":" + key, args);

        public override bool TryOpen()
        {
            if (capi.World?.Player == null) return false;
            string why = TestMenuGate.Check(capi.World.Player, Config.ArsenalConfig.Current);
            if (why != null)
            {
                if (!capi.World.Player.HasPrivilege(Privilege.gamemode)) return false;
                capi.TriggerIngameError(this, "nopermission", L(why));
                return false;
            }
            return base.TryOpen();
        }

        public override void OnGuiOpened()
        {
            base.OnGuiOpened();
            SoundTestClient.PanelShown = true;
            st.StartSession();
            Compose();
            st.RefreshHud();
        }

        public override void OnGuiClosed()
        {
            SoundTestClient.PanelShown = false;
            st.Flush();
            base.OnGuiClosed();
            st.RefreshHud();
        }

        public void Refresh() { if (IsOpened()) Compose(); }

        public void OnStatus(SoundTestClient c)
        {
            if (!IsOpened() || SingleComposer == null) return;
            SingleComposer.GetDynamicText("status")?.SetNewText(c.Status ?? "");
            SingleComposer.GetSwitch("sw-ammo")?.SetValue(c.InfiniteAmmo);
        }

        // v052-loudset: above 100 % the sound plays as layered voices; the marker shows how many (for a sound played at volume 1)
        private static string PctText(float g) => ((int)Math.Round(g * 100f)).ToString(CultureInfo.InvariantCulture) + " %  " + SoundTuning.DbText(g)
            + (SoundTuning.Voices(g) > 1 ? "  " + L("soundtest-layered-x", SoundTuning.Voices(g)) : "");

        private static string LoudText(int v) => L("soundtest-loud-" + (v < 0 ? "m" + (-v) : v.ToString(CultureInfo.InvariantCulture)));

        private void BuildRows()
        {
            rows.Clear();
            string group = null;
            for (int i = 0; i < SoundTestCatalog.Tests.Length; i++)
            {
                SoundTest t = SoundTestCatalog.Tests[i];
                if (t.Group != group)
                {
                    group = t.Group;
                    rows.Add(new TestListRow { Header = true, Text = L("soundtest-group-" + group) });
                }
                SoundTestRec r = st.Data.Tests.TryGetValue(t.Id, out SoundTestRec rr) ? rr : null;
                rows.Add(new TestListRow
                {
                    TestIndex = i,
                    Text = (i + 1).ToString("00", CultureInfo.InvariantCulture) + "  " + L(t.TitleKey),
                    Done = r != null && r.Done,
                    Rated = st.HasRec(t.Id),
                });
            }
        }

        private void Compose()
        {
            if (composing) return;
            composing = true;
            try
            {
                // Lay out at full size; when the dialog is taller or wider than the window (small window, large GUI scale) shrink every
                // size and font by the overshoot and lay out again (at most four passes).
                double k = 1;
                for (int pass = 0; pass < 4; pass++)
                {
                    ComposeInner(k, out double w, out double h);
                    double over = Math.Max(h / Math.Max(1, capi.Render.FrameHeight), w / Math.Max(1, capi.Render.FrameWidth));
                    if (over <= 0.97 || k <= 0.56) break;
                    k = Math.Max(0.55, k * 0.95 / over);
                    capi.Logger.Debug("[ModernArsenal] Sound test panel: {0:0}x{1:0} px in a {2}x{3} window, layout factor {4:0.00}", w, h, capi.Render.FrameWidth, capi.Render.FrameHeight, k);
                }
            }
            finally { composing = false; }
        }

        private void ComposeInner(double k, out double outW, out double outH)
        {
            SoundTest test = st.Test;
            SoundTestRec rec = st.Rec(test.Id);
            BuildRows();

            double U(double v) => Math.Round(v * k);
            float F(double v) => (float)Math.Max(10.0, v * k);
            double scale = Math.Max(0.5, RuntimeEnv.GUIScale);
            double availW = capi.Render.FrameWidth / scale * 0.96;
            double tb = GuiStyle.TitleBarHeight, pad = GuiStyle.ElementToDialogPadding;
            double listW = U(232), gap = U(14);
            double rightW = Math.Min(U(700), Math.Max(U(480), availW - 2 * pad - listW - gap));
            double rowH = U(24), helpH = U(42), noteH = U(38), vanH = U(24), btnH = U(28);
            const int reserveRows = 8;

            var kids = new List<ElementBounds>();
            ElementBounds B(double x, double y, double w, double h) { ElementBounds eb = ElementBounds.Fixed(x, y, w, h); kids.Add(eb); return eb; }

            ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
            ElementBounds bg = ElementBounds.Fill.WithFixedPadding(pad);
            bg.BothSizing = ElementSizing.FitToChildren;

            CairoFont btnFont = CairoFont.SmallButtonText().WithFontSize(F(14));
            CairoFont small = CairoFont.WhiteSmallText().WithFontSize(F(14));
            CairoFont dim = CairoFont.WhiteSmallText().WithFontSize(F(13)).WithColor(new double[] { 0.82, 0.82, 0.82, 1 });
            CairoFont head = CairoFont.WhiteSmallText().WithFontSize(F(20)).WithWeight(Cairo.FontWeight.Bold);
            CairoFont gold = CairoFont.WhiteSmallText().WithFontSize(F(13)).WithColor(new double[] { 0.95, 0.8, 0.45, 1 });

            GuiComposer c = capi.Gui.CreateCompo("masoundtest", dlg)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(L("soundtest-title"), () => TryClose())
                .BeginChildElements(bg);

            double setH = U(30), layH = U(20);   // v052-loudset: gunshot set row, layered-preview note
            double rightH = U(28) + helpH + U(2) + btnH + U(2) + U(28) + setH + U(24) + reserveRows * rowH + layH + U(32) + (U(26) + U(24)) + U(17) + noteH + U(6) + U(17) + vanH;
            double y = tb + 6;

            // ---------------- left column: list + navigation
            double navH = 2 * btnH + U(6);
            double listTop = y;
            double listH = Math.Max(U(160), rightH - navH - U(8));
            list = new GuiElementTestList(capi, B(0, listTop, listW, listH), rows, Math.Max(16, 22 * k), k, idx => OnPickTest(idx));
            c.AddInteractiveElement(list, "testlist");
            double nb = listTop + listH + U(8), bw = (listW - U(6)) / 2;
            c.AddButton(L("soundtest-prev"), () => { st.Step(-1); Compose(); return true; }, B(0, nb, bw, btnH), btnFont, EnumButtonStyle.Normal, "b-prev")
             .AddButton(L("soundtest-next"), () => { st.Step(+1); Compose(); return true; }, B(bw + U(6), nb, bw, btnH), btnFont, EnumButtonStyle.Normal, "b-next")
             .AddButton(L(rec.Done ? "soundtest-undone" : "soundtest-done"), () => { rec.Done = !rec.Done; st.Touch(rec); Compose(); return true; }, B(0, nb + btnH + U(4), bw, btnH), btnFont, EnumButtonStyle.Normal, "b-done")
             .AddButton(L("soundtest-end"), () => { st.EndSession(); TryClose(); return true; }, B(bw + U(6), nb + btnH + U(4), bw, btnH), btnFont, EnumButtonStyle.Normal, "b-end");

            // ---------------- right column
            double x0 = listW + gap;
            c.AddStaticText(L(test.TitleKey), head, B(x0, y, rightW - U(150), U(28)), "title");
            c.AddStaticText(L("soundtest-count", st.Current + 1, SoundTestCatalog.Tests.Length) + (test.PreviewOnly ? "  -  " + L("soundtest-previewonly") : ""), gold, B(x0 + rightW - U(260), y + U(6), U(260), U(20)), "count");
            y += U(28);
            c.AddStaticText(L(test.HelpKey), dim, B(x0, y, rightW, helpH), "help");
            y += helpH + U(2);

            // buttons row
            double w1 = U(96), w2 = U(116), w3 = U(190), g6 = U(6);
            c.AddButton(L("soundtest-equip"), () => { st.Equip(); return true; }, B(x0, y, w1, btnH), btnFont, EnumButtonStyle.Normal, "b-equip")
             .AddButton(L("soundtest-setup"), () => { st.Setup(); return true; }, B(x0 + w1 + g6, y, w2, btnH), btnFont, EnumButtonStyle.Normal, "b-setup")
             .AddButton(L("soundtest-resetgains"), () => { st.ResetTestGains(); Compose(); return true; }, B(x0 + w1 + w2 + 2 * g6, y, w3, btnH), btnFont, EnumButtonStyle.Normal, "b-reset")
             .AddDynamicText(st.Status ?? "", gold, B(x0 + w1 + w2 + w3 + U(20), y + U(2), rightW - (w1 + w2 + w3 + U(20)), btnH), "status");
            y += btnH + U(2);
            // switches row
            double sw = U(24), sx = x0, sl = (rightW - 3 * (sw + g6)) / 3;
            c.AddSwitch(on => st.SetInfiniteAmmo(on), B(sx, y, sw, sw), "sw-ammo", sw)
             .AddStaticText(L("soundtest-infammo"), small, B(sx + sw + g6, y + U(3), sl - g6, U(20)));
            sx += sw + g6 + sl;
            c.AddSwitch(on => st.SetApplyTuned(on), B(sx, y, sw, sw), "sw-apply", sw)
             .AddStaticText(L("soundtest-apply"), small, B(sx + sw + g6, y + U(3), sl - g6, U(20)));
            sx += sw + g6 + sl;
            c.AddSwitch(on => st.SetAutoSetup(on), B(sx, y, sw, sw), "sw-auto", sw)
             .AddStaticText(L("soundtest-autosetup"), small, B(sx + sw + g6, y + U(3), sl - g6, U(20)));
            y += U(28);

            // v052-loudset: gunshot set A (current) / B (loud) for the whole session (hotkey too), and the tester's preference for this test
            {
                CairoFont tf = CairoFont.WhiteSmallText().WithFontSize(F(13));
                double lw = Math.Round(rightW * 0.15), tbw = Math.Round(rightW * 0.165), kw = Math.Round(rightW * 0.1), plw = Math.Round(rightW * 0.165);
                double pw = (rightW - lw - 2 * tbw - kw - plw - 6 * g6) / 3, th = U(24), sx2 = x0;
                c.AddStaticText(L("soundtest-set"), small, B(sx2, y + U(3), lw, U(20)));
                sx2 += lw;
                c.AddToggleButton(L("soundtest-set-a"), tf, on => { st.SetGunshotSet(false); Compose(); }, B(sx2, y, tbw, th), "set-a");
                sx2 += tbw + g6;
                c.AddToggleButton(L("soundtest-set-b"), tf, on => { st.SetGunshotSet(true); Compose(); }, B(sx2, y, tbw, th), "set-b");
                sx2 += tbw + g6;
                c.AddStaticText(L("soundtest-set-key", st.KeyText(SoundTestClient.HkSet)), dim, B(sx2, y + U(4), kw, U(20)));
                sx2 += kw + g6;
                c.AddStaticText(L("soundtest-prefer"), small, B(sx2, y + U(3), plw, U(20)));
                sx2 += plw;
                string[] pref = { "A", "B", "" };
                for (int i = 0; i < pref.Length; i++)
                {
                    string p = pref[i];
                    c.AddToggleButton(p.Length == 0 ? L("soundtest-prefer-none") : p, tf, on => { st.SetPreferred(p); Compose(); }, B(sx2, y, pw, th), "pf-" + i);
                    sx2 += pw + g6;
                }
            }
            y += setH;

            // sound rows
            c.AddStaticText(L("soundtest-sounds"), gold, B(x0, y, rightW, U(18)));
            y += U(24);
            double nameW = U(214), playW = U(50), pctW = U(140);
            double slW = rightW - nameW - playW - pctW - 3 * g6;
            for (int i = 0; i < test.Sounds.Length; i++)
            {
                string key = test.Sounds[i];
                int idx = i;
                c.AddToggleButton(key, CairoFont.WhiteSmallText().WithFontSize(F(12.5)), on => { st.SelectSound(idx); Compose(); }, B(x0, y, nameW, rowH - 2), "sn-" + i)
                 .AddSlider(v => { st.SetGain(key, v / 100f); SingleComposer?.GetDynamicText("pct-" + idx)?.SetNewText(PctText(st.Gain(key))); return true; }, B(x0 + nameW + g6, y + (rowH - U(22)) / 2, slW, U(22)), "gs-" + i)
                 .AddDynamicText(PctText(st.Gain(key)), CairoFont.WhiteSmallText().WithFontSize(F(13)), B(x0 + nameW + slW + 2 * g6, y + U(3), pctW, U(20)), "pct-" + i)
                 .AddButton(L("soundtest-play"), () => { st.Preview(key); return true; }, B(x0 + rightW - playW, y, playW, rowH - 2), btnFont, EnumButtonStyle.Normal, "pl-" + i);
                y += rowH;
            }
            y += (reserveRows - test.Sounds.Length) * rowH;   // fixed height: the panel does not jump between tests
            c.AddStaticText(L("soundtest-layered"), CairoFont.WhiteSmallText().WithFontSize(F(12)).WithColor(new double[] { 0.82, 0.82, 0.82, 1 }), B(x0, y + U(1), rightW, U(18)));   // v052-loudset
            y += layH;

            // preview distance
            c.AddStaticText(L("soundtest-distance"), small, B(x0, y + U(3), U(150), U(20)));
            double dw = (rightW - U(160)) / SoundTestClient.DistanceM.Length;
            for (int i = 0; i < SoundTestClient.DistanceM.Length; i++)
            {
                int di = i;
                c.AddToggleButton(i == 0 ? L("soundtest-dist-player") : SoundTestClient.DistanceM[i] + " m", CairoFont.WhiteSmallText().WithFontSize(F(13)),
                    on => { st.SetPreviewDistance(di); Compose(); }, B(x0 + U(160) + i * dw, y, dw - 4, U(26)), "pd-" + i);
            }
            y += U(32);

            // ratings
            double half = (rightW - U(12)) / 2, rg = U(26);
            c.AddDynamicText(L("soundtest-loudness", LoudText(rec.Loudness)), small, B(x0, y, half, U(18)), "lbl-loud")
             .AddSlider(v => { rec.Loudness = v; st.Touch(rec); SingleComposer?.GetDynamicText("lbl-loud")?.SetNewText(L("soundtest-loudness", LoudText(v))); return true; }, B(x0, y + rg, half, U(20)), "sl-loud")
             .AddDynamicText(RatingText(rec.Rating), small, B(x0 + half + U(12), y, half, U(18)), "lbl-rate")
             .AddSlider(v => { rec.Rating = v; st.Touch(rec); SingleComposer?.GetDynamicText("lbl-rate")?.SetNewText(RatingText(v)); return true; }, B(x0 + half + U(12), y + rg, half, U(20)), "sl-rate");
            y += rg + U(24);

            // notes
            c.AddStaticText(L("soundtest-notes"), gold, B(x0, y, rightW, U(16)));
            y += U(17);
            c.AddTextArea(B(x0, y, rightW, noteH), text => { rec.Notes = text ?? ""; st.Touch(rec); }, CairoFont.WhiteSmallText().WithFontSize(F(14)), "notes");
            y += noteH + U(6);

            // vanilla comparison
            c.AddStaticText(L("soundtest-vanilla"), gold, B(x0, y, rightW, U(16)));
            y += U(17);
            int nv = SoundTestCatalog.Vanilla.Length;
            double vw = rightW / nv;
            for (int i = 0; i < nv; i++)
            {
                int vi = i;
                c.AddButton(L("soundtest-van-" + SoundTestCatalog.Vanilla[i].label), () => { st.PreviewVanilla(vi); return true; }, B(x0 + i * vw, y, vw - 3, vanH), btnFont, EnumButtonStyle.Normal, "van-" + i);
            }

            bg.WithChildren(kids.ToArray());
            SingleComposer = c.EndChildElements().Compose();
            outW = dlg.OuterWidth;
            outH = dlg.OuterHeight;

            // initial values
            SingleComposer.GetSwitch("sw-ammo")?.SetValue(st.InfiniteAmmo);
            SingleComposer.GetSwitch("sw-apply")?.SetValue(st.Data.ApplyTuned);
            SingleComposer.GetSwitch("sw-auto")?.SetValue(st.Data.AutoSetup);
            SingleComposer.GetToggleButton("set-a")?.SetValue(!st.SetB);
            SingleComposer.GetToggleButton("set-b")?.SetValue(st.SetB);
            string pf = rec.PreferredSet ?? "";
            SingleComposer.GetToggleButton("pf-0")?.SetValue(pf == "A");
            SingleComposer.GetToggleButton("pf-1")?.SetValue(pf == "B");
            SingleComposer.GetToggleButton("pf-2")?.SetValue(pf.Length == 0);
            for (int i = 0; i < test.Sounds.Length; i++)
            {
                SingleComposer.GetToggleButton("sn-" + i)?.SetValue(i == st.SelectedSound);
                SingleComposer.GetSlider("gs-" + i)?.SetValues((int)Math.Round(st.Gain(test.Sounds[i]) * 100f), 0, 300, 5);
            }
            for (int i = 0; i < SoundTestClient.DistanceM.Length; i++) SingleComposer.GetToggleButton("pd-" + i)?.SetValue(i == st.Data.PreviewDistance);
            SingleComposer.GetSlider("sl-loud")?.SetValues(rec.Loudness, -3, 3, 1);
            SingleComposer.GetSlider("sl-rate")?.SetValues(rec.Rating, 0, 5, 1);
            SingleComposer.GetTextArea("notes")?.SetValue(rec.Notes ?? "");
            list = SingleComposer.GetElement("testlist") as GuiElementTestList ?? list;
            list?.SetSelected(st.Current);
        }

        private static string RatingText(int v) => v <= 0 ? L("soundtest-quality-none") : L("soundtest-quality", v);

        private void OnPickTest(int index)
        {
            st.SelectTest(index, true);
            Compose();
        }

        public override void OnMouseUp(MouseEvent args)
        {
            base.OnMouseUp(args);
            st.Flush();
        }
    }
}
