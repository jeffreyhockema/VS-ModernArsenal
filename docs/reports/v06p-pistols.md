# v0.6 polish: pistol hand placement and the S&W Model 27 fire pose (v06p-pistols)

User feedback after testing 0.600.0-pre.1:
1. "The M1911A1 pistol seems to be held in just the right position. The Desert Eagle seems a bit too close and a bit too far down and right. The M9 seems a bit too high up and too far away. [...] Can we make sure the hands are in about the same place for each of the pistols, no matter the size of the gun?"
2. "When you click to fire the .357 Magnum, the right thumb and index finger on the right hand stick out. The fingers probably shouldn't move, like with the other pistols."

Status: both fixed. Branch `v06p-pistols`.
- **Task A:** the hip and sprint poses now place every pistol by its firing hand instead of its sight. All four pistols (M1911A1, M9, Desert Eagle, S&W Model 27) hold the firing hand on the same view-space spot as the M1911A1, to 0.000 cm in the emulator. ADS is unchanged (byte-identical matrices).
- **Task B:** the revolver's "shot" clip no longer switches the firing hand to the rifle's trigger-off pose. During reloads, inspect and sprint, every pistol now uses its own trigger-off pose: the thumb stays along the frame, and the index stays off the trigger.
- **Long guns:** all 21 non-pistol view-model entries are unaffected. Their gun, part and arm-bone matrices are identical before and after, over hip, ADS, sprint, kick and every clip role at 3 times.

## 1. Cause

### Task A: guns placed by the sight
`ViewModelAnimator.ComputePose` builds `M = T(pose.pos) · R · ... · S(scale) · T(-sight)`. The category pose (`categories.pistol.hip.pos`) is the eye-space position of the gun's **sight**, so every pistol's sight lands on the same spot. The grip then sits wherever the gun's own geometry puts it relative to the sight:

| Gun | sight (shape u) | gripR wrist (shape u) | wrist - sight | vs M1911 |
|---|---|---|---|---|
| M1911A1 | [3.7, 4.94, 8] | [-0.356, 1.936, 7.747] | [-4.06, -3.00, -0.25] | reference |
| M9 | [2.0, 5.05, 8] | [-0.268, 1.839, 7.847] | [-2.27, -3.21, -0.15] | grip 1.8 u (3 cm at scale 0.55) further forward |
| Desert Eagle | [5.5, 5.53, 8] | [0.27, 2.177, 7.947] | [-5.23, -3.35, -0.05] | grip 1.2 u further back, 0.35 u lower |
| S&W Model 27 | [3.7, 5.36, 8] | [-0.096, 1.376, 7.747] | [-3.80, -3.98, -0.25] | grip 1 u lower |

In view space, the firing hand's palm centre at the hip pose sat (emulator, `tools/shapepreview/pistol-hands.js` on the base commit):

| Gun | right, up, forward (cm) | screen px (1600×900) | offset from the M1911 |
|---|---|---|---|
| M1911A1 | 15.25, -12.79, 31.33 | 1230, 810 | - |
| M9 | 14.68, -13.15, **37.49** | 1146, 760 | **6.2 cm further away**, so higher and more to the left on screen (84 px left, 50 px up) |
| Desert Eagle | **16.63, -14.15, 27.53** | 1334, 904 | **4.3 cm closer, lower and to the right** (104 px right, 94 px down) |
| S&W Model 27 | 15.30, **-15.77**, 32.36 | 1218, 880 | 3.2 cm lower (70 px down) |

This is exactly the user's description: the Deagle was "too close, too far down and right", and the M9 "too high and too far away". The v06g-pistolfp pass tuned the category pose on the M1911 and never corrected for gun size.

### Task B: the revolver's shot clip
The other pistols fire with only the recoil spring (`ViewModelAnimator.Kick`). The S&W Model 27 also plays the clip `revolver-shot` (hammer falls, cylinder indexes; `FirearmClient.Actions`: `VmAnim.Play("shot", ...)`). That clip has no hand tracks, so `ArmsSolver.DefaultPose` gave the resting right hand the pose it gives during **any** clip: `triggerOff`. That is the rifle grip with the index straight along the receiver. It is based on the rifle `grip` thumb `[20, 55, -40, 30]`, which is the thumb v06g-pistolfp found poking about 4 cm out to the left of a slim pistol frame. So at every shot:
- the index left the trigger and straightened;
- the thumb jumped out to the left of the frame;
- `Arms.ClipChanged()` started a 0.15 s hand cross-fade from a snapshot taken just before the shot. The hands lagged the recoil kick, because the snapshot does not move with the kicking gun.

The same `triggerOff` thumb also showed on **every** pistol during the reload, unjam and inspect clips and while sprinting. The user did not mention it, but it is the same defect.

## 2. Changes

### Task A: hand-normalized hip pose (`hipAlign`)
- New `categories.pistol."hipAlign": "m1911"` in `config/viewmodel.json`. The pose `pos` values are unchanged.
- New pure helper `Firearms/Client/ViewModel/HipGripAlign.cs`, with unit tests. For each gun, the point the hip and sprint poses place is:
  - `hipPoint = hand - (refHand - refSight)`, in shape units;
  - `hand` = the palm centre of the gun's `gripR` anchor: wrist `pos` + `x` (towards the knuckles) · 1.65 · handScale, half way to the knuckles;
  - so each gun is placed such that its firing hand lands where the M1911's does.
  - I used the palm centre rather than the wrist because it also absorbs the revolver's steeper grip rake: with the wrist, the S&W's knuckles were 15 px higher.
- ADS stays exact:
  - `HipGripAlign.Blend` blends the placed point from `hipPoint` to the real sight with the same ADS weight the pose position uses;
  - at full ADS the gun is placed by its sight exactly as before (`adsDist`, `sight`, `sightHeight` and optics are untouched).
- Derived automatically from the anchors (`derive-anchors.js`), so a new pistol gets it for free. A gun can opt out with `"hipAlign": null`.
- **Code:**
  - `ViewModelConfig` resolves `HipPoint` once per gun at load (`ResolveHipPoint`) and reports a bad reference once.
  - `ViewModelAnimator.ComputePose` uses the blended point in place of `set.Sight`, both for the final translation and for the animation pivot. Clip, kick and bayonet rotations therefore still pivot about the same point on the gun.
  - Long guns have no `hipAlign`, so `Blend` returns `set.Sight` itself: same floats, same matrices.
  - No allocation per frame.
- **Mirrored** in `tools/shapepreview/viewmodel-emu.js` (`hipPoint()`, `evaluate`).
- **Note:**
  - The per-gun hip used to depend on a mounted optic's sight height: the gun moved down at the hip when an optic raised the sight.
  - With `hipAlign`, the hip hand position no longer depends on the sight at all. No pistol has an optic mount today, so this changes nothing now.

### Task B: fingers stay on the grip
- **`arms.poses.pistolTrigger."off": "pistolTriggerOff"`** (new pose key `off`, not inherited through `base`):
  - `ArmsConfig.OffPose(name)` gives the trigger-off variant of a grip pose, with `triggerOff` as the default (rifles unchanged).
  - New pose `pistolTriggerOff = { base: pistolTrigger, index: [6, 10, 6, -2] }`: the pistol thumb along the frame, the index off the trigger along the frame (as `triggerOff`).
  - `ArmsSolver.DefaultPose` (a clip without a right-hand track) and the sprint blend use it.
- **Clip flag `"grip": true`** (`VmClip.Grip`), set on `revolver-shot` by `tools/shapepreview/v06g-mech-clips.js`:
  - the hands ignore the clip: rest grip, rest finger pose with the trigger finger **on**, as with the other pistols;
  - `ViewModelAnimator.Play` / `StopClip` / the clip end do not call `Arms.ClipChanged()` for it, so there is no stale cross-fade, and the hands follow the kick like the other pistols;
  - the hammer and cylinder still animate;
  - mirrored in `arms-emu.js` and `viewmodel-emu.js`.
- I checked the reload clips (`pistol-empty`, `pistol-tactical`, `unjam-pistol`, `revolver-open/eject/insert/close`) and `inspect-pistol`:
  - none of them has a right-hand track;
  - they all used `triggerOff`, and all now use `pistolTriggerOff`;
  - the `firemode` clip names `trigger` / `selector` explicitly, but pistols have a single fire mode, so it never plays for them.

## 3. Numbers after (emulator, `node tools/shapepreview/pistol-hands.js`)

| Gun | pose | R palm (cm: right, up, forward) | px | L palm (cm) | px | dR vs M1911 |
|---|---|---|---|---|---|---|
| M1911A1 | hip | 15.25, -12.79, 31.33 | 1230, 810 | 12.18, -12.93, 30.02 | 1158, 830 | 0 |
| M9 | hip | 15.25, -12.79, 31.33 | 1230, 810 | 11.39, -12.43, 29.95 | 1136, 817 | 0.000 cm |
| Desert Eagle | hip | 15.25, -12.79, 31.33 | 1230, 810 | 11.26, -14.06, 28.52 | 1149, 886 | 0.000 cm |
| S&W Model 27 | hip | 15.25, -12.79, 31.33 | 1230, 810 | 12.79, -13.52, 30.20 | 1174, 845 | 0.000 cm |
| M1911A1 | sprint | 16.37, -20.45, 34.23 | 1222, 978 | 13.69, -21.45, 32.49 | 1172, 1033 | 0 |
| M9 / Deagle / S&W | sprint | 16.37, -20.45, 34.23 | 1222, 978 | within 1.0 / 2.0 / 0.6 cm of the M1911's | | 0.000 cm |
| all | ADS | unchanged (identical to before, per gun) | | | | n/a |

Notes on these numbers:
- **Firing hand:** identical to 0.01 mm at hip and sprint (the tool exits 1 above 0.1 cm).
- **Support hand:** it follows each gun's own `gripL` anchor (derived from the grip's shape), so it differs by up to 1.8 cm (the Deagle's taller grip puts it lower). That is the real grip geometry, so I kept it.
- **No arm stretch:** K = 1.00 for every hand, pose and gun.
- **Revolver wrist and knuckles:** the S&W's wrist and knuckles land within 10 / 7 px of the M1911's; its grip is raked a little more.
- **Before/after proof:**
  - `PistolHipAlignTests.EveryPistolHoldsItsFiringHandWhereTheM1911Does` checks the same thing in C# (< 1e-4 blocks, the same matrix chain as `ComputePose`) for every gun of category `pistol` found in `itemtypes/gun`;
  - `WithoutAlignmentTheM9AndDeagleHandsWereCentimetresOff` documents the old error (> 3 cm).

**Long guns unaffected (emulator dump, scratch script):**
- What was compared: gun matrix, part matrices and all 34 arm-bone matrices of all 25 `guns.*` entries, over hip / ADS / half ADS / sprint / kick plus every clip role at t 0.1 / 0.5 / 0.9. Base commit 1d65641 against this branch.
- Result: **identical for all 21 non-pistol entries** (mp5, ump45, m4a1, ak47, scarh, r870, spas12, m40a3, barrett, m249, rpg7, m79, both grenades, and the 7 pack long guns).
- M1911A1: the gun matrices are identical everywhere, as the reference. Only its right thumb changed, during sprint and clips (`pistolTriggerOff`).
- The ADS gun and arm matrices of all four pistols are identical.
- `viewmodel.json` diff:
  - `categories.pistol.hipAlign`;
  - the two pose entries;
  - `clips.revolver-shot.grip`;
  - the two `_doc` strings.
  - No `guns.*` entry changed. `derive-anchors.js` reproduces the committed anchors, and `v06g-mech-clips.js --check` is up to date.

## 4. In-game verification (AutoShot)
**Runs:**
- Shot list `tools/shapepreview/autoshot/v06p-pistols-shots.js`, at 1280×720 on the scratch data path `%TEMP%\ma-v06p-pistols\vsclient`.
- I took the `%TEMP%\ma-autoshot.lock` lock and released it on every run. The login copy was removed afterwards.
- BEFORE = the base commit 1d65641, built from a temporary detached worktree. AFTER = this branch.
- Two full runs of 116 captures each, plus two short runs that added the ADS shot (16 captures each). Every frame was looked at.
- Per pistol: hip, sprint, ADS, a real shot at hip and at ADS (8 frames, 2 render frames apart, from the shot frame), the reload clip (warm-up lead-ins + keyframes), inspect at t 0.3 / 0.6, and for the S&W the frozen `revolver-shot` clip.

Images in `docs/reports/img/v06p-pistols/`:

| File | Shows |
|---|---|
| `01-hip-sprint.jpg` | Hip and sprint, BEFORE / AFTER, all four pistols, full frames. At the hip the hands sit mostly behind the hotbar (the v06g-pistolfp height). AFTER: the M9 comes down and right, the Deagle up and left (it was hidden behind the HUD), and the S&W up. They all now match the M1911. |
| `02-hip-hands-crop.jpg` | Hip, cropped on the hand area: BEFORE row and AFTER row. AFTER: the tops of the hands show at the same height and place for all four guns. |
| `03-ads.jpg` | ADS BEFORE / AFTER: identical. A pixel difference of the gun area shows only the fading key-hint text. |
| `04-sw27-fire.jpg` | **Task B.** S&W shot frames f1 / f3 / f5 at the hip and at ADS, with the M1911 for reference. BEFORE, at ADS: the right thumb sticks out to the left of the frame and the index to the right, from the frame after the shot (this is the user's report). AFTER: the hands stay closed on the grip through the shot, like the M1911's. The hammer and cylinder still move. A white "+" on some AFTER ADS frames is the mod's hit-marker flash (the round hit the ground at a different spot in that run), not a crosshair change. |
| `05-reload-inspect.jpg` | AFTER: reload (t 0.5 / 0.86), revolver open / insert, inspect 0.3 / 0.6 for all four, plus BEFORE / AFTER rows for the S&W open, S&W and Deagle inspect, and the frozen S&W shot clip. Every frame stays on screen; nothing broke from the moved rest pose. |
| `06-emu-hip-sprint.jpg`, `06-emu-ads.jpg` | Emulator, the same as 01 / 03, with no HUD (the hands fully visible). |
| `06-emu-sw27-shot.jpg`, `06-emu-clips-rhand.jpg` | Emulator "eye zoom" (a 16° camera from the eye on the grip): BEFORE, the flat thumb block and the straight index of `triggerOff` at the shot and during the S&W open / inspect; AFTER, the thumb lies along the frame. |

**Limits of the in-game check:**
- At the hip the user's chosen height keeps most of the hands behind the hotbar, so the hip comparison in game is the hand tops plus the gun position. The emulator (same math) shows the full hands.
- I looked at the reload / inspect thumb in game only at the hip framing. It is small there; the eye-zoom emulator frames show it clearly.

## 5. Files
- **New:**
  - `ModernArsenal/src/Firearms/Client/ViewModel/HipGripAlign.cs`
  - `tests/ModernArsenal.Tests/PistolHipAlignTests.cs` (10 tests)
  - `tools/shapepreview/pistol-hands.js` (hand-position check, exit 1 on a mismatch)
  - `tools/shapepreview/autoshot/v06p-pistols-shots.js` (shot list)
  - `docs/reports/img/v06p-pistols/*`
- **Shared code, hooks marked `v06p-pistols`:**
  - `ViewModelConfig.cs`: `HipAlign` / `HipPoint`, `ResolveHipPoint`, `VmClip.Grip`, `FromJson` for tests;
  - `ViewModelAnimator.cs`: placed point; no `ClipChanged` for grip clips;
  - `ArmsConfig.cs`: `VmHandPose.Off`, `OffPose`;
  - `ArmsRig.cs`: `handClip`, off pose in `DefaultPose` and the sprint blend.
- **Data and tools:**
  - `config/viewmodel.json`;
  - `tools/shapepreview/viewmodel-emu.js`, `arms-emu.js` (mirrors);
  - `tools/shapepreview/v06g-mech-clips.js` (the `grip` flag on `revShot`, and `grip` in the written keys).
- **Not touched:** the pack guns' models, anchors and other clips, `derive-anchors.js`, and every non-pistol entry.

## 6. Checks
- **`dotnet test`:** 468 / 468 pass (10 new in `PistolHipAlignTests`).
- **`build.ps1`:** 0 warnings, 0 errors.
- **`boot-test.ps1 -FailOnError`:** `errors=0`.
- **Validators:** the same counts as the base commit 1d65641:
  - `validate-json`: OK;
  - `validate-refs`: 0 errors / 128 warnings;
  - `validate-completeness`: 0 errors / 22 warnings;
  - `lang-coverage`: 0 / 0.
- **Generators:**
  - `v06g-mech-clips.js --check`: up to date;
  - `derive-anchors.js`: reproduces the committed anchors of all four pistols;
  - `pistol-hands.js`: exit 0.
- **Handbook sweep:** not run, because nothing shown in the handbook changed.

## 7. Notes for wave 2 / open points
- **The S&W Model 27 rest pose moved:** 3 cm up and 1 cm closer, like the others onto the M1911's hand spot.
  - Its reload clips (`revolver-*`, `SW_LOAD` etc. in `v06g-mech-clips.js`) are gun-local offsets from the hip, so the loading pose moved with it.
  - The emulator and in-game frames still read correctly (section 4).
  - The wave-2 hand/animation agent for the sw27 should tune from this new rest pose.
- **A new pistol** gets the normalization automatically once `derive-anchors.js` gives it a `gripR` anchor. The reference is the M1911A1. If the M1911's model or anchors change, every pistol follows it.
- **`.mavm sight` edits on a pistol** no longer move the hip pose, only ADS. `.mavm hip` works as before, for the whole category.
- **Clip authors:** a clip that only moves gun parts while the gun keeps firing can use `"grip": true`. A pistol-like grip pose can name its trigger-off variant with `"off"`.

## 8. Proposed CHANGELOG lines (for the integration pass)
- First person: all pistols now hold the hands in the same place as the M1911A1 at the hip and while sprinting, whatever the gun's size. The Desert Eagle was too close and low, and the M9 too far away. Aiming down the sights is unchanged.
- First person: firing the S&W Model 27 no longer makes the right thumb and trigger finger jump off the grip. During pistol reloads, inspect and sprint, the thumb now stays along the frame.
