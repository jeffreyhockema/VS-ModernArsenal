'use strict';
// v060-fix-rust: per-gun material corrections for the rust pass, shared by tools/texgen/rust.js (textures) and tools/datagen/gen-rusted.js
// (texture remaps and the derived rusted shapes). The gun generators name a palette material by its colour, not by what the part is made of:
// the M4A1's aluminium receiver is 'parkerized', the M9's alloy frame 'black-paint', the UMP45's polymer receiver 'gunmetal'. Rust only
// grows on steel, so those parts are rusted as what they really are:
//   'anod'          anodised / painted aluminium: the finish fades to a dull grey, worn edges show bare metal, white oxide powder, no orange
//   <material name> rusted like that palette material (e.g. 'polymer-black': faded, chalky plastic)
//
// MAT[gun][material] = kind    every part of that palette material on that gun (palette faces and detail-atlas regions)
// EL[gun] = [{ re, as, grime }] only the elements whose name matches re (palette faces: gen-rusted.js writes a derived shape
//                               shapes/item/rustedgun/<gun>.json that points them at the rusted tile; detail-atlas regions painted for
//                               that element: camo-regions.js `el`; the shared swatch tiles of the pack guns have no element)
const MAT = {
  m4a1: { parkerized: 'anod' },        // upper and lower receiver, carry-handle sight, charging handle, forward assist: 7075 / 7075-T6 aluminium
  m9: { 'black-paint': 'anod' },       // the alloy frame and trigger guard (Bruniton over aluminium)
};
const EL = {
  m4a1: [{ re: /^(rail_base|rail_rib\d|hg_rail_)/, as: 'anod' }],                                   // the aluminium flat-top and handguard rails
  ump45: [{ re: /^(receiver$|receiver_cover|handguard$|handguard_belly)/, as: 'polymer-black' }],   // the polymer receiver and handguard
  scarh: [{ re: /^(upper_receiver|upper_rear|handguard)/, as: 'anod', grime: 1 }],                  // the aluminium upper (tan anodised); grime (v060-fix2-rust2): dirty, not chalky (it read near-white in daylight)
  spas12: [{ re: /^(receiver|receiver_top|receiver_step)$/, as: 'anod' }],                         // the light-alloy receiver
};
// palette tiles rust.js also writes as anodised aluminium (textures/item/gun/rust/anod/<material>.png); gen-rusted.js fails on any other
const ANOD_TILES = ['parkerized', 'black-paint', 'gunmetal'];

/** How grimy an anodised part ages (EL grime: 0 = the default bare-metal wear and white oxide, 1 = caked dirt, little wear, sparse grey oxide). */
function grime(gun, el) {
  for (const o of EL[gun] || []) if (el && o.re.test(el)) return o.grime || 0;
  return 0;
}

/** The rust kind of one part: the EL override of its element, else the MAT override of its material, else null (rust as the material). */
function override(gun, mat, el) {
  for (const o of EL[gun] || []) if (el && o.re.test(el)) return o.as;
  return (MAT[gun] && MAT[gun][mat]) || null;
}

module.exports = { MAT, EL, ANOD_TILES, override, grime };
