using System;
using Cairo;
using Vintagestory.API.Client;
using ModernArsenal.Config;

namespace ModernArsenal.Firearms.Client
{
    /// <summary>
    /// Ammo panel: status line (RELOAD [R] / ! JAMMED [R] to clear / ! NO 9mm AMMO / ! BROKEN: repair at a gunsmith bench /
    /// stop sprinting hint), "24 / 90" with the fire mode, the ammo type and a thin reload progress bar. Opened while a gun is held.
    /// Corner, offset and scale come from the client config (<see cref="ArsenalClientConfig"/>; the panel is recomposed when they
    /// change). Texts are only re-rendered when they change (SetNewText re-composes the text texture); the controller refreshes
    /// every 50 ms and right after each shot / server event, the bar is redrawn only when it moved by 1 %.
    /// Default placement: bottom right, 70 px above the screen edge so it clears the vanilla hotbar / stat bars at GUI scale 1-2.
    /// </summary>
    public class HudAmmo : HudElement
    {
        private const double W = 320, BarH = 6;
        private string lastAmmo, lastMode, lastStatus, lastType, lastZero;
        private int cfgVersion = -1;
        private float progress = -1f;
        private int barPct = -2;
        // Minimal-text cues: counter tint, warning glyph, fire-mode pips (no words).
        private int glyph, pips;      // glyph: 0 none, 1 warning triangle (red), 2 warning triangle (yellow, clearing); pips: 0 none, 1 semi, 3 burst, 5 auto
        private double[] lastTint;   // review-2026-12: the callers pass static readonly tint arrays, so a reference compare is enough (was a "r,g,b" string per call)
        private int cueStep;          // v06r-config: sound-only-event cue, 0 hidden .. 4 fully visible (fades in steps, so it redraws at most 4 times)

        public override string ToggleKeyCombinationCode => null;
        public override bool Focusable => false;

        public HudAmmo(ICoreClientAPI capi) : base(capi)
        {
            ApplyConfig(ArsenalClientConfig.Current);
        }

        /// <summary>Recomposes when the client config changed since the last call (cheap version compare otherwise).</summary>
        public void ApplyConfig(ArsenalClientConfig cfg)
        {
            if (cfgVersion == ArsenalClientConfig.Version && SingleComposer != null) return;
            cfgVersion = ArsenalClientConfig.Version;
            Compose(cfg);
            lastAmmo = lastMode = lastStatus = lastType = lastZero = null;   // texts are rebuilt by the next Set
            lastTint = null;
            barPct = -2;
        }

        private void Compose(ArsenalClientConfig cfg)
        {
            double s = cfg.HudScale;
            ElementBounds statusB = ElementBounds.Fixed(0, 0, W * s, 22 * s);
            ElementBounds glyphB = ElementBounds.Fixed(W * s - 22 * s, 0, 22 * s, 22 * s);
            ElementBounds pipsB = ElementBounds.Fixed(196 * s, 30 * s, 124 * s, 24 * s);
            ElementBounds ammoB = ElementBounds.Fixed(0, 22 * s, 190 * s, 36 * s);
            ElementBounds modeB = ElementBounds.Fixed(196 * s, 30 * s, 124 * s, 24 * s);
            ElementBounds typeB = ElementBounds.Fixed(0, 58 * s, W * s, 20 * s);   // ammo type: "AP" or "FMJ  >  AP" (loaded > selected for the next reload)
            ElementBounds barB = ElementBounds.Fixed(0, 82 * s, W * s, BarH * s);
            ElementBounds zeroB = ElementBounds.Fixed(0, 34 * s, 80 * s, 20 * s);   // zero of an adjustable optic, small, left of the counter
            ElementBounds cueB = ElementBounds.Fixed(2 * s, 56 * s, 24 * s, 24 * s);   // v06r-config: sound-only cue, small, bottom left (the ammo-type row is right-aligned and short)
            ElementBounds bg = ElementBounds.Fixed(0, 0, W * s, 90 * s).WithFixedPadding(6);
            bg.BothSizing = ElementSizing.FitToChildren;
            bg.WithChildren(statusB, glyphB, ammoB, modeB, pipsB, typeB, barB, zeroB, cueB);

            bool right = cfg.HudCorner == 0 || cfg.HudCorner == 2, bottom = cfg.HudCorner == 0 || cfg.HudCorner == 1;
            double pad = GuiStyle.DialogToScreenPadding;
            double ox = pad + cfg.HudOffsetX, oy = (bottom ? pad + 70 : pad) + cfg.HudOffsetY;
            EnumDialogArea area = cfg.HudCorner switch
            {
                1 => EnumDialogArea.LeftBottom,
                2 => EnumDialogArea.RightTop,
                3 => EnumDialogArea.LeftTop,
                _ => EnumDialogArea.RightBottom,
            };
            ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(area)
                .WithFixedAlignmentOffset(right ? -ox : ox, bottom ? -oy : oy);

            CairoFont ammoFont = CairoFont.WhiteMediumText().WithOrientation(EnumTextOrientation.Right).WithFontSize((float)(26 * s));
            CairoFont modeFont = CairoFont.WhiteSmallText().WithOrientation(EnumTextOrientation.Left).WithFontSize((float)(18 * s));
            CairoFont typeFont = CairoFont.WhiteSmallText().WithOrientation(EnumTextOrientation.Right).WithFontSize((float)(16 * s)).WithColor(new double[] { 0.95, 0.8, 0.45, 1.0 });
            CairoFont zeroFont = CairoFont.WhiteSmallText().WithOrientation(EnumTextOrientation.Left).WithFontSize((float)(14 * s)).WithColor(new double[] { 0.95, 0.8, 0.45, 0.9 });
            CairoFont statusFont = CairoFont.WhiteSmallText().WithOrientation(EnumTextOrientation.Right).WithFontSize((float)(16 * s))
                .WithColor(new double[] { 1.0, 0.3, 0.25, 1.0 }).WithWeight(FontWeight.Bold);

            // Without the dark box (the default) the text gets a dark outline so it stays readable over the gun and the sky.
            if (!cfg.HudBackground)
            {
                double[] outline = { 0, 0, 0, 0.85 };
                double ow = Math.Max(1.5, 2.0 * s);
                ammoFont = ammoFont.WithStroke(outline, ow);
                modeFont = modeFont.WithStroke(outline, ow);
                typeFont = typeFont.WithStroke(outline, ow);
                zeroFont = zeroFont.WithStroke(outline, ow);
                statusFont = statusFont.WithStroke(outline, ow);
            }

            SingleComposer?.Dispose();
            GuiComposer comp = capi.Gui.CreateCompo("modernarsenal-ammohud", dlg);
            if (cfg.HudBackground) comp.AddGameOverlay(bg);
            SingleComposer = comp
                .BeginChildElements(bg)
                    .AddDynamicText("", statusFont, statusB, "status")
                    .AddDynamicText("", ammoFont, ammoB, "ammo")
                    .AddDynamicText("", modeFont, modeB, "mode")
                    .AddDynamicCustomDraw(glyphB, DrawGlyph, "glyph")
                    .AddDynamicCustomDraw(pipsB, DrawPips, "pips")
                    .AddDynamicText("", typeFont, typeB, "type")
                    .AddDynamicText("", zeroFont, zeroB, "zero")
                    .AddDynamicCustomDraw(barB, DrawBar, "bar")
                    .AddDynamicCustomDraw(cueB, DrawCue, "cue")
                .EndChildElements()
                .Compose();
        }

        private void DrawGlyph(Context ctx, ImageSurface surface, ElementBounds b)
        {
            if (glyph == 0) return;
            double w = b.OuterWidth, h = b.OuterHeight, m = 2;
            if (glyph == 3)
            {
                // v06r-config: worn gun (durability under 25 %): an orange DIAMOND with a crack, so the cue is a shape and not only the orange counter
                ctx.MoveTo(w / 2, m); ctx.LineTo(w - m, h / 2); ctx.LineTo(w / 2, h - m); ctx.LineTo(m, h / 2); ctx.ClosePath();
                ctx.SetSourceRGBA(0, 0, 0, 0.7); ctx.LineWidth = 4; ctx.StrokePreserve();
                ctx.SetSourceRGBA(1, 0.65, 0.2, 1); ctx.Fill();
                ctx.SetSourceRGBA(0, 0, 0, 0.9); ctx.LineWidth = Math.Max(1.5, w * 0.09);
                ctx.MoveTo(w * 0.5, h * 0.2); ctx.LineTo(w * 0.42, h * 0.45); ctx.LineTo(w * 0.58, h * 0.58); ctx.LineTo(w * 0.5, h * 0.82); ctx.Stroke();
                return;
            }
            ctx.MoveTo(w / 2, m); ctx.LineTo(w - m, h - m); ctx.LineTo(m, h - m); ctx.ClosePath();
            ctx.SetSourceRGBA(0, 0, 0, 0.7); ctx.LineWidth = 4; ctx.StrokePreserve();
            if (glyph == 2) ctx.SetSourceRGBA(0.95, 0.8, 0.45, 1); else ctx.SetSourceRGBA(1, 0.3, 0.25, 1);
            ctx.Fill();
            ctx.SetSourceRGBA(0, 0, 0, 0.9);
            ctx.Rectangle(w / 2 - w * 0.06, h * 0.38, w * 0.12, h * 0.28); ctx.Fill();
            ctx.Rectangle(w / 2 - w * 0.06, h * 0.72, w * 0.12, h * 0.1); ctx.Fill();
        }

        /// <summary>v06r-config: the "click" mark: a ring with four short ticks, amber, drawn at the fading opacity.</summary>
        private void DrawCue(Context ctx, ImageSurface surface, ElementBounds b)
        {
            if (cueStep <= 0) return;
            double a = cueStep / 4.0, w = b.OuterWidth, h = b.OuterHeight, cx = w / 2, cy = h / 2, r = Math.Min(w, h) * 0.2;
            ctx.LineCap = LineCap.Round;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 0) { ctx.SetSourceRGBA(0, 0, 0, 0.7 * a); ctx.LineWidth = 4.5; } else { ctx.SetSourceRGBA(0.95, 0.8, 0.45, a); ctx.LineWidth = 2.2; }
                ctx.NewPath(); ctx.Arc(cx, cy, r, 0, Math.PI * 2); ctx.Stroke();
                for (int i = 0; i < 4; i++)
                {
                    double ang = Math.PI / 4 + i * Math.PI / 2, c = Math.Cos(ang), s = Math.Sin(ang);
                    ctx.NewPath(); ctx.MoveTo(cx + c * r * 1.7, cy + s * r * 1.7); ctx.LineTo(cx + c * r * 2.7, cy + s * r * 2.7); ctx.Stroke();
                }
            }
        }

        /// <summary>v06r-config: shows the sound-only-event cue; <paramref name="step"/> 0 (hidden) .. 4 (full). Redraws only when the step changes.</summary>
        public void SetSoundCue(int step)
        {
            if (SingleComposer == null) return;
            step = Math.Max(0, Math.Min(4, step));
            if (step == cueStep) return;
            cueStep = step;
            SingleComposer.GetCustomDraw("cue")?.Redraw();
        }

        private void DrawPips(Context ctx, ImageSurface surface, ElementBounds b)
        {
            if (pips <= 0) return;
            double h = b.OuterHeight, r = pips == 5 ? h * 0.13 : h * 0.2, gap = pips == 5 ? r * 2.6 : r * 3.2;
            double x = 2 + r;
            for (int i = 0; i < pips; i++, x += gap)
            {
                ctx.Arc(x, h * 0.55, r + 1.5, 0, Math.PI * 2); ctx.SetSourceRGBA(0, 0, 0, 0.7); ctx.Fill();
                ctx.Arc(x, h * 0.55, r, 0, Math.PI * 2); ctx.SetSourceRGBA(0.95, 0.8, 0.45, 0.95); ctx.Fill();
            }
        }

        /// <summary>Minimal text mode: pips instead of the mode word, a warning glyph, and a tint on the counter.</summary>
        public void SetCues(int newGlyph, int newPips, double[] newTint)
        {
            if (SingleComposer == null) return;
            if (newGlyph != glyph) { glyph = newGlyph; SingleComposer.GetCustomDraw("glyph")?.Redraw(); }
            if (newPips != pips) { pips = newPips; SingleComposer.GetCustomDraw("pips")?.Redraw(); }
            if (!ReferenceEquals(newTint, lastTint))
            {
                lastTint = newTint;
                var t = SingleComposer.GetDynamicText("ammo");
                if (t != null) { t.Font.Color = newTint; t.SetNewText(lastAmmo ?? "", false, true); }
            }
        }

        private void DrawBar(Context ctx, ImageSurface surface, ElementBounds b)
        {
            if (progress < 0f) return;
            double w = b.OuterWidth, h = b.OuterHeight;
            ctx.SetSourceRGBA(0, 0, 0, 0.55);
            ctx.Rectangle(0, 0, w, h);
            ctx.Fill();
            ctx.SetSourceRGBA(0.95, 0.8, 0.45, 0.95);
            ctx.Rectangle(1, 1, Math.Max(0, (w - 2) * progress), h - 2);
            ctx.Fill();
        }

        public void Set(string ammo, string mode, string status, string type = "")
        {
            if (SingleComposer == null) return;
            if (ammo != lastAmmo) { SingleComposer.GetDynamicText("ammo")?.SetNewText(ammo ?? ""); lastAmmo = ammo; }
            if (mode != lastMode) { SingleComposer.GetDynamicText("mode")?.SetNewText(mode ?? ""); lastMode = mode; }
            if (type != lastType) { SingleComposer.GetDynamicText("type")?.SetNewText(type ?? ""); lastType = type; }
            if (status != lastStatus) { SingleComposer.GetDynamicText("status")?.SetNewText(status ?? ""); lastStatus = status; }
        }

        /// <summary>Zero of an adjustable optic ("300 m"), shown only while aiming with one; empty hides it.</summary>
        public void SetZero(string zero)
        {
            if (SingleComposer == null || zero == lastZero) return;
            lastZero = zero;
            SingleComposer.GetDynamicText("zero")?.SetNewText(zero ?? "");
        }

        /// <summary>Reload / unjam progress 0..1, negative hides the bar. Redrawn only when it moved by at least 1 %.</summary>
        public void SetProgress(float p)
        {
            if (SingleComposer == null) return;
            int pct = p < 0f ? -1 : (int)(p * 100f);
            if (pct == barPct) return;
            barPct = pct;
            progress = p;
            SingleComposer.GetCustomDraw("bar")?.Redraw();
        }

        public override bool ShouldReceiveKeyboardEvents() => false;
        public override bool ShouldReceiveMouseEvents() => false;
    }
}
