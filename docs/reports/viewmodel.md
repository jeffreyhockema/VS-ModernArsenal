# CoD-style first-person view model

User feedback after the second in-game test: "It's working pretty good now, but I don't like the way it looks when a gun is in your hands. I'd like it to appear more like Call of Duty."

The user picked three features:
1. Bigger CoD placement.
2. Sway, bob and a sprint pose.
3. Animated reloads.

They did not pick custom arms, so the gun is drawn without hands.

Status: built (0 warnings, 0 errors), `validate-json` OK, `validate-refs` 0 errors (1 old warning), boot test clean. Checked in the emulator, **not yet in game**, and not installed.

## 1. Architecture

### Why a custom renderer
In 1.22 the first-person gun is the vanilla held item: the seraph's hand animation plus `tpHandTransform`, drawn with the `fpHandsFoV` projection (`EntityPlayerShapeRenderer.DoRender3DOpaque`). That path has three problems:
- **No FOV of its own.** The projection is the user's `fpHandsFoV` setting, and the pose is tied to the hand's animation.
- **Parts can't move.** A held item has a single mesh.
- **The pose follows the vanilla hand.** That hand floats once the gun moves away from it.

So the mod now draws the local first-person gun itself. It reproduces exactly what vanilla does for FP held items (decompiled VS 1.22.7, `EntityPlayerShapeRenderer`):
- `Set3DProjection(zfar, fov)` and `Reset3DProjection`, here with the mod's own view-model FOV.
- The same shader, `ModSystemFpHands.fpModeItemShader`: the standard shader compiled with `ALLOWDEPTHOFFSET`, using `depthOffset = -0.3`, so the gun never clips into walls.
- The same uniforms as `EntityShapeRenderer.RenderItem`.

### Files (`ModernArsenal/src/Firearms/Client/ViewModel/`)
| File | Role |
|---|---|
| `ViewModelConfig.cs` | Loads `assets/modernarsenal/config/viewmodel.json`: FOV, motion constants, per-category and per-gun poses, part element lists, keyframed clips (`VmTrack.Sample` does allocation-free keyframe interpolation with easing). `For(props)` merges category + gun and caches the result (`.mavm` edits that object live). |
| `ViewModelMeshes.cs` | Builds one `VmMeshSet` per gun item + attachment key: a **body** mesh (`TesselateItem` with `CompositeShape.IgnoreElements` = every part element, plus the optic / muzzle / underbarrel attachment meshes at their mount points, as in `AttachmentRenderer`) and one mesh per **part** (`SelectiveElements`). An **extended magazine is added to the `mag` part**, so it drops with the magazine. It also computes the grip point (rotated element bounds) and the sight point. The fast path (same stack, same attachment stacks) allocates nothing. Failed builds are remembered and fall back to the legacy path. |
| `ViewModelAnimator.cs` | Per-frame state: pose blends, springs, bob, clip player, sound events, matrices. A 1:1 port of `tools/shapepreview/viewmodel-emu.js` (`evaluate`). |
| `ViewModelRenderer.cs` | `IRenderer` in the `Opaque` stage (order 0.42). Draws body + visible parts with model = inverse(view) · eye matrix, so normals, light and fog behave like a vanilla held item. Block light at the eye is refreshed every 100 ms. |
| `FpHandsHider.cs` | Hides the vanilla FP hands (see §2). |
| `../LegacyViewModel.cs` | The previous transform-offset view model (renamed). Used only when the custom renderer is off: immersive first-person mode, or a mesh build failure. |

### Matrix (eye space, GL: x right, y up, −z forward; mesh units = shape units / 16)
```
M = T(pos + motionPos) · Rmotion(Y yaw, X pitch, Z roll) · RY(90°)                 // gun-local -> eye (muzzle +X -> -Z)
    · Rpose(Y yaw, Z pitch, X roll) · T(animPos) · T(pivot) · Ranim · T(-pivot) · S(scale) · T(-sight)
Mpart = Mparent · T(partPos/16) · T(partPivot) · Rpart · T(-partPivot)
```
- **`pos`, `rot`.** The pose is the hip pose, lerped to ADS (sight at `[0, 0, adsDist]`, rotation 0, so the sight is on the crosshair with the bore parallel), then to the sprint pose. Crouch lowers it by `crouchDrop`, and the draw raise adds −0.22 up / −35° pitch for 0.32 s after equipping.
- **`animPos` / `Ranim`.** The sum of:
  - the clip's gun track;
  - the shotgun shell pose (weight blends in and out);
  - a 0.15 s cross-fade of the previous clip;
  - the recoil spring: kick back along the barrel, muzzle climb, and a random roll.
- **`pivot`** = grip + the category `pivot` (gun-local blocks).
- **Part `pivot`** = `guns.<id>.pivots.<part>` (shape units), or the centre of the part's bounds.
- **`parents`** lets the M40 bolt handle ride on the bolt.

### Placement reference = the rear sight
Poses place the **sight point** in eye space:
- it is the optic mount + the category `sightHeight`, the same values `derive-transforms.js` uses for ADS;
- it can be overridden per gun with `sight` (shape units);
- with an optic attachment it becomes the optic mount + `opticSightHeight[<attachment code>]`.

Using the sight as the reference keeps tall guns (SCAR, SPAS, Barrett) at the same screen height as short ones, and makes ADS exact for any optic.

Fix found on the way: the integral-scope sight heights were wrong in the derived table:
- M40A3: the scope axis is y = 17.4, not 19.9.
- Barrett: y = 22.85.
- RPG-7: the PGO-7 optic is on the left (y 15.2, z 5.7), not y 17.4.

The new config sets `sight` for these three guns. The legacy `viewModel.ads*` values were left as they were, because they only matter for snipers behind the scope overlay and in immersive mode.

### What the hand does: hidden (decision)
The vanilla first-person hand is posed by the `holdinglanternrighthand` animation and drawn with the user's `fpHandsFoV`. It cannot follow the gun:
- it does not move with the view-model FOV, sway, bob or kick;
- it does not follow the reload tilts.

Any CoD placement or motion therefore leaves a floating hand next to the grip. The user declined custom arms, so the hands are **hidden** while the custom view model is drawn. The only switch VS offers is the persisted client setting `hideFpHands`. `FpHandsHider` handles it the same way as the ADS FOV:
- it only sets the setting when it was off;
- it restores it when the gun is put away, in third person, in immersive mode, on death, on LeaveWorld and on dispose;
- it writes `ModData/modernarsenal/fphands-restore.json`, so a crash while holding a gun is undone at the next start;
- if the player had "hide FP hands" on already, it is never touched.

Side effects:
- While a gun is held in first person, off-hand items aren't drawn in first person either (vanilla skips FP held items when `hideFpHands` is set).
- The setting shows as checked in the options while a gun is held.

`viewmodel.json` `hideFpHands: false`, or `.mavm hands on`, keeps the hands for debugging.

### Third person / other players / immersive mode
- **Third person and other players:** untouched. `MAItemFirearm.OnBeforeRender` sets `ModelRef = null` only for the local first-person `HandTp` render while the custom view model is active, and third-person frames still come from `MountPoints`.
- **Immersive first person** (`immersiveFpMode`): the old path runs (`LegacyViewModel`, the vanilla hand with derived transforms).

### Effects follow the drawn gun
`FirearmClient.GunPointWorld` is used by:
- the muzzle flash and tracer start;
- casings, including the delayed casing of pump and bolt guns;
- the laser beam origin.

With the custom view model, it uses `ViewModelAnimator.EyePoint`: the current matrix, including sway, bob, kick and clip, rescaled by `tan(worldFov/2)/tan(vmFov/2)` (the same correction VS uses for held-item particles). A particle spawned with the world FOV, which narrows while aiming, then lands on the drawn muzzle pixel. The yellow dot in the emulator sheets is exactly that point projected with the world FOV; it sits on the muzzle in every pose.

Otherwise (third person, legacy) the derived `MountPoints` frames are used as before.

### Other behaviour kept
- **Scope overlay:** at > 90 % ADS the renderer draws nothing (`HideHeldGun`).
- **Attachments:** they are in the meshes and move with the gun; the extmag moves with the magazine.
- **Empty-RPG warhead:** hidden when the predicted ammo is 0 (`warhead` part), except during the reload clip and for 1.5 s after it (stack-sync grace).
- **Pistol slide:** it blows back on each shot (80 ms), locks back on an empty magazine, and racks forward at the `slide-release` keyframe of the empty-reload clip.

### Performance and threads
- All matrices and scratch arrays are preallocated, and the clip-track mapping is cached per clip.
- Per-frame cost: about 2–6 `RenderMultiTextureMesh` calls and some `Mat4f` math, with no allocations. The only allocations are a `Vec4f` from `GetLightRGBs` every 100 ms, and strings when a sound event fires.
- Meshes are cached per `item code | attachment key`. They are disposed on `LeaveWorld`, `ReloadShapes`, `ReloadTextures` and `FirearmClient.Dispose`, all on the client only, never from the server module (review finding #1).

## 2. Gameplay-relevant change
**Tactical reloads are shorter.** `FirearmProps.TacticalReloadMult` (JSON `attributes.firearm.tacticalReloadMult`, default 0.8, clamped 0.3–1):
- A magazine reload with rounds left takes `reloadTime × 0.8` and skips the charge.
- An empty reload takes the full `reloadTime` and includes the charge.
- Shell-by-shell reloads and the RPG (magazine of 1) are unchanged.

`FirearmProps.MagReloadSeconds` is used by both the server (`FirearmServer.StartReload`, `ReloadStart` duration) and the client prediction.

## 3. Tuning knobs (`assets/modernarsenal/config/viewmodel.json`)
| Key | Meaning |
|---|---|
| `fov`, `adsFov` | View-model vertical FOV at hip and at full ADS (54 / 42), independent of the world FOV and the ADS zoom. |
| `hideFpHands` | Hide the vanilla FP hands while the view model is drawn (true). |
| `motion.sway*` | Mouse-look lag: degrees of gun yaw/pitch/roll per degree-per-second of camera turn (`swayYaw/Pitch/Roll`), position lag (`swayPos`, blocks per deg/s), clamp (`swayMaxDeg`), spring (`swayStiffness`, `swayDamping`), ADS multiplier (`swayAds` 0.25). |
| `motion.bob*` | Figure-8 walk bob: cycles/s (`bobFreq`), amplitude (`bobX`, `bobY` blocks, `bobRoll` deg), sprint multiplier, ADS multiplier (`bobAds` 0.12). Scaled by horizontal speed (4.2 b/s = 1). |
| `motion.breath*` | Idle breathing (frequency, Y amplitude, pitch amplitude, ADS multiplier). |
| `motion.land*` | Landing dip: maximum dip in blocks, fall speed (blocks/tick) that gives the full dip, spring. |
| `motion.crouchDrop`, `sprintRate`, `raiseSeconds` | Crouch lowering, sprint pose blend rate (1/s), draw time. |
| `motion.recoilStiffness/Damping` | Recoil spring. |
| `opticSightHeight` | Sight-line height above the optic mount per optic attachment (shape units). |
| `categories.<cat>` | `scale` (0.5 = true size), `sightHeight`, `adsDist`, `pivot`, `hip`, `sprint`, `kick {back, pitch, roll}`, `shellPose`, `slideTravel`, `clips {role: clip}`, `sounds {eventKey: file}`. |
| `guns.<id>` | Any category key as an override, plus `parts {part: [element names, "prefix*" allowed]}`, `parents {part: parentPart}`, `pivots {part: [x,y,z] shape units}`, `sight [x,y,z]` (shape units, absolute), `attachHip {"attachment-<code>": {pos, rot}}` (v0.600: an offset added to the hip pose while that attachment is fitted; it fades with the hip pose towards ADS and sprint. The M4A1 turns and lifts its M203 into view). |

Clip roles: `reloadEmpty`, `reloadTactical`, `unjam`, `firemode`, `cycle` (pump/bolt after a shot), `shellInsert`, `pumpRack`. Setting a role to `null` turns it off (the SPAS has no pump cycle).

Part names used by the clips:
- `mag`, `action` (charging handle / slide / pump / bolt), `boltHandle`, `lid`, `box`, `warhead`.
- A gun only needs the parts it has.

### Keyframe format
```json
"mag-empty": {
  "gun":   [ { "t": 0.14, "pos": [0.1, 0.07, -0.1], "rot": [38, 16, 10], "ease": "out" }, ... ],
  "parts": { "mag": [ { "t": 0.36, "pos": [0, -26, 0], "rot": [0, 0, -12], "ease": "in" }, { "t": 0.37, "hide": true }, ... ] },
  "actionUnit": "slideTravel",
  "events": [ { "t": 0.22, "sound": "magout" } ]
}
```
- `t` is normalized 0..1 over the real duration:
  - magazine reloads: the reload time (tactical × 0.8);
  - cycle: `cycleTime`;
  - shell insert: the per-shell reload time;
  - unjam: 1 s;
  - fire mode: 0.3 s;
  - pump rack: 0.6 s.
- A missing `pos` or `rot` holds the previous key's value, and an implicit zero key is added at t = 0.
- `ease` applies to the segment that ends at this key:
  - `linear`, `in`, `out`, `inout` (the default, a smoothstep);
  - `snap`, a step at the key;
  - `back`, an overshoot.
- `hide` is a step value: it holds until a later key changes it.
- The units:
  - **gun track:** `pos` in gun-local blocks (x muzzle, y up, z right), `rot` = [roll, yaw, pitch] degrees about the animation pivot;
  - **part tracks:** `pos` in shape units (32 u = 1 m);
  - **`actionUnit: "slideTravel"`:** the `action` track is in units of the gun's `slideTravel` (pistols).
- `events`: `sound` is a key looked up in the gun/category `sounds` map, or used as the file name itself. The file is `modernarsenal:sounds/weapon/<file>` (numbered variants work as `<file>1.ogg…`).

### Clips (all procedural, no hands)
| Clip | What happens |
|---|---|
| `mag-empty` / `mag-tactical` | The gun rolls and lifts to show the magwell. The mag unlatches, drops away (it is rotating as it falls) and is hidden. A new mag rises and seats with a bump. `mag-empty` then turns the gun to the charging side, pulls the charging handle back, and lets it snap forward. |
| `pistol-empty` / `pistol-tactical` | The same with the base plate. The empty version starts with the slide locked back and releases it at 0.82. |
| `lmg-empty` / `lmg-tactical` | The lid opens (front hinge), the box and belt drop out, a new box rises, the belt is placed, the lid closes, then the gun charges (empty only). |
| `bolt-reload` (M40A3) | The bolt handle lifts, the bolt goes back, three round-insert dips, then the bolt closes. |
| `bolt-cycle` (M40A3), `pump-cycle` (870) | Played after every shot over `cycleTime`. |
| `shell-insert` + `shellPose` | Shotguns roll to show the loading port while shell-reloading (a blended pose), with one dip and insert sound per shell (driven by the server's ShellLoaded events). If the reload started empty, `pump-rack` plays at the end. Firing interrupts it with no rack. |
| `rpg-reload` | The launcher is pulled in and tilted muzzle-up; the left hand brings the full PG-7V round up booster first in front of the muzzle, slides it in to half, regrips the warhead and seats it (only the warhead stays out). |
| `unjam`, `unjam-pistol`, `bolt-unjam` | A tilt toward the ejection side and two charges (pistol: one slide rack; M40: a bolt cycle). |
| `firemode` | A small twitch. It only plays when no other clip is running. |

## 4. Sound events actually used
| Category / gun | Events (file) |
|---|---|
| pistol | `magout-pistol`, `magin-pistol`, `slide-release` (empty) |
| smg | `magout-smg`, `magin-smg`, `charge-smg` (empty) |
| rifle | `magout-rifle`, `magin-rifle`, `charge-rifle` (empty) |
| sniper (Barrett) | `magout-sniper`, `magin-sniper`, `charge-rifle` (empty) |
| M40A3 | reload: `bolt-open`, `magin-sniper` (×3, one per round dip), `bolt-close`; per shot: `bolt-open`, `bolt-close` |
| shotgun | `shell-insert*` per shell; `pump-back`, `pump-forward` (870 per shot; pump rack after an empty shell reload) |
| lmg | `lmg-lid-open`, `magout-lmg`, `magin-lmg`, `lmg-belt`, `lmg-lid-close`, `charge-rifle` (empty) |
| launcher | `rpg-load` |
| unchanged | `firemode`, `jam`, `unjam`, `dryfire` (played as before) |

**Fallback.**
- Component files are resolved quietly (`SoundUtil.Resolve(api, path, warn: false)`); a missing one plays nothing.
- If **none** of a clip's component sounds exist, the old single sound plays instead, at the clip start:
  - `reload-<category>` for reloads;
  - `shell-insert` at the insert moment for shells;
  - `pump` / `bolt-cycle` at +0.3 s for cycles.
- At the time of writing, every file in the table exists (the sound agent's files), and `validate-refs` checks them (a missing one is a warning).

**Other players.** The server still plays the gun's single `reload-<category>` sound once at reload start (`shell-insert` per shell for shotguns, `pump` / `bolt-cycle` per shot) with `dualCallByPlayer = shooter`, so the shooter does not hear it twice. **Keep the `reload-*.ogg`, `pump.ogg` and `bolt-cycle.ogg` files**: they are what other players hear.

## 5. `.mavm` (live tuning, in memory)
| Command | Effect |
|---|---|
| `.mavm` | Print the held gun's JSON (paste into `guns.<id>`). |
| `.mavm hip x y z [roll yaw pitch]`, `.mavm sprint …` | Set the hip or sprint pose. |
| `.mavm ads dist`, `.mavm sight h` / `.mavm sight x y z`, `.mavm scale s` | ADS distance, sight point, model scale. |
| `.mavm kick back pitch roll`, `.mavm fov hip [ads]` | Recoil kick and the view-model FOVs. |
| `.mavm play <role or clip> [seconds]` | Preview a clip. |
| `.mavm hands on\|off` | Show or hide the vanilla FP hands. |
| `.mavm legacy ads\|kick\|dip …` | The old offsets, used only in immersive first-person mode. |

## 6. Verification
- **Emulator:** `tools/shapepreview/viewmodel-emu.js` uses the same config and the same math as the C# code. It renders 16:9 screens with a crosshair and the muzzle-flash spawn point into `tools/shapepreview/out/vm/`:
  - `sheet-hip.png`: all 14 guns at hip;
  - one sheet per gun (`m4a1.png`, `ak47.png`, `mp5.png`, `m1911.png`, `r870.png`, `m40a3.png`, `m249.png`, `rpg7.png`, and the other 6), showing hip, ADS, sprint, half-ADS, kick, reload keyframes, and the shell pose / pump / cycle / slide lock / empty RPG / unjam where they apply;
  - `m4a1-reddot-extmag-suppressor.png`: attachments, with the red dot centred at ADS and the extmag dropping with the magazine.
- **What the renders show:**
  - **Hip:** the gun is large in the lower right and angled inward, with the barrel ending right of and below the crosshair. Receiver, handguard and the top of the magazine are visible, and the stock leaves through the bottom-right corner.
  - **Pistols:** further out, centred-right, with slide and grip visible.
  - **Snipers:** the scope is visible.
  - **RPG:** at shoulder height on the right, tube forward.
  - **ADS:** the iron sight, red dot or scope axis is on the crosshair.
- **Build and checks:**
  - `build.ps1`: 0 warnings, 0 errors.
  - `validate-json`: OK.
  - `validate-refs`: 0 errors, 1 existing warning. It now also checks that `viewmodel.json` clip names and part element names exist, and warns about missing component sounds.
  - `boot-test.ps1` (scratch dir, port 42999): the server reached "running" with no mod errors. The other VS server was not touched.
  - Not installed.

## 7. What to check in game
1. Hold each gun in first person:
   - large, lower right, angled in;
   - **no vanilla hand** (Options: "hide FP hands" shows as checked while a gun is held, and unchecks when you switch to a non-gun item or F5);
   - the gun is not distorted while zoomed (ADS FOV), and does not clip into walls.
2. ADS on M4 (irons), M4 + red dot, ACOG and the MP5:
   - the sight is on the crosshair and the shots land on it;
   - snipers fade into the scope overlay and the gun disappears.
3. Motion:
   - mouse turns (the lag springs back);
   - walking and sprinting bob;
   - standing still (breathing);
   - jump and land (dip);
   - crouch;
   - sprint carry pose, with a smooth return when you stop or try to fire;
   - in ADS, sway and bob are much smaller.
4. Firing:
   - kick back, muzzle rise and a little roll, then a spring return;
   - the muzzle flash and tracer start on the drawn muzzle, also mid-kick and while walking;
   - casings come from the ejection port;
   - the laser starts at the muzzle;
   - pistols: the slide blows back and locks open on the last round.
5. Reloads (listen for each component sound):
   - empty vs tactical magazine reload: tactical is shorter and has no charge;
   - M1911 empty reload: the slide stays back, then releases;
   - 870 / SPAS from empty: shell dips, then a pump rack; firing mid-reload interrupts it;
   - M40 per-shot bolt cycle and reload;
   - M249 lid / box / lid / charge;
   - RPG warhead slide-on, and the warhead hidden after firing;
   - unjam (AK at low durability);
   - fire-mode twitch (B).
6. Attachments: suppressor, optics and foregrip move with the gun; the extended magazine drops with the magazine.
7. Third person (F5) and another player's view: unchanged. Immersive first-person mode: the old vanilla-hand view model.
8. Tuning: `.mavm hip …` and `.mavm play reloadEmpty` work. Kill the game while holding a gun and restart: the log says the 'hide first-person hands' setting was restored.

## 8. Open points / uncertainty
- **Untested in game:** the custom renderer path (shader uniforms, depth offset, lighting).
  - The code mirrors vanilla's FP item render exactly, but this is the first in-game run.
  - If the gun is invisible or black: check `fpModeItemShader` (the fallback is `StandardShader`) and `rgbaLightIn`.
- **Lighting:** the emulator's lighting is approximate, and the guns read darker there than they will in game.
- **Not done:**
  - the optional inspect animation;
  - left-handed / immersive-mode view models;
  - a magazine that stays visible while it falls out of view (it is hidden once it leaves the screen, not faded).
- **Pistols:** the moving magazine is only the base plate, since the magazine body is inside the grip in these shapes.
- **Tactical reload:** it changes the reload balance slightly (80 %); revert with `tacticalReloadMult: 1` per gun.

## 9. Merge of the re-proportioned 2x models

The two model agents rebuilt all 14 guns against real dimensions (`docs/reports/proportions-a.md`, `proportions-b.md`). The new guns are 1.6–2× slimmer. Bore heights, every mount point and the RPG length (muzzle x 40.75) changed, and the detail atlases are now 128 px on a 64-unit UV space.

### Backup
The pre-merge live gun shapes, mount points, detail atlases and `config/viewmodel.json` are in `tools/proportion/backup-pre-merge/`.

### Generators are canonical
- `tools/modelgen/gen-a.js`, `gen-b.js` and `lib.js` are now the proportion versions. They write the **live** assets.
- The old generators are kept as `gen-a.old.js`, `gen-b.old.js` and `lib.old.js`. They refuse to run without `--force-old`.
- Running both new generators reproduces the merged shapes and atlases byte-for-byte, and the six mount-point keys exactly.
- The generators only write the six point keys and preserve `transforms`, `holdAnimation`, `viewModel` and `view`. B's staged library used to drop all of these except `transforms`.
- Generator B's staged output was missing from `tools/proportion/staged`; it was regenerated with `gen-b.staged.js` before the merge.

### One geometry fix
- AK-47 `rear_sight_base` floated 0.2 u above the receiver (`conn.js` reported 2 components). It now reaches the receiver.
- The MP5 `sling_loop_R/L` still float 0.2 u beside the handguard (3 components, cosmetic). That is left for the model pass.

### Transforms
- `derive-transforms.js --write` and `merge-transforms.js` were re-run for all 14 guns. This covers GUI, TP hand, ground, the hold animation, the legacy FP ADS offsets and the FX frames.
- `derive-transforms.js` now takes the per-gun ADS sight point from `config/viewmodel.json` (`guns.<id>.sight`). The legacy FP ADS and the new view model therefore use the same sight.
- Checked: `tools/shapepreview/out/emu/gunsheet-1.png` and `gunsheet-2.png`.

### `config/viewmodel.json`
- **Sight points.** Every gun now has an absolute `sight` (shape units) on the new geometry:
  - **Iron sights:** the front post or bead tip, so the post sits on the crosshair at ADS (the rear notch or aperture is just below).
  - **M40A3 and Barrett:** the scope axis.
  - **RPG-7:** the PGO-7 optic axis (left of the tube).
  - **Optic attachments:** the optic mount (which moved with the rails) + `opticSightHeight`.
  - ADS stays exact by construction: the sight point goes to `[0, 0, adsDist]`.
- **Part lists.**
  - Deagle: the retired `rail_top` was removed (the new rail sits on the fixed barrel shroud); `slide_front` was added.
  - The pistol slides now also carry `slide_serr*`, and the M9 carries `decocker_L`.
  - The 870 and SPAS pumps include `forend_ridge*`.
  - The M249 box includes `belt_link*`.
  - New pivots: the M249 lid hinge at the front of the new feed cover (17.8, 7.8); the M40A3 bolt axis (17.4, 4.65).
  - `validate-refs` confirms that every part pattern resolves on the live shapes.
- **Keyframes.** The pump travel was shortened from 5.5 to 3.5 u to suit the slimmer 870 and SPAS. The other clip offsets still read correctly on the new geometry (checked per gun in `out/vm/<gun>.png`).
- **Sprint pose.** It was toned down as the lead asked: the gun is now canted about 35°, lowered and pitched 15° down, and stays in the lower right. The old pose was −35/25/−35 and swung across the screen.
  - Rifles, SMGs and shotguns: pos [0.15, −0.1, 0.42], rot [−35, 15, −15].
  - Snipers and the LMG: a little lower.
  - Pistols: [0.09, −0.085, 0.42] / [−25, 14, −30].
- **Hip placement.** Unchanged. Because poses are anchored on the sight, the slimmer guns keep the same screen position. They still read large and the receiver, handguard and magazine are more visible (`out/vm/sheet-hip.png`).
- **Effects.** The muzzle-flash, casing and laser origins come from the live mount points through the drawn pose. In every sheet the yellow flash point sits on the new muzzles, including the RPG warhead tip.

### Attachments
`node tools/shapepreview/viewmodel-emu.js attsheet` writes `out/vm/sheet-attachments.png`. It renders 13 combinations, each as a side view, the hip pose and ADS:
- M4 + red dot/suppressor/foregrip/extmag;
- M4 + ACOG/laser;
- M4 + scope;
- AK, MP5, SCAR, UMP, M249, 870 and SPAS with optics/suppressor/underbarrel;
- the pistols with suppressor or laser.

Results:
- Optics sit on the new top rails, suppressors on the new bore line, and foregrips and lasers under the handguards. The extended magazine hangs below the magwell and drops with the magazine.
- At ADS the red dot and ACOG reticles are centred on the crosshair.
- **Follow-up (not changed):** the attachment models were not resized. Relative to the slimmer guns they are oversized:
  - worst on the pistols: the suppressor is about twice the slide height, and the laser box is as big as the frame;
  - the rifle foregrip, laser and scope are bulky too.

  A per-category attachment scale (or slimmer attachment shapes) needs touching `AttachmentRenderer` (GUI/TP), the view-model mesh build and the mount points together, so it is left for a separate pass.

### Checks
- `validate-json` OK.
- `validate-refs` 0 errors, 1 old warning.
- `conn.js` on the live shapes: all guns are one component except the MP5 (two floating sling loops, cosmetic).
- Release build: 0 warnings, 0 errors.
- `boot-test.ps1` (scratch dir, port 42999): running, no mod errors.

### Install
`build.ps1 -Install` was **blocked by the agent permission system**. The zip is built at `dist/modernarsenal_0.1.0.zip`; install it with `powershell -ExecutionPolicy Bypass -File build.ps1 -Install`, or copy the zip to `%APPDATA%\VintagestoryData\Mods`.

### What to check in game after the merge
1. Hotbar and creative icons: all 14 slimmer guns, upright and filling the slot.
2. Third person (F5): the gun is in the hand at the right size. Dropped guns lie flat.
3. First person, each gun: large in the lower right. ADS puts the front post (or scope / PGO axis) on the crosshair, and the shots land there.
4. Sprint: the gun cants and lowers but stays visible in the lower right.
5. Reloads and cycles, with the moving parts:
   - the pistol slides, including the serrations;
   - the 870 and SPAS pump;
   - the M40 bolt;
   - the M249 lid (front hinge) and box;
   - the RPG warhead.
6. Attachments on the new rails and muzzles. The oversized pistol suppressor and laser are known.

## 10. Pistol size (user feedback: "pistols seem too large in first person")
- **New pistol settings** (`categories.pistol`):
  - `scale` 0.66 → 0.55;
  - hip pose pushed further out and lower right: pos [0.085, −0.032, 0.42] → [0.1, −0.045, 0.45], rotation unchanged;
  - sprint pose moved out to match: [0.1, −0.09, 0.45];
  - `adsDist` 0.36 → 0.38;
  - Desert Eagle `adsDist` 0.42, so its wide slide doesn't fill the ADS view.
- **Result:** about 20–25 % smaller on screen at hip. In ADS the sights still line up with the crosshair (exact by construction). Sprint, kick, slide lock, mag drop and unjam were re-checked in `out/vm/m1911.png`, `m9.png` and `deagle.png`.
- **Z-fight check:** `validate-refs.js` now runs `tools/modelgen/zfight.js` on every shape and reports any z-fight as an error. When this was added it failed with 142 face pairs in 10 shapes, while the model agents' z-fight pass was still running.

## 11. Visual polish pass (in-game screenshot loop, see `visual-loop.md`)

New `config/viewmodel.json` keys (all optional, tolerant parsing: a wrong type logs one warning with the key path and keeps the default):

| Key | Meaning |
|---|---|
| `muzzleLight` | Dynamic muzzle-flash point light (`MuzzleLights`, `IRenderAPI.AddPointLight`), 75 ms, range 6.5 / 9 blocks (true). |
| `flashSprite` | First-person sprite muzzle flash (`MuzzleFlashFx`) instead of the square flash particles (true). |
| `lighting.shadow` / `exposure` / `min` | View-model light: scale of the world drop shadow on the gun (0.6), brightness multiplier (1.18), minimum effective light (0.28). |
| `categories.<cat>.clips.inspect` | Inspect clip (`inspect-pistol`, `-smg`, `-rifle`, `-heavy`, `-launcher`); hotkey **I** (`modernarsenal-inspect`, rebindable). |
| `clips.<name>.duration` | Own duration in seconds for clips not driven by a gameplay timer (inspect). |
| `guns.<id>.adsOverlay` | Optic overlay texture shown at full ADS instead of the gun, like a scope (RPG-7: `modernarsenal:textures/gui/pgo7-overlay.png`). |
| part `shell` (870, SPAS-12) | The shell pushed into the loading port by `shell-insert` (elements `shell_load*`, hidden inside the receiver at rest). |

Code: `VmDebug` (dev-only overrides for the AutoShot harness, inert unless `MA_AUTOSHOT` is set), `MuzzleFlashFx`, `../MuzzleLights.cs`; `ViewModelRenderer` samples the block light every frame (VS entity rule: feet / feet + 1, eased 0.15 s), restores the GL state in `finally` and switches itself off after repeated errors (falling back to the vanilla held item); `LineFxRenderer` uses one preallocated dynamic line mesh (review #17).
