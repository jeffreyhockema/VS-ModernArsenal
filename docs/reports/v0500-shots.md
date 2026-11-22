# v0.500.0-pre.1: ModDB screenshots and cover art

Screenshots for the first public ModDB upload, taken in the real client (AutoShot harness) in a real survival world with the best
graphics settings, at 1920x1080. The images were picked by eye from about 900 candidates in 13 runs, then cropped and graded
gently (contrast 1.05, saturation 1.05, light unsharp; nothing that is not in the game). The layout follows the
"Backrooms: Survival Story" ModDB page: a 1280x360 hero banner with no text, 1280-wide progressive JPEGs (quality 88), and a
480x480 cover with the title over a screenshot.

## Images (`docs/moddb/img/`, 1280 wide, progressive JPEG q88, 66-290 KB each)

| File | Caption |
|---|---|
| `hero.jpg` | (1280x360, no text) An M4A1 with a red dot at the hip, looking over open grassland at a waterfall mesa under a crimson-orange sunset sky. |
| `01-first-person.jpg` | The SCAR-H with an ACOG, held by the gloved first-person arms, with the low sun glowing behind the mesa cliffs. |
| `02-long-range.jpg` | Looking through the M40A3's scope from the tree line on the mesa, down onto the plain about 240 m below. The **200 m** zero readout shows by the ammo counter. |
| `03-tracers.jpg` | Third person at dusk: an AK-47 firing 7.62x39 API-T, with the green tracer streak, the muzzle flash and the ejected cases. |
| `04-penetration.jpg` | A burst of 5.56 through a leaded window: the pane is shot out and the rounds carry on into the ballistic gel block behind it. |
| `05-shotgun.jpg` | The Remington 870 firing at dusk: the muzzle flash, with the forend and receiver lit by it. |
| `06-handloading.jpg` | The crafting grid with the 5.56 reload recipe (casings, primers, powder, lead, copper, the reloading press and the bullet mould), giving 19 reloaded rounds. The bags and hotbar are full of new, worn and tired cases, hulls and primers. The HUD shows 30 / 79 rounds. |
| `07-ballistics-handbook.jpg` | The handbook's "Ballistics and loads" page: the real-load explanation and the 9 mm table (bullet weight, velocity, energy, BC and the drop at 100 / 200 / 300 m). |
| `08-gunsmith-bench.jpg` | The Gunsmith Bench with a Desert Tan SCAR-H. Its ACOG, suppressor, extended magazine and foregrip sit in their slots, and the stat changes are shown in colour. |
| `09-gun-racks.jpg` | A birch wall with gun racks holding camo finishes (Woodland M4, Desert SCAR-H, Arctic M40A3, Urban M249, Moss 870, Gilded M4, Cerakote UMP, Desert Barrett) and a pistol rack above (Gilded Desert Eagle, Temporal Rust M1911, Cerakote M9). |
| `10-grenade.jpg` | The frag grenade's pin pull: the left glove hooked into the ring, with the golden sunset behind. |
| `11-rpg-reload.jpg` | The RPG-7 reload: the left hand slides the full PG-7V round, booster first, into the muzzle. |
| `12-blast-debris.jpg` | An RPG-7 rocket hitting a small plank shed: the wall is blown open and chunks of wood and dirt are in the air. |
| `13-pistol-night.jpg` | An M1911 at night in a two-handed grip, with the muzzle flash lighting the pistol, the ground and a plank wall with gun racks. |
| `14-third-person.jpg` | Third person: a shouldered Desert Tan SCAR-H with an ACOG, with the waterfall mesa behind. |
| `15-rusted-find.jpg` | Restoring a rusted AK-47 found in ruins at the Gunsmith Bench, with the kit, the firing mechanism, the barrel and the fat in place. |
| `16-gore.jpg` | (The one gore shot) A wolf brought down by 7.62x51 rounds, with a wound mark, blood splats on the grass and a small pool. |
| `17-ammunition.jpg` | Boxes of the real loads on a walnut table: 9 mm, .45, .50 AE, 5.56 (FMJ, AP, HP, incendiary tracer), 7.62x39, 7.62x51 (Match), .50 BMG, 12 gauge buck, slug, #4 buck and dragon's breath, plus a case and primers. |

Cover (`docs/cover/`):
- `cover-480.png` (480x480, the ModDB logo), `cover-1440.png` and `banner-1920x1080.png`.
- All three use the same source as the hero: an M4A1 against the sunset mesa.
- Title: "MODERN ARSENAL" in Agency FB Bold, letter-spaced and fitted to the width, with a soft shadow.
- Subtitle: "VINTAGE STORY · PRE-RELEASE" in Franklin Gothic Demi Cond, amber, between two rules.
- Treatment: a dark gradient from the top, a lighter one at the bottom, a slight vignette and light grain, as on the Backrooms cover.

## Slots not filled as asked
- **18-backrooms**: dropped on the user's instruction; the Backrooms mod was not loaded.
- **02-long-range** is weaker than asked:
  - The target is a few props (window frame, target dummy, chalk backstop) on the plain about 240 m away. It is small at the crosshair, and leaves frame the scope on the right.
  - Deer spawned 80+ blocks away never appeared on the client, so I could not scope an animal.
  - Every line of sight over this forested seed at 150-250 m ran into trees, except from the mesa top.
  - It does show the scope, the reticle and the **200 m** zero readout.
- **04-penetration** uses ballistic gel behind a window, not the target dummy:
  - 5.56 does not get through a 1 m oak plank block.
  - With the .50 BMG through planks, and with 5.56 through glass, the dummy showed no visible hole marks.

## Weaker picks the lead may want to check or re-take
- **12**: the explosion smoke is a flat square sprite, and the debris chunks are small.
- **09**: the racks are lit flatly by daylight.
- **03**: the tracer is a thin streak, and the character's head reads as a plain block from behind.
- **Sleeve colour differs between shots**:
  - The hero has olive sleeves (an earlier outfit, the nomad mantle).
  - The other first-person shots have green sleeves (the spice merchant's coat).
  - Third person uses the dark herder coat.
  - The arms take the worn clothing's colour, so this is the feature working, but the set is not uniform.
- **The sky alternates.** At site A at 18:30-18:50 the sky was crimson / orange in some runs and plain blue in others; the hero
  and 01 come from crimson / golden takes.
- **Seraph skins.** All seraph skins are fantasy tones. skin11 (tan) was used for the third-person shots; earlier takes used
  skin4, which is teal.

## Bugs and oddities seen in the shots (not fixed here, outside my scope)
- **Gunsmith Bench, restore panel:**
  - The "Mechanism" slot label wraps to "Mechanis / m".
  - The "Gun Kit" label overlaps its slot: "Kit" is drawn beside the slot.
  - Visible in `15-rusted-find.jpg`.
- **Gunsmith Bench stats:** "Durability:2000 / 2000" is missing the space after the colon. Visible in `08-gunsmith-bench.jpg`.
- **Hits on the target dummy** behind planks or glass left no visible hole marks, even though a hole in the wall shows that the
  round went through. Either the hits are not registered after penetration, or the marks are not drawn.
- **RPG detonation** shows a large flat square smoke sprite (`12`).

## Harness changes (dev only, env-gated AutoShot; no gameplay code touched)
- `src/Debug/Client/AutoShotStaging.cs` (new), with these `/mashot` subcommands:
  - `goto dx dz [dy] [abs]`: onto the terrain surface, loading the chunk first if needed.
  - `fly on|off`.
  - `placeblock`: a block with its block entity.
  - `rack`: a gun rack filled with `gun@camo` or `rusted:gun`.
  - `bench`: a Gunsmith Bench with a gun, attachments and its kit / restore parts.
  - `grid`: the player's crafting grid.
  - `invset`: any own inventory, e.g. backpack bags and their contents.
  - `dropat`: items at rest.
  - `placeground` and `groundfill`: blocks on the terrain surface, which mark a point.
  - `groundspawn`: a creature on the terrain surface, which marks a point.
- `AutoShot.cs`:
  - `wear` accepts a dress-type name (`UpperBodyOver`, `Hand`, ...).
  - The new subcommands are routed, and `AutoShotServer.LastMark` is added.
- `AutoShotRunner.cs`, new shot keys:
  - `ui`: `bench` or `inventory` opens that GUI.
  - `hbScroll`: scrolls the handbook.
  - `fov`: the world field of view per shot.
  - `aimRange`: the `aimAt` search radius.
  - `aimMark`: look at the last marked point.
- `AutoShotRunner.cs`, fix: **`tpDist` is now honoured**. It also sets the camera's private eased distance fields by reflection.
  The 0.3 notes said third person always needed 2x crops.
- `tools/shapepreview/autoshot/prep-settings.js`:
  - `MA_GFX=high`: SSAO 2, shadows 4, god rays, bloom, SSAA 1.5, far LOD, window 1920x1080 (`MA_SCREEN`).
  - It also writes the scratch `ModConfig/modernarsenal-tips.json` with tips off.
  - The default harness behaviour is unchanged.
- `run.ps1`: `-PlayStyle` (only used when a new world is created).

## Tools (`tools/moddb/`)
- `make-world.ps1`: creates the fixed-seed survival world, seed 421337.
  - Uses a vanilla dedicated server on port 42987, then `/stop`.
- `run-shots.ps1`: runs one shot list.
  - Takes and releases `%TEMP%\ma-autoshot.lock`.
  - Sets `MA_GFX=high` and view distance 384.
  - Always runs `-Cleanup`.
- `shots.js`: all shot sets, in the order they were run (see its header).
- `scout.js`: aerial scouting around the spawn.
- `picks.json` + `finish.js`: the chosen frames, crops and grades → `docs/moddb/img`.
  - Progressive JPEG through Pillow if the miniconda Python has it; otherwise baseline JPEG through ffmpeg, with a warning.
- `cover.js` (+ `ttf.js`): the cover and banner with ffmpeg `drawtext`.
  - Per-character layout from the font's own metrics, so the tracking is exact.
  - `--sample <dir>` renders the title in eight candidate fonts.

To re-take for a later version, run the steps in this order:
1. `node tools/moddb/shots.js <list.json> <out dir> <set>`
2. `powershell -File tools/moddb/run-shots.ps1 -ShotList <list.json>`
3. Update `picks.json`.
4. `node tools/moddb/finish.js`
5. `node tools/moddb/cover.js --src <frame.png> --shift 180`

## Verification
- `dotnet build ModernArsenal -c Release`: 0 warnings, 0 errors.
- `tools/merge/boot-test.ps1 -FailOnError`: `errors=0`.
- All AutoShot runs used the lock, and the scratch login copy was removed after every run.
- Every candidate frame was looked at in contact sheets, and every pick at full size.
