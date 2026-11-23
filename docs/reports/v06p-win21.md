# v0.6 polish: Winchester Model 21 re-fitted to a side photo

Branch `v06p-win21` (from main @f9be289). The user supplied an auction-house side photo of a real Model 21 (left side, muzzle right, level, white background, 1000x194 px). It is NOT in the repo (neither the photo nor any image containing it): `tools/proportion/refs-v06p.json` has a `win21` row whose `file` is resolved against `REFDIR` (a folder outside the repo). Committed evidence is numbers and model-only renders.

## Scale assumption
The photo has no ruler. Measured in photo pixels: rear-most point x 11, muzzle x 989 (overall 978 px); standing breech (start of the blued frame) x 360 (+-2); barrel 629 px, ratio barrel/overall = 0.643.

Model 21 field-gun specs: overall = barrel + 16.75 in (28 in barrels = 44.75 in overall, Wikipedia; LOP 14 in). Predicted ratios: 26 in 0.608, 28 in 0.626, **30 in 0.642**, 32 in 0.656. The photo reads 30 in. Cross-check: with 16.75 in = 348 px the photo is 20.8 px/in, the barrel 30.2 in. Scale used: **30 in barrels, overall 46.75 in = 1187 mm** (38.0 u at 1 u = 31.25 mm).
Uncertainty: about +-0.5 in on the barrel (breech edge +-2 px, the 16.75 in constant +-0.5 in), so the ratio cannot separate 30 in from 29 in or 31 in with certainty, but 28 and 32 in are excluded. Cross-check inside the photo: the rib top (6.39 u above the muzzle-bore line at the first guess) matches the model's rib at 0.0-0.1 u, and the stock drop (heel 2.8 in, comb 1.8 in below the rib line) matches the catalogue figures 2.5 / 1.5 in within the photo's lens and angle error.

## What the photo shows (verified)
Full pistol-grip stock with a grip cap and a checkered wrist band (not a straight English stock); the frame is short and blued, from x 13.5 to the forend at 17.6 (the wood runs right up to the standing breech); the hinge pin head is at x 17.05, 1.0 u under the bore; top lever lies on the top tang, its thumb piece sticks out behind the breech; ONE trigger in a rounded oval guard; long slim splinter forend from 17.6 to 27.4 (bottom line rising 4.69 -> 5.25 u), top at the bore line; solid rib, plain bead, no mid bead; dark figured walnut (stock lighter and redder, forend darker).

## Deviations before / after (u; model silhouette vs photo silhouette, per x, `d = model - photo`)
Numbers from a column-by-column silhouette comparison (photo scaled at 25.75 px/u, bore line = muzzle mount point). "Before" is the model on main (28 in barrels, 36.4 u).

| Part | Before | After |
|---|---|---|
| Overall length / barrels | 36.4 u (1138 mm), 28 in | 38.0 u (1188 mm), 30 in (muzzle at 38.0) |
| Heel / comb line | heel +0.36 high, comb up to +0.2 high (the comb ended at -0.75, photo -1.09 at x 8.3) | within 0.01-0.09 (heel -1.885, comb -1.09 at x 8.3) |
| Toe line | flat 0.25 box then 0.25/u slope: -0.54..+0.5 u off | within 0.0-0.13 (straight line, slope 0.4/u, stepped boxes for the toe) |
| Wrist dip, grip, cap | wrist box 0.9-1.3 u too high (receiver block 5.75-6.5), grip a 10 deg slab, grip cap flat | dip at x 9.0 (4.68), climb to the tang, grip front in three runs, sloped cap bottom: top +-0.07, bottom -0.17..+0.06 |
| Frame | case-coloured block x 10.4-13.6 (where the photo has WOOD), bar to 15.6 | blued frame x 13.4-17.6 (standing breech + side plates + water table), wood head up to the breech; within 0.0-0.15 |
| Top lever / tang / safety | lever 0.3 u above the photo (y 6.25-6.47) | lever on the tang (5.94-6.12), thumb piece behind the breech, tang plate |
| Trigger / guard | double trigger, angular guard | one trigger, 12-segment oval guard, bottom within 0.1 u |
| Forend | beavertail x 15.6-24.25, 1.25 deep, constant bottom | splinter 17.6-27.4, belly slab rising to the tip, bottom within +0.13..-0.36 (tip rounding) |
| Barrel profile / rib | rib top +0.07, bottom 0.0..-0.43 (steps), mid bead | tubes taper 0.40 -> 0.315; rib top level with the photo (+0.00); bottom within -0.04; mid bead removed |
| Hinge pin / break pivot | pin at x 15.35 | pin at 17.05 (pivot `barrels` moved there) |

Total after, over x 0.5..37.5 (75 columns): max |d| top 0.24 u (at x 11.5, the lever hump), max |d| bottom 0.36 u (x 27.5, the forend tip rounding), mean |d| 0.02 (top) / 0.06 (bottom). The target of 1-2 u is met by a wide margin (1 u = 31 mm).

## Changes (all in the `win21` block of `tools/modelgen/gen-v06g.js`, plus the Win 21 rows of the wiring)
- New slanted-slab helper `sl()` local to the block (no shared helper changed); `stock()` is no longer used by this gun.
- Kept animated names and the break-open mechanics: `top_lever` (+ `top_lever_spur`), `barrels` (all `barrel*` and `forend*` elements), `shell_load`, `shell_load2` (+ `_head`). Pivots: `barrels` moved to the hinge pin (17.05, 5.03), `top_lever` to (13.1, 6.0) (its front end on the tang). Both in `v06g-parts.json` (generated) and the Win 21 `pivots` row of `v06g-mech-clips.js`.
- Renamed `trigger_front` -> `trigger` (single trigger); `derive-anchors.js` Win 21 rows updated. `stock_wrist` is now a hidden anchor block (x 9.6-11.4) inside the wood, so the right-hand anchor sits at the grip front.
- Left hand: 0.35 of the forend (was 0.25 of the old beavertail; the new forend is 2.4 u further forward and 9.8 u long). That is about 4 in ahead of the frame, where a field gun is held.
- Finish: `win21` added to `SKINNED` (finer walnut figure, deep blued steel, 3 px checkering: models-a's SKIN approach, per gun). A `woodg` branch was added to `skinPix` (only reached when SKIN is on, so only the Win 21): warmer, lighter walnut for the stock; the forend stays the darker `wood`. No shared tile was touched (`texgen/gen-v06g.js` unchanged), no other gun's output changed (checked by the idempotency run and by the diff, which lists only the Win 21 and the three hunt-group guns).

## Regeneration (order from v06p-integration.md)
`tools/release.ps1 -Models -Textures -SkipTests -SkipBoot` (tiles, models, rust, seed, mech-clips, gen-tppose, derive-transforms, derive-anchors, gen.js with merge-transforms, ...) was run twice after the last source change: **the two resulting git trees are identical** (`982c8fca`), so the second run leaves no diff.

Third-person `hunt` group (shared by the Marlin 39A, Marlin 336, Win 21 and Garand). The new stock and forend moved the Win 21's grip, so the group's average moved and the solver error rose to 1.2 (Marlins) / 3.6 cm (Win 21) until its hand points were re-chosen so that its offsets from the grip equal the other three's (left hand 10.5 u ahead of and 0.36 u under the grip height; reload hand 4.25 u ahead): `gen-tppose.js` Win 21 `left: [21.0, 6.1]`, `mag: [14.75, 5.95]`. Final per-gun solver error, cm (hold / aim / sprint / reload):

| Gun | hold | aim | sprint | reload |
|---|---|---|---|---|
| marlin39a | 0.1 | 0.1 | 0.1 | 0.1 |
| marlin336 | 0.1 | 0.1 | 0.1 | 0.1 |
| win21 | 0.1 | 0.1 | 0.1 | 0.1 |
| garand | 0.3 | 0.3 | 0.3 | 0.2 |

All within 0.5 cm. The re-derived item transforms / `tpHandTransform` / ADS values of the Marlins and the Garand (mountpoints, itemtypes, rustedgun copies, `player-tppose.json`, `tppose.json`) are committed, not reverted. `viewmodel.json` changed only for the Win 21 (anchors, pivots); `v06g-mech-clips.js --check` and the seed check are up to date.

## Hands (wave-2 rows kept, Win 21 only)
Emulator (`v06g-mech-clips.js --sheet win21`) and a real-client AutoShot round (lock taken and released, scratch data path, 5 warm-up frames before every clip keyframe): hip, ADS, sprint, `break-open` (t 0.15-1), `shellInsert` / `break-insert-r` (0.2-0.85), `break-insert-l`, `break-close`, third person hold / aim / front / sprint / reload; 40 captures, 0 errors in `autoshot.log`. Results: the left hand holds the forend about 4 in ahead of the frame and drops with the barrels (it rides `barrels`); the right thumb is on the top lever, then the right hand brings each shell from below right to its chamber, then returns to the wrist for the close; every frame of the four clips has the hands on the parts they work. No clip timing, no C# changed. The break angle (-35 deg) is unchanged; the barrels now swing about a pivot 1.7 u further forward, so the breech lifts about 1 u higher (a wider gap for the shell, as on the real action with its pin ahead of the water table).
ADS: the breech and frame fill less of the lower picture than before; the bead and rib read clearly (the lever lies lower, 0.3 u under the old height).

## Checks
- `tools/release.ps1 -Check`: RELEASE PIPELINE PASSED (validate-refs, completeness, lang, `dotnet test`, build, boot test `errors=0`).
- `node tools/shapepreview/pistol-hands.js`: exit 0, all four pistols dR 0.000 cm.
- Not run: `tools/reliability/sweep.ps1` (handbook shows the gun's icon only; the item ids are unchanged).

## Evidence (`docs/reports/img/v06p-win21/`, all model-only or in-game)
`model-side.jpg` (model-only orthographic views), `game-poses.jpg` (hip, ADS, sprint, third person hold / aim / front), `game-reload.jpg` (every reload phase and the third-person reload / sprint). The overlay sheets with the photo are not committed.

## Known gaps
- The checkered wrist band is a diagonal band on the grip front only (the photo's zig-zag boundary is not copied).
- The forend tip is a small slab, not a full round-over; the model has no forend latch other than a small catch; the tang safety is a small slider (the photo shows no separate one).
- The photo is of one gun (Model 21, 30 in); other barrel lengths are not offered.
