// Single source of truth for the real-world ammunition data of Modern Arsenal 0.5.
//   node tools/datagen/ballistics-data.js   ->  ModernArsenal/assets/modernarsenal/config/ballistics/loads.json
// Read (require) by gen.js (ammo items, fresh recipes, tooltips), ammo-types.js (item list), gen-handloading.js (reload recipes),
// gen-guide.js (handbook tables) and the unit tests (via the generated JSON).
//
// DATA PROVENANCE. Every load carries `source` and `verified`:
//   verified: 'web'    = the headline numbers (weight / velocity / BC) were read from a manufacturer / reference page during 0.5 work;
//   verified: 'memory' = standard published figures recalled from the cited source (manufacturer catalogue, SAAMI, TM 43-0001-27,
//                        Hodgdon / Hornady / Sierra manuals) but not re-fetched; check before quoting them;
//   verified: 'est'    = estimate / stand-in where no real load exists (documented in `note` / `source`).
// Powder charges are "typical mid-range" values from published manuals for the named powder; they are NOT load recommendations.
//
// POWDER CONVERSION (ONE rule, used by every recipe and shown in the handbook): 1 blasting powder = GR_PER_POWDER = 100 grains (6.48 g).
// Metal (lead, jacket, core): 1 metal bit = BIT_GR = 150 grains (9.7 g), because a chisel splits an ingot into 20 bits and an ingot
// stands for INGOT_GR = 3000 grains (194 g) of metal.
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const OUT = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'config', 'ballistics', 'loads.json');

const GR_PER_POWDER = 100;
const INGOT_GR = 3000, BIT_GR = INGOT_GR / 20;
const LEAD_DENSITY = 11.34;   // g/cm3 soft lead
const PELLET_FORM = 1.25;     // G1 form factor of a sphere (BC = sectional density / 1.25), derived estimate

// per-caliber case data. maxReloads: expected number of reloads before a case is scrap (pistol brass 8-10, rifle 4-6, .50 BMG hardy,
// shotshell hulls fewer). primer: handloading primer item. split[tier-1]: share of cases that split at reload per wear tier
// (tiers: 1 once-fired, 2 worn, 3 tired). The tier lengths follow from maxReloads (CaseWear.TierLengths in Handloading.cs, same formula).
const CALIBERS = {
  '9mm':    { name: '9mm', maxReloads: 10, caseMaterial: 'brass', primer: 'primer', split: [0.03, 0.08, 0.20] },
  '45acp':  { name: '.45 ACP', maxReloads: 10, caseMaterial: 'brass', primer: 'primer-largepistol', split: [0.03, 0.08, 0.20] },
  '50ae':   { name: '.50 AE', maxReloads: 8, caseMaterial: 'brass', primer: 'primer-largepistol', split: [0.04, 0.10, 0.22] },
  '556':    { name: '5.56x45mm', maxReloads: 5, caseMaterial: 'brass', primer: 'primer-smallrifle', split: [0.05, 0.12, 0.28] },
  '762x39': { name: '7.62x39mm', maxReloads: 5, caseMaterial: 'brass', primer: 'primer-largerifle', split: [0.05, 0.12, 0.28] },
  '762x51': { name: '7.62x51mm', maxReloads: 6, caseMaterial: 'brass', primer: 'primer-largerifle', split: [0.04, 0.10, 0.25] },
  '12ga':   { name: '12 gauge', maxReloads: 4, caseMaterial: 'plastic-hull', primer: 'primer-shotshell', split: [0.06, 0.15, 0.35] },
  '50bmg':  { name: '.50 BMG', maxReloads: 10, caseMaterial: 'brass', primer: 'primer-50bmg', split: [0.03, 0.08, 0.18] },
};
const VEL_PER_MM = { '9mm': 0.14, '45acp': 0.10, '50ae': 0.12, '556': 0.30, '762x39': 0.26, '762x51': 0.28, '12ga': 0.04, '50bmg': 0.12 };
const REF_BARREL = { '9mm': 102, '45acp': 127, '50ae': 152, '556': 508, '762x39': 415, '762x51': 610, '12ga': 762, '50bmg': 1143 };
const DIAM = { '9mm': 9.02, '45acp': 11.5, '50ae': 12.7, '556': 5.69, '762x39': 7.92, '762x51': 7.82, '12ga': 18.4, '50bmg': 12.98 };
const fps = (f) => Math.round(f * 0.3048 * 10) / 10;

// type: ammo-types.js type key. comp = [lead, jacket, core] grains (estimated bullet composition, used for the reload recipe bits).
// For shotshells comp = [shot lead, 0, 0] (the hull and wad are separate).
const L = (cal, type, o) => Object.assign({ cal, type }, o);
const LOADS = [
  // ---------------------------------------------------------------- 9x19mm Parabellum (reference: 4 in / 102 mm test barrel)
  L('9mm', 'fmj', { name: '124 gr FMJ', bulletGr: 124, bc: 0.150, drag: 'G1', v: fps(1150), construction: 'fmj', pen: 1.0, comp: [104, 20, 0],
    powder: 4.2, powderName: 'Hodgdon Titegroup', source: 'Federal American Eagle AE9AP 124 gr FMJ, 1150 fps (4 in test barrel); G1 typical for a 124 gr round nose (Sierra / Hornady); NATO M882 is the same 124 gr class', verified: 'memory' }),
  L('9mm', 'hp', { name: '124 gr JHP', bulletGr: 124, bc: 0.130, drag: 'G1', v: fps(1150), construction: 'hp', pen: 0.6, comp: [104, 20, 0],
    powder: 4.4, powderName: 'Hodgdon Titegroup', source: 'Speer Gold Dot 124 gr JHP class (about 1150 fps from 4 in); BC estimated', verified: 'est' }),
  L('9mm', 'ap', { name: '5.3 g steel-core AP (7N21 class)', bulletGr: 82, bc: 0.140, drag: 'G1', v: 410, construction: 'ap', pen: 2.0, comp: [17, 25, 40],
    powder: 4.0, powderName: 'factory ball powder', source: 'Russian 7N21 9x19mm AP, 5.3 g steel core, about 410 m/s (public reference data); BC estimated. Factory-only load, no handloading data', verified: 'memory' }),
  L('9mm', 'sub', { name: '147 gr FMJ subsonic', bulletGr: 147, bc: 0.157, drag: 'G1', v: 305, construction: 'fmj', pen: 0.95, comp: [125, 22, 0],
    powder: 3.6, powderName: 'Hodgdon Titegroup', source: 'Federal American Eagle 9mm 147 gr FMJ subsonic, 1000 fps from a 4 in barrel (retail listings of the Federal spec); G1 0.157 for a 147 gr FMJ (retail listing)', verified: 'web' }),
  // ---------------------------------------------------------------- .45 ACP (5 in / 127 mm)
  L('45acp', 'fmj', { name: '230 gr FMJ', bulletGr: 230, bc: 0.195, drag: 'G1', v: fps(830), construction: 'fmj', pen: 1.0, comp: [195, 35, 0],
    powder: 5.0, powderName: 'Hodgdon Titegroup', source: 'US M1911 ball / SAAMI .45 ACP 230 gr, about 830 fps from a 5 in barrel; BC typical for a 230 gr round nose', verified: 'memory' }),
  L('45acp', 'hp', { name: '230 gr JHP', bulletGr: 230, bc: 0.150, drag: 'G1', v: fps(880), construction: 'hp', pen: 0.6, comp: [195, 35, 0],
    powder: 5.2, powderName: 'Hodgdon Titegroup', source: 'Federal HST 230 gr JHP, 880 fps (5 in); BC estimated', verified: 'memory' }),
  L('45acp', 'plusp', { name: '230 gr FMJ +P', bulletGr: 230, bc: 0.195, drag: 'G1', v: fps(950), construction: 'fmj', pen: 1.05, comp: [195, 35, 0],
    powder: 6.8, powderName: 'Alliant Unique', source: 'Buffalo Bore .45 ACP +P 230 gr FMJ-FN class, about 950 fps (5 in); SAAMI +P maximum pressure 23,000 psi vs 21,000 psi standard', verified: 'memory' }),
  // ---------------------------------------------------------------- .50 Action Express (6 in / 152 mm Desert Eagle)
  L('50ae', 'fmj', { name: '300 gr FMJ', bulletGr: 300, bc: 0.200, drag: 'G1', v: fps(1400), construction: 'fmj', pen: 1.0, comp: [255, 45, 0],
    powder: 20.0, powderName: 'Hodgdon H110 / Winchester 296', source: 'Magnum Research .50 AE factory ratings (300 gr class, about 1400 fps from 6 in); BC estimated', verified: 'est' }),
  L('50ae', 'hp', { name: '300 gr JHP', bulletGr: 300, bc: 0.180, drag: 'G1', v: fps(1475), construction: 'hp', pen: 0.6, comp: [255, 45, 0],
    powder: 20.5, powderName: 'Hodgdon H110 / Winchester 296', source: 'Hornady .50 AE 300 gr XTP, about 1475 fps (6 in); BC estimated', verified: 'memory' }),
  L('50ae', 'ap', { name: '300 gr steel-core AP (stand-in)', bulletGr: 300, bc: 0.200, drag: 'G1', v: fps(1350), construction: 'ap', pen: 1.8, comp: [100, 50, 150],
    powder: 19.5, powderName: 'Hodgdon H110 / Winchester 296', source: 'No real .50 AE armour-piercing load is sold; stand-in modelled as the 300 gr FMJ with a hardened steel core', verified: 'est', note: 'stand-in' }),
  // ---------------------------------------------------------------- 5.56x45mm NATO (20 in / 508 mm test barrel; NATO velocities are taken 78 ft from the muzzle)
  L('556', 'fmj', { name: '62 gr M855 FMJ-SS', bulletGr: 62, bc: 0.344, drag: 'G1', v: fps(3020), construction: 'fmj', pen: 1.3, comp: [25, 22, 15],
    powder: 25.0, powderName: 'Hodgdon H335', source: 'M855 / SS109: 62 gr, 3,020 fps at 78 ft from a 20 in barrel (public reference data; TM 43-0001-27 lists M855 ball). G1 0.344 reproduces the published Winchester M855 velocities (2,529 fps at 200 yd, 2,285 at 300 yd) within 1 %; the G7 0.151 quoted elsewhere under-predicts retention with the G7 table', verified: 'web' }),
  L('556', 'm193', { name: '55 gr M193 FMJ', bulletGr: 55, bc: 0.243, drag: 'G1', v: fps(3165), construction: 'fmj', pen: 1.0, comp: [43, 12, 0],
    powder: 26.0, powderName: 'Hodgdon H335', source: 'M193: 55 gr, about 3,165 fps at 78 ft from a 20 in barrel, G1 0.243 (AR15.com ammo oracle / military spec; TM 43-0001-27)', verified: 'web' }),
  L('556', 'match', { name: '77 gr OTM (Mk 262)', bulletGr: 77, bc: 0.190, drag: 'G7', v: fps(2750), construction: 'match', pen: 1.0, comp: [64, 13, 0],
    powder: 23.5, powderName: 'Hodgdon Varget', source: 'Mk 262 Mod 1 / Sierra 77 gr MatchKing OTM, 2,750 fps (Black Hills spec), G7 about 0.19 (G1 0.372)', verified: 'memory' }),
  L('556', 'hp', { name: '55 gr BTHP', bulletGr: 55, bc: 0.250, drag: 'G1', v: fps(3240), construction: 'hp', pen: 0.6, comp: [43, 12, 0],
    powder: 26.0, powderName: 'Hodgdon H335', source: 'Federal Premium .223 Rem 55 gr Sierra GameKing BTHP, 3,240 fps; BC estimated', verified: 'memory' }),
  L('556', 'ap', { name: '52 gr M995 AP', bulletGr: 52, bc: 0.200, drag: 'G1', v: fps(3250), construction: 'ap', pen: 2.0, comp: [0, 14, 38],
    powder: 26.0, powderName: 'factory ball powder', source: 'M995 5.56 mm AP, tungsten-carbide core, black tip (Nammo: 12 mm RHA at 100 m); weight and velocity from public reference data, BC estimated. Factory-only load', verified: 'est' }),
  L('556', 'inc', { name: '55 gr incendiary (stand-in)', bulletGr: 55, bc: 0.243, drag: 'G1', v: fps(3165), construction: 'inc', pen: 0.9, comp: [30, 12, 13],
    powder: 26.0, powderName: 'Hodgdon H335', source: 'No standard-issue 5.56 NATO incendiary exists; stand-in with M193 ballistics and a red-tip incendiary core', verified: 'est', note: 'stand-in' }),
  // ---------------------------------------------------------------- 7.62x39mm (415 mm AK barrel)
  L('762x39', 'fmj', { name: '123 gr FMJ steel-cased (M43)', bulletGr: 123, bc: 0.280, drag: 'G1', v: 710, construction: 'fmj', pen: 1.1, comp: [30, 23, 70],
    powder: 26.0, powderName: 'factory (Berdan primed)', source: 'Soviet M43 57-N-231 ball: 7.9 g steel-core bimetal bullet, about 710 m/s from the 415 mm AK barrel; steel case, Berdan primer', verified: 'memory', steelCase: true }),
  L('762x39', 'brass', { name: '124 gr FMJ brass-cased', bulletGr: 124, bc: 0.280, drag: 'G1', v: fps(2350), construction: 'fmj', pen: 1.0, comp: [100, 24, 0],
    powder: 26.0, powderName: 'Hodgdon H335', source: 'Sellier & Bellot 7.62x39 124 gr FMJ, brass case, Boxer primer, about 2,350 fps', verified: 'memory' }),
  L('762x39', 'hp', { name: '123 gr JHP/SP brass-cased', bulletGr: 123, bc: 0.270, drag: 'G1', v: fps(2350), construction: 'hp', pen: 0.6, comp: [100, 23, 0],
    powder: 26.0, powderName: 'Hodgdon H335', source: 'Brass-cased 7.62x39 soft / hollow point loads (Prvi Partizan, S&B, Hornady 123 gr class), about 2,350 fps; BC estimated', verified: 'est' }),
  L('762x39', 'ap', { name: '123 gr steel-core AP (BP)', bulletGr: 123, bc: 0.280, drag: 'G1', v: 710, construction: 'ap', pen: 1.8, comp: [10, 23, 90],
    powder: 26.0, powderName: 'factory (Berdan primed)', source: '7.62x39 BP armour-piercing (hardened steel core) class, about 710 m/s; steel case. Component weights are class estimates', verified: 'est', steelCase: true }),
  L('762x39', 'inc', { name: '123 gr API (BZ)', bulletGr: 123, bc: 0.270, drag: 'G1', v: 710, construction: 'apinc', pen: 1.3, comp: [20, 23, 80],
    powder: 26.0, powderName: 'factory (Berdan primed)', source: '7.62x39 BZ armour-piercing incendiary class; steel case. Component weights are class estimates', verified: 'est', steelCase: true }),
  // ---------------------------------------------------------------- 7.62x51mm NATO (24 in / 610 mm test barrel, 78 ft)
  L('762x51', 'fmj', { name: '147 gr M80 FMJ', bulletGr: 147, bc: 0.393, drag: 'G1', v: fps(2750), construction: 'fmj', pen: 1.2, comp: [105, 42, 0],
    powder: 44.0, powderName: 'Hodgdon H4895', source: 'M80 ball: 147 gr, 2,750 fps from a 24 in barrel at 78 ft (TM 43-0001-27); G1 about 0.39', verified: 'memory' }),
  L('762x51', 'match', { name: '175 gr M118LR OTM', bulletGr: 175, bc: 0.250, drag: 'G7', v: fps(2600), construction: 'match', pen: 1.1, comp: [140, 35, 0],
    powder: 42.5, powderName: 'Hodgdon Varget', source: 'M118LR = Sierra 175 gr MatchKing HPBT; Sierra trajectory chart at 2600 fps lists G1 0.485-0.505, G7 0.250 (retail listing)', verified: 'web' }),
  L('762x51', 'hp', { name: '168 gr BTHP', bulletGr: 168, bc: 0.218, drag: 'G7', v: fps(2650), construction: 'hp', pen: 0.7, comp: [135, 33, 0],
    powder: 43.0, powderName: 'Hodgdon Varget', source: 'Federal Gold Medal Match 168 gr Sierra MatchKing BTHP, 2,650 fps (24 in); G7 about 0.218 (G1 0.462)', verified: 'memory' }),
  L('762x51', 'ap', { name: '130 gr M993 AP', bulletGr: 130, bc: 0.200, drag: 'G1', v: fps(3000), construction: 'ap', pen: 2.2, comp: [0, 32, 98],
    powder: 45.0, powderName: 'factory ball powder', source: 'M993 7.62 mm AP, tungsten-carbide core, about 130 gr at about 3,000 fps (public reference data); BC estimated. Factory-only load', verified: 'est' }),
  L('762x51', 'inc', { name: '147 gr incendiary (stand-in)', bulletGr: 147, bc: 0.380, drag: 'G1', v: fps(2750), construction: 'inc', pen: 1.0, comp: [85, 42, 20],
    powder: 44.0, powderName: 'Hodgdon H4895', source: 'No current NATO 7.62x51 incendiary is standard issue; stand-in with M80 ballistics and an incendiary core', verified: 'est', note: 'stand-in' }),
  // ---------------------------------------------------------------- 12 gauge 2 3/4 in (30 in / 762 mm test barrel)
  L('12ga', 'fmj', { name: '00 buckshot, 9 x .33 in', bulletGr: 486, bc: 0, drag: 'G1', v: fps(1325), construction: 'buck', pen: 0.6, comp: [486, 0, 0],
    pellets: 9, pelletDiameterMm: 8.38, powder: 21.0, powderName: 'Hodgdon Longshot / Universal', wad: true,
    source: 'Federal Power-Shok 2 3/4 in 00 Buck, 9 pellets of .33 in, 1325 fps; pellet BC derived (sphere, G1 form factor 1.25)', verified: 'memory' }),
  L('12ga', 'buck4', { name: '#4 buckshot, 27 x .24 in', bulletGr: 562, bc: 0, drag: 'G1', v: fps(1325), construction: 'buck', pen: 0.5, comp: [562, 0, 0],
    pellets: 27, pelletDiameterMm: 6.1, powder: 21.0, powderName: 'Hodgdon Longshot / Universal', wad: true,
    source: 'Federal Power-Shok 2 3/4 in #4 Buck, 27 pellets of .24 in, 1325 fps; pellet BC derived', verified: 'memory' }),
  L('12ga', 'slug', { name: '1 oz Foster slug', bulletGr: 437.5, bc: 0.060, drag: 'G1', v: fps(1600), construction: 'slug', pen: 1.2, comp: [437.5, 0, 0],
    pellets: 1, powder: 22.0, powderName: 'Hodgdon Universal', wad: true,
    source: 'Federal Power-Shok rifled slug, 2 3/4 in, 1 oz (437.5 gr), about 1600 fps; Foster slug BC estimated', verified: 'memory' }),
  L('12ga', 'inc', { name: "Dragon's breath (stand-in)", bulletGr: 250, bc: 0, drag: 'G1', v: fps(1250), construction: 'inc', pen: 0.4, comp: [250, 0, 0],
    pellets: 12, pelletDiameterMm: 6.1, powder: 20.0, powderName: 'Hodgdon Universal', wad: true,
    source: "Dragon's breath is zirconium-magnesium shot in a 12 gauge shell (novelty / test round); modelled as 12 light #4-size pellets at about 1250 fps", verified: 'est', note: 'stand-in' }),
  // ---------------------------------------------------------------- .50 BMG (45 in / 1143 mm M2HB barrel)
  L('50bmg', 'fmj', { name: '661 gr M33 ball', bulletGr: 661, bc: 0.620, drag: 'G1', v: fps(2910), construction: 'fmj', pen: 1.5, comp: [100, 220, 341],
    powder: 225.0, powderName: 'Hodgdon H50BMG', source: 'Lake City M33 ball, 660-661 gr, 2,910 fps nominal from the 45 in M2HB barrel; Barrett lists 661 gr at 2,750 fps from 29 in (consistent with 0.12 m/s per mm); G1 about 0.62', verified: 'web' }),
  L('50bmg', 'ap', { name: '707 gr M2 AP', bulletGr: 707, bc: 0.660, drag: 'G1', v: fps(2810), construction: 'ap', pen: 2.2, comp: [20, 190, 497],
    powder: 230.0, powderName: 'Hodgdon H50BMG', source: 'M2 AP: 706.7 gr (45.8 g), 2,810 fps (856 m/s) from a 45 in barrel (US military reference data); BC estimated', verified: 'web' }),
  L('50bmg', 'inc', { name: '625 gr M8 API (approx.)', bulletGr: 625, bc: 0.600, drag: 'G1', v: fps(2950), construction: 'apinc', pen: 1.8, comp: [60, 190, 375],
    powder: 225.0, powderName: 'Hodgdon H50BMG', source: 'M8 armour-piercing incendiary (M2 AP plus incendiary tip), roughly 600-630 gr at about 2,900-3,000 fps; exact figures not verified', verified: 'est' }),
];

// ---------------------------------------------------------------- derived values
const kg = (gr) => gr * 0.00006479891;
function derive(l) {
  const o = {
    caliber: l.cal, name: l.name, bulletGr: l.bulletGr, diameterMm: DIAM[l.cal],
    bc: l.bc, dragModel: l.drag, refVelocity: Math.round(l.v * 10) / 10, refBarrelMm: REF_BARREL[l.cal],
    velPerMm: VEL_PER_MM[l.cal], construction: l.construction, penetration: l.pen,
    pellets: l.pellets || 1, pelletGr: 0, pelletDiameterMm: 0, pelletBc: 0, pelletDragModel: 'G1',
    tracer: false, powderGr: l.powder, source: l.source,
  };
  if (l.pellets > 1) {
    const d = l.pelletDiameterMm, volCm3 = (4 / 3) * Math.PI * Math.pow(d / 20, 3);
    o.pelletDiameterMm = d;
    o.pelletGr = Math.round(l.bulletGr / l.pellets * 10) / 10;
    const sd = (o.pelletGr / 7000) / Math.pow(d / 25.4, 2);   // sectional density, lb/in^2; BC = SD / form factor
    o.pelletBc = Math.round(sd / PELLET_FORM * 1000) / 1000;
    o.bc = o.pelletBc;
    o.pelletCheckGr = Math.round(volCm3 * LEAD_DENSITY / 0.06479891 * 10) / 10;   // soft-lead sphere of that diameter (sanity check of pelletGr)
  }
  return o;
}
const energyJ = (l) => 0.5 * kg(l.bulletGr) * l.v * l.v;   // all pellets together for shot

LOADS.forEach((l) => { l.code = l.type === 'fmj' ? `ammo-${l.cal}` : `ammo-${l.cal}-${l.type}`; });
const byCode = Object.fromEntries(LOADS.map((l) => [l.code, l]));
const loadOf = (c) => byCode[c];
const VERIFY_TEXT = { web: 'verified online', memory: 'published figure, not re-fetched', est: 'estimate / stand-in' };

function build() {
  const loads = {};
  for (const l of LOADS) {
    const d = derive(l);
    delete d.pelletCheckGr;
    d.source = `${l.source} [${VERIFY_TEXT[l.verified]}]`;
    loads[l.code] = d;
  }
  const calibers = {};
  for (const [c, v] of Object.entries(CALIBERS)) {
    const std = LOADS.find((l) => l.cal === c && l.type === 'fmj');
    calibers[c] = {
      caseReloadable: true, maxReloads: v.maxReloads, caseMaterial: v.caseMaterial, standardLoad: std.code, primer: v.primer, splitByTier: v.split,
      reloadableLoads: LOADS.filter((l) => l.cal === c && !l.steelCase).map((l) => l.code),
    };
    if (std.steelCase) calibers[c].caseReloadable = true;   // the caliber is reloadable (brass loads exist); the steel-cased loads are listed out of reloadableLoads
  }
  return { version: 1, atmosphere: { airDensity: 1.225, speedOfSound: 343 }, powderUnitGr: GR_PER_POWDER, metalBitGr: BIT_GR, loads, calibers };
}

function write() {
  fs.mkdirSync(path.dirname(OUT), { recursive: true });
  fs.writeFileSync(OUT, JSON.stringify(build(), null, '\t') + '\n');
}

module.exports = { LOADS, CALIBERS, GR_PER_POWDER, BIT_GR, INGOT_GR, VERIFY_TEXT, loadOf, energyJ, derive, build, write, kg, OUT };
if (require.main === module) { write(); console.log(`ballistics-data: ${LOADS.length} loads -> ${path.relative(ROOT, OUT)}`); }
