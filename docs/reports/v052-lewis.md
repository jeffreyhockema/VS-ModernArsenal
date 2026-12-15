# v052-lewis: the Lewis gun (0.520.0-pre.1)

Branch `v052-lewis` (cut from `v051-integration` @ 01503a1, worktree `~Projects\VS Arsenal-v052\lewis`). One new gun, `gun-lewis`, built with the methods of the 1915+ pack: a model made against a photo at true scale, checked in the emulators and in the real client, its own clips, hand anchors, sounds, rusted variant, texts and tests. Sounds have their own report: [v052-lewis-sounds.md](v052-lewis-sounds.md).

## Decisions

- **Variant and caliber**: the Lewis automatic machine gun in its U.S. Model 1917 form (Savage Arms, .30-06). The British Mk I of 1915 is the .303 original; a .303 gun would have needed a new caliber (loads with sources, cases, dies, recipes, textures, nine lang files). The .30-06 Lewis is a real service gun and shares everything with the Garand, the BAR and the Model 70. The item is named "Lewis Gun". To revisit if a .303 is ever wanted.
- **Category** `lmg`, automatic only, 47 round pan, no attachments, no camo finishes (like the rest of the 1915+ guns), steel tier.
- **Bipod**: the field-mount bipod is modelled folded back under the casing. It cannot be set up (the M192 tripod still takes only the M249).
- **Cocking handle on the left**. The real handle fits either side; on the left the player sees it and the left hand works it, as on the BAR.
- **The pan turns when the gun fires**: one sixteenth of a turn (22.5 degrees) per round instead of the real 1/47. The drum is built 16-sided, so the per-shot clip can end by snapping back unseen and the turns add up without any new runtime state. At the real step the turn would not read at 550 rpm.

## Data (`tools/datagen/v052-guns.json`)

A new file in the row format of `v06g-guns-proposal.json`; `gen-v06g.js` appends its rows to the pack rows, so every pack hook (`gen.js`, `gen-rusted.js`, the guide, the rust textures) sees the gun without new hook points.

| field | value | reason |
|---|---|---|
| damage / rpm | 10 / 550 | the BAR's .30-06 ball and rate (92 damage per second at the muzzle) |
| magazine / reload | 47 / 4.2 s | the pan; between the BAR (3.0 s) and the M249 (6.0 s); tactical reload 80 % as for every gun |
| hip / ADS spread | 6.0 / 0.75 | wider than the BAR (5.5 / 0.7): 13 kg |
| recoil | 2.0 / 0.8 | softer than the BAR (2.6 / 0.9): almost twice the weight |
| falloff / range | 55 / 130 | 667 mm barrel (the BAR 610 mm: 125) |
| held speed | 0.80 | the slowest gun (M249 0.85, BAR 0.88) |
| reliability / durability | 0.9 / 3000 | the Lewis was known for its many kinds of stoppage; M249 values |
| noise radius | 64 | as the BAR and M249 |
| recipe | `HHS,RMG,_R_` | two heavy barrels (barrel and radiator casing), two large receivers, mechanism, stock, grip; a layout no other gun uses |
| rusted loot weight | 0.6 | rarer than the BAR and M249 (0.8) |

## Model (`tools/modelgen/gen-v06g.js`, block "Lewis gun")

136 elements, 1284 mm long (real 1283 mm), no z-fighting faces.

### Method: photo overlay at true scale

`tools/proportion/overlay.js lewis --live` with a new row in `refs-v06p.json` (`REFDIR` = a scratch folder; the photo is not in the repo). The committed overlay `img/v052-lewis/lewis-overlay.jpg` contains the photo at reduced opacity:

| photo (Wikimedia Commons) | licence / credit | scale basis |
|---|---|---|
| `Lewis machine gun-DEAF FIR 9341-IMG 6295-white.jpg` (Lewis Mk I ground gun, Imperial War Museum Duxford) | CC BY-SA 3.0 FR, Rama | 1283 mm butt to casing mouth, aligned at the butt, levelled 0.93 degrees; cross-checked with the pan (measured 212 mm, real about 8.3 in) |

Detail photos, looked at only: `Machine gun, light (AM 775524-1 / -2).jpg` (Auckland Museum, CC BY 4.0), `Lewis LMG.png` (CC BY-SA 4.0).

Measured from the photo (u = model unit, 31.25 mm; "rel" = height over the bore line): casing radius 1.28 u (81 mm) with a rear band of 1.38 and a front casing of 1.1 from x 35; pan x 13.77 to 20.23 (radius 3.23), top +1.75, rim +0.56; receiver top +0.69, bottom -1.3; pistol grip raked 9.6 degrees, bottom at -4.75; spring casing centre (16.3, -2.0), radius 1.0; butt heel -0.42, toe -4.35, comb nose at x 4.6; front sight top +1.94 at x 34.7. After the first full pass the silhouette was within about 0.15 u everywhere; the corrections were the butt belly (the core box stood 0.8 u under the belly line at the toe), a higher rear-sight bed (+1.0 to +1.3), the gas cylinder under the radiator fins and the neck behind the front sight band.

### Construction notes

- **True octagons** instead of the pack's two-box "cross" for the thick round parts: `octX` (four slabs, two turned 45 degrees about X) for the casing, bands, radiator and mouth, `discZ8` for the spring casing. Slab ends are staggered 0.01 u so no end faces are coplanar. Rotations about X and Y were only used by three bolt handles before; the shape tools, the emulators and the view-model renderer already handled them.
- **Pan**: eight slabs through the centre turned 22.5 degrees apart about the magazine post give an exact 16-gon; one corrugation rib per slab, an octagonal centre block with a ring and the catch. The slabs' end faces carry the rim ribs and rivets, their undersides the rounds (brass cases outwards, bullets towards the post), seen when the pan is carried during a reload. Top faces are staggered 0.012 u.
- **Materials**: blued receiver, black casing with a sheen line on every flat, gunmetal bands and bipod fittings, parkerized pan (lighter and worn), bright aluminium radiator fins with painted grooves, walnut butt and grip. The gun is in the `SKINNED` set (the finer walnut and blueing of the hunting rifles). The butt does not use the shared `stock()` helper: exact slabs and a finer grain at twice the texel density, so the three slabs read as one piece.
- **Sights**: ladder rear sight raised at the rear of the body cover (two uprights, a top bar and a slide with a real aperture, open under the slide), blade front sight on the casing band. Sight line +1.94, 0.1 u over the pan's centre block.
- **Named for the tools**: `pistol_grip` (firing hand), `forend` (a name-only box round the rear of the casing for the support hand), `trigger`, `charging_handle*` (part `action`), `pan_*` (part `mag`: the centre block) and `drum*` (part `drum`, child of `mag`: the turning body), `mag_post` and the feed opening painted on the receiver top (seen with the pan off).

## First person

- **Clips** (`v06g-mech-clips.js`): `lewis-pan-empty` (pan off, new pan on and turned until it latches, then the cocking handle), `lewis-pan-tactical` (pan change only: the bolt of an open-bolt gun is already back), `lewis-unjam` (cocking handle), `lewis-shot` (the drum step; a parts-only "grip" clip like the revolver's). Sounds `magout` / `magin` = `lewis-panoff` / `lewis-panon`.
- **Code**: one line in `FirearmClient.Actions.cs` (`MechAfterShot`): any gun that is not a revolver or an en-bloc ping plays the `shot` role; a gun without that clip is a no-op, so no other gun changes. `BridgeRules.GunCount` 23 to 24.
- **Hands** (`derive-anchors.js`): firing hand on the pistol grip, support hand under the rear of the casing with the `RIFLE_L` frame and the `rifle` sprint frame, `panL` (the left palm on the pan, rides the pan) and `chargeL` (left hand on the cocking handle). Wrist audit (`wrist-audit.js lewis`): bend 18 degrees at the hip, 16 at ADS, 28 sprinting, left-arm stretch 1.20 at the hip (the M249: 16 / 16 / 26 and 1.21), no hand pixels in the ADS picture.
- **Poses**: sight point x 13 (the aperture stands at x 9.8, so the eye is 4.5 u behind it), category `lmg` hip, sprint and kick. Third person: own pose group `lewis` (`gen-tppose.js`), so no other gun's pose moved.
- The cocking pose was first copied from the BAR (rolled right); with the pan on top that showed only the pan. It is now rolled left, so the left side and the handle show under the rim.

## Verification

- `tools/modelgen/zfight.js`: 0 pairs. `validate-json`, `validate-refs`, `validate-completeness`: 0 errors.
- Unit tests: 695 passed (4 new in `LewisV052Tests.cs`; `PistolHipAlignTests.RevolverShotIsAGripClip` now allows the second grip clip; the bridge test expects 24 guns).
- Emulators: `viewmodel-emu.js lewis`, `v06p-hands-sheet.js lewis` (a `PLAN.lewis` row), `emu-render.js mod gun-lewis`.
- Real client (AutoShot, `tools/shapepreview/autoshot/v052-lewis-run.ps1`, preset `full`): hip, ADS and the ADS transition, sprint, crouch, kick, fired frames (the flash sits on the casing mouth, the drum is caught mid-step), both reloads, unjam, inspect, third person from three sides, hotbar and ground item. 77 captures, no error or warning from the mod in the client or server log.

## Open points

- Nothing was judged by ear: listen to the shot (against the BAR) and the two pan sounds first.
- Cocking handle pose (end of the empty reload, unjam): in the emulator the gun rolls left and the handle shows under the pan rim; in the second in-game run the unjam frame still shows mostly the top of the pan and the left hand is hidden under it. Worth an eye check in game; if it reads badly, roll further left or lower the muzzle in `LEWIS_CHG` (`v06g-mech-clips.js`).
- Correction (v053-autoshotfix): the AutoShot harness played `clip: 'unjam'` as the generic `unjam` clip of viewmodel.json, not the gun's own role clip (here `lewis-unjam`), so every unjam capture of this and earlier guns showed the generic animation. Fixed in `AutoShotRunner.StartClip` (a name that is a role of the held gun now plays the role clip). The unjam question above stays open: re-shoot the unjam frames, then judge the pose.
- Translations of the four new item strings are machine drafts, like the other 0.5 and 0.6 strings. The sentence added to the hunting page is not translated yet (the translations of that page were already behind).
- `docs/moddb-description.html` and `MODDB.md` still say 23 guns and 0.510: another session has uncommitted work on those two files, so this branch leaves them alone.
- The stat numbers are a first balance pass on paper; they have not been played.
