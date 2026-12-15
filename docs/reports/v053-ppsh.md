# v053-ppsh: the 7.62x25mm Tokarev caliber and the PPSh-41 with its 71-round drum (0.520.0-pre.4)

Branch `v053-ppsh` (cut from `v051-integration` @ 0f5e75c, worktree `~Projects\VS Arsenal-v053\ppsh`). Never pushed, never installed.

## 1. The 7.62x25mm Tokarev caliber (`762x25`)

Data: `tools/datagen/ballistics-data-v053-762x25.js` (merged by `ballistics-data.js`), sources in the file.

| Load | Bullet | Velocity (269 mm) | Energy | Notes |
|---|---|---|---|---|
| `ammo-762x25` 85 gr Type P ball | 85.5 gr FMJ, BC 0.129 G1 (borrowed from S&B's 85 gr FMJ RN) | 490 m/s | 491 ft-lbf (665 J) | PPSh 488 m/s (en.wiki), ru.wiki ~500 |
| `ammo-762x25-ap` 85 gr Pst steel core | 85.5 gr, steel core, BC 0.13 (est.) | 484 m/s (1590 fps) | 480 ft-lbf | factory-only; 430 m/s from the TT-33 moved to 269 mm |

- Reference barrel 269 mm (the PPSh), 0.35 m/s per mm (TT-33 vs PPSh service figures 0.33, S&B 0.39).
- Case: rimless bottleneck pistol case, brass, Boxer small pistol primer (`primer`), 6 reloads (bottleneck necks split early:
  ppsh41.com reloading notes), split chances between pistol and rifle cases; batch 30 like the other pistol cases, so the crude press
  loads 10 per craft. Powder: Accurate No. 7, 7.4 gr (Lee 85 to 86 gr data, 7.1 to 7.7 gr). Black powder load, case die, pull-down recipe,
  corroded round (`ammocorroded-762x25`, also added to `CorrodedRounds.cs`), loot and trader casings follow the existing families.
- `test-ballistics.js`: the solver flies the borrowed BC from S&B's 1857 fps against S&B's own 25 / 50 / 100 yd table (within 3 %), both
  energies, bullet component sums and the black-powder load all pass.
- Plumbing touched (appended blocks only): ballistics-data, ammo-types, gen-handloading, gen-rusted, gen-guide, gen-v06-smallwins,
  gen-v07-bridge (data + model), modelgen-misc, texgen-misc (cartridge / case / box art), validate-completeness, derive-transforms,
  `BridgeRules.GunCount` 26, `CamoUtil`, `SoundTestCatalog`, Quivers and Sheaths compat patch (pouch and bandolier accept it).

## 2. The PPSh-41 (`gun-ppsh`)

Data row in `tools/datagen/v052-guns.json`: smg, 1941 (`eras.json`), 7.62x25, 1000 rpm, auto + semi, 71-round drum, 4.0 s drum change,
reliability 0.94, steel tier. The 35-round box magazine (1942) is not modelled: one magazine per gun as elsewhere in the mod.

### Damage and recipe (balance rule from the lead, 2026-12-15)

- Base = Garand 10.5 x (E / 3390 J)^0.6, with the Type P ball from the 269 mm barrel: 665 J -> 10.5 x 0.196^0.6 = **3.95**.
- Handgun / SMG premium **1.5** (M9 1.52, M1911 1.71, Thompson and UMP45 1.6, MP5 1.29, being retuned to 5.0 = about 1.43; the lead's
  later note asks for 1.45 to 1.5): 3.95 x 1.5 = **5.9** per shot (1.45 would give 5.7 and 47.2 DPS, still two plates).
- Sustained DPS at 10 m: 5.9 x 0.964 (energy left at 10 m, ^0.6) x 71 / (71 x 0.06 s + 4.0 s) = **48.9** -> the 43+ band: **two
  steel plates** (`game:metalplate-steel`) in the recipe (`BrS / PMS / _P_`, steel tier). Burst DPS at the muzzle 98 (Thompson 65, MP5 60).
- `gen.js` had no plate ingredient yet: a `PLATE` key (next to `PLANK`) maps to `game:metalplate-steel` and counts in the cost sheet.
  This may overlap with the lead's plate rollout for the other guns: keep whichever lands first.

### Model (`tools/modelgen/gen-v06g.js`, `PPSH-BLOCK`)

62 elements, 26.86 u long (839 mm; real 843 mm), walnut stock with the wrist and the butt plate, the round receiver, the ventilated
barrel jacket (octagonal with painted vent rows), the slanted compensator face with its hole, hooded front post, the L flip rear sight
(buckhorn notch between two guards), the cocking handle (a part: `charging_handle`, at rest = cocked, open bolt), selector ahead of
the trigger, magazine catch and the drum (`drum`, part `mag`) with hub, winding key and the feed tower. `stock()` gained an optional
butt-box length (`xs`, default 2.25: no change for the other guns). conn.js: 1 component; zfight: 0 pairs; validate-refs: 0.

**Photo overlay** (`tools/proportion/refs-v06p.json` rows `ppsh` and `ppsh_b`, `overlay.js --live NOFILL=1`): primary reference
Lposka's right side photo (Wikimedia Commons, CC BY-SA 3.0, not committed); cross-check Shuklin's photo (CC BY-SA 1.0, slightly
oblique, early tangent sight).

| Feature | before | after |
|---|---|---|
| Wrist top step at x 8.0 | 0.85 u | 0.09 u |
| Butt toe box below the belly line | 0.64 u | 0.10 to 0.15 u |
| Magwell front bottom | 0.55 u | < 0.1 u |
| Stock grip (wrist) front line | ~0.35 u | < 0.1 u |
| Receiver end cap | 0.30 u back | < 0.1 u |
| Selector | 0.30 u | < 0.1 u |
| Front hood length | 0.2 u per end | < 0.1 u |
| Trigger slant | reversed | matches |
| Cocking slot | 0.18 u high | < 0.1 u |
| Drum centre | +0.08 u | +0.08 u |
| Jacket, muzzle, sights, stock outline | | within 0.1 u |

![overlay on the primary photo (after)](img/v053-ppsh/overlay-after.jpg)

![cross-check on the second photo](img/v053-ppsh/overlay-b.jpg)

### First person (`v06g-viewmodel-seed.js`, `v06g-mech-clips.js`, `derive-anchors.js`, `gen-tppose.js`)

- Sight line: the rear notch at x 12.38 (mid-gun), ADS FOV 32 (the notch is small at the SMG lens otherwise).
- Clips: `ppsh-drum-empty` (drum out, new drum in, the right hand pulls the cocking handle from forward to back: open bolt, so after
  the last shot the bolt rests forward: `emptyLock` holds the handle forward on an empty gun), `ppsh-drum-tactical` (drum swap, no
  cocking), `ppsh-unjam` (handle back, forward, back), `ppsh-shot` (a parts-only grip clip: the handle runs forward and back every
  round, like the Lewis pan step). Sounds: `ppsh-drumout`, `ppsh-drumin`.
- Hands: right on the wrist (ADS zShift 1.25), left under the forend ahead of the drum (own frame `PPSH_L2`), its own sprint carry.
  Wrist audit (deg; lower is better): hip 11, ADS 25, half 11, sprint 9 (Thompson 13 / 12, SMLE 14 / 14). During the drum change the
  left hand holds the drum (any 80 at 0.44; the Thompson's drum clip is 82), cocking 28. ADS: 0 hand pixels in the sight window,
  ads-audit gun 16 %, hands 0 %. hand-clip: light contacts only (0.10; 0.25 thumb on the magazine catch in half sprint).
- Third person: long-gun group, left hand on the forend, drum mount point for the reload.

![emulator, gloved field arms](img/v053-ppsh/emu-arms-field.jpg)

![emulator, native arms bare](img/v053-ppsh/emu-arms-nbare.jpg)

![emulator, native arms with shirt](img/v053-ppsh/emu-arms-nshirt.jpg)

![action clips: empty gun, shot, drum empty reload, tactical, unjam](img/v053-ppsh/emu-mech-clips.jpg)

### Sounds

CC0 throughout. Shots: The Free Firearm Sound Library (P1, PPSh folder): `P_32P` 0.888 s, `P_30P` 15.086 s (pitch 0.98, treble -2)
and `P_30P` 11.419 s (pitch 1.02); the first pick for the second variant (`P_32P` 4.535) baked 2.8 LU too loud through the limiter and
was swapped. Class `smg` -21.2 pre -23.5, baked x3 like every gunfire: shipped -20.8 / -20.2 / -20.2 (avg -20.4, inside the +-1 band).
Drum out / in: rubberduck's 100 CC0 metal and wood SFX (P13) layered (lock, metal open, spring / hit, slam, lock), handling -30
(-30.3 / -30.1). Not listened to, only measured. CREDITS-SOUNDS.md, SOUNDS.md (the hand-written Gunfire bake / Gunfire distance sections
kept), README and sounds-sourced.md updated.

## 3. Checks

- Full chain `tools/release.ps1 -Models -Textures -SkipBoot`: every gen and validate step passes (validate-json, validate-refs with
  z-fight, validate-completeness) up to **validate: translations**, which fails as expected with en-only strings (see section 5). The
  steps after it were run by hand: check-guide-links (921 links, 0 broken), test-ballistics (all pass, including the new 7.62x25 block),
  loudness --check OK.
- `dotnet test`: **979 passed**, 0 failed. Three existing tests needed the new gun or caliber: the crude-press and handloading tests
  now count 7.62x25 as a pistol case (10 per craft), and the grip-clip test allows `ppsh-shot` (the third parts-only shot clip after the
  revolver and the Lewis pan).
- Build (Release + zip) OK; headless boot test **errors=0**, bridge self-test guns=26 with `762x25` as the 14th caliber.
- Model: conn.js 1 component, zfight 0 pairs, validate-refs 0. Wrist audit after all changes: hip 11, ADS 25, half 11, sprint 9; ADS hand
  pixels in the sight window 0.

## 4. In-game (AutoShot, `tools/shapepreview/autoshot/v053-ppsh-run.ps1`)

Real VS 1.22.7 client, survival, real 7.62x25 stacks in the hotbar, scratch data path `%TEMP%\ma-v053-ppsh-r<n>\vsclient` (cleaned up
after each run), build tag `v053-ppsh`. Both locks (`%LOCALAPPDATA%\vs-client.lock` with an owner file, `%TEMP%\ma-autoshot.lock`) are taken
by the run script before launch and released when the client exits; it waited for the other v053 streams. Shot list
`v053-ppsh-shots.js` (35 shots, 108 captures): hip, ADS at the horizon and at the wall target, sprint, single shots at hip and ADS with
6 frames after the shot (flash, cocking handle), tactical drum change and the change from empty with the real reload key (captured
live), the last round, fire after the reload, unjam, inspect, fire mode, frozen keyframes of every PPSh clip, dusk / night / cave at
hip and ADS, third person side / front / back at hip and ADS and the tactical change from the side, hotbar icon, dropped gun, the
PPSh, the Thompson and the rusted PPSh leaning on a wall (first and third person), the rusted PPSh in hand.

### Round 1

Server counts (the harness' `count` command): 128 rounds in the hotbar; after two shots the tactical change took **2** (126), the
change from empty took **71** (126 -> 55), the HUD reads 71 / 55; the fired cases land beside the player (2.4 blocks to the right). No mod
warning or error in either log; the client ends with the vanilla `GuiScreenRunningGame.RenderToPrimary` NullReferenceException after
"Exit request by client" (the known shutdown race of the harness, also in v052-303.md).

Critique (art-director view, as in visual-loop.md):

| Area | Finding | Severity |
|---|---|---|
| Stock wood beside the receiver and at the wrist | Reads as a barcode: vertical bands from orange to black. The fore-stock faces were 3 x 1 atlas texels (k 1) for a 3.15 x 1.42 u face, so 14 grain streaks piled into 6 columns. Visible at hip, in every reload frame, at dusk and in the cave. | high |
| ADS sight picture | Correct (the L-flip notch between its guards, the front hood ring and post inside the notch), but the 0.12 u post sits exactly under the crosshair and disappears. | medium |
| Hip framing | Receiver top, rear sight, jacket vents and the drum's back face above the HUD; consistent with the other SMGs. The support hand only shows as fingertips under the fore-stock behind the drum (that is where it holds; the emulator shows the whole forearm, the HUD covers it in game). | low, kept |
| Drum change (empty) | Reads: the gun rolls, the left hand pulls the drum down and away, brings the new one up, the gun cants back and the right hand pulls the cocking handle back. Native arms are large in the lower right during the roll, as for the other long guns. | ok |
| Tactical change, unjam, inspect, fire mode | Read well; unjam: the handle goes back, forward, back. | ok |
| Firing | Muzzle flash, smoke wisp, case thrown up and right. The per-round handle cycle is on the right side and not visible from the hip (expected). | ok |
| Third person | Two-handed hold, drum under the gun, left hand on the fore-stock; the third-person reload tilts the gun and brings the left hand under the drum (no separate drum prop, like the other guns). | ok |
| World | Hotbar icon reads (drum, jacket, stock) next to the Thompson; the dropped gun lies flat; the PPSh, Thompson and rusted PPSh lean on the wall; rusted texture correct. | ok |
| Lighting | Dusk and cave read; night is a dark silhouette (the mod-wide minimum light). | ok |
| Harness | The onboarding tips cover the first hip / ADS frames and the night frame (scratch world is new each run). | harness |

![round 1: hip, ADS at the target, sprint, shot at hip and ADS, inspect](img/v053-ppsh/r1-views.jpg)

![round 1: drum change from empty, live](img/v053-ppsh/r1-empty-reload.jpg)

![round 1: third person, hotbar, wall lean, rusted, lighting](img/v053-ppsh/r1-world.jpg)

![round 1: the striped fore-stock (zoom)](img/v053-ppsh/r1-wood-stripes.jpg) ![round 1: ADS, the post under the crosshair (zoom)](img/v053-ppsh/r1-ads-zoom.jpg)

Fixes (generator, `PPSH-BLOCK`): `stock_wrist`, `stock_fore` and `forend` painted at 4 texels per unit (`k: 4`), so the grain reads as
grain; front post 0.12 -> 0.16 u wide (the SMLE got the same fix in v052-303). conn 1 component, zfight 0, wrist audit unchanged.

### Round 2 (after the round 1 fixes)

The first attempt never reached the world: the client's connection to its own singleplayer server was closed while downloading
(`The connection closed unexpectedly`, server tick 2.2 s with several other Vintage Story instances running on the machine). I stopped
my own client (its pid only), the script released both locks, and the retry ran cleanly (108 captures). Counts again 128 -> 126 (tactical
after two shots) -> 55 (from empty: 71 rounds), cases on the ground to the right, no mod warning or error in the logs, the same vanilla
shutdown NullReferenceException.

| Area | Finding | Severity |
|---|---|---|
| Stock wood | Fixed: the fore-stock and the wrist read as walnut grain at hip, in the cave and at dusk. The grip and wrist-top slabs beside it are flat-painted (plain boxes) and a shade lighter than the grained fore-stock; visible only up close. | low, kept |
| ADS | The wider post shows as a dark bar under the crosshair inside the notch, framed by the hood ring; the picture is the same as the SMLE's after its fix. | ok |
| Drum change from empty, tactical, unjam, inspect, firing, third person, world, lighting | Unchanged from round 1 and still reading correctly. | ok |

![round 2: hip, ADS at the target, sprint, cave, dusk, wall lean](img/v053-ppsh/r2-views.jpg)

![round 2: drum change from empty, live](img/v053-ppsh/r2-empty-reload.jpg)

![round 2: the fore-stock grain (zoom)](img/v053-ppsh/r2-wood.jpg) ![round 2: ADS (zoom)](img/v053-ppsh/r2-ads-zoom.jpg)

## 5. Open questions for the lead

- **Translations**: en only, as briefed. lang-coverage fails with 28 missing keys per language (gun, caliber, loads, cases, case die,
  corroded round, rusted PPSh, sound-test rows, handbook extras) and 7 tag / link mismatches (the handbook pages whose English lists
  gained the new caliber or gun: shots to kill, hunting, corroded, ammo, handloading, ballistics, fired-by list).
- **Plates in recipes**: `gen.js` gained a `PLATE` ingredient key (`game:metalplate-steel`) for the two plates. If your plate rollout
  for the other guns lands its own mechanism, keep one of them.
- **Premium 1.5**: the top of the 1.45 to 1.5 range from the lead's note; 1.45 gives 5.7 per shot (47.2 sustained DPS, still +2 plates).
  The balance text in `v052-guns.json` lists the MP5 at 1.29 (its value on this branch's base), not the 5.0 retune.
- **The 35-round box magazine** (1942) is not modelled; one magazine per gun as everywhere else in the mod.
- **Sounds not listened to**: the shots and the drum sounds were only measured.
- **Case weight**: the 7.62x25 case weight (72 gr) is an estimate for the brass melting / drawing numbers (no published figure found).
- **Hands**: at the drum change the left wrist bends 80 deg at its worst frame (it holds the drum; the Thompson's drum clip peaks at
  82); at the cocking frame 28. The support hand shows only as fingertips at the hip in game (HUD).
- **Lean / rusted**: the wall-lean and the rusted variant follow the shared systems; nothing PPSh-specific was needed.
