# Gunsmith report

Build: `dotnet build ... -p:BaseIntermediateOutputPath=obj/gunsmith/ -p:OutputPath=bin/gunsmith/` -> 0 errors, 0 warnings (with the other agents' files at the time).

## Done (all in `ModernArsenal/src/Gunsmith/`)
- `GunsmithModule`: registers `MABlockGunsmithBench`, `MABEGunsmithBench`, `MAItemAttachment`, `MAItemGunKit`. Client: custom slot icons `ma-optic|muzzle|magazine|underbarrel|gun|kit` drawn from `textures/gui/slot-*.png`; mesh cache is disposed on LeaveWorld, ReloadTextures, ReloadShapes and module Dispose.
- `MABlockGunsmithBench`: right-click -> BE; placement picks the `side` variant so the front faces the player (`SuggestedHVOrientation(...).Opposite`). Drops/rotation come from JSON.
- `MABEGunsmithBench` (BlockEntityOpenableContainer, vanilla quern pattern): open/close packets 1000/1001 via `toggleInventoryDialogClient`, persistence via Tree attributes, drops contents on break. Custom packet `2001` = repair (server checks range <= 8 and claim `Use` access).
- `InventoryGunsmith`: slots 0 gun, 1-4 optic/muzzle/magazine/underbarrel, 5 kit. Same logic runs on client (prediction) and server (authority). Gun in/out/replaced -> attachment slots populate/clear from the gun's `ma:attach` tree (gun keeps its attachments). Attachment slot changed -> `AttachmentUtil.SetAttachment` into the gun stack, gun slot marked dirty. Slots the gun lacks are `DrawUnavailable` and reject items. Swapping one compatible attachment for another is allowed. Removing a magazine attachment clamps `ma:ammo` (client and server); the server gives the surplus rounds (`ammo-<caliber>`) to the acting player (`Actor`, the player whose packet is processed) or drops them at the bench. Server plays `bench-attach` on every change. `DropAll` skips the attachment mirror slots (otherwise attachments would be duplicated).
- Slot classes `ItemSlotGun` (valid `FirearmProps`), `ItemSlotKit` (`MAItemGunKit`), `ItemSlotAttachment` (slot match + `AttachmentUtil.CanAttach`); client shows `TriggerIngameError` with the `attach-err-*` text when a drop is rejected.
- `GuiDialogGunsmith`: title, gun slot, 4 labelled attachment slots with icons, kit slot, Repair button (disabled unless gun + kit + something to repair), VTML stats panel (`GunStatsText`): damage (xpellets), rpm, mag, hip/ADS spread, recoil, range, zoom, noise as `base -> current` (green better, red worse; base = stats of the gun without attachments), durability + JAMMED/BROKEN, kit uses. Recomposes on slot changes.
- Repair (server): +50% max durability, clears jammed (broken = durability 0 is fixed by the durability gain), consumes 1 kit durability (kit removed at 0), plays `bench-repair`.
- `MAItemAttachment` tooltip (slot, compatible categories, zoom/overlay/suppressed/laser, % modifiers coloured good/bad). `MAItemGunKit` tooltip (effect + uses left).
- `AttachmentRenderer.ApplyToRender`: gun mesh (`TesselateItem`) + each attachment mesh translated by `mount/16` (mount from `config/mountpoints/<gunid>.json`: optic, muzzleAttach, magazine, underbarrel). Cached by `code|CacheKey`, uploaded as `MultiTextureMeshRef`, set on `renderinfo.ModelRef`. Fast path: no attachments -> returns after one tree lookup; attachments unchanged -> per-stack `ConditionalWeakTable` entry compares the 4 attachment ItemStack references (no allocations). Missing mount/shape skips that attachment (one debug log). If nothing could be drawn the vanilla mesh is left untouched (failure is cached too).

## Stubs / not done
- Laser beam is the core's job (as specified).
- No dedicated network channel was needed (`modernarsenal-gunsmith` unused).

## JSON / data changes needed
- None required. Optional: the bench lang keys `bench-title` and `bench-repair` already exist. Items rely on shape textures (no `textures` block in item JSON); if composite meshes appear untextured in game, add a `textures` map to the gun/attachment item JSON.
- Merge `docs/lang-keys-gunsmith.json` into `lang/en.json` (UI keys are unprefixed; code calls `Lang.Get("modernarsenal:<key>")`). Existing `gun-category-*`, `hud-jammed`, `hud-broken`, `attach-err-*` are reused. Note `gun-category-rifle` is "Assault Rifle" and `gun-category-battle` exists but no gun uses it.

## Notes for others
- CORE: call `AttachmentRenderer.ApplyToRender(capi, stack, target, ref renderinfo)` first in `OnBeforeRender`. When the gun has attachments `renderinfo.ModelRef` is replaced; the ADS/recoil logic works on `Transform` as usual. After repair or attachment changes the server marks the gun slot dirty so the stack is re-synced. Jam state is cleared with `RemoveAttribute("ma:jammed")`.
- Mount coordinates assume attachment and gun shapes share one unit space (both are tesselated to unit/16 blocks); verify visually.
- Potential Shared note: `CanAttach` returns `attach-err-occupied` for a filled slot; the bench treats that as "swap" for a non-empty slot.

## In-game test checklist
1. Craft/place the bench from all four sides: front faces you; right-click opens the dialog; Esc/E closes it; breaking drops gun, kit and any loose items once (no duplicated attachments).
2. Put a gun in the gun slot: attachment slots fill with already installed attachments; slots the gun lacks (sniper optic, RPG all, pistol optic) are greyed and reject drops with an error message.
3. Drop an incompatible attachment (acog on a pistol, scope on an SMG): rejected with the right message; compatible one installs, bench sound plays, stats panel shows green/red changes, held gun shows the attachment mesh at the right spot (check all 14 guns, all slots).
4. Take the attachment out: removed from the gun; remove the gun: slots clear; reinsert: slots refill. Shift-click gun/attachments from the inventory.
5. Extended mag on a loaded gun, fill to 45/30, remove the mag: gun ammo clamps to 30, the 15 surplus rounds appear in your inventory (or on the bench if full).
6. Repair: damage a gun (or jam it), insert kit, press Repair: +50% durability, jam cleared, kit uses drop 4 -> 3 ... kit disappears after the 4th use; button disabled when nothing to repair.
7. Multiplayer: two players on one bench (second player sees updates), a rejected action rolls back, relog persistence of gun + attachments + kit, no duplicate items.
8. Tooltips of attachments and kit; check the log for spam (should be silent except one debug line per missing mount point).
