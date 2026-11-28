# Visual quality audit: 1915+ gun pack + M79 (guns-b)

> Part of the 0.510 asset audit ([v051-asset-audit.md](v051-asset-audit.md)). Captures and crops named below are under [img/v051-audit/guns-b/](img/v051-audit/guns-b/) as JPG; raw captures were not kept. Sound spectrograms were not kept.

Read-only. Evidence: `..\shots\*.png` (client 1.22.7, 1600x900), crops in `sheets\`. The M79 was not captured in game: judged from `sheets\m79_vm.png` (viewmodel-emu) and `ortho\m79.png` (render.js); its TP / ground / icon views are UNVERIFIED.
Scale check (1 u = 31.25 mm): proportions are good everywhere (39A 32.6 u vs real 32.5; M70 36 u; M79 22.8 vs 23.6). The problems are material, sights, hand/foreground clutter and animation, not silhouette.
Sheets: `hip.jpg` (hip, pack + m4a1/ak47/r870 for comparison), `ads.jpg`, `m39_hip_crop.jpg`, `a1.jpg` (336/M70/SW27/Win21 ADS), `a2.jpg` (BAR/Garand/Thompson ADS), `h1.jpg`, `h2.jpg` (hip crops), `tp.jpg`, `tp2.jpg`, `ground.jpg`, `icons.jpg` (hotbar icons vs m4a1/ak47/r870/m1911), `rl_m39_garand.jpg`, `rl_other.jpg` (reload frames), `rust_marlin39a.png`, `rust_win21.png`, `m39a_detail_atlas_x6.png`, `m79_vm.png`.

## 1. Ranked problems

Generators: MG = tools/modelgen/gen-v06g.js (+ v06g-parts.json), ML = tools/modelgen/gen-v06-launchers.js, TG = tools/texgen/gen.js (mats) / gen-v06g.js, RU = tools/texgen/rust.js, VM = tools/shapepreview/v06g-viewmodel-seed.js POSES + derive-anchors.js (viewmodel.json), AR = tools/texgen/arms.js (hands).

| # | Asset | View | Problem | Evidence | Sev | Fix / owner |
|---|---|---|---|---|---|---|
| 1 | marlin39a (starter) | ADS | Sight picture unreadable: the rear sight (`rear_sight` blade + `rear_sight_ear_l/_r`, 0.45 u deep, notch only 2x0.08 u) fills as a solid navy lump; the bead (`front_sight_bead`, 0.15 u) shows as a 3 px white dot ON TOP of it instead of sitting in a notch. The bottom 55 % of the frame is a 3-face dark-brown wood wedge (`stock_comb`, `stock_wrist`) and the right glove is a black block. | `shots\marlin39a_ads.png`, `sheets\ads.jpg` | 7 | MG line ~285 notchSight: widen notch (nz 0.08 -> 0.16), thinner blade; VM: sight x 10 -> ~8 or eye 0.3 u lower so the bead sits between the ears; lower `stock_comb` ~0.2 u. |
| 2 | marlin336 | ADS | Same lump sight; the trigger-hand glove is a black slab over the right ~35 % of the frame, tan left forearm wedge over the left. Only a 2 px bead visible. | `sheets\a1.jpg` | 7 | as #1; hands: AR / VM right-hand anchor further back and lower in ADS. |
| 3 | model70 | ADS | Two light-grey squares (optic-mount / bolt parts) sit in the sight line, no notch or bead pair; black glove slab right + tan arm left + stock wedge = about 70 % of the frame. | `sheets\a1.jpg` | 7 | MG model70: make the grey squares `blued`, add a rear notch; VM hand placement. |
| 4 | marlin39a (also 336, M70) | hip | The stock is about 35 % of the hip frame and reads as dark flat slabs with black rectangular blotches (2 px/u wood tile: knot dashes become 8x8 screen-pixel black holes; grain restarts at every slab). Looks like a texture fault, not walnut. | `sheets\m39_hip_crop.jpg`, `sheets\m39a_detail_atlas_x6.png` | 6 | TG `wood-walnut` / SKIN swatches: lift the darkest knot tone ~25 %, longer streaks, vary swatch offset per slab. |
| 5 | marlin39a, 336, model70, win21 | hip, ADS, icon | Blued steel is a flat saturated navy (#343a46, sd 2.1): receiver, tube and barrel read as toy blue next to the near-black parkerized older guns. Big receiver sides (model70 about 6x2 u) are one flat colour. | `sheets\hip.jpg`, `sheets\h1.jpg`, `sheets\icons.jpg` | 5 | TG `blued-steel`: desaturate to about #2a2f38, add brushed bands + a lighter edge-wear line, sd to about 5. |
| 6 | marlin39a, 336 | hip | The ejection port is a white / black checkerboard (bolt `steel` light grey 3.3 u long + black PORT paint on navy): the most eye-catching mark on the starter gun, looks like a missing texture. | `sheets\m39_hip_crop.jpg`, `sheets\h1.jpg` | 4 | MG `g.dx('bolt','steel',...)` + PORT paint: darker bolt mat, thin highlight line instead of grey blocks. |
| 7 | marlin336 (also thompson, 39A) | hip | Dark-grey spiky triangle mass behind the stock (right glove/arm from behind) fills about 25 % of the lower right; reads as a rendering artefact. | `sheets\h1.jpg` marlin336_hip | 6 | AR / VM hip pose of the right hand for the lever guns (v051-hands only fixed the left wrist); drop it below the frame. Cross-scope (hands audit). |
| 8 | marlin39a (also sw27) | reload | Frames t12..t92 are visually identical: pose, hands and tube do not change, no cartridge enters the tube / `mag_tube_port` (`round_load`). The starter gun reload looks frozen (verify the clip plays in that capture). | `sheets\rl_m39_garand.jpg`, `sheets\rl_other.jpg` | 5 | v06g-mech-clips.js / VM clip: left hand to the tube, `round_load` travel; check the `rle` capture timing. |
| 9 | sw27 | hip, reload, icon | Near-black gunmetal without highlights; at hip the barrel points straight up and frame, cylinder and hand merge into one black mass; the cylinder is unreadable; no cylinder swing-out in reload frames t28/52/76. ADS front/rear sights are readable. | `sheets\h2.jpg`, `sheets\rl_other.jpg`, `sheets\a1.jpg` | 6 | VM sw27 hip rotation (about -35 deg pitch like the m1911); TG lighten `gunmetal` toward #4a4f58; add the swing-out clip. |
| 10 | pack rusted variants | icon, held | Wood goes a uniform ghost grey-beige (bleached plastic, not weathered wood) and the painted `detail` receiver panels stay factory navy, so only the barrel looks rusted. | `sheets\rust_marlin39a.png`, `sheets\rust_win21.png` | 5 | RU wood kind (bias 0.2): keep a brown hue, darken + dry-grey streaks; `detail` bias 0.45 -> about 0.7 for receiver regions. |
| 11 | all pack long guns | ground | A 1-3 px dark sliver on the yellow terrain, nearly invisible (SW27 a 3 px dot); older guns are 2-3x larger. | `sheets\ground.jpg` | 4 | ground transform scale/tilt in `tools/shapepreview/derive-transforms.js` GUNS rows (then `--write`). |
| 12 | garand | ADS | Peep + hood readable (good) but the windage knobs form big "+" crosses either side and the receiver is a 50 %-of-screen olive-black wall; no wood visible. | `sheets\a2.jpg` | 4 | MG garand: shrink knobs, lower the sight line / receiver top about 0.3 u. |
| 13 | bar | hip | `mag_release` / `swivel_front` light-grey blocks float 0.1-0.15 u off the receiver (static #7) and, as the only light elements on a dark gun, read as bolted-on cubes. | `sheets\h1.jpg` bar_hip | 4 | MG bar: extend into the receiver by 0.15 u, use `black`. |
| 14 | thompson | hip | `charging_handle` is a light-grey cube floating over the receiver; the slab receiver is flat navy-black (no fins on the jacket). ADS blade + aperture are good. | `sheets\h2.jpg` thompson_hip | 4 | MG thompson: darker handle joined to the receiver; paint k:4 fin grooves on the jacket. |
| 15 | model70 | hip | Two grey cubes (bolt knob / safety) and a thick flat navy slab: no bolt body detail, reads as a box. | `sheets\h1.jpg` model70_hip | 4 | MG model70: dark `bolt_knob`; a 0.2 u rail line on the receiver top. |
| 16 | marlin39a, 336 | hip, TP | Lever loop is a 0.4 u square wire hook (voxel corners); at distance it vanishes and the guns read as bolt rifles in TP. | `sheets\tp.jpg`, `sheets\icons.jpg` | 3 | MG `marlinLeverSlant`: z +-0.2 -> +-0.3, one 45 deg corner pair. |
| 17 | win21 | hip | Good (rib, two tubes, stock) but the wood is a brighter orange than the walnut of 39A / 336 / M70 (different SKIN): inconsistent set. | `sheets\hip.jpg` | 3 | MG SKINNED swatch: tone the wood down about 15 %. |
| 18 | m79 | hip / ADS (emulator) | Metal is flat mid-grey (no bluing), the tall folded leaf sight (about 3.5 u over the bore) stands mid-screen at hip; ADS leaf frame sits on the crosshair and reads fine; `barrel_leaf` 2x UV stretch. TP / ground / icon not captured. | `sheets\m79_vm.png`, `ortho\m79.png` | 4 | ML: darker `blued`, shorten `rear_sight_leaf` about 20 %; add the M79 to the AutoShot list. |
| 19 | pack long guns | all | Cylinder UV stretch 2-4.6x and no camo (static #6, #1) are real but barely visible in the shots. | static audit | 3 | MG circular-part UV helper; hide the Finish row. |
| 20 | pack icons | hotbar | Icons read and match the old 45 deg diagonal style. 39A / 336 / M70 / Win21 look near-identical thin navy-and-brown diagonals; the lever loop is invisible at 48 px. BAR / Garand / Thompson are distinct. | `sheets\icons.jpg` | 3 | After #5 (darker barrel) add a brass trigger/lever highlight on lever guns. |

## 2. Grades per gun

| Gun | Grade | Line |
|---|---|---|
| marlin39a (starter) | C- | Good silhouette and proportions, but ADS is an unreadable lump sight over a wood wedge, walnut is dark and blotchy, steel flat navy, checkerboard ejection port, reload looks frozen. |
| marlin336 | C- | Same as the 39A plus the largest black glove mass at hip and ADS. |
| model70 | C | Long clean silhouette and an ok icon, but a flat navy slab receiver, grey cubes and a cluttered ADS. |
| garand | B- | Distinct, readable peep ADS and a visible clip reload; oversize receiver wall and "+" knobs. |
| bar | B- | Strong silhouette and readable ADS frame; floating grey cubes, flat dark finish. |
| thompson | B- | Recognisable (stick mag, foregrip), good ADS; featureless slab receiver, floating handle cube. |
| win21 | B+ | Best of the pack: readable rib/bead ADS, good wood (a touch bright). |
| sw27 | D+ | Near-black, upright hip pose, unreadable cylinder, no cylinder reload animation. |
| m79 | B- (emulator only) | Recognisable break-action launcher; plain grey metal, tall sight; in-game views unverified. |

Pack vs the older 14: same cuboid style, but two systematic gaps: (a) saturated navy blued steel and large-blotch walnut at 2 px/u, (b) first-person hand/stock clutter on the lever and bolt guns in ADS.
