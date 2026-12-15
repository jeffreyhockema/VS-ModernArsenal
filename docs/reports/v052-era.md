# v052-era: Gun era limit (0.520.0-pre.4)

ModDB ask: "a way to limit what weapons can be crafted in a save, maybe by age of the gun". User decision: a world setting that caps guns by the year they came out.

## What it does
- World setting **Gun era (Modern Arsenal)** (`worldconfig.json` at the mod root, attribute `maEraLimit`, category Game mode): No limit (default), up to 1918, 1945, 1970, 1990. Texts in `assets/game/lang/worldconfig-<lang>.json` (9 files, en + 8).
- Server option `EraLimit` in ModConfig: 0 = follow the world setting, a year = that cap, -1 = no limit whatever the world says. The cap is read once at server start (applies on restart; works on existing worlds).
- Data: `config/eras.json` (hand-written, own file: no generator touched). Guns (year + caliber + which model), attachments (year, optional `fits` so a drum/bayonet/M203 never precedes its gun), grenades, caliber aliases, tiers, starter fallback list. A test checks it against `itemtypes/gun`, `itemtypes/attachment` and `worldconfig.json`.
- Logic: `src/Shared/EraRules.cs` (pure, unit-tested) and `EraSystem.cs` (server ModSystem, order 1.5, `AssetsLoaded` after the game's RecipeLoader). Direct years: guns, rusted guns, attachments, grenades, and ammo/casing/hull/casedie/ammocorroded by caliber (a caliber appears with the earliest gun that fires it). Everything else (gun parts, primers, priming compound, tools like press and mould) is derived from the recipe graph: an item is blocked when it is used by at least one recipe and every recipe using it is dead (makes or needs a blocked item). So "parts/ammo/attachments that only serve capped guns" need no table.
- Enforcement (server): blocked grid and smithing recipes are REMOVED from the registries before clients get them (so no handbook "created by", no grid craft, no anvil entry; `Enabled=false` is not synced to clients, removal is). Ruin chest loot (`RuinChestLoot`), loot vessels incl. companions (`MABlockBehaviorRustedLoot`), traders (`TraderFilter`, now any blocked item of ours, not just guns), starting kit.
- Not limited on purpose: creative inventory, test menu (developer tools), items already in a save (still fire, reload, repair, attach; nothing deleted). User decision (2026-12-14): a rusted gun a player already has stays restorable at the bench past the cap. The restoration counts as a use in the recipe graph (pseudo recipe per rustedgun item, EraRecipe.Restoration), so the mechanism and barrel parts it needs (incl. launch tubes) stay craftable at every cap; the capped gun's own recipe and new rusted loot stay removed. Tooltip key tooltip-era-rusted.
- Client: config packet carries `EraCap`; capped guns, rusted guns and attachments get a tooltip line (`tooltip-era`, `tooltip-era-part`). New handbook page `31-modernarsenal-era.json` ("Gun era limit", linked from Server settings via gen-guide), `/arsenal status` line.

## Starting kit
`StartKit.AdaptToEra`: a capped gun is replaced by the first allowed of `starterFallback` (smle, m1911, bar, lewis), same Loaded/Durability (clamped to the magazine), and the loose standard rounds of the old caliber become rounds of the new caliber (same quantity). Result: 1945/1970/1990/none: unchanged Marlin 39A + 100 .22 LR. **1918: Lee-Enfield SMLE (10 loaded, 50 % durability) + 100 x .303.** Other capped items are dropped; with no usable fallback the gun and its rounds are skipped (logged once). Never gives a capped gun.

## Years chosen (config/eras.json)
Where the handbook text already states a year I kept it, so the book and the filter agree.
| Gun | Year | Basis |
|---|---|---|
| Lewis (British Mk I, .303) | 1915 | British service 1915 (handbook) |
| SMLE Mk III* | 1916 | Mk III* 1916 (handbook; Mk III is 1907) |
| BAR M1918 | 1918 | first issued Sept 1918 (handbook) |
| M1911A1 | 1924 | M1911A1 adopted 1924 (handbook; plain M1911 is 1911) |
| Thompson M1928A1 | 1928 | handbook (M1928; the A1 is 1938) |
| Winchester Model 21 | 1931 | handbook |
| S&W .357 Magnum | 1935 | handbook |
| M1 Garand, Winchester Model 70 | 1936 | adoption / introduction |
| Marlin 39A | 1938 | handbook says 1938 (39 line 1922, 39A name 1939) |
| Marlin 336 | 1948 | handbook |
| AK-47 | 1949 | Soviet Army adoption |
| Remington 870 | 1950 | introduction |
| M79, RPG-7 | 1961 | US Army / Soviet Army adoption |
| MP5 | 1966 | German police adoption |
| SPAS-12 | 1979 | introduction |
| Barrett M82 | 1982 | |
| Desert Eagle | 1983 | first production (.50 AE came 1991) |
| M249 SAW | 1984 | US Army adoption |
| M9 | 1985 | US service |
| M4A1 | 1994 | |
| UMP45 | 1999 | |
| M40A3 | 2001 | USMC fielding |
| SCAR-H | 2007 | SOCOM fielding (Mk 17) |
Attachments: scope 1908 (Warner & Swasey), suppressor 1909 (Maxim), extmag 1920 (generic, my estimate), Thompson drum 1921 (fits Thompson, so effective 1928), 6Kh2 bayonet 1953 (handbook, fits AK-47), M203 1969 (fits M4A1, effective 1994), red dot 1975 (Aimpoint), foregrip and laser 1985 (my estimates for the 1980s generic devices), M9 bayonet 1986 (handbook, fits M4A1), ACOG 1995. Grenades: M67 1968, M84 1990. These estimates (extmag, foregrip, laser, red dot) are the loosest; change them in eras.json.
Tiers: no gun is older than 1915, so there is no "up to 1900" tier; each tier adds guns (1918: 3, 1945: 10, 1970: 16, 1990: 21 of 25). With the 1938 Marlin, the .22 starter is not in the 1918 world.

## Checks
- `dotnet test`: 976 pass (EraTests incl. restoration keeps parts craftable). After the user decision on restoration: boot at cap 1918 errors=0, log "Gun era check: 3 craftable guns [bar,lewis,smle]; forgeable gun parts [barrelheavy-steel,barrellong-*,barrelshort-*,launchtube-steel,mechanism-*,receiverlarge-steel]".
- validate-json, validate-refs (0 errors), lang-coverage 1509/1509 in all 8 languages, build.ps1 (worldconfig.json at the zip root, `assets/game/lang` included).
- Boot test (`tools/merge/boot-test.ps1 -FailOnError`, new `-EraLimit` and `-WorldEra` params; `-WorldEra` uses `--withconfig`), errors=0 at: none, 1918, 1945, 1970, 1990 and world setting 1945 (no ModConfig). Server log at 1918: "22 of 25 guns past it; 346 grid and 39 smithing recipes removed; 11 further items blocked". World setting 1945: "Gun era check: 10 craftable guns [bar,garand,lewis,m1911,marlin39a,model70,smle,sw27,thompson,win21], none past the cap", read from the server's final recipe registry.

## Not verified / imperfect
- No real client session: the Create World screen dropdown, the translated option text (relies on the `assets/game/lang/worldconfig-<lang>.json` naming the Backrooms mod also uses), the tooltip lines, the bench message and the handbook page were not looked at in game. "Cannot be crafted" is shown by the absence of the recipes in the server registry plus the boot log, not by a scripted grid craft. Smithing recipes are removed from the `RecipeRegistrySystem` list; the anvil UI was not opened.
- Loot paths were checked by logic and unit tests (the entry filters), not by breaking vessels in game; traders: filter only runs on loaded trader entities, as DisabledGuns does.
- The handbook page is not auto-linked from the main page (reachable from Server settings and the handbook search). Handbook "Server settings" text changed, translations appended per language by hand (machine-drafted).
- Existing saves with a cap set later: placed items/racks of capped guns stay; ruin chests already generated keep their old loot.
- Boot-test script and `build.ps1` were edited (copy `worldconfig.json`; seed params).
