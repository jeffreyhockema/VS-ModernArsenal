# v07-bridge: corroded rounds, the Backrooms event bridge, the blast guard

> Merged into 0.510.0-pre.1 (never released as pre.3). What changed in the merge (loot, the .22 pull-down, two new bridge fields) is in [v051-bridge-merge.md](v051-bridge-merge.md); this report describes the branch as built.

Branch `v07-bridge` (from main 80c7ea9), version 0.500.0-pre.3. Contract: agreed between the two sessions on 2026-11-23; the public text is in `docs/API_NOTES.md` ("Modern Arsenal bridge for other mods") and the README ("For other mods").

## What was built
- **Bridge listener** (`src/Bridge/BridgeModule.cs`, `BridgeRules.cs`): `modernarsenal:bridge` fills the sender's tree (`bridge`, `version`, `rustedLoot`, `lootMult`, `disabledGuns`, `guns`, `calibers`, `corrodedAmmo`). Arrays are cached; the disabled list is re-normalised only when the raw config list changes. At `GameReady` the module pushes the query itself and logs `bridge self-test OK`.
- **Noise pushes** (`BridgeNoise.cs`): `modernarsenal:noise` once per shot sweep (same 500 ms throttle, now always executed), per launch, and per frag, flash, rocket and 40 mm HE explosion (a dud pushes nothing). One function does radius plus push for shots (`PushShot`, uses `NoiseAggro.RadiusOf`, so attachments, the subsonic cap, `NoiseRadiusMult` and `GunOverrides` count, `EnclosedNoiseMult` does not) and one for explosions (`PushExplosion`, 64 / 48 / 72 / 90 times `NoiseRadiusMult`). The `/arsenal noisetest` command calls the same two functions.
- **Corroded rounds**: items `ammocorroded-<cal>` (12), ammo type `old` / tag OLD; shapes and textures from the model and texture generators (same geometry as the standard cartridge, corroded brass, copper, lead, hull); lang (names, descriptions, handbook extra sections, page 29 "Corroded rounds"); test menu (Ammo tab, GiveItem allowed); loot (`gen-rusted.js` "corroded ammo" group now gives them, `CorrodedRounds.LootCode` swaps in plain rounds when `EnableAmmoTypes` is off because the type is inert then).
- **Misfire**: `CorrodedMisfireChance` (0.15, schema row, synced). Server `FirearmServer.MisfireNow` after the round is consumed: sequence and shot index counted, gun jammed, `GunEvent.Jammed`, no shot, no casing. Roll = `BallisticRng.Next(seed, 0, -11, 11)` with the shot seed from `ShotSeq.PeekSeed` (server salt and shot index, v06r-security), so `FirearmClient.PredictMisfire` rolls the same value and shows only the jam cue.
- **Damage**: 0.9 through `attributes.ammo.damageMult`; the load for flight is the standard one (`Ballistics.AmmoCode`). Tooltip line `tooltip-ammo-corroded` shows chance and damage (the generic damage line only shows in hitscan mode).
- **Pull-down** as a grid recipe with a knife (`recipes/grid/pulldown/<cal>.json`): the lead is the output, the worn case is the round's `returnedStack`. Lead bits = max(1, round(bullet grains / 150)). Exceptions: .22 LR, four rounds for one lead bit and no case; 7.62x39, lead plus `metalbit-iron` scrap and no case; 12 gauge, a worn hull and 3 lead bits. Grid rather than bench because every small material job of the mod (handloading) is a grid recipe with a tool, and the bench is a gun GUI.
- **Blast guard**: `BlastRules.IsBlastProof` (>= 1000) used in `BlockDestruction.CanDestroy` (material) and `BlastReachesProtected` (all: whole blast skipped like a reinforced block).
- Version 0.500.0-pre.3 (modinfo `version`, `networkVersion`), CHANGELOG, README, FAQ / MODDB / ModDB page version strings, DEVELOPMENT, API_NOTES.
- **Dev commands** (`controlserver`, console-safe): `/arsenal bridgetest [noise]`, `/arsenal noisetest <x> <y> <z> [gun id|gun|frag|flash|rocket|40mm] [suppressed]` (entityId 0 from the console, the caller's from a player; prints the pushed fields).
- Hooks are marked `// v07-bridge`: `ModernArsenalSystem` (module), `AmmoTypes` / `AmmoUtil` / `Ballistics` (type `old`), `FirearmServer` (+ `.Launchers`, noise and misfire), `FirearmClient` (prediction), `GrenadeProps`, `MAEntityGrenade40`, `MAEntityRocket` (explosion pushes), `BlockDestruction` / `BlastRules`, `RustedLootBehavior`, `MAItemAmmo`, `TestCatalog`, `ArsenalCommands`, `ArsenalConfig` / `ConfigSchema`.
- Generators and pipeline: `tools/texgen/gen-v07-bridge.js`, `tools/modelgen/gen-v07-bridge.js`, `tools/datagen/gen-v07-bridge.js` (hooked into `tools/release.ps1`; the datagen one also refreshes its keys in `en.json` so one full run settles). `tools/merge/boot-test.ps1` now fails when the two self-test log lines are missing.

## Translations
53 keys (names, descriptions, handbook sections, page, command descriptions, tooltip) in all eight language files as machine drafts (es-419 shares the es-es text). `lang-coverage` is clean.

## Tests and checks
- `tests/ModernArsenal.Tests/BridgeV07Tests.cs` (xUnit, 43 cases): tree filling, gun-id normalisation, disabled-list cache, calibers, misfire determinism and rate, pull-down per caliber including the three exceptions (reads the generated recipe JSON), loot switch, blast guard, noise radius per kind, payload fields, shared shot radius, `noisetest` rejecting an unknown kind. One older test (`TheRimfireLeavesNoCasing`) was widened because `old` is now the last ammo type.
- Boot test: `bridge self-test OK` and `noise self-test OK` appear in the server log (the second pushes a suppressed M4A1 shot and a frag through `BridgeTestCommand.Fire`, the code behind `/arsenal noisetest`), 0 errors.
- `tools/release.ps1 -Check`: PASS (all steps). `tools/reliability/sweep.ps1 -What handbook`: 211 pages checked (22 guide, 183 item, 6 block), 0 failed.

## Deviations from the contract, risks
- `guns` is the constant 23 (fixed content), not counted at run time.
- `calibers` / `corrodedAmmo` are computed once from the registered items after the world is up; the query before the world has items returns an empty array and false.
- Corroded rounds are inert with `EnableAmmoTypes` false (they are an ammo type); the contract's `corrodedAmmo` stays true in that case, so Backrooms should also read the MA config if it cares. MA's own loot substitutes plain rounds then.
- The pull-down returns a worn case through `returnedStack`; if VS 1.22 ignored that field for a mod's grid recipe the player would get only the lead. It is the vanilla mechanism (hides) and the recipes load without errors, but the returned stack was not clicked through in a real game. Same for the in-game feel of the misfire prediction (no AutoShot run of it).
- Item models keep the standard cartridge geometry (only the textures are corroded); the GUI icon is rendered from the shape.
- The noise sweep throttle (`LastNoiseMs`) now advances on every shot even when both noise options are off; creature behaviour is unchanged.
- `/arsenal noisetest` does not model the M203 (an under-barrel); `m79` gives `launch`.

## In-game checklist
1. `/arsenal bridgetest` from console and as a player: the tree line shows bridge=1, calibers 12, corrodedAmmo=True.
2. `/arsenal bridgetest noise`, fire a gun, throw a frag and a flash, fire a rocket and an M79: one event per shot sweep and per blast with the right kind, item and radius; a dud 40 mm and a bayonet thrust push nothing.
3. F8 > Ammo: corroded rounds; load them, press N: OLD shows. Fire: about 15 percent jam without a shot, R clears.
4. Craft: round plus knife for each caliber (lead bits, worn case; .22 LR needs four; 7.62x39 gives scrap; 12 gauge a hull).
5. Break loot vessels (`/arsenal loottest`): corroded ammo appears; with `EnableAmmoTypes` false plain rounds instead.
6. A block with a Harmony-patched `GetBlastResistance` of 1,000,000 survives a rocket in `material` and `all` modes.
