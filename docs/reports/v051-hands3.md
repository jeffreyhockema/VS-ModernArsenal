# v0.510: per-pose hand anchors, a cheek-weld ADS on the hunting rifles, sprint hands, the 39A tube-load hand

Branch `v051-hands3`, from `v051-integration` @a4cee30. Follows [v051-hands.md](v051-hands.md) and [v051-hands2.md](v051-hands2.md);
picks up the hand-offs of [v051-art-pack.md](v051-art-pack.md) (rows 1, 3, 18) and the P1 follow-up of
[v051-art-integration.md](v051-art-integration.md). No model, texture, clip timing or finger pose changed.

The asks:
1. **ADS of the hunting rifles.** The Marlin 39A is the starting gun, so its sight picture matters most. The stock comb and the right
   glove filled the lower frame because the eye sat behind the butt plate.
2. **One support anchor for hip, ADS and sprint.** Let a gun define ADS and sprint variants of a hand anchor, then use them for the ADS
   picture and for sprint (wrist bends of 40-72 deg, fingertips over the thin forends).
3. **The 39A tube load.** The loading hand hid the round.

## 1. Design: per-pose anchors

**Data.** Any hand anchor in `config/viewmodel.json` `guns.<id>.anchors.<name>` may carry two optional variants:

```json
"gripL": { "hand": "L", "pos": [...], "x": [...], "y": [...], "p": [...], "pose": "forendL",
           "ads":    { "pos": [...], "x": [...], "y": [...] },
           "sprint": { "pos": [...], "x": [...], "y": [...] } }
```

- Each variant is in the same frame as the anchor: the gun, or its `part`.
- A missing `x` / `y` keeps the anchor's own axis.
- A variant without `pos` is ignored.

**Runtime.** In `ArmsRig.cs` (`ArmsSolver.Target`), via `VmAnchor.Resolve` in `ArmsConfig.cs`:
- The hand target is blended in the anchor frame before it is transformed: hip to `ads` by the smoothed ADS weight, then to `sprint` by
  the smoothed sprint weight.
- These are the same weights and the same order as the gun pose (`ViewModelAnimator.ComputePose`). The hand therefore moves on the same
  continuous curve as the gun, and there is no pop on entering or leaving ADS or sprint.
- Positions and axes are lerped; the axes are normalized and orthogonalized as before. Nothing is allocated (three preallocated 3-float
  buffers).
- Clip hand keys resolve through the same function. A key `at: "gripL"` or `"rest"`, or the lever cycle on the `lever` anchor, follows
  the variant while the clip plays at ADS.
- `ArmsSolver.Frame` gains `Ads` (= `adsE`).

**Backward compatibility.** An anchor without variants takes exactly the old path (`HasVariants` is false). The pistols, grenades and
every anchor that is not listed below are unchanged.

**Generator.** In `derive-anchors.js`, a spec may carry `ads: {...}` and `sprint: {...}`. These override any `solveAt` key (`x`, `y`, `at`,
`zShift`, `rAxis`, ...). `withVariants()` solves each one like the base and stores `{ pos, x, y }`. The `lever` anchor is `gripR` carried
by the lever, so it copies the firing hand's variants.

**Emulator twin.** `arms-emu.js` has `variantBlend` (same blend), and `viewmodel-emu.js` / `wrist-audit.js` pass `ads`.

Moving the ADS eye forward needed three more per-gun view-model keys. Each is optional, with no effect when absent (`ViewModelConfig.cs`,
mirrored in `viewmodel-emu.js` / `arms-emu.js`):

| Key | Meaning | Why |
|---|---|---|
| `adsFov` | View-model FOV at full ADS for this gun (falls back to the global 48) | A narrower lens at ADS crops the wrist wood right under the eye and enlarges the sights further. |
| `adsShoulder` | Eye-space shift of both shoulders at full ADS, weighted by the ADS weight | At a cheek weld the head comes forward, not the shoulders: they stay with the butt. In eye space they move back by the adsDist difference, so the arms hold the gun as they did with the eye at the butt. Without it, the eye at 0.14 bent the left wrist 67 deg (the art-pack 0.24 -> 47 deg effect). |
| `adsParts` | `{ part: { pos, rot, from } }`: a part offset taken in above the ADS weight `from` (smoothstep), added to the part's other offsets | The 39A comb top is only 0.66 u under the sight line. With the eye over it, the comb crossed the camera near plane and would show cut open at the bottom of the screen. Its butt stock (new part `stock`: comb, butt, belly, plates) tilts 12 deg down about the comb nose as the cheek comes onto it. |
| `adsClipDamp` | Share of a clip's gun track removed at full ADS | The lever cycle lifts the gun 0.045 blocks and rolls it 12 deg. At the new eye that put the comb into the near plane (emulator: 3330 px of cut at t 0.3). The cheek stays on the comb; the lever and the hands do the work. |

**Near plane.** Decompiled VintagestoryLib (`ClientMain.OnFowChanged`):
- `ZNear = clamp(0.1 - fov / 90 / 25, 0.025, 0.1)`, with the world FOV narrowed by the ADS zoom (`AdsController`).
- The view-model projection uses the same ZNear. The depth offset of the first-person shader moves `gl_FragDepth` only, so it does not
  change clipping.
- At FOV 70 and the 39A's zoom of 1.3, ZNear is 0.075 blocks = 2.4 u. With the narrowest supported base FOV of 50, it is 2.65 u.

`tools/shapepreview/near-clip.js` measures the cut line of every solid that crosses that plane inside the frustum.

## 2. The hunting-rifle ADS (ask 1)

`v06g-viewmodel-seed.js`; the `stock` part and the tilt come from `v06g-mech-clips.js`.

| Gun | adsDist (eye) | adsFov | adsShoulder | other |
|---|---|---|---|---|
| Marlin 39A | 0.38 -> **0.14** (eye 2.2 u behind the butt plate -> over the comb, 4.9 u behind the tang) | 38 | [0, 0, -0.24] | stock tilt 12 deg above ADS 0.5, adsClipDamp 0.9 |
| Marlin 336 | 0.38 -> **0.24** (eye at x 2.3, over the comb) | 38 | [0, 0, -0.14] | adsClipDamp 0.6 (its comb is 1.45 u low: no tilt needed) |
| Model 70 | 0.5 -> **0.36** (eye at x 3) | 38 | [0, 0, -0.14] | - |
| Win 21, Garand | unchanged (0.4 / 0.22) | - | - | Checked. The Win 21 bead-and-rib picture already shows no comb or glove. The Garand peep is already close (eye 5 u behind the aperture). |

Why these eyes:
- **39A.** At 0.14 the rear sight is 1.8 times larger than at 0.38, and the bead sits in the notch over the diamond.
  - At 0.16-0.26 the tilt shows the comb nose as a dark step under the receiver.
  - Without the tilt, the comb wedge comes back.
  - At 0.10-0.12 the hammer and tang are within 2.4 u of the eye.
- **336.** It moves less: its receiver is a tall slab, and at 0.14-0.17 that slab filled the middle of the picture.
- **Model 70.** It also moves less. Its firing hand sits high on the pistol grip, and at 0.30 even the lowered ADS hand (below) clipped
  the near plane.

ADS anchor variants (`derive-anchors.js`, block `v051-hands3`):
- **`HUNT_L_ADS` (both Marlins, `gripL.ads`).** The support hand is turned 15 deg further along the steeper ADS forearm, with the palm a
  little more under the forend.
- **Model 70 `gripL.ads`.** The hold drops 0.25 u down the forend. The ring and little fingertips beside the front sight had grown with the
  closer eye.
- **Firing hands (`gripR.ads`, also the `lever` anchor).** `zShift` moves the hand 0.5-1.3 u down the wrist / pistol grip at ADS (39A
  +0.5, 336 +1.0, Model 70 +1.25). The index leaves the trigger line by that much, which cannot be seen at ADS. The glove's top edge leaves
  the lower right of the picture.

Numbers below are emulator measurements at ADS on a 640 x 360 frame. "Right arm px" is the visible firing glove and sleeve. "Window px" is
left-hand pixels within 45 x 30 px of the crosshair.

| | 39A before | 39A after | 336 before | 336 after | Model 70 before | Model 70 after |
|---|---|---|---|---|---|---|
| left wrist at ADS / half ADS | 25 / 17 | **9 / 11** | 25 / 17 | **9 / 11** | 25 / 18 | 25 / 17 |
| cycle clip at ADS (max left bend) | 35 | **10** | 34 | **13** | 26 | 26 |
| right arm px | 9743 | **0** | 9821 | **0** | 16715 | **592** |
| left hand px in the sight window | 142 | **0** | 414 | **34** | 93 | 185 (*) |
| near-plane cut px (ADS 0.6-1, FOV 50/70/90, cycle clip) | 0 | 0 | 0 | 0 | 0 | 0 |
| left-arm stretch at ADS | 1.10 | 1.09 | 1.13 | 1.12 | 1.14 | 1.13 |

(*) **Model 70 sight window.** Its thin forend lies just under the sight line, and with the closer eye and narrower lens the fingertips
beside the front sight are magnified. The variant halves them (486 -> 185 px). Every frame that clears them fully bends the wrist 33-51
deg, which would regress the ADS bend (25), so the trade stops there.

## 3. Sprint (ask 2)

One support anchor had to serve hip, ADS and sprint, so the hands2 frames gave up sprint. Each long gun now has a `gripL.sprint` variant,
plus the M4A1's M203 hand `gripLgl.sprint`:
- **Frame.** Each variant lays the metacarpals more across the forend, back of the hand down.
- **Hold point.** The Garand, BAR and Model 70 also hold lower on the forend, so the wrapped fingertips stay under its top.
- **Search.** `pose-search.js` treats the bend as a bound (28 deg). The objective is the smallest turn away from the hip hand (20-43 deg):
  a re-grip, not a new hold. Fingertip clearance is weighted.

### Wrist bend, before and after

Emulator, `node tools/shapepreview/wrist-audit.js --clips`; before = @a4cee30.
- Reach gap is 0.00 in every pose and clip.
- No stretch value exceeds 1.24 (limit 1.3).
- Hip, ADS (except the Marlins, improved), half ADS (except the Marlins and Model 70, improved) and every clip are unchanged.
- The variants only act above weight 0. The clips are scanned at the hip, where the hip anchors are identical.

| Gun | hip | ADS | half ADS | sprint | clips on gripL (max) | stretch hip / ADS / clips | ADS window px |
|---|---|---|---|---|---|---|---|
| mp5 | 18 | 27 | 23 | 52 -> **26** | 20 | 1.11 / 1.00 / 1.12 | 146 |
| ump45 | 18 | 27 | 18 | 54 -> **28** | 20 | 1.10 / 1.00 / 1.14 | 104 |
| m4a1 | 19 | 33 | 16 | 54 -> **28** | 35 | 1.14 / 1.00 / 1.16 | 254 |
| m4a1 + M203 | 24 | 29 | 14 | 59 -> **33** | 45 | 1.15 / 1.00 / 1.21 | 0 |
| ak47 | 20 | 31 | 19 | 53 -> **28** | 31 | 1.16 / 1.00 / 1.20 | 289 |
| scarh | 17 | 42 | 20 | 58 -> **33** | 21 | 1.06 / 1.00 / 1.06 | 0 |
| r870 | 11 | 13 | 3 | 55 -> **27** | 32 | 1.13 / 1.04 / 1.19 | 9 |
| spas12 | 12 | 12 | 2 | 56 -> **29** | 33 | 1.12 / 1.02 / 1.17 | 0 |
| m40a3 | 17 | 18 | 14 | 57 -> **28** | 17 | 1.14 / 1.00 / 1.20 | 0 |
| barrett | 27 | 32 | 11 | 72 -> **28** | 49 | 1.12 / 1.00 / 1.19 | 0 |
| m249 | 16 | 16 | 15 | 51 -> **26** | 30 | 1.21 / 1.00 / 1.21 | 188 |
| m79 | 17 | 23 | 1 | 68 -> **26** | 44 | 1.00 / 1.04 / 1.02 | 0 |
| marlin39a | 14 | 25 -> **9** | 17 -> **11** | 41 -> **28** | 24 | 1.15 / 1.09 / 1.22 | 142 -> **0** |
| marlin336 | 14 | 25 -> **9** | 17 -> **11** | 40 -> **26** | 24 | 1.17 / 1.12 / 1.22 | 414 -> **34** |
| win21 | 32 | 42 | 38 | 44 -> **26** | 51 | 1.01 / 1.00 / 1.03 | 107 |
| model70 | 18 | 25 | 18 -> **17** | 49 -> **24** | 21 | 1.05 / 1.13 / 1.22 | 93 -> 185 |
| garand | 14 | 26 | 10 | 60 -> **31** | 25 | 1.17 / 1.00 / 1.24 | 0 |
| bar | 14 | 27 | 4 | 52 -> **23** | 22 | 1.13 / 1.00 / 1.14 | 0 |
| thompson | 13 | 12 | 8 | 61 -> **25** | 24 | 1.14 / 1.00 / 1.22 | 3 |

### Fingertip clearance in sprint

How far the highest left fingertip stands above the held part's top, in shape units (`tipAbove` in the sprint pose):

| Gun | before | after |
|---|---|---|
| Garand | 1.00 | 0.18 |
| BAR | 0.57 | -0.23 |
| Model 70 | 0.72 | 0.47 |
| 39A | 0.43 | 0.25 |
| 870 | 0.24 | -0.15 |

## 4. The 39A tube load (ask 3)

The `shell` hand is turned about 90 deg about the forearm. The palm and fingertips now face the camera, with the back of the hand
forward-left and the metacarpals 30 deg down and 30 deg to the right. It pinches the .22 at 40 % of its length, so the round shows in the
fingers all the way to the port.

| | before | after |
|---|---|---|
| visible round px, 640 x 360, clip t 0.2 / 0.3 / 0.4 / 0.5 | 0 / 0 / 0 / 0 | 40 / 41 / 43 / 29 |
| wrist bend at those phases (max) | 10 | 18 |
| largest bend in the clip | 11 | 22 |

The new hand was found by `shell-search.js`, a grid of frame by hold point that renders the clip with the round in magenta and counts
its visible pixels. The clip offsets are unchanged.

## 5. Images (`docs/reports/img/`)

Captured in the real client with AutoShot at 1280 x 720 (`autoshot/v051-hands3-run.ps1 -Tag before|after`, scratch data path
`%TEMP%\ma-v051-hands3`, lock taken and released):
- **Before** was built from an export of @a4cee30 (`git archive`) with the same shot list.
- **After** is this branch.
- Each sheet is a BEFORE row over an AFTER row (`autoshot/v051-hands3-sheet.js`).
- The creative hotbar covers the bottom 100 px of every capture.

| File | Shows |
|---|---|
| `v051-hands3-game-ads-closeup.jpg` | **Best single comparison.** 39A, 336, Model 70 at ADS, centre crop. |
| `v051-hands3-game-ads.jpg` | ADS of the 39A, 336, Model 70, Win 21 (unchanged) and Garand (unchanged), full frame. |
| `v051-hands3-game-adsin.jpg` | 39A ADS-in, real time, six of ten frames. The hand blend and the stock tilt show no step. |
| `v051-hands3-game-adscycle.jpg` | Lever cycle at ADS (39A, 336) and bolt cycle (Model 70), t 0.3 / 0.6. |
| `v051-hands3-game-tube.jpg` | 39A tube load at t 0.15 / 0.3 / 0.4 / 0.5 / 0.6, crop on the hand. The round is in the fingers. |
| `v051-hands3-game-sprint-closeup.jpg` | Sprint, crop on the support hand: Garand, BAR, Model 70, 39A, M4A1, 870. |
| `v051-hands3-game-sprint.jpg` | Sprint of all 18 long guns, full frames. |
| `v051-hands3-game-sprintin.jpg` | Garand and M4A1 sprint-in, real time. |

Read from the captures:
- **ADS.** On the three hunting rifles the right glove has left the picture, and the long comb wedge is gone. The 39A and 336 show their
  notch, bead and diamond two times larger, with the receiver top below them. The receiver's rear face is now a dark block under the
  notch, as seen over a real lever gun's hammer; it is the price of the closer eye. The ADS-in sequence shows no pop.
- **Sprint.** The support hand sits under the forend instead of hooking over it. On the BAR the fingers no longer stand over the forearm;
  on the Garand and Model 70 they are lower than before but still show a little.
- **Tube load.** The brass .22 shows between the fingers on its way to the port. Before, only the base peeked out beside the back of the
  hand.

## 6. Files

**C#** (`ModernArsenal/src/Firearms/Client/ViewModel/`):
- `ArmsConfig.cs`: `VmAnchor.Variant`, `Ads` / `Sprint`, `Resolve`, parsing.
- `ArmsRig.cs`: `Frame.Ads`, the blended target, `adsShoulder`.
- `ViewModelConfig.cs`: `AdsFov`, `AdsShoulder`, `AdsClipDamp`, `AdsParts` / `VmAdsPart`.
- `ViewModelAnimator.cs`: per-gun ADS FOV, ADS part offsets, clip damping, `Ads` into the arms frame.

**Tests.** New `tests/ModernArsenal.Tests/PerPoseAnchorTests.cs`: variant blend and order, a missing axis, a variant without `pos`, the
ADS part weight, and the live config keys.

**Generators:**
- `tools/shapepreview/derive-anchors.js`: `withVariants`, the `v051-hands3` block with the ADS, sprint and tube-load specs.
- `v06g-viewmodel-seed.js`: adsDist, adsFov, adsShoulder, adsClipDamp.
- `v06g-mech-clips.js`: the 39A `stock` part, its pivot, `adsParts`; `adsParts` added to the owned keys.

**Emulator:** `arms-emu.js`, `viewmodel-emu.js`, `wrist-audit.js`. `tipAbove` takes a pose; `adsAbove` also counts right-arm pixels
(`rvis`).

**New tools** (`tools/shapepreview/`):
- `near-clip.js`
- `pose-search.js`
- `variant-sheet.js`
- `shell-search.js`
- `autoshot/v051-hands3-shots.js`, `-run.ps1`, `-sheet.js`

**Generated:** `config/viewmodel.json`, with these changes:
- the anchors of the long guns (variants only; no hip anchor changed);
- the 39A `shell` anchor;
- the three rifles' ADS keys;
- the 39A `parts` / `pivots` / `adsParts`.

**Docs:** `docs/DEVELOPMENT.md` (tool rows, the anchor variant format), `CHANGELOG.md`, `docs/reports/README.md`, this report and its
images.

## 7. Still imperfect

- **39A / 336 ADS.** The receiver's rear face under the notch is a large flat navy block. A rounded tang or a lower, narrower receiver
  rear would read better; that is art.
- **The comb is too high for open sights.** The 39A comb is 0.66 u (2 cm) under the sight line; a real 39A drops about 1.5 in at the
  comb. That height is why it needs the tilt.
- **Model 70.** Two or three left fingertips still show right of the front sight at ADS (above). The right cuff is a sliver at the
  lower-right edge (592 px).
- **Sprint.** The Garand (0.18 u) and Model 70 (0.47 u) fingertips still reach a little above the forend top, and the canted view also
  shows the back of the hand. The SCAR-H and M4A1 + M203 sprint at 33 deg.
- **The hand re-grips between hip and sprint.** The turn is 20-43 deg, eased over the 0.2 s sprint blend. It reads as a re-grip in the
  sprint-in captures.
- **Not done:**
  - the foregrip hands' sprint (`gripLfg`, 56-77 deg; the variant mechanism applies the same way);
  - the Win 21 ADS bend (42, extension). Frames that bend it less put its fingertips over the barrels.
- **Pre-existing near-plane cuts at ADS, not touched:**
  - M4A1 charging handle;
  - AK-47 receiver;
  - the BAR right glove (688 px);
  - the M40A3 stock (behind the scope overlay, which hides the gun at full ADS).

  The emulator's kick (applied without the C# ADS reduction) also cuts the Garand and 39A at the clamped maximum kick. At a realistic
  kick there is no cut.
- **Harness.** Each AutoShot run ended with the known vanilla `NullReferenceException` in `GuiScreenRunningGame.RenderToPrimary` at the
  soft exit, after all captures were written.

## 8. Checks

- **Before table.** `node tools/shapepreview/wrist-audit.js --clips` was recorded first. It matched hands2 and the integration report.
- **Release chain.** `tools/release.ps1 -Models -Textures`, run twice: PASS up to `validate: translations`, which fails as expected (the
  0.510 keys are not yet translated). It is a fixed point: the second run leaves no diff, and the tree differs from @a4cee30 only in the
  files above (`git add -u` clears the CRLF-only noise).
- **Unit tests.** `dotnet test tests/ModernArsenal.Tests`: 631 passed, 0 failed (was 626; 5 new).
- **Build.** `build.ps1`: build succeeded, `dist/modernarsenal_0.510.0-pre.1.zip` (9330 KB).
- **Boot test.** `tools/merge/boot-test.ps1 -FailOnError`: errors=0.
- **Pistols.** `pistol-hands.js` passes (dR 0.000 cm on every pistol).
- **Near plane.** `near-clip.js`: no new cut at ADS on any long gun. The hunting rifles are clean over ADS 0.6-1, FOV 50 / 70 / 90 and the
  whole cycle clip.
