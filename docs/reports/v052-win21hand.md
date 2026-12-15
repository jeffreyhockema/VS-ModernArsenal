# v052-win21hand: support hand through the barrels (Winchester Model 21, Model 70, SMLE)

Branch `v052-win21hand`, for 0.520.0-pre.4. ModDB report: "the Winchester Model 21 (double barrel): the left hand clips a bit
on the barrel" (first person).

## What was wrong

The arms rig puts the hand bone exactly on the support anchor (`guns.<id>.anchors.gripL` in `config/viewmodel.json`, written by
`tools/shapepreview/derive-anchors.js`), so whether the glove goes through the gun depends only on that anchor, its ADS / sprint
variants, the clip offsets and the finger pose. Bob, kick and the IK elbow do not change it. The emulator had no check for it, so
I added one (`tools/shapepreview/hand-clip.js`). It takes every glove and finger box of the left hand (palm, wrist, 3 segments per
finger, thumb) and every box of the gun, both as oriented boxes, and measures how deep they overlap (separating-axis test, depth
in shape units; a finger box is 0.54 thick, so 0.54 means the whole finger is inside). It runs at the hip, ADS, sprint,
half-way into ADS and sprint, crouch, four walk-bob phases, kick, and every phase of every clip (step 0.05).

Fingers that rest in the surface of the wood go about 0.5 into it on every gun, including the ones that look right in game,
because the finger boxes are blocky. So the number that matters is how deep the hand goes into **steel that is not inside the
wood**. The barrel boxes hidden inside a forend are cut away first. The check also reports the highest fingertip (`tipTop`) and
how far any finger sticks out of the near (left) side of the forend (`leftOut`).

Before (hip; the same in every clip phase because the hand does not move on the gun):

| gun | steel overlap | where | highest fingertip | finger out of near side |
|---|---|---|---|---|
| Win 21 | 0.40 | wrist box in the frame bar; middle finger 0.34 in the right barrel; index tip between the barrels | 6.66 (rib top 6.40) | - |
| Model 70 | 0.38 | middle and index fingers wrapped over the barrel | 5.47 (barrel top 5.63, forend top 4.76) | 0.47 |
| SMLE | 0.08 | middle finger on the right barrel | 5.85 | 0.38 (index tip out of the left side of the forend) |

The Win 21's W21_L frame (v051-hands2) keeps the knuckles level and holds high on the forend (at y 0.3). The forend top of a
side-by-side is right under the barrels, so the curled index and middle fingers came up the right side of the forend into the
barrels, and the index tip showed above the rib when seen from the eye. That is the reported clip, and it is visible in the
before shots below. The Model 70 (M70_L) did the same over its single barrel, and the SMLE uses the same frame.

## The fix

The fix is anchor data only, in `derive-anchors.js` (block `v052-win21hand`, after the sprint frames). I did not touch
ArmsMeshes.cs, gen-arms.js or the arms textures. The finger pose (`forendL`) is unchanged.

The new holds cradle the forend from below, like HUNT_L on the Marlins. The hold point is lower on the forend. The metacarpals
run forward, up and right across it. The back of the hand faces down and left. The curled fingers wrap the right side of the
forend **under** the barrel, and the thumb lies along its upper left side.

The v051-hands rejection was about something different. That earlier attempt wrapped the fingers higher and the tips rose above
the barrels. Here every fingertip stays under the barrel top: Win 21 5.99 vs rib 6.40, Model 70 4.95 vs 5.63. The tips are also
out of the ADS sight window.

The values come from a search (`tools/shapepreview/hand-clip-search.js`) over the hand frame (rise / yaw / roll), the hold point
on the forend (at x / y), the palm offset, the knuckle offset and the thumb-side shift. Its cost is made of:

- the wrist bend at the hip, ADS and half ADS (or in the sprint pose and half-way into it);
- a hard bound on visible-steel overlap (0.03), also half-way into the pose for the sprint frames (`--half`), because the
  runtime blends the hip and variant anchors;
- the palm touching the wood and the fingertips resting on it;
- the fingertips below the barrel top;
- no finger left of the forend centre line and no thumb right of it.

The first candidates had the back of the hand facing right. They curled the index and middle fingers back out of the forend's
left side (the debug and eye views showed it), so I added the side term and the `--yz 0` limit. I judged the candidates in
`hand-clip-sheet.js` close-ups (hip, ADS, sprint, the player-eye view, top, left, right, front, section), then in game.

| | Win 21 | Model 70 | SMLE |
|---|---|---|---|
| hold point at (x, y) | 0.2, 0.3 -> 0.36, -0.38 | 0.35, 0.0 -> 0.27, -0.68 | 0.12, 0.0 -> 0.12, -0.39 (same spot by the receiver) |
| ADS variant | none | dropped (it lowered the hold 0.25 at ADS; the new hold is lower than that) | dropped (sight window 0 px either way) |
| sprint frame | new (W21_S2) | new (M70_S2) | unchanged |

![emulator before / after](img/v052-win21hand-emu.jpg)

*Emulator, hip: hip view, player eye, top, right side; each gun before then after. Before, the knuckles sit on top of the Win 21
barrels and over the Model 70 barrel, and the SMLE index tip shows on the left of the forend.*

## Numbers (emulator)

Steel overlap (hand-clip.js; worst over the states / clip phases):

| gun | hip | ADS | sprint | half sprint | worst clip phase |
|---|---|---|---|---|---|
| Win 21 | 0.40 -> 0 | 0.40 -> 0 | 0.34 -> 0 | 0.34 -> 0 | 0.40 -> 0.16 (unjam pull, see below); break-open, inserts, close, inspect, firemode 0 |
| Model 70 | 0.38 -> 0 | 0.38 -> 0 | 0.19 -> 0 | 0.38 -> 0 | 0.38 -> 0 |
| SMLE | 0.08 -> 0 | 0 | 0 | 0 | 0.08 -> 0 |

Highest fingertip: Win 21 6.66 -> 5.99 (rib 6.40), Model 70 5.47 -> 4.95 (barrel top 5.63). Finger out of the near side of the
forend: Model 70 0.47 -> none, SMLE 0.38 -> none.

Left wrist bend in degrees (wrist-audit.js, measured the same way as in v051-hands.md; extension / deviation in the report files):

| gun | hip | ADS | half ADS | sprint | clips (on gripL) | ADS glove px in sight window |
|---|---|---|---|---|---|---|
| Win 21 | 32 -> 21 | 42 -> 8 | 38 -> 10 | 26 -> 17 | break-open 51 -> 29, inserts 42 -> 19, close 42 -> 32, unjam 32 -> 26 | 107 -> 0 |
| Model 70 | 18 -> 14 | 25 -> 14 | 17 -> 4 | 24 -> 23 | bolt cycle / open / close 18 -> 14-18, unjam 21 -> 14, round insert 6 -> 19 | 211 -> 0 |
| SMLE | 19 -> 14 | 22 -> 14 | 15 -> 1 | 30 -> 30 | cycle 19 -> 14, unjam 20 -> 14, open / close 19 -> 24, charger insert 11 -> 24 | 0 -> 0 |

The bend got worse only in the bolt-action loading clips (Model 70 round insert 6 -> 19, SMLE open / charger / close up to 24).
Those clips roll the gun towards the shooter while the hand stays on it, and the new hand frame is turned further from the
forearm in that roll. 24 is below the hip values the guns had before and well under the ~35 deg limit used in v051-hands. Every
other pose and clip bends less than before. Stretch (K) stays 1.01-1.11.

## Other guns checked (not changed)

The same check on the other guns the brief named:

| gun | hip / ADS overlap | where | wrist hip / ADS | judged |
|---|---|---|---|---|
| Marlin 336 | 0.26 / 0.25 | index on the side of the barrel (barrel top 5.83, tip 5.68) | 14 / 9 | light side contact, not visible from the eye |
| Marlin 39A | 0.25 / 0.25 | index on the side of the barrel; the tip reaches the barrel top (5.43 vs 5.38) | 14 / 9 | light side contact; borderline at ADS (the finger shows beside the barrel, not over it) |
| Garand | 0.20 / 0.20 | index and ring fingers on the op rod | 14 / 26 | the op rod runs along the right of the handguard, the fingers lie on it |
| 870 | 0.16 / 0.16 | index on the side of the barrel above the pump | 11 / 13 | light contact |
| SPAS-12 | 0 / 0 | - | 12 / 12 | clean |

In the clip paths (transitional, the hand travelling between anchors, a few frames):

- Garand en-bloc reload at t 0.05: palm 0.86 in the stock.
- 870 shell insert at t 0.55: middle finger 0.50 in the receiver.
- SPAS-12 shell insert at t 0.55: palm 0.86 in the pistol grip.
- Marlin 39A tube insert at t 0.30: palm 0.40 in the barrel band.

These are reload hand paths, not the hold, and outside this report's scope. I left them as they are.

## In game (AutoShot)

`tools/shapepreview/autoshot/v052-win21hand-run.ps1` (shot list `v052-win21hand-shots.js`): daylight, no HUD, the real client,
with the same shots before and after for:

- the eight guns: hip, hip looking down, ADS, sprint;
- the Win 21 and the Model 70 also: two walk-bob phases, a shot, and the reload and inspect clips at several phases (Win 21
  break-open, shell insert, close and inspect; Model 70 bolt cycle, round insert and inspect);
- the other six: one clip each.

The before run was the branch base (0.520.0-pre.3 + translations). The after run was this branch. Each run took 122 captures,
1280 x 720, in a scratch data path. Left: before, right: after (lower right of each frame):

![in game before / after](img/v052-win21hand-game.jpg)

*Win 21 hip, ADS, sprint, break-open (t 0.30) and shell insert (t 0.20); Model 70 hip and sprint; SMLE hip.*

![Win 21 hip, close](img/v052-win21hand-zoom.jpg)

*Win 21 at the hip (top) and in a walk-bob phase (bottom), before / after. Before, a grey finger block shows on the rib between
the barrels and the knuckles sit on them. After, the barrels are clear, the hand is under the forend and the thumb lies along
its upper left.*

What the in-game shots show:

- **Win 21**: no glove on or through the barrels at the hip, in either walk phase, at ADS, sprinting, firing, in the break-open,
  both shell inserts, the close, or inspect. At ADS the thumb and the side of the hand show at the lower left of the forend,
  under the barrels and out of the sight picture.
- **Model 70**: the fingers no longer wrap over the barrel at the hip or at ADS, and the bolt-cycle frames are clean. In the
  sprint pose the gun is canted towards the shooter, so the fingertips on the far (right) side of the forend show above the
  barrel's silhouette, behind it. In the gun frame they are 0.8 under the barrel top and touch nothing (emulator 0 overlap). They
  are not through the barrel as before, but they are visible.
- **SMLE**: the hand sits under the forend by the receiver; the index tip no longer shows on the left side.
- **Marlin 336, 39A, Garand, 870, SPAS-12** (anchors unchanged): the after frames match the before frames. Mean pixel difference
  is 4.4-4.6 of 255 against 5.3-5.7 for the changed guns; the rest is clouds and grass.

## Imperfections / open

- **Win 21 unjam pull**: 0.16, was 0.40. The generic `unjam` clip moves the left hand to the missing charge handle, which falls
  back to gripL with an offset, so the thumb brushes the left barrel for about a third of the clip. It is rare (malfunctions
  only), and fixing it would mean a per-gun clip change.
- Model 70 sprint: the gun is canted, so the fingertips on the far side of the forend show above and behind the barrel
  silhouette. They are not touching it (0 overlap, 0.8 under its top). A sprint frame with the tips lower still would remove that.
- The new holds show more of the glove below the gun at ADS: SMLE 1047 -> 1905 px of the frame, all of it below the gun line
  (above-the-gun px 559 -> 603, none in the sight window). Win 21 is 502 -> 350.
- The Marlin 39A index tip reaches the barrel top at ADS (listed above). I did not change it: it is the user-approved v051-hands
  hold and it is side contact.
- The emulator's oriented boxes are the mesh boxes, so a 0.03 bound leaves contact, not visible penetration. Near-plane
  clipping stays 0 px at the hip and ADS (near-clip.js). Third person is not affected: the anchors are first person only.
- v052-nativearms (a parallel branch) uses the same anchors. The new holds were judged with the current arm meshes only.

## Files

- `tools/shapepreview/derive-anchors.js`: block `v052-win21hand` (W21_L2 / W21_S2, M70_L2 / M70_S2, SMLE_L2), then
  `derive-anchors.js --write` -> `config/viewmodel.json` (only the gripL of win21, model70 and smle changed).
- New tools: `tools/shapepreview/hand-clip.js` (audit), `hand-clip-search.js` (search), `hand-clip-sheet.js` (emulator
  close-ups), `hand-clip-ortho.js` (box blueprint), `autoshot/v052-win21hand-shots.js` and `v052-win21hand-run.ps1`.
- `CHANGELOG.md` (0.520.0-pre.4 Fixed), `docs/DEVELOPMENT.md` (tool row), this report.

## Checks

- `tools/release.ps1 -SkipGen`: **passed**. That covers validate-json, validate-refs, completeness, lang-coverage, guide links,
  ballistics, the loudness ladder, `dotnet test` (886 / 886), the Release build and zip, and the boot test (errors=0).
- Staleness checks, run by hand: `derive-anchors.js --write` twice gives no diff in `viewmodel.json`, and the only anchors it
  changes against the base are the three gripL entries. `v06g-viewmodel-seed --check` and `v06g-mech-clips --check` are up to
  date. `gen-partmaps --check` passes its structural check (it cannot find the Backrooms assets, as usual in a worktree).
- `release.ps1 -Check` stops at its first step, `merge-lang --check`, in this worktree. The cause is line endings only:
  `core.autocrlf` checks out en.json with CRLF and the generator writes LF, with 0 keys to add or change. That fails on the base
  commit as well, and this branch does not touch any lang file. So I ran the remaining steps with `-SkipGen`.
- No en.json key was added or changed, so no translations were needed.
- In game: AutoShot before / after as above. Both runs ended with the known vanilla NullReferenceException at the soft exit,
  after all captures.
