// Modern Arsenal 0.520 (v052-303): the .303 British caliber, in the shape tools/datagen/ballistics-data.js uses internally
// (merged there right after ballistics-data-v06g.js: CALIBERS, VEL_PER_MM, REF_BARREL, DIAM, BATCH and LOADS).
// Guns: the Lee-Enfield SMLE Mk III* (25.2 in / 640 mm barrel, the reference barrel) and the Lewis gun Mk I (26.25 in / 667 mm).
//
// .303 British: a RIMMED bottleneck case (rim 0.540 in, case 2.222 in / 56.4 mm, cartridge 3.075 in / 78.1 mm, bullet 0.312 in / 7.92 mm),
// adopted in 1888 with black powder, cordite from 1891/92, the Mk VII spitzer ball in November 1910 (en.wikipedia.org/wiki/.303_British, fetched;
// britmilammo .303 ball page, fetched). Commercial cases are Boxer-primed (large rifle); the military's were Berdan.
// Case life: Lee-Enfield chambers are generous and the rear locking lugs let the case stretch, so .303 brass is known for a short life
// (handloaders report 3 to 5 full-power reloads; 303british.com "Reloading the .303 British: chambers and headspace", fetched, and forum
// figures): maxReloads 4, split chances like the short-lived 7.62x39 brass.
// Provenance flags as in ballistics-data.js / ballistics-data-v06g.js.
'use strict';

const fps = (f) => Math.round(f * 0.3048 * 10) / 10;

const CALIBERS = {
  '303': { name: '.303 British', maxReloads: 4, caseMaterial: 'brass', primer: 'primer-largerifle', split: [0.05, 0.12, 0.28], rimmed: true },
};
const BATCH = { '303': 20 };
const CASING = { '303': 'casing-303' };
const VEL_PER_MM = { '303': 0.28 };      // like the .30-06 / 7.62x51 (about 85 fps per inch near 25 in)
const REF_BARREL = { '303': 640 };       // the SMLE's 25.2 in barrel: the Mk VII figure is the service rifle's
const DIAM = { '303': 7.92 };            // 0.312 in

const L = (cal, type, o) => Object.assign({ cal, type }, o);
const LOADS = [
  // ================================================================ .303 British (25.2 in / 640 mm SMLE barrel)
  L('303', 'fmj', { name: '174 gr Mk VII ball', bulletGr: 174, bc: 0.450, drag: 'G1', v: fps(2440), construction: 'fmj', pen: 1.2, comp: [128, 46, 0],
    powder: 38.5, powderName: 'IMR 4895',
    source: 'Cartridge S.A. Ball .303 inch Cordite Mark VII (approved November 1910): 174 gr pointed flat-base bullet with an aluminium (later paper or fibre) nose filler in front of the lead core, cupro-nickel envelope, about 37 gr Cordite MDT 5-2, 2,440 fps (744 m/s) at 19.5 tsi (britmilammo .303 inch ball Mark VI to VIIIz page and en.wikipedia.org/wiki/.303_British, both fetched; the SMLE article gives 2,441 fps for its 25.2 in barrel). No authoritative BC is published (snippets quote 0.405 to 0.467 G1; a 174 gr boat-tail FMJ table of PPU fits 0.51): 0.45 G1 is an estimate for the flat-base spitzer. Powder: Sierra .303 British data for 174 gr bullets, IMR 4895 about 35.3 to 41.6 gr (sierrabullets.com load data PDF, fetched; columns partly garbled), 38.5 gr mid. The light nose filler is why the Mk VII tumbles early in flesh',
    bcBasis: 'estimate (no published BC; between the quoted 0.405 and 0.467, below the boat-tail fit)', powderBasis: 'Sierra 174 gr IMR 4895 data (mid of about 35.3 to 41.6 gr), fetched PDF', verified: 'est' }),
  L('303', 'ap', { name: '174 gr W Mk I armour-piercing', bulletGr: 174, bc: 0.440, drag: 'G1', v: fps(2500), construction: 'ap', pen: 1.9, comp: [45, 36, 93],
    powder: 37.0, powderName: 'factory Cordite MDT 5-2',
    source: 'Cartridge S.A. Ball .303 inch Mark VII W (named W Mark I in 1927; nitrocellulose W Mark Iz from November 1917): 174 gr with a 93 gr hardened steel core in a lead sheath, 37 gr Cordite MDT 5-2 or 43 gr nitrocellulose, about 2,500 fps at 20.5 tsi; acceptance: 70 % of bullets through a 10 mm plate at 100 yd (britmilammo .303 inch armour-piercing page, fetched). No BC is published: 0.44 G1 is an estimate (the ball 0.45, the steel core moves the centre of mass). Factory-only load, no handloading data',
    bcBasis: 'estimate (no published BC)', powderBasis: 'none (factory-only load; the service charge)', verified: 'est' }),
  L('303', 'hp', { name: '180 gr Power-Shok soft point', bulletGr: 180, bc: 0.328, drag: 'G1', v: fps(2460), construction: 'sp', pen: 0.8, comp: [150, 30, 0],
    powder: 39.0, powderName: 'IMR 4895',
    source: 'Federal Power-Shok .303 British 180 gr jacketed soft point (303AS): 2460 fps, G1 BC 0.328, 2206 / 1966 / 1744 / 1542 / 1363 fps at 100 to 500 yd, 2418 ft-lbf (federalpremium.com/rifle/power-shok/11-303AS.html, fetched; test barrel not listed, the 25.2 in reference barrel assumed). Powder: Speer .303 British 180 gr SPRN data, IMR 4895 37.0 gr (2,212 fps) to 41.0 gr (2,420 fps) (reloadingdata.speer.com 303_British_180.pdf, fetched), 39.0 gr mid',
    bcBasis: 'published (Federal)', powderBasis: 'Speer 180 gr IMR 4895 data (mid of 37.0 to 41.0 gr), fetched PDF', verified: 'web' }),
];
LOADS.forEach((l) => { l.code = l.type === 'fmj' ? `ammo-${l.cal}` : `ammo-${l.cal}-${l.type}`; });

// published velocity tables (yd -> fps) and energies, pinned by tools/datagen/test-ballistics.js (3 %)
const TABLES = {
  'ammo-303-hp': [[100, 2206], [200, 1966], [300, 1744], [400, 1542], [500, 1363]],   // Federal Power-Shok 180 gr SP (303AS)
};
const ENERGY_FTLB = { 'ammo-303': 2300, 'ammo-303-hp': 2418 };   // Mk VII 174 gr at 2440 fps (1/2 m v^2); Federal 303AS (published)

module.exports = { CALIBERS, BATCH, CASING, VEL_PER_MM, REF_BARREL, DIAM, LOADS, TABLES, ENERGY_FTLB };
