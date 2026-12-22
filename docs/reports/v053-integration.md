# v053 integration (0.520.0-pre.4)

Branch `v053-integration`, cut from 0f5e75c (v051-integration, pre.4 in progress). Nine branches merged with `--no-ff`, in this order:

| # | Branch | Merge commit | Follow-up |
|---|---|---|---|
| 1 | v053-balance | 396ea4a7 | |
| 2 | v053-worldopts | 2fb5bb24 | |
| 3 | v053-meteoric | c39171c6 | 2d20eed2 (meteoric test: the S&W is iron tier now) |
| 4 | v053-simpleammo | bc83fc4f | |
| 5 | v053-ppsh | fcfcde58 | 3651226e (regeneration, pre.5 -> pre.4) |
| 6 | v053-mp40 (a3a7751) | 6f9f8d14 | d52b30c0 (regeneration, damage audit) |
| 7 | v053-54r (57caa30) | 325fa89b | e44efc0d (regeneration, Mosin starter) |
| 8 | v053-mauser (a83ac64) | 8c079772 | e43fe272 (regeneration, Kar98k starter, counts) |
| 9 | v053-autoshotfix (4f2469b4) | 35164481 | (clean merge) |

Nothing was pushed or installed to Mods. The game client and server were never launched.

## How conflicts were resolved

- **Generated files** (en.json, lang-keys-*.json, loads.json, ammo/casing/casedie/corroded itemtypes, patches, viewmodel.json, tppose.json, v06g-parts.json, summary.json, transforms-misc.json, rustedloot.json): one side was taken, then regenerated with `tools/release.ps1 -Models -Textures -SkipTests -SkipBoot` until nothing changed (2 to 3 passes per merge).
- **Lists of guns and calibers** (datagen, modelgen, shapepreview, tests, C#): each list is the union, with new entries appended in merge order. **Caliber contract order** (CorrodedRounds.Calibers, gen-v07-bridge CALIBERS, the modelgen bridge list, API_NOTES): ..., 50bmg, 303, **762x25, 762x54r, 792x57**. BridgeV07Tests asserts 16 calibers ([13] 762x25, [14] 762x54r, [15] 792x57) and **GunCount 30**.
- **ConfigVersion 3**: one migration step with both changes: BossDamageMult 0.5 -> 0.17 (0.35 -> 0.12), and an old-default StartingKitItems -> null (the world setting applies).
- **ConfigSyncPacket**: ProtoMember 3 = FpArmsDefault (worldopts), 4 = SimpleAmmo (simpleammo).
- **Simple Ammo**: the conversion happens at the end of StartKitSystem.ResolveKit, after the era step. The handbook page was renamed to 33 (world settings is 32). The world setting is in category `modernarsenal`.
- **Steel plates**: there is one mechanism, balance's free cell `T: 'PLATEn'` in gen.js / gen-v06g.js. The PPSh uses PLATE2 and the MP40 PLATE1; the branches' own PLATE keys were dropped. Each recipe pattern is unique (ppsh `BrS,TMS`, mp40 `BrS,MGT`, mosin `LRS,SMP`, svd `LRS,NMG`, kar98k `LRS,SMG`).
- **Bayonets**: five in total (6Kh2, M9, Mosin spike, S84/98, Pattern 1907).
  - BAYONET_OF holds all five.
  - slotsFor no longer adds 'bayonet' twice, because the Mosin row already lists it.
  - The handbook text was rewritten for five rifles, including the Mosin's reach and cooldown.
  - Recipe patterns are distinct (`S,S,P`, `S,S,G`, `S,S,I`, `S_,S_,PI`, `S_,S_,SP`).
- **gen-v06g-guide** (hunting page): both caliber paragraphs (7.62x54R and 7.92x57) are kept. The Kar98k sentence follows the SMLE, and the reloadable-case list names both new calibers.
- **v06g-mech-clips.js**: 54r had already closed the GUNS literal and appended `GUNS.mosin = {...}`. The Kar98k entry was turned into `GUNS.kar98k = {...}` in the same style.
- **modelgen/gen-v06g.js**: the PPSh, MP40, Mosin, SVD and Kar98k blocks are all kept. The stock_butt line uses `o.bx || xs`. SKINNED covers all five guns (the Kar98k is added in its own block).
- **AutoShotRunner.cs**: the MP40 hotbar-slot-0 line, the 54r and Mauser additions and the autoshotfix `IsRoleOf` / StartClip fix are all kept.
- **Sound docs**: `process.js --docs` cannot run here because the source downloads are missing. CREDITS-SOUNDS.md, docs/SOUNDS.md and sounds-sourced.md were merged by hand, and the counts were recounted from CREDITS-SOUNDS.md: 183 sourced files, P1 88, P13 32 (the README credits table was fixed to match).
- **Line-union clean-up**: a scan for duplicate keys or list items found three duplicates left by the line-union helper (merge-transforms `drum50`, hand-clip `smle`, validate-json `reload-barrett`). All three are fixed.

## Content decisions applied

- **Damage**: MP40 5.1, PPSh 5.9, Mosin 16.3, SVD 10.4, Kar98k 16.5. The PPSh balance note quotes the MP5 at 5.0 (factor 1.43).
- **DESIGN damage-audit table**: refreshed with `damage-audit.js --md` (27 rows, including mp40, ppsh, mosin, svd and kar98k).
- **Starter weapons**: Marlin 39A, M1911A1, S&W Model 27, Marlin 336, Lee-Enfield SMLE, Mosin-Nagant M91/30 (5 + 22 7.62x54R), Mauser Kar98k (5 + 22 7.92x57), Winchester 21, Remington 870, none. Each new gun has its value, name and en key. StarterWeaponTests covers them, and its "gun without an item" example now uses a placeholder id because the Mosin exists.
- **Gun era**: 9mm enters at 1945 (MP40 1940). The Mosin and its bayonet are 1930, the Kar98k 1935, the S84/98 1934 and the Pattern 1907 1907. The README era text names them.
- **Counts for the merged total**, recomputed rather than copied from any one branch:
  - 30 guns in 18 calibers
  - 74 loads: 58 real and 16 black powder, in 16 calibers
  - 14 attachments, five of them bayonets
  - updated in the README, MODDB.md, modinfo.json, docs/moddb-description.html (PPSh, MP40, Mosin and SVD rows added, the S&W shown as iron tier, iron/steel gun counts 5/25) and API_NOTES
- **Kept as the branches decided**: the SVD flash hider stays fixed (no muzzle slot), and the Mosin bayonet stays on the right side.

## Checks

Final run on HEAD d93defce (with a71332f9 hunting-page fix and the d93defce translations), testing resumed after the pause. The crash-investigation agent's uncommitted ModernArsenal/worldconfig.json edit and tests/ModernArsenal.Tests/WorldConfigTests.cs were in the worktree and are included in these runs; they are not committed here.

- **Full release chain** (`tools/release.ps1 -Models -Textures`, tests and boot included): **PASSED**, 59 of 59 steps in 279 s. It left no diff in tracked files, so the generators are at a fixed point; there was nothing regenerated to commit.
  - lang-coverage passes: every language has 1737 of 1737 keys.
  - check-guide-links: 1156 links checked, 0 broken.
  - test-ballistics passed.
  - loudness --check OK.
  - validate-completeness: 0 errors.
- **dotnet test**: 1122 passed, 0 failed.
- **Release build**: dist/modernarsenal_0.520.0-pre.4.zip (11,428 KB). Not installed to Mods.
- **Boot tests** (headless server, `boot-test.ps1 -FailOnError`), all errors=0:
  - defaults (in the chain): Marlin 39A kit.
  - `-WorldSimpleAmmo true`: Simple Ammo on, 376 grid and 39 smithing recipes of the other mode removed.
  - `-WorldEra 1918 -WorldConfig "maStarterWeapon: 'smle'"`: 27 of 30 guns past the cap; craftable guns bar, lewis, smle; kit SMLE loaded 10 + 24 .303.
  - `-WorldSimpleAmmo true -WorldEra 1945`: 16 of 30 guns past the cap; 14 craftable guns, among them the kar98k, mosin, mp40 and ppsh; class rounds only.
  - `-ModConfigFile` with the old ConfigVersion 2 config: both settings migrate.
    - the log warns that BossDamageMult 0.5 is now 0.17
    - the old default StartingKitItems is cleared, so the kit comes from the world setting (Marlin 39A)
- No game client was launched. Client checks wait for the rig port (v053-rigalign).

## Open items

- **Translations**: drafted by machine in d93defce (1737/1737 keys per language). a list of the keys that were new or changed at integration time was kept for review (since removed: `lang-coverage` reports 0 missing):
  - mod lang: 223 new en keys missing in all languages, and 19 en texts changed since 0f5e75c
  - world-settings lang: 19 new keys, 3 changed
- **Sounds** of the new guns were not listened to in game.
- **PPSh code comments** still say "0.530" in places (comments only).
- **Backrooms** should read `ammoCalibers` (Simple Ammo worlds).
- **`networkVersion` bump**: decide whether to raise it, because ConfigSyncPacket gained ProtoMembers 3 and 4.
