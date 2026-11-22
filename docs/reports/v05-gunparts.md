# v0.5 gunparts

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

Area: gun components in the test menu, blue/pink faces on part models, grip redesign.

## Root cause of the blue/pink faces
`tools/modelgen-misc.js` gave every untextured-detail face a hashed UV offset: `oy = ((hh >> 10) % 1000) / 1000 * (S - h)`.
`hh` is an unsigned 32-bit value, but `>>` is a SIGNED shift in JS, so for about half of all hashes `oy` came out negative
(for example v = -22 on a 32 px texture). VS normalises UVs by the shape texture size and a UV outside the texture area samples the
NEIGHBOURING texture in the block/item atlas: the blue, pink and wrong-material patches on random faces. Fix: `>>>`.
The same generator also makes the gun kit, bulletmould, primer, priming compound, reloading press, casings, grenades, attachments,
5.56/7.62x39/.50 BMG/rocket ammo shapes and the gunsmith bench, so all of those were affected (2193 bad faces over 40 shapes). They
are all regenerated. The detail-atlas gun shapes (`textureSizes`) were never affected.

## Validator
`tools/merge/validate-shape-textures.js` (run from `validate-refs.js`, also runnable alone). For every item, block and entity, for every
variant (variantgroups expanded, `shapeByType`/`texturesByType` resolved): every face texture key resolves (item textures, then shape
textures), the texture file exists, every UV lies inside the texture area (`textureWidth/Height`, or `textureSizes[key]`), and the
sampled texels are not transparent (warning). On the old shapes it reported 2193 UV errors (gunpart-*, rustedpart-*, gunkit, bench,
primer, ammo-556/762x39/50bmg/rocket, casings, grenades, attachments, reloading press); after the generator fix: 0 errors, 0 warnings.
No missing texture keys, missing files or transparent regions were found anywhere (the other suspects in the report were ruled out).

## Grip
`gunpart-grip` is now an AR-style pistol grip: handle raked back 16 degrees (one rotated frame), polymer core, three finger ridges,
knurled (checkered) side panels, rubber backstrap and butt cap with a lanyard slot, top tang with retaining screw and beavertail.
13 elements, zfight 0. Other parts reviewed in the in-game and emulator renders: fine. Long barrels and the launch tube now lie on the
slot diagonal in their GUI icon (`guiTiltZ` in `derive-transforms.js`) so they are not hairlines. Transforms re-derived
(`derive-transforms --write`, `gen.js`).

## Test menu
- New tabs, in this order: Weapons, Ammo, Attachments & gear, **Gun parts**, **Misc**, Targets, Utilities (7; dialog `MaxW` 640 -> 700 and tab font 13 so all seven tab labels fit, no scroll arrow).
- Gun parts (18): every `gunpart-*` variant (barrels short/long/heavy, receivers small/large, mechanism, launch tube, stock, grip, lens, iron and steel), `rustedpart-*`, the gun kit (also still in Attachments & gear). Click = one stack, placed in the backpack (`GivePlacement`: not a gun, not a grenade).
- Misc (26): handloading items (bullet mould, spent casings, hull, primers, priming compound, reloading press), the 14 rusted guns and the gun rack. These were the mod items missing from the menu (compared every item and block code in the assets against the catalog); the rest was already there (guns, ammo, grenades, attachments, kit, bench, targets). Internal items: none found.
- `TestCatalog.IsGiveable` (server whitelist) accepts the new prefixes; unit tests added to `GivePlacementTests`.
- Lang keys: `docs/lang-keys-gunparts.json` (4 keys). Other languages are NOT translated: lang-coverage reports 4 missing keys x 8 languages (left to the lead).
- AutoShot harness additions (debug only): `/mashot hotbar|drop` accept any item/block code, shot key `menuTab`, preset `parts` in `make-shotlist.js`.

## Verification
Release build 0 errors/warnings, 153 unit tests pass, boot test errors=0, validate-json/refs/completeness/shape-textures, check-guide-links, loudness OK (lang-coverage: only the 4 untranslated keys).
AutoShot (`make-shotlist.js ... parts`), screenshots in `docs/reports/img/`:
- `v05-gunparts-menu-parts.png`, `v05-gunparts-menu-misc.png`: the new tabs, icons, tab strip.
- `v05-gunparts-ground-a.png`, `-b.png`: 3x upscaled crops of every part dropped on the ground (kit, barrels, grip, launch tube, lens, mechanisms, receivers, stock, rusted barrel/mechanism): correct materials everywhere, no blue/pink.
- `v05-gunparts-gui-sheet.png`: emulator GUI icons (all mod items).
## Limits
- The part shots are small (ground items are small in VS); the grip in hand was only visible in third person at tiny size (first-person hand view shows nothing for non-gun items in the harness). Iron and steel variants share a shape and textures, so they look identical (as before).
- Taste: part rake angle 16 degrees, grip kept black polymer; the 7-tab strip uses a smaller tab font.
