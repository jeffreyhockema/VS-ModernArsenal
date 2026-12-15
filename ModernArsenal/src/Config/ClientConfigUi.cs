using System;
using System.Reflection;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using ModernArsenal.Shared;

namespace ModernArsenal.Config
{
    /// <summary>
    /// CLIENT: the <c>.maconfig</c> command and the built-in settings dialog (the fallback when ConfigLib is not installed; with
    /// ConfigLib the same file is edited through its screen, see assets/modernarsenal/config/configlib-patches.json).
    ///   .maconfig               open the settings dialog
    ///   .maconfig list          print every key and its value
    ///   .maconfig reload        re-read ModConfig/modernarsenal-client.json
    ///   .maconfig set k v       change one key and save
    /// A slow tick also picks up edits made to the file by other tools (ConfigLib, a text editor).
    /// </summary>
    public static class ClientConfigUi
    {
        private static GuiDialogClientConfig dialog;
        private static long tickId;
        private static ICoreClientAPI api;

        public static void Start(ICoreClientAPI capi)
        {
            api = capi;
            SafeRun.Guard(capi.Logger, "client.config", () => ArsenalClientConfig.Load(capi));
            tickId = capi.Event.RegisterGameTickListener(_ => ArsenalClientConfig.ReloadIfChanged(capi), SafeRun.ErrorHandler(capi.Logger, "client.config.tick"), 1000);
            try
            {
                var parsers = capi.ChatCommands.Parsers;
                capi.ChatCommands.Create("maconfig")
                    .WithDescription(Lang.Get("modernarsenal:cmd-maconfig-desc"))
                    .WithArgs(parsers.OptionalWord("action"), parsers.OptionalWord("key"), parsers.OptionalAll("value"))
                    .HandleWith(Handle);
            }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Could not register .maconfig: {0}", e.Message); }
            // v06r-config: an unbound hotkey, so the dialog is listed under Settings > Controls (bind it there); .maconfig keeps working
            try
            {
                capi.Input.RegisterHotKey(GuiDialogClientConfig.Hotkey, Lang.Get("modernarsenal:hotkey-settings"), GlKeys.Unknown, HotkeyType.GUIOrOtherControls);
                dialog ??= new GuiDialogClientConfig(capi);
                capi.Gui.RegisterDialog(dialog);
            }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Could not register the settings hotkey: {0}", e.Message); }
        }

        /// <summary>Dev harness (AutoShot "ui": "config"): opens the settings dialog on the given tab.</summary>
        internal static void OpenOnTab(int tab)
        {
            if (api == null) return;
            GuiDialogClientConfig.SelectTab(tab);
            dialog ??= new GuiDialogClientConfig(api);
            if (dialog.IsOpened()) dialog.Refresh(); else dialog.TryOpen();
        }

        public static void Dispose(ICoreClientAPI capi)
        {
            if (tickId != 0) capi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            try { dialog?.TryClose(); dialog?.Dispose(); } catch (Exception) { }
            ArsenalClientConfig.SaveIfPending(capi);   // v06r-config: a change that was still waiting for the slider to be released
            dialog = null;
            api = null;   // v06r-client CLI-8
        }

        private static TextCommandResult Handle(TextCommandCallingArgs args)
        {
            string action = (args[0] as string)?.ToLowerInvariant();
            switch (action)
            {
                case null:
                case "":
                case "open":
                    dialog ??= new GuiDialogClientConfig(api);
                    dialog.TryOpen();
                    return TextCommandResult.Success(Lang.Get("modernarsenal:cfg-opened"));
                case "reload":
                    ArsenalClientConfig.Load(api);
                    dialog?.Refresh();
                    return TextCommandResult.Success(Lang.Get("modernarsenal:cfg-reloaded"));
                case "list":
                {
                    var sb = new StringBuilder();
                    foreach (FieldInfo f in ArsenalClientConfig.Keys()) sb.AppendLine(f.Name + " = " + ArsenalClientConfig.ValueText(f));
                    return TextCommandResult.Success(sb.ToString());
                }
                case "set":
                {
                    string key = args[1] as string, val = (args[2] as string)?.Trim();
                    if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(val)) return TextCommandResult.Error(Lang.Get("modernarsenal:cfg-usage-set"));
                    string err = ArsenalClientConfig.Set(api, key, val);
                    if (err != null) return TextCommandResult.Error(err);
                    dialog?.Refresh();
                    FieldInfo f = ArsenalClientConfig.FindKey(key);
                    return TextCommandResult.Success(f.Name + " = " + ArsenalClientConfig.ValueText(f));
                }
                default:
                    return TextCommandResult.Error(Lang.Get("modernarsenal:cfg-usage"));
            }
        }
    }

    /// <summary>Simple two-column dialog: a switch per bool, a slider per number. Every change is applied and saved at once.</summary>
    public sealed class GuiDialogClientConfig : GuiDialog
    {
        // key, min, max, step (step 0 = switch, step -1 = a choice: dropdown of the key's allowed values, ChoiceValues)
        private static readonly (string key, float min, float max, float step)[] Rows =
        {
            (nameof(ArsenalClientConfig.AdsToggle), 0, 0, 0),
            (nameof(ArsenalClientConfig.AdsSensitivityMult), 0.2f, 3f, 0.05f),
            (nameof(ArsenalClientConfig.AdsSensitivityExponent), 0f, 1.5f, 0.05f),
            (nameof(ArsenalClientConfig.AdsZoomStrength), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ScopeZoomAlways), 0, 0, 0),
            (nameof(ArsenalClientConfig.ScopeBoltCycleOffScope), 0, 0, 0),   // v052-gapfix
            (nameof(ArsenalClientConfig.MuzzleFlashIntensity), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.WeaponVolume), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.GunshotVolume), 0f, 1f, 0.05f),   // v051-loud
            (nameof(ArsenalClientConfig.ViewModelBob), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ViewModelSway), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ViewModelFov), 29f, 90f, 1f),   // v06r-config: 29 = "default" (stored as 0), 30..90 as Clamp
            (nameof(ArsenalClientConfig.KeepFpHands), 0, 0, 0),
            (nameof(ArsenalClientConfig.FpArmsStyle), 0, 0, -1),   // v052-nativearms
            (nameof(ArsenalClientConfig.HitmarkerEnabled), 0, 0, 0),
            (nameof(ArsenalClientConfig.HitmarkerVolume), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.HitmarkerScale), 0.5f, 3f, 0.1f),
            (nameof(ArsenalClientConfig.KillSoundEnabled), 0, 0, 0),
            (nameof(ArsenalClientConfig.KillSoundVolume), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.HeadshotSoundEnabled), 0, 0, 0),
            (nameof(ArsenalClientConfig.HeadshotSoundVolume), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.HudCorner), 0, 3, 1),
            (nameof(ArsenalClientConfig.HudOffsetX), -600, 600, 5),
            (nameof(ArsenalClientConfig.HudOffsetY), -600, 600, 5),
            (nameof(ArsenalClientConfig.HudScale), 0.6f, 2f, 0.05f),
            (nameof(ArsenalClientConfig.HudBackground), 0, 0, 0),
            (nameof(ArsenalClientConfig.HudTextFull), 0, 0, 0),
            (nameof(ArsenalClientConfig.FlashMaxOpacity), 0.05f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ReducedFlash), 0, 0, 0),
            (nameof(ArsenalClientConfig.GoreLevel), 0, 2, 1),
            (nameof(ArsenalClientConfig.BloodOnGun), 0, 0, 0),
            (nameof(ArsenalClientConfig.MaxDecalsClient), 0, 1000, 50),
            (nameof(ArsenalClientConfig.DecalLifetimeClient), 5f, 180f, 5f),
            (nameof(ArsenalClientConfig.GoreLodDistance), 16f, 256f, 8f),
            (nameof(ArsenalClientConfig.ShowWoundsOnPlayers), 0, 0, 0),
            (nameof(ArsenalClientConfig.BulletHoles), 0, 0, 0),
            // v06-feedback
            (nameof(ArsenalClientConfig.SoftSmoke), 0, 0, 0),
            (nameof(ArsenalClientConfig.ImpactPuffs), 0, 0, 0),
            (nameof(ArsenalClientConfig.BodyHitSoundVolume), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.CameraShakeIntensity), 0f, 1f, 0.05f),   // v06-smallwins
            (nameof(ArsenalClientConfig.EarRinging), 0, 0, 0),   // v06-audio
            (nameof(ArsenalClientConfig.EarRingingVolume), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.MuffleAudio), 0, 0, 0),
            (nameof(ArsenalClientConfig.DistantGunshotSounds), 0, 0, 0),
            (nameof(ArsenalClientConfig.VisualSoundCues), 0, 0, 0),   // v06r-config
            (nameof(ArsenalClientConfig.MuzzleBlastDust), 0, 0, 0),   // v052-world
            (nameof(ArsenalClientConfig.TerrainEchoes), 0, 0, 0),
            (nameof(ArsenalClientConfig.CloseImpactEffects), 0, 0, 0),   // v052-underfire
            (nameof(ArsenalClientConfig.BrassSurfaceSounds), 0, 0, 0),
            (nameof(ArsenalClientConfig.BarrelSmoke), 0, 0, 0),   // v052-heavy
            (nameof(ArsenalClientConfig.BayonetImpactFx), 0, 0, 0),   // v052-gaps
        };

        // tab sections (keys of Rows); each tab lays its rows out in two columns
        private static readonly (string title, string[] keys)[] Sections =
        {
            ("cfg-tab-aiming", new[] { nameof(ArsenalClientConfig.AdsToggle), nameof(ArsenalClientConfig.AdsSensitivityMult), nameof(ArsenalClientConfig.AdsSensitivityExponent), nameof(ArsenalClientConfig.AdsZoomStrength), nameof(ArsenalClientConfig.ScopeZoomAlways), nameof(ArsenalClientConfig.ScopeBoltCycleOffScope) }),
            ("cfg-tab-viewmodel", new[] { nameof(ArsenalClientConfig.ViewModelBob), nameof(ArsenalClientConfig.ViewModelSway), nameof(ArsenalClientConfig.ViewModelFov), nameof(ArsenalClientConfig.FpArmsStyle), nameof(ArsenalClientConfig.KeepFpHands) }),
            ("cfg-tab-feedback", new[] { nameof(ArsenalClientConfig.HitmarkerEnabled), nameof(ArsenalClientConfig.HitmarkerVolume), nameof(ArsenalClientConfig.HitmarkerScale), nameof(ArsenalClientConfig.KillSoundEnabled), nameof(ArsenalClientConfig.KillSoundVolume), nameof(ArsenalClientConfig.HeadshotSoundEnabled), nameof(ArsenalClientConfig.HeadshotSoundVolume), nameof(ArsenalClientConfig.BodyHitSoundVolume), nameof(ArsenalClientConfig.WeaponVolume), nameof(ArsenalClientConfig.GunshotVolume), nameof(ArsenalClientConfig.EarRinging), nameof(ArsenalClientConfig.EarRingingVolume), nameof(ArsenalClientConfig.MuffleAudio), nameof(ArsenalClientConfig.DistantGunshotSounds), nameof(ArsenalClientConfig.TerrainEchoes), nameof(ArsenalClientConfig.MuzzleBlastDust), nameof(ArsenalClientConfig.CloseImpactEffects), nameof(ArsenalClientConfig.BrassSurfaceSounds) }),
            ("cfg-tab-hud", new[] { nameof(ArsenalClientConfig.HudCorner), nameof(ArsenalClientConfig.HudOffsetX), nameof(ArsenalClientConfig.HudOffsetY), nameof(ArsenalClientConfig.HudScale), nameof(ArsenalClientConfig.HudBackground), nameof(ArsenalClientConfig.HudTextFull) }),
            ("cfg-tab-gore", new[] { nameof(ArsenalClientConfig.GoreLevel), nameof(ArsenalClientConfig.BloodOnGun), nameof(ArsenalClientConfig.MaxDecalsClient), nameof(ArsenalClientConfig.DecalLifetimeClient), nameof(ArsenalClientConfig.GoreLodDistance), nameof(ArsenalClientConfig.ShowWoundsOnPlayers), nameof(ArsenalClientConfig.BulletHoles), nameof(ArsenalClientConfig.ImpactPuffs), nameof(ArsenalClientConfig.SoftSmoke), nameof(ArsenalClientConfig.BarrelSmoke), nameof(ArsenalClientConfig.BayonetImpactFx) }),   // v052-heavy: BarrelSmoke; v052-gaps: BayonetImpactFx
            ("cfg-tab-access", new[] { nameof(ArsenalClientConfig.MuzzleFlashIntensity), nameof(ArsenalClientConfig.FlashMaxOpacity), nameof(ArsenalClientConfig.ReducedFlash), nameof(ArsenalClientConfig.CameraShakeIntensity), nameof(ArsenalClientConfig.VisualSoundCues) }),
        };
        private static int selectedTab;

        /// <summary>v06r-config: hotkey code of the settings dialog (unbound by default, bind it under Settings > Controls).</summary>
        public const string Hotkey = "modernarsenal-settings";
        public override string ToggleKeyCombinationCode => Hotkey;
        public override bool PrefersUngrabbedMouse => true;

        public GuiDialogClientConfig(ICoreClientAPI capi) : base(capi) { }

        public override void OnGuiOpened()
        {
            base.OnGuiOpened();
            Compose();
        }

        // v06r-config (UI-5): sliders apply at once but the file is written when the slider is released, a tab is changed or the dialog closes
        public override void OnGuiClosed()
        {
            base.OnGuiClosed();
            ArsenalClientConfig.SaveIfPending(capi);
        }

        public override void OnMouseUp(MouseEvent args)
        {
            base.OnMouseUp(args);
            ArsenalClientConfig.SaveIfPending(capi);
        }

        internal static void SelectTab(int tab) => selectedTab = Math.Max(0, Math.Min(Sections.Length - 1, tab));

        public void Refresh()
        {
            if (IsOpened()) Compose();
        }

        private void OnTabClicked(int index)
        {
            ArsenalClientConfig.SaveIfPending(capi);
            selectedTab = index;
            Compose();
        }

        private static string L(string key) => Lang.Get(ArsenalIds.ModId + ":" + key);

        /// <summary>v052-nativearms: the values of a choice row (step -1); their labels are the lang keys cfg-&lt;Key&gt;-&lt;value&gt;.</summary>
        private static string[] ChoiceValues(string key) => key == nameof(ArsenalClientConfig.FpArmsStyle) ? ArsenalClientConfig.FpArmsStyles : Array.Empty<string>();

        /// <summary>"Ammo display corner: bottom right": the slider only shows a number, so the label names the corner.</summary>
        private static string CornerLabel(int corner) => L("HudCorner") + ": " + L("cfg-HudCorner-" + Math.Max(0, Math.Min(3, corner)));

        /// <summary>v06r-config: labels that name the slider's value (the slider itself shows no number): gore off / reduced / full, field of view "default".</summary>
        private static string ValueLabel(string key, int sliderValue)
        {
            if (key == nameof(ArsenalClientConfig.GoreLevel)) return L(key) + ": " + L("cfg-GoreLevel-" + Math.Max(0, Math.Min(2, sliderValue)));
            if (key == nameof(ArsenalClientConfig.ViewModelFov)) return L(key) + (sliderValue < 30 ? string.Empty : ": " + sliderValue);
            return null;
        }

        /// <summary>Slider position to the stored value (field of view: the lowest position is "default" = 0).</summary>
        private static float ToConfig(string key, int sliderValue, float step) => key == nameof(ArsenalClientConfig.ViewModelFov) && sliderValue < 30 ? 0f : sliderValue * step;
        private static int ToSlider(string key, float cur, float step) => key == nameof(ArsenalClientConfig.ViewModelFov) && cur < 30f ? 29 : (int)Math.Round(cur / step);

        private void Compose()
        {
            double colW = 380, rowH = 44;   // two label lines fit (long translations, "Ammo display corner: bottom right")
            var sec = Sections[Math.Min(selectedTab, Sections.Length - 1)];
            var rows = new System.Collections.Generic.List<(string key, float min, float max, float step)>();
            foreach (string k in sec.keys) foreach (var r0 in Rows) if (r0.key == k) rows.Add(r0);
            // v06-visual: tabs with more than 10 rows (Feedback 13) use three narrower columns: two columns of 7 rows were taller than a 1280x720 window
            // v06-visual (revised): pick the first layout that fits the window in GUI units (width and height), tried in order:
            // 2 columns / 44, 2 / 36, 3 columns of 300 / 44, 3 of 260 / 36. The GUI scale differs per resolution and setting, so this is measured, not assumed.
            double availW = capi.Render.FrameWidth / Math.Max(0.5, RuntimeEnv.GUIScale) * 0.92, availH = capi.Render.FrameHeight / Math.Max(0.5, RuntimeEnv.GUIScale) * 0.9;
            (int c, double w, double h)[] layouts = { (2, 380, 44), (2, 380, 36), (3, 300, 44), (3, 260, 36) };
            int cols = layouts[layouts.Length - 1].c; colW = layouts[layouts.Length - 1].w; rowH = layouts[layouts.Length - 1].h;
            foreach (var lo in layouts)
            {
                double wUnits = lo.w * lo.c + 20 * (lo.c - 1) + 90, hUnits = 104 + ((rows.Count + lo.c - 1) / lo.c) * lo.h + 40 + 32 + 110;   // v06r-config: +32 for the reset button
                if (wUnits <= availW && hUnits <= availH) { cols = lo.c; colW = lo.w; rowH = lo.h; break; }
            }
            int perCol = (rows.Count + cols - 1) / cols;
            ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
            ElementBounds bg = ElementStdBounds.DialogBackground().WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bg.BothSizing = ElementSizing.FitToChildren;
            var children = new System.Collections.Generic.List<ElementBounds>();

            var tabs = new GuiTab[Sections.Length];
            for (int i = 0; i < tabs.Length; i++) tabs[i] = new GuiTab { Name = L(Sections[i].title), DataInt = i };
            ElementBounds tabBounds = ElementBounds.Fixed(0, 36, colW * cols + 20 * (cols - 1), 28);
            children.Add(tabBounds);

            GuiComposer c = capi.Gui.CreateCompo("modernarsenal-clientcfg", dlg)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(L("cfg-title"), () => TryClose())
                .BeginChildElements(bg)
                .AddHorizontalTabs(tabs, tabBounds, OnTabClicked, CairoFont.WhiteSmallText().WithFontSize(14), CairoFont.WhiteSmallText().WithFontSize(14).WithColor(GuiStyle.ActiveButtonTextColor), "tabs");

            CairoFont font = CairoFont.WhiteSmallText();
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                double x = (i / perCol) * (colW + 20), y = 84 + (i % perCol) * rowH;
                string label = L(r.key);
                bool corner = r.key == nameof(ArsenalClientConfig.HudCorner);
                if (corner) label = CornerLabel(ArsenalClientConfig.Current.HudCorner);
                else if (r.step != 0 && ValueLabel(r.key, ToSlider(r.key, Convert.ToSingle(ArsenalClientConfig.FindKey(r.key).GetValue(ArsenalClientConfig.Current)), r.step)) is string vl) label = vl;
                string hint = Lang.GetIfExists(ArsenalIds.ModId + ":" + r.key + "Comment");   // shown as a tooltip over the label
                if (r.step < 0)
                {
                    // v052-nativearms: a dropdown of named values (FpArmsStyle: native / gloved)
                    ElementBounds lb = ElementBounds.Fixed(x, y + 4, colW * 0.5, 24), db = ElementBounds.Fixed(x + colW * 0.52, y, colW * 0.48, 28);
                    children.Add(lb); children.Add(db);
                    string key = r.key;
                    string[] vals = ChoiceValues(key), names = new string[vals.Length];
                    for (int k = 0; k < vals.Length; k++) names[k] = L("cfg-" + key + "-" + vals[k]);
                    int sel = Math.Max(0, Array.IndexOf(vals, Convert.ToString(ArsenalClientConfig.FindKey(key).GetValue(ArsenalClientConfig.Current))));
                    c.AddStaticText(label, font, lb, "lb-" + key)
                     .AddDropDown(vals, names, sel, (code, selected) => { if (selected) ArsenalClientConfig.Set(capi, key, code); }, db, "dd-" + key);
                    if (!string.IsNullOrEmpty(hint)) c.AddHoverText(hint, CairoFont.WhiteDetailText(), 320, lb.FlatCopy());
                }
                else if (r.step == 0)
                {
                    ElementBounds lb = ElementBounds.Fixed(x + 40, y + 4, colW - 40, 24), sb = ElementBounds.Fixed(x, y, 30, 30);
                    children.Add(lb); children.Add(sb);
                    string key = r.key;
                    c.AddStaticText(label, font, lb, "lb-" + key)
                     .AddSwitch(on => { ArsenalClientConfig.Set(capi, key, on ? "true" : "false"); }, sb, "sw-" + key);
                    if (!string.IsNullOrEmpty(hint)) c.AddHoverText(hint, CairoFont.WhiteDetailText(), 320, lb.FlatCopy());
                }
                else
                {
                    // wide label column: "Ammo display corner: bottom right" and the longer translations must fit
                    ElementBounds lb = ElementBounds.Fixed(x, y + 4, colW * 0.62, 24), sb = ElementBounds.Fixed(x + colW * 0.64, y, colW * 0.36, 30);
                    children.Add(lb); children.Add(sb);
                    string key = r.key; float step = r.step;
                    c.AddStaticText(label, font, lb, "lb-" + key)
                     .AddSlider(v =>
                     {
                         ArsenalClientConfig.Set(capi, key, ToConfig(key, v, step).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture), false);   // v06r-config: saved on release
                         if (key == nameof(ArsenalClientConfig.HudCorner)) SingleComposer?.GetStaticText("lb-" + key)?.SetValue(CornerLabel(v));
                         else if (ValueLabel(key, v) is string vl2) SingleComposer?.GetStaticText("lb-" + key)?.SetValue(vl2);
                         return true;
                     }, sb, "sl-" + key);
                    if (!string.IsNullOrEmpty(hint)) c.AddHoverText(hint, CairoFont.WhiteDetailText(), 320, lb.FlatCopy());
                }
            }
            ElementBounds note = ElementBounds.Fixed(0, 104 + perCol * rowH, colW * cols + 20 * (cols - 1), 40);
            children.Add(note);
            c.AddStaticText(L("cfg-reset-hint"), CairoFont.WhiteDetailText(), note);
            // v06r-config: reset this tab to the defaults
            ElementBounds resetB = ElementBounds.Fixed(0, 104 + perCol * rowH + 44, 260, 28);
            children.Add(resetB);
            string[] tabKeys = sec.keys;
            c.AddSmallButton(L("cfg-reset-tab"), () => { ArsenalClientConfig.ResetKeys(capi, tabKeys); Compose(); return true; }, resetB, EnumButtonStyle.Normal, "reset-tab");
            bg.WithChildren(children.ToArray());
            SingleComposer = c.EndChildElements().Compose();
            SingleComposer.GetHorizontalTabs("tabs").SetValue(selectedTab, false);

            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                FieldInfo f = ArsenalClientConfig.FindKey(r.key);
                object v = f.GetValue(ArsenalClientConfig.Current);
                if (r.step < 0) continue;   // v052-nativearms: the dropdown got its value when composed
                if (r.step == 0) SingleComposer.GetSwitch("sw-" + r.key)?.SetValue((bool)v);
                else
                {
                    float cur = v is int iv ? iv : (float)v;
                    SingleComposer.GetSlider("sl-" + r.key)?.SetValues(ToSlider(r.key, cur, r.step), (int)Math.Round(r.min / r.step), (int)Math.Round(r.max / r.step), 1);
                }
            }
        }
    }
}
