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
  - **15, 16 and 17 are reserved** for launchers, sentry and tripod (files 21 to 23). Phase 2 only has to add three `T(15..17, ...)` lines in the "retitled pages" block of gen-guide.js. Until then the list has that gap.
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
  - Use the new handbook numbers (14 / 18 / 19 / 20 / 21, not 20 / 24 / 25 / 26 / 27).
  - BossDamageMult now defaults to 0.5, so smallwins' FAQ line "set BossDamageMult to 0.5" becomes "raise it to 1 for vanilla-strength guns, 0.35 for hardcore".
  - Feedback's "remove the square smoke limitation" still applies.
- **No stream changed the same behaviour in two different ways.** The overlaps all fit together and build:
  - noise (smallwins flee + audio enclosure)
  - flashbang (smallwins camera shake + audio muffle)
  - `ViewModelAnimator` (smallwins crouch sway, bayonet lunge, holster raise time)
  - `FirearmClient` (smallwins spread, audio ring, feedback hitscan puff, bayonet key, holster draw)
  - `ExplosivesModule` / `BlastDebrisFx` / `RocketTrail` (smallwins shake + feedback soft smoke)

  The one real interaction was the bayonet thrust during the holster draw, fixed above.
