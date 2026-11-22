# Third-person two-handed gun poses

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Goal (user): replace the one-handed, arm-out "lantern" hold with a proper CoD / Battlefield third-person look. Long guns are shouldered: stock in the shoulder pocket, right hand on the grip, left hand on the handguard, head canted when aiming. Pistols use a two-handed isosceles grip. The RPG rests on the right shoulder. Each gun gets hold (low ready), aim, sprint and reload variants.

Status:
- Built with 0 warnings and 0 errors.
- `validate-json` OK. `validate-refs` 0 errors; it now also checks the pose animations.
- Boot test `errors=0`, with no warning lines.
- Checked in game with AutoShot over 4 rounds, about 350 captures.
- Not installed.

## 1. How it works

### Player animations (`patches/player-tppose.json`, generated)
The patch is additive only: it never replaces a vanilla array or animation. `validate-refs` errors if a patched code collides with a vanilla one.
- **Shape animations.** 64 `add` ops on `/animations/-` of `game:shapes/entity/humanoid/seraph-faceless.json` (side `Universal`). Each one is a static keyframe with `onAnimationEnd: Repeat`, like the lantern pose, so it persists.
- **Metadata.** 64 `add` ops on `/client/animations/-` of `game:entities/humanoid/player.json` (side `Server`).
  - Entity types exist as assets only on the server; clients receive them from it. A `Universal` op only produced 64 "missing file" lines in the client log.
  - Verified in game: the server applies all of them ("167 patches, successfully applied 167"). The client applies the 64 shape ops.
- **Codes.** `ma-<state>-<group>`:
  - state: `hold`, `aim`, `sprint`, `reload`.
  - group: `pistol`, `smg`, `rifle`, `shotgun`, `sniper`, `barrett`, `lmg`, `rpg`.
  - Each has a `-fp` variant.
- **Blending:**
  - The arm elements (`UpperArmR/L`, `LowerArmR/L`, `ItemAnchor`) use `AddAverage` with weight 500. The idle (1), walk (1) and sprint (2) arm swings get under 1 %, and the legs keep walking and running.
  - Head, neck and torso offsets use pure `Add` mode (not in `elementWeight`). They stack on walk, sprint and vanilla head look.
  - Ease in 12 for aim, 8 for the others; ease out 8.
- **`-fp` variants.** Each has its own shape animation, with an animation code equal to the meta code. This matters because `PlayerAnimationManager.IsAnimationActive` looks the first-person variant up as an animation key.
  - They are solved so the gun lands exactly where the old lantern derivation put it in first person (FX frames match within 1 mm).
  - So the vanilla held-item path is unchanged in first person: rusted guns, and the legacy fallback.
  - The custom view model is untouched. A first-person check after the change (`fp-unchanged.png`) shows the custom view model with the new gloved arms and no vanilla arm.

### Solver (`tools/tppose/`)
- `lib.js`:
  - Seraph forward kinematics, with the same math as `vsemu.js` (`GetLocalTransformMatrix` v0, attachment points).
  - A damped least-squares IK for each arm (upper arm, forearm, wrist = ItemAnchor). Its objectives:
    - hand position;
    - optional hand orientation;
    - elbow on a two-bone "pole" construction, so elbows hang naturally;
    - elbow hinge kept in the arm's bending plane, with no hyperextension;
    - small wrist and regularisation terms.
- `gen-tppose.js`:
  - **Pose tables.** In the body frame (right, up, forward):
    - long guns: butt-pad position and pitch / yaw / roll;
    - pistols: the grip;
    - RPG: the tube underside under the heat guard, on top of the right shoulder.
    - Plus elbow poles, left-hand target and head / torso offsets.
  - **Gun geometry** is read from the shapes:
    - grip: the existing `GRIP_ELEMS` rule;
    - butt pad;
    - support point: under the handguard / forend, slightly to the left;
    - magwell.
  - **One hand-to-gun relation.** The gun is rigid in the right hand, with one `tpHandTransform` for every state. The aim pose fixes the relation (position-only IK, wrist at 0). Hold, sprint and reload are then solved for position + orientation, and the wrist absorbs the rest.
  - **Solve accuracy.** Every right hand is under 1 mm and 0.3°. Every left hand is under 1 mm, except LMG aim at 2.6 cm (reach limit).
  - **Per-gun error.** Animations are per group, so the left hand is off by the gun's handguard difference from the group average: rifle 2.9 to 3.4 cm (M4 / AK / SCAR), SMG 1.5, shotgun 1.4, pistol 0.1 cm.
  - **Outputs:** the patch and `tools/tppose/tppose.json` (per gun: `tpHandTransform`, animation codes).
- `render.js`: emulator previews, evaluated end to end through `vsemu.js`:
  - `vsemu.js` now applies the mod's JSON patches to the seraph and `player.json`. Disable that with `VSEMU_NO_PATCHES=1`.
  - Then the real blending (idle + pose), then the gun on the RightHand point.
  - Output: `docs/screens/tppose/emu-*.png`.
- `shots.js`: the AutoShot list for these checks.

### Pipeline
- `derive-transforms.js` reads `tools/tppose/tppose.json`:
  - The hand transform is the third-person solve.
  - The first-person legacy ADS offsets and FX frames are re-derived on the `-fp` poses. The world poses are identical to before; the transform-space ADS deltas changed.
  - The third-person FX frame `view.tp` uses the aim pose, because firing raises the gun.
  - It writes `holdAnimation`, `aimAnimation`, `sprintAnimation` and `reloadAnimation` into the mount points.
- `merge-transforms.js` copies all four fields into `attributes.firearm` (run by `gen.js`).
- Rusted guns get `heldTpIdleAnimation: ma-hold-<group>` through `gen-rusted.js`: two-handed in third person, unchanged in first person.
- Full chain: `node tools/tppose/gen-tppose.js --write && node tools/shapepreview/derive-transforms.js --write && node tools/datagen/gen.js && node tools/datagen/gen-rusted.js && node tools/datagen/gen-showcase.js`.

### Code
- **`Shared/FirearmProps.cs`**: new fields `AimAnimation`, `SprintAnimation`, `ReloadAnimation` (JSON keys of the same names).
- **`Firearms/TpPose.cs`** (new):
  - `Select` picks one pose by priority: reload or clearing a jam, then aim or fired within 0.7 s (hip fire raises the gun to the shoulder), then sprint, then hold.
  - `Resolve` falls back to the vanilla lantern pose, with one warning, if another mod replaced the player shape and our animations are missing. The check is cached.
- **`Server/FirearmServer.cs`** (targeted edits):
  - `PoseFor` uses the server's real controls for sprint, plus `st.Ads`, `st.LastShotMs` and `st.Busy`.
  - The tick keeps exactly one pose running through the existing `SetHoldAnimation`, which stops the old pose so it eases out.
  - The ADS packet raises the gun at once.
  - The old opt-in `SetAimAnimation` / `ShooterState.AimAnim` / `MAItemFirearm.AimAnimationOf` path is removed (superseded).
  - Server-started animations are synced, so other players see the same poses.
- **`Client/FirearmClient.cs`** (targeted edits):
  - `UpdateHoldAnimation` mirrors the same choice locally for an instant pose (`Ads.Target`, sprint, reloading/unjamming, local shot time).
  - Every frame it stops this gun's other poses. The server's animation sync re-adds animations to the own player but never removes them, so a stale aim pose would otherwise stick.
  - `FireOne` stamps the shot time.
  - The dev-only `DebugTpState` is used by the harness.
- **`Client/TpAimFollow.cs`** (new):
  - Wraps each gun-holding player's third-person head controller and is re-wrapped when vanilla recreates it.
  - After vanilla's head look it bends `UpperTorso` with the look pitch (clamped ±65°) and zeroes the head and neck pitch, so the barrel stays on the aim line in third person when looking up or down. Vanilla only tilts the head.
  - The local player's body turns with the camera while a gun is held. Vanilla lets it lag up to 69° when standing.
  - It is skipped while sprinting and when mounted. It is wrapped in `SafeRun`, and first person is unaffected.
- **`Client/MountPoints.cs`**: third-person FX (muzzle flash, casings, lasers) rotate about the same torso pivot by the same bend, so flashes stay on the muzzle when aiming up or down.
- **Harness (`Debug/Client/AutoShotRunner.cs`)**, small additive edits:
  - `walk` / `walkSprint`: holds the real movement keys, so the legs and the server controls move.
  - `tpPose`: forces the local state.
  - `autoMs` / `autoEveryMs`: holds the trigger (full auto) and captures frames while it is down.

## 2. In game (AutoShot, `docs/screens/tppose/`)

| Screenshot | What it shows |
|---|---|
| `m4a1_aim_tpfront.png`, `m4a1_aim_tpside.png` | Shouldered M4: stock in the shoulder pocket, right hand on the grip, left hand under the handguard, head canted onto the stock. |
| `front-all.jpg`, `side-all.jpg`, `back-all.jpg` | 7 guns (M4, AK, Barrett, M249, 870, M1911, RPG-7) × hold / aim / sprint / reload, front / side / back. Side sheet also includes walk / run. |
| `m1911_aim_tpfront.png` | Two-handed isosceles pistol grip. Pistol hold is a two-handed low ready; sprint is muzzle-up at the chest. |
| `rpg7_aim_tpside.png` | RPG on the right shoulder, right hand on the trigger grip, left hand under the front of the tube. Hold is muzzle up 16°, sprint is over the shoulder, reload is lowered with the left hand at the muzzle. |
| `barrett_hold_tpfront.png` | Low-ready hold: muzzle down to the left. |
| `walk-run.jpg` | Real walking and running: legs walk or run, the upper-body pose holds, vanilla sprint lean. |
| `fullauto.jpg` | M4 / AK / M249 with the trigger held for 1.5 s. The first frame is still hold; from about 100 ms the gun is shouldered and stays there for the whole burst. The muzzle flash sits on the drawn muzzle. |
| `fire-semi.jpg` | Barrett, 870, M1911 and RPG hip fire raise to aim; the RPG back-blast comes from the venturi. |
| `aim-up.png` | Aiming 30° up: the torso bends and the barrel follows the aim line. Before `TpAimFollow`, the gun stayed level and only the head tilted. |
| `fp-unchanged.png` | First person (hip / ADS / sprint) still uses the custom view model; no vanilla arms appear. |
| `emu-m4a1.png`, `emu-m1911.png`, `emu-rpg7.png` | Emulator previews, 4 states × 4 views. They matched the game. |

Critique after the rounds:
1. **Pistol sprint (round 1).** The arm hung down by the hip and read as limp. Changed to a muzzle-up chest carry, which also matches the first-person pistol sprint.
2. **RPG (emulator).** The tube clipped through the large seraph head. Moved it 8 cm to the right, onto the top of the shoulder.
3. **Aim up / down (round 1).** The gun stayed level while the head looked up. Fixed with `TpAimFollow` (round 2).

## 3. Multiplayer, first person, compatibility
- **Other players.** They see the server-started pose. It is synced by the animation manager: CRC lookup through the patched metadata, 50 ms tick. `TpAimFollow` runs on every client for every gun-holding player, using their synced pitch. Body yaw is synced from the owner's client, so the bend and the turn look the same to everyone.
  - Not tested with a second real client; only singleplayer, where the client and server run in one process.
- **First person** is unchanged:
  - The custom view model and hidden vanilla hands are as before.
  - The `-fp` variants reproduce the old first-person gun placement exactly.
  - `TpAimFollow` only wraps the third-person animation manager.
- **Immersive first person** (`-ifp`) has no variant, so it runs the third-person poses: the gun sits in the full body's hands. Its legacy ADS offsets were derived for the non-immersive first-person pose and were never exact in that mode; not re-tuned.
- **Other mods** patching the player get additive entries only. A mod replacing the player shape gets the lantern fallback, with one warning in the log.

## 4. Remaining / for the user
- **Per-gun fit.** Poses are per group, not per gun. The left hand is within 1.5 to 3.5 cm of each gun's own handguard (visually on the handguard).
- **Reload pose** is static: left hand at the magwell, gun canted. It is not a magazine-swap motion.
- **Hip-fire raise** holds the aim pose for 0.7 s after a shot (`TpPose.FireRaiseMs`).
- **Torso follow** is full (1.0). Large pitches (±60°) bend the torso a lot; this is a matter of taste (`TpAimFollow.Follow` / `MaxDeg`).
- **Body yaw** turns instantly with the camera while a gun is held (CoD style).
- **Not my code, seen in the logs:** one client `[Fatal] Exception in async LoadSounds thread` (`OggDecoder.OggToWav` NRE). A sound file in the current tree fails to decode, probably one of the new, uncommitted gore sounds.
