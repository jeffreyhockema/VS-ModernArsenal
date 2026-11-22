// Modern Arsenal v0.6 "1915+" gun pack: the new calibers and loads, in EXACTLY the shape tools/datagen/ballistics-data.js uses internally.
// NOT wired in yet (phase 2 splices it, see docs/reports/v06g-loads.md "Splice for phase 2"):
//     const V = require('./ballistics-data-v06g.js');
//     Object.assign(CALIBERS, V.CALIBERS); Object.assign(VEL_PER_MM, V.VEL_PER_MM); Object.assign(REF_BARREL, V.REF_BARREL); Object.assign(DIAM, V.DIAM);
//     LOADS.push(...V.LOADS);           // before the LOADS.forEach(code) line
//
// Provenance flags follow tools/datagen/ballistics-data.js:
//   verified: 'web' = weight, velocity and BC of the headline load were read from a fetched manufacturer / reference page (or the BC is a
//                     documented fit to the published velocity table); the page is named in `source`;
//   verified: 'est' = estimate / the numbers come only from search snippets or class data (documented in `source` / `bcBasis`).
// POWDER CHARGES: the manufacturers' load pages carry no powder charge, and the loading manuals (Hodgdon, Speer, Nosler, Sierra, Alliant) are PDFs
// the fetch tool could not read. Charges are therefore the mid-range of the ranges quoted in search snippets of those manuals, or typical values
// recalled from them; each load says which in `powderBasis`. They are NOT load recommendations. Factory-only loads use a class estimate.
'use strict';

const fps = (f) => Math.round(f * 0.3048 * 10) / 10;

// ---------------------------------------------------------------- per-caliber case data (shape of CALIBERS in ballistics-data.js)
// .22 LR is rimfire: the priming compound is in the folded rim, the case cannot be reloaded and nothing can be recovered. It is marked
// the way the steel-cased 7.62x39 is marked ("no case to recover": `steelCase: true` on a LOAD, no entry in ammo-types CASING), but with its own
// flag `rimfire: true` on both the caliber and every load, so the handbook can say the right thing.
const CALIBERS = {
  '22lr': { name: '.22 LR', rimfire: true, maxReloads: 0, caseMaterial: 'rimfire brass', primer: 'none (rimfire)', split: [1, 1, 1] },
  '3030': { name: '.30-30 Winchester', maxReloads: 6, caseMaterial: 'brass', primer: 'primer-largerifle', split: [0.04, 0.10, 0.25] },
  '3006': { name: '.30-06 Springfield', maxReloads: 6, caseMaterial: 'brass', primer: 'primer-largerifle', split: [0.04, 0.10, 0.25] },
  '357':  { name: '.357 Magnum', maxReloads: 10, caseMaterial: 'brass', primer: 'primer', split: [0.03, 0.08, 0.20] },
};
// .38 Special is NOT a caliber of its own (it is a load type fired in the .357 Magnum revolver), but its SPENT CASE is a different, shorter case
// (1.155 in against 1.290 in): a fired .38 Special case can never be loaded into a magnum, so it gets its own case item family:
//   casing-38spl, casing-38spl-worn, casing-38spl-tired   (attributes.casing = { caliber: '38spl', tier, ammo: 'modernarsenal:ammo-357-38spl' })
// A load selects its case family with `caseKey: '38spl'` (absent = the caliber's own key). The C# side needs nothing: CasingRecovery reads
// attributes.ammo.casing of the ammo item, and CaseWear only appends the tier suffix. Reloading a magnum case with a .38 load is not offered.
const CASES = {
  '38spl': { name: '.38 Special', parent: '357', maxReloads: 12, caseMaterial: 'brass', primer: 'primer', split: [0.02, 0.06, 0.18], casing: 'casing-38spl', batch: 30 },
};
// reloading batch (cases per craft), like BATCH in gen-handloading.js
const BATCH = { '3030': 20, '3006': 20, '357': 30, '38spl': 30 };
// casing item per caliber, like CASING in ammo-types.js (22lr has none)
const CASING = { '3030': 'casing-3030', '3006': 'casing-3006', '357': 'casing-357' };

// m/s per mm of barrel against the reference barrel. 12ga / DIAM / REF_BARREL for 12ga are copies of the values in ballistics-data.js.
const VEL_PER_MM = { '22lr': 0.07, '3030': 0.28, '3006': 0.28, '357': 0.15, '12ga': 0.04 };
const REF_BARREL = { '22lr': 610, '3030': 610, '3006': 610, '357': 102, '12ga': 762 };
const DIAM = { '22lr': 5.66, '3030': 7.82, '3006': 7.82, '357': 9.07, '12ga': 18.4 };   // bullet diameters: .223, .308, .308, .357 in; the 12ga is the bore of ballistics-data.js
const PELLET_FORM = 1.85;   // same form factor as ballistics-data.js (smooth-sphere drag)
const LEAD_DENSITY = 11.34;

const L = (cal, type, o) => Object.assign({ cal, type }, o);
const LOADS = [
  // ================================================================ .22 Long Rifle (24 in / 610 mm reference barrel, see note)
  // The CCI pages do not state the test barrel. One retailer Q&A says the 1235 fps of the Mini-Mag comes from a 16 in barrel; the common
  // rimfire convention and the Marlin 39A (24 in) point to 24 in. 610 mm is used (4 % uncertainty, flagged in the report).
  L('22lr', 'fmj', { name: '40 gr plated RN (Mini-Mag)', bulletGr: 40, bc: 0.130, drag: 'G1', v: fps(1235), construction: 'fmj', pen: 0.45, comp: [40, 0, 0],
    powder: 1.2, powderName: 'factory flake / ball powder', rimfire: true,
    source: 'CCI Target Mini-Mag 22 LR (part 30), 40 gr copper-plated round nose: 1235 fps, G1 BC 0.130, 1092 / 1040 / 998 fps at 50 / 75 / 100 yd (CCI product page cci-ammunition.com/rimfire/cci/mini-mag/6-30.html, fetched). Test barrel not stated on the page. Rimfire: the powder charge is not published (about 1 to 2 gr in a .22 LR), 1.2 gr is an estimate',
    bcBasis: 'published (CCI)', powderBasis: 'none (factory-only rimfire load, typical .22 LR charge 1 to 2 gr)', verified: 'web' }),
  L('22lr', 'hp', { name: '36 gr plated HP (Mini-Mag HP)', bulletGr: 36, bc: 0.125, drag: 'G1', v: fps(1260), construction: 'hp', pen: 0.35, comp: [36, 0, 0],
    powder: 1.3, powderName: 'factory flake / ball powder', rimfire: true,
    source: 'CCI Mini-Mag HP 22 LR (part 31), 36 gr copper-plated hollow point: 1260 fps, G1 BC 0.125, 1104 / 1048 / 1003 fps at 50 / 75 / 100 yd (cci-ammunition.com/rimfire/cci/mini-mag-hp/6-962.html and /mini-mag/6-31.html, fetched). Test barrel not stated. Rimfire powder charge not published (estimate)',
    bcBasis: 'published (CCI)', powderBasis: 'none (factory-only rimfire load)', verified: 'web' }),
  L('22lr', 'sub', { name: '40 gr lead HP subsonic', bulletGr: 40, bc: 0.120, drag: 'G1', v: fps(1050), construction: 'hp', pen: 0.4, comp: [40, 0, 0],
    powder: 0.9, powderName: 'factory flake / ball powder', rimfire: true,
    source: 'CCI Sub-Sonic HP 22 LR (part 56), 40 gr lead hollow point: 1050 fps, G1 BC 0.120, 963 / 928 / 897 fps at 50 / 75 / 100 yd (cci-ammunition.com/rimfire/cci/sub-sonic-hp/6-56.html, fetched). Test barrel not stated. Rimfire powder charge not published (estimate, lighter than the high-velocity loads)',
    bcBasis: 'published (CCI)', powderBasis: 'none (factory-only rimfire load)', verified: 'web' }),

  // ================================================================ .30-30 Winchester (24 in / 610 mm test barrel, Hornady)
  L('3030', 'fmj', { name: '150 gr RN InterLock (soft point)', bulletGr: 150, bc: 0.190, drag: 'G1', v: fps(2390), construction: 'fmj', pen: 0.9, comp: [115, 35, 0],
    powder: 31.0, powderName: 'Hodgdon Varget',
    source: 'Hornady American Whitetail .30-30 Win 150 gr RN InterLock (item 80801): 2390 fps, 1959 / 1581 / 1276 fps at 100 / 200 / 300 yd, test barrel 24 in (hornady.com, fetched). The page lists no BC: G1 0.190 is a FIT of the solver to the published velocities (error under 0.1 %). A round nose is what tube magazines need. Powder: Speer .30-30 150 gr data, Varget 29.0 start to 33.0 max (search snippet of the Speer PDF), 31.0 gr mid',
    bcBasis: 'tuned to published Hornady velocities (no published BC)', powderBasis: 'Speer .30-30 150 gr data via search snippet (mid of 29.0 to 33.0), not re-fetched', verified: 'web' }),
  L('3030', 'tip', { name: '160 gr FTX LEVERevolution', bulletGr: 160, bc: 0.337, drag: 'G1', v: fps(2400), construction: 'hp', pen: 0.75, comp: [125, 35, 0],
    powder: 30.0, powderName: 'Hodgdon Varget',
    source: 'Hornady LEVERevolution .30-30 Win 160 gr FTX (item 82730): 2400 fps, 2151 / 1917 / 1700 fps at 100 / 200 / 300 yd, test barrel 24 in (hornady.com, fetched). The page lists no BC: G1 0.337 is a FIT to the published velocities (Hornady quotes 0.207 elsewhere for the same bullet but its 4DOF tables retain more speed than a G1 0.207 point mass; the fit reproduces the table, the number is what the simulator needs). The flexible polymer tip is safe in a tube magazine. Powder: estimated from the 150 gr data (Varget 30.0 gr), Hornady does not publish a mid charge here',
    bcBasis: 'tuned to published Hornady velocities (no published G1 BC reproduces the table)', powderBasis: 'estimate (scaled from the 150 gr Speer data)', verified: 'web' }),

  // ================================================================ .30-06 Springfield (24 in / 610 mm barrel)
  // CONSTRUCTION: only the 180 gr hunting soft point uses 'sp' (damage x1.15, a new construction, see the C# splice). The standard .30-30 and .357
  // loads are soft points too, but they are the caliber's reference round: their soft-point effect is part of the gun's damage number, so they stay 'fmj' (x1.0).
  // Tracer note: M25 tracer (about 2,750 fps, red tip) and M1 incendiary exist but are NOT loads here: the pack ships ball, AP and a hunting round.
  // A tracer is a flag on a load (tracer: 'red'), so a later release can add one without new mechanics.
  L('3006', 'fmj', { name: '150 gr M2 ball', bulletGr: 150, bc: 0.420, drag: 'G1', v: fps(2740), construction: 'fmj', pen: 1.2, comp: [108, 42, 0],
    powder: 45.0, powderName: 'Hodgdon H4895',
    source: 'M2 ball: 150 gr FMJ, 2,740 fps +/- 30 at 78 ft from a 24 in barrel (TM 43-0001-27 as quoted by M1 Garand references, not re-fetched); Winchester M1 Garand .30-06 150 gr FMJ ("loaded to M2 ball specification"): 2740 fps, G1 BC 0.420 (winchester.com, fetched; the 1906 spitzer had 0.405). Powder: Hodgdon M1 Garand data, H4895 46.0 gr behind a 150 gr bullet = 2,806 fps; Hornady 43.2 to 46.4 gr (search snippets), 45.0 gr used',
    bcBasis: 'published (Winchester)', powderBasis: 'Hodgdon M1 data 46.0 gr / Hornady 43.2-46.4 gr via search snippets, not re-fetched', verified: 'web' }),
  L('3006', 'ap', { name: '165.7 gr M2 AP', bulletGr: 165.7, bc: 0.400, drag: 'G1', v: fps(2715), construction: 'ap', pen: 1.9, comp: [16, 50, 100],
    powder: 47.0, powderName: 'factory ball powder',
    source: 'M2 armour-piercing (black tip), hardened steel core: 165.7 gr (10.74 g), 54,000 psi, 2,715 fps (828 m/s) from the 24 in barrel (reference table via search snippet, inetres.com .30-06 ammunition page; other sources say 163 to 168 gr); 0.42 in (11 mm) of armour plate at 100 ft (1939 US Army specification, collector references). No BC is published: 0.40 G1 is an estimate (ball 0.42, blunter AP core). Factory-only load, no handloading data. Component weights are class estimates',
    bcBasis: 'estimate (no published BC)', powderBasis: 'none (factory-only load)', verified: 'est' }),
  L('3006', 'hp', { name: '180 gr Power-Shok soft point', bulletGr: 180, bc: 0.385, drag: 'G1', v: fps(2700), construction: 'sp', pen: 0.8, comp: [150, 30, 0],
    powder: 55.0, powderName: 'IMR / Hodgdon 4350',
    source: 'Federal Power-Shok .30-06 Springfield 180 gr jacketed soft point (3006B): 2700 fps, G1 BC 0.385, 2470 / 2252 / 2045 / 1848 / 1667 fps at 100 to 500 yd (federalpremium.com/rifle/power-shok/11-3006B.html, fetched; test barrel not listed, 24 in assumed). Powder: Sierra .30-06 manual lists a 175 gr bullet with IMR 4350 55.5 gr = 2,430 fps (search snippet); no 180 gr sheet was readable, 55.0 gr is an estimate',
    bcBasis: 'published (Federal)', powderBasis: 'estimate (Sierra 175 gr IMR 4350 55.5 gr via search snippet)', verified: 'web' }),

  // ================================================================ .357 Magnum (4 in vented / 102 mm Federal test barrel)
  L('357', 'fmj', { name: '158 gr JSP', bulletGr: 158, bc: 0.200, drag: 'G1', v: fps(1240), construction: 'fmj', pen: 0.8, comp: [130, 28, 0],
    powder: 15.8, powderName: 'Hodgdon H110 / Winchester 296',
    source: 'Federal American Eagle .357 Magnum 158 gr JSP (AE357A): 1240 fps, G1 BC 0.2, 1187 / 1139 / 1098 / 1063 fps at 25 / 50 / 75 / 100 yd, barrel "4-V" = 4 in vented (Federal LE page le.vistaoutdoor.com/ammunition/federal/handgun/details.aspx?id=77, fetched). Powder: Hodgdon data for a 158 gr jacketed bullet, H110 15.0 to 16.7 gr (as quoted on a handloading forum; Sierra lists 14.0 gr = 1,160 fps), 15.8 gr mid',
    bcBasis: 'published (Federal)', powderBasis: 'Hodgdon 15.0-16.7 gr as quoted on a forum, not re-fetched', verified: 'web' }),
  L('357', 'hp', { name: '125 gr JHP', bulletGr: 125, bc: 0.130, drag: 'G1', v: fps(1440), construction: 'hp', pen: 0.6, comp: [100, 25, 0],
    powder: 20.5, powderName: 'Hodgdon H110 / Winchester 296',
    source: 'Federal .357 Magnum 125 gr JHP: 1440 fps from a 4 in vented barrel, 575 ft-lbf (Federal ballistics table via search snippet; retailers list 1450 fps / 584 ft-lbf), G1 BC 0.13 (retailer listing of the C357B; Speer 125 gr JHP bullet 0.129). Not fetched from a Federal page: flagged est. Powder: Hodgdon 125 gr XTP data, H110 21.0 to 22.0 gr "very hot, start 20 gr" (forum quote of Hodgdon), 20.5 gr',
    bcBasis: 'retailer listing of Federal (Speer 0.129)', powderBasis: 'Hodgdon 125 gr data as quoted on a forum, not re-fetched', verified: 'est' }),
  L('357', '38spl', { name: '158 gr LRN .38 Special', bulletGr: 158, bc: 0.196, drag: 'G1', v: fps(770), construction: 'fmj', pen: 0.7, comp: [158, 0, 0],
    powder: 3.8, powderName: 'Alliant Unique', caseKey: '38spl',
    source: 'Federal American Eagle .38 Special 158 gr lead round nose (AE38B): 770 fps, G1 BC 0.2, 758 / 745 / 733 / 722 fps at 25 / 50 / 75 / 100 yd, barrel "4-V" = 4 in vented (Federal LE page le.vistaoutdoor.com/ammunition/federal/handgun/details.aspx?id=80, fetched; G1 0.196 is the fit to the table, the page rounds to 0.2). Fired in the .357 Magnum: the same bullet diameter, the shorter .38 Special case. Powder: a 158 gr LRN needs about 3.5 to 4.5 gr of Unique (a 2002 RamShot guide lists 3.5 gr = 697 fps mild, 4.5 gr = 975 fps in a 7 in revolver, via search snippet), 3.8 gr is an estimate for the 770 fps factory speed',
    bcBasis: 'published (Federal 0.2; fit 0.196)', powderBasis: 'estimate (interpolated from RamShot / Sierra snippets)', verified: 'web' }),

  // ================================================================ 12 gauge #7.5 birdshot: REPRESENTATIVE PELLETS
  // 1 1/8 oz = 492.2 gr of #7.5 shot is about 394 pellets of 2.41 mm (1.25 gr). The flight code simulates `pellets` = 24 representative pellets; each
  // stands for k = realPellets / pellets = 16.4 real ones. A representative pellet weighs k x the real one and has sqrt(k) x its diameter, so the
  // sectional density (hence BC, drag, speed) is the real pellet's and the penetration cost per energy (area ~ k) is the real pellet's too.
  // The data-side `derive` (here, and the patch for ballistics-data.js) makes pelletGr = bulletGr / pellets, pelletDiameterMm = sqrt(k) * real,
  // pelletBc from the REAL pellet, and writes repK / realPellets / realPelletDiameterMm for the C# side (see docs/reports/v06g-loads.md).
  L('12ga', 'bird', { name: '#7.5 birdshot, 1 1/8 oz (394 pellets)', bulletGr: 492.2, bc: 0, drag: 'G1', v: fps(1200), construction: 'buck', pen: 0.5, comp: [492.2, 0, 0],
    pellets: 24, realPellets: 394, pelletDiameterMm: 2.413, powder: 19.0, powderName: 'Alliant Unique', wad: true,
    source: 'Federal Top Gun / High Over All 12 gauge 2 3/4 in, 1 1/8 oz (492 gr) of #7.5 lead shot at 1200 fps (federalpremium.com High Over All table HOA12H 7.5 = 1 1/8 oz 1200 fps, fetched; the 394-pellet count is from retailer listings of the Top Gun, 350 pellets per ounce is the standard figure for #7.5). Pellet: #7.5 = 0.095 in = 2.41 mm, 1.25 gr (a soft-lead sphere of that size weighs 1.29 gr). Test barrel not stated (30 in assumed, as for the other 12 gauge loads). Pellet BC DERIVED from smooth-sphere drag, form factor 1.85 (PELLET_FORM): the solver then gives 606 fps at 45 yd and 0.169 s against the published 614 fps and 0.163 s (a shot-ballistics page for #7.5 at 1200 fps). Powder: Alliant Reloaders Guide, 1 1/8 oz target / field loads at 1200 fps use about 17 to 19 gr of Unique or Red Dot (recalled, not re-fetched); 19.0 gr, the top of that range, is used because the whole-unit rounding of the reload recipes (1 blasting powder = 100 gr) needs at least 18.9 gr to stay within 30 % of the charge at every wear tier',
    bcBasis: 'derived (sphere drag, form factor 1.85), checked against a published 45 yd velocity', powderBasis: 'Alliant Reloaders Guide, recalled typical charge, not re-fetched', verified: 'web' }),
];

// ---------------------------------------------------------------- derived values (the patched `derive` of ballistics-data.js, new loads only)
const kg = (gr) => gr * 0.00006479891;
function derive(l) {
  const o = {
    caliber: l.cal, name: l.name, bulletGr: l.bulletGr, diameterMm: DIAM[l.cal],
    bc: l.bc, dragModel: l.drag, refVelocity: Math.round(l.v * 10) / 10, refBarrelMm: REF_BARREL[l.cal],
    velPerMm: VEL_PER_MM[l.cal], construction: l.construction, penetration: l.pen,
    pellets: l.pellets || 1, pelletGr: 0, pelletDiameterMm: 0, pelletBc: 0, pelletDragModel: 'G1',
    tracer: !!l.tracer, tracerColor: l.tracer || '', powderGr: l.powder, source: l.source,
  };
  if (l.pellets > 1) {
    const k = l.realPellets ? l.realPellets / l.pellets : 1;            // real pellets per simulated one (1 for buckshot)
    const realGr = l.bulletGr / (l.realPellets || l.pellets), d = l.pelletDiameterMm;   // the REAL pellet
    o.pelletDiameterMm = Math.round(d * Math.sqrt(k) * 100) / 100;
    o.pelletGr = Math.round(l.bulletGr / l.pellets * 10) / 10;
    const sd = ((o.pelletGr / k) / 7000) / Math.pow(d / 25.4, 2);          // sectional density, lb/in^2: a representative pellet keeps the real one's; k = 1 for buckshot, as in ballistics-data.js
    o.pelletBc = Math.round(sd / PELLET_FORM * 1000) / 1000;
    o.bc = o.pelletBc;
    o.pelletCheckGr = Math.round((4 / 3) * Math.PI * Math.pow(d / 20, 3) * LEAD_DENSITY / 0.06479891 * 10) / 10;   // soft-lead sphere of the REAL pellet
    o.realPelletGr = Math.round(realGr * 100) / 100;
    if (l.realPellets) { o.repK = Math.round(k * 1000) / 1000; o.realPellets = l.realPellets; o.realPelletDiameterMm = d; }
  }
  if (l.rimfire) o.rimfire = true;
  if (l.caseKey) o.caseKey = l.caseKey;
  return o;
}
const energyJ = (l) => 0.5 * kg(l.bulletGr) * l.v * l.v;
LOADS.forEach((l) => { l.code = l.type === 'fmj' ? `ammo-${l.cal}` : `ammo-${l.cal}-${l.type}`; });

module.exports = { CALIBERS, CASES, BATCH, CASING, VEL_PER_MM, REF_BARREL, DIAM, PELLET_FORM, LOADS, derive, energyJ, kg, fps };
if (require.main === module) {
  for (const l of LOADS) { const d = derive(l); console.log(l.code.padEnd(16), String(d.bulletGr).padStart(6), 'gr', String(d.refVelocity).padStart(6), 'm/s', `${Math.round(energyJ(l))} J`.padStart(7), 'bc', d.bc, d.dragModel, l.verified); }
}
