# v06p-models-c: Thompson M1928A1, M1 Garand, BAR M1918 model polish

Branch `v06p-models-c`. Files: `tools/modelgen/gen-v06g.js` (thompson / garand / bar blocks, plus one new material key), regenerated shapes, detail atlases, mount points of the three guns, `tools/modelgen/v06g-parts.json`, `config/viewmodel.json` (thompson `gripL` and `mag` anchors only).

## Method and honesty note
The earlier `tools/proportion/overlay.js` was removed in cleanup (commit 9976802). I did NOT trace photos this pass (no reference images were downloaded). The audit compares the model's orthographic side views (`tools/shapepreview/render.js`) with published dimensions (Wikipedia infoboxes, US field manual figures) and my knowledge of the silhouettes. Before/after side views are in `docs/reports/img/v06p-models-c/*-side-before-after.jpg`.

## Decisions
- **Thompson**: the M1928A1 (and the 1928 Navy) kept the **vertical foregrip**, Cutts compensator and finned barrel; the horizontal forend belongs to the M1/M1A1 (smooth barrel, no compensator, side-mounted actuator). Kept the vertical grip (it is also the mod's underbarrel mount) and 20-round stick (no drum).
- **BAR**: the item is named "Browning Automatic Rifle M1918 (1918)", so the model is now the original M1918: plain crowned muzzle, **no A2 flash hider, no bipod, no carry handle**. Barrel runs to the real 24 in / 38.2 u OAL.

## Deviations found and fixed
Thompson: 20-rd stick was ~4.4 in tall (real ~5.7 in): lengthened 0.45 u, added the front stiffening rib (`mag_rib`, part of the `mag` group); barrel nut at the receiver face; foregrip widened to ~1.9 in with a wider clamp; rear sling swivel on the frame.
Garand: receiver nose was ~1.5 in too long (face now at 17.6 u, handguard ferrule/rear handguard moved back with it); gas cylinder was a box, now a round cylinder (`gas_cylinder` + `_b`); added the front handguard cap and the handguard retaining band.
BAR: flash hider removed, barrel extended to the muzzle, front sight and base moved to ~1.5 in from the muzzle, muzzle ring, barrel collar at the receiver face, raised receiver top cover.
Not changed (judged acceptable): Thompson stock is a chunky block compared with the real slim stock; Garand op rod/clip/bolt unchanged.

## Textures
New material key `woodg` in `gen-v06g.js` (same texture file `wood-walnut` as `wood`, so camo/rust pipelines keep working; only the generated detail atlas is lifted ~30% warmer/lighter): issue walnut for the three guns' stocks and grips. Finishes unchanged: Thompson blued, Garand/BAR dark parkerized (`parkerized-dark`). No palette tile changed.

## Animation names and transforms
All animated names/pivots kept (Thompson `mag`, `charging_handle`; Garand `bolt`, `op_rod`, `clip`; BAR `mag`, `charging_handle`). `mag_rib` was added to the Thompson `mag` part. Thompson magazine mount point moved from y 1.15 to 0.70 (longer stick). Re-ran `derive-transforms.js --write` and `derive-anchors.js --write`: the only tracked content changes are the three guns' mount points/transforms (BAR `scale` 0.915 to 0.921 from the longer bounds) and the Thompson `gripL` and `mag` anchors; the other guns' files differ only by line endings and were reverted. `v06g-mech-clips.js --check`: viewmodel.json up to date.

## Verification
AutoShot (lock taken and released): hip, ADS, third person side and front, ground icon, hotbar, sling back for the three guns; Thompson and BAR live reloads; Garand `enbloc-reload` and `enbloc-ping` keyframes with lead-ins. Sheets in `docs/reports/img/v06p-models-c/`. Reloads, magazine swap and clip insert still read correctly. The rack command in my shot list did not place the guns visibly (shot-list syntax issue, not a mod issue), so the rack was not verified.

## Notes for wave 2 (hands)
- Thompson hip/reload: the left hand grip on the vertical foregrip sits slightly ahead of the visible wood in ADS; the magazine-hand anchor now follows the longer stick.
- Garand ADS: the rear aperture block fills the screen centre; the aperture hole is small, consider a lower sight pose.
- BAR ADS similar; the first-person left hand sits low under the receiver in the hip shot.
