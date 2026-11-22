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
