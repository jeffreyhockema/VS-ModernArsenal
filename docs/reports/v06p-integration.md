# v0.6 polish, waves 1 and 2: integration

Branch `v06p-integration`, from `main` at `1d65641`. The four wave-1 branches were merged with `git merge --no-ff`, in this order, after reading each branch's report:

| # | Branch (tip) | Merge commit | Conflicts |
|---|---|---|---|
| 1 | `v06p-pistols` (`0dd3d7e`) | `c9c9a3c` | none |
| 2 | `v06p-models-a` (`064c2e1`) | `8c3374d` | none (then the seed fix `dd80476`, below) |
| 3 | `v06p-models-b` (`095696d`) | `969e5a1` | `tools/proportion/overlay.js` (add/add) |
| 4 | `v06p-models-c` (`12f0344`) | `b67ea05` | `tools/proportion/overlay.js` (add/add), `tools/shapepreview/v06g-viewmodel-seed.js` |
| | regenerated outputs | `a4529c4` | |

## Conflicts and how they were resolved

### `tools/proportion/overlay.js`: one tool and one refs file
All three model branches restored the overlay tool from `9976802^`:
- **models-a** restored it verbatim. Its changes went into a copy, `overlay-v06.js`: its own REF table (Marlin 39A, Marlin 336, Model 70), the env options `GL` (output scale) and `DY` (vertical model offset), and a partial `align: 'butt'` (silhouette only).
- **models-b** added one REF row (`sw27`).
- **models-c** moved the table to `refs-v06p.json` (Thompson, `thompson_b`, Garand, BAR, `bar_b`). It also added:
  - a complete `align: "butt"`: crop window, grid and mm ticks follow the butt;
  - `tilt` / `bty` to level a tilted photo;
  - `R.gun` aliases for second photos of the same gun;
  - `BASEDIR` for "before" overlays;
  - `REFJSON`;
  - live shapes by default (the staged folder was deleted in the 0.500 cleanup).

  It also committed `tools/proportion/refs.json`, the table of the retired `overlay-b.js`. That file is identical to `9976802^` and nothing reads it.

The result is one tool, `tools/proportion/overlay.js`:
- It is models-c's version, so it stays as close to the original as the new features allow.
- The inline `REF` keeps the seven original rows (m1911, m9, deagle, mp5, ump45, m4a1, ak47). `refs-v06p.json` is merged over them, and it now holds every pack row: models-a's three, models-b's `sw27` and models-c's five.
- models-a's `GL` and `DY` env options were added.
- `overlay-v06.js` and the orphaned `refs.json` were removed. `v06p-models-a.md` has a note where it names `overlay-v06.js`.

I smoke-tested the tool on dummy grey photos for `m1911` (inline row), `thompson` (butt), `bar_b` (tilt) and `sw27`, with `DY` set: all four render. No photos were committed.

### `v06g-viewmodel-seed.js` vs the live `viewmodel.json`
- models-a edited the live file directly, because `seed --write` also added a Garand `sounds` block.
- The cause: `v06g-mech-clips.js` owns the `sounds` key of the guns it lists, and deletes it for the Garand, because the en-bloc clips carry the `enbloc-insert` / `enbloc-ping` events (v06g-mech, `5c99d27`). The seed's SEED table still had the old block, and the seed only fills in keys that are missing.
- Fix (`dd80476`): the SEED Garand entry no longer has `sounds`, with a comment explaining why.
- At the models-c merge: the SEED Thompson line from models-c (`mag_rib` and sight y 6.95) was combined with that fix. **models-c had changed only the SEED line.** The `POSES` table, which overwrites, still said `thompson: { sight: [13.0, 7.45, 8] }`, so a seed run would have put the old sight back. POSES now says 6.95 too.
- Now `v06g-viewmodel-seed.js --write`, then `v06g-mech-clips.js` (`--check`: up to date), then `derive-anchors.js --write` reproduce the live `viewmodel.json` exactly.

### `tools/modelgen/gen-v06g.js`, `v06g-parts.json`
- These merged without conflicts. All three branches' changes are kept:
  - models-a: the `SKIN` mode / `SKINNED` set and `marlinLeverSlant`;
  - models-b: the win21 / sw27 blocks;
  - models-c: the `woodg` material key.
- `tools/texgen/gen-v06g.js` was not changed by any branch: the per-gun painting is in the model generator.
- Regenerating all eight guns gives byte-identical shapes, detail atlases and mount-point geometry to the branches' committed outputs. So each branch's guns came through unchanged, and no branch's helper change touched another branch's gun.

### `viewmodel.json`
- It auto-merged: pistols (`categories.pistol.hipAlign`, the `pistolTriggerOff` pose, `revolver-shot.grip`), the models-a lever pivots and Marlin sight x, the models-b sw27 / win21 anchors, and the models-c Thompson sight, `mag_rib` and anchors.
- The generators reproduce it (see above).

### Line endings
- The repo has `core.autocrlf=true` and no `.gitattributes`, so the generators' LF writes show as modified in `git status`.
- Each time, `git add -u` cleared them with no content change (94 files after the full run). No line-ending-only change is committed.

## Regenerated files (`a4529c4`)
The generators were run in the `tools/release.ps1` order:
1. `modelgen/gen-v06g.js`, `texgen/gen-v06g.js`, `texgen/rust.js`
2. `v06g-viewmodel-seed.js --write` and `v06g-mech-clips.js`
3. `release.ps1` (the always-run chain: `gen-tppose --write`, `derive-transforms --write`, `derive-anchors --write`, `gen.js` with merge-transforms, `gen-rusted`, ...)

Real changes, all pack guns only:
- **Rust variants** `textures/item/gun/rust/sw27/detail.png` and `rust/win21/detail.png`. models-b changed both detail atlases but never re-ran `rust.js`. The rust variants of the other six guns were already current.
- **Third-person poses** (`tools/tppose/tppose.json`, `patches/player-tppose.json`):
  - the `hunt`, `m70`, `tommy` and `revolver` groups (aim / hold / sprint / reload, first and third person);
  - per-gun entries for marlin39a, marlin336, win21, model70, thompson, garand and sw27;
  - the grips moved with the new models, and the branches had not re-run `gen-tppose`.
  - No animation of the 14 older guns changed.
- **Item transforms, `tpHandTransform`, ADS view-model values and `view` matrices** of the 8 pack guns:
  - in `config/mountpoints/*.json` and `itemtypes/gun/*.json`;
  - in their `itemtypes/rustedgun/*.json` copies.

Unchanged by the regeneration: shapes, detail atlases, palette tiles, `viewmodel.json` (seed, clips, anchors), `en.json` and every file of the other guns.

**A second full run** leaves no content diff:
- `release.ps1 -Models -Textures -SkipTests -SkipBoot` runs all 48 steps, including every model and texture generator of the 14 older guns.
- After it: `v06g-viewmodel-seed.js --write`, `v06g-mech-clips.js` and `derive-anchors.js --write`.

## The pistol hand invariant after the S&W grip change
models-b changed the S&W Model 27's `grip_frame` (wider, toe 0.6 u further back, bottom 0.5 u higher), so `gripR` / `gripL` moved. `hipAlign` places each pistol by its `gripR` palm at load time, so the alignment follows the new anchor automatically:

- **`node tools/shapepreview/pistol-hands.js`: exit 0.**
  - Hip and sprint: M9, Desert Eagle and S&W Model 27 have `dR 0.000 cm` against the M1911A1.
  - Firing-hand palm at the hip: [15.25, -12.79, 31.33] cm for all four.
- `PistolHipAlignTests` (10 tests) pass in `dotnet test`.
- The S&W's support hand moved about 1.2 cm up compared with the pistols report (L palm [12.7, -12.34, 30.13] cm, was [12.79, -13.52, 30.20]), because the new grip moved its `gripL` anchor. That hand is not normalized by design (it follows each gun's grip).

## Checks on the final tree
- **`tools/release.ps1 -Check`: RELEASE PIPELINE PASSED** (13 steps, 157 s).

  | Step | Result |
  |---|---|
  | `merge-lang --check` | current, 1097 keys |
  | `gen-partmaps --check` | OK |
  | validate-json | OK |
  | validate-refs | 0 errors, 134 warnings (see below) |
  | validate-completeness | 0 errors, 22 warnings (same as main) |
  | **lang-coverage** | 0 errors, 0 warnings: 8 translations at 1097/1097 keys |
  | check-guide-links | 672 links, 0 broken |
  | test-ballistics | OK |
  | loudness `--check` | OK |
  | `dotnet test` | **468 passed**, 0 failed |
  | `build.ps1` | 0 warnings; `dist/modernarsenal_0.600.0-pre.1.zip`, 8670 KB |
  | **boot test** | **`errors=0`** |

- **validate-refs warnings: main 128, now 134.** All six new ones are "texture declared but unused" on pack shapes, compared against an archive of main:
  - `woodg` on bar, garand and thompson (thompson's `wood` warning became `woodg`);
  - `woodl` on marlin39a and model70 (the SKIN palette);
  - `shellred` on sw27;
  - `chrome` on win21.

  The pack shapes declare their palette keys next to the shared detail atlas, so this warning is the pack's known pattern.
- `v06g-mech-clips.js --check`: up to date. `zfight.js`: 0 pairs.
- **Handbook / tooltip sweep** (`tools/reliability/sweep.ps1`, real client, AutoShot lock): **PASS**.
  - 198 handbook pages: 21 guide, 171 item, 6 block; 0 failed.
  - 189 tooltips: 0 failed.
  - 0 `[Error]` lines apart from the known AutoShot exit crash.
- **AutoShot round** (lock `%TEMP%\ma-autoshot.lock` taken and released, scratch data path, login copy removed): 33 shots, 88 captures.
  - Guns: the 8 pack guns and the M1911A1, M9 and Desert Eagle.
  - Per gun: hip, ADS, and one reload frame at clip t 0.5, after 5 warm-up frames.
  - Reload clips: the pistols' `reloadEmpty`, Thompson `reloadEmpty`, `tube-insert-front` / `-gate`, `break-open`, `revolver-open`, `m70-round-insert`, `enbloc-reload`, `mag-empty-ar`.
  - Sheets: `img/v06p-integration/pack-hip-ads-reload.jpg` and `img/v06p-integration/pistols-hip-ads-reload.jpg`.
  - Result: every model and texture renders, the reload clips move the parts (magazines out, Garand clip, Model 70 bolt, Win 21 barrels, S&W crane), and nothing is missing or misplaced.
  - All four pistols show the hand and gun at the same hip spot.
  - The ADS clutter on the Marlins, Model 70, Win 21, Garand and BAR is the known wave-2 item from the model reports, not a regression.
  - 0 errors in `autoshot.log`.

## Docs touched
- `docs/DEVELOPMENT.md`: two rows in the previews table, for `tools/proportion/overlay.js` (with `refs-v06p.json`) and `tools/shapepreview/pistol-hands.js`.
- `docs/reports/README.md`: index rows for the five v06p reports.
- `docs/reports/v06p-models-a.md`: a note that `overlay-v06.js` was merged into `overlay.js`.

No player-facing text changed: README, CHANGELOG and translations are untouched. The pistols report's proposed CHANGELOG lines are left for the release pass.

## Notes for wave 2
- The model reports' hand and animation notes all still apply:
  - re-derived anchors on the Marlins, Model 70, Thompson and BAR;
  - ADS clutter on the Marlins, Model 70, Win 21, Garand and BAR;
  - the Win 21 forend hand placement;
  - the S&W rest pose moved by `hipAlign`.
- After any further pack model change:
  - run `gen-tppose --write` as well as derive-transforms / derive-anchors (the branches skipped it);
  - run `texgen/rust.js` after a detail atlas change;
  - run `pistol-hands.js` after any pistol change.

# Wave 2: hands (v06p-hands-a with v06p-photo2, v06p-hands-b)

The branch continues from `48ace74`. I read the three branch reports first.

| # | Branch (tip) | Merge commit | Conflicts |
|---|---|---|---|
| 1 | `v06p-hands-a` (`225ab7c`, contains `v06p-photo2` `39651da`) | `b295f95` | none |
| 2 | `v06p-hands-b` (`e81e69f`) | `52db5bd` | `config/viewmodel.json` (generated) |
| | generator order fix | `add8368` | |
| | Garand re-derived | `d0092d9` | |

## The merges
- **The generator sources merged without conflicts.** Both branches kept all their additions:
  - `derive-anchors.js`:
    - hands-a: its override block for the Marlins, the Model 70 and the Win 21, plus the optional anchors `lever`, `shellR`, `shell2R` and `recvL`, and the `shell` override object;
    - hands-b: the per-gun `extra` field and the rows for the Garand, BAR, Thompson and S&W.
  - `v06g-mech-clips.js`: hands-a's lever, tube, gate, break and Model 70 clips; hands-b's Garand, BAR, Thompson and revolver clips, `inspectFrom`, `duration`, Thompson and BAR in `GUNS`, and its `POSES` writer.
  - `v06g-viewmodel-seed.js`: hands-a's poses `huntTrigger`, `huntTriggerOff` and `forendL` and its `adsDist` overrides; hands-b's Garand `adsDist` 0.22 and the BAR SEED line without `clips`.
  - `gen-tppose.js`: hands-a's Marlin hand points.
  - `gen-v06g.js`: photo2's Marlin 336 block and hands-b's larger Garand / BAR apertures (`peepSight` radius 0.17 / 0.15).
- **`viewmodel.json`** (generated) was rebuilt from the merged generators: the seed with `--write`, then `v06g-mech-clips.js`, then `derive-anchors.js --write`.
  - A key-by-key check against both branch tips: every `guns.*` entry, clip and `arms.poses` entry equals the version on the branch that changed it.
  - All six new poses are present. No other key differs.

## Third-person `hunt` group (shared by the Marlin 39A, Marlin 336, Win 21 and Garand)
`gen-tppose` per-gun solver error on the merged tree, in cm:

| Gun | hold | aim | sprint | reload |
|---|---|---|---|---|
| marlin39a | 0.1 | 0.1 | 0.1 | 0.1 |
| marlin336 | 0.1 | 0.1 | 0.1 | 0.1 |
| win21 | 0.2 | 0.2 | 0.2 | 0.1 |
| garand | 0.3 | 0.3 | 0.3 | 0.2 |

- All four are within the 0.5 cm limit.
- hands-b had measured the Garand at 0.5 / 0.7 cm on the old group. hands-a's re-chosen Marlin points brought it to 0.3 / 0.2.
- The other groups are unchanged: m70 (Model 70), bar, tommy (Thompson) and revolver (S&W) all at 0.0 cm.

## The generator "instability": cause and fix
**Symptom.** v06p-photo2 and v06p-hands-a reported that every full release run rewrote a few Garand values, for example the item `viewModel.adsZ` 0.641 -> 0.655, and earlier some 39A and Win 21 values.

**Finding 1: this was not generator drift. It was a stale state.**
- `gen-tppose` solves one animation per pose group, and `hunt` is shared by both Marlins, the Win 21 and the Garand.
- photo2's Marlin 336 re-fit and hands-a's re-chosen Marlin points changed that shared animation.
- That legitimately changes the other group members' outputs: `tpHandTransform`, the ADS offsets (derived relative to the hold pose) and `view.tp`.
- Both branches reverted those per-gun files as "drift" (photo2: Garand, 39A, Win 21; hands-a `a671b05`: Garand). So the committed tree was not what the generators produce, and the next run rewrote the files again.
- **Proof:** I put the `48ace74` hunt pose back (`tppose.json` and `player-tppose.json`) and re-ran `derive-transforms`. It reproduces the committed Garand values byte for byte. With the merged pose, the Garand gets the new values.
- Those are committed in `d0092d9`.

**Finding 2: two real order dependencies, fixed in `add8368`.**
1. **The seed and the clips ran too late.** `derive-transforms` reads `guns.<id>.sight` from `config/viewmodel.json` for the ADS transforms. But `v06g-viewmodel-seed.js` and `v06g-mech-clips.js` were not in `release.ps1`; DEVELOPMENT.md said to run them by hand afterwards. So a sight change reached the item transforms only on the next run.
   - Both now run in `release.ps1` before `gen-tppose` and `derive-transforms`. `derive-anchors` still runs after them.
   - `-Check` runs `v06g-viewmodel-seed.js --check` (new) and `v06g-mech-clips.js --check`.
   - The seed's `--write` only rewrites the file when it changes.
2. **The palette tiles ran after the models.** Every model generator (gen-a, gen-b, modelgen-misc, gen-v06g) colours its detail atlases from `textures/item/gun/mat/*.png`. With `-Models -Textures`, the tiles (`texgen/gen.js`, `texgen/gen-v06g.js`) were written after the models, so a palette change needed a second run.
   - The tiles now run first. The rest of `-Textures` (rust, camo, ...) still runs after the models, because it reads their detail atlases.

Other inputs I checked, with no issue:
- `derive-transforms` reads the item JSON (category; textures, which do not affect geometry) and `tppose.json`, both written earlier in the chain.
- `derive-anchors` reads the shapes and the mount-point keys from modelgen.
- `inspectFrom` reads only the hand-written `inspect-rifle`.

**Test.** I ran `release.ps1 -Models -Textures -SkipTests -SkipBoot` twice in a row with the new order, all 52 steps. The resulting git trees are identical (`f7badfa`), so the second run leaves no diff. DEVELOPMENT.md (pipeline steps and the gun-pack paragraph, including the shared-group note) and the `release.ps1` header document the order.

## Checks on the final tree
- **`node tools/shapepreview/pistol-hands.js`:** exit 0. All four pistols are at dR 0.000 cm (hip and sprint).
- **`v06g-mech-clips.js --check`:** up to date.
- **`tools/release.ps1 -Check`: RELEASE PIPELINE PASSED** (15 steps, including the two new checks).

  | Step | Result |
  |---|---|
  | validate-refs | 0 errors, 134 warnings |
  | validate-completeness | 0 errors, 22 warnings |
  | lang-coverage | 0 errors |
  | `dotnet test` | 468 passed |
  | `build.ps1` | 8671 KB zip |
  | boot test | `errors=0` |

- **`tools/reliability/sweep.ps1`: PASS.** 198 handbook pages and 189 tooltips, 0 failed, 0 `[Error]` lines.
- **AutoShot round** (AutoShot lock taken and released, scratch data path, login copy removed): the 8 pack guns, 32 shots, 72 captures, 0 errors in `autoshot.log`.
  - Per gun: hip, ADS, one mid-reload keyframe after 5 lead-in frames, and third-person hold (side).
  - Mid-reload frames:
    - 39A `shellInsert` t 0.5
    - 336 `shellInsert` t 0.5
    - Win 21 `shellInsert` t 0.45
    - Model 70 `shellInsert` t 0.4
    - S&W `reloadEject` t 0.45
    - Thompson `reloadEmpty` t 0.55
    - Garand `reloadEmpty` t 0.5
    - BAR `reloadEmpty` t 0.6
  - Sheets: `img/v06p-integration/wave2-hands-a-guns.jpg` and `wave2-hands-b-guns.jpg`.
  - They match the branches' after-sheets:
    - the 39A held up, muzzle high, with the left hand at the port;
    - the 336 rolled, with the right hand at the gate;
    - the Win 21 broken over the left hand, the right hand bringing the shell from below right;
    - the Model 70 right hand over the open action;
    - the S&W muzzle up, with the left hand on the cylinder and the rod;
    - the Garand thumb on the clip along the right of the receiver;
    - the Thompson and BAR magazine changes;
    - the larger Garand and BAR aperture rings at ADS;
    - all third-person hands on the guns.

## Docs
- DEVELOPMENT.md: the generator order and the reason for it, the gun-pack paragraph, and the shared-group note.
- `tools/release.ps1`: header and steps.
- `docs/reports/README.md`: rows for photo2, hands-a and hands-b.

## Notes
- **Supersedes the wave-1 note.** The seed and `v06g-mech-clips.js` now run inside `release.ps1`, so a plain `release.ps1` run is the whole chain (add `-Models -Textures` after a model or texture change).
- **When a gun of a shared third-person group changes, commit the other members' re-derived transforms.** The shared groups are `hunt` (Marlins, Win 21, Garand) and the older groups (rifle, smg, ...). Those changes are real.
- The known limits in the hands-a and hands-b reports stand:
  - the 39A inner tube is not animated;
  - the Thompson magazine catch is on the right side of the model;
  - shared category clips use the stock trigger poses;
  - the S&W stays in the right hand while loading.
