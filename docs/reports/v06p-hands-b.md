# v0.6 polish, wave 2: hands of the Thompson, M1 Garand, BAR and S&W Model 27 (v06p-hands-b)

Branch `v06p-hands-b`, from `v06p-integration` @48ace74. The user's request: "Pay special attention and make adjustments to the hand placement on
the new guns and the hand and arm positions during the animations of the new guns like reloading, etc." This branch covers four of the eight
pack guns; the Marlins, the Model 70 and the Winchester 21 are `v06p-hands-a`'s.

Status:
- **Every reload and unjam clip of the four guns now follows the gun's manual of arms** (and the Garand gets its own inspect), with the hands on
  the parts they work (anchors that ride on the moving part, so the part and the hand move together). Nine new clips, five reworked, seven new hand anchors, three new
  finger poses (added, no existing pose changed).
- **ADS**: the Garand and BAR rear apertures were a dark block with a pinhole. The aperture opening is larger (model, two numbers) and the
  Garand eye distance is 0.22. The ring now reads like the M4A1's, with the front post and its ears inside.
- **Rest poses**: the BAR's left hand moved forward and up on the forearm (it hung under the receiver). The Thompson's hands were checked on the
  wave-1 geometry and are on the grip and the foregrip wood. The S&W rest pose is untouched (`hipAlign`), `pistol-hands.js` passes.
- **Other guns**: no other gun's `viewmodel.json` entry, clip or pose changed (key-by-key diff), no other shape changed (checksums), third person unchanged.

## 1. Sources: the manuals of arms

| Gun | Source | What the clips take from it |
|---|---|---|
| M1 Garand | **FM 23-5**, *U.S. Rifle, Caliber .30, M1* (1943; archive.org `Fm23-5`): para 12b (loading), 12c (partial clip), 13b (unloading a partial clip), 15a (empty clip). American Rifleman, "How do I avoid M1 thumb?" | 12b: "place the thumb on the center of the top round in the clip and press the clip straight down into the receiver until it catches"; the edge ("knife edge") of the right hand against the op-rod handle so the bolt cannot close on the thumb; the hand is removed and the op rod goes forward. 13b: the right hand pulls the op rod to the rear and holds it, "place the palm of the left hand over the receiver and depress the clip latch with the left thumb, allowing the clip to be ejected up into the hand"; "do not relax the rearward pressure on the operating rod handle until after the clip has been removed". 15a: the empty clip is ejected after the last round, the bolt stays back. |
| BAR M1918 | **FM 23-15**, *Browning Automatic Rifle, Cal. .30, M1918A2* (1940; archive.org `Fm23-15`): para 27 (loading), 34b (immediate action), 67 (replacing magazines) | 67a: "the automatic rifleman pushes the magazine release with his right thumb and the magazine falls out of its own weight"; full magazines are "grasped and carried forward by the right hand" from the belt and "placed in the receiver with one rapid, smooth movement" (67b); 67b(2): "the operating handle is drawn to the rear after the last shot"; 34b: "pull the operating handle completely to the rear and then push it forward"; 27: the magazine is "ordinarily inserted after the rifle has been cocked". The release is in the front of the trigger guard (the model's `mag_release`), the handle on the left. |
| Thompson M1928A1 | FM 23-40 / TM 9-1215 (1942). The scanned manuals could not be read as text (image-only PDFs), so the sequence comes from the M1928A1 mechanism and the standard drill: open bolt, no bolt hold-open (after the last round the bolt is forward on an empty chamber; TM 9-1215 warns that the bolt flies forward if the actuator is let go unrestrained), actuator knob on top of the receiver, magazine catch beside the trigger guard, stick magazine pulled straight down. Loading order as for the BAR: cock, then insert the magazine. | |
| S&W Model 27 | S&W revolver manuals (current S&W J/K/L/N-frame revolver manual; USAF TO 11W3-4-2-51, S&W Model 15 revolver: "pressing the thumbpiece forward ... releases the cylinder to swing out"; Gun Digest on the hand ejector: the cylinder tilts out of the left side) | Right thumb pushes the thumbpiece (cylinder latch) forward, the left fingers push the cylinder out to the left from its right side, muzzle up and the ejector rod is pushed (left thumb), rounds go in one by one (as before), the cylinder is pushed shut and the support hand regrips. |

## 2. Per gun

### M1 Garand (`enbloc-reload`, `enbloc-eject-reload`, new `garand-unjam`, `garand-inspect`)
Before (wave 1): the loading hand was a pinch turned palm-down on the op-rod anchor; it floated above the rifle at the start and the end of the
clip (it came from and left to a point high above the receiver), the receiver was rolled 25 deg towards the eye so the hand covered it; the
partial-clip eject was a ping with no hand; unjam played the generic rifle clip, whose left hand looks for a charging handle the Garand does not
have (it stayed on the forend); inspect tapped a magazine the Garand does not have.

After:
- **Loading (FM 23-5 para 12b).** New anchor `clipR` (derive-anchors, Garand `extra`): the right hand flat along the right side of the receiver,
  fingers forward, back of the hand outward, the thumb over the top on the clip, the hand's edge at the op-rod handle (which is held back while
  empty). The clip and the hand share one path (the clip part track and the hand offsets are the same keys), so the hand carries the clip from the
  belt (below right, out of view), over the receiver, onto the follower and presses it straight down; holds; the thumb swings out to the right;
  the hand comes off the handle to the right and down; the op rod slams home (the sound and slam timing of the `enbloc-insert` recording are
  unchanged: event 0.5, slam 0.74-0.79). New pose `blade` (flat hand, thumb out). The rifle is rolled -10 deg instead of -25 and yawed 15 deg,
  so the hand lies along the side and the clip shows between thumb and receiver.
- **Partial clip, hold R (para 13b).** The right hand pulls the op-rod handle back and holds it; the left palm comes over the receiver (new
  anchor `clipL`, rides on the clip part: palm down, fingers across, thumb to the rear left, where the clip latch is); the clip pops up into the
  left palm (ping), the left hand carries it away down-left and goes back to the forend; only then does the right hand let go of the handle and
  load a full clip (the loading half, scaled into 0.38-1 of the 2.2 s).
- **Unjam**: immediate action, the right hand pulls the op-rod handle fully back and lets it go (op rod 3.3 u).
- **Inspect**: the rifle inspect's gun motion without the magazine tap (built from the live `inspect-rifle` by `v06g-mech-clips.js`).
- The empty-clip ping (`enbloc-ping`) is unchanged.

### BAR M1918 (new `bar-mag-empty`, `bar-mag-tactical`, `bar-unjam`)
Before: the BAR played the AR clips: the LEFT hand swapped the magazine, then slapped an M4 bolt catch the BAR does not have (its hand fell back
to the forearm), the gun rolled 40 deg so the butt filled the right half of the screen; the tactical reload was the M249's feed-cover clip
(`lmg-tactical`: anchors `lid` / `box` the BAR does not have); unjam hooked the left handle from above, the forearm across the view.

After (FM 23-15):
- **Empty**: the left hand slides back to the operating handle on the left (new anchor `chargeL`, rides on the handle), pulls it fully back and
  pushes it forward (para 34b / 67b(2)) and returns to the forearm; the right hand leaves the wrist for the release in the front of the trigger
  guard (new anchor `releaseR`), presses it, and the magazine falls out by its own weight (para 67a); the right hand goes down to the belt, comes
  back with the full magazine (new anchor `magR`, rides on the magazine), seats it and slaps it home, back to the wrist. Cocked first, then the
  magazine (para 27).
- **Tactical**: the same right-hand magazine change without the cocking.
- **Unjam**: the left hand pulls the operating handle back and pushes it forward (para 34b).
- The gun moves less: rolled -22 deg (left side to the eye) for the handle, +18 deg (magazine well to the eye) for the magazine.
- **Rest**: `gripL` 0.3 -> 0.42 along the forearm and at 0.6 of its height (was 0.42): the hand wraps the side of the forearm ahead of the
  magazine instead of hanging under the rear of it. Left arm stretch at the hip 1.07 -> 1.11.

### Thompson M1928A1 (new `tommy-mag-empty`, `tommy-mag-tactical`, `tommy-unjam`)
Before: the generic SMG clips: the gun rolled 38 deg (the butt filled the right of the screen), and the left hand charged from the RIGHT side
over the receiver (the `charge` anchor hooks the knob from the right), so the left forearm crossed the whole view.

After:
- **Empty**: cock first (open bolt, no hold-open): the left hand reaches over from the left to the actuator knob on top (new anchor `knobL`,
  rides on the knob) and pulls it fully back; the knob stays back (cocked). Then the trigger finger leaves the trigger to the magazine catch,
  the left hand pulls the stick magazine straight down and away, brings the full one up into the guide and slaps it home, back to the vertical
  foregrip. The gun is pushed forward and in during the work (the Thompson's receiver sits close to the eye at the hip).
- **Tactical**: the magazine change only. **Unjam**: the actuator pulled fully back by the left hand.
- **Rest**: checked on the wave-1 geometry (grip, trigger and magazine 1.8 u further forward): the right hand is on the pistol grip with the
  index on the trigger, the left hand on the upper part of the vertical foregrip with the wood showing below it (see the close-ups). No change.

### S&W Model 27 (`revolver-open`, `-eject`, `-close` reworked, new `revolver-unjam`)
The rest pose comes from the pistol hip alignment (`hipAlign`, v06p-pistols) and is untouched; `revolver-shot` keeps `grip: true` and the
pistol trigger-off pose. Before: the left hand worked at fixed offsets from its support grip and never touched the cylinder or the rod; the
right thumb did nothing at the latch; unjam played `unjam-pistol`, which racks a slide the revolver does not have (nothing moved).

After:
- **Open**: the right thumb pushes the latch forward (new pose `pistolLatch`: thumb forward, trigger finger off); the left hand slides forward
  under the cylinder and takes it (new anchor `cylL`, rides on the crane: palm on the left of the cylinder, fingers under it to its right side),
  so the hand swings the cylinder out.
- **Eject**: muzzle up, the left hand on the cylinder slides forward so the thumb drives the ejector rod in (the hand follows the rod's 1.3 u
  stroke), then goes for the first round. (A palm strike on the rod tip was tried: with the muzzle up the left forearm crossed the whole view.)
- **Insert**: unchanged (left hand on the round, one by one).
- **Close**: the left hand comes from the last round onto the cylinder, swings it half shut and flicks it home, then regrips.
- **Unjam**: the right thumb cocks the hammer (new pose `pistolCock`), the cylinder turns one chamber, the thumb lets the hammer down.

## 3. ADS (Garand, BAR)

The wave-1 note: "the rear sight block fills the screen centre and the aperture is small". With the same model, `adsDist` alone cannot fix it:
the ratio of hole to block is fixed by the model, so moving the eye closer enlarges the block as much as the hole, and moving it away
shrinks the hole. The aperture opening was 0.2 u (6 mm) on a 0.9 u wide sight (the real M1 hole is 1.5 mm, but at 3 in from the eye it is
seen out of focus as a wide ring; games draw it as a ring, as our M4A1 does). Changes:

| Gun | Model (`tools/modelgen/gen-v06g.js`, `peepSight` hole radius) | `adsDist` | Hole at ADS (share of the screen height) |
|---|---|---|---|
| M1 Garand | 0.1 -> 0.17 (hole 0.34 u) | 0.2 (rifle) -> 0.22 | 4.9 % -> 7.3 % |
| BAR | 0.1 -> 0.15 (hole 0.30 u; the bar under the hole keeps 0.05 u) | 0.24 (unchanged) | 4.7 % -> 7.0 % |

The sight line is unchanged (the hole stays centred on the post top), so the sights stay exactly on the view axis (emulator at a 12 deg FOV:
the post and its ears sit in the middle of the ring). The Thompson's picture (0.27, its Lyman aperture) was not flagged and is unchanged.
`emu-ads-before-after.jpg`: per gun, before (left pair) and after (right pair), ADS and the 12 deg sight picture.

This is the one model edit of this branch (two numbers in the garand / bar blocks of the shared generator; `node tools/modelgen/gen-v06g.js
garand bar`): only `shapes/item/gun/garand.json` and `bar.json` changed (checksums of every shape, mount point, item type, texture and patch file
before and after); no texture atlas changed (so no rust variants), the mount points and transforms are unchanged, `zfight.js` 0 pairs.

## 4. Files

| File | Change |
|---|---|
| `tools/shapepreview/v06g-mech-clips.js` | The Garand en-bloc clips rewritten; new clips `garand-unjam`, `garand-inspect`, `bar-mag-empty`, `bar-mag-tactical`, `bar-unjam`, `tommy-mag-empty`, `tommy-mag-tactical`, `tommy-unjam`, `revolver-unjam`; `revolver-open` / `-eject` / `-close` hand tracks; `GUNS` gains `bar` and `thompson` (their seeded `parts` / `sounds` plus the clip wiring) and the Garand / S&W `unjam` / `inspect` roles. Two small generic additions, marked `v06p-hands-b`: `POSES` (new finger poses written into `arms.poses`: `blade`, `pistolLatch`, `pistolCock`; new names only) and clips given as a function of the live file (`inspectFrom`), plus the `duration` key in the writer (only clips that have it). |
| `tools/shapepreview/derive-anchors.js` | One generic addition marked `v06p-hands-b`: a gun's `extra` (named full anchor specs). Rows of my four guns: Garand `clipR` / `clipL`, BAR `gripL` and `magR` / `releaseR` / `chargeL`, Thompson `knobL`, S&W `cylL`. Guns without `extra` are unaffected (their anchors are byte-identical). |
| `tools/shapepreview/v06g-viewmodel-seed.js` | Garand `adsDist` 0.22 (POSES); the BAR SEED line no longer seeds `clips` (v06g-mech-clips.js owns that key now, same pattern as the Garand `sounds`). |
| `tools/modelgen/gen-v06g.js` | The Garand and BAR aperture hole radius (section 3). |
| `config/viewmodel.json`, `shapes/item/gun/garand.json`, `bar.json` | Regenerated (seed --write, mech-clips, derive-anchors --write; `gen-v06g.js garand bar`). |
| `tools/shapepreview/v06p-hands-sheet.js` (new) | Offline hand / clip preview of the four guns: hip with side cameras, ADS and a 12 deg sight picture, hand close-ups, every clip at its keyframes with a camera that follows the gun (gun-relative cameras, or the player's eye zoomed on the action). |
| `tools/shapepreview/autoshot/v06p-hands-b-shots.js`, `v06p-hands-b-run.ps1` (new) | The in-game shot list (by clip ROLE, so the same list shoots before and after) and its lock-taking runner. |

Not changed: C# (no engine change was needed: hand tracks, part anchors, poses and clip roles already existed), the third-person poses
(`gen-tppose --write` reproduces the committed files: the hand points of the four guns did not move), the hip / sprint poses, sight points,
the other 19 guns.

## 5. Proof that nothing else changed

- `viewmodel.json`, key by key against `48ace74`: changed `guns.thompson / garand / bar / sw27` (anchors, clips, Garand adsDist), the clips listed
  above, and three NEW poses. No other gun, clip, category, pose or top-level key differs (the Marlins, Model 70 and Win 21 entries and clips
  are byte-identical, so `v06p-hands-a` can merge on top).
- Shapes / mount points / item types / patches / gun textures: checksums before and after; only `garand.json` and `bar.json` shapes differ
  (the other differences were CRLF-only rewrites, not committed).
- `node tools/shapepreview/pistol-hands.js`: exit 0, the S&W firing hand `dR 0.000 cm` at hip and sprint (palm [15.25, -12.79, 31.33] cm).
- Every hand key of every clip each of the four guns plays names an anchor the gun has and a pose that exists (scripted check).
- Generators: `v06g-viewmodel-seed.js --write`, `v06g-mech-clips.js`, `derive-anchors.js --write` reproduce the live file; `v06g-mech-clips.js
  --check` up to date.
- Third person: `gen-tppose` per-gun solver error unchanged: Thompson 0.0, BAR 0.0, S&W 0.0 cm; Garand 0.5 (hold / aim / sprint) and 0.7
  (reload). The Garand shares the `hunt` group with `v06p-hands-a`'s Marlins and Win 21, so it was left as it is (0.7 is the wave-1 value).

## 6. Evidence (`docs/reports/img/v06p-hands-b/`)

**Offline** (`tools/shapepreview/v06p-hands-sheet.js`, the view-model emulator = the game's pose, clip and arm-IK math). BEFORE = `48ace74` (a
detached worktree), AFTER = this branch, same tile selection:

| File | Shows |
|---|---|
| `emu-thompson-before-after.jpg` | hip, empty reload 0.14 / 0.19 (cocking) / 0.3 / 0.45 / 0.74 (magazine), unjam 0.38 |
| `emu-garand-before-after.jpg` | hip, ADS, clip loading 0.2 / 0.32 / 0.45 / 0.56 / 0.72 / 0.8, partial-clip eject 0.1 / 0.16 / 0.22, unjam |
| `emu-bar-before-after.jpg` | hip (front and left: the left hand on the forearm), empty reload 0.14 / 0.18 (handle) / 0.32 (release) / 0.38 (falls) / 0.6 / 0.76 (seated), tactical, unjam |
| `emu-sw27-before-after.jpg` | hip, open 0.5 / 1, eject 0.3 / 0.45, insert, close 0.2 / 0.4, unjam |
| `emu-ads-before-after.jpg` | Thompson / Garand / BAR ADS and the 12 deg sight picture, before (left pair) / after (right pair) |

**In game** (AutoShot, real 1.22.7 client, 1280x720, `tools/shapepreview/autoshot/v06p-hands-b-run.ps1`, lock `%TEMP%\ma-autoshot.lock` taken and
released by the runner on each run, scratch data paths, the login copies removed). BEFORE built from the `48ace74` worktree, AFTER from this
branch; the same shot list, clips by role. Every clip frame has five throw-away lead-in captures 0.01 apart (the 0.15 s arm cross-fade). Runs:
before 63 shots / 197 captures, after 63 / 197, plus one short run per state for the unjam clips (the first runs asked for "unjam" by name,
which is also the generic category clip's name, so they showed the generic clip: the unjam shots now name each gun's clip). I looked at every
keyframe. Client logs: no `[Error]` and no Modern Arsenal warning; the only exception is the known vanilla `RenderToPrimary` NRE when AutoShot
closes the window.

| File | Shows |
|---|---|
| `<gun>-ingame-fp-before-after.jpg` (thompson, garand, bar, sw27) | hip, ADS, sprint, every reload clip at 3-6 phases, unjam, inspect; before on top |
| `<gun>-ingame-tp-before-after.jpg` | third person front and side: aim, hold, reload, sprint (unchanged: the hands stay on the gun) |

What the in-game frames show: the Garand thumb-loads along the right of the receiver and the clip pops into the left palm on the partial
eject; the BAR's butt no longer fills the screen and the right hand does the magazine; the Thompson cocks from the left at the top knob and
changes the magazine with the gun mid-view; the S&W's left hand holds the swung-out cylinder and works the rod. The ADS rings of the Garand and
BAR show the post clearly. The in-game frames match the emulator frames.

## 7. Checks (on the committed tree)

- `tools/release.ps1 -Check`: **RELEASE PIPELINE PASSED** (13 steps: merge-lang, partmaps, validate-json, validate-refs 0 errors / 134 warnings
  (the integration's count), validate-completeness, lang-coverage, guide links, ballistics, loudness, `dotnet test` 468 passed, `build.ps1`,
  boot test `errors=0`, package). The first try failed at `merge-lang --check` only because this worktree's checkout of `en.json` had CRLF line
  endings (autocrlf); a `merge-lang.js` run rewrote it with LF and no content change (nothing committed).
- `tools/reliability/sweep.ps1` (own work dir `%TEMP%\ma-v06p-hands-b-sweep`, lock): **PASS**, 198 handbook pages (21 guide, 171 item, 6 block) and 189
  tooltips, 0 failed, 0 `[Error]` lines apart from the known AutoShot exit crash.
- `node tools/shapepreview/pistol-hands.js`: exit 0. `v06g-mech-clips.js --check`: up to date. `zfight.js` on the two changed shapes: 0 pairs.

## 8. Known limits

- **Thompson magazine catch**: the model has the catch on the right side of the frame (`mag_catch`, z 8.4-8.6); the M1928A1's catch is a lever
  on the LEFT, worked by the right thumb. The clip uses the trigger finger, which can reach the right-side part; moving the element is a
  model fix for a later pass.
- **Thompson actuator after the reload**: the model's rest pose has the knob forward (bolt closed), while a cocked open-bolt Thompson keeps it
  back; the knob eases forward in the last 10 % of the reload / unjam.
- **S&W**: the gun stays in the right hand while the left hand loads (the clips' layout since v06g-mech); a full gun-to-the-left-hand switch
  would need the gun to follow the left hand, which the view model cannot do. The close's first frames still bring the left forearm in from
  the left edge.
- **No dedicated thumb bones**: the M1 thumb press and the revolver thumb work are hand placements plus finger poses (`blade`, `pistolLatch`,
  `pistolCock`); the thumb itself is small on screen.
- **Garand third person** stays in the shared `hunt` group (0.5-0.7 cm).
- The BAR inspect is the LMG category's (gun motion only) and the Thompson's the SMG category's (with its magazine tap), both unchanged.
