# Modern Arsenal: development notes

Developer and tooling documentation. The player-facing description lives in the [README](../README.md); the design spec is [DESIGN.md](DESIGN.md), review and agent reports are in [reports/](reports/).

## Where things come from (source of truth)

- `tools/datagen/gen.js` generates the item, block, entity and recipe JSON and `lang/en.json` (it merges `docs/lang-keys-*.json`, which hold the code-side UI strings, through the shared `tools/datagen/merge-lang.js`; it then calls `gen-guide.js` and finally runs `tools/merge/merge-transforms.js`). Change numbers, recipes, storage and text there, never in the generated JSON.
- **Lang-only merge (`node tools/datagen/merge-lang.js`)**: merges every `docs/lang-keys-*.json` into `lang/en.json` and touches nothing else, so it is safe to run while art or other generators are busy. Normal files are additive (they add missing keys and never change an existing value); the override files `lang-keys-guide.json` and `lang-keys-polish.json` replace values. Two normal files defining one key differently is an error. `--check` writes nothing and exits 1 when `en.json` is stale. Running it twice gives no diff. New strings from code go into a `docs/lang-keys-<area>.json`; then run this tool.
- **Handbook guide, extraSections and hotkey names (`node tools/datagen/gen-guide.js`)**: writes the guide pages `config/handbook/00-modernarsenal.json` and `10..16-*.json`, the extraSections patch `patches/handbook-extra.json` (ammo links, attachment slots, "also found", "sold by"; derived from the item JSON and `patches/traders.json`) and `docs/lang-keys-guide.json`, then runs the lang merge. It never rewrites item JSON. The rusted, finishes and targets pages come from `gen-rusted.js`, `gen-showcase.js` and `tools/gore/gen-targets.js`; their titles get the `Modern Arsenal NN:` numbering from `lang-keys-guide.json`.
- **Translations**: `lang/<code>.json` (de, fr, es, ru, pt-br, pl, zh-cn) are hand-maintained, not generated. Guide: [TRANSLATING.md](TRANSLATING.md); checker: `node tools/lang/lang-coverage.js`.
- Transforms, hold animations and view-model offsets come from `tools/shapepreview/derive-transforms.js` (mount points in `config/mountpoints/`); shapes, textures and sounds have their own generators (below). `config/viewmodel.json` is tuned with `.mavm`.
- Hand-written (not generated): `patches/creativetabs.json`, `patches/traders.json`, the `src/` C# code, `modinfo.json`.
- Storage data (ground storage, tool rack, shelf, display case) is computed by `storage()` in `gen.js` from each shape's bounding box. Those transforms are a best effort: tune them in game with `.tfedit` and move the final numbers into `gen.js` (see `docs/reports/data-fixes.md` for the checklist).
- Trader patches (`patches/traders.json`) add rows to the vanilla `game:config/tradelists/trader-{survivalgoods,commodities,treasurehunter}.json`. Prices are per stack in gears (vanilla: 8 tin bronze arrows 2, bronze pickaxe 11, steel ingot buys at 3).
- Handbook: eleven numbered guide pages (`modernarsenal-guide`, `-controls`, `-ammo`, `-bench`, `-wear`, `-explosives`, `-gore`, `-rusted`, `-showcase`, `-targets`, `-server`) plus `attributes.handbook.groupBy` on ammo, parts, grenades and attachments so the handbook shows one entry per family. Hotkeys in the text are live `<hk>` tags (codes in `FirearmClient.cs`), item links are `<a href="handbook://item-modernarsenal:<code>">`.

## Config and commands

`src/Config/ArsenalConfig.cs` loads `ModConfig/modernarsenal.json`, re-saves it after every successful load (new options appear in old files; a file that fails to parse is never overwritten) and syncs it to clients. `/arsenal reloadconfig` (privilege `controlserver`, also from the server console) reloads, re-applies `DisabledGuns` (the guns' grid recipes are disabled server side) and re-syncs. Rocket numbers are read from `entities/rocket.json` `attributes` (`directDamage`, `blastDamage`, `blastInjureRadius`, `blastDestructionRadius`) and scaled by `GlobalDamageMult` / `ExplosionDamageMult`.

## Rusted guns (ruin loot and restoration)

`node tools/texgen/rust.js` writes the rust variants of the gun palette and detail atlases (`textures/item/gun/rust/`); then `node tools/datagen/gen-rusted.js` (run after `gen.js`) writes `itemtypes/rustedgun/*.json`, `itemtypes/rustedpart.json`, `config/rustedloot.json`, `patches/lootvessel.json`, the second handbook page and `docs/lang-keys-rusted.json` (`gen.js` merges it into `en.json`; `node tools/datagen/merge-lang-rusted.js` merges it on its own). Design, loot weights and test checklist: [`docs/reports/feature-rusted.md`](reports/feature-rusted.md).

## Finishes (camo) and gun racks

`node tools/texgen/camo.js` writes the camo textures (`textures/item/gun/camo/<finish>/`, 8 finishes defined in `tools/texgen/camo-defs.js`; it finds the polymer/wood/paint regions of every detail atlas by running the shape generators in a sandbox, `tools/texgen/camo-regions.js`, nothing is written to the shapes). `node tools/datagen/gen-showcase.js [--merge-lang]` writes `blocktypes/gunrack.json`, its recipe, `config/camo.json` (finishes + costs, read by `Shared/CamoUtil.cs`), the third handbook page and `docs/lang-keys-showcase.json`. `node tools/modelgen-rack.js` writes the rack shape and textures (and runs the z-fight check). Design, costs and checklist: [`docs/reports/feature-showcase.md`](reports/feature-showcase.md).

## Developer commands

Test command (server chat, needs the `gamemode` privilege like vanilla `/giveitem`):

- `/arsenal kit` - gives you every gun (loaded to a full magazine), 2 stacks of each caliber's ammo, every attachment, 8 frag + 8 flash grenades, 2 Gun Repair Kits and a Gunsmith Bench. Any empty bag slots are first filled with linen sacks (vanilla cloth bags), so there is room for everything. Whatever still does not fit is dropped at your feet.
- `/arsenal kit guns`, `/arsenal kit ammo`, `/arsenal kit attachments`, `/arsenal kit bags` - only that part.

Developer / tuning commands (client chat):

- `.mavm` - live-tune the CoD-style first-person view model of the held gun (in memory): `.mavm hip x y z [roll yaw pitch]`, `.mavm sprint ...`, `.mavm ads dist`, `.mavm sight h`, `.mavm kick back pitch roll`, `.mavm scale s`, `.mavm fov hip [ads]`, `.mavm play <clip> [seconds]`, `.mavm hands on|off`. It prints the JSON to paste into `assets/modernarsenal/config/viewmodel.json` (`guns.<id>`). `.mavm legacy ads|kick|dip ...` tunes the old transform offsets that are only used in immersive first-person mode. Details: [`docs/reports/viewmodel.md`](docs/reports/viewmodel.md).
- `.tfedit` - vanilla transform editor, for tuning `guiTransform`, `tpHandTransform` and `groundTransform` of any item. The preferred way to change a gun's pose is the pose table in `tools/shapepreview/derive-transforms.js` (see "Item transforms").


## Test menu


An in-game test / cheat menu for trying the mod quickly. Open it with **F8** (rebindable in Settings > Controls, "Modern Arsenal: test menu") or the chat command `/arsenal menu`. It needs the `gamemode` privilege (same as `/arsenal kit` and `/giveitem`); the server checks it on every action, so it is safe in multiplayer.

| Tab | What it does |
|---|---|
| Weapons | Click a gun: it comes loaded, plus 2 stacks of its ammo. Buttons: give all guns, refill the held gun (full magazine, unjam, full durability), max ammo for the held gun (up to 8 stacks that fit). |
| Ammo & explosives | Every caliber, frag and flash grenades: click = one stack, shift-click = 4 stacks. |
| Attachments & gear | All attachments, gun kit, gunsmith bench, linen sack. Buttons: equip bags (fills empty bag slots), give full kit (same as `/arsenal kit`). |
| Gun parts | Every gun part variant (barrels, receivers, mechanism, launch tube, stock, grip, lens; iron and steel) and rusted parts. Click = one stack, placed in the backpack. |
| Misc | Handloading items (spent cases, hulls, primers, priming compound, reloading press, bullet mould), the 14 rusted guns and the gun rack. |
| Targets & creatures | **Target dummy** and a **creature spawner** (drifters of every tier, locusts, bowtorn, shivers, bell, wolf, hyena, bears, boar, deer, ... only codes that exist in the game). Options: count (1/3/5/10), distance in front of you (5/10/20/40 m), behaviour mode. "Clear spawned" removes everything the menu spawned. |
| Utilities | Infinite ammo, no durability loss, god mode (per player, in memory only), time: day / night, clear weather. |

**Target dummy** (`modernarsenal:targetdummy`): a wooden dummy with a bullseye torso that never moves, cannot be knocked back and never dies. Every hit (guns, rockets, grenades, melee) shows a rising damage number above it (headshots in red with a HEADSHOT tag, using the same rule as the gun code), and a stats line above its head: last hit, total of the last 5 s, DPS. Sneak + right-click with an empty hand removes it.

**Creature modes** (stored on the entity, survive save/load, work in multiplayer):

- *Inert*: no AI at all, does not move, can still be killed.
- *Passive*: vanilla AI, but never targets players.
- *Normal*: untouched vanilla behaviour.
- *Aggressive*: goes for the player who spawned it (and re-targets if it loses aggro). Vanilla creatures ignore creative/spectator players and obey the world `creatureHostility` setting, so use survival mode (plus god mode) for this.

Details and the in-game checklist: [`docs/reports/testmenu.md`](docs/reports/testmenu.md). The dummy assets are generated by `node tools/testmenu/gen-dummy.js`.


## Release pipeline, tests, loudness (WS-C)

```powershell
powershell -File tools/release.ps1 -DryRun            # print the steps, run nothing
powershell -File tools/release.ps1 -Check             # read-only: validators, unit tests, Release build + zip, boot test (no generator runs)
powershell -File tools/release.ps1                    # FULL: every data generator in dependency order, then the same checks
powershell -File tools/release.ps1 -Models -Textures -Sounds   # also the slow asset generators (sounds need $env:SOUNDDL for process.js)
```

`release.ps1` stops at the first failing step (named in the output) and exits 1; switches `-SkipGen -SkipTests -SkipBoot -Install -ExtraMods <folder|zips>`. The full run REWRITES item JSON and config files, so do not run it while art batches are mid-edit; use `-Check`. Order and rationale are in the script header.

- `node tools/merge/validate-completeness.js [--json] [--strict]`: no dead ends (names/descriptions, source and use for every item, per-gun sounds and handbook, only real Ogg files under `sounds/`, orphan shapes/textures/sounds as warnings).
- `"C:/Program Files/dotnet/dotnet.exe" test tests/ModernArsenal.Tests`: xUnit tests of the pure logic (stats, jam formula, falloff, config clamping, attachment and restore rules, ammo, gore tables, packet-size budgets). They reference the mod project and the game DLLs (`-p:VintageStoryPath=...`).
- `powershell -File tools/merge/boot-test.ps1 -FailOnError -ExtraMods <folder>`: boot with other mods next to ours (compatibility matrix: [COMPATIBILITY.md](COMPATIBILITY.md)).
- `node tools/soundsrc/loudness.js --measure|--apply|--check|--restore`: per-class loudness ladder (see [SOUNDS.md](SOUNDS.md)). Performance baseline: [PERFORMANCE.md](PERFORMANCE.md).

## Building and installing


Requirements: .NET SDK (net10.0) and a Vintage Story 1.22.7 install (default `G:\Games\Vintagestory`).

```powershell
powershell -File build.ps1                       # Release build -> dist\modernarsenal_<version>.zip
powershell -File build.ps1 -Install              # also copies the zip into %APPDATA%\VintagestoryData\Mods
powershell -File build.ps1 -IncludePdb            # also ship ModernArsenal.pdb (line numbers in crash reports)
powershell -File build.ps1 -VintageStoryPath D:\Games\Vintagestory
```

The version comes from `ModernArsenal/modinfo.json`. The zip contains only `modinfo.json`, `modicon.png`, the DLL and `assets/` (the `.pdb` is left out unless you pass `-IncludePdb`, so a release zip carries no source paths). `tools/merge/boot-test.ps1` boots the newest zip in `dist/` by default.

Validation and boot test (no game data is touched):

```powershell
node tools/merge/validate-json.js     # JSON parse + recipe grid checks
node tools/merge/validate-refs.js     # shapes, textures, sounds, lang keys, recipe item codes (own + vanilla), viewmodel.json clips/parts/sounds, and z-fighting (runs tools/modelgen/zfight.js on every shape; any coplanar overlapping faces are errors)
node tools/modelgen/zfight.js ModernArsenal/assets/modernarsenal/shapes   # the z-fight check on its own (exit 1 on any z-fight; --json for details)
powershell -File tools/merge/boot-test.ps1   # boots a headless server with a scratch data dir and prints mod-related log lines
```


## Asset regeneration scripts (Node, no dependencies)


| Script | Output |
|---|---|
| `tools/datagen/gen.js` | item/block/entity JSON, recipes, lang (merges `docs/lang-keys-*.json`; runs `tools/merge/merge-transforms.js` at the end, so the derived transforms survive a regeneration) |
| `tools/modelgen/gen-a.js`, `gen-b.js` (+ `lib.js`), `tools/modelgen-misc.js` | gun shapes (proportion-corrected, real dimensions, 2x resolution: 128 px detail atlases on a 64-unit UV space), mount points, per-gun detail atlases, misc shapes. The generators only rewrite the 6 mount-point keys and keep `transforms`/`holdAnimation`/`viewModel`/`view`, but the points move whenever the geometry changes, so re-run `derive-transforms.js --write` and the merge afterwards, and check `guns.<id>.sight` / `parts` in `config/viewmodel.json`. The pre-proportion generators are kept as `*.old.js` (they refuse to run without `--force-old`). |
| `tools/texgen/gen.js`, `tools/texgen-misc.js` | palette textures, GUI textures, bench textures, mod icon |
| `tools/soundgen/gen.js` | 78 synthesized `.ogg` sounds (see `docs/SOUNDS.md` for replacement guidance) |
| `tools/shapepreview/derive-transforms.js` | derives every item transform (gun gui/hand/ground, hold animation, ADS view model, FX frames; misc items) from the VS render math and writes `config/mountpoints/*.json` + `docs/transforms-misc.json` (`--write`) |
| `tools/merge/merge-transforms.js` | merges gun/misc transforms, hold animation, ADS view model and shape texture maps into the item JSON (idempotent) |
| `tools/shapepreview/emu-render.js` | renders items the way VS does (GUI slot, first person, third person, ground) into `tools/shapepreview/out/emu/` (`vanilla`, `mod`, `gunsheet`, `sheet`, `derived`) |
| `tools/shapepreview/viewmodel-emu.js` | renders the CoD-style first-person view model (hip, ADS, sprint, kick, reload keyframes; `--att reddot,extmag` for attachments; `sheet` for all guns) from `config/viewmodel.json` with the same math as the C# renderer, into `tools/shapepreview/out/vm/`; `arms <gun...> [--outfit field\|navy\|tan\|short] [--only <regex>]` renders the first-person arms with debug cameras and hand close-ups |
| `tools/modelgen/gen-arms.js`, `tools/texgen/arms.js` | first-person gloved arms: shape `shapes/entity/fparms.json`, rig `config/fparms.json`, textures `textures/entity/fparms/` (see `docs/reports/fp-arms.md`) |
| `tools/shapepreview/derive-anchors.js` | derives every gun's (and grenade's) hand anchors from named shape elements into `config/viewmodel.json` `guns.<id>.anchors` (`--write`); re-run after any gun model change |
| `tools/shapepreview/autoshot/arms-shots.js` | AutoShot shot list for the first-person arms (all guns, reload strips, outfits, grenades) |
| `tools/shapepreview/render.js` | PNG previews of the shapes (orthographic) |
| `tools/testmenu/gen-dummy.js` | target dummy shape + 4 procedural textures (`shapes/entity/targetdummy.json`, `textures/entity/targetdummy/`) |
| `tools/_old/transforms-misc.js` | retired (see `tools/_old/README.md`; superseded by `derive-transforms.js`) |


## Item transforms


Item transforms are not hand-guessed: `tools/shapepreview/vsemu.js` reimplements the matrix math VS 1.22.7 uses for item rendering (GUI slot, first-person and third-person held item including the seraph's animated RightHand attachment point, and dropped items; sources in `docs/reference/render-math/`). It reproduces vanilla items (spear, knife, bow, pickaxe...) as they look in game. `derive-transforms.js` inverts that math: you describe the pose (grip in the hand, muzzle forward, size) and it computes the exact JSON values.

- GUI: VS draws items in a Y-down orthographic view without the X flip it gives blocks, so item icons need a ~180 degree X rotation to be upright.
- Hand: first and third person both use `tpHandTransform`. Guns are held with code-driven player animations, not with `heldRightReadyAnimation`/`heldTpIdleAnimation`, because vanilla stops those whenever LMB or RMB is down, which would drop the gun while firing or aiming.
- Third-person poses (two-handed, shouldered): `tools/tppose/gen-tppose.js` solves arm IK on the seraph skeleton for per-category pose tables (hold = low ready, aim (also while firing), sprint carry, reload with the left hand at the magwell) and writes `patches/player-tppose.json` (additive JSON patch: keyframed animations `ma-<state>-<group>` into `game:shapes/entity/humanoid/seraph-faceless.json`, metadata into `game:entities/humanoid/player.json`) plus `tools/tppose/tppose.json` (per-gun `tpHandTransform`, animation codes). The `-fp` variants put the gun where the old lantern pose put it in first person (rusted guns, legacy path). `attributes.firearm.{hold,aim,sprint,reload}Animation` select them; `TpPose` (C#) picks one at a time on the server (synced) and on the own client. `TpAimFollow` bends the upper torso with the look pitch in third person. Details: [`docs/reports/tp-pose.md`](reports/tp-pose.md).
- Workflow: edit the pose tables (`GROUPS`/`LONG` in `tools/tppose/gen-tppose.js`, `CAT`/`MISC` in `derive-transforms.js`), then `node tools/tppose/gen-tppose.js --write`, `node tools/tppose/render.js m4a1,m1911,rpg7` (emulator preview), `node tools/shapepreview/derive-transforms.js --write`, `node tools/datagen/gen.js` (runs the merge), `node tools/datagen/gen-rusted.js`, `node tools/datagen/gen-showcase.js`; in game: `node tools/tppose/shots.js <list> <dir>` + `autoshot/run.ps1`.


## Known limitations (technical)


- Models and textures are procedurally generated (stylised, not hand-modelled); the sounds are edited real recordings (see `ModernArsenal/CREDITS-SOUNDS.md`). Replace any file in place (same name) with hand-made art.
- Item transforms, ADS poses and muzzle-effect positions are computed from the VS render math (see "Item transforms") and checked in the emulator, not yet in game; small adjustments may still be wanted (`.mavm` / `.tfedit`, or the pose tables).
- The first-person gun is drawn by the mod's own view-model renderer (see `docs/reports/viewmodel.md`); third person still uses `tpHandTransform`. While a gun is held in first person the vanilla first-person hands are hidden through the `hideFpHands` client setting (restored when you put the gun away, also after a crash), so off-hand items are not drawn in first person while a gun is held. Immersive first-person mode keeps the old vanilla held-item path.
- Tactical reloads (rounds left in the magazine) take 80 % of the reload time (`tacticalReloadMult`); empty reloads take the full time and include the charge.
- Other players hear the single `reload-<category>` sound for your reloads; only you hear the per-keyframe component sounds.
- Third-person poses are per category (the left hand is solved for the category's average handguard, within 1-3.5 cm per gun). Another mod that replaces the player shape removes them: guns then fall back to the vanilla one-handed lantern pose (one warning in the log).
- Game audio is not muffled during a flashbang (only tinnitus plays). The cook countdown is shown by `GrenadeCookHud`.
- ADS zoom works by changing the persisted `fieldOfView` setting; the original value is restored on every exit path and after a crash on next start.
- Ammo recipe yields are static (no `ammoYieldMult`).
- The muzzle flash is a sprite plus particles and a short dynamic light (`MuzzleLights.cs`).


## In-game screenshot harness (AutoShot, dev only)

Automated screenshots from the **real client**, used for the visual polish passes (`docs/reports/visual-loop.md`). Code: `ModernArsenal/src/Debug/Client/AutoShot.cs` (mod system + server half) and `AutoShotRunner.cs` (client script), tools in `tools/shapepreview/autoshot/`.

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
`run.ps1`:
- builds into `bin/visual` / `obj/visual` (never `dist/`) and packs its own zip into `<DataPath>\Mods` (that folder holds only the dev zip);
- copies **only** `%APPDATA%\VintagestoryData\clientsettings.json` into the scratch data path (the client needs the login session), then `prep-settings.js` rewrites the copy: `modPaths` = the game's own `Mods` + the scratch mods folder (your real Mods folder, which may contain an installed copy of the mod, is never loaded), 1600x900 windowed, FOV 70, all sound volumes 0, `pauseGameOnLostFocus` off. Nothing under `%APPDATA%\VintagestoryData` is modified; `-Cleanup` deletes the copy;
- lists other running Vintage Story processes and never touches them; it starts `Vintagestory.exe --dataPath <scratch> --openWorld autoshot` (a superflat creative world, created on first use), waits for the game to quit, and only kills its own instance on timeout.

**What the harness does in game**
- Waits until the world is loaded, confirms the character creation dialog of a fresh world, keeps the game unpaused (the window may be in the background), sets clear weather and stops time.
- Commands go to the in-process server through a queue (`AutoShotServer.Queue`), not through chat, so nothing appears in the HUD: `/mashot scene day|wall|shade|cave` (builds and teleports: open field, a chalk backdrop wall, the wall with a roof for shade, a closed granite room lit by one torch), `/mashot give <gun> <ammo> <att,att> <slot>`, `/mashot hotbar <guns...>`, `/mashot drop <gun>`, `/mashot clear`, plus vanilla `/time set <word>`, `/time stop`, `/weather ...`.
- Per shot: camera yaw/pitch (held every frame), camera mode (`fp`, `tp`, `tpfront`, `tpside` through `PlayerCamera.CycleMode` and `CameraOffset`), HUD on/off, and the state through `VmDebug`: ADS (RMB), sprint, crouch, bob phase/amplitude, a frozen recoil displacement, a clip frozen at a normalized time (`clipT`, deterministic, no sounds), live sequences (`seq`, e.g. the ADS transition), fired frames (`fire`, LMB for one frame; muzzle flash and light), inspect.
- Capture: in `EnumRenderStage.Done` (after the final composition, with the HUD) through `ClientPlatform.GrabScreenshot`; the PNG is encoded on a worker thread so live sequences are not slowed down. Everything is logged to `<shots>/autoshot.log` (and the client log); a watchdog quits after `timeoutMinutes`. At the end it writes `<shots>/DONE` and closes the window like the close button (soft exit, the world is saved).

Shot list format: see the class comment of `AutoShotRunner` and `make-shotlist.js`.

## Versioning rule (modinfo)

`version` is the mod version (semver). `networkVersion` is what the game compares between server and client: **bump it only when a packet, a synced config field or another protocol detail changes**, so patch releases that only touch data or client visuals do not force everybody to update. The 0.3.0 release must set `networkVersion` to `0.3.0` (gore and pose packets, new synced config). `website` is left out until the ModDB page exists. `dependencies.game` stays `1.22.7` (the version everything is tested on).
