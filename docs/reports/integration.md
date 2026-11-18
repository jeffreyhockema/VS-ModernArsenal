# Integration report

## Result
- `build.ps1` (Release): 0 errors, 0 warnings, `dist/modernarsenal_0.1.0.zip` (1.4 MB).
- Headless server boot with the zip: **no modernarsenal errors or warnings** (see "Server boot").
- `node tools/merge/validate-json.js`: OK. `node tools/merge/validate-refs.js`: 0 errors, 1 warning (bench shape declares an unused `particle` texture, harmless).
- **No `src/` changes were made.**

## Changes
### Transforms (`tools/merge/merge-transforms.js`, idempotent)
- Guns: `guiTransform`, `tpHandTransform`, `groundTransform` copied from `config/mountpoints/<id>.json` ("transforms") into `itemtypes/gun/<id>.json`.
- Misc (`docs/transforms-misc.json`): attachments and gunkit get plain keys; variant items (ammo per caliber, grenade frag/flash, gunpart per part) get `guiTransformByType` / `tpHandTransformByType` / `groundTransformByType` keyed by the full code (`ammo-9mm`, `gunpart-barrelshort-iron`, ...). Arrays converted to `{x,y,z}` objects.
- Removed `fpHandTransform` everywhere (obsolete in 1.22; first and third person both render via `tpHandTransform`; the field remains in `CollectibleObject` but nothing reads it) and `heldTpUseAnimation` on all 14 guns (core overrides `GetHeldTpUseAnimation` to null). Grenade keeps `heldTpUseAnimation: interactstatic` (the explosives code does not override it). Bench keeps its own `tpHandTransform`.
- Mount point files still contain their `transforms` (and the unused `fpHandTransform`); the code only reads the mount points from them.

### Textures blocks
`VS` falls back to `shape.textures`, but the merge script now also writes each shape's texture map into the item `textures` / `texturesByType` and entity `client.textures` (rocket, grenade-frag, grenade-flash) so the atlas stitches them at load, as vanilla items do. Block bench relies on its shape textures (block shapes use the shape map).

### Data fixes
- `rpg7.json`: `launchSpeed` 32, `rocketGravity` removed.
- `lang/en.json`: merged `lang-keys-{firearms,explosives,gunsmith}.json` (197 keys total incl. `game:tabname-modernarsenal`; no duplicates/conflicts; item names are `item-<code>`). The creative tab key is `game:tabname-modernarsenal` (the old `tabname-modernarsenal` was stored in the mod domain and would not resolve).
- Creative tab: deleted `config/creativetabs.json`; added `patches/creativetabs.json` (`add /tabConfigs/-` on `game:config/creativetabs.json`, listOrder 0.65). JsonPatch loader applied all patches with no errors.
- **Recipe ingredient domains (found by the server boot, not by the old validator)**: bare codes in a mod's recipes resolve to the *mod's* domain, so every vanilla ingredient (`ingot-*`, `plank-*`, `blastingpowder`, `flaxtwine`, `clearquartz`, ...) failed with "modernarsenal:ingot-iron" (20 grid recipes unresolved). All 62 vanilla ingredient codes now carry `game:`.
- **Smithing recipes** now have a unique `code` (`gunpart-<part>-{metal}`); 1.22 warns for recipes without one (mandatory in 1.23).
- `tools/datagen/gen.js` updated for the two recipe fixes. Do not re-run it blindly: it rewrites item JSON (transforms/textures) - re-run `merge-transforms.js` afterwards.
- Sounds: all 78 files exist; every JSON/code sound path resolves (exact `.ogg` or numbered `1.ogg` variants). Vanilla `game:block/planks` and `game:walk/wood` exist (vanilla assets of the `survival` folder share the `game` domain).
- Textures/shapes: every `shape.base` exists, every shape texture map entry exists, every face `#key` is in its shape's map, GUI/slot icons exist.

### Build
- Removed temporary agent dirs `ModernArsenal/obj/{core,explosives,gunsmith}` and `bin/{...}`. The csproj only compiles `src/**` and copies `modinfo.json`, `modicon.png`, `assets/**`; `build.ps1` zips only those plus DLL/PDB, so `tools/`, `docs/` and previews are not packaged.

### Tools added
- `tools/merge/merge-transforms.js` - transforms + textures merge.
- `tools/merge/validate-refs.js` - shapes, textures (incl. shape maps/face refs), sounds (JSON + string literals in src), lang keys (items/blocks + `Lang.Get`/`modernarsenal:` literals + dynamic families), recipe item codes against own and vanilla assets (variants expanded, `loadFromProperties` as wildcards), patches. `VERBOSE=1` lists lang keys not referenced literally.
- `tools/merge/boot-test.ps1` - scratch-data headless boot, prints mod-related log lines.
- `tools/merge/validate-json.js`: skips `textures*` keys in its DESIGN asset check and accepts `game:` codes.

## Server boot
Command: `VintagestoryServer.exe --dataPath <scratch>\data --addModPath <scratch>\mods(only our zip) --port 42999`, fresh world.
- Mod loaded (`ModernArsenal.ModernArsenalSystem`, `ModernArsenalSystem` started), mod config `ModConfig/modernarsenal.json` written.
- 15 JSON patches applied, no errors; 1189 grid recipes loaded with no unresolved; 51 smithing recipes from 50 files (43 vanilla + our 7), no warnings.
- Reached "Dedicated Server now running"; no modernarsenal error/warning in `server-main.log`, `server-debug.log`; no crash log. Only unrelated noise: "Server overloaded" while generating the first world chunks.
- First boot (before fixes) showed the 20 unresolved recipes and 12 smithing "no code" warnings, now fixed.
- The server does not honour `/stop` on redirected stdin; the test script kills the scratch process (a different, unrelated server process on this machine was left untouched).

## Remaining risks (need client testing)
- Everything client-side: shape/texture rendering with the item `textures` blocks, `detail` atlases (64x64 with `textureSizes`), GUI renders, hand transforms (all guessed; use `.tfedit`), `.mavm` view-model tuning, hotkeys, HUD, scope overlay.
- Attachment mesh composition (`AttachmentRenderer`) and `EmptyLauncherMesh` visual correctness.
- Entity rendering of rocket/grenades (shape orientation, entity `textures`).
- Creative tab: confirm it appears after the vanilla tabs with the right title.
- Animations `holdbothhands`, `holdbothhandslarge`, `holdunderarm` are vanilla names but their look with each gun is unverified.
- Bench placement/rotation mapping (`rotateY` per side) and bench GUI.
- Multiplayer behaviour (client prediction vs server ammo) was not exercised; only the dedicated server boot was.
- FOV restore after a crash while aiming (`ModData/modernarsenal/ads-restore.json`).
- Bench lang strings for `bench-err-*`, tooltip formatting.
