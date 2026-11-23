# v0.6 gun pack "1915+": phase 2b, mechanics (branch `v06g-mech`)

Phase 2b turns the four new action strings of the gun pack into real mechanics: the lever (Marlin 39A, Marlin 336), the break-open
double (Winchester 21), the double-action revolver (S&W .357) and the en-bloc clip (M1 Garand), plus the Model 70's top-loaded
internal magazine. Everything is server-authoritative; the client predicts and draws first-person clips. Built on `v06g-gunpack`
@56e0478, then merged `v06g-gunpack` @b920c8a (the v0.6 integration with the reliability stream) before writing the handlers, so the
new actions go through the real `ShooterState.AllowAction` flood guard and Playing checks of `HandleAction` / `HandleFire`.

## 1. Design

### Rules in one place
`ModernArsenal/src/Shared/GunActions.cs` holds every rule both sides need (pure, unit-tested):

| Gun | Key | Rule |
|---|---|---|
| Marlin 39A / 336 | `action: "lever"` | `FirearmProps.NeedsCycle` includes the lever: the server's shot interval is max(rpm, `cycleTime`) (0.45 / 0.6 s), the client blocks the trigger for the cycle and plays the `cycle` clip. The tube loads one round per `reloadTime` through the existing shell path (interruptible by firing) and racks after loading an empty tube (`GunActions.RacksAfterEmptyLoad` = pump or lever). The case flies at 40 % of the cycle (lever fully down, `GunActions.LeverCasingAt`). |
| Winchester 21 | `action` / `reloadType` `"break"` | Two barrels fired in turn (semi, 180 rpm), no cycling. The fired hull STAYS in the chamber (stack attribute `ma:spent`). Reload = staged: open 0.5 s (top lever, barrels drop; the ejectors throw out the fired hulls ONLY, recovered now), one shell per 0.6 s up to 2, close 0.4 s. |
| S&W .357 | `action` / `reloadType` `"revolver"`, category stays `pistol` | Double action at the data rpm (160, 0.375 s; no extra trigger delay: the rpm already is the trigger reset, and a delayed shot felt like input lag on paper). Fired cases stay in the cylinder. Reload = staged: crane out 0.45 s, ejector rod 0.6 s (ALL six come out: spent cases recovered, unfired rounds back to the inventory as their own load and case tier), one round per 0.5 s, close 0.4 s. Each shot plays `revolver-shot` (hammer falls, cylinder indexes). |
| Model 70 | `action: "bolt"` + `reloadType: "single"` | Bolt cycle as before (now with its own clips, see 1.4). Reload = staged: bolt open 0.35 s, one round per 0.75 s through the open top, bolt close 0.4 s (chambers the top round). |
| M1 Garand | `reloadType: "enbloc"` (the action stays `semi`) | An 8-round clip goes in only when the rifle is EMPTY. With rounds left a tap of R refuses (hint: "A partly fired clip cannot be topped up: hold R to eject it"); HOLDING R for 0.45 s ejects the partial clip (its rounds go back with their case tiers and load type) and loads a full one (1.7 + 0.5 s). The empty clip pings out with the last shot (sound + the `clip` part flying out); while empty the op rod stays back and the clip is gone. |

Per-round reload times are back in the data (`tools/datagen/gen-v06g.js`): Win 21 0.6 s (2.1 s for both barrels, 1.5 s for one), S&W 0.5 s
(4.45 s for six), Model 70 0.75 s (4.5 s for five). The 2a whole-reload totals (2.4 / 4.2 s) are gone.

### 1.1 Server: staged reload (`Firearms/Server/FirearmServer.Actions.cs`)
`StartReload` decides the load type and whether there is anything to do exactly as before; then `StartMechReload` takes over for the three
staged guns (`GunActions.StagesOf`): stages Open, [Eject], Insert (one round per `reloadTime`), Close, timed from the previous deadline
(no tick drift). At the end of the open, `Extract` takes the spent cases out of `ma:spent` and recovers each through
`CasingRecovery.OnShot` with its own load type and case tier (so a .38 Special case comes back as a .38 case, a worn case one tier
older), and returns the unfired rounds where the action throws them out (revolver always, break-open only on a load-type swap). The
insert stage is the shell bookkeeping (`TakeAmmo` with tiers, `LoadRounds`, `SwapOut` for the bolt gun, creative). Then the close
(`GunEvent.ReloadClosing`, new value 14) and `ReloadDone`.

A fire press (or `CancelReload`) during a staged reload does not fire: it sets `MechFinish`; during Insert the action closes at once,
during Open / Eject the opening (and its extraction) finishes first. Other players hear each stage (`break-open`, `hull-eject`,
`revolver-open`, `revolver-eject`, `round-insert`, `revolver-close`, `bolt-open`, `bolt-close`) through the existing `PlayRemote`.

Spent cases: in `HandleFire` a break-open / revolver shot calls `GunActions.AddSpent` instead of `Casings.OnShot`. The list never holds more
entries than the empty chambers (magSize - loaded), so a refill that bypasses the reload (test kit, creative) cannot grow it. Rimfire
(.22 LR) has no case item, so nothing is ever recovered for the Marlin 39A.

En-bloc (`EnblocReloadGate`, called from the Reload action before `StartReload`): refuses a top-off; with `GunActionPacket.Value == 1`
(the held key) it gives the clip's rounds back (`AmmoUtil.GiveRounds` with the case-tier runs; nothing in creative), empties the gun and
lets the ordinary reload run with `ShooterState.MechExtraSec` (+0.5 s). `MechAfterShot` plays the ping to the others on the last round.

Reliability: no new packet type. Every new path is reached from `HandleFire` / `HandleAction` (Playing check, `AllowAction` 40/s,
try/catch with a Warning), and the new methods catch again with `SafeRun.Warn` (`server.mech`), cancelling the reload on a slip.

### 1.2 Client: prediction and clips (`Firearms/Client/FirearmClient.Actions.cs`)
The client starts the staged reload at once (`StartReloadVisuals` hook): it plays `reloadOpen` for the same open time, then `reloadEject`
(revolver) and the first `shellInsert` on its own clock; every following insert starts on the server's `ShellLoaded` (the existing shell
machinery), the close on `ReloadClosing`, or at once when the player presses the trigger during the inserts (predicted finish). Casing
particles fly at the end of the open (break-open: the fired hulls the stack says are there; revolver: everything, at the rod push).
ADS is blocked while the action is open. The Win 21 fills the right barrel first (`shellInsert`), then the left (`shellInsert2`).

En-bloc input: R with an empty Garand reloads. With rounds left, R starts a hold timer (`GunActions.EnblocHoldMs` 450 ms; the
first press time is kept through key repeat): released early = the hint (minimal HUD text: a dry click), held = the eject-and-reload.
Chosen over a new key because the reserved key list is short (R B N I G V PageUp/Down F8) and "hold reload to drop the mag" is a known
convention; documented in the item tooltip.

### 1.3 View model: what changed in the engine
- `VmClip.Chain` (`"chain": true`): a clip that continues the held pose of the previous stage starts without the 0.15 s cross-fade
  (the cross-fade ADDS the previous clip's last offset, which doubled the open pose for a moment). The open / eject / insert clips also
  use the existing `"hold": true` so the action stays open between stages (server latency between events no longer snaps the gun
  back to the hip).
- `VmGunConfig.EmptyLock` / `EmptyHide` (`"emptyLock"`, `"emptyHide"` per gun): part offsets / hidden parts while the gun is empty and no
  clip moves them. The Garand uses them for the op rod held back and the pinged clip. Mirrored in `tools/shapepreview/viewmodel-emu.js`.
- `BeginShells` / `NextShell` take an optional role (the Win 21's second barrel).
- **Nested parents**: `ViewModelAnimator.ComputePose` resolves parents in passes until every part is done, so any depth works. The
  revolver uses three levels (`shell` -> `cylinder` -> `crane`, and `ejector` -> `cylinder` -> `crane`); no fallback needed.

### 1.4 Clips (written by `tools/shapepreview/v06g-mech-clips.js`)
`config/viewmodel.json` is hand-maintained; the gun-pack clips and the owned keys of the six guns (`parts`, `parents`, `pivots`, `clips`,
`sounds`, `shellPose`, `emptyLock`, `emptyHide`) are written by that script in the file's own layout (the rest of the file is kept byte
for byte; `--check` verifies, `--sheet` renders offline previews through the emulator). It does not touch `sight`, `hip`, `sprint` or
`anchors`.

| Gun | Role -> clip | Motion / sounds |
|---|---|---|
| Marlin 39A / 336 | `cycle`, `pumpRack` -> `lever-cycle-39a` / `-336`; `shellInsert` -> `tube-insert-front` / `tube-insert-gate` | lever +50 deg about the pin, bolt back 1.6 / 2.9 u, right hand follows the loop; `lever-open` 0.08, `lever-close` 0.6. Round into the tube front (39A, gun turned across the body by `shellPose`) or nose-first through the right-side gate (336, gun rolled left); `round-insert`. |
| Win 21 | `reloadOpen` `break-open`, `shellInsert` `break-insert-r`, `shellInsert2` `break-insert-l`, `reloadClose` `break-close` | adapted from `m79-reload`: top lever +70 deg (thumb), barrels -35 deg about the hinge with a bounce, gun turned in so the breech faces the camera; shell from below into the right / left chamber (left hand pinch, rides on the shell anchor); snap shut; `break-open`, `hull-eject`, `round-insert`, `break-close`. Category rack / cycle roles nulled, shotgun `shellPose` zeroed. |
| S&W | `reloadOpen` `revolver-open`, `reloadEject` `revolver-eject`, `shellInsert` `revolver-insert`, `reloadClose` `revolver-close`, `shot` `revolver-shot` | crane -90 deg (cylinder out to the LEFT), muzzle up and the ejector rod 1.3 u back, muzzle down and rounds into the chamber from behind (round parented to the cylinder), crane back; hammer +35 -> 0 at the shot, cylinder indexes 90 deg (the 3-slab cylinder looks the same after 90 deg, so the clip end does not jump). |
| Model 70 | `cycle` `m70-bolt-cycle`, `reloadOpen` `m70-bolt-open`, `shellInsert` `m70-round-insert`, `reloadClose` `m70-bolt-close` | see 1.5; rounds pressed down through the open top (left hand at the `port` anchor); `bolt-open`, `round-insert`, `bolt-close`. |
| Garand | `reloadEmpty` `enbloc-reload`, `reloadTactical` `enbloc-eject-reload`, `enblocPing` `enbloc-ping` | ping: op rod back, empty clip (plates, rounds hidden) flies up and right, `enbloc-ping`; reload: clip from above-right into the well, the right hand thumbs it down (fist over the receiver), op rod slams home 0.5 s after the push (matches the `enbloc-insert` recording); partial: op rod pulled, the clip with its rounds pops out (ping), then the same insert. |

### 1.5 Model 70 bolt handle (checked)
The handle rests drooped +32 deg (rotationX) about the bore axis, which is also the `boltHandle` pivot. `RotateX(-a)` moves a point on the
right side (+Z) up (y' = -z sin(-a) > 0), so the m40a3 clips' -55 deg turns it the RIGHT way, but only to +23 deg above horizontal.
The Model 70 now has its own clips with -90 deg (handle 58 deg up, as on the real gun) and a 3.4 u bolt travel (the model's real
stroke; the m40a3 clips use 6 u). The hand offset for the lifted knob is derived from the knob position: [0, 2.94, -0.66].

## 2. Files and hooks

New: `Shared/GunActions.cs`, `Firearms/Server/FirearmServer.Actions.cs`, `Firearms/Client/FirearmClient.Actions.cs`,
`tests/ModernArsenal.Tests/GunActionsTests.cs`, `tools/shapepreview/v06g-mech-clips.js`, `tools/shapepreview/v06g-mech-sheet.js`,
`tools/shapepreview/autoshot/v06g-mech-shots.js`, `tools/shapepreview/autoshot/v06g-mech-run.ps1`, `docs/lang-keys-v06g-mech.json`.

Hooks in shared files (all marked `v06g-mech`):

| File | Hook |
|---|---|
| `Shared/FirearmProps.cs` | `NeedsCycle` includes the lever; `ReloadsSingly` includes `break` / `revolver`; doc of the action / reload strings |
| `Firearms/Net/FirearmPackets.cs` | `GunEvent.ReloadClosing = 14`; `GunActionPacket.Value` 1 on Reload = eject the partial clip (doc only) |
| `Firearms/Server/ShooterState.cs` | `MechStage`, `MechFinish`, `MechExtraSec`; `CancelReload` resets the stage |
| `Firearms/Server/FirearmServer.cs` | `HandleFire`: a staged reload closes instead of firing; break / revolver keep the case (`AddSpent`); `MechAfterShot` (ping). `HandleAction`: en-bloc gate, `CancelReload` closes a staged reload. `StartReload`: `StartMechReload`, `+ MechExtraSec`. `TickReload`: `TickMechReload`. Rack after an empty tube: pump or lever |
| `Firearms/Client/FirearmClient.cs` | frame `UpdateMech`; ADS blocked while open; trigger during a staged reload; casing delay (lever); no casing at the shot for break / revolver; `MechAfterShot`; reload key (en-bloc hold); `StartReloadVisuals`; timeout / ReloadStart / ShellLoaded / ReloadDone / ReloadClosing / ReloadCancel; observers' casings; Equip / Unequip / Teardown reset; rack for the lever |
| `Firearms/Client/ViewModel/ViewModelAnimator.cs` | chained clips; `EmptyLock` / `EmptyHide`; optional insert role |
| `Firearms/Client/ViewModel/ViewModelConfig.cs` | `VmClip.Chain`; `emptyLock` / `emptyHide` parsing |
| `Firearms/MAItemFirearm.cs` | tooltip: "per round" for the pack's single loaders, one line explaining the action |
| `Debug/Client/AutoShotRunner.cs` | shot key `reloadKey` (`tap` / `hold`): presses the reload key (dev harness only) |
| `tools/shapepreview/viewmodel-emu.js` | `emptyLock` / `emptyHide` mirror |
| `tools/datagen/gen-v06g.js` | per-round reload times (Win 21 0.6, S&W 0.5) |
| `config/viewmodel.json` | the 20 clips and the six guns' owned keys (generated by `v06g-mech-clips.js`) |
| `docs/DESIGN.md` §17 | the "Action strings" bullet replaced by the mechanics |
| `tests/ModernArsenal.Tests/GunPackV06gTests.cs` | the 2a test asserted the pre-2b behaviour (lever not cycling, break / revolver whole-mag); updated |

Part keys renamed in `guns.<id>.parts` (my scope, clip wiring): the loose cartridge of the Marlins, the S&W and the Model 70 is now
`shell` (was `round`), so the derived `shell` anchors (which name `part: "shell"`) ride on it.

## 3. Tests
`GunActionsTests` (15): action keys from data (the S&W stays category `pistol`), staged profiles and their totals (2.1 / 4.45 / 4.5 s),
stage order, lever gating through the real `ShooterState.TryConsumeShot` (a shot 0.2 s after the first is refused, 0.7 s after is
allowed), a lever without cycle time is not gated, break-open plans (spent only / swap pulls the unfired shell / rounds to insert with
a short reserve / creative), spent cases kept per load and tier and cleared, spent never exceeds the empty chambers, defensive parsing,
revolver eject counts (4 spent + 2 unfired, then 6 or the reserve), bolt top-loading keeps the magazine, en-bloc rules (no top-off,
eject allowed when held, ping only on the last of 8 rounds), a partial clip returns its rounds per case tier. Full suite: 458 passed.

## 4. In-game verification (AutoShot, real 1.22.7 client)

Shot list `tools/shapepreview/autoshot/v06g-mech-shots.js`, runner `v06g-mech-run.ps1` (takes `%TEMP%\ma-autoshot.lock`, scratch data path
`%TEMP%\ma-v06g-mech`, releases the lock). SURVIVAL mode with real ammo stacks, so the server takes and returns rounds and recovers cases. One
full run of 89 shots / 343 captures (after the POSES merge, so on the final resting poses), plus a short Win 21 rerun to count the hulls
(their item is `hull-12ga`; the first run counted `casing-*`). Per gun: fire, reload from partial with the real reload key (live frames), fire
again, a fresh gun with one round fired empty, reload from empty (live), fire again, then frozen keyframes of every new clip. No mod
warning or error in the client / server logs; the only exception is the known vanilla `GuiScreenRunningGame.RenderToPrimary` NRE when
AutoShot closes the window (harness exit, also seen in the launchers and gunpack runs).

Counts from the log (`/mashot count`: ammo in the hotbar, recovered cases on the ground; recovery chance is the default 0.8, inventory mode
drops them because the fresh character has no bags):

| Gun | Partial reload | From empty | Cases |
|---|---|---|---|
| Marlin 39A | 3 fired, 3 loaded (40 -> 37) | 1 fired, then 10 loaded before the next shot INTERRUPTED the tube reload (37 -> 27) | none: .22 LR rimfire |
| Marlin 336 | 2 fired, 2 loaded | 6 loaded | 1, then 2 (thrown at the lever cycle) |
| Win 21 | 1 fired: the open ejects 1 hull, 1 kept, 1 loaded (40 -> 39) | 2 loaded | 0 after the shot, **1 after the partial open, 2 after the empty open** (recovered at the open, not at the shot) |
| S&W .357 | 2 fired: **2 spent out, 4 unfired back**, 6 loaded (40 -> 38 = -6 +4) | 1 spent out, 6 loaded | 0 after the shots, 2 after the first eject, 3 after the second |
| Model 70 | 2 fired, 2 loaded | 5 loaded | at the bolt cycle |
| Thompson / BAR | magazine (unchanged) | magazine | per shot |
| Garand | 3 fired, HELD key: **clip ejected, 5 back**, full clip in (40 -> 37) | 8 loaded (after a TAP with 7 left was refused) | per shot |

Server log (`server-debug.log`):
```
mech: eXception386 win21 opened: 1 spent case(s) out (1 to recovery), 0 unfired round(s) back, 1 kept
mech: eXception386 win21 opened: 1 spent case(s) out (1 to recovery), 0 unfired round(s) back, 0 kept
mech: eXception386 sw27 opened: 2 spent case(s) out (2 to recovery), 4 unfired round(s) back, 0 kept
mech: eXception386 sw27 opened: 1 spent case(s) out (1 to recovery), 0 unfired round(s) back, 0 kept
mech: eXception386 garand ejected a partial clip, 5 round(s) back
```

| | |
|---|---|
| S&W partial reload, live (4/40, crane out, muzzle up and rod: 0/44 = four rounds back, 1..6 in, closed) ![](img/v06g-mech/01-sw27-reload-partial.jpg) | Win 21 from empty, live (barrels drop, the hull flies (red, top right), two shells in, snap shut) ![](img/v06g-mech/02-win21-reload-empty.jpg) |
| Garand, R held with 5 left (the clip with its rounds pops out, a new clip is thumbed in, 8/37) ![](img/v06g-mech/03-garand-hold-eject-reload.jpg) | Shots: the Garand's last round (the clip pings out, 60 ms), the Marlin 336 lever cycle (case at 260 ms), the Model 70 bolt (handle up), the S&W ![](img/v06g-mech/04-shots-lever-bolt-ping.jpg) |
| Keyframes: lever cycles, tube inserts (the 39A turned across the body), break open / inserts (the shell shows in the chamber) / close, revolver open / eject / insert / close / shot ![](img/v06g-mech/05-keyframes-lever-break-revolver.jpg) | Keyframes: en-bloc ping, reload, eject-reload; Model 70 bolt cycle / open / insert (round over the open action) / close ![](img/v06g-mech/06-keyframes-m70-garand.jpg) |
| Marlin 336 from empty (rounds through the gate, then the lever rack) ![](img/v06g-mech/07-marlin336-reload-empty.jpg) | Model 70 partial (bolt open, two rounds, bolt closed) ![](img/v06g-mech/08-model70-reload-partial.jpg) |

Offline emulator sheets (first person and a side camera at the keyframes; `node tools/shapepreview/v06g-mech-clips.js --sheet`):
![](img/v06g-mech/emu-win21.jpg) ![](img/v06g-mech/emu-sw27.jpg) ![](img/v06g-mech/emu-garand.jpg) ![](img/v06g-mech/emu-model70.jpg) ![](img/v06g-mech/emu-marlin39a.jpg) ![](img/v06g-mech/emu-marlin336.jpg)

What the captures show, honestly: every mechanism moves the right way and the counts are right. Things that could look better: the right
hand that thumbs the Garand clip in is a large fist close to the camera; the Model 70 bolt hand (like the M40A3's) comes very close to
the camera at the new hip pose; the S&W's swung-out cylinder sits low in the frame while loading; the Marlin levers are partly below the
frame at the hip (the side views confirm the motion). No sound was judged by ear (AutoShot records no audio): the clip events fire the
agreed names (`lever-open/-close`, `round-insert`, `break-open/-close`, `hull-eject`, `revolver-open/-eject/-close`, `bolt-open/-close`,
`enbloc-insert`, `enbloc-ping`).

## 5. Merge with POSES
`v06g-poses` @06bd904 was merged after the clips were written. `viewmodel.json` conflicted on lines only; the resolution takes POSES' file
and re-applies my owned keys with the generator, then `derive-anchors.js --write` and `derive-transforms.js --write` were rerun: anchors and
mount points come out identical in content, and a key-by-key comparison against `v06g-poses` shows no other gun, category, clip or
top-level key changed. The keys did not overlap (POSES: `sight`, `anchors`, `adsDist`, the Win 21 `hip`; mine: `parts`, `parents`, `pivots`,
`clips`, `sounds`, `shellPose`, `emptyLock`, `emptyHide`). My clips have no `space: "eye"` hand keys, so nothing needed re-keying for the
moved sight points; the emulator sheets and the in-game run are on the merged poses. `v06g-mech-clips.js` now writes through
`tools/shapepreview/autoshot/vmjson.js` (the layout derive-anchors writes), so the two scripts no longer reformat each other.

## 6. Known gaps
- Anchors (POSES owns them): the S&W has no `shell` anchor, so the left hand loads the cylinder from fixed offsets of its `gripL`
  anchor. Proposed `derive-anchors.js` SPECS addition: `sw27: { ..., shell: 'round_load' }` (and `model70: { ..., shell: 'round_load' }`):
  the hands then follow the round like the r870 / Marlins.
- The Win 21 shells are only visible while they travel: at rest the `shell_load` cuboids sit fully inside the chambers, so an open
  gun does not show brass heads in the breech. The fired hulls leave as casing particles (no part animation, because a clip cannot
  know which barrel holds a fired hull).
- Per-barrel patterns (right barrel modified, left full) are not modelled; both barrels use the gun's 0.65 in/yd.
- The revolver cylinder does not index while loading (one chamber is animated).
- Revolver cases and Win 21 hulls are recovered at the extraction even if the player cancels the reload right after the open: that
  is correct (the action was opened).
- The Garand clip shows all 8 rounds whenever it has any (no per-round hiding).
- Observers do not see casings for any cycling gun (pre-existing for pump / bolt), nor at a break / revolver extraction.
- The Thompson's open bolt and the BAR keep the existing magazine mechanics (out of scope).
- The Garand thumb hand and the Model 70 bolt hand are large near the camera (see section 4); a dedicated `clipTop` anchor for the Garand
  (palm down over the receiver) would read better than the `chargeR` anchor with a rotation.

## 7. Requests for the anchor / pose owner (not done here)
- `derive-anchors.js` SPECS: `sw27: shell: 'round_load'` and `model70: shell: 'round_load'` (the parts are now keyed `shell`; the anchor
  then rides on the round, as on the Marlins and the r870). The revolver insert clip uses `at: "rest"` offsets until then.
- Optional: a palm-down `clipTop` anchor on the Garand receiver for the en-bloc thumb push.

## 8. Definition of done
- `dotnet build` 0 warnings / 0 errors; `dotnet test`: 458 passed (15 new).
- Generators: `node tools/datagen/gen.js` (the two reload rows), `merge-lang.js` (+7 keys), `v06g-mech-clips.js --check` up to date and
  idempotent with `derive-anchors.js --write`.
- Validators: `validate-json` OK, `validate-refs` 0 errors (128 old warnings), `validate-completeness` 0 errors (22 old warnings; `revolver-cock`
  stays an orphan sound: a double-action revolver does not need a cocking clip); `lang-coverage` fails only on missing translations (expected).
- `build.ps1` OK; `boot-test.ps1 -FailOnError`: 23 guns, errors=0.
- Real client: the AutoShot run above; `tools/reliability/sweep.ps1` (handbook + tooltip sweep on this branch): PASS, 198 handbook pages and 189 tooltips, 0 failed, 0 [Error] lines.

## 9. Proposed README / CHANGELOG text (not applied)

**README, gun pack feature line (replace the "Known gaps" sentence of 2a):**
> - **Real actions for the 1915+ guns**: work the lever of the Marlins after every shot; break the Winchester 21 open (only the fired hulls
>   fly out) and drop in one or two shells; swing out the S&W's cylinder, punch out all six (unfired rounds go back to your bag) and load
>   round by round; the M1 Garand takes a full en-bloc clip only when empty and pings it out with the last shot (hold R to eject a partly
>   fired clip). Fired hulls and revolver cases are recovered when you open the action, not at the shot.

**CHANGELOG, 0.6.0:**
> Added
> - Lever action (Marlin 39A / 336: the lever cycles after every shot, the tube loads round by round and racks after loading from empty).
> - Break-open reload for the Winchester 21 (open, the ejectors throw out only the fired hulls, shell by shell, close), revolver reload for
>   the S&W .357 (cylinder out, ejector throws out all six, unfired rounds go back to the inventory, round by round, close), top-loading for
>   the Model 70 (bolt open, round by round, bolt closed). Firing during one of these reloads closes the action with what is loaded.
> - En-bloc clip for the M1 Garand: reloads only when empty, the clip pings out after the last shot; hold the reload key to eject a partly
>   fired clip (its rounds go back) and load a full one.
> - First-person clips for all of the above (lever, hinge, cylinder and crane, ejector rod, hammer, clip, op rod).
> Changed
> - The Winchester 21 and the S&W reload times are per round again (0.6 s / 0.5 s; 2.1 s for both barrels, 4.45 s for six rounds).
> - Spent hulls of the Winchester 21 and cases of the S&W are recovered at the reload instead of at the shot.

**FAQ:**
> **My Garand will not reload.** A partly fired en-bloc clip cannot be topped up, like on the real rifle. Fire it empty (the clip pings out),
> or hold the reload key for half a second to eject the clip; its rounds go back into your inventory.
