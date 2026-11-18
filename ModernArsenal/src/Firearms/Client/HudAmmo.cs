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
        private string lastAmmo, lastMode, lastStatus, lastType;
        private int cfgVersion = -1;
        private float progress = -1f;
        private int barPct = -2;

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
            lastAmmo = lastMode = lastStatus = lastType = null;   // texts are rebuilt by the next Set
            barPct = -2;
        }

        private void Compose(ArsenalClientConfig cfg)
        {
            double s = cfg.HudScale;
            ElementBounds statusB = ElementBounds.Fixed(0, 0, W * s, 22 * s);
            ElementBounds ammoB = ElementBounds.Fixed(0, 22 * s, 190 * s, 36 * s);
            ElementBounds modeB = ElementBounds.Fixed(196 * s, 30 * s, 124 * s, 24 * s);
            ElementBounds typeB = ElementBounds.Fixed(0, 58 * s, W * s, 20 * s);   // ammo type: "AP" or "FMJ  >  AP" (loaded > selected for the next reload)
            ElementBounds barB = ElementBounds.Fixed(0, 82 * s, W * s, BarH * s);
            ElementBounds bg = ElementBounds.Fixed(0, 0, W * s, 90 * s).WithFixedPadding(6);
            bg.BothSizing = ElementSizing.FitToChildren;
            bg.WithChildren(statusB, ammoB, modeB, typeB, barB);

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
                    .AddDynamicText("", typeFont, typeB, "type")
                    .AddDynamicCustomDraw(barB, DrawBar, "bar")
                .EndChildElements()
                .Compose();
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
