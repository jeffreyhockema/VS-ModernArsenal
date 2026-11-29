# 0.520 in-game sound test

A dev / tester tool: listen to every sound of the mod in context, rate it, write notes and tune each sound's volume live. The saved volumes are meant to be baked into the defaults in a later step; **nothing was baked in here** (all gains default to 1.0). How to use it: [DEVELOPMENT.md "Sound test"](../DEVELOPMENT.md#sound-test).

## What was built

- **Availability**: only where the F8 test menu is (`TestMenuGate`: `TestMenuMode`, `gamemode` privilege). Panel hotkey **K** (rebindable) and a "Sound test" button on the Utilities tab of the F8 menu. Five more hotkeys act only while a session is active and pass through otherwise (they are `CharacterControls` hotkeys whose handlers return false without a session):

  | Key | Code | Action |
  |---|---|---|
  | `K` | `modernarsenal-soundtest` | panel (GUI hotkey) |
  | `[` / `]` | `...-down` / `...-up` | selected sound -10 % / +10 % |
  | `\` | `...-sound` | next sound of the test |
  | `;` / `'` | `...-prev` / `...-next` | previous / next test (equips it) |

  All six are named "Modern Arsenal: sound test ..." in Settings > Controls and are in the key-conflict check (`KeyConflicts.OurCodes`; K is "acts always"). Free in vanilla per `API_NOTES.md` section 12 (`.` is the client command key, so it was not used).
- **Catalog** (`Debug/SoundTestCatalog.cs`): 38 tests in 14 groups: one per gun (24 guns incl. the Lewis gun; the sw27 test has the cylinder sounds, the Garand the en-bloc ping, the pump guns the pump sounds, the LMGs the feed cover and belt), M79 and M4A1+M203 with 40 mm (dud, explosion), RPG-7 (rocket loop, explosion), frag grenade (pin, throw, bounce, explosion), flashbang (bang, tinnitus), suppressed pistol (M9) and rifle (M4A1), clicks and jams (a worn M4A1 at 6 % durability: dry fire, fire mode, jam, unjam, slide release), bayonet (AK-47 + 6Kh2, thrust at an inert drifter), impacts and gore (flesh, headshots and gibs, steel / gel / melon targets), bullet flight and distant shots (preview-only), gunsmith bench, and holster / sling / rack / tripod. Each test lists at most 8 sounds (base keys; numbered variants count as one), a loadout of at most 10 hotbar slots and an optional setup.
- **Coverage**: every one of the 124 sound bases under `sounds/**` is in at least one test; the exclusion list is empty. `SoundTestCatalogTests` enforces this (a new sound without a test fails the build), checks that every listed file exists, that every gun has a test, that the English texts exist, and the key rules of `SoundTuning`.
- **Equip** (`TestOp.SoundTestEquip`, server): overwrites hotbar slots 1..N with the test's loadout (gun loaded to its effective magazine with the listed attachments installed, one stack of its ammo, grenades, blocks ...), selects slot 1, leaves the rest of the inventory alone; creative and survival; gated per action like every test-menu op; the client sends only a test id and the server builds the stacks from its own catalog. **Setup** (`SoundTestSetup`): removes the player's own earlier test spawns and builds the test's setup ahead of the player (dummy, inert creatures through the existing spawn code, steel / gel / melon target blocks from a three-code whitelist). "Infinite ammo" is the existing `TestToggle.InfiniteAmmo`.
- **Live gains** (`Shared/SoundTuning.cs`): table base key -> factor (0 to 3, shown as 0 to 300 % and dB), applied in `SoundUtil.PlayAt` / `PlayUi`, the explosion helper (client branch and server fallback; the server broadcasts to clients that go through `SoundUtil`), the view-model component sounds (`ViewModelAnimator.PlaySound`), the three `LoadSound` call sites (rocket loop, tinnitus, ear ring) and every direct `PlaySoundAt` call site (gib squish, steel target, bench, holster client and server, gun rack, tripod, target dummy). The factor is 1 unless a session is active and "Apply tuned volumes" is on. Static table: in singleplayer the integrated server shares it; in multiplayer only the local client's playback is affected.
- **Panel** (`GuiDialogSoundTest`): scrollable test list with done / rated markers (custom element, mouse wheel), title, instructions, Equip / Set up / Reset, three switches (infinite ammo, apply tuned volumes, equip and set up on select), a row per sound (name = select for the HUD keys, gain slider, % and dB, Play), preview distance (at the player, 10, 30, 100 m ahead, positional with the sound's range; UI sounds and ear ringing play relative to the listener), loudness felt (-3 .. +3), quality (1 to 5), notes (text area), ten vanilla comparison sounds (anvil, three explosions, tool break, tree fall, bow, arrow impact, wolf growl, thunder; all verified in `G:\Games\Vintagestory\assets` and played through the game / survival domains), Prev / Next / Mark done / End session. The layout measures itself: when the dialog is taller or wider than the window it shrinks every size and font and lays out again (up to four passes).
- **HUD strip** (`HudSoundTest`, panel closed, session active): `Sound test 8/38 - M4A1 (5.56)` and `> weapon/m4a1-fire 120 % (+1.6 dB) | [ ] volume - \ next sound - ; ' test - K panel | <last server message>`, with the keys read from the real hotkey mappings.
- **Persistence**: `ModConfig/modernarsenal-soundtest.json` (`LoadModConfig` / `StoreModConfig`), autosaved 350 ms after every change (and on close, session end, dispose); per test `Rating`, `Loudness`, `Notes`, `Done`, `Updated`; per sound `Gains`; `Saved`, `ModVersion`, `ApplyTuned`, `AutoSetup`, `CurrentTest`, `PreviewDistance`. Gains load when the client starts and apply only during a session.
- **Report tool**: `node tools/soundsrc/soundtest-report.js <json> [--out file]` prints the tests with ratings and notes, the tuned sounds grouped by the loudness classes read from `tools/soundsrc/loudness.js`, and numbered proposals: a class target change when several sounds of one class were tuned together (within 2 dB), otherwise per file (own target in CLASSES or the call-site volume with its file:line), plus the "loudness felt" list.

## Verification

- `dotnet test`: 706 passed (11 new). `build.ps1`, `boot-test.ps1 -FailOnError` (errors=0), `validate-json`, `validate-refs` (0 errors), `validate-completeness`, `check-guide-links`, `test-ballistics`, `loudness.js --check` all pass; `merge-lang.js --check` is current. `release.ps1` stops at the known lang-coverage step (untranslated keys; the new keys are English only on purpose).
- In the real client with AutoShot (`tools/shapepreview/autoshot/v052-soundtest-run.ps1`, shot keys `soundtest:N`, `soundtest-hud:N`, `soundtest-act:...`), screenshots in `docs/reports/img/v052-soundtest/` (panel at 1600x900 and 1280x720, GUI scale 1.5; HUD strip with the equipped M4A1). The client log shows the session, equip, preview and gain lines:

  ```
  Sound test: session started (38 tests, 0 tuned sounds, apply=True)
  Sound test: test 8/38 m4a1
  Sound test m4a1: equipped 2 hotbar slot(s) for <player>          (server)
  Sound test: preview weapon/m4a1-fire at 10 m, range 96, gain 1.00
  Sound test: gain weapon/m4a1-fire = 110 % (+0.8 dB)
  Sound test: gain weapon/m4a1-fire = 120 % (+1.6 dB)
  Sound test: played weapon/m4a1-fire gain 1.20 (+1.6 dB)           (a real shot)
  Sound test: played weapon/casing gain 1.00 (+0.0 dB)
  Sound test: gain weapon/reload-rifle = 90 % (-0.9 dB)
  Sound test: vanilla game:sounds/effect/anvilhit at 10 m, range 48
  Sound test: session ended
  ```
  AutoShot mutes all sound volumes, so the gains were verified through these log lines (every played tuned sound logs its key and factor, at most every 250 ms per key), not by ear.

## Known limitations

- Multiplayer: the table lives in the local client process. Sounds the client plays are tuned, including other players' shots and explosions (they arrive as packets and are played by `SoundUtil` on the client), but sounds the dedicated server itself plays through `PlaySoundAt` (gib harvest, bench, holster, rack, tripod, steel target) keep the shipped volume.
- The ear-ring sound's volume is clamped to 1.0 by the sound engine call (gain above 100 % cannot make it louder when its base volume is already at the clamp).
- Bullet crack / whiz / ricochet and the distant shot sounds cannot be triggered alone with the test gun: use the Play buttons (the tests are marked "preview only").
- Equip overwrites only the first N hotbar slots, so items of a longer earlier test can remain in the later slots.
- At a large GUI scale on a small window (for example 1280x720 at scale 1.5 or 2) the panel shrinks its fonts and rows to fit; at scale 2 on 720p the text is small. The AutoShot screenshots use GUI scale 1.5.
- Only 38 of the player-facing situations are tests; vanilla sounds the mod does not play itself are only in the comparison row.
