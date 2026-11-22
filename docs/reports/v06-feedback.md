# v0.6 feedback stream: hit / miss cues and soft smoke

Branch `v06-feedback`. Handbook page 25 "Reading your shots".

## What was built
1. **Far impact puffs** (`src/Feedback/ShotFeedback.cs`): every bullet/pellet block entry hit (client flight, so timed with the bullet's arrival) gets a soft puff by material style (`ImpactFx.StyleOf`: dust, chips, splinters, metal grey, glass, snow, leaf, water splash that rises). From 18 m up to 700 m: diameter max(caliber base, 7 mrad of distance) (1.4 blocks at 200 m), life 1 s growing to 3 s, opacity 0.5..0.85. Budget: 8 puffs per 150 ms window plus a 12-entry merge ring (radius 1 + 0.02*dist), 1 puff per pellet for shotguns, max 3 per hit. The old limit (`ImpactFx.BulletImpact` skips beyond 160 m; debris is tiny) is untouched; below 18 m the existing debris + decal stays and its dust is now soft smoke. Decals (holes) still use the decal LOD distance: "very far hits: no hole" remains, the puff replaces it.
2. **Body hits**: the existing gore system already plays a flesh hit sound at the bullet's arrival and the spray (or `DustPuff` at gore level Off). Added `ShotFeedback.BodyHit`: a quiet flesh thud (existing `gore/flesh-hit`, 0.9 x `BodyHitSoundVolume`) for the shooter only when the gore system plays none (server GoreEnabled off, or a material with no fluid and no hit sound). Off when `HitmarkerEnabled` is false. No new sound asset. Gore Off fur puff is now soft smoke.
3. **Near misses**: verified by reading the code that nothing fires: `ClientBallistics.OnEntity` only fires for PreciseHits model hits (same trace as the server), and the hitmarker / kill / headshot sounds are server `HitConfirm` driven. The only reaction is the puff behind. Known gap: if the client's animated pose differs from the server's (HitForgiveness covers 0.08), the client may predict a thud/spray the server then rejects (no hitmarker); OnResult cannot un-play it.
4. **Soft smoke**: VS 1.22 has no round particle (`Quad` is an untextured feathered square, see API_NOTES). Built `src/Feedback/SoftSmoke.cs` + `shaders/masmoke.vsh/fsh`: ring pool of 640 puffs, one dynamic mesh per frame in AfterOIT, round puff with lumpy outline, fog, lit at spawn, wind (`GetWindSpeedAt`) and buoyancy. Used for muzzle smoke (lingers 1.6-2.5 s: sustained fire makes a thin haze), backblast, rocket trail, blast dust, impact dust, fur puff. Falls back to the old quads if the shader fails or `SoftSmoke` is false. The README limitation "smoke puffs are square" can be removed.
5. **Handbook page 25** (`tools/datagen/gen-v06-feedback.js`, hooked in `tools/release.ps1` after gen-guide).

## Config (client, all new in ArsenalClientConfig `// --- v06-feedback ---`)
`ImpactPuffs` (true), `SoftSmoke` (true), `BodyHitSoundVolume` (0.5, 0 = off). Rows in gen-feedback.js and ClientConfigUi.cs (feedback tab and gore tab). No server options (purely cosmetic).

## Files touched in shared code (all marked `v06-feedback`)
ClientConfig.cs, ClientConfigUi.cs, gen-feedback.js, release.ps1, FirearmEffects.cs (owns SoftSmoke/ShotFeedback instances, muzzle/backblast), ClientBallistics.cs (3 hook lines), FirearmClient.cs (1 line, legacy hitscan), ImpactFx.cs (`StyleOf`, soft `Puff`), GoreSprayer.cs (`DustPuff`), RocketTrail.cs, BlastDebrisFx.cs, API_NOTES.md, DESIGN.md. New: src/Feedback/*, shaders/masmoke.*, tests ShotFeedbackTests.cs, docs/lang-keys-v06-feedback.json (page text only; setting labels are in lang-keys-feedback.json as DEVELOPMENT.md requires).

## Verification
Build clean, 284 tests pass (4 new), validators OK (lang coverage lists only the 8 new English-only keys), build.ps1, boot test errors=0. AutoShot (lock respected): the masmoke shader compiles and loads; the puff pool, geometry (debug magenta billboards at the muzzle and at the 200 m wall), uv and alpha were checked with debug modes (`MA_FEEDBACK_TRACE=2..5`). Honest limits: the test world was very bright cream, so puffs have low contrast in my screenshots; I saw a soft haze around the 200 m impact but did NOT get a convincing hero screenshot of the final colours, nor heard the thud, nor tested a creature hit, wind drift in motion, or rocket trail. After the last tint change (x0.72 darker) only one run was made.

## Proposed text
README: remove "Smoke puffs (muzzle, rocket, grenades) are square." Add under features: "Reading your shots: bullets must hit the creature's real body (PreciseHits). A miss shows as a dust / chip / splash puff where the bullet lands, bigger and longer at range so it shows in a scope; a hit gives a thud and a puff on the body. Soft round smoke." Settings table: `ImpactPuffs`, `SoftSmoke`, `BodyHitSoundVolume`.
FAQ: **Why did my shot go past the bear?** "Bullets hit the animal's actual body, not the invisible box the game selects it with. The box is taller and wider than the animal, so a shot over its back or between its legs flies on. Look at where the dust puff appears: a puff behind or above the animal means you missed it; a thud, the hit tick and a puff on the body mean a hit. Server admins can switch this off with PreciseHits=false (and tune HitForgiveness)."
CHANGELOG: "Far impact puffs, body-hit thud, soft round smoke, handbook page 25."

## In-game checklist
- Shoot a wall at 100 / 200 m with a scope: puff visible for 2-3 s, scales with distance, material matches (water splash, sand, wood, stone).
- Shotgun at 30 m wall: only a few puffs, no frame drop; full-auto at 100 m.
- Shoot over a bear's back: no tick/thud/blood, puff on terrain behind. Shoot its body: tick, thud (with server GoreEnabled=false to hear the fallback), puff.
- Gore level 0: fur/dust puff on body. `.maconfig` options work; SoftSmoke=false restores square smoke.
- Muzzle smoke drifts downwind in a gale; sustained fire leaves haze; rocket trail and backblast; a night shot is not glowing.
- AutoShot ideas: `range 200 40` + `aim [200,4.5]` ADS with afterMs 300/700/1500; same with `MA_FEEDBACK_TRACE=2`.
