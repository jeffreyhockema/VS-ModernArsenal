# v06p-ads: ADS clutter audit of the 15 older guns (branch `v06p-ads`)

## Method
- Emulator (`tools/shapepreview/ads-audit.js`): per gun and optic, renders the ADS pose with the right hand only, the left hand only and no arms, and reports the share of the centre region (middle 50 % x 60 %) that each hand covers in front of the gun, plus the nearest depth. `--sheet` makes a contact sheet.
- Real client (AutoShot, lock taken, scratch data path, 1.2 s settle, default FOV): `tools/shapepreview/autoshot/v06p-ads-run.ps1 -Tag before|after` (40 shots: every gun, red dot / ACOG / scope on the 8 optic guns, M4A1 + M203 in GL mode). The game picture matches the emulator.
- ACOG and scope shots show the lens overlay (hands and gun are hidden by it) and are clean for every gun; the sniper rifles and RPG-7 use the scope overlay too. Red dot and iron sights are what the table grades.

## Audit and fix
| Gun | Before | Cause (emulator) | Fix | After |
|---|---|---|---|---|
| R870 (iron, red dot) | Cluttered: big dark block of hand in the middle | Right hand 17 % of the centre region, nearest point 0.28 (wrapped thumb, hand high on the wrist, beside the rear sight); left thumb up beside the forend | `derive-anchors.js` row: firing hand lower on the wrist (`at` y 0.0, `zShift` 1.8, as the Win 21), `huntTrigger` pose (thumb along the side), support hand `forendL` | Right hand 4 % (iron), 0.2 % (red dot); sight and bead visible, a slim wrist and the left forearm at the edges |
| SPAS-12 (iron, red dot) | Mildly cluttered: dark right-hand block to the right of the receiver wedge | Right hand 4.4 % of the centre, nearest 0.38 | `huntTrigger` pose and `zShift` 0.5 on the pistol grip, `forendL` | Right hand 1.2 % (iron), 0.1 % (red dot); the hand still wraps the grip (close-up checked) |
| M1911A1, M9, Desert Eagle | Readable: rear and front sight at the centre; the hands sit under and behind the slide (5 % and 4 %, nearest 0.5) | none worth fixing | none | unchanged |
| MP5, UMP45, M4A1, AK-47, SCAR-H, M249 (iron / red dot) | Readable; only the left forearm at the lower left edge, no right hand in the centre | none | none | unchanged |
| M40A3, Barrett M82, RPG-7 | Readable (scope overlay) | none | none | unchanged |
| M79 | Readable (leaf sight at the centre) | none | none | unchanged |
| M4A1 + M203 (GL mode) | Readable: tall GL leaf sight, bead in the window, no hand in the picture | none | none | unchanged |
| All optic guns with ACOG / scope | Clean (lens overlay) | none | none | unchanged |

The R870 adsDist was left at the shotgun 0.4: raising it (0.5, 0.6) pushed the gun away and left the same hand mass (17 % to 15 %), so the hand pose and position were the cause, not the distance.

## Hip, sprint and reload unchanged: proof
- `viewmodel.json` changes only `guns.r870.anchors` and `guns.spas12.anchors` (the generators reproduce it). No sight, adsDist, clip or pose entry changed.
- `tools/shapepreview/ads-dump.js` dumps the gun, part and both-hand matrices of every gun at hip, sprint and every clip at 11 phases: all guns (the 13 other old guns and the 8 pack guns) are byte-identical before and after. Only the R870 and SPAS-12 hand matrices differ in all 68 states: the hand poses and the right-hand position change in every state (hip, sprint and reload too), because the hand anchors are state-independent. The gun matrices and sights do not move, so ADS stays exact (sights on the view axis; the anchors are not used by the pose).
- R870 and SPAS-12 over hip, ADS, sprint and every clip: IK reach gap 0.0 cm, max stretch 1.27 / 1.24, identical to before.
- `node tools/shapepreview/pistol-hands.js`: exit 0, all pistols `dR 0.000 cm`.

## Regeneration and checks
- `release.ps1 -Models -Textures -SkipTests -SkipBoot`, then the seed `--write`, `v06g-mech-clips.js`, `derive-anchors.js --write`, run twice: git tree identical (`0967696a`), the only generated change is `viewmodel.json` (the two anchor sets).
- `tools/release.ps1 -Check`: PASSED (boot test clean).
- Evidence: `docs/reports/img/v06p-ads/` `ads-before-all.jpg` / `ads-after-all.jpg` (15 guns, alphabetical), `ads-*-optics.jpg`, and `ads-changed-before-after.jpg` (R870 and SPAS-12, iron and red dot, before left / after right).

## Files
`tools/shapepreview/derive-anchors.js` (an override block after the pack rows, marked `v06p-ads`), `ads-audit.js`, `ads-dump.js`, `autoshot/v06p-ads-shots.js`, `autoshot/v06p-ads-run.ps1`, `viewmodel.json`.
