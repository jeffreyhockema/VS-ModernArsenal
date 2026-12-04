# v052-underfire: suppression, close impacts, brass by surface

> **Note (2026-12-03, user decision, branch v052-trim):** the suppression effect (vignette, flinch, bullet-pass detection, the blast SuppressPacket and the `SuppressionEffect` setting) was removed before release. Close impacts and brass by surface stay. This report is kept as history; see docs/reports/v052-trim.md.

Branch `v052-underfire` (from 049257d), 0.520.0-pre.3 in progress. Three client-side feedback features, each with a client setting (default on). Nothing here changes damage, spread, recoil or any server rule.

## What was built

Pure logic (unit tested, `tests/ModernArsenal.Tests/UnderFireTests.cs`, 18 tests; suite 777 passing): `ModernArsenal/src/Shared/UnderFire.cs`
- `Suppression`: `Decay` (3 s half-life), `Combine`, `CaliberWeight`, `PassAmount`, `BlastAmount`, `BlastReach`, `FlinchDegrees`, `FlinchCurve`, `VignetteAlpha`, `DesaturateAlpha`, `Shown`, `SegmentDistance`.
- `RateCap`, `CloseImpactRules`, `BrassRules` (`Classify`, `SoundFor`, `VolumeFor`), `BrassVoiceGate`.

1. Suppression
- `Feedback/SuppressionFx.cs`: value 0..1, flinch (Before stage, `Entity.Pos.Pitch` plus `Input.MousePitch/MouseYaw`, gives back exactly what it took), edge vignette (Ortho stage, stepped bands of a 1x1 white texture, a grey layer under a dark layer).
- Other players' bullets: `Firearms/Client/ClientBallistics.cs` `Listen` schedules a `Pass` at the closest approach of each simulated shot (< 3 m, once per shot); `FirearmClient.SuppressInstant` does the same for instant-mode remote shots. Own shots never suppress.
- Explosions: `Explosives/BlastSuppression.cs` (called from `Explosion.Do`, skips the shooter) sends `SuppressPacket` (`ExplosivesPackets.cs`, handler in `ExplosivesModule.cs`).
- Numbers: pass amount = 0.30 x caliber weight x (1 - d/3)^1.3 (pistol 0.6, magnum 0.85, intermediate 1.0, full power 1.25, anti-materiel 1.7, buckshot 0.3, slug 1.0, explosive 1.2). Blast 0.9 inside the injure radius, falling to 0 at injure + max(6, 2 x injure), halved without line of sight. Flinch = (0.35 + 1.15 x amount) deg x SuppressionEffect x CameraShakeIntensity x (1 - 0.65 x ADS), capped at 1.5 deg, 0.04 s rise and 0.25 s total, at least 0.18 s between flinches, 80 % pitch / 60 % yaw. Vignette alpha 0.65 at full value; ReducedFlash x0.7 and slower.
- Settings: `SuppressionEffect` (0..1, 0 = off), `CameraShakeIntensity` scales the flinch.
- Singleplayer test: `/mashot suppress pass|hit|blast` (`Debug/Client/AutoShotUnderFire.cs`) sends a scripted `ShotFxPacket` from a fake shooter on the real channel, so the real client path runs.

2. Close impacts: `Feedback/ShotFeedback.cs` `CloseImpact`, `SpawnFragments`, `SpawnSparks`; called from the local and remote, instant and realistic paths. Radius 3 m, max 6 impacts/s, max 4 snaps/s, fragments by material class (dirt, splinters, chips and sparks, snow, splash), snap layer `impact-snap1..3`. Setting `CloseImpactEffects`.

3. Brass by surface: `Firearms/Client/FirearmEffects.cs` `PlayLanding` probes down (fluid first, then collision-box blocks), classifies (`BrassRules`), plays ring / tick / thud / plop; hulls use their own hollow set that varies by surface. `BrassVoiceGate`: at most 3 voices alive, 70 ms apart, thinned by the last second's rate (<= 4 all, 5-8 every 2nd, 9-14 every 3rd, more every 4th). Setting `BrassSurfaceSounds` (off = the old single sound). 20 new oggs from `tools/ballistics/gen-underfire-sounds.js` (brass-ring/tick/thud 3 each, plop 2, hull clack/tock/dull 2 each, impact-snap 3), loudness classes added in `tools/soundsrc/loudness.js`, credits added, sound-test entry "underfire".

Also: settings rows (`ClientConfig.cs`, `ClientConfigUi.cs`, `gen-feedback.js`), translations in all 8 files, handbook Settings paragraph (English only), README, DESIGN, FAQ, CHANGELOG. Harness fix: `AutoShotRunner.Cmd` now accepts `cfg` lines (they never worked before).

## Checks

dotnet test 777 passed; `build.ps1` ok; `boot-test.ps1 -FailOnError`: 25 guns, errors=0; loudness check OK; test-ballistics passed; guide links 0 broken. `tools/release.ps1` stops at the `lang-coverage` step, which fails identically on 049257d (2008 errors both before and after), so the remaining steps were run by hand.

## In-game evidence (4 rounds used)

Seen in the logs:
- Pass and blast amounts, flinch peaks (0.2 to 0.8 deg) and exact return ("left over 0.0000 deg") match the design numbers.
- Close impact snap fires within 3 m (chips, splinters, snow, dirt).
- Brass voice cap and thinning: an M249 burst played about a third of the cases.
- Scripted remote shot reaches the client through the real path.

No evidence images are committed: the screenshots from the last round showed no vignette (see below), and earlier rounds' frames were overwritten by later runs.

## Could not verify

- The vignette. Rounds 2 to 4 drew the effect with valid values (alpha 0.46, texture id valid) yet the captured frames showed nothing. The 64x64 alpha-ramp texture was replaced by stepped bands of the 1x1 white texture (the same technique as the scope bars) after round 4, and that final version was never seen in game because the in-game round limit was reached. It needs one look. Ortho renderers are not drawn at all in AutoShot shots with `hud:false`, so use `hud:true`.
- Brass surfaces for water and shotgun hulls: round 2 showed the probe landing on the world's snow layer above the test floor (the floor fill was one block too deep), so every surface read "Soft". The shot list now fills two layers; not re-run. The rule table is unit tested.
- Sounds were not heard (AutoShot mutes); only the chosen sound path is logged.
- Real multiplayer observer, real second-player shots, metal chips on a real metal block.
- NPC gunmen do not exist in the mod, so only players and explosions suppress.
- A `System.NullReferenceException` is printed at client shutdown in the harness; it appeared in earlier runs on the base too as far as seen, but was not traced.

## Remaining issues / notes for the lead
- A shot fired during the 0.25 s flinch uses the flinch-shifted view (net zero afterwards); aim itself is untouched.
- Handbook text is English only.
- Shared-file edits are at the end of lists for a mechanical merge.
