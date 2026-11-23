# v0.6 polish, wave 1: integration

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
