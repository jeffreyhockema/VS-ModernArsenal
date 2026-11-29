using System;
using System.Collections.Generic;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Debug.Client
{
    /// <summary>One row of <see cref="GuiElementTestList"/>: a group header or a test.</summary>
    public sealed class TestListRow
    {
        public bool Header;
        public string Text;
        /// <summary>Index into <see cref="SoundTestCatalog.Tests"/> (tests only).</summary>
        public int TestIndex = -1;
        public bool Done, Rated;
    }

    /// <summary>
    /// v052-soundtest: the scrollable test list of the sound test panel. One texture of the visible rows, redrawn when the scroll
    /// position, the selection or a marker changes (cheap: about twenty text lines). Mouse wheel scrolls, a click selects.
    /// </summary>
    public sealed class GuiElementTestList : GuiElement
    {
        private readonly List<TestListRow> rows;
        private readonly double rowH;
        private readonly Action<int> onSelect;
        private readonly CairoFont font, headerFont;
        private LoadedTexture tex;
        private int first;         // first visible row
        private int selectedTest = -1;
        private int hoverRow = -1;

        public GuiElementTestList(ICoreClientAPI capi, ElementBounds bounds, List<TestListRow> rows, double rowH, double fontScale, Action<int> onSelect) : base(capi, bounds)
        {
            this.rows = rows;
            this.rowH = rowH;
            this.onSelect = onSelect;
            tex = new LoadedTexture(capi);
            font = CairoFont.WhiteSmallText().WithFontSize((float)Math.Max(10, 14 * fontScale));
            headerFont = CairoFont.WhiteSmallText().WithFontSize((float)Math.Max(9, 12 * fontScale)).WithColor(new double[] { 0.95, 0.8, 0.45, 1 }).WithWeight(FontWeight.Bold);
        }

        private int VisibleRows => Math.Max(1, (int)(Bounds.OuterHeight / (rowH * RuntimeEnv.GUIScale)));

        public override void ComposeElements(Context ctx, ImageSurface surface)
        {
            Bounds.CalcWorldBounds();
            Redraw();
        }

        public void SetSelected(int testIndex)
        {
            selectedTest = testIndex;
            int r = rows.FindIndex(x => x.TestIndex == testIndex);
            if (r >= 0)
            {
                int vis = VisibleRows;
                if (r < first + 1) first = Math.Max(0, r - 1);      // keep the group header in view when scrolling up
                else if (r >= first + vis) first = r - vis + 1;
            }
            Redraw();
        }

        public void Refresh() => Redraw();

        private void Redraw()
        {
            int w = Math.Max(2, (int)Bounds.OuterWidth), h = Math.Max(2, (int)Bounds.OuterHeight);
            var s = new ImageSurface(Format.Argb32, w, h);
            Context ctx = genContext(s);
            double rh = rowH * RuntimeEnv.GUIScale;
            int vis = (int)(h / rh);
            first = Math.Max(0, Math.Min(first, Math.Max(0, rows.Count - vis)));
            for (int i = 0; i < vis && first + i < rows.Count; i++)
            {
                TestListRow r = rows[first + i];
                double y = i * rh;
                if (r.Header)
                {
                    headerFont.SetupContext(ctx);
                    api.Gui.Text.DrawTextLine(ctx, headerFont, r.Text.ToUpperInvariant(), 8, y + rh * 0.5 - headerFont.GetFontExtents().Height * 0.5);
                    continue;
                }
                bool sel = r.TestIndex == selectedTest;
                if (sel)
                {
                    ctx.SetSourceRGBA(0.95, 0.75, 0.3, 0.30);
                    ctx.Rectangle(0, y, w, rh);
                    ctx.Fill();
                    ctx.SetSourceRGBA(0.95, 0.75, 0.3, 0.9);
                    ctx.Rectangle(0, y, 3, rh);
                    ctx.Fill();
                }
                font.SetupContext(ctx);
                api.Gui.Text.DrawTextLine(ctx, font, r.Text, 14, y + rh * 0.5 - font.GetFontExtents().Height * 0.5);
                double cx = w - 18 * RuntimeEnv.GUIScale, cy = y + rh / 2;
                if (r.Done)
                {
                    ctx.SetSourceRGBA(0.5, 0.9, 0.45, 1);
                    ctx.LineWidth = 2.2;
                    ctx.MoveTo(cx - 5, cy); ctx.LineTo(cx - 1.5, cy + 4); ctx.LineTo(cx + 6, cy - 5); ctx.Stroke();
                }
                else if (r.Rated)
                {
                    ctx.SetSourceRGBA(0.95, 0.75, 0.3, 1);
                    ctx.Arc(cx, cy, 3.5, 0, Math.PI * 2); ctx.Fill();
                }
            }
            // thin scroll indicator
            if (rows.Count > vis)
            {
                double trackH = h - 4, thumbH = Math.Max(16, trackH * vis / rows.Count), thumbY = 2 + (trackH - thumbH) * first / Math.Max(1, rows.Count - vis);
                ctx.SetSourceRGBA(1, 1, 1, 0.25);
                ctx.Rectangle(w - 4, thumbY, 3, thumbH);
                ctx.Fill();
            }
            generateTexture(s, ref tex);
            ctx.Dispose();
            s.Dispose();
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (tex != null && tex.TextureId != 0)
                api.Render.Render2DTexturePremultipliedAlpha(tex.TextureId, (float)Bounds.renderX, (float)Bounds.renderY, (float)Bounds.OuterWidth, (float)Bounds.OuterHeight);
            double rh = rowH * RuntimeEnv.GUIScale;
            double mx = api.Input.MouseX - Bounds.absX, my = api.Input.MouseY - Bounds.absY;
            int hr = -1;
            if (mx >= 0 && my >= 0 && mx < Bounds.OuterWidth && my < Bounds.OuterHeight)
            {
                int idx = first + (int)(my / rh);
                if (idx >= 0 && idx < rows.Count && !rows[idx].Header) hr = idx;
            }
            if (hr >= 0 && hr != hoverRow || hr < 0 && hoverRow >= 0) hoverRow = hr;
            if (hr >= 0)
            {
                api.Render.RenderRectangle((float)Bounds.renderX, (float)(Bounds.renderY + (hr - first) * rh), 50, (float)Bounds.OuterWidth, (float)rh, ColorUtil.ToRgba(30, 255, 255, 255));
            }
        }

        public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
        {
            base.OnMouseDownOnElement(api, args);
            double rh = rowH * RuntimeEnv.GUIScale;
            double my = api.Input.MouseY - Bounds.absY;
            int idx = first + (int)(my / rh);
            if (idx < 0 || idx >= rows.Count || rows[idx].Header) return;
            api.Gui.PlaySound("menubutton_press");
            args.Handled = true;
            onSelect?.Invoke(rows[idx].TestIndex);
        }

        public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args)
        {
            double mx = api.Input.MouseX - Bounds.absX, my = api.Input.MouseY - Bounds.absY;
            if (mx < 0 || my < 0 || mx >= Bounds.OuterWidth || my >= Bounds.OuterHeight) return;
            int old = first;
            first = Math.Max(0, Math.Min(Math.Max(0, rows.Count - VisibleRows), first - Math.Sign(args.delta) * 3));
            if (first != old) { Redraw(); args.SetHandled(true); }
        }

        public override void Dispose()
        {
            base.Dispose();
            tex?.Dispose();
        }
    }
}
