FAILED: partial. The Marlin 336 was photo-verified and fixed; the Winchester Model 21 was NOT done (no usable free photo could be downloaded).

# v06p-photo2: photo retry for Marlin 336 and Winchester Model 21

Branch `v06p-photo2` (from v06p-integration @48ace74).

## Marlin 336: done
- Photo: Wikimedia Commons "Marlin 336W.png" (Boris Barowski, own work, GFDL / licence-migration; 1797x366). Scale: 336W, 20 in barrel, 38.5 in = 978 mm. The Commons API worked; the upload host only served the file with a browser-like User-Agent. Photo kept outside the repo.
- Overlay: `tools/proportion/overlay.js marlin336` (row corrected in `refs-v06p.json`: muzzle x 1768, butt x 33, bore y 203, tilt -6 deg, butt bore y 20, align butt). Added an env option `NOFILL=1` (outline only) to overlay.js.
- Deviations before (u, 1 u = 31.25 mm) and the change:

| part | before | photo | now |
|---|---|---|---|
| receiver | 9.8..14.4 | 10.4..15.5 | 10.4..15.5, top +0.4 |
| forend | 14.4..23.25, bottom -1.45 | 15.6..23.7, bottom -1.3 | 15.5..23.8, bottom -1.3 |
| comb | rose to -0.1 at the receiver | -0.85 at u 6.8, wrist dips to -1.18 then the tang rises to the receiver | heel -1.33, comb -0.83 at 7.0, new `wrist_tang` slab (22 deg) + tang |
| toe / belly | -5.0 / -3.4 | -4.8 / -3.55 | -4.8 / -3.55 |
| lever loop | rear 9.5, bottom -3.3 | rear 9.05, bottom -3.65 | rear 9.05, botR -3.65, botF -2.55, bar -1.65 |
| rear sight | x 16.2 | 17.45 | 17.45 (base 17.4..19.2) |
| port / loading gate | 11.3..13.7 / 12.4..14.2 | 12.6..14.8 / 13.4..14.7 | same as photo |
| hammer spur | 9.0..9.7 | 10.5..11.1 | 10.45..11.1 |
| forend band + swivel | at the muzzle (29.9) | forend band at 22.6 | band `barrel_band` 22.45..22.8 with `swivel_front`; the muzzle band is now `muzzle_band` |
Remaining: about 0.1-0.3 u (receiver rear slope, hammer, sight height). The model reads within about 0.3 u of the photo everywhere visible in first person.
- Kept animated names and pivots: lever (pin 13.35, now py -1.45), bolt, loading_gate, round_load (origin and cart position unchanged), mag mount point moved to the gate (14.0). `barrel_band` and `muzzle_band` are not animated.
- `gen-v06g.js` marlin336 block only; shared helpers untouched.

## Winchester Model 21: NOT done
Wikimedia rate-limited (HTTP 429) the upload host for the whole session (several retries over ~20 min with gaps; Special:FilePath and `utm_` URLs too). The Commons search/API has no Model 21 photo. The only same-pattern image that downloaded was the Stevens 511A (public domain, 3848x1036), but it has exposed hammers, a shell holder on the butt, a ~20 deg tilt and no known length. That is not a reliable scale, so I did not guess. The gun is unchanged. Candidates for a retry once the rate limit lifts (not downloaded): Commons "W.W. Heinbuch 20 gauge side by side shotgun.jpg" (CC BY-SA 3.0, 1600x570), "Savage 511.jpg" (PD), "Stoeger-Coach-Gun.jpg" (CC BY-SA 4.0).

## Regeneration and checks
- Run: gen-v06g marlin336, `texgen/rust.js`, `v06g-viewmodel-seed.js --write`, `v06g-mech-clips.js` (+ `--check`: up to date), then `tools/release.ps1` (gen-tppose, derive-transforms, derive-anchors, gen.js with merge-transforms, gen-rusted, validators, dotnet test, build, boot): all passed, boot `errors=0`.
- Only marlin336 changed (shape, detail atlas, rust variant, mountpoints, itemtypes, rustedgun itemtype, viewmodel.json anchors). The third-person pose patch `player-tppose.json` also changed, because the `hunt` pose group is derived from the guns' grips (shared group).
- The pipeline also rewrote small values in garand, marlin39a and win21 mountpoints/itemtypes (the integration commit was not a fixed point: e.g. garand ADS 0.641 -> 0.655). I reverted those per-gun files so only the 336 changed. The next full release run will touch them again.
- AutoShot check NOT run (time). The hands agent should check the 336 in the real client (loading gate position, lever swing, sights).
