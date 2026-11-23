# v06p-models-a: proportion and finish pass on Marlin 39A, Marlin 336 and Winchester Model 70

Branch `v06p-models-a`. Guns: `marlin39a`, `marlin336`, `model70`. Hand placement and animation tuning were not touched (wave 2); notes at the end.

## Method
- `tools/proportion/overlay.js` restored verbatim from `9976802^`. `tools/proportion/overlay-v06.js` is a copy with this pass's reference table plus `GL` (output scale), `DY` (vertical model offset, to absorb photo tilt) and `align: 'butt'` options (v06p-integration: merged into `overlay.js`, with the reference rows in `refs-v06p.json`). Reference photos live outside the repo (scratch folder; `tools/proportion/out/` is git-ignored). Overlays were not committed because they embed the photos (licences below need attribution / share-alike).
- Photos (Wikimedia Commons, fetched into a scratch folder): `Marlin 39A.jpg` (CC BY-SA 3.0), `Winchester Model 70 Classic Featherweight .300 WSM.jpg` (CC BY 4.0). A side photo of a 336 could not be fetched (`Marlin 336W.png` was rate-limited / refused), so the 336 follows the 39A photo (same Marlin lever layout) plus published 336C figures.
- Variants: 39A = standard 24 in barrel, 40 in OAL (1016 mm); 336 = 336C carbine, 20 in barrel, 38.5 in OAL (978 mm); Model 70 = 24 in sporter barrel, 44.5 in (1131 mm), pre-64 Standard / Classic Featherweight .300 WSM pattern (the photographed gun). Overall lengths already matched (the muzzle and barrel line up in the overlay).

## Measured deviations (before) and the fix, in u (1 u = 31.25 mm), relative to the bore
| gun | part | before | photo | now |
|---|---|---|---|---|
| 39A | receiver | x 10.0..15.0 (5.0 long) | 10.45..14.0 (+collar) | 10.45..14.2 + collar to 14.5 |
| 39A | forend start | 15.0 | 14.0 | 14.2, top +0.12, bottom -1.25 |
| 39A | comb at the receiver | -0.5 (blocky step to the tang) | ~-0.1 | -0.1, smooth slope from heel -1.2 |
| 39A | toe / belly | -5.25 / -3.25 | -4.9 / -3.0 | -4.9 / -3.0 |
| 39A | lever loop | 2.25 wide, bottom -2.6 flat | 3.6 wide, bottom -3.15 at the rear, slanted up to -2.25 at the front | new `marlinLeverSlant` helper, same element names |
| 39A | rear sight | x 21.25 | x 15.4 on a 2.4 u dovetail base | x 15.4 + `rear_sight_base` |
| 39A | hammer / spur | behind the receiver, spur +0.5 | spur tip +0.65 over the tang | moved onto the receiver rear |
| 336 | receiver | 9.4..15.6 (6.2 long) | 5.9 in published | 9.8..14.4 + collar |
| 336 | stock | comb -0.5 step, belly -3.5 | as 39A | comb -0.1 at x 9.6, toe -5.0, belly -3.4 |
| 336 | lever loop, rear sight | flat loop, sight x 19.75 | as 39A | slanted loop (-3.3 rear), sight x 16.2 on a base |
| M70 | heel / comb / toe | -1.4 / -0.75 / -5.25 | -0.55 / -0.35 / -3.9 | same as photo |
| M70 | belly, grip cap | -3.75, -4.0 | -2.9, -3.1 | -2.9, -3.12; grip leans 26 deg (was 16) |
| M70 | forend | x 17.5..28.0, 1.25 u deep | tip x 24.9, deepest -1.35 at the receiver rising to -0.78 | 17.5..24.9, sloped belly (new `forend_belly`, 4.4 deg), black tip cap |
| M70 | guard / floorplate | bottom -2.45 / -1.75..-2.0 | -2.1 / -0.9..-1.1 | -2.2 / -0.85..-1.1; trigger and a floorplate release |
| M70 | rear sight | x 21.75 | (real sight radius ~15 in) | x 20.45 on a base |

After the changes the outline sits within about 1 u of the photo everywhere that reads in first person (stock, forend, lever, guard); the remaining gaps are the grip cap (0.3 u) and the photo's perspective tilt (`DY -0.45`, about 0.1 u over the length).

## New details (cuboid level)
- 39A: butt spacer line, take-down screw with slot on the left plate, lever pin heads both sides, receiver collar, rear-sight base.
- 336: saddle-ring stud and ring on the left, collar, lever pin heads, rear-sight base, take-down seams.
- M70: butt spacer, fine-checkered wrist panels both sides, checkered forend panel moved onto the sloped belly, bolt stop (left), cocking piece (named `bolt_body_cocking`, so it rides with the bolt), rear-sight base, guard release.
- Element counts: 39A 42 -> 46, 336 46 -> 51, M70 47 -> 56 (the polished 14 are 40..70).

## Textures
`SKIN` mode in `tools/modelgen/gen-v06g.js` (`SKINNED` set = these three ids; every other gun keeps the exact old swatches, byte-identical output verified by regenerating all eight): walnut with cathedral figure, pores and mineral streaks; blue-black blueing with fine polish lines and a soft sheen; finer 3 px diamond checkering. Texel density is unchanged (2 px per u on the same 128 px atlases as the polished guns). Rust variants regenerated (`tools/texgen/rust.js`; only these three changed).

## Animated names and pivots
Kept: `lever*` (39A/336), `bolt`/`bolt_b` (Marlins), `bolt_body*`, `bolt_shroud`, `bolt_safety`, `bolt_stem`, `bolt_knob` (M70), `round_load*`. Changed pivots: lever pin 39A `[14.05, 4, 8]` -> `[13.2, 4, 8]`, 336 `[14.4, 3.75, 8]` -> `[13.35, 3.75, 8]` (in `v06g-mech-clips.js`, rewritten into `config/viewmodel.json`). Ran `v06g-mech-clips.js`, `derive-transforms.js --write`, `merge-transforms.js`, `derive-anchors.js --write`; only these three guns' entries changed (checked with `git diff --ignore-space-at-eol`; the CRLF noise on other files is autocrlf). ADS sight x for the two Marlins moved 12.5 -> 10 (`v06g-viewmodel-seed.js` POSES and the live `viewmodel.json`) because the real rear sight is 3 u from an eye at 12.5 and became a solid blob; at 10 it is 5.4 u away. The M70 keeps its optic-mount sight x of 14.5.

## Verification
- Offline overlays against the photos (above), `zfight.js` 0 pairs, `v06g-mech-clips.js --check` clean.
- AutoShot (lock held, scratch data path): hip, ADS, sprint, third person front/side, ground drop, lever-cycle and bolt-cycle/open/insert/close keyframes with warm-up frames, for all three guns. Sheets in `img/v06p-models-a/`: `*_main.jpg` (hip, ADS, third person, ground) and `*_lever.jpg` (lever cycle). Levers swing about the new pins; the M70 bolt lifts and slides as before (keyframes inspected in the run).
- Tests 458/458, validate-json/refs/completeness 0 errors, lang-coverage 0, `build.ps1`, boot test `errors=0`. The handbook sweep was not run (no handbook text or item list changed).

## Notes for wave 2 (not changed here)
- ADS for the three guns still shows a cluttered foreground (receiver, hand, hammer) like the shipped state (compare `img/v06g-poses/04-ingame-ads.jpg`): the M70 eye sits on the optic mount over the receiver and the receiver reads as a dark mass; the Marlin rear sights are better than before but still large. The comb is now higher on the M70 and Marlins, so an ADS eye height / adsDist retune is worth a look.
- Anchors re-derived: 39A/336 right hand now sits ~0.5 u further back on the wrist; M70 grip anchor moved up ~1 u with the new grip; left-hand forend anchors moved back ~0.4 u. Hands were not retuned.
- Inventory icon (GUI) was not captured in the client (the icons preset only drops the gun on the ground); the gui transforms were re-derived from the new mount points.
- A 336 side photo would allow a true overlay for that gun.
