// Modern Arsenal 0.520 pre.4 (v053-mauser): the 7.92x57mm Mauser caliber, in the shape tools/datagen/ballistics-data.js uses internally
// (merged there right after ballistics-data-v052.js: CALIBERS, VEL_PER_MM, REF_BARREL, DIAM, BATCH and LOADS).
// Gun: the Mauser Karabiner 98k (600 mm barrel, the reference barrel).
//
// 7.92x57mm Mauser (8x57 IS): a RIMLESS bottleneck case (case 57.00 mm, rim / base 11.95 mm, bullet .323 in / 8.20 mm, military cartridge
// 80.6 mm, C.I.P. maximum 82.0 mm), adopted in 1888 with a round-nose bullet, the pointed S bullet (S Patrone, adopted 1903, in service by
// 1905), the heavy s.S. (schweres Spitzgeschoss) boat-tail ball the standard German service round in the 1930s (1933 in the article's
// infobox) (en.wikipedia.org/wiki/7.92%C3%9757mm_Mauser, fetched). C.I.P. maximum pressure 390 MPa; SAAMI 35,000 psi (241 MPa): US load
// data and US factory ammunition are loaded to that reduced pressure (old 1888 rifles), European ammunition to the C.I.P. level.
// Case life: military 8x57 brass is as strong as .30-06 brass and the Mauser 98 action holds the case well: maxReloads 6, the .30-06
// split chances.
// Provenance flags as in ballistics-data.js / ballistics-data-v06g.js / ballistics-data-v052.js.
'use strict';

const fps = (f) => Math.round(f * 0.3048 * 10) / 10;

const CALIBERS = {
  '792x57': { name: '7.92x57mm Mauser', maxReloads: 6, caseMaterial: 'brass', primer: 'primer-largerifle', split: [0.04, 0.10, 0.25] },   // rimless
};
const BATCH = { '792x57': 20 };
const CASING = { '792x57': 'casing-792x57' };
const VEL_PER_MM = { '792x57': 0.28 };      // like the .30-06 / .303 British
const REF_BARREL = { '792x57': 600 };       // the Kar98k's 600 mm barrel: the s.S. figure is the service rifle's
const DIAM = { '792x57': 8.2 };             // 0.323 in (8.20 to 8.22 mm)

const L = (cal, type, o) => Object.assign({ cal, type }, o);
const LOADS = [
  // ================================================================ 7.92x57mm Mauser (600 mm Kar98k barrel)
  L('792x57', 'fmj', { name: '198 gr s.S. ball', bulletGr: 198, bc: 0.520, drag: 'G1', v: fps(2493), construction: 'fmj', pen: 1.2, comp: [148, 50, 0],
    powder: 46.0, powderName: 'IMR 4064',
    source: 'Patrone s.S. (schweres Spitzgeschoss): 12.8 g (198 gr) pointed boat-tail FMJ ball, 760 m/s (2,493 fps) and 3,697 J from the 600 mm Kar98k barrel; the standard German service ball of the 1930s and the Second World War, fired by the Kar98k and the MG 34 / MG 42 (en.wikipedia.org/wiki/7.92%C3%9757mm_Mauser, fetched). No authoritative BC is published for the s.S.: 0.52 G1 is an estimate (the PPU / Prvi Partizan 198 gr FMJ-BT made to the s.S. pattern is quoted at about 0.51 to 0.52). Powder: Speer 8mm Mauser data for its 200 gr spitzer, IMR 4064 42.0 gr (2,196 fps) to 46.0 gr (2,434 fps) (reloadingdata.speer.com 8mm_Mauser_8x57mm_200.pdf, fetched): US data is loaded to the reduced SAAMI pressure, so the C.I.P.-pressure service velocity sits above it; the Speer maximum is used',
    bcBasis: 'estimate (no published BC; the PPU 198 gr FMJ-BT s.S. copy is about 0.51 to 0.52)', powderBasis: 'Speer 200 gr IMR 4064 maximum (42.0 to 46.0 gr, SAAMI pressure), fetched PDF', verified: 'est' }),
  L('792x57', 'ap', { name: '183 gr S.m.K. armour-piercing', bulletGr: 183, bc: 0.470, drag: 'G1', v: fps(2575), construction: 'ap', pen: 1.9, comp: [50, 45, 88],
    powder: 46.0, powderName: 'factory nitrocellulose',
    source: 'Patrone S.m.K. (Spitzgeschoss mit Kern): 11.85 g (183 gr) pointed bullet with a hardened steel core in a lead sheath, 785 m/s (2,575 fps) (en.wikipedia.org/wiki/7.92%C3%9757mm_Mauser, fetched). No BC is published: 0.47 G1 is an estimate (lighter than the s.S., the steel core moves the centre of mass). Composition (lead / jacket / steel core grains) estimated. Factory-only load, no handloading data; the charge is the s.S. figure',
    bcBasis: 'estimate (no published BC)', powderBasis: 'none (factory-only load; the s.S. charge stands in)', verified: 'est' }),
  L('792x57', 'hp', { name: '170 gr Power-Shok soft point', bulletGr: 170, bc: 0.354, drag: 'G1', v: fps(2250), construction: 'sp', pen: 0.8, comp: [142, 28, 0],
    powder: 45.0, powderName: 'IMR 4064',
    source: 'Federal Power-Shok 8mm Mauser 170 gr jacketed soft point (8A): 2250 fps, G1 BC 0.354, 2025 / 1814 / 1620 / 1444 / 1292 fps at 100 to 500 yd, 1911 ft-lbf (federalpremium.com/rifle/power-shok/11-8A.html, fetched; test barrel not listed, the 600 mm reference barrel assumed). A US load at the reduced SAAMI pressure. Powder: Speer 8mm Mauser 170 gr Semi Spitzer SP data, IMR 4064 45.0 gr (2,509 fps) to 49.0 gr (2,723 fps) (reloadingdata.speer.com 8mm_Mauser_8x57mm_170.pdf, fetched); the Federal factory load is slower than even the start charge, so the start charge is used',
    bcBasis: 'published (Federal)', powderBasis: 'Speer 170 gr IMR 4064 start charge (45.0 to 49.0 gr), fetched PDF', verified: 'web' }),
];
LOADS.forEach((l) => { l.code = l.type === 'fmj' ? `ammo-${l.cal}` : `ammo-${l.cal}-${l.type}`; });

// published velocity tables (yd -> fps) and energies, pinned by tools/datagen/test-ballistics.js (3 %)
const TABLES = {
  'ammo-792x57-hp': [[100, 2025], [200, 1814], [300, 1620], [400, 1444], [500, 1292]],   // Federal Power-Shok 170 gr SP (8A)
};
const ENERGY_FTLB = { 'ammo-792x57': 2727, 'ammo-792x57-hp': 1911 };   // s.S. 12.8 g at 760 m/s = 3,697 J (Wikipedia); Federal 8A (published)

module.exports = { CALIBERS, BATCH, CASING, VEL_PER_MM, REF_BARREL, DIAM, LOADS, TABLES, ENERGY_FTLB };
