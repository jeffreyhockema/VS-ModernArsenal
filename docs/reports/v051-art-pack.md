# 0.510 art batch A ("pack"): the 1915+ guns in first person

Branch `v051-art-pack` from `v051-integration` @e60af19. Rows 1, 3, 5 (pose), 18, 27, 28 and P3-A of
[v051-asset-audit.md](v051-asset-audit.md) (details in [v051-audit-guns-b.md](v051-audit-guns-b.md) and
[v051-audit-static.md](v051-audit-static.md)). Proportions were not touched (photo-fitted in v06p); the work is sights, hands,
small parts, finishes of small parts and one pistol pose.

Files: `tools/modelgen/gen-v06g.js` (models), `tools/shapepreview/v06g-viewmodel-seed.js` (S&W 27 hip pose); generated: the pack shapes,
detail atlases, rust atlases, mount points, item JSON, `config/viewmodel.json` (the hunting guns' `gripR` / `lever` anchors re-derived by
`derive-anchors.js`, the BAR `releaseR` anchor, the S&W 27 `hip`), `patches/player-tppose.json` + `tools/tppose/tppose.json` (the hunt
group re-solved because the grip points moved). Also applied batch D's 12-line `skinPix` patch to `gen-v06g.js` (its own commit).

Evidence (`docs/reports/img/v051-art-pack/`):

| File | Shows |
|---|---|
| `emu-marlins-model70.jpg` | emulator, 39A / 336 / Model 70: before hip, before ADS, after hip, after ADS (the numbers are the right / left wrist bend in degrees and the arm stretch) |
| `emu-ads-sight-zoom.jpg` | emulator, ADS at 1600x900, the sight area x2, no arms: before (left) and after (right), 39A, 336, Model 70 |
| `game-marlins-hip.jpg` | real client, hip, 336 / 39A / Model 70: before (left, the v051-hands "after" capture of the base branch, 1280x720 scaled) and after (right) |
| `game-marlins-ads.jpg` | real client, ADS, 39A / 336 / Model 70: before (left) and after (right); the harness draws its crosshair over the after sights |
| `game-ads-sight-zoom.jpg` | real client, ADS without HUD, the sight area x2: 39A before, then 39A, 336, Model 70 after |
| `emu-garand-bar-thompson-sw27.jpg` | emulator, Garand, BAR, Thompson, S&W 27: before hip / ADS, after hip / ADS |
| `game-garand-bar-thompson-sw27-after.jpg` | real client, after: hip and ADS of the four (before: the audit's `img/v051-audit/guns-b/h1.jpg`, `h2.jpg`, `a2.jpg`) |
| `game-reload-clips.jpg` | real client: the 39A tube insert, the 336 gate insert and the S&W 27 open / eject / insert / close clips playing (row 18) |

## Row 1 (sev 7): Marlin 39A, Marlin 336, Model 70 at ADS

**What was wrong.**
- The rear sight (`notchSight`) was a 0.45 u deep block with a 0.16 u notch whose shoulders stood 0.12 u over the sight line, so the bead
  showed as a dot sitting on a navy lump.
- The front sight had an open hood whose top plate stood inside the rear notch as a bar over the bead. On the Model 70 that hood also floated
  0.1 u off the bead (static row 7).
- The 0.25 u grid of `g.d` / `g.b` had snapped the 39A and 336 receiver tops from +0.4 to +0.5 over the bore, only 0.16 / 0.2 u under the
  sight line, so the receiver's rear face filled the picture right under the notch.
- The 39A wrist box (`stock_wrist`) had been snapped up to the bore line, 0.3 u over the comb. At ADS its dark rear face was a brown slab
  right under the sights, and at the hip its light top face was a wood plank lying on the stock.
- The Model 70 bolt, cocking piece, safety and screws were light-grey steel just under the sight line: the "grey squares".
- The gloves: see row 3. The right hand at ADS was the "black glove slab".

**What changed (`gen-v06g.js`).**
- New `buckhornSight()` for all three rifles: a thin 0.15 u black blade, a 0.22 u wide U notch whose bottom sits 0.10-0.11 u under the
  sight line, the shoulders 0.03 u over it, short horns at the outer ends (semi-buckhorn), and a light diamond insert under the notch (the
  Marlin elevation-blade diamond).
- New `beadSight()`: a thin post and a 0.17 u brass bead whose top is the sight line. There is no hood. Seen from the eye, the bead sits in
  the bottom of the notch with light on both sides.
- 39A and 336: the receiver pieces are exact (`dx` / `x`), top +0.4. The 39A rear-sight base is 0.08 u lower, so more blade shows.
- Hammer: exact, blued (a gunmetal test read as a grey square under the notch). Model 70: the bolt body, shroud, cocking piece and safety
  are blued; the screws, bolt stop and knob are dark steel; the bottom metal is blued.
- 39A wrist: the visible wood is `stock_wrist_wood` (exact, its top 0.15 u under the comb line), so there is no step.
- The ADS distances, eye heights and sight points are **unchanged** (`adsDist` 0.38 / 0.38 / 0.5). Moving the eye closer makes the
  sights bigger but, with the derived support-hand orientation, bends the left wrist past the 35 deg limit (39A: 0.30 gives 32 deg,
  0.24 gives 47, 0.18 gives 59). Moving `arms.categories.hunting.shoulderL` back compensates at ADS but stretches the hip arm to 1.24-1.30.

**Result.** A real open-sight picture on all three: a black semi-buckhorn, a brass bead in the U, the diamond under it, and a strip of
receiver top below (`emu-ads-sight-zoom.jpg`, `game-marlins-ads.jpg`). The grey squares on the Model 70 are gone. The 39A left wrist
is unchanged: 14 deg at the hip, 25 at ADS (`arms-emu`).

**Still not right.**
- The sight is small: the eye sits 2.2 u (7 cm) behind the butt plate, 17.6 u from the rear sight, so the buckhorn is about 40 px wide at
  1600x900.
- The comb is still a wood wedge in the lower centre. With the eye behind the butt, the comb's top face runs from the bottom of the screen
  up to just under the receiver. The 39A's comb drop is the photo-fitted real one (0.76 u under the sight line at the tang).
- The only real fix is an ADS eye over the comb (x 6-8, `adsDist` about 0.1). That needs a per-pose support-hand anchor (`derive-anchors.js`,
  hand-off) and probably a near-plane check. With that, the stock and the right hand leave the frame and the rear sight doubles in size.
- **Model 70**: the left hand still stands over the forend left of the sights at ADS (wrist bend 76 deg). Its orientation is the shared
  `guardL` one that v051-hands left unchanged. The right glove is still large because the trigger alignment fixes the hand height (below).

## Row 3 (sev 6): Marlin 39A / 336 at the hip, the right glove

**What was wrong.** The firing hand sat high on the wrist. Its back, cuff and knuckles stood over the comb line on the far side of the
stock: a spiky dark mass at the lower right at the hip, and the black slab right of the sights at ADS. On the 336 the hand sat
behind the receiver on the dipped wrist, about 1 u higher than on the 39A.

**What changed.** The firing-hand anchor comes from `derive-anchors.js` (`S.gripR('stock_wrist', WR)`: a fixed point at 62 % length and
45 % height of the `stock_wrist` box, not mine to edit). The visible wood cannot reach low enough without filling the lever loop. So
`stock_wrist` is now an **anchor box** (`anchorBox()`) that carries only the name: every face is disabled except its top face, which lies
inside the wrist wood (or under the tang on the 336) and is never seen. The tools that take the grip point from the tesselated element
(`GRIP_ELEMS`: view-model kick pivot, `gen-tppose`, `derive-transforms`) need at least one face; with none, `gen-tppose` crashed.
- 39A: anchor box 7.6-10.45 x [+2.45, +4.45]. The hold point drops 0.55 u (3.90 to 3.35); the wrist drops 0.15 u and moves 0.2 u forward.
  The trigger alignment (`zAlign: 'trigger'`) keeps the index finger on the trigger, so the hand cannot drop by the whole amount.
- 336: anchor box 7.2-10.25 x [2.25, 3.70]. The hand moves from behind the receiver onto the pistol grip at the rear of the loop
  (wrist 6.15 / 4.22 to 7.45 / 3.32), the same place as on the 39A.
- The lever-cycle clips ride the `lever` anchor, which derives from the same box, so the fingers stay in the loop
  (checked in game, `lever-cycle-*_t45`).

**Result** (`game-marlins-hip.jpg`): the dark mass over the stock is gone on the 39A and much smaller on the 336, and the right glove at
ADS is about half the size on the 336.

**Still not right.**
- The finger tips still show under the receiver at the hip, as small dark stubs left of the lever: the fingers in the loop.
- The 336 keeps a few dark shapes behind the stock at the right edge: the cuff and forearm.
- Model 70: the same idea on its `pistol_grip` was dropped. Its hand is set by the trigger alignment (`zAlign`), so moving the hold point
  0.5 u down the grip moved the wrist less than 0.1 u.

## Row 5 (sev 6, pose part): S&W 27 at the hip

**What was wrong.** The revolver used the pistol hip turn (`[-4, 9, 3]`). The bore's true pitch is the same as the M1911's (3 deg), but a
short barrel over a tall frame, seen from that rear angle, reads as pointing straight up, and frame, cylinder and hand merged.

**What changed** (`v06g-viewmodel-seed.js` POSES.sw27): its own hip `rot [-4, 16, -4]` (7 deg more yaw, the muzzle 7 deg lower), with
the hip `pos` moved 1.9 cm so the firing palm stays exactly on the M1911A1 spot (`pistol-hands.js`: dR 0.000 cm at hip and sprint, PASS).

**Result:** the barrel runs left in profile and the cylinder shows (`game-garand-bar-thompson-sw27-after.jpg`).

**Still not right.**
- The support wrist bend at the hip is 65 deg (was 54; M1911 57). The left hand is behind the gun at the hip, so it does not show.
- The near-black finish is batch D's.

## Row 18 (sev 5): Marlin 39A and S&W 27 reload "frozen"

**Finding: harness artefact.**
- `make-shotlist.js` captures every non-shotgun gun's reload as the `reloadEmpty` clip role. The 39A (tube, one round per
  `shellInsert`) and the S&W 27 (staged: `reloadOpen` / `reloadEject` / `shellInsert` / `reloadClose`) have `reloadEmpty: null`, so
  no clip played and the 13 frames were the idle pose.
- Captured by their real roles (`game-reload-clips.jpg`), the clips play in game: the 39A raises the muzzle and the left hand brings
  each round to the port; the 336 loads through the gate with the right thumb; the S&W 27 swings the cylinder out, ejects muzzle up,
  loads round by round and swings it shut.

**Not changed.**
- On the 39A the left hand (sleeve) covers the tube port in the loading pose, so the .22 round entering the tube is barely visible.
  Six alternative `shellPose` turns were tried in the emulator; the hand still covered the port in all of them.
- Making the round visible needs the left hand to come over the far side of the tube: the `shell` anchor orientation in
  `derive-anchors.js` (hand-off) plus new clip offsets.
- Hand-off for `make-shotlist.js` (not mine): use `shellInsert` for tube guns and the staged roles for the revolver and the Win 21
  instead of `reloadEmpty`.

## Row 27 (sev 4): Marlins, ejection port and light-grey rectangles

- 39A bolt: `gunmetal` instead of the light `steel-worn`, with a thin lit polish line (`BOLT_HI`) and a dark notch. The port now reads
  as a dark opening with a dark bolt, not a white/black checker. 336 round bolt: `gunmetal`.
- The light-grey `C.lt` screw and pin rectangles on both receivers are now dark screw heads (`SCREW`) with a slot line. The lever pins
  are `gunmetal` and 0.04 u proud (were 0.06, light grey). The 336 saddle ring is an open ring of four wires, not a solid grey plate.
- The same light-grey marks on the Thompson receiver, frame and magazine and on the BAR magazine and gas block are now `SCREW`.

## Row 28 (sev 4): floating and odd parts

`conn.js`: one component for all eight pack guns (BAR was 3, Thompson 2).

| Part | Before | After |
|---|---|---|
| BAR `mag_release` | 0.15 u under the receiver, 0.3 u behind the housing, light grey | joins the trigger housing and the receiver, parkerized (the BAR `releaseR` reload anchor follows it, checked in the emulator) |
| BAR `swivel_front` | 0.1 u under the forearm | reaches into it, parkerized |
| Thompson `charging_handle` | the stem floated 0.1 u over the receiver top (the grid had put the top at 0.0), light-grey knob | stem down into the top slot, blued knob |
| Model 70 `front_sight_hood*` | floated 0.1 u off the bead | replaced by `beadSight` (row 1) |
| Model 70 grey cubes | light-grey bolt parts, knob, safety, screws | blued / dark steel (row 1) |
| Garand "+" knobs | octagons along the **bore** (`ro`, x 11.2-11.9), so their cross-sections stood beside the aperture as two "+" crosses at ADS | `discZ()`: round knobs turning about the gun's Z axis, radius 0.22, on the sides of the sight base |

## P3 (batch A)

- **Win 21 walnut**: the skinned `woodg` multiplier `[1.5, 1.45, 1.3]` is now `[1.36, 1.33, 1.24]`, nearer the other walnut. The base
  `wood-walnut` tile is batch D's, so judge it after the merge.
- **Lever-gun icons** (ideas, transforms are batch G's): the darker hammers and bolts and the brass bead already separate the 39A a little.
  - A slightly lower icon pitch would show the lever loop below the receiver.
  - The 336's pistol grip and the Win 21's two barrels read best at a flatter, larger icon scale.

## Hand-offs

- **derive-anchors.js** (the other session):
  - The Model 70 support hand (`guardL` orientation, wrist bend 76 deg at ADS, fingers over the forend left of the sights).
  - A per-pose support-hand anchor for the hunting rifles, so that the ADS eye can move over the comb (row 1, "still not right").
  - The 39A `shell` hand orientation, so that the round is not hidden behind the hand at the tube port (row 18).
  - Note: the hunting guns' `stock_wrist` is now an anchor box with only a hidden top face; the visible wood is `stock_wrist_wood`.
- **make-shotlist.js** (harness): capture the real reload roles (row 18).
- **Batch E**: the gloves are near-black from behind. A slightly lighter glove back would make the remaining right hand at ADS read as a
  hand, not a slab.
- **Batch D**: the gunmetal tone is used for the 39A / 336 bolts, pins and screws, the Thompson knob and the Model 70 small parts.

## Checks

- `tools/release.ps1 -Models -Textures -SkipBoot`: every generator and validator PASS up to `validate: translations`, which fails as
  on the base branch (68 untranslated 0.510 keys, not this batch). The remaining checks, run by hand:
  - `check-guide-links`: 793 links, 0 broken.
  - `test-ballistics`: passed.
  - `loudness --check`: OK.
  - `dotnet test`: 624 passed.
  - `build.ps1`: build OK, zip 8866 KB.
  - `boot-test -FailOnError`: errors=0.
- Also passing:
  - `zfight.js` on all gun shapes: 0.
  - `conn.js`: 1 component for all 8 pack guns.
  - `pistol-hands.js`: PASS.
  - `v06g-viewmodel-seed --check` and `v06g-mech-clips --check`: up to date.
- AutoShot: two rounds (lock `%TEMP%\ma-autoshot.lock` taken and released, `-BuildTag art-pack`, scratch data path, login copy
  removed). In round 1 the first-join tip covered the 39A shots, so round 2 starts with a warm-up shot and takes the 39A last.
