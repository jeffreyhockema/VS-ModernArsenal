# Gore W3 (body damage) report

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

## CONTRACT CHANGES

None. Nothing in `src/Gore/Shared/` or `GoreModule.cs` was changed. All private state uses new `ma:` keys inside `src/Gore/Body/`:
- gib WatchedAttributes: `ma:gibQ`, `ma:gibC`, `ma:gibScale`, `ma:gibBox`, `ma:gibFade`;
- gib Attributes: `ma:gibAge`, `ma:gibDropMult`, `ma:gibHarvested`;
- carcass Attributes: `ma:harvestAppliedMult`.

Two notes for the integrator about shared files:
- **`/arsenal` root privilege.** The server refuses every `/arsenal ...` subcommand with "Incomplete command" when the root command has no privilege. `ChatCommandApi.Execute` checks `Incomplete` on the root, and `ArsenalCommands.Create("arsenal")` sets none.
  - `GoreBodyCommands` gives the bare root `Privilege.chat` when it is incomplete.
  - Every subcommand keeps its own privilege.
  - This probably also fixes `/arsenal kit|menu|reloadconfig` when they are run through the command API. Worth a glance in `Debug/ArsenalCommands.cs`.
- **Lang keys** are in `docs/lang-keys-gore-body.json` and still need the `gen.js` merge.
  - Until then, `MAEntityGib` falls back to English text.
  - The interaction hint shows the raw key `modernarsenal:gore-gib-harvest` until the merge.

## What was built (all in `ModernArsenal/src/Gore/Body/`)

| File | Role |
|---|---|
| `GoreBodyModule.cs` | Wiring. Registers the behaviour `magore` and the entity `MAEntityGib` (both sides), the injector (`AssetsFinalizers`, registered in `Start`), the renderer `MAGibRenderer`, and `GoreServerServices.Body` / `GoreClientServices.Body`. It also adds the behaviour at runtime on clients if it is missing (risk #3). `/arsenal gore` is registered at `GameReady`. |
| `GoreBehaviorInjector.cs` | Appends `{code:"magore"}` to the client and server behaviour arrays of every type that has a `health` behaviour and is not `ignore`d. Boot log: `magore behaviour added to 423 entity types (56 ignored by materials.json)`. |
| `EntityBehaviorGore.cs` | **Both sides, `OnTesselation`:** removes severed subtrees through `willDeleteElements`, listing every subtree element name plus every key-frame element name that would be missing. It never lists a name that still exists (the removal is case-insensitive). **Players are skipped (guard 3).** A gibbed body is hidden by an empty `OverrideSelectiveElements` on its renderer. Its shape, animator and `Center` attachment point stay whole, so FloatUpWhenStuck does not complain. **Server:** the `harvestableInv` listener; player wounds are cleared on revive and at full HP. **Client:** one `WoundAnchor` per record, registered with W2 `AddAttached`; listeners plus a 250 ms poll; pose snapshots of parts just before they are removed. |
| `BodyShapeInfo.cs` | Per element tree (cached): DFS element list, parents, sizes, which elements can be hit (unique name, real volume), rest-pose matrices, and the part map resolved against the shape (subtrees, stump element). Parts whose subtree names are not unique are dropped. The fallback name heuristic logs once per type at Notification level. |
| `ServerPose.cs` | **Risk #1.** Corpses and players use their live server poses. For living creatures, a private **shadow `ServerAnimator`** over the same shape is synced from the live running animations (frame, easing, weights, iterations) and evaluated with dt 0. The live animator is only read, never written. Falls back to the rest pose on any failure. `/arsenal gore pose shadow\|rest` switches between the two. An entity killed by this very event is also routed through the shadow, because its server matrices were never computed while it lived. |
| `ElementRaycast.cs` | Builds `Model × AnimModelMatrix(e)` (plus the skinned shape-offset term) for every element. Slab test in element space; if nothing is hit, the nearest element within 0.25 blocks. Allocation-free buffers. |
| `BodyMath.cs` | Server model matrix (creatures like `loadModelMatrix`, players with body yaw), face bases, wound matrix, quaternions, stochastic rounding. |
| `BodyServer.cs` | `IGoreBodyServer`. **Bullets:** entry wounds, grazes (incidence > 70°), holes for `hole-*` sets, exits (penetration or body thickness < `ExitThickness`, by a back-cast from beyond the body), coalesced into one `SetWounds`. **Sever / gib** decisions per §3.4: headshot by hit element or pellet flag, limb, torso gib, corpse rules. **Explosions:** burn marks facing the blast, full gib (falloff ≥ `GibFalloff` or direct hit), or 1..`MaxSevered` limbs facing the blast. **Sever:** severed attribute, harvest share, wounds on the piece removed, a **stump cap** wound on the stump element (exit point of the stump box towards the pivot, sized to the limb's cross-section), then the gib spawn. **Full gib:** every remaining part plus `GibChunks × √volume` chunks splitting what is left; the carcass is despawned after 1 s. Debug: `DebugSever`, `DebugGib`, `DebugInfo`. **Guard 2:** never for `EntityPlayer`, and never for maps with no parts (humanoid NPCs, bosses). |
| `HarvestAdjuster.cs` | Scales the generated carcass inventory by `ma:harvestMult` with stochastic rounding. It writes the vanilla inventory object (what players actually take from) and the synced tree. Cuts made after the drops were generated rescale by new / applied. Idempotent, with a re-entrancy guard. No Harmony. |
| `MAEntityGib.cs` + `assets/.../entities/gib.json` | The gib physics entity: passivephysics, interpolateposition, a per-piece collision box, never damaged. Lifetime is `GibLifetimeSeconds`; it is flagged "rotting" for the last 2.5 s. Survives save and load. **Right-click harvests:** the source's harvestable drops, rolled the vanilla way (death multiplier, `animalLootDropRate`, animal weight for food, Tool restrictions), times share × `GibHarvestMult`, with stochastic rounding. The items are given, then the piece despawns. |
| `GibRegistry.cs` | Server cap `MaxGibs`, oldest removed first. Gibs register on init (spawn or load) and unregister on despawn. |
| `GibMeshBuilder.cs` | **Severed part:** each subtree element is tesselated alone with the creature's entity-atlas textures, moved into the root's frame with the pose it had when it came off (snapshot, else live, else rest), and centred on the server's piece centre. The cut-end cap matrix is computed from the root's pivot. **Chunks:** W4 `chunk-{flesh,bone,ichor,scrap}-n` (30 % bone in flesh); **bundle:** `chunk-bundle` at Off / Reduced. Textures are inserted into the entity atlas once. Cuboid placeholder if a shape is missing. |
| `MAGibRenderer.cs` | Standard shader (opaque and shadow pass), block light. A seeded tumble while flying. On rest it slerps onto the box side that points most downwards, weighted towards broad sides, and puts the **lowest vertex on the ground**. Landing plays `gib-land` plus a small W1 spray (splats). Rot: sinks and shrinks. Stump cap decal (W2) on the cut end. LOD 64 blocks. All GPU resources are disposed with the entity. |
| `WoundAnchor.cs` | `IDecalAnchor`: `ModelMat × [offset] × pose.AnimModelMatrix × T(local)·faceBasis·R·S`. The pose is re-looked-up when the animator instance changes. Returns false when the entity is not rendered, past LOD, the local player is in first person, levels or `ShowWoundsOn` say no, or it is a stump while dismemberment is hidden. Allocation-free. |
| `BodyClient.cs` | `IGoreBodyClient`: `GetWoundPoints`, `TryGetStump` (live parent pose × root pivot, outward direction) and `CollectWounded`. Maps wounds to atlas sets: `wound-<set>` (flesh 0–2 entry, 3–5 exit), `graze-*`, `stump-*`, `scorch`, `hole-*`. The live-behaviour registry. |
| `GoreBodyCommands.cs` | `/arsenal gore info\|sever <part\|all>\|gib\|clear [r]\|pose shadow\|rest\|harvesttest [r]\|selftest\|harvestsim <code> [runs]`, privilege `controlserver`. |

**Part maps:** `tools/gore/gen-partmaps.js` plus `tools/gore/partmaps-families.js` generate 23 files in `assets/modernarsenal/config/gore/parts/`.
- **How it works.** The tool expands every vanilla entity type into its variants: variant groups, `skipvariants`, `shapeByType` and alternates. That gives 1062 creature types and 145 shapes.
- **What it checks.** Every root and torso element exists exactly once. No subtree overlaps another part or the torso. No subtree element shares its name with an element outside the part.
- **Coverage.** Every creature shape is covered (fish are `ignore`d): 0 uncovered. `--check` exits 1 on any problem; `--dump <shape>` prints a shape's element tree.
- **Families:**
  - Lore creatures: drifter (normal and double-headed, three heads), bowtorn (tainted: right leg only, because its left leg shares names), shiver (4 heads, deepsplit and bellhead variants), locust (and sawblade).
  - Quadrupeds: wolf, pig (and piglet), deer, sheep, goat and gazelle (and their young), bear, small quadrupeds (fox, hare, raccoon, hyena, wolf pup, and hyena cub).
  - Chicken (hen, rooster, chick).
  - Never dismembered: `humanoid` (traders, villagers, bots, dummies, like players) and `nosever` (bell, eidolon, erel, mech helper, worms).
- **No vanilla shape** has a key-frame name that mismatches an element name, checked over 423 shapes.

## Verified in game (AutoShot, scratch `scratchpad/w3/vsclient-w3`, W1 milestone-0 harness)

Ten runs, about 120 captures, looked at frame by frame.

- **Wounds stick to animated limbs.** A passive wolf was shot and then walked away. The wound on its left haunch stays on the haunch in every frame (`w3_wound_on_walking_wolf.png`). Entry wounds on a bear's forehead and nose sit flat on the faces (`w3_wounds_bear_wolf.png`). Corpse wounds stay after the death animation.
- **.50 BMG limb shots.** Two Barrett rounds aimed at the front legs of inert wolves. The server log shows `severed legFR (R ArmUp) ... share 0.070` both times. The leg lies flat next to the corpse with a blood cap on its cut end, and the shoulder has a stump cap (`w3_bmg_leg_sever_wolf.png`).
- **Headshot severs.** Barrett on a drifter (`severed head (Neck)`) and on a wolf (`severed head (Head)`). The headless drifter kneels in its death pose with an ichor cap on the neck. The wolf head lies on the ground (`w3_head_sever_wolf_drifter.png`, `w3_drifter_headless_corpse.png`).
- **Rocket gibbing.**
  - Bear: `6 part(s) + 9 chunk(s)`. Wolf: `6 part(s) + 4 chunk(s)`.
  - The pieces fly and tumble, then settle on the ground; legs carry stump caps; W4 flesh and bone chunks.
  - The carcass disappears with no "missing attachment point" warning after the selective-elements fix.
  - Screenshots: `w3_rpg_bear_gibs.png`, `w3_rpg_wolf_gib_sequence.png`.
- **Debug sever all** on wolf, drifter and bear carcasses (`w3_sever_all_wolf_drifter_bear.png`). The bear leg that stood upright in that capture was fixed afterwards by the broad-side weighting.
- **Harvest totals.**
  - Real path, `harvesttest`: a wolf whose leg was severed gave carcass 5 bushmeat + 1 hide + 1 fat, and the leg gib 1 bushmeat. The rocket-gibbed bear's 15 gibs gave 13 bushmeat + 1 hide (the carcass was gone).
  - Statistics, `harvestsim`, 4000 bodies each, vanilla vs gore per body:

    | Creature | Item | Vanilla | Gore |
    |---|---|---|---|
    | wolf | bushmeat | 7.015 | 7.016 |
    | wolf | hide | 1.497 | 1.501 |
    | wolf | fat | 1.249 | 1.245 |
    | bear | bushmeat | 16.03 | 16.03 |
    | bear | hide | 1.000 | 1.006 |
    | bear | fat | 3.02 | 2.98 |

    The drifter's rare drops only show sampling noise. So gibs give no extra loot.
- **Players.** `selftest` sends a killing .50 BMG headshot and a direct rocket hit through the real `IGoreBodyServer` code. Result: `player guard PASS: bullet wounds +4, blast wounds +3, severed [], gibbed False, debug sever: this entity cannot be dismembered`.
- **Save and reload.**
  - The setup: a wolf carcass with a wound, then `/arsenal gore sever head` and `sever legFL`; the game quit and was reopened.
  - Before and after the reload, the server info is the same: `severed [head,legFL], harvestMult 0.85, wounds 2`.
  - The stumps, the caps, the head gib and the leg gib are all still there. After the reload the gibs use the rest pose (`w3_sever_persists_reload.png`, `w3_wound_persists_reload.png`).
  - Harvest after the reload: carcass 6 bushmeat + 1 fat, plus 2 gibs.
- **Logs.**
  - Boot test: `errors=0`, no Warnings, no key-frame or animation warnings (also none in any client or server log of the in-game runs).
  - `validate-json` OK; `validate-refs` 0 errors (after the lang fallback); `gen-partmaps --check` clean.
  - Build: 0 warnings.

## Open issues / notes

- **Not mine, seen in every agent's runs:**
  - The game crashes when the harness quits (`GuiScreenRunningGame.RenderToPrimary` NRE in `client-crash.log`, the same count in the W1, W2 and W4 scratch logs).
  - A W4 `.ogg` fails to decode once per session (`OggDecoder ... csogg.Page.serialno`).
- **Not tested with two clients.**
  - All state is in WatchedAttributes or real entities and gibs are normal entities, so multiplayer should be the same; a second client was not available in the harness.
  - The player guard was checked with `selftest`, not in real PvP.
- **Gib orientation is cosmetic and local.**
  - Every client tumbles and settles on its own; the server only provides the initial orientation.
  - After a reload, gibs settle again from that orientation.
  - Clients that join late build the piece in the rest pose.
- **Elk antlers** come from an overlay that the server-side shape does not have, so a severed elk head is drawn without antlers.
- **Wound size.**
  - Decals are drawn 2.4 × the `calibers.json` `WoundSize` (W4's wound textures have a wide transparent rim).
  - Rifle wounds read as small dark-red marks at 4–6 blocks, a deliberately blocky look. Tune `BodyServer.WoundDecalScale` if they should be bolder.
- **Burn marks** use W4's `scorch` set, clamped to the struck face. A dedicated `burn-*` body set would look better.
- **Hip-fired Barrett** misses legs at 4 blocks (its spread), so precision tests should use ADS.
