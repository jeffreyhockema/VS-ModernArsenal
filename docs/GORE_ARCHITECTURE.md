# Modern Arsenal: damage visuals ("gore") architecture

Status: **architecture + compiling contracts** (no feature code yet). Contracts: `ModernArsenal/src/Gore/Shared/*.cs` and `src/Gore/GoreModule.cs` (registered in `ModernArsenalSystem.cs`). Build checked: 0 warnings, 0 errors.

Target: Vintage Story 1.22.7, net10.0, mod v0.2.0. Every API fact below was checked against the decompiled 1.22.7 DLLs (`ilspycmd` on `VintagestoryAPI.dll`, `VintagestoryLib.dll`, `Mods/VSEssentials.dll`, `Mods/VSSurvivalMod.dll`) and the vanilla assets in `G:\Games\Vintagestory\assets`. Anything that could not be confirmed without running the game is marked **(verify in game)**. Each one is also a test step in §9.

---

## 0. Decisions at a glance

| Effect | Technique |
|---|---|
| Hit sprays, exit sprays, headshot bursts | Client particles: `SimpleParticleProperties` from a pooled spray system. Directions come from a seeded RNG, so every client draws the same spray. The server decides where the round exits and sends it in a compact `GoreFxPacket`. |
| Surface splats | **Our own decal renderer** (the vanilla one cannot be reused). One custom shader (`madecal`) draws pooled quads lying on block faces: alpha blended, lit per vertex from block light, faded in the shader, clipped to the face and spread onto neighbouring faces. Where droplets land is predicted with a raycast when the spray is spawned, because particles have no collision callback. |
| Bullet holes, scorch, chips on blocks | The same renderer (static mesh). Particles depend on the block material. |
| Wounds on bodies and corpses | **Attached decals in bone space.** The server stores `(element name, element-local point, face, size, kind)` in `WatchedAttributes`. Every frame, the client places each quad with `EntityShapeRenderer.ModelMat × ElementPose.AnimModelMatrix`. There is no re-tesselation and no change to the shape. |
| Dismemberment | A client entity behaviour (`magore`). It is injected into every creature type and adds the severed subtree's element names to `willDeleteElements` in `OnTesselation`. This is the vanilla path wearables use, and it passes them as `disableElements` to the animator. |
| Severed pieces and gibs | A real physics entity, `modernarsenal:gib`, spawned by the server. Its custom renderer builds a mesh of the subtree once, from the creature's shape, textures and current pose. |
| Harvestable gibs | Right-clicking a gib gives `share × the creature's harvestable drops` (rolled with the vanilla `BlockDropItemStack` maths). The corpse's own harvest is cut by the same share through a `WatchedAttributes` modified-listener on `harvestableInv`. No Harmony. |
| Drips and blood trails | A client tick: a particle drips from a wound position, and drip decals land under creatures with low HP. |
| Steel plate, gel and melon targets | Blocks with block entities. The plate is drawn by a BE renderer with a damped pendulum. Hits are routed from `ShotResolver` through the gore hook to `IShotReactive`. |
| Blood on the first-person gun and the scope lens | A separate `IRenderer` draws fleck quads at surface points of the view-model body mesh, with the view-model matrix `GunMat`. Scopes get an Ortho-stage lens overlay. |

---

## 1. Principles (binding for all workstreams)

1. **The server decides, the clients render.** These are decided by the server only: wound placement, exit or no exit, what is severed, gibbing, gib harvest shares and target state. Clients only make cosmetic choices: droplet directions, splat variants, drips. Those come from the seed in the packet (`GoreRng`), so two clients see the same thing.
2. **Persistent state lives in the entity.** That covers `WatchedAttributes` and real gib entities. Late joiners see existing wounds, severed parts and gibs. Transient FX use `GoreFxPacket` / `TargetFxPacket` and are not replayed.
3. **Never crash.**
   - Every entry point is guarded: `SafeRun.Guard`, `SafeRun.Warn`, or the try/catch in `GoreServerHooks`.
   - Problems are logged as Warnings, never as Errors.
   - Tick listeners use `SafeRun.ErrorHandler`.
   - Packet handlers catch everything.
   - Context keys are in `GoreIds.Ctx*` and are unique per side.
4. **Cheap.**
   - The render paths allocate nothing per frame: arrays and `MeshData` are preallocated, with no LINQ and no closures in loops.
   - Everything is pooled and capped, oldest removed first.
   - Distance LOD is `GoreSettings.LodDistance`.
5. **The stricter setting wins.** `GoreSettings` combines the server cap with the client choice. The server flags gate what the server does. A client can only show less.
6. **Players are never dismembered or gibbed**, alive or dead. Three independent guards enforce this: `GoreMaterialTable.CanDismember` (EntityPlayer), the W3 server logic, and the W3 client behaviour.

---

## 2. Verified API facts (per research question)

### Q1: Decals on blocks

- **Vanilla has a decal system, but it cannot be reused.**
  - It is `Vintagestory.Client.NoObf.SystemRenderDecals` in VintagestoryLib, which implements `IDecalApi`. It exists only for the block-breaking crack.
  - Its only entry point, `AddBlockBreakDecal(BlockPos, int stage)`, is `internal`.
  - Each decal re-tesselates the *whole block shape* with the crack texture.
  - The pool is fixed at `decalPoolSize = 200`. It renders in `EnumRenderStage.AfterOIT`, order 0.5, with the internal `ShaderPrograms.Decals`.
  - The public `IDecalApi` exposes only `TextureNameToIdMapping` and `DecalTextureAtlasPositionsByTextureSubId`.
  - There is no public "add a decal at a point" API.
- **Pitfall:** `InitAtlasAndModelPool` packs *every* asset under `textures/decal/` of *every* domain into the crack atlas (`GetManyInCategory("textures", "decal/")`). Never put our textures under `textures/decal/`. Use `textures/gore/`.
- **A mod can ship its own file shader.** The pattern comes from VSEssentials `Core.LoadShader` and VSSurvival `GearRenderer.LoadShader`:
  - `prog = capi.Shader.NewShaderProgram()`
  - `prog.VertexShader = capi.Shader.NewShader(EnumShaderType.VertexShader)` (likewise for the fragment shader)
  - `prog.AssetDomain = "modernarsenal"`
  - `capi.Shader.RegisterFileShaderProgram("madecal", prog)`
  - `prog.Compile()`
  - re-register on `capi.Event.ReloadShader`

  `ShaderRegistry` loads `new AssetLocation(program.AssetDomain, "shaders/" + name + ".vsh|.fsh")`. `#include` resolves from all `shaderincludes` assets (`fogandlight.vsh/.fsh`, `vertexflagbits.ash`, ...).
- **Global uniforms are set for you.** `ShaderProgramBase.Use()` sets the engine uniforms when the program includes `fogandlight.fsh`: zNear/zFar, lightPosition, shadow maps, viewDistance, glitch and so on. You set only `projectionMatrix`, `modelViewMatrix`, `rgbaAmbientIn`, `rgbaFogIn`, `fogMinIn` and `fogDensityIn`, plus your own uniforms.
- **Template: vanilla `decals.vsh`.**
  - Per-vertex `rgbaLightIn` (rgb = block light, a = sun level).
  - Lighting: `color = applyLight(rgbaAmbientIn, rgbaLightIn, renderFlags, cameraPos)`, then `applyFog(...)`.
  - Anti-z-fight trick: `gl_Position.w += zOffset * 0.00025 / max(0.1, gl_Position.z * 0.05)`.
  - `decals.fsh` writes `outColor` plus `outGlow = vec4(0,0,0,a)` (two render targets) and discards alpha < 0.01.
- **Per-vertex light** comes from `capi.World.BlockAccessor.GetLightRGBs(x, y, z)`. It returns a `Vec4f` in exactly that format; `EntityShapeRenderer.BeforeRender` uses it the same way.
- **Mesh API.** All of these exist in `IRenderAPI`:
  - `capi.Render.AllocateEmptyMesh(xyzSize, normalSize, uvSize, rgbaSize, flagsSize, indicesSize, customFloats, ..., staticDraw)`
  - `capi.Render.UpdateMesh(MeshRef, MeshData)`
  - `RenderMesh`
  - `GlToggleBlend(true, EnumBlendMode.Standard)`
  - `GLDepthMask(false)`
  - `GlDisableCullFace()`
  - `DefaultFrustumCuller`
- **Removing decals when a block changes:** `capi.Event.BlockChanged` (`BlockChangedDelegate(BlockPos pos, Block oldBlock)`) exists on `IClientEventAPI`.
- **Particles are not an option for decals.** Quad particles always face the camera and are recycled by the particle pool. They cannot lie on a surface.
- **Recommendation (chosen):** a custom `IRenderer` in `AfterOIT` (order `GoreIds.RenderOrderDecals` = 0.45, before vanilla's cracks) drawing two meshes:
  - a **static** block-decal mesh, rebuilt at most once per frame and only after an add or remove;
  - a **dynamic** attached-decal mesh (wounds), refilled every frame.

  Both use the `madecal` shader. Spec in §3.2.

### Q2: Wounds that follow animated limbs

- **Client poses exist for every element.**
  - `ClientAnimator.calculateMatrices` walks the whole `RootPoses` tree every animation frame.
  - It writes `ElementPose.AnimModelMatrix` for **every element**, not only joints.
  - `AnimModelMatrix = parent.AnimModelMatrix × ShapeElement.GetLocalTransformMatrix(animVersion, tf)`.
  - `GetLocalTransformMatrix` ends with `Translate(From/16 - rotationOrigin/16 ...)`, so `AnimModelMatrix` maps **element-local block coordinates with origin at the element's `From` corner** into entity model space.
  - `IAnimator.GetPosebyName(name)` (case-insensitive tree search) and `AnimatorBase.RootPoses` (public field) give access to them.
- **The renderer's model matrix is public.**
  - `EntityShapeRenderer.ModelMat` (`public float[]`) is the camera-relative entity model matrix.
  - `loadModelMatrix` builds it in `DoRender3DOpaque`: translate to the entity minus the camera, `Y2/2`, rotation (yaw + 90° + shape rotate, pitch/roll, swivel), `-Y2/2`, scale `Client.Size`, translate (-0.5, 0, -0.5).
  - The tesselated mesh is also translated by `compositeShape.offsetX/Y/Z` *before* skinning (`EntityShapeRenderer.TesselateShape`). The shader then applies the joint matrix `J = AnimModelMatrix(joint) × inverseModelTransform(joint)` to the translated vertex.
  - Therefore, exactly: **world(camera-relative) = ModelMat × (AnimModelMatrix(element) × p_local + linear(J) × offset)**.
  - No vanilla creature has a shape offset (only projectiles such as the spear do), so `ModelMat × AnimModelMatrix(element) × p_local` is exact for them. W3 adds the offset term for modded creatures.
- **Server poses.**
  - The server has the full shape: `Properties.Client.LoadedShapeForEntity`. `FreeRAMServer` drops only `Faces`; `From`, `To` and the rotations stay.
  - The server also has an animator: `ServerAnimator : ClientAnimator`, with `RootPoses` built by `LoadPosesAndAttachmentPoints`.
  - But `AnimationManager.OnServerTick` sets `Animator.CalculateMatrices = !entity.Alive || entity.requirePosesOnServer` every tick, so **living creatures have no up-to-date poses on the server**. They may be identity if never computed.
  - Dead entities do have poses, as do players (`EntityPlayer` sets `requirePosesOnServer = true`) and entities with `EntityBehaviorSelectionBoxes`.
  - **W3 forces a pose at hit time:** `anim.CalculateMatrices = true; anim.OnFrame(entity.AnimManager.ActiveAnimationsByAnimCode, 0f);` (`IAnimator.OnFrame` is public; dt = 0 does not advance). The flag is reset on the next tick by vanilla. **(Verify in game:** no animation glitch on the hit creature, and the elements land where the client draws them.)
  - Fallback: rest pose. Compute `GetLocalTransformMatrix(0, out, null)` along the parent chain.
- **Option (a), shape elements, was evaluated and rejected for wounds.**
  - It is technically possible: wearables use `Shape.StepParentShape` + `ShapeElement.StepParentName` → `SetJointIdRecursive(parent.JointId)`.
  - Rejected because every new wound would mean:
    - clone the shape (`entity.OnTesselation` → `shapeIsCloned`);
    - a full async re-tesselation (`TyronThreadPool.QueueTask`);
    - a brand-new animator (`AnimManager.LoadAnimator` → `ClientAnimator.CreateForEntity`; states copied by `CopyOverAnimStates`);
    - `PrevNextKeyFrameByFrame = null` on every animation (frames regenerated).
  - On top of that, wounds would have to be alpha-test cutouts in the entity atlas.
  - That cost per bullet is too high for automatic fire on bears and players (hundreds of seraph elements with clothing). We keep the mechanism only for dismemberment, which happens rarely.
- **Option (c), texture overlay, was rejected.** Entity textures are shared atlas cells across all creatures of a type. A per-instance texture would need a per-entity atlas copy, and the hit-to-UV mapping is ambiguous with mirrored UVs.
- **Recommendation (chosen): option (b), bone-space attached decals.**
  - Hit → element: on the server, intersect the shot ray with each element's oriented box in posed model space. Use `inverse(Model × AnimModelMatrix(e))` and a slab test against `[0, (To-From)/16]`.
  - The nearest box hit gives the element, the local point and the face (§6.4).
  - If no box is hit (the ray passes between legs inside the AABB), take the element whose box surface is closest to the ray, within 0.25 blocks. Otherwise there is no wound, only the spray.
  - Persistence: `WoundRecord` list in `WatchedAttributes["ma:wounds"]` (bytes, ring of `MaxWoundsPerEntity`). Corpses are the same entity (`Alive=false`, the `die` animation holds), so wounds stay on the corpse with no extra work. Despawn removes them.
  - Cost: per visible wound and frame, two 4×4 multiplies plus four vertex transforms into the dynamic mesh. 300 wounds ≈ 0.05 ms CPU. Zero re-tesselation.

### Q3: Dismemberment

- **How elements are removed.** `Entity.OnTesselation(ref Shape, string, ref bool shapeIsCloned)`:
  - collects `string[] willDeleteElements` (starting with entity attribute `disableElements`);
  - calls `EntityBehavior.OnTesselation(ref Shape entityShape, string shapePathForLogging, ref bool shapeIsCloned, ref string[] willDeleteElements)` on every **side's** behaviour;
  - clones the shape if needed and calls `entityShape.RemoveElements(willDeleteElements)`;
  - then calls `AnimManager.LoadAnimator(..., willDeleteElements, "head")` → `Shape.InitForAnimations(logger, name, disableElements, ...)`.
- **Key frames for removed elements.** `Shape.ResolveReferences` warns only for key-frame elements that are missing and **not** in `disableElements`. **Pass every element name of the removed subtree**, not only the root, or the log fills with "key frame element ... cannot be found".
- **Subtree semantics.** `Shape.RemoveElementByName` removes the element from its parent's `Children`, so the subtree goes with it. It also removes `"skinpart-" + name`.
- **Re-tesselation trigger.** `entity.MarkShapeModified()` sets `shapeFresh = false`. `EntityShapeRenderer.BeforeRender` re-tesselates on the next frame. On the server this happens only if `requirePosesOnServer`.
- **What removing parts does to animation.**
  - Joints are re-numbered (`ResolveAndFindJoints`; joint ids are assigned in key-frame-name order, skipping missing elements). The animator is rebuilt, so animations keep working.
  - Attachment points on removed elements disappear. `GetAttachmentPointPose` returns null. Example: the drifter's `LeftHand` attachment point is on `L hand`.
  - We sever only on **death** or on **corpses**, so AI and held-item code that use attachment points do not run.
  - The only hard dependency on element names is `EntityHeadController`, which throws if "Head"/"Neck" are missing. Only `EntityPlayer` creates one (`PlayerHeadController`), and players are never severed.
- **Injecting our behaviour without JSON patches or Harmony.**
  - `EntitySidedProperties.BehaviorsAsJsonObj` is a public `JsonObject[]`. `loadBehaviors` instantiates classes from it per entity through `ClassRegistry.CreateEntityBehavior`.
  - On the server, in `sapi.Event.AssetsFinalizers` (registered in `Start`), append `{ "code": "magore" }` to both `Client.BehaviorsAsJsonObj` and `Server.BehaviorsAsJsonObj` of every relevant `sapi.World.EntityTypes` entry. Relevant means: has a `health` server behaviour, and the material table does not mark it `ignore`.
  - Clients receive entity types from the server. `ClientSystemStartup.LoadEntityTypes` uses `EntityTypeNet.FromPacket`, and `EntityTypeNet` serialises `Client.BehaviorsAsJsonObj`.
  - The server assets packet is built in `StartBuildServerAssetsPacket()` at `RunPhase.WorldReady`, *after* `TriggerFinalizeAssets`. So the injected client behaviour reaches every client, including singleplayer.
  - Register the class on both sides in `Start`: `api.RegisterEntityBehaviorClass("magore", typeof(EntityBehaviorGore))`.
- **Rendering only the subtree, in the current pose (gib mesh).** Done once per gib on the client:
  1. Build a mini `Shape` whose single root is a clone (`ShapeElement.Clone()`) of the part root, with the source shape's `Textures` and `TextureSizes`.
  2. Give every element in it a unique `JointId = i`, then call `CacheInverseTransformMatrixRecursive()`.
  3. Tesselate with `TesselationMetaData { WithJointIds = true, TexSource = capi.Tesselator.GetTextureSource(sourceEntity, null, texIndex) }`. Per-vertex joint ids land in `MeshData.CustomInts` (`ShapeTesselator`: `CustomInts.Add(element.JointId ×4)`).
  4. For each vertex v of element i: `v' = inverse(Pose(root).AnimModelMatrix) × Pose(e_i).AnimModelMatrix × e_i.inverseModelTransform(mini) × v`. The live poses come from the source entity's client animator (`GetPosebyName`).
  5. The result is a static mesh in the root's posed frame.

  The gib's initial world orientation is `ModelMat_source × Pose(root).AnimModelMatrix`. Without a loaded source entity (late join), use identity poses, i.e. the rest pose. This depends neither on the live (possibly cloned) shape nor on its joint numbering.
- **Element map per creature.** §5.3 has the table, taken from the vanilla shapes in `assets/survival/shapes/entity/**`.

### Q4: Harvestable gibs

- **`EntityBehaviorHarvestable`** (VSEssentials, `ThreadSafe => true`) works like this:
  - Drops come from the type JSON: `typeAttributes["drops"]`, read **server-side only** in `Initialize` as `BlockDropItemStack[] jsonDrops`. `dropsByType` is resolved per variant at type load.
  - `SetHarvested(byPlayer)` → `GenerateDrops(byPlayer)`:
    - multiplier = `dropQuantityMultiplier` × `animalLootDropRate` stat of the player × (`AnimalWeight` for food drops only);
    - `dropQuantityMultiplier` is 0.5 when crushed, 0.25 when acidified, `deathByMultiplier` when killed by another creature, else 1;
    - each `BlockDropItemStack.GetNextItemStack(mult)` is rolled (avg / var);
    - `DropModbyStat` and `Tool` are honoured;
    - the stacks go into `inv` (`InventoryGeneric`), then `WatchedAttributes["harvestableInv"] = tree` and `MarkPathDirty("harvestableInv")`.
  - The inventory is the public override `Inventory`. Weight: `WatchedAttributes["animalWeight"]` (float, default 1).
- **`SyncedTreeAttribute.MarkPathDirty(path)` invokes every `RegisterModifiedListener(path, Action)` listener synchronously, on the server as well.** This is our hook. The server side of `magore` listens on `"harvestableInv"`. When `dropsgenerated` is set and `ma:harvestApplied` is not:
  1. set `ma:harvestApplied` first (re-entrancy guard);
  2. scale each slot's stack by `ma:harvestMult`, with stochastic rounding (`world.Rand`);
  3. write the inventory back (`inv.ToTreeAttributes` → `WatchedAttributes["harvestableInv"]` + `MarkPathDirty`);
  4. call `chunk.MarkModified()`.

  **No Harmony.** **(Verify in game:** the harvest dialog shows the reduced contents.)
- **Gib pickup.**
  - `MAEntityGib.OnInteract(byEntity, slot, hitPos, EnumInteractMode.Interact)`, server side, rolls the drops the same way. It reads the source type's harvestable `drops` from `Server.BehaviorsAsJsonObj`. The multiplier is `share × GibHarvestMult × player animalLootDropRate × (animalWeight for food) × dropQuantityMultiplier` (deathByMultiplier rule).
  - Drops that carry a `Tool` restriction are given only if the player holds that tool.
  - Stacks go to the player (`TryGiveItemStack`, otherwise spawned at the gib).
  - Then the gib despawns.
  - Expected totals are preserved: Σ shares + corpse remainder = 1, so on average there is no extra loot.

### Q5: Blood trails and drips

- **Health is synced.** Clients have `WatchedAttributes["health"]` with `currenthealth` and `maxhealth` (`EntityBehaviorHealth`).
- **Recommendation: a client tick (W1, 100 ms)** over the wounded entities near the camera (`IGoreBodyClient.CollectWounded`, LOD 48 blocks). For alive entities with HP fraction < 0.6:
  - one small drip particle every 0.15–0.4 s from a random wound world point (`GetWoundPoints`);
  - every ~0.8 blocks travelled, one drip decal straight below. Raycast down 3 blocks, `DecalKind.Drip`, set `splat-<mat>`, size 0.08–0.15.

  Fresh corpses get one `DecalKind.Pool` that grows (`GrowSeconds` 6). All of this is cosmetic and local, so clients may differ.

### Q6: Steel plate and gel/melon targets

- **Block hits reach the gore system.** `ShotResolver` already traces blocks (`ShotTracer.TraceBlocks` → `BlockSelection` with `Position`, `Face`, `HitPosition`) and only accepts blocks with **collision boxes**.
  - Targets are **blocks with block entities**. Their collision boxes come from the block class, which can ask the BE: plate down → lower box.
  - Hits are routed by W1's `GoreServer` → `GoreServerServices.Targets.OnBlockHit` (W4) → `GetBlockEntity(pos) as IShotReactive`.
- **The swing.** Vanilla draws moving parts with a BE renderer (`IRenderer` + `capi.Render.UploadMesh` / `RenderMesh` with the standard shader and the block atlas; precedent: the quern top). The steel plate:
  - is a static block shape (stand, chunk-tesselated) plus a BE renderer for the plate;
  - swings with a client-side damped pendulum, kicked by `TargetFxPacket` (cosmetic);
  - topples on heavy hits: the server state `Down` / `DownUntilMs` is persisted in the BE tree attributes and synced with `MarkDirty`;
  - resets automatically after N seconds or on right-click.

  An entity would bring physics, AI-ticks and selection boxes we don't need, and would not stop bullets the way a block does.
- **Gel and melon:** plain blocks with a BE.
  - Small calibres leave hole decals (W2) and a short jiggle (BE renderer scale wobble).
  - Large calibres (class ≥ FullPower, slugs, buckshot within 4 blocks, explosions) burst them:
    1. the server sets the block to air with no drops;
    2. it sends `TargetFxPacket` (burst);
    3. clients spray chunks and juice and stick splats.

### Q7: Blood on the gun and the lens

- **The view-model state is reachable from outside.**
  - `FirearmClient.Instance` is a static.
  - `ViewModelAnimator`: `fc.VmAnim.GunMat` is a public `float[]` (eye-space gun matrix). `HasPose` and `Fov` are public.
  - `fc.ViewModelActive` and `fc.HideHeldGun` (scope overlay showing) are public.
  - `MuzzleFlashFx` already draws extra geometry on the gun this way: AfterOIT, `r.Set3DProjection(zfar, vmFov)`, `ModSystemFpHands.fpModeItemShader` with `depthOffset`, `model = inverse(CameraMatrixOriginf) × eyeMat`.
- **Recommendation: `GunFleckRenderer`** (W1, AfterOIT, order 0.52).
  1. On a point-blank kill, pick 4–10 random points on the **body mesh** surface, preferring triangles whose normal faces up or towards the camera side. Store them in gun-local space.
  2. Draw small alpha-blended fleck quads offset 0.002 along the normal, with `GunMat` and the same projection and shader setup as the flash.
  3. The flecks dry (darken) over 3 s and are wiped on reload start, inspect, holster, or after `FleckSeconds` (8 s).
  4. Surface points: `ViewModelMeshes` keeps a CPU copy of the body triangles. This is an additive W1 edit that only stores what it already builds.
- **Scopes:** an `Ortho` renderer at order 0.91 (after `OverlayRenderer` at 0.9) draws 2–5 soft red smears (`textures/gore/lensflecks.png`) inside the scope circle while `HideHeldGun` is true.

### Q8: Networking

- Protobuf-net, one new channel `modernarsenal-gore` (registered by `GoreModule.Start` on both sides): `GoreFxPacket` (transient FX of one event) and `TargetFxPacket`. Schema in §5.6.
- **Persistent state:** `WatchedAttributes` (synced to everyone who has the entity, persisted) and gib entities (normal entity sync).
- **Ordering:** the packet and the attribute sync may arrive in either order. Clients must not depend on it:
  - wounds appear when the attributes arrive;
  - sprays appear when the packet arrives;
  - the sever fountain looks up the stump through W3, and falls back to the packet's hit point if the shape has not been updated yet.
- **Size:** about 40 + 30 bytes per pellet per entity. A shotgun hitting one wolf is about 300 B. Sent to players within `FxBroadcastRange` (96) who are `Playing`, like `DummyHitPacket`.

### Q9: Particle quality

- **`SimpleParticleProperties`** (mutable, reused, copied at spawn) has:
  - `MinQuantity`/`AddQuantity`, `MinPos`/`AddPos`, `MinVelocity`/`AddVelocity`, `LifeLength`, `GravityEffect`, `MinSize`/`MaxSize`;
  - `ParticleModel` Quad|Cube;
  - `SizeEvolve`, `OpacityEvolve`, `Red/Green/BlueEvolve` (`EvolvingNatFloat`);
  - `WithTerrainCollision`, `Bounciness`, `ShouldDieInLiquid`, `WindAffected`/`WindAffectednes`;
  - `VertexFlags` (255 = full-bright), `LightEmission`, `SelfPropelled`;
  - `DeathParticles`/`SecondaryParticles` (`IParticlePropertiesProvider[]`).
- **`AdvancedParticleProperties`** adds `NatFloat` distributions (HSVA colour, velocity per axis, `PosOffset`), `DieOnRainHeightmap`, `RandomVelocityChange`, `ColorByBlock`.
- **There is no collision callback.**
  - `ParticleGeneric.TickNow` has none. `DeathParticles` spawn at the *death* position (end of life or liquid), not on impact.
  - Particle count is scaled by the user's particle setting unless `IgnoreUserConfig`.
- **Chosen technique for sprays:**
  - **Droplets:** Cube particles, size 0.05–0.12, gravity 1, `WithTerrainCollision = true`, `Bounciness = 0`, life 0.6–1.2 s, colour the material's fluid with a darker `RedEvolve`/`GreenEvolve`. Velocity is a cone around the shot direction (entry: a backward cone, 40°; exit: a forward cone, 25°) at 3–9 blocks/s.
  - **Mist:** Quad, size 0.25–0.6, gravity 0.05, life 0.25–0.5, opacity evolving to 0, colour fluid with alpha 90. It fades the spray in.
  - **Glint (ichor):** Quad, `VertexFlags = 255`, cyan, size 0.04, life 0.5, slight upward drift, `GlintChance` of the droplets.
  - **Sparks (oil and mechanical):** Quad, `VertexFlags = 255`, `LightEmission`, orange-yellow, high speed, gravity 0.6, short life.
  - **Splats:** while spawning, sample 3–8 "representative" droplets from the same RNG. Integrate each ballistically in 0.05 s steps (gravity `GlobalConstants.GravityPerSecond`) with block raycasts (`world.RayTraceForSelection` with a solid filter, or stepping `BlockAccessor`) up to 1.5 s. At the hit, call `IGoreDecals.AddBlockDecal` (Splat, `Delay` = time of flight, `Stretch` from the impact angle). The cost is bounded: ≤ 8 rays × ≤ 30 steps per spray.

### Q10: Assets

The asset list and generators are in §5.4 and W4. The existing tooling:

- **Textures:** pure-Node PNG writer (`zlib.deflateSync` + crc32) in `tools/texgen/gen.js` and `tools/shapepreview/fxgen.js`, plus value noise / fbm / mulberry RNG helpers.
- **Sounds:** synth framework in `tools/soundgen/gen.js` (biquad, noise, envelopes, ffmpeg to ogg), and the CC0/CC-BY sourcing pipeline in `tools/soundsrc/` (credits in `sounds/CREDITS.md`).
- **Vanilla sounds that can be referenced at runtime** (not copied):
  - `game:sounds/effect/squish1|2` (flesh)
  - `game:sounds/block/pumpkin` (melon burst layer)
  - `game:sounds/block/heavymetal-hit|2`
  - `game:sounds/effect/anvilhit1-3` (steel ding layer)
  - `game:sounds/arrow-impact`
  - `game:sounds/thud`
- Python is not available. Node and ffmpeg are.

---

## 3. Chosen techniques in detail

### 3.1 Sprays (W1)

`GoreSprayer` owns a fixed set of `SimpleParticleProperties` (droplet, mist, glint, spark, chunk, dust) that it reuses (copied at spawn, so this is safe).

`Spray(in SprayRequest)` scales the count by:
- level: Full 1, Reduced 0.35 and darker colour, Off 0 (grey dust puff only);
- distance LOD: < 16 blocks: 1, 16–48: 0.5, > 48: 0.25, > LodDistance: skip;
- calibre `SprayScale`;
- material `SprayMult`.

Event mapping:

| Event | Spray |
|---|---|
| Entry | backward cone + mist |
| Exit | forward cone, 1.6× droplets, bigger mist, splats behind the target along the shot (that is where "on the wall behind" comes from) |
| Headshot | burst: radial sphere + upward fountain, 2.5× count, `SndHeadshot` |
| Kill with a large calibre | extra mist cloud |
| Sever | 1.2 s fountain from the stump (8 bursts at 150 ms), via `IGoreBodyClient.TryGetStump` |
| Gib | radial burst + chunk particles + many splats in a radius (explosion impulse direction) |

Sounds: `SndFleshHit` (variants, pitch by calibre), `SndFleshHeavy` for class ≥ FullPower, the material's own sound when it overrides.

### 3.2 Decal renderer (W2)

**Atlas:** one texture `textures/gore/decalatlas.png` (1024², premultiplied-safe straight alpha, 4 px gutters) and its index `config/gore/decalatlas.json`, both from W4. Loaded with `capi.Render.GetOrLoadTexture` (mipmapped).

**Vertex format** (one `MeshData` per batch):
- `xyz` camera-origin-relative to a **decal origin** (like vanilla `decalOrigin`, re-based when the camera moves more than 1000 blocks);
- `uv`;
- `rgba` = tint;
- `flags` (zOffset bits);
- custom floats per vertex:
  - `lightRGBS` (vec4: block rgb + sun), refreshed round-robin, 16 decals per frame;
  - `birth`, `life`, `grow` (vec3: seconds on the client clock).

**Shader `madecal.vsh/.fsh`:** copied structure of vanilla `decals.vsh/.fsh` minus the block-texture lookup.
- Alpha = tint.a × age fade (smoothstep from 75 % to 100 % of life) × distance fade (LOD).
- Size grows from 0.3 to 1 over `grow`.
- Discards alpha < 0.01.
- Writes `outGlow = vec4(0, 0, 0, a)`.
- Applies `applyLight` + `applyFog`.
- zOffset trick from vanilla.

**Block decals:**
- **Placement:**
  1. Find the block's collision box (`GetCollisionBoxes`) whose face contains the point (handles slabs and stairs).
  2. Build a quad in the face plane (size, rotation, stretch).
  3. Clip it to the box face rectangle with Sutherland–Hodgman (≤ 8 vertices, fan-triangulated) and remap the UVs.
  4. If the decal overhangs, repeat for the up-to-8 neighbouring blocks whose same face is exposed (neighbour solid, the block in front not solid) and coplanar.
- **Refused on:** liquids, `Leaves`/`Plant` (holes only as chips), blocks without collision boxes, glass (holes become cracks: set `hole-glass`).
- **Offsets:** 0.003 blocks along the normal plus zOffset 1–3 (stacked decals rotate through zOffset).
- **Caps:** `GoreSettings.MaxDecals` (pieces count against it); the oldest is removed first. Life is `GoreSettings.DecalLifetime` (holes ×2, scorch ×3). `BlockChanged` removes every decal on that position. `LeaveWorld` clears.
- **Rebuild:** dirty flag → one rebuild per frame at most. `UpdateMesh` on a mesh preallocated for the cap; no realloc unless the cap grows.

**Attached decals (wounds, plate marks):**
- Per frame, for each live handle within LOD and visible, call `anchor.TryGetMatrix(mat)`, transform the four unit-quad corners, and write them into the preallocated dynamic `MeshData`. Then one `UpdateMesh` and one draw.
- Light is sampled per anchor at `anchor.Position` every 250 ms.
- Cap: 512 attached decals.

**Bullet impacts** (`OnBulletImpact`):
- Hole decal by `GoreBlockSurface.Hole` (scale by calibre).
- Particles by `Particles`:
  - `chips`: `SpawnCubeParticles` with the block's colours, as today, plus fast small grey chips;
  - `dust`: slow puff;
  - `splinters`: thin elongated cubes, wood colour;
  - `dirt`: brown puff plus clods;
  - `sparks`: metal;
  - `snow`;
  - `glass`: shards.
- These replace `FirearmEffects.BlockImpact`, which still runs as the fallback when gore isn't loaded.

**Explosions:** a scorch decal on the ground (raycast down) and 4–8 smaller scorches on the faces within `radius × ScorchRadiusMult`. Blocks only, no splats (W1 adds blood splats from gibs).

### 3.3 Wounds (W3, rendered by W2)

- **Server, per pellet hit on an accepted / corpse target:**
  1. Ensure the pose (Q2).
  2. Ray → element (OBB slab test in posed model space). The model matrix on the server is built the same way as `loadModelMatrix`, without camera, swivel or step pitch, plus `compositeShape.offset`.
     **v0.5 (precise hits, `PreciseHits`):** the bullet trace itself (`Firearms/Ballistics/EntityHitTest.cs`, `PreciseEntityTrace.cs`) now does this test: a round only hits when it strikes a solid element of the posed model (each grown by `HitForgiveness`), and the pellet carries the result (`GorePelletHit.Model`: element, side, surface point). The wound is placed from it directly (no second raycast; the pose of that tick is reused through `EntityHitTest.TryCopyPose`). The old 3-block snap to the nearest drawn side is only used for box hits (PreciseHits off, creatures without a usable shape); a precise hit whose surface cannot be reused snaps at most 0.25 blocks.
  3. Write the `WoundRecord`:
     - kind Entry, or Hole for `material.WoundSet` hole sets;
     - size = calibre `WoundSize` × (`0.8`–`1.2` from `world.Rand`);
     - Rot = projected shot direction (grazes when the incidence angle > 70°: kind Graze, stretched);
     - `Variant` random.
  4. If `exit`: a second ray from the far side backwards along `dir` gives the exit element and point, kind Exit, size × `ExitWoundMult`.
- **Exit rule:**
  - pellet `PenetrationIndex` > 0 on the same ray (the next target was hit), or Barrett penetration; or
  - the body thickness along the ray (distance between entry and exit OBB hits) < `ExitThickness`, and the class is not Pistol (pistols exit only on thin bodies < 0.45).
  - The exit point goes back to W1 in `GoreBodyOutcome.Exits`.
- **Persistence:** ring of `MaxWoundsPerEntity` (oldest replaced) via `GoreAttr.SetWounds`. Coalesce writes per event (one `SetWounds` per entity per shot). Players: clear on respawn and when healed to full HP.
- **Client:**
  - The `magore` client behaviour listens on `ma:wounds` (`WatchedAttributes.RegisterModifiedListener`).
  - It keeps one `WoundAnchor : IDecalAnchor` per record and registers it with `GoreClientServices.Decals.AddAttached` (set `wound-<WoundSet>` or `hole-<...>`, colour from the material, `Age` from `TotalHours`).
  - `TryGetMatrix` = `ModelMat × AnimModelMatrix(pose) × T(local) × faceBasis × R(rot) × S(size)` (+ the offset term from Q2).
  - The pose is looked up once per anchor (`GetPosebyName`) and re-looked-up when the animator instance changes (after a re-tesselation).
  - It returns false when:
    - the renderer is not an `EntityShapeRenderer`;
    - the entity is the local player in first person;
    - the element's part is severed;
    - the level is Off;
    - players are excluded by `ShowWoundsOn`.
- **Stumps:** when a part is severed, the server adds a `WoundKind.Stump` record on `StumpOn` (default: the root's parent), at the root's attachment point mapped into the parent's local space. Size ≈ the root's cross-section.

### 3.4 Dismemberment and gibbing (W3)

- **Server decisions** after damage, only for `CanDismember(e)` entities, only when `DismembermentEnabled`, **never `EntityPlayer`**:
  - **Bullet kill**, `hit.Killed` and damage ≥ `MinSeverDamage`:
    - **v0.4: a head never comes off as an intact piece.** A round that strikes a head element directly (not a snapped mark,
      not only the hitbox's "headshot" band) **bursts** the head when `BodyServer.HeadBurstRoll` says so: never for the Pistol
      and Intermediate classes; certain within `HeadBurstPointBlank`; else `HeadBurstChance` within `HeadBurstRange` (0 = any
      range); buckshot needs `HeadBurstMinPellets` pellets in the head. Any other head hit leaves wounds only.
      (`SeverHeadOnKill` is ignored since v0.4.)
    - hit element inside a limb part → roll `SeverLimbOnKill` → sever it (intact piece);
    - torso hit → roll `GibOnKill` → full gib (if `GibbingEnabled`).
  - **Corpse hit** (`CorpseDismemberment`, `ma:severCount` < `MaxSeversPerCorpse`): a direct head hit uses the burst rule; else
    roll `SeverOnCorpse` on the struck limb.
  - **Explosion kill:**
    - falloff ≥ `GibFalloff` or a direct rocket hit → full gib (the head bursts into bits, every limb is a piece);
    - ≥ `SeverFalloff` → the head bursts when the blast centre is within `HeadBlastRadius` (1.1 blocks × size) of it, and
      1..`MaxSevered` random limbs facing the blast are severed.
  - All chances × `SeverChanceMult`.
- **Head burst (v0.4):** `AddSevered(head)` (hidden exactly like a sever), the head's harvest share is destroyed, a neck stump
  wound, 4–8 small bits (`MAEntityGib`, part `burst:k`, set `skin` = a window of the creature's texture, `bone` / `flesh` / `ichor`
  / `scrap` = W4 chunk textures; share 0, not interactable, 7 s life, evicted first at `MaxGibs`), and `GoreHitFlags.HeadBurst`
  in the packet (clients: big burst + gib burst + mist in the creature's fluid; the stump fountain comes from `Severed`). Below
  the Full level the bits are not drawn at all.
- **Sever:**
  1. `GoreAttr.AddSevered`.
  2. Corpse `harvestMult -= share`.
  3. Spawn a gib entity at the root's world pivot. Velocity = shot direction × (2–5 blocks/s by class) + up 1.5 + random, in motion units (blocks per 1/60 s).
  4. Add a stump wound.
- **Full gib:**
  1. `GoreAttr.SetGibbed`.
  2. Every unsevered severable part becomes a gib (share each). `GibChunks × volume scale` generic chunks split `1 - Σshares`.
  3. The corpse despawns after 1.0 s (`DespawnEntity`, reason `Removed`), so clients can still sample its pose for the gib meshes.
  4. `harvestMult = 0`.
- **Gib entity `modernarsenal:gib`** (`MAEntityGib : Entity`):
  - `passivephysics` (gravity 1, ground drag high, small bounce), `interpolateposition`;
  - hitbox 0.35;
  - `despawn` after `GibLifetimeSeconds`;
  - server registry capped at `MaxGibs` (oldest despawned);
  - `OnInteract` harvests (Q4);
  - landing: one "gib-land" sound plus one splat (sent as a small `GoreFxPacket`, `Cause = Other`, or simply a client-side check of `OnGround` transitions in the renderer: W3 chooses).
- **Client renderer `MAGibRenderer`:**
  - builds the posed subtree mesh on first render (Q3), or loads the chunk shape (`shapes/entity/gore/chunk-<set>-<n>.json`, W4);
  - uploads a `MultiTextureMeshRef` and renders it in Opaque with the standard shader (`RenderMultiTextureMesh(mesh, "tex")`);
  - light from `GetLightRGBs` at the gib;
  - tumble: angular velocity from `ma:gibSeed`, damped to rest when `OnGround`;
  - LOD: the mesh is not rendered beyond 64 blocks.
- **Gore level Off or Reduced:**
  - corpses are not visually severed (the behaviour adds nothing to `willDeleteElements`);
  - gibs render as a neutral "wrapped carcass bundle" shape (W4 asset), so harvesting still works and nothing gory is shown.
- **`ma:gibbed` on the client:** the corpse mesh is hidden. The behaviour removes all root elements in `OnTesselation`, or sets the renderer's `DoRenderHeldItem` false and skips drawing. Simplest: remove every element; W3 verifies the animator copes.

### 3.5 Targets (W4)

- **Steel plate `modernarsenal:steeltarget-{n,e,s,w}`:**
  - **Shape:** a static stand plus a plate (separate shape `steeltarget-plate`) hinged at the top.
  - **Server** `MABESteelTarget : BlockEntity, IShotReactive, IExplosionReactive`:
    - impulse = damage × class factor;
    - ding, or topple if the impulse > `toppleImpulse` (block attribute, ≈ 30: Barrett, slug, rocket);
    - `Down` + `DownUntilMs` (auto reset after 6 s), persisted;
    - right-click resets;
    - sends `TargetFxPacket` (kind 0 or 1).
  - **Client:** a BE renderer (Opaque, `RenderOrderTargets`) draws the plate mesh rotated by a damped pendulum (ω ≈ 9 rad/s, ζ ≈ 0.12); toppled = an animated fall to 85°.
  - Sparks (bright quads, sparks colour), lead splash marks as **attached** decals with a plate anchor (W2 API), so they move with the swing. They are cleared on reset (repainted).
  - Sound `SndSteelDing` (pitch by plate size), `SndSteelTopple`.
- **Ballistic gel `modernarsenal:geltarget`** (translucent block, `RenderPass` Transparent) and **melon `modernarsenal:melontarget`** (rind and flesh textures):
  - bullet hole decals (W2 block decals, set `hole-gel` / `hole-melon`) plus a jiggle (BE renderer scale wobble 0.15 s);
  - burst rule as in Q6;
  - burst FX: chunk cube particles (gel: translucent pale; melon: red flesh plus green rind), a juice spray through `GoreClientServices.Fx.Spray` (material `juice` / `gel`, splats on), `SndGelBurst` / `SndMelonBurst`.
- **Dummy:**
  - material `wood` (materials.json): splinter particles (W1 material debris `splinters`) and hole wounds (W3, `WoundKind.Hole`, set `hole-wood`), which persist because the dummy never dies;
  - W4 adds a right-click with an empty hand (no sneak) that "patches" it (`GoreAttr.ClearWounds`); sneak + right-click still removes it.
- **Test menu:** W4 adds the targets to the "Targets & creatures" tab (`TestCatalog.cs`: give / place items) and to `/arsenal kit`.

### 3.6 Blood on the gun (W1)

Covered in Q7. Trigger: a `GoreFxPacket` whose `ShooterId` is the local player, `Killed`, a `PointBlank` pellet, and a fluid material. Off unless `GoreSettings.BloodOnGun`.

---

## 4. Module layout and ownership

```
ModernArsenal/src/Gore/
  GoreModule.cs              ARCHITECT (frozen): channel + packet registration, table loading, runs the 4 sub-modules
  Shared/                    ARCHITECT (frozen contracts; changes only via the integrator, see §11)
    GoreIds.cs  GoreEnums.cs  GoreConfig.cs  GorePackets.cs  GoreMaterials.cs  CaliberProfiles.cs
    PartMaps.cs  WoundRecord.cs  GoreServerHooks.cs  GoreClientHooks.cs  GoreUtil.cs
  Fx/        W1   GoreFxModule.cs (+ GoreServer.cs, GoreFxClient.cs, GoreSprayer.cs, BloodTrails.cs, GunFleckRenderer.cs, LensFleckRenderer.cs ...)
  Decals/    W2   GoreDecalModule.cs (+ DecalRenderer.cs, DecalClipper.cs, BlockDecalStore.cs, AttachedDecalStore.cs, ImpactFx.cs ...)
  Body/      W3   GoreBodyModule.cs (+ EntityBehaviorGore.cs, GoreBehaviorInjector.cs, BodyServer.cs, ElementRaycast.cs, ServerPose.cs,
                  WoundAnchor.cs, MAEntityGib.cs, MAGibRenderer.cs, GibMeshBuilder.cs, HarvestAdjuster.cs, GibRegistry.cs ...)
  Targets/   W4   GoreTargetsModule.cs (+ MABlockSteelTarget.cs, MABESteelTarget.cs, SteelPlateRenderer.cs, MABlockFruitTarget.cs, MABEFruitTarget.cs ...)

ModernArsenal/assets/modernarsenal/
  config/gore/materials.json, calibers.json                  W1
  config/gore/parts/*.json                                   W3
  config/gore/decalatlas.json, textures/gore/**              W4 (generated by tools/gore/)
  shaders/madecal.vsh, madecal.fsh                           W2
  entities/gib.json, shapes/entity/gore/**                   W3 (entity JSON), W4 (chunk / bundle shapes + textures)
  blocktypes/target/*.json, shapes/block/target/**,
  textures/block/target/**, recipes for targets              W4
  sounds/gore/**                                             W4
tools/gore/                                                  W4 (+ W3: tools/gore/gen-partmaps.js)
docs/lang-keys-gore-{fx,decals,body,targets}.json            one per workstream (gen.js merges docs/lang-keys-*.json)
docs/reports/gore-{w1,w2,w3,w4}.md                           each workstream's report
```

**Edits to existing files (exact owners):**

| File | Owner | Change |
|---|---|---|
| `src/Firearms/Server/ShotResolver.cs` | W1 | Build `GoreShotContext` when `GoreServerHooks.Active` (per pellet `GorePelletHit`, block hits `GoreBlockHit`, per entity `GoreEntityHit` with Damage / Accepted / WasAlive / Killed). Add a corpse pass (dead, interactable entities with a `magore` behaviour on each pellet ray up to the first hit; they do **not** stop the round). Call `GoreServerHooks.Shot(ctx)` last. Zero work and zero allocation when inactive. |
| `src/Explosives/Explosion.cs` | W1 | `Do(..., Entity directHit = null)`. `DamageOne` reports falloff / damage / alive / killed into a `GoreExplosionContext`. Call `GoreServerHooks.Explosion(ctx)` after `DamageEntities`. |
| `src/Explosives/MAEntityRocket.cs` | W1 | Pass the direct-hit entity to `Explosion.Do`. |
| `src/Firearms/Client/FirearmClient.cs` | W1 | Predicted entity hit → `GoreClientHooks.PredictEntityHit(...)`, otherwise `Fx.Blood`. Block impact → `GoreClientHooks.BlockImpact(capi, end, dir, bsel.Position, bsel.Face, cls)`, otherwise `Fx.BlockImpact`. `OnShotFx`: skip entity blood when `GoreClientHooks.HandlesObservedEntityHits`; for block hits, raycast for the face (short `ShotTracer.TraceBlocks` from origin to end + 0.1) and call `BlockImpact`. Reload start / inspect / slot change → `GoreClientHooks.WipeGun()`. |
| `src/Firearms/Client/ViewModel/ViewModelMeshes.cs` | W1 | Additive: keep the body mesh's triangle positions and normals (CPU) for fleck placement. |
| `src/Config/ArsenalConfig.cs` | W1 | `public GoreServerConfig Gore = new GoreServerConfig();` and `Gore = (Gore ?? new GoreServerConfig()).Sanitize();` in `Sanitize()`. |
| `src/Config/ClientConfig.cs`, `ClientConfigUi.cs`, `config/configlib-patches.json` | W1 | Flat fields `GoreLevel` (int 0..2), `BloodOnGun`, `MaxDecalsClient`, `DecalLifetimeClient`, `GoreLodDistance`, `ShowWoundsOnPlayers`, `BulletHoles`; clamp; settings rows; ConfigLib entries. |
| `src/Debug/Client/AutoShot.cs`, `AutoShotRunner.cs`, `tools/shapepreview/autoshot/make-shotlist.js` | W1 | Harness extensions (§9.0). |
| `src/Debug/MAEntityTargetDummy.cs`, `TestCatalog.cs`, `TestKit.cs` | W4 | Clear holes on empty-hand right-click; targets in the test menu and kit. |

Nobody else edits Firearms, Explosives, Config or Debug files. If you need a hook there, ask W1 (or the integrator).

---

## 5. Data model

### 5.1 `config/gore/materials.json` (W1 writes; schema `GoreMaterialsFile`)

Every domain's `config/gore/materials.json` is merged (`GoreMaterialTable.Load`). Other mods' files load first, so **their entity rules win**. First match wins inside the rule list. Modders just ship their own file, or JSON-patch ours.

```json
{
  "default": "blood",
  "materials": {
    "blood": { "fluid": [120, 8, 10], "fluidDark": [60, 2, 4], "mist": true, "splatSet": "splat-blood", "woundSet": "flesh", "chunkSet": "flesh" },
    "ichor": { "fluid": [28, 20, 34], "fluidDark": [10, 6, 14], "glint": [90, 230, 255], "glintChance": 0.25, "mist": true,
               "splatSet": "splat-ichor", "woundSet": "ichor", "chunkSet": "ichor", "hitSound": "modernarsenal:sounds/gore/ichor-hit" },
    "oil":   { "fluid": [22, 19, 14], "fluidDark": [8, 7, 5], "sparks": true, "debris": "scrap", "mist": false,
               "splatSet": "splat-oil", "woundSet": "metal", "chunkSet": "scrap", "hitSound": "modernarsenal:sounds/gore/metal-hit" },
    "wood":  { "fluid": null, "debris": "splinters", "dismember": false, "trail": false, "splats": false, "mist": false,
               "woundSet": "hole-wood", "hitSound": "modernarsenal:sounds/gore/wood-hit" },
    "juice": { "fluid": [200, 40, 55], "fluidDark": [120, 20, 30], "dismember": false, "splatSet": "splat-juice" },
    "gel":   { "fluid": [230, 215, 170], "fluidDark": [180, 160, 110], "dismember": false, "splatSet": "splat-gel" },
    "none":  { "fluid": null, "dismember": false, "trail": false, "splats": false, "mist": false, "debris": "chips" }
  },
  "entities": [
    { "match": "modernarsenal:targetdummy", "material": "wood" },
    { "match": "game:drifter-*", "material": "ichor" },
    { "match": "game:shiver-*", "material": "ichor" },
    { "match": "game:bowtorn-*", "material": "ichor" },
    { "match": "game:bell-*", "material": "ichor", "noDismember": true },
    { "match": "game:locust-*", "material": "oil" },
    { "match": "game:mechhelper*", "material": "oil", "noDismember": true },
    { "match": "game:eidolon*", "material": "none", "noDismember": true },
    { "match": "game:erel*", "material": "none", "noDismember": true },
    { "match": "game:thunderlord*", "material": "none", "noDismember": true },
    { "match": "game:fish-*", "ignore": true },
    { "match": "game:butterfly-*", "ignore": true },
    { "match": "game:bee*", "ignore": true },
    { "match": "game:player", "material": "blood" }
  ],
  "blocks": {
    "Stone":  { "hole": "hole-stone", "particles": "chips" },  "Ore": { "hole": "hole-stone", "particles": "chips" },
    "Brick":  { "hole": "hole-stone", "particles": "chips" },  "Ceramic": { "hole": "hole-stone", "particles": "chips" },
    "Mantle": { "hole": "hole-stone", "particles": "chips" },
    "Wood":   { "hole": "hole-wood",  "particles": "splinters" },
    "Soil":   { "hole": "hole-dirt",  "particles": "dirt", "holeScale": 0.8 },  "Gravel": { "hole": "hole-dirt", "particles": "dirt" },
    "Sand":   { "hole": "hole-dirt",  "particles": "dirt", "holeScale": 0.6 },
    "Snow":   { "hole": "hole-snow",  "particles": "snow", "holeScale": 0.7 },  "Ice": { "hole": "hole-ice", "particles": "glass" },
    "Metal":  { "hole": "hole-metal", "particles": "sparks" },
    "Glass":  { "hole": "hole-glass", "particles": "glass", "acceptsSplats": true },
    "Cloth":  { "hole": "hole-cloth", "particles": "dust" },
    "Leaves": { "hole": null, "particles": "leaves", "acceptsSplats": false },
    "Plant":  { "hole": null, "particles": "leaves", "acceptsSplats": false },
    "Liquid": { "hole": null, "particles": "splash", "acceptsSplats": false },
    "Other":  { "hole": "hole-stone", "particles": "dust" }
  }
}
```

Check the exact vanilla entity codes with the test menu's creature list (`TestCatalog`). Entity codes are domain-qualified (`game:wolf-eurasian-adult-male`); wildcards follow `WildcardUtil.Match(AssetLocation, AssetLocation)`.

### 5.2 `config/gore/calibers.json` (W1 writes; schema `CaliberProfilesFile`)

Lookup key: `"<caliber>-<ammoType>"`, then `"<caliber>"`. Calibres in the mod: 9mm, 45acp, 50ae, 556, 762x39, 762x51, 50bmg, 12ga, rocket. Ammo types: fmj, ap, hp, inc, slug.

v0.4 values (`severHeadOnKill` is gone: heads burst instead, see §3.4; headBurst = chance / range / point blank / min pellets):

| key | class | sprayScale | woundSize | exitThickness | severLimbOnKill | severOnCorpse | gibOnKill | minSeverDamage | maxSeverDistance | headBurst |
|---|---|---|---|---|---|---|---|---|---|---|
| 9mm, 45acp | Pistol | 0.6 | 0.06 | 0.45 | 0 | 0 | 0 | 99 | 0 | never |
| 50ae | Magnum | 1.0 | 0.09 | 0.7 | 0 | 0.05 | 0 | 10 | 0 | 0 / - / 2.5 |
| 556, 762x39 | Intermediate | 1.0 | 0.07 | 0.9 | 0 | 0 | 0 | 99 | 0 | never |
| 762x51 | FullPower | 1.4 | 0.09 | 1.2 | 0.3 | 0.25 | 0 | 16 | 0 | 0.25 / 8 / - (hp 0.35) |
| 50bmg | AntiMateriel | 2.2 | 0.14 | 3.0 | 0.85 | 0.6 | 0.5 | 15 | 0 | 1.0 / any |
| 12ga (buck) | Buckshot | 0.5 per pellet | 0.05 | 0.4 | 0.25 | 0.2 | 0 | 12 | 3 | 0.3 / 3 / 1.5, 3 pellets |
| 12ga-slug | Slug | 1.5 | 0.12 | 1.0 | 0.4 | 0.3 | 0 | 12 | 0 | 0.3 / 6 / 2.5 |
| 762x51-hp, 556-hp | (same class) | ×1.2 | ×1.3 | ×0.5 | (same) | | | | | |
| `explosive` | gibFalloff 0.6, severFalloff 0.35, maxSevered 2, gibChunks 5, scorchRadiusMult 0.6 | | | | | | | | | |

Damage values for reference: Barrett 45, M40A3 28, Deagle 14, SCAR-H 9.5, rifles 5.8–8.5, pistols 4.5–6.5.

### 5.3 Part maps `config/gore/parts/<family>.json` (W3 writes; schema `GorePartMap`)

```json
{
  "entities": ["game:wolf-*"],
  "shapes": ["game:entity/animal/mammal/wolf/*"],
  "parts": [
    { "code": "head",  "root": "Head",       "kind": "head", "harvestShare": 0.08, "stumpOn": "Neck" },
    { "code": "legFL", "root": "L ArmUp",    "kind": "limb", "harvestShare": 0.07 },
    { "code": "legFR", "root": "R ArmUp",    "kind": "limb", "harvestShare": 0.07 },
    { "code": "legHL", "root": "L LegUp",    "kind": "limb", "harvestShare": 0.07 },
    { "code": "legHR", "root": "R LegUp",    "kind": "limb", "harvestShare": 0.07 },
    { "code": "tail",  "root": "Tail",       "kind": "tail", "harvestShare": 0.02 }
  ],
  "torso": ["Chest", "Midsection", "Rear"],
  "gibChunks": 4
}
```

Vanilla severable roots, taken from the shapes in `assets/survival/shapes/entity/`:
- Each root's whole subtree comes off.
- Choose the joint *below* the shoulder or haunch so a stump stays.
- Element names are case-insensitive.

W3 generates and checks every map with `tools/gore/gen-partmaps.js`. That script dumps each shape's tree and validates that every root exists and that its subtree is not shared.

| family (shape) | head | front / arms | hind / legs | tail | torso (gib) |
|---|---|---|---|---|---|
| drifter (`lore/drifter/*`: surface, deerhorn, knife, spiked1/2; double-headed has `Neck 1`, `Neck 2`, `Extra neck`) | `Neck` (contains `Head`, `Kupris`) | `L upper arm`, `R upper arm` (under `L/R shoulder`) | `L thigh`, `R thigh` (under `Abdomen`) | – | `Body`, `Abdomen` |
| wolf (`animal/mammal/wolf/eurasian-adult`) | `Head` (under `Neck`) | `L ArmUp`, `R ArmUp` | `L LegUp`, `R LegUp` | `Tail` | `Chest`, `Midsection`, `Rear` |
| bear (`animal/mammal/bear/*-adult`) | `head` (under `neck`) | `L front leg`, `R front leg` | `L back leg`, `R back leg` | `tail` | `body`, `shoulders`, `abdomen` |
| boar / pig (`hooved/pig/eurasian/*`, warthog, redriver) | `Head` | `L ArmUp`, `R ArmUp` | `L LegUp`, `R LegUp` | `Tail` | `Chest`, `Midsection`, `Rear` |
| hyena (`hyena/spotted-*`) | `head` | `L front leg`, `R front leg` | `L back leg`, `R back leg` | `tail` | `Body`, `abdomen`, `neck` |
| deer, moose, elk, caribou… (`hooved/deer/*/adult`) | `Head` (under `Neck2`) | `L ArmUp`, `R ArmUp` | `L LegUp`, `R LegUp` | `Tail` | `Chest`, `Midsection`, `Rear` |
| sheep (`hooved/sheep/*`) | `Neck2` | `L ArmUp`, `R ArmUp` | `L LegUp`, `R LegUp` | – | `Chest`, `Midsection`, `Rear` |
| goat (`hooved/goat/*/adult`) | `neck2` | `L front Upper Arm`, `R front Upper Arm` | children of `L/R back Thigh` (W3 names them) | – | `Body`, `rear`, `midsection` |
| chicken (`bird/chicken/*`) | `head` (under `throat`) | – | `leg left`, `leg right` (under `thighs *`) | – | `Body` |
| fox, hare, raccoon | `head` (under `neck`) | `L front leg`, `R front leg` | `L back leg`, `R back leg` | `tail` (fox, raccoon) | `body`, `abdomen` |
| bowtorn (`lore/bowtorn/*`) | `Neck1` | – (the `Crossbow` ribs are not severable) | `L Thigh`, `R Thigh` | – | `Pelvis`, `Midsection`, `Chest` |
| shiver (`lore/shiver/*`) | `L Neck1`, `R Neck1`, `L Neck2`, `R Neck2` (one head each) | `L Shoulder`, `R Shoulder` | `L Thigh`, `R Thigh` | – | `TorsoLow`, `TorsoUp` |
| locust (`lore/locust/*`, mechanical) | – | `leg 1 L`…`leg 3 L`, `leg 1 R`…`leg 3 R` (break off as scrap) | | – | `body`, `abdomen` |
| bell, eidolon, erel, thunderlord | not severable (`noDismember`) | | | | |
| player (seraph) | never | | | | |

**Fallback heuristic** for unknown creatures (W3, logged once per type at Notification level): roots are the first elements matching `^(head|neck\d?)$`, `^(l|r)[ _](front|back|upper)?[ _]?(leg|arm|thigh|haunch|shoulder)`, `^tail$` (case-insensitive), with shares 0.06. Otherwise there are no parts: wounds still work, and so does a full gib with generic chunks only.

### 5.4 Decal atlas, textures, shapes and sounds (W4 generates, everyone consumes)

**`config/gore/decalatlas.json`** (`DecalAtlasIndex`): `{ "width": 1024, "height": 1024, "sets": { "<set>": [[x, y, w, h], ...] } }`. The sets W1, W2 and W3 rely on (names are part of the contract):

| set | variants | used by |
|---|---|---|
| `splat-blood`, `splat-ichor`, `splat-oil`, `splat-juice`, `splat-gel` | 8 each (radial splatter with satellite drops, 128 px) | W1 splats |
| `drip-blood`, `drip-ichor`, `drip-oil` | 4 each (64 px) | W1 trails |
| `smear-blood`, `smear-ichor`, `smear-oil` | 3 (128×64, elongated) | W1 wall run-down, drag |
| `pool-blood`, `pool-ichor`, `pool-oil` | 2 (128 px) | W1 corpse pools |
| `wound-flesh` | 6 (dark centre, torn rim, 64 px) | W3 entry and exit (exit uses variants 3–5) |
| `wound-ichor`, `wound-metal` | 4 each | W3 |
| `stump-flesh`, `stump-ichor`, `stump-metal` | 2 each | W3 stumps |
| `graze-flesh` | 2 (64×32) | W3 grazes |
| `hole-stone`, `hole-wood`, `hole-dirt`, `hole-metal`, `hole-glass`, `hole-snow`, `hole-ice`, `hole-cloth`, `hole-gel`, `hole-melon` | 4 each (32–64 px) | W2 (and W3 for the dummy: `hole-wood`) |
| `lead-splash` | 3 | W4 steel plate marks |
| `scorch` | 3 (256 px) | W2 explosions |

Other textures:
- `textures/gore/gunflecks.png`: 4×4 small flecks.
- `textures/gore/lensflecks.png`: 2×2 soft smears, 256 px.
- `textures/gore/chunk/{flesh,ichor,scrap,bundle}.png`.
- Target block textures.

Shapes:
- `shapes/entity/gore/chunk-{flesh,ichor,scrap}-{0..3}.json`: 3–6 cuboids each, ≤ 0.3 blocks.
- `chunk-bundle.json`: the Off/Reduced carcass bundle.
- Target shapes.

All are z-fight checked with `tools/modelgen/zfight.js`.

Sounds: `GoreIds.Snd*` (`sounds/gore/*.ogg`, 2–4 variants each).

### 5.5 Entity attributes

| key | where | type | written by | read by |
|---|---|---|---|---|
| `ma:wounds` | WatchedAttributes | bytes (`WoundRecord.Pack`, v1) | W3 server | W3 client (anchors), W1 (drips) |
| `ma:severed` | WatchedAttributes | string[] part codes | W3 server | W3 client (`OnTesselation`), W1 (fountains) |
| `ma:gibbed` | WatchedAttributes | bool | W3 server | W3 client (hide corpse) |
| `ma:goremat` | WatchedAttributes | string material override | anyone (other mods) | `GoreMaterialTable.Resolve` |
| `ma:harvestMult` | Attributes (server) | float 0..1, default 1 | W3 | W3 harvest listener |
| `ma:harvestApplied` | Attributes (server) | bool | W3 | W3 |
| `ma:severCount` | Attributes (server) | int | W3 | W3 |
| gib: `ma:gibSrcId`, `ma:gibSrcCode`, `ma:gibTexIdx`, `ma:gibPart`, `ma:gibRoot`, `ma:gibMat`, `ma:gibSeed` | WatchedAttributes of the gib | long / string / int | W3 server | W3 gib renderer |
| gib: `ma:gibShare`, `ma:gibWeight` | Attributes (server) | float | W3 server | W3 harvest |

### 5.6 Packets (`GorePackets.cs`, channel `modernarsenal-gore`)

**`GoreFxPacket`:**

| field | meaning |
|---|---|
| `ShooterId` | shooter entity id |
| `Cause` | `GoreCause` |
| `Seed` | seed for all cosmetic choices |
| `Origin` (XYZ, double) | shot origin, or blast centre |
| `Caliber` | `CaliberClass` |
| `Radius` | explosions |
| `Hits[]` | one `GoreHitFx` per entity (below) |

**`GoreHitFx`:**

| field | meaning |
|---|---|
| `EntityId` | the hit entity |
| `Material` | material code |
| `Pellets` | 6 floats per pellet: hit point relative to the entity, then direction |
| `PelletFlags` | per pellet: Head, Exit, Predicted, PointBlank |
| `Exits` | 3 floats per exit pellet |
| `Damage` | damage dealt |
| `Flags` | Killed, Headshot, Gibbed, Corpse, Player |
| `Severed` | string[] |
| `Impulse` (XYZ) | explosion push |
| `Pos` (XYZ) | the entity's position at the time of the event |

**`TargetFxPacket`** (W4):

| field | meaning |
|---|---|
| block XYZ | the target block |
| `Kind` | 0 steel hit, 1 topple, 2 gel hit, 3 gel burst, 4 melon hit, 5 melon burst |
| hit point (block-relative) | where it was struck |
| dir | shot direction |
| `Impulse` | swing amplitude or burst size |
| `Seed` | cosmetic seed |
| `Caliber` | `CaliberClass` |

The shooter's client predicted the entry spray (Predicted flag), so it skips that and draws only exits, bursts and severs.

---

## 6. Flows

### 6.1 Server: bullet

```
FirearmServer.HandleFire -> ShotResolver.Resolve
   (block traces, entity traces, damage per entity; W1 edit records pellets / blocks / results into GoreShotContext)
   -> corpse pass (W1): dead entities with magore on the pellet rays (no damage, no blocking)
   -> GoreServerHooks.Shot(ctx)                                    [guarded]
        W1 GoreServer.OnShot:
          profile = CaliberProfileTable.Current.For(stats.Base.Caliber, stats.Ammo.Type)
          for each block hit:  GoreServerServices.Targets?.OnBlockHit(ctx, hit, profile)      (W4)
          for each entity hit with Accepted || Corpse:
              mat = GoreMaterialTable.Current.Resolve(e); if null -> skip
              outcome = GoreServerServices.Body?.OnBulletHit(ctx, hit, profile, mat) ?? None  (W3: wounds, exits, sever, gib)
              add GoreHitFx (pellets, flags, exits, severed, damage)
          seed = world.Rand.Next(); send GoreFxPacket to Playing players within FxBroadcastRange (shooter included)
```

### 6.2 Client: FX

```
GoreFxPacket (W1 GoreFxClient, guarded handler):
  for each GoreHitFx: entity = World.GetEntityById(id) (may be null -> use Pos)
     material = table.Get(code); level = GoreSettings.EffectiveLevel
     per pellet: unless (shooter == me && Predicted): entry spray (+ headshot burst)
                 if Exit: exit spray from Exits (+ wall splats behind)
     Killed && big class: mist cloud; Gibbed: gib burst (+ splats in radius)
     Severed: stump fountain via GoreClientServices.Body.TryGetStump (fallback: hit point)
     shooter == me && Killed && PointBlank && fluid: GunFleckRenderer.Splash()
  splats: GoreSprayer predicts landing -> GoreClientServices.Decals.AddBlockDecal(Splat, Delay = tof)
Own shot (FirearmClient prediction): GoreClientHooks.PredictEntityHit -> entry spray now (Predicted flag on the server echo)
Block hits (own + observed): GoreClientHooks.BlockImpact -> W2 hole + particles
```

### 6.3 Explosion

`Explosion.Do` → `DamageEntities` (per entity: falloff, damage, alive → dead, direct) → `GoreServerHooks.Explosion(ctx)`. Then W1 `GoreServer.OnExplosion`:
- `Targets.OnExplosion(ctx)` (W4: plates topple, gel and melon burst in radius);
- per hit with a material: `Body.OnExplosionHit` (W3: gib or sever by falloff);
- `GoreFxPacket(Cause = Explosion, Radius)`.

Clients: W2 scorch (`OnExplosion`), W1 gib bursts and splats.

### 6.4 Wound placement (server, W3)

`ElementRaycast.Cast(entity, rayOrigin, dir, out element, out local, out face, out t)`:
1. Build `M_entity` (no camera) and `M_e = M_entity × AnimModelMatrix(e)` (+ the offset term, Q2) for every pose. These are cached per entity per tick; mats are reused, nothing allocated.
2. For each element with a non-zero volume, transform the ray by `inverse(M_e)` and slab-test `[0, size/16]`.
3. Skip:
   - elements in severed subtrees;
   - zero-size helper elements (e.g. shiver `*Helper`, wolf `Origin`);
   - elements smaller than 0.02 blocks in two axes (teeth, claws).
4. The nearest hit gives `local = hit point in element space` and `face = the box side hit`.

**v0.4 changes (docs/reports/v04-gore.md):**
- Step 2 is per SIDE, not per box: a ray stops only on a side that is drawn (`BodyShapeInfo.FaceMask`: an enabled face with a
  texture) and that it runs into (against the outward normal). Vanilla shapes leave many sides undrawn (buried joints, fur
  fringes with three faces, the polar bear's bottoms drawn by separate planes); v0.3 put marks on them, where they were hidden
  inside the body or floated. The server's shapes have no faces any more (`FreeRAMServer`), so `ShapeFaceMasks` re-reads them
  from the shape asset (base + alternates + overlays, by element name).
- No more "no element → no wound": the hitbox is an axis-aligned box that is much bigger than the body in places (the polar
  bear's selection box is 2.9 blocks tall). A ray that crosses it but misses every drawn side SNAPS to the closest drawn side
  facing the shooter (cosine ≥ 0.26 preferred), within 3 blocks, skipping points buried in another element. Every bullet that
  hits the hitbox now leaves a mark, and the pellet's hit point (sprays, drips) moves onto that surface.
- `/arsenal gore raygrid [n] [elements|self]` (server) fires an n×n grid from 7 directions at a live body and reports hits /
  marks / visible marks for the v0.3 and the current placement; `.mawounds [range]` (client) checks every live wound anchor in
  the client's own pose (drawn this frame, on a drawn side, not buried).

### 6.5 Harvest

```
sever/gib (server W3): harvestMult -= share; gib entity gets share
GenerateDrops (vanilla, on knife harvest) -> MarkPathDirty("harvestableInv") -> magore listener (W3):
   if dropsgenerated && !harvestApplied: harvestApplied = true; scale slots by harvestMult; write back + MarkPathDirty
gib right-click (W3 MAEntityGib.OnInteract, server): roll source drops x share x GibHarvestMult x stats -> give -> despawn
```

### 6.6 Trails, 6.7 targets, 6.8 gun flecks

See Q5, §3.5 and §3.6.

---

## 7. Configuration

**Server** (`ModConfig/modernarsenal.json`, object `"Gore"`, class `GoreServerConfig`):

| key | default | meaning |
|---|---|---|
| `GoreEnabled` | true | master switch (false = legacy small blood particles, nothing else) |
| `MaxGoreLevel` | 2 | cap for clients: 0 Off, 1 Reduced, 2 Full |
| `WoundsEnabled` | true | persistent wounds |
| `PlayerWounds` | true | wounds on players (players are never dismembered, not configurable) |
| `MaxWoundsPerEntity` | 24 (16 before v0.4) | ring size |
| `DismembermentEnabled` | true | sever heads / limbs (creatures) |
| `GibbingEnabled` | true | explosion / .50 gibs |
| `GibHarvestMult` | 1.0 | fraction of its share a gib yields (the corpse always loses the full share) |
| `MaxGibs` | 30 | server-wide cap, oldest despawned |
| `GibLifetimeSeconds` | 120 | gibs rot away after this (they must last long enough to harvest; decals use DecalLifetime) |
| `MaxDecals` | 200 | client decal cap ceiling |
| `DecalLifetime` | 60 | client decal lifetime ceiling (s) |
| `BloodTrails` | true | drips, trails, pools |
| `CorpseDismemberment` | true | shooting corpses can sever parts |
| `MaxSeversPerCorpse` | 4 | |
| `PointBlankDistance` | 2.5 | blood on the gun |
| `FxBroadcastRange` | 96 | packet range |
| `SeverChanceMult` | 1.0 | scales every sever and gib chance |

**Client** (`ModConfig/modernarsenal-client.json`, flat keys, `.maconfig`, ConfigLib, settings dialog):

| key | default |
|---|---|
| `GoreLevel` | 2 |
| `BloodOnGun` | true |
| `MaxDecalsClient` | 200 |
| `DecalLifetimeClient` | 60 |
| `GoreLodDistance` | 64 |
| `ShowWoundsOnPlayers` | true |
| `BulletHoles` | true |

**Effective** (`GoreSettings`):
- level = min(server cap, client level), Off if `!GoreEnabled`;
- decal cap and lifetime = min of server and client;
- gun blood needs Full and `BloodOnGun`;
- wounds need `WoundsEnabled` and level ≥ Reduced (players also need both player flags);
- dismemberment is visible only at Full;
- bullet holes follow the client toggle only.

`/arsenal reloadconfig` re-syncs. All values are clamped in `Sanitize()`.

---

## 8. Performance budgets

| Item | Budget | How |
|---|---|---|
| Server gore per shot | ≤ 0.2 ms typical, ≤ 1 ms for a Barrett through 3 bodies | `GoreServerHooks.Active` short-circuit; element raycast ≤ 150 OBBs per entity; forced pose only for hit entities; one packet |
| Server gibs | ≤ `MaxGibs` (30) entities; passivephysics only; no AI | registry + despawn |
| Packet | ≤ 400 B per shot, ≤ 1.5 KB per explosion | relative floats, no strings except material and part codes |
| Client spray | Full ≤ 60 particles (rifle body), ≤ 150 (headshot, .50, gib); Reduced ≤ 20; landing prediction ≤ 8 rays × 30 steps | count scaling, LOD |
| Particle props | 0 allocations per spray | reused `SimpleParticleProperties` |
| Block decals | 1 draw call; rebuild ≤ 1 per frame on change only (≤ 0.3 ms at 200 decals); 0 per-frame CPU when unchanged | static mesh, shader fade |
| Attached decals | 1 draw call; ≤ 512 quads; ≤ 0.1 ms CPU per frame | preallocated dynamic mesh |
| Wound anchors | O(1) per frame each, no allocation | cached pose refs |
| Re-tesselation | only on sever / gib events (≤ 1 per entity per event) | vanilla async path |
| Gib mesh build | once per gib, ≤ 2 ms main thread (subtree only) | cached per (source code, part) for the rest pose |
| Trails tick | 100 ms; ≤ 32 entities in 48 blocks | `CollectWounded` |
| Gun flecks | ≤ 12 quads, 1 draw call, only while active | |
| Memory | decal meshes ≤ 2 MB; atlas 1024² RGBA (4 MB + mips) | |

Everything heavy is gated by `GoreSettings.EffectiveLevel` and LOD. At level Off the client does no gore work except bullet holes.

---

## 9. Workstreams

All four start now, in parallel, from the compiling contracts. **Shared rules:**
- Build in your own directories: `"C:\Program Files\dotnet\dotnet.exe" build ModernArsenal/ModernArsenal.csproj -c Debug -p:BaseIntermediateOutputPath=obj/gore-wN/ -p:OutputPath=bin/gore-wN/`. Delete them when you are done.
- Don't commit.
- Don't run `tools/datagen/gen.js`; the integrator does. Put your lang keys in `docs/lang-keys-gore-<ws>.json`.
- Don't touch files you don't own. Contract changes go through §11.
- Write your report to `docs/reports/gore-wN.md`: what was done, what was verified in game, open issues.
- Leave the user's other dev server alone (see the project memory).

### 9.0 In-game verification (all workstreams)

Use the AutoShot harness (`docs/DEVELOPMENT.md` "In-game screenshot harness"). **W1 extends it first (milestone 0, within its first hour of work)**, because everyone needs it:

- **Shot-list keys:**
  - `"cmds": ["/mashot spawn <entityCode> <dist> [inert|passive]", "/mashot setblock <code> <dx> <dy> <dz>", "/mashot gore clear", ...]`: runs before the shot.
  - `"waitMs": N`: waits after the commands and after firing, so splats, gibs and fades can settle.
  - `"fire": N` (already exists): captures N frames from the trigger pull.
- **`/mashot` subcommands:**
  - `spawn`: in front of the player, facing them; `inert` mode via `CreatureModes`.
  - `setblock`: relative to the player.
  - `gore clear`: despawn gibs, clear wounds and decals on both sides.
  - `kill <dist>`: kill the entity in front, for corpse tests.
- **New preset `gore` in `make-shotlist.js`:**
  1. drifter, wolf and bear at 6 blocks: hit with M4A1, M40A3 and Barrett;
  2. headshot;
  3. RPG at 10 blocks;
  4. corpse shot;
  5. chalk wall behind the target for splats;
  6. dummy;
  7. targets;
  8. night and cave lighting.

  `node tools/shapepreview/autoshot/sheet.js` contact sheets per scenario.
- **Run with:** `powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath $env:TEMP\ma-gore-wN -ShotList <list>`. Use your own data path. The harness never touches the user's real data or other running VS instances.

Every workstream also:
- runs `node tools/merge/validate-json.js` and `node tools/merge/validate-refs.js`;
- runs `powershell -File tools/merge/boot-test.ps1` after a `build.ps1` (Release zip in `dist/`; the integrator rebuilds at the end);
- greps the client and server logs for `[ModernArsenal]` Warnings.

### W1: FX pipeline, materials, sprays, trails, blood on the gun

- **Owns:**
  - `src/Gore/Fx/**`;
  - `assets/modernarsenal/config/gore/materials.json`, `calibers.json`;
  - the edits listed for W1 in §4 (ShotResolver, Explosion, MAEntityRocket, FirearmClient, ViewModelMeshes, ArsenalConfig, ClientConfig, ClientConfigUi, configlib patches, AutoShot harness);
  - `docs/lang-keys-gore-fx.json`.
- **Implements:**
  - `GoreServerHooks.ShotHandler` / `ExplosionHandler` (`GoreServer`);
  - the packet send;
  - `IGoreFxClient` (`GoreFxClient` + `GoreSprayer`), registered in `GoreClientServices.Fx`;
  - `GoreSettings.ServerSource` / `ClientSource` wiring;
  - `BloodTrails`;
  - `GunFleckRenderer` and `LensFleckRenderer`;
  - `.magore` (client: `level`, `clear`, `stats`, `spray <material>`);
  - harness milestone 0.
- **Uses:** `GoreServerServices.Body` / `Targets` (null-safe), `GoreClientServices.Decals` / `Body` (null-safe). Works stand-alone (sprays without wounds or decals).
- **Steps:**
  1. Harness milestone 0.
  2. Config wiring.
  3. ShotResolver and Explosion context building, plus the corpse pass; unit-check zero cost when inactive.
  4. `GoreServer` with packet building.
  5. Client sprays (entry, exit, headshot, kill, gib, sever fallback).
  6. Landing prediction, then `AddBlockDecal`.
  7. Trails and pools.
  8. Gun and lens flecks.
  9. Legacy fallback when `GoreEnabled=false`, plus observer dedupe.
- **Tests:**
  - **Singleplayer:** every gun on drifter, wolf and locust (three materials visibly different, ichor glint, oil sparks); headshot burst; exits on rifles and none on 9mm into a bear; point-blank kill → flecks on the gun, wiped on reload; scope lens flecks on the M40A3.
  - **Multiplayer**, two clients (second via the harness or a second local client): the observer sees identical sprays (same seed), the shooter sees no double entry spray.
  - `GoreLevel` 0/1/2 and server `MaxGoreLevel` 1 → the client is capped.
  - `GoreEnabled=false` → the old behaviour exactly.
  - Perf: 30-round M249 dump into 5 wolves; frame time and `stats`.
- **Model:** **sonnet.** The work is well-specified and touches core server code carefully. Escalate the ShotResolver edit review to opus if unsure.

### W2: Decal system

- **Owns:** `src/Gore/Decals/**`, `assets/modernarsenal/shaders/madecal.vsh`, `madecal.fsh`, `docs/lang-keys-gore-decals.json`.
- **Implements:**
  - `IGoreDecals` (`GoreClientServices.Decals`);
  - the `madecal` shader;
  - the block decal store (clipping, neighbour spread, caps, fades, `BlockChanged` removal, re-basing origin);
  - the attached decal store (anchors);
  - impact particles per block material (replacing `FirearmEffects.BlockImpact` when present);
  - explosion scorch;
  - `.madecals` (`count`, `clear`, `test <set>`: stamps one of each set on the looked-at face).
- **Uses:** `DecalAtlasIndex` (from W4; start with a placeholder atlas you generate yourself, e.g. a small Node script in `tools/gore/placeholder-atlas.js`, which W4 then replaces), `IDecalAnchor` (W3, W4).
- **Steps:**
  1. Shader + static mesh with a test decal.
  2. Lighting / fog / fade / zOffset (check day, night, cave, torch light, fog).
  3. Clipping + neighbour spread + non-full blocks (slab, stairs).
  4. Caps / lifetime / `BlockChanged`.
  5. Attached decals with a test anchor (e.g. a decal on the player's own head in third person).
  6. Bullet holes and particles per material.
  7. Scorch.
  8. Perf.
- **Tests:**
  - AutoShot `gore` preset: wall splats behind drifters; holes in stone, wood, dirt, glass, metal; scorch after the RPG; the 200-decal cap (M249 dump into a wall, oldest vanish); fade at 45–60 s; break a block with decals (they disappear); slab edge; no z-fight at 32 blocks; a shader reload (`.reload shaders`) keeps working.
  - Error path: corrupt `madecal.fsh` → one Warning, decals off, no crash.
- **Model:** **opus.** Custom GL shader, mesh pooling and clipping are the riskiest rendering work.

### W3: Body damage (wounds, dismemberment, gibs, harvest)

- **Owns:**
  - `src/Gore/Body/**`;
  - `assets/modernarsenal/config/gore/parts/*.json`;
  - `entities/gib.json`;
  - `tools/gore/gen-partmaps.js`;
  - `docs/lang-keys-gore-body.json`.
- **Implements:**
  - `EntityBehaviorGore` (`magore`, both sides: client `OnTesselation` dismember / gibbed hide + wound anchors; server harvest listener);
  - `GoreBehaviorInjector` (`sapi.Event.AssetsFinalizers`, both behaviour arrays);
  - `IGoreBodyServer` (`ServerPose`, `ElementRaycast`, wound placement, exit computation, sever / gib decisions, gib spawning, `GibRegistry` cap, harvest shares);
  - `IGoreBodyClient` (`GetWoundPoints`, `TryGetStump`, `CollectWounded`);
  - `WoundAnchor : IDecalAnchor`;
  - `MAEntityGib` + `MAGibRenderer` + `GibMeshBuilder`;
  - harvest scaling;
  - player wound clearing (respawn, full heal);
  - `/arsenal gore` server debug (`sever <part>` and `gib` on the looked-at entity, needs `controlserver`).
- **Uses:** `GoreClientServices.Decals` (W2) for wound drawing, `GoreClientServices.Fx.Spray` for gib-landing splats, W4 chunk and bundle shapes (use a cuboid placeholder until they land).
- **Steps:**
  1. Injector + behaviour skeleton (log a count of injected types; verify the behaviour exists on a spawned wolf on both sides).
  2. `ServerPose` + `ElementRaycast` + wounds (verify with a debug line renderer or `.magore` output that the element names match the hit).
  3. Anchors → W2.
  4. Sever via `OnTesselation` (all subtree names in `willDeleteElements`), stump.
  5. Gib entity + renderer (posed subtree), tumble, LOD.
  6. Full gib + chunks.
  7. Harvest listener + gib harvest.
  8. Part maps for all families in §5.3 + validator.
  9. Levels Off / Reduced.
- **Tests:**
  - Wounds stay on the right limb while a wolf runs (`fire` + `seq` captures) and on the corpse after the death animation.
  - The M40A3 kill on a wolf leg severs it; the leg flies off in the pose it had and can be harvested (empty hand / knife), and the corpse's harvest shrinks (compare against an intact corpse; check the dialog contents).
  - Barrett headshot on a drifter → head gone, ichor fountain; RPG on a bear → gibs + chunks, the corpse disappears, the total harvest over all pieces ≈ the normal harvest (run 10 times and log the totals).
  - Players: Barrett headshot in PvP → wounds and blood, no dismemberment (also when dead).
  - Relog: wounds, stumps and gibs persist.
  - 30-gib cap.
  - No "key frame element ... cannot be found" warnings, and no exceptions in the logs.
- **Model:** **opus.** Hardest: pose maths, shape mutation, entity lifecycle, harvest.

### W4: Targets and shared assets

- **Owns:**
  - `src/Gore/Targets/**`;
  - `tools/gore/**` (except `gen-partmaps.js`);
  - `assets/modernarsenal/textures/gore/**`, `config/gore/decalatlas.json`, `shapes/entity/gore/**`, `sounds/gore/**`;
  - target blocks (`blocktypes/target/`, `shapes/block/target/`, `textures/block/target/`, recipes, handbook page `config/handbook/03-modernarsenal-targets.json`);
  - the W4 edits in §4 (dummy reset, test catalog / kit);
  - `docs/lang-keys-gore-targets.json`.
- **Implements:**
  - **Assets first (milestone 1, early, because W1, W2 and W3 consume them):** `tools/gore/gen-decals.js` (procedural splats: fBm-perturbed radial blobs + satellite drops + directional streaks; flesh wounds with a dark core, torn rim, specular wet highlight; holes per material: stone (cracked radial chips), wood (splintered), dirt (dark crater), metal (bright ring + dent), glass (star cracks), snow, ice, cloth, gel, melon; scorch: noise-masked soot; lead splash; packing with gutters + index JSON + a contact sheet PNG). Then `gen-flecks.js`, `gen-chunks.js` (chunk shapes + textures + the bundle) and `gen-targets.js` (plate, stand, gel, melon shapes + textures + block JSON + recipes). Sounds via `tools/gore/gen-sounds.js`: steel ding by modal synthesis (5–7 inharmonic partials, exponential decay, size variants), topple (clank + scrape), gel burst (low thump + wet noise burst), melon burst (crack + splash), flesh hits (filtered noise transients + low thump; optionally CC0 sources through `tools/soundsrc/`, credited in `sounds/CREDITS.md`), drip, gib splat and land. Vanilla sounds may be layered at runtime by path only.
  - **Then targets:** `MABlockSteelTarget` / `MABESteelTarget` / `SteelPlateRenderer` / `PlateAnchor : IDecalAnchor`, `MABlockFruitTarget` / `MABEFruitTarget` (gel, melon), `IGoreTargetsServer` (`GoreServerServices.Targets`), the `TargetFxPacket` handler + FX, dummy reset, test menu / kit entries.
- **Tests:**
  - Contact sheets of every atlas set (dark background and chalk background), z-fight check on the shapes, `validate-refs` clean.
  - In game: plate dings and swings for pistol hits, topples for the Barrett and rocket, resets after 6 s and on right-click, with lead marks on the plate moving with the swing; gel holes then bursts for the Barrett / slug / buckshot point-blank; the melon bursts with juice splats; dummy holes clear on right-click; multiplayer: the plate state is the same on both clients.
- **Model:** **sonnet** for code and generators. Batch variant tuning of textures and sounds can use **haiku**, with sonnet reviewing contact sheets.

### Integration order (integrator, after all four)

1. Merge the lang keys (`node tools/datagen/gen.js`).
2. `validate-json`, `validate-refs`, the zfight check.
3. Release build + `boot-test.ps1`.
4. Full AutoShot `gore` run.
5. Two-client multiplayer smoke test.
6. Update the README features, DEVELOPMENT (gore tools, `.magore` / `.madecals` / `/arsenal gore`, harness keys) and the handbook.
7. Write `docs/reports/gore-integration.md`.

---

## 10. Risks (ranked) and mitigations

1. **Server pose forcing (Q2)** via `Animator.OnFrame(..., 0)` with `CalculateMatrices = true` on living creatures. Possible side effects: animations stopped one tick early, a stopped-listener firing. **Mitigation:** the rest-pose fallback behind a config-free code switch in `ServerPose`. W3 tests both on a running wolf and keeps whichever matches the client better.
2. **Custom decal shader (W2):** compile differences across drivers, the OIT / glow outputs, SSAO interaction in AfterOIT. **Mitigation:** follow vanilla `decals.*` closely; on compile failure log one Warning and disable decals (sprays still work); test on the integrated GPU too if available.
3. **Behaviour injection (Q3)** reaching clients is verified in code, not in game. Edge: other mods that rebuild `BehaviorsAsJsonObj` later. **Mitigation:** W3 logs the injected count, and the client checks `entity.GetBehavior<EntityBehaviorGore>()` on spawn and adds it at runtime if missing (`entity.AddBehavior` + `Initialize`).
4. **Dismemberment animator rebuild:** missing key-frame elements, removed attachment points, other mods' behaviours (wearables on modded creatures) in `OnTesselation`. **Mitigation:** sever on death and corpses only; full-subtree name lists; a try/catch inside our `OnTesselation` (vanilla also catches and logs "may be invisible").
5. **Gib mesh build from a subtree** (joint ids in `CustomInts`, texture source of an unloaded source entity). **Mitigation:** cache a rest-pose mesh per (code, part); if the build fails, draw the generic chunk.
6. **Harvest listener ordering** with vanilla's own client listener (`onDropsModified`) and multiple harvesters. **Mitigation:** server-only listener, idempotent flag, stochastic rounding with `world.Rand`; verify totals over 10 runs.
7. **Decal visual quality:** procedural splats can look "clip-art". **Mitigation:** W4 contact-sheet review loop, plus in-game captures at three distances.
8. **Players and PvP:** never sever (three guards); blood only when damage was `Accepted` (PvP off → no blood, as review2 U7 asked).
9. **Performance under automatic fire:** strict caps, LOD, `Active` short-circuits; the W1 perf test is the gate.

---

## 11. Contract change protocol

`src/Gore/Shared/*` and `src/Gore/GoreModule.cs` are frozen. If a workstream needs a change:

1. Prefer adding a type in your own folder.
2. If a shared type must change, add it **additively**: a new member with a default, never a rename or removal. Mention it at the top of your report with the reason.
3. The integrator reviews all additions at merge time.

Two workstreams must not edit the same Shared file in the same session. If you need it, put the addition in `src/Gore/<YourFolder>/SharedAdditions.cs` and the integrator moves it.
