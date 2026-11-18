# Feature: finishes (camo) and gun racks

## A. Finishes at the gunsmith bench

- **Finishes** (`tools/texgen/camo-defs.js`, single source for textures, `config/camo.json`, lang): Woodland, Desert Tan, Arctic, Urban Digital, Forest Moss, Temporal Rust (rust-red with rare cyan temporal flecks), Cerakote Black, Gilded (brushed gold). Factory = no attribute. Stored as stack attribute `ma:camo` (`ArsenalAttr.Camo`).
- **Which materials are replaced** (by palette material of each texture key / detail region): polymer-black/olive/tan, wood-walnut/light, black-paint, parkerized, rpg-olive. Kept: gunmetal, blued/worn steel, chrome, brass, aluminium, glass, rubber, leather, rails, knurling, lead, warhead. Gilded additionally replaces gunmetal, blued-steel, steel-worn, chrome, aluminium (whole gun gold; rails, glass, rubber, brass stay).
- **Textures** (`node tools/texgen/camo.js`, contact sheet `tools/shapepreview/out/camo-sheet.png`): 64 px seamless tiles per finish and replaced material (`textures/item/gun/camo/<finish>/mat-<material>.png`: the pattern multiplied by the original material's relative brightness, so wood grain etc. survive) plus, for every gun, a recoloured copy of its detail atlas (`<finish>/<gun>.png`, 105 files, 2.3 MB total, loaded lazily only for guns actually seen). Many guns (R870, SPAS-12, M249, Barrett, M40A3, RPG-7, SCAR-H) are painted entirely inside the detail atlas, so palette-key remapping alone would not work: `tools/texgen/camo-regions.js` runs the shape generators in a sandbox (fs writes swallowed, source patched in memory, generators untouched) to learn which material every atlas region came from; 100 % of the `#detail` faces of all 14 guns are covered. If a generator is re-run with different geometry, re-run `camo.js` (it re-extracts).
- **Rendering**
  - `Shared/CamoTextureSource.cs`: `CamoTextureSource` (ITexPositionSource wrapper: remapped codes -> camo atlas positions, everything else falls through) and `BlockAtlasItemSource` (item textures resolved in the BLOCK atlas, for terrain meshes).
  - `Shared/CamoUtil.cs`: `All/Find/GetCamo`, `WrapTextureSource(capi, gun, baseSource[, blockAtlas])`, `CacheKeySuffix(gun)`, `TesselateItem(capi, gun, item, cs, out mesh)` (camo-aware drop-in for `Tesselator.TesselateItem(item, cs, out mesh)`, honours Ignore/SelectiveElements) and `Dispose()` (called by `AttachmentRenderer.Dispose`, i.e. on texture/shape reload and LeaveWorld). Camo textures are inserted into the item (or block) atlas on first use with `ITextureAtlasAPI.GetOrInsertTexture` (runtime insert, auto-reloaded on `ReloadTextures`), mipmaps regenerated once per batch. Which keys are remapped is derived at runtime from the gun item's own `textures` (path `.../gun/mat/<name>` with name in the finish's `mats`, and `.../gun/<id>/detail` when `camo/<finish>/<id>.png` exists), so rusted guns (different texture paths) and future guns need no code.
  - `Gunsmith/AttachmentRenderer.cs`: builds a camo'd mesh also when there are no attachments, cache key = code + attachments + `CacheKeySuffix`, per-stack entry also compares the camo string. Refactored into `BuildMeshData(capi, gun, blockAtlas, always)` (also used by the rack), `GetRackMesh` (block-atlas cache, cleared in `Dispose`) and `Generation`.
  - First person: `Firearms/Client/ViewModel/ViewModelMeshes.cs` (visual agent's file) got a 4-line hook, see the note below.
- **Bench UI** (`GuiDialogGunsmith.Finish.cs`, part of the existing partial class; shown for normal guns only, never for rusted guns): "Finish" row = `<` `>` arrows, finish name, **Apply**, and a cost line (green when you carry it, red when not, "Removing the finish is free", "This finish is on the gun"). Apply is disabled when the selection equals the current finish.
- **Server** (`MABEGunsmithBench`, packet `2003`, payload = UTF-8 finish id, empty = Factory): same range / bench-open / claim checks as repair, rejected while a restoration runs, gun must be a valid firearm in the gun slot. Cost check and consumption (`Gunsmith/CamoCost.cs`: hotbar + backpack only) and the attribute write happen in the same server tick, so nothing is consumed without the finish being applied and nothing can be duplicated (items are taken from slots, the gun never leaves the bench slot). Factory removes `ma:camo` for free. Re-applying the current finish is refused.
- **Tooltip**: `Finish: <name>` line in `MAItemFirearm.GetHeldItemInfo` (one added line next to the worn line).

### Costs (vanilla pigments: charcoal, bone meal, beeswax, ore nuggets are the game's own art pigments)

| finish | cost |
|---|---|
| Woodland | 2 charcoal + 1 malachite nugget |
| Desert Tan | 2 limonite nugget + 1 bone meal |
| Arctic | 3 bone meal |
| Urban Digital | 2 charcoal + 1 bone meal |
| Forest Moss | 2 malachite nugget + 1 hematite nugget |
| Temporal Rust | 3 hematite nugget |
| Cerakote Black | 3 charcoal + 1 beeswax |
| Gilded | 1 gold ingot, or 2 brass ingots, or 6 native gold nuggets (first one you can afford) |
| Factory | free |

Item codes: `game:charcoal`, `game:bonemeal`, `game:beeswax`, `game:nugget-{malachite,limonite,hematite,nativegold}`, `game:ingot-{gold,brass}` (edit in `camo-defs.js`; wildcards allowed). The nugget/ingot variant names were not run through a game instance: if one does not exist the finish simply shows as unaffordable (check item codes in the checklist).

## B. Gun rack (wall display)

- **Block** `gunrack-{north,east,south,west}` (class `MABlockGunRack`, entity `MABEGunRack`): vanilla `HorizontalAttachable` behavior (variant = the wall it hangs on, same convention and rotateY values as the vanilla tool rack), no collision, one selection box per slot (4 bands of 4 u), creative tab "Modern Arsenal" + general + decorative, recipe `PPP,NIN` = 3 planks + 2 iron nails + 1 iron ingot. Breaking drops the contents (`BlockEntityContainer.OnBlockBroken`).
- **Capacity**: 4 slots = rows; at most 3 long guns (any non-pistol), up to 4 pistols; mixed up to 4 with <= 3 long.
- **Interaction** (server authoritative, `MABEGunRack.OnInteract`, claims respected): right-click with a gun (firearm or rusted gun) puts it in the targeted row if free, else the next free row; right-click (or sneak + right-click) with an empty hand takes the targeted gun (or the first one); other held items do nothing. `MAItemFirearm.OnHeldInteractStart` lets plain right-click on a rack through (same exception as the bench; sneak + right-click already passed through). Hotbar item moves one gun only, never duplicated.
- **Rendering**: the client tesselates each gun with `AttachmentRenderer.GetRackMesh` (block atlas, attachments + camo) and poses it with `RackLayout.Pose` from the mesh's REAL bounds: uniform scale = min(length cap / length, 3.2 u / height) with caps 14.2 u (long) and 8.2 u (pistol), centred on the pegs horizontally, bottom resting on the pegs, side plane centred at z 12.9 (pegs span 11.6..15.2, plate 14.5..16). Muzzle toward the block's local +x. Meshes are built on the main thread (`Initialize`, `FromTreeAttributes`) and rebuilt on `ReloadTextures` (`ShowcaseModule`). Rusted guns use the same path (their own rust textures).
- **Shape** (`node tools/modelgen-rack.js`): 21 cuboids (wood plate and frame, 8 iron pegs with lips), 1 connected component, zfight 0; textures `textures/block/gunrack/{wood,iron}.png` generated. The peg heights in the generator and `RackLayout.PegTop` must stay in sync. Preview: `tools/shapepreview/out/gunrack.png`.
- **Vanilla racks**: long guns have `rackable` + `toolrackTransform`, pistols also `shelvable`/`displaycaseable` (data pass); untouched. Those render the plain gun (no attachments/camo): vanilla code draws them.
- Handbook page 3 "Modern Arsenal: Finishes and Gun Racks", lang keys in `docs/lang-keys-showcase.json` (merged into `en.json`).

## Files

New: `src/Shared/{CamoUtil,CamoTextureSource}.cs`, `src/Gunsmith/{CamoCost,GuiDialogGunsmith.Finish}.cs`, `src/Showcase/{ShowcaseModule,RackLayout,MABlockGunRack,MABEGunRack}.cs`, `tools/texgen/{camo,camo-defs,camo-regions}.js`, `tools/modelgen-rack.js`, `tools/datagen/gen-showcase.js`, `docs/lang-keys-showcase.json`; generated `blocktypes/gunrack.json`, `recipes/grid/gunrack.json`, `config/camo.json`, `config/handbook/02-modernarsenal-showcase.json`, `shapes/block/gunrack.json`, `textures/block/gunrack/*`, `textures/item/gun/camo/**`.
Edited (targeted): `ModernArsenalSystem.cs` (module registered after Gunsmith), `Shared/ArsenalAttr.cs` (`Camo`), `Gunsmith/AttachmentRenderer.cs`, `Gunsmith/MABEGunsmithBench.cs` (packet 2003 + `TryApplyCamo`), `Gunsmith/GuiDialogGunsmith.cs` (row call, taller dialog), `Firearms/MAItemFirearm.cs` (tooltip line, rack right-click exception), `Firearms/Client/ViewModel/ViewModelMeshes.cs` (hook), `tools/merge/validate-json.js` (allow shape `block/gunrack`), README, DEVELOPMENT.md, `lang/en.json` (34 additive keys).

## Note for the VISUAL agent (owner of `src/Firearms/Client/ViewModel/**`)

I made one tiny edit in `ViewModelMeshes.cs` (all marked `// CAMO`): the mesh cache key got `+ CamoUtil.CacheKeySuffix(stack)` and the three gun tesselations (`body` with and without `IgnoreElements`, and each moving part with `SelectiveElements`) now call `CamoUtil.TesselateItem(capi, stack, item, cs, out mesh)` instead of `capi.Tesselator.TesselateItem(item, cs, out mesh)`. For factory guns that helper forwards to the exact vanilla call, so nothing changes; for a finished gun it tesselates the cached shape through `CamoUtil.WrapTextureSource` (selective elements / cloned shape with the ignored elements removed). Attachments are not camo'd. Keep these four lines when you edit the file; if you restructure the mesh build, any new gun-shape tesselation should use the same helper (or `CamoUtil.WrapTextureSource(capi, gun, capi.Tesselator.GetTextureSource(item))` with `TesselateShape`). Known edge: the fast path `stack == lastStack` ignores the camo string; a finish can only change while the gun is on the bench, where the stack object is replaced by the slot sync, so it is not an issue in practice. The `.mavm` / AutoShot tools show factory textures unless the held stack has `ma:camo`.

## Verification done

- Build (Debug, separate dirs): 0 errors. Release via `build.ps1`: 0 warnings, 0 errors. `validate-json` OK, `validate-refs` 0 errors (59 pre-existing warnings, zfight 0), `boot-test` `errors=0`.
- Camo contact sheet looked at (all 8 patterns seamless, plausible). Textured previews of M4A1 woodland, M1911 gilded, SPAS-12 urban (render.js with the remapped keys): furniture/receiver/paint recoloured, steel/chrome/rails/rubber unchanged, gold covers the whole pistol. A mock rack preview (4 guns posed with the same rules as `RackLayout.Pose`, viewed from the front) looked right: rows are separate, guns rest on the pegs, pistol smaller than long guns.
- Not exercised in a running client: bench dialog layout, runtime atlas insertion (`GetOrInsertTexture` on the item and block atlas), the rack interaction and mesh orientation for east/west, selection box picking.

## In-game checklist

1. `/arsenal kit`, bench: put a gun in: the "Finish" row appears under the stats area (arrows cycle Factory + 8 names; Apply disabled on the current one; cost line green/red). Rusted gun in the slot: no Finish row.
2. Apply Woodland without the materials: error "You do not carry the materials". Give yourself 2 charcoal + 1 malachite nugget (creative `/giveitem game:charcoal 2` etc.): Apply consumes exactly that, chat "Finish applied.", the gun slot shows the camo. Try each finish, including Gilded with 1 gold ingot vs 2 brass ingots vs 6 native gold nuggets (check the item codes exist; otherwise fix `camo-defs.js`).
3. Take the gun: inventory icon, third-person, ground, and first-person view model all show the camo (with and without attachments; attachments keep their own look; the extended magazine drops with the camo'd mag part). Tooltip shows "Finish: ...". Switch finish / back to Factory (free): textures change, no material consumed. Reload textures (Alt+F2) or relog: still camo'd.
4. Multiplayer: second client sees the finish; two players at one bench; far away / claimed bench refused; closing the dialog mid-way never loses items; no dupe by shift-clicking while applying.
5. Gun rack: craft (3 planks, 2 iron nails, 1 iron ingot), place against all four wall directions (also corners, ceiling attempts refuse). Right-click with a gun: hangs on the targeted row; a 4th long gun is refused with a message; 4 pistols fit. Empty hand right-click and sneak + right-click: takes the targeted gun. Guns appear with attachments and camo, centred on the pegs, long and short guns both inside the block, not clipping the plate or the rows (check a Barrett with a scope, the M249 box magazine, the RPG-7 with warhead). Rusted guns can hang too.
6. Break the rack: all guns drop once. Restart the world / chunk reload: guns reappear. Alt+F2 texture reload: guns still correct. Vanilla tool rack, shelf and display case still take guns (long guns on the tool rack, pistols on shelves).
7. Handbook: page "Modern Arsenal: Finishes and Gun Racks" present; lists the costs.
