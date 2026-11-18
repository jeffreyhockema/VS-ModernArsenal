# Proportion audit - models A (m1911, m9, deagle, mp5, ump45, m4a1, ak47)

STAGED ONLY. Nothing under `ModernArsenal/assets/**` was touched. Merge from:
`tools/proportion/staged/assets/modernarsenal/{shapes/item/gun,config/mountpoints,textures/item/gun/<id>/detail.png}`.
Generator: `node tools/proportion/gen-a.staged.js` (reads the live mountpoints, writes only to `staged/`).
Overlay tool: `node tools/proportion/overlay.js <gun> [--live]` -> `tools/proportion/out/<gun>-overlay.png` (live shape -> `<gun>-overlay-live.png`).

## Merge notes (important)
- **Mountpoints**: the staged files = live file with ONLY the 6 point keys (`muzzle, eject, optic, muzzleAttach, underbarrel, magazine`) replaced; `transforms`, `holdAnimation`, `viewModel`, `view` are copied unchanged from live. The model space moved, so the lead must re-derive transforms AND check anything in `viewModel`/`view` that holds model-space coordinates (ADS sight point etc.). New muzzle positions (x,y): m1911 (6.9, 4.1), m9 (6.8, 4.4), deagle (8.5, 4.4), mp5 (21.3, 6.6), ump45 (21.6, 7.8), m4a1 (27.0, 7.45), ak47 (27.5, 6.55) - exact values are in the staged JSON (every gun is shifted so its lowest rotated corner is at y = 0).
- Element names and prefixes are preserved (`slide*`, `mag1..n`, `charging_handle`/`charge_handle`, `bolt*` n/a, `trigger`, `hammer*`, `sight_*`, `selector`, `cocking_handle`, `mag_baseplate`, ...). New elements only add names (`slide_serr_R1..`, `rail_rib1..`, `stock_strut*`, `*_L` mirrors, `mag_paddle_*`, ...). A few element names no longer exist because the geometry changed: m1911/m9 `slide_serr_*` now are real ridge boxes; M4 `stock_mid` became `stock_b/c`; MP5 `stock_b/c` re-purposed as the A3 tube pieces; UMP `stock_rod_*`/`stock_brace_*` replaced by `stock_arm_*`/`stock_strut*`; AK `gas_tube_rear` -> `gas_tube_core`, `rear_sight_base/leaf` kept, `dust_cover_rib` kept.
- **MP5 changed from the A2 fixed stock to the A3 retractable (tube + plate) stock**, because the best free reference photo is an A3 and the overlay matches it (overall 680 mm, stock extended).
- Axes unchanged (32 u = 1 m, muzzle +X, up +Y, z centre 8).
- Arbitrary rotation angle used once: AK pistol grip is `-11.25` deg (the real grip leans ~14 deg; 0 or 22.5 both looked wrong in the overlay). Pistol/rifle grips are -22.5, mags use 0/22.5/45.

## 2x resolution (addendum)
- Geometry authored at 0.5 u precision where the part is >=0.5 u; thin real parts use their true thickness (sight blades 0.25 u, barrels 0.5 u, rail ribs 0.25 u wide x 0.25 u tall, slide serration ridges 0.2 u wide x 0.15 u proud). Smallest boxes are 0.1-0.15 u (serration ridges, hole plates, rib bases); everything else >= 0.25 u.
- Shape UV space unchanged (`textureWidth/Height` 64 on the shapes). Detail atlases are **128x128 PNG** (2x pixels per UV unit); decals painted at 12 px/unit (pistols) and 6 px/unit (SMG/rifles) of model space. `tools/shapepreview/render.js` samples them correctly (uv / textureWidth x image width) - verified on all 7.
- Shared palette textures are untouched (UV 0-32 on the 64 space; the regenerated 64x64 tiles work as-is).

## Element counts / atlas

| gun | elements before -> after | atlas before -> after | overall length (u) before -> after | height incl. sights/mag (u) before -> after |
|---|---|---|---|---|
| m1911 | 22 -> 33 | 64 -> 128 | 6.85 -> 7.0 | 4.55 -> 4.94 |
| m9 | 25 -> 35 | 64 -> 128 | 6.6 -> 6.6 | 4.75 -> 5.25 |
| deagle | 23 -> 46 | 64 -> 128 | 8.05 -> 7.9 | 5.25 -> 5.53 |
| mp5 | 35 -> 41 | 64 -> 128 | 21.3 -> 21.3 | 9.19 -> 8.71 |
| ump45 | 35 -> 47 | 64 -> 128 | 21.6 -> 21.6 | 9.8 -> 10.0 |
| m4a1 | 41 -> 68 | 64 -> 128 | 27.1 -> 27.0 | 10.2 -> 9.35 |
| ak47 | 41 -> 47 | 64 -> 128 | 27.5 -> 27.5 | 10.56 -> 7.46 |

(Counts are conservative: more could be added, e.g. M4 rail ribs on the handguard sides, but the overlays already match closely.)

## Real dimensions (sources)
Wikipedia infoboxes (en.wikipedia.org, fetched via the MediaWiki API) unless noted; 1 u = 31.25 mm.

| gun | overall length | barrel | height | width | source / note |
|---|---|---|---|---|---|
| M1911 | 216 mm (6.9 u) | 127 mm (5 in) | ~140 mm (4.4 u) | ~32 mm grip | Wikipedia "M1911 pistol" (length); height/barrel from the standard Colt 5.5 in x 5 in spec |
| M9 | 217 mm (6.9 u) | 125 mm | 137 mm (4.4 u) | 38 mm | Wikipedia "Beretta M9" (Beretta spec) |
| Desert Eagle Mk VII | ~273 mm (8.7 u, 6 in barrel; 10.75 in) | 152 mm (6 in) | 159 mm (6.25 in, 5.1 u) | 32 mm (1.25 in) | Wikipedia "IMI Desert Eagle" (barrel/height/width); overall length 10.75 in is the Magnum Research spec for the 6 in barrel (not stated in the infobox text I fetched) |
| MP5 | 680 mm stock extended (21.3 u) | 225 mm | 260 mm (8.3 u) | 50 mm | Wikipedia "Heckler & Koch MP5" |
| UMP45 | 690 mm extended (21.6 u) | 200 mm | not on Wikipedia; model ~10 u from the reference photo | ~50 mm | Wikipedia "Heckler & Koch UMP" |
| M4A1 | 838 mm extended (26.2 u) | 368 mm (14.5 in) | not on Wikipedia; ~9.3 u from the photo | - | Wikipedia "M4 carbine" |
| AK-47 | 880 mm (27.5 u) | 415 mm | not on Wikipedia; ~7.5 u from the photo | - | Wikipedia "AK-47" |

## Reference photos (reference only, never shipped; downloaded to the agent scratchpad `refimg/<gun>/`, processed only with ffmpeg)
| gun | file (Wikimedia Commons) | author | license |
|---|---|---|---|
| m1911 | https://commons.wikimedia.org/wiki/File:M1911A1.png | M62 | CC BY-SA 3.0 |
| m9 | https://commons.wikimedia.org/wiki/File:M9-pistolet.jpg | (public domain) | Public domain |
| deagle | https://commons.wikimedia.org/wiki/File:Desert-Eagle-p1030134.jpg | Rama | CC BY-SA 2.0 fr |
| mp5 | https://commons.wikimedia.org/wiki/File:MP5.jpg (MP5A3, stock extended) | Dybdal / Mattes | CC BY-SA 3.0 |
| ump45 | https://commons.wikimedia.org/wiki/File:HKUMP45.JPG | Asams10 | CC BY-SA 3.0 |
| m4a1 | https://commons.wikimedia.org/wiki/File:Colt_m4_carbin,Used_by_Taiwan_Taipei_City_swat_team,left_side.jpg (RIS M4, sling/optic clutter) | TWJunDa2002 | CC BY-SA 4.0 |
| ak47 | https://commons.wikimedia.org/wiki/File:AK-47_type_II_noBG.png | Nemo5576 | CC BY-SA 4.0 |

Registration per photo (muzzle tip x, rear-most x, bore y at the muzzle) is hand-measured and stored in `tools/proportion/overlay.js` (`REF`). Perspective/lens distortion in the photos is not corrected (the M9 and deagle photos are slightly oblique), so ~3-5% length error is possible; that is why the overlay length can differ from the real figure slightly.

## Comparison: what the audit found (before -> after, from the overlays)
Overlay images: `tools/proportion/out/{m1911,m9,deagle,mp5,ump45,m4a1,ak47}-overlay.png` (blue = our side silhouette, faint photo behind, grid every 1 u / 0.5 u for pistols, orange = 5 u lines, dotted green = bore line, green ticks = 50 mm). Also `*-preview.png` (render.js views of the staged shapes).

| gun | main errors before | after |
|---|---|---|
| M1911 | bore far too low in the slide (slide top only +0.4 u above the bore, real +0.6 u); grip 1.7 u wide (real 1.3), frame/slide too fat; hammer/beavertail too low; barrel/sights chunky (1 u) | slide 0.9 u tall, top +0.6 above bore; grip 1.3 u at -22.5 deg, panels 0.25 u; 0.25 u sight blades, 0.5 u muzzle crown; 8 serration ridges; overlay lines up to within ~0.1 u |
| M9 | barrel sat 0.5 u under the slide top (real: barrel top at slide top); trigger guard too small; grip off | open slide with 0.5 u chrome barrel flush with the top, slide 0.8 u, guard 2.15 u deep, grip moved; overlay matches |
| Deagle | slide too short and shroud blocky; rail too high; grip too thin | long slide (dx -7.6..-0.8), stepped triangular 3-layer chrome shroud, 9-rib Picatinny rail, 2.0 u wide grip |
| MP5 | grip/mag leaned the wrong way and 1.8 u wide (real 1.0 u); fixed A2 stock instead of the A3 of the reference; handguard/front sight 1-2 u off | slender 1.0 u curved mag (3 segs, embedded in the well), A3 tube + plate stock, paddle releases, hood front sight 2.1 u above bore; matches |
| UMP45 | skeleton stock too low/fat, mag 1.8 u wide, receiver proportions off | flat skeletal stock (plate, arms, 3-step strut), 1.2 u wide straight mag, ribbed rail (12 ribs), side rails; strut stepping fixed after the first overlay |
| M4A1 | barrel/handguard ~2.4 u too long and the front sight 2.3 u too far forward (real sight is 4.5 u behind the muzzle); rail 0.6 u too high; mag too long | RIS handguard x-range and A-frame sight per photo, 14 + 10 rail ribs as geometry, flash hider 1.4 u, stock 4.1 u tall at the buttpad, near-straight 2.2 u STANAG |
| AK-47 | stock 0.7 u too high, handguards ~2 u too far forward, front sight on the gas block (real: at the muzzle), grip leaned too much, front sight 0.8 u too tall | wedge stock in 6 steps, handguards/gas tube/gas block/front sight per photo, cleaning rod, grip -11.25 deg, 4-seg banana mag (0/22.5/22.5/45) |

Real-vs-model numeric summary (model values from the staged shapes; "bore" = muzzle y):

| gun | length real / model | barrel+shroud ahead of handguard | receiver/slide height | mag protrusion below frame (model) | grip angle (real / model) | sight height above bore (real / model) |
|---|---|---|---|---|---|---|
| m1911 | 6.9 / 7.0 | 5 in barrel, bushing 0.9 u | slide 0.9 / 0.9 | grip 3.1 u | 17 / 22.5 | 0.7 / 0.6-0.85 |
| m9 | 6.9 / 6.6 | exposed barrel 3.8 u | slide 0.8 / 0.8 | grip 3.3 u | ~19 / 22.5 | 0.35 / 0.45 |
| deagle | 8.7 / 7.9 (rear of hammer excluded) | shroud 4.9 u | slide 0.9 / 0.9 | grip 2.7 u | ~16 / 22.5 | 0.5 / 0.8 |
| mp5 | 21.3 / 21.3 | barrel 1.6 u | 1.65 / 1.65 | mag 4.5 u, 3 segs | 24 / 22.5 | 2.0 / 2.1 |
| ump45 | 21.6 / 21.6 | hider 1.9 u | 1.7 / 1.7 | mag 6.5 u straight | 20 / 22.5 | 2.3 / 2.3 |
| m4a1 | 26.2 / 27.0 | 4.0 u incl. hider | 2.0 / 2.0 | mag 4.4 u, 2 segs | 28 / 22.5 | 2.05 / 2.05 |
| ak47 | 27.5 / 27.5 | 6.7 u from handguard | 1.85 / 1.85 | mag 5.4 u, 4 segs | 14 / 11.25 | 1.55 / 1.55 |

(Lengths measured in the photos include hammer/butt overhangs, hence the small differences against infobox values; the M4A1 photo gun length is 27.0 u vs the 26.2 u spec because the photo's stock is longer than a stock-extended standard M4 stock.)

## Verification
- JSON parse + six faces per element + UVs inside 0-64 + textures defined: all 7 OK.
- `tools/shapepreview/render.js` previews inspected for all 7 (no gaps; mags embedded in wells, grips extended into frames).
- Overlays inspected after the final changes for m1911, m9, deagle, mp5, ump45, m4a1, ak47 (ump45/ak47 re-rendered once more after the stock-strut and mag-curve fixes).

## Open items for the lead
1. Re-derive transforms after merging (all model-space coordinates moved; viewModel/view keys that contain model-space points must be revisited - ADS sight alignment in particular, since the sight heights relative to the bore changed).
2. Pistol slides in the preview are not split from their sights/serrations; whichever code animates `slide` should also move `slide_serr_*`, `sight_*`, `slide_front`, `barrel_tip`-like parts as before (same name prefixes as the old models).
3. The M4A1 photo carries a sling/optic; the stock outline there is partly estimated.
