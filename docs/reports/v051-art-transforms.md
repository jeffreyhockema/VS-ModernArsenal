# 0.510 art batch G: transforms

Branch `v051-art-transforms`. All numbers come from `tools/shapepreview/derive-transforms.js` (then `--write` and the merge). Strips are 4x GUI slots rendered with the emulator (`tools/shapepreview/vsemu.js`, via the new `tools/shapepreview/transform-strips.js`; each tile has a "64" stack count in the lower left and the ground drop below it), top half before, bottom half after. Images in [img/v051-art-transforms/](img/v051-art-transforms/). The in-game round was NOT run: the AutoShot lock was held by the lead the whole time (and held non-gun items do not show in AutoShot anyway), so the first-person grenade size is emulator-only.

| Row | Status | What changed |
|---|---|---|
| #13 icon scale | fixed | Case piles: GUI fill = 0.8 x relative size (.22 LR 0.45; 9mm / .357 / .38 0.6; .45 / .50 AE 0.7; 5.56 / 7.62x39 / 12ga hull 0.8; 7.62x51 / .30-30 / .30-06 0.9; .50 BMG 1.0) and the picture is centred 4 px right / 3 px up (the clump clears the stack count). Trays: milder, fill 0.78 x (0.75 + 0.25 x rel). `cases_before_after.jpg`, `ammo_before_after.jpg`. |
| #25 rocket | fixed | Rocket icon lies on the slot diagonal (`guiTiltZ`, fill 0.95) instead of a 44x6 px horizontal sliver. |
| #25 frag grenade FP | partly | `config/viewmodel.json` category `grenade` scale 0.5 -> 0.32 (hands follow the shape, so they shrink with it). In the view-model emulator the hip grenade drops from about 22 % to about 12 % of the screen height (`grenade_after.jpg`). The audit's in-game shot showed a bigger grenade than the emulator's old hip pose, so 0.32 is an estimate: confirm in game. Flash grenade shares the category, so it follows. |
| #33 ground | fixed | `groundAtLeast`: dropped guns and items get a minimum length in blocks (vanilla dropped knife / hammer: about 0.6): pistols 0.55 (were 0.32-0.40), SMGs and the M79 0.85 (were 0.68-0.70), every other item 0.3 (were 0.11-0.2: .22 box, black powder, primer, case die, attachments, small cases). Long guns (0.84-1.4) are untouched. Pistols and pack guns now read as objects, not dots (`guns_before_after.jpg`, `hand_before_after.jpg`). Remaining: colour contrast on grass is not changed (tan boxes on a yellow-green floor stay low-contrast). |
| P3 MP5 / UMP45 / M4A1 | fixed (emulator) | GUI fill 0.95 -> 0.88 and the drawn picture is centred in the slot (`centreGui`; the solver centred the 3-D box). The emulator never showed the 3 px top crop; the margin is now about 3 px each side. |
| P3 blackpowder / casedie / reloadingpress (and crudepress) | fixed | `centreGui`: picture centred, they sat about 4 px low. `hand_before_after.jpg`. |
| P3 four hunting guns | not done | optional; the four icons are still near-identical (all lever/bolt rifles on the same diagonal). |

## Files
- `tools/shapepreview/derive-transforms.js`: `guiExtent`, `centreGui`, `groundAtLeast`, `CASE_REL`, `GUI_FILL_GUN`, `guiFill` / `guiShift` per MISC row, floors `GROUND_MIN_GUN` / `GROUND_MIN_ITEM`.
- `tools/shapepreview/transform-strips.js` (new): `node tools/shapepreview/transform-strips.js out.png cases ammo hand guns hunt`.
- Generated and committed: `config/mountpoints/*.json`, `docs/transforms-misc.json`, item JSON (`merge-transforms.js`), `config/viewmodel.json` (`categories.grenade.scale` only).

## Checks
Chain `release.ps1 -Models -Textures -SkipBoot` PASS up to the known `lang-coverage` failure; by hand: guide links 793 / 0 broken, ballistics, loudness, 626 tests, build, boot test errors=0.

## Hand-offs / remaining
- One in-game look: grenade size and hand placement (frag and flash), the three SMG/rifle icons at the slot top, case piles against the stack count.
- Ground colour contrast of small boxes on grass (texture work).
