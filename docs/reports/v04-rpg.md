# v0.4 workstream "rpg": PG-7V round, RPG-7 reload, rocket trail

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

User report: the reload showed only the tip of the rocket, and the smoke / burn trail did not match the flying rocket.

## Root causes found

| Symptom | Cause |
|---|---|
| Reload showed only the tip | The launcher shape only modelled the part of the round that sticks out of the muzzle (`warhead_*`, 10.8 u). The view-model part `warhead` (all `warhead*` elements) is what the reload animates, so the hand carried a floating warhead that slid in 2 u. There was no booster or motor anywhere in the launcher. |
| Trail off the rocket (1) | Particles were spawned in `OnGameTick` from `Pos`. On the client, `Pos` jumps to the newest server position when a packet arrives. The `interpolateposition` behaviour then moves it back between the last two snapshots every render frame (`EntityBehaviorInterpolatePosition.OnRenderFrame`, Before stage), so the drawn rocket is 1 to 2 snapshots (2 to 4 blocks at 32 b/s) behind the tick-time position. The trail was laid ahead of, or beside, the drawn rocket, in irregular jumps. |
| Trail off the rocket (2) | The entity shape was centred on shape (0, 0, 0). `EntityShapeRenderer` pivots a shape on (8, Y2/2·16, 8), so the drawn rocket sat about 0.7 blocks off the entity position, in a direction that changed with yaw. It was also drawn twice its real length (the shape is 30.4 u at entity scale 16 u per block, so 1.9 blocks). |
| Rocket not pointing along its path | The rocket was aimed with `Pos.Pitch`. The renderer applies Pitch about the WORLD X axis after the yaw, so the nose only tilted correctly when flying along ±Z. Vanilla arrows use Yaw + Roll (`EntityProjectile.SetRotation`). |

These findings come from decompiling VS 1.22.7 with `ilspycmd`: `EntityShapeRenderer.loadModelMatrix`, `EntityBehaviorInterpolatePosition` and `ParticlePoolQuads`. One extra fact from `ParticlePoolQuads`: the engine multiplies every particle's `LifeLength` by 5.

## What changed

### Model (one shared profile)
- `tools/modelgen/pg7.js` (new) defines one PG-7V profile, in mm from the nose:
  - 950 mm overall
  - nose: a piezo fuse tip, the fuse head and a stepped ogive
  - an 85 mm warhead body with seams and a stencil band, then a rear cone
  - a sustainer nozzle ring, the motor (Ø38 mm) and the paper-cased PG-7P booster (Ø40 mm) with its joint ring and band
  - the tail tube, the fin hinge, the tracer, and 4 fins
  - `MUZZLE_AT` = 347 mm: when loaded, only the warhead and part of the nozzle ring are outside the muzzle

  Each consumer uses it as follows:
  - **Launcher** (`tools/modelgen/gen-b.js`): the whole round is built from the profile, every element `warhead_*`. The booster, motor and fins sit inside the tube, so they are invisible when loaded, and the view-model part `warhead` now carries the full round. The parts inside the tube are inset 0.02 u, so no face is coplanar with a launcher face (zfight). The muzzle mount point moved 40.8 → 41.5 (the new tip).
  - **Item** `item/ammo/rocket` (`tools/modelgen-misc.js`): the full round with folded fins, at the same 30.4 u extent as before.
  - **Entity** `entity/rocket`: the flight body. The booster has burnt off, which exposes the tail tube, and the fins are open. It is at true size (0.95 blocks), with the nose on +X, centred on the renderer pivot (8, 1.6, 8).
- Regenerated assets:
  - the rpg7 detail atlas, its camo and rust variants
  - item transforms (rpg7, ammo-rocket)
  - `entities/rocket.json` textures
  - `docs/transforms-misc.json` (rocket entry only)

### Reload (`config/viewmodel.json`, clip `rpg-reload` only, plus the 2 changed numbers of the rpg7 `warhead` anchor)
The timing is normalised and scaled to the server reload time, so gameplay timing is unchanged.

| Clip time | What happens |
|---|---|
| 0 – 0.16 | The launcher is pulled back, turned muzzle-in and tilted up. |
| 0.13 – 0.38 | The left hand grips the round on the motor, below the screen, and brings it up booster first until it is in line just in front of the muzzle. |
| 0.38 – 0.50 | The hand slides the round in to half. |
| 0.50 – 0.57 | The hand opens and regrips the warhead. |
| 0.57 – 0.70 | The hand seats the round. The `load` sound plays at 0.69. |

The hand then releases and returns, and the launcher comes back to hip. The full round (warhead, motor, booster, fins) is visible until it disappears into the tube.

### Flight (`ModernArsenal/src/Explosives/`)
- `RocketTrail.cs` (new):
  - `RocketGeometry` is pure math: the orientation from the velocity (yaw + roll, pitch 0), and the drawn nose direction.
  - `RocketTrail` is one client `IRenderer` per rocket, in the Opaque stage, so it runs after the interpolation has moved `Pos` for the frame. Every render frame it computes the nozzle from the DRAWN position and orientation (pivot − nose × 0.475).
  - It lays smoke puffs every 0.3 blocks along the nozzle's path since the last frame, so the density is the same at any fps and speed. There are at most 12 puffs per frame, and a jump of more than 6 blocks restarts the trail.
  - It puts the motor flame and a hot core on the nozzle with the rocket's velocity, so they stay attached between particle ticks.
- `MAEntityRocket.cs`:
  - The server orientation uses Yaw + Roll.
  - `CanSwivel => false`.
  - The client tick now only drives the looping sound.
  - The trail renderer is registered in `Initialize` (client) and unregistered on despawn.
- `ExplosivesApi.cs`: the spawn orientation uses the same `RocketGeometry` (Yaw + Roll).
- Budget: about 107 smoke puffs/s per rocket (the old code spawned 3 to 5 particles per tick), each living about 4.5 s, plus 3 to 4 flame and core particles per frame that last about 80 ms.

### Tests and docs
- `tests/ModernArsenal.Tests/RocketGeometryTests.cs`: the nose follows the velocity in 7 directions, and a zero vector is rejected.
- `docs/reports/viewmodel.md`: the description of the `rpg-reload` clip is updated.

## Verification
- **Build:** 0 errors and 0 warnings. Unit tests: 76/76.
- **Validators:**
  - validate-json OK
  - validate-refs: 0 errors. It adds 2 warnings of the existing "texture declared but unused" kind (`rpg`, `card`), because swatched materials are declared like `warhead` already was.
  - validate-completeness: 0 errors
  - lang-coverage OK, check-guide-links OK
  - zfight: 0
- **Boot test:** `errors=0`.
- **Offline view-model emulator** (`viewmodel-emu.js arms rpg7`): used to block out the reload before going in game.
- **AutoShot** (2 runs, lock taken and released). The screenshots are in `docs/screens/v04-rpg/`:
  - `rpg7-reload-strip.jpg`: 13 frames of the empty reload. The full round comes up, lines up and slides in.
  - `rpg7-reload-t36-booster-in.jpg`: the booster entering the muzzle, with the motor and warhead in hand.
  - `rpg7-reload-t60-regrip.jpg`: the regrip on the warhead.
  - `rpg7-loaded-hip.jpg`, `rpg7-loaded-tp.jpg` and `rpg7-empty.jpg`: loaded and empty states. The empty mesh drops the whole round.
  - `rocket-flight-trail-side.jpg` and `rocket-flight-trail-closeup.jpg`: third-person views of a rocket in flight. The smoke comes out of the tail, the flame sits on the fins and tracer, and the nose points along the trail.
  - `rocket-icon.jpg`: the hotbar icon (the full round).
  - `rocket-item-preview.png` and `rocket-entity-preview.png`: orthographic previews of the item and entity shapes.

## Known limits
- The third-person reload animation (`ma-reload-rpg`, a player animation) still does not show a separate rocket. In third person, the loaded or empty state switches through `EmptyLauncherMesh` as before.
- In the launcher, the booster and motor are drawn at Ø31 mm instead of Ø38 to 40 mm, because the gen-b 0.25 u grid has to fit them inside the tube (outer Ø47 mm). This only shows during the reload, at view-model scale.
- The folded fins in the launcher are a single fin block (the grid cannot draw 4 mm plates). The item shape has real folded fin plates.
- The smoke puffs are VS's square quad particles, like every other smoke in the mod.
- The real PG-7V's sustainer exhausts through a nozzle ring just behind the warhead. As the brief asked, the visible flame and trail come from the tail (where the tracer sits), which is what players expect to see.
- The AutoShot harness could not take a free spectator camera, so the flight shots are third-person side views. The trail logic is distance-based, so its density does not depend on the frame rate. A real low-fps run was not captured.
- `derive-transforms.js --write` also rewrites other misc items' ground scales and other guns' mount points. That output differs from the committed tree and is outside this scope, so only the rpg7 and rocket results were kept.

## Taste decisions to revisit
- Reload pose: the launcher is pulled back 12 cm, turned 32° in and tilted 16° up, and there is a two-stage push with a regrip. A single push is not possible, because an arm cannot reach a warhead 0.6 m beyond the muzzle.
- Booster colour: cardboard tan, to make it read clearly against the olive motor. A real PG-7P can also be olive.
- Opened fins: 4 plates, 112 mm span, in a + layout.
- Trail look: smoke spacing 0.3 blocks, size 0.9 to 1.4 growing ×2.6, about 4.5 s life, and a short flame tongue (0.85 × the rocket speed).
- The rocket's hotbar icon keeps the old side view. It is a long, thin round, so it reads as a thin line like the long guns.
