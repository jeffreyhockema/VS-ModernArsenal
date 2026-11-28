# 0.510 art batch A, round 2: receiver backs at the cheek-weld ADS, near-plane cuts

Branch `v051-art-pack2` from `v051-integration` @283ca8e (after [v051-hands3.md](v051-hands3.md)). Follows [v051-art-pack.md](v051-art-pack.md).

Files:
- `tools/modelgen/gen-v06g.js`: the receiver backs and the Model 70 shroud.
- `tools/shapepreview/v06g-mech-clips.js` and `v06g-viewmodel-seed.js`: the Model 70 part list `bolt_shroud*`.
- `config/viewmodel.json`: `guns.m4a1.adsDist` and `guns.ak47.adsDist`.
- `tools/shapepreview/derive-anchors.js`: one line, BAR only.
- Generated: the three shapes, their detail and rust atlases, and the anchors.

## 1. Receiver backs at the new ADS (Marlin 39A, Marlin 336, Model 70)

**What was wrong.** v051-hands3 moved the hunting rifles' ADS eye over the comb, about 5 u behind the receiver. From there:
- The square rear faces of the Marlin receivers were a dark navy block right under the notch: 1.0 u wide, 0.85 u tall on the 39A and
  1.1 u tall on the 336.
- On the Model 70, the square bolt shroud in front of the square rear bridge read the same way.

**What changed.**
- **Marlins.** The receiver back now slopes down to the tang, like the rounded rear of the real receivers:
  - `receiver_back` is the low rear block, up to the tang height.
  - `receiver_hump` is a 39 deg (39A) or 45 deg (336) slab from the tang to the receiver top, built with the new `slab()` helper.
  - The top face carries an edge sheen (`RADIUS_HI`): a lighter blued band toward its upper edge, like the worn radius of a blued
    receiver.
  - The bolts now start under the slope at rest (39A x 10.95, 336 x 11.3). They still slide out of the back during the lever cycle, and
    the port view is unchanged.
  - The hammer stands in front of the slope, as on the real rifles.
- **Model 70.** The rear bridge's back slopes the same way (`receiver_rear_low` + `receiver_rear_hump`). The bolt shroud is rounded
  (`bolt_shroud` + `bolt_shroud_b`, two crossed boxes), and the action part is now `bolt_shroud*`.
- Dimensions are unchanged: the receiver top, length and the tang height are the same.

**Result** (`emu-receiver-backs-zoom.jpg`, `game-ads.jpg`): the block under the notch reads as a lit, rounded receiver top falling
away to the hammer. The silhouette is unchanged because the wrist wood bounds it below.

## 2. Near-plane cuts at ADS

Measured with `near-clip.js` (world FOV 50 / 70 / 90, ADS weight 0.6 / 0.8 / 1).

| Gun | Cut | Fix |
|---|---|---|
| M4A1 | `charge_handle` 780 + `charge_latch` 233 px: the charging-handle T right under the eye (eye 1.1 u behind it) | `adsDist` 0.20 -> **0.24**, the smallest clean value at all three FOVs. A geometry trim would have cut the handle that the reload clip moves. |
| AK-47 | `receiver` 652 px (and `dust_cover` at FOV 50): the receiver's rear top | `adsDist` 0.20 -> **0.24**, same reason |
| BAR | the firing glove (`R:hand`, `R:thumb1`) 688 px: the hand on the straight wrist crossed the plane at the lower right | ADS variant of the firing hand (`derive-anchors.js`: `SPECS.bar.gripR.ads = { zShift: 1.9 }`, as hands3 did for the hunting rifles): the hand drops 1 u down the wrist at ADS. That also removes the glove from the picture (right-arm px 11744 -> 0). `adsDist` is unchanged. |
| M40A3 | `stock_cheek` 939 + `stock_rear` 720 px at full ADS | **Left as is.** See below. |

**M40A3.**
- At full ADS (`Ads.T > 0.9`, `FirearmClient.HideHeldGun`) the gun is hidden behind the scope overlay.
- During ADS-in and ADS-out, the cheek riser shows cut open for about the frames between T 0.6 and 0.9 (near-clip 140-1650 px).
- `adsDist` 0.48 removes the cut, but it puts the black butt pad in front of the scope during the same frames and stretches the left arm
  to 1.19. That looks worse than a two-frame cut.
- Lowering the cheek riser moves the scope's cheek weld and does not move the cut out of the frame.
- Recommendation: if it matters, hide the gun from T 0.6 for integral scopes (C#, not this batch).

Other cut-free values I tried, for reference:
- M4A1 and AK-47: 0.23 still cuts at FOV 50.
- BAR without the hand variant: `adsDist` 0.28 is clean, but it doubles the visible glove.

## 3. Checks (wrist-audit.js and near-clip.js, before = @283ca8e, after = this branch)

Emulator; wrist bend in degrees; "ADS window px" = left-hand pixels near the crosshair; "right arm px" = visible firing glove and sleeve at
ADS (640 x 360); near-clip at FOV 70, ADS 1.

| Gun | hip | ADS | half ADS | sprint | stretch hip / ADS | ADS window px | right arm px | near-clip px (gun + arms) |
|---|---|---|---|---|---|---|---|---|
| mp5 | 18 | 27 | 23 | 26 | 1.11 / 1.00 | 146 | 0 | 0 |
| ump45 | 18 | 27 | 18 | 28 | 1.10 / 1.00 | 104 | 0 | 0 |
| m4a1 | 19 | 33 -> **29** | 16 -> **20** | 28 | 1.14 / 1.00 | 254 -> **350** | 0 | 1013 -> **0** |
| ak47 | 20 | 31 -> **27** | 19 -> **23** | 28 | 1.16 / 1.00 | 289 -> **276** | 0 | 652 -> **0** |
| scarh | 17 | 42 | 20 | 33 | 1.06 / 1.00 | 0 | 0 | 0 |
| r870 | 11 | 13 | 3 | 27 | 1.13 / 1.04 | 9 | 7645 | 0 |
| spas12 | 12 | 12 | 2 | 29 | 1.12 / 1.02 | 0 | 5475 | 0 |
| m40a3 | 17 | 18 | 14 | 28 | 1.14 / 1.00 | 0 | 188 | 1659 |
| barrett | 27 | 32 | 11 | 28 | 1.12 / 1.00 | 0 | 0 | 0 |
| m249 | 16 | 16 | 15 | 26 | 1.21 / 1.00 | 188 | 0 | 0 |
| m79 | 17 | 23 | 1 | 26 | 1.00 / 1.04 | 0 | 2476 | 0 |
| marlin39a | 14 | 9 | 11 | 28 | 1.15 / 1.09 | 0 | 0 | 0 |
| marlin336 | 14 | 9 | 11 | 26 | 1.17 / 1.12 | 34 -> **36** | 0 | 0 |
| win21 | 32 | 42 | 38 | 26 | 1.01 / 1.00 | 107 | 2321 | 0 |
| model70 | 18 | 25 | 17 | 24 | 1.05 / 1.13 | 185 -> **211** | 592 -> **526** | 0 |
| garand | 14 | 26 | 10 | 31 | 1.17 / 1.00 | 0 | 0 | 0 |
| bar | 14 | 27 | 4 | 23 | 1.13 / 1.00 | 0 | 11744 -> **0** | 688 -> **0** |
| thompson | 13 | 12 | 8 | 25 | 1.14 / 1.00 | 3 | 2819 | 0 |

- `wrist-audit.js --clips`: every clip line is identical before and after.
- No left wrist is worse at hip or ADS. The M4A1 and AK-47 ADS bends go down 4 deg; their half-ADS bends go up 4 deg, to at most 23.
- The M4A1 "ADS window" rises from 254 to 350 px: the left fingertips beside the front sight, seen from 1.3 u further back.
- The 336 and Model 70 window and right-arm changes come from the rounder receiver back now hiding or showing a few glove pixels.
- Also run:
  - `pistol-hands.js`: PASS.
  - `zfight.js`: 0.
  - `conn.js`: 1 component each for the changed guns.
  - `release.ps1 -Models -Textures -SkipBoot`: every step PASS up to `validate: translations`, which fails on the base too (not this
    batch). By hand: guide links 0 broken, ballistics passed, loudness OK.
  - `dotnet test`: 631 passed. On one run `ConfigV06rTests.ClientClampReplacesNanWithDefaults` failed (5 log lines expected, 10
    captured). It passes alone and on the next full run: a log capture shared with a parallel test. No C# or test file changed on this
    branch.
  - `build.ps1`: OK, zip 9330 KB.
  - `boot-test -FailOnError`: errors=0.

## 4. In game

One AutoShot round on the real client: 1280x720, same shot setup as hands3, lock taken and released, scratch data path.
- **Before** is the hands3 "after" capture of @283ca8e (`%TEMP%\ma-v051-hands3\shots-after`), same list settings.
- **After** is this branch.

| File | Shows |
|---|---|
| `game-ads.jpg` | ADS of the 39A, 336, Model 70, M4A1, AK-47 and BAR: before (left) and after (right), centre crop |
| `game-hip.jpg` | the same six at the hip, before / after |
| `emu-ads.jpg` | emulator ADS, before / after, the six guns |
| `emu-receiver-backs-zoom.jpg` | emulator ADS x2 crop of the three hunting rifles' receivers, before / after |

Read from the captures:
- The Marlin and Model 70 receiver backs now show as a lit, sloped blued top under the notch, not a flat dark block.
- With the default HUD, the hotbar covers most of the band where the M4A1, AK-47 and BAR cuts were. They show with the HUD hidden, at other
  aspect ratios and at FOV 50; near-clip.js measures them without the HUD.
- The hip poses are unchanged, apart from the sloped Marlin receiver backs.
