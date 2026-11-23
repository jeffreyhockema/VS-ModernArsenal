# v06p-gorefix: wound marks floating above corpses

Branch `v06p-gorefix` (from `main` @ 1d65641). A bug fix in the gore body code; no new options, strings, items or generated data.

## The report

> "I killed a few different bears and when I approached the corpses, if I looked away from the corpse slightly (so the label was no longer showing on the screen) the blood spots would be floating in the air above the corpse. When I looked right at the corpse the blood spots seemed to be OK, but maybe not as many as I would have expected to see based on how many I saw floating in the air."

## Root cause

Vintage Story shares one set of element poses between all creatures of the same type, and the wound marks read that shared set.

- `Entity.OnTesselation` loads the animator with `AnimationCache.LoadAnimatorCached` whenever the shape was not cloned (every unsevered creature). The cache is keyed by entity code + shape, and every later entity of that key gets a `ClientAnimator` built over the cached `RootPoses`: **one `ElementPose` tree for all brown male bears, one for all male eurasian wolves, and so on.**
- Each frame `SystemRenderEntities` animates the entities one after the other. Every animator writes its pose into that shared tree (`ElementPose.AnimModelMatrix`) and copies only its joint matrices (`TransformationMatrices`, what the GPU skins the mesh with) and its attachment points into per-entity arrays.
- After that loop, `AnimModelMatrix` holds the pose of the creature of that type that was animated **last**. `WoundAnchor` placed every wound with `ModelMat × AnimModelMatrix(element)`. With a living bear of the same type animated after the corpse, the corpse's wounds were drawn in the living bear's standing pose, in the corpse's position: floating where a standing bear's body would be.
- Whether the corpse is right depends on which creature of that type is animated last in the frame. Corpses are animated every frame; living creatures only when they are in the view frustum or the shadow pass (`AnimationManager.OnClientFrame`: `IsRendered || IsShadowRendered || !Alive`). Turning the camera changes which living creatures are animated, so the marks jump between the corpse and the air as you look around. This is most likely why the bug followed where the player looked. I found nothing in vanilla or in our code that changes the pose of the targeted entity, so the name label itself is probably a coincidence: the camera direction is what changes. The iteration order of the entity renderer dictionary also matters: in one of the "before" runs, the living bear was animated before the corpse and the marks were right.
- "Fewer marks than expected" when the marks were right: most of the hits were on the flank and the chest, and those sides now face the ground under the lying corpse. That part is correct behaviour.

The same shared read was also in other places: the stump position for blood fountains (`BodyClient.TryGetStump`), the pose snapshot and live pose of severed parts (`EntityBehaviorGore.Snapshot`, `GibMeshBuilder.Lookup`), the `.mawounds` check, the client-side shot prediction (`ServerPose` on the client), and the AutoShot `aimPart` helper. On the server, a corpse's "live" pose (`ServerPose`) also came from the shared tree. The server only computes poses for dead entities and players, so that tree held the last-ticked corpse of the type. This matters only while another corpse of that type is still playing its death animation.

## The fix

`ModernArsenal/src/Gore/Body/PoseMatrices.cs` builds the drawn matrix of one element **from the entity's own joint array**, which is exactly what the GPU skins its mesh with:

`M(e) = Matrices[16 × e.JointId] × inverse(e.inverseModelTransform)`

- `IAnimator.Matrices` is `TransformationMatrices`, or the identity default pose while no animation runs. `EntityShapeRenderer` uploads the same array to the `Animation` UBO.
- `ShapeElement.JointId` is inherited by a joint's whole subtree (`SetJointId`); 0 means no animated ancestor, which is identity.
- `inverse(inverseModelTransform)` is the rest (bind) model matrix the mesh was tesselated in.
- From the shared tree only static data is read: the element (`ForElement`), never its matrices.
- A slot that was never computed (the array is allocated zeroed) is rejected, and the caller does not draw that frame or falls back.

Users:
- `WoundAnchor`:
  - The matrix is now `ModelMat × Joint[JointId] × (T(shape offset) × Bind × local)`.
  - The bracket is cached when the animator instance changes, so the per-frame cost is the same as before: two 4×4 products and no allocation.
  - The shape-offset term is now exact (the mesh is translated before skinning).
  - An animator without a joint array keeps the old path. None is known on the client.
- `BodyClient` (`.mawounds`, `TryGetStump`), `EntityBehaviorGore.Snapshot`, `GibMeshBuilder.Lookup`, the AutoShot `aimPart` helper and `ServerPose` on the client (shot prediction): all now use the entity's own pose.
- `ServerPose` on the server:
  - Server animators have no joint array (`ServerAnimator` never calls `initMatrices`).
  - A pose tree that belongs to an `AnimationCache` entry (`PoseMatrices.IsSharedTree`, an allocation-free scan of the cache) now goes through the existing shadow animator, as living creatures already did.
  - Private trees (severed corpses, players with cloned shapes) keep the live pose.

LOD, culling and the attached-decal cap are unchanged. No per-frame allocation was added.

## Verification

**Unit tests:** `tests/ModernArsenal.Tests/SharedPoseTreeTests.cs`, 5 tests on real vanilla `ClientAnimator`s, set up the way `AnimationCache` builds a second entity of a cached type.
- **Bear, wolf and deer:**
  - Setup: a corpse runs its death animation. A living one that shares the tree then runs `idle` for one frame (the frame order of `SystemRenderEntities`).
  - The shared `AnimModelMatrix` is then off from the corpse's real pose by 1.62 blocks (bear), 2.31 blocks (wolf) and 2.27 blocks (deer). This is the bug.
  - `PoseMatrices.FillAll` matches the pose of an independent reference animator to within 0.00000 blocks.
- **Rest pose:** a creature not yet animated gives the rest pose.
- **`Compose`:** equals `joint × bind`, and rejects slots that are out of range, negative or never computed.
- **Full suite:** 463 tests pass.

**Real client (AutoShot)** with the shot list `tools/gore/make-shots-corpse.js`:
- **Setup:** an inert creature is shot about 13 times with the M4A1 (front, head, legs, then the flank after turning it) and killed. The corpse is then captured:
  - looking straight at it, slightly left and right of it, and above it;
  - alone, and with a living creature of the same type 4 blocks further and 5 to the right;
  - with that living one outside the view;
  - from 11 blocks.
- **Before** (the `main` build): the marks floated above the corpse whenever the living one was animated after the corpse.
  - Bear, first run: small marks above the corpse that are absent in the frame without the living bear (image diff).
  - Wolf: large wound marks in the air above the corpse.
  - Bear, second run: correct, because the living bear happened to be animated first (see the root cause).
- **After:**
  - Bear, wolf and deer: the frames with and without the living creature are identical around the corpse. The image diff shows only the living creature.
  - The marks sit on the corpse's visible sides, from every angle and at 11 blocks.
- **Relog:** a second session on the same world (the deer corpse and the living deer were saved with it). The marks are on the corpse after loading, with the living deer in view, looking straight at it and off it, and from 11 blocks.

| | Alone (left) / with a living one of the same type (right) |
|---|---|
| Wolf, before | ![](img/v06p-gorefix/wolf-before.jpg) |
| Wolf, after | ![](img/v06p-gorefix/wolf-after.jpg) |
| Bear, before (first run: the small marks above the corpse on the right) | ![](img/v06p-gorefix/bear-before.jpg) |
| Bear, after | ![](img/v06p-gorefix/bear-after.jpg) |
| Deer after a relog, the living deer in view (straight at it / turned slightly right) | ![](img/v06p-gorefix/deer-relog.jpg) |

**Other checks:**
- `dotnet build`: 0 warnings, 0 errors.
- Validators:
  - `validate-json`: OK.
  - `validate-refs`: 0 errors, 128 warnings (pre-existing).
  - `validate-completeness`: 0 errors, 22 warnings (pre-existing).
  - `lang-coverage`: 0 errors.
- `build.ps1` packaged the zip.
- `boot-test.ps1 -FailOnError`: `errors=0`.
- The generators were not re-run for the commit: this change touches no data. A standalone `gen.js` run only produced the usual differences of a partial pipeline (the rusted guns are rewritten by `gen-rusted.js`), and those were discarded.

## Files

- New:
  - `ModernArsenal/src/Gore/Body/PoseMatrices.cs`
  - `tests/ModernArsenal.Tests/SharedPoseTreeTests.cs`
  - `tools/gore/make-shots-corpse.js` (dev shot list)
  - `docs/reports/v06p-gorefix.md`
  - `docs/reports/img/v06p-gorefix/*.jpg`
- Changed:
  - `src/Gore/Body/WoundAnchor.cs`, `BodyClient.cs`, `EntityBehaviorGore.cs`, `GibMeshBuilder.cs`, `ServerPose.cs`
  - `src/Debug/Client/AutoShotRunner.cs` (dev-only `aimPart`)
  - `docs/GORE_ARCHITECTURE.md` (divergence note, Q2 pitfall, the §3.3 formula)
  - `docs/API_NOTES.md` (new section)
  - `docs/reports/README.md` (index line)
- No config options, lang keys, generated JSON, `ConfigVersion`, modinfo or CHANGELOG changes.

## Known gaps and notes

- **Name label.** I could not reproduce a dependence on the name label itself. The mechanism above explains a dependence on where the camera points, and it matches the report. If the label case still shows floating marks after this fix, that would be a different cause.
- **Not checked in multiplayer.** This is a client-side drawing fix plus one server-side routing change (shared corpse trees use the shadow animator). That routing change was exercised by the corpse-shot code path only through the unit-level logic. I did not shoot a corpse in game while another corpse of its type was still playing its death animation.
- **`AimBend.ApplyServer` still reads the torso's `ElementPose`** for its `degOff` values on the server. Players usually have cloned shapes (their own tree), so this is not changed here. If player trees turn out to be shared, it would need the same treatment.
- The AutoShot captures use a narrow field of view (40°) so the 5.56 marks are visible at 5 blocks. Rifle wounds are small by design (see gore-w3).

## Proposed CHANGELOG line (for the integration pass)

- Fixed: bullet wounds on corpses could float in the air above the body (or on a living creature, sit where another creature of the same type stood) when another creature of the same type was in view. Wounds, stump blood and severed-part poses now use each creature's own pose.

## In-game checklist

1. Spawn two brown bears of the same gender in creative. Shoot one several times and kill it. Leave the other alive near it.
2. Look at the corpse, then slightly past it on both sides and above it. The marks must stay on the corpse every time.
3. Repeat with wolves and deer. Then quit, reload the world and look again.
4. AutoShot: `node tools/gore/make-shots-corpse.js <list.json> <shotsDir> all`, then the same with `deer --relog` on the same data path.
