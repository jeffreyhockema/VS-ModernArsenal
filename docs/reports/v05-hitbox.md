# v0.5 hitbox: precise, model-based entity hits

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Problem: a gun hit counted when the ray crossed the entity's selection box. VS selection boxes are axis-aligned, square in
plan view and never yawed, so they are much bigger than the body (polar bear: a 2.1 × 2.9 box around a 2-block-tall bear
model whose back is at ~1.3; the dummy: a 1-block box around a 3-pixel post). Headshots were "top 20 % of the box or ±0.3 of the
eye height", so a round over a quadruped's back was a headshot.

Now the box is only the broad phase. A hit counts when the ray strikes a solid element of the creature's **posed** shape
(the same pose the gore wounds use), each element grown by `HitForgiveness` (0.08 blocks). Headshots come from the model's head.

## 1. What changed (files)

New (all logic in new files, as agreed with the ballistics workstream):
- `ModernArsenal/src/Firearms/Ballistics/EntityHitTest.cs`: the narrow phase. Per-entity pose cache ("rig", one tick, per
  thread): `BodyShapeInfo` (flattened shape, cached per shape tree) + `ServerPose` (live poses for players / corpses, a shadow
  animator for living creatures, the client's own animator for prediction) + a prepared `ElementRaycast`. `Narrow(...)`
  returns an `EntityModelHit` (kind Model / Margin / Box, entity-relative hit point, world normal, distance, element index and
  name, part code, head flag, and the drawn-side wound surface for gore). Headshot zone per shape (`ShapeData`): the map's
  `headshot` list, else the head-kind parts minus their neck elements, else element names (head / skull / cranium and
  everything below), else the old box rule. Broad box = selection box ∪ the model's rest reach (any yaw) + 0.3 slack + margin,
  so the parts of a model that stick OUT of its box (boar and wolf heads, the deer's antlers) are hittable now. Box fallback with
  one Warning per entity code for: non-Shape renderer, no shape / no elements, no solid element, any exception.
  `TryCopyPose` lets the gore body code reuse the pose of that tick; `RecentHead` gives callers that only have a hit point
  (the target dummy's damage source) the precise headshot result of that very hit.
- `Firearms/Ballistics/PreciseEntityTrace.cs`: the precise `TraceEntity` path: broad test per candidate, sorted by entry
  distance, narrow phase nearest first with early-out, box fallback per entity. Returns a `PreciseEntitySelection`
  (`EntitySelection` subclass with `.Model`), so every existing caller keeps working unchanged.
- `Firearms/Ballistics/HitGridDiagnostic.cs` (pure) + `HitTestCommand.cs`: `/arsenal hittest [grid=12] [look|self]`
  (controlserver): per direction box hits, model hits (+ margin), box-only hits rejected, model hits outside the box,
  headshots by box rule vs by part, false box headshots, narrow-phase µs/ray and the live trace stats. Also logged.
- `Gore/Body/ElementRaycast.Solid.cs` (partial class): `CastSolid` = ray vs. the closed boxes of every solid element (drawn
  sides or not, duplicate names allowed), with the inflate margin; a margin hit lands on the real box surface.
- `tools/gore/partmaps-backrooms.js` + 39 generated `config/gore/parts/backrooms-*.json` (section 6).
- `docs/lang-keys-hitbox.json`: `admin-status-hits`, `admin-config-err-forgiveness`, `cmd-hittest-desc`.
- `tests/ModernArsenal.Tests/PreciseHitTests.cs` (11 tests).

Edited (small, localized):
- `Firearms/Ballistics/ShotTracer.cs`: `TraceEntity` signature unchanged; two lines route to `PreciseEntityTrace` when
  `PreciseHits` is on. `IsHeadshot` asks the precise hit first (`PreciseEntitySelection.Model.Head`, then `RecentHead`),
  the old box rule stays as the fallback. **`ShotResolver.cs` and `FirearmServer.cs` are untouched** (shot flow, falloff,
  damage and `HeadshotFactor` with `HeadshotMult` / `PlayerHeadshotMult` unchanged).
- `Config/ArsenalConfig.cs`: `PreciseHits` (true), `HitForgiveness` (0.08, clamped 0..0.5 in `Sanitize`).
- `Admin/AdminCommands.cs`: status line, `/arsenal config HitForgiveness` range check, `hittest` subcommand registration.
- `Gore/Body/BodyShapeInfo.cs`: `Solid[]`; `For(...)` overload with an explicit part map (tests).
- `Gore/Body/ElementRaycast.cs`: `partial`; per-element `solid[]` and `axisScale[]` (for the margin), inverse matrices also
  for solid-but-not-hittable elements.
- `Gore/Body/ServerPose.cs`: on a client (prediction) always the live animator.
- `Gore/Body/BodyServer.cs`: the wound is placed from the pellet's precise surface (`GorePelletHit.Model`) with no second
  raycast, and the pose of that tick is reused (`EntityHitTest.TryCopyPose`). The 3-block snap is now only used for box hits
  (PreciseHits off, creatures without a shape); a precise hit whose surface cannot be reused snaps ≤ 0.25 blocks.
- `Gore/Shared/GoreServerHooks.cs`: `GorePelletHit.Model` (additive). `Gore/Fx/ShotGoreContext.cs`: fills it (bullets and the
  corpse pass).
- `Gore/Shared/PartMaps.cs`: `Headshot` (string[]) and `RequiresMod` (map skipped unless that mod is loaded); lookup is now
  entity-code maps first across all maps, then shapes (a mod creature that reuses a vanilla shape gets its own map).
- `Gore/Shared/GoreMaterials.cs` + `Gore/Fx/GoreSprayer.cs`: optional `debrisColor` / `debrisColorDark`.
- `config/gore/materials.json`: 5 new materials (paper, clay, bone, plastic, latex) and 24 `backrooms:` rules.
- `tools/gore/gen-partmaps.js`: `headshot` validation, Backrooms mode (`--backrooms-list`, `--backrooms-dump`, generation and
  `--check` over all 45 creatures; without the Backrooms checkout it only checks the existing files' structure).
- `Debug/Client/AutoShotRunner.cs`: shot key `aimLateral`. `tools/shapepreview/autoshot/run.ps1`: `-ExtraMods <zip,...>`.
- `README.md`, `docs/FAQ.md`, `tools/datagen/gen-guide.js` (server page) → regenerated guide + `en.json`;
  `docs/GORE_ARCHITECTURE.md` (§3.3 note).

## 2. Before / after (offline, rest pose, 16 × 16 grid × 7 directions, margin 0.08)

`PreciseHitTests.BoxVersusModelTableAndTimings`. "box hits" = what counted before 0.5; "rejected" = box hits that miss the model
and now fly on; "outside box" = model hits the box could never register; "false box headshots" = box-rule headshots that are
not head hits.

| body | box hits (0.4) | model hits (of them margin) | box hits rejected | model hits outside box | headshots box rule | headshots by part | false box headshots | µs/ray |
|---|---|---|---|---|---|---|---|---|
| boar | 392 | 490 (197) | 112 (29 %) | 210 | 254 | 105 | 237 | 15 |
| polar bear | 588 | 358 (69) | 269 (46 %) | 39 | 300 | 32 | 297 | 15 |
| wolf | 416 | 374 (156) | 163 (39 %) | 121 | 228 | 60 | 216 | 10 |
| deer (whitetail) | 484 | 418 (181) | 195 (40 %) | 129 | 296 | 55 | 289 | 8 |
| brown bear | 516 | 593 (154) | 83 (16 %) | 160 | 312 | 48 | 300 | 16 |
| drifter | 276 | 362 (135) | 20 (7 %) | 106 | 82 | 49 | 49 | 3 |
| player (seraph) | 324 | 285 (93) | 63 (19 %) | 24 | 104 | 46 | 58 | 2 |
| target dummy | 436 | 274 (134) | 194 (44 %) | 32 | 150 | 82 | 88 | 1 |

Model extents vs. boxes (rest pose): boar model 1.10 tall / 1.13 reach vs. a 0.99 × 0.80 box (head and rump stick out);
polar bear 1.99 tall vs. a 2.9 box; wolf 1.20 vs 1.00; deer 1.61 vs 1.10; brown bear 1.73 / reach 2.0 vs 1.5 × 1.8.

## 3. Performance

- Narrow phase per ray: 1–17 µs on vanilla bodies (table), 27 µs per pellet on the polar bear in the shotgun micro-benchmark
  (`ShotgunShellCostStaysSmall`: 8 pellets × 100 shells), worst Backrooms shape (mangled, 314 elements) 82 µs.
- Only candidates whose broad box the ray crosses get the narrow phase, nearest first, and the loop stops as soon as no
  remaining box can beat the best model hit.
- The pose is evaluated once per creature per tick (cache keyed by entity, position, yaw, alive, severed parts); the 8 pellets
  of a shell and the wound placement after the damage reuse it.

## 4. In-game verification

Build (`dotnet build -c Release`): 0 errors, 0 warnings; `build.ps1` zip. Unit tests: all pass (11 new in `PreciseHitTests`).
Validators: validate-json OK, validate-refs 0 errors, validate-completeness 0 errors, check-guide-links 0 broken, merge-lang
--check up to date, `gen-partmaps --check` 0 problems (vanilla 23 families, Backrooms 45 / 45 creatures); lang-coverage: 24
errors = the 3 new keys missing in the 8 other languages (left to the lead, as allowed). Boot test alone: `errors=0`; with
`-ExtraMods backroomsss_0.701.3.zip`: `errors=0` and **0 Warning lines** (magore added to 455 entity types).

`/arsenal hittest 12` in game (live server pose: shadow animator; the player live), 12 × 12 grid × 7 directions:

| body (alive) | box hits (0.4 rule) | model hits (of them margin) | box hits rejected (now fly on) | model hits outside the box | headshots box rule | headshots by part | false box headshots | narrow µs/ray |
|---|---|---|---|---|---|---|---|---|
| polar bear | 344 | 213 (40) | 154 (45 %) | 23 | 171 | 19 | 167 | 18 |
| boar | 254 | 287 (133) | 77 (30 %) | 110 | 159 | 64 | 143 | 11 |
| wolf | 260 | 208 (76) | 111 (43 %) | 59 | 157 | 36 | 147 | 5 |
| deer (whitetail) | 262 | 244 (126) | 98 (37 %) | 80 | 98 | 35 | 94 | 3 |
| brown bear | 284 | 332 (80) | 45 (16 %) | 93 | 172 | 24 | 166 | 5 |
| drifter (*) | 240 | 229 (107) | 103 (43 %) | 92 | 105 | 34 | 94 | 1 |
| target dummy | 224 | 152 (70) | 74 (33 %) | 2 | 80 | 34 | 46 | 0.3 |
| player (seraph, self) | 116 | 178 (61) | 0 (0 %) | 62 | 34 | 36 | 12 | 3 |

(*) the spawned drifter reported a 0.9 × 0.6 box at that moment (its crawling state), so its row differs from the offline one.
On the polar bear 45 % of what used to be hits were air, and of 171 old "headshots" only 19 struck the head (the rest were the
air over the back, the back, the neck). The boar, wolf, deer and clump models stick out of their boxes (heads, rumps, antlers):
those parts could not be shot at all before and now can. The margin share looks high because the grid rays are only ~0.1 blocks
apart; 0.08 of forgiveness around every element is a wide band at that spacing.

AutoShot (lock protocol, 1600 × 900, scratch data path, login copy removed with -Cleanup; 6 short runs). Key shots, in
`docs/screens/hitbox/`:
- `v05-polarbear-shot-over-front-passes.jpg`, `v05-polarbear-shot-over-back-passes.jpg`: M4A1 aimed at 0.8 / 0.83 of the bear's
  2.9-block box (inside the box, above the model): no wound, no blood, a hole in the chalk wall behind. Before 0.5 both were hits
  and box-rule headshots.
- `v05-boar-shot-under-belly-passes.jpg`: boar side-on, aimed at 0.25 of its box: the round goes under the belly between the legs
  into the ground behind (dirt hole), no wound.
- `v05-dummy-shot-beside-post-passes.jpg`: 0.3 blocks beside the dummy's post (inside its 1-block box): no hit.
- `v05-polarbear-head-hit-mark.jpg` (aimPart head: the mark sits on the snout at the crosshair), `v05-polarbear-marks-closeup.jpg`
  (head and flank marks where the rounds struck), `v05-boar-corpse-wound.jpg`, `v05-polarbear-margin-graze-shoulder.jpg` (aimed
  0.85 beside a facing bear: grazed the edge of the shoulder within the margin, the mark is on that edge).
- Backrooms run (`run.ps1 -ExtraMods <backrooms zip>`, world `autoshotbr`): hound, deathrat, faceling, clump, beast,
  animation-paper and skinstealer spawned, `/arsenal hittest`ed, shot over and shot in the body.
  `v05-backrooms-hound-shot-over-passes.jpg` (wall hole, no hit), `v05-backrooms-paper-animation-paper-debris.jpg` (cream paper
  chips, no blood), `v05-backrooms-clump-wound.jpg`. The deathmoth flew off before it could be aimed at. Live hittest (box hits /
  model hits / rejected): hound 268 / 270 / 27 %, deathrat 198 / 214 / 21 %, faceling 116 / 184 / 0 %, clump 208 / 323 / 5 % (126
  model hits outside its 1 × 0.8 box), beast 210 / 176 / 26 %, paper 116 / 125 / 20 %, skinstealer 208 / 170 / 28 %.
- Logs: no Warning or Error from Modern Arsenal in any run. Every client exit logged the known vanilla
  `GuiScreenRunningGame.RenderToPrimary` NullReferenceException after "Exiting game now" (harness shutdown, seen since W1).
- Harness changes this needed (dev only): `aimLateral`; `turn abs <deg>` (inert creatures drift after spawning, so relative turns
  were unreliable); a reflection call to the Backrooms director's `EntityBehaviorMenace.Prepare` for `backrooms:` spawns (its
  creatures despawn within a second otherwise; its own harvesttest command does the same). Found, not changed: a numeric `aimAt`
  in a shot list silently becomes 0.55 (only strings are parsed), which also affects the 0.4 gorefaces preset.

## 5. Backrooms: Survival Story (45 creatures)

`config/gore/parts/backrooms-*.json` (39 maps from `tools/gore/partmaps-backrooms.js`), matched by entity code, with
`"requiresMod": "backroomsss"`: skipped at load when that mod is absent (a `backrooms:` wildcard could not match anything else
anyway). Materials: `backrooms:` rules in `materials.json`. Authored from each shape and its lore, validated by
`gen-partmaps --check`.

| creatures | severable parts | headshot zone | material |
|---|---|---|---|
| faceling, faceling-child, l31-coach, l31-staff | none (people) | Head | blood (coach, staff noDismember) |
| l31-shadow | none | Head | ignore (apparition) |
| l3999-attendant | none | Head | plastic, noDismember |
| wanderer-male | none (person, trader shape) | Head | blood |
| corpse | none | Head | blood |
| corpse-bones | none | skull | bone, noDismember |
| hub-keymaster | none | Hood | blood, noDismember |
| l974-kitty | none | Head | ichor, noDismember |
| smiler | none | Head | ignore |
| l73-coran | none | Head | blood, noDismember |
| l47-ophion | none (masked cultists) | Head | blood |
| beast, beast-unveiled | none (boss) | Head | ichor, noDismember |
| mangled | none | Face14, Face15 | blood, noDismember |
| partyhost | none | Head | gel, noDismember |
| thething | none | Head | ichor, noDismember |
| l47-greatadder | none (boss) | Head | blood, noDismember |
| watcher | none | Eye | ichor, noDismember |
| l188-arm | none | Hand | ichor, noDismember |
| hound | head (Neck), 4 legs | head part | blood |
| l47-shuck (vanilla wolf shape) | head, 4 legs, tail | head part | ichor (spectral dog) |
| skinstealer, wretch, duller | head (Neck), 2 arms, 2 legs | head part | blood |
| l120-misglitch, bacteria | head, 2 arms, 2 legs | head part | ichor |
| deathmoth-male, deathmoth-female | head, 4 wings | head part | blood |
| deathrat | head, 4 legs, tail | head part | blood |
| giantspider | head, abdomen, 8 legs (cut at the femur) | Head, EyeMound | blood |
| clump | 10 limbs (stump on the core) | Cavity, Eye0, Eye1 | blood |
| neighborhoodwatch | 6 legs | Eye | blood |
| l14-hunter | head, arm, 8 tentacles | head part | ichor |
| l14-agent | head, tail | head part | ichor |
| l47-snake | head, tail | head part | blood |
| roboman | head, 2 arms, 2 legs | head part | oil (sparks, scrap) |
| animation-clay | head, 2 arms, 2 legs | head part | clay (terracotta chips, dirt holes, no blood) |
| animation-paper | head, 2 arms, 2 legs | head part | paper (cream chips, cloth holes, no blood) |
| animation-wooden | head, arms, legs (the wood material forbids dismemberment) | head part | wood (splinters) |
| partygoer, partygoer-intern | head, arms / legs | head part | blood |
| lureballoon | none | none (never a headshot) | latex (red chips) |

New materials: paper, clay, bone, plastic, latex (no fluid; coloured chips through the new `debrisColor`). Offline, every
Backrooms shape loads, is hit by the narrow phase and has a headshot zone except the balloon (deliberate)
(`BackroomsCreaturesHaveUsableShapesAndHeadZones`, which also prints a per-creature box-vs-model table);
`BackroomsShapesVeryDifferentSizesHitWhereTheModelIs` checks faceling, hound, deathrat, deathmoth, beast and clump.

## 6. Known limits

- **Pose gap.** Living creatures are posed on the server by the shadow animator synced to the live animation state; the client's
  animation and interpolation can differ a little. `HitForgiveness` covers small gaps; a leap or a fast head turn can still turn a
  shot that looked like a hit into a miss, or the reverse. Players use their true server poses.
- **Broad phase** uses the model's REST reach + 0.3 slack; an animation that reaches further (a rearing bear) can be clipped at
  the extremes.
- **Margin.** At 0.08 the forgiveness band is a noticeable share of small bodies; margin hits are full hits (a head-zone margin hit
  is a headshot). Lower `HitForgiveness` for stricter servers.
- Elements count as **closed boxes** for the hit test (fur fringes, three-faced planes): slightly generous on furry edges.
  Zero-volume planes are only hittable through the margin.
- **Client prediction** (blood FX, lasers) uses the client's own animator; the server decides. The laser calls the precise trace
  every frame (cheap; a rig is rebuilt every ~30 ms per creature the laser crosses).
- **Fallback** (box + one Warning per entity code) only triggers for unusable shapes; none did in the vanilla or Backrooms boots
  and runs, so that path is covered by unit tests only.
- The Backrooms maps and materials are taste calls checked against shapes and lore for all 45 and in game for 7.

## 7. Taste decisions to revisit

- `HitForgiveness` 0.08; the 0.3-block broad slack; the 12 cm snap for an exact hit that enters through an undrawn side.
- Necks are not headshots (head part minus elements named neck*); players: `Head` and everything below it (hats count).
- Backrooms: shuck, hunter / agent, misglitch and bacteria bleed ichor; partygoers bleed blood; smiler and the Level 31 shadow
  get no gore (`ignore`); human-looking NPCs and bosses are never dismembered; the lure balloon has no weak spot.
