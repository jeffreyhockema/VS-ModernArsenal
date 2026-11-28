# v0.510 art batch E (world)

Images: `docs/reports/img/v051-art-world/` (before on top, after below).

## #20 First-person sleeve (fixed)
- Wrong: the sleeve map was flat light grey and lost all contrast after the tint and exposure; the wrist stepped (fore_wrist 1.32x1.84, fore_gauntlet 1.56x2.12, hand_wrist 1.06x2.06).
- `tools/texgen/arms.js` `sleeve()` / `sleeveCuff()`: real plain weave (alternating 4 px threads), ripstop lines, long fold creases, sharp crease lines, seams with light topstitch; contrast about 3x higher. `tools/modelgen/gen-arms.js`: sleeve cuff narrows to 2.48x2.68, wrist skin 1.28x1.92, gauntlet 1.32x2.08 (was 1.56x2.12), hand wrist 1.16x2.04; strap moved with the gauntlet. Hand anchors, rig solving, `config/fparms.json` bone lengths untouched (only element data regenerated).
- Evidence: `arms-{m1911,ak47,marlin39a,r870}-before-after.jpg` (emulator hip + ADS), `game-marlin39a-hip-after.jpg` (real client, one AutoShot round, 14 captures: sleeve shows mottled cloth). Not re-shot in game before (existing audit shots cover it).
- Remaining: the tint is multiplied, so on dark garments the weave is still subtle; the elbow-to-cuff taper is a stepped cuboid.

## #31 M192 tripod (fixed)
- `gen-v06-tripod.js`: `te_adapter` box was inverted (y 5.95 -> 5.825); now y 5.665..6.0 with a z-fight-free footprint. Legs 0.95 u (was 0.55) as three parts each: steel lower tube, parkerized upper section, dark clamp collar; wider rubber feet (1.7 u) with a dark cap; dark leg hub under the head. Pintle height, head top, gun pin point and feet positions unchanged (C# constants safe). `tripod-before-after.jpg`.
- Remaining: legs are still straight tubes (no cross-brace or T&E detail); not checked in game.

## P3
- Gun rack (`modelgen-rack.js`): frame now 1.4 u proud of the plate, plus a felt back panel (`back_felt`), so felt.png is used visibly (the pegs already used it for pads). Peg/pad constants unchanged, RackLayout.cs untouched. `rack-before-after.jpg`. No in-game check with a gun on it.
- Dummy burlap (`gen-dummy.js`): per-thread tone variation, over/under weave, slubs, open gaps instead of a checkerboard. `dummy-after.jpg` (shape render; no before sheet). Stub arms/hands not changed.
- Steel target rust (`gen-targets.js` steel-stand): soft smoothstep blooms with orange/brown variation instead of a hard-threshold flat patch. No before/after image.
- Scorch decals (`gen-decals.js`): 8-10 wide soft soot streaks instead of 14-21 spikes, rounder core. Atlas rewritten. `scorch-before-after.jpg`.
- grenade40 entity: NOT done, it lives in `tools/modelgen/gen-v06-launchers-misc.js` (batch C owns it).

## Checks
release.ps1 stops at lang-coverage (pre-existing on base). By hand: validate-refs PASS (zfight 0), 624 tests pass, build OK, boot-test errors=0, check-guide-links OK, test-ballistics OK, loudness OK.

## Hand-offs
- Batch C: grenade40 entity shape (~1 u long, invisible in flight): make it a visible 40 mm round.
