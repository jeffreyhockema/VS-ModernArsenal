# v053-simpleammo: Simple Ammo world option

**0.700.0-pre.1: on by default for new worlds, and the handbook hides the other setting's rounds; see docs/reports/v0601-guns.md section 6.**

User decision (v053 brief): a world-creation option that groups the calibers into ammunition classes, so a world has four kinds of rounds to make and carry instead of fourteen. Off by default, fixed once the world is created, server ModConfig override. Modelled on the gun era limit (`docs/reports/v052-era.md`).

## What it does
- World setting **Simple Ammo** (`worldconfig.json` at the mod root, bool attribute `maSimpleAmmo`, category `modernarsenal` = the Create World tab "Modern Arsenal" of the v053-worldopts branch, whose lang key `worldconfig-category-modernarsenal` comes with that branch; default false). English texts in `assets/game/lang/worldconfig-en.json` (the other 8 languages: lead).
- Server option `SimpleAmmo` in ModConfig: 0 = follow the world setting (default), 1 = on, -1 = off whatever the world says. In ConfigSchema (range -1..1), shown by `/arsenal config`.
- **Fixed at creation.** At the first start with this option the world's value is stored in the save (`SaveGame.StoreData("modernarsenal:simpleammo-world")`); later starts use the stored value, so a `/worldconfig maSimpleAmmo` change does not switch an existing world (warning in the log). Nothing is ever converted. The ModConfig override still switches on purpose (admin's call; old rounds then stay in inventories but do not load).
- Classes (data: `config/simpleammo.json`, hand-written, the only mapping):

| Class | Key | Calibers | Round items |
|---|---|---|---|
| .22 | `22lr` | 22lr | unchanged |
| Pistol | `pistol` | 9mm, 45acp, 357 (+ alias 38spl), 50ae, 762x25 | `ammo-pistol`, `-hp`, `-ap`, `-sub`, `-bp` |
| Rifle | `rifle` | 556, 762x39, 762x51, 3006, 3030, 303, 762x54r, 792x57 | `ammo-rifle`, `-hp`, `-ap`, `-inc`, `-match`, `-bp` |
| Shotgun | `12ga` | 12ga | unchanged |
| Unchanged | | 50bmg, 40mm, rocket (grenades are not ammo) | unchanged |

  762x25, 762x54r and 792x57 are not fired by any gun yet (the v053 gun streams add them); the mapping tolerates that and maps them as soon as a gun uses them. A unit test fails if a gun fires a caliber that is in no class and not in `unchanged`.
- **Both item sets are always registered.** The class items (23: rounds, two corroded rounds, cases incl. worn/tired, two case dies, two primers) live in `itemtypes/simpleammo/` as single-code files; the mode only decides what is made, given and accepted. So a world can be switched by the admin without unknown-item errors, and the Backrooms mod can look items up in either mode.

## Ballistics: a class round in different guns
**The gun's own caliber decides everything; the class round only decides which guns can load it.** `AmmoProps.ForGun(world, gunCaliber, type)` (used by `FirearmStats.Compute`, so damage, range, spread, armour tier, ballistics and the HUD follow it):
1. In a classic world, or for a class whose key is a caliber (.22, 12 gauge, .50 BMG): the round's own props, as before.
2. In a Simple Ammo world the type chain is tried against the gun's **native** items: `ammo-<gun caliber>-<type>`, then the `typeFallback` (rifle HP in a .30-30 is its `tip` flat-nose load). The first native load found is used with all its numbers (tier, damage/range/spread multipliers, the ballistic load in `loads.json`). So a rifle round in the M4A1 flies and hits as 5.56 M855, in the Model 70 as .30-06 M2 ball; a rifle AP round in the AK as its 7N10-type AP load; pistol HP in a Desert Eagle as .50 AE HP.
3. A type the gun's caliber never had (pistol AP in a .357, pistol SUB in a .45, rifle INC in a .30-30): the gun's standard (FMJ) ballistic load and case life, with the class load's own multipliers (AP 0.85 damage, 1.15 vs armour, ...) and its armour tier step over the gun's standard round (`tierDelta`: AP +1, HP -1, others 0).

`AmmoProps.Type` stays the loaded (class) type, so the HUD, the type cycle (N) and the per-frame stats cache keep working; a new `LoadType` names the ballistic load (`ShotBallistics` reads it). `damageMult` from the gun and the type multipliers apply as usual. Corroded class rounds fire as the gun's standard load with the corroded 0.9 damage and misfire chance. The class items carry no `load`, `v0` or `energyJ` of their own (removed by the generator) so nothing can read a "pistol caliber" muzzle energy by accident.

Why: the alternatives were one class ballistic profile (a 5.56 and a .30-06 would hit the same: the guns lose their identity, and the Barrett-vs-M4 balance work in `loads.json` would be flattened) or scaling damage by a class reference load (the same numbers with extra rounding). Firing the gun's own load keeps every balance number already tested (shots-to-kill page, armour tiers, ballistics tests) valid in both modes.

## Handloading per class
- One pistol case (`casing-pistol`, + worn/tired), one rifle case (`casing-rifle`), one case die each (`casedie-pistol`, `casedie-rifle`, smithing like the per-caliber dies), one primer each (`primer-pistol` made like the small pistol primer `primer`, `primer-rifle` like the large rifle primer). Reference calibers for the recipe numbers (case brass, powder charge, batch size, case life, item models): 9mm for pistol, 7.62x51 for rifle (`reference` in the data).
- Recipes (generated, `recipes/grid/simpleammo/`, 72 grid + 2 smithing): draw case, reload with iron press and crude press per type and tier (6 types x 3 tiers x 2 presses per class), primer, pull-down of corroded rounds. Black powder rounds work (reloadable with black powder, same as the per-caliber bp recipes).
- 12 gauge hulls, `.50 BMG` cases and their primers stay as they are; .22 LR stays rimfire (spent `casing-22lr` melts to brass, no reload recipe, no rimfire die in either mode).
- In a Simple Ammo world the per-caliber rounds, cases, dies, reload/draw/pull-down recipes of the mapped calibers and the replaced primers (`primer`, `primer-largepistol`, `primer-smallrifle`, `primer-largerifle`) are not made; the recipe graph (same propagation as the era limit) adds nothing else. In a classic world only the class items are not made.

## Where the mode is enforced
- **Recipes** (server, `SimpleAmmoSystem`, order 1.4 after the RecipeLoader and before the era limit at 1.5): every grid and smithing recipe of this mod that makes or needs an item of the other mode is removed before clients get the registry. Log: `Simple Ammo: on (world setting True, fixed now, SimpleAmmo 0): 292 grid and 30 smithing recipes of the other mode removed; further items not made: [primer,primer-largepistol,primer-largerifle,primer-smallrifle].` At GameReady a check lists the craftable rounds, cases and primers from the final registry and says `none of the other mode` (or `ERROR-LEAK`).
- **Bug found and fixed for both options: removing from `World.GridRecipes` did not stop the craft.** In 1.22 the crafting grid (`InventoryCraftingGrid.FindMatchingRecipe`) looks recipes up through `World.FastSearchRecipesByIngredient`, filled by the recipe loader while resolving ingredients, and only skips recipes with `Enabled == false`. The first in-game run showed the server still matching a removed per-caliber reload (output `ammo-9mm` in a Simple Ammo world) and syncing it into the grid. New `src/Shared/RecipeRemoval.cs`: a removed recipe is also disabled and dropped from every fast-search list. **The era limit (`EraSystem`) had the same leak** (its report says "cannot be crafted" was shown by the registry, not by a grid craft); it now uses the same helper. Clients never had the recipes (they get the registry after the removal), so the client grid showed nothing; the server-side match was the leak.
- **Guns** take only the rounds of their class key: `AmmoUtil.AmmoKey(caliber)` maps the caliber, and every count/take/give/type lookup (`IsAmmoFor`, `AmmoItem`, `TypesFor`, `AmmoProps.Get`) goes through it. Unloading gives the class rounds back. Per-caliber rounds of a mapped caliber in a Simple Ammo world have the tooltip line "Not used in this Simple Ammo world" (orange) and do not load; class rounds in a classic world say the same.
- **Loot**: ruin chest loot (`RuinLoot`), rusted-gun loot vessels and their companions (`RustedLootBehavior`) convert the codes through `SimpleAmmoRules.ConvertCode` (ammo/ammocorroded/casing/casedie of a mapped caliber to the class item, replaced primers to the class primer) and then apply the era/inactive check to the converted code.
- **Traders**: `patches/traders-simpleammo.json` adds the class rows (prices of the reference caliber's rows); `TraderFilter` removes inactive items of either mode from selling and buying lists.
- **Starting kit**: `StartKit.AdaptToSimpleAmmo` after the era adaptation. The default kit (Marlin 39A, 100 x .22 LR) is unchanged; an era fallback kit (1918: SMLE + .303) gets rifle rounds.
- **HUD / tooltips / handbook**: HUD type text "Pistol FMJ", "Rifle AP"; no-ammo message names the class ("No pistol rounds"); gun tooltip line "Takes pistol rounds (Simple Ammo)"; class round tooltip "Fires as the gun's own load (Simple Ammo)" and "Used by" lists every gun of the class; new handbook page 32 "Simple Ammo" (`modernarsenal-simpleammo`); each class gun's handbook page gets a "Simple Ammo" section (`patches/handbook-simpleammo.json`); class item pages say "Only in a world with Simple Ammo turned on". The per-gun handbook ammunition text stays the classic one (the extra section explains the class), see open questions.
- **`/arsenal status`**: a "Simple Ammo: on/off" line. Client mode comes with the config sync packet (`ConfigSyncPacket.SimpleAmmo`, ProtoMember 3).
- **Era limit**: a class is available as soon as any allowed gun uses it (class year = earliest member caliber: rifle 1915 with the Lewis gun, pistol 1924 with the M1911A1; `EraData.CaliberGroups` from `SimpleAmmoSystem.LoadData`). So in a 1918 world the pistol class does not exist (no pistol gun), the rifle class does.
- **Quivers and Sheaths**: `gen-v052-compat.js` adds `ammo-pistol*` and `ammo-rifle*` to the ammo wildcards (77 ops).
- **Backrooms bridge**: additive, `bridge` stays 1. New fields `simpleAmmo` (bool) and `ammoCalibers` (string[]: the keys to build corroded loot from in this world; in a Simple Ammo world `pistol, 22lr, 12ga, rifle, 50bmg`). `calibers` keeps its meaning. **In a Simple Ammo world `corrodedAmmo` is false**, so an old reader gives no corroded rounds instead of rounds the guns refuse. Documented in `docs/API_NOTES.md`.

## Files
- Data: `config/simpleammo.json`; logic: `src/Shared/SimpleAmmoRules.cs` (pure, unit-tested), `SimpleAmmoSystem.cs` (server system + client mode), `RecipeRemoval.cs`; edits in `AmmoUtil`, `AmmoTypes` (`AmmoProps.ForGun`, `LoadType`), `FirearmStats`, `ShotBallistics`, `MAItemAmmo`, `MAItemFirearm`, `FirearmClient`, `RuinLoot`, `RustedLootBehavior`, `TraderFilter`, `StartKit(System)`, `BridgeRules/BridgeModule`, `ArsenalConfig`, `ConfigSchema`, `AdminCommands`, `EraRules`, `EraSystem`.
- Generator: `tools/datagen/gen-simpleammo.js` (in the release chain after gen-v052-heavy): class items, recipes, trader patch, handbook patch + page 32, `docs/lang-keys-v053-simpleammo.json` (88 en keys). `tools/texgen-misc.js`: pistol/rifle tray, label, die band and primer tints (new PNGs only).
- Validators: `validate-json` lets a class recipe share its layout with the per-caliber recipe it replaces (only one lives in a world); `validate-completeness` knows the class sources (converted loot, class trader patch, case wear) and that class rounds are fired by the mapped guns.
- Tools: `tools/merge/boot-test.ps1 -SimpleAmmo <-1|0|1> -WorldSimpleAmmo <true|false>`; `tools/shapepreview/autoshot/v053-simpleammo-run.ps1` + `-shots.js` (takes both client locks).

## Checks
- `dotnet test`: 1037 pass (new `SimpleAmmoTests`: mapping and every gun caliber mapped or unchanged, unmapped future calibers, mode resolve and fixed world setting, schema and worldconfig, `AmmoKey`/`ConvertCode`, converted loot codes exist, class items exist, 6 reloads per type, recipe graph on (exactly the 4 replaced primers derived) and off (only class files inactive), no two live grid recipes of a mode share a layout, ballistics resolution (own load, fallback chain, tier step), era groups, start kit, bridge `ammoCalibers`, Quivers patch, trader rows). Older handloading tests skip `recipes/grid/simpleammo/` (they check the per-caliber chain).
- Release chain: every generator and validator passes except `lang-coverage` (88 new en keys, not yet translated: the lead's pass). check-guide-links 967 links 0 broken, test-ballistics, loudness --check, merge-lang --check pass. Build 0 warnings, zip 10.4 MB.
- Boot test (headless server, errors=0, bridge + noise self-test lines 2 in every run):
  - option off (default): `Simple Ammo: off (world setting False, fixed now, SimpleAmmo 0): 72 grid and 6 smithing recipes of the other mode removed; further items not made: []`; check: 64 round kinds, per-caliber cases/primers, `none of the other mode`.
  - world setting on (`--withconfig maSimpleAmmo true`): `on ... 292 grid and 30 smithing recipes removed; further items not made: [primer,primer-largepistol,primer-largerifle,primer-smallrifle]`; check: rounds `12ga*, 22lr*, 40mm*, 50bmg*, pistol*, rifle*, rocket`, cases/primers `casing-50bmg, casing-pistol, casing-rifle, hull-12ga, primer-50bmg, primer-pistol, primer-rifle, primer-shotshell`, `none of the other mode`.
  - ModConfig `SimpleAmmo 1` with the world off: on. ModConfig `SimpleAmmo -1` with the world on: off.
  - After the `RecipeRemoval` fix: off and on (with the world era 1945 at the same time) errors=0, `-FailOnError` passes. Era 1945 + Simple Ammo: "Gun era check: 10 craftable guns [bar,garand,lewis,m1911,marlin39a,model70,smle,sw27,thompson,win21]", "Simple Ammo check (on): craftable rounds [12ga*, 22lr*, pistol*, rifle*]; cases and primers [casing-pistol,casing-rifle,hull-12ga,primer-pistol,primer-rifle,primer-shotshell], none of the other mode" (no .50 BMG, 40 mm or rockets in 1945).
  - No new warnings in either mode (handbook patch applies cleanly).
- **In game (AutoShot, option on)**: `tools/shapepreview/autoshot/v053-simpleammo-run.ps1` (scratch data path, ModConfig `SimpleAmmo 1`, fresh world, both client locks taken and released; the end-of-run `GuiScreenRunningGame.RenderToPrimary` NullReferenceException is the known vanilla quit crash). Survival mode, hotbar holding 60 class rounds and 60 x 9mm:
  - Empty guns reloaded from the class rounds and the 9mm stayed untouched: M9 15 (pistol 60 -> 45), M1911 7 (pistol HP 60 -> 53), Desert Eagle 7 (pistol 60 -> 53), M4A1 30 (rifle 60 -> 30), AK-47 30 (rifle AP 60 -> 30), M40A3 5 (rifle match 60 -> 55); the M4A1 fired a class round. The Marlin 39A loads .22 LR as before.
  - An M9 with only 9mm and 5.56 rounds in the hotbar does not load (0 / 0, both stacks stay 60).
  - HUD label: "Pistol FMJ", "Rifle AP", "Rifle MATCH".
  - Crafting grid (server match, read from the output slot): class pistol reload -> `ammo-pistol` x29, class rifle reload -> `ammo-rifle`, copper bit + priming compound -> `primer-pistol`; the per-caliber 9mm and 7.62x51 reloads -> nothing (first run, before `RecipeRemoval`: the 9mm reload still gave `ammo-9mm`, see above).
  - Handbook: page "Simple Ammo", the pistol rounds page (caliber "Pistol (Simple Ammo)", "Fires as the gun's own load", used by every pistol gun), the M4A1 page's Simple Ammo section. `/arsenal status`: "Simple Ammo: on (pistol, rifle, .22 and shotgun rounds)".
  - Found in the run and fixed: the out-of-ammo tip said "this gun needs 9mm Parabellum"; it now names the class ("pistol rounds", `SimpleAmmoSystem.ClassRoundsName`). A short re-run (`-Only refuse,status`) confirmed the refusal again; the tip itself did not show there (tips show once per client and the scratch client had seen it), so the new wording is not seen in game.

| | |
|---|---|
| ![M9 reloaded from pistol rounds](img/v053-simpleammo/reload_m9_s02.jpg) | ![AK-47 with rifle AP](img/v053-simpleammo/reload_ak47_s02.jpg) |
| ![M40A3 with rifle match](img/v053-simpleammo/reload_m40a3_s02.jpg) | ![class pistol reload in the grid](img/v053-simpleammo/craft_reload_pistol.jpg) |
| ![per-caliber 9mm reload: no output](img/v053-simpleammo/craft_reload_9mm_gone.jpg) | ![class primer](img/v053-simpleammo/craft_primer_pistol.jpg) |
| ![handbook page](img/v053-simpleammo/handbook_simpleammo.jpg) | ![pistol rounds page](img/v053-simpleammo/handbook_ammo_pistol.jpg) |
| ![M4A1 page, Simple Ammo section](img/v053-simpleammo/handbook_m4a1.jpg) | |

- Not checked in game: the Create World screen toggle (the world was switched by ModConfig; the world setting path is covered by the boot test with `--withconfig`), traders, loot vessels and ruin chests (logic and unit tests), the anvil UI for the case dies, a classic-world client run (boot test only).

## Open questions / not done
- **Translations**: 88 en keys (`docs/lang-keys-v053-simpleammo.json`) and the two worldconfig keys need the 8-language pass; lang-coverage fails until then.
- **networkVersion**: `ConfigSyncPacket` got ProtoMember 3 (additive; old clients ignore it). Bump or not: lead's call.
- **Backrooms**: needs an update to read `ammoCalibers` (and to give `casing-pistol`/`casing-rifle`, `ammocorroded-pistol`/`-rifle` in a Simple Ammo world). Until then it gives no corroded rounds in Simple Ammo worlds (by `corrodedAmmo` false); its other per-caliber wares (cases) would still be per-caliber items, which the class guns do not use.
- **Per-gun handbook ammo text** stays the classic one ("5.56 rounds") with a Simple Ammo section added below; making the generated text mode-aware would need a runtime handbook hook. The tooltip line on the gun is mode-aware.
- **New guns of the v053 gun streams** (762x25, 762x54r, 792x57): mapped in the data, but `gen-simpleammo.js` must be re-run after they land (handbook sections for the new guns, Quivers wildcard unchanged). If a new gun brings a new caliber that is not in the data, `SimpleAmmoTests.EveryGunCaliberIsMappedOrUnchanged` fails on purpose.
- The admin override switching an existing world: rounds of the other mode stay in chests and inventories (inert, tooltip says why). Not converted, per the brief.
- The handbook page is reachable from the class item pages, the gun pages and the search; not linked from the main page (like the era page).
