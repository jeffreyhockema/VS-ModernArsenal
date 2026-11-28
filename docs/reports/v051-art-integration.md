# 0.510 art integration: the asset-audit batches merged, checked, and what is still open

Branch `v051-art-integration`, cut from `v051-integration` 61a52f9 (the audit commit e60af19 plus the v051-hands2 left-hand work).

## What was merged

Seven batches from [v051-asset-audit.md](v051-asset-audit.md), each with its own report:
- [v051-art-pack.md](v051-art-pack.md) (A, opus)
- [v051-art-orig.md](v051-art-orig.md) (B)
- [v051-art-items.md](v051-art-items.md) (C)
- [v051-art-finish.md](v051-art-finish.md) (D)
- [v051-art-world.md](v051-art-world.md) (E)
- [v051-art-sound.md](v051-art-sound.md) (F)
- [v051-art-transforms.md](v051-art-transforms.md) (G, after the merge)

The merge order was orig, items, finish, world, then sound, then pack, then transforms.

Conflicts:
- `CHANGELOG.md` and `docs/reports/README.md`: both sides kept.
- `config/viewmodel.json`: only derived anchor lines conflicted. The integration side was kept, and the anchors were re-derived by the chain.
- Generated detail, rust and camo atlases: either side taken, then regenerated.

Fixes made by the lead during the merge:
- **Foregrip anchor.** Batch C renamed the foregrip elements (`core`, `swell*`), so `derive-anchors.js`, which finds `gripLfg` by `/^grip\d/`, derived `null` for every gun's foregrip hand. The elements are named `grip0..3` again (`tools/modelgen-misc.js`).
- **Iron gun parts.** These now use their own shapes, from batch C's hand-off (`tools/datagen/gen.js`, `shapeBy`).

## Checks (merged tree = 5d33655's tree)

- **Full chain.** `release.ps1 -Models -Textures` is a fixed point: three runs, and the last leaves no diff. It passes up to `validate: translations`.
  - That step fails on the base too: the 0.510 keys are not yet translated. This is deferred to the end of pre.1 by the session that owns translations.
- **Validators and build.**
  - JSON, refs and z-fight: pass, 0 z-fights.
  - Completeness, guide links, ballistics and loudness: pass.
  - 626 unit tests pass; the Release build succeeds; the boot test reports errors=0.
- **Hands.**
  - Left wrist: `wrist-audit.js` gives the same bends for every long gun as on `v051-integration`. hands2 did not regress.
  - `pistol-hands.js` passes, including the new S&W 27 hip turn.
- **In-game.** Two AutoShot rounds:
  - 509 captures of the audit shot list on the merged build before batch G;
  - 36 captures of icons, ground and grenades after G.

## Before and after (in game, 1600x900)

| Sheet | What it shows |
|---|---|
| [ads-shots.jpg](img/v051-art-integration/ads-shots.jpg) → [ads-shots-after.jpg](img/v051-art-integration/ads-shots-after.jpg) | ADS of AK-47, M249, M4A1, R870, SCAR-H, UMP45; hip scopes of the Barrett and M40A3 |
| [pack-before.jpg](img/v051-art-integration/pack-before.jpg) → [pack-after.jpg](img/v051-art-integration/pack-after.jpg) | Marlin 39A, Marlin 336, Model 70, S&W 27 at hip and ADS |
| [m39ads-ba.jpg](img/v051-art-integration/m39ads-ba.jpg) | Marlin 39A ADS, centre crop, before and after |
| [pk-before.jpg](img/v051-art-integration/pk-before.jpg) → [pk-after.jpg](img/v051-art-integration/pk-after.jpg) | BAR, Garand, Thompson, Win 21 at hip |
| [hb-shots.jpg](img/v051-art-integration/hb-shots.jpg) → [hb-shots-after.jpg](img/v051-art-integration/hb-shots-after.jpg) → [g-hb.jpg](img/v051-art-integration/g-hb.jpg) | Hotbar icons: before, after the art batches, after batch G |
| [g-misc.jpg](img/v051-art-integration/g-misc.jpg) | Held grenades after G (frag and flash, now about hand-sized), small items on the ground |

## Status of the audit rows

| # | Row | Status |
|---|---|---|
| 1 | Marlin 39A, 336 and Model 70 ADS | **Partly fixed.** <ul><li>A real semi-buckhorn notch now holds the bead.</li><li>The receiver wall and wood step under the sights are gone.</li><li>The Model 70 lost its grey parts.</li><li>**Still open:** the stock comb and the black right glove dominate the frame. The eye sits behind the butt plate (`adsDist` 0.38). Moving it over the comb bends the left wrist past the 35 deg limit with the current anchors, so it needs a per-pose (ADS) support-hand anchor in `derive-anchors.js`, which belongs to the hands session. **P1 follow-up.**</li></ul> |
| 2, 8, 9, 10, 21 | ADS of the M4A1, SCAR-H, M249, R870 and UMP45 | **Fixed.** The M249 leaves are thinner but still read as posts; acceptable. |
| 3 | Marlin hip glove | Fixed on the 39A; mostly fixed on the 336 (a few cuff shapes remain). |
| 4, 5, 17 | Walnut, S&W 27, blued steel | Fixed: new tiles and skin swatches, and an S&W 27 hip pose in profile. |
| 6, 7, 29 | Bench gating; camo coverage; finish quality | Fixed. Unit test `FinishGatingTests`; the Deagle now has all 8 finishes. |
| 11, 14, 24 | Lenses, red dot and attachments, laser | Fixed. The scope is still wider than its mount (P3). |
| 12, 13, 22, 23 | Primers, cases, dies, trays | Fixed. 9 mm HP still shares the 9 mm tray, and .38 shares the .357 tray (P3). |
| 15, 16, 26, 32 | Sounds | Fixed by measurement. **Ear check wanted:** M249, M79, grenade throw, the rebuilt fire3 takes. |
| 18 | "Frozen" reloads | Harness artefact. The clips play; the shot list captured a null `reloadEmpty` role. |
| 19 | Rust | Fixed: normalised per region; pack wood weathers brown. |
| 20, 31 | Sleeve and wrist; tripod | Fixed. The weave is subtle on dark garments. |
| 25, 33 | Rocket icon, grenade size, ground drops | Fixed. The grenade checked in game; ground minimums are set. |
| 27, 28 | Pack receiver details, floating parts | Fixed. `conn.js` reports 1 component for every pack gun. |
| 30 | Scope overlays | Fixed (thicker reticle, clear glass). The hotbar is not hidden (engine class); the lens circle is reduced to clear it instead. |
| 34 | Gun parts | Fixed: iron parts wired; foregrip and extended mag rebuilt. |
| 35 | Texel density of the old guns | Not done: palette-wide and risky. |

## Open follow-ups

1. **P1: Marlin 39A, 336 and Model 70 ADS framing.** Needs an ADS-specific support-hand anchor (`derive-anchors.js`, hands session) so `adsDist` can move the eye forward over the comb. Then lower `stock_comb` or reduce the glove. This is the starter gun's most-seen view.
2. Ear check of the sound pass (see row 15).
3. P3 backlog:
   - bench `peg_bar` and gunkit mat UV stretch;
   - flash-grenade eyelets;
   - scope wider than its mount;
   - .38 and 9 mm HP trays;
   - the four hunting-gun icons look alike;
   - bench sound variants;
   - v06g sound listening pass;
   - SPAS-12 hinge;
   - RPG-7 PGO box;
   - texel density of the old guns.
4. The `make-shotlist.js` shot lists use the `reloadEmpty` role, which is null for tube and revolver guns; capture the real roles.
5. Cover and banner re-shoot for the release (`tools/moddb`).
