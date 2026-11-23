# v0.6 review fixes: integration

Branch `v06r-integration`, from `main` at `c8245da`. The five fix branches were merged with `git merge --no-ff`, in this order, after reading each branch's report:

| # | Branch (tip) | Merge commit | Conflicts |
|---|---|---|---|
| 1 | `v06r-security` (`06d3f69`) | `c601585` | none |
| 2 | `v06r-client` (`9dbe7ac`) | `6262032` | none |
| 3 | `v06r-gorebal` (`362dd68`) | `11d35d0` | `Firearms/Client/FirearmClient.Launchers.cs` (`FireGl`) |
| 4 | `v06r-config` (`dddfb93`) | `5189863` | `lang/en.json` (generated) |
| 5 | `v06r-dataqol` (`780610c`) | `ba9f440` | `Firearms/Server/FirearmServer.Actions.cs` (`Extract`), `docs/lang-keys-v06-smallwins.json` (generated) |
| | regenerated outputs | `284e73a` | |
| | generator order fix | `b75ef38` | |
| | docs (CHANGELOG, README, reports index) | `2c8dc6f` | |
| | integration fixes | `f6323ed`, `b5df7ff` | |
| | en.json key order from a full run | `e26f2ef` | |

After every merge: `dotnet build` clean (0 warnings) and `dotnet test`: 490, 502, 522, 575, 579 passed.

## Conflicts and how the cross-branch calls were reconciled

### `FireGl` (security x gorebal)
- security changed the M576 / M203 pellet call to `Pellets(aim, n, spread, gp, gs, out glCentre, out glPattern)`: the centre line and the pattern half angle go into `SeedPattern` and `FirePacket.Pattern`, and the server places the pellets from its own seed.
- gorebal changed the `aim` line above it: a pellet load ignores the leaf and is aimed with `Zeroing.PelletLauncherZeroM` (25 m).
- Resolution: gorebal's aim line and security's call with both `out` arguments. The seeded pattern is therefore centred on the 25 m aim, which is what the server validates as a single bullet (aim-lag limit, tripod arc). Both markers kept, plus a `// v06r-integration` note on the call.
- `BallisticAim` (rifle path) merged without a conflict: gorebal's `Zeroing.ShotZero(...)` line sits above security's `StartBallistic(..., seed, ...)`, and neither touches the other's line.

### `Extract` and open to clear (security x dataqol)
- security (SRV-4) made `Extract` take the spent cases with the effective magazine size (`FirearmStats.Compute(...).MagSize`); dataqol added the `openOnly` argument to `PlanOpen` on the next line. Both kept.
- dataqol's new rule `GunActions.OpensToClear(props, GunActions.SpentCount(stack, props.MagSize), ...)` (server `TryOpenToClear`, client `MechStartOpenToClear`) still counted the cases with the JSON size. A gun with a `magSize` override would then disagree with `AddSpent` / `Extract`, which now use the effective size. Both calls now use the effective size (`stats.MagSize` on the server, `stats?.MagSize ?? props.MagSize` on the client, as security's client mirror does), marked `// v06r-integration`.
- `TryOpenToClear` runs at the top of `StartReload` and starts the staged reload through `StartMechReload`, which sets `MechExtraSec` itself, so security's SRV-8 resets on the refusal returns below it are unaffected.

### Changed signatures (security)
`ClientBallistics.StartLocal(..., seed, ...)`, `FirearmServer.FireBallistic(..., shotSeed)` and `HolsterHooks.ServerDrawing(uid, now, held)`: no other branch added a caller, and every caller in the merged tree passes the seed or the held stack (fire, M203, bayonet). The only call another branch touched was the `Pellets` call above.

### Generated files
- `en.json` (config merge) and `docs/lang-keys-v06-smallwins.json` (dataqol merge): one side taken, then regenerated. The regenerated shots-to-kill page combines both branches: gorebal's polar-bear width (the shotgun columns of every gun) and dataqol's Win 21 at 762 mm (its row), checked row by row against both tips.

### Other merges
Everything else merged textually, and I read the hooks of the shared big files after each merge: `FirearmClient.cs` (security's seed and Seq, client's `own` flag on `MuzzleFlash` / `Casing`, config's `DryClick` cue and worn glyph, dataqol's open-to-clear hook), `FirearmServer.cs`, `ArsenalConfig.cs` (security's comment changes next to config's `ConfigSchema.Apply`), `MAItemGrenade.cs` (security's pins, dataqol's frag tooltip), `ShooterState.cs`. The client's required `own` parameter is passed at every flash and casing call, including the security-touched GL path.

## Generator chain (full run, twice)
1. `release.ps1 -SkipTests -SkipBoot` (the data chain), then `release.ps1 -Models -Textures -SkipTests -SkipBoot` twice (all 44 generator and validator steps up to lang-coverage).
2. **The second run was not a fixed point.** It rewrote `handbook-shotstokill-text` in `en.json`.
   - Cause: `gen-v06-smallwins.js` runs after `gen.js` and writes its page to `docs/lang-keys-v06-smallwins.json`, a normal (additive) lang file. `merge-lang` never changes an existing value, so a changed table reached `en.json` only on the next run, when `gen.js` rebuilt `en.json` from the file. The merge had started from dataqol's side of that file, so the first run's new table lagged.
   - Fix (`b75ef38`, `// v06r-integration`): the generator also writes its page text into `en.json` directly, as `gen-v06g-guide.js` already does. The title stays with `lang-keys-guide.json`'s numbered override ("Modern Arsenal 20").
   - The third run (`-Models -Textures`) leaves **no diff**. After the integration's own new key, two more data-chain runs: the first moved `keyconflict-always` to the place `gen.js` gives it (`merge-lang` alone appends at the end; `e26f2ef`), and the second left no diff. `gen-readme-tables.js --check`: up to date.
   - The same lag applies in principle to any generator after `gen.js` with a normal lang file (`gen-rusted`, `gen-v06-holster`, ...), but only on the run where its source text changes. Noted in DEVELOPMENT.md.
3. Regenerated content (`284e73a`): `en.json` and the shots-to-kill table. No other generated file changed; every branch had committed its own outputs.

## Tests
**581 passed**: 473 on main, plus 17 (security), 12 (client), 20 (gorebal), 53 (config), 4 (dataqol) = 579 after the merges, plus 2 integration tests. No test was lost or duplicated, and no two tests share a name.

Overlaps (the same behaviour seen from two branches; all kept, none redundant):
- `SpentCasesUseTheEffectiveMagSize` (security) and `OpensToClearOnlyWithSpentCasesAndNoAmmunition` / `OpenOnlyThrowsOutTheCasesAndKeepsTheUnfiredRounds` (dataqol): both on the spent-case bookkeeping of break-opens and revolvers; security pins the mag size, dataqol the open-only plan.
- `TheBayonetTakesGlobalAndBossMultipliers` (security) and the `ConfigV06rTests` sanitising cases (config): both protect `GlobalDamageMult` / `BossDamageMult` against bad values, at use (`BayonetRules.Sane`) and at load (`ConfigSanity`).
- `TheClientPelletsMatchTheServerBitForBit` / `StackedPelletsCannotBeSent` (security) and `BirdshotPelletsStopAtAboutEightyMetresOtherLoadsUnchanged` / `M576AtLeaf300WouldFlyOverACloseTargetButNowDoesNot` (gorebal): all go through `ShotBallistics.CreateFlight` and the pellet path, security for the placement, gorebal for the energy limit and the zero.
- `TwoOfOurKeysOnTheSameKeyClash` / `ModifiersDecideAClashAndUnboundKeysNeverClash` (client) and the new `AnUnboundKeyNeverClashesWithAnotherUnboundKey` (integration).
- `LogicTests` was edited by config only (the `ViewModelFov` range: below 30 now means the default).

New: `V06rIntegrationTests` (`TheSettingsKeyIsCheckedForConflictsAndActsAlways`, `AnUnboundKeyNeverClashesWithAnotherUnboundKey`).

## Integration fixes (small, marked `// v06r-integration`)
1. **Open to clear with the effective mag size** (above).
2. **`gen-v06-smallwins.js` en.json refresh** (above).
3. **The settings dialog key in the key-conflict check** (`f6323ed`). config added the hotkey `modernarsenal-settings` (unbound) and client extended `KeyConflicts`; neither knew the other.
   - The key is now in `KeyConflicts.OurCodes`.
   - It and F8 (both act at any time, not only with a gun) get a new text, `keyconflict-always`. F8 used the generic "only acts while you hold a firearm" text, which was wrong for it.
   - `GlKeys.Unknown` is 0, not negative (checked against the 1.22.7 API). The unbound settings key would therefore have "clashed" with every other mod's unbound hotkey. Key code 0 now counts as unbound, in `Find`, `FindPure` and `Binding.Same`.
4. **Four more server sounds use `InternalY`** (`b5df7ff`): the cycle sound, M203 open / close and the bayonet break. client's CLI-4 had changed the other `PlayRemote` calls; these four used `Pos.Y` and would play at the wrong height in another dimension. They predate the merge.
5. **AutoShot evidence for the seeded pellets**: when the harness is active, `ClientBallistics.OnResult` logs, per own shot, how many pellets matched the prediction and how many were redrawn. Players never see this: it runs only under `MA_AUTOSHOT`.

## Checks on the final tree
- **`tools/release.ps1 -Check`**: every step up to lang-coverage PASS. lang-coverage FAILS only on untranslated keys (as expected, the translation pass is next); the pipeline stops there, so I ran the later steps by hand.

  | Step | Result |
  |---|---|
  | `merge-lang --check`, `gen-partmaps --check`, seed and clip checks | PASS |
  | validate-json | PASS |
  | validate-refs | 0 errors, 133 warnings (v06p: 134; the M249's unused magazine slot is gone) |
  | validate-completeness | 0 errors, 22 warnings (same as main) |
  | **lang-coverage** | **FAIL: 496 errors = 8 translations x (60 missing + 2 link mismatches)** (see below) |
  | check-guide-links (by hand) | 677 links, 0 broken |
  | test-ballistics, test-ballistics-v06g (by hand) | pass |
  | loudness `--check` (by hand) | OK |
  | `dotnet test` (by hand) | 581 passed |
  | `build.ps1` (by hand) | 0 warnings; `dist/modernarsenal_0.600.0-pre.1.zip`, 8672 KB |
  | boot test `-FailOnError` (by hand) | `ready=True errors=0`, no warning lines (the new config sanitiser reports nothing on a default config) |

- **`node tools/shapepreview/pistol-hands.js`**: exit 0, all four pistols at dR 0.000 cm (hip and sprint).
- **`tools/reliability/sweep.ps1`** (real client, AutoShot lock): **PASS**. 198 handbook pages (21 guide, 171 item, 6 block) and 189 tooltips, 0 failed, 0 `[Error]` lines apart from the known AutoShot exit crash.
- **`tools/mp/run-mp.ps1`** (dedicated server, two real clients, AutoShot lock): **PASS**.
  - Results: client A 15 pass, B1 10, B2 4, B3 7, 0 fail; 0 error or warning lines in the server and all client logs.
  - It covers server-side fire (30 -> 23), PvP hits both ways, grenades, kills during a cook and a reload, the relog and the fuzz block.
  - Includes security's new check "fuzz: the forged Seq values were not stored (ma:seq 8)" and "a normal shot still works afterwards (30 -> 26)".
  - It ran on `2c8dc6f`, before the integration fixes 3 to 5 (key-conflict text, four `InternalY` sounds, a dev-only log line); the AutoShot round below ran on the final code.

## AutoShot round
I took the AutoShot lock and released it afterwards. The runs used a scratch data path with a fresh tips file and the default minimal HUD, and the login copy was removed at the end. 2 runs, 43 captures, 0 `[Error]` lines in the client and server logs; the only crash-log entry is the known AutoShot exit crash. Sheet: `img/v06r-integration/autoshot.jpg`.

- **R870 pellet pattern on a wall, hip and ADS** (00 buck at 10 m, then a close look at the wall):
  - The hip pattern is wide and the ADS pattern a tight cluster.
  - **Client prediction vs server**: with the new harness log, both shots report "9 of 9 pellet(s) matched the prediction, 0 redrawn". The server's per-pellet lines (9 + 9) are the same impacts.
  - So the server-placed (seeded) pellets equal the client's prediction in game, as security's bit-for-bit unit test says. Nothing was redrawn.
- **M79 M576 at 15 m with the leaf at 300 m** (`zero 300`):
  - The round fired was M576 (20 pellets, v0 269 m/s), and all 20 matched the prediction.
  - Pattern centre on the 15 m wall (server log): 0.17 m below the aim point, standard deviation 0.54 m sideways and 0.61 m vertically. The leaf is ignored, so the 25 m zero holds; at leaf 300 the old code put buckshot more than 1 m high at 15 m (gorebal's test).
  - In the first run the 10 m wall of the R870 shots was still standing, so that shot hit at 9.6 m, also on the crosshair. A second short run removed it and fired at the 15 m wall.
- **Minimal-HUD tips**: the client log shows `Showing tip: firearm`, `jam`, `rusted` and `settings`, at least 7 s apart, with `HudTextFull` off.
  - The captures show the toasts for the first-gun tip ("Left click fires, right click aims. R reloads, B fire mode, N ammo type, Z holsters or draws. Ammo is crafted or bought from traders. Press H for the Modern Arsenal pages.") and for the settings tip.
  - The jam and rusted toasts fell between captured frames; the log shows they were shown.
- **Settings dialog** (Accessibility, Gore and HUD tabs at 1600x900):
  - the "Visual cues for sound-only events" checkbox (off);
  - "Gore level: full";
  - the "Reset this tab to defaults" button on each tab.

  The layout fits.
- Not exercised here: binding the settings hotkey in Settings > Controls, and a real jam / empty click firing the visual cue (config verified the drawing only).

## Untranslated keys (for the translation pass)
**60 new English keys**, missing in all 8 translations (de, es-es, es-419, fr, pl, pt-br, ru, zh-cn):
- config (43): `KillSoundVolumeComment`, `HeadshotSoundVolumeComment`, `HudScaleComment`, `cfg-sep-Cues`, `VisualSoundCues`, `VisualSoundCuesComment`, `hotkey-settings`, `cfg-reset-tab`, `cfg-GoreLevel-0`, `cfg-GoreLevel-1`, `cfg-GoreLevel-2`, `admin-sec-damage`, `admin-sec-handling`, `admin-sec-wear`, `admin-sec-hits`, `admin-sec-noise`, `admin-sec-ballistics`, `admin-sec-ammo`, `admin-sec-explosions`, `admin-sec-loot`, `admin-sec-guns`, `admin-sec-bayonet`, `admin-sec-holster`, `admin-sec-launchers`, `admin-sec-tripod`, `admin-sec-gore`, `admin-sec-admin`, `admin-sec-other`, `admin-config-list-head`, `admin-opt-default`, `admin-opt-default-range`, `admin-config-set-clamped`, `admin-status-disabled`, `admin-status-disabled-none`, `cmd-preset-desc`, `admin-preset-usage`, `admin-preset-unknown`, `admin-preset-head`, `admin-preset-line`, `admin-preset-same`, `admin-preset-nothing`, `admin-preset-confirm`, `admin-preset-applied`.
- client (4): `tip-firearm-start`, `tip-noammo-gun`, `keyconflict-own`, `keyconflict-holster`.
- dataqol (10): `bench-repair-part-gain`, `bench-repair-part-jam`, `bench-repair-part-worn`, `bench-repair-result`, `bench-repair-result-one`, `bench-repair-result-last`, `bench-restore-result`, `bench-restore-result-one`, `bench-restore-result-last`, `bench-err-restore-kit-uses`.
- gorebal (2): `tooltip-leaf-he`, `tooltip-ammo-smallgame`.
- integration (1): `keyconflict-always`.

lang-coverage also reports a **link / tag mismatch** in every translation for `handbook-handloading-text` (dataqol: the new .38 Special case link) and `handbook-ballistics-text` (gorebal: the .22 LR and M576 rows with item links). Both are fixed by translating those keys, which have changed meaning anyway (below).

`tip-firearm-short` is no longer used (client) but stays in `en.json` and the translations.

## Existing keys whose English meaning changed (translations need updating)
18 keys, from the reports and checked against an `en.json` diff with `c8245da` (no key was removed):
- dataqol:
  - `itemdesc-gun-win21` (30 in barrels, single trigger), `itemdesc-gun-model70`, `itemdesc-gun-marlin336`, `itemdesc-gun-marlin39a` (softened claims);
  - `itemdesc-gunkit`, `kit-tt-effect`, `rusted-need-kit`, `handbook-rusted-text` (restoring takes 2 of 4 kit uses);
  - `handbook-wear-text` (the repair paragraph), `handbook-bench-text` (M249: optic and underbarrel);
  - `handbook-ammo-text`, `handbook-guide-text`, `handbook-extra-soldby-ammo` (brass-only calibers);
  - `handbook-handloading-text` (.38 Special cases), `handbook-holster-text` (one flax twine, hunting rifles).
- gorebal: `handbook-ballistics-text` (.22 LR and 40x46mm M576 rows), `handbook-launchers-text` (buckshot ignores the leaf, 25 m zero).
- gorebal and dataqol: `handbook-shotstokill-text` (the polar bear's shotgun numbers and the Win 21 row).

security, client and config changed no existing English text. security suggested optionally adding "and the bayonet" to `handbook-shotstokill-text`; that was not done.

## Docs
- CHANGELOG 0.600.0-pre.1:
  - Added: presets and the config listing, the settings dialog features, `VisualSoundCues` and the worn glyph, open to clear, the bench feedback.
  - Changed: restore cost, tips, M576 zero, glass, birdshot, M203 fire mode, bayonet multipliers, config sanitising, `ViewModelFov`, Win 21 / M249 / frag tooltip, key conflicts.
  - Fixed: the security, client, gore and text fixes.

  Numbers were checked against the code:
  - preset values in `ConfigPresets.cs`;
  - 0.6 s `SoundCueMs`, 25 % worn threshold, 7 s `MinGapMs`;
  - `RestoreKitUses` 2, kit durability 4;
  - `PelletLauncherZeroM` 25, `NegligibleDamage` 0.05, `RepresentativePelletMinEnergy` 8 J (about 81 m in gorebal's table);
  - `ViewModelFov` 30..90, Win 21 `barrelMm` 762, the M203 reload floor 0.05 s.
- README:
  - features (glass, open to clear, kit uses, M576 zero, rusted restore cost, flashbang rules);
  - controls (R open to clear, the unbound settings key, conflict warnings);
  - client settings (dialog reset button and save on release, `VisualSoundCues` row, `ViewModelFov`, `GoreLevel` label, worn diamond, the tips paragraph);
  - guns and ballistics (M576 zero, leaf for HE, glass, birdshot row);
  - server configuration (`/arsenal config` listing and sections, applied value, `/arsenal preset`, `/arsenal status` disabled features, the sanitising sentence, `GlobalDamageMult` / `BossDamageMult` / `BayonetDamageMult` wording, `FlashbangAffectsMobs` and PvP rules, `BulletsBreakGlass`, `TestMenuMode` unknown value, the PvP paragraph).
- DEVELOPMENT.md: the lang-lag note in the merge-lang paragraph. `docs/reports/README.md`: rows for the six v06r reports.
- Not touched: FAQ, MODDB.md, `docs/moddb-description.html`, translations.

## Notes and leftovers
- Not verified in game by any branch or here:
  - the grenade re-pin through the GUI;
  - the flashbang PvP matrix on a PvP-off server;
  - the per-stack holster lockout;
  - the HUD after the M203 comes off;
  - preset apply and the `/arsenal config` listing on a real server (unit tests only);
  - the 40 mm dud cue (it has none: the server plays the dud sound with no client event).
- Known gaps from the branch reports stand: signs and torches still drop at `ExplosionBlockDropChance` 0 (vanilla `GetDrops`); one predicted shot per gun is mispredicted before its first salt sync; BAL-10 left for measurement.
