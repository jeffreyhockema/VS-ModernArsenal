# v0.6 polish, models B: Winchester Model 21 and S&W Model 27

Branch `v06p-models-b`. Generator: `tools/modelgen/gen-v06g.js` (win21 and sw27 blocks only; run with `node tools/modelgen/gen-v06g.js win21 sw27`). Overlay tool restored from `9976802^` as `tools/proportion/overlay.js` (unchanged apart from one added `REF` row for `sw27`; `REFDIR` env var points at the photo folder, photos are not committed).
Evidence: `docs/reports/img/v06p-models-b/`.

## S&W Model 27 (.357 Magnum, 6 in)

Reference: Wikimedia Commons, "Flickr - ~Steve Z~ - S^W Pre 27 Six Inch (4).jpg" (CC BY-SA 2.0), a true side view of a 6 in pre-Model 27. Registration in `overlay.js`: muzzle x 1752 px, butt x 75 px, 289 mm overall (11.375 in), bore y 165 px. Overlay: `sw27-overlay.jpg` (blue = model silhouette; grid 0.5 u).

Deviations found in the first overlay (1 u = 32 mm = 162 px in the overlay), and fixes:

| Part | Model before | Photo | Fix |
|---|---|---|---|
| Cylinder window | rear 2.94 / front 4.30 (1.36 u long) | rear 3.18, front ~4.75 (visible length ~1.55 u) | cylinder x 3.10..4.65; pivots/mount points follow (centre 3.6 -> 3.9) |
| Frame ahead of the cylinder, barrel base | barrel started at 4.8 | barrel base at ~5.6 (yoke and lug between) | top strap and rib run to 5.6, new `frame_front_lower`, barrel from 5.6, crane/crane tube/ejector rod moved forward by 0.35 |
| Under-lug / ejector shroud | 6.2..7.5, floating | continuous lug 5.5..7.7, bottom ~0.4 u under the cylinder axis | `ejector_shroud` 5.6..7.7, y AX-0.40 |
| Grip | 1.12 u wide x 2.7 u, rake 18 deg, toe ~0.9 u too far forward, back strap stopped under the side plate | 1.4 u wide, back strap runs up behind the side plate, toe at x ~0.15 | `grip_frame` box 1.4 x 2.75, pivot (1.83, 3.3), rake 19 deg; panels 1.26 wide with a smooth border and checkering |
| Barrel | constant 0.3 radius | tapered | 0.37 radius to x 7.0, 0.32 to the muzzle, rib raised 0.16 |
| Chambers | ring radius 0.43 (top chamber below the bore) | top chamber in line with the bore | ring radius 0.5 = B - AX |
| Front sight | plain post | ramp with red insert | red insert added |

Result: outline is within about 0.3 u everywhere that reads in first person (cylinder, frame, lug, sights, grip). Remaining known difference: the real heel flares ~0.4 u further back at the bottom of the grip (round-butt Magna). Not modelled; the box grip is kept simple on purpose.

Elements 34 -> 39. Textures: no new tiles (the `blued`, `wood`, `check` tiles are shared with other pack guns, so their colour was not touched). Per-gun painting: checkered Magna-style panels with a border, flute marks darker and longer, yoke screw and frame joint line, red front-sight insert.

### Grip anchor (for the pistol hands pass, v06p-pistols)
Element names are unchanged (`grip_frame`, `grip_panel_r`, `grip_panel_l`). The grip geometry did change:
- `grip_frame` was box x 1.6..2.72, y 0.35..3.05, z +-0.3, rotation z -18 deg about (2.35, 3.0, 8).
- Now box x 1.13..2.53, y 0.85..3.6, z +-0.3, rotation z -19 deg about (1.83, 3.3, 8). It is ~0.3 u wider front to back, its toe is ~0.6 u further back, and its bottom is 0.5 u higher (shorter below the frame, taller up into the frame).
- `derive-anchors.js --write` re-derived `gripR` (pos [-0.364, 1.518, 7.747], p [1.587, 2.596, 8]) and `gripL` support; these are the new defaults the hands pass will start from. The cylinder moved +0.3 along X, so the shell/`round_load` pivot moved with it.

## Winchester Model 21 (12 ga side by side, 28 in)

Dimension sources (Wikipedia "Winchester Model 21", catalogue field-gun figures): 28 in barrels, ~44.75 in overall, 14 in length of pull, drop 1.5 / 2.5 in.
**Not done:** the photo overlay. There is no Winchester 21 side photo on Wikimedia Commons (searched "Winchester Model 21", "Winchester 21", "side-by-side shotgun"); the closest free American boxlock (Parker Trojan, CC BY-SA 4.0) could not be downloaded because Wikimedia returned HTTP 429 for this machine for the whole session. So the Model 21 was corrected from dimensions and general boxlock proportions only, with no overlay. This should be redone with a good photo (suggested registration: muzzle tip, butt plate toe, bore y at the muzzle, 28 in barrel).

Changes (element count 48 -> 54):
- Barrel pair was 2.3 in wide at the breech (radius 0.47, centres +-0.47). Real 12 ga tubes are ~0.95 in: now radius 0.40 / 0.36 / 0.32 on centres +-0.40 / 0.36 / 0.32, plus a small muzzle swell. Frame half width 0.75 -> 0.80, fences and shells re-fitted (`BO = 0.4`).
- Rib was 0.44 u wide and chunky: now a narrow matted strip (0.28 wide, two sections that step down at the front), a middle bead, lower rib re-fitted.
- Beavertail forend narrowed to 1.7 u wide with a narrower belly slab (rounded section), a tapered tip, and a forend release catch.
- Frame: hinge pin heads on both sides, painted border lines, two screws and rear tang line; case colours unchanged (shared tile).
- Animated names and pivots unchanged (`top_lever`, `barrels`, `shell_load`, `shell_load2`); the shell pivots follow the barrel centres (z 8.47/7.53 -> 8.4/7.6).

## Re-derive and checks
- `derive-transforms.js --write` / `derive-anchors.js --write`: only `win21`/`sw27` entries changed (mountpoints, viewmodel anchors); the other guns' regenerated files were reverted as byte-identical rewrites (line endings only).
- `v06g-mech-clips.js --check`: up to date; `--sheet` offline clips (break-open, revolver open/eject/insert/close) play correctly, no clipping.
- zfight: 0 pairs. validate-json/refs/completeness: 0 errors. xUnit: 458 passed.
- AutoShot (`ma-autoshot.lock` held and released): hip, ADS, crouch, sprint, kick, ADS-in sequence, rack, shell reload, third person (back/front/side/ADS), ground icon. Sheets in the img folder.

## Notes for wave 2 (hands and animation, not retuned)
- Win 21 ADS: the receiver top and top lever fill the lower part of the sight picture; rib and beads are visible but the view is cluttered. Hand placement on the beavertail is far forward.
- S&W: the `rle`/reload shots in the quick preset show the gun at rest (no hands moving); the offline revolver clips are fine. Hip pose: the revolver is small and low right; ADS sights line up through the notch.
- The pistol hands pass should re-derive from the new `grip_frame` (see above).
