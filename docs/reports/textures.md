# Textures report (TEXTURE agent)

## Done
- Generator: `tools/texgen/gen.js` (pure Node, zlib PNG encoder + CRC32, RGBA 8-bit). Run with `node tools/texgen/gen.js`. Regenerates every file below deterministically.
- Material noise is periodic value noise over the 32-texel tile (cell counts divide 32), so all `mat/*.png` tiles are seamless.
- Contact sheet reviewed: `tools/texgen/contact-sheet.png` (each material shown 2x2 and scaled 4x, numbered in the order below).
- Scope overlay, hitmarker, modicon and bench textures viewed. Slot glyph and hitmarker alpha verified numerically (glyphs max alpha 110, hitmarker opaque white on transparent).

## Files produced (all under `ModernArsenal/assets/modernarsenal/textures/` unless stated)

Palette, `item/gun/mat/` (32x32, seamless):
1. `gunmetal.png` (#46484c)
2. `blued-steel.png` (#343a46)
3. `steel-worn.png` (#787a7d, heavier scratches and wear)
4. `parkerized.png` (#50524e, grainy)
5. `chrome.png` (#bec0c4, soft sheen)
6. `polymer-black.png` (#232326, stipple)
7. `polymer-tan.png` (#aa966e, stipple)
8. `polymer-olive.png` (#5a5f3c, stipple)
9. `wood-walnut.png` (#643c23 with grain lines)
10. `wood-light.png` (#aa7d50 with grain lines)
11. `brass.png` (#be9b3c)
12. `copper.png` (#b4643c)
13. `lead.png` (#6e6e78)
14. `rubber-grip.png` (#1e1e1e, stippled)
15. `glass-lens.png` (blue tint, alpha ~140, diagonal highlight)
16. `glass-red.png` (glowing red, opaque)
17. `rpg-olive.png` (#55593a)
18. `warhead-olive.png` (#4b5532)
19. `shell-red.png` (12ga hull, crimp bands)
20. `cardboard.png` (#a07d55, fibre and speckle)
21. `leather.png` (#784b2d, pebbled)
22. `aluminum.png` (#a5a8ac, brushed)
23. `rail.png` (picatinny ridges, 8px pitch along X)
24. `knurled.png` (diamond checkering, 8px pitch)
25. `black-paint.png` (#191919)
26. `orange-tip.png` (#e6781e)

GUI, `gui/`:
- `scope-overlay.png` (1024x1024, opaque black outside radius 0.425*size with a 12px soft edge, inner vignette, 2px crosshair, thicker outer posts, mil-dots)
- `hitmarker.png` (64x64, white anti-aliased X with centre gap, transparent background)
- `slot-optic.png`, `slot-muzzle.png`, `slot-magazine.png`, `slot-underbarrel.png`, `slot-gun.png`, `slot-kit.png` (32x32 white glyphs, alpha 110, transparent)

Gunsmith bench, `block/gunsmithbench/`:
- `top.png` (32x32 worn wood planks with seams, stains, scratches)
- `side.png` (32x32 horizontal plank side)
- `metal.png` (32x32 dark steel vise plate with bolt holes)
- `front.png` (32x32 wood front with two drawer outlines and pulls)

Mod icon:
- `ModernArsenal/modicon.png` (128x128, dark vignette background, light stylised M4-style carbine silhouette)

Tooling:
- `tools/texgen/gen.js`
- `tools/texgen/contact-sheet.png`

Total: 26 palette + 1 scope + 1 hitmarker + 6 slots + 4 bench + modicon = 39 game/mod PNGs, plus the contact sheet.

## Deviations / notes
- DESIGN §7 lists `gunsmithbench/{top,side,metal,front}`; the spec's `metal` vise is produced as `metal.png`, as listed.
- Scope overlay clear radius follows the brief (0.425 * size = 435 px) rather than the "85% of height" wording in DESIGN §7; the two differ, and the brief value was used.
- Slot glyphs are filled silhouettes at alpha 110 as specified. They render invisibly in viewers that composite transparency onto white. That is expected, not a bug.
- Palette colours are the base colours from the brief; mottling and wear are kept low (roughly ±5%) to keep the textures from looking noisy.

## TODOs
- Textures are procedural placeholders. Hand-tuned versions can replace any file later without changing its name.
- Shape models should use these palette keys: `modernarsenal:item/gun/mat/<name>`.
