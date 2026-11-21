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
        }

        public static void Dispose(ICoreClientAPI capi)
        {
            if (tickId != 0) capi.Event.UnregisterGameTickListener(tickId);
            tickId = 0;
            try { dialog?.TryClose(); dialog?.Dispose(); } catch (Exception) { }
            dialog = null;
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
                    return TextCommandResult.Success();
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
        // key, min, max, step (step 0 = switch)
        private static readonly (string key, float min, float max, float step)[] Rows =
        {
            (nameof(ArsenalClientConfig.AdsToggle), 0, 0, 0),
            (nameof(ArsenalClientConfig.AdsSensitivityMult), 0.2f, 3f, 0.05f),
            (nameof(ArsenalClientConfig.AdsSensitivityExponent), 0f, 1.5f, 0.05f),
            (nameof(ArsenalClientConfig.AdsZoomStrength), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ScopeZoomAlways), 0, 0, 0),
            (nameof(ArsenalClientConfig.MuzzleFlashIntensity), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.WeaponVolume), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ViewModelBob), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ViewModelSway), 0f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ViewModelFov), 0f, 90f, 1f),
            (nameof(ArsenalClientConfig.KeepFpHands), 0, 0, 0),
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
            (nameof(ArsenalClientConfig.FlashMaxOpacity), 0.05f, 1f, 0.05f),
            (nameof(ArsenalClientConfig.ReducedFlash), 0, 0, 0),
            (nameof(ArsenalClientConfig.GoreLevel), 0, 2, 1),
            (nameof(ArsenalClientConfig.BloodOnGun), 0, 0, 0),
            (nameof(ArsenalClientConfig.MaxDecalsClient), 0, 1000, 50),
            (nameof(ArsenalClientConfig.DecalLifetimeClient), 5f, 180f, 5f),
            (nameof(ArsenalClientConfig.GoreLodDistance), 16f, 256f, 8f),
            (nameof(ArsenalClientConfig.ShowWoundsOnPlayers), 0, 0, 0),
            (nameof(ArsenalClientConfig.BulletHoles), 0, 0, 0),
        };

        public override string ToggleKeyCombinationCode => null;
        public override bool PrefersUngrabbedMouse => true;

        public GuiDialogClientConfig(ICoreClientAPI capi) : base(capi) { }

        public override void OnGuiOpened()
        {
            base.OnGuiOpened();
            Compose();
        }

        public void Refresh()
        {
            if (IsOpened()) Compose();
        }

        private static string L(string key) => Lang.Get(ArsenalIds.ModId + ":" + key);

        private void Compose()
        {
            const double colW = 400, rowH = 34;
            int perCol = (Rows.Length + 1) / 2;
            ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle);
            ElementBounds bg = ElementStdBounds.DialogBackground().WithFixedPadding(GuiStyle.ElementToDialogPadding);
            bg.BothSizing = ElementSizing.FitToChildren;
            var children = new System.Collections.Generic.List<ElementBounds>();
            GuiComposer c = capi.Gui.CreateCompo("modernarsenal-clientcfg", dlg)
                .AddShadedDialogBG(bg)
                .AddDialogTitleBar(L("cfg-title"), () => TryClose())
                .BeginChildElements(bg);

            CairoFont font = CairoFont.WhiteSmallText();
            for (int i = 0; i < Rows.Length; i++)
            {
                var r = Rows[i];
                FieldInfo f = ArsenalClientConfig.FindKey(r.key);
                double x = (i / perCol) * (colW + 20), y = 40 + (i % perCol) * rowH;
                string label = L(r.key);
                if (r.step == 0)
                {
                    ElementBounds lb = ElementBounds.Fixed(x + 40, y + 4, colW - 40, 24), sb = ElementBounds.Fixed(x, y, 30, 30);
                    children.Add(lb); children.Add(sb);
                    string key = r.key;
                    c.AddStaticText(label, font, lb)
                     .AddSwitch(on => { ArsenalClientConfig.Set(capi, key, on ? "true" : "false"); }, sb, "sw-" + key);
                }
                else
                {
                    ElementBounds lb = ElementBounds.Fixed(x, y + 4, colW * 0.5, 24), sb = ElementBounds.Fixed(x + colW * 0.5, y, colW * 0.5, 30);
                    children.Add(lb); children.Add(sb);
                    string key = r.key; float step = r.step;
                    c.AddStaticText(label, font, lb)
                     .AddSlider(v => { ArsenalClientConfig.Set(capi, key, (v * step).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)); return true; }, sb, "sl-" + key);
                }
            }
            ElementBounds note = ElementBounds.Fixed(0, 50 + perCol * rowH, colW * 2 + 20, 40);
            children.Add(note);
            c.AddStaticText(L("cfg-reset-hint"), CairoFont.WhiteDetailText(), note);
            bg.WithChildren(children.ToArray());
            SingleComposer = c.EndChildElements().Compose();

            for (int i = 0; i < Rows.Length; i++)
            {
                var r = Rows[i];
                FieldInfo f = ArsenalClientConfig.FindKey(r.key);
                object v = f.GetValue(ArsenalClientConfig.Current);
                if (r.step == 0) SingleComposer.GetSwitch("sw-" + r.key)?.SetValue((bool)v);
                else
                {
                    float cur = v is int iv ? iv : (float)v;
                    SingleComposer.GetSlider("sl-" + r.key)?.SetValues((int)Math.Round(cur / r.step), (int)Math.Round(r.min / r.step), (int)Math.Round(r.max / r.step), 1);
                }
            }
        }
    }
}
