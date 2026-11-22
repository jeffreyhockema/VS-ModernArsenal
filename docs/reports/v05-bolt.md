# 0.5 bolt: M40A3 bolt-cycle choreography

User report: on the M40A3 the gun tilted left and the right arm reached over the left side, through the scope, to the bolt.

## Cause
- `bolt-cycle` / `bolt-reload` / `bolt-unjam` rolled the gun -18 to -34 degrees (left) and the hand anchor `bolt` sat above the handle (wrist y 7.4, back of hand sloping), riding the rotating `boltHandle` part. When the handle lifted 70 degrees the wrist went up over the scope.

## Changes
- `config/viewmodel.json` (m40a3 `bolt` anchor and the three clips):
  - New `bolt` anchor: wrist outside and below-right of the knob (z 13.0), palm down, fingers pointing left onto the knob, riding the `action` part (slides back with the bolt) instead of `boltHandle`. Written by `derive-anchors.js`.
  - Hand keys lift the hand along the knob arc with `off [0, 2.6, -1.8]` (the knob's arc for the 70 degree handle lift), hold it through the pull-back and push-forward, release at the turn-down.
  - Gun roll: cycle `[6, 4, 3]` (slightly clockwise, toward the right hand), unjam `[6, 6, 4]`, reload `[8, 10, 8]`; was -28 / -18 / -34 roll.
  - Left hand untouched (stays on the fore-end in the cycle; feeds rounds at the port in the reload). Arm poles and shoulders unchanged (elbow already down and out right).
- `tools/shapepreview/derive-anchors.js`: bolt spec (new axes, part `action`).
- Casing: `GunTiming.BoltCasingAt = 0.4` and `FirearmClient.cs` (one line): bolt guns eject the empty case at 0.4 of the cycle time (the bolt is fully back) instead of the fixed 0.3 s. Pump guns unchanged. Cycle time (1.2 s) and server timing unchanged.

## Other users of the clip / anchors
- `bolt` anchor and `bolt-*` clips are used only by the M40A3 (cycle, reloadEmpty, reloadTactical, unjam).
- R870 pump uses `pump-cycle` / `anchors.gripL part action`: untouched; re-shot, identical.
- Barrett has `cycleTime 0` (no cycle clip); its right-hand `chargeR` rack in the empty reload is unrelated and untouched; re-shot, identical.

## Verification
- AutoShot with the lock. Frame strips (11 frames each, 1600x900, source PNGs in `tools/shapepreview/out/bolt/{before,a1}`, gitignored):
  - `docs/screens/bolt/m40a3_cycle_before.jpg` / `m40a3_cycle_after.jpg` (hip)
  - `docs/screens/bolt/m40a3_reload_after.jpg` (reload, bolt steps at t 0.06 to 0.26 and 0.7 to 0.86)
  - `docs/screens/bolt/m40a3_cycle_ads_scoped_before.jpg` / `..._after.jpg` (ADS)
  - R870 pump cycle and Barrett empty reload re-shot: unchanged.
- `release.ps1 -Check`: JSON, refs, completeness, lang, guide links, loudness, dotnet tests, Release build (0 errors, no new warnings), boot test all PASS.

## Limits
- ADS: the scope overlay fully covers the screen while ADS is held, so nothing of the gun or arms is visible during a scoped bolt cycle (before and after). A scope-out during the cycle would need `FirearmClient` changes; not done.
- The pulled-back hand clips slightly at the right screen edge at the back of the stroke (6 u stroke).
- The reload still pitches and yaws the gun (roll is now clockwise 8) to open the port to the left hand; left-arm reach was only checked visually.
- Casing timing was not captured (the harness does not fire).
