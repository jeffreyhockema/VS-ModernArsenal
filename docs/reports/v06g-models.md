# v0.6 gun pack "1915+": models (phase 1)

Branch `v06g-models`. Eight new cuboid gun shapes in the same style, scale and pipeline as the existing fourteen, built by a new
generator. Only new files were added; no forbidden file was touched.

| Gun | id | Elements | Length (u) | Real length |
|---|---|---|---|---|
| Marlin 39A | `marlin39a` | 39 | 32.5 | 1016 mm |
| Winchester Model 21 | `win21` | 48 | 36.4 | 1138 mm |
| S&W .357 Magnum (Model 27), 6 in | `sw27` | 34 | 9.2 | 288 mm |
| Winchester Model 70 | `model70` | 44 | 36.2 | 1131 mm |
| Marlin 336C | `marlin336` | 43 | 31.3 | 978 mm |
| Thompson M1928A1 | `thompson` | 48 | 27.5 | 859 mm |
| M1 Garand | `garand` | 68 | 35.4 | 1106 mm |
| BAR M1918 (A2 flash hider) | `bar` | 37 | 38.2 | 1194 mm |

## How to run

```
node tools/texgen/gen-v06g.js      # 3 new palette tiles (mat/case-hardened, parkerized-dark, wood-checkered)
node tools/modelgen/gen-v06g.js    # 8 shapes + detail atlases + mount points + tools/modelgen/v06g-parts.json
node tools/modelgen/gen-v06g.js garand bar   # only some guns (v06g-parts.json keeps the other entries)
```

Both scripts are pure Node and deterministic: two runs in a row give byte-identical output.

## Files

New files only:

- `tools/modelgen/gen-v06g.js`: the generator.
  - It subclasses `lib.js` `Gun`. It reuses the cuboid builder, painter, PNG io and `resolveZFight`. lib.js is not edited.
  - Its material swatch pass and grime pass follow the same rules as gen-b.js. They are re-implemented here because gen-b.js runs as soon as it is required.
- `tools/texgen/gen-v06g.js`: writes the 3 new palette tiles. It also exports the pattern functions, so the generator paints the same patterns.
- `tools/modelgen/v06g-parts.json`: machine-readable output for phase 2. Per gun it lists:
  - length and mount points
  - sight point, grip element and handguard element
  - every moving part with its elements, pivot and motion note
- `ModernArsenal/assets/modernarsenal/shapes/item/gun/<id>.json` (8 files)
- `ModernArsenal/assets/modernarsenal/textures/item/gun/<id>/detail.png` (8 atlases: 128-unit UV space, 256 px)
- `ModernArsenal/assets/modernarsenal/config/mountpoints/<id>.json` (8 files)
  - The generator writes only the 6 mount-point keys and keeps any other key.
  - `transforms`, `holdAnimation`, `viewModel` and `view` come from `derive-transforms.js` in phase 2.
- `ModernArsenal/assets/modernarsenal/textures/item/gun/mat/{case-hardened,parkerized-dark,wood-checkered}.png`
- `docs/reports/img/v06g-models/*.jpg` (renders), this report

## Scale and conventions

These match gen-a and gen-b exactly:

- 32 u = 1 m, so 0.032 u/mm and 1 in = 0.8128 u. This was checked against the existing guns: M40A3 1124 mm = 36 u, Barrett 1448 mm = 46.3 u, and `pg7.js` `U_PER_MM = 0.032`.
- +X points to the muzzle, X = 0 at the butt, +Y is up.
- Z is centred on 8, and +Z is the gun's right side (ejection ports, bolt handle, Garand op-rod handle).
- Bore heights (`B`, in u) are on the 0.25 grid like the existing guns: marlin39a 5.0, marlin336 5.0, win21 6.0, sw27 4.5, model70 4.75, thompson 6.0, garand 5.5, bar 6.0.
- Big parts use lib's 0.25 u grid, which is the gen-b look.
- Round parts, cartridges and thin parts are exact (unsnapped) cuboids. Without this, the grid would distort a 12 ga barrel taper or a 0.36 u cartridge.
  - Round parts are octagons made of two crossed slabs (`ro`).
  - The revolver cylinder uses 3 slabs, which gives a 16-sided section.
- Buttstocks come from the real profile through one helper, `stock()`: heel and toe height, comb and belly height at the wrist or grip.
  - Comb and belly are rotated slabs, as in gen-b.
  - The belly slab is sized so the stock never has the see-through gap the R870 stock shows.

## Real dimensions and sources

Sources are the Wikipedia infobox and article for each gun, read 2026-11, plus manufacturer catalogue figures where Wikipedia gives none (marked *cat.*). Photos were used only for proportions.

| Gun | Overall | Barrel | Other figures used | Source |
|---|---|---|---|---|
| Marlin 39A | 40 in / 1016 mm = 32.5 u | 24 in / 610 mm = 19.5 u | 19 LR full-length front-loading tube; LOP 13.6 in; drop 1.5 / 2.5 in (*cat.*) | en.wikipedia.org/wiki/Marlin_Model_39A |
| Marlin 336C | 38.5 in / 978 mm = 31.3 u (range 38.5-42.5) | 20 in / 508 mm = 16.25 u | 6-round full tube, side ejection port; loading gate, LOP 13.4 in (*cat.*); .30-30 OAL 2.55 in = 2.07 u | en.wikipedia.org/wiki/Marlin_Model_336 |
| Winchester Model 21 | 44.75 in / 1137 mm = 36.4 u (28 in barrels, *cat.*) | 26-32 in; 28 in = 22.8 u chosen | LOP 14 in, drop 1.5 / 2.5 in (*cat.*); 12 ga OD ~1.15 in at the breech to ~0.8 in at the muzzle; 2.75 in shell = 2.24 u | en.wikipedia.org/wiki/Winchester_Model_21 |
| S&W .357 / Model 27 | ~11.3 in / 287 mm = 9.2 u (6 in) | 6 in / 153 mm = 4.9 u (3.5-8 3/8 offered) | N-frame; cylinder 1.73 in dia x 1.67 in = 1.41 x 1.36 u, 6 shots | en.wikipedia.org/wiki/Smith_%26_Wesson_Model_27 |
| Winchester Model 70 (pre-64) | 44.5 in / 1130 mm = 36.2 u (*cat.*) | 24 in / 610 mm = 19.5 u (20-28 in) | 5-round internal magazine, LOP 13.5 in, receiver 8.75 in; .30-06 OAL 3.34 in = 2.71 u | en.wikipedia.org/wiki/Winchester_Model_70 |
| Thompson M1928A1 | 33.7 in / 860 mm = 27.5 u (with comp.) | 10.52 in / 267 mm = 8.55 u (12 in with Cutts) | 20/30 box or 50/100 drum; 20-round stick modelled | en.wikipedia.org/wiki/Thompson_submachine_gun |
| M1 Garand | 43.6 in / 1107 mm = 35.4 u | 24 in / 610 mm = 19.5 u | 8-round en-bloc clip | en.wikipedia.org/wiki/M1_Garand |
| BAR M1918 | 47 in / 1194 mm = 38.2 u (A2: 1215 mm) | 24 in / 610 mm = 19.5 u | 20-round box; A2 flash hider | en.wikipedia.org/wiki/M1918_Browning_Automatic_Rifle |

Notes on the figures:

- Wikipedia gives 10.5 in overall for the Model 27-2 6 in. Measured 6 in N-frames are about 11.3 in, so 11.3 in was used.
- Heights, widths, magazine and tube positions, and grip angles were placed from reference proportions relative to the bore. Each gun's block comment in the generator lists them.

## Moving parts (for the phase-2 animation agent)

Every part is a group of elements that share a name prefix. ViewModelMeshes.cs selects parts by element name or by `prefix*`.

- Every unrotated element in a part carries `rotationOrigin` = the part's real pivot, with no rotation. That is the "subtree" pivot.
- Rotated elements keep their own static rotation. The Model 70 handle droops 32° about the bore axis, which is also the bolt pivot.
- The same pivots are in `v06g-parts.json` (`parts.<name>.pivot`), ready for `guns.<id>.pivots`.
- All pivots were checked by posing the parts offline: `img/v06g-models/parts-posed.jpg` shows the lever open, the barrels broken, the cylinder out, the bolt open, magazines out and the clip ejected.

| Gun | Part | Elements | Pivot [x, y, z] | Motion |
|---|---|---|---|---|
| marlin39a | `lever` | `lever_hub lever_bar lever_front lever_bottom lever_rear lever_tail` (`lever*`) | [14.05, 4.0, 8] lever pin | rotZ +50° swings the loop down and forward |
| | `bolt` | `bolt` | [12.1, 5.0, 8] | slides X -1.6 (rear comes out over the tang) |
| | `round_load` | `round_load round_load_tip` | [31.6, 4.4, 8] | hidden in the tube front (loading port at the muzzle end) |
| marlin336 | `lever` | `lever*` (6 elements, same names) | [14.4, 3.75, 8] | rotZ +50° |
| | `bolt` | `bolt bolt_b` | [12.9, 5.0, 8] | X -2.9 |
| | `round_load` | `round_load round_load_tip` | [13.85, 4.15, 8.2] | hidden behind the loading gate (right), nose forward |
| win21 | `barrels` | `barrel*` (both barrels + rib, bead, lump, chamber faces) + `forend forend_iron forend_tip` | [15.35, 5.15, 8] hinge pin | rotZ -35° (muzzles down); the chambers show |
| | `top_lever` | `top_lever top_lever_spur` | [12.9, 6.6, 8] | rotY +70° (spur swings to the right) |
| | `shell_load` | `shell_load shell_load_head` | [14.8, 6.0, 8.47] | hidden in the right chamber; parent `barrels` |
| | `shell_load2` | `shell_load2 shell_load2_head` | [14.8, 6.0, 7.53] | hidden in the left chamber; parent `barrels` |
| sw27 | `crane` | `crane crane_tube` | [4.45, 3.4, 7.6] crane axis | rotX -90° swings out to the LEFT |
| | `cylinder` | `cylinder cylinder_b cylinder_c` | [3.6, 4.0, 8] own axis | parent `crane`; rotX 60° per shot |
| | `ejector_rod` | `ejector_rod` | [5.5, 4.0, 8] | parent `cylinder`; X -1.3 |
| | `hammer` | `hammer hammer_spur` | [2.2, 3.95, 8] hammer pin | rotZ +35° cocks |
| | `round_load` | `round_load round_load_tip` | [3.6, 4.43, 8] | hidden in the top chamber |
| model70 | `bolt` | `bolt_body bolt_body_b bolt_shroud bolt_safety bolt_stem bolt_knob` (`bolt*`) | [11.0, 4.75, 8] bore axis | rotX -90° lifts the handle, then X -3.4 |
| | `round_load` | `round_load round_load_tip` | [13.9, 3.55, 8] | hidden in the stock under the magazine; pressed down through the open top |
| thompson | `mag` | `mag mag_base` (NOT `mag*`: `magwell`, `mag_catch` are body) | [13.35, 3.0, 8] | Y -3 (straight down) |
| | `charging_handle` | `charging_handle charging_handle_knob` | [15.5, 7.05, 8] | X -3.6 along the top slot |
| garand | `op_rod` | `op_rod_handle op_rod_hump op_rod_bend op_rod` (`op_rod*`) | [16.0, 5.5, 8.8] | X -3.3 |
| | `bolt` | `bolt bolt_roller` | [15.0, 5.5, 8] | X -3.3 with the op rod |
| | `clip` | `clip_l clip_r clip_base` + rounds `clip_round0..7` and `_tip` (`clip*`) | [12.9, 4.9, 8] | insert: down into the well; ping: the empty clip (plates only) flies up |
| bar | `mag` | `mag mag_base` (NOT `mag*`: `mag_release` is body) | [14.6, 3.5, 8] | Y -3 |
| | `charging_handle` | `charging_handle charging_handle_knob` (LEFT side) | [16.9, 5.6, 7.2] | X -4.4 |

How the hidden helpers work:

- `round_load`, `shell_load` and `shell_load2` follow r870 `shell_load`. At rest each sits fully inside other geometry: the tube, receiver, stock, chamber or cylinder.
- Each is an exact cuboid that is never coplanar with its host, so it neither z-fights nor shows.
- The loading clip moves it out into view. The cartridge proportions are real: .22 LR 0.8 u, .30-30 2.07 u, .357 1.29 u, .30-06 2.71 u, 12 ga 2.24 u.

Grip and handguard names (derive-anchors / ViewModelMeshes `GripElems`):

| Gun | Grip | Handguard (gripL) |
|---|---|---|
| marlin39a, marlin336, garand | `stock_wrist` | `forend` |
| win21 | `stock_wrist` | `forend` |
| bar | `stock_wrist` | `forend` |
| model70 | `pistol_grip` | `forend` |
| thompson | `pistol_grip` | `grip_front` (vertical) |
| sw27 | `grip_frame` (pistol support grip as on the m1911) | none |

Proposed SPECS rows were dry-run through `derive-anchors.js derive()` with a stubbed item category: all 8 resolve. The anchor quality still needs the arms emulator in phase 2.

Sight points (rear notch or aperture, for `guns.<id>.sight`):

| Gun | Sight |
|---|---|
| marlin39a | [21.5, 5.68, 8] |
| marlin336 | [20.0, 5.68, 8] |
| win21 | [13.0, 6.75, 8] (eye over the rib) |
| sw27 | [2.84, 5.3, 8] |
| model70 | [22.0, 5.53, 8] |
| thompson | [9.85, 7.45, 8] |
| garand | [10.52, 6.57, 8] |
| bar | [10.95, 7.2, 8] |

Mount points are in each mountpoints file. The non-obvious ones:

- win21 `muzzle` is between the two bores: right bore z 8.47, left z 7.53.
- sw27 `eject` and `magazine` are the cylinder centre.
- Tube guns: `magazine` is the loading port (39A: tube front; 336: loading gate).
- garand `eject` is the receiver top (the Garand throws up and right).
- Model 70 `optic` is [14.5, 5.25, 8]:
  - The existing scope attachment's rail spans the rear bridge to the front ring, and both are flat-topped at y 5.25.
  - The tube axis is 1.5 u higher, which equals `opticSightHeight["attachment-scope"]`.
  - The objective clears the iron rear sight on the barrel.
  - The bolt handle lifted 90° passes beside the ocular bell (knob z ≥ 0.75 vs bell radius 0.65) and behind ring A. Checked numerically and in `img/v06g-models/model70-scope.jpg`.

## Texture keys

Every face samples `#detail`, the per-gun atlas, the same way as gen-b. The shape `textures` map also lists the material keys, mapped to `modernarsenal:item/gun/mat/<file>` like the existing shapes.

- Existing tiles used: `blued`, `steel`, `wood`, `black`, `brass`, `rubber`, `knurl`, `park`, `copper` (copper.png), `lead` (lead.png), `shellred` (shell-red.png).
- New tiles:
  - `case` → `case-hardened.png`: Model 21 frame and grip cap. Mottled blue, straw, purple and gray.
  - `parkd` → `parkerized-dark.png`: Garand, BAR, Model 70 magazine follower.
  - `check` → `wood-checkered.png`: Model 70 and Model 21 grips.
- Finishes per gun:
  - Blued: 39A, 336, Model 21 barrels, S&W, Model 70, Thompson.
  - Dark parkerized: Garand, BAR.
  - Walnut on all eight.

## Validation

- `node tools/modelgen/zfight.js <8 shapes>`: 0 face pairs. lib's `resolveZFight` runs inside the generator and only touches what was coplanar by construction.
- UVs and texture keys: `validate-shape-textures.js` and `validate-refs.js` only walk shapes that items reference, so these orphan shapes are skipped.
  - The same 4 rules were run on the 8 shapes with a scratch checker: every key resolves, the file exists, every UV is inside its texture size, and no transparent texel is sampled. 0 errors across 2166 faces.
  - `validate-shape-textures` 0/0 and `validate-refs` 0 errors (68 old warnings), which is unchanged.
- `node tools/modelgen/conn.js <8 ids>`: 1 connected component per gun.
- Not run: game client, AutoShot, `build.ps1`, boot test. The items do not exist yet, and no C# or JSON item data changed.

## Renders

Each sheet shows four views at a fixed scale: side, 3/4, top, and a first-person-like view from behind, left and above. Under them is the comparator gun's side view at the same scale, and the 48 px icon at 4x and 1x with a GUI transform solved by `solve-transforms.solveGui`. The icon transform rule is the same one `derive-transforms` uses.

| | |
|---|---|
| ![](img/v06g-models/marlin39a.jpg) | ![](img/v06g-models/marlin336.jpg) |
| ![](img/v06g-models/win21.jpg) | ![](img/v06g-models/sw27.jpg) |
| ![](img/v06g-models/model70.jpg) | ![](img/v06g-models/thompson.jpg) |
| ![](img/v06g-models/garand.jpg) | ![](img/v06g-models/bar.jpg) |

Additional renders:

- Icons, the 8 new guns with m40a3, r870, mp5 and m1911: ![](img/v06g-models/icons.jpg)
- Parts posed about their pivots: ![](img/v06g-models/parts-posed.jpg)
- Model 70 with the existing scope attachment on its optic mount point: ![](img/v06g-models/model70-scope.jpg)

Comparators: rifles against m40a3 (36 u), Model 21 against r870, Thompson against mp5, S&W against m1911. The lengths are consistent:

- The Model 70 is 0.2 u longer than the M40A3, as in reality.
- The S&W 6 in is 2.1 u longer than the M1911.

## Known compromises

- Barrels and tubes are octagons (two slabs). The Model 21 taper is three steps per barrel (0.94 → 0.82 → 0.70 u) and does not change smoothly.
- The lib 0.25 u grid makes the receivers and stocks 0.5 u or 1.0 u wide. The BAR receiver is 1.0 u (31 mm; real ~35 mm).
- The Thompson magazine is a 20-round stick; the contract allows 20 or 30. No drum, as asked.
- The BAR has no bipod. The A2 bipod would clutter the icon and it is not in the contract. The flash hider is the A2 cone.
- The Garand clip shows as the top round and plates between the receiver walls when the bolt is closed. Rounds 1-7 are hidden in the well; they come with the clip when it is animated.
- Model 70 bolt:
  - The whole `bolt*` group rotates in the proposed rows. On the real gun the shroud and wing safety do not rotate.
  - Using m40a3's split (`action` / `boltHandle`, see below) avoids this and reuses the existing bolt clips.
- The S&W `ejector_rod` parent chain is ejector_rod → cylinder → crane. Whether ViewModel parents work two levels deep is not verified; m40a3 uses one level. If not, put `ejector_rod` under `crane`.
- Painted lines are 0.5 u thick at the default paint density, the same as gen-b. Where a thin light line read badly, k:4 paint was used: Garand receiver walls, revolver side plate and grips, Thompson magazine.
- The lever loops and the trigger guards are square-cornered, which is the voxel style.
- First person was checked offline only, with an orthographic camera behind, left and above. No viewmodel emulator run, because `viewmodel.json` rows do not exist yet.

## Splice for phase 2

**release.ps1** (forbidden here; one line each):

```powershell
# -Models, after the gen-b line:
            Node-Step "gen models: v0.6 gun pack (modelgen/gen-v06g)" "gen" "tools/modelgen/gen-v06g.js"
# -Textures, after the texgen/gen line:
            Node-Step "gen textures: v0.6 gun pack tiles (texgen/gen-v06g)" "gen" "tools/texgen/gen-v06g.js"
```

The model step does not need the texture step to run first: the colours of the new tiles come from the same functions as the PNGs.

`rust.js` walks every folder in `textures/item/gun`, so it will make rust atlases for these guns automatically. It uses camo regions, see below.

**tools/texgen/camo-regions.js**, so that camo and rust know the atlas regions. Add one `run()` after the gen-b one; it was dry-run in a scratch copy and records the regions of all 8 guns:

```js
    run('gen-v06g.js', [
      ['tiles[key] = pos;', 'tiles[key] = pos; globalThis.__REG.push({ gun: g.id, uv: [pos.x, pos.y, pos.x + T, pos.y + T], mat: MATN[key] });'],
    ]);
```

**config/viewmodel.json** `guns.<id>` (parts, parents, pivots, sight). The part keys reuse the existing clip vocabulary where one exists: `action` and `mag` for the Thompson and BAR, `action` and `boltHandle` for the Model 70 so the m40a3 bolt clips work.

```json
"marlin39a": { "parts": { "lever": ["lever*"], "action": ["bolt"], "round": ["round_load*"] }, "pivots": { "lever": [14.05, 4.0, 8] }, "sight": [21.5, 5.68, 8] },
"marlin336": { "parts": { "lever": ["lever*"], "action": ["bolt", "bolt_b"], "round": ["round_load*"] }, "pivots": { "lever": [14.4, 3.75, 8] }, "sight": [20.0, 5.68, 8] },
"win21": { "parts": { "barrels": ["barrel*", "forend*"], "topLever": ["top_lever*"], "shell": ["shell_load", "shell_load_head"], "shell2": ["shell_load2", "shell_load2_head"] },
           "parents": { "shell": "barrels", "shell2": "barrels" }, "pivots": { "barrels": [15.35, 5.15, 8], "topLever": [12.9, 6.6, 8] }, "sight": [13.0, 6.75, 8] },
"sw27": { "parts": { "crane": ["crane*"], "cylinder": ["cylinder*"], "ejector": ["ejector_rod"], "hammer": ["hammer*"], "round": ["round_load*"] },
          "parents": { "cylinder": "crane", "ejector": "cylinder" }, "pivots": { "crane": [4.45, 3.4, 7.6], "cylinder": [3.6, 4.0, 8], "hammer": [2.2, 3.95, 8] }, "sight": [2.84, 5.3, 8] },
"model70": { "parts": { "action": ["bolt_body*", "bolt_shroud", "bolt_safety"], "boltHandle": ["bolt_stem", "bolt_knob"], "round": ["round_load*"] },
             "parents": { "boltHandle": "action" }, "pivots": { "boltHandle": [11.0, 4.75, 8] }, "sight": [22.0, 5.53, 8] },
"thompson": { "parts": { "mag": ["mag", "mag_base"], "action": ["charging_handle*"] }, "sight": [9.85, 7.45, 8] },
"garand": { "parts": { "action": ["bolt", "bolt_roller", "op_rod*"], "clip": ["clip_l", "clip_r", "clip_base"], "clipRounds": ["clip_round*"] },
            "parents": { "clipRounds": "clip" }, "sight": [10.52, 6.57, 8] },
"bar": { "parts": { "mag": ["mag", "mag_base"], "action": ["charging_handle*"] }, "sight": [10.95, 7.2, 8] }
```

Check the m40a3 `bolt-*` clips' boltHandle angle sign against the Model 70: its handle droops +32° rotationX at rest.

**tools/shapepreview/derive-anchors.js** `SPECS` (dry-run OK; `WR` = the r870 wrist options `{ at: [0.62, 0.45, 0.5], x: [0.82, -0.57, 0], y: [0, 0, 1], zShift: 0.9 }`):

```js
  marlin39a: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.45), shell: 'round_load', trigger: 'trigger' },
  marlin336: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.45), shell: 'round_load', trigger: 'trigger' },
  win21: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.4, { part: 'barrels' }), shell: 'shell_load', trigger: 'trigger_front', selector: 'safety' },
  sw27: { support: 'grip_frame', trigger: 'trigger', selector: 'thumb_latch' },
  model70: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['forend'], 0.35), bolt: 'bolt_knob', port: 'receiver_r', trigger: 'trigger', selector: 'bolt_safety' },
  thompson: { gripR: S.gripR('pistol_grip'), gripL: S.vgripL(['grip_front']), magwell: ['magwell'], mag: S.magL(['mag']), charge: S.hookL(['charging_handle_knob'], 1, { at: [0.5, 0.9, 0.5], y: [0, 1, 0], x: [0.3, 0, -0.95] }), trigger: 'trigger', selector: 'selector_L' },
  garand: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.5), chargeR: 'op_rod_handle', trigger: 'trigger', selector: 'safety' },
  bar: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.45), mag: S.magL(['mag']), charge: S.hookL(['charging_handle_knob'], -1), trigger: 'trigger', selector: 'selector_L' },
```

The `shell` anchor uses `part: 'shell'`. Point it at the part key chosen above (`round`, `shell`), or add a lever anchor if the right hand should work the lever.

**tools/shapepreview/derive-transforms.js and emu-render.js**:

- Append the 8 ids to `GUNS`.
- `CAT` has no `hunting` or `battle` entry yet. Suggested: `hunting: { ...CAT.rifle, sightH: 0.6 }` and `battle: { ...CAT.rifle }`.
- Then run `derive-transforms.js --write`, `derive-anchors.js --write` and the merge.

## Uncertain or not verified

- In game: the shapes have never been seen in the client, because the items do not exist. Texture sampling, lighting and the case colours were seen only in render.js and vsemu.
- The Wikipedia 27-2 overall length conflicts with the measured figure; I used 11.3 in.
- Some figures are catalogue values: Model 70 and Model 21 overall lengths, stock drops, Model 21 barrel ODs.
- Revolver ViewModel parent chain two levels deep: see Known compromises.
