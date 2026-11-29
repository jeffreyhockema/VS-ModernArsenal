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
            st.StartSession();
            Compose();
            st.RefreshHud();
        }

        public override void OnGuiClosed()
        {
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

        private static string PctText(float g) => ((int)Math.Round(g * 100f)).ToString(CultureInfo.InvariantCulture) + " %  " + SoundTuning.DbText(g);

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
            try { ComposeInner(); }
            finally { composing = false; }
        }

        private void ComposeInner()
        {
            SoundTest test = st.Test;
            SoundTestRec rec = st.Rec(test.Id);
            BuildRows();

            double scale = Math.Max(0.5, RuntimeEnv.GUIScale);
            double availW = capi.Render.FrameWidth / scale * 0.96, availH = capi.Render.FrameHeight / scale * 0.94;
            double tb = GuiStyle.TitleBarHeight, pad = GuiStyle.ElementToDialogPadding;
            double listW = 232, gap = 14;
            double rightW = Math.Max(560, Math.Min(700, availW - 2 * pad - listW - gap));
            // vertical budget: full layout needs about 600 units; tighter windows get smaller rows
            double rowH = 26, helpH = 56, noteH = 46, vanH = 24;
            double rightH = 28 + helpH + 4 + 32 + 30 + 20 + 8 * rowH + 32 + 44 + 17 + noteH + 6 + 17 + vanH;
            double need = tb + 6 + rightH + 2 * pad + 10;
            if (need > availH) { rowH = 22; helpH = 44; noteH = 34; vanH = 22; }
            double W = listW + gap + rightW;

            var kids = new List<ElementBounds>();
            ElementBounds B(double x, double y, double w, double h) { ElementBounds b = ElementBounds.Fixed(x, y, w, h); kids.Add(b); return b; }

            ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
            ElementBounds bg = ElementBounds.Fill.WithFixedPadding(pad);
            bg.BothSizing = ElementSizing.FitToChildren;

            CairoFont small = CairoFont.WhiteSmallText().WithFontSize(14f);
            CairoFont dim = CairoFont.WhiteSmallText().WithFontSize(13f).WithColor(new double[] { 0.82, 0.82, 0.82, 1 });
            CairoFont head = CairoFont.WhiteSmallText().WithFontSize(20f).WithWeight(Cairo.FontWeight.Bold);
            CairoFont gold = CairoFont.WhiteSmallText().WithFontSize(13f).WithColor(new double[] { 0.95, 0.8, 0.45, 1 });

            GuiComposer c = capi.Gui.CreateCompo("masoundtest", dlg)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(L("soundtest-title"), () => TryClose())
                .BeginChildElements(bg);

            // ---------------- left column: list + navigation
            double navH = 2 * 30 + 6;
            double listTop = tb + 6, y = tb + 6;
            double listH = Math.Max(160, rightH - navH - 8);
            list = new GuiElementTestList(capi, B(0, listTop, listW, listH), rows, 22, idx => OnPickTest(idx));
            c.AddInteractiveElement(list, "testlist");
            double nb = listTop + listH + 8, bw = (listW - 6) / 2;
            c.AddSmallButton(L("soundtest-prev"), () => { st.Step(-1); Compose(); return true; }, B(0, nb, bw, 28), EnumButtonStyle.Normal, "b-prev")
             .AddSmallButton(L("soundtest-next"), () => { st.Step(+1); Compose(); return true; }, B(bw + 6, nb, bw, 28), EnumButtonStyle.Normal, "b-next")
             .AddSmallButton(L(rec.Done ? "soundtest-undone" : "soundtest-done"), () => { rec.Done = !rec.Done; st.Touch(rec); Compose(); return true; }, B(0, nb + 32, bw, 28), EnumButtonStyle.Normal, "b-done")
             .AddSmallButton(L("soundtest-end"), () => { st.EndSession(); TryClose(); return true; }, B(bw + 6, nb + 32, bw, 28), EnumButtonStyle.Normal, "b-end");

            // ---------------- right column
            double x0 = listW + gap;
            c.AddStaticText(L(test.TitleKey), head, B(x0, y, rightW - 150, 28), "title");
            c.AddStaticText(L("soundtest-count", st.Current + 1, SoundTestCatalog.Tests.Length) + (test.PreviewOnly ? "  -  " + L("soundtest-previewonly") : ""), gold, B(x0 + rightW - 260, y + 6, 260, 20), "count");
            y += 28;
            c.AddStaticText(L(test.HelpKey), dim, B(x0, y, rightW, helpH), "help");
            y += helpH + 4;

            // buttons row
            double w1 = 96, w2 = 116, w3 = 190;
            c.AddSmallButton(L("soundtest-equip"), () => { st.Equip(); return true; }, B(x0, y, w1, 28), EnumButtonStyle.Normal, "b-equip")
             .AddSmallButton(L("soundtest-setup"), () => { st.Setup(); return true; }, B(x0 + w1 + 6, y, w2, 28), EnumButtonStyle.Normal, "b-setup")
             .AddSmallButton(L("soundtest-resetgains"), () => { st.ResetTestGains(); Compose(); return true; }, B(x0 + w1 + w2 + 12, y, w3, 28), EnumButtonStyle.Normal, "b-reset")
             .AddDynamicText(st.Status ?? "", gold, B(x0 + w1 + w2 + w3 + 20, y + 6, rightW - (w1 + w2 + w3 + 20), 20), "status");
            y += 32;
            // switches row
            double sw = 24, sx = x0, sl = (rightW - 3 * (sw + 6)) / 3;
            c.AddSwitch(on => st.SetInfiniteAmmo(on), B(sx, y, sw, sw), "sw-ammo", sw)
             .AddStaticText(L("soundtest-infammo"), small, B(sx + sw + 6, y + 3, sl - 6, 20));
            sx += sw + 6 + sl;
            c.AddSwitch(on => st.SetApplyTuned(on), B(sx, y, sw, sw), "sw-apply", sw)
             .AddStaticText(L("soundtest-apply"), small, B(sx + sw + 6, y + 3, sl - 6, 20));
            sx += sw + 6 + sl;
            c.AddSwitch(on => st.SetAutoSetup(on), B(sx, y, sw, sw), "sw-auto", sw)
             .AddStaticText(L("soundtest-autosetup"), small, B(sx + sw + 6, y + 3, sl - 6, 20));
            y += 30;

            // sound rows
            c.AddStaticText(L("soundtest-sounds"), gold, B(x0, y, rightW, 18));
            y += 20;
            double nameW = 214, playW = 50, pctW = 118;
            double slW = rightW - nameW - playW - pctW - 3 * 6;
            for (int i = 0; i < test.Sounds.Length; i++)
            {
                string key = test.Sounds[i];
                int idx = i;
                c.AddToggleButton(key, CairoFont.WhiteSmallText().WithFontSize(12.5f), on => { st.SelectSound(idx); Compose(); }, B(x0, y, nameW, rowH - 2), "sn-" + i)
                 .AddSlider(v => { st.SetGain(key, v / 100f); SingleComposer?.GetDynamicText("pct-" + idx)?.SetNewText(PctText(st.Gain(key))); return true; }, B(x0 + nameW + 6, y + (rowH - 22) / 2, slW, 22), "gs-" + i)
                 .AddDynamicText(PctText(st.Gain(key)), CairoFont.WhiteSmallText().WithFontSize(13f), B(x0 + nameW + slW + 12, y + 3, pctW, 20), "pct-" + i)
                 .AddSmallButton(L("soundtest-play"), () => { st.Preview(key); return true; }, B(x0 + rightW - playW, y, playW, rowH - 2), EnumButtonStyle.Normal, "pl-" + i);
                y += rowH;
            }
            y += (8 - test.Sounds.Length) * rowH;   // fixed height: the panel does not jump between tests

            // preview distance
            c.AddStaticText(L("soundtest-distance"), small, B(x0, y + 3, 150, 20));
            double dw = (rightW - 160) / SoundTestClient.DistanceM.Length;
            for (int i = 0; i < SoundTestClient.DistanceM.Length; i++)
            {
                int di = i;
                c.AddToggleButton(i == 0 ? L("soundtest-dist-player") : SoundTestClient.DistanceM[i] + " m", CairoFont.WhiteSmallText().WithFontSize(13f),
                    on => { st.SetPreviewDistance(di); Compose(); }, B(x0 + 160 + i * dw, y, dw - 4, 26), "pd-" + i);
            }
            y += 32;

            // ratings
            double half = (rightW - 12) / 2;
            c.AddDynamicText(L("soundtest-loudness", LoudText(rec.Loudness)), small, B(x0, y, half, 18), "lbl-loud")
             .AddSlider(v => { rec.Loudness = v; st.Touch(rec); SingleComposer?.GetDynamicText("lbl-loud")?.SetNewText(L("soundtest-loudness", LoudText(v))); return true; }, B(x0, y + 18, half, 20), "sl-loud")
             .AddDynamicText(RatingText(rec.Rating), small, B(x0 + half + 12, y, half, 18), "lbl-rate")
             .AddSlider(v => { rec.Rating = v; st.Touch(rec); SingleComposer?.GetDynamicText("lbl-rate")?.SetNewText(RatingText(v)); return true; }, B(x0 + half + 12, y + 18, half, 20), "sl-rate");
            y += 44;

            // notes
            c.AddStaticText(L("soundtest-notes"), gold, B(x0, y, rightW, 16));
            y += 17;
            c.AddTextArea(B(x0, y, rightW, noteH), text => { rec.Notes = text ?? ""; st.Touch(rec); }, CairoFont.WhiteSmallText().WithFontSize(14f), "notes");
            y += noteH + 6;

            // vanilla comparison
            c.AddStaticText(L("soundtest-vanilla"), gold, B(x0, y, rightW, 16));
            y += 17;
            int nv = SoundTestCatalog.Vanilla.Length;
            double vw = rightW / nv;
            for (int i = 0; i < nv; i++)
            {
                int vi = i;
                c.AddSmallButton(L("soundtest-van-" + SoundTestCatalog.Vanilla[i].label), () => { st.PreviewVanilla(vi); return true; }, B(x0 + i * vw, y, vw - 3, vanH), EnumButtonStyle.Normal, "van-" + i);
            }

            bg.WithChildren(kids.ToArray());
            SingleComposer = c.EndChildElements().Compose();

            // initial values
            SingleComposer.GetSwitch("sw-ammo")?.SetValue(st.InfiniteAmmo);
            SingleComposer.GetSwitch("sw-apply")?.SetValue(st.Data.ApplyTuned);
            SingleComposer.GetSwitch("sw-auto")?.SetValue(st.Data.AutoSetup);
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
