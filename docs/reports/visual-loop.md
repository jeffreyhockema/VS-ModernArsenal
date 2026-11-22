# Visual polish loop (in-game screenshots)

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Goal (user): "Do another detailed pass on the visuals ... launch the client and grab screenshots ... until we really have a polished AAA-quality product. Take a closer look at the animations, how the user sees the animations, the positions of the guns, etc."

Method: the AutoShot harness (`src/Debug/Client/AutoShot*.cs`, env-gated, see `docs/DEVELOPMENT.md`) drives the real VS 1.22.7 client on a scratch data path and captures PNGs (1600x900, FOV 70, GUI scale default). Every round captures the shot list for all 14 guns, then every capture is reviewed (contact sheets per gun and per topic) and critiqued like an AAA FPS art/animation director (CoD / Battlefield reference). Fixes go into `config/viewmodel.json`, the view-model code and the model generators; then the round is re-captured.

## Round 0: harness bring-up (smoke runs)

Problems the harness itself surfaced, all fixed:
- A fresh world opens the character-creation dialog; the singleplayer game pauses when the window loses focus (`pauseGameOnLostFocus`), which also stops server ticks. The harness confirms the dialog and keeps the game unpaused; the scratch settings turn the focus pause off.
- Commands through chat cluttered the HUD; they now go to the in-process server through a queue.
- HUD clutter (intro tip, minimap, coordinates, block info) is turned off in the scratch settings only.
- **Real bug found: quitting the game while holding a gun left "hide first-person hands" switched on for good.** VS saves `clientsettings.json` before mods are disposed, so the restore on exit never reached the file, and the crash-recovery file had already been deleted. `FpHandsHider.Restore` now saves the settings right away and keeps the recovery file until the save succeeded. It also only resets the setting when it is still on (review #10: never override a choice the player made mid-hold).
- **Harness artifact, not a game bug:** `/time stop` also freezes the particle simulation, so the first rounds showed no muzzle flash, smoke or casings at all. The harness now keeps time running at calendar speed 0.002 instead.

## Round 1 (baseline: 1106 captures, all 14 guns)

Shot list: hip, ADS, sprint, crouch, kick (frozen recoil peak), 4 walk-bob phases, ADS-in and sprint-in sequences, empty-reload strip (13 keyframes), tactical reload, pump/bolt cycle, shell insert and pump rack, unjam, fire-mode, inspect, slide lock, fired frames, attachments, five lighting scenes (open day, chalk wall, shade, torch-lit cave, dusk, night), third person (front / side / back, hip and ADS), hotbar icons and dropped guns.

### Critique (art-director view)

| Area | Issue | Severity |
|---|---|---|
| Framing, all long guns | Sat so low that only the top rail and barrel were visible; receiver, magwell and BUIS hidden behind the ammo HUD. Read as "a stick poking out of the corner". | high |
| Framing, RPG-7 | Mostly off-screen: a stubby block at the right edge, the tube length unreadable. | high |
| Sprint | Every gun dropped behind the HUD into the corner: the gun "disappears" when you sprint. | high |
| Lighting | Black guns (M4, MP5, UMP, SCAR lower) read as near-black silhouettes even at noon; no form or material read. Night: invisible. | high |
| ADS, M249 | The carry handle stood on the sight line: a T-shaped post exactly on the crosshair. Rear sight lower than the top rail. | high |
| ADS, UMP45 | Solid front-sight block: no post visible. | high |
| ADS, RPG-7 | Looking straight into the back of the PGO-7: a black square over the crosshair. | high |
| ADS, M4A1 | Rear sight was a notch block: a big dark slab, not the M4's aperture. | medium |
| ADS overall | View-model ADS FOV 42 made the rear of every receiver huge. | medium |
| Muzzle flash | (in normal play) square glowing particle quads, blocky; in first person they also cover the front sight. | medium |
| Recoil | Rifle kick barely visible at hip; pistol kick reads as a lurch with too much random roll. | medium |
| Bolt / pump cycle | M40A3 bolt is on the far (right) side: the bolt cycle is invisible. | medium |
| Third person | Player nametag (account name) shown in TP shots; one-handed "lantern" hold with the arm straight out. | high (privacy) / taste |
| HUD | The ammo panel's dark box sits on top of the gun's receiver at hip for every gun. | medium (not my file) |
| Dropped gun shot | The harness dropped the gun inside the creative pickup radius: picked up instantly. | harness |
| Reloads | Readable: the gun rolls to show the magwell, the magazine drops and seats; good. | ok |
| Inspect (new) | Reads well: right side up, then the left side / top, magazine tap. RPG barely moves. | ok |

### Fixes

- **Hip poses re-framed** from an in-game A/B (3–4 variants per class): higher and further left, more cant (rifle `[0.15, -0.026, 0.38]` rot `[-7, 9, 3]`, SMG, shotgun, sniper, LMG, Barrett and pistol to match). The receiver side, magwell and sights now sit above the HUD.
- **Sprint:** CoD-style canted carry for long guns (`rot [-55, 30, 0]`, visible in the lower right), muzzle-up pistol sprint (`[-15, 25, 25]`).
- **RPG-7:** new hip pose with the tube and warhead in view; ADS through the real iron sights (front post over the warhead).
- **View-model lighting** (`config/viewmodel.json` `lighting`): exposure 1.18, world drop shadow on the gun at 60 %, minimum effective light 0.14 (computed like the shader's `applyLight`: max(sun × ambient, block light)), and block light sampled every frame with VS's entity rule (feet / feet + 1), eased over 0.15 s. A/B-tested in 5 scenes against vanilla held items.
- **Muzzle flash, first person:** new `MuzzleFlashFx` sprite renderer (camera-facing star + two crossed side flames along the barrel, additive glow with bloom, random variant and roll, ≥ 2 frames even on a hitch); procedural texture from `tools/shapepreview/fxgen.js`. Own-shot smoke reduced to thin wisps. Third person / other players keep the particle flash.
- **Dynamic muzzle light (new, feasible):** VS 1.22.7 exposes `IRenderAPI.AddPointLight` (used by lightning). `MuzzleLights` adds a 75 ms warm point light (range 6.5 / 9 blocks) per unsuppressed shot; terrain, entities and the gun are lit. Toggle: `viewmodel.json` `muzzleLight`; respects the player's "max dynamic lights" setting.
- **Sights (generators):** M4A1 flip-up BUIS with a 0.3 u peep aperture centred on the sight line (`gen-a.js`); UMP45 hooded front sight with a thin post (`gen-a.js`); M249 leaf rear sight with a 0.5 u notch, taller front post, carry handle moved to the left of the barrel as on the real gun (`gen-b.js`). zfight 0, conn 1 component each. ADS view-model FOV 42 → 48.
- **Recoil:** rifle kick 0.034 / 3.4°, SMG 0.025 / 2.8°, LMG 2.6°, pistol 0.024 / 8.5° with roll 2 → 1.2 (a muzzle flip, not a lurch).
- **Bolt / pump:** M40A3 bolt cycle and bolt reload cant the gun 28–34° so the bolt on the right side is visible; pump cycle cants 9°.
- **Inspect** (new): data-driven clips `inspect-pistol/smg/rifle/heavy/launcher` (categories `clips.inspect`), hotkey **I** (free in vanilla 1.22.7; rebindable), interrupted by firing, ADS and sprint.
- Harness: nametag hidden in scenes, shotgun shell pose reset between shots, dropped guns placed 3.2 blocks away.

## Round 2 (all 14 guns re-captured with the round-1 fixes)

### Critique

| Area | Issue | Severity |
|---|---|---|
| Hip framing | Fixed: every long gun now shows receiver side, magwell top and sights above the HUD; consistent visual weight across classes. | ok |
| Sprint | Fixed: canted carry, readable and dynamic. Pistols raise muzzle-up (CoD pistol sprint). | ok |
| RPG-7 ADS | Iron sights work but the PGO-7 body looms as a black block in the upper left of the sight picture. | high |
| RPG-7 reload | The warhead floats far in front of the launcher in mid-air (4.5 u ahead of the muzzle, the gun pitched up). | medium |
| Shotgun shell insert | The gun rolls to the loading port but no shell is ever seen: reads as "the gun wiggles". | medium |
| Muzzle flash sprite | Daylight: good (star + side flames). Night: invisible. | high (bug) |
| Night | Gun invisible at night (min light 0.14 too low); own-shot smoke lit into opaque orange boxes by the muzzle light. | medium |
| M249 ADS | First attempt: the generator's 0.25 u grid closed the 0.2 u notch into a solid block. | high (bug) |
| Lighting by day | Black guns now read as dark grey with form (top faces, rail ribs, seams). | ok |
| Third person | Nametag gone. Hold pose unchanged (one-handed, arm extended). | taste |

### Fixes
- **RPG-7: PGO-7 optic picture.** New data-driven `guns.<id>.adsOverlay` in `viewmodel.json`: at full ADS the gun is hidden and an optic overlay is drawn exactly like the sniper scope (`OverlayRenderer.ScopeTexOverride`). `tools/shapepreview/fxgen.js` generates `textures/gui/pgo7-overlay.png` (range chevrons 200–500 m, lead ticks, stadiametric range finder, soft vignette). ADS goes through the optic axis again, like the snipers.
- **RPG-7 reload:** the warhead now rises from below the muzzle, lines up 2 u ahead of the tube and slides in; the launcher tilts so the muzzle faces the screen centre.
- **Visible shotgun shells:** `shell_load` + `shell_load_head` elements in the 870 and SPAS-12 (`gen-b.js`), sitting fully inside the receiver at rest (invisible in every view, GUI included); new view-model part `shell` with a track in `shell-insert`: the shell appears below the loading port, rises with the dip and is pushed in.
- **Flash sprite at night:** I had passed `fogMinIn = 1`, which is the minimum fog *amount*, not a distance: the flash was fully fogged (sky colour by day, black at night). Fixed (and the daytime flash now has its real warm colours).
- **Night readability:** minimum light 0.28 (a dim, readable silhouette; A/B 0.14 / 0.22 / 0.30). Own-shot smoke: 1–2 small, faint wisps.
- **M249 notch** rebuilt on the 0.25 u grid (0.5 u notch). Verified at ADS.
- Harness: the backdrop wall moved to 12 blocks so no block-selection box appears in the shots; fresh desert world for round 3.

## Round 3 (all 14 guns, 1120 captures) + final checks (44 + 7 captures)

### Critique
| Area | Finding | Status |
|---|---|---|
| ADS, all 14 | Every sight picture is correct: M4 peep aperture, UMP hood + post, M249 notch + post, AK / SCAR / shotguns / pistols posts, sniper scopes, RPG PGO-7 reticle. | ok |
| Muzzle flash | Warm star + side flames at the drawn muzzle in sun, dusk, cave and night; the point light lights the gun and the ground at night and in the cave. | ok |
| Night idle | A dim but readable silhouette (min light 0.28). | ok |
| Shell insert | The shell is visible below the port and pushed in. | ok |
| RPG reload | The warhead rises from below and is guided into the muzzle. Without hands it still floats: a design limit of "no arms". | taste |
| Red dot | The lens and dot are centred at ADS on every gun tested (M4, AK, MP5, 870, M249). With the M4's new taller aperture BUIS the red dot was still clear, but the ACOG eyepiece was blocked. | bug → fixed |
| ACOG | Aligned (axis 1.25 u is right) but the rear lens is opaque: ADS showed a dark disc. | high → fixed |
| Camo finishes / rusted guns (other agents' features) | Camo (desert, gilded, arctic, woodland, urban) renders correctly through the view model; rusted guns use the vanilla held-item path. | ok |

### Fixes
- **Flip-up sights fold under an optic:** new `guns.<id>.foldWithOptic` (element names) drops the M4's BUIS from the view-model body whenever an optic attachment is mounted.
- **ACOG sight picture:** new `opticOverlay` map (optic attachment code → overlay) shown at full ADS like a scope; `fxgen.js` draws a TA31-style overlay (red chevron, bullet-drop ladder, stadia). The mesh set records the mounted optic's overlay, so it costs nothing per frame.
- Harness: `/mashot give` takes a camo finish; `run.ps1 -PackOnly` builds the dev zip without launching the client.

## Stop criterion and remaining taste questions

After round 3 nothing is left that I would still flag as an art director within the agreed design (no first-person arms). What remains needs a decision from the user:

1. **No first-person arms.** Magazines, shells and the RPG warhead move on their own; AAA shooters always show hands for these. Custom arms were declined earlier; they would be the single biggest step toward a CoD look.
2. **Third-person hold.** Every gun is still held one-handed with the arm out (`holdinglanternrighthand`). Vanilla `bowaim` (holds its last frame, left arm forward, right hand at the cheek) would give long guns a shouldered two-handed pose; it is usable now that the FP hands are hidden. It needs emulator support for the last animation frame, re-derived `tpHandTransform`s and a merge into the item JSON (DATA-owned), so it was not done here.
3. **Ammo panel box.** The ammo HUD's dark box sits on the gun's receiver at hip for every gun (CoD uses plain shadowed text there). `HudAmmo.cs` is not mine; suggestion: drop the `AddGameOverlay` background or make it ~20 % opacity.
4. **Sprint style:** canted carry (now) vs. a muzzle-up "tactical sprint" (A/B variant `sp2`, also tested).
5. **ADS view-model FOV** 48 (now): lower = bigger, more "in your face" receivers; higher = smaller.
6. **Night brightness of the gun** (`lighting.min` 0.28): realism vs. readability.
7. **Muzzle flash size / style** (`MuzzleFlashFx` sizes; the texture is procedural and can be replaced by hand-painted art).

Gallery: `docs/screens/` (21 final shots + 6 before/after pairs).
