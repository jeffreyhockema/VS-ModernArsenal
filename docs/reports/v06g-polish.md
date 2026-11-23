# v0.6 gun pack "1915+": first-person polish of the new clips (branch `v06g-polish`)

This is a visual pass over the first-person clips that v06g-mech added (`tools/shapepreview/v06g-mech-clips.js`). The base is `v06g-gunpack` @f873d9a
(v0.6 integration, the 8 guns, MECH, POSES). The mechanics are unchanged: no gameplay logic, no server or client C#, no data row,
and no clip timing that the code keys on (sound events, the stage and clip durations, the casing moment). What changed is where the gun
and the hands are while a clip plays. Two anchors were added, as MECH asked.

## 1. What changed, per gun

All values live in `tools/shapepreview/v06g-mech-clips.js`. `config/viewmodel.json` is regenerated from it; no generated JSON was edited by hand.

| Gun / clips | Problem (MECH keyframe sheets) | Fix |
|---|---|---|
| Model 70: `m70-bolt-cycle`, `-open`, `-round-insert`, `-close` | At the hip the lifted knob and the right hand filled the lower-right corner. The cause is the geometry: the Model 70's bolt is 3.8 u **behind** its sight point, while the M40A3's is 5.8 u ahead. With the POSES sight point, the knob sat about 0.25 blocks from the eye; on the M40A3 it is about 0.55. | The 90° lift and the 3.4 u travel are kept. While the bolt works, the gun is pushed forward and in (`M70_CYC` = pos [0.2, -0.02, -0.07], rot [7, 6, 4]), and it gets there before the hand reaches the knob (half at 0.12, full from 0.24 to 0.62, back by 1; open: half 0.12, full 0.3). An earlier version used the M40A3 timing (full at 0.3), and in game the hand on its way to the knob still showed low on the right. The action then sits where the M40A3's does: mid-right, with the hand at a normal size. Open and close use the same pose for the bolt work. The loading pose (`M70_PORT` = [0.17, -0.01, -0.07], roll -12 / yaw 10 / pitch 9) rolls the open top towards the eye. The left hand now holds the round itself (anchor `shell`): down to the feed lips (`M70_LIPS`), pressed in, then back up to where the next round appears (`M70_ROUND_FROM`). |
| Garand: `enbloc-reload`, `enbloc-eject-reload` (ping unchanged) | The thumbing hand was a fist turned over the receiver, about 0.3 blocks from the eye. | The rifle comes forward and rolls its receiver top towards the view (`G_TILT` = pos [0.1, 0.03, -0.08], rot [-25, 8, 8]). The clip comes in from above-right in the hand, which is turned palm-down over the receiver (`RPRESS` = [0, -60, 0] about the `chargeR` hand axes, wrist offsets `H_FROM` / `H_LIPS` / `H_IN`). The thumb presses the clip 1.6 u down into the well, holds until 0.62, and then the hand clears to the right (`H_CLEAR`, open hand at the right edge) before the op rod slams home (0.74-0.79, unchanged). The gun bobs at the push and again at the slam. The flying ping clip is untouched. |
| S&W .357: `revolver-eject` (last third), `-insert`, `-close` | The loading pose rolled the gun 65° to the left. The cylinder swings out to the LEFT, so it ended up at the bottom of the frame. | The loading pose (`SW_LOAD` = pos [0.02, 0.02, -0.13], rot [15, -45, -30]) brings the gun to the middle of the view, turned across the body with the muzzle to the right and down 30°. The swung-out cylinder faces the camera and the left hand, and the rounds go in seen from the side. The left hand holds the round (anchor `shell`, turned by `SW_HROT` / `SW_HOFF`, see section 2). The close goes through `SW_SHUT` (muzzle coming back up) and gives a small bump when the cylinder latches. **Eject timing checked**: the casings fly at 45 % of the eject stage (`FirearmClient.Actions.cs`, `sp.Eject * 450` ms). That is exactly when the rod is fully in (rod keys 0.3 to 0.45, muzzle up by 0.3), so the timing reads right and was left alone. |
| Marlin 39A / 336: `lever-cycle-39a`, `-336` | At the hip the lever swung partly below the frame, and in game below the hotbar too. The old gun track dipped the gun down. | The gun now lifts and rolls its underside towards the eye while the lever works (`LEVER_LIFT` = pos [0, 0.045, -0.02], rot [12, 4, 1] at 0.3, 60 % at 0.6, back at 1). The loop and the hand stay in view. The resting pose is unchanged. |
| Win 21: `break-insert-r`, `-l` | Open, eject and close frame well. During the inserts, the left hand and forearm covered the whole breech: the shell comes in from behind, so a hand behind it sits between the eye and the chamber. | Minor change: the hand holds the shell lower, by its base (`W21_HAND` = [-1, -2.5, -0.5] added to every hand key), so the red shell is now seen going into the chamber. Gun poses and timing are unchanged. |

Also changed: `v06g-mech-clips.js --check` now ignores CRLF line endings. With `core.autocrlf` the checkout has CRLF, and `--check` used to report a fresh
checkout as "not up to date". It now compares content only.

## 2. Anchors (`tools/shapepreview/derive-anchors.js`)

The SPECS rows of `sw27` and `model70` gain `shell: 'round_load'`, as MECH asked (section 7 of `v06g-mech.md`). I reran `derive-anchors.js --write` and then the clip
generator, and `--check` passes.

The `shell` anchor style was built for pushing shells up into a tube from below, so it is used as follows:
- **Model 70**: used as is. The hand follows the round from above the open action down to the feed lips.
- **S&W**: the plain anchor holds the round from below and behind, and in every gun pose that showed the cylinder it covered the cylinder.
  I tried six poses and four hand orientations offline. The clip now turns the anchor with a hand-local rotation (`SW_HROT` [-111.9, -32.7, 73.4]) and moves the wrist
  (`SW_HOFF` [-0.95, -0.07, 2.07]). Together they give the pistol support-hand orientation (metacarpals along the bore, back of the hand to the gun's left) with the
  same held point on the case. The values were solved numerically against the emulator's own `orth()` rotation order (scratch solver; the method is in the code comment).

## 3. Proof that nothing else changed

Deep key-by-key diff of `config/viewmodel.json`, `HEAD~` (f873d9a) against this branch:

```
.guns.sw27.anchors.shell
.guns.model70.anchors.shell
.clips.lever-cycle-39a.gun
.clips.lever-cycle-336.gun
.clips.break-insert-r.hands.L
.clips.break-insert-l.hands.L
.clips.revolver-eject.gun
.clips.revolver-eject.hands.L
.clips.revolver-insert.gun
.clips.revolver-insert.parts.shell
.clips.revolver-insert.hands.L
.clips.revolver-close.gun
.clips.revolver-close.hands.L
.clips.m70-bolt-cycle.gun
.clips.m70-bolt-open.gun
.clips.m70-bolt-open.hands.L
.clips.m70-round-insert.gun
.clips.m70-round-insert.hands.L
.clips.m70-bolt-close.gun
.clips.m70-bolt-close.hands.L
.clips.enbloc-reload.gun
.clips.enbloc-reload.hands.R
.clips.enbloc-eject-reload.gun
.clips.enbloc-eject-reload.hands.R
```

- Only the two new `shell` anchors and gun / hand tracks of the pack's own clips changed.
- No other gun's anchors, poses (`sight`, `hip`, `sprint`, `adsDist`), parts, pivots, clip wiring or clips changed. That includes the M40A3 `bolt-cycle`, the `m79-reload` and every category clip.
- No part track changed except `revolver-insert.parts.shell`. That one moved only its start point (`SW_FROM` [-3.5, 2.5, -1], was [-4, 1.5, 0]); its timing is the same.
- No event (sound) key moved, and no `hold` / `chain` flag changed.

## 4. Images (`docs/reports/img/v06g-polish/`)

Offline (the view-model emulator, the same math as `ViewModelAnimator`). BEFORE = f873d9a on top, AFTER = this branch below, at the same keyframes:

| File | Shows |
|---|---|
| `emu-model70.jpg` | hip, bolt cycle 0.2 / 0.3 / 0.45 / 0.7, open 0.45 / 1, insert 0.3 / 0.58, close 0.3 / 0.6 |
| `emu-garand.jpg` | hip, ping 0.1 / 0.3 (empty), reload 0.2 / 0.45 / 0.6 / 0.7 / 0.8, eject-reload 0.15 / 0.5 |
| `emu-sw27.jpg` | hip, open 0.5 / 1, eject 0.3 / 0.5 / 0.9, insert 0.2 / 0.45 / 0.6, close 0.3 / 0.7 |
| `emu-levers.jpg` | Marlin 39A and 336: hip, lever cycle 0.2 / 0.4 / 0.6 |
| `emu-win21.jpg` | hip, break-open 0.3 / 0.7 / 1, insert right 0.2 / 0.45, left 0.45, close 0.3 / 0.6 |

In game (real 1.22.7 client, AutoShot frozen keyframes, 1280x720, `v06g-polish-run.ps1`, after state). For the before state, use the MECH sheets
`../img/v06g-mech/05-keyframes-lever-break-revolver.jpg` and `06-keyframes-m70-garand.jpg`. They show the same keyframes, but see the capture note below.

| File | Shows |
|---|---|
| `ingame-model70.jpg` | hip, bolt cycle 0.2 / 0.3 / 0.45 / 0.7, open 0.45 / 1, insert 0.3 / 0.58, close 0.3 / 0.6. The hand works the knob mid-right, and nothing fills the corner any more. |
| `ingame-garand.jpg` | hip, ping 0.1 / 0.3, reload 0.2 (clip in hand above-right) / 0.45 (pressed onto the receiver) / 0.6 (in, hand holding) / 0.7 (hand cleared to the right, op rod still back) / 0.8 (op rod home), eject-reload 0.15 (clip pops) / 0.5 |
| `ingame-sw27.jpg` | hip, open 0.5 / 1, eject 0.3 / 0.45 (rod in: the casing moment) / 0.9, insert 0.2 / 0.45 / 0.6 (gun across the body in mid-view, left hand bringing the round to the cylinder), close 0.3 / 0.7 |
| `ingame-levers-win21.jpg` | Marlin 39A and 336: hip and lever cycle 0.2 / 0.4 / 0.6 (the lever loop is in view above the hotbar); Win 21: hip, open 0.3 / 0.7 / 1, inserts (the red shell going into the chamber), close |

I looked at every capture: three runs of 23 shots each (49, 134 and 136 captures; the first two were discarded, see the note).

**Capture note (an AutoShot artifact).** A frozen clip starts with the arms' 0.15 s cross-fade from the previous hands (`ArmsRig.ClipChanged`), and for an
unchained clip also with the gun's cross-fade. Each `clipT` capture only advances about 3 frames. So **the first keyframe of every clip** shows the hands still on their
way from the previous shot. My first run showed the S&W insert 0.2 with no left hand; the MECH sheets have the same artifact. `v06g-polish-shots.js` now
captures five lead-in frames 0.01 apart before the first keyframe (throwaway files). Repeating the same t does not work: a second capture under the same
name fails with "file in use".

Client logs: no `[Error]` line and no Modern Arsenal warning. The only exception is the known vanilla `GuiScreenRunningGame.RenderToPrimary` NRE when
AutoShot closes the window.

## 5. Checks

- Generators: `node tools/shapepreview/v06g-mech-clips.js` (20 clips, 6 guns), then `derive-anchors.js --write` and `v06g-mech-clips.js --check`: up to date (also with a CRLF copy).
- Validators: `validate-json` OK; `validate-refs` 0 errors (the same 128 warnings); `validate-completeness` 0 errors (the same 22 warnings); `lang-coverage`
  fails only on the known untranslated / formatting keys (no lang file touched).
- `dotnet test`: 458 / 458. `build.ps1`: 0 warnings, 0 errors. `boot-test.ps1 -FailOnError`: 23 guns, errors=0, exit 0. All rerun on the final state.
- `tools/reliability/sweep.ps1` (own work dir `%TEMP%\ma-v06g-polish-sweep`): handbook 198 pages and tooltips 189, 0 failed, 0 `[Error]` lines, **PASS**.
- AutoShot lock: taken by the runners, released after each run (three keyframe runs and the sweep); the scratch login copies were removed.

## 6. Tools added

- `tools/shapepreview/autoshot/v06g-polish-shots.js`: frozen keyframes plus a hip shot per gun, in the same style as `v06g-mech-shots.js`.
- `tools/shapepreview/autoshot/v06g-polish-run.ps1`: the runner. It takes `%TEMP%\ma-autoshot.lock`, uses the scratch data path `%TEMP%\ma-v06g-polish`, and releases the lock afterwards.

## 7. Known limits and judgement calls

- **Model 70**: the gun travels 0.2 blocks forward during each bolt cycle, which is a large move. It is the game convention that makes the action read: the
  M40A3's bolt simply sits that far out at rest. The alternative would be a different hip pose for the Model 70, but poses belong to POSES and the hip was tuned for the sights.
- **Garand**: there is no dedicated "thumb press" hand pose. Adding one would change `arms.poses`, which every gun shares. The press is therefore a palm-down `pinch` hand over the clip,
  and the thumb itself is hard to see. It reads as "hand presses the clip in", not as an exact M1 thumb technique.
- **S&W**: the round is small next to the hand. In the close-up it is visible going into the chamber, but the fingers cover part of it. Seen from behind, any
  hand holding the round covers the cylinder, which is why the gun is turned across the body.
- **Win 21**: as in MECH, the hand jumps from off-screen at the end of the last insert (the "away" key) to the forend at the start of `break-close`. The jump is off-frame and existed before.
- **Lever**: the lift happens on every shot. On the 39A it is quick (0.45 s cycle, lift by 0.13 s).
