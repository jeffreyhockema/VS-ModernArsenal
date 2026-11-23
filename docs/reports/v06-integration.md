# v0.6 integration

Branch `v06-integration` (from `main` at `d3b3bce`). Each stream branch was merged with `git merge --no-ff v06-<stream>`, so the history stays clean for phase 2 (launchers, tripod, sentry, reliability).

## Phase 1: smallwins, audio, bayonet, feedback, holster

### How the conflicts were resolved

The rules for every merge:
- Hand-written sources: both sides were kept. Where two streams changed the same spot, the code was combined and each `// v06-<stream>` marker kept.
- Generated files: one side was taken, then everything was regenerated with the release.ps1 generator chain (`powershell -File tools/release.ps1 -SkipTests -SkipBoot`, which runs every data generator in order) and `node tools/soundsrc/process.js __none__ --docs` for the sound credit docs. No generated file was merged by hand.
- After each merge: `dotnet build`, `dotnet test`, all validators, then a commit.

| Merge | Commit | Conflicts and how they were resolved | Tests |
|---|---|---|---|
| v06-smallwins | `2b30217` | None (first merge on top of main). | 302 passed |
| v06-audio | `d290ae6` | **`FirearmServer.cs` noise sweep:** smallwins added seek/flee flags to `NoiseAggro.Alert`, audio wrapped the radius in `EnclosedNoiseRadius`. Combined into one call with both comments. **`ClientConfigUi.cs` and `gen-feedback.js`:** both sets of rows kept (camera shake, hearing). **`DESIGN.md`:** both sections kept; audio's "23" renumbered to 12. **`API_NOTES.md`:** both sections kept. **Generated files** (`configlib-patches.json`, `lang-keys-feedback.json`, `en.json`): regenerated. `CREDITS-SOUNDS.md` was regenerated too: audio had updated `credits-extra.md` but never rebuilt the credits file, so the distant shots and the ear ring are now credited. | 329 passed |
| v06-bayonet | `e2bfddd` | **`ArsenalConfig.cs`:** both blocks kept. **`DESIGN.md`:** bayonet's "11" renumbered to 13. **`API_NOTES.md`:** both kept. **`en.json`:** regenerated. **Fixes made during the merge:** (1) The bayonet branch had committed all 14 `rustedgun/*.json` files plus `rustedpart.json` pointing at the clean gun textures, which drops the rust look. Regenerating restored them, and they are identical to main again. (2) The bayonet hotkey was missing from `KeyConflicts.OurCodes`, so it was added. (3) The bayonet sounds had no credit, so entries were added to `tools/soundsrc/credits-extra.md` and to the hand-written part of `docs/SOUNDS.md`, and `CREDITS-SOUNDS.md` was regenerated. | 341 passed |
| v06-feedback | `95723c1` | **`ClientConfigUi.cs`:** every row kept. The tabs were combined: the Feedback tab gets `BodyHitSoundVolume` plus the four hearing options, the Gore tab gets `ImpactPuffs` and `SoftSmoke`, and the Accessibility tab gets `CameraShakeIntensity`. **`gen-feedback.js`:** the feedback rows stay right after `BulletHoles` (Gore section of ConfigLib, where its branch had them), followed by the Camera shake and Hearing sections. Otherwise they would have shown up under the "Hearing" header. **`release.ps1`:** both steps kept after gen-guide. **`DESIGN.md`:** feedback's unnumbered section became 14. **Generated files:** regenerated. | 345 passed |
| v06-holster | `414c7da` | **`KeyConflicts.cs`:** both hotkeys (V, Z). **`validate-json.js`:** holster's `item/gear/` rule kept in front of the attachment regex, which now includes the bayonets. **`release.ps1`:** gen-v06-audio and gen-v06-holster both after gen-showcase. **`API_NOTES.md`:** all sections kept. **`en.json`:** regenerated. | 363 passed |
| Phase 1 fixes | `6eb48e8` | See the next section. | 363 passed |

### Phase 1 integration changes (`6eb48e8`)

- **Handbook titles** (`gen-guide.js`, override keys in `lang-keys-guide.json`):
  - The "Modern Arsenal NN:" numbers set the display order and continue after 13 in file order: **14** Slings and holsters (file 20), **18** Bayonets (24), **19** Reading your shots (25), **20** Hearing and sound (26), **21** Shots to kill (27).
  - **15, 16 and 17 were reserved** for launchers, sentry and tripod (files 21 to 23). *Superseded in phase 2a: the sentry was dropped, so the final numbers are 14 holster, 15 launchers, 16 tripod (reserved), 17 bayonet, 18 feedback, 19 hearing, 20 shots to kill.*
- **Controls page:** lists Z (draw / stow, with a page link), V (bayonet thrust, with a page link) and the crouch aim bonus. The sentence "keys only act while you hold a firearm" now mentions the holster exception. The new client options are named. `KEY` gained `holster` and `bayonet`.
- **Server settings page:** a new "New in 0.6" section lists every new server option with its default and a link to its page:
  - smallwins: NoiseScaresAnimals, NearMissStartles, CrouchSpreadMult, BossDamageMult
  - audio: EnclosedNoiseMult, DistantGunshots, DistantRangeMult, SpeedOfSoundDelay
  - bayonet: EnableBayonet, BayonetDamageMult, BayonetCooldownMult, BayonetWearMult
  - holster: EnableHolster, HolsterDrawTimeMult
- **`BossDamageMult` default changed to 0.5** (lead decision). Changed in:
  - the `ArsenalConfig` default, the Sanitize fallback for NaN or negative values, and the summary comment
  - DESIGN §11
  - `gen-v06-smallwins.js` (`BOSS_DAMAGE_MULT = 0.5`)
  - the page text, which now says the table uses 0.5 and that at 1 a boss needs about half the hits

  Result on page 21: Barrett vs Eidolon 23 body / 12 head hits; the storm bosses take 3/2, so no one-shot.
- **`networkVersion` changed from `0.500.0-pre.1` to `0.600.0-pre.1`**, bumped once. Reasons: the new holster channel, synced config fields from four streams, the bayonet `GunAction`, and the new `GunSoundPacket` members. `version` was left alone. **The release/docs phase must set `version` to match** (or choose another 0.6 string for both).
- **Bayonet vs holster draw.** Before, a thrust was possible while a freshly drawn gun was still locked out from firing. Now:
  - server: `HandleBayonet` returns while `HolsterHooks.ServerDrawing`
  - client: `OnBayonetKey` ignores the key while `now < nextShotMs`, which covers the equip delay, the draw time and one fire interval after a shot
  - both marked `// v06-integration`

  I also fixed the stale bayonet comment that named Z as its fallback (Z is now the holster key).

### Key bindings

- R, B, N and I are the existing gun keys, the test menu is on F8, and PageUp / PageDown zero the sights.
- **V** is the bayonet thrust. **Z** is draw / stow; G and X are vanilla binds (sit down, flip hands), so holster uses Z.
- `KeyConflicts.OurCodes` covers both new keys. Both pass through when they do not apply: no bayonet fitted, or no sling or holster worn.
- The holster report asks the user to confirm Z.

### Gunsmith bench slots

- Bayonet added bench slot id **9** (`InventoryGunsmith.SlotCount = 10`) and made `ArsenalAttr.Slots` a fifth entry, `"bayonet"`.
- `underbarrel` already exists as the fourth entry (foregrip, laser). The launchers stream can put the M203 class in it without a new slot id, or add slot id 10 after bayonet without moving any existing id.
- The 5-column attachment row in `GuiDialogGunsmith.cs` is the spot a sixth column would have to fit into (the stats panel was already narrowed by 7 px).

### Regenerated files (phase 1)

- `lang/en.json` (921 keys)
- `docs/lang-keys-feedback.json`, `docs/lang-keys-guide.json`, `docs/lang-keys-v06-smallwins.json`
- `config/configlib-patches.json`
- `ModernArsenal/CREDITS-SOUNDS.md`
- the restored rusted gun JSON (14 files) and `rustedpart.json`

The full generator chain on the final tree leaves no diff (only line-ending noise, cleared by `git add -u`).

### Results on the final tree

- `dotnet build`: 0 warnings, 0 errors.
- `dotnet test tests/ModernArsenal.Tests`: **363 passed**, 0 failed.
- Validators:

| Check | Result |
|---|---|
| `validate-json` | OK, 246 asset refs |
| `validate-refs` | 0 errors, 68 warnings (same as main) |
| `validate-completeness` | 0 errors, 17 warnings: main's 15, plus holster's two gear items with "no detected use", as its report says |
| `check-guide-links` | 449 links, 0 broken |
| `test-ballistics` | passed |
| `loudness --check` | OK |
| `merge-lang --check` | current |
| `lang-coverage` | exit 1, expected (see below) |

- `lang-coverage` details: 53 new English-only keys are missing in each of the 8 translations. There are also 5 tag/link mismatches where the English text gained links: `handbook-controls-text`, `handbook-server-text`, `handbook-bench-text`, `handbook-extra-slots-ak47` and `-m4a1`. That makes 464 errors. This is the translations phase's job, and it means `release.ps1` stops at the lang-coverage step until then.
- `build.ps1`: OK, `dist/modernarsenal_0.500.0-pre.1.zip` (7015 KB).
- `tools/merge/boot-test.ps1 -FailOnError`: **errors=0**. ModernArsenalSystem, HolsterSystem and AdminSystem all started.

### Open points and cross-stream observations

- **Nothing was checked in a real client during integration**, only the headless server boot. The in-game checklists of the five stream reports still apply.
- **Slung AK-47 / M4A1 with a bayonet fitted.** The sling renderer draws the gunsmith composite, so the blade is drawn. Placement (`config/holster.json`) has no bayonet nudge, and the 18-20 cm blade past the muzzle may clip the head or shoulder. Not checked; worth an AutoShot.
- **Bayonet sounds are not in the loudness ladder.** They are left as authored, the bayonet report says so, and `--check` passes.
- **Client options window.** The Feedback tab of `.maconfig` now has 13 rows (7 per column) and the Gore tab 9. The dialog autosizes, but the layout was not seen.
- **Hand-written docs not yet updated** (left for the docs phase):
  - DEVELOPMENT.md: generator list, "thirteen guide pages", the new v0.6 generators
  - the `.DESCRIPTION` generator order in the header of `tools/release.ps1`
  - `docs/reports/README.md` index (the six v0.6 reports are not listed)
  - README, CHANGELOG, FAQ and translations
- **Changes the docs phase needs to make to the stream reports' proposed texts:**
  - Use the new handbook numbers (phase 2a: 14 holster, 15 launchers, 16 tripod, 17 bayonet, 18 feedback, 19 hearing, 20 shots to kill; not the file numbers 20 to 27).
  - BossDamageMult now defaults to 0.5, so smallwins' FAQ line "set BossDamageMult to 0.5" becomes "raise it to 1 for vanilla-strength guns, 0.35 for hardcore".
  - Feedback's "remove the square smoke limitation" still applies.
- **No stream changed the same behaviour in two different ways.** The overlaps all fit together and build:
  - noise (smallwins flee + audio enclosure)
  - flashbang (smallwins camera shake + audio muffle)
  - `ViewModelAnimator` (smallwins crouch sway, bayonet lunge, holster raise time)
  - `FirearmClient` (smallwins spread, audio ring, feedback hitscan puff, bayonet key, holster draw)
  - `ExplosivesModule` / `BlastDebrisFx` / `RocketTrail` (smallwins shake + feedback soft smoke)

  The one real interaction was the bayonet thrust during the holster draw, fixed above.

## Phase 2a: launchers (sentry dropped)

### Sentry: merged, then removed (user decision)
`v06-sentry` (`f901561`) was merged first (`a3f16a5`: ArsenalConfig, validate-json, release.ps1, DESIGN/API_NOTES conflicts, credits added). The user then dropped sentries entirely. Nothing had been committed on top, so the branch was reset to `16e0c70` (the commit before the sentry merge) and `v06-launchers` was merged again from there. No sentry code, entity, worldgen pass, config option, lang key, handbook page (file 22), sound, test-menu entry, gore material or DESIGN / API_NOTES section is in the tree (checked with a case-insensitive grep over assets, src, lang-keys, release.ps1 and tests). networkVersion keeps the single phase 1 bump (`0.600.0-pre.1`); launchers changes no packet layout.

### v06-launchers (`d434762`) -> `d03e1fe`
Conflicts:
- `FirearmClient.cs` ADS gate: bayonet's `!BayonetBlocksAds(now)` and launchers' `!glReloading` combined.
- `ViewModelAnimator.cs` sway: smallwins' crouch `steadyK` and launchers' `SwayMult` multiplied together.
- `ArsenalConfig.cs`: the `Launchers` block after holster. `validate-json.js`: holster gear rule, bayonets, `m203`, `entity/grenade40`.
- `gen-guide.js` attachment gun filter (both streams had one): unified, see below. `DESIGN.md`: launchers' "§11" renumbered to **15**. `API_NOTES.md`: all sections kept.
- Generated (`lang-keys-guide.json`, `lang/en.json`): regenerated with the release.ps1 generator chain.

### Gun-restriction attribute: one name, **`compatibleGuns`**
`attributes.attachment.compatibleGuns` (array of gun ids, e.g. `["m4a1"]`; empty or missing = every gun of the `compatible` categories) is the single attribute for restricting an attachment to particular guns. Used by the 6Kh2 (`ak47`), the M9 bayonet (`m4a1`) and now the M203 (`m4a1`; `gen-v06-launchers.js` switched from `guns`). One rule: `AttachmentProps.FitsGun(string gunId)` / static `AttachmentProps.FitsGun(string[] list, string gunId)` (case-insensitive), the one check in `AttachmentUtil.CanAttach`. Removed: `LauncherUtil.FitsGun`, `GlAttachmentProps.Guns`, `BayonetRules.FitsGun`. One test: `BayonetRulesTests.FitsGunRules` (now on `AttachmentProps.FitsGun`, plus a case-insensitivity case). The attachment tooltip ("fits: ...", from the bayonet stream) and the handbook slot lists (`gen-guide.js`) read the same attribute. **The gun pack session should use `compatibleGuns`.**

### Bench slots (M4A1 with optic, magazine, M203 and bayonet)
No new slot was needed: the M203 is an `underbarrel` attachment (slot id 4, excludes foregrip and laser by sharing the slot), the bayonet keeps slot id 9. The bench row is optic (1), muzzle (2), magazine (3), underbarrel (4), bayonet (9): five columns, every slot reachable. The M4A1 lists all five slots, so optic + magazine + M203 + bayonet fit at once; the only exclusion is bayonet vs muzzle device (the real M4 + M203 + M9 combination is allowed). Checked in data and code, not on screen.

### Handbook, controls, settings
Titles: **14** Slings and holsters, **15** Grenade launchers, **16** reserved for the tripod (file 23), **17** Bayonets, **18** Reading your shots, **19** Hearing and sound, **20** Shots to kill. Controls page: B adds GL with an M203 fitted, R loads and N picks the launcher's round in GL mode, PageUp / PageDown set the M79 / M203 leaf sight (50-350 m). Server page "New in 0.6": the `Launchers` block (Enabled, DamageMult, BlockDamageRadiusMult, ArmingMinM, ArmingMaxM) and `DisabledGuns` m79 / m203.

### Cross-stream fixes (all `// v06-integration`)
- **Holster x M203**: `HandleFire` routes GL fire before the holster draw check, so the M203 could fire during the draw lockout; `HandleGlFire` now rejects while `HolsterHooks.ServerDrawing` (client already waits on `nextShotMs`). Stow / draw moves the stack object, so the `ma:gl*` attributes stay with the gun; a GL reload in progress is cancelled by the existing `TickGl` stack-identity check, and the client resets its GL state in `Equip` (`ResetGl`). Slung M79 uses the sling's `launcher` category nudges (made for the RPG-7): not checked visually.
- **Bayonet x M203**: no thrust while the M203 is being loaded (server `GlReloading`, client `glReloading`). Bayonet and M203 coexist on the M4A1.
- **Audio x M203**: GL fire used `PlayRemote`; now `PlayShotRemote` (distant variant, speed-of-sound delay, ear-ring data) like every other shot. 40 mm ear-ring loudness 0.5 (between SMG 0.4 and rifle 0.65; low-pressure "thoomp", its fire sound is also levelled below the rifle class); its distant variant is the rifle class (rolling crack). Test: `V06IntegrationTests`.
- **Smallwins x M203**: the GL noise sweep now matches HandleFire (prey flees with `NoiseScaresAnimals`, enclosed spaces carry further). 40 mm contact damage gets `BossDamageMult` (its blast already did through `Explosion.DamageOne`). **Crouch spread: deliberately left on for the launchers** (it is a stance effect on the aiming error of any shoulder weapon; the buckshot pattern itself is not scaled, as for the shotguns). `gen-v06-smallwins.js` crashed on the M79 (40 mm has no ballistic load): launchers (category `launcher`) are skipped like the RPG-7, so page 20 still has 13 guns.
- **Feedback x launchers**: M79 and M203 muzzle FX go through the shared `FirearmEffects` path and the 40 mm blast through `Explosion.Do` / `BlastDebrisFx`, so both use the soft smoke (and smallwins' blast camera shake). Not seen in game.

### README
`node tools/soundsrc/process.js __none__ --docs` rewrites only the README sound-credit table: rows P3, P4 (M79 fire sounds) and P13 (M79 / M203 handling, grenade40 dud). Kept, because the credits must match the shipped sounds; no other README line changed.

### Results (final tree `d03e1fe` + this report)
- `dotnet build` 0 warnings / 0 errors; `dotnet test` **389 passed** (363 + 25 launcher tests + 1 integration test).
- validate-json OK (258 refs); validate-refs 0 errors / 76 warnings; validate-completeness 0 errors / 17 warnings; check-guide-links 474 links, 0 broken; test-ballistics, loudness --check, merge-lang --check OK.
- lang-coverage exit 1 (expected): 84 English-only keys per translation plus 6 link mismatches (`handbook-extra-firedby-ammo` gained the 40 mm links).
- `build.ps1` OK (`dist/modernarsenal_0.500.0-pre.1.zip`, 7401 KB); `boot-test.ps1 -FailOnError` **errors=0**, "15 guns".

### Open points
- Nothing seen in a real client during integration: M4A1 with M203 + bayonet + optic on the bench, in first and third person and on the sling; M79 on the sling; soft smoke of the 40 mm.
- Observers still see the M203 flash at the rifle's muzzle (launchers known gap). `GunOverrides["m79"]` also changes the M203 (launchers known gap).
- Tripod (title 16) and reliability come in phase 2b.

## Phase 2b: tripod

### v06-tripod (`4c6b783`) -> `8e8b4a1`
Conflicts:
- `FirearmClient.CurrentSpread`: smallwins' crouch factor (hip and ADS spread) and tripod's `SpreadMult` (spread and bloom) combined, see the decision below.
- `ArsenalConfig.cs`: `Tripod` block after `Launchers`. `TestCatalog.cs`: sling, holster and tripod all giveable.
- `validate-json.js`: the combined shape rule plus tripod's filter line for its block shapes. `release.ps1`: `gen-v06-tripod.js` after gen-showcase (marked `# v06-tripod`).
- `DESIGN.md`: tripod section numbered **16**. `API_NOTES.md`: all sections kept.
- Generated (`lang/en.json`, `lang-keys-guide.json`): regenerated with the release.ps1 generator chain; the sound docs did not change (no new sounds; README untouched).

### Handbook, controls, settings
- Title **16** = "Tripod-mounted machine gun" (file 23). The numbering is now continuous: 14 holster, 15 launchers, 16 tripod, 17 bayonet, 18 feedback, 19 hearing, 20 shots to kill (file 22 unused since the sentry was dropped).
- Controls page: right-click the tripod with an M249 to mount the gun, right-click it to man it, sneak or a move key lets go, sneak + right-click with an empty hand takes the gun back, then folds the tripod.
- Server page "New in 0.6": the `Tripod` block (Enabled, SpreadMult 0.35, RecoilMult 0.3, TraverseDeg 25.3, ElevationDeg 17.4, DepressionDeg 11.25).

### Interactions checked
- **Holster**: the Z key did act while manning (it works on the hotbar, and a draw would have set the holster lockout that also blocks the tripod gun's shots). Now it does nothing while manning: the client swallows it, the server refuses (`// v06-integration` in HolsterClient / HolsterServer). Sneak or a move key is the way off the gun. The mounted M249 is in the tripod's block-entity slot, not in the player's inventory, so it cannot be slung; once taken back it slings like any M249.
- **Bayonet**: no thrust while manning, by construction: `HandleBayonet` already returns when `MountedOn != null` (manning uses the vanilla mount seat), and the tripod gun is an M249, which has no bayonet slot.
- **Launchers**: no GL on the tripod gun, by data: only the M249 mounts (`mountableGuns`), and the M203 is `compatibleGuns: ["m4a1"]`.
- **Smallwins crouch spread (decision)**: on the tripod the mount replaces the stance. The crouch factor is forced to 1 while manning (sneaking dismounts anyway), and the gunner never counts as moving or airborne for `MoveSpreadMult` (a seated / mounted entity may not report `OnGround`). Result: spread = (lerp(hip, ADS) + bloom) x `Tripod.SpreadMult`, never x crouch as well. The server's crouch use (the shotgun plausibility floor) does not apply to the M249.
- **Feedback / audio**: tripod shots go through the normal `HandleFire` path, so `PlayShotRemote` (distant variant, speed-of-sound delay, ear-ring data), the noise sweep (prey flees, enclosed spaces), `BroadcastFx` (soft muzzle smoke at the tripod's muzzle for observers), impact puffs and the shooter's own ear ring (client `FireOne`) all apply. The enclosure probe uses the gunner's head, not the tripod's muzzle (close enough at 0.5 to 1.5 m).
- **networkVersion**: tripod adds no channel and no packet type (it reuses the gun packets with the pseudo slot number 200) but adds a synced config block. That falls under the 0.6 bump already made (`0.600.0-pre.1`, not released), so it was **not** bumped again.

### Results (final tree)
- `dotnet build` 0 warnings / 0 errors; `dotnet test` **427 passed** (389 + 38 tripod tests).
- validate-json OK (258 refs); validate-refs 0 errors / 77 warnings; validate-completeness 0 errors / 21 warnings (+4: the tripod's four facing variants have "no detected use", the same end-product warning as the sling and holster); check-guide-links 478 links, 0 broken; test-ballistics, loudness --check, merge-lang --check OK.
- lang-coverage exit 1 (expected): 105 English-only keys per translation plus 6 link mismatches.
- `build.ps1` OK (7418 KB zip); `boot-test.ps1 -FailOnError` **errors=0**; TripodModSystem, HolsterSystem, ModernArsenalSystem and AdminSystem start, 15 guns.

### Open points
- Nothing checked in a real client during integration: the Z key while manning, observers' view of the gunner, soft smoke at the tripod muzzle, distant sound of a tripod burst.
- Tripod known gaps remain (no prone pose, laser not drawn on the tripod gun, shots start at the gunner's eye).
- Reliability comes later.

## Phase 2c: reliability, real-client sweeps, the doubled-animation bug

### v06-reliability (`17898a5`) -> `59bd79d`
One conflict: `FirearmServer.HandleAction`, where reliability's flood guard (`st.AllowAction`) now runs in front of tripod's slot check (`GunSlotNumber`). Everything else merged cleanly. Generators re-run with no generated diff.

### The hardening applied to the merged handlers
| Handler | Playing check | Rate limit | Exceptions contained |
|---|---|---|---|
| Bayonet thrust (`GunAction.Bayonet`) | yes (HandleAction) | 40/s action budget + 0.9 s cooldown | `OnActionPacket` try/catch |
| M203 actions (GL reload / ammo type / leaf zero: GunActionPackets) | yes | 40/s action budget | `OnActionPacket` try/catch |
| M203 fire (FirePacket) | yes: the check at the top of `HandleFire` runs before the GL route | not on the per-gun shot token bucket (`HandleGlFire` is routed before `TryConsumeShot`): limited by the 400 ms GL interval and the one-round rule | `OnFirePacket` try/catch |
| Holster (own channel `modernarsenal-holster`) | already (Handle) | already 250 ms per press | already (`OnRequest` try/catch) |
| Tripod mount / take / fold / man (block interaction) | **added** `// v06-integration` in `MABETripod.OnInteract` | **added** one server action per 150 ms per tripod | already (try/catch around `ServerAct`, 1 s watchdog with an error handler) |
| 40 mm grenade entity tick | n/a | n/a | **added** `// v06-integration`: a failing server tick removes the round (the rocket pattern); the impact was already guarded |

**Can the 40/s budget throttle real fire? No.** Shots are FirePackets and go through their own per-gun token bucket. M4A1 or M249 full auto, and the tripod at about 13 rounds/s, never count against the 40/s GunActionPacket budget. Only key-driven actions count. The busiest honest mix comes to 24/s:

| Action | per second |
|---|---|
| ADS edges | 4 |
| reload + cancel | 2 |
| fire mode (auto, burst, semi, GL) | 3 |
| ammo type | 2 |
| zero / leaf steps | 10 |
| bayonet (0.9 s cooldown) | 2 |
| M203 load | 1 |
| **total** | **24** |

`V06IntegrationTests.BusiestHonestActionMixStaysInsideTheBudget` pins it.

### Handbook and tooltip sweep (`tools/reliability/sweep.ps1`, real client, AutoShot lock): PASS
- **Handbook:** 157 pages checked, 0 failed, 23 s. That is 20 guide pages (the 13 old ones plus the 7 new v0.6 pages: holster, launchers, tripod, bayonet, feedback, hearing, shots to kill), 131 item pages and 6 block pages.
- **Tooltips:** 149 creative stacks (131 items, 18 blocks), 0 failed.
- **Logs:** 0 `[Error]` lines in client-main.log and client-crash.log, apart from the known AutoShot exit crash.
- Nothing to fix.

### Two-player test (`tools/mp/run-mp.ps1`): first FAIL, then PASS
- **First run: FAIL (3).**
  - Client A failed "fuzz: a normal shot still works afterwards (30 -> 30)".
  - 40 s later A died: vanilla `MeshDataRecycler.RemoveOldest` NullReference on the `tesselateterrain` thread, "Exiting game".
  - So B2 never saw its peer and never signalled. B3 failed "peer A visible".
  - Every client log had about 300 to 2000 "Two or more animations use the same code 'ma-*'" warnings, 19 per code. It is 19 rather than 17 because launchers added the gl codes.
- **Second run, after the fixes below: PASS.** Server 0 error/warning lines. A 14/0, B1 10/0, B2 4/0, B3 7/0. No client log has any error or warning, and there are 0 doubled animations.

### The doubled `ma-aim-*` animations: root cause found, a harness bug, not a player bug
- **Our code does not inject shapes or animations.** The `ma-*` animations and the `MaHolster` attachment point reach the seraph shape only through JSON patches (`patches/player-tppose.json`, `patches/holster-attachpoint.json`). Vanilla's `ModJsonPatchLoader` (VSEssentials, `AssetsLoaded`) applies them to the session's in-memory assets. There is no code-side injection that could need an idempotency guard; `TpPose` and `ServerPose` only read the shape.
- **Why they doubled.** Checked in the decompiled 1.22.7 `ClientMain`, `AssetManager` and `GuiScreenRunningGame`; the decompile stayed in the scratchpad, outside the repo.
  - `ClientMain.Dispose` resets the process-wide asset manager. It calls `UnloadExternalAssets`, which builds a fresh `Assets` dictionary and loads clean copies for the next session, and it clears `CustomModOrigins`, the in-game hotkey handlers and `MeshData.Recycler`.
  - `Dispose` is only called from `DestroyGameSession`, and that method **returns at once if `exitToMainMenu` is already true**.
  - The harness hop (`AutoShotRunner.Mp.MpHopOnce`) set `exitToMainMenu = true` itself. So the singleplayer session was never disposed.
  - The second session then reused the already patched seraph asset and patched it again. The log shows the creative/survival mod origins twice. The same leak caused the vanilla "duplicate hotkey selectionhandbook" failure and the `MeshDataRecycler` race that killed client A.
- **Real players are not affected.** The escape menu's "leave world" (`GuiDialogEscapeMenu.OnLeaveWorld`) and every other vanilla exit path go through `DestroyGameSession` first. So a player who plays singleplayer and then joins a server in the same game process gets a clean second session.
- **Fix (`d20f2e8`).** `MpHopOnce` now leaves exactly like the escape menu: `SendLeave(0)`, `exitReason`, `DestroyGameSession(false, SoftExit)`, queued on the main thread.
  - Verified in the second MP run: the second session lists the mod origins once, logs 0 "same code" warnings, has no selectionhandbook failure and no tesselation crash.
  - `summarize-mp.js` no longer exempts those lines (they count as errors if they ever return).
  - DEVELOPMENT.md (MP test) and API_NOTES ("leaving a world from code, and asset patches across sessions") are updated.
- **Test.** There is no mod logic to unit-test, since the duplication was in vanilla's per-session asset handling. The regression check is the MP run itself: it now fails on any doubled-animation warning.
- **Fuzz check.** "a normal shot still works afterwards" now takes a fresh gun and re-syncs the client counter. The fuzz packet with `Seq = int.MaxValue` can poison the old gun, depending on the token-bucket timing; this is the documented "huge Seq" gap, and only a modified client can do it, to its own gun. The check now tests what it should: the server still handles honest shots after the fuzz.

### Results (final tree)
- `dotnet build`: 0 warnings / 0 errors.
- `dotnet test`: **431 passed** (427 + 3 reliability + 1 integration).
- Validators:

| Check | Result |
|---|---|
| `validate-json` | OK |
| `validate-refs` | 0 errors / 77 warnings |
| `validate-completeness` | 0 errors / 21 warnings |
| `check-guide-links` | 478 links, 0 broken |
| `test-ballistics`, `loudness --check`, `merge-lang --check` | OK |
| `lang-coverage` | exit 1, expected: translations not done yet |

- `build.ps1` OK (7434 KB zip). `boot-test.ps1 -FailOnError`: errors=0, 15 guns.
- Real client: handbook + tooltip sweep PASS; two-player test PASS (second run).

### Open points
- The MP script exercises the M4A1, 5.56 and frag grenades only. Holster, bayonet, M203 and tripod are covered by the packet fuzz (every GunAction id, including 8 and slot 200) and by the sweep (pages and tooltips), but not by a scripted two-player session.
- The "huge Seq" gap (reliability report) stays as documented.

## Phase 3: the 1915+ gun pack and the visual follow-up

Starting point: `6944f2b` (the coordinator had merged v06-docs, a banner fix and v06-visual).

### v06g-gunpack (`13da60a`) -> `303f6e3`
Read first: v06g-gunpack.md, v06g-mech.md, v06g-poses.md, v06g-pistolfp.md, v06g-polish.md.

- **One conflict**, `tools/datagen/gen-v06-holster.js` `categoryPos`. v06-visual had lowered sniper (-1.6) and launcher (-2.0). The gun pack had added `hunting` at -0.9, which sat between the shotgun (-0.6) and the old sniper (-1.2). I kept visual's values and set `hunting` to **-1.1**, so it still sits between the shotgun and the lowered sniper (the Model 70 is 36 u long, close to a sniper). This is not checked on screen.
- Everything else merged cleanly, including `config/viewmodel.json`: only the gun pack had changed it since its base.
- The full chain `release.ps1 -Models -Textures` then reproduced the gun pack's generated assets exactly, apart from `config/holster.json` (the value above) and `en.json` (the Controls text).
- `v06g-mech-clips.js --check` is up to date. README changed only in the sound-credit block (45 packs).

**Generator drift on the gear files (fixed).** `merge-transforms.js`, which `gen.js` runs at its end, walked every itemtype and rewrote `itemtypes/gear/gunsling.json` and `gunholster.json` with "textures" moved to the end. `gen-v06-holster.js`, which runs later in the chain, writes them with its own key order. So the two generators fought over the files. Now `merge-transforms.js` skips `itemtypes/gear/` (`OWNED_ELSEWHERE`, `// v06-integration`), and `gen-v06-holster.js` is the only owner. A full chain leaves no diff.

**Handbook.**
- The hunting page (file 28) is **"Modern Arsenal 21: Hunting and the 1915+ guns"**. Its generator already set it; `gen-guide.js` now numbers it too, so all numbering lives in one list.
- Controls page: the reload line now says the lever guns, the revolver, the Model 70 and the Winchester 21 load round by round (fire to close early), and that you hold R on the Garand to eject a partly fired clip.

**The eight guns checked against the other streams' systems.**
- **Shots to kill:** all 21 non-launcher guns are listed (the 8 new guns included; the M79 and RPG-7 are skipped as blast weapons).
- **Distant gunshot class** (`GunAcoustics.ClassOf`):
  - Pistol class: the S&W, the Thompson and the Marlin 39A (the .22 LR branch).
  - Rifle class: the Model 70, the Marlin 336, the Garand, the BAR and the Winchester 21.
- **Ear-ring loudness:** .22 LR 0.3; S&W 0.35 (the pistol class); the hunting and battle rifles and the BAR 0.65; Winchester 21 0.7.
  - Possible tweak, not done: a .357 Magnum is louder than a 9mm. The Desert Eagle shares the same 0.35.
- **Holster:** the S&W is category `pistol`, so it goes in the holster. `hunting`, `battle`, `smg` (Thompson) and `lmg` (BAR) count as long guns, so they go on the sling.
- **Rusted loot:** all 23 guns have rusted variants with the gun pack's weights. Restoring the four guns that moved to the steel tier needs steel parts.
- **Traders:**
  - Survival goods sells the Marlin 39A, the Winchester 21 and the hunting rounds.
  - Commodities buys spent .30-06 and .357 cases.
  - The M9 still sells at the treasure hunter although it is now steel tier (the gun pack's open point; a price change is not done).
- **Bayonet / M203 / tripod:** unchanged by data.
  - `compatibleGuns` keeps the bayonets on the AK-47 / M4A1 and the M203 on the M4A1.
  - Only the M249 mounts on the tripod (the BAR does not: the real M192 takes the M249 / M240).
  - Possible follow-up: the real M1 Garand took the M1 bayonet.

### Documentation (`1344383`)
Every number below was checked against the data: item JSON, `loads.json`, `ammo-types.js`, the recipes and `traders.json`.

- **Counts:** 23 guns, 14 calibers (12 ballistic calibers plus the PG-7V rocket and 40x46mm), 45 loads in 12 calibers, 21 guide pages.
- **Iron tier:** M1911A1, Remington 870, Winchester 21 and Marlin 39A. I checked the gun recipes: only those four accept iron parts.
- **README:**
  - Intro, features (23 firearms in 14 calibers, a gun-pack line, the real actions under fire modes, ammo and loads, 21 pages) and the first-gun line.
  - The tier lists and casings.
  - The guns table: 8 new rows taken from the item JSON, the tier of four guns changed, M1911A1.
  - The ammo-type table (LRN / SP / JSP standards, TIP, .38, BIRD) and the armor-tier table (.22 LR, .30-30, .30-06, .357, birdshot).
  - Traders, controls (R loads round by round, hold on the Garand), HUD tags and known limitations.
- **`tools/docs/gen-readme-tables.js`:** it crashed on the rimfire .22 LR, which has no reload rows. It now handles it and uses the per-caliber standard tags. It also keeps a stable caliber order: integer-like keys such as `'357'` used to sort first. The loads, wear and primer tables are regenerated and `--check` passes.
- **CHANGELOG `0.600.0-pre.1`:**
  - The intro now names the gun pack.
  - Added: the gun pack, the calibers, the real actions, the hunting category and traders.
  - Changed: the tier rule, the M1911A1 name, the pistol first-person pass, the per-round reloads with hulls recovered at the reload, 21 guide pages.
- **FAQ:** first gun and iron tier, casings and the rimfire .22, "My Garand will not reload", round-by-round loading, birdshot vs deer, and a known-issues line for the gun pack.
- **MODDB.md and `docs/moddb-description.html`:** counts, loads, the first-gun line, and the ModDB gun table rebuilt with all 23 rows. `gen-description.js` OK.
- **DEVELOPMENT.md:** 21 pages including `-hunting`; the v06g generators in the chain and the table. `v06g-viewmodel-seed.js` and `v06g-mech-clips.js` write the hand-maintained `viewmodel.json` outside `release.ps1`.

### v06-visual follow-up (`5320963`) -> `a03ea8f`
- No conflicts.
- `guns.m79.adsDist` 0.55 survives regeneration: the gun pack's clip generator does not own `guns.m79`, `--check` stays up to date, and the full chain leaves no diff.
- `ClientConfigUi` multi-column layout and `RocketTrail` tuning merged as is.

### Final checks on the combined tree (`a03ea8f` + this report)
- **Generators:** `release.ps1 -Models -Textures` gives no diff; `node tools/docs/gen-readme-tables.js --check` passes.
- **Build:** 0 warnings, 0 errors. **Tests:** 458 passed.
- **Validators:**

| Check | Result |
|---|---|
| `validate-json` | OK |
| `validate-refs` | 0 errors / 128 warnings |
| `validate-completeness` | 0 errors / 22 warnings |
| `check-guide-links` | 672 links, 0 broken |
| `test-ballistics`, `test-ballistics-v06g` | pass |
| `loudness --check`, `merge-lang --check` | OK |

- **lang-coverage:** exit 1, as expected. Untranslated keys in all 8 languages, plus 13 handbook texts whose English links changed. The translation pass is next.
- **`build.ps1`:** OK, `dist/modernarsenal_0.600.0-pre.1.zip` (8461 KB; `version` was set by the docs pass). Boot test with `-FailOnError`: errors=0, **23 guns**.
- **Sweep** (`tools/reliability/sweep.ps1`, real client): **PASS**. 198 handbook pages (21 guide, 171 item, 6 block) and 189 tooltips, 0 failed, 0 `[Error]` lines.

### Open points
- Not seen on screen during integration: the sling offset of the hunting rifles (-1.1) and the new rows of the settings dialog.
- Gun-pack open points, kept in the README and FAQ known issues:
  - no Thompson drum and no BAR bipod
  - one pattern for both barrels of the Winchester 21
  - no camo for the pack
  - the M9's trader price
- Possible: louder ear ring for the .357 and the .50 AE; an M1 bayonet for the Garand.
- The two-player test was not re-run on the gun-pack tree. It does not exercise the new guns.
