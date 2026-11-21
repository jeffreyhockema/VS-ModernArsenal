# WS-B report: player and admin UX code

Scope: `docs/reports/premium-audit.md` section 4.2 (B1-B7), plus the user decisions on the test menu. B8 (lore journal) was not part of this task.

## Summary table

| Item | Status | Where |
|---|---|---|
| Test menu `TestMenuMode` Off / Creative (default) / Always | done, verified in game | `Config/ArsenalConfig.cs`, `Debug/TestMenuGate.cs`, `Debug/TestMenuServer.cs`, `Debug/TestMenuModule.cs`, `Debug/ArsenalCommands.cs`, `Debug/Client/GuiDialogTestMenu.cs` |
| `/arsenal` root privilege ("Incomplete command") | fixed and verified | `Debug/ArsenalCommands.cs`, `Admin/AdminCommands.cs` |
| B1 first-time tips (discovery toast) | done, verified in game | `Onboarding/TipsSystem.cs` |
| B2 hotkey conflict notice | done, verified in game | `Onboarding/KeyConflicts.cs` |
| B3 bench "Settings" button, `.arsenal settings` | done, verified in game | `Gunsmith/GuiDialogGunsmith*.cs`, `Onboarding/TipsSystem.cs` |
| B4 DisabledGuns: loot, restoration, traders | done; loot verified in game | `Restoration/RustedLootBehavior.cs`, `Restoration/RestoreRules.cs`, `Restoration/TraderFilter.cs` |
| B5 loot vessel as a block behaviour | done, verified in game | `Restoration/RustedLootBehavior.cs`, `patches/lootvessel.json`, `tools/datagen/gen-rusted.js` |
| B6 `/arsenal status`, `/arsenal config`, startup line | done, verified in game | `Admin/AdminSystem.cs`, `Admin/AdminCommands.cs` |
| B7 clearer messages | done (lang only) | `docs/lang-keys-polish.json` |

## 1. Test menu mode

`ArsenalConfig.EnableTestMenu` (bool) is replaced by `string TestMenuMode = "Creative"`.

- **Values:** `Off` (nobody), `Creative` (default; only players currently in creative mode), `Always` (any player with the `gamemode` privilege, whatever their game mode). Parsing is case-insensitive; an unknown value falls back to `Creative`.
- **Backward compatible:** the old bool stays as a nullable `EnableTestMenu` that is only read. `Sanitize()` converts `true` to `Creative`, `false` to `Off`, and the field is never written back (`NullValueHandling.Ignore`), so the next save rewrites the file with `TestMenuMode`. The scratch server config after the runs contains `"TestMenuMode": "Creative"` and no `EnableTestMenu`.
- **Who may use it in `Creative`:** the `gamemode` privilege is always required on top, and the player must be in creative mode right now. Admins with `controlserver` but in survival are deliberately NOT let in: in singleplayer the owner has every privilege, so a privilege-based exception would defeat the point (F8 in a survival world). An admin who wants the menu runs `/gamemode creative` first. Documented in the config comment and the lang text.
- **Enforcement (one shared check, `TestMenuGate.Check(player, cfg)`):**
  - F8 / dialog `TryOpen` on the client (uses the synced config), with the reason shown as the vanilla error toast;
  - `/arsenal menu`;
  - every test-menu server action (`TestMenuServer.OnAction`, all ops including time and weather). A refused action also clears that player's cheat flags (infinite ammo, no durability loss, god mode);
  - `PlayerSwitchGameMode`: leaving creative under `Creative` mode switches the cheats off at once (`TestMenuServer.RestoreFlags`/`DropFlags`), also on join and respawn.
- The server half of the menu is now always constructed (the mode is checked per action), so `/arsenal reloadconfig` and `/arsenal config TestMenuMode ...` apply without a restart. `/arsenal kit` keeps its own `gamemode` privilege (not part of the menu).
- Messages: `testmenu-disabled` ("turned off ... TestMenuMode"), new `testmenu-creative-only` ("Test menu: creative mode only (server setting TestMenuMode)").

Verified in game (scratch client, real singleplayer server; screenshots in the scratch dir `wsbshots/run2`):

| Situation | Result |
|---|---|
| survival, F8 | refused, red toast "Test menu: creative mode only (server setting TestMenuMode)." |
| survival, `/arsenal menu` | same text as an error in chat |
| creative, F8 | dialog opens (`r2_creative_f8.png`) |
| creative, `/arsenal menu` | dialog opens |
| `TestMenuMode Off`, creative: `/arsenal menu` and F8 | refused ("turned off on this server") |
| `TestMenuMode Always`, survival, F8 | dialog opens |
| `/arsenal config EnableTestMenu` | "Unknown setting" (the legacy key is gone from the file) |

The old `true`/`false` conversion was checked with a dedicated-server boot with a seeded config (see Verification).

## 2. `/arsenal` root privilege

W3 was right: `ChatCommandImpl.Incomplete` is true while a command has no privilege, and the server refuses every subcommand of an incomplete root. `ArsenalCommands.Register` now sets `RequiresPrivilege(Privilege.chat)` on the root (subcommands keep their own privileges); `AdminCommands` and `GoreBodyCommands` also guard with `GetOrCreate` + `if (root.Incomplete)`. Verified through real chat commands in game (sent from the client, so they go through the command API): `/arsenal kit bags`, `/arsenal menu`, `/arsenal reloadconfig`, `/arsenal status`, `/arsenal config ...`, `/arsenal loottest`, `/arsenal gore info` all execute (no "Incomplete command").

## 3. B1 tips (`src/Onboarding/TipsSystem.cs`)

Own client `ModSystem`. A 250 ms tick (after the first `LevelFinalize`, stopped on leaving the world) looks at the held item and the inventory:

| Tip | Trigger |
|---|---|
| `firearm` | a `MAItemFirearm` is the active hotbar item; the text names the real keys of reload, fire mode, ammo type and inspect |
| `grenade` | a `MAItemGrenade` is held |
| `jam` | the held gun has `ma:jammed`; names the reload key |
| `noammo` | empty magazine and no ammo of its caliber in the inventory for about 2 s (not in creative) |
| `bench` | looking at a Gunsmith Bench (`CurrentBlockSelection`) |
| `rusted` | a rusted gun is in the hotbar or backpack (checked once a second) |
| `settings` | 45 s after the first firearm tip: points to `.maconfig`, the bench Settings button and `.arsenal tips off`; mentions gore, hit markers, HUD |

- Shown through `TriggerIngameDiscovery`, one at a time with at least 7 s between toasts (a queue), marked seen when shown.
- Stored in `ModConfig/modernarsenal-tips.json` (`Enabled`, per player UID: `Seen`, `ConflictHash`).
- Client commands: `.arsenal tips [status|reset|on|off]`, `.arsenal settings`. `reset` replays every tip and the conflict notice.
- Every entry point is wrapped in `SafeRun.Guard` (context `client.tips`); problems are Warnings.

Verified in game: first firearm hold shows the toast with the real keys ("Left click fires, right click aims. R reloads, B fire mode, N ammo type, I inspect. Handbook: Modern Arsenal."); picking up a rusted gun shows the rusted tip once; a relaunch with the same tips file shows neither again (log: no `Showing tip` lines, `.arsenal tips status` says 2 already shown); `.arsenal tips reset` replays them, spaced 7 s apart; `.arsenal tips off` / `on` / `status` work; the settings tip fired 45 s after the first (log). Not exercised in game: the `jam`, `noammo`, `grenade` and `bench` triggers (same code path as the others; the bench look needs a camera aimed at the bench). Rebinding R would show the new key (the text is built from `GetHotKeyByCode(...).CurrentMapping`, not exercised).

## 4. B2 hotkey conflicts (`src/Onboarding/KeyConflicts.cs`)

After the first `LevelFinalize`, each of our five hotkeys (reload, fire mode, ammo type, inspect, test menu) is compared (key, Ctrl, Alt, Shift) with every other entry of `capi.Input.HotKeys`. One chat line per clash: "Modern Arsenal: [R] is also bound to "<name>". Our "<our hotkey name>" key only acts while you hold a firearm; rebind either one in Settings > Controls if they interfere." The hash of the clash set is stored per player, so the same clash set is reported once; a changed set is reported again; no clash prints nothing.

Verified with a scratch test mod that registers a dummy hotkey on R: the notice appears once (log and chat); a relaunch with the same clash prints nothing; after `.arsenal tips reset` it prints again (reset clears the stored hash on purpose). A real Radial Menu was not installed. Limitation: a mod that reads raw keys (a hold-R radial menu that does not register a `HotKey`) cannot be detected from `Input.HotKeys`.

## 5. B3 bench Settings button

`GuiDialogGunsmith.cs` (normal view) and `GuiDialogGunsmith.Restore.cs` (restore view) each get a small "Settings" button (`bench-settings`), placed in the free corner below the stats panel / below the slots. It runs `capi.TriggerChatMessage(".maconfig")` inside `SafeRun.Guard`, which opens the client settings dialog (or whatever `.maconfig` does). `.arsenal settings` does the same. Verified in game: the dialog shows the button (bottom right, `r6_bench_opens_composed.png`), and clicking it (the scratch test mod invokes the button handler, there is no mouse in the harness) opens the `.maconfig` settings dialog (`r4_settings_from_bench.png`); `.arsenal settings` is registered with the same effect. The restore view has the same button (bottom left); it was compiled but not looked at. **Bonus fix found while testing:** an empty bench opened as a blank dialog until the first slot change, because the constructor composes before the dialog is open (`SetupDialog` returns early) and `OnGuiOpened` never composed. `OnGuiOpened` now enqueues `SetupDialog`; verified that the dialog appears at once.

## 6. B4 DisabledGuns closes the loop

- **Rusted loot:** `MABlockBehaviorRustedLoot.Pick` skips `rustedgun-<id>` entries of disabled guns (the roll is made among the others; a group with only disabled guns drops nothing). Ammo and parts are unaffected.
- **Restoration:** `RestoreRules.Validate` returns `bench-err-restore-disabled` ("This gun is disabled on this server and cannot be restored.") before any part check; this reaches the server path (`TryStartRestore`, `FinishRestore`) and the GUI, whose status line shows the same text instead of the restore hint (the Restore button stays disabled).
- **Traders (runtime filter, no static patch change):** `Restoration/TraderFilter.cs` hooks `OnEntityLoaded` and `OnEntitySpawn`. For every `EntityTradingHumanoid` it removes the disabled `modernarsenal:gun-*` rows from the entity's own `TradeProps.Selling.List` (the list is deserialised per entity in `Initialize`, server side) and empties a stock slot that already holds one. A 5 s check notices a changed `DisabledGuns` (`/arsenal reloadconfig`, `/arsenal config`) and re-applies it to all loaded traders. Limits: re-enabling a gun brings it back only after the trader entity is loaded again (relog or chunk reload); only our own gun rows are touched. This was compiled and boots, but a trader was not visited in game (no trader in the superflat test world), so the trader filter is untested at runtime.
- Verified in game: with `DisabledGuns = [m1911, m9]` and `RustedGunLootMult 20`, 400 broken tool vessels gave 364 rusted guns and none were M1911 or M9; with the list cleared (same run) 357 rusted guns including M1911 (74) and M9 (75).

## 7. B5 loot vessel as a behaviour

- `patches/lootvessel.json` is now `op: add`, `path: /behaviors/-`, value `{ "name": "MARustedLoot" }` (the vanilla file already has a `behaviors` array). `grep '"/class"' patches/` is empty. The generator `tools/datagen/gen-rusted.js` was updated to write the same file (targeted edit, so a regeneration does not bring the class swap back).
- `MABlockLootVessel` (class) is gone; `MABlockBehaviorRustedLoot` is registered with `RegisterBlockBehaviorClass("MARustedLoot", ...)`. The loot-table types and the roll code moved into `Restoration/RustedLootBehavior.cs`.
- **Deviation from the plan, with the reason:** the plan said to override `BlockBehavior.GetDrops`. Decompiling shows `BlockLootVessel.GetDrops` overrides the base method and never asks the behaviours, so a `GetDrops` behaviour would never run for this block. `Block.OnBlockBroken` does call every behaviour's `OnBlockBroken` first (with `handling` left at `PassThrough` the vanilla drops and the block removal are unchanged), so the behaviour rolls there and spawns the extra stacks with `world.SpawnItemEntity`. Consequences: creative breaks drop nothing (like vanilla); vessels destroyed by an explosion do not get rusted loot (the class swap used to cover that); the vanilla "whole vessel kept" roll (`wholeVesselLootChance` stat) is not observable, so our rolls are skipped with that probability (only relevant with that stat modifier).
- **Server-side test:** new `/arsenal loottest [count] [type]` (`controlserver`, in `Admin/`): places a real `lootvessel-<type>` above the player, calls `OnBlockBroken` (the real break path), counts the spawned item entities (via `OnEntitySpawn`) and removes them. Results in game (400 tool vessels): 835 vanilla stacks and 364 rusted guns / 400 parts / 400 ammo stacks at `RustedGunLootMult 20` (the cap makes every roll succeed), proving both the vanilla and the rusted drops come out of the same break. The rate at the default multiplier was not measured; the chance table is unchanged from the class version (rolled the same way). A boot test shows 0 patch errors for `lootvessel.json`.

## 8. B6 admin commands (`src/Admin/`)

Own server `ModSystem` (`AdminSystem`, `ExecuteOrder` 0.5). Registered with `GetOrCreate("arsenal")`.

- **`/arsenal status`** (privilege `chat`, any player): version; guns enabled/disabled (with ids); damage and headshot/recoil/spread/reload multipliers; jamming, durability, noise and ammo-type switches; explosions, glass, rusted loot on/off and multiplier; gore on/off, max level, active gibs (from `GibRegistry`) and decal count (read from the client decal store when singleplayer runs both sides, else "per client (see .madecals)"); players online and how many hold a firearm (stands in for "tracked shooters": the shooter state dictionary is private to `FirearmServer`, which is not ours to edit); test menu mode.
- **`/arsenal config [key] [value]`** (`controlserver`): no key lists every setting (nested as `Gore.MaxGibs`); a key prints its value; a key and value edits `ModConfig/modernarsenal.json` as a `JObject`, converts the text to the JSON type of the current value (bool: true/false/on/off/yes/no/1/0, numbers, strings, string lists comma separated or `none`), validates the whole edited document by deserialising it to `ArsenalConfig` before saving, stores it and calls `ArsenalConfig.Reload` (which re-syncs every client). Unknown keys give an error listing the valid keys; `TestMenuMode` is validated against the three modes; `GunOverrides` and other objects are refused ("edit the file"). `ArsenalConfig.cs` needed no edit for this beyond the test-menu field. A log Notification records each change.
- **`/arsenal loottest`**: see B5.
- **Startup line** (once at `GameReady`): `Modern Arsenal 0.2.0: 14 guns (0 disabled), ammo types on, jamming on, durability on, damage x1 (players x1), noise x1, explosions break blocks off, rusted loot on (x1), gore on (max level 2), test menu Creative`.

Verified in game: status output, config list/get/set (`GlobalDamageMult 0.5` -> `GlobalDamageMult = 0.5 (saved, applied and sent to 1 player(s))`, read back, reset to 1), unknown key error, `TestMenuMode Bogus` error, `DisabledGuns m1911,m9` and `DisabledGuns none`, the startup line in the server log. The privilege error for a non-admin was not exercised (only the singleplayer owner was available); the privilege is declared on the subcommand like the existing ones.

## 9. B7 messages

`docs/lang-keys-polish.json` (an override file of `tools/datagen/merge-lang.js`, applied after the normal files, so a `gen.js` full run keeps it): `err-noammo` "No {0} ammunition. Craft it (handbook: Modern Arsenal) or buy it from traders.", `tooltip-disabled` "Disabled by the server (cannot be fired or crafted)", `testmenu-disabled`, `cmd-menu-desc`. `ammo-none-left` was left to Phase 2 as planned (its call site is in `FirearmClient`).

## 10. Lang files (merged with `tools/datagen/merge-lang.js`)

- `docs/lang-keys-onboarding.json`: tips, key-conflict line, `.arsenal` client command texts, `bench-settings`.
- `docs/lang-keys-admin.json`: `admin-*`, `cmd-status/config/loottest-desc`, `bench-err-restore-disabled`, `testmenu-creative-only`.
- `docs/lang-keys-polish.json`: the four overrides above.
- Tip texts are kept to about 110 characters: the vanilla discovery toast uses a large serif font and a long text covers the upper third of the screen.

## Verification

- **Build** into separate dirs (`obj/wsb/`, `bin/wsb/`, `obj/wsb2/`): `Build succeeded`, 0 errors.
- **Validators:** `validate-json.js` 0 errors; `validate-refs.js` 0 errors (133 warnings, all pre-existing texture/shape notes).
- **Boot test** (dedicated server, scratch dir, built zip): `errors=0`, 0 ModernArsenal warnings, mods listed incl. `ModernArsenal.Admin.AdminSystem`, startup line printed. A second boot with a seeded legacy `{"EnableTestMenu": false}` config converted it: startup line says `test menu Off` and the re-saved file has `"TestMenuMode": "Off"` and no `EnableTestMenu`. The default config re-saves as `"TestMenuMode": "Creative"`. (A boot test during the run also saw WS-A's `handbook-extra.json` patch errors; they were gone in the final zip.)
- **In game** (AutoShot harness started with `run.ps1 -BuildTag wsb` on the scratch dir `scratchpad/vsclient-wsb`, only a copy of `clientsettings.json`, deleted afterwards; my own scratch test mod `wsbtest` drove the chat commands, hotkeys and screenshots; nothing under `%APPDATA%\VintagestoryData` was touched, the other Vintage Story process was left alone). Findings above.

## Notes for other workstreams

- **WS-A (README/FAQ):** the config table must replace `EnableTestMenu` with `TestMenuMode` (Off / Creative / Always, default Creative; creative mode required; legacy true/false still read), list `/arsenal status`, `/arsenal config`, `/arsenal loottest`, the client commands `.arsenal tips|settings`, the tips file `ModConfig/modernarsenal-tips.json`, and that vessels destroyed by explosions give no rusted loot. Trader filtering is now runtime (DisabledGuns), so the "traders still sell it" limitation in the audit no longer applies.
- **Hotkey name** `hotkey-testmenu` is WS-A's (guide file: "Modern Arsenal: test menu (creative)").
- `patches/handbook-extra.json` (WS-A) logged one patch Error per gun at server start in the in-game runs ("/attributes/handbook/extraSections ... invalid"); the final boot test was clean.
- A "Found closing tag char > but no tag was opened" Error appears twice in the client log at world load (rich text with a stray `>`); not traced to a specific lang string, none of the WS-B strings contains angle brackets except the existing `cmd-maconfig-desc` usage text.
