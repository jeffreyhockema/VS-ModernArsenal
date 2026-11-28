# Modern Arsenal: visual audit of non-gun items (attachments, ammo, cases, handloading, parts, grenades, gear)

> Part of the 0.510 asset audit ([v051-asset-audit.md](v051-asset-audit.md)). Captures and crops named below are under [img/v051-audit/items/](img/v051-audit/items/) as JPG; raw captures were not kept. Sound spectrograms were not kept.

Evidence: real client 1.22.7 shots in `..\shots`, crops in `sheets\` (this folder). Repo untouched. `emu_fp_scope_kit_supp.png` is from `tools/shapepreview/emu-render.js` (output in git-ignored `tools/shapepreview/out/emu`).
Hotbar slot numbers follow `..\build-list.js` (1..0 left to right).

Key sheets (all under `sheets/`):
1. `strip_ammo.png` hb_ammo_pistol / rifle / shot rows (trays)
2. `zoom_cases_handload_att.png` hb_cases / hb_handload / hb_att rows at 2x
3. `strip_misc.png` cases, handload, tools_att, att
4. `menu_misc.png` test-menu grid: cases (once-fired / worn / tired), primers, dies
5. `menu_parts.png` test-menu grid: gun parts
6. `att_hip_zoom.png` reddot on AK, scope and ACOG on M4A1, M1911 attachment at hip
7. `att_mounted.jpg` all mounted attachments, hip and ADS
8. `fp_held_ammo_press_grenade.png` first person held: ammo box, crude press (nothing visible), frag grenade
9. `emu_fp_scope_kit_supp.png` emulator: held scope / gunkit / suppressor sit in the bottom-right corner
10. `ground_handload_ammo.jpg`, `ground_att_parts.jpg` dropped items

## 1. Ranked problems

| # | Asset | View | Problem | Evidence | Sev | Fix / owner |
|---|---|---|---|---|---|---|
| 1 | All non-gun held items (ammo, crude press, reloading press, bulletmould, dies, blackpowder, gunkit, scope, suppressor, sling, holster) | first person | Nothing visible when the item is selected: the model sits in the bottom-right corner, behind the hotbar or below the frame (emulator: only 556 bullet tips and a gunkit corner show). Only grenades are held where you can see them. The player cannot see the early-game press / mould / powder in hand. | `fp_held_ammo_press_grenade.png` (left, middle empty); `emu_fp_scope_kit_supp.png`; every `hand_*` shot except grenades | 7 | `tools/shapepreview/derive-transforms.js` MISC rows (tpHandTransform): lift and centre in view, `--write`, merge. |
| 2 | Primers (`primer`, `-smallrifle`, `-largerifle`, `-shotshell`, `-50bmg`, `-largepistol`) | icon / ground | Identical model and texture for all sizes; early-game player cannot tell small pistol from large rifle from shotshell. | `hb_handload` slots 1-5 identical; `menu_misc` rows 7-8 | 6 | `tools/datagen/gen-handloading.js` + `tools/modelgen-misc.js` primer: per-type cup colour / box size / label tile. |
| 3 | Case icons (13 calibers x 3 tiers) | icon | Icon is auto-fitted, so .22 LR (0.8 u), 9mm, .38, .357 (1.1 u) and 50 BMG (4.7 u) look the same size; clump of 2-3 standing cases plus one lying case, low-left in the slot and covered by the stack count. 556 / 3006 / 50bmg rows near-identical. Once-fired vs worn differ by a slight darkening; only tired (olive) reads. | `hb_cases` 1-10 (`zoom_cases_handload_att.png` row 1); `menu_misc` | 6 | `tools/modelgen-misc.js` casing (arrangement), `derive-transforms.js` (scale by real size), `tools/texgen/ammo-types.js` (stronger worn tint). |
| 4 | Optics lens (acog, scope, `gunpart-lens`) | hip / ADS mounted | Lens is a flat black square with one diagonal white highlight: the art-triage "blue reticle sticker" survives in another form; reads as a hole, not glass. | `att_hip_zoom.png` top-right and bottom-left; `hb_att` slot 10 | 6 | `tools/modelgen-misc.js` / `tools/texgen-misc.js`: teal coating tile with small reflection; unused `lensclear.png` / `reddotlens.png` could serve. |
| 5 | Attachments: scale and colour (reddot, scope, acog) | hip / ADS | Reddot is a black block as tall as the AK receiver and covers much of the sight picture at ADS; scope wider than its mount; all seven are near-black, so silhouettes blur (reddot, laser and extmag look alike in `hb_att`). Density 10 px/u vs guns 2 px/u. | `att_hip_zoom.png`; `att_mounted.jpg` (ak47/m4a1/m249/scarh att0 ADS) | 6 | `tools/modelgen-misc.js`: shrink reddot about 30 % in height, open hood; anodised/tan accent colours; re-bake mat tiles to 2 px/u. |
| 6 | 12 case dies | icon / hand | Identical grey knurled die for all calibers, including the early .22 die and 556 die (`hb_handload` 9, 10). | `hb_handload` slots 9-10 | 5 | `gen-handloading.js` casedie: caliber band / label tile, height by case length. |
| 7 | Laser | icon | Reads as a black box with a vent grille (`hb_att` slot 6), not as a laser. | `zoom_cases_handload_att.png` row 3 slot 6 | 5 | `tools/modelgen-misc.js` laser: cylindrical emitter with red front lens, smaller body. |
| 8 | Ammo trays | icon | Hue per caliber now mostly works, but: .357 and .38 same purple tray (pistol 5-6), 9mm and 9mm-HP share a tray (only the tip colour differs), rifle trays 1, 5, 6, 8, 10 are near-identical olives/khaki; label strip is an empty white bar. The .22 LR (early game) tan tray with grey tips resembles the bp pistol trays. | `strip_ammo.png` | 5 | `tools/texgen/ammo-types.js` + `modelgen-misc.js`: glyph / colour band on the label strip, unique tray colour per caliber. |
| 9 | Ammo rocket | icon | 44 x 6 px sliver in the slot (`hb_ammo_shot` slot 9). | `strip_ammo.png` row 3 slot 9 | 5 | `derive-transforms.js` MISC ammo-rocket: diagonal 3/4 pose. |
| 10 | Frag grenade (and flash) | first person | Grenade fills about a third of the screen height under an oversized glove that covers the lever; spoon loop floats above the glove. | `fp_held_ammo_press_grenade.png` right; `hand_grenade-flash` | 5 | `derive-transforms.js` grenade rows / `derive-anchors.js` grenade anchors: scale about 0.7, fingers on the body. |
| 11 | Iron vs steel gun parts | icon | Identical models (`menu_parts` row 1: Iron Short = Steel Short barrel; Iron/Steel Large Receiver; firing mechanisms). Parts are now mid-grey (old "near-white" fixed); every barrel is one thin diagonal line. | `menu_parts.png` | 4 | `tools/datagen/gen.js` / `modelgen-misc.js`: per-material texture (iron brown-grey, steel blue-grey). |
| 12 | Foregrip, extmag | icon | Foregrip has alternating ring bands (zebra remains); extmag is a flat black bar with notches, no magazine curve. | `zoom_cases_handload_att.png` row 3 slots 5, 7 | 4 | `modelgen-misc.js`: finger grooves; curved profile plus base plate. |
| 13 | Ground size / contrast | ground | .22 LR box, blackpowder, primer, casedie read as 3-6 px dots at 1.5 m; black attachments vanish on grass. | `ground_handload_ammo.jpg`, `ground_att_parts.jpg` | 3 | Min ground scale in `derive-transforms.js` ground rows. |
| 14 | Third person | tp | The front view hides the held item for every item; no side view captured, poses not judged. | `handtp_*` | 3 (unverified) | Capture `tpside` for non-gun items. |
| 15 | Blackpowder / casedie / press icons, gunkit | icon | Icons sit about 4 px low; gunkit mat UV stretched 32.8x. | `hb_handload` 7; `hb_tools_att` 1-3; static audit #5, #10 | 3 | `derive-transforms.js`; `modelgen-misc.js` gunkit UV. |
| 16 | Static findings still apply | n/a | UV stretch on spoons, label_strip, case bodies. | `static/audit-static.md` | 3 | as listed there |

## 2. art-triage.md status (my scope)
- Optics lens "blue reticle sticker": still present (black square with diagonal highlight), see #4.
- Rivet texture on scope tubes: not visible at hip, ADS or in icon; resolved.
- Extended mag zebra ribs: present, milder (#12).
- Lumpy 12ga shells: improved; smooth red tubes with brass base in trays; hull clump still busy.
- Indistinguishable ammo trays: partly fixed, remaining overlaps in #8.
- Foregrip zebra rings: still present.
- Gun parts near-white: fixed (mid-grey); but iron = steel (#11).
- Flash grenade hole stickers: not visible in the icon (black cylinder); small white eyelets still visible on top in `hand_grenade-flash`.

## 3. Fine
- Ammo box icons (shape, tip colours for AP / incendiary / HP readable at 40 px), 12ga boxes, 40mm pair.
- Crude press and reloading press models, bullet mould, blackpowder keg, priming compound tin, gun repair kit.
- Bayonets (blade plus grip colour differ), suppressor, M203 icon, rusted barrel and mechanism (orange-brown reads), holster and sling icons.
- Ground: rocket, 50 BMG, 12ga, presses readable.
