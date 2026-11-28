'use strict';
// Finish (camo / paint) definitions shared by tools/texgen/camo.js (textures) and tools/datagen/gen-showcase.js (config/camo.json,
// lang). The C# side (Shared/CamoUtil.cs) reads the generated config/camo.json: it never hard-codes a finish.
//
// `mats` are the palette materials (textures/item/gun/mat/<name>.png) a finish replaces. Everything else (steel, chrome, brass,
// glass, rubber, rails, knurling, leather) is kept. BASE_MATS = polymer + wood + paint + receiver finishes.
// v051: the bare steel (gunmetal, blued, worn steel) is part of every finish: before, desert / arctic / cerakote / woodland / urban / moss
// repainted only wood and polymer, so the receiver, slide and barrel of the AK-47, M4A1, M9, UMP45 and M79 stayed factory (the Deagle, all
// steel, had no finish atlas at all) while the big guns repainted fully. Small parts (sights, levers) are still skipped by camo.js.
const BASE_MATS = ['polymer-black', 'polymer-olive', 'polymer-tan', 'wood-walnut', 'wood-light', 'black-paint', 'parkerized', 'rpg-olive', 'gunmetal', 'blued-steel', 'steel-worn'];
const RUST_MATS = BASE_MATS;
const GILD_MATS = BASE_MATS.concat(['chrome', 'aluminum']);

// cost: alternatives, the first one the player can afford is taken. code = vanilla item code, `*` wildcard allowed at the end.
// Vanilla art pigments (nuggets of hematite = red ochre, limonite = yellow ochre, malachite = verdigris), charcoal, bone meal.
const FINISHES = [
  { id: 'woodland', name: 'Woodland', desc: 'Green and brown brush-stroke camouflage over the furniture, receiver and paint.', mats: BASE_MATS,
    cost: [[{ code: 'game:charcoal', qty: 2 }, { code: 'game:nugget-malachite', qty: 1 }]] },
  { id: 'desert', name: 'Desert Tan', desc: 'Sandy tan camouflage in three earth tones.', mats: BASE_MATS,
    cost: [[{ code: 'game:nugget-limonite', qty: 2 }, { code: 'game:bonemeal', qty: 1 }]] },
  { id: 'arctic', name: 'Arctic', desc: 'White and pale grey snow camouflage.', mats: BASE_MATS,
    cost: [[{ code: 'game:bonemeal', qty: 3 }]] },
  { id: 'urban', name: 'Urban Digital', desc: 'Grey digital pixel camouflage.', mats: BASE_MATS,
    cost: [[{ code: 'game:charcoal', qty: 2 }, { code: 'game:bonemeal', qty: 1 }]] },
  { id: 'moss', name: 'Forest Moss', desc: 'Moss green and bark brown, at home in a Vintage Story forest.', mats: BASE_MATS,
    cost: [[{ code: 'game:nugget-malachite', qty: 2 }, { code: 'game:nugget-hematite', qty: 1 }]] },
  { id: 'rustred', name: 'Temporal Rust', desc: 'Rust-red finish flecked with a faint temporal shimmer.', mats: RUST_MATS,
    cost: [[{ code: 'game:nugget-hematite', qty: 3 }]] },
  { id: 'cerakote', name: 'Cerakote Black', desc: 'Matte black ceramic coating.', mats: BASE_MATS,
    cost: [[{ code: 'game:charcoal', qty: 3 }, { code: 'game:beeswax', qty: 1 }]] },
  { id: 'gilded', name: 'Gilded', desc: 'Brushed gold plating over the whole gun. A showcase finish.', mats: GILD_MATS,
    cost: [[{ code: 'game:ingot-gold', qty: 1 }], [{ code: 'game:ingot-brass', qty: 2 }], [{ code: 'game:nugget-nativegold', qty: 6 }]] },
];

module.exports = { BASE_MATS, GILD_MATS, FINISHES };
