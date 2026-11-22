# v0.4 gore: reliable wound marks on bodies, head bursts instead of flying heads

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

User report: *"the bullet splat marks aren't very consistent on the target dummies or animals like the polar bear and boar
[...] maybe only on certain surfaces of the animal? [...] the heads popped off the boars seemingly too easy and it popped off
as a whole piece."*

## 1. Why marks appeared only part of the time (root causes)

A deterministic diagnostic (below) fired a grid of rays at every body and counted, per direction, how many rays crossed the
hitbox (what a bullet needs to "hit") and how many of those left a mark a player can actually see. With the v0.3 placement only
**33 – 77 %** of hits did, on every creature, from every side. Four causes, in order of weight:

1. **Hits that missed every model element were dropped (no fallback).** Bullets hit the axis-aligned *selection box*, which is
   much bigger than the body in places: the boar's box is 0.99 × 0.8 around a body that is narrower and sloped, the target
   dummy is a 1-block box around a 3-pixel post, and the **polar bear's selection box is 2.1 × 2.9 blocks** around a 1.3-block
   tall bear. v0.3 looked for the nearest element within 0.25 blocks and otherwise placed nothing (only the spray, floating in the
   air at the box face). 10–35 % of all hitbox hits, more on the bear.
2. **The 0.25-block fallback put the mark on whichever side of the nearest box the closest point was on**: very often a side
   that is edge-on or facing away from the shooter (the side of the dummy's post, the top of a leg, the far side of a snout). In
   the grid these are the "away" marks: 20–40 % of all hits. They exist, but nobody can see them.
3. **Marks on sides that are not drawn.** The slab test treated every element as a closed box, but vanilla shapes leave many
   sides undrawn: buried joint faces (the pig's `Midsection` west side, `Neck` east side), fur fringes with three faces, and
   the polar bear draws its body / leg bottoms as separate zero-thickness planes (so `body`, `shoulders`, `abdomen` and every
   leg have no `down` side). A mark there is inside the body or floats. (Hidden side: 1–8 % per direction.)
4. **Client culling of new wounds.** Every wound change rebuilds all anchors, and a new anchor reported the creature's FEET as
   its position until its first matrix; the attached-decal store frustum-culls by that point (1.5-block sphere) *before* it asks
   for the matrix. Feet off screen (close up, scoped, a big bear) = every new mark stayed invisible until the feet came into view.

Checked and found fine: the element transforms (rotations, child chains, `ScaleX/Y/Z`, the model matrix with yaw + 90°, pitch,
roll and the `Y2/2` pivot all match the client's `loadModelMatrix`), back-face culling (the decal pass disables culling), the face
basis winding (U × V = N on all 6 sides), the decal lift / depth pull, the attached cap (512) and distance culling.

## 2. What changed (files)

Wound placement (server, `ModernArsenal/src/Gore/Body/`):
- `ElementRaycast.cs`: `Cast` now tests every element **side by side**: a ray stops only on a side that is drawn and that it runs
  *into*. New **snap fallback** (`Snap`): when the ray crosses the hitbox but no drawn side, the mark goes on the drawn side
  closest to the ray that faces the shooter (cosine ≥ 0.26 preferred, then any facing side), within 3 blocks, skipping points
  buried inside another element. `WorldNormal` / `Facing` use the inverse transpose (non-uniform element scales). The v0.3 test is
  kept as `CastLegacy` for the before / after numbers only.
- `BodyShapeInfo.cs`: `FaceMask` (drawn sides per element) and `FaceSource`. The server's shapes have no faces any more
  (`ShapeElement.FreeRAMServer` nulls `FacesResolved`), so:
- `ShapeFaceMasks.cs` (new): re-reads the faces from the shape asset (base + alternates + overlays, by element name; cached).
  Initialised in `GoreBodyModule.StartServerSide`.
- `BodyServer.cs`: `PlaceEntry` (3 blocks before the hitbox point, 6 long, snap 3 blocks): every bullet that hits the hitbox
  leaves a mark. The pellet's `HitRel` moves onto the surface, so entry sprays / drips start on the body, not in the air.
- `BodyMath.cs`: pure `ModelMatrix(...)` overload (tests, diagnostic).
- `WoundAnchor.cs`: the initial position is the body's middle, not its feet (cause 4).
- `GoreConfig.cs`: `MaxWoundsPerEntity` default 16 → 24 (a rifle hit with an exit uses two records; with 16, a short burst at a
  bear already evicted the first marks). Existing config files keep their value.

Diagnostics:
- `RayGridDiagnostic.cs` (new, pure): n × n grid of parallel rays from 7 directions (front, back, left, right, top, front-high,
  rear-quarter) at the selection box, each run through `CastLegacy` and `Cast`; classifies each mark as visible / visible graze
  / on a hidden side / facing away / buried.
- `/arsenal gore raygrid [n=12] [brief|elements|self]` (server, controlserver): on the looked-at body with its live server pose
  and face masks; `self` = the calling player. Lang key `cmd-gore-raygrid-desc` in `docs/lang-keys-gore-body.json` (merged into
  `en.json`; the other languages are missing that one key, see lang-coverage).
- `.mawounds [range=16]` (client): every live wound anchor within range, checked in the CLIENT's pose: drawn this frame, on a
  drawn side, not buried in another element. `/mawoundsdev` forwards it for the AutoShot harness (only when MA_AUTOSHOT is set).
- Harness (`src/Debug/Client/AutoShot.cs`, `AutoShotRunner.cs`): `/mashot turn <deg>`, `/mashot place <dist> [lateral]` (rotate /
  move the last spawned creature), shot key `"aimPart": "<element>"` (aim at an element as the client draws it).
  `make-shotlist.js` preset `gorefaces`.

Head bursts and limb thresholds:
- `CaliberProfiles.cs`: new `HeadBurstChance`, `HeadBurstRange`, `HeadBurstPointBlank`, `HeadBurstMinPellets`;
  `SeverHeadOnKill` is ignored (kept so old files load).
- `BodyServer.cs`: a head never comes off as an intact piece any more. `HeadBurstRoll` (pure, unit-tested) + `BurstHead` +
  `SpawnBurstBits`; `FullGib` bursts the head instead of flinging it; explosions burst a head within `HeadBlastRadius`
  (1.1 blocks × creature size) of the blast centre and never sever a head whole.
- `GoreServerHooks.cs` (`GoreBodyOutcome.HeadBurst`), `GoreEnums.cs` (`GoreHitFlags.HeadBurst = 32`), `GoreServer.cs` (flag),
  `GoreFxClient.cs` (`HeadBurstFx`: big burst + gib burst + mist in the creature's own fluid, burst sounds; the stump fountain
  comes from `Severed` as before).
- `MAEntityGib.cs` (`ma:gibLife` lifetime override, `IsBurstBit`: not interactable), `GibRegistry.cs` (transient bits are evicted
  first at `MaxGibs`), `GibMeshBuilder.cs` (`BuildBurstBit`: a seeded 1–3.5 px cuboid, `skin` = a window of the creature's own
  texture, `bone` / `flesh` / `ichor` / `scrap` = the W4 chunk textures; nothing at all below the Full level), `MAGibRenderer.cs`
  (bits land with a tiny splat and no thud each).
- `config/gore/calibers.json`: the tuning below. `docs/GORE_ARCHITECTURE.md` §3.4, §5.2, §6.4 and §7 updated.

Tests (`tests/ModernArsenal.Tests/GoreRaycastTests.cs`, new; the mod got `[InternalsVisibleTo("ModernArsenal.Tests")]` in
`Gore/Body/TestsAccess.cs`):
- the grid on the vanilla boar, polar bear, wolf, whitetail deer, drifter, player (seraph) and the dummy, loaded from
  `G:\Games\Vintagestory\assets\...` (override with `VS_ASSETS`), rest pose, yaw 0 / 0.7 / 2.4: every hitbox hit must give a
  mark and every direction > 95 % visible;
- a rotated (45°), 2×-scaled child element is hit on the side facing the ray, and agrees with the slab test on a closed box;
- a side that is not drawn is shot through to the next drawn side (v0.3 stopped on it);
- a ray beside the dummy's post snaps to the post's front (v0.3: its side);
- face masks from the shape and from named asset masks agree;
- the head rules per calibre (`GoreHeadBurstTests`).
All 91 tests pass.

## 3. Results: per-direction hit → visible-mark rates

`/arsenal gore raygrid 12` in game (live server pose: the shadow animator for living creatures, real faces from the assets),
v0.3 placement vs. now. "visible" = a mark on a drawn side that faces the shooter and is not inside another element (grazes
on a side hit at > 80° count as visible). Every row: hitbox hits → marks is now 100 % (before 60–100 %).

| body (alive unless noted) | front | back | left | right | top | front-high | rear-quarter | all |
|---|---|---|---|---|---|---|---|---|
| boar (pig-eurasian-adult-male) | 38 → 100 | 33 → 100 | 55 → 100 | 55 → 100 | 53 → 100 | 51 → 100 | 77 → 100 | **52.6 → 100** |
| boar corpse (lying) | 91 → 100 | 84 → 94 | 100 → 100 | 97 → 97 | 81 → 100 | 89 → 100 | 90 → 100 | 89.2 → 99.1 |
| polar bear (bear-polar-adult-male) | 44 → 100 | 44 → 100 | 50 → 100 | 50 → 100 | 56 → 100 | 60 → 100 | 67 → 100 | **54.1 → 100** |
| target dummy | 35 → 100 | 35 → 100 | 50 → 100 | 50 → 100 | 100 → 100 | 65 → 100 | 62 → 100 | **54.0 → 100** |
| wolf | 37 → 100 | 30 → 100 | 57 → 100 | 57 → 100 | 39 → 100 | 40 → 100 | 72 → 100 | **47.6 → 100** |
| deer (whitetail male) | 36 → 100 | 33 → 100 | 47 → 100 | 47 → 100 | 42 → 100 | 43 → 100 | 70 → 100 | **48.8 → 100** |
| drifter | 87 → 100 | 80 → 100 | 35 → 100 | 35 → 100 | 81 → 100 | 73 → 100 | 96 → 100 | **68.6 → 100** |
| player (seraph, with the default clothes) | 70 → 100 | 70 → 100 | 55 → 100 | 48 → 100 | 50 → 100 | 73 → 100 | 66 → 100 | **62.9 → 100** |

(The corpse row is the 9mm-killed boar lying on its side: 3 of 324 marks land inside a neighbouring element in the death pose.)
Offline, rest pose, 16 × 16 grid at three yaws (unit test): worst single direction now 97.2 % (drifter) to 100 %, totals
99.5–100 %; v0.3 totals 35–75 %.

Client side (`.mawounds` after real shots, client pose and the client's own ModelMat): 57 of 59 marks drawn on a visible,
free side (96.6 %); the two exceptions were marks that the server pose placed a few pixels inside a neighbouring element the
client had animated elsewhere (see limits).

## 4. Head bursts (Task 2)

Rule (`BodyServer.HeadBurstRoll`; needs a KILLING hit — or a corpse hit — whose round struck a head element directly; a mark
that was only snapped there, or the hitbox's "headshot" band, does not count):

| calibre | class | head result |
|---|---|---|
| 9mm, .45 ACP (all ammo) | Pistol | never: wounds, sprays, exit only |
| 5.56, 7.62x39 (all ammo) | Intermediate | never (hard rule in code, whatever the file says) |
| 7.62x51 (SCAR-H, M40A3) | FullPower | 25 % (HP 35 %) within 8 blocks, never beyond |
| 12 ga buckshot | Buckshot | ≥ 3 pellets in the head: certain within 1.5 blocks, 30 % within 3 blocks |
| 12 ga slug | Slug | certain within 2.5 blocks, 30 % within 6 blocks |
| .50 AE (Deagle) | Magnum | certain within 2.5 blocks (point blank), never beyond |
| .50 BMG (Barrett) | AntiMateriel | always |
| explosions | – | full gib → the head bursts (bits), the limbs fly as pieces; a lesser killing blast bursts the head when its centre is within 1.1 blocks × size of the head |

All of it × `SeverChanceMult`, only with `DismembermentEnabled`, never for players or humanoid NPCs (the existing guards), and
the bits are drawn only at the Full gore level. v0.3 for comparison: 7.62x51 headshot kill → intact head 80 %, buckshot 60 %,
slug 80 %, .50 AE 35 % at any range — which is why boar heads "popped off too easily".

Limbs (intact pieces, as before) are a little harder to cut off: severLimbOnKill 7.62x51 0.5 → 0.3, .50 BMG 1.0 → 0.85,
buckshot 0.4 → 0.25 (and only within 3 blocks instead of 4), slug 0.6 → 0.4; severOnCorpse 0.35 / 0.8 / 0.3 / 0.4 / 0.1 →
0.25 / 0.6 / 0.2 / 0.3 / 0.05; 7.62x51 minSeverDamage 12 → 16 (a SCAR-H body hit, 9.5, never severs; the M40A3, 28, can);
explosion severFalloff 0.25 → 0.35, gibFalloff 0.55 → 0.6. MinSeverDamage no longer gates the head burst (the burst has its own
per-class energy rule).

A burst: the head subtree is hidden exactly like a sever (so the shape, animator and harvest code paths are the proven ones),
its harvest share is destroyed, the neck gets a stump wound decal and the stump fountain, and 4–8 bits (by head volume, at most
MaxGibs / 4) fly out of random points of the head: skin bits in the creature's texture, bone and flesh bits in the W4 chunk
textures (ichor / scrap for drifters and mechanical creatures), 7 s ± 20 % life, share 0, not interactable, evicted first at the
gib cap. The client adds a big radial burst, a gib burst and a mist cloud in the creature's own fluid.

## 5. Verification

- Build (`dotnet build ModernArsenal -c Release`): 0 errors, 0 warnings. `build.ps1` zip; boot test
  (`tools/merge/boot-test.ps1 -FailOnError`): `errors=0`.
- `dotnet test tests/ModernArsenal.Tests`: 91 / 91.
- Validators: validate-json OK, validate-refs 0 errors, validate-completeness 0 errors, check-guide-links 0 broken,
  merge-lang --check up to date; lang-coverage: 8 errors = the new `cmd-gore-raygrid-desc` key missing in the 8 other languages
  (left to the lead, as allowed).
- In game (AutoShot, `node tools/shapepreview/autoshot/make-shotlist.js <list> <dir> gorefaces`, 1600 × 900, scratch data
  path, login copy removed afterwards):
  three runs (65 / 79 / 79 shots; the second run was void: a world left over from the first one had the hotbar on slot 2,
  so the guns were never in hand; the third run used a fresh world). Per creature and gun (M9 9mm, SCAR-H 7.62x51): one shot
  from the front, the side and the back (the creature turned with `/mashot turn 90`), one from above at 1.2–2.1 blocks, then
  five views of the marks, the raygrid and `.mawounds`. Plus head hits aimed at the head element (`aimPart`).
  - `docs/screens/gore/v04-dummy-every-face.jpg`: dummy, both guns. Holes on the front target, the back target, both torso
    sides and from above (the dummy never dies, so all four shots stay on one body).
  - `docs/screens/gore/v04-polarbear-every-face.jpg`: polar bear, both guns. Marks on the forehead, both flanks, the rump and the
    back (the bear's chest-height aim point is ABOVE its back, inside the 2.9-block selection box: every one of those shots now
    marks the bear; in v0.3 they left nothing). SCAR exits visible on the far side.
  - `docs/screens/gore/v04-boar-every-face.jpg`: boar, both guns (the boar dies after 1–2 rounds, so most marks land on the
    corpse: side wounds, back wounds, grazes from above as stretched streaks).
  - `docs/screens/gore/v04-head-burst-barrett-deagle.jpg`: .50 BMG (ADS, 10–12 blocks) on a boar, a polar bear and a wolf, and
    the Deagle at 2.2 blocks on a boar: every one a burst (server log `head burst head ... by AntiMateriel / Magnum`), the
    headless bodies afterwards with the neck stump.
  - `docs/screens/gore/v04-burst_boar_deagle_a0120.jpg`, `_a0400.jpg`, `_a1200.jpg`: the Deagle burst close up: spray, bits in
    flight (skin in the boar's texture, bone, flesh), then the headless corpse with the stump decal and the bits on the ground.
    `v04-burst_wolf_barrett_view.jpg`: the headless wolf.
  - `docs/screens/gore/v04-no-burst-9mm-m40a3.jpg`: a 9mm head hit (no burst, head stays) and four M40A3 head shots (no burst in
    this sample, expected 25 % each; the heads stay on the corpses).
  - `.mawounds` after the real shots (client pose): 57 of 59 marks drawn on a visible, free side (96.6 %); 2 were a few pixels
    inside a neighbouring element in the client's pose (see limits).
  - Logs: no `[ModernArsenal]` warning or error in any run. Every client exit logged the known vanilla
    `GuiScreenRunningGame.RenderToPrimary` NullReferenceException after "Exiting game now" (harness shutdown, seen since W1).

## 6. Known limits

- The mark sits where the round *would* have hit the drawn model. When a bullet crosses the (vanilla) hitbox but passes the
  model — above the polar bear's back is the extreme case, its selection box is 2.9 blocks tall — the mark snaps to the nearest
  side that faces the shooter, up to 3 blocks away. That is by design ("a hit always leaves a mark"); the alternative is to make
  such shots misses, which is a Firearms change (`ShotTracer`, not in this scope). Related (Firearms): `ShotTracer.IsHeadshot`
  uses the top 20 % of the selection box or ±0.3 of the eye height, so aiming at the air above a polar bear counts as a
  headshot for DAMAGE. The burst rule ignores that band and needs a real head element hit.
- Living creatures are posed on the server by the shadow animator; when the client has animated a limb elsewhere, a mark can end
  up a few pixels inside a neighbouring element (2 of 59 in the client check).
- Marks are decals on element boxes and are not clipped: a mark at a box edge can overhang it (unchanged from v0.3).
- `.mawounds` treats the client's element boxes as solid; fur planes / alpha-tested texels in front of a mark are not considered.

## 7. Taste decisions to revisit

- Burst probabilities (table above), the 2.5-block point-blank for the Deagle / slug, `HeadBlastRadius` 1.1.
- Burst bits: 4–8 bits, 7 s life, 1–3.5 px each; a third of them in the creature's own texture.
- The head's harvest share is destroyed by a burst (no head gib to harvest any more).
- Snap distance 3 blocks and the 75° facing preference of the snapped marks.
- `MaxWoundsPerEntity` 24.
