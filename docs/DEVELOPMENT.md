# Modern Arsenal: development notes

Developer and tooling documentation (as of 0.500.0-pre.1). The player guide is the [README](../README.md); the design spec and current design notes are in [DESIGN.md](DESIGN.md), the gore system in [GORE_ARCHITECTURE.md](GORE_ARCHITECTURE.md), verified game API facts in [API_NOTES.md](API_NOTES.md), and the per-feature development reports (the history of why things are the way they are) in [reports/](reports/README.md).

## Repository layout

```
ModernArsenal/              the mod: ModernArsenal.csproj, modinfo.json, modicon.png, CREDITS-SOUNDS.md
  src/                      C# code (Config, Shared, Firearms, Explosives, Launchers, Gunsmith, Restoration, Showcase, Gore, Holster, Tripod, Audio, Feedback, Debug, Onboarding, Admin)
  assets/modernarsenal/     game assets; most JSON, shapes, textures and lang/en.json are GENERATED (see below)
tests/ModernArsenal.Tests/  xUnit tests of the pure logic (reference the mod project and the game DLLs)
tools/                      generators, validators, the release pipeline and dev harnesses (Node and PowerShell, no npm dependencies)
docs/                       these docs, docs/lang-keys-*.json (code-side UI strings), docs/transforms-misc.json (derived transforms),
                            docs/moddb-description.html + docs/moddb/img/ + docs/cover/ (the ModDB page and its images), docs/reports/
build.ps1                   Release build + zip; CHANGELOG.md, MODDB.md (GitHub summary), LICENSE (code, GPL-3.0), LICENSE-CONTENT (CC BY-SA 4.0)
```

Not in the repository: `dist/`, `bin/`, `obj/` and every `tools/**/out/` folder (build output, previews, contact sheets, scratch renders) are git-ignored, and so is `docs/reference/`, a local folder of decompiled game sources used for API research that is never published (the game code is not ours to share).

## Where things come from (source of truth)

- `tools/datagen/gen.js` generates the item, block, entity and recipe JSON and `lang/en.json` (it merges `docs/lang-keys-*.json`, which hold the code-side UI strings, through the shared `tools/datagen/merge-lang.js`; it then calls `gen-guide.js` and finally runs `tools/merge/merge-transforms.js`). Change numbers, recipes, storage and text there, never in the generated JSON. `en.json` is rebuilt from scratch on every run, so a key removed from its source disappears from `en.json`.
- **Ammunition data** (`node tools/datagen/ballistics-data.js`): the single source of the 45 real loads (bullet, velocity, BC, charge, source and provenance) written to `config/ballistics/loads.json`. `gen.js`, `ammo-types.js`, `gen-handloading.js` (the handloading items and every recipe that makes a cartridge: case dies, iron and crude press reloads, the rimfire and steel-case dies, black powder, brass melting; since 0.510 there are no grid recipes for finished cartridges) and `gen-guide.js` read it. `node tools/datagen/test-ballistics.js` checks the solver (`ballistics-solver.js`, the same model as `src/Shared/Ballistics.cs`) against published trajectory tables.
- **Lang-only merge (`node tools/datagen/merge-lang.js`)**: merges every `docs/lang-keys-*.json` into `lang/en.json` and touches nothing else, so it is safe to run while art or other generators are busy. Normal files are additive (they add missing keys and never change an existing value); the override files `lang-keys-guide.json` and `lang-keys-polish.json` replace values. Two normal files defining one key differently is an error. `--check` writes nothing and exits 1 when `en.json` is stale. New strings from code go into a `docs/lang-keys-<area>.json`; then run this tool. Some lang-keys files are themselves generated: `lang-keys-feedback.json` (by `gen-feedback.js`), `-guide` (`gen-guide.js`), `-rusted` (`gen-rusted.js`), `-showcase` (`gen-showcase.js`), `-handloading` and `-v051-ammo` (`gen-handloading.js`, run by `gen.js`), `-gore-targets` (`tools/gore/gen-targets.js`). Because a normal file never changes an existing value, a generator that runs after `gen.js` reaches `en.json` only on the next full run when its text changes; the two whose text is computed from the data (`gen-v06g-guide.js`, `gen-v06-smallwins.js`) therefore also write their page text into `en.json` directly, so one full run settles (see `docs/reports/v06r-integration.md`).
- **Client settings** (`node tools/datagen/gen-feedback.js`): the rows of `ModConfig/modernarsenal-client.json` that appear on the optional ConfigLib screen (`config/configlib-patches.json`) and their labels (`docs/lang-keys-feedback.json`; plain `<Key>` and `<Key>Comment` keys, also used by the built-in `.maconfig` dialog in `src/Config/ClientConfigUi.cs`). A new client setting needs a field in `src/Config/ClientConfig.cs`, a row here and a row in `ClientConfigUi.cs`.
- **Server options** (`src/Config/ConfigSchema.cs`): one table of every server option with its section, allowed range and whether `ArsenalConfig.Sanitize` clamps it (`ConfigSanity`: NaN, Infinity and negatives become the default, the rest is clamped, one warning per corrected key). `/arsenal config` lists from it, the presets (`/arsenal preset`, `ConfigPresets.cs`) are one data table too. A new server option needs a row in `ConfigSchema.Options` (a unit test fails otherwise) and, for a preset value, its range must contain it.
- **Handbook guide, extraSections and hotkey names (`node tools/datagen/gen-guide.js`)**: writes the guide pages `config/handbook/00-modernarsenal.json` and `10..18-*.json`, the extraSections patch `patches/handbook-extra.json` (ammo links, attachment slots, "also found", "sold by"; derived from the item JSON and `patches/traders.json`) and `docs/lang-keys-guide.json`, then runs the lang merge. It never rewrites item JSON. The rusted, finishes and targets pages (`01..03-*.json`) come from `gen-rusted.js`, `gen-showcase.js` and `tools/gore/gen-targets.js`; their titles get the `Modern Arsenal NN:` numbering from `lang-keys-guide.json`.
- Handbook: twenty-one guide pages (`modernarsenal-guide`, `-controls`, `-ammo`, `-bench`, `-wear`, `-explosives`, `-gore`, `-server`, `-handloading`, `-ballistics`, `-rusted`, `-showcase`, `-targets` and, from the v0.6 generators, `-holster` (title number 14, file 20), `-launchers` (15, file 21), `-tripod` (16, file 23), `-bayonet` (17, file 24), `-feedback` (18, file 25), `-hearing` (19, file 26), `-shotstokill` (20, file 27), `-hunting` (21, file 28, the 1915+ gun pack, `gen-v06g-guide.js`); file 22 is unused; the display numbers come from `lang-keys-guide.json`, written by `gen-guide.js`) plus `attributes.handbook.groupBy` on ammo, parts, grenades and attachments so the handbook shows one entry per family. Hotkeys in the text are live `<hk>` tags (codes in `FirearmClient.cs`), item links are `<a href="handbook://item-modernarsenal:<code>">`.
- **README tables** (`node tools/docs/gen-readme-tables.js`): the loads, case wear and primer tables of the README, between `<!-- X-START -->` / `<!-- X-END -->` markers; `--check` exits 1 when they are stale. Run it after changing loads or handloading data.
- **Translations**: `lang/<code>.json` (de, es-es, es-419, fr, pl, pt-br, ru, zh-cn) are hand-maintained, not generated. Guide: [TRANSLATING.md](TRANSLATING.md); checker: `node tools/lang/lang-coverage.js`. When a key is removed from `en.json`, remove it from every translation too (lang-coverage warns about extra keys).
- Transforms, hold animations and view-model offsets come from `tools/shapepreview/derive-transforms.js` (mount points in `config/mountpoints/`); first-person hand anchors from `derive-anchors.js`; shapes, textures and sounds have their own generators (below). `config/viewmodel.json` is tuned with `.mavm`.
- Hand-written (not generated): `patches/creativetabs.json`, `patches/traders.json`, `config/viewmodel.json` (except the anchors), `config/gore/*.json` other than the part maps and decal atlas index, the `src/` C# code, `modinfo.json`.
- Storage data (ground storage, tool rack, shelf, display case) is computed by `storage()` in `gen.js` from each shape's bounding box. Those transforms are a best effort: tune them in game with `.tfedit` and move the final numbers into `gen.js` (see `docs/reports/data-fixes.md` for the checklist).
- Trader patches (`patches/traders.json`) add rows to the vanilla `game:config/tradelists/trader-{survivalgoods,commodities,treasurehunter}.json`. Prices are per stack in gears (vanilla: 8 tin bronze arrows 2, bronze pickaxe 11, steel ingot buys at 3).

## Config and commands

`src/Config/ArsenalConfig.cs` loads `ModConfig/modernarsenal.json`, migrates old files (`ConfigVersion`; legacy fields are read once and converted in `Sanitize`), re-saves it after every successful load (new options appear in old files; a file that fails to parse is never overwritten) and syncs it to clients. `/arsenal reloadconfig` (privilege `controlserver`, also from the server console) reloads, re-applies `DisabledGuns` (the guns' grid recipes are disabled server side) and re-syncs. Rocket numbers are read from `entities/rocket.json` `attributes` (`directDamage`, `blastDamage`, `blastInjureRadius`, `blastDestructionRadius`) and scaled by `GlobalDamageMult` / `ExplosionDamageMult`. Every server option is listed in the README ("Server configuration").

## Rusted guns (ruin loot and restoration)

`node tools/texgen/rust.js` writes the rust variants of the gun palette and detail atlases (`textures/item/gun/rust/`); then `node tools/datagen/gen-rusted.js` (run after `gen.js`) writes `itemtypes/rustedgun/*.json`, `itemtypes/rustedpart.json`, `config/rustedloot.json`, `patches/lootvessel.json`, the rusted handbook page and `docs/lang-keys-rusted.json` (merged by `merge-lang.js`). Design, loot weights and test checklist: [`docs/reports/feature-rusted.md`](reports/feature-rusted.md).

## Finishes (camo) and gun racks

`node tools/texgen/camo.js` writes the camo textures (`textures/item/gun/camo/<finish>/`, 8 finishes defined in `tools/texgen/camo-defs.js`; it finds the polymer/wood/paint regions of every detail atlas by running the shape generators in a sandbox, `tools/texgen/camo-regions.js`, nothing is written to the shapes). `node tools/datagen/gen-showcase.js [--merge-lang]` writes `blocktypes/gunrack.json`, its recipe, `config/camo.json` (finishes + costs, read by `Shared/CamoUtil.cs`), the finishes handbook page and `docs/lang-keys-showcase.json`. `node tools/modelgen-rack.js` writes the rack shape and textures (and runs the z-fight check). Design, costs and checklist: [`docs/reports/feature-showcase.md`](reports/feature-showcase.md).

## Developer commands

Test command (server chat, needs the `gamemode` privilege like vanilla `/giveitem`):

- `/arsenal kit` - gives you every gun (loaded to a full magazine), 2 stacks of each caliber's ammo, every attachment, 8 frag + 8 flash grenades, 2 Gun Repair Kits and a Gunsmith Bench. Any empty bag slots are first filled with linen sacks (vanilla cloth bags), so there is room for everything. Whatever still does not fit is dropped at your feet.
- `/arsenal kit guns`, `/arsenal kit ammo`, `/arsenal kit attachments`, `/arsenal kit bags` - only that part.
- `/arsenal hittest` and `/arsenal loottest`: hit-test and loot diagnostics (arguments in the README, "Commands").
- `/arsenal bridgetest [noise]` and `/arsenal noisetest <x> <y> <z> [gun id|gun|frag|flash|rocket|40mm] [suppressed]` (v07-bridge, privilege `controlserver`, **work from the server console**, no player needed). `bridgetest` pushes `modernarsenal:bridge` with a fresh tree exactly as the Backrooms mod does and prints the filled tree (`bridgetest noise` toggles a listener that logs every `modernarsenal:noise` event to the server log and the caller's chat). `noisetest` pushes one noise event at the position through the same functions the real shot and explosion code call (`BridgeNoise.PushShot` / `PushExplosion`): the gun id defaults to `m4a1` (`gun` = m4a1), `suppressed` fits the suppressor first; entityId is 0 from the console or the caller's entity id. The reply prints the pushed fields. Contract: `docs/API_NOTES.md`, "Modern Arsenal bridge for other mods". Covered by `tests/ModernArsenal.Tests/BridgeV07Tests.cs`; the boot test requires the `bridge self-test OK` and `noise self-test OK` log lines.

Developer / tuning commands (client chat):

- `.mavm` - live-tune the CoD-style first-person view model of the held gun (in memory): `.mavm hip x y z [roll yaw pitch]`, `.mavm sprint ...`, `.mavm ads dist`, `.mavm sight h`, `.mavm kick back pitch roll`, `.mavm scale s`, `.mavm fov hip [ads]`, `.mavm play <clip> [seconds]`, `.mavm hands on|off`. It prints the JSON to paste into `assets/modernarsenal/config/viewmodel.json` (`guns.<id>`). `.mavm legacy ads|kick|dip ...` tunes the old transform offsets that are only used in immersive first-person mode. Details: [`docs/reports/viewmodel.md`](reports/viewmodel.md).
- `.tfedit` - vanilla transform editor, for tuning `guiTransform`, `tpHandTransform` and `groundTransform` of any item. The preferred way to change a gun's pose is the pose table in `tools/shapepreview/derive-transforms.js` (see "Item transforms").
- `/matripod emplaced|ground [man]` and `/matripod leave` (server, `gamemode`) build a tripod test position 2 blocks ahead with a loaded M249; `/maholster equip|sling|holster|press|clear` (only registered with `MA_AUTOSHOT`) stages the sling and holster for screenshots. Dev-only, see `docs/reports/v06-tripod.md` and `v06-holster.md`.
- `.magore` - gore debugging (`level 0|1|2`, `stats`, `clear`, `spray <fluid>`; see `docs/reports/gore-w1.md`).

## Test menu

An in-game test / cheat menu for trying the mod quickly. Open it with **F8** (rebindable in Settings > Controls) or the chat command `/arsenal menu`. It needs the `gamemode` privilege (same as `/arsenal kit` and `/giveitem`); the server checks it on every action, so it is safe in multiplayer. `TestMenuMode` (server config) decides who may open it; the pre-release default is "Always".

| Tab | What it does |
|---|---|
| Weapons | Click a gun: it comes loaded, plus 2 stacks of its ammo. Buttons: give all guns, refill the held gun (full magazine, unjam, full durability), max ammo for the held gun (up to 8 stacks that fit). |
| Ammo & explosives | Every load, frag and flash grenades: click = one stack, shift-click = 4 stacks. |
| Attachments & gear | All attachments, gun kit, gunsmith bench, linen sack. Buttons: equip bags (fills empty bag slots), give full kit (same as `/arsenal kit`). |
| Gun parts | Every gun part variant (barrels, receivers, mechanism, launch tube, stock, grip, lens; iron and steel) and rusted parts. Click = one stack, placed in the backpack. |
| Misc | Handloading items (spent cases, hulls, primers, priming compound, black powder, crude and iron reloading press, bullet mould, case dies), the 14 rusted guns and the gun rack. |
| Targets & creatures | **Target dummy**, steel / gel / melon targets and a **creature spawner** (drifters of every tier, locusts, bowtorn, shivers, bell, wolf, hyena, bears, boar, deer, ... only codes that exist in the game). Options: count (1/3/5/10), distance in front of you (5/10/20/40 m), behaviour mode. "Clear spawned" removes everything the menu spawned. |
| Utilities | Infinite ammo, no durability loss, god mode (per player, in memory only), time: day / night, clear weather, and the **Sound test** button (see [Sound test](#sound-test)). |

**Target dummy** (`modernarsenal:targetdummy`): a wooden dummy with a bullseye torso that never moves, cannot be knocked back and never dies. Every hit (guns, rockets, grenades, melee) shows a rising damage number above it (headshots in red with a HEADSHOT tag, using the same rule as the gun code), and a stats line above its head: last hit, total of the last 5 s, DPS. Sneak + right-click with an empty hand removes it.

**Creature modes** (stored on the entity, survive save/load, work in multiplayer):

- *Inert*: no AI at all, does not move, can still be killed.
- *Passive*: vanilla AI, but never targets players.
- *Normal*: untouched vanilla behaviour.
- *Aggressive*: goes for the player who spawned it (and re-targets if it loses aggro). Vanilla creatures ignore creative/spectator players and obey the world `creatureHostility` setting, so use survival mode (plus god mode) for this.

Details and the in-game checklist: [`docs/reports/testmenu.md`](reports/testmenu.md). The dummy assets are generated by `node tools/testmenu/gen-dummy.js`.

## Sound test

An in-game tool to listen to every sound of the mod in context, rate it, write notes and tune each sound's volume live; the saved volumes are meant to be baked into the defaults later (`docs/reports/v052-soundtest.md`). Dev / tester tool: it is available exactly where the test menu is (`TestMenuGate`, config `TestMenuMode`, the `gamemode` privilege), and a player who never opens it hears the shipped volumes.

**Use**
1. Press **K** (rebindable) or click "Sound test" on the Utilities tab of the F8 test menu. The panel opens and a session starts.
2. Click a test in the left list (38 tests: one per gun, launchers, grenades, suppressed shots, clicks and jams, bayonet, gore and targets, bullet flight, distant shots, bench, holster / sling / rack / tripod). "Equip and set up on select" (default on) overwrites hotbar slots 1..N with the test's loadout (the gun loaded full, its ammo, grenades ...; the rest of the inventory is left alone, works in creative and survival) and builds its setup (a target dummy, inert creatures, steel / gel / melon targets a few metres ahead; your own earlier test spawns are removed). "Equip" and "Set up targets" do it by hand; "Infinite ammo" is the F8 toggle.
3. Per sound: click its name to select it, drag its slider (0 to 300 %, shown with dB), "Play" previews it at the chosen distance (at the player, 10, 30 or 100 m ahead, positional with the sound's range). "Apply tuned volumes" switches the gains on and off while you test. A row of ten vanilla sounds (anvil, three explosions, tool break, tree fall, bow, arrow, wolf, thunder) plays at the same distance for comparison.
4. Per test: loudness felt (-3 too quiet .. 0 right .. +3 too loud), quality 1 to 5, notes, "Mark done". Everything autosaves on every change.
5. Close the panel (K or Esc) and play: a strip at the top shows `Sound test 7/38 - M1911 (.45 ACP)` and `> weapon/m1911-fire 110 % (+0.8 dB)` with the bound keys. While a session is active (panel closed) **[** / **]** lower / raise the selected sound by 10 %, **\** selects the next sound of the test, **;** / **'** go to the previous / next test (and equip it). All six keys are rebindable under "Modern Arsenal: sound test ..." in Settings > Controls; the five HUD keys act only while a session runs and pass through otherwise. "End session" (panel) stops it.

**Gains** (`Shared/SoundTuning.cs`): a table from a sound's base key (`weapon/m1911-fire`, numbered variants count as one, other domains keep theirs: `game:block/planks`) to a factor, applied in `SoundUtil.PlayAt` / `PlayUi`, the explosion helper, the view-model (reload keyframe) sounds, the looped / relative sounds (rocket loop, tinnitus, ear ring) and every direct `PlaySoundAt` call site (gore gib, steel target, bench, holster, gun rack, tripod, dummy). The factor is 1 unless a session is active and "apply tuned" is on. The table is process-wide: in singleplayer the integrated server shares it, so sounds the server plays are tuned too; in multiplayer only sounds played by the local client are affected (the server keeps the shipped volumes).

**Data**: `ModConfig/modernarsenal-soundtest.json` (per test: `Rating`, `Loudness`, `Notes`, `Done`; per sound: `Gains` factor; plus `Saved` and `ModVersion`). `node tools/soundsrc/soundtest-report.js <file> [--out report.md]` prints a Markdown report (tests, ratings, notes, tuned sounds in % and dB grouped by loudness class from `tools/soundsrc/loudness.js`) and proposes concrete default changes (a class target, a per-file target or a call-site volume). It changes nothing.

**Code**: catalog (`Debug/SoundTestCatalog.cs`: tests with loadout, setup and sound keys; the unit test `SoundTestCatalogTests` requires every file under `sounds/**` to be covered or listed in `Excluded` with a reason), server ops `SoundTestEquip` / `SoundTestSetup` (`TestMenuServer.cs`, gated like every test-menu op, targets limited to a whitelist), client session `Debug/Client/SoundTestClient.cs` (hotkeys, autosave, preview, HUD strip), panel `GuiDialogSoundTest.cs` + `GuiElementTestList.cs`, strings `docs/lang-keys-v052-soundtest.json`. In-game check with AutoShot: `powershell -File tools/shapepreview/autoshot/v052-soundtest-run.ps1 -Size 1280x720` (shot keys `"ui": "soundtest:N"`, `"soundtest-hud:N"`, `"soundtest-act:preview|nudge+|nudge-|sound|next|end"`; the screenshots and log lines are in the report).

## Release pipeline and tests

```powershell
powershell -File tools/release.ps1 -DryRun            # print the steps, run nothing
powershell -File tools/release.ps1 -Check             # read-only: staleness checks, validators, unit tests, Release build + zip, boot test
powershell -File tools/release.ps1                    # FULL: every data generator in dependency order, then the same checks
powershell -File tools/release.ps1 -Models -Textures  # also the shape and texture generators (what a release run uses)
powershell -File tools/release.ps1 -Sounds            # also the sound generators (process.js only when $env:SOUNDDL points at the downloads)
```

`release.ps1` stops at the first failing step (named in the output), exits 1 and prints a PASS/FAIL table; switches `-SkipGen -SkipTests -SkipBoot -Install -ExtraMods <folder|zips>`. The full run REWRITES item JSON and config files, so do not run it while art work is mid-edit; use `-Check`. The generators are deterministic: on a clean tree a full run leaves no diff. (On Windows `git status` may still list generated files whose bytes did not change, because of the line-ending conversion; `git add -u` clears them without staging any change.)

Steps, in order (the script header has the rationale):

1. `-Textures`, palette tiles first: `tools/texgen/gen.js`, `tools/texgen/gen-v06g.js`. Every model generator colours its detail atlases from `textures/item/gun/mat/*.png`, so the tiles must exist before the models (with the tiles after the models, a palette change took a second full run to settle).
2. `-Models`: `tools/modelgen/gen-a.js`, `gen-b.js`, `tools/modelgen-misc.js`, `tools/modelgen/gen-v07-bridge.js` (corroded ammo shapes), `modelgen-rack.js`, `modelgen-bayonet.js`, `modelgen/gen-v06g.js`, `modelgen/gen-arms.js`, `tools/testmenu/gen-dummy.js`, `tools/gore/gen-chunks.js`.
3. `-Textures`, the rest (rust and camo read the models' detail atlases): `tools/texgen-misc.js`, `texgen/ammo-types.js` (recoloured ammo tips, hulls and worn cases; reads texgen-misc's base textures), `texgen/gen-v07-bridge.js` (corroded ammo textures; reads those), `texgen/gen-killmarker.js`, `texgen/rust.js`, `texgen/camo.js`, `texgen/arms.js`, `tools/shapepreview/fxgen.js`, `tools/gore/gen-decals.js`, `gen-flecks.js`.
4. `-Sounds`: `tools/gore/gen-sounds.js`, `tools/ballistics/gen-sounds.js` (bullet crack, whiz, ricochet), `tools/ballistics/gen-bayonet-sounds.js`, `tools/soundsrc/process.js --docs` (only with the downloads), `tools/soundgen/gen-hearing.js` (distant gunshots, ear ring), `tools/soundsrc/loudness.js --apply`. Every sound encoder runs ffmpeg with `+bitexact`, so a re-run without recipe changes leaves the oggs byte-identical; the two synthesizers delete their stale copies in `tools/soundsrc/loudness-orig/` so the loudness pass picks up the new masters.
5. Always: `gen-feedback.js`, `tools/gore/gen-targets.js`, `gen-partmaps.js`, `tools/shapepreview/v06g-viewmodel-seed.js --write`, `v06g-mech-clips.js` (both write `config/viewmodel.json`; derive-transforms reads `guns.<id>.sight` from it), `tools/tppose/gen-tppose.js --write`, `tools/shapepreview/derive-transforms.js --write`, `derive-anchors.js --write`, `ballistics-data.js`, `gen-v06-bayonet.js`, `gen.js` (which also runs `gen-v06-launchers.js`), `gen-rusted.js`, `gen-v07-bridge.js` (corroded rounds: items, pull-down recipes, handbook page 29, lang), `gen-showcase.js --merge-lang`, `gen-v06-audio.js`, `gen-v06-holster.js --merge-lang`, `gen-v06-tripod.js`, `gen-guide.js` (second pass, now with the rusted items), `gen-v06-smallwins.js`, `gen-v06-feedback.js`, `merge-lang.js`.
6. Validators: `tools/merge/validate-json.js`, `validate-refs.js` (with the z-fight check and `validate-shape-textures.js`), `validate-completeness.js`, `tools/lang/lang-coverage.js`, `check-guide-links.js`, `tools/datagen/test-ballistics.js`, `tools/soundsrc/loudness.js --check`.
7. `dotnet test tests/ModernArsenal.Tests`, `build.ps1`, `tools/merge/boot-test.ps1 -FailOnError`, then the zip path, size and changelog excerpt.

Not in the pipeline (run by hand when their input changes): `tools/soundgen/gen.js` (now only the tinnitus sound), `tools/docs/gen-readme-tables.js`, `tools/reliability/sweep.ps1` and `tools/mp/run-mp.ps1` (real-client checks, see "Reliability tools").

The v0.6 generators sit in the same chain: `gen-v06-bayonet.js` before `gen.js` (it merges its lang file), `gen-v06-launchers.js` (called from `gen.js`; the model generators `tools/modelgen/gen-v06-launchers.js` and `gen-v06-launchers-misc.js` are called from `gen-b.js` and `modelgen-misc.js`), `gen-v06-audio.js`, `gen-v06-holster.js --merge-lang` and `gen-v06-tripod.js` after `gen-showcase.js`, then `gen-guide.js`, then `gen-v06-smallwins.js` and `gen-v06-feedback.js`, `gen-v06g-guide.js` (the hunting page), then `merge-lang.js`. The 1915+ gun pack (v06g) feeds `gen.js` through `tools/datagen/gen-v06g.js` (guns 16 to 23, ammo texts, traders) and `ballistics-data.js` through `ballistics-data-v06g.js`; its shapes come from `tools/modelgen/gen-v06g.js` (`-Models`) and its palette tiles from `tools/texgen/gen-v06g.js` (`-Textures`). Its first-person data is written into `config/viewmodel.json` by `tools/shapepreview/v06g-viewmodel-seed.js --write` (sights, adsDist, poses) and `tools/shapepreview/v06g-mech-clips.js` (parts, pivots, action clips); `release.ps1` runs both before `gen-tppose` / `derive-transforms` (which reads `guns.<id>.sight` for the ADS transforms) and `derive-anchors.js --write`, and `release.ps1 -Check` runs their `--check`. **The full run is a fixed point**: two runs in a row leave no diff (checked in `docs/reports/v06p-integration.md`). Note the shared third-person pose groups: `gen-tppose` solves one animation per group (e.g. `hunt`: both Marlins, the Win 21 and the Garand), so changing one gun of a group legitimately changes the other guns' `tpHandTransform`, ADS values and `view.tp`; commit those with the change instead of reverting them as drift. The sound step also runs `tools/ballistics/gen-bayonet-sounds.js` and, before the loudness pass, `tools/soundgen/gen-hearing.js` (distant gunshots and the ear ring, derived from our own CC0 masters).

Checks in detail:
- `node tools/merge/validate-json.js`: JSON parse + recipe grid checks.
- `node tools/merge/validate-refs.js`: shapes, textures, sounds, lang keys, recipe item codes (own + vanilla), `viewmodel.json` clips/parts/sounds, shape texture keys and UVs (`validate-shape-textures.js`), and z-fighting (`tools/modelgen/zfight.js` on every shape; coplanar overlapping faces are errors). `node tools/modelgen/zfight.js ModernArsenal/assets/modernarsenal/shapes` runs the z-fight check on its own.
- `node tools/merge/validate-completeness.js [--json] [--strict]`: no dead ends (names/descriptions, source and use for every item, per-gun sounds and handbook, only real Ogg files under `sounds/`, orphan shapes/textures/sounds as warnings).
- `"C:/Program Files/dotnet/dotnet.exe" test tests/ModernArsenal.Tests`: xUnit tests of the pure logic (stats, jam formula, falloff, config clamping, attachment and restore rules, ammo and handloading, ballistics and the wall-then-body cases, precise hits, gore raycast, blast rules, rocket geometry, packet-size budgets). They reference the mod project and the game DLLs (`-p:VintageStoryPath=...`).
- `powershell -File tools/merge/boot-test.ps1 [-FailOnError] [-ExtraMods <folder|zips>]`: boots a headless server with a scratch data dir and the newest zip in `dist/`, prints the mod's log lines; `-ExtraMods` loads other mods next to ours (compatibility matrix: [COMPATIBILITY.md](COMPATIBILITY.md)).
- `node tools/soundsrc/loudness.js --measure|--apply|--check|--restore`: per-class loudness ladder (see [SOUNDS.md](SOUNDS.md)). Performance baseline: [PERFORMANCE.md](PERFORMANCE.md).

## Building and installing

Requirements: .NET SDK (net10.0), a Vintage Story 1.22.7 install (default `G:\Games\Vintagestory`, override with `-VintageStoryPath`), Node.js and ffmpeg for the generators. The build uses `"C:\Program Files\dotnet\dotnet.exe"` explicitly.

```powershell
powershell -File build.ps1                       # Release build -> dist\modernarsenal_<version>.zip
powershell -File build.ps1 -Install              # also copies the zip into %APPDATA%\VintagestoryData\Mods (older modernarsenal zips there are removed)
powershell -File build.ps1 -IncludePdb           # also ship ModernArsenal.pdb (line numbers in crash reports)
powershell -File build.ps1 -VintageStoryPath D:\Games\Vintagestory
```

The version comes from `ModernArsenal/modinfo.json`. The zip contains `modinfo.json`, `modicon.png`, the DLL, `assets/`, `CREDITS-SOUNDS.md`, `LICENSE` and `LICENSE-CONTENT` (the `.pdb` is left out unless you pass `-IncludePdb`, so a release zip carries no source paths). The build refuses any non-Ogg file under a `sounds/` folder (VS decodes every file there as Ogg).

## Asset generators (Node, no dependencies)

| Script | Output |
|---|---|
| `tools/datagen/gen.js` | item/block/entity JSON, recipes, lang (see "Where things come from") |
| `tools/datagen/ballistics-data.js`, `ammo-types.js`, `gen-handloading.js` | loads data, ammo types, handloading items and reload recipes (modules read by `gen.js`) |
| `tools/datagen/gen-rusted.js`, `gen-showcase.js`, `gen-feedback.js`, `gen-guide.js` | rusted guns, finishes + gun rack, client settings rows, handbook pages |
| `tools/datagen/gen-v06-holster.js` | sling and holster items, shapes, recipes, `config/holster.json`, `patches/holster-attachpoint.json`, handbook page 20 (preview: `tools/shapepreview/render-holster.js`) |
| `tools/datagen/gen-v06-launchers.js` (+ `tools/modelgen/gen-v06-launchers*.js`) | M79, M203, 40 mm rounds, the `grenade40` entity, loads, recipes, rusted M79, handbook page 21 |
| `tools/datagen/gen-v06-tripod.js` | M192 tripod block, shapes, recipe, handbook page 23 |
| `tools/datagen/gen-v06-bayonet.js`, `tools/modelgen-bayonet.js`, `tools/ballistics/gen-bayonet-sounds.js` | bayonet items, shapes, sounds, handbook page 24 |
| `tools/datagen/gen-v06-feedback.js` | handbook page 25 (shot feedback) |
| `tools/datagen/gen-v06-audio.js`, `tools/soundgen/gen-hearing.js` | handbook page 26; the distant gunshot variants and the ear-ring sound |
| `tools/datagen/v052-guns.json` | guns added after the pack (0.520: the Lewis gun), in the pack's row format; `gen-v06g.js` appends them to the pack rows, their model blocks live in `tools/modelgen/gen-v06g.js`, their clips in `v06g-mech-clips.js` (report: `docs/reports/v052-lewis.md`; in-game check: `tools/shapepreview/autoshot/v052-lewis-run.ps1`) |
| `tools/datagen/gen-v06g.js`, `gen-v06g-guide.js`, `ballistics-data-v06g.js` (+ `test-ballistics-v06g.js`), `tools/modelgen/gen-v06g.js`, `tools/texgen/gen-v06g.js`, `tools/shapepreview/v06g-mech-clips.js`, `v06g-viewmodel-seed.js` | the 1915+ gun pack: 8 guns, 12 loads in 4 calibers plus birdshot, recipes, traders, shapes, palette tiles, the hunting page 28, first-person poses and action clips |
| `tools/datagen/gen-v06-smallwins.js` (+ `creature-hp.json`) | boss list `config/bosses.json`, handbook page 27 "Shots to kill" (reads vanilla creature HP, a snapshot is kept for machines without the game) |
| `tools/modelgen/gen-a.js`, `gen-b.js` (+ `lib.js`, `conn.js`, `pg7.js`), `tools/modelgen-misc.js` | gun shapes (real dimensions, 2x resolution: 128 px detail atlases on a 64-unit UV space), mount points, per-gun detail atlases, misc shapes (attachments, parts, ammo, grenades, bench, rocket). The generators only rewrite the 6 mount-point keys and keep `transforms`/`holdAnimation`/`viewModel`/`view`, but the points move whenever the geometry changes, so re-run `derive-transforms.js --write`, `derive-anchors.js --write` and the merge afterwards, and check `guns.<id>.sight` / `parts` in `config/viewmodel.json`. |
| `tools/modelgen-rack.js` | gun rack shape and textures |
| `tools/modelgen/gen-arms.js`, `tools/texgen/arms.js` | first-person gloved arms: shape `shapes/entity/fparms.json`, rig `config/fparms.json`, textures `textures/entity/fparms/` (preview sheet in `tools/texgen/out/`; see `docs/reports/fp-arms.md`) |
| `tools/texgen/gen.js`, `tools/texgen-misc.js` | palette, GUI and bench textures, misc item detail textures, mod icon (palette contact sheet in `tools/texgen/out/`) |
| `tools/texgen/rust.js`, `camo.js` (+ `camo-defs.js`, `camo-regions.js`) | rust variants, camo finishes |
| `tools/texgen/ammo-types.js`, `gen-killmarker.js` | special ammo / case wear textures, kill marker |
| `tools/shapepreview/fxgen.js` | muzzle-flash sprite atlas |
| `tools/gore/gen-chunks.js`, `gen-decals.js [--sheets]`, `gen-flecks.js`, `gen-targets.js`, `gen-partmaps.js [--check]`, `gen-sounds.js` | gib chunks, decal atlas + index, gun/lens blood flecks, steel/gel/melon targets, creature part maps (vanilla families in `partmaps-families.js`; `partmaps-backrooms.js` adds maps for the creatures of a separate mod, used only when that mod is installed), gore sounds. Contact sheets go to `tools/gore/out/`; `preview-sets.js` crops atlas tiles for previews. |
| `tools/testmenu/gen-dummy.js` | target dummy shape + 4 procedural textures (`shapes/entity/targetdummy.json`, `textures/entity/targetdummy/`) |
| `tools/soundsrc/process.js` (+ `sources.js`, `recipes.js`, `fetch.sh`, `docs.js`, `onsets.js`) | the sourced weapon sounds, edited from CC0 / CC BY recordings that `fetch.sh` downloads (never in the repo); `--docs` rewrites `CREDITS-SOUNDS.md` and the table in `docs/SOUNDS.md`. `loudness.js` sets the loudness ladder from the pristine masters in `tools/soundsrc/loudness-orig/`. See [SOUNDS.md](SOUNDS.md). |
| `tools/ballistics/gen-sounds.js`, `tools/soundgen/gen.js`, `gen-feedback.js` | synthesized bullet flight sounds; tinnitus; kill-confirm and headshot tones |
| `tools/shapepreview/derive-transforms.js` | derives every item transform (gun gui/hand/ground, hold animation, ADS view model, FX frames; misc items) from the VS render math and writes `config/mountpoints/*.json` + `docs/transforms-misc.json` (`--write`) |
| `tools/shapepreview/derive-anchors.js` | derives every gun's (and grenade's) hand anchors from named shape elements into `config/viewmodel.json` `guns.<id>.anchors` (`--write`); re-run after any gun model change; an anchor spec may carry `ads` / `sprint` overrides, written as per-pose variants `anchors.<name>.ads` / `.sprint` = { pos, x, y } that the hand blends to with the ADS / sprint weight (v051-hands3, `docs/reports/v051-hands3.md`) |
| `tools/merge/merge-transforms.js` | merges gun/misc transforms, hold animation, ADS view model and shape texture maps into the item JSON (idempotent; run by `gen.js`) |
| `tools/tppose/gen-tppose.js` | third-person poses (see "Item transforms") |

Previews (write only to `tools/**/out/`):

| Script | Output |
|---|---|
| `tools/shapepreview/emu-render.js` | renders items the way VS does (GUI slot, first person, third person, ground) into `tools/shapepreview/out/emu/` (`vanilla`, `mod`, `gunsheet`, `sheet`, `derived`) |
| `tools/shapepreview/viewmodel-emu.js` | renders the first-person view model (hip, ADS, sprint, kick, reload keyframes; `--att reddot,extmag` for attachments; `sheet` for all guns) from `config/viewmodel.json` with the same math as the C# renderer, into `tools/shapepreview/out/vm/`; `arms <gun...> [--outfit field\|navy\|tan\|short] [--only <regex>]` renders the arms with debug cameras and hand close-ups |
| `tools/shapepreview/wrist-audit.js`, `wrist-search.js`, `wrist-sheet.js` | first-person support-hand check: left wrist bend (hip / ADS / sprint / every clip phase), stretch, reach gap, ADS sight-picture pixels and fingertip clearance (`--derive` checks derive-anchors.js before `--write`); grid search of a hand frame; emulator sheets of candidate frames (see `docs/reports/v051-hands2.md`) |
| `tools/shapepreview/pose-search.js`, `variant-sheet.js`, `near-clip.js`, `shell-search.js` | v051-hands3: grid search of a per-pose (ADS / sprint) hand-anchor variant (bend in the pose and half-way into it, the cycle clip at ADS, sight-window / right-glove pixels, fingertip clearance, how far the hand turns from its hip anchor); emulator sheet of variants with close-ups in the pose; near-plane clipping check (cut length of every solid crossing the camera near plane inside the frustum, ZNear from the world FOV and ADS zoom as in VintagestoryLib); search of a loading hand that keeps the loose round visible |
| `tools/tppose/render.js` | emulator previews of the third-person poses |
| `tools/shapepreview/render.js` | orthographic PNG previews of a shape |
| `tools/proportion/overlay.js <ref> [--live]` | proportion check: a side-view reference photo scaled to the gun's real length with the model's side silhouette and a 1 u grid on top, into `tools/proportion/out/` (git-ignored). Photos stay outside the repo (`REFDIR`); the pack guns' photo registrations are in `tools/proportion/refs-v06p.json` (`align: "butt"`, `tilt` / `bty`; env `BASEDIR`, `GL`, `DY`). See `docs/reports/v06p-models-a.md` to `-c.md`. |
| `tools/shapepreview/pistol-hands.js` | check: every pistol's firing hand at the hip and sprint poses lands on the M1911A1's (exit 1 above 0.1 cm; `categories.pistol.hipAlign`, see `docs/reports/v06p-pistols.md`); run it after any pistol model or anchor change |

## Item transforms

Item transforms are not hand-guessed: `tools/shapepreview/vsemu.js` reimplements the matrix math VS 1.22.7 uses for item rendering (GUI slot, first-person and third-person held item including the seraph's animated RightHand attachment point, and dropped items; it was written from the decompiled render code in the local `docs/reference/`). It reproduces vanilla items (spear, knife, bow, pickaxe...) as they look in game. `derive-transforms.js` inverts that math: you describe the pose (grip in the hand, muzzle forward, size) and it computes the exact JSON values.

- GUI: VS draws items in a Y-down orthographic view without the X flip it gives blocks, so item icons need a ~180 degree X rotation to be upright.
- Hand: first and third person both use `tpHandTransform`. Guns are held with code-driven player animations, not with `heldRightReadyAnimation`/`heldTpIdleAnimation`, because vanilla stops those whenever LMB or RMB is down, which would drop the gun while firing or aiming.
- Third-person poses (two-handed, shouldered): `tools/tppose/gen-tppose.js` solves arm IK on the seraph skeleton for per-category pose tables (hold = low ready, aim (also while firing), sprint carry, reload with the left hand at the magwell) and writes `patches/player-tppose.json` (additive JSON patch: keyframed animations `ma-<state>-<group>` into `game:shapes/entity/humanoid/seraph-faceless.json`, metadata into `game:entities/humanoid/player.json`) plus `tools/tppose/tppose.json` (per-gun `tpHandTransform`, animation codes). The `-fp` variants put the gun where the old lantern pose put it in first person (rusted guns, legacy path). `attributes.firearm.{hold,aim,sprint,reload}Animation` select them; `TpPose` (C#) picks one at a time on the server (synced) and on the own client. `TpAimFollow` bends the upper torso with the look pitch in third person. Details: [`docs/reports/tp-pose.md`](reports/tp-pose.md).
- Workflow: edit the pose tables (`GROUPS`/`LONG` in `tools/tppose/gen-tppose.js`, `CAT`/`MISC` in `derive-transforms.js`), then `node tools/tppose/gen-tppose.js --write`, `node tools/tppose/render.js m4a1,m1911,rpg7` (emulator preview), `node tools/shapepreview/derive-transforms.js --write`, `node tools/datagen/gen.js` (runs the merge), `node tools/datagen/gen-rusted.js`, `node tools/datagen/gen-showcase.js`; in game: `node tools/tppose/shots.js <list> <dir>` + `autoshot/run.ps1`.

## Known limitations (technical)

- Models and textures are procedurally generated (stylised, not hand-modelled); the sounds are edited real recordings (see `ModernArsenal/CREDITS-SOUNDS.md`). Replace any file in place (same name) with hand-made art.
- Item transforms, ADS poses and muzzle-effect positions are computed from the VS render math (see "Item transforms"), checked in the emulator and in game with AutoShot; small adjustments may still be wanted (`.mavm` / `.tfedit`, or the pose tables).
- The first-person gun is drawn by the mod's own view-model renderer (see `docs/reports/viewmodel.md`); third person still uses `tpHandTransform`. While a gun is held in first person the vanilla first-person hands are hidden through the `hideFpHands` client setting (restored when you put the gun away, also after a crash), so off-hand items are not drawn in first person while a gun is held (`KeepFpHands` keeps them). Immersive first-person mode keeps the old vanilla held-item path.
- Tactical reloads (rounds left in the magazine) take 80 % of the reload time (`tacticalReloadMult`); empty reloads take the full time and include the charge.
- Other players hear the single `reload-<category>` sound for your reloads; only you hear the per-keyframe component sounds.
- Third-person poses are per category (the left hand is solved for the category's average handguard, within 1-3.5 cm per gun). Another mod that replaces the player shape removes them: guns then fall back to the vanilla one-handed lantern pose (one warning in the log).
- The audio muffle after a flashbang or a strong ear ring (`Audio/HearingClient.cs`) low-passes the engine's playing sounds through reflection on the internal `ClientMain.ActiveSounds`; the engine shares one OpenAL filter, so the muffle is on or off, not graded, and it disables itself with one log line if the field is renamed. The cook countdown is shown by `GrenadeCookHud`.
- ADS zoom works by changing the persisted `fieldOfView` setting; the original value is restored on every exit path and after a crash on next start.
- The muzzle flash is a sprite plus particles and a short dynamic light (`MuzzleLights.cs`).

## In-game screenshot harness (AutoShot, dev only)

Automated screenshots from the **real client**, used for the visual polish passes (`docs/reports/visual-loop.md`), the feature checks of every workstream and the ModDB gallery. Code: `ModernArsenal/src/Debug/Client/AutoShot.cs` (mod system + server half; `AutoShotBallistics.cs` and `AutoShotStaging.cs` add the ballistics scenes and the release-shot staging commands) and `AutoShotRunner.cs` (client script), tools in `tools/shapepreview/autoshot/`.

**Inert for players.** The `AutoShotSystem` mod system only loads when the environment variable `MA_AUTOSHOT` is set to a shot list path (`ShouldLoad` returns false otherwise), and every view-model override it uses lives in `Firearms/Client/ViewModel/VmDebug.cs`, which is off (`Enabled = false`) unless the harness turns it on.

**Run it**
```powershell
$T = "$env:TEMP\ma"          # any scratch folder
node tools/shapepreview/autoshot/make-shotlist.js $T\list.json $T\shots\r1 quick          # presets: full, quick, anim, fire, lighting, tp, icons, att; optional gun filter "m4a1,ak47"
powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath $T\vsclient -ShotList $T\list.json
node tools/shapepreview/autoshot/sheet.js $T\shots\r1 $T\sheets\m4a1.png "^m4a1_(hip|ads|sprint)" 3    # contact sheet (ffmpeg)
node tools/shapepreview/autoshot/sheet.js $T\shots\r1 $T\gif\m4a1-adsin.gif "^m4a1_adsin_s" --gif 25   # GIF from a sequence
powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath $T\vsclient -Cleanup                       # delete the login copy
```
Other shot lists: `autoshot/arms-shots.js` (first-person arms), `autoshot/make-ammo-shotlist.js` (ammo icons, handbook pages), `tools/tppose/shots.js` (third-person poses), `tools/ballistics/make-shots.js` (drop, penetration, ricochet, shotgun patterns), `tools/gore/make-shots-w4.js` (targets), `tools/moddb/shots.js` (release screenshots, below).

`run.ps1` (switches `-BuildTag`, `-SkipBuild`, `-PackOnly`, `-ExtraMods`, `-PlayStyle`, `-TimeoutMinutes`, `-Cleanup`):
- builds into `bin/<tag>` / `obj/<tag>` (default `visual`, never `dist/`) and packs its own zip into `<DataPath>\Mods` (that folder holds only the dev zip and any `-ExtraMods`);
- copies **only** `%APPDATA%\VintagestoryData\clientsettings.json` into the scratch data path (the client needs the login session), then `prep-settings.js` rewrites the copy: `modPaths` = the game's own `Mods` + the scratch mods folder (your real Mods folder, which may contain an installed copy of the mod, is never loaded), 1600x900 windowed, FOV 70, all sound volumes 0, `pauseGameOnLostFocus` off, a clean HUD (`MA_GFX=high` and `MA_SCREEN` select release graphics and the window size). Nothing under `%APPDATA%\VintagestoryData` is modified; `-Cleanup` deletes the copy;
- lists other running Vintage Story processes and never touches them; it starts `Vintagestory.exe --dataPath <scratch> --openWorld autoshot` (a superflat creative world, created on first use), waits for the game to quit, and only kills its own instance on timeout.
- Only one client at a time: scripts that run it in a loop take the lock folder `%TEMP%\ma-autoshot.lock` first.

**What the harness does in game**
- Waits until the world is loaded, confirms the character creation dialog of a fresh world, keeps the game unpaused (the window may be in the background), sets clear weather and stops time.
- Commands go to the in-process server through a queue (`AutoShotServer.Queue`), not through chat, so nothing appears in the HUD: `/mashot scene day|wall|shade|cave` (builds and teleports: open field, a chalk backdrop wall, the wall with a roof for shade, a closed granite room lit by one torch), `/mashot give <gun> <ammo> <att,att> <slot>`, `/mashot hotbar <guns...>`, `/mashot drop <gun>`, `/mashot clear`, `wear`, `skin`, `spawn`, `setblock`, `fill`, `blast`, `turn`, the ballistics scenes (`range`, `zero`, `trail`) and the staging commands (`goto`, `rack`, `bench`, `grid`, `fly`, ...), plus vanilla `/time set <word>`, `/time stop`, `/weather ...`. The full list is the switch in `AutoShot.cs`.
- Per shot: camera yaw/pitch (held every frame), camera mode (`fp`, `tp`, `tpfront`, `tpside` through `PlayerCamera.CycleMode` and `CameraOffset`), HUD on/off, and the state through `VmDebug`: ADS (RMB), sprint, crouch, bob phase/amplitude, a frozen recoil displacement, a clip frozen at a normalized time (`clipT`, deterministic, no sounds), live sequences (`seq`, e.g. the ADS transition), fired frames (`fire`, LMB for one frame; muzzle flash and light), inspect, aiming at an entity part (`aimAt`, `aimEntity`).
- Capture: in `EnumRenderStage.Done` (after the final composition, with the HUD) through `ClientPlatform.GrabScreenshot`; the PNG is encoded on a worker thread so live sequences are not slowed down. Everything is logged to `<shots>/autoshot.log` (and the client log); a watchdog quits after `timeoutMinutes`. At the end it writes `<shots>/DONE` and closes the window like the close button (soft exit, the world is saved).

Shot list format: see the class comment of `AutoShotRunner` and `make-shotlist.js`.

## Reliability tools (crash sweeps and the two-player test, v0.6)

Gun mods die of crashes and multiplayer desync, so there are two re-runnable checks (results and history: `docs/reports/v06-reliability.md`). Both use the real client through AutoShot, a scratch data path, and the AutoShot lock; run them on every merged build.

- **Handbook / tooltip sweep**: `powershell -File tools/reliability/sweep.ps1 [-What handbook|tooltips|both] [-SkipBuild]`. The runner (`AutoShotRunner.Sweep.cs`, shot key `"sweep": "handbook"|"tooltips"`) opens EVERY handbook page of the mod domain through the dialog's own `OpenDetailPageFor`, waits 4 frames (grid recipes, "also found / sold by" sections render), and renders every creative-inventory tooltip; it records exceptions and Error/Fatal/Warning log lines per page into `sweep-*.json`. `tools/reliability/summarize-sweep.js` prints PASS/FAIL (exit code 1 on failure; a hard crash leaves no `DONE` file and the last "[n/m] page" line of `autoshot.log` names the culprit). A vanilla NullReferenceException in `GuiScreenRunningGame.RenderToPrimary` after DONE is the harness's soft exit and is ignored by the summary.
- **Two-player multiplayer test**: `powershell -File tools/mp/run-mp.ps1 [-SkipBuild]`. Starts a scratch dedicated server (`VerifyPlayerAuth false`, `DefaultRoleCode admin`, PvP on, superflat world, the dev zip with `MA_AUTOSHOT` set so `/mashot` exists) and two real clients under two identities (`run.ps1 -PlayerName -PlayerUid -Window`). Clients are started with `--openWorld`, **never `--connect`**: a second client started with `--connect` forwards the address through a machine-wide named pipe to the client that is already running (it would also hijack your own game) and exits. Instead the shot list key `"mp"."hop"` makes the runner leave its tiny singleplayer world and join the server from inside (`MpHopOnce`). A changed playeruid fails the online session check, so the auth server is made unreachable for that client process only (dead HTTPS proxy: the client starts offline). Client script: `AutoShotRunner.Mp.cs`: both fire, ADS, reload, shoot each other (PvP, one round each), throw grenades, a block of malformed packets against every client-to-server handler, then client B is killed during a grenade cook and during a reload and logs in a third time. `tools/mp/summarize-mp.js` prints the CHECK lines of every client plus the error/warning lines of the server and client logs (every error or warning counts: the hop leaves the singleplayer world through `DestroyGameSession` like the escape menu, so the second session in the same process starts clean; setting `exitToMainMenu` directly skips `ClientMain.Dispose` and leaks the first session's patched assets, hotkeys and mesh recycler). Holds the AutoShot lock for both clients together; runs take about 10 minutes.

## ModDB page and release screenshots (`tools/moddb`)

- `docs/moddb-description.html` is the ModDB page. It is **edited by hand** (paste it into the ModDB editor's HTML view); no tool rewrites its text. Its images load from `raw.githubusercontent.com/<repo>/main/docs/moddb/img/`, so they must be pushed before the page goes live.
- `node tools/moddb/gen-description.js` is a checker and preview tool: it checks the version strings against `modinfo.json`, the image files and the links, and writes a local preview (`tools/moddb/out/preview.html`) that shows the page with the local images. `--write` also updates the version strings; `--repo owner/Name` retargets every GitHub link and image URL (implies `--write`). Up to 0.500.0-pre.1 it generated the whole page.
- Screenshots: `make-world.ps1 -DataPath <scratch>` creates the fixed-seed survival world (seed 421337) with the dedicated server; `scout.js` makes aerial scouting shot lists; `shots.js <out.json> <shotsDir> <set>` makes the shot lists of the gallery (sets and the order they were shot in: see its header); `run-shots.ps1 -ShotList <list>` runs one through AutoShot with release graphics inside the AutoShot lock. `picks.json` names the captures used and their crops; `finish.js` turns them into `docs/moddb/img/*.jpg`.
- Cover art: `cover.js --src <screenshot>` builds `docs/cover/cover-1440.png`, `cover-480.png` (the ModDB logo) and `banner-1920x1080.png` with ffmpeg (`ttf.js` reads the font metrics for the title).
- `MODDB.md` (repo root) is a short summary of the page for GitHub readers.

## Versioning rule (modinfo)

`version` is the mod version (semver; pre-releases as `0.500.0-pre.N`). `networkVersion` is what the game compares between server and client: **bump it only when a packet, a synced config field or another protocol detail changes**, so patch releases that only touch data or client visuals do not force everybody to update. 0.500.0-pre.1 set both to `0.500.0-pre.1` (new ballistics packets and synced config). 0.600.0-pre.1 sets both to `0.600.0-pre.1`; `networkVersion` changed once for all of 0.6 (holster channel, bayonet action, sound packet members, synced config blocks) and `build.ps1` names the zip `modernarsenal_<version>.zip` from `version`. `website` is left out until the ModDB page exists. `dependencies.game` stays `1.22.7` (the version everything is tested on).
