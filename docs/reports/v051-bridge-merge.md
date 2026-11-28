# 0.510.0-pre.1: merging the Backrooms bridge (v07-bridge) into the 0.510 line

Branch `v051-bridge` (from `v051-integration` @0357059). Merged: `v07-bridge` @5155a6c (one commit, cut from 80c7ea9, built as 0.500.0-pre.3 and tested against Backrooms 0.701.4-pre.1; its own report is [v07-bridge.md](v07-bridge.md)). Approved by the user. The version stays **0.510.0-pre.1**.

## 1. Conflicts and how they were resolved

| File | Conflict | Resolution |
|---|---|---|
| `ModernArsenal/modinfo.json`, `MODDB.md`, `docs/FAQ.md`, `docs/moddb-description.html` | version strings 0.510.0-pre.1 vs 0.500.0-pre.3 | kept 0.510.0-pre.1 (`version` and `networkVersion`) |
| `README.md` | version line; config table (`CorrodedMisfireChance` row next to the rewritten 0.510 `RustedGunLoot` row); networkVersion sentence | kept the 0.510 lines, added the `CorrodedMisfireChance` row, kept the 0.510 `RustedGunLoot` text. Also fixed the stale "Version 0.500.0-pre.2 changes the network protocol" line to 0.510.0-pre.1 |
| `CHANGELOG.md` | the `[0.500.0-pre.3]` section vs `[0.510.0-pre.1] - in progress` | the pre.3 header, version line and "Version 0.500.0-pre.3" bullet are gone; its entries (corroded rounds, pull-down, bridge, blast guard, noise throttle, boot test) are folded into the 0.510 Added / Changed lists, reworded for 0.510 |
| `docs/reports/README.md` | both branches appended rows | both kept, plus a row for this report |
| `ModernArsenal/src/Shared/AmmoTypes.cs` | both appended a type at index 14 (`bp` vs `old`) | `Order = { ..., "tip", "bp", "old" }`. 0.510 is the release line, so black powder keeps index 14 and the corroded type is appended at 15. Neither pre.3 nor 0.510 has shipped; a pre.3 test world with corroded rounds loaded in a magazine would read them as black powder (test worlds only) |
| `tests/.../GunPackV06gTests.cs` | the "appended at the end" assertion | now checks the last five: `38spl, bird, tip, bp, old`. `AmmoChainV051Tests` asserted `bp` was the last type; it now checks `bp, old` |
| `ModernArsenal/src/Restoration/RustedLootBehavior.cs` | 0.510 `LootCodes.WarnOnce` vs the bridge's `CorrodedRounds.LootCode` | both: the rolled code goes through `LootCode` first, and an unknown code is warned once under the code really looked up. The same swap was added to the bundle (companion) path and to `RuinChestLoot` (`RuinLoot.cs`); see section 2 |
| `config/rustedloot.json` (generated) | content | not hand-merged: took one side and regenerated from `tools/datagen/gen-rusted.js` |
| `tools/datagen/gen-rusted.js` | auto-merged (the bridge's `ammocorroded-` vessel group next to the 0.510 tables) | checked by hand, then extended (section 2) |

Auto-merged and checked: the 0.510 lang files took the bridge's 53 keys (with their eight machine drafts); `release.ps1` got the three bridge generator steps; `boot-test.ps1` got the self-test line check; `BlastRules` / `BlockDestruction` (no 0.510 changes since 80c7ea9); `FirearmServer` / `FirearmClient` noise and misfire hooks; `TestCatalog`; `ArsenalConfig` / `ConfigSchema` (`CorrodedMisfireChance`).

**Generated art.** The 0.510 art pass changed the standard cartridge shapes (per-caliber tray labels, `traylabel-<cal>`). The corroded shapes are copies of them, so `tools/modelgen/gen-v07-bridge.js` was re-run: the 12 `shapes/item/ammo/corroded/*.json` now use the per-caliber labels. `tools/texgen/gen-v07-bridge.js` was re-run too and gave byte-identical PNGs. Neither is in the default `release.ps1` run (they are `-Models` / `-Textures` steps).

Not touched: the `bp` black-powder velocity factors in `ballistics-data.js` and the crude-press batch sizes in `gen-handloading.js` (another branch, `v051-bp`, owns them). The merge did not come near those lines.

## 2. Reconciliation decisions

### Calibers and contract fields
- The calibers are unchanged in 0.510: still the 12 of the contract, .22 LR included. 0.510 added no caliber. Black powder is an ammo **type** (`ammo-<cal>-bp`), and the contract lists no types, so `calibers` is unchanged and the bp rounds get no corroded variant.
- `version` reads modinfo, so it now reports `0.510.0-pre.1` (seen in the boot logs).
- **Two fields were added. They are backward compatible: nothing was renamed or removed, `bridge` stays 1, and Backrooms 0.701.4-pre.1 ignores them.**
  - `ammoLootMult` (float) = `RuinAmmoLootMult`, the 0.510 multiplier on loose ammunition, cases and primers, applied on top of `lootMult`.
  - `ammoTypes` (bool) = `EnableAmmoTypes`. With it off, corroded rounds are inert, and MA's own loot gives plain rounds. Before this field, the pre.3 report told Backrooms to read MA's config file for this; now it is on the bridge.
- Documented in `docs/API_NOTES.md` (field table, a compatibility note and the stable-code list) and in the README section "For other mods". `BridgeModule.Describe` prints both fields, so the self-test line and `/arsenal bridgetest` show them.

### Corroded rounds in ruin loot
Decision, as the user preferred: **every loose round in MA's ruin loot is a corroded round** (`ammocorroded-<cal>`).
- **Vessels**: the "corroded ammo" group. The bridge had already switched it; 0.510 only reweighted it.
- **Chests**: every round entry of `config/ruinloot.json` (resource, gear, materials-mining, copperweapon, ruinedweapon, coppertool).
- **Bundles**: the rounds that come with a rusted gun ("matching rounds") or a rusted part ("some rounds").
- **Unchanged**: spent cases (`casing-*`, `hull-12ga`, `casing-22lr`), primers, guns and parts. The starting kit still gives standard .22 LR, because it is not loot.
- The weights, chances and amounts did not change, only the codes, so the expected rates are identical. `ruinloot-rates.js` counts `ammocorroded-<cal>` like `ammo-<cal>` (classifier updated). `--check` passes: a .22 find every 1.96 h, primers every 3.14 h, a gun every 15.6 h.
- `gen-rusted.js` now fails the generation if any loot round is a plain `ammo-*` code, or a corroded caliber that `gen-v07-bridge.js` does not make. A unit test checks the same on the generated JSON: every round code is corroded, its variant is in `ammocorroded.json`, and its plain fallback exists in `ammo.json`, including .22 LR and the rusted 39A's bundle.
- With `EnableAmmoTypes` off, `CorrodedRounds.LootCode` swaps a corroded round for the plain one in all three paths (vessel roll, bundle, chest entry). The chest `RandomStack.Code` is now the resolved item's code, not the raw table code.
- The handbook "Rusted guns" page and the corroded item and page texts now say that every round found in the ruins is corroded, and where they are found.

### Pull-down and the no-factory-ammo chain
The pull-down already gave components and no cartridge, but it was written before 0.510. It now follows the 0.510 chain:

| Caliber | In | Out | Returned (`returnedStack`) |
|---|---|---|---|
| 9mm, .357, .30-30, .30-06, 5.56, 7.62x51 | 1 round + knife | 1 lead bit | 1 worn case (`casing-<cal>-worn`, reloadable) |
| .45 ACP, .50 AE | 1 | 2 lead bits | 1 worn case |
| .50 BMG | 1 | 4 lead bits | 1 worn case |
| 12 gauge | 1 | 3 lead bits | 1 worn hull |
| 7.62x39 (steel, Berdan) | 1 | 1 lead bit | 1 `game:metalbit-iron` (no case) |
| **.22 LR (rimfire)** | **4** | 1 lead bit | **4 `casing-22lr`** (was: nothing) |

- **The .22 LR** now returns its spent rimfire cases. `casing-22lr` is 0.510's recovered .22 case: one tier, never reloadable (no recipe takes it; unit test), and it melts down to brass. So no reloadable case comes out of a rimfire round. `quantity: 4` on the returned stack works: in 1.22.7 `JsonItemStack.Quantity` is an alias of `StackSize`, and `CollectibleObject.OnConsumedByCrafting` hands over the returned stack once per craft (both checked in the decompiled API).
- **Powder and primer are not returned.** They are spoiled, which is why the round misfires 15 % of the time. A single round also holds far less than the smallest powder unit: the crude press rounds 5 pistol charges, about 0.2 units, up to a whole unit. A grid recipe has one output plus one returned stack per ingredient, so returning powder would need a bulk recipe or a crafting hook. The 0.510 ammo work rejected crafting hooks because of client prediction. If the user wants powder back anyway, the cleanest form is a separate bulk recipe (for example 20 corroded rounds give one powder unit and nothing else). This is a one-line change in `gen-v07-bridge.js`.
- The pull-down stays a grid recipe with a knife, not a Gunsmith Bench job. The reasons are in v07-bridge.md: handloading is all grid recipes with tools, and the bench is a gun GUI.
- A corroded .22 that is fired still drops a `casing-22lr`, because it inherits the standard round's `casing` attribute. A fired centerfire corroded round gives the normal once-fired case, as in pre.3.
- Tests: the per-caliber table above; .22 returns 4 `casing-22lr`; `casing-22lr` is in no other grid recipe; every pull-down has exactly two ingredients and outputs lead, with only a case, hull or iron scrap returned.

### Blast guard
The guard is still on the 0.510 code path: `BlastRules.IsBlastProof` (resistance of 1000 or more) is called in `BlockDestruction.CanDestroy` (mode `material`) and in `BlastReachesProtected` (mode `all`, which skips the whole blast). `src/Explosives` has no 0.510 changes since 80c7ea9. `Explosion.cs` makes the vanilla `CreateExplosion` a RockBlast only in `all` mode, and only after `BlastReachesProtected` returned false. In every other case it is a cosmetic EntityBlast of radius 1. In `material` mode the crater goes through `BlockDestruction.Apply` and so through `CanDestroy`. **Not covered: bullets break glass blocks** (`ShotResolver.BreakGlass`, pre-existing), so a protected Backrooms glass block can still be shot out. That is outside the explosion contract, so I left it alone; it is a one-line guard if wanted.

### Handbook and lang
New English text lives in the bridge's generated `docs/lang-keys-v07-bridge.json` and, for the rusted page, in `docs/lang-keys-v051-loot.json`; `gen-v07-bridge.js` and `gen-rusted.js` also refresh `en.json`. No new keys were added. **27 changed English values have stale translations** until the end-of-pre.1 translation pass:
- `handbook-corroded-text` and `handbook-rusted-text`;
- `handbook-extra-use-corroded-22lr`;
- `handbook-extra-source-corroded-<cal>` (12 keys);
- `itemdesc-ammocorroded-<cal>` (12 keys).

lang-coverage shows 776 errors, the same count as v051-integration. All of them are the known 0.510 untranslated keys; the merge added none.

## 3. Verification

| Check | Result |
|---|---|
| `tools/release.ps1` (full chain, default switches) | every generator PASS; validate-json, validate-refs (0 errors), validate-completeness (0 errors) PASS; stops at "validate: translations" as expected (776 errors = baseline) |
| Fixed point | second full run: `git write-tree` identical before and after (857a2b5) |
| check-guide-links, test-ballistics, loudness --check (run by hand after the translation stop) | 832 links, 0 broken; ballistics passed; loudness OK |
| `ruinloot-rates.js --check` | all bands ok (rates unchanged) |
| `dotnet test` (dotnet 10 at C:\Program Files\dotnet) | **677 passed**, 0 failed: 631 from v051-integration, the bridge's 43 `BridgeV07Tests` (updated) and 3 new tests. Two `RuinLootTests` assertions now expect the corroded codes |
| `build.ps1` | 0 warnings, 0 errors, `dist/modernarsenal_0.510.0-pre.1.zip` |
| `boot-test.ps1 -FailOnError` | errors=0, bridge-selftest-lines=2, no warnings. Log: `bridge self-test OK: bridge=1 version=0.510.0-pre.1 ... calibers=[9mm,45acp,22lr,12ga,357,3030,3006,556,762x39,762x51,50ae,50bmg] corrodedAmmo=True ammoLootMult=1 ammoTypes=True`, `noise self-test OK`, `Ruin chest loot: 50 entries added to 6 vanilla stack randomizers` |
| Boot with Backrooms 0.701.4-pre.1 (`-ExtraMods`, a copy of the user's zip in the scratchpad), standard world | errors=0, both self-tests OK, Backrooms' `ArsenalBridge` system starts. Backrooms only queries in a `backrooms` world type, so this world logs no query |
| Boot with Backrooms, **Backrooms world type** (scratch serverconfig with playstyle `backrooms`) | errors=0. Backrooms logs `[backrooms] Modern Arsenal 0.510.0-pre.1 (bridge 1): rusted guns, parts, brass and corroded rounds from Level 4 down; shots and blasts are heard`: the startup query was answered. Only warning: Backrooms' own `Vegetation: no block game:mushroom-bolete-normal`, which is not related to MA |

All boots used scratch data directories and free ports. `%APPDATA%\VintagestoryData\Mods` was only read (the Backrooms zip was copied out), and the Backrooms dev server was not touched.

## 4. For the Backrooms side
- **Contract**: still `bridge` = 1 and nothing removed. Two new fields: `ammoLootMult` (float, default 1 if absent) and `ammoTypes` (bool, default true if absent; false = give `ammo-<cal>` instead of `ammocorroded-<cal>`). `version` is now `0.510.0-pre.1`. The noise event is unchanged.
- **New item codes**:
  - `modernarsenal:casing-22lr` now exists: the spent .22 case, not reloadable, melts to brass, stacks to 128. Backrooms' brass loot can include it; the decompiled 0.701.4 build skips 22lr for brass.
  - Also stable now: `ammo-<cal>-bp` (black powder rounds), `primer`, `primer-largepistol`, `primer-smallrifle`, `primer-largerifle`, `primer-shotshell`, `primer-50bmg`, `blackpowder`, `casedie-<cal>`, `crudepress`.
- **Economy**: 0.510 has no grid recipe for any finished cartridge, so loose rounds are only found, traded or handloaded. Backrooms' ammo loot and trades are worth more than before. MA's ruins now give only corroded rounds, and a corroded round pulls down to lead and a case.
- Blast guard: unchanged. Bullets breaking glass are not covered (see above).

## Files
- New: this report.
- Code: `src/Bridge/BridgeRules.cs`, `src/Bridge/BridgeModule.cs`, `src/Restoration/RustedLootBehavior.cs`, `src/Restoration/RuinLoot.cs`, `src/Shared/AmmoTypes.cs`.
- Generators: `tools/datagen/gen-rusted.js`, `tools/datagen/gen-v07-bridge.js`, `tools/datagen/ruinloot-rates.js`.
- Generated: `config/rustedloot.json`, `config/ruinloot.json`, `recipes/grid/pulldown/22lr.json`, `itemtypes/ammocorroded.json`, `shapes/item/ammo/corroded/*.json`, `lang/en.json`, `docs/lang-keys-v07-bridge.json`, `docs/lang-keys-v051-loot.json`.
- Tests: `BridgeV07Tests.cs`, `RuinLootTests.cs`, `GunPackV06gTests.cs`, `AmmoChainV051Tests.cs`.
- Docs: `CHANGELOG.md`, `README.md`, `docs/API_NOTES.md`, `docs/reports/README.md`, `docs/reports/v07-bridge.md` (merge note).
