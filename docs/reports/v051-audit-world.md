# Modern Arsenal visual audit: world assets (blocks, entities, GUI, arms, finishes, gore)

> Part of the 0.510 asset audit ([v051-asset-audit.md](v051-asset-audit.md)). Captures and crops named below are under [img/v051-audit/world/](img/v051-audit/world/) as JPG; raw captures were not kept. Sound spectrograms were not kept.

Read-only. Evidence: fresh AutoShot captures (`..\shots`), orthographic renders (`scripts\r_*.png`), emulator finish renders (`scripts\fin.js`, a copy of the static `sheet.js` that writes only here), texture contact sheets (`scripts\tex.js`, `texd.js`), and the Nov-21 ModDB images for the rack and gore (no fresh gore or rack evidence exists).
Not run: `gen-decals.js --sheets` (it also rewrites `textures/gore/decalatlas.png` in the repo), so the atlas was composited from the PNG directly.
Evidence caveat: `block_gunrack-north.png` shows no rack, only dirt debris (the wall block had no support in the test scene and broke). The rack was judged from `scripts\r_gunrack.png`, `hb_blocks` and `docs/moddb/img/09-gun-racks.jpg`.

Sheets live in `img/v051-audit/world/`:
S1 `c1_bench_steel_tripod.jpg`, S2 `c2_gel_melon_dummy_rack.jpg`, S3 `t_blocks.png` (block/dummy textures), S4 `arms_crop.jpg` (hip arms), S5 `scopes.jpg` (ADS overlays), S6 `f_a.png` + `f_b.png` (finishes on rifles), S7 `f_c.png` (finishes on old guns), S8 `t_camo_ak.png` (camo atlases, ak47), S9 `g_atlas_mid.png` (decal atlas), S10 `t_gui2.png` (slot icons, markers, mod icon).
Extras: `marlin_zoom.jpg`, `t_arms.png`, `t_gui.png`, `t_rust.png`, `cover_banner.jpg`, `ents.png`, `g_gunflecks.png`, `g_lensflecks.png`, `g_chunks.png`.

## 1. Ranked problems

| # | Asset | View | Problem | Evidence | Sev | Fix / owner |
|---|---|---|---|---|---|---|
| 1 | Finish system, pack guns (bar, garand, marlin336, marlin39a, model70, sw27, thompson, win21) | bench finish row | Finish is offered and charged but nothing changes on screen (no `camo/<finish>/<gun>.png`, mat keys unused). Not a texture flaw, but the worst "finishes" experience. | static #1; no pack guns in S6/S7 | 6 | Hide or reject the finish for these guns (`TryApplyCamo`), or add pack atlases in `tools/texgen/camo.js` (drop `SKIP_CAMO`) + `camo-regions.js`. |
| 2 | Camo desert / arctic / cerakote on old guns (ak47, m4a1, m9, ump45, m79) | icon, FP | Only furniture (wood, polymer) repaints; receiver, slide and barrel stay factory grey. Cerakote on AK/M4/M9 is just a black stock on a grey gun; desert M9 is a tan grip under a grey slide. Looks half-finished. Big guns (scarh, m40a3, m249, barrett) repaint fully, so the set is inconsistent. | S7 rows ak47, m4a1, m9 cols desert/arctic/cerakote vs S6 | 6 | `config/camo.json` mats list / `camo-regions.js`: add gunmetal, steel-worn, parkerized*, blued-steel to desert/arctic/cerakote for these guns, or per-gun atlases via `camo.js`. |
| 3 | Rust intensity inconsistent | icon, ground | barrett, m4a1, mp5, m1911 are heavily orange; spas12, rpg7 and scarh rust are nearly the factory look (a few dull patches; scarh factory is already tan). A rusted find must read at a glance. | S6 `f_a` col 2 (rust) rows scarh, spas12, rpg7 vs barrett | 5 | `tools/texgen/rust.js`: normalise coverage per atlas (25-35 % of metal px) and push polymer/tan to grey-brown. |
| 4 | First-person forearm / sleeve | hip and ADS, every gun shot | Tinted sleeve is a flat tan slab: the light grey sleeve map times the tint loses all contrast (exposure 0.88), only a faint cross-shaped seam smudge shows. Silhouette steps at the wrist: `fore_wrist` 1.32x1.84 u into `fore_gauntlet` 1.56x2.12 u into `hand_wrist` 1.06x2.06 u (see Marlin left arm, a 90 degree jog sleeve to glove). | S4, `marlin_zoom.jpg`, `t_arms.png` | 5 | `tools/texgen/arms.js`: raise `sleeve`/`skin` weave contrast (sd about 8, darker fold lines). `tools/modelgen/gen-arms.js`: match gauntlet and wrist widths within 0.2 u. |
| 5 | Temporal Rust finish (rustred) | icon, FP | Saturated flat brick red with cyan flecks over metal and wood alike; reads as dye, not corrosion. Triage's "cyan flecks on wood" persists (cyan veins across the stock grain). | S6 col rustred; S8 tile 8 | 4 | `camo.js` rustred: darken (value about 0.55), per-material breakup, cyan only on metal cracks. |
| 6 | Camo desert / arctic / cerakote patterns on large guns | icon, FP | Flat single colour, no pattern (arctic is a near-white slab, scarh desert equals factory tan). Only woodland, moss, urban have shapes. | S6 `f_a` | 4 | `camo.js`: add low-contrast streak noise (sd about 6) to solid finishes; darker desert tone for scarh. |
| 7 | Scope overlays (m40a3, barrett, m4a1 scope) | ADS | Reticle is a 1 px hairline in a 1024 px overlay (about 1 px at 1600x900), mil-dots are 1 px dots that vanish on sky; inside shows a washed light-grey (sky desaturated, vs true colour at the red dot); hotbar, health bar and the tiny "100 m" label draw over the black mask and cut the circle bottom. | S5 | 4 | `tools/texgen/gen.js genScope`: reticle 2-3 px with thin dark halo, mil-dots 2 px, zero interior alpha, edge gradient 12 px. Code: hide hotbar while scoped. |
| 8 | Marlin 39A / 336 receiver (gun, noted in passing) | hip | Light-grey rectangles on the blued receiver read as unpainted placeholders (port, lever pivot). | `marlin_zoom.jpg` | 4 | `tools/modelgen/gen-v06g.js`: map those faces to steel-worn / dark blue. |
| 9 | Tripod M192 (+cradle) | placed | Spindly: legs about 0.4 u thick, flat charcoal single colour, reads as a camera tripod, no weight; `te_adapter` of the cradle is inverted (static #8). | S1 right; `r_tripod-m192-cradle.png` | 4 | `tools/datagen/gen-v06-tripod.js`: legs 0.7 u, darker pintle block, bright machined edges, fix `te_adapter` from/to. |
| 10 | Mod icon / ModDB cover | listing | modicon 128 px: generic M249-like silhouette, readable. Cover and banner: good title and sunset but the foreground is a huge cropped black SMG and an unlit olive slab arm. | `cover-480.png`, `cover_banner.jpg` | 4 | Re-shoot (AutoShot pose): lit camo rifle fully framed, glove visible. |
| 11 | Gunsmith bench | placed | Reads well (grain, drawers, rifle and vise). Remaining: a lighter tan band across the front apron looks like a mismatched plank; `peg_bar` 37x UV stretch (static #5); legs share one tile so grain repeats identically. | S1 left; S3 | 3 | `tools/modelgen-misc.js` (bench): per-element UV offsets, `peg_bar` UV by size. |
| 12 | Steel target | placed | Plate and corner bolts good; base rust is 1-2 px orange rectangles on slate (square pixel blotches). | S1 centre; S3 `steel-stand` | 3 | `tools/texgen-misc.js`: soft 3x3 blotches, alpha variation. |
| 13 | Target dummy | placed | Burlap still a 2-tone 2 px checkerboard (tablecloth); T-pose stub arms with no hands. Debug entity only. Target board is good. | S2 right; S3 `burlap` | 3 | `tools/testmenu/gen-dummy.js`: woven thread noise instead of checker. |
| 14 | Gun rack | icon, placed | Clean 16x16 walnut board, four slim black pegs, guns now rest on them (ModDB 09). Weak: no frame, `felt.png` (flat dark green) unused, so nothing says "rack". | `r_gunrack.png`, `hb_blocks` slot 2 | 3 | `tools/modelgen-rack.js`: 0.3 u raised frame, felt back panel. |
| 15 | Slot icons | bench GUI | 32x32 grey silhouettes, consistent; "muzzle" is an indistinct blob, "optic" resembles a launcher. | S10 | 3 | `gen.js genSlot` muzzle (baffle tube), optic (rail + tube + eyepiece). |
| 16 | PGO-7 / ACOG overlays | ADS | Good design (red chevron, BDC ticks, range ladder) but lines 1 px; PGO curve and base line lower left are not legible at 1600x900. | S5 | 3 | Same generator: glyphs 1.5x. |
| 17 | Grenade40 entity | flight | 1.0 x 0.6 u (about 1/16 block), effectively invisible; rocket (15 u) fine. | `ents.png` | 3 | `tools/modelgen-misc.js`: scale to about 2 u or add a trail. |
| 18 | Hint text overlay | first shots | Long 4-5 line serif hints centred over the sky, low contrast, looks like debug text. | `ak47_hip`, `m1911_hip` | 3 | Code: shorter, shadowed, fade in 2 s. |
| 19 | Decal atlas details | ground, walls | Strong overall. The 3 scorch blots (row 1) are fuzzy ink urchins with about 20 spikes; cream bone/chitin splats blend into sand. | S9 | 3 | `tools/gore/gen-decals.js`: scorch 8-10 spikes as soot streaks; cream gets a darker rim. |
| 20 | Rust mats | texture | `rust/mat/aluminum.png` has black pixel salt-and-pepper; blued-steel/polymer sd 2 flat. | `t_rust.png` | 2 | `tools/texgen/rust.js`: soften specks. |
| 21 | Gunflecks, lensflecks, gore chunks | hit, screen | gunflecks pixel splats fine (the 3 teardrops are smoother, slight style break); lensflecks soft blur fine; chunk entities simple but fine. | `g_gunflecks.png`, `g_lensflecks.png`, `ents.png` | 2 | none |

## 2. art-triage.md items in this scope

| Item | Status | Note |
|---|---|---|
| Gun rack: bulky pegs, hovering guns | Fixed | slim pegs, guns hang on them (ModDB 09, ortho). Fresh in-game shot invalid (block broke). |
| Bench "bird-dropping" top | Fixed | `top.png` is wavy grain with knots. |
| Bench repeated UVs | Partly | `peg_bar` 37x stretch and shared leg tile remain. |
| Bench placeholder gun (two grey bars) | Fixed | reads as a rifle with vise. |
| Dummy burlap checkerboard | Still | `burlap.png` 2-tone checker. |
| Camo gilded flat mustard | Fixed | value ramp and stripes present. |
| Temporal Rust cyan flecks on wood | Still | cyan on stock grain; finish also reads as dye (#5). |
| Rust on polymer / camo blind to material | Rust fixed. Camo partly | desert/arctic/cerakote skip steel mats on old guns (#2); pack guns excluded (#1); deagle missing 6 atlases. |

## 3. Fine

- Gel target (translucent amber cube, glints), melon target, steel target plate; dummy target board and post.
- Decal atlas as a whole (S9), gunflecks, lensflecks, chunk shapes.
- Overlay design language (red chevron ACOG, PGO ladder), hit and kill markers, slot silhouettes except muzzle/optic.
- Woodland, moss, urban, gilded on rifles; rust on barrett, m4a1, mp5, m1911.
- Glove texture set as individual textures (charcoal back, ribbed knuckles, coyote palm).
- Bench body, drawers and grain.
