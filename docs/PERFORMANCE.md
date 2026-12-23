# Modern Arsenal: performance baseline

Status: snapshot from 0.500.0-pre.1, mod version now 0.600.0-pre.3 (packet sizes and the 0.5 benchmarks re-checked; the frame-time numbers are from 0.3.0). Numbers marked **measured** come from a run (command given); **derived** come from code constants; **pending** needs a human with the game window (the AutoShot harness starts a real client with a login copy, so it was not run unattended by this workstream, see "How to measure").

## Budgets

| # | Budget | Value | Status |
|---|---|---|---|
| B1 | Client FPS drop while firing an LMG (gore Full) | <= 10 % vs idle | idle/firing frame time **measured once** (gore W1, below); the 4-way matrix is **pending** |
| B2 | Server cost of a shot | <= 0.5 ms per shooter per tick (gun core) | **pending** (needs a live server with a shooter); structure derived below |
| B3 | Network, gun core | <= 300 B per shot | **measured** (protobuf size, test `PacketBudgetTests`): 107 B rifle |
| B4 | Network, shotgun volley (8 pellets) | <= 450 B | **measured**: 318 B |
| B4b | Network, simulated (realistic) shot: launch fx + end-of-flight result | <= 200 B rifle, <= 400 B 9-pellet buckshot | **measured**: 144 B rifle, 393 B 00 buck |
| B5 | Network, gore (`GORE_ARCHITECTURE.md` section 8) | <= 400 B per shot | **measured**: 135 B one hit, 148 B with a sever |
| B6 | Gore particles per rifle body hit (entry + exit spray) | <= 60 (Full) | **counted from the spray code** (`GoreSprayer.Entry/Exit`, 5.56 at distance < 16 blocks, expected values): entry 10 droplets + 4 mist + 3 fine = 17, exit 14 droplets + 6 + 3 mist + 4 fine + 5 jet + 3 gobbets = 35, total about 52 (was 70-90 before the 0.3.0 trim: fewer, 1.4-1.5x bigger droplets, exact counts, bigger mist quads). Headshot, .50 and gib bursts stay under the 150 budget |

## Measured

### Network per shot (xUnit, `tests/ModernArsenal.Tests/PacketBudgetTests.cs`)

Run `"C:\Program Files\dotnet\dotnet.exe" test tests/ModernArsenal.Tests --logger "console;verbosity=detailed"` and read the output lines.

| Packet | Direction | Bytes |
|---|---|---|
| `FirePacket` (aim line + cone, ADS) | client to server | 54 |
| `ShotFxPacket` (1 ray) | server to every client within range + 32 | 54 |
| `HitConfirmPacket` | server to shooter | 4 |
| **Rifle shot total (gun core, hitscan mode)** | | **112** (budget 300: PASS) |
| Realistic mode: `ShotFxPacket` launch (directions, v0, load, seed, wind) + `ShotResultPacket` (end points) | server to clients in range | rifle 144, 00 buck (9 pellets) 393 (budgets 200 / 400: PASS) |
| Shotgun volley, 8 pellets (fire + fx; the pellets come from the shot seed, review-2026-12) | | 223 (budget 450: PASS) |
| `GoreFxPacket`, one hit | server to nearby clients | 135 (sever: 148) (budget 400: PASS) |

Cost scales with the audience: the FX packet goes to every player in range, so a 20-player server with all players inside one range is 54 B x 19 per shot. A held M249 at 750 rpm = 12.5 shots/s, i.e. about 107 B x 12.5 = 1.3 KB/s upstream plus 0.7 KB/s per listener. Protobuf-net framing/channel overhead is not included (a few bytes per message).

### Client frame time (gore W1, AutoShot `hold` probe, 1600x900, 60 fps cap)

From `docs/reports/gore-w1.md`: M249, 4 s held trigger into 5 wolves at 8 blocks (gun jammed after about 24 rounds): 240 frames, **avg 16.6 ms, worst 22.2 ms**; the same without targets: **avg 16.7 ms, worst 22.8 ms**. The 60 fps cap hides the cost: both are at the cap, so the real headroom is unknown. A frame-time probe on an uncapped client (vsync off, `maxFps` unlimited) is the proper way to see a delta. Conclusion for B1: no measurable drop at the cap with gore Full; **verdict PASS (weak evidence)**.

## Derived (from code)

- Server gun tick: `FirearmServer` runs a 50 ms tick that only walks players holding a gun; noise sweeps are throttled to 500 ms per shooter (`FirearmServer.cs`). In hitscan mode hit resolution happens per shot (a `FirePacket`): one block raycast plus a per-entity selection test along the ray (`ShotTracer`/`ShotResolver`).
- Simulated bullets (0.5, the default): every bullet and pellet is a point mass on a server tick list (no entities), integrated in 2 ms steps and collided per 16 ms chord: one block trace per chord and one entity candidate lookup per pellet per tick (`ServerBallistics`, `Flight`). Unit benchmark (`BallisticsBenchmark`): 2800 projectiles (400 rifle bullets + 300 nine-pellet volleys, about 89 000 chords) cost 1.3 ms per 50 ms tick on average, 2.3 us per chord (see `docs/reports/v05-ballistics.md`). In game the VS block ray trace per chord dominates.
- Precise hits (0.5): the model narrow phase runs only for candidates whose box the ray crosses, nearest first: 1-17 us per ray on vanilla bodies, about 27 us per pellet on a polar bear; the pose is evaluated once per creature per tick and shared by all pellets (`docs/reports/v05-hitbox.md`).
- Server gore per shot: budget <= 0.2 ms typical (gore architecture section 8); the element raycast is capped at 150 OBBs per entity and the animator pose is forced only on hit entities.
- Client HUD: 50 ms tick; view model renderer draws one mesh per held gun; caches are keyed by (gun, attachments, camo): bounded by the finite combinations.
- Muzzle light: one dynamic light per shot (`MuzzleLights.cs`); `MuzzleFlashIntensity` scales it.

## Findings

1. ~~Rifle body hit particle count (about 70-90) exceeded the Full budget of 60~~ **Fixed in 0.3.0**: the entry and exit sprays use exact particle counts and fewer, bigger droplets (about 52 per rifle hit, see B6). Distance LOD (x0.5 beyond 16 blocks, x0.25 beyond 48) and gore level Reduced lower it further.
2. Nothing in the packet sizes is a concern. The only scaling risk is the broadcast radius (`range + 32`) times player count on busy servers.
3. The headless boot test shows no per-tick warnings from the mod (`errors=0`).

## How to measure the pending items (about 20 minutes)

All commands from the repo root. Never run these while another game or the dev server is using the same ports; the harness uses its own scratch data folder and never touches `%APPDATA%\VintagestoryData` except to copy `clientsettings.json` (login) into the scratch folder.

1. **Client FPS matrix (B1, B6).** AutoShot has a `hold` + frame-time probe (`docs/reports/gore-w1.md`). Build a shot list from the `gore` preset or write one with an M249 shot: `"hold": 10` gives `perf <name>: N frames, avg X ms, worst Y ms` in `<shots>/autoshot.log`.
   ```powershell
   $T = "$env:TEMP\ma-perf"
   node tools/shapepreview/autoshot/make-shotlist.js $T\list.json $T\shots gore m249
   $env:SHOT_FILTER = "perf"
   powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath $T\vsclient -ShotList $T\list.json -BuildTag perf
   ```
   Run it four times with gore Off and Full (client option `GoreLevel` 0 / 2 in `ModConfig/modernarsenal-client.json` of the scratch data path) and with / without the wall at 20 blocks (idle vs firing). To see a real delta, set `fpsLimit`/vsync off in the scratch `clientsettings.json` (written by `prep-settings.js`; edit it there, not the user's file). B1 passes when `avg(firing)/avg(idle) <= 1.10`.
2. **Server tick (B2).** Start a dedicated server with the release zip (`boot-test.ps1` shows the recipe), join one client, fire a magazine at a target dummy, and read the profiler: `/debug` on the server console (or `Ctrl+F10` in singleplayer), looking at the `FirearmServer`/`ShotResolver` rows; budget <= 0.5 ms per shot per shooter.
3. **Sound/GC.** Watch the GC count in the `/debug` panel while a 30-round dump runs; the mod allocates per shot only in `FirePacket` arrays (a few hundred bytes).

## Regression guard

`PacketBudgetTests` fails when a packet grows past the budgets above (300 B rifle core, 450 B shotgun, 200 / 400 B simulated rifle / buckshot, 250 / 300 B gore hit / sever), so a protocol change that blows the network budget is caught by `tools/release.ps1`.
