using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.Client;
using Vintagestory.Client.NoObf;

namespace ModernArsenal.Debug.Client
{
    // v0.600 fix2: DEV ONLY (MA_AUTOSHOT). Screenshots of the main menu's Create World screen with the Customize screen on the mod's tab,
    // which a loaded world never shows. Shot list key:
    //   "menu": { "tab": "modernarsenal", "prefix": "en", "hover": true, "open": true }
    // Once the world is in (so the launcher moves the window off-screen first), the runner leaves the world like the escape menu does
    // (DestroyGameSession) and drives the ScreenManager from its own task queue: Create World (GuiScreenSingleplayerNewWorld), Customize
    // (GuiScreenWorldCustomize), the tab of the category "tab"; then for every option of that tab one capture with the mouse on its name
    // (the description tooltip) and, for dropdowns, one with the list opened. Captures: <prefix>_newworld, <prefix>_customize,
    // <prefix>_tab, <prefix>_hover_<code>, <prefix>_open_<code>. The mouse is only moved inside the game (ScreenManager.OnMouseMove), never
    // the real cursor. The game language comes from the settings (run.ps1 with MA_LANG=de). Then DONE and a soft exit, as after a shot list.
    public partial class AutoShotRunner
    {
        private static bool menuStarted;
        private static StreamWriter menuLog;
        private static string menuOut;
        private static int menuCaptured;

        private const BindingFlags AnyInst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private void MenuHopOnce(JObject cfg)
        {
            if (menuStarted) return;
            menuStarted = true;
            finished = true;
            Log("menu: leaving the world for the Create World screen");
            // the session's Dispose closes this runner's log; the menu script keeps writing to the same file
            menuLog = log; log = null;
            menuOut = outDir; menuCaptured = 0;
            Vintagestory.Client.NoObf.ClientMain game = Game;
            ScreenManager.EnqueueMainThreadTask(() =>
            {
                try
                {
                    game.SendLeave(0);
                    game.exitReason = "autoshot: Create World screen";
                    game.DestroyGameSession(false, EnumExitMode.SoftExit);
                }
                catch (Exception e) { MLog("leaving the world failed: " + e); }
            });
            Task.Run(() => MenuScript(cfg));
        }

        private static void MLog(string s)
        {
            try { menuLog?.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + s); menuLog?.Flush(); } catch (Exception) { }
            try { ScreenManager.Platform?.Logger?.Notification("[ModernArsenal] AutoShot menu: {0}", s); } catch (Exception) { }
        }

        /// <summary>Runs <paramref name="f"/> on the main thread (ScreenManager queue, between two frames) and waits for it.</summary>
        private static Task<T> OnMain<T>(Func<T> f)
        {
            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            ScreenManager.EnqueueMainThreadTask(() => { try { tcs.SetResult(f()); } catch (Exception e) { tcs.SetException(e); } });
            return tcs.Task;
        }

        private static Task OnMain(Action a) => OnMain<bool>(() => { a(); return true; });

        private static GuiScreen CurrentScreen(ScreenManager sm) => typeof(ScreenManager).GetField("CurrentScreen", AnyInst)?.GetValue(sm) as GuiScreen;

        /// <summary>Renders one extra frame of the current screen and grabs it (the frame the player would see next), then saves the PNG.</summary>
        private static void MenuCapture(ScreenManager sm, string name, bool keepMouse = false)
        {
            // the mouse is parked in the corner unless the shot is a hover: leaving the world releases the mouse grab, and the window's
            // cursor position (its centre) then reaches the screen once, which would show a stray tooltip
            if (!keepMouse) MouseTo(sm, 2, 2);
            ClientPlatformAbstract plat = ScreenManager.Platform;
            typeof(ScreenManager).GetMethod("Render", AnyInst, null, new[] { typeof(float) }, null).Invoke(sm, new object[] { 1 / 60f });
            plat.LoadFrameBuffer(EnumFrameBuffer.Default);
            Vintagestory.API.MathTools.Size2i size = plat.WindowSize;
            BitmapRef bmp = plat.GrabScreenshot(size.Width, size.Height, false, true, false);
            plat.UnloadFrameBuffer(EnumFrameBuffer.Default);
            try { bmp.Save(Path.Combine(menuOut, name + ".png")); }
            finally { bmp.Dispose(); }
            menuCaptured++;
            MLog("  captured " + name + " (" + size.Width + "x" + size.Height + ", screen " + CurrentScreen(sm)?.GetType().Name + ")");
        }

        private static void MouseTo(ScreenManager sm, int x, int y) => sm.OnMouseMove(new MouseEvent(x, y, 0, 0));

        private static async Task MenuScript(JObject cfg)
        {
            ScreenManager sm = ClientProgram.screenManager;
            string prefix = (string)cfg["prefix"] ?? "menu";
            string tab = (string)cfg["tab"] ?? "modernarsenal";
            bool hover = cfg["hover"]?.Type != JTokenType.Boolean || (bool)cfg["hover"];
            bool open = cfg["open"]?.Type != JTokenType.Boolean || (bool)cfg["open"];
            try
            {
                for (int i = 0; i < 600; i++)
                {
                    await Task.Delay(100);
                    if (CurrentScreen(sm)?.GetType().Name == "GuiScreenMainRight") break;
                }
                MLog("main menu: " + CurrentScreen(sm)?.GetType().Name);
                await Task.Delay(1500);
                await OnMain(() =>
                {
                    MouseTo(sm, 2, 2);
                    var mainScreen = typeof(ScreenManager).GetField("mainScreen", AnyInst).GetValue(sm) as GuiScreen;
                    sm.LoadScreen(new GuiScreenSingleplayerNewWorld(sm, mainScreen));
                });
                await Task.Delay(1000);
                await OnMain(() => MenuCapture(sm, prefix + "_newworld"));
                await OnMain(() => { ((GuiScreenSingleplayerNewWorld)CurrentScreen(sm)).OnCustomize(); });
                await Task.Delay(1000);
                await OnMain(() => MenuCapture(sm, prefix + "_customize"));

                // the mod's tab: its index in the screen's private category list
                List<(string code, GuiElement label, GuiElement control)> rows = await OnMain(() =>
                {
                    var cw = (GuiScreenWorldCustomize)CurrentScreen(sm);
                    var cats = (List<string>)typeof(GuiScreenWorldCustomize).GetField("categories", AnyInst).GetValue(cw);
                    int idx = cats.IndexOf(tab);
                    MLog("tabs: " + string.Join(", ", cats) + "; selecting " + tab + " (" + idx + ")");
                    if (idx < 0) throw new InvalidOperationException("no tab " + tab);
                    // the tab strip's own SetValue: highlights the tab, scrolls the strip to it and calls the screen's onTabClicked (selectTab)
                    var strip = cw.ElementComposer.GetHorizontalTabs("tabs");
                    if (strip != null) strip.SetValue(idx);
                    else typeof(GuiScreenWorldCustomize).GetMethod("selectTab", AnyInst).Invoke(cw, new object[] { idx });
                    // elementsByCategory[tab] = control, name label per option (in the order of sortedAttributes), then the hover texts
                    var byCat = (Dictionary<string, List<GuiElement>>)typeof(GuiScreenWorldCustomize).GetField("elementsByCategory", AnyInst).GetValue(cw);
                    var attrs = (IList)typeof(GuiScreenWorldCustomize).GetField("sortedAttributes", AnyInst).GetValue(cw);
                    var list = byCat[tab];
                    var res = new List<(string, GuiElement, GuiElement)>();
                    int k = 0;
                    foreach (WorldConfigurationAttribute a in attrs)
                    {
                        if (!a.OnCustomizeScreen || a.Category != tab) continue;
                        res.Add((a.Code, list[2 * k + 1], list[2 * k]));
                        k++;
                    }
                    return res;
                });
                await Task.Delay(800);
                await OnMain(() => MenuCapture(sm, prefix + "_tab"));

                foreach (var (code, label, control) in rows)
                {
                    if (hover)
                    {
                        await OnMain(() =>
                        {
                            ElementBounds b = label.Bounds;
                            MouseTo(sm, (int)(b.absX + Math.Min(40, b.OuterWidth / 4)), (int)(b.absY + b.OuterHeight / 2));
                        });
                        await Task.Delay(400);
                        await OnMain(() => MenuCapture(sm, prefix + "_hover_" + code, true));
                    }
                    if (open && control is GuiElementDropDown dd)
                    {
                        await OnMain(() => dd.listMenu.Open());
                        await Task.Delay(400);
                        await OnMain(() => MenuCapture(sm, prefix + "_open_" + code));
                        await OnMain(() => { var m = typeof(GuiElementListMenu).GetMethod("Close", AnyInst, null, Type.EmptyTypes, null); if (m != null) m.Invoke(dd.listMenu, null); else dd.listMenu.OnFocusLost(); });
                        await Task.Delay(200);
                    }
                }
                await OnMain(() => MouseTo(sm, 2, 2));
            }
            catch (Exception e) { MLog("ERROR " + e); }
            MLog("finished (menu), " + menuCaptured + " captures; quitting");
            try { File.WriteAllText(Path.Combine(menuOut, "DONE"), menuCaptured.ToString()); } catch (Exception) { }
            try { menuLog?.Flush(); menuLog?.Dispose(); menuLog = null; } catch (Exception) { }
            ExitGameSoon("AutoShot finished (menu)");
        }
    }
}
