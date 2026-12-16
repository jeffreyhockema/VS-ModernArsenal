using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Client;
using Vintagestory.Client.NoObf;

namespace VanillaCam
{
    /// <summary>
    /// DEV ONLY test helper, deliberately NOT part of Modern Arsenal: it lets a client run that does not load MA (a vanilla run) take the
    /// same third-person screenshots as a run with MA, so the two can be compared side by side (tools/clientlaunch/vanillacam/run.ps1).
    /// Inert unless the environment variable VANILLACAM points at a script JSON:
    /// <code>
    /// { "out": "C:/.../shots", "width": 1600, "height": 900, "startDelay": 8,
    ///   "cmds": ["/time set lunch", "/time stop", "/weather setprecip 0"],      // run as the player on the server, in order
    ///   "wear": { "UpperBodyOver": "game:clothes-...", "Waist": "none" },       // optional: character slots by dress type
    ///   "shots": [ { "name": "back", "cam": "tp|tpfront|tpside|fp", "dist": 1.7, "yaw": 180, "pitch": 12, "settle": 1.2,
    ///                "hud": false, "printWindow": true } ] }
    /// </code>
    /// Logs to &lt;out&gt;/vanillacam.log ("in world;" = the launcher's signal to move the window off-screen), lists the worn items, captures
    /// in the Done stage like MA's AutoShot (GrabScreenshot), and for "printWindow" shots also writes &lt;name&gt;.ready and waits up to
    /// 10 s for the launcher's &lt;name&gt;.taken (a PrintWindow capture of the off-screen window). Then DONE and a soft exit between frames.
    /// </summary>
    public class VanillaCamSystem : ModSystem
    {
        public static string ScriptPath => Environment.GetEnvironmentVariable("VANILLACAM");
        public override bool ShouldLoad(EnumAppSide forSide) => !string.IsNullOrEmpty(ScriptPath);

        internal static readonly System.Collections.Concurrent.ConcurrentQueue<string> Commands = new System.Collections.Concurrent.ConcurrentQueue<string>();
        internal static volatile int CommandsDone;
        internal static volatile string WearJson;
        private Runner runner;

        public override void StartServerSide(ICoreServerAPI sapi)
        {
            sapi.Event.RegisterGameTickListener(_ =>
            {
                IServerPlayer plr = sapi.World.AllOnlinePlayers.Length > 0 ? sapi.World.AllOnlinePlayers[0] as IServerPlayer : null;
                if (plr?.Entity == null) return;
                while (Commands.TryDequeue(out string line))
                {
                    try
                    {
                        if (line == "#hidetag")
                        {
                            var tag = plr.Entity.GetBehavior<Vintagestory.GameContent.EntityBehaviorNameTag>();
                            if (tag != null) { tag.ShowOnlyWhenTargeted = true; tag.RenderRange = 0; plr.Entity.WatchedAttributes.MarkPathDirty("nametag"); }
                        }
                        else if (line == "#wear" && WearJson != null)
                        {
                            IInventory cinv = plr.InventoryManager.GetOwnInventory(GlobalConstants.characterInvClassName);
                            foreach (var kv in JObject.Parse(WearJson))
                            {
                                if (!Enum.TryParse(kv.Key, true, out EnumCharacterDressType dt)) continue;
                                string code = (string)kv.Value;
                                CollectibleObject co = code == "none" ? null : (CollectibleObject)sapi.World.GetItem(new AssetLocation(code)) ?? sapi.World.GetBlock(new AssetLocation(code));
                                cinv[(int)dt].Itemstack = co == null ? null : new ItemStack(co);
                                cinv[(int)dt].MarkDirty();
                            }
                        }
                        else
                        {
                            sapi.ChatCommands.ExecuteUnparsed(line, new TextCommandCallingArgs
                            {
                                Caller = new Caller { Player = plr, FromChatGroupId = GlobalConstants.GeneralChatGroup },
                            }, _ => { });
                        }
                    }
                    catch (Exception e) { sapi.Logger.Warning("[VanillaCam] {0} failed: {1}", line, e.Message); }
                    CommandsDone++;
                }
            }, 50);
        }

        public override void StartClientSide(ICoreClientAPI capi) { runner = new Runner(capi, ScriptPath); }

        public override void Dispose() { runner?.Dispose(); runner = null; }

        private sealed class Runner : IRenderer
        {
            private readonly ICoreClientAPI capi;
            private readonly JObject script;
            private readonly string outDir;
            private StreamWriter log;
            private readonly DoneStage done;
            private IEnumerator<object> steps;
            private double now, waitUntil, startAt = -1;
            private bool finished, captureNow;
            private string captureName;
            private int captured;
            private float yaw, pitch;
            private bool holdCam;

            public double RenderOrder => 0.001;
            public int RenderRange => 0;

            public Runner(ICoreClientAPI capi, string path)
            {
                this.capi = capi;
                script = JObject.Parse(File.ReadAllText(path));
                outDir = (string)script["out"];
                Directory.CreateDirectory(outDir);
                log = new StreamWriter(Path.Combine(outDir, "vanillacam.log"), false) { AutoFlush = true };
                Log("script " + path + "; mods: " + string.Join(", ", capi.ModLoader.Mods.Select(m => m.Info.ModID)));
                capi.Event.RegisterRenderer(this, EnumRenderStage.Before, "vanillacam");
                done = new DoneStage(this);
                capi.Event.RegisterRenderer(done, EnumRenderStage.Done, "vanillacam-capture");
            }

            private void Log(string s)
            {
                try { log?.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + s); } catch (Exception) { }
                capi.Logger.Notification("[VanillaCam] {0}", s);
            }

            private ClientMain Game => capi.World as ClientMain;

            public void OnRenderFrame(float dt, EnumRenderStage stage)
            {
                if (finished) return;
                now += dt;
                try { Drive(); }
                catch (Exception e) { Log("ERROR " + e); Finish(); }
            }

            private void Drive()
            {
                var plr = capi.World?.Player;
                if (plr?.Entity == null || Game == null || !Game.BlocksReceivedAndLoaded) return;
                if (startAt < 0)
                {
                    startAt = now + ((double?)script["startDelay"] ?? 8);
                    try { Game.Platform.SetWindowSize((int?)script["width"] ?? 1600, (int?)script["height"] ?? 900); } catch (Exception e) { Log("SetWindowSize failed: " + e.Message); }
                    Log("in world; starting in " + (startAt - now).ToString("0", CultureInfo.InvariantCulture) + " s");
                    steps = Steps().GetEnumerator();
                }
                if (capi.IsGamePaused) capi.PauseGame(false);
                foreach (GuiDialog d in capi.Gui.OpenedGuis)
                    if (d.GetType().Name == "GuiDialogEscapeMenu") { d.TryClose(); break; }
                foreach (GuiDialog d in capi.Gui.OpenedGuis)
                    if (d.GetType().Name == "GuiDialogCreateCharacter")
                    {
                        var m = d.GetType().GetMethod("OnConfirm", BindingFlags.NonPublic | BindingFlags.Instance);
                        if (m != null) { m.Invoke(d, null); Log("confirmed the character creation dialog"); } else d.TryClose();
                        break;
                    }
                if (holdCam) ApplyCamera();
                if (now < startAt || captureNow || now < waitUntil) return;
                if (!steps.MoveNext()) { Finish(); return; }
                if (steps.Current is double w) waitUntil = now + w;
            }

            private IEnumerable<object> Steps()
            {
                VanillaCamSystem.WearJson = (script["wear"] as JObject)?.ToString();
                var cmds = new List<string> { "#hidetag" };
                if (VanillaCamSystem.WearJson != null) cmds.Add("#wear");
                foreach (JToken t in (script["cmds"] as JArray) ?? new JArray()) cmds.Add((string)t);
                int target = VanillaCamSystem.CommandsDone + cmds.Count;
                foreach (string c in cmds) { Log("  > " + c); VanillaCamSystem.Commands.Enqueue(c); }
                double until = now + 15;
                while (VanillaCamSystem.CommandsDone < target && now < until) yield return null;
                yield return 1.5;
                LogWorn();
                foreach (JObject s in (script["shots"] as JArray) ?? new JArray())
                {
                    string name = (string)s["name"] ?? ("shot" + captured);
                    Log("shot " + name);
                    yaw = (float)((((double?)s["yaw"]) ?? 180) * Math.PI / 180);
                    pitch = (float)(Math.PI + (((double?)s["pitch"]) ?? 0) * Math.PI / 180);
                    holdCam = true;
                    ApplyCamera();
                    SetCameraMode((string)s["cam"] ?? "tp", (float?)s["dist"] ?? 1.7f);
                    Game.ShouldRender2DOverlays = (bool?)s["hud"] ?? false;
                    yield return (double?)s["settle"] ?? 1.2;
                    if ((bool?)s["printWindow"] == true)
                    {
                        string ready = Path.Combine(outDir, name + ".ready"), taken = Path.Combine(outDir, name + ".taken");
                        try { File.Delete(taken); File.WriteAllText(ready, name); } catch (Exception) { }
                        double t0 = now;
                        while (!File.Exists(taken) && now < t0 + 10) yield return null;
                        Log(File.Exists(taken) ? "  PrintWindow capture taken by the launcher" : "  no PrintWindow capture (launcher did not answer)");
                        try { File.Delete(ready); } catch (Exception) { }
                    }
                    captureName = name;
                    captureNow = true;
                    yield return null;
                }
            }

            private void LogWorn()
            {
                IInventory cinv = capi.World.Player.InventoryManager.GetOwnInventory(GlobalConstants.characterInvClassName);
                if (cinv == null) { Log("worn: (no character inventory)"); return; }
                var worn = new List<string>();
                for (int i = 0; i < cinv.Count; i++)
                    if (cinv[i].Itemstack != null) worn.Add((Enum.IsDefined(typeof(EnumCharacterDressType), i) ? ((EnumCharacterDressType)i).ToString() : i.ToString()) + "=" + cinv[i].Itemstack.Collectible.Code);
                Log("worn: " + string.Join(", ", worn));
            }

            private void ApplyCamera()
            {
                var e = capi.World.Player.Entity;
                capi.Input.MouseYaw = yaw;
                capi.Input.MousePitch = pitch;
                e.Pos.Yaw = yaw; e.Pos.Pitch = pitch; e.BodyYaw = yaw;
                e.Pos.HeadYaw = 0f; e.Pos.HeadPitch = 0f;
            }

            // the same camera setup as MA's AutoShotRunner.SetCameraMode, so both runs frame the player alike
            private void SetCameraMode(string mode, float dist)
            {
                PlayerCamera cam = Game.MainCamera;
                EnumCameraMode want = mode == "fp" ? EnumCameraMode.FirstPerson : EnumCameraMode.ThirdPerson;
                for (int i = 0; i < 3 && capi.World.Player.CameraMode != want; i++) cam.CycleMode();
                cam.CameraOffset.EnsureDefaultValues();
                cam.CameraOffset.Rotation.Y = mode == "tpfront" ? GameMath.PI : mode == "tpside" ? -GameMath.PIHALF : 0f;
                cam.Tppcameradistance = dist;
                foreach (object o in new object[] { cam, Game })
                    foreach (string f in new[] { "targetCameraDistance", "curtppcameradistance", "TppCameraDistanceMin" })
                    {
                        var t = o.GetType();
                        while (t != null)
                        {
                            const BindingFlags bf = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
                            var fi = t.GetField(f, bf);
                            if (fi != null && fi.FieldType == typeof(float)) { fi.SetValue(o, f == "TppCameraDistanceMin" ? Math.Min(dist, 1f) : dist); break; }
                            var pi = t.GetProperty(f, bf);
                            if (pi != null && pi.CanWrite && pi.PropertyType == typeof(float)) { pi.SetValue(o, f == "TppCameraDistanceMin" ? Math.Min(dist, 1f) : dist); break; }
                            t = t.BaseType;
                        }
                    }
            }

            private sealed class DoneStage : IRenderer
            {
                private readonly Runner r;
                public DoneStage(Runner r) { this.r = r; }
                public double RenderOrder => 1.9;
                public int RenderRange => 0;
                public void OnRenderFrame(float dt, EnumRenderStage stage) => r.OnDone();
                public void Dispose() { }
            }

            private void OnDone()
            {
                if (!captureNow) return;
                captureNow = false;
                try
                {
                    ClientPlatformAbstract plat = Game.Platform;
                    plat.LoadFrameBuffer(EnumFrameBuffer.Default);
                    Size2i size = plat.WindowSize;
                    BitmapRef bmp = plat.GrabScreenshot(size.Width, size.Height, false, true, false);
                    plat.UnloadFrameBuffer(EnumFrameBuffer.Default);
                    try { bmp.Save(Path.Combine(outDir, captureName + ".png")); } finally { bmp.Dispose(); }
                    captured++;
                    Log("  captured " + captureName + " cam=" + capi.World.Player.CameraMode);
                }
                catch (Exception e) { Log("capture failed " + captureName + ": " + e.Message); }
            }

            private void Finish()
            {
                if (finished) return;
                finished = true;
                Log("finished, " + captured + " captures; quitting");
                try { File.WriteAllText(Path.Combine(outDir, "DONE"), captured.ToString()); } catch (Exception) { }
                // between two frames (ScreenManager queue), never from inside the running game's frame: see MA's AutoShotRunner.ExitGameSoon
                ScreenManager.EnqueueMainThreadTask(() => ScreenManager.Platform.WindowExit("VanillaCam finished", EnumExitMode.SoftExit));
            }

            public void Dispose()
            {
                capi.Event.UnregisterRenderer(done, EnumRenderStage.Done);
                capi.Event.UnregisterRenderer(this, EnumRenderStage.Before);
                try { log?.Dispose(); } catch (Exception) { }
                log = null;
            }
        }
    }
}
