# v053-worldopts: Starter weapon, First-person arms and the Modern Arsenal tab (0.520.0-pre.4)

Branch `v053-worldopts`, cut from `0f5e75c`. User decisions of 2026-12-15: a world setting for the starter weapon (kit scaled to the default kit's damage pool, with the same rule for the era fallback, which is the approved "1918 kit" fix), the first-person arm style as a world default, and every Modern Arsenal world setting together on the Create World screen.

## 1. World-creation grouping: a real "Modern Arsenal" tab

VS 1.22.7 allows a custom category. I checked the decompiled `Vintagestory.Client.GuiScreenWorldCustomize` (VintagestoryLib, ilspycmd 11.2; local scratch only, not committed):
- `loadTabs()` builds one tab per distinct `attribute.Category` in the order the attributes appear, named `Lang.Get("worldconfig-category-" + category)`. Nothing restricts the category to the vanilla ones (gamemode, worldgen, ...).
- The attributes are sorted core mods first, then by mod name, so our tab comes after the vanilla tabs.
- `TranslationService.PreLoadModWorldConfig` loads `assets/game/lang/worldconfig-<lang>.json` from every mod at the main menu (the file the era option already uses), so the tab name `worldconfig-category-modernarsenal` = "Modern Arsenal" and the option texts resolve on the Create World screen.

So all three options now sit in category `modernarsenal` (`ModernArsenal/worldconfig.json`): **Gun era** (`maEraLimit`, moved from Game mode), **Starter weapon** (`maStarterWeapon`), **First-person arms** (`maFpArms`). Inside our own tab the "(Modern Arsenal)" suffix is redundant, so the en name of the era option is now just "Gun era". The 8 other `worldconfig-<lang>.json` files still have the old era name with the suffix and lack the new keys (en only, as asked).

**For the lead (merge with v053-simpleammo):** put the Simple Ammo attribute in `"category": "modernarsenal"` too, and drop the "(Modern Arsenal)" suffix from its name for consistency. The test `EveryModernArsenalWorldOptionSitsInTheModernArsenalTab` fails if any attribute in `worldconfig.json` is in another category, so it will catch that.

## 2. Starter weapon

### Data
`config/starterweapons.json` (hand-written): `default` (marlin39a), `durability` (0.5), the pool (`poolRounds` 100 x `poolDamagePerShot` 3.6) and the ordered `weapons` list. "none" is built in. **To add the Mosin or the Kar98k at merge:** one line in `weapons`, plus its value / name in the `maStarterWeapon` attribute of `worldconfig.json` (before "none") and one `worldconfig-maStarterWeapon-<name>` key in `worldconfig-en.json`. The test `DataListsTheApprovedGunsInOrderAndTheWorldDropdownMatchesIt` checks that the dropdown values are the data list plus "none". The handbook page is generated from the data and the gun JSON, so re-running `gen-guide.js` lists the new gun with its rounds.

Missing guns: at GameReady the server drops listed guns whose item does not exist (one warning line). A world value that is not in the list (for example a world made with the Mosin, loaded by a build without it) falls back to the default gun with a note logged once. A chosen gun that is in `DisabledGuns` also falls back to the default.

### The kit formula (exact)
For the chosen gun G (item attributes `firearm.caliber`, `damage`, `pellets`, `magSize`):
- the gun: 1 x `gun-G`, durability 0.5 (the rusted "worn" flag is never set), **loaded = magSize** standard rounds (FMJ, the existing `LoadGun`, clamped to the magazine);
- loose: `ammo-<caliber>` x **round(100 x 3.6 / damagePerShot)**, with `damagePerShot = damage x pellets` (a shotgun shell counts all its pellets), rounded half away from zero, clamped to 1..1000.

How the loaded rounds count: the magazine is **outside** the pool. The default kit always had its 19-round tube full on top of the 100 loose rounds, so the formula applied to the Marlin gives the old kit exactly (19 + 100; test `TheMarlinWorldKitIsExactlyTheOldDefaultKit`), and every gun starts ready to fire with the same damage in the pouch. Counting the magazine inside the pool would have given the SMLE 29 rounds, not the required 34.

| Choice | damage per round | loaded + loose | rounds |
|---|---|---|---|
| Marlin 39A (default) | 3.6 | 19 + 100 .22 LR | 119 |
| M1911A1 | 6 | 7 + 60 .45 ACP | 67 |
| S&W Model 27 | 7.8 | 6 + 46 .357 Magnum | 52 |
| Marlin 336 | 9 | 6 + 40 .30-30 | 46 |
| Lee-Enfield SMLE | 15 | **10 + 24 .303** | **34** |
| Winchester Model 21 | 3.5 x 8 = 28 | 2 + 13 12 gauge | 15 |
| Remington 870 | 28 | 6 + 13 12 gauge | 19 |
| None | | nothing | 0 |

### Era interplay (the "1918 kit" fix)
If the chosen gun is past the world's era cap, `StartKit.EraFallback` picks the first allowed and usable gun of `starterFallback` in `config/eras.json` (smle, m1911, bar, lewis) and the kit is **built for that gun with the same formula**. Up to 1918 every choice becomes the SMLE with 10 + 24 (theory test over all seven choices); up to 1945 only the Marlin 336 (1948) and the Remington 870 (1950) fall back (to the SMLE). With no allowed fallback the kit has no gun (logged).

A server's own `StartingKitItems` list still goes through `StartKit.AdaptToEra`, which now scales the replaced caliber's loose rounds by the damage ratio (`ScaleRounds(q, oldDamage, newDamage)`): the old default list at 1918 gives the SMLE 24 .303, not 100. Loaded stays as written and is clamped to the new magazine when the stack is built (19 becomes 10).

### Precedence with the server options (mirrors EraLimit 0 = follow the world)
1. `StartingKit` false: no kit at all (as before).
2. `StartingKitItems` **null (the new default) = follow the world setting**; a list (also `[]`) = exactly that list, whatever the world says.
3. Otherwise the world setting `maStarterWeapon` (default marlin39a; worlds made before this version have no value and get the Marlin).
4. The era limit applies to both paths.

Migration: `ArsenalConfig.ConfigVersion` 3. A file below version 3 whose `StartingKitItems` is exactly the old default list (Marlin 39A x1 loaded 19 dur 0.5, ammo-22lr x100) is set to null once, so existing servers follow the world (the same kit unless the world picks another gun). Any other list is the admin's choice and keeps winning. After the migration, writing the old default list back on purpose is kept (version 3).

### Where it shows
- Server log at GameReady: `Starting kit: world setting maStarterWeapon "smle" = smle [modernarsenal:gun-smle x1 loaded 10 dur 0.5, modernarsenal:ammo-303 x24].` (or `the server's StartingKitItems list [...]`, or `off`).
- `/arsenal status`: new line `Starting kit: Lee-Enfield SMLE Mk III* with 10 loaded + 24 loose rounds (world setting Starter weapon)`, plus `, in place of the <gun> (past the gun era limit)` when the era swapped it; `the server's own list (StartingKitItems, n entries)`; `off`; `no gun`.
- Handbook: new page **"World settings"** (`modernarsenal-world`, file `32-modernarsenal-world.json`, title "Modern Arsenal 24", generated by `gen-guide.js` from `starterweapons.json`, `eras.json` and the gun JSON): the tab, the kit rule with the table, the era fallback, the server precedence, the arms. The era page's starting-kit paragraph, the Server settings page and the "Your hands" paragraph link to it. The handbook text is static: it states the choices and rules, not the current world's value (that is what `/arsenal status` shows; a live handbook line would need runtime lang patching, which I did not do).

Code: `src/Config/StarterWeapons.cs` (pure: data, formula, choice, world kit, precedence), `src/Config/StartKit.cs` (`AdaptToEra` with the damage scaling, `EraFallback`, `IsOldDefault`), `src/Onboarding/StartKitSystem.cs` (`ResolveKit`, `Describe`, the GameReady check), `ArsenalConfig.cs` (default null + migration), `AdminCommands.cs` (status line).

## 3. First-person arms as a world setting

- World setting `maFpArms`: Native (default) / Gloved. The server sends it in the existing config packet (`ConfigSyncPacket` ProtoMember 3 `FpArmsDefault`), read from the world config at every send, so `/worldconfig maFpArms gloved` reaches players on their next join or with `/arsenal reloadconfig`.
- Client setting `FpArmsStyle`: new value and new default **`world`** ("World default" in the settings window and ConfigLib). `ResolveArmsStyle(setting, world)`: native / gloved = the player's choice wins; world (or anything unknown) = the world's style; a missing world value (older server) = native. `KeepFpHands` still overrides everything (unchanged check in `ViewModelRenderer.DrawArms`). The client resets the world style to native when it starts a new session.
- **Migration.** Before this version `native` was the default and the client file is re-saved on every load, so every existing `modernarsenal-client.json` holds `"FpArmsStyle": "native"` whether the player chose it or not; the two cannot be told apart. The client config gets a `ConfigVersion` (a JSON property, not a field, so it is no setting in `.maconfig`, the window or ConfigLib). On the startup load, a file without it (version 0) has `native` turned into `world` once (logged), then the version 1 is saved. `gloved` was never a default and is kept. A player who really wanted native still sees native unless their world says gloved, and can pick native again (then kept: version 1). A file rewritten later by ConfigLib without the key is not migrated again (the reload keeps the version already reached). Native shipped only in the unreleased pre.4 builds, so this mostly affects testers.

## Tests and checks
- `dotnet test`: **1014 passed, 0 failed**. New `StarterWeaponTests` (data vs dropdown, all options in the Modern Arsenal tab, every listed gun exists with an era year and a standard round, the formula per gun (theory), the Marlin kit equals the old default, rounding and clamps, world value resolution, missing / disabled guns, None, every choice at 1918 = SMLE 10 + 24 (theory), 1945, the server list scaled at 1918, precedence, fresh config null, old default list migrated once, a changed list kept, arm style resolution (theory), client migration, ConfigVersion not a setting). Updated: `FpArmsStyleIsSanitised` (unknown = world), `FpArmsStyleDefaultsToWorld...`, `Old_default_file_becomes_material` (version 3), `MissingKeyFollowsTheWorld...`.
- Build (`build.ps1`) OK; `validate-json`, `validate-refs` (0 errors), `validate-completeness` (0 errors), `check-guide-links` (0 broken), `merge-lang --check` OK. `lang-coverage` reports the expected missing translations (9 new en keys plus 3 changed guide texts) in all 8 languages: en only, as asked.
- **Boot tests, errors=0** (`boot-test.ps1`, new `-WorldConfig` and `-ModConfigFile` params):

| run | log |
|---|---|
| defaults | `world setting maStarterWeapon "marlin39a" = marlin39a [gun-marlin39a x1 loaded 19 dur 0.5, ammo-22lr x100]` |
| world r870 + gloved, world era 1918 | `the r870 is past the era limit 1918: the kit gives the smle instead`; `= r870, given as the smle [gun-smle x1 loaded 10 dur 0.5, ammo-303 x24]` |
| old ModConfig (version 2, old default list) + world smle | `world setting maStarterWeapon "smle" = smle [gun-smle ... loaded 10 ..., ammo-303 x24]` (the list was migrated to null) |
| ModConfig version 3 with that list + world smle + era 1918 | `the server's StartingKitItems list [gun-smle x1 loaded 19 dur 0.5, ammo-303 x24]` (the server list wins, era-scaled) |

### AutoShot (fresh survival join, dedicated server)
`tools/shapepreview/autoshot/v053-worldopts-run.ps1`: a dedicated server made with `--withconfig` (survival, superflat, `maStarterWeapon: smle`, `maFpArms: gloved`), the client joins with the AutoShot MP hop; both client locks taken (waited for another stream's `vs-client.lock` first) and released. Server log: `Starting kit: world setting maStarterWeapon "smle" = smle [gun-smle x1 loaded 10 dur 0.5, ammo-303 x24]`, then `Starting kit given to MaWorldOpts (2 stacks)`. Client chat: `Starting kit: Lee-Enfield SMLE Mk III* with 10 loaded + 24 loose rounds (world setting Starter weapon)`; item count `hotbar:modernarsenal:ammo-303=24`. Client and server logs: 0 errors (only the known vanilla `GuiScreenRunningGame.RenderToPrimary` NRE at shutdown).

| | |
|---|---|
| ![hotbar](img/v053-worldopts/kit_hotbar.jpg) SMLE at half durability, HUD 10/24 | ![hip](img/v053-worldopts/kit_hip.jpg) gloved arms from the world setting (client on "World default") |
| ![native](img/v053-worldopts/arms_player_native.jpg) client set to Native: the player's choice wins | ![world](img/v053-worldopts/arms_player_world.jpg) back to World default: gloved again |

![handbook](img/v053-worldopts/handbook_world.jpg)

The handbook capture shows "S&amp;W .357 Magnum" as text in the starter list: VTML link text shows `&amp;` literally. Fixed after the run (`gen-guide.js` passes the raw name to `item()` links, as the other pages do); now all five S&W links in en.json read the same. Not re-captured.

## Changed files
- `ModernArsenal/worldconfig.json`, `assets/game/lang/worldconfig-en.json`, `assets/modernarsenal/config/starterweapons.json` (new)
- `src/Config/StarterWeapons.cs` (new), `StartKit.cs`, `ArsenalConfig.cs`, `ClientConfig.cs`; `src/Onboarding/StartKitSystem.cs`; `src/Admin/AdminCommands.cs`
- `tools/datagen/gen-feedback.js` (FpArmsStyle world), `gen-guide.js` (World settings page, Your hands, Server settings), generated `configlib-patches.json`, `docs/lang-keys-feedback.json`, `docs/lang-keys-guide.json`, `handbook/32-modernarsenal-world.json`, `lang/en.json`; `docs/lang-keys-v053-worldopts.json` (status strings), `docs/lang-keys-v052-era.json` (era page: tab name, starting kit paragraph)
- `tools/merge/boot-test.ps1` (`-WorldConfig`, `-ModConfigFile`), `tools/shapepreview/autoshot/run.ps1` (worldconfig.json in the dev zip), `AutoShotRunner.cs` (mp scenario "shots"; commands go through chat on a joined server), `v053-worldopts-run.ps1` / `-shots.js` (new)
- `README.md` (feature line, World settings section, FpArmsStyle and StartingKitItems rows, era text), `docs/FAQ.md`, `docs/DEVELOPMENT.md`, `CHANGELOG.md` (pre.4 section), tests

## For the lead at merge
- Simple Ammo: category `modernarsenal`, no "(Modern Arsenal)" suffix (see 1).
- Mosin / Kar98k as starters: one line each in `starterweapons.json` + the dropdown value / name / en key (see 2), then `gen-guide.js`. With the formula the Mosin and the Kar98k get 5 loaded + round(360 / damage) loose.
- Translations: `worldconfig-<lang>.json` (category name, 2 new options, the era name without the suffix) and the en keys in `lang-keys-v053-worldopts.json`, `cfg-FpArmsStyle-world`, `FpArmsStyleComment`, `handbook-world-*`, and the changed `handbook-era-text`, `handbook-controls-text`, `handbook-server-text`.
- CHANGELOG: the lines sit under the in-progress `[0.520.0-pre.4]` heading (one release; merged with v053-balance at integration).
