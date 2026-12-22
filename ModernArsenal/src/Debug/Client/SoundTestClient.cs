using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug.Client
{
    /// <summary>What the sound test saves per test (ModConfig/modernarsenal-soundtest.json).</summary>
    public sealed class SoundTestRec
    {
        /// <summary>Overall quality 1..5, 0 = not rated.</summary>
        public int Rating;
        /// <summary>Loudness felt: -3 too quiet .. 0 right .. +3 too loud.</summary>
        public int Loudness;
        public string Notes = "";
        public bool Done;
        public string Updated = "";
    }

    /// <summary>The whole sound test file: per-test ratings and notes, per-sound gains, plus bookkeeping.</summary>
    public sealed class SoundTestFile
    {
        public string ModVersion = "";
        public string Saved = "";
        /// <summary>Apply the gains to the played sounds (panel switch).</summary>
        public bool ApplyTuned = true;
        public bool AutoSetup = true;
        public string CurrentTest = "";
        public int PreviewDistance = 1;
        /// <summary>Sound base key -> gain factor (1 = shipped volume); only the changed sounds are stored.</summary>
        public Dictionary<string, float> Gains = new Dictionary<string, float>();
        public Dictionary<string, SoundTestRec> Tests = new Dictionary<string, SoundTestRec>();

        /// <summary>
        /// v052-gunfire: which shipped levels the gains were tuned against. 0 = before v052-gunfire (a file without the field); 1 = after
        /// the gunfire bake (the sound test's 300 % baked into every fire, suppressed and distant file). Missing in old files, so the
        /// initializer must stay 0; SoundTestClient.Flush writes <see cref="CurrentBaseline"/>.
        /// </summary>
        public int GainBaseline;
        /// <summary>Gains of the baked sounds saved against an older baseline (kept for soundtest-report.js, never applied).</summary>
        public Dictionary<string, float> SupersededGains = new Dictionary<string, float>();

        public const int CurrentBaseline = 1;

        /// <summary>
        /// Moves gains saved against an older baseline whose sound was re-levelled since then out of <see cref="Gains"/> into
        /// <see cref="SupersededGains"/> (baseline 0 -> 1: every gunfire key, which would otherwise apply twice on top of the bake) and
        /// sets the current baseline. Returns how many gains were moved.
        /// </summary>
        public static int MigrateBaseline(SoundTestFile f)
        {
            if (f == null) return 0;
            f.Gains ??= new Dictionary<string, float>();
            f.SupersededGains ??= new Dictionary<string, float>();
            int moved = 0;
            if (f.GainBaseline < 1)
            {
                foreach (string k in new List<string>(f.Gains.Keys))
                {
                    if (!IsBakedInV052Gunfire(k)) continue;
                    f.SupersededGains[k] = f.Gains[k];
                    f.Gains.Remove(k);
                    moved++;
                }
            }
            f.GainBaseline = CurrentBaseline;
            return moved;
        }

        /// <summary>The base keys the v052-gunfire bake re-levelled: weapon/*-fire, weapon/suppressed-*, weapon/distant-*.</summary>
        public static bool IsBakedInV052Gunfire(string key) => !string.IsNullOrEmpty(key) && key.IndexOf(':') < 0 && SoundUtil.IsGunfire(key);
    }

    /// <summary>
    /// v052-soundtest (CLIENT): the sound-test session. Owns the saved data, the hotkeys, the panel and the HUD strip; talks to the
    /// server through the test menu's channel (equip / setup ops). Panel hotkey: K; HUD keys (act only while a session is active):
    /// [ and ] volume, \ next sound, ; and ' previous / next test. All rebindable (Settings > Controls).
    /// </summary>
    public sealed class SoundTestClient : IDisposable
    {
        public const string HkPanel = "modernarsenal-soundtest";
        public const string HkVolUp = "modernarsenal-soundtest-up", HkVolDown = "modernarsenal-soundtest-down";
        public const string HkNextSound = "modernarsenal-soundtest-sound", HkPrevTest = "modernarsenal-soundtest-prev", HkNextTest = "modernarsenal-soundtest-next";
        public const string FileName = "modernarsenal-soundtest.json";
        public static readonly int[] DistanceM = { 0, 10, 30, 100, 200 };   // v052-gunfire: + 200 m (the stretched gunfire curve reaches 400-640 m)
        public const float NudgeStep = 0.1f;

        private readonly ICoreClientAPI capi;
        private readonly TestMenuClient menu;
        private GuiDialogSoundTest panel;
        private HudSoundTest hud;
        private SoundTestFile data = new SoundTestFile();
        private long saveCallback;
        private bool disposed;
        /// <summary>review-2026-12: something to write (a change or a session); a player who never used the sound test gets no file.</summary>
        private bool dirty;
        private readonly ConcurrentDictionary<string, long> lastLog = new ConcurrentDictionary<string, long>();

        /// <summary>True while the sound test panel is open (the ammo HUD hides itself).</summary>
        public static volatile bool PanelShown;

        public bool Active { get; private set; }
        public int Current { get; private set; }
        public int SelectedSound { get; private set; }
        public bool InfiniteAmmo { get; private set; }
        /// <summary>Last feedback line from the server (equip / setup).</summary>
        public string Status { get; private set; } = "";
        public event Action Changed;

        public SoundTestFile Data => data;
        public SoundTest Test => SoundTestCatalog.Tests[Current];
        public ICoreClientAPI Api => capi;

        public SoundTestClient(ICoreClientAPI capi, TestMenuClient menu)
        {
            this.capi = capi;
            this.menu = menu;
            Load();

            capi.Input.RegisterHotKey(HkPanel, Lang.Get("modernarsenal:hotkey-soundtest"), GlKeys.K, HotkeyType.GUIOrOtherControls);
            capi.Input.RegisterHotKey(HkVolDown, Lang.Get("modernarsenal:hotkey-soundtest-down"), GlKeys.LBracket, HotkeyType.CharacterControls);
            capi.Input.RegisterHotKey(HkVolUp, Lang.Get("modernarsenal:hotkey-soundtest-up"), GlKeys.RBracket, HotkeyType.CharacterControls);
            capi.Input.RegisterHotKey(HkNextSound, Lang.Get("modernarsenal:hotkey-soundtest-sound"), GlKeys.BackSlash, HotkeyType.CharacterControls);
            capi.Input.RegisterHotKey(HkPrevTest, Lang.Get("modernarsenal:hotkey-soundtest-prev"), GlKeys.Semicolon, HotkeyType.CharacterControls);
            capi.Input.RegisterHotKey(HkNextTest, Lang.Get("modernarsenal:hotkey-soundtest-next"), GlKeys.Quote, HotkeyType.CharacterControls);
            capi.Input.SetHotKeyHandler(HkVolDown, _ => Active && Nudge(-1));
            capi.Input.SetHotKeyHandler(HkVolUp, _ => Active && Nudge(+1));
            capi.Input.SetHotKeyHandler(HkNextSound, _ => Active && CycleSound());
            capi.Input.SetHotKeyHandler(HkPrevTest, _ => Active && Step(-1));
            capi.Input.SetHotKeyHandler(HkNextTest, _ => Active && Step(+1));

            panel = new GuiDialogSoundTest(capi, this);
            capi.Gui.RegisterDialog(panel);
            hud = new HudSoundTest(capi, this);
            capi.Gui.RegisterDialog(hud);
            capi.Event.LeaveWorld += OnLeaveWorld;
        }

        // ---------------------------------------------------------------- data

        private void Load()
        {
            try { data = capi.LoadModConfig<SoundTestFile>(FileName) ?? new SoundTestFile(); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Sound test file unreadable ({0}), starting empty.", e.Message); data = new SoundTestFile(); }
            data.Gains ??= new Dictionary<string, float>();
            data.Tests ??= new Dictionary<string, SoundTestRec>();
            Current = Math.Max(0, SoundTestCatalog.IndexOf(data.CurrentTest));
            data.PreviewDistance = Math.Max(0, Math.Min(DistanceM.Length - 1, data.PreviewDistance));
            int moved = SoundTestFile.MigrateBaseline(data);   // v052-gunfire: gunfire gains from before the bake would apply twice
            if (moved > 0) { dirty = true; capi.Logger.Notification("[ModernArsenal] Sound test: {0} gunfire gain(s) saved before the v052-gunfire bake are superseded (kept in SupersededGains, not applied)", moved); }
            SoundTuning.Replace(data.Gains);
        }

        public SoundTestRec Rec(string id)
        {
            if (!data.Tests.TryGetValue(id, out SoundTestRec r)) data.Tests[id] = r = new SoundTestRec();
            r.Notes ??= "";
            return r;
        }

        public bool HasRec(string id) => data.Tests.TryGetValue(id, out SoundTestRec r) && (r.Done || r.Rating > 0 || r.Loudness != 0 || !string.IsNullOrEmpty(r.Notes));

        /// <summary>Autosave: writes the file shortly after the last change (sliders fire many changes in a row).</summary>
        public void SaveSoon()
        {
            dirty = true;
            if (disposed || saveCallback != 0) return;
            saveCallback = capi.Event.RegisterCallback(_ => { saveCallback = 0; Flush(); }, 350);
        }

        /// <summary>Writes the file now if anything changed since the last write.</summary>
        public void Flush()
        {
            if (saveCallback != 0) { capi.Event.UnregisterCallback(saveCallback); saveCallback = 0; }
            if (!dirty) return;
            dirty = false;
            try
            {
                data.ModVersion = capi.ModLoader.GetMod(ArsenalIds.ModId)?.Info?.Version ?? "";
                data.Saved = DateTime.Now.ToString("s", CultureInfo.InvariantCulture);
                data.Gains = SoundTuning.Snapshot();
                data.GainBaseline = SoundTestFile.CurrentBaseline;
                capi.StoreModConfig(data, FileName);
            }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] Sound test file not saved: {0}", e.Message); }
        }

        public void Touch(SoundTestRec r)
        {
            r.Updated = DateTime.Now.ToString("s", CultureInfo.InvariantCulture);
            SaveSoon();
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- session

        public bool Allowed()
        {
            IPlayer p = capi.World?.Player;
            return p != null && TestMenuGate.Check(p, Config.ArsenalConfig.Current) == null;
        }

        public void StartSession()
        {
            if (Active || !Allowed()) return;
            Active = true;
            dirty = true;
            SoundTuning.Replace(data.Gains);
            SoundTuning.Active = data.ApplyTuned;
            SoundTuning.Played = OnPlayed;
            SoundTuning.Layered = OnLayered;
            SoundUtil.GunfireTrace = OnGunfire;   // v052-gunfire
            capi.Logger.Notification("[ModernArsenal] Sound test: session started ({0} tests, {1} tuned sounds, apply={2})", SoundTestCatalog.Tests.Length, data.Gains.Count, data.ApplyTuned);
            menu.Send(TestOp.StateRequest);   // learns the infinite-ammo state
            RefreshHud();
        }

        public void EndSession()
        {
            if (!Active) return;
            Active = false;
            SoundTuning.Active = false;
            SoundTuning.Played = null;
            SoundTuning.Layered = null;
            SoundUtil.GunfireTrace = null;
            Flush();
            capi.Logger.Notification("[ModernArsenal] Sound test: session ended");
            RefreshHud();
        }

        public void SetApplyTuned(bool on)
        {
            data.ApplyTuned = on;
            SoundTuning.Active = Active && on;
            capi.Logger.Notification("[ModernArsenal] Sound test: apply tuned volumes = {0}", on);
            SaveSoon();
            Changed?.Invoke();
        }

        public void SetAutoSetup(bool on) { data.AutoSetup = on; SaveSoon(); }

        public void SetPreviewDistance(int idx) { data.PreviewDistance = Math.Max(0, Math.Min(DistanceM.Length - 1, idx)); SaveSoon(); Changed?.Invoke(); }

        public void SetInfiniteAmmo(bool on) => menu.Send(TestOp.SetToggle, null, TestToggle.InfiniteAmmo, on ? 1 : 0);

        /// <summary>Server reply routing: true when the sound test consumed the feedback line (it is shown in the panel / HUD instead of the chat).</summary>
        public bool OnReply(TestMenuReplyPacket p)
        {
            InfiniteAmmo = p.InfiniteAmmo;
            if (!Active) return false;
            if (!string.IsNullOrEmpty(p.Message)) Status = p.Message;
            Changed?.Invoke();
            panel?.OnStatus(this);
            return true;
        }

        private void OnPlayed(string key, float factor)
        {
            long now = Environment.TickCount64;
            if (lastLog.TryGetValue(key, out long prev) && now - prev < 250) return;
            lastLog[key] = now;
            capi.Logger.Notification("[ModernArsenal] Sound test: played {0} gain {1:0.00} ({2})", key, factor, SoundTuning.DbText(factor));
        }

        private void OnLayered(string key, string file, int voices, float perVoice)
        {
            capi.Logger.Notification("[ModernArsenal] Sound test: layered {0} file {1} x{2} at {3:0.00} each ({4})", key, file, voices, perVoice,
                SoundTuning.DbText(voices * perVoice));
        }

        /// <summary>v052-gunfire: every gunfire play during a session: the layer, the SoundParams the engine got and the OpenAL source values.</summary>
        private void OnGunfire(SoundUtil.GunfireTraceInfo i)
        {
            long now = Environment.TickCount64;
            string lk = "gunfire:" + i.Layer;
            if (lastLog.TryGetValue(lk, out long prev) && now - prev < 150) return;   // full auto: at most one line per layer every 150 ms
            lastLog[lk] = now;
            var ci = CultureInfo.InvariantCulture;
            double g = Audio.GunAcoustics.Gain(i.Curve, i.Distance);
            string gain = g > 0 ? (20 * Math.Log10(g)).ToString("0.0", ci) + " dB" : "silent";
            if (i.Skipped != null)
            {
                capi.Logger.Notification("[ModernArsenal] Sound test: gunfire {0} {1} at {2} m: not played ({3}; curve {4})", i.Layer, i.Path, i.Distance.ToString("0.0", ci), i.Skipped, i.Curve);
                return;
            }
            SoundParams p = i.Sound?.Params;
            string sp = p == null ? "no sound loaded" : string.Format(ci, "SoundParams Volume {0:0.000}, Range {1:0.0} (engine rolloff {2:0.000}), ReferenceDistance {3:0.00} m, Pitch {4:0.00}",
                p.Volume, p.Range, Audio.GunAcoustics.EngineRolloff(p.Range), p.ReferenceDistance, p.Pitch);
            capi.Logger.Notification("[ModernArsenal] Sound test: gunfire {0} {1} at {2} m: {3} voice(s), {4}, audible to {5} m; curve gain {6} (= old curve at {7} m){8}",
                i.Layer, p?.Location?.ToString() ?? i.Path, i.Distance.ToString("0.0", ci), i.Voices, sp, i.Curve.End.ToString("0", ci), gain,
                (i.Distance / Audio.GunAcoustics.DistanceStretch).ToString("0.0", ci), AlProbe.Describe(i.Sound));
        }

        private void OnLeaveWorld()
        {
            if (Active) EndSession();
            if (panel != null && panel.IsOpened()) panel.TryClose();
        }

        // ---------------------------------------------------------------- tests

        public void SelectTest(int index, bool auto)
        {
            int n = SoundTestCatalog.Tests.Length;
            Current = ((index % n) + n) % n;
            SelectedSound = 0;
            data.CurrentTest = Test.Id;
            capi.Logger.Notification("[ModernArsenal] Sound test: test {0}/{1} {2}", Current + 1, n, Test.Id);
            if (auto && Active)
            {
                Equip();
                if (data.AutoSetup) Setup();
            }
            SaveSoon();
            Changed?.Invoke();
        }

        public bool Step(int dir) { SelectTest(Current + dir, true); return true; }

        public void Equip() => menu.Send(TestOp.SoundTestEquip, Test.Id);

        public void Setup() => menu.Send(TestOp.SoundTestSetup, Test.Id);

        public void SelectSound(int i)
        {
            SelectedSound = Math.Max(0, Math.Min(Test.Sounds.Length - 1, i));
            Changed?.Invoke();
        }

        public bool CycleSound()
        {
            if (Test.Sounds.Length == 0) return true;
            SelectedSound = (SelectedSound + 1) % Test.Sounds.Length;
            Changed?.Invoke();
            return true;
        }

        public string SelectedKey => Test.Sounds.Length == 0 ? null : Test.Sounds[Math.Min(SelectedSound, Test.Sounds.Length - 1)];

        // ---------------------------------------------------------------- gains

        public float Gain(string key) => SoundTuning.Get(key);

        public void SetGain(string key, float gain)
        {
            gain = (float)Math.Round(Math.Max(SoundTuning.MinGain, Math.Min(SoundTuning.MaxGain, gain)) * 100f) / 100f;
            if (Math.Abs(SoundTuning.Get(key) - gain) < 0.0004f) return;
            SoundTuning.Set(key, gain);
            data.Gains = SoundTuning.Snapshot();
            capi.Logger.Notification("[ModernArsenal] Sound test: gain {0} = {1:0} % ({2})", key, gain * 100f, SoundTuning.DbText(gain));
            SaveSoon();
            Changed?.Invoke();
        }

        public bool Nudge(int dir)
        {
            string key = SelectedKey;
            if (key == null) return true;
            SetGain(key, (float)Math.Round(Gain(key) / NudgeStep + dir) * NudgeStep);
            return true;
        }

        public void ResetTestGains()
        {
            foreach (string k in Test.Sounds) SoundTuning.Set(k, 1f);
            data.Gains = SoundTuning.Snapshot();
            capi.Logger.Notification("[ModernArsenal] Sound test: gains of {0} reset", Test.Id);
            SaveSoon();
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- preview

        private Vec3d AheadOfPlayer(int distIdx)
        {
            EntityPlayer e = capi.World.Player.Entity;
            double d = DistanceM[Math.Max(0, Math.Min(DistanceM.Length - 1, distIdx))];
            double yaw = e.Pos.Yaw;
            return new Vec3d(e.Pos.X + Math.Sin(yaw) * d, e.Pos.InternalY + e.LocalEyePos.Y, e.Pos.Z + Math.Cos(yaw) * d);
        }

        /// <summary>Plays one of the mod's sounds (base key) at the chosen distance ahead of the player, with its audible range.</summary>
        public void Preview(string key)
        {
            if (capi.World?.Player?.Entity == null || key == null) return;
            string full = key.IndexOf(':') >= 0 ? key.Substring(0, key.IndexOf(':')) + ":sounds/" + key.Substring(key.IndexOf(':') + 1) : "modernarsenal:sounds/" + key;
            if (SoundTestCatalog.IsRelative(key)) { SoundUtil.PlayUi(capi, full, 1f); return; }
            Vec3d at = AheadOfPlayer(data.PreviewDistance);
            if (SoundUtil.IsGunfire(full) && PreviewGunfire(key, full, at)) return;   // v052-gunfire: exactly the in-game path
            float range = SoundTestCatalog.RangeOf(key);
            if (key.StartsWith("game:", StringComparison.Ordinal)) full = ResolveVanilla(full.Substring(5)) ?? full;
            capi.Logger.Notification("[ModernArsenal] Sound test: preview {0} at {1} m, range {2:0}, gain {3:0.00} -> {4}", key, DistanceM[data.PreviewDistance], range, SoundTuning.Active ? SoundTuning.Get(key) : 1f,
                SoundUtil.Resolve(capi, full, false)?.ToString() ?? "-");
            SoundUtil.PlayAt(capi.World, full, at.X, at.Y, at.Z, null, range, 1f, true);
        }

        /// <summary>
        /// v052-gunfire: a gunfire preview takes the in-game path of another player's shot at that distance: the gun's own sound range and
        /// class, the server's packet rules (FirearmServer.ShotPacket) and the client's layer choice and curves (HearingClient.PlayShot),
        /// including the speed-of-sound delay of the distant layer. Suppressed files play as the M9 / M4A1 with a suppressor; a distant
        /// file plays as the distant layer of the M1911 / M4A1 / Barrett at any distance (in game it starts at the hand-over).
        /// </summary>
        private bool PreviewGunfire(string key, string full, Vec3d at)
        {
            string name = key.Substring(key.LastIndexOf('/') + 1);
            bool distant = name.StartsWith("distant-", StringComparison.Ordinal), suppressed = name.StartsWith("suppressed-", StringComparison.Ordinal);
            string gunId = distant ? (name.StartsWith("distant-pistol", StringComparison.Ordinal) ? "m1911" : name.StartsWith("distant-heavy", StringComparison.Ordinal) ? "barrett" : "m4a1")
                : suppressed ? (name.StartsWith("suppressed-pistol", StringComparison.Ordinal) ? "m9" : "m4a1") : GunIdByFire(key);
            FirearmProps props = gunId == null ? null : GunProps(gunId);
            if (props == null || props.Sounds?.Fire == null) return false;
            float range = suppressed ? FirearmProps.SuppressedSoundRange : props.SoundRange;
            string closePath = distant ? props.Sounds.Fire : full;
            Firearms.Net.GunSoundPacket pkt = Firearms.Server.FirearmServer.ShotPacket(closePath, at, props, suppressed, range, Config.ArsenalConfig.Current, true);
            if (distant) pkt.DistantPath = full;
            pkt.Ring = 0f;
            double d = Audio.HearingClient.ListenerDistance(capi, at.X, at.Y, at.Z);
            capi.Logger.Notification("[ModernArsenal] Sound test: preview {0} at {1} m as gun-{2} (sound range {3:0}, near {4:0}, distant {5} range {6:0}), gain {7:0.00}", key, DistanceM[data.PreviewDistance],
                gunId, range, pkt.NearRange, pkt.DistantPath ?? "-", pkt.DistantRange, SoundTuning.Active ? SoundTuning.Get(key) : 1f);
            Audio.ShotAudibility a = Audio.HearingClient.PlayShot(capi, pkt, d, distant).Layer;
            capi.Logger.Notification("[ModernArsenal] Sound test: preview {0} at {1:0.0} m -> layer {2}", key, d, a);
            return true;
        }

        private readonly Dictionary<string, string> gunByFire = new Dictionary<string, string>();

        private FirearmProps GunProps(string id)
        {
            Item it = capi.World.GetItem(new AssetLocation(ArsenalIds.ModId, "gun-" + id));
            return it == null ? null : FirearmProps.FromCollectible(it);
        }

        /// <summary>The gun whose fire sound has this base key ("weapon/m4a1-fire" -> "m4a1"; "weapon/m79-fire" -> "m79", also the M203's).</summary>
        private string GunIdByFire(string key)
        {
            if (gunByFire.Count == 0)
                foreach (Item it in capi.World.Items)
                {
                    if (it?.Code == null || it.Code.Domain != ArsenalIds.ModId || !it.Code.Path.StartsWith("gun-", StringComparison.Ordinal)) continue;
                    FirearmProps p = FirearmProps.FromCollectible(it);
                    string k = p?.Sounds?.Fire == null ? null : SoundTuning.Key(p.Sounds.Fire);
                    if (k != null && !gunByFire.ContainsKey(k)) gunByFire[k] = it.Code.Path.Substring(4);
                }
            return gunByFire.TryGetValue(key, out string r) ? r : null;
        }

        /// <summary>Plays a vanilla comparison sound (no gain applied) at the chosen distance.</summary>
        public void PreviewVanilla(int index)
        {
            if (capi.World?.Player?.Entity == null || index < 0 || index >= SoundTestCatalog.Vanilla.Length) return;
            var v = SoundTestCatalog.Vanilla[index];
            string path = ResolveVanilla(v.path);
            if (path == null) { capi.Logger.Warning("[ModernArsenal] Sound test: vanilla sound {0} not found", v.path); return; }
            Vec3d at = AheadOfPlayer(data.PreviewDistance);
            capi.Logger.Notification("[ModernArsenal] Sound test: vanilla {0} at {1} m, range {2:0}", path, DistanceM[data.PreviewDistance], v.range);
            AssetLocation loc = SoundUtil.Resolve(capi, path, false);
            if (loc != null) capi.World.PlaySoundAt(loc, at.X, at.Y, at.Z, null, true, v.range, 1f);
        }

        /// <summary>A vanilla sound path (with or without a domain) -> the "game:" or "survival:" location that has the file.</summary>
        private string ResolveVanilla(string path)
        {
            int colon = path.IndexOf(':');
            if (colon >= 0) path = path.Substring(colon + 1);
            foreach (string domain in new[] { "game", "survival" })
            {
                string full = domain + ":" + path;
                if (SoundUtil.Resolve(capi, full, false) != null) return full;
            }
            return null;
        }

        // ---------------------------------------------------------------- UI plumbing

        public void OpenPanel() { if (panel != null && !panel.IsOpened()) panel.TryOpen(); }
        public void ClosePanel() { if (panel != null && panel.IsOpened()) panel.TryClose(); }
        public bool PanelOpen => panel != null && panel.IsOpened();
        public GuiDialogSoundTest Panel => panel;

        public void RefreshHud() => hud?.Update();

        /// <summary>"[" style text of the key bound to a hotkey code.</summary>
        public string KeyText(string code)
        {
            KeyCombination m = capi.Input.GetHotKeyByCode(code)?.CurrentMapping;
            return m == null || m.KeyCode <= 0 ? "-" : m.ToString();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            capi.Event.LeaveWorld -= OnLeaveWorld;
            if (Active) { Active = false; SoundTuning.Active = false; SoundTuning.Played = null; SoundTuning.Layered = null; SoundUtil.GunfireTrace = null; }
            Flush();
            if (panel != null) { if (panel.IsOpened()) panel.TryClose(); panel.Dispose(); panel = null; }
            if (hud != null) { hud.TryClose(); hud.Dispose(); hud = null; }
        }
    }

    /// <summary>The small strip shown while a sound-test session runs and the panel is closed: current test, selected sound and its gain, the keys.</summary>
    public sealed class HudSoundTest : HudElement
    {
        private readonly SoundTestClient st;
        private string l1 = "", l2 = "";

        public override string ToggleKeyCombinationCode => null;
        public override bool ShouldReceiveKeyboardEvents() => false;
        public override bool ShouldReceiveMouseEvents() => false;
        public override double DrawOrder => 0.2;

        public HudSoundTest(ICoreClientAPI capi, SoundTestClient st) : base(capi)
        {
            this.st = st;
            st.Changed += Update;
        }

        private bool shown;
        private long tickId;

        /// <summary>review-2026-12: the 250 ms poll (it catches the panel opening or closing) runs only while a session is active.</summary>
        private void Poll(bool on)
        {
            if (on && tickId == 0) tickId = capi.Event.RegisterGameTickListener(_ => Tick(), 250);
            else if (!on && tickId != 0) { capi.Event.UnregisterGameTickListener(tickId); tickId = 0; }
        }

        private void Tick()
        {
            bool want = st.Active && !st.PanelOpen;
            if (want != shown) Update();
        }

        public void Update()
        {
            Poll(st.Active);
            bool want = st.Active && !st.PanelOpen;
            if (!want)
            {
                shown = false;
                if (IsOpened()) TryClose();
                return;
            }
            SoundTest t = st.Test;
            string title = Lang.Get("modernarsenal:" + t.TitleKey);
            l1 = Lang.Get("modernarsenal:soundtest-hud-1", st.Current + 1, SoundTestCatalog.Tests.Length, title);
            string key = st.SelectedKey;
            float g = key == null ? 1f : st.Gain(key);
            string status = string.IsNullOrEmpty(st.Status) ? "" : "   |   " + st.Status;
            l2 = Lang.Get("modernarsenal:soundtest-hud-2", key ?? "-", ((int)Math.Round(g * 100f)).ToString(CultureInfo.InvariantCulture), SoundTuning.DbText(g))
                + (SoundTuning.Voices(g) > 1 ? " " + Lang.Get("modernarsenal:soundtest-layered-x", SoundTuning.Voices(g)) : "")
                + "   |   " + Lang.Get("modernarsenal:soundtest-hud-keys", st.KeyText(SoundTestClient.HkVolDown), st.KeyText(SoundTestClient.HkVolUp), st.KeyText(SoundTestClient.HkNextSound),
                    st.KeyText(SoundTestClient.HkPrevTest), st.KeyText(SoundTestClient.HkNextTest), st.KeyText(SoundTestClient.HkPanel)) + status;
            Compose();
            shown = true;
            if (!IsOpened()) TryOpen();
        }

        private void Compose()
        {
            ElementBounds dlg = ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterTop).WithFixedAlignmentOffset(0, 6);
            // fits the window: narrower windows (or a large GUI scale) shrink the strip and its fonts
            double w = Math.Min(1000, capi.Render.FrameWidth / Math.Max(0.5, RuntimeEnv.GUIScale) * 0.96), fs = Math.Min(1.0, w / 1000.0);
            ElementBounds bg = ElementBounds.Fixed(0, 0, w, 44 * fs + 4);
            ElementBounds a = ElementBounds.Fixed(8, 3, w - 16, 18 * fs), b = ElementBounds.Fixed(8, 3 + 20 * fs, w - 16, 18 * fs);
            bg.WithChildren(a, b);
            CairoFont f1 = CairoFont.WhiteSmallText().WithFontSize((float)(15 * fs)).WithWeight(Cairo.FontWeight.Bold).WithOrientation(EnumTextOrientation.Center);
            CairoFont f2 = CairoFont.WhiteSmallText().WithFontSize((float)(13 * fs)).WithColor(new double[] { 0.95, 0.85, 0.55, 1 }).WithOrientation(EnumTextOrientation.Center);
            SingleComposer?.Dispose();
            SingleComposer = capi.Gui.CreateCompo("masoundtest-hud", dlg)
                .AddGameOverlay(bg, new double[] { 0, 0, 0, 0.55 })
                .BeginChildElements(bg)
                .AddStaticText(l1, f1, a)
                .AddStaticText(l2, f2, b)
                .EndChildElements()
                .Compose();
        }

        public override bool TryClose() { bool r = base.TryClose(); return r; }

        public override void Dispose()
        {
            st.Changed -= Update;
            Poll(false);
            base.Dispose();
        }
    }
}
