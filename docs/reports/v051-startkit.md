# v0.510 starting kit (branch v051-startkit)

## What changed
- Version 0.510.0-pre.1 (modinfo `version` and `networkVersion`, CHANGELOG top section "Game balance and early gameplay", version line of README, MODDB, FAQ and the ModDB HTML; README's "networkVersion" sentence updated). Handbook "New in" notes untouched on purpose.
- **Starting kit**: first survival join of a world gives every player one kit. Default: Marlin 39A (.22 LR) at 50 % durability with 19 rounds of standard .22 LR in the tube, plus 100 loose `ammo-22lr` (119 rounds). (Was an M1911A1 with 7 + 57 .45 ACP in the first commit; the user switched it to the .22 on 2026-11-27.)
- Config `StartingKit` (bool, true) and `StartingKitItems` (list of { Code, Quantity, Loaded, Durability }). Unknown codes: one warning per code, skipped. Guns in `DisabledGuns`: skipped. `ConfigVersion` NOT bumped (precedent: new fields default in; nothing to migrate). `ConfigSchema` row (section "startkit") so `/arsenal config` lists it; `/arsenal config StartingKitItems ...` answers "complex setting, edit the file".
- Persistence: UID set in `SaveGame.StoreData("modernarsenal:startkit", bytes)` (UTF-8 JSON array, no BOM; own bytes rather than the generic protobuf overload). Unreadable data fails closed: no automatic kits, error logged.
- Timing: `PlayerNowPlaying`, then a 3 s `RegisterCallback`; the callback re-checks config, marker, `ConnectionState == Playing`, alive, survival. Marker is set only when the kit is actually given.
- Placement: `TestKit.Give(..., allHotbarFirst: true)` (new optional parameter; other callers unchanged): hotbar, then backpack, then any slot, then dropped at the feet.
- Admin: `/arsenal startkit give <player>` (ignores marker and game mode, marks) and `/arsenal startkit reset <player>` (clears marker), `controlserver`. Lang keys in `docs/lang-keys-v051-startkit.json` (English only, merged into en.json).

## Files
New: `src/Config/StartKit.cs` (entry class, pure logic), `src/Onboarding/StartKitSystem.cs`, `tests/ModernArsenal.Tests/StartKitTests.cs`, `docs/lang-keys-v051-startkit.json`, this report.
Edited: `ArsenalConfig.cs`, `ConfigSchema.cs`, `AdminCommands.cs`, `Debug/TestKit.cs`, `en.json` (generated), modinfo, CHANGELOG, README, FAQ, DESIGN section 9 note, MODDB, moddb-description.html.

## Details worth knowing
- Gun load is stored as a finished factory-ammo reload: `ma:ammo` = 7, loaded type FMJ (attribute removed), wear runs (tier 0) so `ma:ltiers` is absent, exactly as `LoadedRounds.Write` does for all-factory rounds.
- Durability: `SetDurability(stack, round(max * 0.5))` (min 1), same call the bench restore uses. The `ma:worn` flag is not set.
- Jam chance per shot at 50 %: `0.002 / reliability + 0.06 * (0.5)^2` = 0.002 + 0.015 = **1.7 %** (Marlin 39A reliability 1.0, same as the M1911A1), only with `EnableJamming`/`EnableDurability` on.
- Newtonsoft would append a file's list to the non-empty default list; the field has `ObjectCreationHandling.Replace` (tested).

## Verification
- `dotnet test`: 608 passed (13 new test methods, 30-odd cases, in StartKitTests), 0 failed. Release build OK, 0 warnings. `merge-lang --check` and `check-guide-links` pass; boot test `errors=0`, StartKitSystem listed among the loaded systems.
- `release.ps1 -Check` stops at `validate: translations` because the 10 new keys are English only in the 7 other languages (expected, drafts come later); the steps after it were run by hand (tests, build, boot test).
- The boot test never has a player join, so `PlayerNowPlaying`, the callback, placement and SaveGame persistence are verified by reasoning only.

## Needs an in-game test
1. New survival world: kit appears (about 3 s after the world appears), gun in a hotbar slot with 7/7, ammo in another slot, tooltip durability about 50 %; relog and die: no second kit.
2. Does the vanilla character-selection dialog still open and does its class gear land in slots left free? (If the player is still in the dialog at 3 s the kit already arrives.)
3. Creative join: nothing; later survival join: kit.
4. Save, restart server: marker survives (`/arsenal startkit give` then reset round trip).
5. Dedicated-server join with existing players: each existing player gets the kit once on the first join after the update (no way to tell them from new players).
6. Bad code and DisabledGuns entries in the config: one warning, no throw.
