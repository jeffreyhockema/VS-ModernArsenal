# v0.4 testmenu

> **Screenshots:** the images this report refers to were removed from the repository in the 0.500 cleanup (they remain in the git history).

## Changed
- `ModernArsenal/src/Debug/Client/GuiElementCatalog.cs`: icons were drawn at 60% of the cell height (about 50 px), so long guns overhung the cell corners. They now use a fixed size of 30 unscaled px (vanilla draws slot items at 40 in a 48 slot; the cell icon area is about 54 px high). guiTransforms untouched.
- `ModernArsenal/src/Debug/GivePlacement.cs` (new): pure decision. Guns and `grenade-*` prefer the hotbar, everything else the backpack, other area as fallback.
- `ModernArsenal/src/Debug/TestKit.cs` `Give`: uses the placement. Per area: merge into partial stacks, then empty slots (hotbar 0-9, backpack from slot 4 so bag slots are skipped), `MarkDirty`. Fallback `TryGiveItemStack`, then drop at feet. Used by menu gun/item/kit actions and `/arsenal kit`.
- `tests/ModernArsenal.Tests/LogicTests.cs`: `GivePlacementTests` (71 tests pass).

## Verified
- Release build 0 errors/warnings, unit tests pass, boot test errors=0.
- AutoShot: `docs/reports/img/v04-testmenu-menu.png` (long guns SCAR-H, Remington, SPAS inside their boxes), `docs/reports/img/v04-testmenu-kit.png` (`/arsenal kit guns` then `ammo`: guns fill the hotbar; ammo is not visible in the hotbar).

## Limits
- Ammo/attachment/block/rusted tabs were not screenshotted; they share the same size constant. Icons are sized, not scissored, so an extreme guiTransform could still touch an edge.
- Backpack placement was not visually inspected (only the hotbar), and "full hotbar falls back to backpack" is covered by logic test only.
- Taste: icon size 30 gives a clear margin; raise `IconSize` toward 34 for bigger icons.
