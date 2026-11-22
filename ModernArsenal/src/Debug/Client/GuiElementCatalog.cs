using System;
using System.Collections.Generic;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace ModernArsenal.Debug.Client
{
    /// <summary>One cell of a <see cref="GuiElementCatalog"/>: an item icon (optional) with a name label.</summary>
    public sealed class CatalogEntry
    {
        /// <summary>Slot holding the stack to draw as an icon; null for text-only cells.</summary>
        public ItemSlot Slot;
        public string Label;
        /// <summary>Id handed back to the click handler (item path, creature code, ...).</summary>
        public string Id;
    }

    /// <summary>
    /// A fixed-size grid of clickable cells: item icon on top, name below (or just a centred name for text-only cells).
    /// Hovering an item cell shows the vanilla item tooltip (the same popup inventory slots use). No scrolling: the callers size the
    /// grid to its content. Cell sizes are unscaled pixels, like every other GUI element.
    ///
    /// Static parts (cell backgrounds and labels) are drawn once in <see cref="ComposeElements"/>; per frame only the icons and
    /// the hover highlight are rendered, without allocations.
    /// </summary>
    public sealed class GuiElementCatalog : GuiElement
    {
        private const double IconSize = 30; // unscaled; vanilla slots draw items at 40 in a 48 slot, the guiTransforms are tuned for that ratio

        private readonly IList<CatalogEntry> entries;
        private readonly int cols;
        private readonly int rows;
        private readonly double cellW;
        private readonly double cellH;
        private readonly bool icons;
        private readonly Action<int, bool> onClick;
        private readonly CairoFont labelFont;
        private LoadedTexture hoverTexture;
        private int hoverIndex = -1;
        private ItemSlot hoverSlot;

        public GuiElementCatalog(ICoreClientAPI capi, ElementBounds bounds, IList<CatalogEntry> entries, int cols, double cellW, double cellH,
            bool icons, Action<int, bool> onClick) : base(capi, bounds)
        {
            this.entries = entries;
            this.cols = Math.Max(1, cols);
            rows = Math.Max(1, (entries.Count + this.cols - 1) / this.cols);
            this.cellW = cellW;
            this.cellH = cellH;
            this.icons = icons;
            this.onClick = onClick;
            Bounds.fixedWidth = this.cols * cellW;
            Bounds.fixedHeight = rows * cellH;
            hoverTexture = new LoadedTexture(capi);
            labelFont = new CairoFont(icons ? 12 : 13, GuiStyle.StandardFontName, GuiStyle.DialogDefaultTextColor);
        }

        public override void ComposeElements(Context ctx, ImageSurface surface)
        {
            Bounds.CalcWorldBounds();
            double cw = scaled(cellW), ch = scaled(cellH), gap = scaled(2);
            double inset = scaled(4);

            for (int i = 0; i < entries.Count; i++)
            {
                double x = Bounds.drawX + (i % cols) * cw;
                double y = Bounds.drawY + (i / cols) * ch;

                ctx.SetSourceRGBA(1, 1, 1, 0.12);
                RoundRectangle(ctx, x + gap, y + gap, cw - 2 * gap, ch - 2 * gap, GuiStyle.ElementBGRadius);
                ctx.Fill();
                EmbossRoundRectangleElement(ctx, x + gap, y + gap, cw - 2 * gap, ch - 2 * gap, true);

                string label = entries[i].Label ?? "";
                double boxW = cw - 2 * inset;
                if (icons)
                {
                    // label in the lower part of the cell, up to two lines, centred
                    double labelH = api.Gui.Text.GetMultilineTextHeight(labelFont, label, boxW);
                    double ty = y + ch - labelH - inset;
                    api.Gui.Text.AutobreakAndDrawMultilineTextAt(ctx, labelFont, label, x + inset, ty, boxW, EnumTextOrientation.Center);
                }
                else
                {
                    double labelH = api.Gui.Text.GetMultilineTextHeight(labelFont, label, boxW);
                    double ty = y + (ch - labelH) / 2;
                    api.Gui.Text.AutobreakAndDrawMultilineTextAt(ctx, labelFont, label, x + inset, ty, boxW, EnumTextOrientation.Center);
                }
            }

            // hover highlight texture (one cell)
            ImageSurface hs = new ImageSurface(Format.Argb32, Math.Max(2, (int)cw - 2), Math.Max(2, (int)ch - 2));
            Context hc = genContext(hs);
            hc.SetSourceRGBA(1, 1, 1, 0.35);
            RoundRectangle(hc, 0, 0, hs.Width, hs.Height, GuiStyle.ElementBGRadius);
            hc.Fill();
            generateTexture(hs, ref hoverTexture);
            hc.Dispose();
            hs.Dispose();
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            double cw = scaled(cellW), ch = scaled(cellH);
            double mx = api.Input.MouseX - Bounds.absX;
            double my = api.Input.MouseY - Bounds.absY;

            int hover = -1;
            if (mx >= 0 && my >= 0 && mx < cols * cw && my < rows * ch)
            {
                int idx = (int)(my / ch) * cols + (int)(mx / cw);
                if (idx >= 0 && idx < entries.Count) hover = idx;
            }
            SetHover(hover);

            for (int i = 0; i < entries.Count; i++)
            {
                double x = Bounds.renderX + (i % cols) * cw;
                double y = Bounds.renderY + (i / cols) * ch;

                if (i == hover && hoverTexture != null)
                {
                    api.Render.Render2DTexturePremultipliedAlpha(hoverTexture.TextureId, (float)(x + 1), (float)(y + 1), (float)(cw - 2), (float)(ch - 2));
                }

                ItemSlot slot = entries[i].Slot;
                if (!icons || slot == null || slot.Empty) continue;
                float size = (float)scaled(IconSize);
                double cx = x + cw / 2, cy = y + (ch - scaled(30)) / 2 + scaled(1);
                api.Render.RenderItemstackToGui(slot, cx, cy, 100, size, ColorUtil.WhiteArgb, deltaTime, true, false, false);
            }
        }

        private void SetHover(int index)
        {
            if (index == hoverIndex) return;
            ClearHover();
            hoverIndex = index;
            if (index >= 0 && icons && entries[index].Slot != null)
            {
                hoverSlot = entries[index].Slot;
                api.Input.TriggerOnMouseEnterSlot(hoverSlot);
            }
        }

        /// <summary>Hides the item tooltip (call when the dialog closes or recomposes).</summary>
        public void ClearHover()
        {
            if (hoverSlot != null)
            {
                api.Input.TriggerOnMouseLeaveSlot(hoverSlot);
                hoverSlot = null;
            }
            hoverIndex = -1;
        }

        public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
        {
            base.OnMouseDownOnElement(api, args);
            double cw = scaled(cellW), ch = scaled(cellH);
            double mx = api.Input.MouseX - Bounds.absX;
            double my = api.Input.MouseY - Bounds.absY;
            if (mx < 0 || my < 0) return;
            int idx = (int)(my / ch) * cols + (int)(mx / cw);
            if (idx < 0 || idx >= entries.Count || (int)(mx / cw) >= cols) return;

            bool shift = api.Input.KeyboardKeyState[(int)GlKeys.ShiftLeft] || api.Input.KeyboardKeyState[(int)GlKeys.ShiftRight];
            api.Gui.PlaySound("menubutton_press");
            onClick?.Invoke(idx, shift);
            args.Handled = true;
        }

        public override void Dispose()
        {
            ClearHover();
            base.Dispose();
            hoverTexture.Dispose();
        }
    }
}
