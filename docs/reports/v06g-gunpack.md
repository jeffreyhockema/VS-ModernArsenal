# v0.6 gun pack "1915+": phase 2a, data (branch `v06g-gunpack`)

Phase 2a wires the 8 guns, 12 loads, 4 calibers and the tier rule into the generator chain and the data, on top of the v0.6 integration branch
(`24e4c9f`) with the three phase-1 branches (models, sounds, loads) merged. The mechanics of the new actions (lever, break, revolver,
en-bloc) are phase 2b: until then every gun works with the nearest existing mechanic, listed below. Forbidden files stayed untouched:
`FirearmServer*.cs`, `FirearmClient*.cs`, `MAItemFirearm.cs`, `TestCatalog.cs`, `GuiDialogTestMenu.cs`, no `viewmodel.json` category or clip
(only new `guns.<id>` entries), no README / CHANGELOG / FAQ / ModDB file.

## 1. What was wired

| Area | What |
|---|---|
| Loads | both loads splice patches applied (they applied cleanly next to the M79 40 mm loads); `AmmoTypes.Order` gained `38spl`, `bird`, `tip` at the END; construction `sp` (x1.15, ricochet angle x0.9); birdshot wound factor |
| Ammo items | `ammo-22lr` (+ `-hp`, `-sub`), `ammo-3030` (+ `-tip`), `ammo-3006` (+ `-ap`, `-hp` = 180 gr soft point), `ammo-357` (+ `-hp`, `-38spl`), `ammo-12ga-bird`; 12 fresh recipes, 27 reload recipes (`casing-3030/3006/357/38spl` in three wear tiers, birdshot hulls), traders, names and descriptions from the proposal |
| Art for them | `tools/modelgen-misc.js`: ammo trays `22lr 3030 3006 357` and case piles `3030 3006 357 38spl` (real case dimensions); `tools/texgen-misc.js`: 4 tray colours; `tools/texgen/ammo-types.js`: `tip-ftx`, `tip-lead`, `shell-bird`. The .22 LR has no case item |
| Guns | `tools/datagen/gen-v06g.js` (new) feeds `gen.js`: GUNS rows 16 to 23, `hunting` category, descriptions, recipes, soundRange, held speed, slots, per-gun sounds, trader stock |
| Generators | `release.ps1` (models, textures, guide), camo-regions (extract for rust only), derive-transforms GUNS / CAT / MISC rows, derive-anchors SPECS rows, tppose groups, `v06g-viewmodel-seed.js`, loudness classes, gen-rusted, holster `hunting`, validators |
| Handbook | per-gun and per-ammo entries (automatic), page 21 hunting guide (`gen-v06g-guide.js`, `docs/lang-keys-v06g-gunpack.json`), shots-to-kill page 27 picks the 8 guns up |
| Docs | `docs/DESIGN.md` section 16 (and the old roster / tier lines corrected) |

### Every hook in a shared file (all marked `v06g-gunpack`)

| File | Line(s) | Hook |
|---|---|---|
| `ModernArsenal/src/Shared/FirearmProps.cs` | 290 | `case "hunting"` category defaults |
| `ModernArsenal/src/Audio/GunAcoustics.cs` | 34, 54 | `.22 LR` is the pistol distant class and a 0.3 ring loudness (the 39A is category `hunting`) |
| `.../Ballistics/BallisticLoad.cs` | 35, 181 | `RepK`, `RealPellets`, `RealPelletDiameterMm` (loads splice, marked `v06g-loads`) |
| `.../Ballistics/ShotBallistics.cs`, `Terminal.cs`, `Server/ServerBallistics.cs`, `Shared/AmmoTypes.cs`, `Shared/Ballistics.cs` | 67 / 29, 160 / 289 / 91 / 131 | wound factor, `ShotFleshScale` (now 0.032), `sp`, the 3 appended types (marked `v06g-loads`) |
| `tools/datagen/gen.js` | 8, 95, 99, 101, 104, 121, 168, 241, 382, 400, 502, 541-549, 558, 584 | require, `hunting` CAT, NOISE / BARREL / PATTERN merge, M1911A1 name, `GUNS.push`, `patchGun`, attachments accept `hunting`, tier rule (4 recipes to steel), pack recipes, unique-layout check of every grid recipe, category name, descriptions, ammo texts, trader rewrite |
| `tools/datagen/ammo-types.js`, `gen-handloading.js`, `test-ballistics.js` | n/a | loads splice (`v0.6` / `v06g-loads` marks) |
| `tools/datagen/gen-rusted.js` | 32, 38, 42, 45 | `hunting` restoration time, loot weights, pack ammo loot, brass only for calibers with a case, new iron-tier text |
| `tools/datagen/gen-guide.js` | 59, 61 + 4 text spots | calibers, type tags, iron-tier list, ammo text, trader text |
| `tools/datagen/gen-v06-holster.js` | 165 | `hunting` entry of `HolsterPlacement.categoryPos` (`config/holster.json` is generated) |
| `tools/datagen/gen-v06-smallwins.js` | 31, 168, 228 | `sp` construction, caliber names, exports for the guide |
| `tools/release.ps1` | 75-76, 83, 125 | `gen-v06g` models, `texgen/gen-v06g` textures, `gen-v06g-guide` (one block each) |
| `tools/modelgen-misc.js`, `tools/texgen-misc.js`, `tools/texgen/ammo-types.js` | 298 / 357, 99, 88 | ammo / casing shapes, tray colours, tip textures |
| `tools/texgen/camo-regions.js`, `camo.js` | n/a, 140, 159 | pack regions extracted (rust needs them), no camo finish for the pack |
| `tools/shapepreview/derive-transforms.js` | 17, 37, 163 | GUNS, `CAT.hunting`, MISC rows for the new ammo and casings |
| `tools/shapepreview/derive-anchors.js` | 113 | SPECS rows (the models report's rows, all resolve) |
| `tools/tppose/gen-tppose.js` | 51, 98, 167 | groups `hunt`, `tommy`, `revolver` (new groups: existing guns' poses did not move) |
| `tools/soundsrc/loudness.js` | 62 | the 10 pack lines of the loudness ladder |
| `tools/soundgen/gen-hearing.js` | 5 | comment: the distant class of the new guns (the mapping itself is `GunAcoustics.ClassOf`) |
| `tools/merge/validate-json.js`, `validate-completeness.js` | 65 / 21 | pack sound names; wear-tier and `.38` case allow-list |
| `tools/shapepreview/autoshot/make-shotlist.js`, `arms-shots.js` | 19 / 12 | the 8 ids with the closest category |
| `ModernArsenal/assets/modernarsenal/config/viewmodel.json` | `guns.<8 ids>` | NEW entries only (parts, parents, pivots, sight, anchors; model70 reuses the m40a3 bolt clips, thompson / garand sounds) |

README sound credits: `process.js __none__ --docs` was run, the generated block was already current (no README diff).

## 2. Balance numbers

Standard load, one bullet, damage at 10 / 50 / 100 m (the page 27 chain), and body hits to kill at 50 m. HP from the vanilla entity JSON (hare 3,
deer 21, elk 30, brown bear 64).

| Gun | dmg row | 10 m | 50 m | 100 m | hare | deer | elk | bear |
|---|---|---|---|---|---|---|---|---|
| Marlin 39A (.22 LR) | 3.6 | 3.47 | 3.07 | 2.74 | 1 | 7 | 10 | 21 |
| Marlin 336 (.30-30 SP) | 9 | 8.77 | 7.90 | 6.90 | 1 | 3 | 4 | 9 |
| Marlin 336 + polymer tip | 9 | n/a | 10.93 | n/a | 1 | 2 | 3 | 6 |
| Model 70 (.30-06 ball) | 17 | 16.82 | 16.11 | 15.25 | 1 | 2 | 2 | 4 |
| Model 70 + 180 gr soft point | 17 | n/a | 20.20 | n/a | 1 | 2 | 2 | 4 |
| S&W .357 (JSP, 6 in) | 7.8 | 7.61 | 6.95 | 6.34 | 1 | 4 | 5 | 10 |
| Thompson (.45 ACP) | 6 | 5.93 | 5.67 | 5.38 | 1 | 4 | 6 | 12 |
| M1 Garand (.30-06) | 10.5 | 10.39 | 9.95 | 9.42 | 1 | 3 | 4 | 7 |
| BAR (.30-06) | 10 | 9.89 | 9.48 | 8.97 | 1 | 3 | 4 | 7 |
| Win 21 (00 buck, per pellet x 8) | 3.5 | 2.74 | 2.00 | 1.56 | n/a | n/a | n/a | n/a |

Recipes (all unique layouts, checked by `gen.js` against every grid recipe): iron `marlin39a` `LrS,_MG`, `win21` `LLR,GMS` (a large receiver:
the Model 21 is a big boxlock frame, and it gives the iron large receiver a use after the AK-47 left); steel `sw27` `BrM,_GM`, `model70`
`LRS,GM_`, `marlin336` `LrS,GM_`, `thompson` `BrS,GMG`, `garand` `LRS,RMG`, `bar` `LHS,RMG,_M_`.

The proposal's `reload` values for the two guns that will reload stepwise were changed to TOTAL times until 2b, because the current server refills the
whole gun in one action of `reload` seconds: Win 21 2.4 s (was 0.6 per shell), S&W 4.2 s (was 0.5 per round). 2b switches them back.
S&W barrel 152 mm (damage unchanged at 7.8: +3.8 m/s from 5 to 6 in); Win 21 pattern 0.65 in/yd, 28 in barrel; Marlin 39A is 1938.

## 3. Birdshot calibration (real vanilla boxes)

`Terminal.BodyDepth` is 0.6 x the selection box width, and the selection box of an entity is its `hitboxSize` x (square footprint):

| Animal | Vanilla hitbox (`hitboxSize` / `hitBoxSizeByType`) | Body depth | HP |
|---|---|---|---|
| hare | 0.75 x 0.5 | 0.45 m | 3 |
| deer (default "*", also fallow 1.0, whitetail 1.1) | 0.9 x 0.9 | 0.54 m (0.60, 0.66) | 21 |
| elk (`deer-elk`) | 1.3 x 1.5 | 0.78 m | 30 |

The phase-1 numbers assumed 0.12 m for the hare and 0.30 m for the deer, so the hare was the one too lightly modelled. With the real depths
`ShotFleshScale` 0.06 killed no hare at all (wound factor 0.21), so it was lowered. At 0.032 (Win 21, 28 in barrel, pattern 0.65, 24 pellets, hitting the
selection box; the test replays the C# 1:1):

| | 10 m | 20 m | 30 m | 40 m |
|---|---|---|---|---|
| hare, shell centred | dead | dead (100 %) | dead (100 %) | 0 % |
| hare, with ADS pointing error | n/a | 94 % dead | 19 % | n/a |
| deer, all pellets in | 36 % of its HP | **22 %** | n/a | n/a |

A hare at 20 m dies, a deer at 20 m takes about a fifth (target: under 25 %), the effective range ends near 25 m. The whitetail (0.66 m) takes less. The JS
test (`test-ballistics-v06g.js`) and `BirdshotV06gTests` carry the real box sizes; both pass. Constant: `Terminal.ShotFleshScale = 0.032`.

## 4. Tier change effects

Iron tier is now `m1911` (shown as M1911A1; code `gun-m1911` unchanged), `r870`, `win21`, `marlin39a`. `ak47`, `m9`, `mp5`, `ump45` take steel parts only.

- **Progression**: the first reachable guns are now one pistol (M1911A1, .45), two shotguns (R870, Win 21) and a .22 rifle. No iron-age SMG or rifle remains: the
  MP5, UMP45 and AK-47 need steel (a steel-age player loses nothing: iron recipes accept steel parts, steel recipes do not accept iron). The cheapest
  "assault weapon" moves from iron to steel; the M9, the commonest rusted pistol, also needs steel to restore.
- **Rusted loot**: unchanged weights keyed by id (not by tier). Restoring a rusted M9, MP5, UMP45 or AK-47 now needs a STEEL mechanism and a steel
  barrel (`mechTiers` / `barrelTiers` come from the recipe, so the bench follows); the rusted parts from ruins (count as iron) no longer work for them. These four
  were 44 % of the pre-pack gun loot roll. With the pack the roll is: M1911A1 14 %, M9 14 %, Marlin 39A 9.4 %, R870 8.6 %, AK-47 6.2 %, Deagle 5.5 %, MP5 5.5 %, UMP45 5.5 %,
  Win 21 4.7 %, S&W 3.9 %, Marlin 336 3.9 %, M4A1 3.1 %, SPAS 3.1 %, Model 70 2.3 %, SCAR / M40A3 / Garand / Thompson 2.0 % each, BAR / M249 0.6 %, M79 0.5 %, Barrett /
  RPG 0.4 %; the pack is 28.8 % of it. New ammo is in the ammo roll (.22 LR 14, .30-30 / .30-06 6, .357 8), spent brass for the three centerfire
  calibers (no .22 brass), not for the .38.
- **Traders**: nothing keys on tier. The M9 still sells at the treasure hunter (34 gears) although it is now steel tier: a possible fix is a price rise, not done.
  New stock: survival goods sell the Marlin 39A (22) and the Win 21 (38) and every hunting load (.22 LR 3, .22 HP 4, .22 sub 5, .30-30 6, tip 8, .30-06 7, soft point 8,
  .357 6, .357 HP 8, .38 4, birdshot 3 gears a stack); commodities buy `.30-06` and `.357` cases (1 gear per 32).
- **Parts**: `gunpart-receiverlarge-iron` was used by no recipe after the AK-47 moved; the Win 21 recipe now uses it (otherwise `validate-completeness` fails).
- Texts updated: item descriptions (M9, MP5, UMP45, AK-47 "Steel tier"; M1911 "M1911A1"), handbook page 1 tier list, restore text on the rusted page, DESIGN.

## 5. How each gun behaves until phase 2b

Read of `FirearmProps` / `FirearmServer` / `FirearmClient` / `ViewModelAnimator` (no change made): an unknown `action` string is just a string
(only `auto`, `pump`, `bolt` are tested), an unknown `reloadType` is a magazine reload (only `single` differs). Nothing throws. Boot test and 402 unit tests are green.

| Gun | Fires | Reloads | Animation / sound now |
|---|---|---|---|
| marlin39a | semi, rate-limited by rpm 130 (0.46 s); no cycle | `single`: one round per 0.4 s, up to 19 | `round-insert` per round; after loading from empty `lever-cycle` plays as the "rack"; no lever motion |
| marlin336 | semi, rpm 90 (0.67 s) | `single`, 0.6 s per round, up to 6 | same |
| model70 | a real bolt: 1.1 s `bolt-cycle` between shots, uses the m40a3 bolt clips on `action` / `boltHandle` (angles unchecked) | `single`, 0.75 s per round, up to 5 | `round-insert`, bolt-cycle |
| win21 | semi, both barrels one after the other at 180 rpm | a magazine-style refill of 2 shells in 2.4 s | `break-open` once; nothing opens |
| sw27 | semi, 160 rpm | refills all 6 in one 4.2 s action | `revolver-open` once; pistol clips and slide |
| thompson | auto / semi, open-bolt not modelled, 650 rpm | 20-round mag, 2.6 s | `thompson-magout` / `magin` through the viewmodel `sounds` override |
| garand | semi, 300 rpm; the clip stays in (8 rounds) | plain magazine reload of 1.7 s, tops up at any time | `enbloc-insert` on mag-in, `enbloc-ping` on mag-out (not after the last shot) |
| bar | auto / semi 550 rpm | 20-round mag, 3.0 s | `magin-lmg` / `magout-lmg`, `mag-empty-ar` clip |

Ejected cases: every gun but the RPG throws a case per shot (`EjectsCasings`); the server recovers the case from the ammo item, so the .22 LR (no casing
attribute) leaves nothing. A revolver ejects at the shot until 2b; the break action ejects both shells at the shot.

## 6. Hearing / loudness

`loudness.js --apply` levelled the 45 new masters (`loudness-orig` has them), `--check` passes. The distant class of the new guns comes from
`GunAcoustics.ClassOf`: the S&W (pistol) and Thompson (smg) are `distant-pistol`; the 39A is `distant-pistol` (new `.22 LR` branch), the rest `distant-rifle`.

## 7. Choices to check

- **Camo finishes**: none for the pack (SKIP_CAMO in `camo.js`); the wood-stocked hunting and WWII guns look wrong in woodland / urban paint, and only palette
  materials would recolour. They DO get rusted variants (all 8, weights above) and appear in the showcase / gun rack as any gun.
- **Gun rack**: generic (`RackLayout.IsPistol` by category): the S&W hangs as a pistol, the others as long guns; no data hook was needed.
- **Holster**: the sling `hunting` offset is a first cut `[0.15, -0.9, 0]` (halfway between the shotgun and the sniper); `battle` (Garand) uses the default.
- **Marlin 39A suppressor** uses the existing `suppressed-pistol` sound (a quiet .22), the Model 70 `suppressed-rifle`.
- **tppose**: first-cut groups `hunt` (the 4 rifles, the Win 21 and the BAR), `tommy`, `revolver`; hand points were read off the shapes (the Marlin 39A tube reload point is a
  guess).

## 8. Verification

- Full chain: `powershell -File tools/release.ps1 -Models -Textures -Sounds`: all 44 generator steps, `validate-json`, `validate-refs` (0 errors, 127 old warnings) and
  `validate-completeness` (0 errors) PASS; the run is idempotent (a second run changes only `en.json`'s hunting text). The step "validate: translations" FAILS on missing translations (201 new keys,
  13 handbook texts whose English links changed: expected, a translation pass is next), so the script stops there: the later steps were run by hand.
- `check-guide-links` 0 broken of 667, `test-ballistics` and `test-ballistics-v06g` pass, `loudness --check` OK.
- `dotnet test`: 402 passed (new: `BirdshotV06gTests` 8, `GunPackV06gTests` 5). `build.ps1` 0 warnings, 0 errors. `boot-test.ps1 -FailOnError`: 23 guns, errors=0.

### Screenshots (AutoShot, one run of 15 captures under the shared lock, taken and released)

Shot list `%TEMP%\ma\shots\list-g1.json` (a scratch list; `make-shotlist.js` and `arms-shots.js` now know the 8 ids): the test menu on the Weapons and Ammo tabs, the 8 guns at the hip in first person, 4 third-person views, the 8 guns in the hotbar.

| | |
|---|---|
| Test menu, Weapons tab: the new guns follow the old ones (the catalog's order table does not list them yet; `TestCatalog.cs` is the tripod stream's) ![](img/v06g-gunpack/menu_guns.jpg) | Test menu, Ammo tab: the new trays, tips and the birdshot hull (the 5th row on the left; .357, .30-06, .30-30, .22 LR) ![](img/v06g-gunpack/menu_ammo.jpg) |
| First person at the hip, 8 guns (bar, garand, marlin336, marlin39a / model70, sw27, thompson, win21) ![](img/v06g-gunpack/hips.jpg) | Third person (model70, sw27 side, thompson, win21) ![](img/v06g-gunpack/tp.jpg) |
| Hotbar icons and the Marlin 39A in hand ![](img/v06g-gunpack/hotbar_pack.jpg) | Offline emulator, Win 21 and Thompson ![](img/v06g-gunpack/emu-win21.png) ![](img/v06g-gunpack/emu-thompson.png) |

What the shots show, and what is left for 2b: every model, icon and texture loads in the real client (no missing-texture or shape error in the AutoShot log, the boot log is clean); the
third-person carry works for all groups; the S&W is held like a pistol. Not tuned (2b): the first-person hip poses are the category defaults, so on the Marlin 39A, Marlin 336 and Model 70 the support
hand does not show at the hip (anchors exist; the forend is far forward at the default pose), the Marlins' receivers sit close to the camera, and the hip `pos` / `rot` of `hunting` and `battle` could be tuned per gun; the Win 21 barrels point a little high. No transform was broken enough to fix.

## 9. Proposed README / CHANGELOG text (not applied)

**README, features list:**

> - **The 1915+ gun pack**: eight guns from 1918 to 1948: Marlin 39A (.22 LR lever, 1938), Winchester Model 21 (side-by-side 12 gauge), S&W .357 Magnum (swing-out revolver), Winchester Model 70 (.30-06 bolt),
>   Marlin 336 (.30-30 lever), Thompson M1928A1, M1 Garand and the BAR. New calibers .22 LR, .30-30, .30-06 and .357 (with .38 Special), 12 gauge birdshot (24 representative pellets, a hare at 20 m dies, a deer only
>   takes a fifth), a hunting handbook page, rusted versions, handloading for the new cases. The AK-47, M9, MP5 and UMP45 now need steel parts; the M1911 is the M1911A1.

**CHANGELOG, 0.6.0 Added / Changed:**

> Added
> - Eight new firearms (Marlin 39A, Winchester Model 21, S&W .357 Magnum, Winchester Model 70, Marlin 336, Thompson M1928A1, M1 Garand, BAR) with models, sounds, rusted variants and handbook entries.
> - Calibers .22 LR (rimfire, no recoverable case), .30-30 Winchester, .30-06 Springfield, .357 Magnum with .38 Special (own cases); 12 gauge birdshot; the polymer-tip and soft-point loads; handloading for the new cases.
> - New gun category "hunting"; the scope, red dot and suppressor accept it. New handbook page "Modern Arsenal 21: Hunting and the 1915+ guns".
> - Birdshot is simulated with 24 representative pellets and a wound factor, so it kills small game but not deer.
> Changed
> - Tier rule: the iron tier is M1911A1, Remington 870, Winchester Model 21 and Marlin 39A; the AK-47, M9, MP5 and UMP45 now need steel parts (and steel parts to restore a rusted one).
> - The M1911 is now called M1911A1.
> Known gaps
> - The lever, break-open, revolver and en-bloc actions use the existing mechanics until the next pass (no lever, hinge, cylinder or clip animation yet).

## 10. Phase 2b task list (mechanics)

1. **lever** (`marlin39a`, `marlin336`): make `Action == "lever"` cycle like a pump (`IsLever`): fire -> `lever-cycle` (or `lever-open` at 40 % and `lever-close` at 80 %) with the `lever` part rotating +50 deg about its pivot and the `bolt` part sliding; `NeedsCycle` true with `cycleTime` 0.45 / 0.6; empty-chamber and casing eject at the cycle (like the bolt gun: `GunTiming.BoltCasingAt`); clips `lever-cycle` in `viewmodel.json`.
2. **tube loading** (the Marlins): per-round clip (`round_load` part is the loose cartridge: 39A at the tube front, 336 at the gate), sound `round-insert`; a `shellInsert` clip per gun; the loaded-from-empty "rack" is already `lever-cycle` through `Sounds.Cycle`.
3. **break** (`win21`): reload type `break`: open (`barrels` -35 deg about the hinge, `top_lever` +70 deg, `break-open`), eject the SPENT shells (`hull-eject`; recover hulls then, not at the shot), insert 1 or 2 shells (`shell_load`, `shell_load2`, parent `barrels`, `round-insert`), close (`break-close`). Start from `m79-reload` (`guns.m79`, 3.0 s: barrel pivot, warhead, latch) and add two shells. Per-shell time 0.6 s, restore the proposal's `reload` 0.6 (the data row now carries 2.4 total). Per-barrel fire: the right barrel (modified) then the left (full, 0.55 in/yd) could use two patterns.
4. **revolver** (`sw27`): open (`crane` + `cylinder` rotate -90 deg out to the left, `revolver-open`), eject (`ejector_rod` -1.3, `revolver-eject`, drop cases then), load per round (0.5 s, `round_load` into the cylinder, `round-insert`), close (`revolver-close`), cock sound `revolver-cock` on the first shot (single action) or double-action 160 rpm; `cylinder` +60 deg per shot, `hammer` +35 deg; set `reload` back to 0.5 per round; the ejector-rod chain is three levels deep (`ejector` -> `cylinder` -> `crane`): check `ViewModelMeshes` parenting two levels, or re-parent `ejector` to `crane`.
5. **enbloc** (`garand`): reload only when EMPTY (a partly loaded clip cannot be topped up; the unload key drops it), loads a full 8-round clip in one 1.7 s action (`clip` part into the well, `bolt` forward, `enbloc-insert`), and after the last shot the clip pings out (`enbloc-ping` at the shot, the plates fly up: the `clip` part with `clipRounds` hidden); `op_rod` -3.3 on every shot.
6. **casing-on-reload**: spent cases from the revolver (ejector) and the break action (eject) are recovered at the reload instead of per shot; the .22 (rimfire) never recovers; the Garand case goes up and right.
7. **viewmodel clips** in `config/viewmodel.json`: `lever-cycle`, a `round-load` clip for the Marlins, `break-reload` (copy of `m79-reload`), `revolver-reload`, `enbloc-reload`, `enbloc-eject`; `guns.<id>.sounds` mapping (`open`, `insert`, `close`); hand-tune the hip / ADS poses and the sling `hunting` offset; the Model 70 `boltHandle` droop sign (the handle rests at +32 deg) against `bolt-cycle`; BAR `lmg` category clips (it has no lid or belt).
8. **tppose**: re-solve the `hunt`, `tommy`, `revolver` groups (`left` / `mag` points in `gen-tppose.js`), a break-open reload pose for the shotgun and the revolver, a Garand clip pose; then `gen-tppose.js --write`.
9. **Counts and tests**: `FirearmProps.IsLever` / `IsBreak` / `IsRevolver` / `IsEnbloc`, the HUD (6 / 2 / 8 labels), `MAItemFirearm` tooltip for the reload type, `TestCatalog.GunOrderTable` (the new guns sort last now), `GuiDialogTestMenu`, the `ammo-types` HUD tag texts (`.38`, `BIRD`, `TIP`), unit tests for the cycle and clip rules.
10. **Open questions** (see section 7): per-barrel pattern for the Model 21, the Thompson 50 / 100-round drum (not modelled), the BAR bipod, camo for the pack, a price for the M9.
