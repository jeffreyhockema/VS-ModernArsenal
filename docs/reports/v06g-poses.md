# v0.6 gun pack "1915+": phase 2b, poses (branch `v06g-poses`)

Goal: the 8 pack guns (`marlin39a`, `win21`, `sw27`, `model70`, `marlin336`, `thompson`, `garand`, `bar`) look right when held, at rest, in first and third
person, at the same quality bar as the 14 older guns. Data and generator changes only; no C#, no clip, no clip role, no `gen.js` row.

Status:
- First person: hip, sprint and ADS tuned for all 8. ADS puts the sights exactly on the view axis on every gun (checked in the emulator at a 3 deg FOV zoom and in game).
- Third person: the hands are on the gun in hold, aim, sprint and reload for all 8 (solver error under 0.5 cm per gun; it was up to 5.7 cm at hold and 22 cm at reload).
- GUI, ground, gun rack, tool rack, sling and holster transforms checked: nothing was off (they were re-derived, see section 4).
- The 15 other guns (the 14 + the M79) and the grenades: `viewmodel.json` entries, anchors, third-person animations and hand transforms are byte-identical (checked by script after every `--write`).
- Checks: validators (same results as the base: `validate-refs` 0 errors and the identical 128 warnings, `validate-completeness` 0 errors, `validate-json` OK, `lang-coverage` only the known untranslated keys),
  `dotnet test` 444/444, `build.ps1` 0 warnings, `boot-test.ps1 -FailOnError` errors=0.
- In game: AutoShot on a scratch data path inside the shared lock (taken twice, released promptly each time; the scratch login copy deleted): BEFORE (base `b920c8a`, built from a detached worktree) and AFTER, 77 captures each (the AFTER set was re-shot once on an open field: the first AFTER run had the rack wall of the previous run behind it). I looked at every capture.

## 1. What was wrong, and why

| Symptom (base) | Cause |
|---|---|
| Marlins and Model 70: no support hand at the hip, a black blob in front of the camera, receivers in the face; at ADS the stock and right hand filled the screen | The `sight` point was the real rear sight, 9 u forward on the barrel (x 20-22). The pose puts the SIGHT point at the hip / ADS position, so the whole gun sat 0.23-0.28 blocks closer to the eye than the older guns (their sight point is 2-4 u ahead of the grip; on these it was 12-13 u). The left hand landed beside the camera. |
| Marlins / Model 70 ADS: no front sight visible | The rear sight was a solid blade with a painted notch, the front hood a solid block around the bead, and the hammer spur (Marlins) stood above the sight line right in front of the eye. |
| Garand, BAR ADS: a black square in the centre | The peep apertures were solid plates with a painted hole. |
| Thompson ADS: no front sight | The front blade top was 0.6 u (19 mm) under the rear aperture. With a parallel bore (the ADS rule), the line through the aperture passed far above it. The receiver top (7.0) and the cocking knob (7.38) mean the line cannot be lower than about 7.4. |
| Win 21 ADS: the bead hidden; hip "points a little high" | The top lever and safety stood 0.12 u above the rib line; the hip used the shotgun default pitch (+3 deg) on a 36 u long gun. |
| Thompson, Garand, BAR at the hip: left arm stretched to 1.23-1.30 (max) | Sight point 1 u ahead of the grip (others 3-4 u), so the forend was far forward; the Garand / BAR left hand sat at 0.5 / 0.45 of the forend. |
| S&W ADS: front post 0.06 u over the rear sight | `sight` y 5.30, the post and the ear tops are at 5.36. |
| Third person `hunt` group: hands off the gun by 4.5-6.1 cm (Model 70, 39A, Win 21, BAR) and 22 cm on the 39A reload | One shared animation for six guns of different geometry and scale, with hand points read off each shape independently. |
| Third person Thompson: left hand 5 cm short at aim | The vertical grip is far forward and the gun was drawn at the SMG scale (0.68, made for the 680 mm MP5; the Thompson is 860 mm). |

## 2. First person: values

### `config/viewmodel.json` (written by `tools/shapepreview/v06g-viewmodel-seed.js --write`, new `POSES` block; then `derive-anchors.js --write`)

`sight` is any point ON the sight line (front-sight top = rear notch bottom / aperture centre, z 8). ADS puts it on the view axis with the bore parallel, so its x does not
change the sight picture; it only sets where the gun sits. x is now 3-4 u ahead of the grip like on the older guns, and at the optic mount x where the gun takes an optic,
so iron and optic ADS hold the gun at the same place.

| Gun | `sight` before | `sight` after | other keys |
|---|---|---|---|
| marlin39a | [21.5, 5.68, 8] | [12.5, 5.66, 8] (bead top; optic x) | `adsDist` 0.3 (was the rifle 0.2: the eye sat over the receiver) |
| marlin336 | [20.0, 5.68, 8] | [12.5, 5.70, 8] | `adsDist` 0.3 |
| model70 | [22.0, 5.53, 8] | [14.5, 5.50, 8] | `adsDist` 0.3 (the scope: `opticSightHeight` 1.5 over the optic mount, unchanged mechanics) |
| win21 | [13.0, 6.75, 8] | [13.0, 6.60, 8] (bead top) | `hip` { pos [0.155, -0.03, 0.41], rot [-7, 9, **1.5**] } (shotgun default pitch 3) |
| sw27 | [2.84, 5.30, 8] | [3.70, 5.36, 8] (post top = ear tops) | |
| thompson | [9.85, 7.45, 8] | [13.0, 7.45, 8] | |
| garand | [10.52, 6.57, 8] | [13.0, 6.55, 8] (post top = hole centre) | |
| bar | [10.95, 7.20, 8] | [13.5, 6.95, 8] (post top = hole centre) | |

`arms.categories.hunting` (new; only the 3 `hunting` guns use it): `shoulderL` [-0.19, -0.38, 0.08], the sniper class value (long forends).
No viewmodel `categories.hunting` was added: it would have dropped the rifle clips the hunting guns inherit (clips are MECH's).

Gun shift this causes (clips are gun-local, so they move with the gun; for the MECH agent):

| Gun | Gun moved along its axis (blocks) |
|---|---|
| marlin39a | 0.28 forward (away from the eye) |
| marlin336, model70 | 0.23 forward |
| thompson | 0.10 back |
| garand, bar | 0.08 back |
| sw27 | 0.03 back |
| win21 | 0.005 up |

### `tools/shapepreview/derive-anchors.js` SPECS (anchors regenerated with `--write`)

| Gun | Before | After |
|---|---|---|
| marlin39a | `gripL: guardL(['forend'], 0.45)` | `guardL(['forend'], 0.55, { at: [0.55, 0.1, 0.5] })` |
| marlin336 | same | `guardL(['forend'], 0.55, { at: [0.55, 0.3, 0.5] })` |
| model70 | `guardL(['forend'], 0.35)` | `guardL(['forend'], 0.35, { at: [0.35, 0.3, 0.5] })` |
| win21 | `guardL(['forend'], 0.4, { part: 'barrels' })` | `+ at: [0.4, 0.3, 0.5]` |
| garand | `guardL(['forend'], 0.5)` | `guardL(['forend'], 0.35)` |
| bar | `guardL(['forend'], 0.45)` | `guardL(['forend'], 0.3)` |
| thompson, sw27 | | unchanged (vertical foregrip `vgripL`; the pistol support grip of the pistol fix) |

Why lower (`at` y 0.1-0.3 instead of the default 0.42): on these slim wooden forends the eye looks along the barrel just over the forend, and at the default height the left
thumb and fingertips crossed the sight line at ADS (the 39A's hid the bead completely; its forend is the slimmest, hence 0.1). The hand still wraps the forend from below
like on the R870 (close-up views compared). `derive-anchors.js` now also exports `S` (the anchor styles), for tuning scripts.

Left-arm stretch at the hip after: Marlins 1.08 / 1.10, Model 70 1.06, Win 21 1.06, Thompson 1.10, Garand 1.16, BAR 1.18 (the M249 is 1.19, the R870 1.12).

### Model fixes (`tools/modelgen/gen-v06g.js`, regenerated; only sight-area elements moved, checked element by element)

- New helpers `notchSight`, `peepSight`, `hoodSight` build real openings from cuboids.
- Marlins / Model 70: open rear notch (`rear_sight` + `rear_sight_ear_l/r`, the painted `rear_sight_notch` is gone), open front hood (`front_sight_hood` + `_l/_r`).
  Hammer 0.25 u lower on both Marlins (spur top under the sight line).
- Thompson: real aperture in the Lyman leaf (`rear_sight_leaf` + `_top/_l/_r`, hole centre 7.45), front blade raised to 7.45 on a new `front_sight_base`.
- Garand: real hole in `rear_sight_aperture` (+ `_top/_l/_r`), centred on the post top 6.55. BAR: the same in `rear_sight_leaf`, centred on 6.95.
- Win 21: top strap, safety, `top_lever` and `top_lever_spur` 0.25 u lower (under the rib line). The `top_lever` part, its name and its pivot are unchanged.
- No moving-part element (lever, bolt, barrels, cylinder, crane, clip, op rod, mag, charging handle, round helpers) moved. `v06g-parts.json` sight points updated.
- The detail atlases of the changed guns were re-laid out, so `texgen/rust.js` was re-run (only the 7 pack rust atlases changed; `validate-refs` is back to the base's 128 warnings).

## 3. Third person (`tools/tppose/gen-tppose.js`)

| Group | Guns | Change |
|---|---|---|
| `hunt` | marlin39a, marlin336, win21, garand | Hand points chosen ON each gun so that, relative to the grip at the drawn scale, they are the same for all four (the animation is shared): left hand under the forend 0.42 blocks ahead of the grip (forend underside + 2 u, the existing convention), reload hand at the receiver side 0.17 ahead of the grip, at grip height. |
| `m70` (new) | model70 | Own group (sniper scale, pistol-grip stock with the grip 1.3 u lower than the others); left [21.0, 5.25] |
| `bar` (new) | bar | Own group (LMG scale, magazine reload); left [23.0, 6.5], mag [14.6, 5.0] |
| `tommy` | thompson | Rifle scale 0.64 (was SMG 0.68; the gun is AK-sized), left hand higher on the vertical grip and 0.3 u back: [19.8, 6.5] |
| `revolver` | sw27 | Unchanged: the pistol stance table, exact (0.0 cm) |

Solver result, per-gun left-hand error (cm) at hold / aim / sprint and reload:

| Gun | Before (hold-sprint / reload) | After |
|---|---|---|
| marlin39a | 5.7 / 22.2 | 0.4 / 0.1 |
| marlin336 | 1.0 / 2.0 | 0.2 / 0.1 |
| win21 | 4.7 / 3.0 | 0.1 / 0.1 |
| model70 | 6.1 / 6.3 | 0.0 / 0.0 |
| garand | 1.4 / 9.2 | 0.4 / 0.2 |
| bar | 4.5 / 8.6 | 0.0 / 0.0 |
| thompson | 0.0, aim 5.0 short of reach | 0.0, aim 0.1 |
| sw27 | 0.0 | 0.0 |

For comparison, the existing rifle group carries 3.7-4.4 cm. The patch grew from 192 to 224 ops (2 new groups); every op of the older groups is identical.
Then `derive-transforms.js --write` (only the 8 pack mount points changed; the legacy ADS offsets follow the new sight points) and `gen.js`, `gen-rusted.js`, `gen-showcase.js`.
`gen.js` also re-sorts `itemtypes/gear/gunholster.json` / `gunsling.json` (known drift); those were reverted, not committed.

## 4. GUI, ground, racks, sling, holster

Rendered offline (`emu-render.js mod`, `render-holster.js`) next to the R870 / M40A3 / M1911, and the gun rack in game: the icons lie on the slot diagonal and fill it like the
older long guns, the S&W icon like the pistols; ground scales match; the rack holds the long guns on the long-gun hooks and the S&W in the pistol rack; the sling
(`hunting` offset from c4 and the default for `battle` / `smg` / `lmg`) puts every long gun on the back like the R870 and the M40A3; the S&W goes into the holster like
the M1911. Nothing needed a fix. The tool-rack transform is derived by the same generic rule as the older guns (not checked in game: there is no tool-rack staging command).

## 5. Images (`docs/reports/img/v06g-poses/`)

Before = base `b920c8a`, after = this branch. In-game captures are 1600x900, real client, same shot list.

| File | Shows |
|---|---|
| `01-ingame-fp-hip-sprint.jpg` | **The before/after contact sheet**: all 8 at hip and sprint, before / after. The Marlins and the Model 70 no longer sit in the camera, the support hand is on the forend, the Thompson / Garand / BAR sit a little closer. |
| `04-ingame-ads.jpg`, `05-ingame-ads-centre.jpg` | ADS, full frame and the centre crop: before, the Marlins / Model 70 show the stock and a hand across the view, the Garand / BAR a black square, the Thompson no post; after, every sight picture is on the crosshair. |
| `02-emu-sight-picture.jpg` | Emulator at a 3 deg FOV (the sight picture only), before / after: notch + bead, rib bead, peep + post, revolver post flush with the ears. |
| `03-emu-fp-a.jpg` (Marlins, Model 70, Win 21), `03-emu-fp-b.jpg` (Thompson, Garand, BAR, S&W) | Emulator HIP / ADS / SPRINT, before (top half, 4th column a side camera) / after (bottom half, 4th column the 3 deg sight picture). The debug text in the corners is the arm stretch K. |
| `06-ingame-tp-hold-aim.jpg`, `07-ingame-tp-sprint-reload.jpg` | Third person, hold / aim (side and front), sprint and reload, before / after. The changes are centimetres (the hands now meet the forend / grip of each gun instead of the group average). |
| `08-ingame-optics.jpg` | Model 70 + scope at hip and ADS (scope overlay), Marlin 39A + red dot ADS, before / after. |
| `09-ingame-racks.jpg` | After: the 8 guns in the gun racks (S&W on the pistol rack). |
| `10-emu-sling-holster.jpg`, `11-emu-gui-ground-hand.jpg` | Emulator: slung long guns and the holstered S&W next to the R870 / M40A3 / M1911; GUI icon, first-person legacy hand, third person and ground of the 8 and the R870. |

## 6. Method

1. Offline: a scratch harness around `viewmodel-emu.js` (`drawTile`, `gunSetup`, `evaluate`) rendered every gun at HIP / ADS / SPRINT, a side camera, close-ups of each
   hand from both sides, and an ADS view at a 10 deg and a 3 deg FOV ("ZZ": the sight picture). Trial values were applied in memory (viewmodel overrides, SPECS rows
   through `derive()`), so the real files were only written once the values were final. The 14 older guns rendered with the same tiles were the reference.
2. Sight lines: every sight element of the 8 shapes was listed with its bounds; the sight point is the front-sight top, and the rear opening must contain that height.
   Where the model could not satisfy it (solid blades, painted holes, the low Thompson blade, the hammers and the Win 21 lever in the line), the model was fixed.
3. Third person: the per-gun error the solver already reports (`perGun`) was driven to under 1 cm by choosing the hand points consistently, plus two new groups.
4. In game: AutoShot, BEFORE from a detached worktree at `b920c8a`, AFTER from this branch; 77 captures each (8 guns x hip / ADS / sprint, scope and red dot ADS,
   8 guns x third-person hold / aim (side and front) / sprint / reload, the racks).

## 7. Clips (MECH agent) affected by the static changes

- The gun shift table in section 2: the Marlins / Model 70 now sit 0.23-0.28 blocks further from the eye, so any clip framed against the old pose (lever cycle, tube /
  gate loading, bolt cycle on the Model 70) will look smaller and further away; hand keys in `space: "eye"` do NOT move with the gun and would need re-keying.
- Clips whose hand keys are `at: "rest"` / `"gripL"` follow the new `gripL` anchors (lower on the Marlins / Model 70 / Win 21, further back on the Garand / BAR).
- Model element names: `rear_sight_notch` (Marlins, Model 70) no longer exists; new sight elements as listed. The Win 21 `top_lever*` elements are 0.25 u lower
  (same pivot). No part element list in `viewmodel.json` references any of these.
- The `hunting` guns still play the rifle category's clips (no viewmodel category was added); `arms.categories.hunting` only changes the support shoulder.

## 8. Known gaps

- **Lever-gun and Model 70 support hand sits low on the forend** (`at` y 0.1-0.3). It keeps the thumb out of the sight line at ADS; from the side the hand reads as
  cupping the forend from below rather than wrapping it. Higher looked better at the hip but crossed the sight picture.
- **The 39A's notch is small at ADS** (the real one is); the bead is visible and on the crosshair, but at 1600x900 the sight is a few pixels. A larger ADS zoom
  (`adsDist` smaller) would bring the receiver back into the view.
- **Win 21 hip** is only 1.5 deg lower; the user's "points a little high" was not re-checked by the user. Easy to tune live with `.mavm hip`.
- **No viewmodel `hunting` category**: the hunting guns use the rifle hip / sprint / kick and clips, with per-gun `sight` / `adsDist`. If MECH adds a `categories.hunting`
  (for lever clips), it must copy the rifle values: hip [0.15, -0.026, 0.38] / [-7, 9, 3], sprint [0.12, -0.08, 0.36] / [-55, 30, 0], and the needed clips.
- **Model edits in another agent's generator** (`tools/modelgen/gen-v06g.js`, phase 1 is closed): sight openings, two hammers and the Win 21 top strap / lever.
  Without them no ADS could be exact. The ADS sight-line rule (bore parallel to the view) is the reason: a model whose rear opening does not contain the front-sight top
  height cannot be aimed exactly, whatever the pose.
- **Third person**: the `m70` and `bar` groups and the Thompson scale change add 32 patch ops (two groups); the existing rifle group still carries its 3.7-4.4 cm. The 39A
  third-person reload shows the hand at the receiver (its real loading port is the tube front at the muzzle, out of reach in this static pose); the loading clips are MECH's.
- **Not checked in game**: the vanilla tool rack (no staging command), ground items (emulator only), the hunting sling offset with every outfit, the rusted variants'
  look (their textures were regenerated; `validate-refs` matches the base).
- **Not re-shot**: reload / cycle / inspect clips in first person. They are MECH's and are changing on `v06g-mech`; section 7 lists what my static changes do to them.
- The in-game first capture of the before run has the vanilla "R reload ..." tutorial text over it (first join); it does not affect the comparison.
