# Art triage: every visual asset, ranked, with fix lists

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Art-director pass (no modelling) over the 14 guns, 7 attachments, ammo, grenades, rocket, gun parts, gun kit, gunsmith bench,
gun rack, target dummy, rusted variants, camo finishes and the hotbar/GUI icons. Evidence: 289 fresh in-game captures (AutoShot,
VS 1.22.7, 1600x900, FOV 70, noon, clear sky), the orthographic previews (`tools/shapepreview/render.js`), the view-model emulator
(`viewmodel-emu.js sheet|attsheet`) and a texel-density scan of every shape. Curated captures: `docs/screens/triage/` (index at the
end). Implementers are cheaper models: every fix below names the generator, the element / painter / texture and the numbers.

**Overall verdict.** The set is coherent and reads well at the in-game distance; nothing is broken. The weakest things are not the
famous guns but the supporting cast: the gun rack (bulky pegs, guns hovering), the optics' lens texture (a blue "reticle sticker"
on every lens, also seen at ADS), the bench texture, the UMP45 and the SCAR-H (both have a few oversized parts that dominate the
hip view), and the crude stocks of the R870 / M40A3 / M4A1 / SCAR-H. Two systemic issues: (1) texel density differs 2-12x across
the set (A guns' plain faces 1 px/u, B guns 2 px/u, A decals 6-12 px/u, optics 10 px/u); (2) camo and rust are applied in atlas
pixel space, blind to the part's material and scale (rust on polymer, gilded reads as flat yellow plastic).

---------------------------------------------------------------------------------------------------------------------------------

## 1. Ranking (most deficient first)

Severity: 10 = clearly broken / embarrassing in normal play, 7-8 = obvious to any player, 5-6 = noticeable to an attentive player,
3-4 = polish, 1-2 = fine. "Batch" = who fixes it (section 2); **D** = data/code follow-up outside the three model batches.

| # | Asset | Sev | Batch | One-line reason |
|---|---|---|---|---|
| 1 | Gun rack (block) | 7.5 | C (+D) | Pegs are 1.4 x 0.8 x 3.6 u grey bricks that dominate the rack; every gun hovers 1-3 u above them (layout rests the bbox bottom, i.e. the magazine tip, on the peg line). |
| 2 | Lens texture on all optics (red dot, ACOG, scope, lens part) | 7 | C | `lens.png` is a blue disc + purple ring + painted crosshair, stretched on every lens face: the red dot looks like a scope sticker at hip AND at ADS; purple/teal slivers on lens side faces. |
| 3 | UMP45 | 7 | A | 1.6 x 1.0 u solid black rear-sight block dominates the hip view and sits behind any optic; flat featureless receiver; 6.5 u stick magazine; zig-zag 3-step stock strut. |
| 4 | SCAR-H | 6.5 | B | Top rail ribs 0.5 u wide at 1.0 u pitch read as castle battlements at hip; light-grey 2 u "plank" charging handle; flat tan box stock. |
| 5 | Third-person gun size | 6.5 | D | In TP an M4 is about as long as the forearm (~50 % of true size); every gun looks like a toy in multiplayer. `tpHandTransform` scale (derive-transforms `CAT`). |
| 6 | Long-gun hotbar icons | 6 | D | Long guns render as 3-4 px tall horizontal slivers (M40A3, Barrett, M249, RPG, R870); pistols fill the slot. GUI pose in derive-transforms. |
| 7 | Gunsmith bench | 6 | C | `top.png` has cream "bird-dropping" streaks; bench faces all use UV origin 0,0 so the same streak repeats on every leg/apron; placeholder gun on the rest is two grey bars. |
| 8 | Scope attachment | 6 | C | Lens issue (#2) plus rivet-panel `supp` texture on a scope tube; at hip the ocular reads as a dark box with blue/teal edges. |
| 9 | Remington 870 | 6 | B | Stock is 3 stepped walnut boxes (stair silhouette) with a patchy dark grain swatch; receiver plain. |
| 10 | M40A3 | 6 | B | Slab stock, the pistol grip is `rubber` (a black wedge in the olive stock), no palm swell; big flat olive faces. |
| 11 | Rusted variants (rust.js) | 5.5 | C | Rust is laid over whole atlases in pixel space: polymer (SCAR tan, M40 olive, UMP/M4 black) and rubber rust orange; patches ignore part edges. |
| 12 | M4A1 | 5.5 | A | Stock is 3 stacked boxes with a painted black "hole" in each; BUIS housing is a 0.9 x 1.0 u black square that fills the ADS view. |
| 13 | Extended magazine | 5.5 | C | Generic stair-stepped polymer stack, light `rubber-grip` ribs read as zebra stripes; same part on pistols and rifles. |
| 14 | 12ga shells | 5 | C | Hulls are 3-box octagons with a stretched highlight texture: lumpy "crumpled box" shells. |
| 15 | Camo finishes (camo.js) | 5 | C | Gilded = flat mustard yellow (no metal value ramp); Temporal Rust paints cyan flecks over wood grain; pattern scale differs 2-12x between faces. |
| 16 | ACOG | 5 | C | Lens issue (#2), rivet texture, teal sliver at the eyepiece. |
| 17 | SPAS-12 | 5 | B | Light `steel` hinge cube is the brightest thing at hip; folding-stock hook reads as a dangling J. |
| 18 | M249 | 5 | B | Carry handle is an open "hook" (rear post only 0.3 u tall); stepped box stock. |
| 19 | Ammo trays (all calibers) | 4.5 | C | All trays are the same tan box with brass: 9mm/.45/.50AE and 5.56/7.62 are indistinguishable at icon size; variants only differ by a 1-px tip. |
| 20 | MP5 | 4.5 | A | Rear diopter drum is a plain block; flat receiver top at hip. |
| 21 | Barrett M82 | 4.5 | B | Cyan glass sliver at the ocular; flat grey receiver. |
| 22 | Foregrip | 4.5 | C | Alternating light-grey `rubber-grip` rings = zebra; reads as a stack of discs. |
| 23 | Target dummy | 4.5 | C | Burlap is a 2-tone 4-px checkerboard. |
| 24 | Gun parts | 4 | C | `steel-worn` ends read near-white in icons; grip part icon is a pale blob; lens part carries the reticle sticker. |
| 25 | Texel density A vs B | 4 | A | A guns' plain faces sample the palette at 1 px/u (B: 2 px/u): A receivers look coarser and blotchier side by side. |
| 26 | Flash grenade | 3.5 | C | Hole boxes read as black stickers; chrome stripe glare. |
| 27 | M9, Desert Eagle | 3.5 | A | Fine; big flat slide-rear faces at hip. |
| 28 | RPG-7 | 3.5 | B | Fine; PGO-7 body boxy. |
| 29 | Rocket (item + entity) | 3 | C | Fine; fins could use a darker paint. |
| 30 | Laser module | 3 | C | Fine. |
| 31 | Gun kit | 3 | C | Fine. |
| 32 | AK-47 | 3 | A | Best rifle; light `steel-worn` dust-cover rib reads as a plank at hip. |
| 33 | M1911 | 2.5 | A | Fine. |
| 34 | Suppressor, frag grenade | 2.5 | C | Fine. |

## 2. Batches (run in parallel, no shared files)

| Batch | Owns (edit only these) | Assets |
|---|---|---|
| **A** | `tools/modelgen/gen-a.js`; `tools/modelgen/lib.js` (additive only, none needed); `config/viewmodel.json` keys `guns.{m1911,m9,deagle,mp5,ump45,m4a1,ak47}` only | UMP45, M4A1, MP5, AK-47, M9, Desert Eagle, M1911, A-gun texel density |
| **B** | `tools/modelgen/gen-b.js`; `config/viewmodel.json` keys `guns.{scarh,r870,spas12,m40a3,barrett,m249,rpg7}` only | SCAR-H, R870, M40A3, SPAS-12, M249, Barrett, RPG-7 |
| **C** | `tools/modelgen-misc.js`, `tools/texgen-misc.js` (attachment/ammo/bench textures), `tools/modelgen-rack.js`, `tools/testmenu/gen-dummy.js`, `tools/texgen/camo.js`, `tools/texgen/camo-regions.js`, `tools/texgen/rust.js` | rack, optics/lens, attachments, ammo, grenades, rocket, parts, kit, bench, dummy, camo, rust |
| **D** (follow-up, after A/B/C) | `tools/shapepreview/derive-transforms.js` pose tables, `src/Showcase/RackLayout.cs` | TP gun scale, long-gun GUI icons, rusted-gun FP hold, rack resting rule |

`viewmodel.json` is shared by A and B: edit only your own guns' keys, with targeted Edit calls, and re-Read the file right before
each edit. **Shared regeneration happens once, after all three batches** (an integration step by the lead): A and B run their own
generator + `zfight.js` + `conn.js` + `render.js`/`viewmodel-emu.js` checks only; the lead then runs `derive-transforms.js --write`,
`merge-transforms.js`, `camo.js`, `rust.js`, the three datagen scripts and `validate-refs.js`, then one AutoShot round. (Running
`gen.js` from three agents at once races on the same output files.)

## 3. Constraints for the implementers (keep verbatim)

- `node tools/modelgen/zfight.js ModernArsenal/assets/modernarsenal/shapes` must report 0 z-fights, and `node tools/modelgen/conn.js <ids>` must report every gun as one connected component.
- The view-model moving-part element names must stay unchanged (read `config/viewmodel.json` `guns.<id>.parts` and `foldWithOptic` before renaming anything): m1911 `mag_baseplate, slide, slide_serr*, sight_front, sight_rear_L, sight_rear_R, barrel_bushing, recoil_plug`; m9 `mag_baseplate, slide_rear, wall_L, wall_R, slide_front, slide_top_rear, slide_serr*, sight_front, sight_rear_L, sight_rear_R, decocker, decocker_L`; deagle `mag_baseplate, slide, slide_front, slide_serr*, sight_rear_L, sight_rear_R`; mp5 `mag1..3, cocking_handle`; ump45 `mag, mag_floor, charge_handle`; m4a1 `mag1, mag2, charge_handle, charge_latch` (+ fold `sight_rear_L, sight_rear_R, sight_rear_low, sight_rear_top`); ak47 `mag1..4, charging_handle`; scarh `mag, mag_base, charging_handle, charging_knob`; r870 `forend, forend_ridge*, forend_cap_r, forend_cap_f, action_bar_r, action_bar_l, shell_load, shell_load_head`; spas12 `forend, forend_front, forend_ridge*, shell_load, shell_load_head`; m40a3 `bolt_body, bolt_shroud, bolt_stem, bolt_knob`; barrett `mag, mag_base, charging_handle, charging_knob`; m249 `ammo_box, box_collar, ammo_box_lid, belt, belt_link*, belt_feed, feed_cover, feed_cover_latch, charging_handle, charging_knob`; rpg7 `warhead*`.
- The mount points / sight points stay unchanged, or else they are re-derived via `tools/shapepreview/derive-transforms.js` + the view-model sight points (`guns.<id>.sight`) + re-verified ADS in game.
- Camo regions (`tools/texgen/camo-regions.js`) and rust textures (`tools/texgen/rust.js`) are regenerated after geometry/atlas changes (`node tools/texgen/camo.js`, `node tools/texgen/rust.js`).
- Edits only in the generators (never hand-edit generated JSON/PNG).
- The item JSON is refreshed via `node tools/datagen/gen.js && node tools/datagen/gen-rusted.js && node tools/datagen/gen-showcase.js`.

Extra rules from this triage:
- Geometry snaps to the 0.25 u grid in gen-b (`lib.js` `base()`; parts >= 0.4 u thick become >= 0.5 u): design for it (thinnest part 0.25 u). gen-a uses exact values (0.1-0.15 u minimum).
- Rotations: only `rotationZ` on guns (any angle is legal in VS; the generators already use -11.25 / -12 / -15 / -17 / -20 / -22.5). Every rotated part must still overlap its neighbour (conn.js) and run through the z-fight resolvers.
- Do not change a sight-picture element's top edge (front posts, rear notch/aperture tops) without re-checking ADS.
- Glass/lens boxes: only the outward face gets the lens texture; the 4 side faces take the housing material (prevents the coloured slivers seen on every optic).

---------------------------------------------------------------------------------------------------------------------------------

## 4. Per-asset fix lists

Coordinates: gen-a uses bore-relative `g.r(name, dx1, dy1, dx2, dy2, z1, z2, ...)` (muzzle = 0, bore = 0, z centre 8); gen-b uses
absolute x and `Y(a,b)` bore-relative y with symmetric half-width z (or `[z1,z2]` offsets from 8). 32 u = 1 m.

### Batch A (gen-a.js)

**A-global: texel density (sev 4).** Plain (palette) faces in gen-a sample the 64 px tiles at 1 px/u; B guns use 2 px/u; A decals 6-12 px/u.
- P2: in `Gun.b()` change `const pal = (w, h) => ({ texture: '#' + KEY[t], uv: [0, 0, cl(w), cl(h)] })` to use `cl(w * 2), cl(h * 2)` and raise `cl`'s cap from 32 to 64. Result 2 px/u = B's density, palette noise half the size. No atlas impact. Re-run camo/rust at integration.
- P3: the decal painters' `plate()` noise `n=3` at 6 px/u makes salt-and-pepper next to the smooth 2 px/u faces; use `n=2` for rifles/SMGs.

**UMP45 (sev 7)** — `// UMP45` block. Evidence: `ump45_hipclean.jpg`, `sheet-attA.jpg` (with ACOG), `sheet-racks-plain.jpg`.
- P1 rear sight: `sight_rear_base` (-14.6..-13.0) and `sight_rear_L/R` (-14.6..-13.0, y 1.5..2.2) are a 1.6 u long solid black block. Rebuild as the HK rotary diopter: base x -14.4..-13.4, y 1.18..1.45, z 7.65..8.35; ears `sight_rear_L/R` x -14.2..-13.6 (0.6 long), keep y 1.5..2.2 and the 7.9..8.1 gap (sight line); add `sight_rear_drum` x -14.3..-13.5, y 1.45..1.85, z 7.75..8.25 in `gm` (lighter than the `bp` ears) so it reads as a part, not a slab. Keep the tops at 2.2.
- P1 magazine: `mag` y -7.7..-1.2 (protrudes 5.9 u below `receiver_lower`); the real 25-rd UMP mag protrudes ~4.2 u. Set `mag` y -6.0..-1.2 and `mag_floor` y -6.0..-5.7 (x unchanged); in painter `mag` add 2 horizontal moulded ribs (shade -14 at 1/3 and 2/3 height) and a 0.5 u wide lighter front spine (`c.rect(0,0,2,h, lt(PB,10))`). Update `magazine` mount only if its y changes (it does not: B(-2.0)).
- P1 stock: replace `stock_strut1..3` (3 stair steps) by one `stock_strut` from (-20.8,-2.0) to (-18.1,0.15): a 0.5 u thick box of length 3.45 u, `rotationZ` = 38.5, pivot at its lower-rear end; it must overlap `stock_arm_low` and `stock_arm_top` by >= 0.1 u. Add `stock_butt_pad` ridges: 3 x 0.25 u grooves painted on `buttplate` (new painter `pad`, checker like `gripP`).
- P2 receiver: `receiver` is a flat `pb` slab at hip. Add `receiver_rib_L/R` x -15.5..-7.6, y 0.0..0.25, protruding 0.12 u (z 7.08..7.2 / 8.8..8.92), and in `recv_L/R` paint the moulded "UMP" panel: a 0.5 u border (shade -12) around x -15.0..-12.0, y -0.3..0.7.
- P2 viewmodel.json (A key only): add `"foldWithOptic": ["sight_rear_L","sight_rear_R","sight_rear_drum"]` to `guns.ump45` so the sight does not sit behind an ACOG / red dot (real users remove the drum or co-witness; the block blocks the eyepiece today). Verify the ACOG/red-dot ADS after.
- P3 `charge_handle` (z 6.6..7.2, left side) is a plain box: widen it to y 0.4..1.0 and give it a 1 px light top edge. Keep the name (it is a view-model action part); do not add new handle elements unless you also add them to `guns.ump45.parts.action`.

**M4A1 (sev 5.5)** — `// M4A1` block. Evidence: `rack_-8_1_front.jpg` (top gun), `m4a1_hipclean.jpg`, `sheet-ads.jpg`.
- P1 stock silhouette: `stock_a` (-26.5..-24, y -3.7..0.3), `stock_b` (-24..-21.5, -3.3..0.3), `stock_c` (-21.5..-19.5, -2.0..0.3) form a stepped crate. Real M4 stock: straight top along the buffer tube, belly rising from 4.1 u at the butt to ~1.6 u at the front. Keep `stock_a` (butt), replace `stock_b/c` by `stock_body` x -24.0..-19.6, y -1.5..0.3 and `stock_belly` x -24.2..-20.2, y -3.3..-1.3 with `rotationZ` = 18 (pivot at its rear-bottom corner, (-24.2,-3.3)); both overlap `stock_a`. Keep `stock_latch` under the belly.
- P1 stock texture: painter `stock` paints `dark(c, w>>1, h>>1, w>>2, 2)` = a black hole in the middle of every stock face. Remove it; paint the sling slot only on `stock_a` near the butt (a 0.6 x 0.25 u dark rect at 0.6 u from the rear, 0.5 u from the bottom) and 2 horizontal 0.25 u raised-rib highlights (shade +10) at 1/3 and 2/3 height.
- P2 BUIS at ADS: `sight_rear_L/R` 0.3 u ears + `sight_rear_low/top` form a 0.9 x 1.0 u black square around the peep. Thin the ears to z 7.6..7.85 / 8.15..8.4 and cut their outer top corners: shorten `sight_rear_L/R` to y 1.3..2.05 and add `sight_rear_cap_L/R` x -17.0..-16.5, y 2.05..2.3, z 7.75..7.85 / 8.15..8.25 (add both names to `foldWithOptic`). Aperture position unchanged.
- P2 upper receiver at hip: add the dust-cover hinge rod `ejection_hinge` x -15.3..-12.8, y -0.25..-0.15, z 8.75..8.85 (`sw`) and a forward-assist cap `forward_assist_cap` x -12.2..-11.6, y 0.1..0.4, z 9.0..9.1 (`sw`): small light accents on the side the player sees when the gun rolls for reloads.
- P3 handguard: `hg_core` painter vents (7 px pitch) are coarse; use 5 px pitch, 3 px wide.

**MP5 (sev 4.5)** — `// MP5` block.
- P2 `rear_sight_drum` (-13.0..-12.2, y 1.4..1.85, z 7.6..8.4) is a box: add `rear_sight_drum_b` x -12.9..-12.3, y 1.45..1.8, z 7.45..8.55 so the drum reads round from above and the side, and paint the 4 aperture dots (`rear_sight_hole_L/R` already exist) lighter (`sw`) so the drum has a value accent.
- P2 receiver top: `receiver_top` decal `topP` has 4 px grooves; add the HK claw-mount "dimples" (4 pairs of 1 px dark dots at x -13.6, -11.6, -9.6, -7.6) and a 1 px highlight on both long edges.
- P3 `handguard`: the tropical handguard has 2 rows of vertical slots; painter `hguard` uses a 2 px dot grid: replace with 2 rows of 1 x 3 px slots.

**AK-47 (sev 3)** — P2 `dust_cover_rib` (`sw`, light grey) reads as a plank at hip: make it `gm` (same as the dust cover) 0.05 u lower (y 1.0..1.05) so it is a subtle ridge. P3 `rear_sight_leaf`: add the notch (split into `_L/_R` with a 0.25 u gap at z 7.875..8.125) only if ADS still lines up (sight point [12, 7.46, 8]).

**M9 / Desert Eagle (sev 3.5)** — P3 the slide rear faces (east/west, seen at hip) are plain palette: give `slide_rear` (M9) and `slide` (Deagle) a `west` decal with 3 vertical serration lines and the rear-sight dovetail line. P3 Deagle `rail_rib*` 9 ribs: fine.

**M1911 (sev 2.5)** — P3 `sight_rear_L/R` read as two posts at hip; join them under the notch with `sight_rear_base` x -5.9..-5.4, y 0.6..0.7, z 7.65..8.35 (keep the 7.9..8.1 notch above y 0.7).

### Batch B (gen-b.js)

**SCAR-H (sev 6.5)** — SCAR block (`G('scarh')`). Evidence: `scarh_hipclean.jpg`, `sheet-racks-plain.jpg`, `sheet-camo.jpg`.
- P1 top rail: `top_rail_rib0..19` are 0.5 u wide at a 1.0 u pitch (x 8.5..28): crenellations at hip. Use the A-gun rail standard: 0.25 u wide at 0.5 u pitch (x = 8.75 + 0.5 i, 39 ribs, y 7.75..8.0, z 7.5..8.5), and keep the first rib behind `rail_rear_sight` (x >= 9.75). Same treatment for `rail_bottom_rib*` and add 6-rib side rails (`rail_side_r/l`) at 0.5 u pitch.
- P1 charging handle: `charging_handle` (`steel`, x 16.5..18.5, z offset -1.9..-1.05) + `charging_knob` (x 17.4..18.6, z -2.4..-1.8) stick 1.4 u out as a light plank. Make both `poly` (black); `charging_handle` z offset -1.5..-1.0, `charging_knob` x 17.5..18.25, y offsets 0.35..0.95, z -1.85..-1.5. Names unchanged.
- P1 stock: `stock_upper` (x 0.5..8.6, 2.2 u tall) is a flat tan slab. Add 2 painted lightening pockets on its `sn` faces (rect C.dk alpha 140 at x 1.2..3.8 and 4.6..7.6, y -0.6..0.6), a raised `stock_comb_riser` x 1.5..5.5, Y(1.5,1.75), z 0.4 (tan), and taper the front: split off `stock_upper_front` x 6.9..8.6, Y(-0.6,1.2) and end `stock_upper` at x 6.9.
- P2 receiver sides: the upper is a plain tan face at hip; add 3 painted panel seams (`['r','sn',[x,x+0.25],Y(0.0,1.2),C.seam]` at x 12, 19, 23) and the ejection-port outline on `south` (already present on the lower only).
- P3 `flash_hider`: add 2 more slots (`flash_slot_b` on the underside).

**Remington 870 (sev 6)** — R870 block. Evidence: `sheet-racks-plain.jpg` (row 3, top-right rack), `r870_hipclean.jpg`.
- P1 stock silhouette: `stock_butt` (0.8..3.2, Y -5.0..-1.45), `stock_heel` (3.2..6, Y -3.5..-1.05), `stock_neck` (6..8.4, Y -2.9..-0.7), `stock_wrist` form a staircase. Rebuild as: `stock_comb` x 0.8..8.6, Y(-2.0,-0.7) with `rotationZ` = 5 (pivot (8.6, y(-0.7))) for the comb line dropping toward the butt; `stock_belly` x 0.8..8.4, Y(-4.6,-2.0) with `rotationZ` = -14 (pivot (8.4, y(-2.0))) for the belly rising to the wrist; keep `stock_wrist`; `stock_butt` becomes x 0.8..2.0 only (the heel/toe block under `recoil_pad`). All must overlap (conn.js).
- P1 wood swatch: `matPix` wood: `row=(hash(...)-0.5)*14` + knots `d-=16` per 9 px give dark blotches on the big stock faces. Use `*8` and knots only every ~20 px (`hash(Math.floor(x/20),y,7)<0.03`), add a gentle long-period sine (period 40 px, ±4) so grain flows along the stock.
- P2 receiver: add `ejection_port` painted on `south` (dark 2.5 x 0.75 u with a steel bolt glimpse, as SCAR), and the trigger-plate pins (2 x 1 px light dots).
- P3 `mag_tube`/`barrel` are both plain blued boxes: add `barrel_rib` (0.25 u vent rib on top, x 16.5..32, Y(0.25,0.5), z 0.125) — keep `front_bead` on top of it.

**M40A3 (sev 6)** — M40A3 block. Evidence: `m40a3_hipclean.jpg`, `sheet-racks-plain.jpg` (row 3 rack, 2nd gun).
- P1 `pistol_grip` is `rubber` (black) inside an olive McMillan stock: make it `olive` and add `grip_palm_swell` x 9.0..10.8, Y(-3.0,-1.0), z offsets ±0.85 (olive, same rotationZ -12, same pivot).
- P1 stock shape: `stock_mid` (5..13.5, Y -1.9..0.3) + `stock_rear` (1..5, Y -2.7..1.1) are slabs. Add the McMillan A4 drop: `stock_rear_belly` x 1.0..6.5, Y(-3.2,-1.9) with `rotationZ` = -10 (pivot (6.5, y(-1.9))), and lower the toe; cut `stock_rear` top to Y(..,0.8) and keep the adjustable `stock_cheek` as a separate lighter-olive piece (it already exists: give it a 0.25 u dark seam under it).
- P2 flecks: the `fleck` ops are too sparse to break the flat olive at hip; double the density and add the top-face wear (+12) on `stock_mid` / `forend` up faces.
- P2 scope lens: see the lens rule (only the rear face of `scope_ocular_lens` and the front face of `scope_lens` use `glass`).

**SPAS-12 (sev 5)** — P1 `stock_hinge` (`steel`, x 8.2..9.0, 1.75 u tall) is the brightest object at hip: make it `blued`, y Y(-0.9,0.4). P2 `arm_hook*` (the folding-stock hook) hangs as a J under the butt: real SPAS hook folds against the stock; move `arm_hook` up to Y(-4.0,-3.7) and shorten `arm_hook_post` to Y(-4.0,-3.4) (still overlapping `butt_plate`). P3 add 4 more shield holes in the perforated `shield` decal to match the reference.

**M249 (sev 5)** — P1 carry handle: `carry_handle_post_rear` is Y(2.1,2.4) only, so the handle is an open hook. Make it Y(0.95,2.4) (down to the feed cover top) so the handle is a closed bridge; keep z offsets. P2 stock: `stock_top` / `stock_bottom` step: join with `stock_belly` x 4.2..6.6, Y(-4.3,-2.4) `rotationZ` = 20 so the M249 skeleton-stock lower line slopes; paint a 0.5 u dark slot (sling) in `stock_top`. P3 `feed_cover`: add 2 lighter latch accents.

**Barrett M82 (sev 4.5)** — P1 a light-cyan sliver at the scope's ocular at hip: apply the lens rule to `scope_ocular_lens` / scope lens elements (side faces -> `rubber`/`gm`), and recess the ocular lens 0.1 u into `scope_ocular_cap`. P2 receiver: add 2 more painted panel seams and a darker `lower_receiver` band (-10 value) so the upper/lower split reads at hip. P3 `brake_*`: add a 0.25 u dark gap between chambers on top.

**RPG-7 (sev 3.5)** — P3 `optic_body` / `optic_body_b`: add a 0.25 u dark seam ring at x 23.5 and the PGO-7 range knob (`optic_knob` 0.5 u cube on top at x 22). P3 heat guard: 2 dark 0.25 u band shadows next to `heat_guard_band*`.

### Batch C (misc, rack, dummy, camo, rust)

**Gun rack (sev 7.5)** — `tools/modelgen-rack.js`. Evidence: `rack_-8_1_front.jpg`, `rack_overview.jpg`, `sheet-racks-plain.jpg`.
- P1 pegs: each `peg_<i>_<l|r>` is a 1.4 x 0.8 x 3.6 u brick plus a 1.0 u `lip`: they read as rubber feet and are as wide as a rifle receiver. Rebuild as slim hooks: `peg` x [x0+0.4, x1-0.4] (0.6 u wide), y [top-0.6, top], z [11.6, 15.2]; `lip` x [x0+0.4, x1-0.4], y [top-0.2, top+0.7], z [11.6, 12.2] (an upturned tip). Keep `PEG_TOP`, `PEG_X`, `PEG_Z` values (RackLayout.cs repeats them), keep connectivity (the peg must still overlap the plate z 14.5).
- P1 iron texture: `iron.png` is a mid grey; use a darker blackened iron (avg ~55,55,58) with a 1 px top highlight row so pegs recede behind the guns.
- P2 add a felt pad `pad_<i>_<l|r>` (dark green `#2f4a2f`, new texture `felt`) on each peg top, 0.1 u thick, so the rack reads as a gun rack, not a coat rack.
- P2 plate: the inner frame line (`rail_top/bottom/post_l/r`) is fine; add 2 vertical dark plank seams to `wood.png` so the 4 boards do not look like one panel.
- D (code, RackLayout.cs): the pose rests the mesh's bounding-box bottom (magazine tip / grip bottom) on `PegTop`, so every rifle floats 1-3 u above its pegs. Rest the gun on the pegs at its receiver/handguard line instead (e.g. use the mount-point `underbarrel` y, or the lowest point within the peg x-ranges).

**Lens texture / all optics (sev 7)** — `tools/texgen-misc.js` (lens.png, reddotlens.png) + `tools/modelgen-misc.js`. Evidence: `m4a1_att1_hip.jpg`, `m4a1_att2_hip.jpg`, `sheet-attA.jpg`, `sheet-ads.jpg` (red-dot ADS).
- P1 `lens.png`: remove the painted crosshair and the purple ring. New look: deep blue-green glass (centre ~ (24,40,48), edge ~ (10,16,20)), a soft diagonal highlight (top-left, alpha ~60 %, 6-8 px), 1 px darker rim. The reticles are drawn by the ADS overlays, never on the lens.
- P1 red dot rear: `lens_rear` should look almost clear: give it a new `lensclear` texture (very dark, faintly amber-tinted, small highlight) so at ADS you see through a dark window with the red dot, not a blue disc.
- P1 lens rule in `Shape.box` (modelgen-misc.js): for textures `lens`, `lensclear`, `reddotlens`, `glass-lens`, `glass-red`, only the face pointing out of the optic gets the lens texture; the other 5 faces use the housing material (or `enabled:false` if fully covered). Removes the teal/purple side slivers on the scope, ACOG and Barrett-style scopes.
- P2 optic body texture: `s.map = { 'black-paint': 'supp' }` puts the suppressor's riveted-panel tile on red dot / ACOG / scope / laser bodies. Add an `anodized` tile in texgen-misc.js (64 px, matte black (30,31,34) +- 4 noise, faint horizontal machining streaks) and map optics' and laser's `black-paint` to it; keep `supp` for the suppressor only.

**Red dot (sev 7)** — after the lens fixes: P2 `hood_top` / `hood_l/r` make a box; round the hood: add `hood_top_b` x 0.25..1.25, y 1.55..1.65, z -0.45..0.45 and drop `hood_top` 0.1 u at the sides (EOTech-like stepped top). P3 `battery_cap`: knurl it.

**Scope (sev 6)** — P1 lens rule + lens texture (above). P2 `ring_a/ring_b` are full 1.5 x 2.25 u black slabs: make them 0.75 u long rings (x -3.0..-2.25 / 2.25..3.0) with a lighter `gunmetal` clamp screw row. P3 parallax knob on the left side is plain: add a cap like `turret_wind_cap`.

**ACOG (sev 5)** — P1 lens rule/texture. P2 the `fibre` strip and `fibre_cap` are good; make the `top_housing` 0.1 u narrower than the tube so the top reads stepped; P3 add the BUIS ghost-ring (`rmr_mount` 0.5 u block on top) only if ADS overlay stays clear.

**Extended magazine (sev 5.5)** — P1 `body_a/b/c` stair-step forward by 0.1-0.2 u per section with a 0.2 u overlap: make one straight body `body` x -1.1..1.1, y -6.9..-0.4 (or a 2-segment chain rotated 0 / 8 deg pivoting on the rear-top corner like the gun mags), polymer-black. P1 ribs: `rib0..4` use `rubber-grip` (light grey stripes): use `black-paint` with the `supp`-free `anodized` tile, protruding only 0.1 u. P2 `window`: add a brass cartridge stack peek (`window_rounds` 0.1 u inside, `brass`). P2 `floorplate`/`floor_tab` (`aluminum`, near-white in icons): `gunmetal`.

**Foregrip (sev 4.5)** — P1 `grip0..5` alternate 0.5/0.4 half-widths in light `rubber-grip`: make the wide rings `polymer-black` and the narrow ones `rubber-grip` darkened (texgen: rubber-grip avg ~45), so finger grooves read as shadow, not stripes. P3 taper the last 2 rings 0.05 u.

**Laser (sev 3), suppressor (sev 2.5)** — P3 laser: `switch` orange-tip is the only accent, fine; P3 suppressor: add faint heat tint (2 px brown-violet band) near `end_cap` on the `supp` tile.

**12ga shells (sev 5)** — `{ // 12ga shells`. P1 hulls: `s.cyl('y', n+'_hull', ...)` builds 3 boxes with the `shell` texture in stretch mode (`m:'s'`), so each box shows the whole texture's highlight: lumpy. Use `cyl(..., true)` (single square prism, like the cartridges) for `_hull` and `_base`, and switch `shell`/`shellbase` to tile mode (`m:'t', k:8`). P2 crimp: give `_crimp` a new `shellcrimp` texture (6-point star crimp, darker), and set `_crimp` 0.05 u narrower than the hull.

**Ammo trays (sev 4.5)** — `cluster()` / `tray()`. P2 caliber identity at icon size: give each caliber its own tray card colour by mapping `cardboard` to a per-file texture (texgen-misc: `cardboard-<file>` tinted: 9mm blue-grey, .45 dark green, .50AE black, 5.56 olive, 7.62x39 red-brown, 7.62x51 khaki, .50BMG ammo-can green, 12ga red) plus a 0.25 u high white `label` strip on `tray_front`. P2 variants: the AP/HP/INC trays only change the bullet tip; add a 0.12 u coloured `variant_band` across the tray front (AP black, HP blue, INC red, SLUG green) — needs a per-variant texture override in gen.js (`texturesByType`), so do it only if gen.js already maps per-variant textures (it does for `tip-*`; follow that pattern via the shape key `band`).

**Rocket (sev 3)** — P3 fins: `steel-worn` fins read silver; use `black-paint` with a 1 px edge highlight; P3 add a 0.1 u yellow stencil band on `booster`.

**Grenades** — frag (2.5) fine. Flash (3.5): P3 `hole_*` boxes protrude 0.1 u as black stickers; set them flush-inset (0.03 u below the body surface is not possible without z-fight: instead keep them but use `gunmetal` darkened 50 % so they read as holes, not paint); P3 `stripe` chrome -> `black-paint`.

**Gun parts (sev 4)** — P2 `steel-worn` end bands on barrels/receivers read white in icons: use `gunmetal` for the large faces and keep `steel-worn` for <=0.5 u details. P2 `gunpart/grip`: icon is a pale blob: `rubber-grip` panels on 38 % of the area -> darker rubber and add checkering via `knurl`. P2 `gunpart/lens`: uses the lens texture (fixed by the lens P1).

**Gun kit (sev 3)** — P3 the leather mat is a flat brown plane; add 2 stitched edges (1 px light dashes) in the leather tile; fine otherwise.

**Gunsmith bench (sev 6)** — bench block in modelgen-misc.js + bench textures in `tools/texgen-misc.js`. Evidence: `bench_front.jpg`, `bench_top.jpg`.
- P1 `top.png`: the cream scratch streaks (~(225,210,180)) look like droppings: make scratches only +18 value of the local wood and 1 px wide, max 4 per tile; add 2 dark oil stains (-25, soft).
- P1 UV repetition: `new Shape(16, true)` disables the hashed UV offsets, so every leg/apron samples texture origin 0,0 (same streak on every face). Use the same hash offset for the bench (`if (!this.bench)` -> always, keeping uv within 0..16).
- P2 placeholder gun (`gun_barrel`, `gun_receiver` = 2 grey bars): replace with a 6-element rifle silhouette in `metal`/`side`: receiver 3.0 x 1.2 x 1.0, barrel 6 x 0.5 x 0.5, stock 2.5 x 1.2 x 0.8 (wood), mag 0.8 x 1.2 x 0.8, all resting in the `rest_a/rest_b` notches.
- P2 vise: `vise_jaw_fixed/move` are 1 u thick black slabs (the U reads oversized at the bench's front corner): 0.75 u thick, add 1 px jaw serrations in `metal`.

**Target dummy (sev 4.5)** — `tools/testmenu/gen-dummy.js` `genBurlap()`. P1 replace the 2-tone checker with a weave: 16 px tile, warp/weft bands 2 px, 3 tones (base (190,160,115), +-14), 1 px random slub every ~6 px, darker seams at the tile edge. P3 head: add a rope tie at the neck (`neck_rope` 1 px band, wood colour).

**Rusted variants (sev 5.5)** — `tools/texgen/rust.js`. Evidence: `sheet-racks-att-camo-rust.jpg` (bottom row).
- P1 material awareness: detail atlases are rusted uniformly, so polymer (SCAR tan, M40A3 olive, UMP/M4/MP5 black), rubber and wood regions get orange rust. Reuse `camo-regions.js` `extract()` (it already maps every atlas region to its palette material) and apply per material: metals = current rust; polymer = chalky fade (+15 % luminance, -40 % saturation) + scuffs; rubber = dry cracks; wood = grey weathering (no orange); brass = verdigris.
- P2 patch scale: rust noise is in atlas pixels; at 12 px/u (pistol decals) the patches are 6x smaller than on 2 px/u faces. Scale the noise lattice by the region's px/u (from camo-regions face size) so patches are ~1.5-3 u everywhere.
- D: rusted guns in first person use the vanilla held path: the gun pokes out low and horizontally from the screen corner (`sheet-rusted-held.jpg`); fix the rusted guns' `tpHandTransform`/fp pose in derive-transforms (`gen-rusted.js` copies the gun's transforms).

**Camo finishes (sev 5)** — `tools/texgen/camo.js` (+ `camo-regions.js`). Evidence: `sheet-camo.jpg`, `camo_m4a1_gilded.jpg`, `camo_ak47_rustred.jpg`, `sheet-racks-att-camo-rust.jpg`.
- P1 Gilded: `recolor()` keeps only the material's relative luminance (k clamped 0.55..1.5, ^0.85): the result is flat mustard. For gilded use `kk = k^1.6`, clamp 0.35..1.8, desaturate the base gold 15 %, and add a brushed streak term (+-8 along x) so edges/highlights read as metal.
- P1 Temporal Rust: the cyan flecks land on wood grain and read as texture corruption: limit flecks to metal/polymer mats and cut their probability to 1/4 of now.
- P2 pattern scale: patterns are sampled in atlas pixel coordinates, so blob size depends on texel density (A palette faces 1-2 px/u, A decals 6-12 px/u, B 2 px/u). Extend `camo-regions.js` to return each region's face size in model units; in camo.js sample `P[finish]((x - x0) * s + ox, (y - y0) * s + oy)` with `s = TARGET_PX_PER_U / regionPxPerU` (TARGET 2) and a per-region random offset, so blobs are the same world size everywhere.
- P3 desert/arctic recolour tiny black-paint parts (sights, levers) into pale blocks; skip regions whose face is < 0.5 u on both axes.

### D. Data / code follow-ups (not in the three batches; run after them)

1. **Third-person gun scale** (sev 6.5, `sheet-thirdperson.jpg`): guns render at ~50 % of real size in TP. In `derive-transforms.js` raise the TP size per category (rifle: real 0.84 m M4 should span shoulder to past the hand) and re-derive; check `.tfedit` in game.
2. **Long-gun GUI icons** (sev 6, `sheet-hotbar-icons.png`): rotate long guns to the slot diagonal (~ -35 deg about Z, the current -12/-20 3/4 tilt keeps them horizontal) and scale to fill 90 % of the diagonal; pistols are fine.
3. **Rack resting rule** in `RackLayout.cs` (see rack).
4. **Rusted-gun FP hold** (see rusted).
5. Harness/tooling: `tools/shapepreview/render.js` drops many faces of the gen-b guns (SCAR/870/SPAS/M40/Barrett/M249/RPG render as scattered pieces, `auto_scarh` in my scratch); use `viewmodel-emu.js` or AutoShot for B guns until fixed. In-game the B guns are correct.
6. Verify the ACOG ADS overlay: my `m4a1_att1_ads` capture (ACOG+laser+extmag) showed only the laser line, no TA31 reticle (may be a capture-timing artefact).

---------------------------------------------------------------------------------------------------------------------------------

## 5. How the captures were made (and harness notes)

- Built from a clean `git archive HEAD` copy in my scratch dir (the gore group had uncommitted edits in the repo's AutoShot files),
  dev zip built into `obj/triage` / `bin/triage` of that copy, scratch data path `scratchpad\vsclient-triage` (login copy deleted
  with `run.ps1 -Cleanup` afterwards). Nothing in the repo's code was changed.
- To cover racks, bench, dummy and ground items I extended the harness **in the scratch copy only**: runner `cmds` (raw command
  lines before a shot) and `tpYaw`; server `/mashot tp dx dy dz` (relative to the scene anchor), `place <block> dx dy dz`,
  `rack dx dy dz <gun[+att...][@camo] | rusted:gun | ->x4`, `spawn <entity> dx dy dz yaw`, `dropat <item> dx dy dz`, and `hotbar`
  accepting any item code. If wanted in the repo, port these ~90 lines after the gore group's harness edits land.
- Known capture artefacts: `tpDist` is not honoured (TP shots are at the default distance); vanilla held items (grenade, ammo,
  attachments as items) are not drawn in FP in the harness, so they were judged on the ground, in hotbar icons and in renders;
  ground items appear doubled because the smoke run and the full run each dropped them (stacks of 2 render as 2 copies).

## 6. Screenshot index (`docs/screens/triage/`)

| File | Shows |
|---|---|
| `sheet-hipA.jpg` | Hip view: M1911, M9, Deagle, MP5, UMP45, M4A1 |
| `sheet-hipB.jpg` | Hip view: AK-47, SCAR-H, R870, SPAS-12, M40A3, Barrett, M249, RPG-7 |
| `m4a1_hipclean.jpg`, `ump45_hipclean.jpg`, `scarh_hipclean.jpg`, `r870_hipclean.jpg`, `m40a3_hipclean.jpg`, `m249_hipclean.jpg`, `spas12_hipclean.jpg`, `barrett_hipclean.jpg` | Full-res hip views of the guns with fix lists |
| `sheet-ads.jpg` | ADS for all 14 + M4 red dot and ACOG |
| `sheet-attA.jpg` | Attachments mounted at hip: M4 (reddot/supp/foregrip, ACOG/laser/extmag, scope), AK, MP5, UMP+ACOG, M9 supp, M1911 laser |
| `sheet-attB.jpg` | SCAR ACOG+foregrip, R870 red dot, M249 red dot, Barrett suppressor, SPAS laser, Deagle red dot |
| `m4a1_att1_hip.jpg`, `m4a1_att2_hip.jpg` | ACOG / scope close-up at hip (lens sticker, teal slivers) |
| `sheet-camo.jpg` | 12 camo captures (M4 x5 incl. gilded, AK rustred, M40 arctic, SPAS urban, R870 moss, SCAR woodland, M249 desert, Barrett urban) |
| `camo_m4a1_gilded.jpg`, `camo_ak47_rustred.jpg` | The two weakest finishes |
| `sheet-racks-plain.jpg` | 4 racks: all 14 guns side-on (best side-by-side model comparison) |
| `rack_-8_1_front.jpg`, `rack_-6_1_front.jpg`, `rack_-4_1_front.jpg`, `rack_-2_1_front.jpg`, `rack_-6_3_front.jpg` | Full-res rack close-ups (pegs, hovering guns, rusted SCAR/M249/UMP/M9) |
| `sheet-racks-att-camo-rust.jpg` | Racks with attachments, camo and rusted guns |
| `rack_overview.jpg` | The whole rack wall |
| `sheet-thirdperson.jpg` | Third person: gun size vs the player |
| `sheet-hotbar-icons.png` | Hotbar icons: guns, rusted guns, attachments, all 27 ammo types, grenades/kit/bench/rack/parts |
| `sheet-ground-ammo-grenades-kit.jpg` | Close-ups on the ground: all ammo types, rocket, grenades, gun kit |
| `sheet-ground-attachments-parts.jpg` | Attachments and gun parts on the ground |
| `sheet-ground-guns-bench-dummy.jpg` | Guns on the ground, bench 3/4 and top, dummies |
| `bench_front.jpg`, `bench_top.jpg`, `dummy_front.jpg` | Bench and dummy full-res |
| `sheet-rusted-held.jpg` | Rusted guns held in first person (vanilla path) |
| `misc-textures-x4.png` | Bench top/side/front/metal, dummy burlap, rack wood/iron, lens, turret, knurl, red-dot lens, suppressor tiles (4x) |
| `ortho-gunsA.jpg` | render.js orthographic side + 3/4 of the A guns |

## Batch B results (gen-b.js guns)

Only `tools/modelgen/gen-b.js` was edited (B-only helpers `lensOnly`, `ribRow`; lib.js untouched). Checks: generator OK, `zfight.js` 0, `conn.js` 1 component for all 7 guns, `derive-anchors.js --write` OK (no missing element), mount/sight points unchanged (mountpoint JSON differs only by line endings), moving-part and grip-anchor element names unchanged. Verified with `viewmodel-emu.js` (before/after sheets); no in-game AutoShot round was run (the lead's integration round covers it). Run `camo.js`/`rust.js`/datagen at integration as planned.

- **SCAR-H**: top rail now 0.25 u ribs at 0.5 u pitch (first rib at x 9.75, behind the rear sight), bottom rail same, side rails get 6 fine ribs each; charging handle and knob are `poly` (black) and shorter (knob x 17.5..18.25, z out to -2.0 instead of -2.4); stock has 2 painted lightening pockets, `stock_comb_riser`, and a tapered front (`stock_upper` ends at 6.9, new `stock_upper_front` Y(-0.6,1.2)); 3 receiver panel seams (x 12/19/23) and ejection-port outline; `flash_slot_b`.
- **R870**: stock rebuilt as `stock_butt` (0.8..2.0) + `stock_comb` (rotationZ +6, pivot at the front) + `stock_belly` (rotationZ +17); `stock_heel`/`stock_neck` removed. Note: the spec's belly angle (-14) and M40 belly (-10) have the wrong sign for a pivot at the front end (they would lift the rear), so positive angles are used so the rear drops. Wood swatch (`matPix`) now `*8`, knots every 20 px at p=0.03 plus a 40 px sine; ejection port + bolt glimpse on the south receiver face, trigger-plate pins, `barrel_rib`.
- **M40A3**: `pistol_grip` is `olive` plus `grip_palm_swell`; `stock_rear_belly` (rotationZ +8) lowers the toe, `stock_rear` top cut to 0.8 and `stock_cheek` is now a lighter-shaded piece with a dark seam under it (it spans Y 0.6..1.5 so it stays connected); fleck density doubled plus dark flecks and top-face wear on stock_mid/forend/cheek; lens rule applied (`scope_lens` east face and `scope_ocular_lens` west face keep glass, the other faces are `black`).
- **SPAS-12**: `stock_hinge` is `blued`, Y(-0.9,0.4); hook rebuilt flat under the butt (post Y(-4.0,-3.4), arm Y(-4.0,-3.7), tip Y(-4.0,-3.4)); second offset row of shield holes.
- **M249**: `carry_handle_post_rear` Y(0.95,2.4) (closed bridge); `stock_belly` (rotationZ +20) joins the stock steps, sling slot painted on `stock_top`; feed-cover latch accents.
- **Barrett**: lens rule applied to the scope lenses (the ocular recess was not done: the lens is a solid box inside the cap's footprint; the cyan sliver came from the side faces); darker lower receiver band, 2 more receiver seams, dark gaps on `brake_top_fin`.
- **RPG-7**: `optic_seam` ring (x 23.5), `optic_knob` on top (x 22), `heat_guard_shade1/2` dark bands after each guard band.
- Not done: the `render.js` face-dropping bug (use the emulator for B guns).

---------------------------------------------------------------------------------------------------------------------------------

## 7. Batch A results (gen-a.js; UMP45, M4A1, MP5, AK-47, M9, Desert Eagle, M1911, A-gun texel density)

Checks: `gen-a.js` clean, `zfight.js` 0, `conn.js` 1 component for all 7 guns, `viewmodel-emu.js` before/after reviewed (hip sheet, UMP45 / M4A1 / AK-47 full sheets incl. ADS), `derive-anchors.js --write` ran without errors (only the UMP45 anchors changed). Not done: the in-game AutoShot round (emulator + ortho renders only). `lib.js` untouched (all changes are in gen-a.js: a `west`-face decal option `D.W` in `Gun.b()`, a per-gun decal-noise cap).

**A-global**: P2 done (palette faces now `uv` = `cl(w*2), cl(h*2)`, cap 64, i.e. 2 px/u like B). P3 done as a per-gun cap: the 6 px/u guns (MP5, UMP45, M4A1, AK-47) cap `Canvas.plate` noise at 2, pistols keep 3.

**UMP45**: P1 rear sight rebuilt (base x -14.4..-13.4, ears 0.6 long, new `sight_rear_drum` in `gm`, ear tops still 2.2); P1 `mag` shortened to y -6.0..-1.2 (+`mag_floor`), moulded ribs + front spine in the painter; P1 stock: the three `stock_strut1..3` replaced by one `stock_strut` (rotationZ 38.5 about (-20.8,-2.0)) and ridged `buttplate` (new painter `pad`); P2 `receiver_rib_L/R` and the painted "UMP" panel border on `recv_L/R`; P2 `foldWithOptic` added to `guns.ump45` (`sight_rear_L/R`, `sight_rear_drum`); P3 `charge_handle` y 0.4..1.0 with a light top edge. **Coordinate change**: the lower mag no longer sets the ground line, so the whole gun re-grounds 1.7 u lower: shape height 10 -> 8.3, every UMP45 mount point (`muzzle`, `eject`, `optic`, `muzzleAttach`, `underbarrel`, `magazine`) moved -1.7 in y (same relative to the bore), `guns.ump45.sight` [11.8, 9.7, 8] -> [11.8, 8, 8], and its anchors were re-derived (y values lower by ~1.7; `mag` anchor x also moved). Relative geometry/ADS alignment is unchanged (emulator ADS verified). The lead's `derive-transforms.js --write` run will pick up the new bbox (gui/ground scale).

**M4A1**: P1 stock: `stock_b/c` replaced by `stock_body` (x -24.2..-19.4, y -1.5..0.3) and `stock_belly` (rotationZ 18 about (-24.2,-3.3)); `stock_a` keeps the butt (x ends of body widened by 0.2 / 0.1 vs the list so it overlaps `stock_a` and `buffer_tube`); P1 stock texture: the black "hole" removed, 2 highlight ribs on all stock faces, sling slot only on `stock_a` (new painter `stock_a`); P2 BUIS ears thinned (z 7.6..7.85 / 8.15..8.4, y 1.3..2.05) + `sight_rear_cap_L/R` (both added to `foldWithOptic`); P2 `dc_hinge_rod` (hinge rod) and `fwd_assist_cap`: renamed from the list's `ejection_hinge` / `forward_assist_cap` because the material remap regex `^(...ejection|forward_assist...)` would have forced them to `pk` instead of the specified `sw`; P3 `hg_core` vents 5 px pitch / 3 px wide. Mount/sight points and anchors unchanged.

**MP5**: P2 `rear_sight_drum_b` added; the two aperture dots moved outward 0.1 u (z 7.4..7.5 / 8.5..8.6) so they are not buried in the wider drum, and made `sw` (lighter); P2 `topP`: 4 pairs of claw-mount dimples + highlight on both long edges; P3 `hguard`: 2 rows of vertical slots (1 px wide, 2 px tall each: the 6 px tall face cannot hold two 3 px rows plus the border; deviation from the "1 x 3" wording). Mount points unchanged.

**AK-47**: P2 `dust_cover_rib` now `gm`, y 1.0..1.05; P3 rear sight notch done: `rear_sight_leaf` split into `rear_sight_leaf_L/R` (0.25 u gap at z 7.875..8.125) plus a `rear_sight_leaf_base` (y 1.2..1.3) so it stays connected; leaf top (1.5) unchanged, sight point unchanged.

**M9 / Deagle**: P3 west-face decals (`rear_W` on `slide_rear`, `slide_W` on `slide`): 3 vertical serration lines either side of the hammer plus the dovetail line.

**M1911**: P3 `sight_rear_base` (x -5.9..-5.4, y 0.6..0.7) joins the two posts; notch above 0.7 kept.

Skipped / not applicable: none of the listed items were skipped. Sight and mount coordinates changed only for the UMP45 (above); no other A gun moved. No grip-anchor element names were changed. The shared regeneration (camo / rust / datagen / derive-transforms) is still to be run by the lead (the A atlases changed, so camo-regions and rust need a re-run).

## 8. Batch C results (misc, rack, dummy, camo, rust)

Generators run: `modelgen-rack.js`, `modelgen-misc.js`, `texgen-misc.js`, `testmenu/gen-dummy.js`, `texgen/gen.js` (bench top only, see below), then `camo.js` and `rust.js` after A and B finished. zfight 0, conn.js 1 component for all 14 guns, rack connectivity OK. Checked with `render.js` (flat colours only, so lens/texture detail is judged from the PNGs); the in-game AutoShot round could NOT run: `run.ps1 -BuildTag artc` fails to build because of other in-progress code (`TestMenuGate.cs` `Privilege`, `AdminCommands.cs` `EntityDelegate`), not Batch C files.

- **Rack** (`modelgen-rack.js`): pegs are 0.6 x 0.6 x 3.6 u slim hooks with an upturned `lip` (0.05 u inside the peg, no coplanar faces) and a 0.1 u felt `pad_<i>_<l|r>` (new `felt.png`); `iron.png` is now blackened (~52) with a top highlight row used only by up faces; `wood.png` has one staggered vertical plank seam per board. `PEG_TOP/PEG_X/PEG_Z` unchanged, new `PAD_H = 0.1`. `RackLayout.cs`: the gun now rests on the lowest mesh point above each peg (not the bbox bottom): rests on the higher of the two peg minima, a low part may sink at most 1.2 u, the bottom of the mesh is kept 0.3 u above the block floor, and the felt height is added (`PadHeight`). The C# change is NOT compile-verified in a full build (the project currently fails on unrelated files) and not seen in game: re-check with the rack AutoShot.
- **Lenses**: `Shape.box` lens rule (textures lens, lensclear, reddotlens, glass-lens, glass-red): only the outward face (`lens_front`/`lens_red`/`emitter*` = east, `lens_rear` = west) carries the lens texture, the other faces use the housing material. New `lens.png` (deep blue-green, diagonal highlight, 1 px rim, no reticle, no purple ring), `lensclear.png` (red dot rear window: dark amber, translucent), `reddotlens.png` (dark red tinted glass, small glint; the dot comes from the ADS overlay). Lens axis heights untouched, `viewmodel.json` not edited.
- **Attachments**: new `anodized.png` tile replaces the suppressor `supp` tile on red dot, ACOG, scope, laser (the suppressor keeps `supp`); red dot hood stepped (`hood_top` + `hood_top_b`, top still y 1.75); ACOG `top_housing` 0.6 wide; scope rings 0.75 u long + `parallax_cap`; foregrip wide rings polymer, narrow rings rubber, last rings tapered; extmag one straight `body`, ribs `black-paint` (anodized, 0.1 u proud, both sides), `window_rounds` brass, `gunmetal` floorplate/tab.
- **Ammo**: 12ga hulls/bases are octagon prisms in tile mode (`shell`/`shellbase` are flat tileable textures; keys unchanged so `shell-inc`/`shell-slug` overrides still work), `shellcrimp.png` star crimp 20 % narrower. Every tray has a per-caliber card tint (`tray-<cal>.png`) and a white `label_strip`. NOT done: the per-variant `variant_band` (needs `tools/datagen/ammo-types.js`, outside Batch C).
- **Rocket/grenades/parts/kit**: rocket fins `black-paint` (the yellow band already comes from the `/band/` name rule); flash holes use new dark `grenade/hole.png`, stripe `black-paint`; gun parts' barrels, frames and dust cover `gunmetal`, grip panels/backstrap `knurl`; kit mat has stitched edges (`misc/leathermat.png`).
- **Bench**: the cream scratches come from `tools/texgen/gen.js` (`genGunsmithBench`), not texgen-misc, so the fix is there: 4 one-pixel scratches at +18 value and 2 soft dark oil stains (re-running gen.js changed only `top.png`). UV repetition fixed in `modelgen-misc.js` (hashed UV offset now applies to the bench too). Placeholder replaced by a 6-element rifle (receiver, barrel, handguard, stock, mag, sight) on the rests; vise jaws 0.75 u thick and use the `detail` machined tile.
- **Dummy**: `genBurlap()` is a 16 px weave (2 px warp/weft bands, 3 tones, slubs, seam edge); `neck_rope` added.
- **Camo**: `camo-regions.js` now annotates each region with `uvPerU` and face `size` (from the generated shapes); `camo.js` samples patterns at 2 px/u via a per-region scale and offset, skips regions with both face dims < 0.5 u, gilded uses `k^1.6` (0.35..1.8), 15 % less saturated gold and a brushed +-8 streak, temporal-rust flecks are 1/4 as frequent and never on wood.
- **Rust**: `rust.js` reuses `camo-regions.js`: each atlas region is rusted by its material (metal and paint rust, polymer = chalky fade + scuffs with no orange, rubber = cracks only, wood = grey weathering only, brass = verdigris), noise lattice scaled by the region's texel density (target 2 px/u).
- **Lead follow-ups**: run `gen.js`/`gen-rusted.js`/`gen-showcase.js` + `validate-refs.js` as planned (new texture files: attachment `lensclear`, `anodized`; ammo `shellcrimp`, `tray-*`, `traylabel`; grenade `hole`; misc `leathermat`; block `gunrack/felt`); if `texgen/gen.js` is re-run the bench `top.png` stays correct (fixed at the source). Rack in game: verify guns sit on the pegs for all 14 guns plus rusted ones and that no magazine pokes out of the bottom row.
