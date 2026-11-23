# v0.6 reliability stream (`v06-reliability`)

Why: in other VS gun mods the handbook recipe pages crashed clients (and servers), reloads crashed, and multiplayer desynced (aim pose, sounds). This stream builds tooling that catches that class of problem on the real game, runs it, and fixes what it finds. Everything is re-runnable on the merged build.

## Tools

| Tool | Command | What it does |
| --- | --- | --- |
| Handbook + tooltip sweep | `powershell -File tools/reliability/sweep.ps1 [-What handbook\|tooltips\|both] [-SkipBuild]` | Real client (AutoShot, scratch data, AutoShot lock). Opens every handbook page of the mod domain (items, blocks, guide pages, with grid recipes and "also found / sold by" sections), waits 4 frames each, renders every creative-inventory tooltip, records exceptions and Error/Fatal/Warning log lines per page, prints PASS/FAIL. |
| Two-player MP test | `powershell -File tools/mp/run-mp.ps1 [-SkipBuild]` | Scratch dedicated server + two real clients, scripted session, logs of all three processes checked (about 10 min). |

Code: `ModernArsenal/src/Debug/Client/AutoShotRunner.Sweep.cs` (shot key `"sweep"`), `AutoShotRunner.Mp.cs` (shot key `"mp"`), dev-only (`MA_AUTOSHOT`); `tools/reliability/*`, `tools/mp/*`; `run.ps1` gained optional `-PlayerName -PlayerUid -Window`, `prep-settings.js` the matching env vars. Documented in `docs/DEVELOPMENT.md` ("Reliability tools").

## Results

### 1. Handbook and tooltip sweep: PASS
- Handbook: 140 pages (13 guide, 122 item, 5 block), 0 exceptions, 0 error/warning log lines, 19 s. Tooltips: 136 creative stacks (122 item, 14 block), 0 failures (also checks for empty tooltips and untranslated `modernarsenal:` keys). No crash found, so no fix was needed.
- Harness noise: vanilla throws a NullReferenceException in `GuiScreenRunningGame.RenderToPrimary` when AutoShot soft-exits the window. It happens after DONE, has no mod frames, and the summary ignores it explicitly.

### 2. Two-player multiplayer test
Two real clients and a dedicated server run on this machine. Vanilla traps found on the way (all handled by the tools):
1. **`--connect` cannot start a second client.** A second `Vintagestory.exe --connect` forwards the address over a machine-wide named pipe to the client already running and exits. **Disclosure:** while probing this I ran `--connect` once while another stream's AutoShot client was running (about 14:53); that client was redirected to my scratch server. Nothing was written to it, but that agent's run may have been disturbed. The tools never use `--connect` now: clients start with `--openWorld` and the shot list's `mp.hop` makes them leave their tiny singleplayer world and join from inside (`MpHopOnce`).
2. A changed playeruid fails the online session check (login screen, client never reaches a world), so the auth server is made unreachable for that client process only (dead HTTPS proxy plus `disableModSafetyCheck`); the client starts offline and joins a `VerifyPlayerAuth false` server under any name/uid.
3. Vanilla server bug (1.22.7 `FinalizePlayerIdentification`): a second connection with the same uid while the first is still listed is ignored, so the client hangs at "downloading data" (that was the symptom of trap 1).

Scripted session results (last runs):
- Both fire (ammo consumed server side), ADS, reload (the real TryStartReload path; the R hotkey needs a grabbed mouse, which a background window never has), and the other player's third-person aim pose animation is active on the observer: PASS on both clients.
- PvP: one round each way, target health 15.0 to 8.6: PASS (players spawn on the same block, so the first volley goes into the sky).
- Grenades (real right mouse button: pin, cook, throw): entity exists for the thrower and is visible to the other client: PASS both ways.
- Fuzz block from client A (admin, so the test menu handler runs too): 15 FirePackets (null/empty/NaN/inf/zero/short/20000-pellet directions, NaN/1e30 origins, slots -1 and int.MaxValue, Seq int.MinValue/-5/int.MaxValue/replayed), every GunAction id plus unknown ones with absurd values and slots, a 300-packet action flood, 10 TestMenuActionPackets: server log 0 errors and 0 warnings, client stays connected. The "normal shot afterwards" check failed in the run before the last because the fuzz legitimately advanced the gun's stored Seq (the client re-syncs its counter only when it starts tracking a gun); the test now re-syncs the counter like FirearmClient does.
- Disconnects: B killed with the pin pulled (grenade cook), killed during a reload, then a third login: server 0 errors/warnings; B relogs, reloads (2 to 30 rounds), fires, no stray grenade entity: PASS. A stays connected throughout.
- Server logs of every full run: 0 Error/Warning lines.

Not counted as failures (listed as notes by `summarize-mp.js`):
- Each client plays two game sessions in one process (the hop). Vanilla's survival handbook system then fails on a duplicate hotkey `selectionhandbook` (+ a LevelFinalize error), and the player shape patch is applied again ("Two or more animations use the same code ma-aim-*", 17 times per code). **Unverified risk:** a real player who plays singleplayer and then joins a server in the same game process could see the same duplicated animations (the warning says undefined behaviour). The duplication comes from the vanilla patcher, but our shape patch is what gets duplicated; worth a manual check (SP world, exit to menu, join a server, check aim pose and client-main.log).
- A vanilla `MeshDataRecycler` SortedList race kills the 'tesselateterrain' thread in some second sessions (B3 twice, B1 once); the stack has no ModernArsenal frames and the game keeps running. Flagged for the integration pass.

## Fixes (robustness audit), all marked `v06-reliability`
- `FirearmServer.HandleFire/HandleAction`: ignore players whose ConnectionState is not Playing (ADS on a joining player created state and touched the AnimManager).
- `ShooterState.AllowAction`: 40 GunActionPackets per second per player (ADS/CycleAmmo/FireMode spam forced a pose update or slot sync per packet). 3 xUnit tests in `tests/ModernArsenal.Tests/ReliabilityTests.cs` (all tests pass).
- `MABEGunsmithBench.OnReceivedClientPacket`: repair/restore/camo handlers wrapped (throttled warning) and require a Playing player; an exception there disconnects the player.
- `MAEntityGrenade.Detonate`, `MAItemGrenade.ExplodeInHand`, `MAEntityRocket.OnGameTick/Detonate`: other mods' damage code can no longer escape an entity tick or item handler (a failing rocket is removed instead of re-throwing every tick).
- `MABESteelTarget` reset callback guarded (a throwing callback is re-raised by the event manager).
- `ArsenalConfig.BroadcastToAll` skips players that are not Playing (they get the config on PlayerNowPlaying).

Audited and sound (no change): FirePacket (seq replay guard, slot check, origin/wall check, cone clamp, pellet cap, token bucket), TestMenu handler (privilege gate, clamped counts, whitelist), CasingRecovery / ServerBallistics ticks (error handlers, ConnectionState checks, runs dropped on disconnect), reload/unjam reset on slot change, death and disconnect, grenade pin pulled at disconnect, every AllOnlinePlayers broadcast, gun rack interaction.

Risky, deliberately not changed:
- A fire packet with a huge Seq permanently advances that gun's stored Seq, so later honest shots are silently dropped (no ack). Only a modified client can do this to its own gun.
- Bench restoration keeps running if the restoring player leaves (finishes, result stays in the bench). Intended.

## Re-running on the merged build
```powershell
powershell -File build.ps1
powershell -File tools/reliability/sweep.ps1          # handbook + tooltips, PASS/FAIL, about 2 min
powershell -File tools/mp/run-mp.ps1                  # server + two clients, about 10 min, holds the AutoShot lock
powershell -File tools/merge/boot-test.ps1 -FailOnError
```
New pages and items of other streams are picked up automatically (the sweep enumerates the handbook and creative stacks). The MP script uses m4a1, ammo-556 and grenade-frag; if a stream renames them, edit `MpSetup`. Shared files touched: `run.ps1`, `prep-settings.js` (new optional params), `AutoShotRunner.cs` (partial + 2 hook lines), `DEVELOPMENT.md` (one section).
