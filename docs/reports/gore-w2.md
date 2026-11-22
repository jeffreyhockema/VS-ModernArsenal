# Gore W2: decal system (report)

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

## CONTRACT CHANGES

None. Nothing under `src/Gore/Shared/` or `GoreModule.cs` was edited.

Two integration notes that are not contract changes:

- **Scorch marks travel on W2's own channel.** `GoreFxPacket(Cause = Explosion)` is only sent when creatures were hit, and W1's client does not call `IGoreDecals.OnExplosion`. So `GoreDecalModule` adds a second listener with `+=` to the existing multicast delegate `GoreServerHooks.ExplosionHandler` (W1's handler stays first). It sends a tiny `DecalScorchPacket` on its own channel `modernarsenal-decals` to players within 128 blocks, and the client calls `OnExplosion`. If the integrator prefers to route this through W1, delete `DecalNet.cs` and call `GoreClientServices.Decals.OnExplosion(origin, radius, seed)` from W1's explosion path.
- **Tolerance for W1's predicted landing points.** The droplet raycasts sometimes report the side face of a ground block that is covered by its neighbour. In the harness logs these were mostly side faces of the ground just below the surface. When the requested face is covered, `AddBlockDecal` now snaps to the nearest exposed full-block face within 0.3 blocks of the point instead of refusing the decal.

## What was built (all in `src/Gore/Decals/` + `assets/modernarsenal/shaders/madecal.*`)

| File | Role |
|---|---|
| `GoreDecalModule.cs` | Client wiring. It registers the renderer (wrapped in `SafeRun`), the shader + `ReloadShader`, `BlockChanged` (removes the pieces on a changed block), `LeaveWorld`, the `.madecals` command and the scorch channel, and sets `GoreClientServices.Decals`. It also watches the settings: gore level Off removes fluid decals, `BulletHoles` off removes holes and scorch. |
| `GoreDecals.cs` | `IGoreDecals`. Validation, gates, timing (lifetime: holes ×2, scorch ×3; Reduced level: fluids ×0.5 and darker), variant from the seed, the landing-point snap, and attached decals. Every public method is guarded. |
| `DecalClipper.cs` | Placement. Finds the collision-box face under the point (slabs, stairs, snow layers), builds the quad in the face plane (size, rotation, stretch along `StretchDir`: the texture's +u is the stretch direction, as W4's smears expect), and clips it with Sutherland–Hodgman against every coplanar, exposed box face of the block and its neighbours (up to ±3 blocks, 25 pieces). Nothing wraps around an edge onto a perpendicular face, so no texel is ever stretched. A face is exposed when the block in front is not solid on that side (glass and ice do not cover it) and is not a liquid. |
| `BlockDecal.cs`, `BlockDecalStore.cs` | Pooled decals, oldest first, plus ONE static mesh. The mesh is rebuilt at most once per frame, and only after an add, a remove, expiry, a light change or an origin re-base. Pieces count against `GoreSettings.MaxDecals` (oldest removed first; lowering the cap at runtime trims it). Smooth per-vertex light: the bilinear mix of the four face-corner averages of `GetLightRGBsAsInt` in front of the face, like the block's own smooth lighting, refreshed round-robin 8 decals per frame. The origin is re-based when the camera moves more than 256 blocks. |
| `AttachedDecalStore.cs` | Moving decals (W3 wounds, the dummy, W4 plate marks): 512 slots with generation-tagged handles, one preallocated dynamic mesh refilled every frame (4 vertices per decal), distance + frustum culling per anchor, light per anchor every 250 ms. |
| `DecalMesh.cs` | The preallocated GPU mesh (see the note on `AllocateEmptyMesh` below). |
| `DecalRenderer.cs` | AfterOIT at order 0.45, one draw for the static mesh and one for the dynamic mesh. Alpha blended, depth tested, no depth writes (stacked decals never fight each other; newer ones draw on top). Shader load / reload and the fallback (below). |
| `ImpactFx.cs` | `OnBulletImpact`: the hole decal (size by calibre × the material's `holeScale` × 0.85–1.15, random rotation, stretched into a skid at grazing angles) plus particles per `GoreBlockSurface.Particles`: stone chips + fine chips + dust, wood splinters (3–4 cubes in a line with identical velocity, so they fly as a stick), dirt clods + brown dust, metal sparks (glowing, bouncing) + a tiny flash, glass/ice shards with a glint, snow, leaves, dust. Counts scale with calibre and distance. `OnExplosion`: 14 raycasts from the centre (down first); the nearest surfaces get a scorch, smaller and fainter further out, up to 9 marks. |
| `DecalNet.cs` | The scorch packet (above). |
| `DecalAtlas.cs` | Loads W4's `textures/gore/decalatlas.png` with mipmaps and linear magnification (`GetOrLoadTexture` gives neither), plus the index. If W4's files are missing, it builds a procedural placeholder atlas in memory. |
| `DecalCommands.cs` | `.madecals count | stats | clear | test [set] | impact [caliber] [n] | scorch [radius] | attach [set] | fill [n] | reloadshaders`, plus `TestEntityAnchor` (a point on an entity that follows its position and body yaw). |
| `FrustumPlanes.cs` | Camera-relative frustum planes for culling the attached decals. |

### Shader `madecal`

- The structure follows vanilla `chunkopaque`/`decals`: `applyLight` from the per-vertex block light + sun, the SAME normal (`nb`) and shadow-map shading as the block underneath (`calcShadowMapCoords` / `getBrightnessFromShadowMap`), `getFogLevel` + `applyFog` + fog spheres, and `outGlow = (0, 0, 0, a)`.
- Fades: a 35 ms fade-in, then life fades from 75 % to 100 %, plus a distance fade over the last 20 % of `GoreSettings.LodDistance`. Fully faded quads are moved out of the clip volume, so they cost no fill.
- Growth: pools grow from 30 % over `GrowSeconds`. Splats and drips get a 60 ms "landing" spread from 60 %.
- Anti z-fight: the decal sits 0.0025 above the face. In addition, the shader pulls each vertex towards the camera ALONG THE VIEW RAY by `pullBase + pullScale × distance`. That changes only the depth, never the screen position (no swimming), and it scales with distance, so there is no z-fight at 32+ blocks. Attached decals use a larger pull.
- Fluids are wet when fresh: a tight sun highlight (shadowed like the surface), a faint view-angle sheen and a slightly glossier colour, strongest where the film is thick (texture alpha). They then dry over about 45 % of their life (pools 70 %): darker, browner, thin edges fade a little.
- Fallback: if the shader fails to load or compile, ONE Warning is logged ("bullet holes, splats and scorch marks are disabled (impact particles still work)"), decals stay off, and nothing crashes. A later successful shader reload turns them back on. The engine logs its own compile error as well; that cannot be suppressed.

### Things worth knowing (verified in game)

- **`IRenderAPI.AllocateEmptyMesh` returns an SSBO chunk mesh** whenever the GPU supports SSBOs (`RenderAPIBase`: `useSSBOs && customInts == null`). A custom vertex format then draws nothing. `DecalMesh` instead uploads a zeroed full-capacity `MeshData` once with `UploadMesh` and then `UpdateMesh`es a prefix of it.
- `fade` cannot be used as a varying name: `noise3d.ash` (pulled in by `fogandlight.fsh`) defines a function `fade`. The first compile failed on exactly this, which incidentally exercised the fallback: one Warning, the game ran on, impact particles kept working.
- `lightPosition` is not unit length; normalise it before using it for highlights.
- AutoShot sets the camera through `capi.Input.MousePitch`. `Entity.Pos.Pitch` (and with it `CurrentBlockSelection` right after a teleport) can disagree with the rendered view. The dev commands therefore raycast along the camera matrix's forward vector.

## Verification

- **Build** (separate dirs `obj/gorew2`, `bin/gorew2`, deleted afterwards): 0 warnings, 0 errors.
- **Validators:** `validate-json` OK. `validate-refs`: 0 errors (64 warnings, none about W2 files).
- **Boot test** (headless server, zip of the current tree): `errors=0`. The log shows the W3 injector and the W1 hooks; nothing from W2 server-side besides the scorch listener.
- **In game**, real client via AutoShot (W1's milestone-0 harness), own data path `scratchpad/vsclient-w2` (the `clientsettings.json` copy was deleted afterwards with `run.ps1 -Cleanup`). Eight runs, about 600 captures. The final runs used the full tree (W1 + W3 + W4 in), from a scratch snapshot so the other workstreams' half-written files could not break the build. What was checked:
  - **Real gunfire** (M4A1, M1911, Barrett, R870, RPG-7) on a test wall of granite, oak planks, soil, riveted iron, glass, cobblestone and a cobblestone slab. Holes appear on every material, with the material's particles. The slab top gets holes at the right height (collision-box face). Holes on block edges continue onto the neighbour; since the last round, only onto a neighbour of the same material.
  - **Blood through creatures** (Barrett through wolves and a drifter): W1's predicted splats land on the ground and wall, plus run-down smears and a growing pool under the corpse. After 30 s the pool and splats have dried dark (`w2-gameplay-corpse-pool-dried.jpg`).
  - **Every atlas set** stamped on dirt, metal and glass (`.madecals test`): crisp, alpha-blended edges, no gutter bleeding. Smears run in `StretchDir`.
  - **Wet → dried:** the same 8 blood splats fresh and after 30 s (`w2-splats-wet-then-dried.jpg`). Splats crossing plank seams and block borders are seamless.
  - **Lighting:** day, dusk (`w2-dusk.jpg`), midnight (decals as dark as the wall), and a closed granite cave lit only by one torch (`w2-cave-torchlight.jpg`). That shot caught a real bug: `GetLightRGBsAsInt` packs `a<<24 | b<<16 | g<<8 | r`, and reading it as ARGB turned warm torchlight blue. Fixed and re-verified.
  - **Distance:** 17 and 33 blocks (`w2-far-17-blocks.jpg`): no z-fighting or flicker, splats still crisp.
  - **Moving decals:** wood holes on the target dummy, through `AddAttached` with a test anchor (`.madecals attach`) and with W3's wound anchors from real shots (`w2-dummy-attached-holes.jpg`, `w2-gameplay-dummy.jpg`).
  - **Explosions:** an RPG at the ground next to the wall. The scorch arrives through the new server listener and channel and lands on the ground and the wall base (`w2-gameplay-rpg-scorch.jpg`, `w2-ground-scorch.jpg`).
  - **Cap / block change / reload,** from the client log: 260 impacts gave `143 block decals (200 pieces, cap 200)`, oldest removed first. Breaking a riveted-iron block that carried many holes gave `93 decals (115 pieces)`. `.madecals reloadshaders` gave "Shaders reloaded (True), decal shader ok", and the decals kept drawing.
  - **Error path:** the very first run had a real compile error in `madecal.fsh` (`fade` already defined). Result: exactly one `[Warning] [ModernArsenal] Decal shader 'madecal' did not compile; ...`, decals off, no crash, the game ran on and impact particles kept working. The engine adds its own `[Error] Shader compile error ...` line; that one cannot be avoided.
  - No `[ModernArsenal]` warnings or exceptions in any of the later runs.

### Screenshots (`docs/screens/gore/w2-*.jpg`)

| File | Shows |
|---|---|
| `w2-splats-wet-then-dried.jpg` | 8 blood splats on granite / planks / soil: fresh (glossy) above, the same ones 30 s later (dried) below |
| `w2-every-set-on-dirt-metal-glass.jpg` | one variant of every atlas set |
| `w2-wood-holes-splinters.jpg` | 12 rifle + 2 Barrett impacts in planks (splintered holes, dust) |
| `w2-glass-holes.jpg` | star-crack holes on glass |
| `w2-cave-torchlight.jpg` | splats and holes lit only by a torch (warm, after the light fix) |
| `w2-dusk.jpg` | sunset lighting |
| `w2-far-17-blocks.jpg` | 17 blocks away, no z-fight |
| `w2-dummy-attached-holes.jpg`, `w2-gameplay-dummy.jpg` | attached (moving) holes on the dummy |
| `w2-cap-and-broken-block.jpg` | 200-piece cap reached, then one block broken (its holes went with it) |
| `w2-ground-scorch.jpg`, `w2-gameplay-rpg-scorch.jpg` | explosion scorch (`.madecals scorch 5` and a real RPG) |
| `w2-gameplay-holes-overview.jpg`, `w2-gameplay-splats-overview.jpg`, `w2-gameplay-barrett-wolf.jpg`, `w2-gameplay-corpse-pool-dried.jpg` | real gunfire with W1 / W3 in |

## Performance (by construction; frame times were not profiled)

- Static block decals: when nothing changed, the per-frame CPU work is an expiry scan every 250 ms plus the light refresh of 8 decals per frame (about 18 light / block lookups per piece). The mesh is rebuilt only on a change. Then all vertices go up with one `UpdateMesh` into a buffer preallocated for the cap, and the whole set is drawn in one draw call.
- Attached decals: one pass over at most 512 slots per frame (distance + frustum test, one `TryGetMatrix`, four vertices), one `UpdateMesh`, one draw call.
- Per-frame allocations: none in the render path. Arrays, `MeshData`, light scratch and the frustum are preallocated, and the `SafeRun` delegate is cached. Allocations happen only when a decal is added (pooled `BlockDecal`s, arrays reused).
- Fully faded or not-yet-born decals are moved out of the clip volume in the vertex shader (no fill cost). Beyond `GoreLodDistance` decals fade out. A decal is refused outright when it is beyond that distance at creation, so it never takes a cap slot.

## Dev tools

- `.madecals count | stats | clear | test [set] | impact <CaliberClass> [n] | scorch [radius] | attach [set] | fill [n] | reloadshaders` (client).
- Only with `MA_AUTOSHOT` set (harness runs):
  - the server command `/madecalsdev <same args>` forwards to the client command, because the harness can only queue server commands;
  - a short trace of added and refused decals goes to the client log.
- `MA_DECAL_DEBUG=1`: every decal quad is drawn solid magenta with no fades (to find geometry problems).
- The shot lists used are in the session scratch (`w2/mklist.js` = real gunfire, `w2/mkq.js` = quality checks through `/madecalsdev`). They are not part of the repo.

## Open issues / notes for the others

- **W4 (scorch texture):** the `scorch` cells are spiky, near-black stars. W2 already softens them: scorches blend in a blurrier mip, use 82 % opacity tinted to soot brown, and are smaller (radius × 0.5, 1–3.2 blocks). A softer, more irregular soot texture (a radial gradient with noise, few spikes) would still look better.
- **W1 (landing prediction):** many predicted points report a side face of a ground block that is covered by its neighbour (the 0.05 s steps overshoot into the ground). W2 now snaps these to the nearest exposed face within 0.3 blocks. Taking the face from the step that entered the block would be more exact.
- **W4 / sounds:** every client start in these runs logged `[Fatal] Exception in async LoadSounds thread: ... csogg.Page.serialno()`. Some `.ogg` in the tree is malformed (probably a regenerated gore sound). It is not a W2 file, but whoever owns `sounds/gore` should run the files through ffmpeg.
- **Harness (W1):** after AutoShot quits, the vanilla client logs `NullReferenceException at GuiScreenRunningGame.RenderToPrimary` with "Loaded Mods:" empty (after the mods were unloaded). This happened in every run, including runs with decals disabled, so it is a shutdown race of the soft exit, not W2.
- **Glass:** bullets that break glass pass through it, so `hole-glass` shows only where glass is not broken (glass breaking off, or claims). A decal on the face directly behind a glass block is allowed, because glass does not count as covering a face.
- **Texture filtering:** the engine's `BuildMipMaps` uses `NEAREST_MIPMAP_LINEAR` (the same as block textures), so far-away decals are very slightly crunchy. It is fine in the captures; going further would need a custom sampler (OpenTK is not referenced).
- **Light on attached decals** is sampled once per anchor (at its position), not per vertex. Wounds on a creature half in torchlight take the light at the anchor.
- **No `docs/lang-keys-gore-decals.json`:** W2 has no player-facing strings (the dev commands are English-only, like `.mavm`).
