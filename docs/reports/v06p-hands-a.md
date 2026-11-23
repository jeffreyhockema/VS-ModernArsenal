# v0.6 polish, wave 2: hands of the Marlin 39A, Marlin 336, Winchester Model 70 and Winchester Model 21

Branch `v06p-hands-a`, from `v06p-integration` @48ace74. `v06p-photo2` (@39651da, its Marlin 336 rework) was merged in before the 336
was tuned (merge `b1dfbfe`); the Model 21 is unchanged by that branch (no usable photo), so it was tuned on the current model.

Scope: hand placement in every pose and the hand / arm motion of every clip of these four guns. Data and generator changes only: no C#,
no model, no clip timing, sound event or stage duration moved.

## 1. What changed, per gun

### Marlin 39A
| Item | Before | After |
|---|---|---|
| Lever cycle (`lever-cycle-39a`) | The right hand moved by a fixed offset (1.2 / -0.9 u) while the loop swung 3.7 u: the fingers left the loop (held point drifted 1.75 u = 5.5 cm off the lever). | The right hand rides the lever (new anchor `lever` = the grip carried by the lever part) and turns back 22 deg of the lever's 50 deg about the knuckles: the fingers stay in the loop (drift 0.3 u = 1 cm) and the hand opens with the lever instead of the wrist swinging round the pin. Same key times and eases as the lever. |
| Tube loading (`tube-insert-front`) | Gun across the body; the port at the tube front was 25 cm out of reach of the left hand, so the hand floated detached from the arm (in game: a black block at the muzzle). | Real 39A procedure: the rifle is held up by the wrist (right hand), muzzle high and left, pulled towards the body, rolled so the port (right side of the tube, near the muzzle) faces up (`shellPose` pos [-0.1,-0.2,0], rot [-50,50,20]). The left hand brings each round from the side into the port (path `T39_FROM` -> `T39_MOUTH`), lets go and fetches the next. Arm stretch 1.14, gap 0. The hand's back faces out (anchor `shell` turned 90 deg about the metacarpals). |
| Grip poses | Right thumb wrapped over the wrist, left thumb up beside the forend. | `huntTrigger` (thumb along the right side of the wrist) and `forendL` (left thumb laid forward along the forend): neither stands in the low iron-sight picture any more. |
| ADS | `adsDist` 0.3: wide comb wedge, large rear-sight block. | 0.38: narrower comb, smaller rear sight, bead in the notch on the crosshair (left-arm stretch 1.14 at ADS). |

### Marlin 336 (on the v06p-photo2 model)
| Item | Before | After |
|---|---|---|
| Lever cycle | as the 39A | as the 39A (lever pin 13.35 / 3.75 unchanged by photo2; the hand follows the new loop) |
| Gate loading (`tube-insert-gate`) | The LEFT hand let go of the rifle and pushed rounds into the gate while the right hand stayed on the wrist. | Manual of arms: the left hand holds the rifle at the front of the receiver (new anchor `recvL`), the right hand brings the round and the right THUMB pushes it nose first through the gate (new anchor `shellR`: back of the hand out, fingers round the receiver, thumb on the case head). The gun is rolled further left with the muzzle raised so the gate faces the camera and the right hand (`shellPose` [0,-0.05,-0.05] / [-60,0,20]). The round path starts behind the gate (13.4..14.7 after photo2). Stretch 1.11. |
| Support hand | forend 0.55 | 0.45 of the (now shorter) photo2 forend |
| Grip poses, ADS | as the 39A | as the 39A (`adsDist` 0.38) |

### Winchester Model 70
| Item | Before | After |
|---|---|---|
| ADS | `adsDist` 0.3: the right hand sat 8 cm from the eye and, with the wrapped thumb, filled the lower half as a dark mass ("the optic mount reads as a dark mass"); the left thumb stood up left of the bead. | `adsDist` 0.5 (right hand 26 cm from the eye), `huntTrigger` / `forendL` thumbs. With the arms switched off the picture was already clean, so the clutter was the hands, not the mount (emulator check). |
| Top loading (`m70-bolt-open`, `m70-round-insert`, `m70-bolt-close`) | The LEFT hand left the forend to load, the right hand hung at the grip. | The right hand opens the bolt (lift and pull: unchanged, knob contact within 0.5 u through the whole stroke), goes on to the round over the open action (new anchor `shellR`: palm down, thumb and fingers on the round), carries it down to the feed lips and thumbs it into the magazine (the hand follows the round in), lifts away right for the next, and finally closes the bolt. The left hand stays on the forend throughout. Stretch <= 1.18 while loading. |
| Bolt cycle | ok | unchanged apart from the return pose `huntTrigger` |

### Winchester Model 21
| Item | Before | After |
|---|---|---|
| Support hand at the hip | 0.4 of the beavertail (far forward, near the tip) | 0.25 (stretch 1.02) |
| Break open (`break-open`) | right thumb on the top lever, the left hand drops the barrels (it rides the barrels part) | the same, then the right hand leaves the wrist and comes to the open breech with the first shell |
| Shells (`break-insert-r`, `-l`) | the LEFT hand loaded while nothing held the open gun | Manual of arms: the gun is broken over the left hand (it keeps the forend), the RIGHT hand drops the shells in (anchors `shellR` / `shell2R` ride on the right / left barrel's shell; the hand holds the shell by its base from below and to the right, so the forearm comes in low). The open gun is held stock low, muzzle up 20 deg, chambers to the eye and within the right hand's reach (`W21_OPEN`; the old pose was 0.69 blocks from the right shoulder, stretch 1.24). Every insert starts and ends at the same point (`W21_C`), and the left-barrel insert reaches its own shell while that shell is still hidden, so the chained stages do not jump. |
| Close (`break-close`) | | the right hand returns to the wrist, the left lifts the barrels shut |
| ADS | shotgun `adsDist` 0.4, breech, top lever and thumb under the bead | 0.5 and `huntTrigger`: the breech is smaller and the wrapped thumb is gone |

### Third person
After the wave-1 model passes (and photo2's 336) the shared `hunt` animation held the Marlins' left hand 1.4 cm (39A) and 2.0-2.2 cm (336)
off the gun. `gen-tppose.js` now re-chooses the two Marlins' hand points (an override block after the gun table) so their offsets from
the grip equal the mean of the Win 21's and the Garand's. Solver error per gun, hold / aim / sprint / reload:

| | before | after |
|---|---|---|
| marlin39a | 1.4 / 1.7 cm | 0.1 / 0.1 |
| marlin336 | 2.0 / 2.2 | 0.1 / 0.1 |
| win21 | 0.2 / 0.3 | 0.2 / 0.1 |
| garand (shared group, not my gun) | 0.6 / 0.4 | 0.3 / 0.2 |
| model70 (own group) | 0.0 | 0.0 |

## 2. Shared code and data touched (marked `v06p-hands-a`)
- `config/viewmodel.json` `arms.poses`: three NEW poses (`huntTrigger`, `huntTriggerOff`, `forendL`), written by `v06g-viewmodel-seed.js`. No existing pose changed; only my four guns reference them.
- `tools/shapepreview/derive-anchors.js` `derive()`: an optional `lever` anchor (gripR carried by a part), `shell` may be an object of overrides, and optional full-spec anchors `shellR` / `shell2R` / `recvL`. All three only act on spec keys that only my guns use. My four SPECS rows are replaced by an override block after the table (the original rows are untouched, to keep the merge with v06p-hands-b simple).
- `tools/shapepreview/v06g-mech-clips.js`: my guns' clip functions only (lever, tube front, gate, break open / inserts / close, Model 70). The old shared `tubeInsert()` is kept (unused now) and the old left-hand `breakInsert()` was removed.
- `tools/shapepreview/v06g-viewmodel-seed.js`: the poses above and an `adsDist` override block after `POSES`.
- `tools/tppose/gen-tppose.js`: an override block for the two Marlins (above). It changes the shared `hunt` animation, which the Garand also uses: its error went down (0.6 -> 0.3 cm). No other group changed.

Proof that nothing else moved: a key-by-key diff of `viewmodel.json` against 48ace74 lists only `arms.poses.{huntTrigger,huntTriggerOff,forendL}` (added), `guns.{marlin39a,marlin336,model70,win21}.*` and the clips `lever-cycle-39a/-336`, `tube-insert-front/-gate`, `break-open/-insert-r/-insert-l/-close`, `m70-bolt-cycle/-open/-round-insert/-close`. No `events` key changed. `pistol-hands.js`: exit 0, all four pistols `dR 0.000 cm`.

Generated files: `release.ps1` rewrites small `viewModel.ads*` / hand-transform values of the Garand, 39A and Win 21 on every run (the drift v06p-photo2 reported). The 39A and Win 21 ones are committed as generated; the Garand's were reverted to 48ace74 (hands-b's gun; the final integration run settles it).

## 3. Method and measurements
- Offline: a scratch harness around `viewmodel-emu.js` / `arms-emu.js` sampled every clip at 101 steps and reported, per hand, the IK reach gap (hand drawn off the end of the arm), the stretch K, the largest jump between steps and the nearest approach to the eye; a contact probe measured the distance from the hand's held point to the part it works (lever loop, bolt knob). Poses were chosen with small grid searches (reach, on-screen position, forearm-to-camera distance, the loading port facing the eye) and then judged visually. Generators were the only writers of `viewmodel.json`.
- Final per-clip numbers (all four guns): reach gap 0.0 cm in every clip (the 39A insert was 24.8 cm), max stretch 1.25 (the Model 70 bolt cycle, unchanged; the M249's left arm is 1.19 at the hip), largest per-1 % step jump 2.4 cm (unchanged bolt-open start).
- In game: AutoShot before (detached worktree at 48ace74) and after, 44 shots / 139 captures each (hip, ADS, sprint, every clip at 3-5 phases after 5 lead-in frames, third person hold / aim / front / sprint / reload), plus a Model 21 re-shoot after its last change. Lock `%TEMP%\ma-autoshot.lock` taken by the runner and released; scratch login copies removed.

## 4. Evidence (`docs/reports/img/v06p-hands-a/`)
| File | Shows |
|---|---|
| `game-marlin39a.jpg`, `game-marlin336.jpg`, `game-model70.jpg`, `game-win21.jpg` | real client, before (top) / after (bottom): hip, ADS, sprint, every clip at several phases, third person |
| `emu-*.jpg` | emulator, before / after, the same keyframes |

## 5. Manual of arms (sources)
- Marlin 39A: the inner magazine tube is unlocked at the muzzle end and drawn out until the loading port in the outer tube is exposed, rounds are dropped in, the tube is pushed back and locked (Marlin tubular-magazine manuals, e.g. the Model 60 owner's manual on the same design: https://www.manualsdir.com/manuals/720708/marlin-model-60.html?page=5; the 39A tube / port parts: https://www.wikipedia.org/wiki/Marlin_39A). The inner-tube pull itself is not animated (no inner-tube part on the model; see gaps).
- Marlin 336: cartridges are pushed nose first through the spring-loaded side loading gate (https://www.wikipedia.org/wiki/Marlin_336, https://rangerpointstore.com/news/installing-a-new-marlin-loading-gate-key-points/, https://www.americanrifleman.org/content/review-henry-side-gate-lever-action-rifle/). The right-thumb / left-hand-on-the-receiver detail follows the task brief and common practice; I did not find it in a manufacturer text this session.
- Winchester Model 70: Winchester owner's manuals (https://www.winchesterguns.com/support/owners-manuals/model-70.html, https://archive.org/download/MManuals/WinchesterModel70Manual.pdf). The search summaries confirm the bolt / magazine description; the exact "press down and back under the lips" wording was not re-read this session.
- Winchester Model 21 / side-by-side: top lever pushed right by the shooting-hand thumb, barrels drop, ejectors throw out the fired hulls, shells dropped in, gun closed by raising the barrels. Common manual of arms per the brief; no manufacturer text was retrieved this session.
- Lever cycling: fingers in the loop, the hand opens with the lever (brief); the real hand does pivot with the loop, so the hand turns partly with it rather than the wrist staying literally fixed.

## 6. Known gaps and judgement calls
- **Win 21 loading**: with the breech close to the eye and the shell going in from behind, the loading hand covers part of the breech at the moment of insertion whichever hand loads; the right hand now comes from below-right so the shell is seen on its way in and the forearm stays low. It is busier than the wave-1 left-hand version in a still frame; it follows the manual of arms (the gun broken over the left hand).
- **Model 70 / Marlins loading**: the loading forearm is large in frame (the action is about 0.3-0.4 blocks from the eye at these poses). It reads like the M40A3 bolt hand, the old quality bar.
- **39A inner tube**: not animated (needs a new model part).
- **Shared category clips** (`firemode`, `bolt-unjam` on the Model 70) still key the stock `trigger` / `triggerOff` poses, so the right thumb wraps over the wrist for the length of those clips and blends back (0.15 s). Fixing that needs per-gun copies of shared clips; left alone.
- **Marlin support hand at the hip**: stretch 1.17 / 1.19 (as after wave 1; the M249 is 1.19). Not changed.
- **ADS**: the comb wedge and the right hand still show in the lower part of the picture, as on the R870 (the quality bar). The sights are on the view axis by construction (the ADS pose puts the sight point on the axis with the bore parallel; sight points unchanged).
- **Not checked in game**: live reloads driven by the reload key (only the frozen keyframes), sounds.

## 7. Checks
- `node tools/shapepreview/v06g-mech-clips.js --check`: up to date; seed `--write` -> mech-clips -> `derive-anchors --write` reproduce the live file.
- `tools/release.ps1 -Check`: RELEASE PIPELINE PASSED (13 steps: lang, partmaps, validate-json, validate-refs 0 errors / 134 warnings (as v06p-integration), completeness 0 / 22, lang-coverage, guide links, ballistics, loudness, `dotnet test`, build, boot test `errors=0`).
- `tools/reliability/sweep.ps1`: PASS (198 handbook pages, 189 tooltips, 0 failed, 0 `[Error]` lines).
- `node tools/shapepreview/pistol-hands.js`: exit 0.

## 8. Tools added
- `tools/shapepreview/autoshot/v06p-hands-a-shots.js`, `v06p-hands-a-run.ps1` (`-Tag before|after`, `-Guns`): the shot list and lock-taking runner used above.
