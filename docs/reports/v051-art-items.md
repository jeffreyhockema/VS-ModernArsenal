# 0.510 art batch C: items

Branch `v051-art-items`. Strips are 4x GUI icons rendered with the emulator (`tools/shapepreview/vsemu.js`), nearest-neighbour; images in [img/v051-art-items/](img/v051-art-items/). The in-game AutoShot round was not run (emulator renders only; held non-gun items are not visible in AutoShot anyway).

| Row | Status | What changed |
|---|---|---|
| #11 lens | fixed | `tools/texgen-misc.js`: `lens` is coated glass (teal upper half, purple-amber bloom at the bottom, soft diagonal sheen, inner rim reflection, no reticle); `reddotlens` ruby-tinted with a bloom; `lensclear` warmer. Visible on mounted ACOG at hip and ADS (`vm_m4a1-acog.jpg`). |
| #12 primers | fixed (colour) | one shape per size (`modelgen-misc.js` PRIMERS, shapes `item/handloading/primer*`; `gen-handloading.js` now points each primer at its own shape): label/band colour small pistol green, large pistol blue, small rifle red, large rifle yellow, shotshell purple (taller tin), .50 BMG white with black bar; cup metal copper / nickel / brass / dark; large sizes wider tin and cups. See `primers_*.jpg`. The tin still reads a bit stripy (band over tin). |
| #13 cases | fixed (tint) | `tools/texgen/ammo-types.js`: worn = bronze-brown `#9a5f2e`, tired = green-grey `#4a5a48` against bright brass. Icon size and clump position are batch G (below). |
| #14 optics | fixed | red dot squashed to 70 % in height above the mount (mount fit unchanged), navy anodised housing; sight line 1.1 -> 0.92 u, so `config/viewmodel.json` `opticSightHeight.attachment-reddot` was changed to 0.92 (global key outside gun entries). ADS shows the open window with the crosshair centred (`vm_ak47-reddot.jpg`). Scope width not changed (see remaining). |
| #22 case dies | fixed | `casedie-<cal>` shapes: caliber band in the tray hue, body width by case diameter, height by case length (.22 stub vs .50 BMG barrel); `gen-handloading.js` `shapeByType` for the casedie item; transforms are unchanged (merge keeps one transform for the item). |
| #23 trays | fixed / partly | new distinct hue per caliber (.357 violet, .38 shares it; 9mm blue; 556 lime; 3030 brown vs 762x39 orange-brick; 3006 grey; 22lr cream; 50bmg teal), label strip now carries a caliber colour bar and 1-6 size ticks (`traylabel-<cal>`). 9mm HP and .38 still share their parent tray (only the tip differs): needs per-type shape in the ammo generator. |
| #24 laser | fixed | rebuilt as a parkerized cylinder with a red emitter lens, bezel, switch, knurled battery cap. |
| #34 parts / foregrip / extmag | partly | foregrip: tan polymer, smooth core with three swells (zebra gone). extmag: olive polymer, gentle forward curve, thin ribs, base plate. Iron vs steel: iron shapes `item/gunpart/<part>-iron.json` are generated (dark pitted `item/gunpart/iron.png`) but not wired, see hand-offs. |
| P3 | not done | bench band, peg_bar, gunkit mat, label_strip UV, battery_cap gap, flash eyelets, case-hardened.png (still referenced by tools/texgen/gen-v06g.js, not an orphan). |

## Hand-offs
- `tools/datagen/gen.js` line 262 (`shapeBy[...]`, gunpart shapes): stop stripping `-iron`: use `item/gunpart/${s}` when the file `<s>.json` exists, so iron parts take the new `-iron` shapes (barrelshort, barrellong, receiversmall, receiverlarge, mechanism). Keep the storage() call on the stripped name. The merge-transforms mapping is already keyed on the stripped name.
- Batch G (`derive-transforms.js`): case icons auto-fit, so a .22 LR case looks as big as a .50 BMG. Wanted relative GUI sizes (stack of cases, fraction of the .50 BMG pile): .22 LR 0.45, 9mm / .357 / .38 0.6, .45 / .50 AE 0.7, 5.56 / 7.62x39 0.8, 7.62x51 / .30-30 / .30-06 0.9, .50 BMG 1.0 (ammo trays likewise). Shift the case piles up/right so the clump clears the stack count in the lower left. Primer and die icons: scale unchanged.
- Scope tube is still wider than its mount (not touched); the ADS overlays/reticles are separate.

## Remaining
- Primer models are stripy at icon size; 9mm HP vs 9mm and .38 vs .357 trays identical; held items still invisible in first person (batch G).

## Lead hand-off: grenade40 (40 mm round in flight)
`tools/modelgen/gen-v06-launchers-misc.js`: the entity shape is drawn 2.5x true size (2.5 u long, 0.8 u radius), with a brass case stub behind the olive, yellow-banded projectile. Not seen in game (emulator only); the hitbox in `entities/grenade40.json` is unchanged.
