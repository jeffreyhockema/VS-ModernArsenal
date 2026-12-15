# v053-mauser: the 7.92x57mm Mauser caliber, the Mauser Kar98k, the S84/98 and Pattern 1907 bayonets (0.520.0-pre.4)

Branch `v053-mauser` (cut from `v051-integration` @ 0f5e75c, worktree `~Projects\VS Arsenal-v053\mauser`). Commits, oldest first:
a01225f (caliber), 4522cd1 (Kar98k model and overlay), c7925e7 (Kar98k sounds), da69728 (bayonets), d4cd0a8 (Kar98k data, wiring,
regenerated outputs), 209e37d (support hand, mech sheet plan, AutoShot scripts), 32898ae (third-person left hand), 1ea6de8 (docs), then
9511384 (AutoShot round 1 fixes), fd79385 (chain re-run, round 2), then this report.

## 1. The 7.92x57mm Mauser caliber (`792x57`)

Data in `tools/datagen/ballistics-data-v053-mauser.js`, merged by `ballistics-data.js` after the v052 calibers, so every hook of a caliber
is generated from it: ammo items, the case and its worn / tired tiers, the case die, reload recipes for the iron and the crude press, the
black powder load, the corroded round, the pull-down recipe, loot, the trader, handbook rows, rusted ammo and lang.

| load | bullet | velocity (600 mm) | BC | source |
|---|---|---|---|---|
| `ammo-792x57` s.S. ball (standard, FMJ) | 198 gr boat-tail | 2493 fps (760 m/s), 3697 J | 0.52 G1 (estimate; the PPU s.S. copy is 0.51-0.52) | en.wikipedia.org/wiki/7.92x57mm_Mauser (fetched); powder: Speer 200 gr IMR 4064 data |
| `ammo-792x57-ap` S.m.K. armour-piercing | 183 gr, steel core | 2575 fps (785 m/s) | 0.47 G1 (estimate) | the same article; factory-only load |
| `ammo-792x57-hp` 170 gr soft point | 170 gr | 2250 fps | 0.354 G1 (published) | Federal Power-Shok 8A (velocity table 100-500 yd pinned by test-ballistics, 3 %); powder: Speer 170 gr data |
| `ammo-792x57-bp` black powder | 198 gr | (solver) | | the standard round with black powder, as for every caliber |

- Rimless case (`casing-792x57`), large rifle primer, batch 20, maxReloads 6 with the .30-06 split chances (military 8x57 brass is as
  strong as .30-06 brass and the 98 action supports the case well). Case die draws 12 cases.
- Reference barrel 600 mm (the Kar98k), 0.28 m/s per mm like the .30-06 and .303.
- Armor tiers: FMJ 4, AP 5, SP 3 (README table). Bridge contract: `792x57` appended at the END of the `calibers` list.
- 65 loads in 14 calibers now (51 real loads plus one black powder load per caliber); README, MODDB.md, modinfo and the ModDB page updated.

## 2. The Mauser Kar98k (`gun-kar98k`)

The Karabiner 98k of 1935, the German service rifle of the Second World War (controlled-feed Mauser 98 action, turned-down bolt,
5-round internal magazine filled with stripper clips, hooded front post, tangent rear sight, bayonet lug for the S84/98).

| field | value | reason |
|---|---|---|
| category / tier | battle / steel | a service rifle; gunsmith grid recipe `LRS,SMG` (long barrel, large receiver, stock / stock, firing mechanism, grip; a unique layout) |
| damage | **16.5** | balance rule (below) |
| action / cycle | bolt / 1.0 s | the 90-degree lift of the turned-down bolt and the cock-on-opening stroke: a little slower than the SMLE (0.8 s), faster than the Model 70 (1.1 s) |
| magazine / reload | 5 / **charger** (5-round stripper clip), 1.2 s | `ReloadStages.BoltCharger` like the SMLE: bolt open 0.3 s, one clip, bolt close 0.35 s (empty reload 1.85 s) |
| hip / ADS spread, recoil | 4.5 / 0.25, 4.4 / 0.8 | the SMLE's figures with the heavier load: a touch more recoil |
| falloff / range, headshot, zoom | 85 / 185, x2.2, 1.4 | 600 mm barrel, flatter s.S. ball than the Mk VII |
| durability / reliability / noise | 2200 / 1 / 54 | as the SMLE, louder load |
| attachments | bayonet only (S84/98) | no optic rail, no muzzle device |
| rusted loot weight | 3 | as the SMLE and Model 70 |
| era | 1935 (`config/eras.json`) | adopted 21 June 1935 |

Sources (fetched): en.wikipedia.org/wiki/Karabiner_98k, /wiki/Mauser_Model_1898, /wiki/7.92x57mm_Mauser; the Armemuseum photo below.
OAL 1110 mm, barrel 600 mm, 3.7-4.1 kg.

### Damage: the balance rule (lead message, user approved)

Damage = Garand 10.5 x (E / E_Garand)^0.6 x action factor, E = the FMJ load at the gun's own barrel length.

- Kar98k s.S. ball from 600 mm: 12.83 g at 759.9 m/s = **3704 J**; Garand M2 ball from 610 mm: **3390 J**. Ratio 1.093.
- 10.5 x 1.093^0.6 = 11.07; x 1.5 (bolt action; SMLE 1.5, Model 70 1.62) = 16.6 -> **16.5**. Between the SMLE (15) and the Model 70 (17).
- Sustained DPS at 10 m: 5 x 16.5 per 5 x 1.2 s cycles = **13.8 between reloads**, 5 x 16.5 / (5 x 1.2 + 1.85) = **10.5 with reloads**.
  Far below the 38 DPS line, so **no steel plates** in the recipe.

### Model (`tools/modelgen/gen-v06g.js`, Kar98k block)

89 elements, 35.5 u = 1110 mm (validate reports 1111 mm), one connected component (`conn.js`), z-fight 0 (validate-refs).
Proportions by photo overlay (`tools/proportion/overlay.js kar98k --live`, row `kar98k` in `refs-v06p.json`): Armemuseum photo
"Kar 98K - AM.021488" (Wikimedia Commons, public domain), flipped to muzzle right, scaled to 1110 mm butt to muzzle, aligned at the
butt, levelled -2.29 deg; 90 px per u. The photo is not in the repo.

Before / after the overlay pass (deviation from the photo in u; the target was 0.3 u):

| part | before | after |
|---|---|---|
| butt toe (x) | 0.60 | ~0.05 |
| butt belly at x 2.25 (y) | 0.44 | ~0.05 |
| pistol grip, lower front corner | 0.35 | 0.24 |
| sling slot through the butt (x) | 0.60 | 0.05 |
| receiver bridge front (x, 14.2 vs 13.3) | 0.90 | 0.05 |
| bridge / clip-guide top (y) | 0.13 | 0.02 |
| lower band top (y) | 0.18 | 0.14 (kept above the handguard top) |
| lower band end (x) | 0.15 | 0.00 |
| front sight hood top over the post | 0.36 | 0.18 (the photo is a pre-1939 rifle without a hood) |
| everything else (stock line, wrist, trigger guard, magazine floor plate, barrel, muzzle, upper band, nose cap, bolt) | <= 0.1 | <= 0.1 |

Kept low on purpose for a clean ADS picture (not deviations to fix): the rear sight slide (0.6 vs 0.8 on the photo), leaf (0.52 vs
0.69) and hinge block (0.62 vs 0.78). The rear notch stays on the sight line.

![overlay before](img/v053-mauser/kar98k-overlay-before.jpg)

![overlay after](img/v053-mauser/kar98k-overlay-after.jpg)

- The butt is no longer the generic `stock()`: a slanted butt plate (heel 0.1 / -1.45, toe 0.62 / -5.15), the core and comb / belly
  slabs follow the real profile; the sling slot is cut through it; the semi-pistol grip with its nose.
- Receiver: rear bridge with the stripper-clip guides cut into it (x 13.0-13.3), the loading port and walls, front ring; bolt stop;
  the stock cross bolt; the turned-down bolt (handle 48 deg under the horizontal) with the flag safety on the cocking piece.
- Fore-end with the upper handguard, the lower band with the sling swivel, the upper band / nose cap with the bayonet lug under it, the
  cleaning rod, the hooded front post and the tangent rear sight.
- Parts: `action` (bolt body, sleeve, cocking piece, safety), `boltHandle` (stem and knob, child of action), `charger` (the stripper
  clip) and `round_load` (five rounds in the clip), the last two hidden inside the stock at rest.
- Mountpoints: `eject` over the port, `bayonet_lug` under the nose cap (Y -0.55..-0.24).

### First-person clips and hands

- `k98-bolt-cycle` (1.0 s): the handle lifts 90 deg (from 48 deg below to 42 deg above the horizontal), the bolt runs back 3.3 u (the face
  clears the clip guide), forward and down; the right hand pinches the knob all the way.
- `k98-bolt-open` / `k98-bolt-close` (HOLD / CHAIN, as the SMLE), ending / starting with the right hand at the clip.
- `k98-clip-insert` (1.2 s per clip, HOLDCHAIN): the clip with five rounds comes down into the bridge guides (seated at t 0.24), the
  thumb strips the rounds into the magazine (the hand rides them through `shellR` without an offset while they move; once they hide at
  the magazine the offsets are taken from there, `subv(X, K98_MAG)`), then the empty clip is pulled out up and to the right by hand (as
  on the SMLE; the real empty clip is kicked out by closing the bolt, see open issues).
- Anchors (`derive-anchors.js`): the Model 70's hunting grip on the pistol grip; support hand at **21 % of the fore-end** (x 18.9, under
  the rear sight base). Wrist audit (`wrist-audit.js`):

| gun / support position | hip | ADS | half | sprint | arm stretch hip / ADS | hand px in the ADS window |
|---|---|---|---|---|---|---|
| Kar98k at 0.21 (chosen) | 13 | 15 | 2 | 25 | 1.04 / 1.12 | **0** |
| Kar98k at 0.25 | 12 | 15 | 3 | 28 | 1.06 / 1.15 | 0 |
| Kar98k at 0.18 | 14 | 15 | 2 | 24 | 1.03 / 1.10 | 0 |
| SMLE (reference) | 14 | 14 | 1 | 30 | 1.01 / 1.09 | 0 |
| Model 70 (reference) | 14 | 14 | 4 | 23 | 1.01 / 1.11 | 0 |

  0.25 stretched the ADS arm to 1.15; 0.21 keeps it at 1.12 with the hand still under the wood. `hand-clip.js`: steel overlap 0.00 in
  every pose (WOOD `forend|handguard`).
- Viewmodel pose (`v06g-viewmodel-seed.js`): sight point [14.5, 6.26, 8], ADS distance 0.36, ADS FOV 32, shoulder -0.14.
- Third person (`gen-tppose.js`): own group `k98` (LONG), left hand at x 18.9, clip at [13.2, 6.0]; the stab animation is generated.

Emulator sheets (`viewmodel-emu.js`, `v06p-hands-sheet.js`, `v06g-mech-sheet.js`) in both arm styles:

![emulator](img/v053-mauser/emu-kar98k.jpg)

![arms, native bare](img/v053-mauser/emu-arms-nbare.jpg)

![arms, gloved](img/v053-mauser/emu-arms-gloved.jpg)

![mech clips](img/v053-mauser/emu-mech.jpg)

### Sounds

- `kar98k-fire1..3` (P1 Free Firearm Sound Library, CC0): fire1 = Arisaka `E_18P` at 0.359 s (r 0.97); fire2 = the same cut at r 1.04,
  treble +2, layered with M1917 `B_16P` 0.604 at gain 0.35; fire3 = M1917 `B_24P` 6.730 (r 0.90). Only `E_18P` 0.359 is a new cut; the
  others are offsets also used by other guns, re-pitched and layered (see open issues).
- Class row `service rifle 7.92x57`, pre -28.5, baked x3 (`loudness.js`): M -19.4 / -19.3 / -20.0, average **-19.6** (the SMLE -19.7,
  the Model 70's slot). `loudness --check` OK.
- Reload: the SMLE charger sound (`smle-charger`), bolt open / close the shared `bolt-open` / `bolt-close`. Sound test entry
  "Mauser Kar98k (7.92x57)".
- Credits: CREDITS-SOUNDS.md (13 lines inserted byte-exactly; that file is `-text` with CRLF in the blob), README credits (P1 76, P13 30),
  sounds-sourced.md 169, docs/SOUNDS.md rows.

## 3. The bayonets

| | S84/98 III (`attachment-bayonet-s8498`) | Pattern 1907 (`attachment-bayonet-p1907`) |
|---|---|---|
| fits | Kar98k only | Lee-Enfield SMLE only (the SMLE gained the bayonet slot) |
| era | 1934 (so it comes with the Kar98k in 1935) | 1907 (comes with the SMLE in 1916) |
| real size | 385 mm overall, 252 mm blade, knife bayonet without a muzzle ring | 552 mm overall, 432 mm blade, sword bayonet with a muzzle ring |
| damage / reach / cooldown | 4.0 / 3.0 / 0.9 s | 4.2 / 3.2 / 1.0 s (longest blade, the reach of the "long rifle") |
| ADS time / spread | x1.08 / x1.05 | x1.10 / x1.06 (heavier, longer) |
| durability | 500 | 500 |
| recipe | `S_,S_,PI`: 2 steel ingots, a plank, an iron ingot | `S_,S_,SP`: 3 steel ingots, a plank |

`compatible ['battle']` with `compatibleGuns` from BAYONET_OF (`gen-v06-bayonet.js`), whose `slotsFor()` now gives both rifles their
bayonet slot. Handbook page 24 rewritten for all four bayonets; the guide's hotkey line names the four guns.

### Proportions (photo stations, `tools/modelgen-bayonet.js`)

Every station measured on a side photo in mm, then built from the station table (32 u = 1 m). Primary photos: Armemuseum
AM.096923 (S84/98, wood grip, 9.66 px/mm) and AM.097056 (P1907), both Wikimedia Commons, public domain; secondary photos (B) a
ribbed-bakelite S84/98 and a WWI P1907 for a cross-check. Photos not in the repo. Worst deviation from the primary photo: 1.6 mm
(0.05 u) on both; from the secondary photos within 4.5 mm (0.14 u), mostly grip-material and wartime-variant differences.

S84/98 (36 elements):

| station | photo A mm | photo B mm | model mm | dev A mm (u) | dev B mm (u) |
|---|---|---|---|---|---|
| overall length | 385 | 385 | 385.0 | +0.0 (+0.00) | +0.0 (+0.00) |
| pommel length (rear to grip plates) | 47.9 | 47.3 | 47.9 | +0.0 (+0.00) | +0.6 (+0.02) |
| pommel depth at the swell | 30.5 | 34 | 30.5 | +0.0 (+0.00) | -3.5 (-0.11) |
| hilt depth mid-grip (90 mm) | 25.4 | 29.1 | 25.4 | +0.0 (+0.00) | -3.7 (-0.12) |
| crossguard rear (from pommel rear) | 125.1 | 127.1 | 125.5 | +0.4 (+0.01) | -1.6 (-0.05) |
| crossguard front | 136.2 | 136.5 | 135.5 | -0.7 (-0.02) | -1.0 (-0.03) |
| crossguard top above back line | 5.3 | 4.9 | 4.8 | -0.5 (-0.01) | -0.1 (-0.00) |
| crossguard bottom below back line | 32.4 | 37.1 | 34.0 | +1.6 (+0.05) | -3.1 (-0.10) |
| blade width at the hilt (+15 mm) | 23.3 | - | 22.8 | -0.5 (-0.02) | - |
| blade width mid (236 mm) | 22.8 | 25.5 | 22.8 | +0.0 (+0.00) | -2.7 (-0.09) |
| blade width 70 mm before the tip | 22 | - | 22.8 | +0.8 (+0.03) | - |
| point start on the spine, from the tip | 58 | - | 58.0 | +0.0 (+0.00) | - |
| tip below the back line | 9.5 | - | 9.7 | +0.2 (+0.01) | - |
| fuller rear end (from crossguard front) | 14 | - | 14.0 | +0.0 (+0.00) | - |
| fuller front end (from crossguard front) | 193 | - | 191.5 | -1.5 (-0.05) | - |

Pattern 1907 (34 elements):

| station | photo A mm | photo B mm | model mm | dev A mm (u) | dev B mm (u) |
|---|---|---|---|---|---|
| overall length | 552 | 552 | 552.0 | +0.0 (+0.00) | +0.0 (+0.00) |
| pommel length | 34.7 | 34 | 34.7 | -0.0 (-0.00) | +0.7 (+0.02) |
| pommel depth at the swell | 29.6 | 28.1 | 29.6 | -0.0 (-0.00) | +1.5 (+0.05) |
| grip depth at 40 mm | 26 | 25 | 26.5 | +0.5 (+0.02) | +1.5 (+0.05) |
| grip belly depth (72 mm) | 29.9 | 27.3 | 29.5 | -0.4 (-0.01) | +2.2 (+0.07) |
| grip depth at 105 mm | 27.3 | 25.9 | 26.5 | -0.8 (-0.03) | +0.6 (+0.02) |
| crossguard rear (from pommel rear) | 116.2 | 114.1 | 116.2 | -0.0 (-0.00) | +2.1 (+0.07) |
| crossguard front | 125.5 | 123.7 | 126.2 | +0.7 (+0.02) | +2.5 (+0.08) |
| muzzle ring top above back line | 21.8 | 20.7 | 21.8 | +0.0 (+0.00) | +1.1 (+0.04) |
| lower quillon bottom below back line | 43.4 | 40.2 | 43.4 | +0.0 (+0.00) | +3.2 (+0.10) |
| blade width at the hilt (128 mm) | 25.9 | 21.5 | 26.0 | +0.1 (+0.00) | +4.5 (+0.14) |
| blade width at 210 mm | 24.7 | 21.5 | 25.2 | +0.5 (+0.02) | +3.7 (+0.12) |
| blade width at 292 mm | 23.6 | 21.9 | 25.2 | +1.6 (+0.05) | +3.3 (+0.11) |
| blade width 100 mm before the tip | 22 | - | 21.3 | -0.7 (-0.02) | - |
| blade width 41 mm before the tip | 17.7 | - | 19.2 | +1.5 (+0.05) | - |
| tip below the back line | 4.9 | - | 5.0 | +0.1 (+0.00) | - |
| fuller rear end (from pommel rear) | 149.2 | - | 149.0 | -0.2 (-0.01) | - |
| fuller front end (from pommel rear) | 438.8 | - | 439.0 | +0.2 (+0.01) | - |

![S84/98 overlay](img/v053-mauser/s8498-overlay.jpg)

![P1907 overlay](img/v053-mauser/p1907-overlay.jpg)

### Fitted on the guns

Both hang from the gun's `bayonet_lug` mountpoint, the hilt's groove on the lug under the nose cap; the P1907's muzzle ring around the
SMLE's muzzle, the S84/98 (no ring) on the lug alone. One connected component each, no z-fight.

![Kar98k with the S84/98](img/v053-mauser/kar98k-s8498-fitted.jpg)

![SMLE with the Pattern 1907](img/v053-mauser/smle-p1907-fitted.jpg)

## 4. In-game (AutoShot, `tools/shapepreview/autoshot/v053-mauser-run.ps1`)

The real client on a scratch data path (`%TEMP%\ma-v053-mauser\vsclient`, only the dev zip in its Mods folder; build tag
`v053-mauser`), survival, real 7.92x57 stacks, both arm styles. Each round took both client locks (`%LOCALAPPDATA%\vs-client.lock` with
the owner file, and `%TEMP%\ma-autoshot.lock`), waiting while other streams held them, and released them when the client exited.
Shot list `v053-mauser-shots.js`: 50 shots, 150 captures (hip / ADS / sprint native and gloved, ADS on the wall target, fire and bolt
cycle, partial reload (2 rounds from a part clip) and empty reload, every clip at keyframes, inspect, unjam, dusk and cave light,
third person tp / side / front with ADS and the reload, hotbar, on the ground, leaning on a wall, the rusted Kar98k in hand and in third
person; both bayonets: hip, ADS, thrust in first person, from the side and the front, and thrusts at a target dummy). Every run ended with
the known vanilla `GuiScreenRunningGame.RenderToPrimary` NullReferenceException at quit (after the mods unload; docs/reports/qa-final.md
item 14); no other errors or warnings in the client or server logs.

**Round 1** (critique):

1. **ADS sight picture**: a grey slab stood right of the front post in the rear-sight notch. It was the wing safety, modelled upright
   (the "safe" position, which on the real rifle blocks the line of sight on purpose). In the fire position it lies to the left.
2. **Bolt cycle**: at t 0.2 the right hand was not on the knob. The knob swings on an arc about the bore (turned down 48 deg to 42 deg
   up); the hand went in a straight line from the rest knob position to the lifted one, through the receiver.
3. **Bayonet thrusts**: the S84/98 and P1907 were fitted (visible in first and third person) but no thrust happened: the AutoShot
   runner presses V through the hotkey handler, which ignores the key while the window has no mouse grab (the client was not focused
   while other work ran on the desktop).
4. Fine as they are: hip / sprint / dusk / cave poses in both arm styles; the reload (0 / 28 -> 5 / 23 with the empty magazine,
   3 / 30 -> 5 / 28 with a part clip, one step each); bolt open / close; inspect; unjam; third person including the reload; ground,
   hotbar, lean, rusted. The clip insert is mostly hidden by the right hand and forearm in first person, as on the SMLE (the camera sits
   right behind the action); moving the hand to the right of the clip in the emulator did not help, so it stays.

![round 1: ADS (zoomed)](img/v053-mauser/r1-ads-zoom.jpg) ![round 1: bolt cycle t 0.2](img/v053-mauser/r1-cycle-t20.jpg)

![round 1: poses](img/v053-mauser/r1-poses.jpg)

![round 1: empty reload](img/v053-mauser/r1-empty-reload.jpg)

**Fixes after round 1** (9511384): the wing safety laid to the left (`bolt_safety` Y(+0.05, +0.17), Z(-0.62, -0.12)); the bolt hand
keyed through the knob arc at 25 / 50 / 75 % of the lift and of the lowering in the cycle, open and close clips (`K98_Q1 / MID / Q3`,
checked in the emulator at t 0.17 / 0.2); `FirearmClient.DebugBayonet` (AutoShot only) thrusts without the mouse grab.

**Round 2**: the ADS picture is clean (front post in the V notch of the tangent sight, hood around it, the cocking piece and sleeve
below the line); all 16 thrusts fired (`bayonet key -> True`), first-person lunge and third-person stab on both rifles, and every
dummy thrust landed (S84/98 4.0, P1907 4.2 headshot damage, server log `gore ctx ... caliber bayonet`). Two harness findings:
the bolt-cycle frame at t 0.2 still showed the hand lagging, because the first `clipT` frame comes 2 frames after the clip starts and
`ArmsRig` blends the hands in over 0.15 s (the emulator, without the blend, shows the hand on the knob); and the scratch world kept
round 1's dummy, so the front-view thrust camera sat inside it. The shot list now captures a throw-away t 0.01 frame first and adds
t 0.17 / 0.22 / 0.7; the scratch world was reset.

![round 2: ADS (zoomed)](img/v053-mauser/r2-ads-zoom.jpg)

![round 2: Kar98k with the S84/98, thrust](img/v053-mauser/r2-kar98k-thrust.jpg)

![round 2: SMLE with the Pattern 1907, thrust](img/v053-mauser/r2-smle-thrust.jpg)

**Round 3** (fresh scratch world, the same build; 159 captures): the right hand stays on the knob through the lift and the lowering
(t 0.17 / 0.2 / 0.22 / 0.62 / 0.7, bolt open t 0.3, close t 0.55); the safety is down in the inspect view; the ADS picture is
unchanged and clean; 8 / 8 thrusts fired and the Kar98k front view shows the third-person stab (the SMLE front view again stood
inside the Kar98k's dummy: a shot-list ordering limit only, the side views show the SMLE stab). No new issues; no errors in the logs.

![round 3: bolt cycle](img/v053-mauser/r3-bolt-cycle.jpg)

![round 3: front thrust, inspect, ADS, clip insert](img/v053-mauser/r3-misc.jpg)

![round 3: third person ADS](img/v053-mauser/r3-tp-side-ads.jpg)

## 5. Checks

- Full chain `tools/release.ps1 -Models -Textures` (after the AutoShot fixes): every gen and validate step passes (validate-json,
  validate-refs with z-fight, validate-completeness) up to "validate: translations", which fails only on this branch's new English keys
  (34 missing per language) and the formatting-tag mismatches of the rewritten English pages (bayonet, hunting, ammo, corroded,
  shots-to-kill, bench, handloading ...): those need the translation pass. The chain stops there, so its remaining steps were run by hand:
- check-guide-links: 937 links, 0 broken. test-ballistics: passed (7.92x57 rimless, Federal 8A table within 3 %). loudness --check: OK.
- `dotnet test`: **978 passed**, 0 failed. `build.ps1` (Release + zip): 0 warnings, 0 errors, `dist/modernarsenal_0.520.0-pre.4.zip`
  (10.4 MB; not installed). Boot test (`boot-test.ps1 -FailOnError`): **errors=0**, ready, bridge self-test `guns=26`, calibers ending
  `303,792x57`.
- `conn.js`: Kar98k 1 component; the bayonets 1 each. Wrist audit and hand-clip: see section 2.
- Offline: `viewmodel-emu` / `v06p-hands-sheet` (native bare, native shirt, gloved) / `v06g-mech-sheet` / `emu-render` (GUI, first
  person, third person, ground) for the Kar98k; `emu-render` for the SMLE with its new slot.

## 6. Translations

All new strings are English only (`en.json`, the `docs/lang-keys-*.json` files). "validate: translations" (lang-coverage) fails on the
new keys in every language (34 per language plus the tag mismatches it reports), as expected; the lead translates.

## 7. Open issues / for the lead

- **Empty clip removal.** On the real Kar98k the empty stripper clip is kicked out of the guides when the bolt closes. In game it is
  pulled out by hand at the end of each clip insert, as on the SMLE, because the charger reload loads one clip per step and the bolt
  only closes after the last one; a bolt kick-out would need a second clip part (one per step). Fine at game speed; can be revisited.
- **S84/98 year 1934** is the commonly given adoption date of the S84/98 III, but sources disagree (1933-1935). It only matters for an
  era limit between 1934 and 1935, where it changes nothing (the Kar98k is 1935).
- **Model 70 stab animation.** `patchGun` now always writes the bayonet slot list via `slotsFor()`, and the stab animation is
  generated for every BAYONET_OF group; the Model 70 shares its third-person group with the SMLE, so its itemtype gained
  `stabAnimation: ma-stab-m70`. Harmless (the Model 70 has no bayonet slot, the thrust never starts) but worth knowing.
- **Sound offsets.** P1 has no unused loud Springfield / Arisaka shot except `E_18P` 0.359; fire2 and fire3 reuse M1917 offsets
  that other guns also use, re-pitched and layered. If the user hears a family likeness, a P13 / P2 source would be the next step.
- **SMLE `bayonet_bar`**: the bayonet agent suggested moving the SMLE's `bayonet_bar` element to x 32.24-33.34 to match the P1907 hilt
  groove exactly. Not done (the gap is under 0.1 u and the SMLE model belongs to pre.3).
- **Safety wing** now lies to the left (fire position); at ADS it shows as a short grey bar low on the left, below the sight line.
- **AutoShot harness**: `FirearmClient.DebugBayonet` was added (dev only) so the AutoShot thrust works when the client window is not
  focused; it touches `FirearmClient.Bayonet.cs` and `AutoShotRunner.cs` (two small, appended changes).
- **Rear sight** parts are lower than on the photo (see the model section), deliberately.
- Translations (section 6).
