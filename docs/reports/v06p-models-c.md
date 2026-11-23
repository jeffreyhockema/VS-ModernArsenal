# v06p-models-c: Thompson M1928A1, M1 Garand, BAR M1918 model polish

Branch `v06p-models-c`. Files: `tools/modelgen/gen-v06g.js` (thompson / garand / bar blocks plus one new material key), regenerated shapes, detail atlases (and rust variants) and mount points of the three guns, `tools/modelgen/v06g-parts.json`, `config/viewmodel.json` (anchors of the three guns, Thompson `sight` and `parts.mag`), `tools/shapepreview/v06g-viewmodel-seed.js` (same Thompson sight and mag parts), and the restored overlay tool `tools/proportion/overlay.js` with `refs-v06p.json`.

## Method: photo overlay at true scale (same technique as the first batch)
`tools/proportion/overlay.js` was restored from git history (`9976802^`) and extended: `align: "butt"` registers the model's x = 0 on the photo's butt (so a photographed gun with another muzzle device than ours still lines up), `tilt`/`bty` level a tilted photo, `BASEDIR` overlays another shape set (used for the "before" images), reference table in `tools/proportion/refs-v06p.json`. Run: `REFDIR=<photo folder> node tools/proportion/overlay.js thompson|garand|bar --live` writes `tools/proportion/out/<gun>-overlay-live.png` (blue = our side silhouette, dotted grid 1 u, orange 5 u, green dotted = bore line). Photos stay in a scratch folder outside the repo. The committed overlays (`docs/reports/img/v06p-models-c/*-overlay-before-after.jpg`, top = before, bottom = after) contain the photos at 45 % opacity, so licences and credits are listed here.

| gun | photo (Wikimedia Commons) | licence / credit | scale basis |
|---|---|---|---|
| Thompson M1928 | `Thompson SMG M1928, AM.006516, 01.jpg` | CC BY 4.0, Armemuseum (Swedish Army Museum) | 813 mm (32 in) muzzle to butt, aligned at the butt; cross-checked with the 50-round drum (6.4 in measured, real ~6.5 in) |
| M1 Garand | `M1 Garand rifle - USA - 30-06 - Armemuseum.jpg` (upper rifle) | public domain, Armemuseum | 1107 mm (43.6 in) |
| BAR M1918 | `BarM1918VWM.jpg` | public domain | 1194 mm (47 in); shows the original M1918: no bipod, no flash hider |

Cross-check photos (not committed): `Army Heritage Museum B.A.R..jpg` (public domain; an A2 with bipod, tilted, shape only) and `Submachine gun M1928 Thompson.jpg` (CC BY-SA 3.0, Stefan Kuehn). Caveats: the Swedish Thompson is an M1928 with a horizontal forend, no Cutts compensator and a 50-round drum, so the stick magazine position is taken from the drum well; photo perspective and scale error are about 3 %.

## Decisions
- Thompson: the M1928A1 keeps the vertical foregrip with the Cutts compensator and finned barrel (the horizontal forend is the M1/M1A1), so the vertical grip stays (it is also the mod's underbarrel mount). 20-round stick, no drum.
- BAR: the item is named "M1918", so the model is the original 1918 pattern: plain crowned muzzle, no flash hider, no bipod, no carry handle.
- Wood: new material key `woodg` (same `wood-walnut` texture file, so rust and camo pipelines are unaffected; only the generated detail atlas is lifted ~30 % warmer and lighter): issue walnut for the three guns' stocks. Finishes: Thompson blued, Garand and BAR `parkerized-dark`.

## Deviations found by the overlay and what was done
u = model unit (31.25 mm = 1.23 in); "rel" = height above the bore line.

### Thompson M1928A1
| feature | before | after (photo) |
|---|---|---|
| receiver | x 9.2..17.4, top +0.75, bottom -0.6 (bore sat 0.65 u too low in it) | x 6.9..17.4, top +0.1, bottom -1.15 (bore runs just under the receiver top) |
| stock | heel -0.5, toe -4.25 (nearly in line with the bore) | heel -2.85, toe -5.85, joins the receiver bottom at x 7.3 (about 2.4 u more drop) |
| pistol grip | x 9.6..11.0, 14 deg rake | x 11.0..12.85 at the top, 20 deg rake (1.8 u further forward) |
| trigger / guard | trigger x 11.5, guard bottom -2.15 | trigger x 13.2, guard bottom -2.75 |
| magazine | x 12.75..13.95 (1.45 u too far back), 4.4 in tall | x 14.2..15.4, to -5.3 (20 rd, ~5.7 in) |
| actuator knob | x 15.5, +1.05..+1.38 | x 14.1, +0.28..+0.72 (on the receiver top) |
| rear sight | x 9.4..10.4, leaf top +1.7 | long low base x 6.9..8.7, peep leaf at +0.95 |
| sight line | +1.45 (0.5 u above the real sights) | +0.95 front and rear (`viewmodel.json` sight updated) |
| fins / nut | fin radius 0.48, no nut | 0.42, barrel nut added |
Remaining within about 0.3 u. By design: the vertical A1 foregrip (the photographed gun has the horizontal forend), Cutts compensator (not in the photo).

### M1 Garand
| feature | before | after (photo) |
|---|---|---|
| receiver face | 18.3 | 17.6 (was 0.7 u long; handguard moved with it) |
| rear aperture sight | x 10.0..11.0 | x 11.0..12.0 (real knob centre x 11.9) |
| front handguard | rel -0.15..+0.55 | rel -0.85..+0.5 (real handguard ~1.35 u deep) |
| front sight | x 32.7..33.4, 1 u behind the gas lock end | x 33.6..34.3 on the gas-lock end |
| gas cylinder | box | round, x 30.4..33.6 (matches the photo to 0.1 u) |
| trigger guard bow | bottom -2.2 | -2.65 |
| stock outline | heel -1.0, toe -5.0 | unchanged: within 0.3 u of the photo (butt, comb, wrist, grip, belly) |

### BAR M1918
| feature | before | after (photo) |
|---|---|---|
| receiver | x 10.5..21.0 (1.4 u too long at the front) | 10.5..19.6, barrel collar at 19.6 |
| forearm | x 21..27.5, rel -1.4..-0.2 | x 18.6..25.4, rel -2.1..-0.15 (deep, starts at the receiver front) |
| gas tube / front swivel | tube from 27.75, swivel at 31.7 | tube from 25.65, swivel on the forearm underside at 24.8 |
| magazine | x 13.25..16.0 (0.7 u too far back), bottom -4.25 | x 13.95..16.9, bottom -5.25 (3 u long) |
| trigger | x 11.6 | x 12.0 |
| muzzle | A2 flash hider to 38.2 | plain crowned muzzle at 38.2 (M1918) |
| front sight | x 35.3..35.9 | x 34.4..35.0 (photo 34.5); an earlier pass of mine had moved it to 36.3, wrong |
| stock, receiver top, rear sight hump, trigger guard | | within 0.3 u, unchanged |

## Animation names, transforms, bug fixed
All animated names and pivots kept: Thompson `mag` group (`mag`, `mag_base`, `mag_rib`) and `charging_handle*` (pivot moved to x 14.1 with the knob); Garand `bolt`, `op_rod*`, `clip*`; BAR `mag`, `charging_handle*`. Bug from my first pass fixed: `mag_rib` was not in the Thompson mag parts list in `viewmodel.json` / the seed script. Re-ran `derive-transforms.js --write` and `derive-anchors.js --write`: only the three guns' mount points/transforms and anchors changed (Thompson gripR, trigger, selector, magwell, mag, charge; BAR gripR, trigger, mag, Garand none), the other guns' files only differed by line endings and were reverted. `v06g-mech-clips.js --check`: up to date. Rust variants regenerated (only these three guns changed).

## Verification
Before/after overlays in `docs/reports/img/v06p-models-c/`. AutoShot (lock taken and released): hip, ADS (aperture and front post both visible), third person side and front, ground icon, hotbar, sling on the back, Thompson and BAR live reloads, Garand `enbloc-reload` and `enbloc-ping` keyframes; sheets in the same folder (`*-ingame.jpg`, `reloads.jpg`, `hotbar-sling.jpg`). The reloads, magazine swaps and clip insert play correctly.

## Notes for wave 2 (hands)
- Thompson: grip, trigger and magazine moved 1.8 u forward; the hand anchors are re-derived but deserve a visual pass.
- Garand and BAR ADS: the rear sight block fills the screen centre and the aperture is small; consider a lower sight pose. BAR hip: the left hand sits low under the receiver.
