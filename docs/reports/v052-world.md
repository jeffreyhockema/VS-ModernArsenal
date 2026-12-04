# v052-world: the world reacts

> **Note (2026-12-03, user decision, branch v052-trim):** the bird flush (particle birds, bird sounds, the `BirdFlush` setting) was removed before release; a bird or wildlife mod can listen to the server event `modernarsenal:noise`. Muzzle blast, far bullet holes and terrain echoes stay (echo timing, gain cap and selection fixed in v052-trim). This report is kept as history; see docs/reports/v052-trim.md.

Branch `v052-world` (from v051-integration 049257d). Four client-side features, each with a setting in the Feedback tab (default on):
`BirdFlush`, `MuzzleBlastDust`, `TerrainEchoes`, plus a fix for far bullet holes (no setting, it is a bug fix).

## What was built

| Piece | Where |
| --- | --- |
| Pure rules (bird gates, flock size, blast power and proximity, echo planning, gains, delays, budgets) | `ModernArsenal/src/WorldFx/WorldFxRules.cs` |
| Hub, all calls wrapped in `SafeRun.Guard` | `WorldFxClient.cs` |
| Bird flush | `BirdFlush.cs` |
| Muzzle blast on the ground and RPG-7 ground backblast | `MuzzleBlast.cs` |
| Terrain echoes | `TerrainEchoes.cs` |
| Far holes | `Gore/Shared/GoreConfig.cs` (`HoleDistance`), `Gore/Decals/GoreDecals.cs`, `DecalRenderer.cs`, `ImpactFx.cs`, `shaders/madecal.vsh` |
| Sounds | `tools/soundgen/gen-world.js` (bird flutter and alarm synthesized; echo layers derived from the loudness masters), loudness classes in `tools/soundsrc/loudness.js`, `SoundTestCatalog` test `worldfx`, credits |
| Tests | `tests/ModernArsenal.Tests/WorldFxTests.cs` (18 tests) |
| Proof harness | `tools/shapepreview/autoshot/v052-world-shots.js`, `v052-world-run.ps1` |

Hooks: `FirearmClient` (own shot, `OnShotFx`, both backblast sites, own-shot hearing), `HearingClient.OnGunSound` (remote shots heard). No new packet: everything is seeded from data the shot packets already carry. Debug lines are behind `ShotFeedback.Trace` (`MA_FEEDBACK_TRACE=1`): "bird flush:", "bird sound:", "muzzle blast:", "backblast on the ground:", "echoes:", "echo voice:", "decal added:".

### Bird flush
The game has no bird entities (1.22.7 only has the chicken), so it is a particle effect: up to 12 dark quads (36 simulated at most) that beat between a wide and a narrow size at 25 Hz, fly off and fade, with a wing-flutter sound at +150 ms and an alarm call at about +380 ms.
- Probes 144 seeded columns within 24 m of the shot via the rain map and looks for leaves at the top of each column. Fewer than 3 leaf hits means no flush.
- Chance `0.25 + 0.55 * loudness` (below 1 always), never when daylight is under 0.4, rainfall over 0.1, or the shooter is deep underground. Seed is from the shot position (3 m cell) and an 8 s time bucket, so every client rolls the same dice with no packet.
- Cooldown 4 min per 16 m cell, and the nine neighbouring cells are checked too (found in the first in-game round: the flush point moves between shots, so the same crown flushed twice).

### Muzzle blast on the ground
Two 1.2 m probes (down and along the barrel). Material picks dust (soil), snow, grass or leaf bits, sand, rock chips or water spray with droplet rings. Power by gun class (.22 0.12, pistol 0.28, SMG 0.32, rifle 0.55, shotgun 0.65, sniper 0.7, LMG 0.9, .50 and RPG 1.0, 40 mm 0.35), suppressed times 0.33. Count `(2 + 20 * power) * proximity`, proximity 1 at the surface falling to 0.35 at 1.2 m. The RPG-7 adds a cloud 2.6 m behind and below the launch point, only when the ground is there. Soft smoke is used where available, else quad particles.

### Far bullet holes (root cause)
Three limits stacked: `GoreLodDistance` (64 m default) gated `GoreDecals.AddInner`; `ImpactFx.BulletImpact` returned early above a fixed 160 m, skipping the hole and the debris; and the decal shader faded every decal at the same `lodDist`. Holes are now limited by the client's view distance, capped at 640 m (`GoreSettings.HoleDistance`), with a separate shader uniform `holeLodDist`. Debris keeps its 160 m cap. Beyond the loaded terrain an unloaded block is air on the client, so view distance is the real limit; FAQ and README updated.

### Terrain echoes
A cached fan of 12 rays from the listener (30 degree steps, pitch 3 and 8 degrees alternating, 1 m steps to 300 m). A hit is scored as a wall by a plus/minus 3 and 6 m patch test (flat wall 1.0, a lone trunk 0.0), foliage hits count half. Per shot up to 3 echoes, each at path = shot-to-surface plus surface-to-listener, delay = path / 343 m/s (max 2.5 s, at least 120 ms apart, at least 20 m extra path), gain `0.7 / (1 + path/60) * wall^1.5`, below 0.035 dropped. Pitch is lowered with distance. Surface-played, no rolloff (gain precomputed). Forest (3 or more foliage rays within 80 m) gives one diffuse tail. Nothing when `EnclosureScore` says enclosed (the cave reverb test) and nothing on an open plain. Suppressed shots scale by 0.2, so they almost never echo. Budget: token bucket of 24 rays/s (a fan costs 12), rescan after 6 m of movement or 20 s, 8 voices, 280 ms between echo sets. The sound files are mono, filtered and quieter copies of the distant layer (`sounds/world/echo-pistol|rifle|heavy`).

## Evidence (4 in-game rounds used; client log lines come from the real game)

Images in `docs/reports/img/v052-world/`.
- Bird flush: `bird_flush_0600ms.jpg`, `bird_flush_1500ms.jpg` (dark specks leaving the crown). Log: "bird flush: 7 birds ... 9 of 144 probes in leaves, 14 m from the shot", wing flutter and alarm lines, and no second flush from the same canopy (cooldown). The teal band in the pictures is leftover water from the staged scene.
- Ground blast: `blast_soil_barrett.jpg`, `blast_snow_m4a1.jpg`, `blast_water_m249.jpg`. Log: "Dust soil-medium-normal at 0.25 m, power 1.00, 19 particles", ".22 at 0.35 m 4 particles", suppressed M4 at power 0.18, Snow 10 particles, Water 18 and 13.
- RPG backblast: `rpg_backblast_soil.jpg` (cloud and clods behind the shooter), `rpg_backblast_snow.jpg` (only small specks, see issues). Log: "backblast on the ground: Dust soil-medium-normal 1.75 m below the launch point".
- Far hole: log "decal added: BulletHole hole-stone at 512120, 44, 511700 south" fired from 300 m (z 512000), with default gore LOD. `hole_300m_view.jpg` shows the target wall, the decal is not distinguishable in that framing.
- Echoes (log only): open plain "0 of 12 rays hit, 0 echo(es)"; forest ring "12 of 12 rays hit ... 1 echo(es): diffuse forest tail path 49 m delay 142 ms gain 0.140"; valley (walls at 80 m east and 150 m west) "2 echo(es): surface 0deg 80 m path 159 m delay 463 ms gain 0.192; surface 180deg 150 m path 299 m delay 871 ms gain 0.117"; .22/pistol the same with lower gains (0.125 and 0.076); suppressed rifle "0 echo(es)"; cave "none, the listener is enclosed (score 0.46)". "echo voice: ... -> started" confirms the sound source is created.

## Not verified in game
- Audio: the harness mutes sound, so the echo, flutter and alarm sounds were checked only by log lines and the loudness ladder, not by ear. The mono echo files are untuned.
- Far hole visibility: a hole at 300 m is about a pixel; the decal-added log is the proof, no screenshot shows it clearly.
- The harness cannot crouch the real player, so the near-ground blast was staged with a one block step in front of the shooter.
- Multiplayer: remote shots go through the same hooks but were not tested with a second client.
- The 240 m north wall was not hit by the fixed fan azimuths in the valley staging (only the 80 and 150 m walls).

## Remaining issues
- Birds are small dark quads, readable against sky but tiny from far; snow blast and snow backblast clouds are faint (white on white).
- Third-person blast shots mostly show the shooter; the cloud is small for the .22 by design.
- Lang: the two sound test keys are untranslated, like the other sound test keys; missing keys 225 against 223 on base.
