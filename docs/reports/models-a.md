# Models A report (m1911, m9, deagle, mp5, ump45, m4a1, ak47)

Generator: `node tools/modelgen/gen-a.js` (shapes, mount points and per-gun detail atlases; supersedes the old tools/shapepreview/gen-models-a.js, now deleted). Previews: `tools/shapepreview/out/<id>.png`.

## Polish pass
- **Detail atlases:** `ModernArsenal/assets/modernarsenal/textures/item/gun/<id>/detail.png`, 64x64, pure-Node painted (serrations, ejection ports, panel seams, pins/rivets, grip checkering, rail ribs, mag ribs/witness dots, selector colour dots, handguard vents, wood grain, 1px light top edges / dark bottom seams). Shapes use `textureWidth/Height` 64 (the palette tiles are 32px seamless so UV 0-32 on a 64 grid just samples half a tile; no `textureSizes` needed). Texture key `detail` -> `modernarsenal:item/gun/<id>/detail`. Decals are packed automatically; the north (-z) side uses a mirrored copy so features sit at the same x on both sides; ejection ports are on the right (+z) side only. Resolution: pistols 6 px/unit, others 3 px/unit; plain surfaces still use palette textures.
- **Proportions:** pistols re-measured: M1911 slide 5.7 x 0.95 u (about 1:6), overall 6.9 x 4.6 u; M9 6.6 x 4.75; Deagle 8.05 x 5.25 (rail + sights). M4 mag is now nearly straight (2.8 u straight + 1.0 u at 22.5 deg); AK keeps a 4-segment banana mag; MP5 3-segment curved mag; UMP straight mag.
- **No spiky joints:** curved mag segments now pivot on the rear-top corner so there are no wedge gaps; the only rotated parts are grips/mag segments (rotationZ, 22.5 steps). Round parts (gas tube, shrouds, hoods) are axis-aligned stepped boxes.
- **Extras:** M1911 split rear sight, deagle stepped shroud + ribs; MP5 paddle mag releases + sling loops; UMP side rails + split skeletal stock; M4 QD end plate + sling loop + handguard sling plate; AK cleaning rod + cap, rear/front sling loops, ribbed dust cover.

| gun | elements | length (u) |
|---|---|---|
| m1911 | 22 | 6.85 |
| m9 | 25 | 6.6 |
| deagle | 23 | 8.05 |
| mp5 | 35 | 21.3 |
| ump45 | 35 | 21.6 |
| m4a1 | 41 | 27.1 |
| ak47 | 41 | 27.6 |

Pistols stay below 40 elements: at 6-8 u long more parts would drop under 0.5 u.

## Mount points (shape units; also in config/mountpoints/<id>.json)
| gun | muzzle = muzzleAttach | eject | optic | underbarrel | magazine |
|---|---|---|---|---|---|
| m1911 | 7.0,3.85,8 | 3.7,4.2,8.5 | 3.7,4.25,8 | 5.2,2.5,8 | 1.1,0,8 |
| m9 | 6.8,3.8,8 | 3.5,4.0,8.5 | 3.8,4.45,8 | 5.0,2.4,8 | 1.4,0,8 |
| deagle | 8.4,4.0,8 | 4.0,4.4,8.8 | 4.5,4.95,8 | 6.8,2.7,8 | 1.8,0,8 |
| mp5 | 21.3,6.95,8 | 11.2,7.5,8.85 | 11.0,8.4,8 | 17.6,5.1,8 | 13.3,4.2,8 |
| ump45 | 21.6,6.95,8 | 11.4,7.2,9.05 | 12.0,9.05,8 | 17.8,5.2,8 | 14.6,4.4,8 |
| m4a1 | 27.1,7.6,8 | 13.1,7.9,8.8 | 15.0,9.2,8 | 22.8,6.3,8 | 14.4,3.6,8 |
| ak47 | 27.6,7.5,8 | 10.8,7.5,8.85 | 13.0,8.8,8 | 20.4,5.6,8 | 13.8,5.6,8 |

## Transforms
Unchanged starting values (formula `tfm` in the generator; untested in-game, tune with `.tfedit`). Hand scale 0.45/0.5/0.55 (rifle/smg/pistol), origin at the grip, FP rotation y=90, GUI slight 3/4 filling the slot, ground rolled flat.

## Notes
- The preview renderer samples the atlas through the UVs; rotationZ sign matches VS convention (verify once in game).
- Atlas pixels are only a fraction of 64x64 used; room remains for later detail (damage/wear overlays).

## Magazine connection pass
- Pistol grip slabs now extend 0.8 u above their rotation pivot (hidden inside frame/slide) and the grip pivot moved ~0.4 u rearward, so no wedge shows under the frame; baseplates flush with the slab bottoms; trigger-guard rears re-seated against the grip front. Pistol `magazine` mount x moved to 0.8 (m1911), 1.0 (m9), 1.4 (deagle).
- Rifle/SMG pistol grips got the same top extension.
- Magwell collars drop 0.5-1.3 u below the receiver (MP5 y3.7, UMP y3.7, M4 y3.5, AK trunk y5.2). Top mag segments are unrotated and embedded >=0.5 u inside the collar; only lower segments rotate, pivoting on the rear-top corner (overlapping the segment above on the front side). Mount-point coordinates for magazine unchanged for long guns (collar bottom approx matches).
- Verified by re-rendering all seven (side and 3/4); no background visible between mag, well, grip, guard or receiver.

## Visual pass 2 (z-fighting, readability, form)
Generator: `tools/modelgen/gen-a.js` (canonical, writes live). Checks run: `zfight.js` = 0 for all 7 (was ak47 23, deagle 19, m1911 22, m9 21, mp5 27, ump45 13, m4a1 9), `conn.js` = 1 component for all 7 (the MP5 sling loops no longer float), `validate-refs.js` = 0 errors.

**Z-fighting.** `resolveZFight(elements)` was added to `tools/modelgen/lib.js` (exported) and is called from `Gun.write()` in gen-a.js, so no future part can reintroduce it. It uses the same criteria as `zfight.js` (same facing, same plane within 0.004, overlapping area). For each pair it picks the detail element (smaller face, then smaller volume, then later in the list) and pushes that one face outward by 0.03 u along its local axis, so it protrudes over its host; it iterates until nothing is left. Max shift is 0.03 u (about 1 mm), invisible as a silhouette change. Mount points and sight geometry are not moved.

**Readability (FP renders, `out/vm-before` vs `out/vm`).** Materials were remapped for separation (texture keys via a per-gun `g.T` rule list; decal base colours changed to match so side and top faces agree):
- M1911: gunmetal slide over a steel-worn frame/guard/grip frame (two-tone), walnut panels.
- M9: gunmetal slide over a black alloy frame, rubber grip, chrome barrel.
- Deagle: steel slide + chrome shroud over a gunmetal frame, dark rail.
- MP5: parkerized receiver + sight base over black polymer housing/handguard/stock, gunmetal mags.
- UMP45: gunmetal upper receiver and handguard over black polymer lower/mag/grip.
- M4A1: parkerized upper/lower over black polymer handguard/stock/mags, lighter rails (RIS ribs gunmetal).
- AK-47: gunmetal receiver/dust cover over walnut furniture, blued barrel, parkerized mag.
Decals gained a grime gradient (darker toward the bottom) and slightly darker left/right edge columns on top of the existing 1 px top-edge highlight.

**Form.** Faux chamfers by stepped, narrower top boxes: M1911 `slide_serr_bevel` (top 0.1 u narrower on each side), Deagle `slide_serr_bevel`, UMP `receiver_top` (with its own ridged top decal), M4 `upper_receiver_top` and `stock_cheek` (stock tops lowered 0.1 u). The `*_bevel` pistol parts are named `slide_serr_*` on purpose: `config/viewmodel.json` moves `slide_serr*` with the slide, so the bevels recoil with it. No viewmodel part names were changed or removed.

**Not moved:** all six mount points and all sight geometry (front posts, rear sights) are unchanged. MP5 sling loops moved from dy -0.9..-0.6 to -0.55..-0.25 so they touch the handguard.

**Notes.** `validate-refs` now also warns that the MP5 shape uses the `parkerized` key which is missing from its item JSON `textures` block (falls back to the shape's own textures; the DATA agent can add it, harmless).
