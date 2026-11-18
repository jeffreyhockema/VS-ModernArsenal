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
    ///                "cam": "fp|tp|tpfront|tpside", "tpDist": 2.6, "yaw": 180, "pitch": 0,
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
    public class AutoShotRunner : IRenderer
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
                script = Script().GetEnumerator();
            }
            if (holdCam) ApplyCamera();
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
            try { Game.Platform.WindowExit("AutoShot finished", EnumExitMode.SoftExit); }
            catch (Exception e) { capi.Logger.Warning("[ModernArsenal] AutoShot: exit failed: {0}", e.Message); }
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

        private void ResetShotState()
        {
            VmDebug.Rmb = VmDebug.Lmb = VmDebug.Sprint = VmDebug.Crouch = null;
            VmDebug.BobPhase = VmDebug.BobAmp = -1f;
            VmDebug.ClipT = -1f;
            VmDebug.Kick = float.NaN;
            VmDebug.LightShadow = VmDebug.LightExposure = VmDebug.LightMin = float.NaN;
            VmDebug.FreezeMotion = true;
            FirearmClient.Instance?.VmAnim.EndShells(false, null);   // also drops a shotgun shell pose left by a shell-insert shot
            FirearmClient.Instance?.VmAnim.StopClip();
            RestorePoseOverrides();
            if (Game != null) Game.ShouldRender2DOverlays = true;
        }

        private IEnumerable<object> RunShot(JObject s, string name)
        {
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
            string item = S(s, "item", null);
            if (item != null)
            {
                foreach (object o in Cmd("/mashot item " + item + " 0")) yield return o;
                curGunKey = null;
                yield return 1.0;
            }
            string gun = S(s, "gun", null);
            if (gun != null)
            {
                var atts = new List<string>();
                if (s["att"] is JArray aa) foreach (JToken t in aa) atts.Add((string)t);
                int ammo = (int)J(s, "ammo", -1f);
                string camo = S(s, "camo", "-");
                string key = gun + "|" + string.Join(",", atts) + "|" + ammo + "|" + camo;
                if (key != curGunKey)
                {
                    curGunKey = key;
                    foreach (object o in Cmd("/mashot give " + gun + " " + ammo + " " + (atts.Count > 0 ? string.Join(",", atts) : "-") + " 0 " + camo)) yield return o;
                    double until = now + 6;
                    while (now < until && !HoldsGun(gun, atts.Count)) yield return null;
                    if (!HoldsGun(gun, atts.Count)) Log("  WARNING: gun " + gun + " not in hand");
                    yield return 0.8;   // raise animation + mesh build
                }
            }

            // ---- camera
            camYaw = (float)(GameMath.DEG2RAD * J(s, "yaw", 180f));
            camPitch = (float)(Math.PI + GameMath.DEG2RAD * J(s, "pitch", 0f));
            holdCam = true;
            ApplyCamera();
            SetCameraMode(S(s, "cam", "fp"), J(s, "tpDist", 2.6f));
            Game.ShouldRender2DOverlays = B(s, "hud", true);

            // ---- state overrides
            VmDebug.FreezeMotion = !B(s, "motion", false);
            VmDebug.Rmb = B(s, "ads", false);
            VmDebug.Sprint = B(s, "sprint", false);
            VmDebug.Crouch = B(s, "crouch", false);
            if (s["bob"] is JArray bob && bob.Count >= 2) { VmDebug.BobPhase = (float)bob[0]; VmDebug.BobAmp = (float)bob[1]; }
            else { VmDebug.BobPhase = 0f; VmDebug.BobAmp = 0f; }
            if (s["kick"] != null) VmDebug.Kick = (float)s["kick"];
            ApplyPoseOverrides(s);
            if (s["light"] is JObject lt)
            {
                VmDebug.LightShadow = J(lt, "shadow", float.NaN);
                VmDebug.LightExposure = J(lt, "exposure", float.NaN);
                VmDebug.LightMin = J(lt, "min", float.NaN);
            }

            if (B(s, "drop", false))
            {
                foreach (object o in Cmd("/mashot clear")) yield return o;
                foreach (object o in Cmd("/mashot drop " + S(s, "dropGun", gun ?? "m4a1") + " - " + J(s, "dropDist", 1.4f).ToString(CultureInfo.InvariantCulture))) yield return o;
                yield return 2.0;
            }

            yield return (double)J(s, "settle", 0.7f);

            FirearmClient fc = FirearmClient.Instance;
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

            int fire = (int)J(s, "fire", 0f);
            if (fire > 0)
            {
                VmDebug.Lmb = true;
                int gap = Math.Max(1, (int)J(s, "fireGap", 1f));
                for (int i = 0; i < fire; i++)
                {
                    yield return new Capture { Name = name + "_f" + i };
                    VmDebug.Lmb = false;
                    for (int k = 1; k < gap; k++) yield return null;
                }
                VmDebug.Lmb = null;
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
                yield break;
            }

            yield return new Capture { Name = name };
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

        private static void StartClip(FirearmClient fc, string clip, float secs)
        {
            ViewModelAnimator a = fc.VmAnim;
            if (clip == "inspect") { a.Inspect(); return; }
            ViewModelConfig cfg = a.Cfg;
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
