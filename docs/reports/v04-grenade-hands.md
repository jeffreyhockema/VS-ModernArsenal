# 0.4 grenade hands and pistol support grip

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

## Grenade (first person)
- Idle, walk and sprint: only the right hand holds the grenade. The left arm is parked out of frame (new per-gun `leftIdle` hand track in `config/viewmodel.json`, used by `ArmsRig` while no clip plays; parsed in `ViewModelConfig.cs`).
- Cook (RMB hold): `grenade-cook` now takes 0.8 s of visual time: the left hand rises (0.22 s), pulls the pin and ring away (about 0.25 s), drops out of frame, then the right arm winds back and holds. Clip speed only; server cook/throw timing is untouched.
- Throw: left hand stays hidden, the right hand throws and comes back up empty or with the next grenade. If the use is cancelled the clip ends and `Off()`/SetGun reset the idle track, so the left hand cannot stay visible.
- Files: `GrenadeViewModel.cs` (cook length 0.5 -> 0.8), `ArmsRig.cs`, `ViewModelConfig.cs`, `config/viewmodel.json`, `tools/shapepreview/autoshot/arms-shots.js` (more cook frames).
- Screens: `docs/reports/img/v04-grenade-pin-pull.png` (mid pull). Others in `%TEMP%\ma-grenade-hands\shots`.

## Pistol support hand (m1911, m9, deagle)
- The left hand hovered about 0.85 shape units to the left of the grip. `gripL` z moved toward the gun for all three, and `derive-anchors.js` offset changed (0.55 -> -0.3) so a regeneration keeps it.
- Close crops: `docs/reports/img/v04-pistol-grip-m1911-ads.png`, `v04-pistol-grip-deagle-ads.png`.

## Known limits
- Pistol: no visible gap on m1911 ADS; deagle still shows a thin skin sliver left of the grip, and the grip is not a full thumbs-forward isosceles pose (finger pose "support" unchanged). Reload and inspect poses and SMGs were not re-shot (SMGs use `gripL` guard anchors, which were not touched).
- The cook visual is 0.3 s longer than before; releasing before the pin pull completes simply starts the throw with the left hand dropping out via the 0.15 s arm blend.

## Taste decisions
- Cook length 0.8 s and parked hand location (eye [-0.25,-0.5,0.2]) are tunable.

## Pistol ADS pass 2 (hand scale and support pose)
- Root cause of the "hands cover the screen" look: the gloved arm model is full size while the pistols are small, and ADS pulls the camera close. Added `arms.categories.<cat>.handScale` (`VmArmsCat.HandScale`, `ArmsRig.SolveArm`): scales the girth of the upper arm, forearm and hand only; lengths and IK targets are unchanged, so the hands stay on their anchors. Pistols use 0.7.
- Support pose (`arms.poses.support`, used only by the three pistols): thumb extended forward along the frame, fingers wrapped further (curl 70-80 deg) around the right-hand fingers.
- `derive-anchors.js --write` reproduces the shifted `gripL` anchors exactly (re-run, no anchor diff).
- Result: at ADS the slide and sights sit upper-centre and the hands low and centred (`v04-pistol-m9-ads-full.png`, crops `v04-pistol-grip-*-ads.png`).
- Reload (all 3 pistols, strips in `%TEMP%\ma-grenade-hands\shots4`) and m1911 inspect still read fine; the magazine cup hand is slimmer.
- Validators (validate-json, refs, completeness, lang-coverage, check-guide-links) pass; dotnet test 68/68.
- Remaining limits: small brown glove-palm leather patches still show where the thumb and the right hand meet (art texture, not a skin gap; hiding them needs a model/texture change). The grip is a plausible thumbs-forward wrap but not a hand-modelled isosceles pose. The forearms at ADS are still fairly wide.

## Pistol pass 3 (two-handed grip rebuilt)
Problem (user + lead review of pass 2): at ADS two wide dark forearm blocks formed a "V", the hands were shapeless blobs at the bottom of the grip, brown palm leather poked out near the thumbs and the grip was hidden by forearms.

Root causes found (offline emulator, `ARMS_DEBUG=1` colours each bone):
- Pass 2's `handScale` shrank the hand about the WRIST while the anchors were still derived for a full-size hand, so the shrunken hand stopped short of the grip (fingers no longer reached round the front strap, palm floated off the panel).
- The pistol arms used the rifle shoulders and elbow poles: elbows far out to the sides, bent ~100 degrees, forearms crossing the screen at shallow angles (the "V"); the big dark blocks were the forearms' glove gauntlets, not the hands.
- Both hands sat beside the grip with their backs facing straight sideways, so from behind the backstrap showed as a bare black column between two slabs.
- The tan glove-palm texture was on every face of the thumb and on the whole palm face, so it showed whenever a thumb or palm edge was seen edge-on.

Changes:
- `derive-anchors.js`: hand-scale aware (every hand-local distance x the category's `handScale`); pistol grips now come from one shared `PISTOL` spec (palm on the grip PANEL, not the frame; `yaw`/`pitch` knobs that swing the hand about the knuckles). Firing hand yaw -25 (palm wraps round behind the backstrap, web high under the slide) and pitch +28 (wrist lower, forearm runs down out of the sight picture); support hand higher on the grip (thumb along the frame under the slide), yaw +30 (its padded back turns towards the camera), pitch +28. Non-pistol anchors are byte-identical (checked).
- `arms.categories.pistol` (`viewmodel.json`): `handScale` 0.85 (was 0.7), new `armScale` 0.58 (girth of the upper arm / forearm, separate from the hand), shoulders `[+-0.26, -0.5, -0.02]` and poles `[+-0.7, -1, 0]`: near-straight arms, elbows down, forearms converge as a narrow "A". Pistol hip pose raised (`pos` y -0.035 -> 0): with the lower wrists the hands sat behind the hotbar at hip (deagle almost completely).
- `ArmsConfig.cs` / `ArmsRig.cs`: `VmArmsCat.ArmScale` (`armScale`, defaults to `handScale`) used for the upper arm and forearm girth. Unit test `ArmsConfigTests`.
- `gen-arms.js`: thumb and finger segments charcoal (tan only on the tip pads); the palm's tan is now an inset `palmpad` element instead of the whole palm face, so palm edges read charcoal (added last, so existing UVs are unchanged).
- `texgen/arms.js`: glove cuff darker (56 -> 45) and back-of-hand pad lighter (84 -> 96) so the backs of the hands separate from the wrist cuffs and the black gun.
- Emulator kept in step (`arms-emu.js` handScale/armScale, `ARMS_DEBUG=1|palm` debug colours; `viewmodel-emu.js` exports `drawTile`).

Verification:
- Offline: `viewmodel-emu.js` / scratch study sheets (orbit views left / right / front / under / top, ADS and hip zooms, `ARMS_DEBUG=palm` to find every visible tan face). Non-pistol anchors unchanged (derive diff only touches m1911 / m9 / deagle).
- In game (AutoShot, 4 rounds, `%TEMP%\ma-grenade-hands\p3a..p3d`): m9 / m1911 / deagle hip, ADS, sprint; m9 empty reload strip, m1911 tactical reload and inspect; grenade idle and cook; m4a1, ak47, mp5, r870, m40a3 hip and ADS (long guns look as before: `img/v04-pistol3-longguns-check.jpg`).
- After: `img/v04-pistol3-m9-ads-full.png`, `v04-pistol3-m9-hip-full.png`, crops `v04-pistol3-{m9,m1911,deagle}-ads.png`, `v04-pistol3-m9-hip.png`, `v04-pistol3-deagle-hip.png`. Before (pass 2): `img/v04-pistol-m9-ads-full.png`, `v04-pistol-grip-{m9,deagle}-ads.png`, `v04-pistol-grip-m9-hip.png`.
- Validators pass (validate-json, refs 0 errors, completeness 0 errors, lang-coverage, guide links); dotnet test 69/69; build 0 warnings; boot test errors=0.

Honest assessment / known limits:
- Better: no V of forearms (narrow A, slimmer), no stray tan leather, the hands sit high and wrap the grip (palm behind the backstrap, both thumbs over the top / along the frame), the backs of both hands (padded panel + knuckle ridge) face the camera at hip and partly at ADS; reload, inspect, sprint and grenade unchanged in behaviour.
- Still not CoD quality: at ADS the two hands and the wrist cuffs read as one compact charcoal mass under the slide; individual fingers are not visible from behind (they are on the far side of the grip), and the cuboid hand cannot curve round the backstrap. The deagle's light grey backstrap still shows a thin strip between the hands. Getting further needs a dedicated pistol-hands mesh (rounded palm, separate visible web/thumb pads) or hand-authored pistol ADS art, not more anchor tuning.
- Thumb, finger-front and palm texture changes and the cuff / pad tone apply to all guns (the long guns were re-shot and look as before; the finger fronts are now charcoal there too).

Taste decisions to revisit: pistol `handScale` 0.85 / `armScale` 0.58, pistol hip pose raised to y 0 (the gun now sits a little higher at hip), glove cuff 45 / back pad 96 grey values, PISTOL yaw / pitch in `derive-anchors.js`.
