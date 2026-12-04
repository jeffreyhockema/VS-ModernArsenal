# v052-nolaser: the laser attachment removed

Branch `v052-nolaser` (from 17aa1da). User decision, 2026-12-03: the laser sight is "too modern technology for my preference". It shipped
in earlier releases, so the CHANGELOG has a **Removed** line under 0.520.0-pre.3; the tripod-laser line that v052-gapfix added in pre.3 was
deleted outright.

## 1. What went

| area | removed / changed |
|---|---|
| data (generators) | `tools/datagen/gen.js`: the `laser` row of `ATT` (underbarrel, hipSpreadMult 0.6), its grid recipe, its name and description, the `laser: false` default every attachment JSON carried (also `gen-v06-launchers.js` for the M203). Generated output deleted: `itemtypes/attachment/laser.json`, `recipes/grid/attachment-laser.json`. |
| pistols | `gen.js` pistol category slots `muzzle, magazine, underbarrel` -> `muzzle, magazine`; the S&W Model 27 (`v06g-guns-proposal.json`) `["underbarrel"]` -> `[]`. The laser was the only attachment a pistol could take there, so the slot would have been an empty, unusable bench slot. The foregrip and the M203 keep the underbarrel slot on every other category. |
| shape / texture | `tools/modelgen-misc.js` laser block (`shapes/item/attachment/laser.json`), the `glass-red` palette tile (`tools/texgen/gen.js`, used only by the laser emitter; also out of `LENS_TEX` and the `render.js` preview palette), its transform row in `derive-transforms.js` (`docs/transforms-misc.json`), `merge-transforms.js`, `validate-json.js`, `emu-render.js`, `viewmodel-emu.js` combos, `make-shotlist.js` combos. |
| text | lang keys `item-attachment-laser`, `itemdesc-attachment-laser`, `attach-tt-laser` (en + all 8 translations); laser mentions in the lens description, the bench guide page (attachment list, "Pistols: muzzle and magazine"), the per-gun "Attachments" handbook sections, the bayonet page ("foregrip, M203"), the M203 description and launcher page, README, DESIGN, FAQ, the ModDB page. Translations were edited by a script that removes the laser link with its separator (checked against the regenerated English for all 12 changed slot keys); the S&W Model 27 now reads "Takes no attachments" like the BAR. |
| code | `FirearmClient.Lasers.cs` (deleted: beams, dot particles, the 500 ms other-player scan `laserTickId` / `RefreshOtherLasers` / `CtxLasers`), `FirearmEffects.LaserColor`, `LineFxRenderer.AddLaser` (the shared one-frame segment list stays for the simulated bullet streaks, renamed `segments`), `AttachmentProps.Laser`, `FirearmStats.Laser`, the tooltip line in `MAItemAttachment`, `TripodHooks.TryGunLine` (only the laser used it), the `/matripod emplaced|ground man <attachment>` argument (added by gapfix only for the laser). There was no client setting for the laser. |
| tools | `v052-gapfix-shots.js`: the tripod-laser set; `v052-gapfix-run.ps1` description. |

## 2. Old saves

**What VS 1.22.7 does with a removed item** (decompiled VintagestoryLib / VintagestoryAPI, notes added to `docs/API_NOTES.md`):
`ServerSystemItemIdRemapper.RemapItems` compares the world's stored code -> id table with the registered items; every stored code nobody
registers gets `ServerMain.FillMissingItem(id, new Item { IsMissing = true, Code = <old code>, Textures = unknown })`. The id stays reserved,
`GetItem(id)` and `GetItem(code)` return that placeholder (no attributes, no behaviors), clients receive it too. The in-game run logged
exactly that: `Found 1 missing Items` / `Added unknown Item for 1 Items` / `modernarsenal:attachment-laser`.

**Decision: remove the item, keep no legacy item.** The vanilla placeholder already is the crash-free path for loose stacks (inventories,
chests, ground storage, bench slots) and it brings the real item back if the code is ever registered again. A hidden legacy item would
have needed a shape, texture and lang entry of its own and would only have given the black block a name; it would not make the laser
usable. What VS cannot do is the laser fitted to a gun: it sits as a nested `ItemstackAttribute` in the gun's `ma:attach` tree, loads
unresolved and resolves to the placeholder, which is no attachment. That part is the mod's job:

- `Shared/AttachmentMigration.cs` (pure, unit tested): an entry is **stale** when it holds no item stack (or another attribute type),
  when its id no longer resolves, when it resolves to a missing placeholder (`IsMissing`), or when the item is not an attachment
  (`attributes.attachment` absent). An unresolved stack is only judged with a world (without one nothing is dropped on a guess).
  `Strip(gun, world)` removes every stale entry (the `ma:attach` attribute goes too when it ends up empty, so the gun is attribute-identical
  to a plain one) and returns `slot=code` for the log.
- **Readers ignore it.** `AttachmentUtil.GetAttachment` returns null for a stale entry (and no longer throws on a damaged entry of another
  type); every client and server read goes through it (`FirearmStats`, `AttachmentRenderer` meshes and gun racks, `ViewModelMeshes`,
  `Zeroing`, `LauncherUtil`, the bayonet code, the bench). `CanAttach` treats a stale entry as a free slot, so a foregrip can go on before
  the server has stripped the gun.
- **The server strips it** where the 0.520 caliber migration already normalizes a held gun (`FirearmServer.Migration.cs`,
  `MigrateAttachments`, next to `MigrateCaliber`): every tick while the gun is held (also a manned tripod's gun), before a shot and before a
  reload / unjam / mode / ammo action. The player gets one chat line per removed attachment (`attachment-removed-stale`: "Your M4A1: the
  laser attachment is no longer part of Modern Arsenal and was taken off."), the server log a Notification. Nothing is given back (the item
  no longer exists). Cost while nothing is stale: `HasAnyAttachment` plus five cached lookups per held gun and tick, no allocation.
- **Gunsmith Bench**: `InventoryGunsmith.SyncAttachmentSlotsFromGun` (a gun put on the bench) strips on the server first;
  `DropStaleAttachments` runs one tick after a bench is loaded (`MABEGunsmithBench.Initialize`, deferred because Initialize runs while the
  chunk loads) and clears a bench slot that still mirrors the placeholder. Logged as `Gunsmith bench at ...: a removed attachment came off
  the gun on it`.
- Guns in chests, racks or on a tripod nobody mans keep the stale entry until they are held; all their render paths ignore it.

Tests (`tests/ModernArsenal.Tests/NoLaserTests.cs`, 10): placeholder is stale and reads as empty (stats unchanged), strip keeps the other
attachments and runs once, a laser-only gun ends attribute-identical, fresh guns untouched, the slot takes a foregrip, unresolvable ids
only judged with a world, non-attachments and damaged entries, an old-save gun written to bytes and read back resolving to the
placeholder, no laser item / recipe / field / link left in the assets, pistols without and other guns with the underbarrel slot.

## 3. In-game check (two rounds, one world)

The real old-save case needs a world that knew the laser. Round A ran the **base build (17aa1da, a temporary detached worktree, removed
afterwards)** on a scratch data path: an M4A1 with laser + ACOG in hotbar slot 0, an M1911 with a laser in slot 1, a loose laser in slot 2,
a Gunsmith Bench holding an M4A1 with laser + red dot, and the M192 tripod with an M249 wearing a laser (the old tester argument); the world
saved on exit. Round B loaded the **same world with this branch** (new AutoShot act `/mashot swap a b`, swaps two hotbar slots).

| shot | result |
|---|---|
| ![](img/v052-nolaser/before-m4a1-laser.jpg) | before (base build): the laser beam from the M4A1 |
| ![](img/v052-nolaser/before-bench-laser.jpg) | before: the bench gun with the laser in Under, hip spread 3.5 -> 2.1 |
| ![](img/v052-nolaser/after-load-m4a1.jpg) | after: the held M4A1 loaded with its ACOG, no beam; the loose laser is VS's black placeholder block in slot 3; the old tripod gun draws without a beam |
| ![](img/v052-nolaser/after-chat-unknown-item.jpg) | the two chat lines (M4A1 at join, M1911 when swapped in); the placeholder held in third person (player name line masked) |
| ![](img/v052-nolaser/after-bench.jpg) | the benched gun: Under empty, red dot kept, hip spread 3.5 (no laser bonus) |
| ![](img/v052-nolaser/after-tripod-fire.jpg) | regression: `/matripod emplaced man`, the M249 on the tripod fires (100 -> 99) |
| ![](img/v052-nolaser/after-m4a1-foregrip-ads-fire.jpg) | regression: a plain M4A1 with a foregrip, ADS and fire (30 -> 29) |

Ammo counters in the AutoShot log: the stripped M4A1 fired 30 -> 29, the stripped M1911 7 -> 6. Server log: `removed attachment(s)
underbarrel=attachment-laser taken off a modernarsenal:gun-m4a1` at join, the same for the M1911 at the swap, and the bench line at load.
No Error or Warning line in the server or client log; the one Fatal is the harness's known soft-exit NullReferenceException in
`GuiScreenRunningGame.RenderToPrimary` after DONE (also in the base round).

## 4. Not verified / notes for the lead

- The placeholder's name is the raw lang key (`modernarsenal:item-attachment-laser`), as for any item of an uninstalled mod. Keeping only
  that one lang key (e.g. "Laser Sight (removed)") would name it; not done because the brief asks for every key to go.
- Multiplayer was not run; the strip is server-side and sends the slot like the caliber migration does.
- A gun rack holding a laser gun was not staged; racks use the same `AttachmentRenderer` path as the bench and the held gun (ignores the
  entry) and keep the entry until the gun is taken and held.
- The remaining "laser" strings in the repo are history: older reports, CHANGELOG entries of earlier releases, the gapfix report note, the
  gapfix shot list comment, the Removed line, the DESIGN / API notes about removed items and the `v06g-guns-proposal.json` note.
