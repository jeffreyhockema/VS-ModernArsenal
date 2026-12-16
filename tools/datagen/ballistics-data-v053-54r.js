// Modern Arsenal 0.600 pre.1 (v053-54r): the 7.62x54mmR caliber, in the shape tools/datagen/ballistics-data.js uses internally
// (merged there right after ballistics-data-v052.js: CALIBERS, VEL_PER_MM, REF_BARREL, DIAM, BATCH and LOADS).
// Guns: the Mosin-Nagant M91/30 (730 mm barrel, the reference barrel) and the SVD Dragunov (620 mm).
//
// 7.62x54mmR: a RIMMED bottleneck case (C.I.P.: case 53.72 mm, rim 14.48 mm, base 12.37 mm, shoulder 11.61 mm, neck 8.53 mm outside,
// cartridge 77.16 mm, bullet 7.92 mm / .312 in; 64.2 gr of water; 390 MPa), adopted in 1891 with the 13.7 g round-nose ball, the 9.61 g
// "L" light spitzer ball from 1908, the 7N1 sniper load with the SVD in 1966 (en.wikipedia.org/wiki/7.62x54mmR, fetched). Commercial cases are
// Boxer-primed (large rifle), the military's Berdan. Case life: the cartridge runs at moderate pressure (a reloader's guess is "10 or more"
// reloads, shootingtimes.com "Reload 7.62x54R Mosin-Nagants", 2014, fetched), but many Mosin chambers are loose and the case is rimmed and
// tapered: maxReloads 5 with the split chances of the 5.56 / 7.62x39 (between the .303's 4 and the .30-06's 6).
// Provenance flags as in ballistics-data.js / ballistics-data-v052.js.
'use strict';

const fps = (f) => Math.round(f * 0.3048 * 10) / 10;

const CALIBERS = {
  '762x54r': { name: '7.62x54mmR', maxReloads: 5, caseMaterial: 'brass', primer: 'primer-largerifle', split: [0.05, 0.12, 0.28], rimmed: true },
};
const BATCH = { '762x54r': 20 };
const CASING = { '762x54r': 'casing-762x54r' };
const VEL_PER_MM = { '762x54r': 0.28 };    // like the .303 / .30-06 (about 85 fps per inch near 26 in)
const REF_BARREL = { '762x54r': 730 };     // the M91/30's 730 mm barrel: the L ball and the S&B soft point figures are from 730 mm barrels
const DIAM = { '762x54r': 7.92 };          // .312 in (handloaders use .311 bullets)

const L = (cal, type, o) => Object.assign({ cal, type }, o);
const LOADS = [
  // ================================================================ 7.62x54mmR (730 mm / 28.75 in M91/30 barrel)
  L('762x54r', 'fmj', { name: '148 gr L light ball', bulletGr: 148, bc: 0.338, drag: 'G1', v: 865, construction: 'fmj', pen: 1.2, comp: [110, 38, 0],
    powder: 50.5, powderName: 'Hodgdon H380',
    source: 'Soviet "L" (lyogkaya pulya) light ball of 1908, the service round of the M91/30: 9.61 g (148.3 gr) lead-core spitzer, G1 about 0.338 (en.wikipedia.org/wiki/7.62x54mmR, fetched); 865 m/s from the 730 mm barrel (the same article\'s 150 gr FMJ row, 73 cm barrel; the Mosin-Nagant article gives about 865 m/s for the rifle). Shooting Times chronographed military 148 gr ball at just under 2,800 fps (853 m/s) from an M91/30. Powder: Hornady Handbook .312 150 gr spire point (26.5 in), H380 46.8 to 54.3 gr (2,400 to 2,800 fps; via chuckhawks.com/30Russian.htm, fetched), 50.5 gr mid',
    bcBasis: 'published (Wikipedia, about 0.338 G1)', powderBasis: 'Hornady 150 gr H380 data (mid of 46.8 to 54.3 gr), via Chuck Hawks', verified: 'web' }),
  L('762x54r', 'ap', { name: '145 gr 7N13 steel-core AP', bulletGr: 145, bc: 0.370, drag: 'G1', v: 828, construction: 'ap', pen: 1.9, comp: [40, 35, 70],
    powder: 50.0, powderName: 'factory (Berdan primed)',
    source: 'Russian 7N13 armour-piercing (heat-hardened steel core in a lead sleeve, bimetal jacket): 9.4 g (145 gr), 828 m/s (en.wikipedia.org/wiki/7.62x54mmR service-cartridge table, fetched; test barrel not stated, the 730 mm reference assumed). No BC is published: 0.37 G1 is an estimate from the steel-core LPS ball of the same shape (0.374 G1, same table). Factory-only load, no handloading data; the charge is the L-ball handload for the recipe',
    bcBasis: 'estimate (the LPS steel-core ball, 0.374 G1)', powderBasis: 'none (factory-only load)', verified: 'est' }),
  L('762x54r', 'inc', { tracer: 'green', name: '160 gr B-32 API', bulletGr: 160, bc: 0.390, drag: 'G1', v: 809, construction: 'apinc', pen: 1.6, comp: [25, 40, 95],
    powder: 50.0, powderName: 'factory (Berdan primed)',
    source: 'B-32 armour-piercing incendiary (7BZ3, adopted 1932): 10.39 g (160 gr), hardened steel core with an incendiary charge in the nose, 809 m/s (en.wikipedia.org/wiki/7.62x54mmR service-cartridge table, fetched; test barrel not stated, the 730 mm reference assumed). No BC is published: 0.39 G1 is an estimate (heavier and longer than the 0.374 LPS). Russian incendiaries are marked with a black tip over red; the trace colour follows the BZT of the 7.62x39 (green, Russian practice). Factory-only load',
    bcBasis: 'estimate (no published BC)', powderBasis: 'none (factory-only load)', verified: 'est' }),
  L('762x54r', 'match', { name: '152 gr 7N1 sniper', bulletGr: 152, bc: 0.402, drag: 'G1', v: Math.round((823 + 0.28 * (730 - 620)) * 10) / 10, construction: 'match', pen: 1.3, comp: [73, 41, 38],
    powder: 43.9, powderName: 'IMR 3031',
    source: '7N1 sniper cartridge, made for the SVD from 1966: 9.8 g (152 gr) steel-jacketed boat-tail with a 37.5 gr mild steel core over 72.6 gr of lead and an air pocket in the nose, 823 m/s from the SVD (en.wikipedia.org/wiki/7.62x54mmR; firearmsnews.com "Testing Combloc Sniper Cartridges", both fetched); G1 0.402 / G7 0.216 measured by Doppler radar (Firearms News). The 823 m/s is taken from the SVD\'s 620 mm barrel to the 730 mm reference with 0.28 m/s per mm (854 m/s). Powder: Sierra 7.62x54R data, .308 150 gr, IMR 3031 43.9 gr accuracy load (sierrabullets.com 7.62x54R PDF, fetched)',
    bcBasis: 'published (Doppler, Firearms News)', powderBasis: 'Sierra 150 gr IMR 3031 accuracy load, fetched PDF', verified: 'web' }),
  L('762x54r', 'hp', { name: '180 gr S&B soft point', bulletGr: 180, bc: 0.305, drag: 'G1', v: fps(2625), construction: 'sp', pen: 0.8, comp: [150, 30, 0],
    powder: 45.5, powderName: 'Hodgdon Varget',
    source: 'Sellier & Bellot 7.62x54R 180 gr SP (SB76254RB): 2,625 fps, 2,336 / 2,066 / 1,814 / 1,577 fps at 100 to 400 yd, 2,753 ft-lbf, G1 0.305 / G7 0.153, 28.75 in (730 mm) test barrel (sellierbellot.us product page, fetched). Powder: Shooting Times "Reload 7.62x54R Mosin-Nagants" (2014): 180 gr Sierra Pro Hunter .311, Varget 45.5 gr, about 2,520 fps from a 27 in barrel',
    bcBasis: 'published (Sellier & Bellot)', powderBasis: 'Shooting Times 180 gr Varget load (one published charge, no min-max table)', verified: 'web' }),
];
LOADS.forEach((l) => { l.code = l.type === 'fmj' ? `ammo-${l.cal}` : `ammo-${l.cal}-${l.type}`; });

// published velocity tables (yd -> fps) and energies, pinned by tools/datagen/test-ballistics.js (3 %)
const TABLES = {
  'ammo-762x54r-hp': [[100, 2336], [200, 2066], [300, 1814], [400, 1577]],   // Sellier & Bellot 180 gr SP (SB76254RB)
};
const ENERGY_FTLB = { 'ammo-762x54r': 2646, 'ammo-762x54r-hp': 2753 };   // L ball 148 gr at 865 m/s (1/2 m v^2); S&B SP (published)

module.exports = { CALIBERS, BATCH, CASING, VEL_PER_MM, REF_BARREL, DIAM, LOADS, TABLES, ENERGY_FTLB };
