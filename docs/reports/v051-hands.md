# v0.510: the first-person left wrist of the Marlin 39A (and 336)

Branch `v051-hands`, from `v051-integration` @400eed5. User report: "the left arm position in first person mode for the .22 looks
weird. The wrist is at a weird angle." The .22 is the Marlin 39A, now the starting gun, so it is the first view model a new player sees.

Scope: the support-hand anchor `guns.<id>.anchors.gripL` of the hunting guns. Data and generator only: no C#, no model, no clip, no pose.

## 1. Cause

`gripL` comes from `tools/shapepreview/derive-anchors.js` (`S.guardL`, the left hand under a handguard, shared by every long gun).
Its hand frame points the metacarpals forward, right and **down** (`x` = [0.60, -0.62, 0.50]) with the back of the hand down-left.
The rig's left forearm, however, rises to the forend from the lower left: in the gun frame it runs about [0.72, **+0.41**, 0.56] at the
hip and [0.80, +0.56, 0.22] at ADS (the arm is nearly straight, stretch 1.17). So the knuckles pointed down while the forearm pointed
up and the wrist took up the difference. Measured with `arms-emu.js` (the angle between the forearm bone and the hand bone, split into
flexion / extension and ulnar / radial deviation):

| Marlin 39A | wrist bend | extension | ulnar deviation |
|---|---|---|---|
| hip | 63 deg | 44 | 34 |
| ADS | 76 deg | 31 | **55** |
| lever cycle (t 0.3) | 75 deg | 46 | 40 |
| unjam (t 0.38) | 43 deg | 36 | 20 |

A real wrist reaches about 30-35 deg of ulnar deviation, so the ADS hold was past the anatomical limit, and at the hip the hand hung
from the left side of the forend with its knuckles turned down (in game: a dark glove block hooked over the forend, the forearm meeting
it at a sharp corner). The Marlin 336, Win 21 and Model 70 had the same numbers (63-79 deg), as did the shared `guardL` guns
(M4A1 62 / 104, Garand 62 / 97): it is the shared default orientation, not a 39A-specific number. The grip point, the IK pole and the
`forendL` fingers were not the cause: moving the hold point changed the bend by a few degrees only, and the fingers do not affect the wrist.

## 2. Fix

A new orientation `HUNT_L` for the support hand of the two Marlins (hold point `at` and pose `forendL` unchanged):
- `x` [0.856, 0.151, 0.494]: the metacarpals run along the forearm (forward, slightly up, to the right across the forend, 31 deg off
  the bore, so the forend still lies diagonally across the palm and the fingers wrap its far side);
- `y` [0.47, -0.627, -0.622]: the back of the hand faces down-left, the palm cups the forend from below and to the left, turned
  29 deg towards the shooter (that turn is what lets the wrist straighten while the forearm comes from behind and below);
- `rAxis` [1, 0, 0]: new `solveAt` option. The palm distance `r` defaults to the held part's half extent along the back-of-hand
  direction; with `y` tilted towards the muzzle that counted the forend's **length** and pushed the hand 1-2 u off the forend (a
  visible gap). `rAxis` measures the half extent across the forend only. Specs without `rAxis` are unchanged.

Chosen by a grid search over the hand frame (rise, yaw, roll) with the wrist bend at hip / ADS / half ADS / lever cycle as the cost and
two constraints (the forend at least 30 deg across the palm so the fingers wrap; the palm within 30 deg of facing the forend), then
judged visually from the eye, from the left, from the right and from below.

| Marlin 39A | before | after |
|---|---|---|
| hip | 63 (44 ext / 34 uln) | **14** (13 ext / 4 uln) |
| ADS | 76 (31 / 55) | **25** (4 / 25) |
| lever cycle t 0.3 / 0.6 | 75 / 70 | **24 / 20** |
| unjam t 0.38 | 43 | **16** |
| sprint | 23 | 41 (radial) |
| left-arm stretch hip / ADS | 1.17 / 1.14 | 1.15 / 1.10 |

The Marlin 336 gives the same numbers (14 / 25 / 24 / 13 / 40). The tube reload (`tube-insert-front`) and the 336's gate reload hold
the left hand on the `shell` / `recvL` anchors, which are unchanged; only their blend in and out of `gripL` differs.

### Win 21 and Model 70: not changed
`HUNT_L` gave the same wrist improvement on them (hip 19-21 deg, ADS 26-27, was 65-79), but their forend top sits close to the bore
line, so the wrapped fingertips rose above the barrels (Win 21) / the forend (Model 70) just right of the front sight at ADS and stood
out of the gun's silhouette at the hip (see `v051-hands-rejected-*.jpg`, bottom rows). Lower hold points (`at` y 0.0-0.1) and
palm-up rolls (-15 to -40 deg) did not keep the fingertips down. That is a regression of the ADS clutter fixed in v06p-ads / v06p-hands-a,
so both keep their v06p-hands-a hand; the fix is Marlin-only. The r870 / SPAS-12 (same `forendL` pose, own rows) were not touched.

## 3. Files
- `tools/shapepreview/derive-anchors.js`: `solveAt` option `rAxis`; the `HUNT_L` block after the v06p-ads block (marked `v051-hands`).
- `ModernArsenal/assets/modernarsenal/config/viewmodel.json` (generated): `guns.marlin39a.anchors.gripL` and `guns.marlin336.anchors.gripL`,
  nothing else (the full `release.ps1` chain reproduces the file; key-by-key diff: those two lines).
- `tools/shapepreview/autoshot/v051-hands-shots.js`, `v051-hands-run.ps1` (new): the in-game shot list (hip, hip looking down, four walk
  bob phases, ADS, sprint, three fired frames, the cycle / reload / unjam clips at three phases after 5 lead-in frames, for the 39A, 336,
  Win 21 and Model 70) and its lock-taking runner (`-Tag before|after`, scratch data path `%TEMP%\ma-v051-hands`).
- `CHANGELOG.md` (0.510.0-pre.1, Changed), `docs/reports/README.md` (index row), this report.

## 4. Evidence (`docs/reports/img/`)
Real client (AutoShot, 1280x720, before = `v051-integration` @400eed5, after = this branch), each sheet before on top, after below:

| File | Shows |
|---|---|
| `v051-hands-game-marlin39a-closeup.jpg` | 39A hip, hip looking down, ADS, sprint, cropped to the left hand: the best single comparison |
| `v051-hands-game-marlin39a.jpg` | 39A hip, walk (two bob phases), ADS, firing (flash frame), lever cycle t 0.45, tube reload t 0.5, unjam t 0.38 |
| `v051-hands-game-marlin336.jpg` | 336 hip, walk, ADS, firing, lever cycle, gate reload, unjam |
| `v051-hands-rejected-win21.jpg`, `v051-hands-rejected-model70.jpg` | hip, ADS, hip looking down; bottom = `HUNT_L` applied (rejected: fingertips above the gun line right of the front sight) |
| `v051-hands-emu-marlins.jpg` | emulator, 39A and 336: hip and ADS with the wrist bend, eye zoom, left and right close-ups |

The before captures show the first-join tip text over the upper half of the screen (the onboarding tip; it was not shown again in the
after run). The full capture sets (135 frames each) are in `%TEMP%\ma-v051-hands\shots-before` / `shots-after` on this machine (not in git).

## 5. Still imperfect
- **Sprint**: the gun swings down-left in the sprint pose and the wrist deviates 40 deg radially (was 23 deg total). A single anchor
  cannot serve both ADS (needs the hand turned one way) and sprint (the other); the hip and ADS states won. It does not read as broken
  in the sprint captures (the hand is low and moving), but a per-pose support anchor would fix it.
- **ADS**: the left thumb (forendL, laid forward) shows as a small skin-coloured patch left of the forend below the rear sight, where
  the old hold showed a larger dark knuckle block. Not in the sight line.
- **Palm visible**: with the hand turned towards the shooter, a strip of the coyote palm shows between the fingers and the forend at the
  hip. It reads as a hand under the forend, but it is a different look from before.
- **Win 21, Model 70 and the other `guardL` guns** (M4A1, AK-47, Garand, M40A3, r870, ...) keep the old orientation and its 60-100 deg
  wrist bend. The same method applies per gun, but each needs its own finger check against its sight line.
- **Harness**: both AutoShot runs ended with a vanilla `NullReferenceException` in `GuiScreenRunningGame.RenderToPrimary` at the soft exit,
  after all 135 captures were written (`client-crash.log`); it does not affect the captures.

## 6. Checks
- `tools/release.ps1` (full generator chain): every generator and validator up to `validate: translations` PASS; it fails there as
  expected (de/fr/... missing the new 0.510 keys). Re-running it leaves only the two `gripL` lines changed: the chain is a fixed point.
- `dotnet test tests/ModernArsenal.Tests`: 624 passed, 0 failed.
- `build.ps1`: build succeeded, `dist/modernarsenal_0.510.0-pre.1.zip` (8820 KB).
- `tools/merge/boot-test.ps1 -FailOnError`: `errors=0`.
- AutoShot lock `%TEMP%\ma-autoshot.lock` taken and released by the runner; the scratch login copy was removed after each run.
