# v053-balance: balance changes (0.520.0-pre.4, branch v053-balance, cut from 0f5e75c)

Source: the balance audit (section 7), with the user's decisions of 2026-12-15. Not touched: meteoric iron, starter kits and world options, the M40A3, tier moves, steel plates.

## What changed

| # | Change | Where |
|---|---|---|
| 1 | Rocket craft gives 2 rockets (was 1); recipe unchanged | `recipes/grid/ammo-rocket.json` (hand-written, not generated), DESIGN.md:368, handbook text in `gen-guide.js` |
| 2 | Trader gun prices +15 %: M1911 30 to 35 (var 7), M9 34 to 39 (var 9), Marlin 39A 22 to 25 (var 6), Win 21 38 to 44 (var 9). These are the only four guns sold. Ammo prices unchanged | `patches/traders.json` (M1911 and M9 are hand-kept rows), `tools/datagen/gen-v06g.js` (Marlin 39A and Win 21 rows) |
| 3 | Lewis pan change 4.2 to 5.5 s. Its balance text says so; the handbook description does not mention a number ("the pan takes time to change"), so no handbook change | `tools/datagen/v052-guns.json` |
| 4 | Crude press: the iron-press powder floor now applies to every batch, not only pistols | `tools/datagen/gen-handloading.js` (`crudePowder`) |
| 5 | `BossDamageMult` default 0.5 to 0.17, clamp fallback 0.17, hardcore preset 0.35 to 0.12, casual stays 1 | `ArsenalConfig.cs:52,275`, `ConfigPresets.cs`, `gen-v06-smallwins.js` (page 27), `gen-guide.js` (server settings page), FAQ, DESIGN.md:450, README, moddb-description.html. ConfigSchema only holds the 0 to 10 range, no default, so no change there |
| 6 | CHANGELOG: Changed and Fixed entries under the in-progress `[0.520.0-pre.4]` heading (first written under a pre.5 heading, see Addendum 3) | `CHANGELOG.md` |

### Crude press detail
62 crude recipe files changed (all `-crude` twins of 5.56, 7.62x39, .30-06, .303, 7.62x51 and some 12 gauge loads, every wear tier). Examples: 5.56 crude 5 rounds 1 to 2 powder, 7.62x39 1 to 2, .30-06 2 to 3, 7.62x51 2 to 3 (these match the audit's P8 figures). DESIGN.md:378 ("never below the iron press's per-round powder") is true for every caliber again.

Two side effects, to be aware of:
- The generator's own sanity check ("powder per round within 30 % of the real charge") failed, since 5 rounds with 2 whole units is up to 2.2x the real charge. I raised the crude upper bound from 1.5x to 2.2x in `gen-handloading.js` (the lower bound is unchanged). This is a consequence of the whole-unit powder, not a new design choice. A cleaner alternative would be a bigger crude batch, which was not asked for.
- The 12 gauge crude batches also moved (the old code floored only pistol calibers; the 12 gauge was neither). The iron press makes 9 shells from 2 powder, so the floor for 5 shells is 2 powder (was 1). If you do not want shotshells touched, say so and I restrict the floor to the rifle calibers.

## Boss time to kill (BossDamageMult 0.17)

Computed with `table()` from `gen-v06-smallwins.js` (the generator of the handbook page 27, same ballistic solver as the audit), standard load, every bullet hits. Format: hits / seconds, `n` hits, `(n-1) x interval` plus a reload per magazine. Reloads: Lewis 5.5 s, M249 6.0, AK-47 2.6, M40A3 2.6 (5 mag), Barrett 4.2. Body / head, at 10 m (50 m in brackets for the body shot). Effective HP: Eidolon 500, Erel 200, double-headed drifter 54, deepsplit shiver 60.

| Gun | Erel body 10 m (50 m) | Erel head 10 m | Eidolon body 10 m | Eidolon head 10 m | Double-headed drifter body / head | Deepsplit shiver body / head |
|---|---|---|---|---|---|---|
| Lewis | 126 / 24.6 s (131 / 25.2 s) | 90 / 15.2 s | 313 / 67 s | 224 / 46 s | 34 / 3.6 s, 25 / 2.6 s | 38 / 4.0 s, 27 / 2.8 s |
| M249 | 199 / 23.0 s (209 / 29.8 s) | 142 / 18.1 s | 497 / 66.5 s | 355 / 48 s | 54 / 4.5 s, 39 / 3.3 s | 60 / 5.1 s, 43 / 3.6 s |
| AK-47 | 141 / 24.4 s (151 / 28.0 s) | 88 / 13.9 s | 352 / 64 s | 220 / 40 s | 39 / 6.4 s, 24 / 2.3 s | 43 / 6.8 s, 27 / 2.6 s |
| M40A3 | 43 / 83.8 s (45 / 86.8 s) | 17 / 31.8 s | 107 / 214 s | 43 / 84 s | 12 / 21.7 s, 5 / 6.0 s | 13 / 23.2 s, 6 / 10.1 s |
| Barrett | 27 / 47 s (27 / 47 s) | 14 / 21.4 s | 66 / 120 s | 33 / 57 s | 8 / 11.2 s, 4 / 3.0 s | 8 / 11.2 s, 5 / 4.0 s |

Reading:
- The audit's problem (Erel dead in 5 to 10 s) is gone. The fastest guns now need 23 to 25 s on body hits at 10 m and 14 to 18 s on head hits (AK-47 13.9 s, Lewis 15.2 s, M249 18.1 s). The target of 15 to 20 s for the fastest gun holds for head hits and mixed fire; for pure body hits the Lewis is at 24.6 s and 25 s at 50 m. If you want body-only fire at 20 s, the default would have to be about 0.2, but the Lewis then lands just after a reload boundary (about 23 s), so 0.17 is not a bad choice. No change made.
- The Lewis's longer pan change (5.5 s) adds about 2.6 s to its Erel time (two changes), which puts it level with the M249.
- The Eidolon (500 HP) now takes about a minute of continuous fire with an automatic rifle or LMG: roughly 313 to 497 body hits. The Barrett needs 66 hits (2 minutes) and the M40A3 107.
- The storm bosses are 3.6 to 7 s for the automatics (body), a fair fight for a rare-storm event; the bolt guns take 22 s to kill one by body shots, 6 s by head.

## Does the config loader write old defaults into existing files? Yes.

`ArsenalConfig.cs` (`Load`, around lines 325-345) loads the file with `sapi.LoadModConfig`, sanitises it, then **always re-saves it** (`SaveCurrent`), unless the file failed to parse. DESIGN.md:407 says the same. A file written by any version since the option was added (0.500 pre.2) therefore contains `"BossDamageMult": 0.5` as an explicit value, whether or not the admin ever touched it, and a missing key gets the new class default. So:
- new servers and servers that deleted the line get 0.17;
- every existing server keeps 0.5 and will not see the change, and the config cannot tell an untouched 0.5 from a chosen 0.5. The hardcore preset's old 0.35 is likewise stored if applied.

Migration (implemented afterwards, `ConfigVersion` 3 in `ArsenalConfig.Sanitize`, tests in `ConfigV06rTests`; the existing `ConfigVersion` field already carried earlier migrations, so no new field was needed). Original proposal: add a `ConfigVersion` (or `BossDamageMultDefaultSeen`) integer to the file, absent in old files. On load, if the version is below the current one and `BossDamageMult` equals exactly the old default 0.5, set it to 0.17, log one line ("BossDamageMult 0.5 was the old default, now 0.17; set it back if you want it"), bump the version and save. A value other than 0.5 is left alone. The same pattern can carry later default changes. Caveat: an admin who deliberately chose 0.5 is moved too, which is why it should log. Doing it without a version field (compare to 0.5 each start) would make it impossible to ever choose 0.5 again, so the field is needed. The FAQ and CHANGELOG already tell admins to set 0.17 by hand.

## Checks
- Generators: `tools/release.ps1 -SkipTests -SkipBoot` (full generator chain and validators), all PASS. (First attempt failed in `gen.js` on the crude invariant, see above; it left the tree half-generated until fixed and re-run.)
- Generated output diff: 78 files (62 crude recipes, Lewis item, lang, traders). No hand edit to generated item JSON.
- `release.ps1 -Check` (validators, dotnet test, Release build, boot test): PASS. 976 tests passed, 0 failed; build 0 warnings 0 errors; boot test errors=0. One unit test (`HandloadingTests.PowderFollowsTheRealChargeInGrains`) needed its crude upper bound raised from 1.5x to 2.2x to match the generator.

## Addendum 1: ConfigVersion 3 migration
`ArsenalConfig.Sanitize` now has a `ConfigVersion < 3` step: a saved `BossDamageMult` of exactly 0.5 becomes 0.17 and exactly 0.35 becomes 0.12 (one log line); other values are kept; files at version 3 are never touched (a deliberate 0.5 stays). Tests in `ConfigV06rTests`: old file with 0.5, old file with a custom value, new file, new file with a deliberate 0.5 (plus the 0.35 cases). `BlastRulesTests` now expects ConfigVersion 3. FAQ and CHANGELOG say the value updates automatically. The 12 gauge crude floor is unchanged.

## Addendum 2: steel plates (`game:metalplate-steel`, 2 steel ingots each)
Rule: +1 plate for full-auto guns at 38 to 43 sustained DPS at 10 m, +2 plates at 43+ DPS or a hit of 40+ that kills most mobs in one shot. Done in `gen.js` (m4a1, ak47, scarh, barrett, m249) and `gen-v06g.js` (bar, lewis) in the free grid cell `T`; the 2-plate guns use one cell with quantity 2 (the Barrett has only one free cell). The duplicate-layout check passes. Rusted restoration is unaffected: it needs a mechanism and a barrel part, never the full recipe. No damage or tier changed.

| Gun | Plates | Steel ingots before | Total now |
|---|---|---|---|
| M4A1 | +1 | 4 | 6 |
| SCAR-H | +1 | 4 | 6 |
| M249 | +1 | 5 | 7 |
| BAR | +1 | 6 | 8 |
| Lewis | +1 | 6 | 8 |
| AK-47 | +2 | 4 | 8 |
| Barrett | +2 | 6 | 10 |

Final run: full `release.ps1` chain PASS, 981 tests passed, boot errors=0.

## Addendum 3: S&W 27 iron, M40A3 17, MP5 5, damage audit
- S&W .357 Magnum is iron tier: recipe parts accept iron or steel (gen-v06g.js GUNREC), the rusted restoration follows from the recipe (gen-rusted.js reads it), the handbook crafting text and gun description say iron tier. Era rules are by year, not tier, so they are unchanged.
- M40A3 damage 28 to 17 and MP5 4.5 to 5 in gen.js. The shots-to-kill page regenerates (hits per target follow). The unit test pinning the M40A3 damage at 50 m moved from 26.46 to 16.07.
- CHANGELOG: all lines now sit under the in-progress 0.520.0-pre.4 heading (no pre.5 heading); code comments say pre.4 too.
- The damage audit table is in DESIGN.md (after the tier rule) and is produced by `tools/datagen/damage-audit.js --md`:

| Gun | Category | Caliber | Muzzle energy (J) | Damage | Energy-law base | Role factor |
|---|---|---|---|---|---|---|
| m249 | lmg | 556 | 1655 | 6 | 6.8 | 0.88 |
| lewis | lmg | 303 | 3182 | 9.5 | 10.1 | 0.94 |
| bar | lmg | 3006 | 3390 | 10 | 10.5 | 0.95 |
| m4a1 | rifle | 556 | 1550 | 6.5 | 6.6 | 0.99 |
| scarh | battle | 762x51 | 2906 | 9.5 | 9.6 | 0.99 |
| garand | battle | 3006 | 3390 | 10.5 | 10.5 | 1.00 |
| marlin336 | hunting | 3030 | 2381 | 9 | 8.5 | 1.06 |
| ak47 | rifle | 762x39 | 2009 | 8.5 | 7.7 | 1.11 |
| mp5 | smg | 9mm | 543 | 5 | 3.5 | 1.43 |
| m9 | pistol | 9mm | 503 | 5 | 3.3 | 1.50 |
| smle | battle | 303 | 3118 | 15 | 10.0 | 1.50 |
| ump45 | smg | 45acp | 578 | 5.8 | 3.6 | 1.60 |
| thompson | smg | 45acp | 607 | 6 | 3.7 | 1.60 |
| m40a3 | sniper | 762x51 | 3402 | 17 | 10.5 | 1.62 |
| model70 | hunting | 3006 | 3390 | 17 | 10.5 | 1.62 |
| deagle | pistol | 50ae | 2254 | 14 | 8.2 | 1.70 |
| m1911 | pistol | 45acp | 548 | 6 | 3.5 | 1.70 |
| barrett | sniper | 50bmg | 15049 | 45 | 25.7 | 1.75 |
| sw27 | pistol | 357 | 761 | 7.8 | 4.3 | 1.82 |
| marlin39a | hunting | 22lr | 184 | 3.6 | 1.8 | 1.97 |
