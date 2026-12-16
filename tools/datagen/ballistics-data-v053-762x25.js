// Modern Arsenal 0.520 pre.4 (v053-ppsh): the 7.62x25mm Tokarev caliber, in the shape tools/datagen/ballistics-data.js uses internally
// (merged there after ballistics-data-v052.js: CALIBERS, VEL_PER_MM, REF_BARREL, DIAM, BATCH and LOADS).
// Gun: the PPSh-41 (269 mm barrel, the reference barrel: the Soviet service figures for the submachine gun are the reference).
//
// 7.62x25mm Tokarev: a RIMLESS BOTTLENECK pistol case (C.I.P.: case 25.00 mm, rim 9.95 mm, base 9.83 mm, shoulder 9.48 mm, neck 8.50 mm,
// bullet 7.85 mm / .309 in, cartridge 35.20 mm, 250 MPa; en.wikipedia.org/wiki/7.62x25mm_Tokarev, fetched). Adopted as the Soviet pistol and
// submachine gun round in 1930 ("Model 1930"), developed from the 7.63x25 Mauser with a hotter charge and the 5 mm Nagant primer
// (ru.wikipedia.org/wiki/7,62x25_мм_ТТ, fetched). Wartime cases were brass before the war, unplated steel during it (ru.wiki); here every
// load is the brass, Boxer-primed (small pistol) case of the commercial rounds (makarov.com Tokarev load data: Starline brass, Winchester
// Small Pistol primers; American Rifleman "Handloads: a Tokarev target load": Federal small pistol), so the case reloads like any pistol case.
// Case life: bottleneck pistol brass splits at the neck sooner than straight cases (ppsh41.com/reloading.htm, fetched: 6 of 25 S&B cases split
// within 10 reloads, the first after 3): maxReloads 6, the split chances between the pistol cases and the rifle cases.
// Provenance flags as in ballistics-data.js.
'use strict';

const fps = (f) => Math.round(f * 0.3048 * 10) / 10;

const CALIBERS = {
  '762x25': { name: '7.62x25mm Tokarev', maxReloads: 6, caseMaterial: 'brass', primer: 'primer', split: [0.04, 0.10, 0.24] },
};
const BATCH = { '762x25': 30 };          // a pistol case: the 9mm / .357 batch
const CASING = { '762x25': 'casing-762x25' };
// Velocity change per mm of barrel: the Type P ball does 420 to 455 m/s from the TT-33's 116 mm barrel and 488 to 500 m/s from the PPSh's
// 269 mm (ru.wiki TT-33 and PPSh pages, en.wiki PPSh-41: 488 m/s): about 0.33 m/s per mm; Sellier & Bellot's sheet gives 501 m/s from 120 mm
// and 1857 fps (566 m/s) from its 11.25 in (286 mm) test barrel: 0.39. 0.35 is used. Far more than the 9mm (0.14): the bottleneck case
// holds a slow-burning charge for its small bullet.
const VEL_PER_MM = { '762x25': 0.35 };
const REF_BARREL = { '762x25': 269 };    // the PPSh-41's 10.6 in barrel
const DIAM = { '762x25': 7.85 };          // .309 in (commercial bullets are .308; surplus bores measure .311 to .312)

const L = (cal, type, o) => Object.assign({ cal, type }, o);
const LOADS = [
  // ================================================================ 7.62x25mm Tokarev (269 mm / 10.6 in PPSh-41 barrel)
  L('762x25', 'fmj', { name: '85 gr Type P ball', bulletGr: 85.5, bc: 0.129, drag: 'G1', v: 490, construction: 'fmj', pen: 1.1, comp: [62, 23.5, 0],
    powder: 7.4, powderName: 'Accurate No. 7',
    source: 'Soviet 7.62 mm pistol cartridge with the Type P bullet (lead core in a copper-clad steel jacket, 5.5 g / 85.5 gr, factory charge 0.52 g; ru.wikipedia.org/wiki/7,62x25_мм_ТТ, fetched): 488 m/s from the PPSh-41 (en.wikipedia.org/wiki/PPSh-41, fetched; ru.wiki gives about 500 m/s), 420 to 455 m/s from the TT-33. 490 m/s is used for the 269 mm barrel. No BC is published for the Type P: 0.129 G1 is Sellier & Bellot\'s published BC for its 85 gr FMJ round nose of the same weight and form (sellierbellot.us product sheet SB762TOK, fetched), checked against S&B\'s own velocity table in test-ballistics.js. Powder: Lee data for 85 / 86 gr jacketed bullets, Accurate No. 7 7.1 to 7.7 gr (makarov.com/tokloaddata.html, fetched; start load 1421 fps from a pistol), 7.4 gr mid. The PPSh needs about 1550 fps to cycle (ppsh41.com/reloading.htm, fetched)',
    bcBasis: 'borrowed (S&B 85 gr FMJ RN, published 0.129 G1)', powderBasis: 'Lee 85-86 gr AA No. 7 data via makarov.com (mid of 7.1 to 7.7 gr), fetched', verified: 'web' }),
  L('762x25', 'ap', { name: '85 gr Pst steel core', bulletGr: 85.5, bc: 0.13, drag: 'G1', v: fps(1590), construction: 'ap', pen: 1.8, comp: [22, 24, 39.5],
    powder: 8.0, powderName: 'factory P-125',
    source: 'Soviet 7.62 mm Pst cartridge with the steel-core bullet (57-N-134S, adopted 1951): 5.5 g at 430 m/s and 508 J from the TT-33 (modernfirearms.net/?p=7578, fetched; ru.wiki 7,62x25 мм ТТ, fetched). Moved to the 269 mm reference barrel at 0.35 m/s per mm: 430 + 0.35 x 153 = 484 m/s (1590 fps). The wartime P-41 armour-piercing incendiary (a 4.8 g steel-core bullet at about 1600 fps from the PPSh, en.wiki) was never formally adopted. Core / jacket / lead split and the BC (0.13 G1, the ball figure with a slightly heavier nose) are estimates. Factory-only load: the service charge of 0.52 g (8.0 gr)',
    bcBasis: 'estimate (no published BC)', powderBasis: 'none (factory-only load; the 0.52 g service charge)', verified: 'est' }),
];
LOADS.forEach((l) => { l.code = l.type === 'fmj' ? `ammo-${l.cal}` : `ammo-${l.cal}-${l.type}`; });

// Sellier & Bellot SB762TOK 85 gr FMJ (sellierbellot.us product sheet, fetched): 1857 fps from an 11.25 in test barrel, BC 0.129 G1,
// 1717 / 1585 / 1352 fps at 25 / 50 / 100 yd. test-ballistics.js flies the borrowed BC from that muzzle velocity against this table (3 %).
const SB_TABLE = { bc: 0.129, v0Fps: 1857, pts: [[25, 1717], [50, 1585], [100, 1352]] };
const ENERGY_FTLB = { 'ammo-762x25': 491, 'ammo-762x25-ap': 480 };   // 1/2 m v^2 of the two loads at their reference velocity (Pst: modernfirearms 508 J = 375 ft-lbf from the TT-33)

module.exports = { CALIBERS, BATCH, CASING, VEL_PER_MM, REF_BARREL, DIAM, LOADS, SB_TABLE, ENERGY_FTLB };
