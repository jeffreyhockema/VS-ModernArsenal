# Transforms / rendering fix report

Problems from the first in-game test: every gun icon was upside down, long guns were invisible in first person, and the pistol showed up huge, pointing backward and almost black. This report covers the root causes, the emulator used to derive the new values from the real VS math, what changed, and what is still uncertain.

## 1. Root causes

### 1.1 Upside-down icons (all items)
`InventoryItemRenderer.RenderItemstackToGui` (`docs/reference/render-math/GuiItemRender.cs`) draws in `OrthoMode(w, h)` = `GlOrtho(0, w, h, 0)`, so **+Y points down the screen**. Only blocks get an extra `RotateX(180)`. Items get none, so a shape authored with +Y up shows upside down unless its `guiTransform` turns it about 180° on X. Vanilla tool icons use x ≈ 145..180 (or x ≈ -90 for tools modelled lying flat).

Our guns used x = -12, which left them upside down. Also:
- The model point `origin` is placed at the slot centre, and one block of mesh is 25.6 px in a 48 px slot.
- Our origins and scales were off: attachment icons were empty because their shapes are centred on the mount origin (0,0,0) while `origin` was 0.5.

### 1.2 Long guns invisible in first person
The held-item chain (`EntityShapeRenderer.RenderItem`, `EntityPlayerShapeRenderer.loadModelMatrixForPlayer`) is:

`PlayerModelMat * AnimModelMatrix(ItemAnchor) * T(origin) S(scale) T(ap/16 + translation) RotateXYZ(ap.rot + rotation) T(-origin)`

- `ap` is the seraph's RightHand point: (0,0,0), rotation (0,-180,0).
- The animation pose comes from the running held animation. In first person that is the `-fp` variant.

The guessed `tpHandTransform`s assumed a different frame. Evaluated with the real chain (eye-space, blocks):

| gun | right | up | forward | muzzle |
|---|---|---|---|---|
| M4A1 (old) | -0.28..0.07 | **-0.87..-0.66** | **-0.21..0.55** | points **backward** |
| R870 (old) | -0.73..0.32 | **-1.18..-0.88** | -0.34..0.14 | backward, behind the camera |

At 0.55 forward, the bottom of the 75° hand FOV is at -0.42, so these guns were entirely below the view frustum, partly behind the camera. Nothing was nulled: `ModelRef = null` only happens at more than 90 % scoped ADS, the transform clone is correct, and there was no NaN or huge default offset.

### 1.3 Pistol huge, backward, black
The old M9 transform put the pistol 0.12–0.35 blocks in front of the eye, at eye height, with the muzzle toward the camera: a huge, backward, close-up gun, matching the screenshot. "Solid black" had two causes:
- **Geometry:** we saw the rear and underside of the slide and grip from a few centimetres away.
- **Texture:** 90 of the M9's 150 faces use `black-paint`, whose average RGB was 26. Under VS item lighting that reads as black.

These were checked and are not the cause:
- No negative scale or mirrored winding.
- `textureWidth 64` with 32 px palette textures only halves the UV resolution. `ShapeTesselator` scales UVs by the declared size and clamps them to the atlas rect.
- The `detail` atlases resolve normally.

### 1.4 Code: vanilla drops the hand pose while firing or aiming
`EntityPlayer.HandleHandAnimations` (`docs/reference/render-math/HeldAnimations.cs`) calls `StartHeldHitAnim` while LMB is down and `StartHeldUseAnim` while RMB is down. Both call `StopHeldReadyAnim()` and stop the right held-idle animation, even though our guns return null hit and use animations.

The guns' `heldRightReadyAnimation`/`heldTpIdleAnimation` would therefore be stopped every time the player fires or aims. The arm would fall back to the `idle-fp` pose (which pushes the right arm 7/16 block sideways), and the gun posed on that hand would drop out of view.

The old view-model code also applied kick and roll in the hand-attachment frame (`Translation.X`, `Rotation.X`), not along the barrel. The muzzle-flash and casing positions used one fixed guessed frame (`GripX = 10`, 0.35 forward) for every gun.

## 2. Emulator (validated on vanilla first)

`tools/shapepreview/vsemu.js` reimplements, from the decompiled 1.22.7 sources (`docs/reference/render-math/*.cs`):
- **Shapes and math:** shape tessellation (`ShapeTesselator`, rotation order X·Y·Z, children relative to the parent `from`), and `Mat4f`/`Matrixf` semantics.
- **GUI slot:** the exact `RenderItemstackToGui` matrix in the Y-down ortho.
- **First person:** the seraph animator (`ClientAnimator.calculateMatrices`: keyframe interpolation, Add / Average / AddAverage blending with element weights, `ShapeElement.GetLocalTransformMatrix` v0).
  - The FP animation set (`x-fp` replaces `x`; the default `heldRightReadyAnimation` is `helditemready`).
  - `loadModelMatrixForPlayer` (body yaw + 90°, pitch about the eye with `heldItemPitchFollow`).
  - `Camera.lookatFp` (eye at `LocalEyePos`), the 75° `fpHandsFoV` projection and near-plane clipping.
- **Third person:** TP model matrix plus the TP animation set.
- **Ground:** `EntityItemRenderer.LoadModelMatrix` (T, S×0.2, RotY, RotZ, RotX, T(-origin)).

`tools/shapepreview/emu-render.js` renders GUI, FP, TP and ground (and ADS for guns). It is validated on vanilla items from the real asset files. Their icons and first-person poses come out as they look in game:
- `vanilla-spear-generic-copper.png`: diagonal icon tip-up; FP spear from the lower right pointing forward; TP horizontal at the hip.
- `vanilla-knife-generic-flint.png`: upright in the lower right.
- `vanilla-bow-simple.png`: vertical on the right.
- `vanilla-pickaxe-copper.png`: head up, pointing inward.
- `vanilla-flint.png`, `vanilla-gear-rusty.png`: small items mostly cut off in the corner, as in game.

The emulator also reproduces all three reported bugs from the old JSON (`tools/shapepreview/out/emu/before/`):
- `before/sheet-gui-mod.png`: upside-down icons.
- `before/mod-gun-m4a1.png`, `before/mod-gun-r870.png`: empty first-person view.
- `before/mod-gun-m9.png`: a huge, dark M9 pointing backward.

## 3. What changed

### Derivation instead of guessing
`tools/shapepreview/solve-transforms.js` inverts the chain. Given a desired world pose, it computes `translation`, `rotation`, `origin` and `scale` exactly:
- the grip point pinned to the hand anchor;
- the muzzle direction;
- the size.

`tools/shapepreview/derive-transforms.js` holds the pose tables and writes the source files:
- **Guns** (`CAT` per category):
  - Hold animation: `holdinglanternrighthand` for all guns. The FP right hand sits in the lower right holding the grip; in TP the arm is extended forward.
    - It was picked from rendered candidates (`out/emu/cand-m4a1.png`, `cand-m9.png`, `cand2-m4a1.png`) and a scan of every vanilla player animation. It is the only one that both persists (shape `onAnimationEnd: Repeat`, one static keyframe) and puts the FP hand in view.
    - `axeready` looked better for rifles in TP (two-handed), but its `onAnimationEnd` is `EaseOut`: it fades out after one 2 s cycle, so as a re-asserted hold the gun would pulse.
  - Scale 0.5 = true size (pistols 0.66). Muzzle 4–5° toward the centre and 2° up.
  - GUI: upright side view, muzzle right, slight 3/4 tilt (`rotation 172, -18, 0`), filling the slot.
  - Ground: lying on its side, resting on the ground.
  - ADS: the rear sight (optic mount + sight height) on the view axis at 0.2–0.36 blocks, bore parallel. Stored as `viewModel.ads*` deltas.
  - FX frames: 3×4 matrices from shape units to eye space for FP hip, FP ADS and TP, stored as `view`.
- **Misc items** (`MISC`):
  - GUI: 3/4 "block-like" or side icons.
  - Hand: default `helditemready` pose, item in the palm, 1.8× life size, which matches how vanilla small items show.
  - Ground: boxes stand upright, long parts lie flat.

### Source files and merge
- `config/mountpoints/<gun>.json`: `transforms` (the obsolete `fpHandTransform` is gone), plus `holdAnimation`, `viewModel` and `view`.
- `docs/transforms-misc.json`: regenerated.
- `tools/merge/merge-transforms.js` now also copies `holdAnimation`, `viewModel` and `heldItemPitchFollow: 1` into the guns, and removes the vanilla held-animation keys from guns and misc items.
- **Clobber protection:**
  - `tools/datagen/gen.js` no longer emits transforms or held animations. It merges `docs/lang-keys-*.json`, runs the merge at the end, and its three stale outputs are fixed: RPG `launchSpeed` 32, no mod-domain `creativetabs.json`, and the `game:tabname-modernarsenal` key. A full regeneration reproduces every asset JSON (checked by checksum; only the lang key order differs).
  - `tools/transforms-misc.js` refuses to run.
  - The README warns that modelgen rewrites the mount-point files.

### Code (`ModernArsenal/src`)
- `MAItemFirearm`: `GetHeldReadyAnimation` and `GetHeldTpIdleAnimation` return null.
- `FirearmServer.SetHoldAnimation` (server tick, synced to every client) and `FirearmClient.UpdateHoldAnimation` (local, instant) keep `FirearmProps.HoldAnimation` running while a gun is held, re-assert it every tick, and stop it on unequip, death or leave. Firing and ADS therefore no longer drop the pose.
- `FirearmProps`: `HoldAnimation` (JSON `holdAnimation`, category default). ADS defaults are now the derived M4A1 / M9 values.
- `ViewModelAnimator.Apply`:
  - ADS deltas are still added in transform space.
  - Kick (back along the barrel plus muzzle climb about the grip) and reload dip (down plus roll about the barrel) are computed in the gun's own frame with 3×3 rotation math. The model-space shift is `t += R·d`, and the rotation `R' = R·Rx(roll)·Rz(climb)` is converted back to XYZ Euler.
  - The RightHand attachment rotation is read from the animator.
  - Verified with a JS port: `out/emu/viewmodel-kick-dip-m4a1.png`.
- `MountPoints.ToWorld(GunMounts, ...)`: uses the per-gun derived frames, interpolates hip to ADS, and rescales lateral offsets by `tan(worldFov/2)/tan(handFov/2)`. This is the same correction VS applies to held-item particles, so flashes and tracers start at the drawn muzzle. Third person ignores pitch, since TP arms do not follow it. If a frame is missing, it falls back to the old approximation.
- Textures (`tools/texgen/gen.js`, deterministic; only these three files changed): `black-paint` #191919 → #2c2c2e, `polymer-black` #232326 → #323236, `rubber-grip` base 0x1e → 0x2c.

### `/arsenal kit`
`src/Debug/ArsenalCommands.cs`, registered in `ModernArsenalSystem.StartServerSide`:
- `/arsenal kit [all|guns|ammo|attachments]`. It needs `Privilege.gamemode`, the same as vanilla `/giveitem` (`CmdGive`).
- **all** gives every gun loaded to its base magazine, 2 full stacks of each caliber, every attachment, 8 frag and 8 flash grenades, 2 gunsmith kits and a gunsmith bench.
- What doesn't fit is dropped at the player's feet. `TryGiveItemstack` leaves the remainder in the stack.
- Lang keys are in `lang/en.json` and `docs/lang-keys-debug.json`.

## 4. Verification
- `build.ps1`: 0 warnings, 0 errors.
- `validate-json.js`: OK. `validate-refs.js`: 0 errors, 1 existing harmless warning (unused `particle` texture on the bench).
- `boot-test.ps1` (scratch data dir, port 42999; the user's other server was not touched): reached "Dedicated Server now running" with no modernarsenal error or warning. The `/arsenal` registration did not log an error. The command itself was not executed, because the headless server ignores redirected stdin.
- `build.ps1 -Install`: copied `modernarsenal_0.1.0.zip` to `%APPDATA%\VintagestoryData\Mods` (no file lock). The installed zip contains the new transforms and the command.
- Emulator output, final (`tools/shapepreview/out/emu/`): `sheet-gui-mod.png`, `gunsheet-1.png`, `gunsheet-2.png` (GUI, FP hip, FP ADS, TP and ground for all 14 guns), `mod-*.png` per item, `miscsheet-derived.png`. Vanilla references: `vanilla-*.png`, `sheet-gui-vanilla.png`. Old state: `before/`.

## 5. Remaining uncertainty
- **Emulator simplifications:**
  - Animations are sampled at frame 0 with full ease-in. There is no walk or sprint bob.
  - Lighting is approximate (shapes and positions are exact; brightness is not).
  - Immersive first-person mode (`-ifp`, full body) is not emulated.
  - The window aspect is assumed 16:9.
  - Vanilla items match my knowledge of the game, but no in-game screenshot was available for a side-by-side comparison.
- **Hold animation:** `holdinglanternrighthand` is a vanilla lantern pose used for a new purpose.
  - In TP every gun is held one-handed with the arm extended, like aiming. The left hand never sits on the handguard; that would need a custom seraph animation (a shape and `player.json` patch, untested).
  - Other players get the pose from the server-started animation (50 ms tick).
- **ADS:** the Euler interpolation between hip and ADS is linear, so the endpoints are exact and the path in between is approximate. Enabling the optional `aimAnimation` (bowaim) changes the hand pose and invalidates the derived ADS offsets.
- **Not covered:**
  - The gunsmith bench (block) transforms were not re-derived; blocks get the extra GUI flip and weren't reported broken.
  - Rocket and grenade entity shapes were not part of this task.
- **Dark guns:** they are still dark grey by design. The per-gun `detail` atlases (modelgen) were not lightened.

## 6. What to check in game
1. Creative inventory and hotbar: every icon is upright with the muzzle to the right, sights up, magazines down, and fills the slot. Attachments, ammo boxes, grenades, parts and the kit show as small 3/4 views.
2. First person, hip:
   - Rifles, SMGs, shotguns, snipers, LMG and RPG sit in the lower right, pointing forward into the screen, with the right hand on the grip.
   - Wait 5 s: the pose must not fade or pulse.
   - Pistols are smaller, in a visible hand in the lower right.
   - Look up and down: the gun stays aligned with the crosshair (`heldItemPitchFollow` 1).
3. Hold LMB on full auto, and hold RMB: the gun must not drop or jump. This tests the code-driven hold animation.
4. ADS: the sight lines up with the crosshair, the M4 front post sits on the crosshair, and snipers fade into the scope overlay.
5. Firing: the muzzle flash and tracer start at the drawn muzzle, casings come from the ejection side, and the kick moves the gun back with the muzzle up. Reload dips and rolls the gun.
6. Third person (F5) and another player's view: the gun is in the right hand, arm extended, pointing forward. Dropped guns lie flat on the ground.
7. `/arsenal kit`, then `/arsenal kit ammo` with a full inventory: the overflow lands at your feet.
8. If a pose needs nudging, use `.tfedit`, or better edit `CAT`/`MISC` in `derive-transforms.js`, then run `--write` and the merge.
