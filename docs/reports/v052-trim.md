# v052-trim: suppression and bird flush removed, barrel heat smoke-only, review fixes (0.520.0-pre.3)

Branch `v052-trim` (from v051-integration 17aa1da). These are the user's decisions of 2026-12-03 after the code review of the "100x cooler" wave, plus the confirmed review bugs. None of the removed features was ever released (all came in 0.520.0-pre.3), so their CHANGELOG lines were deleted, not turned into "Removed" lines. The laser removal belongs to another branch.

## 1. Suppression removed
- Deleted: `Feedback/SuppressionFx.cs` (vignette, flinch), `Explosives/BlastSuppression.cs`, `SuppressPacket` and its registration in `ExplosivesModule` (back to Flash and BlastFx, as on 049257d), and the `BlastSuppression.Notify` hook in `Explosion.Do`.
- Pass detection removed: `FxKind.Pass`, `Shot.Passed` and `Miss` in `ClientBallistics` (`Listen` is back to its 049257d form), `FirearmClient.SuppressInstant`, `Fx.Suppress`, and the `AdsT` hand-off.
- Setting `SuppressionEffect` removed: field, clamp, UI row, Access tab entry, ConfigLib row (gen-feedback), lang keys in en and the 8 translations, and the suppression sentences in the handbook "Under fire" text (gen-v06-feedback).
- Tests, the AutoShot `suppress pass|hit|blast` staging (renamed `/mashot underfire hit`, the only staging still in use), README, FAQ, DESIGN and CHANGELOG updated.
- Kept: `CloseImpactEffects` and `BrassSurfaceSounds`. `Shared/UnderFire.cs` keeps `RateCap`, `CloseImpactRules` (now with `CaliberWeight`, which the snap volume uses), `BrassRules` and `BrassVoiceGate`.

## 2. Bird flush removed
- Deleted: `WorldFx/BirdFlush.cs`, the bird rules in `WorldFxRules` (flush seed, chance, canopy cooldown), the `BirdFlush` setting with its UI and ConfigLib rows and lang keys, the 4 bird sounds (`sounds/world/bird-*`, their loudness-orig copies, the synths in `tools/soundgen/gen-world.js`, the loudness entries, the credits), the SoundTestCatalog worldfx entry (now echoes only), the tests, the AutoShot bird set (`v052-world-shots.js`) and the docs.
- docs/API_NOTES.md (the `modernarsenal:noise` section) now says that a bird or wildlife mod can flush animals from the server event `modernarsenal:noise`.

## 3. Barrel heat is smoke-only
- Removed: `HeatInterval`, `HeatJamMult`, `HeatOnShot` (server), the client `HeatIntervalMult`, the `ma:heat` / `ma:heatT` stack attributes, `HeatSpec.Lmg`, and the 5 server options (`EnableBarrelHeat`, `BarrelHeatMaxRateLoss`, `BarrelHeatMaxJamMult`, `BarrelHeatGainMult`, `BarrelHeatCoolingMult`). `ConfigSchema.Sections` now ends `..., "gore", "heavy", "admin"`.
- The server fire interval is `stats.SecondsPerRound` again (the client's too), and the jam roll is the plain `JamChance`.
- New: `Shared/BarrelHeat.cs` has a `HeatTrack` struct (heat after the last shot and when it was) on this client's clock (`capi.ElapsedMilliseconds`). `FirearmClient.Smoke.cs` keeps one per own gun, keyed by hotbar slot and item id (a gun that is put away keeps cooling), and one per other player, fed by their shot packets. Both are capped at 128 entries.
- Old stacks that still carry `ma:heat` / `ma:heatT` are ignored, with no migration. Old config files that carry the removed options load fine (the tests check both).
- Docs: the handbook page 30 text (gen-v052-heavy, translated), the server page line (gen-guide), README, DESIGN §20 and the CHANGELOG. Barrel heat is now part of the Barrel smoke line: "no rate of fire or jam effect".

## 4. Review fixes
| | Fix | Where | Test |
|---|---|---|---|
| a | An echo is timed from the delay the direct sound really used. `HearingClient.PlayShot` returns a `ShotPlayback`: close layer 0 ms, distant layer `d/343` (under 30 ms counts as 0), own shot 0. Echo delay = that + (path - direct distance)/343. | `GunAcoustics.LayerDelayMs`, `WorldFxRules.EchoDelayMs` | `RemoteShotEchoPathUsesTheSourceAndTheListener` (distant layer, 870-880 ms), new `EchoOfAnUndelayedCloseLayerFollowsByTheExtraPathOnly` |
| b | An echo is never louder than 0.5 x the direct gain from `GunAcoustics.Gain` | `WorldFxRules.CapEchoGain`, `MaxEchoToDirect` | `AnEchoIsNeverLouderThanHalfTheDirectSound` |
| c | With 3 echoes kept, a stronger later surface replaces the weakest | `PlanEchoes` | `StrongestThreeWinEvenWhenTheyComeLast` (6 walls) |
| d | An echo voice is reserved only after the volume check | `TerrainEchoes.Schedule` | in-game log |
| e | Only leaves count as foliage. Log and plank walls are walls. | `WorldFxRules.IsFoliage` | `OnlyLeavesAreForestWoodIsAWall` |
| f | With `ReducedFlash`, close-impact sparks are capped at 2 and give no light | `CloseImpactRules.ShownSparks`, `ShotFeedback.SpawnSparks` | `CloseImpactSparksFollowReducedFlash` |
| g | Only cases that land within 14 m of the camera reach the brass voice gate | `BrassRules.InEarshot`, `FirearmEffects.Casing` | `OnlyCasesInEarshotReachTheVoiceGate` |
| h | Observers no longer draw a ground blast or add barrel heat for M203 shots or lobbed 40 mm grenades, because the shooter's own view (`FireGl` / `FireLobbed`) has none | `FirearmClient.OnShotFx` | code path only, see below |

## Checks
- `release.ps1 -Models -Textures -Sounds -SkipBoot`: every generator passed. The chain stops at lang-coverage with the known failure, which is unchanged: 225 missing keys and 28 tag mismatches per language, exactly as on 17aa1da. I ran the remaining steps by hand:
  - handbook links: 895 checked, 0 broken
  - ballistics, loudness --check and merge-lang --check: all pass
- `dotnet test`: 877 pass. 885 on 17aa1da; 16 tests removed, 8 added.
- `build.ps1`: 0 warnings.
- `boot-test.ps1 -FailOnError`: errors=0, 25 guns, both self-tests OK.

## In game (AutoShot, 3 rounds; `tools/shapepreview/autoshot/v052-trim-shots.js`, `v052-trim-run.ps1`, MA_FEEDBACK_TRACE=1)
- **BAR rate when hot** (round 2): six 20-round magazines back to back, 120 rounds. Every 10 rounds the harness logged the heat and the measured time between rounds: heat 0.059, then 0.336 after 60 rounds and 0.635 after 120 rounds (the old penalty started at 0.35). The measured interval stayed at 106-111 ms against the gun's 109 ms all the way. The M249 measured 83-87 ms against its 86 ms.
- **Smoke, first person** (`img/v052-trim/bar-hot-smoke-fp.jpg`): the BAR after the 120 rounds, 0.5 s after the last shot (left, the last muzzle smoke) and 1.5 s after (right, thin barrel wisps rising from the muzzle). Log: wisps of strength 0.83 falling to 0.65, first person.
- **Smoke, third person** (`img/v052-trim/smoke-tp.jpg`): left, the BAR after 60 rounds (round 1, smoke strength 0.32); right, the M249 3.5 s after 64 rounds (strength about 0.15). Log: "barrel smoke wisp ... third person". The wisps show up ahead of and above the muzzle, the same place as in the v052-heavy pictures. This is faint at low heat, as designed.
- **Close impacts** (`img/v052-trim/close-impact-reducedflash.jpg`): stone at 2.6 m, normal (left) and with `ReducedFlash` (right). Log: "fragments 3 sparks 2" and "sparks 2 (ReducedFlash: unlit)", with the snap logged both times.
- **Brass**: "brass-ring on rock-granite" and "brass-thud on soil" landings are logged. The M249 burst over stone shows the gate working: 64 voices for 162 cases.
- **Echoes**: walls at 40, 70 and 100 m, own M4A1 shot. Log: `0deg 40 m path 79 m delay 227 ms gain 0.249; 180deg 70 m path 139 m delay 403 ms gain 0.174; 270deg 101 m path 200 m delay 581 ms gain 0.086`.
  - The delay is (path - 0.8 m direct)/343 on top of the 0 ms of the own shot, and every gain is under the 0.5 cap.
  - The two 47 m wall hits merged into the 40 m echo (under 120 ms apart).
  - The Barrett got the same three surfaces with gains 0.302, 0.211 and 0.105.
- No errors or exceptions in the client or server logs. The only one is the known `GuiScreenRunningGame.RenderToPrimary` NullReferenceException that the game throws when the harness closes the window.

## Not verified in game
- Anything that needs a second player: other players' smoke, a remote shot's echo through the distant layer, and the M203 observer view. These are single-client harness limits; unit tests and the code path cover them.
- The sound of the echoes and the brass: AutoShot mutes sound, so only the log lines prove them.

## Remaining issues / for the lead
- **The M249 jams far more often than its jam chance says.** 4 jams in about 190 M249 rounds (the harness log line "gun jammed (server event)" in round 3), while the formula gives 0.0022 per round for a new gun (reliability 0.9): about 0.4 expected. The BAR fired 120 rounds without a jam.
  - The jam roll did not change apart from dropping the heat multiplier, which was 1 below heat 0.35, and these jams happened at heat 0.04 to 0.24. So this is not caused by the trim, but it is worth a look.
  - Round 1 also showed that the harness reloads an empty BAR in place when the next shot holds the trigger; the shot list now gives a fresh magazine instead.
- Dev-only additions:
  - The harness barrel-heat line now prints every 10 rounds, with the measured interval per window (gaps over 1 s left out).
  - A "gun jammed" harness line.
  - The close-impact trace prints the sparks actually shown.
