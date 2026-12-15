# 0.520.0-pre.4 Native first-person arms

Branch v052-nativearms (from c0f6e62). A client setting picks the look of the first-person arms that hold guns and grenades: **Native** (new, the default) draws Vintage Story's own blocky arm (upper arm, forearm, block hand, no fingers) in the character's real skin and worn clothes; **Gloved** is the shaped arm with fingers from 0.510 (docs/reports/fp-arms.md), unchanged. Both are posed by the same IK rig, so every hold, reload, inspect, unjam, bayonet and grenade clip works for both.

## Built

### Setting
- `FpArmsStyle` = `native` (default) or `gloved` in `ModConfig/modernarsenal-client.json` (`ClientConfig.cs`). Unknown values fall back to `native` with one config warning. `.maconfig set FpArmsStyle gloved` works. In the settings window (view model tab, under the gun FOV) it is a drop-down (`ClientConfigUi.cs`, a new row kind with step -1 = choice list; labels `cfg-FpArmsStyle-native` / `-gloved`). For ConfigLib, `gen-feedback.js` rows take an optional 9th element `values`, which becomes `"values": [...]` instead of a range in `config/configlib-patches.json`.
- Live: the renderer reads the setting every frame, so switching needs no re-equip (in-game shots `x_live_a/b/c`). `KeepFpHands` still overrides both styles: the vanilla hands, no mod arms.
- Lang: `FpArmsStyle`, `FpArmsStyleComment`, `cfg-FpArmsStyle-native`, `cfg-FpArmsStyle-gloved` plus the handbook "Your hands" paragraph (`handbook-controls-text`, from `gen-guide.js`). Machine-drafted in all 8 languages; `lang-coverage.js` reports 0 errors. README feature line and settings table, FAQ (shader mods line), ModDB description and MODDB.md no longer say the arms are always gloved.

### How the Native arms are made (`NativeArms.cs`; JS twin `tools/shapepreview/native-arms.js`)
1. **The player's own shape, dressed.** The arm is built from a copy of the local player's loaded shape (`Properties.Client.LoadedShapeForEntity`, seraph-faceless). Every worn item in the character inventory is step-parented onto that copy with the game's own `EntityBehaviorContainer.addGearToShape`, the same call vanilla uses to dress the seraph. The player's real shape, mesh and animator are never touched, and Harmony is not used. Textures: codes the player entity defines (`seraph` = the composited skin with the chosen skin colour, in the entity atlas at `skinTexPos`) go to the player renderer first, then the garment textures collected while dressing.
2. **Cut.** The `UpperArmR/L` and `LowerArmR/L` subtrees (skin plus every garment shell on them) are flattened into the arm's frame; the arm's own rest rotation is dropped because the IK poses it, and rotated garment parts are kept whole. The lower arm is cut at the wrist, 2 seraph units from its end. The side faces' UVs are cut to match, so sleeve hems and glove cuffs stay where they belong. The hand piece reaches 0.5 units back into the forearm, so a bent wrist shows no gap.
3. **Map onto the IK bones.** The three pieces (upper arm, forearm, block hand) are tesselated with the game tesselator and transformed into the bone-local frames of `ArmsSolver` (X distal, Y back of the hand, thumb on -Z; the left arm is mirrored like the gloved one). The lengths come from the rig (`upperLen`, `foreLen`), so shoulder, elbow and hand anchors are exactly those of the gloved arms. Girth: 1.25 (upper arm) and 1.2 (forearm) rig units per seraph unit; the different values avoid z-fighting at the elbow. Hand: 1.6 x length, 1.1 x girth, offset [0.15, -0.6, 0.45] from the wrist (toward the palm and the little finger). These numbers are in `config/fparms.json` `native`, written by `tools/modelgen/gen-arms.js`.
4. **Cache and cost.** The meshes are rebuilt only when the worn gear, hidden clothing or the skin's atlas slot change; that is polled once a second with a hash over the character slots. A skin colour change re-renders into the same atlas slot, so it shows without a rebuild. Drawing costs 6 draw calls per frame (the gloved arms cost about 38). Up to 4 outfits are cached.
5. **Fallback.** If the player shape cannot be used (no renderer or skin yet, or another mod replaced the shape and the arm elements are missing), a generated stand-in `shapes/entity/fparms-native.json` (blocky skin arms with long / short sleeve shells) is tinted from the existing `OutfitSampler`, one warning is logged and drawing continues. If even that fails, the gloved arms are drawn. In-game the stand-in never ran: all builds in every run used the player shape (debug log `Native first-person arms built from the player shape (n garment(s))`). The stand-in was only seen in the emulator (`--outfit nfield / nshort`).

### Gore hook
`ArmsSolver.HandMatrix` is unchanged. `GloveBackX/Y/Z` now return the back of the block hand while Native arms are drawn (`ViewModelRenderer.NativeArmsDrawn`) and the glove values otherwise. No code calls the hook yet, so this keeps it correct; there was nothing to test in game.

## Bug found in game
Round 1: bare arms were invisible, and only garment shells were drawn. The diagnostic dump (env `MA_NATIVEARMS_DIAG=1`) showed that a worn garment brings its own `seraph` texture code into the collected textures, so the skin faces sampled the garment's base texture (atlas 0.051,0.266) instead of the composited skin (0.420,0.313). Fixed by asking the player renderer first for codes the entity itself defines. The faceless hidden tool elements of the seraph hand (Knife, saw, Shovel1) are now skipped too.

## Tuning
Round 2 (in game, full sweep) showed that at ADS the support hand's thumb side rose beside the front sight on the M4A1, Win 21 and SMLE (the block hand is wider than the gloved fingers that wrap under the handguard). The hand was shifted 0.45 units toward the little finger (emulator: M4A1 ADS hand top lower; M1911 grip, trigger and magazine base still clear) and the full run repeated. No per-gun anchor changes were needed; the Win 21 support anchors (parallel branch v052-win21hand) were not touched.

## In-game evidence
`powershell -File tools/shapepreview/autoshot/v052-nativearms-run.ps1` (`v052-nativearms-shots.js`, scratch data path, inside the AutoShot lock). It took 165 shots / 222 captures per round, three full rounds and two short diagnostic rounds. Each round covers:
- both styles, long-sleeved hunter shirt: all 25 guns at the hip and ADS, plus reload frames for one gun per category (M1911, S&W 27, MP5, M4A1, Marlin 336, R870, Win 21, Barrett, M249, RPG-7);
- both styles x three outfits: bare arms (no shirt, skin5), long shirt (skin4), short-sleeved commoner shirt + hunter gloves (skin14): M4A1 hip and reload, M1911, R870 shell feed, grenade cook;
- Native only: sprint (rifle, pistol), inspect, foregrip at ADS, grenade hold / throw, flashbang, M249 and Lewis bipods crouched behind a wall, the tripod gunner (hip and ADS), cave light, live switching native -> gloved -> native on a held AK-47.

Before (gloved) / after (native), same pose and outfit. Rows: bare arms, long shirt, short shirt + gloves (M4A1, M1911), R870 shell feed, grenade cook. With no shirt the gloved style falls back to its field-jacket default; the native arm shows the real bare skin (skin5, a near-white seraph skin, see the skin check below), and with gloves it shows the hunter gloves and the short sleeve:

![before / after](img/v052-nativearms/before-after.jpg)

Native across the categories (pistol, revolver reload, SMGs, rifles, lever reload, Win 21 hip and ADS, SPAS-12 ADS, Barrett and M249 reload, BAR, M79, RPG-7, M4A1 ADS):

![categories](img/v052-nativearms/native-categories.jpg)

Situations: sprint, inspect, grenade throw, flashbang, bipod, tripod gunner, cave light, live switch (native / gloved / native), grenade cook with gloves:

![situations](img/v052-nativearms/native-situations.jpg)

### Skin check (lead review: "the bare native arm is flat white, the gloved wrist is tan")
I checked whether the bare native arm really shows the character's composited skin or a blank / wrong atlas region or blown exposure. Set `skincheck` of the shot list puts bare arms in skin5 (the pale skin of the bare rows) and skin8 (dark) next to each other: native first person, the same character in third person (same scene and light), and KeepFpHands. The vanilla first-person hand does not show in the harness (it runs with `hideFpHands`), so third person is the vanilla reference.

![skin check](img/v052-nativearms/skin-check.jpg)

- **The native arm follows the base skin:** skin5 renders pale, skin8 dark blue-grey, the same tones as the third-person arm of the same character (right: third-person crops, skin5 / skin8).
- **Measured on the lit forearm face, first person:** skin5 (228, 227, 225), skin8 (99, 103, 113). The textures average (207, 212, 223) and (82, 87, 99), so the arm is the texel times about 1.05. That is the view model's exposure (`lighting.exposure` 1.18 x `arms.exposure` 0.88 = 1.04, the same factor the gloved arms use) under warm sunlight; nothing clips. Texel noise is visible in a full-size crop (about 7 texels across the forearm). The third-person arm is darker on its side faces (world side shading); the skin5 / skin8 ratio is the same.
- **The diagnostic dump** (`MA_NATIVEARMS_DIAG=1`) shows the skin faces mapped into the composited skin at `skinTexPos` (atlas 182, 0.420 / 0.313) with the seraph UVs (`textureSizes.seraph` 32 x 76).
- **The tan in the gloved style is not the skin:** `OutfitSampler.ClampSkin` caps the brightness of pale skins and forces a warm hue on purpose (0.510, "pale skins read as a blank grey-white forearm under the glove").

Conclusion: no bug. skin5 is a near-white seraph skin, and the native arm shows it as the game does. Nothing was changed. If a softer look is wanted for pale skins in first person, a capped native exposure would be a taste decision for the user, not a fix.

Logs: no Modern Arsenal warning or error. The client logs the known vanilla `GuiScreenRunningGame.RenderToPrimary` NullReferenceException after AutoShot quits (shutdown race, see docs/reports/gore-w2.md), as in every harness run.

## Checks
`node tools/modelgen/gen-arms.js`, `gen-feedback.js`, `gen-guide.js` + `merge-lang.js` re-run: no diff. `validate-json` OK, `validate-refs` 0 errors (158 warnings, none in these files), `lang-coverage` 0 errors, `dotnet test` 892 passed (6 new cases: `FpArmsStyleIsSanitised`, `FpArmsStyleDefaultsToNativeAndStaysOutOfTheFile`), `tools/release.ps1 -Check`: all 15 steps PASS (validators, loudness, tests, Release build, headless boot test errors=0).

## Decisions
- **Native is the default for everyone**, including existing players, because the key is new. `FpArmsStyle gloved` brings back the old look.
- **Seraph skin colours are shown as they are** (pale, grey, blue-green tones). The gloved style approximates human tones; the native arm is what the character really looks like in third person.
- **No fingers** on the native hand, by design (the vanilla look). It closes over the grip like the gloved fist; the trigger finger is not modelled.
- Only the character inventory is dressed (clothes, gloves, armor, arm accessories). Backpack-slot gear is not drawn on the arms.

## Open
- ConfigLib's `"values"` key for a string drop-down follows ConfigLib's format as documented but is unverified: ConfigLib is not installed locally. The built-in `.maconfig` window was checked by building, not by a screenshot of the window.
- The tinted stand-in (fallback) path is verified in the emulator only.
- A modded garment whose shape is not step-parented the vanilla way may be missing from the arm (its build is skipped with a debug line; the rest still draws).
- Win 21 ADS: a corner of the support hand can still show beside the bead (shots `native_sweep_win21_ads`); per-gun tuning there is left to v052-win21hand, which owns those anchors.
