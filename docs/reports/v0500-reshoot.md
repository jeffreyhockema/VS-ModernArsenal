# v0.500.0-pre.1 re-take: long range, penetration, blast debris

Three weak gallery images were re-taken in the same fixed-seed world (seed 421337, `tools/moddb`). The same file names are kept, and
`docs/moddb-description.html` is untouched.

## Images replaced (`docs/moddb/img/`)

| File | Source (`%TEMP%\ma-shots\out\`) | Caption |
|---|---|---|
| `02-long-range.jpg` | `rs2/ls_g_barrett.png` | Through the Barrett's scope from the mesa top: a brown bear and two elk on open grass about 250 m below, with the **200 m** zero readout by the ammo counter. No leaves in the picture. |
| `04-penetration.jpg` | `rs4/xb_v5.png` | Over-penetration: three .50 BMG rounds through an oak plank wall. The entry holes are in the planks, and the rounds' holes are in the target dummy's board behind it. |
| `12-blast-debris.jpg` | `rs3/rz_s_a0560.png` | An RPG-7 rocket hitting a plank shed, about 0.5 s after impact: the front wall is blown open and plank chunks fly through the air, with a moderate smoke cloud (no big flat smoke square). |

`picks.json` holds the new sources and crops. `finish.js --only ...` wrote the images as progressive JPEGs, 1280 wide, 124-184 KB.

Not replaced:
- `09-gun-racks.jpg`: two attempts were made, on a west-facing wall in the low sun and with lanterns (rs1 `rk_*`, rs3 `rs_*`). Neither was clearly better than the current image.
- `03-tracers.jpg`: night bursts were shot (rs1 `tn_*`). The tracer still reads as a thin line, so a stronger tracer would need a renderer change.

## The "no holes on the target dummy" bug

**Root cause.** The dummy's shape faced the wrong way.
- Its target board and face were on the north/south (Z) faces.
- VS entity shapes face local -X. The renderer and `BodyMath` turn the model by the yaw plus 90 degrees.
- So a dummy spawned "facing" the player (test menu or AutoShot: `yaw = atan2(dx, dz)`) actually showed that player its flank.
- Rounds fired from the spawner's position struck the arm or the side of the torso. The wounds were placed and drawn correctly there, but nobody looking at the board could see them.

**Proof from the logs.**
- A diagnostic log on the server showed the wound on `arm_l`, west face.
- The screenshot showed the dummy's arm turned towards the shooter, with the hole on it.

**The penetration path was not at fault.**
- Through planks or glass, the server logged `1 block penetration, 1 body hit` and `wounds +1` for every aimed shot.
- The earlier misses came from hip fire. The Barrett has about 12 degrees of spread and the M4 about 3.5, so most of those rounds never touched the dummy.

**Fix.**
- `tools/testmenu/gen-dummy.js` now puts the board and the face on the west/east faces and the arms on north/south. `targetdummy.json` (the shape) was regenerated; the textures are unchanged.
- Verified in game: the dummy faces the player it was spawned for, and all three .50 BMG rounds fired through the planks left holes on the board (server: torso face 3 = west).
- A first try with `rotateY: 90` in the entity JSON was dropped. `BodyMath` applies it, but the renderer does not, so server and client disagreed.

**Tests.** `tests/ModernArsenal.Tests/WallThenBodyTests.cs`:
- A flight through a one-block plank wall into a body behind it: .50 BMG and 5.56 strike the body after the exit (penetration index 0); 9 mm stops in the wall.
- The dummy's board (local -X, `#target`) faces the player it is spawned for, for four directions.

## Other changes

- **Softer rocket smoke** (the "square smoke" issue):
  - `Explosives/RocketTrail.cs`: the trail smoke uses many small faint puffs (size 0.35-0.6, alpha 75, slower growth) instead of a few big opaque ones. The old puffs grew to about 1.4 blocks and stacked into flat white squares along the flight path and over the impact.
  - `Explosives/BlastDebrisFx.cs`: the blast dust follows the same idea: 3 small quads, alpha 110.
  - Vanilla `CreateExplosion` still spawns its own smoke quads; they are smaller and are the remaining squares in `12`.
- **Dev-only logging** (AutoShot harness only):
  - `GoreServer` adds the number of wounds placed to its "gore shot" line.
  - `BodyServer` logs a hit that found no surface.
- **`tools/moddb/run-shots.ps1 -TrackingRange <chunks>`**:
  - Sets `DefaultEntityTrackingRange` in the scratch data path's `servermagicnumbers.json` for one run, then restores it.
  - Vanilla is 4 chunks (128 blocks), so creatures 200+ m away were never sent to the client. This is why the earlier deer never appeared.
  - The long-range shots use 10. Nothing outside the scratch data path is touched.
- **`tools/moddb/shots.js`**: new sets `reshoot1` .. `reshoot4`.

## Verification

- Release build: 0 warnings, 0 errors.
- Unit tests: 225 passed.
- `validate-json`, `validate-refs` and `validate-completeness`: 0 errors. The warnings are pre-existing.
- `boot-test.ps1 -FailOnError`: `errors=0`.
- In game:
  - 4 runs plus 2 short diagnostic runs, each under `%TEMP%\ma-autoshot.lock` with `-Cleanup`.
  - Shot folders: `%TEMP%\ma-shots\out\rs1..rs4`, `diag`, `diag2`.

## Known limits and taste calls

- **02**: The animals are small, about 50 px tall at 1280 wide.
  - That is the Barrett's real 8x scope at about 250 m. The image is not zoomed beyond the crop.
  - The bear stands partly in front of one elk.
  - In a later take (rs4) the animals are spread out, but a stray white crosshair "+" shows in the scope centre, and one elk lies down. So rs2 was kept.
- **12**: A few small square puffs from vanilla explosion smoke remain. The sky at the upper right has a pale haze band.
- **Dummy orientation**: Dummies already placed in worlds now show their board where their flank used to be. Older shot lists that framed the dummy from the side (for example `tools/gore/make-shots-w4.js`) may need new angles.
