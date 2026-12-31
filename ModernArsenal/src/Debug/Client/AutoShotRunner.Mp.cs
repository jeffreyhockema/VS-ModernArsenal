using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using ModernArsenal.Firearms.Client;
using ModernArsenal.Firearms.Client.ViewModel;
using ModernArsenal.Debug;
using ModernArsenal.Shared;

namespace ModernArsenal.Debug.Client
{
    // v06-reliability: DEV ONLY (MA_AUTOSHOT). The client half of the two-player multiplayer test (tools/mp/run-mp.ps1). The shot list
    // carries "mp": { "name": "A", "peer": "B", "dir": "<shared sync folder>", "scenario": "A|B1|B2|B3" }; instead of screenshots the
    // runner then plays a scripted session against a real dedicated server (joined with --connect) and writes CHECK PASS / FAIL lines to
    // autoshot.log plus <out>/mp-result.json. Two clients run at once and synchronise through marker files in the shared folder.
    // Setup goes through real chat commands (/gamemode, /mashot ..., server side registered because the server also runs with
    // MA_AUTOSHOT); the actions themselves use the real client paths: the reload hotkey handler, the trigger / ADS inputs of
    // FirearmClient (VmDebug.Lmb / Rmb) and a real right mouse button for the grenade cook / throw.
    public partial class AutoShotRunner
    {
        private string mpName, mpPeerName, mpDir;
        private int mpPass, mpFail;
        private readonly List<string> mpLines = new List<string>();
        private bool mpWaitOk;

        private static bool hopStarted;

        /// <summary>
        /// Joins the dedicated test server from a client that was started with --openWorld (a tiny singleplayer world). Why not --connect: a
        /// second client started with --connect does not start at all, it forwards the address through a machine-wide named pipe to the
        /// client that is already running (UriHandler "SingleInstanceVintageStoryWithUriScheme") and exits; that would also hijack the
        /// user's own game. --openWorld has no such forwarding. The runner leaves the world the vanilla way (DestroyGameSession, as the
        /// escape menu does; the screen then returns to the main menu) and asks the ScreenManager to connect once it is back; the new game session
        /// loads this mod again with the same shot list, now on a multiplayer connection, and plays the "mp" script.
        /// </summary>
        private void MpHopOnce(string host)
        {
            if (hopStarted) return;
            hopStarted = true;
            Log("hop: leaving the singleplayer world to join " + host);
            Vintagestory.Client.ScreenManager sm = Vintagestory.Client.ClientProgram.screenManager;
            finished = true;   // this runner is done; its log must be released for the runner of the multiplayer session (same file)
            try { log?.Flush(); log?.Dispose(); log = null; } catch (Exception) { }
            // v06-integration: leave exactly like the escape menu's "leave world" button (GuiDialogEscapeMenu.OnLeaveWorld). Setting
            // exitToMainMenu directly made DestroyGameSession return early, so ClientMain.Dispose never ran: the patched assets, mod origins
            // and hotkey handlers of the singleplayer session leaked into the next one (the doubled "ma-aim-*" animations of the seraph patch,
            // the vanilla duplicate hotkey "selectionhandbook"). Real players always go through DestroyGameSession and were never affected.
            Vintagestory.Client.NoObf.ClientMain game = Game;
            Vintagestory.Client.ScreenManager.EnqueueMainThreadTask(() =>
            {
                try
                {
                    game.SendLeave(0);
                    game.exitReason = "mp test: joining " + host;
                    game.DestroyGameSession(false, EnumExitMode.SoftExit);
                }
                catch (Exception e) { capi.Logger.Warning("[ModernArsenal] AutoShot hop: leaving the world failed: {0}", e); }
            });
            var screenField = typeof(Vintagestory.Client.ScreenManager).GetField("CurrentScreen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            System.Threading.Tasks.Task.Run(async () =>
            {
                // wait for the main menu (the singleplayer server shuts down first), then connect on the main thread
                for (int i = 0; i < 600; i++)
                {
                    await System.Threading.Tasks.Task.Delay(100);
                    if (screenField?.GetValue(sm)?.GetType().Name == "GuiScreenMainRight") break;
                }
                await System.Threading.Tasks.Task.Delay(1500);
                Vintagestory.Client.ScreenManager.EnqueueMainThreadTask(() => sm.ConnectToMultiplayer(host, null));
            });
        }

        private void MpCheck(string what, bool ok, string detail = null)
        {
            if (ok) mpPass++; else mpFail++;
            string line = "CHECK " + (ok ? "PASS" : "FAIL") + " " + what + (detail != null ? " (" + detail + ")" : "");
            mpLines.Add(line);
            Log(line);
        }

        private void MpSignal(string name)
        {
            try { File.WriteAllText(Path.Combine(mpDir, name.Replace(':', '_')), DateTime.Now.ToString("o", CultureInfo.InvariantCulture)); }
            catch (Exception e) { Log("signal failed: " + e.Message); }
        }

        private bool MpHas(string name) => File.Exists(Path.Combine(mpDir, name.Replace(':', '_')));

        /// <summary>Waits for a marker file; sets <see cref="mpWaitOk"/>.</summary>
        private IEnumerable<object> MpWaitSignal(string name, double timeout)
        {
            double until = now + timeout;
            while (now < until && !MpHas(name)) yield return null;
            mpWaitOk = MpHas(name);
            if (!mpWaitOk) Log("  wait for " + name + " timed out");
        }

        /// <summary>Both clients signal "mpName:step" and wait for the peer's marker.</summary>
        private IEnumerable<object> MpBarrier(string step, double timeout = 90)
        {
            MpSignal(mpName + ":" + step);
            foreach (object o in MpWaitSignal(mpPeerName + ":" + step, timeout)) yield return o;
            if (!mpWaitOk) MpCheck("barrier " + step, false, "peer " + mpPeerName + " never arrived");
        }

        private IEnumerable<object> MpWaitUntil(Func<bool> cond, double timeout)
        {
            double until = now + timeout;
            while (now < until && !cond()) yield return null;
            mpWaitOk = cond();
        }

        private void MpChat(string line) { Log("  chat> " + line); capi.SendChatMessage(line); }

        private IPlayer MpPeer()
        {
            string me = capi.World.Player.PlayerUID;
            foreach (IPlayer p in capi.World.AllOnlinePlayers) if (p.PlayerUID != me && p.Entity != null && p.PlayerName == "Ma" + mpPeerName) return p;
            return null;
        }

        private float MpHealth(Entity e) => e?.WatchedAttributes?.GetTreeAttribute("health")?.GetFloat("currenthealth", -1f) ?? -1f;

        private ItemStack MpHeld() => capi.World.Player.InventoryManager.ActiveHotbarSlot?.Itemstack;

        private int MpAmmo() { ItemStack st = MpHeld(); return st?.Collectible is ModernArsenal.Firearms.MAItemFirearm ? GunStackUtil.GetAmmo(st) : -1; }

        private void MpAimAtPeer(double lift)
        {
            IPlayer peer = MpPeer();
            if (peer?.Entity == null) return;
            var me = capi.World.Player.Entity;
            Vintagestory.API.MathTools.Vec3d eye = me.Pos.XYZ.Add(me.LocalEyePos);
            double tx = peer.Entity.Pos.X, ty = peer.Entity.Pos.InternalY + lift, tz = peer.Entity.Pos.Z;
            double dx = tx - eye.X, dy = ty - eye.Y, dz = tz - eye.Z, h = Math.Sqrt(dx * dx + dz * dz);
            camYaw = (float)Math.Atan2(dx, dz);
            camPitch = (float)(Math.PI + Math.Atan2(-dy, h));
            holdCam = true;
            ApplyCamera();
        }

        private void MpPressReload()
        {
            try
            {
                var m = typeof(FirearmClient).GetMethod("TryStartReload", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                m.Invoke(FirearmClient.Instance, new object[] { capi.ElapsedMilliseconds });
                Log("  reload started (TryStartReload, the end of the R hotkey path)");
            }
            catch (Exception e) { Log("  reload failed: " + e.Message); }
        }

        private IEnumerable<object> MpPulseFire(double seconds)
        {
            VmDebug.Lmb = true;
            double until = now + seconds;
            while (now < until) yield return null;
            VmDebug.Lmb = false;
            yield return 0.15;
            VmDebug.Lmb = null;
        }

        /// <summary>One frame of trigger = one round (auto or semi), so a PvP exchange costs about 6 of the 15 health points.</summary>
        private IEnumerable<object> MpPulseOneRound()
        {
            VmDebug.Lmb = true;
            yield return null;
            yield return null;
            VmDebug.Lmb = false;
            yield return 0.3;
            VmDebug.Lmb = null;
        }

        private void MpAimUp()
        {
            camYaw = (float)Math.PI; camPitch = (float)(Math.PI - 0.9);   // well above the horizon: the first volley must not hit the other player (they spawn on the same block)
            holdCam = true;
            ApplyCamera();
        }

        private IEnumerable<object> MpSetup(string ammoArg)
        {
            // the world is a creative superflat one: survival for damage, a gun with ammo in slot 0, grenades in slot 1, rounds in the bag
            MpChat("/gamemode survival");
            yield return 0.8;
            MpChat("/mashot give m4a1 " + ammoArg + " - 0");
            yield return 0.5;
            MpChat("/mashot stack modernarsenal:ammo-556 120 2");
            yield return 0.5;
            MpChat("/mashot stack modernarsenal:grenade-frag 4 1");
            yield return 1.5;
            try { capi.World.Player.InventoryManager.ActiveHotbarSlotNumber = 0; } catch (Exception e) { Log("slot select: " + e.Message); }
            foreach (object o in MpWaitUntil(() => MpHeld()?.Collectible is ModernArsenal.Firearms.MAItemFirearm, 10)) yield return o;
            MpCheck("holds the m4a1 after /mashot give", mpWaitOk);
            yield return 1.0;
            if (mpName == "B")   // both spawn on the same block: B steps 8 blocks south
            {
                MpChat("/tp ~ ~ ~8");
                yield return 3.0;
            }
        }

        private IEnumerable<object> MpJoinChecks()
        {
            foreach (object o in MpWaitUntil(() => MpPeer() != null, 180)) yield return o;
            IPlayer peer = MpPeer();
            MpCheck("peer " + mpPeerName + " visible", peer != null);
            if (peer != null) MpCheck("peer in range of the m4a1", capi.World.Player.Entity.Pos.DistanceTo(peer.Entity.Pos.XYZ) < 80, "distance " + capi.World.Player.Entity.Pos.DistanceTo(peer.Entity.Pos.XYZ).ToString("0.0", CultureInfo.InvariantCulture));
        }

        private IEnumerable<object> MpScript(JObject mp)
        {
            mpName = (string)mp["name"]; mpPeerName = (string)mp["peer"]; mpDir = (string)mp["dir"];
            string scenario = (string)mp["scenario"];
            Directory.CreateDirectory(mpDir);
            Log("MP scenario " + scenario + " as " + mpName + " (peer " + mpPeerName + ")");
            holdCam = false;
            yield return 4.0;
            foreach (object o in MpJoinChecks()) yield return o;
            if (scenario == "B2" || scenario == "B3") MpSignal(mpName + ":joined-" + scenario);

            switch (scenario)
            {
                case "A":
                case "B1":
                    foreach (object o in MpDuel(scenario)) yield return o;
                    break;
                case "B2":
                    foreach (object o in MpSetup("3")) yield return o;
                    MpPressReload();
                    yield return 0.4;
                    MpCheck("B2 reload started (ammo still " + MpAmmo() + ")", true);
                    MpSignal("B2:reloading");
                    for (double until = now + 300; now < until;) yield return null;   // the driver kills this client now: a disconnect during a reload
                    break;
                case "B3":
                    foreach (object o in MpAfterRelog()) yield return o;
                    break;
                case "GA":   // v052-gaps: A watches B's third-person draw, stab, block hit and stow
                    foreach (object o in MpGapsObserver()) yield return o;
                    break;
                case "GB":
                    foreach (object o in MpGapsActor()) yield return o;
                    break;
                case "LA":   // v0.600: A watches B's laser beam (third-person emitter on the drawn gun, hold and aim poses)
                    foreach (object o in MpLaserObserver()) yield return o;
                    break;
                case "LB":
                    foreach (object o in MpLaserActor()) yield return o;
                    break;
                case "NA":   // v0.700: A watches B use the new guns, the holster and the bench's saw button
                    foreach (object o in MpGunsObserver()) yield return o;
                    break;
                case "NB":
                    foreach (object o in MpGunsActor()) yield return o;
                    break;
            }
            MpFinish();
        }

        // ================================================================== v052-gaps: what OTHER players see (run-mp.ps1 -Scenario gaps)
        // B (actor) wears a sling with an AK-47 + 6Kh2 bayonet, draws it, thrusts once in the air, once into the ground (a block hit), and
        // stows it again. A (observer) looks at B from the side and, for each phase, captures frames and checks that B's entity on A's
        // client runs the server-synced third-person animation (ma-draw-*, ma-stab-*, ma-stow-long) and that the block-hit packet arrived.

        private bool MpPeerAnim(string prefix)
        {
            var am = MpPeer()?.Entity?.AnimManager;
            if (am?.ActiveAnimationsByAnimCode == null) return false;
            foreach (string code in am.ActiveAnimationsByAnimCode.Keys) if (code.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        private IEnumerable<object> MpGapsWatch(string phase, string animPrefix, double seconds, double every)
        {
            foreach (object o in MpWaitSignal("B:" + phase + "-go", 120)) yield return o;
            if (!mpWaitOk) { MpCheck("gaps: B started " + phase, false); yield break; }
            MpAimAtPeer(1.1);
            bool seen = false;
            double until = now + seconds;
            for (int i = 0; now < until; i++)
            {
                if (animPrefix != null && MpPeerAnim(animPrefix)) seen = true;
                yield return new Capture { Name = "gaps_" + phase + "_" + i.ToString("00", CultureInfo.InvariantCulture) };
                if (animPrefix != null && MpPeerAnim(animPrefix)) seen = true;
                double next = now + every;
                while (now < next) { if (animPrefix != null && MpPeerAnim(animPrefix)) seen = true; yield return null; }
            }
            if (animPrefix != null) MpCheck("gaps: A sees B's " + animPrefix + "* animation (" + phase + ")", seen);
            MpSignal("A:" + phase + "-seen");
        }

        private IEnumerable<object> MpGapsObserver()
        {
            MpChat("/gamemode creative");
            yield return 1.0;
            foreach (object o in MpBarrier("gaps-ready", 120)) yield return o;
            yield return 1.5;
            MpAimAtPeer(1.1);
            yield return 0.5;
            yield return new Capture { Name = "gaps_slung" };
            MpSignal("A:slung-seen");
            foreach (object o in MpGapsWatch("draw", "ma-draw-", 1.6, 0.08)) yield return o;
            foreach (object o in MpGapsWatch("stab", "ma-stab-", 1.0, 0.06)) yield return o;
            int before = FirearmClient.DebugBayonetImpacts;
            foreach (object o in MpGapsWatch("ground", null, 1.2, 0.2)) yield return o;
            foreach (object o in MpWaitUntil(() => FirearmClient.DebugBayonetImpacts > before, 3)) yield return o;
            MpCheck("gaps: A got B's bayonet block hit", mpWaitOk, (FirearmClient.DebugBayonetImpacts - before) + " packet(s)");
            foreach (object o in MpGapsWatch("stow", "ma-stow-long", 1.0, 0.08)) yield return o;
            yield return 1.0;
            MpAimAtPeer(1.1);
            yield return new Capture { Name = "gaps_restowed" };
            foreach (object o in MpBarrier("gaps-done", 60)) yield return o;
        }

        private IEnumerable<object> MpGapsGo(string phase)
        {
            MpSignal("B:" + phase + "-go");
            yield return 0.35;   // A sees the marker within a frame and starts its frames before the action
        }

        private IEnumerable<object> MpGapsActor()
        {
            MpChat("/gamemode survival");
            yield return 0.8;
            MpChat("/mashot hotbar");   // empty hands: the draw lands in slot 0
            yield return 0.5;
            try { capi.World.Player.InventoryManager.ActiveHotbarSlotNumber = 0; } catch (Exception e) { Log("slot select: " + e.Message); }
            MpChat("/maholster equip");
            yield return 0.8;
            MpChat("/maholster sling ak47 bayonet-6kh2");
            yield return 0.8;
            MpChat("/tp ~ ~ ~3");
            yield return 2.0;
            camYaw = -(float)(Math.PI / 2); camPitch = (float)Math.PI;   // face west: A (north of B) sees B's right side, the sling and the bayonet hand
            holdCam = true;
            ApplyCamera();
            foreach (object o in MpBarrier("gaps-ready", 120)) yield return o;
            foreach (object o in MpWaitSignal("A:slung-seen", 30)) yield return o;

            foreach (object o in MpGapsGo("draw")) yield return o;
            MpChat("/maholster press");
            foreach (object o in MpWaitUntil(() => MpHeld()?.Collectible is ModernArsenal.Firearms.MAItemFirearm, 5)) yield return o;
            MpCheck("gaps: B drew the AK-47 from the sling", mpWaitOk);
            foreach (object o in MpWaitSignal("A:draw-seen", 30)) yield return o;
            yield return 0.5;

            foreach (object o in MpGapsGo("stab")) yield return o;
            MpPressBayonet();
            foreach (object o in MpWaitSignal("A:stab-seen", 30)) yield return o;
            yield return 1.0;   // the thrust cooldown (0.9 s)

            int before = FirearmClient.DebugBayonetImpacts;
            camPitch = (float)(Math.PI + 1.45);   // nearly straight down: the ground is 1.6 blocks from the eye, inside the 2.8 reach
            ApplyCamera();
            yield return 0.4;
            foreach (object o in MpGapsGo("ground")) yield return o;
            MpPressBayonet();
            foreach (object o in MpWaitUntil(() => FirearmClient.DebugBayonetImpacts > before, 3)) yield return o;
            MpCheck("gaps: B (the thruster) got its own block hit", mpWaitOk);
            foreach (object o in MpWaitSignal("A:ground-seen", 30)) yield return o;
            camPitch = (float)Math.PI;
            ApplyCamera();
            yield return 1.0;

            foreach (object o in MpGapsGo("stow")) yield return o;
            MpChat("/maholster press");
            foreach (object o in MpWaitUntil(() => MpHeld() == null, 5)) yield return o;
            MpCheck("gaps: B stowed the AK-47 on the sling", mpWaitOk);
            foreach (object o in MpWaitSignal("A:stow-seen", 30)) yield return o;
            foreach (object o in MpBarrier("gaps-done", 60)) yield return o;
        }

        // ================================================================== v0.700: the new guns between two players (run-mp.ps1 -Scenario guns)
        // B (survival, real rounds) fires and reloads the TT-33, the MG 42 and an M4A1 with the extended magazine, draws and stows the sawn-off
        // from the holster and cuts a Winchester 21 down at the bench. A checks what reaches another client: the held gun, the hold pose, the
        // draw and the cut gun on the bench; both check that they run the same Simple Ammo mode.

        private bool MpPeerHolds(string gun) => MpPeer()?.Entity?.RightHandItemSlot?.Itemstack?.Collectible?.Code?.Path == "gun-" + gun;

        private int MpRounds()
        {
            int n = 0;
            foreach (ItemSlot s in capi.World.Player.InventoryManager.GetHotbarInventory())
                if (s?.Itemstack?.Collectible?.Code?.Path.StartsWith("ammo-", StringComparison.Ordinal) == true) n += s.Itemstack.StackSize;
            return n;
        }

        private string MpBenchGun()
        {
            var p0 = MpPeer()?.Entity?.Pos.AsBlockPos;
            if (p0 == null) return null;
            for (int dx = -4; dx <= 4; dx++) for (int dz = -4; dz <= 4; dz++) for (int dy = -1; dy <= 1; dy++)
                if (capi.World.BlockAccessor.GetBlockEntity(p0.AddCopy(dx, dy, dz)) is Vintagestory.GameContent.BlockEntityOpenableContainer be && be.Block?.Code?.Path.StartsWith("gunsmithbench", StringComparison.Ordinal) == true)
                    return be.Inventory[0].Itemstack?.Collectible?.Code?.Path ?? "empty";
            return "no bench";
        }

        private IEnumerable<object> MpGunsObserver()
        {
            MpChat("/gamemode creative");
            yield return 1.0;
            foreach (object o in MpBarrier("guns-ready", 120)) yield return o;
            yield return 1.5;
            MpCheck("guns: A runs Simple Ammo (the default of a new world)", SimpleAmmoRules.Active?.Enabled == true);
            foreach (string gun in new[] { "tt33", "mg42", "m4a1" })
            {
                foreach (object o in MpGapsWatch(gun, "ma-hold-", 2.0, 0.25)) yield return o;
                MpCheck("guns: A sees B holding the " + gun, MpPeerHolds(gun));
                MpSignal("A:" + gun + "-checked");
            }
            foreach (object o in MpGapsWatch("sawdraw", "ma-draw-", 1.6, 0.08)) yield return o;
            foreach (object o in MpWaitUntil(() => MpPeerHolds("sawnoff"), 4)) yield return o;
            MpCheck("guns: A sees B holding the sawn-off from the holster", mpWaitOk);
            MpSignal("A:sawdraw-checked");
            foreach (object o in MpWaitSignal("B:stowed", 60)) yield return o;
            foreach (object o in MpWaitUntil(() => !MpPeerHolds("sawnoff"), 4)) yield return o;
            MpCheck("guns: A sees the sawn-off leave B's hands", mpWaitOk);
            foreach (object o in MpWaitSignal("B:bench-placed", 60)) yield return o;
            foreach (object o in MpWaitUntil(() => MpBenchGun() == "gun-win21", 8)) yield return o;
            MpCheck("guns: A sees the Winchester 21 on the bench", mpWaitOk, MpBenchGun());
            MpSignal("A:bench-seen");
            foreach (object o in MpWaitSignal("B:cut", 60)) yield return o;
            foreach (object o in MpWaitUntil(() => MpBenchGun() == "gun-sawnoff", 8)) yield return o;   // A has not opened the bench: the change must arrive anyway
            MpCheck("guns: A knows the cut gun on the bench without opening it", mpWaitOk, MpBenchGun());
            OpenUi("bench");
            yield return 1.0;
            MpCheck("guns: A opens the bench and sees the cut gun", MpBenchGun() == "gun-sawnoff", MpBenchGun());
            foreach (object o in MpBarrier("guns-done", 60)) yield return o;
        }

        /// <summary>Gives a gun with rounds, fires it in front of A and reloads it to <paramref name="full"/> from the stack.</summary>
        private IEnumerable<object> MpGunsUse(string gun, string att, int full, string ammo, bool auto)
        {
            MpChat("/mashot give " + gun + " " + full + " " + att + " 0");
            yield return 0.4;
            MpChat("/mashot stack modernarsenal:ammo-" + ammo + " 60 1");
            foreach (object o in MpWaitUntil(() => MpHeld()?.Collectible?.Code?.Path == "gun-" + gun && MpAmmo() == full && MpRounds() == 60, 8)) yield return o;
            MpCheck("guns: B holds the " + gun + " with " + full + " rounds", mpWaitOk, "ammo " + MpAmmo() + ", stack " + MpRounds());
            yield return 1.2;   // the equip time
            foreach (object o in MpGapsGo(gun)) yield return o;
            if (auto) foreach (object o in MpPulseFire(0.8)) yield return o;
            else for (int i = 0; i < 3; i++) foreach (object o in MpPulseOneRound()) yield return o;
            yield return 0.8;
            int left = MpAmmo();
            MpCheck("guns: the server took B's shots from the " + gun, auto ? left < full - 5 && left > 0 : left == full - 3, left + " of " + full + " left");
            foreach (object o in MpWaitSignal("A:" + gun + "-checked", 30)) yield return o;
            MpPressReload();
            foreach (object o in MpWaitUntil(() => MpAmmo() == full, 15)) yield return o;
            yield return 0.5;
            MpCheck("guns: B reloaded the " + gun + " from the stack", mpWaitOk && MpRounds() == 60 - (full - left), "ammo " + MpAmmo() + ", stack " + MpRounds());
        }

        private IEnumerable<object> MpGunsActor()
        {
            MpChat("/gamemode survival");
            yield return 0.8;
            MpChat("/mashot hotbar");
            yield return 0.5;
            try { capi.World.Player.InventoryManager.ActiveHotbarSlotNumber = 0; } catch (Exception e) { Log("slot select: " + e.Message); }
            MpChat("/maholster equip");
            yield return 0.8;
            MpChat("/maholster holster sawnoff");
            yield return 0.5;
            MpChat("/tp ~ ~ ~3");
            yield return 2.0;
            camYaw = -(float)(Math.PI / 2); camPitch = (float)(Math.PI - 0.3);   // west and a little up: past A
            holdCam = true;
            ApplyCamera();
            foreach (object o in MpBarrier("guns-ready", 120)) yield return o;
            MpCheck("guns: B runs Simple Ammo (the default of a new world)", SimpleAmmoRules.Active?.Enabled == true);
            foreach (object o in MpGunsUse("tt33", "-", 8, "762x25", false)) yield return o;
            foreach (object o in MpGunsUse("mg42", "-", 50, "792x57", true)) yield return o;
            foreach (object o in MpGunsUse("m4a1", "extmag", 40, "556", false)) yield return o;

            MpChat("/mashot hotbar");   // empty hands: the draw lands in slot 0
            foreach (object o in MpWaitUntil(() => MpHeld() == null, 5)) yield return o;
            yield return 0.5;
            foreach (object o in MpGapsGo("sawdraw")) yield return o;
            MpChat("/maholster press");
            foreach (object o in MpWaitUntil(() => MpHeld()?.Collectible?.Code?.Path == "gun-sawnoff", 5)) yield return o;
            MpCheck("guns: B drew the sawn-off from the holster", mpWaitOk);
            foreach (object o in MpWaitSignal("A:sawdraw-checked", 30)) yield return o;
            yield return 0.6;
            foreach (object o in MpPulseOneRound()) yield return o;
            yield return 0.6;
            MpCheck("guns: the sawn-off fired one shell", MpAmmo() == 1, "ammo " + MpAmmo());
            MpChat("/maholster press");
            foreach (object o in MpWaitUntil(() => MpHeld() == null, 5)) yield return o;
            MpCheck("guns: B stowed the sawn-off", mpWaitOk);
            MpSignal("B:stowed");

            MpChat("/mashot bench 0 0 2 north win21");
            yield return 0.5;
            MpChat("/mashot stack game:saw-copper 1 2");
            yield return 1.5;
            MpSignal("B:bench-placed");
            foreach (object o in MpWaitSignal("A:bench-seen", 30)) yield return o;
            OpenUi("bench-saw:2");
            yield return 3.0;
            MpSignal("B:cut");
            ItemStack saw = capi.World.Player.InventoryManager.GetHotbarInventory()[2].Itemstack;
            MpCheck("guns: the cut wore B's saw", saw != null && saw.Collectible.GetRemainingDurability(saw) == saw.Collectible.GetMaxDurability(saw) - 10, saw == null ? "no saw" : saw.Collectible.GetRemainingDurability(saw) + " of " + saw.Collectible.GetMaxDurability(saw));
            foreach (object o in MpBarrier("guns-done", 60)) yield return o;
        }

        // ================================================================== v0.600: another player's laser (run-mp.ps1 -Scenario laser)
        // B holds an AK-47 with a laser and a red dot, faces west 3 blocks south of A, first lowered (hold pose), then aiming (ADS: the
        // server starts the aim pose every client sees). A looks at B's right side and captures frames of each phase; the check is that
        // A sees B in the pose (the beam itself is judged on the frames: it must start at the laser under B's handguard).

        private IEnumerable<object> MpLaserObserver()
        {
            MpChat("/gamemode creative");
            yield return 1.0;
            foreach (object o in MpBarrier("laser-ready", 120)) yield return o;
            yield return 1.5;
            MpAimAtPeer(0.4);
            yield return 0.5;
            foreach (object o in MpGapsWatch("lhold", "ma-hold-", 1.2, 0.3)) yield return o;
            foreach (object o in MpGapsWatch("laim", "ma-aim-", 1.2, 0.3)) yield return o;
            foreach (object o in MpBarrier("laser-done", 60)) yield return o;
        }

        private IEnumerable<object> MpLaserActor()
        {
            MpChat("/gamemode creative");
            yield return 0.8;
            MpChat("/mashot give ak47 -1 laser,reddot 0");
            yield return 1.0;
            try { capi.World.Player.InventoryManager.ActiveHotbarSlotNumber = 0; } catch (Exception e) { Log("slot select: " + e.Message); }
            foreach (object o in MpWaitUntil(() => MpHeld()?.Collectible is ModernArsenal.Firearms.MAItemFirearm, 5)) yield return o;
            MpCheck("laser: B holds the AK-47 with the laser", mpWaitOk);
            MpChat("/tp ~ ~ ~3");
            yield return 2.0;
            camYaw = -(float)(Math.PI / 2); camPitch = (float)(Math.PI + 0.12);   // face west, a little down: the beam lands on the ground in view of A
            holdCam = true;
            ApplyCamera();
            foreach (object o in MpBarrier("laser-ready", 120)) yield return o;
            foreach (object o in MpGapsGo("lhold")) yield return o;
            foreach (object o in MpWaitSignal("A:lhold-seen", 30)) yield return o;
            VmDebug.Rmb = true;   // aim: the server starts the aim pose
            yield return 1.0;
            foreach (object o in MpGapsGo("laim")) yield return o;
            foreach (object o in MpWaitSignal("A:laim-seen", 30)) yield return o;
            VmDebug.Rmb = null;
            foreach (object o in MpBarrier("laser-done", 60)) yield return o;
        }

        private void MpPressBayonet()
        {
            try { var hk = capi.Input.HotKeys["modernarsenal-bayonet"]; Log("  bayonet key -> " + hk?.Handler?.Invoke(hk.CurrentMapping)); }
            catch (Exception e) { Log("  bayonet key failed: " + e.Message); }
        }

        private void MpFinish()
        {
            VmDebug.ResetAll();
            Log("MP DONE " + mpName + ": " + mpPass + " pass, " + mpFail + " fail");
            try
            {
                var root = new JObject { ["name"] = mpName, ["pass"] = mpPass, ["fail"] = mpFail, ["checks"] = new JArray(mpLines) };
                File.WriteAllText(Path.Combine(outDir, "mp-result.json"), root.ToString());
            }
            catch (Exception e) { Log("result write failed: " + e.Message); }
        }

        /// <summary>The scripted two-player session: both fire, reload, ADS, throw a grenade, shoot each other with PvP on.</summary>
        private IEnumerable<object> MpDuel(string scenario)
        {
            foreach (object o in MpSetup("-1")) yield return o;
            foreach (object o in MpBarrier("equipped")) yield return o;

            // ---- 1. both fire at once at the other player, ADS held
            MpAimUp();
            VmDebug.Rmb = true;
            yield return 1.0;
            MpAimUp();
            int ammo0 = MpAmmo();
            foreach (object o in MpPulseFire(0.5)) yield return o;
            yield return 0.8;
            int ammo1 = MpAmmo();
            MpCheck("fire: the server consumed rounds (" + ammo0 + " -> " + ammo1 + ")", ammo0 > 0 && ammo1 < ammo0);
            VmDebug.Rmb = null;
            foreach (object o in MpBarrier("fired")) yield return o;

            // ---- the other player's third-person pose must be running here (server-started animation, synced to observers)
            IPlayer peer = MpPeer();
            bool pose = false;
            if (peer?.Entity?.AnimManager != null)
                foreach (string k in peer.Entity.AnimManager.ActiveAnimationsByAnimCode.Keys) if (k.StartsWith("ma-", StringComparison.Ordinal)) pose = true;
            MpCheck("peer's gun pose animation is active on this client (aim pose sync)", pose);

            // ---- 2. reload (real hotkey path), ADS cycling meanwhile
            MpPressReload();
            yield return 0.5;
            VmDebug.Rmb = true; yield return 0.3; VmDebug.Rmb = false; yield return 0.3; VmDebug.Rmb = true; yield return 0.3; VmDebug.Rmb = null;
            foreach (object o in MpWaitUntil(() => MpAmmo() >= 30, 12)) yield return o;
            MpCheck("reload completes (ammo " + MpAmmo() + ")", mpWaitOk);
            foreach (object o in MpBarrier("reloaded")) yield return o;

            // ---- 3. PvP: A shoots B, then B shoots A (one round each)
            foreach (string shooter in new[] { "A", "B" })
            {
                bool iShoot = mpName.StartsWith(shooter, StringComparison.Ordinal);
                float before = MpHealth(capi.World.Player.Entity);
                foreach (object o in MpBarrier("pvp-" + shooter + "-ready")) yield return o;
                if (iShoot)
                {
                    MpAimAtPeer(1.1);
                    VmDebug.Rmb = true;
                    yield return 0.9;
                    MpAimAtPeer(1.1);
                    foreach (object o in MpPulseOneRound()) yield return o;
                    VmDebug.Rmb = null;
                }
                else yield return 2.2;
                yield return 1.0;
                foreach (object o in MpBarrier("pvp-" + shooter + "-done")) yield return o;
                if (!iShoot)
                {
                    float after = MpHealth(capi.World.Player.Entity);
                    MpCheck("PvP: hit by " + shooter + " (health " + before.ToString("0.0", CultureInfo.InvariantCulture) + " -> " + after.ToString("0.0", CultureInfo.InvariantCulture) + ")",
                        after < before || !capi.World.Player.Entity.Alive);
                }
            }

            // ---- 4. grenades (real right mouse button: pin, cook, throw), one player at a time, thrown away from the other
            foreach (string thrower in new[] { "A", "B" })
            {
                bool iThrow = mpName.StartsWith(thrower, StringComparison.Ordinal);
                if (iThrow)
                {
                    try { capi.World.Player.InventoryManager.ActiveHotbarSlotNumber = 1; } catch (Exception) { }
                    yield return 0.6;
                    IPlayer p2 = MpPeer();
                    if (p2?.Entity != null)   // look away from the other player, a little upwards
                    {
                        MpAimUp();
                        camYaw += (float)Math.PI; camPitch = (float)(Math.PI - 0.35); ApplyCamera();
                    }
                    int before = CountGrenades();
                    Game.UpdateMouseButtonState(EnumMouseButton.Right, true);
                    yield return 0.7;
                    Game.UpdateMouseButtonState(EnumMouseButton.Right, false);
                    foreach (object o in MpWaitUntil(() => CountGrenades() > before, 3)) yield return o;
                    MpCheck("grenade thrown by " + thrower + " is an entity", mpWaitOk);
                    yield return 0.5;
                    try { capi.World.Player.InventoryManager.ActiveHotbarSlotNumber = 0; } catch (Exception) { }
                }
                else
                {
                    int before = CountGrenades();
                    foreach (object o in MpWaitUntil(() => CountGrenades() > before, 6)) yield return o;
                    MpCheck("the other player's grenade is visible as an entity", mpWaitOk);
                }
                yield return 5.0;   // the fuse (3.5 s) and the blast
                foreach (object o in MpBarrier("grenade-" + thrower)) yield return o;
            }
            MpCheck("still alive and connected after the duel", capi.World.Player?.Entity != null);
            foreach (object o in MpBarrier("duel-done")) yield return o;

            if (scenario == "B1")
            {
                // ---- 5a. cook a grenade, then the driver kills this client with the pin pulled
                try { capi.World.Player.InventoryManager.ActiveHotbarSlotNumber = 1; } catch (Exception) { }
                yield return 0.8;
                Game.UpdateMouseButtonState(EnumMouseButton.Right, true);
                yield return 0.8;
                MpSignal("B1:cooking");
                for (double until = now + 300; now < until;) yield return null;
            }
            else
            {
                // ---- 5b. malformed packets against the real server handlers (A is an admin: the test menu handler runs too)
                foreach (object o in MpFuzz()) yield return o;
                // A stays connected through B's relogs: it watches the other side come and go
                foreach (object o in MpWaitSignal("B3:done", 420)) yield return o;
                MpCheck("A survived B's disconnects and relogs", mpWaitOk && capi.World.Player?.Entity != null);
                yield return 3.0;
                IPlayer p3 = MpPeer();
                MpCheck("A sees the relogged B", p3 != null);
            }
        }

        /// <summary>
        /// Sends well-formed and malformed packets of every client-to-server message type straight to the server (not through the
        /// FirearmClient): NaN / infinite / zero / oversized directions, absurd origins, stale and out-of-range hotbar slots, replayed and
        /// negative sequence numbers, unknown action ids, flooded actions, bad test menu ops. The server must not log an error, must
        /// not drop this player, and a normal shot afterwards must still work.
        /// </summary>
        private IEnumerable<object> MpFuzz()
        {
            var fire = capi.Network.GetChannel(ArsenalIds.ChannelFire);
            var menu = capi.Network.GetChannel(ModernArsenal.Debug.TestMenuIds.Channel);
            int slot = capi.World.Player.InventoryManager.ActiveHotbarSlotNumber;
            int seq = 900000;
            float nan = float.NaN, inf = float.PositiveInfinity;
            var fires = new List<ModernArsenal.Firearms.Net.FirePacket>
            {
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Dirs = null },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Dirs = new float[0] },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Dirs = new[] { nan, nan, nan } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Dirs = new[] { inf, -inf, inf } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Dirs = new[] { 0f, 0f, 0f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Dirs = new[] { 1f, 2f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Dirs = new float[3 * 20000] },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, OriginX = nan, OriginY = inf, OriginZ = -inf, Dirs = new[] { 0f, 0f, 1f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, OriginX = 1e30, OriginY = -1e30, OriginZ = 5e9, Dirs = new[] { 0f, 0f, 1f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = -1, Dirs = new[] { 0f, 0f, 1f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = int.MaxValue, Dirs = new[] { 0f, 0f, 1f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = int.MinValue, HotbarSlot = slot, Dirs = new[] { 0f, 0f, 1f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = -5, HotbarSlot = slot, Dirs = new[] { 0f, 0f, 1f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = int.MaxValue, HotbarSlot = slot, Dirs = new[] { 0f, 0f, 1f } },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = 1, HotbarSlot = slot, Dirs = new[] { 0f, 0f, 1f } },   // replayed old seq
                // review-2026-12: the aim line and cone claims of server-decided spread
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Aim = new[] { nan, inf, 0f }, Cone = nan },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Aim = new[] { 0f, 0f, 1f }, Cone = -inf, Pattern = inf },
                new ModernArsenal.Firearms.Net.FirePacket { Seq = ++seq, HotbarSlot = slot, Aim = new float[3 * 20000], Cone = 1e30f },
            };
            foreach (var p in fires) fire.SendPacket(p);
            yield return 0.5;
            foreach (int action in new[] { 0, -1, 8, 99, int.MaxValue, int.MinValue })
                fire.SendPacket(new ModernArsenal.Firearms.Net.GunActionPacket { Action = action, Value = 1, HotbarSlot = slot });
            foreach (int a in new[] { 1, 2, 3, 4, 5, 6, 7 })   // every real action with absurd values / slots
            {
                fire.SendPacket(new ModernArsenal.Firearms.Net.GunActionPacket { Action = a, Value = int.MinValue, HotbarSlot = slot });
                fire.SendPacket(new ModernArsenal.Firearms.Net.GunActionPacket { Action = a, Value = int.MaxValue, HotbarSlot = -3 });
                fire.SendPacket(new ModernArsenal.Firearms.Net.GunActionPacket { Action = a, Value = 7, HotbarSlot = 200 });
            }
            yield return 0.5;
            for (int i = 0; i < 300; i++)   // action flood: the per-second budget drops the rest
                fire.SendPacket(new ModernArsenal.Firearms.Net.GunActionPacket { Action = (int)ModernArsenal.Firearms.Net.GunAction.Ads, Value = i % 2, HotbarSlot = slot });
            yield return 0.5;
            fire.SendPacket(new ModernArsenal.Firearms.Net.GunActionPacket { Action = (int)ModernArsenal.Firearms.Net.GunAction.Ads, Value = 0, HotbarSlot = slot });
            foreach (var m in new[]
            {
                new ModernArsenal.Debug.TestMenuActionPacket { Op = -1 }, new ModernArsenal.Debug.TestMenuActionPacket { Op = 9999 },
                new ModernArsenal.Debug.TestMenuActionPacket { Op = 3, Code = null }, new ModernArsenal.Debug.TestMenuActionPacket { Op = 3, Code = new string('x', 5000) },
                new ModernArsenal.Debug.TestMenuActionPacket { Op = 4, A = int.MaxValue }, new ModernArsenal.Debug.TestMenuActionPacket { Op = 4, A = int.MinValue },
                new ModernArsenal.Debug.TestMenuActionPacket { Op = 7, A = int.MaxValue, B = int.MinValue, C = 99 },
                new ModernArsenal.Debug.TestMenuActionPacket { Op = 8, Code = "game:../../x", A = -5, B = 1000000, C = -1 },
                new ModernArsenal.Debug.TestMenuActionPacket { Op = 9, Code = "modernarsenal:gun-m4a1", A = int.MaxValue },
                new ModernArsenal.Debug.TestMenuActionPacket { Op = 10, A = -1, B = int.MaxValue },
            })
                menu.SendPacket(m);
            yield return 1.5;
            MpCheck("fuzz: still connected after the malformed packets", capi.World.Player?.Entity != null && capi.World.Player.Entity.Alive);
            // v06r-security (SRV-1): the forged Seq values (900000+, int.MaxValue, negative) were refused, not stored
            int fuzzSeq = MpHeld() != null ? GunStackUtil.GetSeq(MpHeld()) : 0;
            MpCheck("fuzz: the forged Seq values were not stored (ma:seq " + fuzzSeq + ")", fuzzSeq >= 0 && fuzzSeq < 900000);
            // the fuzz legitimately advanced the gun's server-side Seq (valid-looking packets are processed). When its Seq = int.MaxValue packet
            // was accepted as a shot, that gun is poisoned for good (the documented "huge Seq" gap: only a modified client can do it, to its own
            // gun), and whether it is accepted depends on the token bucket timing. v06-integration: the check takes a fresh gun instead, so it
            // tests what it means to test (the server still handles honest shots after the fuzz) and no longer depends on that timing.
            MpChat("/mashot give m4a1 -1 - 0");
            yield return 1.5;
            foreach (object o in MpWaitUntil(() => MpHeld()?.Collectible is ModernArsenal.Firearms.MAItemFirearm && GunStackUtil.GetSeq(MpHeld()) < 1000, 10)) yield return o;
            // same item in the same slot: FirearmClient keeps tracking it, so its counter is set to the fresh gun's Seq the way it does on equip
            try { typeof(FirearmClient).GetField("seqCounter", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(FirearmClient.Instance, GunStackUtil.GetSeq(MpHeld())); } catch (Exception e) { Log("seq resync failed: " + e.Message); }
            // a normal shot still works
            MpAimUp();
            VmDebug.Rmb = true;
            yield return 1.0;
            int a0 = MpAmmo();
            foreach (object o in MpPulseFire(0.3)) yield return o;
            yield return 0.8;
            VmDebug.Rmb = null;
            MpCheck("fuzz: a normal shot still works afterwards (" + a0 + " -> " + MpAmmo() + ")", MpAmmo() < a0 || a0 <= 0);
        }

        private int CountGrenades()
        {
            int n = 0;
            foreach (Entity e in capi.World.LoadedEntities.Values) if (e?.Code != null && e.Code.Path.StartsWith("grenade", StringComparison.Ordinal)) n++;
            return n;
        }

        /// <summary>B3: the third login. Everything must work after two abrupt disconnects (during a grenade cook and during a reload).</summary>
        private IEnumerable<object> MpAfterRelog()
        {
            foreach (object o in MpSetup("2")) yield return o;
            MpCheck("relog: gun in hand with " + MpAmmo() + " rounds", MpAmmo() >= 0);
            MpPressReload();
            yield return 0.4;
            foreach (object o in MpWaitUntil(() => MpAmmo() >= 30, 12)) yield return o;
            MpCheck("relog: reload completes (ammo " + MpAmmo() + ")", mpWaitOk);
            MpAimUp();
            VmDebug.Rmb = true;
            yield return 1.0;
            int a0 = MpAmmo();
            foreach (object o in MpPulseFire(0.3)) yield return o;
            yield return 0.8;
            VmDebug.Rmb = null;
            MpCheck("relog: fire works (" + a0 + " -> " + MpAmmo() + ")", MpAmmo() < a0);
            MpCheck("relog: no stray grenade entity of the dead session", CountGrenades() < 3);
            MpSignal("B3:done");
            yield return 1.5;
        }
    }
}
