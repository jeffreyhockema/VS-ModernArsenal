# 0.510 art batch D: materials and finishes

Branch `v051-art-finish`. Sheets: `img/v051-art-finish/` (`m1/m2/m3-before|after.jpg`: modern guns factory / rust / eight finishes in the emulator GUI view; `pack-before|after.jpg`: pack guns factory / rust; `tiles-before-after.jpg`: palette tiles, top = before; `overlays-before-after.jpg`: scope / ACOG / PGO-7 composited at 1600x900; `slots-before-after.jpg`: bench slot icons, top = before).

## #6 Bench charges a finish that cannot show (sev 6)
- Cause: `camo.js` skips the 8 pack guns (SKIP_CAMO) but the bench offered and charged for a finish anyway.
- `Shared/CamoUtil.cs`: `NoFinishGuns`, `CanFinishGun(id)`, `CanFinish(stack)`. `MABEGunsmithBench.TryApplyCamo` (server) refuses a non-factory finish on those guns with `bench-err-camo-nogun` before cost is checked (removing an existing finish is still allowed). `GuiDialogGunsmith.Finish.cs` shows `bench-finish-none` instead of the row. Rusted guns and the M79 were checked: rusted guns have no gun stack (no row, as before); the M79 has a camo atlas and takes finishes.
- Strings in `docs/lang-keys-v051-art-finish.json` (merged). Test `tests/ModernArsenal.Tests/FinishGatingTests.cs`. README and the finishes handbook text (`gen-showcase.js`, one sentence) now say only modern guns take finishes and that finishes repaint slide/barrel too.

## #7 Inconsistent repaint (sev 6)
- Cause: `BASE_MATS` had no steel, so guns whose body is gunmetal / steel-worn / blued (M9, Deagle, AK receiver, UMP45, M79) only changed wood and polymer; the Deagle had no atlas at all.
- `camo-defs.js`: `BASE_MATS` now includes gunmetal, blued-steel, steel-worn (tiny parts are still skipped by camo.js). The Deagle now has an atlas in all 8 finishes. See `m1-before/after.jpg`.

## #4 Walnut (sev 6)
- `gen.js wood()`: pores are 3 texel dashes at 0.84 instead of single 0.6 texels; grain streaks are long (new anisotropic `vnA`). The knots/holes on the Marlins and Model 70 actually come from the per-gun swatches in `tools/modelgen/gen-v06g.js skinPix` (batch A's file): there the pores are now 9 px dashes at -8..-10 (were 3 px at -15..-18) and the mineral streaks 40 px long. **Hand-off / ownership exception**: that is a 4-line edit in `skinPix` (plus `sw27` added to `SKINNED`, below); the other batch should keep it when merging.

## #5 material, #17 blued steel / polymer / shell-red
- `blued-steel` `#343a46` (sd 2.1) -> `#252a34` with brushed and polish bands: mean 47, sd 6.4, a deep blue-black. `polymer-black` sd 2.4 -> 5.5; `shell-red` sd 3.0 -> 4.6 (gloss streaks, scuffs). Gunmetal gets streaks. All blued shapes (ak47, barrett, m249, m40a3, r870, rpg7, scarh, spas12, thompson, win21 and the Marlins) inherit it through the tile average; checked in the sheets.
- S&W 27: it used the flat METAL swatch for its 15 blued regions; it now uses the `SKINNED` blued swatch (polish lines and a sheen with 2x brighter highlights). Pose is batch A's.

## #19 Rust
- `rust.js`: coverage is normalised: every metal/paint/brass region is thresholded at the quantile of its own noise that gives a target coverage (55 %, rising to 75 % when little of the atlas is metal), so no receiver panel stays factory and heavy-metal guns are no longer far more orange than polymer guns. Wood: half of the walnut stays (no more grey-beige ghost), dark rot, silvered grain. Polymer: brown runoff tint, never orange crust.

## #29 Temporal Rust, desert, arctic, cerakote
- `camo.js`: rustred is a darker, less saturated oxide ramp with black scale and lighter oxide rims (cyan stays on metal only). Desert has sprayed brown bands and dust specks; arctic cool blue-grey drifts and grime; cerakote shows soft grey wear patches and scuffs.

## #30 Scope overlays
- `gen.js genScope`, `tools/shapepreview/fxgen.js` (ACOG, PGO-7): hairline about 3 screen px, posts about 5, mil-dots 8 px discs with a faint light halo, clear interior (rim darkening only) with a thin tube ring; ACOG / PGO strokes 1.4-1.7x thicker; the lens circle radius 0.425/0.43/0.40 -> 0.38 of the height so it clears the hotbar strip.
- Hotbar: not hidden. The vanilla hotbar is an engine class (`HudHotbar` in VintagestoryLib) that would need a Harmony patch, and a z-order trick would also hide our own ammo HUD. Shrinking the circle removes the overlap. Not verified: how the zoomed view looks to players (the circle is about 11 % smaller).

## P3 slot icons
- `genSlot`: optic is a riflescope (ocular, tube, objective with lens cut-out, turret, rings, rail); muzzle is a barrel stub plus a can with baffle slits and a bore.

## Remaining / hand-offs
- Pack-gun detail swatches live in batch A's `gen-v06g.js`; further walnut tuning is there.
- `gen.js` also regenerates the gunsmith bench textures (wood/metal functions changed slightly).
- `lang-coverage` fails on the base branch (untranslated 0.510 keys); the remaining checks were run by hand.

## Checks and in-game round
- Full chain `release.ps1 -Models -Textures -SkipBoot` PASS up to `lang-coverage` (base-branch failure, untranslated 0.510 keys). By hand: guide links 0 broken, ballistics tests pass, loudness OK, 626 unit tests pass (incl. the new gating test), `build.ps1` ok, boot test errors=0 (first run hit a socket-permission clash with another process, second run clean).
- One AutoShot round at 1600x900 (`tools/shapepreview/autoshot/v051-finish-run.ps1`): `img/v051-art-finish/ads-after.jpg` (M40A3 scope, M4A1 ACOG, RPG-7 PGO-7, Barrett). Reticles are clearly visible, the lens is clean, and the circle ends just above the hotbar and touches the health bar only slightly. The hint text over the first shots is the harness's first-shot hint, not the overlay. No in-game "before" round was run (the audit's `world/scopes.jpg` is the before).
