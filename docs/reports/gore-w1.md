# Gore W1 (FX pipeline) report

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

## MILESTONE 0 READY: AutoShot harness extensions (built, and used for every run below)

Everything the other workstreams need is in `src/Debug/Client/AutoShot.cs` (server half) and `AutoShotRunner.cs` (client), plus `tools/shapepreview/autoshot/make-shotlist.js` (`gore` preset), `run.ps1` (`-BuildTag`) and `prep-settings.js`.

Shot-list keys (per shot, merged over `defaults`):
- `"cmds": ["gore clear", "spawn game:wolf-eurasian-adult-male 6 inert", "setblock modernarsenal:geltarget 0 0 -6"]`: run in order on the server before the shot. A line without a leading slash gets `/mashot ` in front; lines that start with `/` (e.g. `/time set night`) are passed through.
- `"waitMs": N`: wait after the commands. `"afterMs": [150, 700, 2500]`: after the fire frames, capture a frame at each time (ms since the shot; files `<name>_a0150.png` ...). `"waitMs2": N` waits at the end. `"post": [...]`: cleanup commands.
- `"aimAt": "chest" | "head" | 0.0-1.0` (+ optional `"aimEntity": "game:wolf-*"`): after the commands, the camera is turned to the nearest creature (fraction of its selection box height; head = 0.9). This is the reliable way to hit what `spawn` made. `"aim": [dist, heightAboveFeet]` is the older fixed-geometry version; `pitch` is added on top.
- `"hold": seconds`: holds the trigger (full auto) with a frame-time probe; writes `perf <name>: N frames, avg X ms, worst Y ms` to `autoshot.log` and captures `_mid` and `_end`.
- `fire: N` (unchanged): N frames from the trigger pull. `afterMs` also works with `seq` and plain shots.

`/mashot` subcommands (queue lines `/mashot ...`):
- `spawn <entityCode> [dist=6] [inert|passive|normal] [lateral=0]`: in front of the player (horizontal look direction; `cmds` waits 0.4 s so the server has the camera yaw), at the player's feet level, facing the player. Default mode `inert` (every AI task vetoed through the test menu's CreatureModes; the entity is marked with `ma:testspawned`). Works for any entity code, including `modernarsenal:targetdummy`.
- `setblock <code|air> <dx> <dy> <dz>`: relative to the player's block (world axes).
- `kill [dist=6]`: kills the creature nearest to the point `dist` blocks ahead (corpse tests).
- `gore clear`: despawns every harness-spawned creature (also those of earlier runs: they persist in the world), every `*:gib` entity within 120 blocks and removes `ma:wounds` from entities nearby; the client runner also calls `GoreClientServices.Decals.ClearAll()`.

`gore` preset: `node tools/shapepreview/autoshot/make-shotlist.js <list.json> <shotsDir> gore [guns]` (default guns m1911, m4a1, barrett). Env `SHOT_FILTER=<regex>` keeps only matching shot names. Covers drifter, wolf, locust, bear, dummy x 3 guns (chest), headshots, point-blank kills (gun blood), the scope lens, the corpse shot, RPG, drip trail, wall-splat shots, a 4 s M249 dump into 5 wolves with the perf probe, night, cave, and the W4 targets (`steeltarget-south`, `geltarget`, `melontarget`).

Run: `powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath <scratch> -ShotList <list> -BuildTag <tag>`.
- New `-BuildTag` builds into `obj/<tag>` / `bin/<tag>` instead of the shared `visual` dir, so parallel agents do not collide.
- **Fix for everyone running a client in parallel:** `prep-settings.js` now sets `multipleInstances: true` in the scratch settings. Without it a second client (another agent's, or the user's own game) sits forever on the modal "Multiple Instances: the game is already running" dialog (I hit it; another agent's client was stuck on it too).

## CONTRACT CHANGES

None. All additions are in W1's own folder or in files W1 owns. Non-contract notes for the integrator:
- `GoreServerHooks.Active` is evaluated by `ShotGoreContext.Begin` / `ExplosionGoreContext.Begin`; with `GoreEnabled=false` the resolver does no gore work and allocates nothing.
- `VmMeshSet` (ViewModelMeshes.cs) got two additive fields `BodyXyz` / `BodyIdx` + `CaptureBody()` (CPU copy of the body triangles for the gun flecks).
- `Explosion.Do(..., string shooterUid = null, Entity directHit = null)`: the new parameter is appended, existing callers are unchanged; `MAEntityRocket` passes the direct-hit entity (it also reaches the gore context when the direct hit already killed the target: the blast skips dead entities).

## What was done

Files (all new ones under `src/Gore/Fx/`):
- `GoreFxModule.cs`: wiring (`GoreSettings.ServerSource` / `ClientSource` mirror of the flat client fields by `ArsenalClientConfig.Version`), packet handler, `.magore` (`level [0-2]`, `clear`, `stats`, `spray <material>`).
- `ShotGoreContext.cs` (+ `ExplosionGoreContext`): builds `GoreShotContext` / `GoreExplosionContext` for the resolver; corpse pass (dead creatures with a gore material on the pellet rays, up to where the round ended, they never stop it).
- `GoreServer.cs`: routes block hits to `Targets`, entity hits to `Body`, builds ONE `GoreFxPacket` per shot / blast for players within `FxBroadcastRange` (+ the shooter). Works stand-alone: without a body service it estimates exit points from the selection box (`ExitThickness` rule; pistols only through thin parts; a pellet that went on into another entity exits).
- `GoreSprayer.cs`: pooled `SimpleParticleProperties` (droplets, mist, fine mist, glints, sparks, chunks, dust), cone sprays built from many seeded streams, entry / exit / headshot burst / kill cloud / gib burst / stump fountain / corpse hit / drip, debris for non-fluid bodies (splinters, scrap, chips, sparks), the ballistic landing prediction (<= 8 droplets x 30 steps, gravity 12 = particle gravity 1 as measured in `ParticlePoolQuads`) that sticks splat decals (+ now and then a run-down smear) through `GoreClientServices.Decals`. Level Off = one grey puff, Reduced = small dark sprays without exits / bursts / severing, LOD by distance.
- `GoreFxClient.cs`: `IGoreFxClient` (prediction, `Spray` for W3 / W4), packet drawing, observer dedupe (the shooter's predicted entry spray is skipped, same seed everywhere), sounds (material overrides, heavy for big calibres / exits, headshot layer), stump fountains (8 bursts over 1.2 s via `IGoreBodyClient.TryGetStump` or the fallback), pools under fresh corpses.
- `BloodTrails.cs`: 100 ms tick; bleeding (HP < 60 % or hit in the last 3.5 s) drips from a wound point (`IGoreBodyClient.GetWoundPoints` or the remembered hit height), a drip decal about every 0.8 blocks walked, a pool decal that grows over 6 s under a kill.
- `GunFleckRenderer.cs` / `LensFleckRenderer.cs`: blood flecks on the first-person gun (random triangles of the body mesh that face up / back, AfterOIT 0.52, same shader / projection set-up as the muzzle flash, dry darker over 3 s, wiped on reload / inspect / holster / 8 s) and soft smears on the scope lens (Ortho 0.91; the 2x2 `lensflecks.png` cut into 4 small textures, drift down while drying).
- `assets/modernarsenal/config/gore/materials.json` and `calibers.json` (from the architecture doc; added HP / AP variants and `rocket`).
- Edits to shared files (targeted): `ShotResolver.cs`, `Explosion.cs`, `MAEntityRocket.cs`, `FirearmClient.cs` (prediction, observed hits, wipes), `ViewModelMeshes.cs`, `ArsenalConfig.cs` (`Gore` + `Sanitize`), `ClientConfig.cs` / `ClientConfigUi.cs` / `configlib-patches.json` (7 gore fields, clamped, settings rows, ConfigLib entries), `docs/lang-keys-gore-fx.json`.
- Fix outside W1's files (a crash): `Debug/Client/DummyOverlayRenderer.cs` called `GenOrUpdateTextTexture(..., ref s.Tex)` with a null texture, which throws a NullReferenceException in the engine on the FIRST hit on the target dummy (the whole game closed with "Critical error occurred in the following mod"). One line: `s.Tex ??= new LoadedTexture(capi)`.

## Verification

Builds: `dotnet build -c Debug` into `obj/gorew1` / `bin/gorew1`, 0 warnings 0 errors (the other workstreams compiled in the final runs). `validate-json` OK, `validate-refs` 0 errors (64 warnings, none mine), `boot-test.ps1` on the dev zip: `errors=0` ("Gore: magore behaviour added to 423 entity types", "Gore FX server hooks active"). Logs of all runs: no `[ModernArsenal]` Warning from the gore FX.

In-game (AutoShot, scratch data path, 1600x900, own login copy deleted afterwards). Screenshots in `docs/screens/gore/` (contact sheets of crops, 640 px tiles, frames 150 ms after the shot unless noted):
- `w1-m4a1-creatures.jpg`, `w1-barrett-creatures.jpg`, `w1-pistol-creatures.jpg`: drifter (ichor: dark purple spray, cyan glints), wolf and bear (blood), locust (oil: sparks, grey scrap dust), dummy (splinters), headshot on a drifter; pistol / rifle / Barrett differ visibly (pistol small, Barrett exit spray + wall / ground splats).
- `w1-headshots.jpg`: Barrett headshots on a drifter (ichor burst, purple mist cloud that lingers, glints) and a wolf (blood burst, W3 severs the head; ground splats and pool).
- `w1-pointblank-gun-blood.jpg`, `w1-perf-m249-lens-flecks.jpg`, `w1-scope-lens.jpg`: point-blank Barrett kills: blood flecks on the receiver and scope, still there at 3 s (dried darker), smears on the scope lens while aiming, wiped by reload.
- `w1-decals-corpse-trail.jpg`: splats and a pool under the corpse (W2 decals), the corpse shot, a wounded wolf walking away leaving small drip decals, RPG blast (scorch from W2).
- `w1-night-cave.jpg`: sprays and glints at night and in the cave (particles are lit by the world; the glints are emissive).
- `w1-levels-full-reduced-off-cap-legacy.jpg`: rows Full, GoreLevel 1, GoreLevel 0, server `MaxGoreLevel` 1 (client 2: capped to Reduced), server `GoreEnabled=false` (the old small blood puff only).
- `w1-observer-vs-shooter.jpg`: top row the shooter (prediction + packet), bottom row the same shots seen as a second client (`MA_GORE_OBSERVER=1`: no prediction, everything from the packet): same sprays (same seed), no double entry spray.

Perf (M249, 4 s held trigger into 5 wolves at 8 blocks, the gun jammed after ~24 rounds): 240 frames, avg 16.6 ms (the 60 fps cap), worst 22.2 ms; the same without targets: avg 16.7 ms, worst 22.8 ms. Particle budget per rifle body hit about 70-90 (entry ~40, exit ~80), headshot about 140.

Iteration notes (what changed because of the screenshots): particle `size` 1 is only about 0.35 blocks (all sizes tripled); the soft mist quads are square blocks, so mist is now many small low-alpha quads instead of a few big ones; the cyan glints were pale squares (now tiny); gun flecks were invisible dots (2.5x bigger, 8-13 of them); the lens tint was orange (now deep red); wood / scrap debris doubled; fast thin "jet" streams added to exits so the wall behind the target gets splats.

## Open issues / notes for the integrator

- **LoadSounds exception** in every client run, `Exception in async LoadSounds thread: NullReferenceException in csogg.Page.serialno` (the game continues). One of the shipped `.ogg` files cannot be parsed by the engine's decoder although `ffmpeg` decodes all 40 files in `sounds/gore`; probably a gore sound from W4 (or another new one). Please bisect.
- Reduced level is intentionally small (a few dark dots, wounds only); consider a slightly bigger Reduced spray if the user wants more feedback there.
- Not verified: a real two-client multiplayer session (the observer path was simulated with `MA_GORE_OBSERVER=1`, dev-harness only), a dedicated server with a client, `GoreLevel` live switching from the settings dialog (the config path was tested through the JSON file).
- The harness crashes at window close with a vanilla `GuiScreenRunningGame.RenderToPrimary` NullReferenceException after "Exiting game now" (not from the mod; the world was already saved).
- The Barrett misses now and then at 9.5 blocks (spread); `gore ctx: entities 0` in the server log (dev-harness line, only when `MA_AUTOSHOT` is set) shows it.

## In-game checklist (for the user)

1. Singleplayer, creative world: `/arsenal menu` (or F8) spawn a drifter, a wolf, a locust, a bear and the dummy; shoot each with the 1911, M4A1 and Barrett: three materials (blood red, drifter dark purple with cyan glints, locust black with orange sparks), the dummy throws splinters; exits only on thin bodies for the 1911, always for the Barrett.
2. Headshot a drifter and a wolf with the Barrett or M40A3: burst, fountain, mist cloud, head flies off (W3).
3. Kill something from under 2.5 blocks (Barrett / M40A3 / M4A1 on a small animal): blood flecks on your gun and, while scoped, smears on the lens; reload (R) or inspect (the inspect key) wipes the gun.
4. Hurt a wolf and let it run: drips and drip decals behind it; a kill leaves a growing pool.
5. Fire an RPG at a group: blood bursts around the blast (W2 scorch, W3 gibs).
6. Settings (`.maconfig`, the dialog or ConfigLib): `GoreLevel` 0 / 1 / 2, `BloodOnGun`, `MaxDecalsClient`, `DecalLifetimeClient`, `GoreLodDistance`, `ShowWoundsOnPlayers`, `BulletHoles`; `.magore level 0` / `1` / `2` switches the level, `.magore stats`, `.magore clear`, `.magore spray ichor`.
7. `ModConfig/modernarsenal.json` -> `Gore`: `GoreEnabled false` restores the old small blood particles exactly; `MaxGoreLevel 1` caps every client to Reduced.
8. Multiplayer (two clients): the second player sees the same sprays (same seed) and no doubled entry spray on the shooter's screen; `PlayerWounds` / `ShowWoundsOnPlayers` control wounds on players (players are never dismembered).
9. A 30-round M249 dump into several animals: frame time stays flat; the decal cap (200) removes the oldest splats first (W2).
