# Modern Arsenal (Vintage Story 1.22.7)

Modern firearms, explosives, weapon attachments and a gunsmith bench for Vintage Story. Server-authoritative (hitscan damage, ammo, jams and reloads are all resolved on the server), so it is safe for multiplayer. The mod is `Universal`: it must be installed on the server and on every client.

## Features

- **14 firearms**: M1911, M9, Desert Eagle (pistols); MP5, UMP45 (SMGs); M4A1, AK-47, SCAR-H (rifles); Remington 870, SPAS-12 (shotguns); M40A3, Barrett M82 (snipers); M249 (LMG); RPG-7 (launcher).
- **9 calibers**: 9mm, .45 ACP, .50 AE, 5.56, 7.62x39, 7.62x51, 12ga, .50 BMG, RPG rockets.
- **Ballistics**: hitscan with falloff, headshots, penetration (.50 BMG), shotgun pellets, bullets pass through grass/water and optionally break glass, recoil, hip-fire bloom and ADS with per-gun zoom and scope overlays on sniper rifles.
- **Fire modes**: auto, burst and semi, per gun.
- **CoD-style first-person view model**: own renderer with a fixed view-model FOV (the gun is not distorted by the ADS zoom), large lower-right placement angled inward, mouse-look sway, figure-8 walk bob, breathing, landing dip, sprint carry pose, recoil spring, and keyframed procedural reloads that move the gun and its parts (magazine drop and insert, charging handle, pistol slide lock and release, pump, bolt, LMG lid and box, RPG warhead), with per-keyframe sounds. Tunable in `config/viewmodel.json`.
- **Magazines and reloading**: magazine reloads (tactical reload keeps the loaded rounds) and shell-by-shell reloads for shotguns. Pump and bolt guns have a cycle time.
- **Durability and jamming**: guns wear out per shot and jam more as they wear (AK-47 is the worst). Broken guns do not fire but are never destroyed; repair them at the bench.
- **Noise**: shots attract hostile creatures, suppressors reduce the audible range.
- **Attachments** (installed at the Gunsmith Bench): red dot, ACOG, sniper scope, suppressor, extended magazine, foregrip, laser. Each gun accepts only the slots/categories that make sense.
- **Explosives**: frag and flash grenades (hold RMB to pull the pin and cook the fuse, release to throw), plus the RPG rocket (direct hit and blast damage, optional block damage).
- **Gunsmith Bench**: install/remove attachments, shows before/after stats, repairs guns with a Gunsmith Kit.
- Procedural placeholder textures and sounds (see "Asset regeneration").

## Controls

| Action | Input |
|---|---|
| Fire | Left mouse button (hold for auto) |
| Aim down sights | Right mouse button (hold) |
| Reload (unjam when jammed) | `R` |
| Cycle fire mode | `B` |
| Use a block/entity while holding a gun | Shift + Right mouse button |
| Grenade: pull pin / throw | Hold RMB / release |

`R` and `B` are normal rebindable hotkeys (Settings > Controls). While a gun is held, LMB never breaks blocks or melees.

Test command (server chat, needs the `gamemode` privilege like vanilla `/giveitem`):

- `/arsenal kit` - gives you every gun (loaded to a full magazine), 2 stacks of each caliber's ammo, every attachment, 8 frag + 8 flash grenades, 2 gunsmith kits and a gunsmith bench. Any empty bag slots are first filled with linen sacks (vanilla cloth bags), so there is room for everything. Whatever still does not fit is dropped at your feet.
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
| Targets & creatures | **Target dummy** and a **creature spawner** (drifters of every tier, locusts, bowtorn, shivers, bell, wolf, hyena, bears, boar, deer, ... only codes that exist in the game). Options: count (1/3/5/10), distance in front of you (5/10/20/40 m), behaviour mode. "Clear spawned" removes everything the menu spawned. |
| Utilities | Infinite ammo, no durability loss, god mode (per player, in memory only), time: day / night, clear weather. |

**Target dummy** (`modernarsenal:targetdummy`): a wooden dummy with a bullseye torso that never moves, cannot be knocked back and never dies. Every hit (guns, rockets, grenades, melee) shows a rising damage number above it (headshots in red with a HEADSHOT tag, using the same rule as the gun code), and a stats line above its head: last hit, total of the last 5 s, DPS. Sneak + right-click with an empty hand removes it.

**Creature modes** (stored on the entity, survive save/load, work in multiplayer):

- *Inert*: no AI at all, does not move, can still be killed.
- *Passive*: vanilla AI, but never targets players.
- *Normal*: untouched vanilla behaviour.
- *Aggressive*: goes for the player who spawned it (and re-targets if it loses aggro). Vanilla creatures ignore creative/spectator players and obey the world `creatureHostility` setting, so use survival mode (plus god mode) for this.

Details and the in-game checklist: [`docs/reports/testmenu.md`](docs/reports/testmenu.md). The dummy assets are generated by `node tools/testmenu/gen-dummy.js`.

## Crafting overview

Everything is shaped grid crafting except the metal parts, which are forged on an anvil.

1. **Metal parts** (smithing, iron or steel ingots): short/long/heavy barrel (heavy: steel only), small/large receiver, mechanism, launch tube (steel only).
2. **Wooden/misc parts** (grid): stock (2 planks + saw), grip (planks + leather), lens (quartz + glass).
3. **Guns** (grid, parts laid out roughly like the gun). Iron tier: M1911, M9, MP5, UMP45, R870, SPAS-12. Steel tier: Desert Eagle, M4A1, AK-47, SCAR-H, M40A3, Barrett, M249, RPG-7.
4. **Ammo**: brass or copper ingot + lead ingot + blasting powder (vanilla item), shaped per caliber.
5. **Attachments, grenades, Gunsmith Bench and Gunsmith Kit** from planks, iron/steel/copper ingots, lenses, glass, flax twine and fat.

The full per-recipe table (patterns, parts and yields) is in [`docs/reports/data.md`](docs/reports/data.md). All recipes are JSON under `ModernArsenal/assets/modernarsenal/recipes/`.

## Configuration

The server writes `ModConfig/modernarsenal.json` on first start; it is synced to clients on join.

| Option | Default | Meaning |
|---|---|---|
| `GlobalDamageMult` | 1.0 | Multiplier on all gun damage |
| `PlayerDamageMult` | 1.0 | Extra multiplier when the target is a player (PvP must be enabled on the server) |
| `EnableHeadshots` / `HeadshotMult` | true / 1.0 | Headshot bonus on/off and a global scale |
| `EnableJamming` | true | Jams on/off |
| `EnableDurability` / `DurabilityMult` | true / 1.0 | Wear on/off; higher mult = more shots before wear-out |
| `NoiseAttractsMobs` / `NoiseRadiusMult` | true / 1.0 | Gunshots alert creatures (needs aggressive creature hostility) |
| `RecoilMult`, `SpreadMult`, `ReloadTimeMult` | 1.0 | Global handling multipliers |
| `ExplosionsDestroyBlocks` | false | Rockets/grenades damage blocks (never inside foreign land claims) |
| `ExplosionDamageMult` | 1.0 | Explosion damage scale |
| `BulletsBreakGlass` | true | Bullets shatter glass (not in foreign land claims) |
| `FlashbangAffectsMobs` | true | Flashbangs stun nearby mobs |
| `GunOverrides` | {} | Per-gun stat overrides, e.g. `"m4a1": { "damage": 7, "rpm": 750 }` |

## Building and installing

Requirements: .NET SDK (net10.0) and a Vintage Story 1.22.7 install (default `G:\Games\Vintagestory`).

```powershell
powershell -File build.ps1                       # Release build -> dist\modernarsenal_<version>.zip
powershell -File build.ps1 -Install              # also copies the zip into %APPDATA%\VintagestoryData\Mods
powershell -File build.ps1 -VintageStoryPath D:\Games\Vintagestory
```

The version comes from `ModernArsenal/modinfo.json`. The zip contains only `modinfo.json`, `modicon.png`, the DLL/PDB and `assets/`.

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
| `tools/shapepreview/viewmodel-emu.js` | renders the CoD-style first-person view model (hip, ADS, sprint, kick, reload keyframes; `--att reddot,extmag` for attachments; `sheet` for all guns) from `config/viewmodel.json` with the same math as the C# renderer, into `tools/shapepreview/out/vm/` |
| `tools/shapepreview/render.js` | PNG previews of the shapes (orthographic) |
| `tools/testmenu/gen-dummy.js` | target dummy shape + 4 procedural textures (`shapes/entity/targetdummy.json`, `textures/entity/targetdummy/`) |
| `tools/transforms-misc.js` | obsolete (superseded by `derive-transforms.js`; kept for reference, do not run) |

## Item transforms

Item transforms are not hand-guessed: `tools/shapepreview/vsemu.js` reimplements the matrix math VS 1.22.7 uses for item rendering (GUI slot, first-person and third-person held item including the seraph's animated RightHand attachment point, and dropped items; sources in `docs/reference/render-math/`). It reproduces vanilla items (spear, knife, bow, pickaxe...) as they look in game. `derive-transforms.js` inverts that math: you describe the pose (grip in the hand, muzzle forward, size) and it computes the exact JSON values.

- GUI: VS draws items in a Y-down orthographic view without the X flip it gives blocks, so item icons need a ~180 degree X rotation to be upright.
- Hand: first and third person both use `tpHandTransform`. Guns are held with a code-driven animation (`attributes.firearm.holdAnimation`, `holdinglanternrighthand`: the right hand in the lower right in first person, arm extended in third person), not with `heldRightReadyAnimation`/`heldTpIdleAnimation`, because vanilla stops those whenever LMB or RMB is down, which would drop the gun while firing or aiming.
- Workflow: edit the pose tables (`CAT`, `MISC`) in `derive-transforms.js`, run `node tools/shapepreview/derive-transforms.js --write`, `node tools/merge/merge-transforms.js`, then check `node tools/shapepreview/emu-render.js gunsheet` / `mod`.

## Known limitations

- Models, textures and sounds are procedurally generated placeholders. Replace any file in place (same name) with hand-made art.
- Item transforms, ADS poses and muzzle-effect positions are computed from the VS render math (see "Item transforms") and checked in the emulator, not yet in game; small adjustments may still be wanted (`.mavm` / `.tfedit`, or the pose tables).
- The first-person gun is drawn by the mod's own view-model renderer (see `docs/reports/viewmodel.md`); third person still uses `tpHandTransform`. While a gun is held in first person the vanilla first-person hands are hidden through the `hideFpHands` client setting (restored when you put the gun away, also after a crash), so off-hand items are not drawn in first person while a gun is held. Immersive first-person mode keeps the old vanilla held-item path.
- Tactical reloads (rounds left in the magazine) take 80 % of the reload time (`tacticalReloadMult`); empty reloads take the full time and include the charge.
- Other players hear the single `reload-<category>` sound for your reloads; only you hear the per-keyframe component sounds.
- No third-person aiming animation by default (vanilla `bowaim` twists the first-person arms); opt-in per gun via `attributes.firearm.aimAnimation`.
- Game audio is not muffled during a flashbang (only tinnitus plays). No live fuse HUD while cooking a grenade.
- ADS zoom works by changing the persisted `fieldOfView` setting; the original value is restored on every exit path and after a crash on next start.
- Ammo recipe yields are static (no `ammoYieldMult`).
- Muzzle flash is particle based (no dynamic light).

<!-- SOUND-CREDITS-START -->
## Sound credits

All sounds are edited real recordings (CC0 / CC BY) except `explosive/tinnitus.ogg` (synthesized sine tone). Per-file source, author, license and the edits made are in [CREDITS.md](ModernArsenal/assets/modernarsenal/sounds/CREDITS.md) (also shipped inside the mod). Rebuild with `node tools/soundsrc/process.js` (downloads via `tools/soundsrc/fetch.sh`).

| Ref | Source | Author | License | Used for |
|---|---|---|---|---|
| P1 | [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) | Ben Jaszczak, Brian Nelson, Kevin Heras, Matthew Nanney (uploaded to OGA by bart) | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/m1911-fire1, weapon/m1911-fire2, weapon/m1911-fire3, weapon/m9-fire1, weapon/m9-fire2, weapon/m9-fire3, ... (40 files) |
| P2 | [249 single shot.wav](https://freesound.org/people/Baelphazoar/sounds/568007/) | Baelphazoar | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/m249-fire1, weapon/m249-fire2, weapon/m249-fire3 |
| P3 | [25 CC0 bang / firework SFX](https://opengameart.org/node/92774) | rubberduck | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3, explosive/flashbang |
| P4 | [Muffled Distant Explosion](https://opengameart.org/content/muffled-distant-explosion) | NenadSimic | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3, explosive/explosion2 |
| P5 | [Swishes Sound Pack](https://opengameart.org/content/swishes-sound-pack) | artisticdude | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/rpg7-fire1, weapon/rpg7-fire2, weapon/rpg7-fire3, explosive/grenade-throw |
| P6 | [1911 Reload](https://freesound.org/people/nioczkus/sounds/396331/) | nioczkus | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-pistol, weapon/reload-pistol |
| P7 | [Pistol Hand Gun Mag Insert & Cock Back Load (Mono)](https://freesound.org/people/natures.secret/sounds/685445/) | natures.secret | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | weapon/magin-pistol, weapon/reload-pistol |
| P8 | [Pistol slide release.mp3](https://freesound.org/people/ngphil22/sounds/233320/) | ngphil22 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/slide-release, weapon/reload-pistol |
| P9 | [Gun reload sounds](https://opengameart.org/content/gun-reload-sounds) | SpringySpringo | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-smg, weapon/magin-smg, weapon/magin-sniper, weapon/reload-smg, weapon/reload-sniper |
| P10 | [Gun Reload](https://freesound.org/people/SecureSubset/sounds/787669/) | SecureSubset | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/charge-smg, weapon/reload-smg |
| P11 | [Assault Rifle Reload](https://freesound.org/people/Kodack/sounds/256912/) | Kodack | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-rifle, weapon/magin-rifle, weapon/magout-lmg, weapon/magin-lmg, weapon/reload-rifle |
| P12 | [Gun Cocking Sound.wav](https://freesound.org/people/ricexzeeb/sounds/262598/) | ricexzeeb | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/charge-rifle, weapon/reload-rifle, weapon/reload-lmg |
| P13 | [100 CC0 metal and wood SFX](https://opengameart.org/content/100-cc0-metal-and-wood-sfx) | rubberduck | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-lmg, weapon/magin-lmg, weapon/lmg-lid-open, weapon/lmg-lid-close, weapon/rpg-load, weapon/reload-lmg, ... (13 files) |
| P14 | [Rifle-or-shotgun-reload.wav](https://freesound.org/people/MaximBomba/sounds/432141/) | MaximBomba | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/magout-sniper, weapon/reload-sniper |
| P15 | [Mosin Nagant Bolt.wav](https://freesound.org/people/rammbostein/sounds/263459/) | rammbostein | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/bolt-open, weapon/bolt-close, weapon/reload-sniper, weapon/bolt-cycle, weapon/unjam |
| P16 | [Pump Action Shotgun Cycle](https://freesound.org/people/Zott820/sounds/370344/) | Zott820 | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/pump-back, weapon/pump-forward |
| P17 | [chain](https://freesound.org/people/nettimato/sounds/387240/) | nettimato | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/lmg-belt, weapon/reload-lmg |
| P18 | [empty-gun-failure-to-fire-trigger-pull.wav](https://freesound.org/people/CosmicEmbers/sounds/387482/) | CosmicEmbers | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | weapon/reload-rpg, weapon/dryfire, weapon/jam |
| P19 | [Shotgun Rack Sample.wav](https://freesound.org/people/Krovi/sounds/613801/) | Krovi | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/pump |
| P20 | [Gun Reload Sound Effects](https://opengameart.org/content/gun-reload-sound-effects) | BMacZero | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/shell-insert1, weapon/shell-insert2 |
| P21 | [87 Clickety Clips](https://opengameart.org/node/86927) | OwlishMedia | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/firemode, weapon/hitmarker, block/bench-attach |
| P22 | [Foley_Ammo_Bullet_Shell_Concrete_Drop_Sequence_Mono.wav](https://freesound.org/people/Nox_Sound/sounds/490309/) | Nox_Sound | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/casing1, weapon/casing2, weapon/casing3 |
| P23 | [Face Punch, Body Impact, 4x](https://freesound.org/people/Kinoton/sounds/503277/) | Kinoton | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | weapon/impact-flesh1, weapon/impact-flesh2 |
| P24 | [Grenade Explosion SFX (medium-sized, meaty, realistic)](https://freesound.org/people/unfa/sounds/609587/) | unfa | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion1, explosive/explosion3 |
| P25 | [Chunky Explosion](https://opengameart.org/content/chunky-explosion) | Joth | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion1, explosive/explosion3 |
| P26 | [Explosion](https://freesound.org/people/FlashTrauma/sounds/398283/) | FlashTrauma | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/explosion2 |
| P27 | [Boom Pack 1](https://opengameart.org/content/boom-pack-1) | dklon | [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) | explosive/explosion3 |
| P28 | [Grenade pin pull.flac](https://freesound.org/people/CGEffex/sounds/93837/) | CGEffex | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | explosive/pin |
| P29 | [Rocket Flight Loop](https://freesound.org/people/qubodup/sounds/171106/) | qubodup | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) | explosive/rocket-loop |

CC BY items (attribution): 249 single shot.wav by Baelphazoar (CC BY 4.0); Pistol Hand Gun Mag Insert & Cock Back Load (Mono) by natures.secret (CC BY 4.0); empty-gun-failure-to-fire-trigger-pull.wav by CosmicEmbers (CC BY 3.0); Boom Pack 1 by dklon (CC BY 3.0); Grenade pin pull.flac by CGEffex (CC BY 4.0).

Modifications for every file (trim, mono 44.1 kHz, pitch, filters, layers, normalize, Ogg Vorbis) are listed in CREDITS.md.
<!-- SOUND-CREDITS-END -->
