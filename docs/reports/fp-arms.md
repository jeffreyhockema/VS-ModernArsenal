# First-person gloved arms (CoD-style)

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

The custom view model now draws a pair of tactical gloved arms that hold every gun. The arms also do the reloads, the bolt and pump work, inspect, unjam and the fire-mode switch, and they throw grenades. They are posed by a two-bone IK rig on data-driven hand anchors that a script derives from the gun shapes. The sleeves take the colour of the worn clothing, and the wrist gap shows the character's skin colour.

Status: built (0 warnings, 0 errors), `validate-json` OK, `validate-refs` 0 errors (64 warnings, none from this work), z-fight 0, headless boot test `errors=0`. Checked in the emulator and in **3 in-game AutoShot rounds** (301 + 230 + 290 captures). Not installed.

## 1. What the player sees

| Decision | Result |
|---|---|
| Style | Two-tone tactical gloves: charcoal back, quilted back pad, molded ribbed knuckle bar and finger pads, coyote-tan synthetic-leather palm and fingertips, neoprene cuff with a velcro strap. The sleeves are ripstop with folds, seams and a ribbed cuff, and the upper arm has a velcro patch. A sliver of skin shows at the wrist gap. |
| Matched to the outfit | The worn **UpperBodyOver**, then **UpperBody**, decides the look. A long-sleeved garment gives sleeves tinted with the average colour of the garment texture. A short-sleeved or sleeveless garment gives bare forearms with a short sleeve. A garment without sleeves (an apron) falls through to the layer underneath. Nothing worn gives a neutral olive field-jacket sleeve. The skin colour is read from the vanilla character customisation (`skinConfig.appliedParts.baseskin`, then the average of that skin texture). The outfit is polled once a second, and a change rebuilds the meshes once. |
| Grip | Right hand on the pistol grip with the index finger on the trigger, aligned to the trigger height. The left hand holds the handguard or forend. With a foregrip mounted it holds the foregrip. On pistols it is a support hand that wraps over the right fingers. On the RPG it holds the second grip. |
| Reloads | **Magazine guns:** the left hand grabs the magazine, pulls it out tilting outward, and carries it down out of view. It comes back with the new magazine, inserts it, and slaps it home. On an empty reload it then charges the gun:<br>• **M4:** palm slap on the bolt catch (the M4's charging handle sits right at the camera).<br>• **AK, Barrett:** the right hand racks the right-side handle.<br>• **MP5, UMP, SCAR:** the left hand hooks the left-side handle. |
| Other reloads and actions | • **Pistols:** the old magazine drops, the left hand brings the new one up from below and seats it, then racks the slide overhand on an empty reload.<br>• **Shotguns:** the left hand brings each shell up from below and thumbs it into the loading port. The pump moves with the left hand, because the hand anchor rides the pump part.<br>• **M249:** the left hand opens the feed cover, swaps the box and closes the cover, and the right hand charges.<br>• **RPG:** the left hand brings the warhead up and seats it.<br>• **M40A3:** the right hand works the bolt (lift, back, forward, down) on every cycle and on the reload. On the reload the left hand feeds rounds at the port. |
| Inspect / unjam / fire mode | Hands stay on the gun through inspect; the rifle and SMG inspects tap the magazine with the left hand. Unjam racks the handle with the hand on the matching side. Fire mode moves the right thumb onto the selector. |
| Sprint / ADS / draw / sway / bob / recoil | The arms are one rig with the gun. The hands sit on anchors attached to the gun, and the shoulders ride on the same sway, bob and breathing motion. Recoil moves the gun and hands against fixed shoulders, so the arms flex. When sprinting the index finger leaves the trigger. |
| Grenades (new view model) | The grenade is held in the right hand with the left index finger in the pin ring. Holding RMB (cook) pulls the pin: the ring leaves with the left hand. The left arm then reaches forward as a guide while the right arm winds back, and holds there. Releasing throws: the grenade leaves the hand at the release key, the arm follows through, and a fresh grenade is raised. Frag and flash grenades each get their own anchors. |
| Vanilla hands | `FpHandsHider` stays and now also hides the vanilla hands while a grenade is in the view model. The player's **KeepFpHands = true** switches our arms off (and the grenade view model with them) and keeps the vanilla hands. |

## 2. Architecture

### New files
| File | Role |
|---|---|
| `tools/modelgen/gen-arms.js` | Generates `shapes/entity/fparms.json`: the RIGHT arm, 47 cuboids in 17 bones. The finger groups are thumb (2 segments), index (3) and middle/ring/pinky (3 each, sharing the group pose). The generator also writes `config/fparms.json`, the rig: per bone the layout pivot, the joint in the parent frame and the segment length; per element its tint channel (sleeve, cuff, skin, none) and its outfit variant (sleeve, bare, all). The bones are laid out apart in the shape ("exploded"), so z-fight only checks real faces; it reports 0. A per-bone connectivity check (conn.js rule) runs too. The left arm is the same mesh mirrored at runtime. Units are 32 u = 1 m, drawn with the gun's view-model scale (true size). |
| `tools/texgen/arms.js` | Procedural 128 px textures: `glove`, `glove-palm`, `knuckle`, `glove-pad`, `glove-cuff`, `sleeve`, `sleeve-cuff`, `skin`, `patch`. The tinted materials are light neutral greys, multiplied by the vertex colour. Writes `tools/texgen/arms-sheet.png`. |
| `tools/shapepreview/derive-anchors.js` | Derives every hand anchor from **named elements** (and the underbarrel mount point plus the foregrip shape) and writes `guns.<id>.anchors` into `config/viewmodel.json`. Re-run with `--write` after any model change: positions come from the current geometry, only element names are in the table. Also covers `grenade-frag` / `grenade-flash`. |
| `tools/shapepreview/arms-emu.js` | The rig solver for the emulator, the JS twin of the C# code. |
| `tools/shapepreview/autoshot/arms-shots.js` | The AutoShot shot list for the arms: 14 guns at hip, ADS and sprint, reload strips, shells, bolt, slide, inspect, unjam and fire mode, foregrip, 3 outfits, grenades and lighting. |
| `src/Firearms/Client/ViewModel/ArmsConfig.cs` | `VmHandPose`, `VmAnchor`, `VmHandKey` (clip hand tracks), `VmArmsConfig` and `VmArmsCat` (shoulders, poles, poses, outfit fallback, exposure). |
| `src/Firearms/Client/ViewModel/ArmsRig.cs` | `ArmsRig` (rig data) and `ArmsSolver`. Per frame the solver does: hand targets from anchors or hand tracks, evaluated with this frame's gun and part matrices; a 0.15 s cross-fade on clip changes; two-bone IK from the eye-space shoulder with an elbow pole, with a bounded stretch; forearm and upper-arm roll taken from the hand; then the finger chains. It allocates nothing (`System.Numerics.Vector3`, preallocated matrices). |
| `src/Firearms/Client/ViewModel/ArmsMeshes.cs` | One GPU mesh per bone, with the outfit tint baked into the vertex colours and cached per quantized outfit key. Textures go into the entity atlas through `GetOrInsertTexture`. Also contains `OutfitSampler` (clothing and skin colour, cached per item code). |
| `src/Firearms/Client/ViewModel/GrenadeViewModel.cs` | The grenade view model. It reuses `ViewModelAnimator`, the mesh builder, the renderer and the arms. Cook and throw are read from the vanilla use state (`HandUse == HeldItemInteract` on `MAItemGrenade`), so gameplay is untouched. |

### Changed files
- Mine: `ViewModelAnimator`, `ViewModelRenderer`, `ViewModelConfig`, `VmDebug`, `config/viewmodel.json`, `viewmodel-emu.js`.
- Targeted edits in shared files:
  - `ViewModelMeshes.cs`: the `Foregrip` flag; `ArmsMeshes` are disposed with the gun meshes. W1's `CaptureBody` is untouched.
  - `FirearmClient.cs`: one line, so `fpHands.Update` also hides the vanilla hands for the grenade view model.
  - `AutoShot.cs`: new `/mashot wear <slot> <code|none>` and `/mashot skin <skinN>`.
  - `AutoShotRunner.cs`: sets `VmDebug.ClipRequest` for the grenade clips.
  - `validate-refs.js`: understands the `guns.grenade-*` entries.
  - `docs/DEVELOPMENT.md`: rows for the new scripts.

### Render path
- The arms are drawn in `ViewModelRenderer` right after the gun, in the same pass: same projection and view-model FOV, same shader (`fpModeItemShader` with depth offset), same light and drop shadow.
- They use their own exposure, `arms.exposure` 0.88 × the gun exposure: the gun exposure exists to lift dark gun metal, and at full strength it washed out skin and cloth.
- Culling is off, and the mirrored left arm gets correct normals from the model matrix.
- Cost: 34 small draw calls per frame (17 bones × 2 arms), no per-frame allocations. Meshes are rebuilt only on an outfit change.
- `MotionMat` is the new eye-space motion transform (sway, bob, breath, landing) that the shoulders ride on.
- The public accessors are unchanged: `GunMat`, `PartMats`, `HasPose`, `Fov`.

### Gore hook (W1 flecks on the gloves)
- `fc.VmAnim.Arms.HandMatrix(bool right)` returns the eye-space matrix of the hand bone, or null when the arms aren't drawn.
- The coordinates are the bone-local mesh units: wrist at the origin, +X to the knuckles, +Y = back of the hand.
- The back-of-glove patch is `ArmsSolver.GloveBackX` / `GloveBackY` / `GloveBackZ`. Use it with `GunMat`'s projection and FOV.
- The left matrix is mirrored.
- `ViewModelRenderer.ArmsVisible` says whether the arms were drawn this frame.

## 3. Data formats (`config/viewmodel.json`)
- **`arms`:**
  - `enabled`, `exposure`;
  - `shoulderR` / `shoulderL` (eye space [right, up, forward] in blocks);
  - `poleR` / `poleL` (elbow direction);
  - `stretchMax` (1.3: CoD-style arm stretch for long guns);
  - `categories.<cat>` overrides;
  - `outfit` (fallback sleeve and skin tint);
  - `poses.<name>`: thumb [yaw, pitch, roll, curl2] and fingers [curl1, curl2, curl3, spread]; `base` inherits.
    Poses: open, grip, trigger, triggerOff, selector, mag, hook, pinch, cup, rack, support, fist, ball.
- **`guns.<id>.anchors.<name>`** (generated): `{ hand, pos (wrist), x (towards the knuckles), y (back of the hand), p (held point), part?, pose }` in gun shape units, or in the frame of a moving part (`part`: mag, action, shell, warhead, lid, box, boltHandle, pin).
  - Names: gripR, gripL, gripLfg, magwell, mag, charge, chargeR, boltcatch, slide, bolt, port, shell, warhead, lid, box, pin, plus the points trigger and selector.
  - `guns.<id>.leftRest` picks another left-hand rest anchor (the grenade uses `pin`).
- **Clip `hands`:** `{ "L": [keys], "R": [keys] }`.
  - Key: `{ t, at (anchor name | "rest"), off [shape u in the anchor's frame], rot [deg about the hand axes], pose, ease }`, or `{ space: "eye", pos, x, y }`.
  - Both keys of a segment are evaluated with the current gun and part matrices. A hand on the `mag` anchor therefore carries the magazine; the magazine part track defines the path and stays in sync with the existing sounds.
- **New clip keys:**
  - `"hold": true` stays on the last frame (grenade cook);
  - gun-track `hide` hides the item but not the arms (grenade release).
- **New clips:** `mag-empty-ar` (bolt-catch slap), `mag-empty-rr` / `unjam-rr` (right-hand rack), `grenade-cook`, `grenade-throw`.
- **New category and items:** `categories.grenade` and `guns.grenade-frag` / `grenade-flash`.

## 4. In-game iteration (AutoShot, scratch data path)

| Round | Critique (art-director view) | Fix |
|---|---|---|
| 1 | Hands read as **black blobs**: no material contrast. | Two-tone glove: coyote palm and fingertips, lighter charcoal back and pads. |
| 1 | Forearms chunky, looming near the camera. | Arms ~12 % slimmer. |
| 1 | Left forearm runs up the middle of the view. | Shoulders moved back and out. |
| 1 | Pistol and shotgun ADS: hands fill a third of the screen. | Pistol ADS distance 0.38 → 0.45 (Deagle 0.42 → 0.5), shotgun 0.26 → 0.4; the 870's right hand lowered on the wrist. |
| 1 | M4 reload: the magazine and hand vanish under the HUD. | The reload pose is raised by 0.06 and the magazine pull is shorter, so it stays in frame. |
| 1 | M4 charging hand looms right at the camera. | Bolt-catch slap instead. |
| 1 | Releases swept the open hand across the screen. | They now drop down. |
| 2 | Outfit tint works: the hunter shirt gives brown sleeves. | — |
| 2 | Grenade view model works. | — |
| 2 | Shells, warhead, LMG lid and pistol rack read as hands doing the work. | — |
| 2 | Pale skin washed out. | Arm exposure 0.88. |
| 2 | AK/M249 left arm reached over the gun to the right-side handle (a huge occluder). | The right hand racks. |
| 2 | Long-gun left arm out of reach. | Stretch 1.3, left shoulder further forward per category. |
| 3 | All 14 guns: left forearm enters from the lower left onto the handguard, the hand wraps it (tan palm visible), and the right hand shows at the grip during reloads. | — |
| 3 | ADS: left hand on the handguard at lower left; pistols in a two-hand grip under the sights. | — |
| 3 | Reload strips read as hand-driven. | — |
| 3 | Remaining items. | Listed under §6. |

## 5. Gallery (`docs/screens/arms/`, round 3 in-game captures)

| | |
|---|---|
| *(screenshot removed in 0.500 cleanup)* M4 hip | *(screenshot removed in 0.500 cleanup)* M4 ADS |
| *(screenshot removed in 0.500 cleanup)* M1911 hip | *(screenshot removed in 0.500 cleanup)* M1911 ADS |
| *(screenshot removed in 0.500 cleanup)* 870 hip | *(screenshot removed in 0.500 cleanup)* 870 ADS |
| *(screenshot removed in 0.500 cleanup)* AK hip | *(screenshot removed in 0.500 cleanup)* M249 hip |
| *(screenshot removed in 0.500 cleanup)* Hunter shirt (brown sleeve) | *(screenshot removed in 0.500 cleanup)* Short sleeves (bare forearm, grey seraph skin) |
| *(screenshot removed in 0.500 cleanup)* Grenade | |

Sheets:
- `sheet-hip-all.jpg`, `sheet-ads-all.jpg`, `sheet-sprint-all.jpg`: all 14 guns.
- `strip-m4a1-empty.jpg`: magazine carried by the hand, bolt catch.
- `strip-ak47-empty.jpg`: right-hand rack.
- `strip-m1911-empty.jpg`: magazine from below, overhand slide rack.
- `strip-shell-r870.jpg`: shell feeding, pump rack.
- `strip-m40a3-bolt.jpg`: bolt cycle and round feeding.
- `strip-m249-box.jpg`: lid and box by hand.
- `strip-rpg7.jpg`: warhead.
- `strip-inspect-unjam-firemode.jpg`.
- `strip-grenade.jpg`: pin pull, wind-up, throw.
- `outfits.jpg`: field jacket, hunter shirt, short sleeves.
- `attachments-lighting.jpg`: foregrip, cave and night.

## 6. Known limits / open points
- **Sprint:** the gun drops into the lower right corner, so the hands are mostly below the screen edge. Only the left hand sometimes shows. Changing this means changing the sprint pose (the old visual-loop decision).
- **RPG and Desert Eagle at hip:** both grips are below the screen edge, so the hands only show during the reload or at ADS.
- **Pistol magazine:** the moving pistol magazine is only the base plate (shape limit, see `viewmodel.md`). The hand carries the plate and the magazine body stays inside the grip.
- **Arm stretch:** the left arm is stretched 10–19 % on long guns (the CoD cheat) to reach the handguard from an off-screen shoulder.
- **Skin colours:** seraph skins are fantasy colours (blue, grey, green), so the wrist and bare forearms show them faithfully. `skin4` gives a blue-grey wrist.
- **Sleeve colour:** it is the average of the whole garment texture, not of the sleeve region alone. Patterned garments therefore give a blended tone.
- **Changed ADS distances:** these change the established sight picture slightly (smaller): pistols 0.45, Deagle 0.5, shotguns 0.4.
- **Not verified in game:** the live cook/throw path driven by real mouse input. The captures used the harness clip request; the gameplay code path is the same clips.
- **Re-run after model changes:** after the ART group changes any gun model, run `node tools/shapepreview/derive-anchors.js --write`. If an element is renamed, update `SPECS` in that script; it throws a clear "missing element" error.

## 7. Taste questions
1. **Glove style:** two-tone (charcoal back with coyote-tan palm, the current look) vs all-black vs full coyote?
2. **Skin at the wrist:** use the seraph skin colour as it is, which can be blue or grey, or map the seraph skins to human tones?
3. **Sprint:** keep the canted low carry, where the hands are hidden, or a CoD tactical sprint with the hands in view?
4. **Pistol and shotgun ADS distance:** keep the new values that make room for the hands, or go back closer and accept bigger hands?
5. **AR charging:** bolt-catch slap on the M4 (now) vs pulling the charging handle (the hand comes very close to the camera)?
6. **Sleeve detail:** add a visible flag or unit patch on the upper sleeve? There is a velcro patch on the upper arm, but it is mostly off-screen.
