# v0.510: a natural first-person left wrist on every long gun

Branch `v051-hands2`, from `v051-integration` @2d3b01b (which has the Marlin fix of [v051-hands.md](v051-hands.md)). Asked by the user
after the two Marlins were fixed: give every long gun a natural support (left) wrist in first person.

Scope: the support-hand anchors of every gun whose hand sat on the shared `S.guardL` frame (`gripL` of the MP5, UMP45, M4A1, AK-47,
SCAR-H, 870, SPAS-12, M40A3, Barrett, M249, M79, Win 21, Model 70, Garand and BAR, plus the M4A1's M203 hand `gripLgl`), and the
vertical-grip hands found on the way (`gripL` of the Thompson, `gripLfg` of every foregrip attachment). The tripod M249 has no anchor
of its own: its first-person view is the M249's normal view model. The Marlins keep their v051-hands frame. Data and generator only:
no C#, no model, no clip, no finger pose; one hold point changed (Model 70, see below).

## 1. Cause and method

The same as on the Marlins: the `guardL` frame points the metacarpals forward, right and **down** while the left forearm rises to the
gun from below-left, so the wrist took up 60-120 deg, mostly ulnar deviation (the anatomical limit is about 30-35 deg). On the rifles
the ADS case is worse than on the Marlins: the forearm is almost vertical at ADS (gun frame about [0.1-0.4, 0.85, 0.45]; at the hip
[0.7, 0.4, 0.6]) because the shoulder sits far below the raised gun, so a frame laid along the hip forearm still bends 40-50 deg at ADS.
Each new frame therefore lays the knuckles **between** the hip and ADS forearm directions, back of the hand down, palm under the
handguard / forend, fingers up its far (right) side, thumb along its left side.

New tools (Node, `tools/shapepreview/`):
- `wrist-audit.js`: solves the arms with the emulator (`viewmodel-emu.js` + `arms-emu.js`, the same math as `ArmsRig.cs`) and prints the
  left wrist bend (angle between forearm and hand bone; ext = extension + / flexion -, dev = ulnar + / radial -) at hip, ADS, half ADS
  and sprint, the maximum over every action clip (split into "while the hand holds gripL" and "any anchor"), stretch and reach gap,
  an ADS sight-picture check (left-hand pixels above the gun's silhouette / in a 90 x 60 px window round the crosshair, 640 x 360) and
  a fingertip clearance over the held part. `--derive` audits derive-anchors.js as it is now, before `--write`; `--att foregrip|m203`.
- `wrist-search.js`: grid search over the hand frame (rise, yaw, roll) for one or several guns with that cost, constraints (metacarpals
  at least 25 deg across the bore, palm facing the part, back of the hand not facing up or right) and optional sight / fingertip penalties.
- `wrist-sheet.js`: emulator sheets of candidate frames (hip, ADS, sprint, close-ups of the left hand from left, below and right).
- `autoshot/v051-hands2-shots.js`, `-run.ps1`, `-sheet.js`: the in-game check (below).

The audit reproduces the v051-hands numbers (39A 63 -> 14 at the hip etc.), so it measures the same thing.

## 2. Frames chosen (`derive-anchors.js`, block `v051-hands2`)

| Frame | x (metacarpals) | y (back of hand) | Guns | Grip |
|---|---|---|---|---|
| `CARBINE_L` | [0.453, 0.423, 0.785] | [0.495, -0.852, 0.173] | MP5, UMP45, M4A1 (+ M203 `gripLgl`), AK-47, SCAR-H | under the handguard, metacarpals 63 deg across and rising |
| `PUMP_L` | [0.814, 0.342, 0.47] | [0.449, -0.883, -0.136] | 870, SPAS-12 | wraps the pump from below; rides the `action` part as before |
| `RIFLE_L` | [0.612, 0.5, 0.612] | [0.471, -0.853, 0.225] | M40A3, Garand, BAR, M249, M79 | forend in the palm, fingers up the right side |
| `BARRETT_L` | [0.671, 0.574, 0.47] | [0.574, 0, -0.819] | Barrett | palm on the left of the magazine well, as before (under it the fingers went through the magazine) |
| `M70_L` | [0.807, 0.174, 0.565] | [-0.063, -0.925, 0.374] | Model 70 (+ hold height `at` y 0.3 -> 0.0) | under the forend, fingers kept below the gun line at ADS |
| `W21_L` | [0.863, -0.087, 0.498] | [0.1, -0.936, -0.337] | Win 21 | under the splinter forend, rides `barrels` as before |
| `VGRIP_L` | [0.709, 0.5, 0.497] | [0.636, -0.15, -0.757] | Thompson front grip, every foregrip (`gripLfg`) | hand round the vertical grip, wrist straight |

All but `VGRIP_L` use the v051-hands `rAxis` [1, 0, 0] (palm offset measured across the part). Grouping: one frame per geometry worked
(the per-gun optimum inside a group differed by 1-3 deg); the Win 21 and Model 70 needed their own (their forend top is near the bore
line, so `RIFLE_L` / `HUNT_L` put the fingertips beside the front sight at ADS, the v051-hands rejection), and so did the Barrett.

## 3. Wrist bend, before -> after (deg; after with ext / dev)

Emulator (`node tools/shapepreview/wrist-audit.js --clips`; `m4a1+m203` with `--att m203`). "Clips" = the largest bend while the left
hand holds gripL in any action clip of the gun (pump stroke, bolt cycle, charging handle with the left hand still on the forend, magazine
change before / after the hand leaves, break-open, unjam); the hand on other anchors (magazine, charging handle, shell) is unchanged.
Reach gap: 0.00 in every state and clip, before and after. Sight px: before -> after (lower is cleaner).

| Gun | hip | ADS | half ADS | sprint | clips, holding gripL (max) | stretch hip / ADS / clips | ADS hand px above the gun / in the sight window |
|---|---|---|---|---|---|---|---|
| mp5 | 64 -> **18 (-11/14)** | 93 -> **27 (19/18)** | 72 -> 23 | 33 -> 52 | 72 -> 20 (unjam) | 1.11 / 1.00 / 1.12 | 472 / 16 -> 277 / 14 |
| ump45 | 63 -> **18 (-12/13)** | 95 -> **27 (21/16)** | 79 -> 18 | 33 -> 54 | 71 -> 20 (unjam) | 1.10 / 1.00 / 1.14 | 1005 / 0 -> 290 / 50 |
| m4a1 | 62 -> **19 (-12/14)** | 104 -> **33 (33/5)** | 82 -> 16 | 23 -> 54 | 71 -> 35 (gl-load) | 1.14 / 1.00 / 1.16 | 1825 / 174 -> 512 / 199 |
| m4a1+m203 | 55 -> **24 (-19/14)** | 102 -> **29 (28/8)** | 80 -> 14 | 18 -> 59 | 64 -> 45 (gl-load) | 1.15 / 1.00 / 1.21 | 446 / 0 -> 0 / 0 |
| ak47 | 62 -> **20 (-13/15)** | 102 -> **31 (30/8)** | 78 -> 19 | 22 -> 53 | 70 -> 31 (unjam-rr) | 1.16 / 1.00 / 1.20 | 1384 / 20 -> 462 / 289 |
| scarh | 61 -> **17 (-14/10)** | 112 -> **42 (41/-6)** | 96 -> 20 | 39 -> 58 | 71 -> 21 (unjam) | 1.06 / 1.00 / 1.06 | 2394 / 0 -> 7 / 0 |
| r870 | 63 -> **11 (2/-11)** | 77 -> **13 (5/12)** | 69 -> 4 | 37 -> 54 | 77 -> 31 (pump-rack) | 1.13 / 1.04 / 1.20 | 299 / 61 -> 504 / 15 |
| spas12 | 61 -> **12 (-0/-12)** | 76 -> **12 (3/12)** | 68 -> 2 | 35 -> 56 | 79 -> 33 (pump-rack) | 1.12 / 1.02 / 1.17 | 158 / 6 -> 113 / 0 |
| m40a3 | 59 -> **17 (-17/0)** | 93 -> **18 (18/2)** | 71 -> 14 | 23 -> 57 | 64 -> 17 (bolt-reload) | 1.14 / 1.00 / 1.20 | 322 / 0 -> 0 / 0 |
| garand | 62 -> **14 (-14/0)** | 97 -> **26 (26/-5)** | 71 -> 10 | 23 -> 60 | 62 -> 25 (enbloc-reload) | 1.17 / 1.00 / 1.24 | 0 / 2 -> 0 / 0 |
| bar | 63 -> **14 (-13/2)** | 99 -> **27 (27/-5)** | 77 -> 4 | 32 -> 52 | 77 -> 22 (bar-unjam) | 1.13 / 1.00 / 1.14 | 863 / 7 -> 352 / 0 |
| m249 | 61 -> **16 (-15/5)** | 89 -> **16 (15/6)** | 70 -> 15 | 25 -> 51 | 61 -> 30 (unjam-rr) | 1.21 / 1.00 / 1.21 | 151 / 132 -> 79 / 130 |
| m79 | 87 -> **17 (4/-16)** | 75 -> **23 (-6/22)** | 81 -> 1 | 58 -> 68 | 93 -> 44 (m79-reload) | 1.00 / 1.04 / 1.02 | 657 / 3 -> 652 / 0 |
| barrett | 65 -> **27 (5/-26)** | 118 -> **32 (16/27)** | 95 -> 11 | 39 -> 72 | 73 -> 49 (unjam-rr) | 1.12 / 1.00 / 1.19 | 122 / 0 -> 0 / 0 |
| model70 | 68 -> **18 (9/-16)** | 76 -> **25 (24/7)** | 72 -> 18 | 52 -> 49 | 74 -> 21 (bolt-unjam) | 1.05 / 1.14 / 1.22 | 148 / 148 -> 90 / 93 |
| win21 | 65 -> **32 (31/-7)** | 79 -> **42 (32/24)** | 71 -> 38 | 45 -> 44 | 74 -> 51 (break-open) | 1.01 / 1.00 / 1.03 | 262 / 128 -> 320 / 107 |
| thompson | 53 -> **13 (1/-13)** | 73 -> **12 (-0/12)** | 52 -> 8 | 62 -> 61 | 53 -> 24 (tommy-unjam) | 1.14 / 1.00 / 1.22 | 30 / 8 -> 39 / 3 |
| marlin39a (unchanged) | 14 -> 14 | 25 -> 25 | 17 | 41 | 24 (lever cycle) | 1.15 / 1.10 / 1.22 | 390 / 142 |
| marlin336 (unchanged) | 14 -> 14 | 25 -> 25 | 17 | 40 | 24 (lever cycle) | 1.17 / 1.13 / 1.21 | 590 / 318 |

Foregrip attachment (`gripLfg`, `VGRIP_L`), hip / ADS: MP5 54 / 88 -> 18 / 25, UMP45 54 / 91 -> 20 / 28, M4A1 53 / 103 -> 20 / 39,
AK-47 52 / 99 -> 19 / 36, SCAR-H 51 / 103 -> 24 / 38, 870 50 / 53 -> 18 / 20, SPAS-12 47 / 38 -> 21 / 22, M40A3 43 / 57 -> 24 / 18,
Barrett 35 / 31 -> 27 / 27, M249 47 / 81 -> 19 / 18, M79 84 / 56 -> 26 / 21, Garand 49 / 86 -> 19 / 23, BAR 47 / 77 -> 18 / 15;
sprint 45-77 -> 56-77. (The two Marlins' and the Win 21 / Model 70 `gripLfg` changed the same way; the hunting category takes no
foregrip, so those anchors are unused.)

Every gun is now under 35 deg at the hip and ADS except the **SCAR-H at ADS (42, all extension)** and the **Win 21 (32 / 42)**; the
ADS bends that remain are extension (palm-side up), the comfortable direction, not the sideways deviation that read as "broken".
The ADS sight picture got cleaner on nearly every gun: the large dark glove block that stood left of the rear sight (M4A1, AK-47,
SCAR-H, 870, Garand, BAR ...) is gone, because the hand now sits under the handguard where the gun hides it.

## 4. Real client (AutoShot)

`powershell -File tools/shapepreview/autoshot/v051-hands2-run.ps1 -Tag before|after` (lock `%TEMP%\ma-autoshot.lock`, scratch data path
`%TEMP%\ma-v051-hands2`, 90 shots / 196 captures per run: per gun hip, hip looking down, ADS, sprint and one action clip at two phases
after 5 lead-in frames; MP5 ... BAR, Thompson, M4A1 with the M203, the Marlin 39A as the reference). Before = `v051-integration`
@2d3b01b, after = this branch. Sheets by `node tools/shapepreview/autoshot/v051-hands2-sheet.js <before> <after> <out> <guns> [--crop]`,
each gun a BEFORE row over an AFTER row (`docs/reports/img/`):

| File | Shows |
|---|---|
| `v051-hands2-game-closeup.jpg` | M4A1, AK-47, 870, Garand: hip, hip looking down, ADS, cropped to the left hand: the best single comparison |
| `v051-hands2-game-carbines.jpg` | MP5, UMP45, M4A1, M4A1 + M203, AK-47, SCAR-H: hip, hip down, sprint, clip (magazine change at t 0.92 / M203 load) |
| `v051-hands2-game-pumps-rifles.jpg` | 870, SPAS-12 (pump stroke t 0.6), M40A3 (bolt cycle), Garand (unjam), BAR (magazine change), M249 (belt change) |
| `v051-hands2-game-others.jpg` | Barrett, M79 (reload), Thompson, Win 21 (break-open), Model 70 (bolt cycle), Marlin 39A (reference, unchanged) |
| `v051-hands2-game-ads.jpg` | ADS of all 18, centre crop |
| `v051-hands2-emu.jpg` | emulator: M4A1, 870, Garand, Model 70, Thompson; hip, ADS, sprint and the left hand from left, below and right |

Read from the captures: before, the hand hung from the left side of the handguard as a dark glove block with the knuckles down and the
wrist kinked; after, the forearm runs straight into a hand that holds the handguard / forend / pump from below, the coyote palm showing
as a strip on its left, the fingers round the far side. The pump and the Win 21 hand still ride their moving parts (pump stroke and
break-open frames). The first-join onboarding tip covers the top of the first MP5 / SPAS-12 before frames (shown once per run).

## 5. Files

- `tools/shapepreview/derive-anchors.js`: the `v051-hands2` frame block after `HUNT_L`; `gripLgl` takes a `SPECS.<id>.gripLgl`
  override; `gripLfg` uses `VGRIP_L`.
- `ModernArsenal/assets/modernarsenal/config/viewmodel.json` (generated): only `guns.<id>.anchors.gripL` (pos / x / y; the Model 70
  also `p`), `gripLfg` (pos / x / y, every long gun) and `m4a1.gripLgl` changed. Key-by-key diff against @2d3b01b: nothing else. The
  full `tools/release.ps1` run passes every generator and validator up to `validate: translations`, fails there as expected, and leaves
  only these two files changed (no generator drift this time).
- New: `tools/shapepreview/wrist-audit.js`, `wrist-search.js`, `wrist-sheet.js`, `autoshot/v051-hands2-shots.js`, `-run.ps1`, `-sheet.js`.
- `CHANGELOG.md` (0.510.0-pre.1, Changed), `docs/reports/README.md` (index row), this report, the six images.

## 6. Still imperfect

- **Sprint**: one anchor serves hip, ADS and sprint, and the sprint pose swings the gun down and cants it: the wrist now bends 45-72 deg
  there (mostly flexion, was 22-62). In the captures the hand is low and partly hidden, but on the Garand, BAR and Model 70 the wrapped
  fingertips show over the top of the thin forend while the gun is canted (a hand gripping over it; the fingertips stood about as high,
  0.85-1.1 units, above those forends before too, only hidden). A per-pose support anchor (sprint) would fix both.
- **SCAR-H ADS 42 deg, Win 21 32 / 42 deg**: extension, not deviation, but above the ~35 target. The SCAR-H's handguard sits high in
  front of a near-vertical ADS forearm; the Win 21 frames that bend less put the fingertips over the barrels at ADS.
- **Model 70 ADS**: two or three fingertips still show at the top of the forend just right of the front sight (fewer and lower than the
  old knuckle block, which reached above the sight). Getting them fully below the gun line cost 40-50 deg of wrist bend in the search.
- **Clips with the hand on gripL**: the M203 load (45, flexion), the M79 reload (44), the Barrett unjam (49) and the Win 21 break-open
  (51) bend more than the hip / ADS holds (all were 64-93).
- **Not in scope, noticed**: the left hand on the MP5 / UMP45 / SCAR-H charging handle (`charge`, the HK slap and their unjam) reaches
  160-170 deg of "bend" in the emulator mid-clip (the hand points back along the forearm for a moment); the other non-gripL anchors were
  not audited either. Worth a pass of their own with `wrist-audit.js` (the "any" column of `--clips`).
- **Stretch**: the Garand's clip maximum rose 1.20 -> 1.24 (limit 1.3), the rest are within 0.03 of before; reach gap 0 everywhere.

## 7. Checks

- `tools/release.ps1` (full chain): PASS up to `validate: translations` (expected FAIL: de/fr/... lack the 0.510 keys); the tree then
  differs from the branch base only in `viewmodel.json` anchors and `derive-anchors.js` (`git add -u` clears the CRLF-only noise).
- `dotnet test tests/ModernArsenal.Tests`: 624 passed, 0 failed.
- `build.ps1`: build succeeded, `dist/modernarsenal_0.510.0-pre.1.zip` (8816 KB).
- `tools/merge/boot-test.ps1 -FailOnError`: ready, `errors=0`.
- AutoShot before / after runs: 196 captures each, no warnings; lock taken and released, scratch login copy removed.
