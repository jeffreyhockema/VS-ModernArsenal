# 0.4 grenade hands and pistol support grip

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
