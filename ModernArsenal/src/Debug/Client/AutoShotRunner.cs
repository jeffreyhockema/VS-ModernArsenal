using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.Client.NoObf;
using ModernArsenal.Firearms;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Firearms.Client.ViewModel;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug.Client
{
    /// <summary>
    /// DEV ONLY (MA_AUTOSHOT): runs a shot list inside the real client and writes PNG screenshots, then quits the game.
    ///
    /// Shot list (JSON):
    /// <code>
    /// { "out": "C:/.../shots", "width": 1600, "height": 900, "startDelay": 10, "timeoutMinutes": 40,
    ///   "defaults": { "scene": "day", "yaw": 180, "pitch": 0, "settle": 0.7, "hud": true },
    ///   "shots": [ { "name": "m4a1_hip", "gun": "m4a1", "att": ["reddot"], "ammo": 30, "scene": "day", "time": "lunch",
    ///                "cam": "fp|tp|tpfront|tpside", "tpDist": 2.6, "tpYaw": -140 (third-person camera angle around the player: 0 behind, -90 side, 180 front), "yaw": 180, "pitch": 0,
    ///                "ads": false, "sprint": false, "crouch": false, "bob": [phaseRad, amp], "kick": 1.0, "motion": false,
    ///                "clip": "reloadEmpty", "clipSeconds": 2.4, "clipT": [0.1, 0.3], "fire": 3, "seq": { "frames": 10, "everyMs": 40 },
    ///                "hotbar": ["m1911", ...], "drop": true, "settle": 0.7 } ] }
    /// </code>
    /// Times: yaw/pitch in degrees (yaw 180 = looking north (-Z), pitch &gt; 0 = looking down). "clip" is a role (reloadEmpty,
    /// reloadTactical, unjam, cycle, shellInsert, pumpRack, firemode, inspect) or a clip name; "clipT" captures one frame per value
    /// with the clip frozen at that normalized time (deterministic); "seq" captures real-time frames (the clip or ADS runs live).
    /// "fire": N captures N consecutive frames starting with the frame the shot is fired (muzzle flash).
    /// Every action is logged to &lt;out&gt;/autoshot.log. A watchdog quits the game after timeoutMinutes.
    /// </summary>
    public partial class AutoShotRunner : IRenderer
    {
        private sealed class Capture { public string Name; }
        private sealed class WaitCmd { public int Target; public double Timeout; }

        private readonly ICoreClientAPI capi;
        private readonly string listPath;
        private JObject list;
        private string outDir;
        private StreamWriter log;
        private IEnumerator<object> script;
        private double now, waitUntil, startAt = -1, deadline = double.MaxValue;
        private float lastDt;
        private Capture pendingCapture;
        private WaitCmd pendingCmd;
        private bool finished, quitting;
        private int captured, pendingSaves;
        private readonly DoneStage doneStage;

        // current camera
        private float camYaw = (float)Math.PI, camPitch = (float)Math.PI;
        private bool holdCam;

        public double RenderOrder => 0.001;
        public int RenderRange => 0;

        public AutoShotRunner(ICoreClientAPI capi, string listPath)
        {
            this.capi = capi;
            this.listPath = listPath;
            try
            {
                list = JObject.Parse(File.ReadAllText(listPath));
                outDir = (string)list["out"] ?? Path.Combine(Path.GetDirectoryName(listPath), "shots");
                Directory.CreateDirectory(outDir);
                log = new StreamWriter(Path.Combine(outDir, "autoshot.log"), false) { AutoFlush = true };
                Log("shot list " + listPath + ", " + ((list["shots"] as JArray)?.Count ?? 0) + " shots");
            }
            catch (Exception e)
            {
                capi.Logger.Warning("[ModernArsenal] AutoShot: cannot read the shot list {0}: {1}", listPath, e.Message);
                finished = true;
                return;
            }
            capi.Event.RegisterRenderer(this, EnumRenderStage.Before, "modernarsenal-autoshot");
            doneStage = new DoneStage(this);
            capi.Event.RegisterRenderer(doneStage, EnumRenderStage.Done, "modernarsenal-autoshot-capture");
        }

        private void Log(string s)
        {
            try { log?.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + s); } catch (Exception) { }
            capi.Logger.Notification("[ModernArsenal] AutoShot: {0}", s);
        }

        private ClientMain Game => capi.World as ClientMain;

        // ================================================================== frame driver

        public void OnRenderFrame(float dt, EnumRenderStage stage)
        {
            if (finished) return;
            now += dt;
            lastDt = dt;
            try { Drive(); }
            catch (Exception e)
            {
                Log("ERROR " + e);
                Finish("exception");
            }
        }

        private void Drive()
        {
            if (now > deadline) { Log("watchdog timeout"); Finish("timeout"); return; }
            var plr = capi.World?.Player;
            if (plr?.Entity == null || Game == null || !Game.BlocksReceivedAndLoaded) return;
            if (list["mp"] is JObject mpHop && mpHop["hop"] != null && capi.IsSinglePlayer) { MpHopOnce((string)mpHop["hop"]); return; }   // v06-reliability: join the test server (AutoShotRunner.Mp.cs)
            if (startAt < 0)
            {
                startAt = now + J(list, "startDelay", 10f);
                deadline = now + J(list, "timeoutMinutes", 40f) * 60.0;
                VmDebug.Enabled = true;
                VmDebug.ForceInWorld = true;
                VmDebug.FreezeMotion = true;
                VmDebug.DrawWithHiddenGui = true;
                int w = (int)J(list, "width", 1600f), h = (int)J(list, "height", 900f);
                try { Game.Platform.SetWindowSize(w, h); } catch (Exception e) { Log("SetWindowSize failed: " + e.Message); }
                try { if (plr.InventoryManager.ActiveHotbarSlotNumber != 0) plr.InventoryManager.ActiveHotbarSlotNumber = 0; } catch (Exception e) { Log("slot select failed: " + e.Message); }
                Log("in world; starting in " + J(list, "startDelay", 10f) + " s");
                script = (list["mp"] is JObject mpCfg && (string)mpCfg["scenario"] != "shots" ? MpScript(mpCfg) : Script()).GetEnumerator();   // v06-reliability: "mp" = the multiplayer session script (AutoShotRunner.Mp.cs); v053-worldopts: scenario "shots" = the normal shot list on the server joined by "hop"
            }
            if (holdCam) ApplyCamera();
            HoldMoveKeys();
            // The window may be in the background: never let the singleplayer game sit paused or behind the escape menu.
            if (capi.IsGamePaused) capi.PauseGame(false);
            foreach (GuiDialog d in capi.Gui.OpenedGuis)
                if (d.GetType().Name == "GuiDialogEscapeMenu") { d.TryClose(); break; }
            // A fresh world opens the character creation dialog: confirm the default skin (its private OnConfirm).
            foreach (GuiDialog d in capi.Gui.OpenedGuis)
                if (d.GetType().Name == "GuiDialogCreateCharacter")
                {
                    var m = d.GetType().GetMethod("OnConfirm", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (m != null) { m.Invoke(d, null); Log("confirmed the character creation dialog"); }
                    else d.TryClose();
                    break;
                }
            if (now < startAt) return;
            if (list["menu"] is JObject menuCfg) { MenuHopOnce(menuCfg); return; }   // v0.600 fix2: the Create World screen (AutoShotRunner.Menu.cs)
            if (pendingCapture != null) return;
            if (pendingCmd != null)
            {
                if (AutoShotServer.Done < pendingCmd.Target && now < pendingCmd.Timeout) return;
                if (AutoShotServer.Done < pendingCmd.Target) Log("command timeout");
                else Log("  < " + AutoShotServer.LastResult);
                pendingCmd = null;
            }
            if (now < waitUntil) return;

            if (!script.MoveNext()) { Finish("done"); return; }
            switch (script.Current)
            {
                case double d: waitUntil = now + d; break;
                case float f: waitUntil = now + f; break;
                case Capture c: pendingCapture = c; break;
                case WaitCmd wc: pendingCmd = wc; break;
                default: break; // null = next frame
            }
        }

        private void Finish(string why)
        {
            if (finished) return;
            finished = true;
            VmDebug.ResetAll();
            VmDebug.Enabled = false;
            Log("finished (" + why + "), " + captured + " captures; quitting");
            // Give the background PNG writers a moment, then close the window like the window's close button (soft exit).
            capi.Event.RegisterCallback(_ => Quit(), 1500);
        }

        private void Quit()
        {
            if (quitting) return;
            quitting = true;
            int waitMs = 0;
            while (pendingSaves > 0 && waitMs < 8000) { System.Threading.Thread.Sleep(50); waitMs += 50; }
            try { File.WriteAllText(Path.Combine(outDir, "DONE"), captured.ToString()); } catch (Exception) { }
            try { log?.Flush(); } catch (Exception) { }
            ExitGameSoon("AutoShot finished");
        }

        /// <summary>
        /// Closes the window like its close button (soft exit, the world is saved), from the ScreenManager's own task queue. Never call
        /// WindowExit from a game callback or renderer: those run inside GuiScreenRunningGame.RenderToPrimary (in ClientMain.MainGameLoop),
        /// the close handler (OnWindowClosed, ExitOrRedirect) sets its runningGame to null at once, and the rest of RenderToPrimary then
        /// reads runningGame.doReconnect: the NullReferenceException at GuiScreenRunningGame.cs line 175 that every run used to end with.
        /// ScreenManager.OnNewFrame runs its queue before it renders, so the close happens between two frames, as the real button does.
        /// </summary>
        private static void ExitGameSoon(string reason)
        {
            Vintagestory.Client.ScreenManager.EnqueueMainThreadTask(() =>
            {
                try { Vintagestory.Client.ScreenManager.Platform.WindowExit(reason, EnumExitMode.SoftExit); }
                catch (Exception e) { Vintagestory.Client.ScreenManager.Platform?.Logger?.Warning("[ModernArsenal] AutoShot: exit failed: {0}", e.Message); }
            });
        }

        // ================================================================== capture (Done stage = after the final composition)

        private sealed class DoneStage : IRenderer
        {
            private readonly AutoShotRunner r;
            public DoneStage(AutoShotRunner r) { this.r = r; }
            public double RenderOrder => 1.9;
            public int RenderRange => 0;
            public void OnRenderFrame(float dt, EnumRenderStage stage) => r.OnDone();
            public void Dispose() { }
        }

        private void OnDone()
        {
            Capture c = pendingCapture;
            if (c == null) return;
            pendingCapture = null;
            try
            {
                ClientPlatformAbstract plat = Game.Platform;
                plat.LoadFrameBuffer(EnumFrameBuffer.Default);
                Size2i size = plat.WindowSize;
                BitmapRef bmp = plat.GrabScreenshot(size.Width, size.Height, false, true, false);
                plat.UnloadFrameBuffer(EnumFrameBuffer.Default);
                string file = Path.Combine(outDir, c.Name + ".png");
                System.Threading.Interlocked.Increment(ref pendingSaves);
                Task.Run(() =>
                {
                    try { bmp.Save(file); }
                    catch (Exception e) { Log("save failed " + file + ": " + e.Message); }
                    finally { bmp.Dispose(); System.Threading.Interlocked.Decrement(ref pendingSaves); }
                });
                captured++;
                Log("  captured " + c.Name + StateLine());
            }
            catch (Exception e) { Log("capture failed " + c.Name + ": " + e.Message); }
        }

        private string StateLine()
        {
            FirearmClient fc = FirearmClient.Instance;
            if (fc == null) return "";
            return string.Format(CultureInfo.InvariantCulture, " (ads {0:0.00}, clip {1}, vm {2}, fov {3:0.#}, ammo {4})", fc.Ads.T, fc.VmAnim.ClipRole ?? "-",
                fc.ViewModelActive, fc.VmAnim.Fov, fc.HoldingGun ? fc.PredictedAmmo(capi.ElapsedMilliseconds) : -1) + " hideFpHands=" + capi.Settings.Bool["hideFpHands"] + " cam=" + capi.World.Player.CameraMode;
        }

        // ================================================================== script

        private string curScene, curGunKey, curTime;

        private IEnumerable<object> Script()
        {
            foreach (object o in Cmd("/weather acp off")) yield return o;
            foreach (object o in Cmd("/weather setprecip 0")) yield return o;
            foreach (object o in Cmd("/weather setir clearsky")) yield return o;
            JObject defs = list["defaults"] as JObject ?? new JObject();
            var shots = list["shots"] as JArray ?? new JArray();
            int idx = 0;
            foreach (JToken tok in shots)
            {
                idx++;
                if (tok is not JObject raw) continue;
                var s = (JObject)defs.DeepClone();
                s.Merge(raw);
                string name = S(s, "name", "shot" + idx);
                Log("shot " + idx + "/" + shots.Count + ": " + name);
                foreach (object o in RunShot(s, name)) yield return o;
                ResetShotState();
            }
        }

        // ---- third-person pose shots: "walk": true holds the walk-forward key (real movement: legs, server controls),
        //      "walkSprint": true also the sprint key; "tpPose": hold|aim|sprint|reload forces the local pose state.
        //      v052-gaps: "tpSneak": true holds the sneak key (third-person crouch, with or without "walk").
        private int walkKey = -1, sprintKey = -1, sneakKey = -1;   // v052-heavy: "sneak": true holds the sneak key (real crouch, the server sees it)

        private void HoldMoveKeys()
        {
            try
            {
                bool[] ks = capi.Input.KeyboardKeyState;
                if (walkKey >= 0 && walkKey < ks.Length) ks[walkKey] = true;
                if (sprintKey >= 0 && sprintKey < ks.Length) ks[sprintKey] = true;
                if (sneakKey >= 0 && sneakKey < ks.Length) ks[sneakKey] = true;
            }
            catch (Exception) { walkKey = sprintKey = sneakKey = -1; }
        }

        private void ReleaseMoveKeys()
        {
            try
            {
                bool[] ks = capi.Input.KeyboardKeyState;
                if (walkKey >= 0 && walkKey < ks.Length) ks[walkKey] = false;
                if (sprintKey >= 0 && sprintKey < ks.Length) ks[sprintKey] = false;
                if (sneakKey >= 0 && sneakKey < ks.Length) ks[sneakKey] = false;
            }
            catch (Exception) { }
            walkKey = sprintKey = sneakKey = -1;
        }

        private void SetupTpPoseShot(JObject s)
        {
            ReleaseMoveKeys();
            FirearmClient.DebugTpState = S(s, "tpPose", null);
            if (B(s, "sneak", false) || B(s, "tpSneak", false))   // v052-heavy "sneak", v052-gaps "tpSneak": the same real crouch
            {
                try { sneakKey = capi.Input.HotKeys["sneak"].CurrentMapping.KeyCode; }
                catch (Exception e) { Log("  sneak key unavailable: " + e.Message); }
            }
            if (B(s, "standSprint", false))   // v052-fixes: the sprint key held while standing still (bipod must not flicker)
            {
                try { sprintKey = capi.Input.HotKeys["sprint"].CurrentMapping.KeyCode; }
                catch (Exception e) { Log("  sprint key unavailable: " + e.Message); }
            }
            if (!B(s, "walk", false)) return;
            try
            {
                walkKey = capi.Input.HotKeys["walkforward"].CurrentMapping.KeyCode;
                if (B(s, "walkSprint", false)) sprintKey = capi.Input.HotKeys["sprint"].CurrentMapping.KeyCode;
            }
            catch (Exception e) { Log("  walk keys unavailable: " + e.Message); }
        }

        /// <summary>Opens the vanilla handbook at a page through its "handbook://" link protocol (the same path as a clicked link).</summary>
        private void OpenHandbook(string page)
        {
            try
            {
                if (capi.LinkProtocols != null && capi.LinkProtocols.TryGetValue("handbook", out var open))
                    open(new LinkTextComponent(capi, "", CairoFont.WhiteSmallText(), null) { Href = "handbook://" + page });
                else Log("  no handbook link protocol");
            }
            catch (Exception e) { Log("  handbook: " + e.Message); }
        }

        private void OpenTestMenu(int tab)
        {
            try
            {
                foreach (GuiDialog d in new List<GuiDialog>(capi.Gui.LoadedGuis))
                    if (d is GuiDialogTestMenu m) { if (!m.IsOpened()) m.TryOpen(); m.ShowTab(tab); }
            }
            catch (Exception e) { Log("  test menu: " + e.Message); }
        }

        private void CloseTestMenu()
        {
            try { foreach (GuiDialog d in new List<GuiDialog>(capi.Gui.OpenedGuis)) if (d is GuiDialogTestMenu) d.TryClose(); }
            catch (Exception) { }
        }

        private bool uiOpened;
        private int savedFov = -1;

        private void OpenUi(string what)
        {
            try
            {
                if (what == "inventory")
                {
                    foreach (GuiDialog d in new List<GuiDialog>(capi.Gui.LoadedGuis))
                        if (d.ToggleKeyCombinationCode == "inventorydialog") { Log("  inventory TryOpen=" + d.TryOpen()); return; }
                    Log("  no inventory dialog");
                    return;
                }
                if (what.StartsWith("config")) { int.TryParse(what.Length > 7 ? what.Substring(7) : "4", out int tab); Config.ClientConfigUi.OpenOnTab(tab); return; }   // the .maconfig dialog: "config:4" = tab index (3 hud, 4 gore)
                if (what.StartsWith("soundtest")) { OpenSoundTest(what); return; }   // v052-soundtest: "soundtest:N" panel on test N, "soundtest-hud:N" session + HUD strip, "soundtest-act:<cmd>"
                if (what.StartsWith("bench-saw")) { OpenUi("bench"); ClickSaw(what.EndsWith(":2") ? 2 : 1); return; }   // v0.700: "bench-saw:1" (one click: asks again) | "bench-saw:2" (cuts the gun)
                if (what == "bench")
                {
                    BlockPos p0 = capi.World.Player.Entity.Pos.AsBlockPos;
                    for (int dx = -5; dx <= 5; dx++) for (int dz = -5; dz <= 5; dz++) for (int dy = -2; dy <= 2; dy++)
                    {
                        BlockPos p = p0.AddCopy(dx, dy, dz);
                        Block b = capi.World.BlockAccessor.GetBlock(p);
                        if (b?.Code == null || !b.Code.Path.StartsWith("gunsmithbench", StringComparison.Ordinal)) continue;
                        var sel = new BlockSelection { Position = p, Face = BlockFacing.UP, HitPosition = new Vec3d(0.5, 1, 0.5) };
                        Log("  bench at " + p + " interact=" + b.OnBlockInteractStart(capi.World, capi.World.Player, sel));
                        return;
                    }
                    Log("  no bench found");
                    return;
                }
                Log("  unknown ui " + what);
            }
            catch (Exception e) { Log("  ui " + what + ": " + e.Message); }
        }

        /// <summary>v0.700: presses the bench dialog's "Saw off barrels" button (the dialog opens a moment after the interaction).</summary>
        private void ClickSaw(int clicks)
        {
            capi.Event.RegisterCallback(_ =>
            {
                foreach (GuiDialog d in new List<GuiDialog>(capi.Gui.OpenedGuis))
                {
                    if (!(d is Gunsmith.GuiDialogGunsmith)) continue;
                    var m = d.GetType().GetMethod("OnSawOffClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    Log("  saw click -> " + (m?.Invoke(d, null) ?? "no method"));
                    if (clicks > 1) ClickSaw(clicks - 1);
                    return;
                }
                Log("  saw click: no bench dialog");
            }, 600);
        }

        /// <summary>v052-soundtest harness: "soundtest:7" (panel on test 7), "soundtest-hud:7" (equip test 7, panel closed, HUD strip), "soundtest-act:preview|nudge+|nudge-|sound|next|prev|vanilla|end|equip".</summary>
        private void OpenSoundTest(string what)
        {
            GuiDialogSoundTest panel = null;
            foreach (GuiDialog d in new List<GuiDialog>(capi.Gui.LoadedGuis)) if (d is GuiDialogSoundTest p) panel = p;
            SoundTestClient st = panel?.Client;
            if (st == null) { Log("  soundtest: no panel"); return; }
            string cmd = what.Contains(":") ? what.Substring(what.IndexOf(':') + 1) : "";
            string mode = what.Contains(":") ? what.Substring(0, what.IndexOf(':')) : what;
            if (mode == "soundtest-act")
            {
                switch (cmd)
                {
                    case "preview": st.Preview(st.SelectedKey); break;
                    case "nudge+": st.Nudge(+1); break;
                    case "nudge-": st.Nudge(-1); break;
                    case "sound": st.CycleSound(); break;
                    case "next": st.Step(+1); break;
                    case "prev": st.Step(-1); break;
                    case "vanilla": st.PreviewVanilla(0); break;
                    case "equip": st.Equip(); break;
                    case "end": st.EndSession(); break;
                    default:
                        // v052-loudset: "gain=250" sets the selected sound to 250 %; v052-gunfire: "dist=2" selects preview distance 2 (0, 10, 30, 100, 200 m), "play=weapon/m4a1-fire" previews that sound
                        if (cmd.StartsWith("gain=") && float.TryParse(cmd.Substring(5), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float pct) && st.SelectedKey != null) st.SetGain(st.SelectedKey, pct / 100f);
                        else if (cmd.StartsWith("dist=") && int.TryParse(cmd.Substring(5), out int di)) st.SetPreviewDistance(di);
                        else if (cmd.StartsWith("play=")) st.Preview(cmd.Substring(5));   // v052-gunfire: preview a sound by base key at the selected distance
                        break;
                }
                if (panel.IsOpened()) panel.Refresh();
                Log("  soundtest act " + cmd + " -> test " + (st.Current + 1) + " sound " + st.SelectedKey + " gain " + (st.SelectedKey == null ? 1f : st.Gain(st.SelectedKey)));
                return;
            }
            if (!panel.IsOpened()) panel.TryOpen();
            int.TryParse(cmd, out int n);
            st.SelectTest(n, true);
            panel.Refresh();
            if (mode == "soundtest-hud") { panel.TryClose(); st.RefreshHud(); }
            Log("  soundtest " + mode + " test " + (st.Current + 1) + " " + st.Test.Id + " active=" + st.Active);
        }

        private void CloseUi()
        {
            if (!uiOpened) return;
            uiOpened = false;
            try { foreach (GuiDialog d in new List<GuiDialog>(capi.Gui.OpenedGuis)) if (d.DialogType == EnumDialogType.Dialog) d.TryClose(); }
            catch (Exception) { }
        }

        private void ScrollHandbook(float y)
        {
            try
            {
                foreach (GuiDialog d in capi.Gui.OpenedGuis)
                {
                    if (d.ToggleKeyCombinationCode != "handbook") continue;
                    foreach (var kv in d.Composers)
                    {
                        GuiElementScrollbar sb = kv.Value.GetScrollbar("scrollbar");
                        if (sb == null) continue;
                        sb.CurrentYPosition = y;
                        sb.TriggerChanged();
                        Log("  handbook scrolled (" + kv.Key + ") to " + y);
                    }
                }
            }
            catch (Exception e) { Log("  handbook scroll: " + e.Message); }
        }

        private void CloseHandbook()
        {
            try { foreach (GuiDialog d in new List<GuiDialog>(capi.Gui.OpenedGuis)) if (d.ToggleKeyCombinationCode == "handbook") d.TryClose(); }
            catch (Exception) { }
        }

        private void ResetShotState()
        {
            CloseHandbook();
            CloseTestMenu();
            CloseUi();
            ReleaseMoveKeys();
            FirearmClient.DebugTpState = null;
            VmDebug.Rmb = VmDebug.Lmb = VmDebug.Sprint = VmDebug.Crouch = null;
            VmDebug.BobPhase = VmDebug.BobAmp = -1f;
            VmDebug.ClipT = -1f;
            VmDebug.ClipRequest = null;
            VmDebug.Kick = float.NaN;
            VmDebug.LightShadow = VmDebug.LightExposure = VmDebug.LightMin = float.NaN;
            VmDebug.FreezeMotion = true;
            FirearmClient.Instance?.VmAnim.EndShells(false, null);   // also drops a shotgun shell pose left by a shell-insert shot
            FirearmClient.Instance?.VmAnim.StopClip();
            RestorePoseOverrides();
            if (Game != null) Game.ShouldRender2DOverlays = true;
            if (savedFov >= 0) { capi.Settings.Int["fieldOfView"] = savedFov; savedFov = -1; }
        }

        private bool restartHeldReady;

        private IEnumerable<object> RunShot(JObject s, string name)
        {
            // v06-reliability: crash sweeps (handbook pages, tooltips), see AutoShotRunner.Sweep.cs
            if (S(s, "sweep", null) is string sweepKind) { foreach (object so in RunSweep(sweepKind, s, name)) yield return so; yield break; }

            // ---- scene + time
            string scene = S(s, "scene", "day");
            string time = S(s, "time", scene == "night" ? "midnight" : scene == "dusk" ? "sunset" : "lunch");
            if (scene != curScene)
            {
                curScene = scene;
                foreach (object o in Cmd("/mashot scene " + scene)) yield return o;
                yield return 2.5;
            }
            // /time stop also freezes the particle simulation (no muzzle flash, smoke or casings), so by default time keeps running at a
            // near-zero calendar speed instead (the sun does not visibly move during a run).
            bool freeze = B(s, "freezeTime", false);
            string timeKey = time + (freeze ? "|stop" : "|run");
            if (timeKey != curTime)
            {
                curTime = timeKey;
                foreach (object o in Cmd("/time set " + time)) yield return o;
                foreach (object o in Cmd(freeze ? "/time stop" : "/time resume")) yield return o;
                if (!freeze) foreach (object o in Cmd("/time calendarspeedmul 0.002")) yield return o;
                yield return 1.0;
            }

            // ---- hotbar / item
            if (s["hotbar"] is JArray hb)
            {
                var ids = new List<string>();
                foreach (JToken t in hb) ids.Add((string)t);
                foreach (object o in Cmd("/mashot hotbar " + string.Join(" ", ids))) yield return o;
                curGunKey = null;
                yield return 1.0;
            }
            if (s["menuTab"] != null) OpenTestMenu((int)J(s, "menuTab", 0f));   // "menuTab": open the test menu on that tab (0 weapons .. 6 utilities)
            string item = S(s, "item", null);
            if (item != null)
            {
                foreach (object o in Cmd("/mashot item " + item + " 0")) yield return o;
                curGunKey = null;
                // v060-fix-items: wait for the item on the client; the held-ready animation is restarted after the camera mode is set (below)
                double until = now + 3;
                while (now < until && capi.World.Player.InventoryManager.ActiveHotbarSlot?.Itemstack?.Collectible?.Code?.ToString() != item) yield return null;
                restartHeldReady = true;
                yield return 1.0;
            }
            string gun = S(s, "gun", null);
            if (gun != null)
            {
                var atts = new List<string>();
                if (s["att"] is JArray aa) foreach (JToken t in aa) atts.Add((string)t);
                int ammo = (int)J(s, "ammo", -1f);
                string camo = S(s, "camo", "-");
                string ammoType = S(s, "ammoType", "-");
                string key = gun + "|" + string.Join(",", atts) + "|" + ammo + "|" + camo + "|" + ammoType;
                if (key != curGunKey)
                {
                    curGunKey = key;
                    foreach (object o in Cmd("/mashot give " + gun + " " + ammo + " " + (atts.Count > 0 ? string.Join(",", atts) : "-") + " 0 " + camo + " " + ammoType)) yield return o;
                    // v053-mp40: the gun goes into hotbar slot 0; in a new world the character creation (starting kit) can leave another slot active
                    try { if (capi.World.Player.InventoryManager.ActiveHotbarSlotNumber != 0) capi.World.Player.InventoryManager.ActiveHotbarSlotNumber = 0; } catch (Exception e) { Log("slot select failed: " + e.Message); }
                    double until = now + 6;
                    while (now < until && !HoldsGun(gun, atts.Count)) yield return null;
                    if (!HoldsGun(gun, atts.Count)) Log("  WARNING: gun " + gun + " not in hand");
                    yield return 0.8;   // raise animation + mesh build
                }
            }

            // ---- camera
            camYaw = (float)(GameMath.DEG2RAD * J(s, "yaw", 180f));
            float pitchDeg = J(s, "pitch", 0f);
            if (s["aim"] is JArray aimArr && aimArr.Count >= 2)
            {
                // "aim": [distance, heightAboveFeet]: pitch so the crosshair hits that point on a target dist blocks ahead
                double eyeY = capi.World.Player.Entity.LocalEyePos.Y;
                pitchDeg += (float)(Math.Atan2(eyeY - (float)aimArr[1], (float)aimArr[0]) * GameMath.RAD2DEG);
            }
            camPitch = (float)(Math.PI + GameMath.DEG2RAD * pitchDeg);
            holdCam = true;
            ApplyCamera();
            SetCameraMode(S(s, "cam", "fp"), J(s, "tpDist", 2.6f));
            if (s["tpYaw"] != null) Game.MainCamera.CameraOffset.Rotation.Y = (float)(GameMath.DEG2RAD * J(s, "tpYaw", 0f));   // v060-moddb: any third-person camera angle around the player (0 = behind, -90 = tpside, 180 = tpfront)
            if (restartHeldReady)
            {
                // v060-fix-items: the server fills the slot without a slot change, so the vanilla held-ready animation (the arm raised with the item,
                // about 2.3 s, then it eases back to the idle pose) never started and every vanilla held item hung below the frame. Start it the way a
                // slot change does, in the camera mode of the shot (the first-person variant only plays when the camera already is first person).
                restartHeldReady = false;
                try
                {
                    ItemSlot hs = capi.World.Player.InventoryManager.ActiveHotbarSlot;
                    if (capi.World.Player.Entity.AnimManager is PlayerAnimationManager pam && hs != null) pam.OnActiveSlotChanged(hs);
                }
                catch (Exception e) { Log("held-ready restart failed: " + e.Message); }
            }
            Game.ShouldRender2DOverlays = B(s, "hud", true);
            if (s["fov"] != null) { if (savedFov < 0) savedFov = capi.Settings.Int["fieldOfView"]; capi.Settings.Int["fieldOfView"] = (int)J(s, "fov", 70f); }   // "fov": world field of view for this shot (telephoto third person)

            // ---- state overrides
            VmDebug.FreezeMotion = !B(s, "motion", false);
            VmDebug.Rmb = B(s, "ads", false);
            VmDebug.Sprint = B(s, "sprint", false);
            VmDebug.Crouch = B(s, "crouch", false);
            if (s["bob"] is JArray bob && bob.Count >= 2) { VmDebug.BobPhase = (float)bob[0]; VmDebug.BobAmp = (float)bob[1]; }
            else { VmDebug.BobPhase = 0f; VmDebug.BobAmp = 0f; }
            if (s["kick"] != null) VmDebug.Kick = (float)s["kick"];
            ApplyPoseOverrides(s);
            SetupTpPoseShot(s);
            if (s["light"] is JObject lt)
            {
                VmDebug.LightShadow = J(lt, "shadow", float.NaN);
                VmDebug.LightExposure = J(lt, "exposure", float.NaN);
                VmDebug.LightMin = J(lt, "min", float.NaN);
            }

            foreach (object o in RunCmds(s, "cmds", true)) yield return o;
            string hbPage = S(s, "handbook", null);   // "handbook": page code (e.g. "item-modernarsenal:casing-556", "modernarsenal-handloading")
            if (hbPage != null) { OpenHandbook(hbPage); yield return 1.5; }
            if (hbPage != null && s["hbScroll"] != null) { ScrollHandbook(J(s, "hbScroll", 0f)); yield return 0.6; }   // "hbScroll": scrollbar position in pixels
            string ui = S(s, "ui", null);   // "ui": "bench" (open the nearest Gunsmith Bench) | "inventory" (the player inventory + crafting grid)
            if (ui != null) { OpenUi(ui); uiOpened = true; yield return 1.2; }
            if (s["waitMs"] != null && J(s, "waitMs", 0f) > 0f) yield return (double)(J(s, "waitMs", 0f) / 1000.0);
            if (s["aimAt"] != null) { AimAtEntity(s); yield return 0.25; }
            if (s["aimMark"] != null) { AimAtMark(J(s, "aimMark", 0f)); yield return 0.25; }   // "aimMark": dy; look at the block / creature the last placeground / groundspawn marked   // after the spawn: look at the nearest creature

            if (B(s, "drop", false))
            {
                foreach (object o in Cmd("/mashot clear")) yield return o;
                foreach (object o in Cmd("/mashot drop " + S(s, "dropGun", gun ?? "m4a1") + " - " + J(s, "dropDist", 1.4f).ToString(CultureInfo.InvariantCulture))) yield return o;
                yield return 2.0;
            }

            yield return (double)J(s, "settle", 0.7f);

            // v06-visual: "bayonet": true presses the bayonet thrust key (then use "seq" to capture the lunge frames)
            if (B(s, "bayonet", false))
            {
                try { var hk = capi.Input.HotKeys["modernarsenal-bayonet"]; Log("  bayonet key -> " + (FirearmClient.Instance?.DebugBayonet(hk.CurrentMapping) ?? hk?.Handler?.Invoke(hk.CurrentMapping))); }   // v053-mauser: also without the mouse grab
                catch (Exception e) { Log("  bayonet key failed: " + e.Message); }
            }
            FirearmClient fc = FirearmClient.Instance;
            string reloadKey = S(s, "reloadKey", null);   // v06g-mech: "tap" | "hold" (en-bloc partial clip): one press of the reload key, then "seq" / "fire" capture it
            if (reloadKey != null && fc != null) { fc.DebugReload(reloadKey == "hold"); Log("  reload key " + reloadKey + ", predicted ammo " + fc.PredictedAmmo(capi.ElapsedMilliseconds)); }
            // v052-gapfix: "observerShot": "gl" | "gl-old" | "rifle" feeds the observer-side shot effect of an M203 round (with / without the Gl flag) or a rifle round
            string obs = S(s, "observerShot", null);
            if (obs != null && fc != null) { fc.DebugObserverShot(obs.StartsWith("gl"), obs == "gl"); Log("  observer shot " + obs); }
            string clip = S(s, "clip", null);
            if (clip != null && fc != null)
            {
                float secs = J(s, "clipSeconds", 2.4f);
                StartClip(fc, clip, secs);
                if (s["clipT"] is JArray ts)
                {
                    foreach (JToken t in ts)
                    {
                        float ct = (float)t;
                        VmDebug.ClipT = ct;
                        yield return null;
                        yield return null;
                        yield return new Capture { Name = name + "_t" + ((int)Math.Round(ct * 100)).ToString("00", CultureInfo.InvariantCulture) };
                    }
                    VmDebug.ClipT = -1f;
                    yield break;
                }
            }

            // "autoMs": hold the trigger that long (full auto), capturing a frame every "autoEveryMs" (default 150)
            if (J(s, "autoMs", 0f) > 0f)
            {
                double until = now + J(s, "autoMs", 0f) / 1000.0, every = J(s, "autoEveryMs", 150f) / 1000.0;
                VmDebug.Lmb = true;
                for (int i = 0; now < until; i++)
                {
                    yield return new Capture { Name = name + "_auto" + i.ToString("00", CultureInfo.InvariantCulture) };
                    yield return every;
                }
                VmDebug.Lmb = null;
                yield return new Capture { Name = name + "_after" };
                yield break;
            }

            // "hold": seconds of held trigger (full auto) with a frame-time probe: avg / worst frame, captures at 40 % and at the end
            float hold = J(s, "hold", 0f);
            if (hold > 0f)
            {
                VmDebug.Lmb = true;
                double t0 = now, until = now + hold, sum = 0, worst = 0;
                int frames = 0;
                bool mid = false;
                while (now < until)
                {
                    yield return null;
                    frames++; sum += lastDt; worst = Math.Max(worst, lastDt);
                    if (!mid && now > t0 + hold * 0.4) { mid = true; yield return new Capture { Name = name + "_mid" }; }
                }
                VmDebug.Lmb = null;
                Log("  perf " + name + ": " + frames + " frames, avg " + (sum / Math.Max(1, frames) * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " ms, worst " + (worst * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " ms");
                yield return new Capture { Name = name + "_end" };
                foreach (object o in AfterFire(s, name)) yield return o;
                yield break;
            }

            int fire = (int)J(s, "fire", 0f);
            if (fire > 0)
            {
                VmDebug.Lmb = true;
                int gap = Math.Max(1, (int)J(s, "fireGap", 1f));
                if (s["fireCmd"] != null) foreach (object o in Cmd("/mashot " + S(s, "fireCmd", ""))) yield return o;
                for (int i = 0; i < fire; i++)
                {
                    yield return new Capture { Name = name + "_f" + i };
                    VmDebug.Lmb = false;
                    for (int k = 1; k < gap; k++) yield return null;
                }
                VmDebug.Lmb = null;
                foreach (object o in AfterFire(s, name)) yield return o;
                yield break;
            }

            if (s["seq"] is JObject seq)
            {
                int frames = (int)J(seq, "frames", 10f);
                double every = J(seq, "everyMs", 40f) / 1000.0;
                if (B(seq, "adsIn", false)) VmDebug.Rmb = true;
                if (B(seq, "adsOut", false)) VmDebug.Rmb = false;
                if (seq["sprint"] != null) VmDebug.Sprint = B(seq, "sprint", false);
                for (int i = 0; i < frames; i++)
                {
                    yield return new Capture { Name = name + "_s" + i.ToString("00", CultureInfo.InvariantCulture) };
                    yield return every;
                }
                foreach (object o in AfterFire(s, name)) yield return o;
                yield break;
            }

            yield return new Capture { Name = name };
            foreach (object o in AfterFire(s, name)) yield return o;
        }

        /// <summary>"cmds" / "post": lines run in order on the server ("/mashot ..." or any vanilla command; lines without a slash get "/mashot " in front).</summary>
        private IEnumerable<object> RunCmds(JObject s, string key, bool pre)
        {
            if (s[key] is not JArray arr || arr.Count == 0) yield break;
            if (pre) yield return 0.4;   // the server's copy of the player yaw (used by spawn / kill) follows the client camera within a few ticks
            foreach (JToken t in arr)
            {
                string line = (string)t;
                if (string.IsNullOrWhiteSpace(line)) continue;
                foreach (object o in Cmd(line.StartsWith("/") ? line : "/mashot " + line)) yield return o;
            }
        }

        /// <summary>After the fired frames: "afterMs": [t1, t2, ...] captures a frame at each time (ms since the shot, sprays, drips, fades);
        /// "waitMs2" waits at the end (gibs settle); "post": commands (cleanup).</summary>
        private IEnumerable<object> AfterFire(JObject s, string name)
        {
            if (s["afterMs"] is JArray am)
            {
                double prev = 0;
                foreach (JToken t in am)
                {
                    double ms = (double)t;
                    if (ms > prev) yield return (ms - prev) / 1000.0;
                    prev = Math.Max(prev, ms);
                    yield return new Capture { Name = name + "_a" + ((int)ms).ToString("0000", CultureInfo.InvariantCulture) };
                }
            }
            if (J(s, "waitMs2", 0f) > 0f) yield return (double)(J(s, "waitMs2", 0f) / 1000.0);
            foreach (object o in RunCmds(s, "post", false)) yield return o;
        }

        /// <summary>"aimAt": "chest" | "head" | fraction of the selection box height (0..1) of the nearest creature (not the player, not items) within
        /// 30 blocks; "aimEntity": optional entity code wildcard (e.g. "game:wolf-*"). Sets yaw and pitch so the crosshair is on that point.</summary>
        private void AimAtEntity(JObject s)
        {
            try
            {
                string part = S(s, "aimAt", null);
                float frac = part == "head" ? 0.9f : part == "chest" || part == null ? 0.55f : float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : (s["aimAt"].Type == JTokenType.Float ? (float)s["aimAt"] : 0.55f);
                string want = S(s, "aimEntity", null);
                var me = capi.World.Player.Entity;
                Vintagestory.API.Common.Entities.Entity best = null;
                double range = J(s, "aimRange", 30f), bd = range * range;   // "aimRange": search radius in blocks (long-range shots)
                foreach (var e in capi.World.LoadedEntities.Values)
                {
                    if (e == null || e == me || e is Vintagestory.API.Common.EntityPlayer || e is Vintagestory.API.Common.EntityItem || e.State == EnumEntityState.Despawned) continue;
                    if (e.SelectionBox == null || e.Code == null) continue;
                    if (want != null && !Vintagestory.API.Util.WildcardUtil.Match(new AssetLocation(want), e.Code)) continue;
                    double d2 = e.Pos.SquareDistanceTo(me.Pos.XYZ);
                    if (d2 < bd) { bd = d2; best = e; }
                }
                if (best == null) { Log("  aimAt: no creature found"); return; }
                Cuboidf sb = best.SelectionBox;
                double tx = best.Pos.X, ty = best.Pos.InternalY + sb.Y1 + frac * sb.YSize, tz = best.Pos.Z;
                // "aimPart": "<element name>": the centre of that shape element as the client draws it this frame (gore v0.4 head tests)
                string elName = S(s, "aimPart", null);
                if (elName != null && best.Properties?.Client?.Renderer is Vintagestory.GameContent.EntityShapeRenderer esr && esr.ModelMat != null)
                {
                    ElementPose pose = best.AnimManager?.Animator?.GetPosebyName(elName);
                    double[] fr = pose?.ForElement?.From, to = pose?.ForElement?.To;
                    Vec3d cam = me.CameraPos;
                    float[] own = new float[16];
                    // v06p-gorefix: this creature's own pose (the shared AnimModelMatrix belongs to the type's last animated entity)
                    if (pose?.ForElement != null && Gore.Body.PoseMatrices.TryElement(best.AnimManager.Animator, pose.ForElement, new float[16], own) && fr != null && to != null && cam != null)
                    {
                        float[] m = new float[16];
                        Mat4f.Mul(m, esr.ModelMat, own);
                        double lx = Math.Abs(to[0] - fr[0]) / 32.0, ly = Math.Abs(to[1] - fr[1]) / 32.0, lz = Math.Abs(to[2] - fr[2]) / 32.0;
                        tx = m[0] * lx + m[4] * ly + m[8] * lz + m[12] + cam.X;
                        ty = m[1] * lx + m[5] * ly + m[9] * lz + m[13] + cam.Y;
                        tz = m[2] * lx + m[6] * ly + m[10] * lz + m[14] + cam.Z;
                        Log("  aimPart " + elName + " at " + tx.ToString("0.00", CultureInfo.InvariantCulture) + "," + ty.ToString("0.00", CultureInfo.InvariantCulture) + "," + tz.ToString("0.00", CultureInfo.InvariantCulture));
                    }
                    else Log("  aimPart " + elName + ": no pose");
                }
                Vec3d eye = me.Pos.XYZ.Add(me.LocalEyePos);
                // "aimLateral": blocks to the right (+) / left (-) of the target point, across the view (v0.5 hitbox grazes)
                float lat = J(s, "aimLateral", 0f);
                if (lat != 0f)
                {
                    double hx = tx - eye.X, hz = tz - eye.Z, hl = Math.Sqrt(hx * hx + hz * hz);
                    if (hl > 1e-6) { tx += -hz / hl * lat; tz += hx / hl * lat; }
                }
                double dx = tx - eye.X, dy = ty - eye.Y, dz = tz - eye.Z, h = Math.Sqrt(dx * dx + dz * dz);
                camYaw = (float)Math.Atan2(dx, dz);
                camPitch = (float)(Math.PI + Math.Atan2(-dy, h));
                ApplyCamera();
                Log("  aimAt " + best.Code + " frac " + frac.ToString("0.00", CultureInfo.InvariantCulture) + " dist " + Math.Sqrt(bd).ToString("0.0", CultureInfo.InvariantCulture));
            }
            catch (Exception e) { Log("  aimAt failed: " + e.Message); }
        }

        private void AimAtMark(float dy)
        {
            Vec3d m = AutoShotServer.LastMark;
            if (m == null) { Log("  aimMark: nothing marked"); return; }
            var me = capi.World.Player.Entity;
            Vec3d eye = me.Pos.XYZ.Add(me.LocalEyePos);
            double dx = m.X - eye.X, ddy = m.Y + dy - eye.Y, dz = m.Z - eye.Z, h = Math.Sqrt(dx * dx + dz * dz);
            camYaw = (float)Math.Atan2(dx, dz);
            camPitch = (float)(Math.PI + Math.Atan2(-ddy, h));
            ApplyCamera();
            Log("  aimMark dist " + Math.Sqrt(h * h + ddy * ddy).ToString("0.0", CultureInfo.InvariantCulture));
        }

        private void ClientGoreClear()
        {
            try
            {
                Gore.Shared.GoreClientServices.Decals?.ClearAll();
                Log("  client decals cleared");
            }
            catch (Exception e) { Log("  client gore clear failed: " + e.Message); }
        }

        // ---- per-shot view-model pose overrides (A/B framing): mutate the cached VmGunConfig, restore after the shot
        private VmGunConfig ovGun;
        private VmPose ovHip, ovSprint;
        private float ovScale, ovAds, ovFov, ovAdsFov;

        private void ApplyPoseOverrides(JObject s)
        {
            FirearmClient fc = FirearmClient.Instance;
            if (fc?.HeldProps == null || fc.VmAnim.Cfg == null) return;
            bool any = s["hip"] != null || s["sprintPose"] != null || s["scale"] != null || s["adsDist"] != null || s["vmFov"] != null;
            if (!any) return;
            ViewModelConfig cfg = fc.VmAnim.Cfg;
            VmGunConfig g = cfg.For(fc.HeldProps);
            ovGun = g; ovHip = g.Hip.Clone(); ovSprint = g.Sprint.Clone(); ovScale = g.Scale; ovAds = g.AdsDist; ovFov = cfg.Fov; ovAdsFov = cfg.AdsFov;
            if (s["hip"] is JObject h) g.Hip = PoseOf(h, g.Hip);
            if (s["sprintPose"] is JObject sp) g.Sprint = PoseOf(sp, g.Sprint);
            g.Scale = J(s, "scale", g.Scale);
            g.AdsDist = J(s, "adsDist", g.AdsDist);
            if (s["vmFov"] is JArray fv && fv.Count >= 2) { cfg.Fov = (float)fv[0]; cfg.AdsFov = (float)fv[1]; }
        }

        private static VmPose PoseOf(JObject o, VmPose def)
        {
            var p = def.Clone();
            if (o["pos"] is JArray a && a.Count >= 3) p.Pos = new[] { (float)a[0], (float)a[1], (float)a[2] };
            if (o["rot"] is JArray r && r.Count >= 3) p.Rot = new[] { (float)r[0], (float)r[1], (float)r[2] };
            return p;
        }

        private void RestorePoseOverrides()
        {
            if (ovGun == null) return;
            ovGun.Hip = ovHip; ovGun.Sprint = ovSprint; ovGun.Scale = ovScale; ovGun.AdsDist = ovAds;
            ViewModelConfig cfg = FirearmClient.Instance?.VmAnim.Cfg;
            if (cfg != null) { cfg.Fov = ovFov; cfg.AdsFov = ovAdsFov; }
            ovGun = null;
        }

        /// <summary>True when <paramref name="name"/> is a clip role of this gun (its "clips" map, or the map of the fitted magazine attachment <paramref name="variant"/>), even when the role is mapped to null (= no clip, as in gameplay).</summary>
        public static bool IsRoleOf(VmGunConfig g, string variant, string name)
        {
            if (g == null || string.IsNullOrEmpty(name)) return false;
            if (g.Clips.ContainsKey(name)) return true;
            return variant != null && g.AttachClips.TryGetValue(variant, out Dictionary<string, string> m) && m.ContainsKey(name);
        }

        private static void StartClip(FirearmClient fc, string clip, float secs)
        {
            VmDebug.ClipRequest = clip; VmDebug.ClipRequestSeconds = secs;   // grenade view model clips (first-person arms)
            ViewModelAnimator a = fc.VmAnim;
            if (clip == "inspect") { a.Inspect(); return; }
            ViewModelConfig cfg = a.Cfg;
            // a name that is a role of the held gun plays that gun's role clip (ViewModelAnimator.Play, as in gameplay): the generic clips
            // in viewmodel.json have role-like names ("unjam") and must not shadow the gun's own (mp40-unjam)
            if (cfg != null && IsRoleOf(cfg.For(fc.HeldProps), a.ClipVariant, clip) && clip != "shellInsert") { a.Play(clip, secs); return; }
            if (cfg?.Clip(clip) != null)
            {
                VmGunConfig g = cfg.For(fc.HeldProps);
                g.Clips["_autoshot"] = clip;
                a.Play("_autoshot", secs);
            }
            else if (clip == "shellInsert") a.BeginShells(false, secs, null);
            else a.Play(clip, secs);
        }

        private bool HoldsGun(string gun, int atts)
        {
            ItemStack st = capi.World.Player?.InventoryManager?.ActiveHotbarSlot?.Itemstack;
            if (st?.Item == null || st.Item.Code.Path != ArsenalIds.GunCodePrefix + gun) return false;
            int n = st.Attributes?.GetTreeAttribute(ArsenalAttr.Attach)?.Count ?? 0;
            return n == atts;
        }

        private IEnumerable<object> Cmd(string line)
        {
            Log("  > " + line);
            if (line.StartsWith("/mashot cfg ", StringComparison.Ordinal)) line = line.Substring(8);   // v052-underfire: RunCmds prefixes /mashot to every line, so "cfg" lines never reached the handler below
            // v06-visual: "cfg <Key> <value>" sets a client option (ArsenalClientConfig.Set) without a server round trip (gore level, puffs, smoke)
            if (line.StartsWith("cfg ", StringComparison.Ordinal))
            {
                string[] cw = line.Split(' ');
                if (cw.Length >= 3) Log("  cfg " + cw[1] + " = " + cw[2] + " -> " + (ModernArsenal.Config.ArsenalClientConfig.Set(capi, cw[1], cw[2]) ?? "ok"));
                yield break;
            }
            // moddb: "client <text>" runs a client chat command as typed (e.g. "client .wireframe entity" for the hit box picture)
            if (line.StartsWith("/mashot client ", StringComparison.Ordinal))
            {
                try { capi.TriggerChatMessage(line.Substring("/mashot client ".Length)); }
                catch (Exception e) { Log("  client command failed: " + e.Message); }
                yield break;
            }
            // moddb: "setting <name> <number>" sets a client int setting (e.g. "setting wireframethickness 4")
            if (line.StartsWith("/mashot setting ", StringComparison.Ordinal))
            {
                string[] sw = line.Split(' ');
                if (sw.Length >= 4 && float.TryParse(sw[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float sv))
                {
                    try { capi.Settings.Int[sw[2]] = (int)sv; } catch (Exception e) { Log("  setting failed: " + e.Message); }
                }
                yield break;
            }
            if (line.StartsWith("/mashot gore clear", StringComparison.Ordinal)) ClientGoreClear();
            if (!capi.IsSinglePlayer)
            {
                // v053-worldopts: on a joined server ("mp" hop with scenario "shots") the server is another process: send the line as chat
                // (the reply shows in the chat; /mashot exists there when the server runs with MA_AUTOSHOT)
                capi.SendChatMessage(line);
                yield return 0.6;
                yield break;
            }
            int target = AutoShotServer.Done + 1;
            AutoShotServer.Queue.Enqueue(line);
            yield return new WaitCmd { Target = target, Timeout = now + 8 };
        }

        private void ApplyCamera()
        {
            var e = capi.World.Player.Entity;
            capi.Input.MouseYaw = camYaw;
            capi.Input.MousePitch = camPitch;
            e.Pos.Yaw = camYaw;
            e.Pos.Pitch = camPitch;
            e.BodyYaw = camYaw;
            e.Pos.HeadYaw = 0f;
            e.Pos.HeadPitch = 0f;
        }

        private void SetCameraMode(string mode, float dist)
        {
            PlayerCamera cam = Game.MainCamera;
            EnumCameraMode want = mode == "fp" ? EnumCameraMode.FirstPerson : EnumCameraMode.ThirdPerson;
            for (int i = 0; i < 3 && capi.World.Player.CameraMode != want; i++) cam.CycleMode();
            cam.CameraOffset.EnsureDefaultValues();
            cam.CameraOffset.Rotation.Y = mode == "tpfront" ? GameMath.PI : mode == "tpside" ? -GameMath.PIHALF : 0f;
            cam.Tppcameradistance = dist;
            // the distance the camera eases to lives in private fields (targetCameraDistance / curtppcameradistance, on the camera or the
            // game); set them too so "tpDist" is honoured
            foreach (object o in new object[] { cam, Game })
                foreach (string f in new[] { "targetCameraDistance", "curtppcameradistance", "TppCameraDistanceMin" })
                {
                    var t = o.GetType();
                    while (t != null)
                    {
                        var fi = t.GetField(f, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
                        if (fi != null && fi.FieldType == typeof(float)) { fi.SetValue(o, f == "TppCameraDistanceMin" ? Math.Min(dist, 1f) : dist); break; }
                        var pi = t.GetProperty(f, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
                        if (pi != null && pi.CanWrite && pi.PropertyType == typeof(float)) { pi.SetValue(o, f == "TppCameraDistanceMin" ? Math.Min(dist, 1f) : dist); break; }
                        t = t.BaseType;
                    }
                }
        }

        // ================================================================== json helpers

        private static float J(JObject o, string k, float d) => o?[k] != null && (o[k].Type == JTokenType.Float || o[k].Type == JTokenType.Integer) ? (float)o[k] : d;
        private static string S(JObject o, string k, string d) => o?[k] != null && o[k].Type == JTokenType.String ? (string)o[k] : d;
        private static bool B(JObject o, string k, bool d) => o?[k] != null && o[k].Type == JTokenType.Boolean ? (bool)o[k] : d;

        public void Dispose()
        {
            if (doneStage != null) capi.Event.UnregisterRenderer(doneStage, EnumRenderStage.Done);
            capi.Event.UnregisterRenderer(this, EnumRenderStage.Before);
            VmDebug.ResetAll();
            VmDebug.Enabled = false;
            try { log?.Dispose(); } catch (Exception) { }
            log = null;
        }
    }
}
