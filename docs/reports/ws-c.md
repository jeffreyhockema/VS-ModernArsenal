# WS-C report: quality infrastructure, audio, compatibility

Workstream C of `docs/reports/premium-audit.md`. All items done; nothing committed. `powershell -File tools/release.ps1 -Check` PASSES on the current tree (12 steps, about 100 s including the boot test: `ready=True errors=0`).

## What was added

| Item | Where | Notes |
|---|---|---|
| C1 release pipeline | `tools/release.ps1` | `-DryRun` (print the plan), `-Check` (read-only: no generator writes; staleness checks `merge-lang --check`, `gen-partmaps --check`, then validators, tests, Release build+zip, boot test), full mode, `-SkipGen -SkipTests -SkipBoot -Install -ExtraMods`, `-Models -Textures -Sounds` for the slow generators. PASS/FAIL table, stops at the first failing step with its name, exit 1. Verified failing: a scratch asset copy without `recipes/grid/gun-m4a1.json` stops at "validate: completeness" with exit 1. |
| Generator order (always) | script header | gen-feedback, gore gen-targets, gore gen-partmaps, tppose gen-tppose --write, derive-transforms --write, derive-anchors --write, gen.js (items, recipes, lang, guide, merge-transforms), gen-rusted, gen-showcase --merge-lang, gen-guide (second pass, now sees the rusted items), merge-lang. Asset switches: models (gen-a/b, misc, rack, arms, dummy, gore chunks), textures (texgen gen/misc/rust/camo/arms, fxgen, gore decals/flecks), sounds (gore sounds, soundsrc process.js only when `$env:SOUNDDL` exists, then loudness). **The full (non-Check) run was NOT executed** (it rewrites item JSON while art batches are mid-edit); only its `-DryRun` plan and the `-Check` run. |
| C2 completeness validator | `tools/merge/validate-completeness.js` (`--json`, `--strict`, env `MA_ASSETS` for scratch copies) | Errors: no name; no source (grid/smithing/loot/trader/allow-list; rotation variants share their family's source); ammo caliber fired by no gun; attachment fits no gun; rusted gun restores to a missing gun; part used by no recipe/restoration; gun without fire/dry/jam/reload sound; gun hidden from the handbook; missing handbook lang keys; **any non-.ogg or non-Ogg file under `assets/*/sounds/`**. Warnings: missing descriptions, orphan shapes/textures/sounds (heuristic: names built in C# are matched by directory). Currently 0 errors, 19 warnings (11 `gore/chunk-*` shapes that are probably loaded by built names, `wood-splinter1/2` and `impact-flesh1/2` sounds that look unreferenced: check before deleting). |
| C6 unit tests | `tests/ModernArsenal.Tests/` (xUnit 2.9.2, offline NuGet cache) | **68 tests, all green**: FirearmProps parsing/category defaults/clamps, FirearmStats.Compute with attachments, falloff, jam formula (base, wear squared, reliability floor, worn bonus), ArsenalConfig Sanitize/IsGunDisabled/overrides/legacy TestMenu, TestMenuGate.Normalize, GoreServerConfig clamps, ArsenalClientConfig.Clamp/keys, ammo type normalisation/props, AttachmentUtil.CanAttach/CacheKey, RestoreRules, gore material and caliber table lookups, packet-size budgets. Built with `Item`/`ItemStack` from JSON and a `DispatchProxy` world; no mod code was edited (everything needed was already `public`, so no `InternalsVisibleTo` file). Run: `"C:\Program Files\dotnet\dotnet.exe" test tests/ModernArsenal.Tests`. `tests/**/bin` and `obj` added to `.gitignore` and `git rm --cached` (an earlier checkpoint had tracked them; staged deletion only). |
| C3 boot test with extra mods | `tools/merge/boot-test.ps1 -ExtraMods <folder or zips> -FailOnError` | Copies the extra zips into the scratch mods dir (a user Mods folder is only read). `-FailOnError` exits 1 on `errors>0` or a server that never became ready; release.ps1 uses it. |
| C3 compatibility doc | `docs/COMPATIBILITY.md` | Researched on the web per mod: versions, keybinds, overlap risks, manual checklists, results log. Installed locally: only BetterRuins 0.5.7 (read-only listing); `ModsByServer` does not exist. Boot and client results are all "not run" (the user supplies the zips). |
| C5 loudness pass | `tools/soundsrc/loudness.js`, `tools/soundsrc/loudness-orig/` | See below. |
| C4 cleanup | `tools/_old/` (+ README) | Moved `transforms-misc.js` (already refused to run), `report-misc.js`, `proportion/*.staged.js`, and the git-ignored `proportion/staged/` and `backup-pre-merge/` (moved, not deleted). DEVELOPMENT.md table line updated. Nothing requires the moved scripts (remaining `transforms-misc` mentions are the generated `docs/transforms-misc.json`). |
| C7 performance | `docs/PERFORMANCE.md` | Measured: packet bytes per shot (107 B rifle core, 318 B shotgun volley, gore 135-148 B) as regression tests; gore W1 frame times cited. The FPS matrix and server tick are **pending**, with exact commands (the AutoShot harness needs a real client and a login copy; not run unattended). |
| Docs | `docs/DEVELOPMENT.md` (new section "Release pipeline, tests, loudness (WS-C)"), `docs/SOUNDS.md`, `tools/soundsrc/docs.js`, `ModernArsenal/CREDITS-SOUNDS.md` (one-line "loudness-matched" note) | |

## Loudness pass (C5)

The downloads that `process.js` needs are not cached (`SOUNDDL` points into a scratchpad of an old session), so this is the scripted gain-only fallback. `node tools/soundsrc/loudness.js --apply` measures each file with ffmpeg ebur128, applies `volume` plus an `alimiter` (ceiling -2 dBFS so the Vorbis encode stays below -1 dBTP), re-encodes mono 44.1 kHz Ogg Vorbis q5 and refines the gain up to 3 times (boosts are capped at +4 dB so nothing is crushed by the limiter). It always starts from the pristine copies in `tools/soundsrc/loudness-orig/` (taken on the first run, 2 MB, tracked by git), so it is idempotent and `--restore` undoes it. `--check` (run by release.ps1) fails unless every classified file is within +-1 LU of its target, true peak <= -1 dBTP, and the ladder holds (suppressed >= 10 LU below its class; pistol < smg < rifle < sniper < Barrett/RPG).

Metric: **maximum momentary loudness (400 ms window, LUFS-M)** of one shot, not the integrated value. The integrated loudness of a 0.5 s shot and a 2 s shot are not comparable, and the audit numbers varied by up to 4 LU between variants of one gun. For events up to 0.4 s the two are equal.

Deviation from the audit's absolute targets (pistol -20 ... Barrett -15, suppressed -30/-29): every shipped shot was already peak-normalised to -1 dBFS (about -20 LUFS-M), so absolute loudness can only go down from there without limiter squash. I kept the Barrett/RPG near today's level and stepped everything else down in a ladder: suppressed pistol -40 and suppressed rifle -37 (12 LU below their classes), pistol -28, SMG and magnum -26, rifle -25, battle rifle -24, shotgun -23, sniper -22, Barrett -20.5, RPG -19, explosions -15, handling -30, UI -31, casings -34, bench -30. Gore, grenade handling, bounces and tinnitus were left as authored. Net effect: guns are quieter overall than before (the game's sound slider compensates), and the relative levels now follow the class hierarchy.

Caveats: the M249 recording is limited by its own peaks (about -26 LUFS-M: SMG level rather than rifle level). Re-running `process.js` rebuilds masters at peak -1 dBFS: delete `loudness-orig/` (the `-Sounds` switch of release.ps1 does) and re-apply.

Before / after (max momentary LUFS-M; before = original masters):

| file | class | before | after | target |
|---|---|---|---|---|
| explosive/explosion1 | explosion | -12.5 | -15.1 | -15 |
| explosive/explosion2 | explosion | -13.4 | -15.1 | -15 |
| explosive/explosion3 | explosion | -10.3 | -15.0 | -15 |
| explosive/rocket-loop | rocket loop | -13.1 | -18.1 | -18 |
| weapon/ak47-fire1 | rifle | -19.8 | -25.1 | -25 |
| weapon/ak47-fire2 | rifle | -21.4 | -25.1 | -25 |
| weapon/ak47-fire3 | rifle | -21.5 | -25.1 | -25 |
| weapon/barrett-fire1 | barrett | -20.3 | -20.9 | -20.5 |
| weapon/barrett-fire2 | barrett | -20.6 | -21.0 | -20.5 |
| weapon/barrett-fire3 | barrett | -16.3 | -20.6 | -20.5 |
| weapon/deagle-fire1 | magnum pistol | -21.7 | -26.1 | -26 |
| weapon/deagle-fire2 | magnum pistol | -20.7 | -26.0 | -26 |
| weapon/deagle-fire3 | magnum pistol | -15.3 | -26.1 | -26 |
| weapon/hitmarker | ui | -34.9 | -31.2 | -31 |
| weapon/killconfirm | ui | -27.3 | -30.9 | -31 |
| weapon/m1911-fire1 | pistol | -20.9 | -28.2 | -28 |
| weapon/m1911-fire2 | pistol | -21.2 | -28.2 | -28 |
| weapon/m1911-fire3 | pistol | -15.6 | -28.1 | -28 |
| weapon/m249-fire1 | lmg | -26.9 | -26.4 | -26 |
| weapon/m249-fire2 | lmg | -27.0 | -26.4 | -26 |
| weapon/m249-fire3 | lmg | -26.1 | -26.3 | -26 |
| weapon/m40a3-fire1 | sniper | -20.8 | -22.0 | -22 |
| weapon/m40a3-fire2 | sniper | -20.0 | -22.1 | -22 |
| weapon/m40a3-fire3 | sniper | -17.6 | -22.2 | -22 |
| weapon/m4a1-fire1 | rifle | -22.4 | -25.2 | -25 |
| weapon/m4a1-fire2 | rifle | -23.0 | -25.2 | -25 |
| weapon/m4a1-fire3 | rifle | -19.8 | -25.1 | -25 |
| weapon/m9-fire1 | pistol | -20.9 | -28.2 | -28 |
| weapon/m9-fire2 | pistol | -20.9 | -28.2 | -28 |
| weapon/m9-fire3 | pistol | -23.3 | -28.2 | -28 |
| weapon/mp5-fire1 | smg | -21.6 | -26.2 | -26 |
| weapon/mp5-fire2 | smg | -21.9 | -26.1 | -26 |
| weapon/mp5-fire3 | smg | -21.8 | -26.1 | -26 |
| weapon/r870-fire1 | shotgun | -20.8 | -23.1 | -23 |
| weapon/r870-fire2 | shotgun | -21.3 | -23.2 | -23 |
| weapon/r870-fire3 | shotgun | -20.0 | -23.2 | -23 |
| weapon/rpg7-fire1 | rpg | -16.6 | -19.1 | -19 |
| weapon/rpg7-fire2 | rpg | -14.3 | -19.0 | -19 |
| weapon/rpg7-fire3 | rpg | -15.4 | -19.1 | -19 |
| weapon/scarh-fire1 | battle rifle | -20.4 | -24.0 | -24 |
| weapon/scarh-fire2 | battle rifle | -20.1 | -24.0 | -24 |
| weapon/scarh-fire3 | battle rifle | -20.8 | -24.0 | -24 |
| weapon/spas12-fire1 | shotgun | -21.7 | -23.0 | -23 |
| weapon/spas12-fire2 | shotgun | -21.3 | -23.1 | -23 |
| weapon/spas12-fire3 | shotgun | -18.9 | -23.1 | -23 |
| weapon/suppressed-pistol1 | suppressed pistol | -24.2 | -40.2 | -40 |
| weapon/suppressed-pistol2 | suppressed pistol | -20.0 | -40.1 | -40 |
| weapon/suppressed-rifle1 | suppressed rifle | -20.8 | -37.1 | -37 |
| weapon/suppressed-rifle2 | suppressed rifle | -21.9 | -37.1 | -37 |
| weapon/ump45-fire1 | smg | -20.9 | -26.2 | -26 |
| weapon/ump45-fire2 | smg | -19.4 | -26.2 | -26 |
| weapon/ump45-fire3 | smg | -19.1 | -26.3 | -26 |

| class | average after (LUFS-M) |
|---|---|
| suppressed pistol | -40.2 |
| suppressed rifle | -37.1 |
| casing | -34.0 |
| ui | -31.1 |
| bench | -30.3 |
| handling | -30.2 |
| pistol | -28.2 |
| lmg | -26.4 |
| smg | -26.2 |
| magnum pistol | -26.1 |
| (untouched) | -25.7 |
| rifle | -25.1 |
| battle rifle | -24.0 |
| shotgun | -23.1 |
| sniper | -22.1 |
| barrett | -20.8 |
| rpg | -19.1 |
| rocket loop | -18.1 |
| explosion | -15.1 |

## Not done / for others

- The full (non-Check) `release.ps1` generator run was not executed, to avoid clobbering in-flight art, WS-A and WS-B edits. WS-A's `gen.js` now also runs `gen-guide.js`, which the script accounts for.
- `docs/COMPATIBILITY.md` results and the live FPS / server tick numbers in `docs/PERFORMANCE.md` need a human with the game.
- Dead-tool candidates left in place (art territory): `tools/texgen/gen-killmarker.py` (Python, not installed; `textures/gui/killmarker.png` already exists) and `tools/modelgen/gen-a.old.js`, `gen-b.old.js`, `lib.old.js` (refuse to run without `--force-old`).
- For the owners: the 19 orphan-asset warnings from the completeness validator; `validate-refs` still reports 133 warnings (pre-existing).
- Gore W1's rifle-hit particle count (about 70-90) exceeds the stated Full budget of 60 (`docs/PERFORMANCE.md`, finding 1).
- `build.ps1` runs after `dotnet test` builds the mod in Debug into `ModernArsenal/bin/Debug` (harmless, ignored by git).
