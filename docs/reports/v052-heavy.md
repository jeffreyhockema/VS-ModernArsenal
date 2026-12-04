# v052-heavy: bipods, the Thompson drum, barrel heat and smoke (0.520.0-pre.3)

> **Note (2026-12-03, user decision, branch v052-trim):** barrel heat became smoke-only before release: no LMG rate or jam penalty, the five `BarrelHeat` server options are gone and nothing is stored on the gun (`ma:heat` / `ma:heatT` are ignored); each client tracks heat on its own clock for the smoke. This report is kept as history; see docs/reports/v052-trim.md.

Branch `v052-heavy` (cut from `v051-integration` @ 049257d, worktree `~Projects\VS Arsenal-v052\heavy`). Goal: the machine guns
should feel like machine guns. Commits: 548a28e (bipods), 5cb5ff7 (drum), 43dbac0 (heat and smoke), then the in-game fixes,
the docs and this report (b280324).

## 1. Bipods (BAR, Lewis gun, M249)

**Rules** (`Shared/BipodRules.cs`, the same code on server and client, unit-tested on a table of block columns):

- The hinge sits `fwd` ahead of the eye along the bore and `drop` under the sight line (measured on the shapes by
  `tools/datagen/gen-v052-heavy.js`: M249 0.563 / 0.098 m, legs 0.211 m; BAR and Lewis likewise). A solid top
  (collision boxes, `Firearms/BipodProbe.cs`) must lie under the hinge within the reach of the legs (plus a little play) and at
  least 0.3 m above the feet. The hinge must be in free air, with a clear line from the eye.
- **Ledge** (standing, pitch -25..25): a support about chest high, 1.25 to 1.55 m (a block and a slab, a wall with the floor half
  a block lower).
- **Ground** (sneaking, pitch -35..25): a wall, rock or step one block high in front of you.
- Both rules need ADS, standing still on the ground, not sprinting, jumping or swimming, and not on a mount or the tripod
  (the tripod wins). A reload keeps a standing bipod. Hysteresis 5 cm / 3 degrees while it stands.

**Authority**:

- The server checks every 100 ms per player holding a bipod gun and publishes `ma:bipod` (0 / 1 / 2) as a watched attribute.
- Gameplay multipliers follow the server's value through an eased weight: recoil x0.4, sway x0.3, spread x0.7 (server options
  `EnableBipods`, `BipodRecoilMult`, `BipodSwayMult`, `BipodSpreadMult`).
- The shooter's client runs the same rules only to unfold the legs at once (prediction). After 400 ms of disagreement the
  server wins.
- Others hear the click-thunk from the server; the shooter plays his own copy (`bipod-deploy1..2`, `bipod-fold1..2`,
  synthesized by `tools/ballistics/gen-heavy-sounds.js`, loudness ladder row `weapon/bipod` = handling, sound test "bipods").

**Legs**:

- First person: `viewmodel.json bipodParts`.
- Third person: `AttachmentRenderer` keeps 5 pose stages per gun mesh. The stage comes from `BipodVisuals`: the own weight for
  yourself, the watched attribute for others.
- The BAR got its bipod on the model (`tools/modelgen/gen-v06g.js`). The Lewis and M249 already had folded legs.

## 2. Thompson 50-round Type L drum

- `attachment-drum50`: magazine slot, Thompson only (`compatibleGuns`). Effects: x2.5 capacity (50 rounds), reload x1.5
  (new `AttachmentProps.ReloadMult`: 2.6 s becomes 3.9 s), ADS time x1.1.
- Model: real size, 6.75 in = 171 mm across, from inset axis-aligned slabs (`tools/modelgen-misc.js`, zfight 0). The new
  `hideGunElements` hides the stick magazine of the gun model in first and third person.
- Reload clips per magazine attachment (`attachClips`): `tommy-drum-empty` / `tommy-drum-tactical`, in which the drum slides out
  to the left and the new one comes in from the left.
- Recipe: steel grid recipe, 4 steel ingots around a steel firing mechanism (attachments are grid recipes).
- Handbook: section on the machine gun page, the bench page and the Thompson slot list. No rusted or loot entry: no
  attachment has one.
- Checks:
  - Camo: the Thompson takes no finishes (walnut and blued steel), so nothing to do.
  - Gun rack and sling: they draw attachments through `AttachmentRenderer`; see the shots.
  - Quivers compat generator: it lists guns and cartridges, not attachments, so it is unchanged.

## 3. Barrel heat and smoke

**Heat** (`Shared/BarrelHeat.cs`):

- Stored on the stack (`ma:heat` + `ma:heatT`, UTC seconds), so a stowed hot gun stays hot and cools on its own clock.
- Per shot: `powder grains / (4444 x barrel kg)`. Cooling time constant `25 + 35 x kg` s, x0.6 for the Lewis gun's jacket.

Heat after sustained fire, ignoring the little cooling during the burst:

| gun | per shot | cooling (s) | after 1 magazine | after 100 rounds |
|---|---|---|---|---|
| M249 | 0.0041 | 71 | 100: 0.39 (in game: 0.387) | 0.39 |
| BAR | 0.0059 | 85 | 20: 0.12 | 0.55 |
| Lewis | 0.0046 | 54 | 47: 0.21 | 0.43 |
| Thompson | 0.0025 | 38 | 50: 0.12 | (smoke only) |
| M4A1 | 0.0073 | 51 | 30: 0.21 | (smoke only) |

**LMG penalties** (server-authoritative):

- Above 0.35 the time between rounds grows to at most 1/(1 - 0.15) and the jam chance to at most x2, linearly to full heat.
- Server options: `EnableBarrelHeat`, `BarrelHeatMaxRateLoss`, `BarrelHeatMaxJamMult`, `BarrelHeatGainMult`,
  `BarrelHeatCoolingMult`.
- The client predicts the slower rate from the larger of the stack's value and its own shot model, so it never fires faster
  than the server allows.

**Smoke** (`FirearmClient.Smoke.cs`, client setting `BarrelSmoke`, default on):

- Every gun, own and other players'. Starts at heat 0.10 and is full at 0.7. It begins 0.25 s after the last shot and lasts
  2 + 7 x strength seconds.
- Drawn through `SoftSmoke`. Budget: at most 6 wisps per check, others within 48 blocks.

**Glow**: skipped. The third-person barrel is not a separate mesh and no shader input exists for a per-element emissive tint;
doing it cleanly needs a mesh split per gun.

## 4. In-game check (AutoShot)

How the check ran:

- Script: `tools/shapepreview/autoshot/v052-heavy-shots.js`, launcher `v052-heavy-run.ps1`. It used the AutoShot lock and the
  scratch data path `%TEMP%\ma-v052-heavy\vsclient`.
- 3 rounds of 42 to 61 shots, at 1280x720.
- New shot key `"sneak": true`: it holds the real sneak key, so the server sees the crouch (`VmDebug.Crouch` only bends the
  view model).
- Dev-only log lines (only under the AutoShot harness) show what muted sound and frozen frames cannot:
  - `bipod deploy/fold (predicted, server ...)`;
  - `barrel heat ... after N rounds`;
  - `barrel smoke wisp N`.

Shots, all from round 3 (the final code, except the last smoke tweak):

| | |
|---|---|
| ![M249](img/v052-heavy/bipod-m249.jpg) | **M249**. Top: ADS standing at a one-block wall stays folded (too low standing); third person. Middle: crouched behind it (Ground), first person ADS; a reload keeps the bipod, so the dropped sights show the **legs down in first person**; through glass, third person. Bottom: standing at a block and a slab (Ledge), first person and third person through glass and stone. |
| ![BAR](img/v052-heavy/bipod-bar.jpg) | **BAR**, same layout. The new BAR bipod unfolds in first person (reload frame). |
| ![Lewis](img/v052-heavy/bipod-lewis.jpg) | **Lewis gun**, same layout. Long legs under the barrel jacket, first person. |
| ![M249 legs](img/v052-heavy/bipod-m249-tp-legs.jpg) | Third person, Ledge, through a glass wall: the M249's legs hang from the hinge onto the slab. |
| ![drum](img/v052-heavy/drum.jpg) | **Thompson drum**: hip, ADS, inspect, a keyframe of the drum reload and a live reload frame (the new drum comes in from the left), on the rack (wall granite, guns from an earlier round lie on the ground), slung on the back, third person front and side. The stick magazine is hidden in every view. |
| ![rack](img/v052-heavy/drum-rack.jpg) | Gun rack: the top Thompson has the drum, the bottom one its stick magazine. The drum hangs over the lower gun's receiver (rack spacing). |
| ![smoke](img/v052-heavy/smoke.jpg) | **Smoke** after a 100-round M249 burst (log: heat 0.387 after 100 rounds, rate x0.99, smoke strength 0.48). Cold, during the burst (the existing muzzle smoke), then 0.4 / 1.2 / 2.0 / 3.2 s after: wisps in third person, a thin wisp over the muzzle in first person. |
| ![smoke close](img/v052-heavy/smoke-tp-close.jpg) | Third person, 1.2 s after the burst. |

Sounds (muted under AutoShot, checked through the log): 12 `bipod deploy` and matching `fold` lines in round 3. Each names the
sound (`modernarsenal:sounds/weapon/bipod-deploy` / `-fold`), and later lines show the server's value agreeing
(`server Ground` / `server Ledge`). No `[Error]` and no Modern Arsenal warning in the client or server log. The game's own
`NullReferenceException` in `GuiScreenRunningGame.RenderToPrimary` at quit is the known AutoShot exit crash (after the last
capture).

### What the rounds found and fixed

1. **Round 1: the bipod never deployed.**
   - Cause: `BipodRules` treated level pitch as 0 and yaw 0 as -z, while VS uses `Pos.Pitch` level = PI and the view vector
     `(-cos p sin y, sin p, -cos p cos y)` (`AimMath.Forward`).
   - The unit tests used the same wrong convention, so they passed.
   - Fixed with `BipodRules.Elevation`. The tests now pass VS angles, and a new theory `HingeUsesTheGamesViewVector` pins the
     hinge to `AimMath.Forward`.
2. **Round 2: the third-person legs never unfolded on a plain gun.**
   - Cause: `AttachmentRenderer.ApplyToRender` returned before it looked at the bipod stage when the gun had no attachment
     and no finish.
   - Fixed: a bipod stage above 0 now always gets the posed mesh. The round 3 glass shots show the legs.
3. **Rounds 1 and 2: the smoke was invisible in daylight.**
   - The first wisps were 0.15 m at 20 % opacity, and only some checks spawned one.
   - Now the own gun spawns one wisp every check while smoking: 0.4 to 0.75 m in third person at 30 to 65 % opacity, and
     thinner in first person.
   - After round 3 the wind share was lowered from 0.55 to 0.3, because the column drifted about 1 m downwind of the muzzle.
     Not re-shot.
4. **"A fence" removed from the ledge examples** (README, FAQ, CHANGELOG, handbook text in all 9 languages).
   - A wooden fence's collision box is only 1.31 m high and a quarter block thick.
   - The hinge reaches it only when you stand pressed against it, and never with the Lewis gun.

### What players will see that is not ideal (decisions for the lead)

- **Third person, crouched**: the game's crouched aim pose (vanilla sneak, plus our torso follow) holds every gun about 25 to
  30 degrees nose-down and lower than the sight line. Behind a wall the gun and its deployed legs are inside the block for
  observers (see the stone `2ground_tpside` tiles). This is not new; any gun aimed crouched over cover does it.
  - Fix: a bipod / crouched-aim pose in `tools/tppose` that raises and levels the gun when `ma:bipod` is set.
  - Not done here: it is the third-person pose system's scope and needs its own tuning round.
- **Third person, standing**: the gun sits at about slab height, so on a stone ledge the legs are inside the support. Through
  glass they show correctly.
- **First person ADS**: the legs are below the sights and hidden by the gun, as on the real guns. They show during a reload or
  when you lower the gun.
- **Ledge looking down**: a fresh Ledge deploy needs the look within a few degrees of level. Looking 8 degrees down drops the
  hinge into a 1.5 m ledge; a bipod that already stands keeps it (hysteresis).

## 5. Checks

- `tools/release.ps1 -Models -Textures -SkipBoot`: every step passes up to `lang-coverage`, which fails exactly as on 049257d
  (223 missing keys and 28 tag mismatches per language, the base numbers).
- The remaining validators, run by hand:
  - `check-guide-links`: 895 links, 0 broken.
  - `test-ballistics`: passed.
  - `loudness --check`: OK.
- `dotnet test tests/ModernArsenal.Tests`: **793 passed**, 0 failed. The 34 heavy tests are in `HeavyV052Tests.cs`.
- `build.ps1`: 0 warnings, 0 errors, zip 9927 KB.
- `boot-test.ps1 -FailOnError`: `errors=0`, `Modern Arsenal 0.520.0-pre.3: 25 guns (0 disabled)`, bridge self-test OK.

## 6. Unverified

- Other players' view of the legs and the smoke: a single client only. The code path is the watched attribute plus shot
  packets.
- Barrel heat jams and the slower rate in a real long fight. The log shows the rate factor only reaching x0.99 at 100
  rounds; the penalties are unit-tested.
- The final smoke wind share (0.3) and the BAR / Lewis smoke.
- The bipod click by ear.
