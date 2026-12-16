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
const PELLET_FORM = 1.85;     // G1 form factor of a lead sphere at buckshot speeds (BC = sectional density / 1.85). DERIVED: smooth-sphere drag
                              // (Hoerner 1965 / Bailey and Hiatt 1972: Cd .47 subsonic, rising to ~1.0 at Mach 1.2) integrated from 1325 fps and fitted
                              // to a G1 BC over 0-45 m: 00 buck 1.83, #4 buck 1.88. (The old 1.25 under-predicted drag by about 1.5x.)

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
// v0.6 gun pack (22lr, 3030, 3006, 357, 12ga bird): calibers, case families, barrel data and loads live in ballistics-data-v06g.js
const V06G = require('./ballistics-data-v06g.js');
Object.assign(CALIBERS, V06G.CALIBERS); Object.assign(VEL_PER_MM, V06G.VEL_PER_MM); Object.assign(REF_BARREL, V06G.REF_BARREL); Object.assign(DIAM, V06G.DIAM);
// 0.520 (v052-303): the .303 British (SMLE, Lewis gun) lives in ballistics-data-v052.js
const V052 = require('./ballistics-data-v052.js');
Object.assign(CALIBERS, V052.CALIBERS); Object.assign(VEL_PER_MM, V052.VEL_PER_MM); Object.assign(REF_BARREL, V052.REF_BARREL); Object.assign(DIAM, V052.DIAM);
// 0.520 pre.4 (v053-ppsh): the 7.62x25mm Tokarev (PPSh-41) lives in ballistics-data-v053-762x25.js
const V053_TOK = require('./ballistics-data-v053-762x25.js');
Object.assign(CALIBERS, V053_TOK.CALIBERS); Object.assign(VEL_PER_MM, V053_TOK.VEL_PER_MM); Object.assign(REF_BARREL, V053_TOK.REF_BARREL); Object.assign(DIAM, V053_TOK.DIAM);
// 0.520 pre.4 (v053-54r): the 7.62x54mmR (Mosin-Nagant M91/30, SVD) lives in ballistics-data-v053-54r.js
const V053R = require('./ballistics-data-v053-54r.js');
Object.assign(CALIBERS, V053R.CALIBERS); Object.assign(VEL_PER_MM, V053R.VEL_PER_MM); Object.assign(REF_BARREL, V053R.REF_BARREL); Object.assign(DIAM, V053R.DIAM);
// 0.520 pre.4 (v053-mauser): the 7.92x57mm Mauser (Kar98k) lives in ballistics-data-v053-mauser.js
const V053M = require('./ballistics-data-v053-mauser.js');
Object.assign(CALIBERS, V053M.CALIBERS); Object.assign(VEL_PER_MM, V053M.VEL_PER_MM); Object.assign(REF_BARREL, V053M.REF_BARREL); Object.assign(DIAM, V053M.DIAM);
const CASES = V06G.CASES;   // case families of a load (caseKey), e.g. '38spl'

// type: ammo-types.js type key. comp = [lead, jacket, core] grains (estimated bullet composition, used for the reload recipe bits).
// For shotshells comp = [shot lead, 0, 0] (the hull and wad are separate).
const L = (cal, type, o) => Object.assign({ cal, type }, o);
const LOADS = [
  // ---------------------------------------------------------------- 9x19mm Parabellum (reference: 4 in / 102 mm test barrel)
  L('9mm', 'fmj', { name: '124 gr FMJ', bulletGr: 124, bc: 0.150, drag: 'G1', v: fps(1150), construction: 'fmj', pen: 1.0, comp: [104, 20, 0],
    powder: 3.7, powderName: 'Hodgdon Titegroup',
    source: 'Federal American Eagle AE9AP 124 gr FMJ: 1150 fps from a 4 in test barrel, BC 0.15 G1, 977 fps at 100 yd (Federal LE product page, le.vistaoutdoor.com/ammunition/federal/handgun/details.aspx?id=93). Powder: Nosler Reloading Guide 9mm Luger 124 gr, Titegroup 3.2-4.2 gr (3.7 gr = mid, 980 fps from a 4 in barrel)',
    bcBasis: 'published (Federal)', powderBasis: 'Nosler Version 9.0 9mm 124 gr JHP sheet (4 in Douglas)', verified: 'web' }),
  L('9mm', 'hp', { name: '124 gr JHP', bulletGr: 124, bc: 0.134, drag: 'G1', v: fps(1150), construction: 'hp', pen: 0.6, comp: [104, 20, 0],
    powder: 3.7, powderName: 'Hodgdon Titegroup',
    source: 'Speer LE Gold Dot 9mm Luger 124 gr GDHP (53618): 1150 fps from a 4 in test barrel, BC 0.134 G1, 963 fps at 100 yd (Speer LE product page, le.vistaoutdoor.com/ammunition/speer/handgun/details.aspx?id=53618). Powder: Nosler Reloading Guide 9mm 124 gr JHP, Titegroup 3.7 gr mid-range',
    bcBasis: 'published (Speer)', powderBasis: 'Nosler Version 9.0 9mm 124 gr JHP sheet', verified: 'web' }),
  L('9mm', 'ap', { name: '5.2 g steel-core AP (7N21)', bulletGr: 80.2, bc: 0.140, drag: 'G1', v: 460, construction: 'ap', pen: 2.0, comp: [16, 24, 40],
    powder: 4.0, powderName: 'factory ball powder',
    source: 'Russian 7N21 9x19mm armour-piercing: bullet 5.2 g (80.2 gr), 460 m/s, 561 J (Wikipedia 9x19mm Parabellum, specification table; the earlier 410 m/s belonged to the 9x21mm 7N29). Test barrel is not published (4 in reference assumed). No BC is published: 0.14 G1 is an estimate. Factory-only load, no handloading data exists',
    bcBasis: 'estimate (no published BC)', powderBasis: 'none (factory-only load)', verified: 'est' }),
  L('9mm', 'sub', { name: '147 gr FMJ subsonic', bulletGr: 147, bc: 0.157, drag: 'G1', v: 305, construction: 'fmj', pen: 0.95, comp: [125, 22, 0],
    powder: 3.8, powderName: 'Alliant Power Pistol',
    source: 'Federal American Eagle 9mm 147 gr FMJ subsonic: 1000 fps from a 4 in barrel (retail listings of the Federal spec); G1 0.157 for a 147 gr FMJ (retail listing; Nosler lists 0.156 for its 147 gr JHP). Powder: Nosler Reloading Guide 9mm 147 gr, Power Pistol 3.3-4.3 gr (3.8 gr = mid, 856 fps from 4 in; the factory 1000 fps is reached with other powders and bullets)',
    bcBasis: 'published (retail listing of Federal data; Nosler 0.156)', powderBasis: 'Nosler Version 9.0 9mm 147 gr sheet (Titegroup is not tabulated there)', verified: 'web' }),
  // ---------------------------------------------------------------- .45 ACP (5 in / 127 mm)
  L('45acp', 'fmj', { name: '230 gr FMJ', bulletGr: 230, bc: 0.190, drag: 'G1', v: fps(890), construction: 'fmj', pen: 1.0, comp: [195, 35, 0],
    powder: 4.2, powderName: 'Hodgdon Titegroup',
    source: 'Federal American Eagle AE45A 230 gr FMJ: 890 fps from a 5 in test barrel, BC 0.19 G1, 824 fps at 100 yd (Federal LE product page, le.vistaoutdoor.com/ammunition/federal/handgun/details.aspx?id=88). Powder: Nosler Reloading Guide .45 Auto 230 gr FMJ, Titegroup 3.7-4.7 gr (4.2 gr = mid; Nosler lists BC 0.175 for the bullet)',
    bcBasis: 'published (Federal)', powderBasis: 'Nosler Version 9.0 45 Auto 230 gr sheet (5 in Douglas)', verified: 'web' }),
  L('45acp', 'hp', { name: '230 gr JHP', bulletGr: 230, bc: 0.190, drag: 'G1', v: fps(890), construction: 'hp', pen: 0.6, comp: [195, 35, 0],
    powder: 4.2, powderName: 'Hodgdon Titegroup',
    source: 'Federal Tactical HST 230 gr JHP (P45HST2): 890 fps from a 5 in test barrel, BC 0.19 G1, 824 fps at 100 yd (Federal LE product page, le.vistaoutdoor.com/ammunition/federal/handgun/details.aspx?id=574). Powder: Nosler .45 Auto 230 gr, Titegroup 4.2 gr mid-range',
    bcBasis: 'published (Federal)', powderBasis: 'Nosler Version 9.0 45 Auto 230 gr sheet', verified: 'web' }),
  L('45acp', 'plusp', { name: '230 gr FMJ +P', bulletGr: 230, bc: 0.190, drag: 'G1', v: fps(950), construction: 'fmj', pen: 1.05, comp: [195, 35, 0],
    powder: 7.2, powderName: 'Alliant Power Pistol',
    source: 'Buffalo Bore .45 ACP +P 230 gr FMJ-FN: 950 fps nominal from a 5 in barrel (Buffalo Bore chronographs 981 fps from a 5 in Gold Cup); Federal HST +P 230 gr is also 950 fps from 5 in (le.vistaoutdoor.com id=573). BC: Federal 0.19 G1 for the 230 gr ball class (Buffalo Bore publishes none). Powder: Sierra Reloading Manual 6th ed., .45 Auto +P 230 gr, Power Pistol 7.2 gr = 950 fps from 5 in (a +P maximum load). SAAMI +P limit 23,000 psi vs 21,000 psi',
    bcBasis: 'class (Federal 230 gr FMJ 0.19)', powderBasis: 'Sierra 6th ed. .45 Auto +P 230 gr, 5 in', verified: 'web' }),
  // ---------------------------------------------------------------- .50 Action Express (6 in / 152 mm Desert Eagle)
  L('50ae', 'fmj', { name: '300 gr FMJ', bulletGr: 300, bc: 0.157, drag: 'G1', v: fps(1580), construction: 'fmj', pen: 1.0, comp: [255, 45, 0],
    powder: 34.0, powderName: 'Hodgdon H110 / Winchester 296',
    source: 'Underwood .50 AE 300 gr FMJ flat nose: 1580 fps, 1663 ft-lb (maker rating via retailers; barrel not stated, 6 in assumed). BC 0.157 G1: Speer 300 gr TMJ-FN (Speer part 4490, reloadingdata.speer.com). Powder: Speer .50 Action Express data, 300 gr TMJ-FN, H110 / Winchester 296 33.5-34.5 gr (start 1466-1482, max 1482-1566 fps)',
    bcBasis: 'published (Speer TMJ-FN)', powderBasis: 'Speer .50 AE 300 gr data sheet', verified: 'web' }),
  L('50ae', 'hp', { name: '300 gr JHP', bulletGr: 300, bc: 0.120, drag: 'G1', v: fps(1475), construction: 'hp', pen: 0.6, comp: [255, 45, 0],
    powder: 34.0, powderName: 'Hodgdon H110 / Winchester 296',
    source: 'Hornady Custom .50 AE 300 gr XTP: 1475 fps from a 6 in test barrel, 1251 fps at 50 yd, 1092 fps at 100 yd (hornady.com product page); G1 BC 0.120 (Hornady spec as listed by retailers, consistent with the 50 and 100 yd velocities). Powder: Speer .50 AE 300 gr data, H110 / W296 34.0 gr mid-range',
    bcBasis: 'published (Hornady)', powderBasis: 'Speer .50 AE 300 gr data sheet', verified: 'web' }),
  L('50ae', 'ap', { name: '300 gr steel-core AP (stand-in)', bulletGr: 300, bc: 0.157, drag: 'G1', v: fps(1350), construction: 'ap', pen: 1.8, comp: [100, 50, 150],
    powder: 33.0, powderName: 'Hodgdon H110 / Winchester 296',
    source: 'No real .50 AE armour-piercing load exists (nobody sells one). Stand-in: the Underwood / Speer 300 gr FMJ-FN with a hardened steel core, loaded about 230 fps slower for the same pressure; BC from the Speer 300 gr TMJ-FN (0.157), powder from the same Speer data (33.0 gr, near the start charge). Closest real product: Underwood 300 gr FMJ-FN',
    bcBasis: 'class (Speer 300 gr TMJ-FN)', powderBasis: 'Speer .50 AE 300 gr data sheet (start charge)', verified: 'est', note: 'stand-in' }),
  // ---------------------------------------------------------------- 5.56x45mm NATO (20 in / 508 mm test barrel; NATO velocities are taken 78 ft from the muzzle)
  L('556', 'fmj', { name: '62 gr M855 FMJ-SS', bulletGr: 62, bc: 0.344, drag: 'G1', v: fps(3020), construction: 'fmj', pen: 1.3, comp: [25, 22, 15],
    powder: 24.0, powderName: 'Hodgdon H335',
    source: 'M855 / SS109: 62 gr, 3,020 fps at 78 ft from a 20 in barrel (public reference data; TM 43-0001-27 lists M855 ball). G1 0.344 reproduces the published Winchester M855 velocities (2,529 fps at 200 yd, 2,285 at 300 yd) within 1 %; the G7 0.151 quoted elsewhere under-predicts retention with the G7 table. Powder: Nosler Reloading Guide .223 Rem 60 gr, H335 23.0-25.0 gr (24.0 gr mid, 3,008 fps from a 24 in barrel); no 62 gr sheet is published by Nosler',
    bcBasis: 'tuned to published Winchester velocities', powderBasis: 'Nosler Version 9.0 223 Rem 60 gr sheet (24 in Lilja)', verified: 'web' }),
  L('556', 'm193', { name: '55 gr M193 FMJ', bulletGr: 55, bc: 0.243, drag: 'G1', v: fps(3165), construction: 'fmj', pen: 1.0, comp: [43, 12, 0],
    powder: 24.0, powderName: 'Hodgdon H335',
    source: 'M193: 55 gr, about 3,165 fps at 78 ft from a 20 in barrel, G1 0.243 (AR15.com ammo oracle / military spec; TM 43-0001-27). Powder: Nosler Reloading Guide .223 Rem 55 gr, H335 23.0-25.0 gr (24.0 gr mid, 3,030 fps from a 24 in barrel)',
    bcBasis: 'published (military spec)', powderBasis: 'Nosler Version 9.0 223 Rem 55 gr sheet (24 in Lilja)', verified: 'web' }),
  L('556', 'match', { name: '77 gr OTM (Mk 262)', bulletGr: 77, bc: 0.188, drag: 'G7', v: fps(2720) - 0.30 * 102, construction: 'match', pen: 1.0, comp: [64, 13, 0],
    powder: 23.0, powderName: 'Hodgdon Varget',
    source: 'Federal Gold Medal Match GM223M3 (Sierra MatchKing 77 gr BTHP, the Mk 262 bullet): 2,720 fps from a 24 in test barrel, 2,481 fps at 100 yd, G1 0.372, G7 0.188 (Federal LE page le.vistaoutdoor.com id=147; Sierra lists G7 0.182). Velocity is taken to the 20 in reference barrel with 0.30 m/s per mm (798 m/s). Powder: Nosler Reloading Guide .223 Rem 77 gr HPBT, Varget 22.0-24.0 gr (23.0 gr mid, 2,553 fps from a 20 in barrel)',
    bcBasis: 'published (Federal G7; Sierra G7 0.182)', powderBasis: 'Nosler Version 9.0 223 Rem 77/80 gr sheet (20 in Pac-Nor)', verified: 'web' }),
  L('556', 'hp', { name: '55 gr BTHP', bulletGr: 55, bc: 0.250, drag: 'G1', v: fps(3220) - 0.30 * 102, construction: 'hp', pen: 0.6, comp: [43, 12, 0],
    powder: 24.0, powderName: 'Hodgdon H335',
    source: 'Federal Tactical TRU T223E (Sierra GameKing 55 gr BTHP): 3,220 fps from a 24 in test barrel, 2,829 fps at 100 yd, 2,138 at 300 yd, BC 0.25 G1 (Federal LE page le.vistaoutdoor.com id=681). Velocity is taken to the 20 in reference barrel with 0.30 m/s per mm (951 m/s). Powder: Nosler .223 Rem 55 gr, H335 24.0 gr mid-range',
    bcBasis: 'published (Federal)', powderBasis: 'Nosler Version 9.0 223 Rem 55 gr sheet', verified: 'web' }),
  L('556', 'ap', { name: '52 gr M995 AP', bulletGr: 52, bc: 0.260, drag: 'G1', v: 1030, construction: 'ap', pen: 2.0, comp: [4, 14, 34],
    powder: 26.0, powderName: 'factory ball powder',
    source: 'M995 5.56 mm AP: bullet 3.4 g (52 gr), tungsten core, V0 1030 m/s, 12 mm RHA at 100 m (Nammo product page); G1 0.260 and V0m 1030 +/- 12 m/s to MIL-PRF-71208 (Yugoimport datasheet). Test barrel not stated (20 in reference assumed). Factory-only load, no handloading data',
    bcBasis: 'published (Yugoimport datasheet)', powderBasis: 'none (factory-only load)', verified: 'web' }),
  L('556', 'inc', { tracer: 'red', name: '55 gr incendiary (stand-in)', bulletGr: 55, bc: 0.243, drag: 'G1', v: fps(3165), construction: 'inc', pen: 0.9, comp: [30, 12, 13],
    powder: 24.0, powderName: 'Hodgdon H335',
    source: 'No incendiary 5.56x45mm exists in NATO or commercial catalogues (searched Nammo, BAE, Hornady, Arsenal: only tracers and the Mk 255 frangible). Closest real product: the M856 / M856A1 tracer (63.7 gr, about 2,900 fps), whose burning tracer composition ignites tinder as a side effect. Stand-in keeps the M193 ballistics and a red-tip incendiary core. Powder as M193 (Nosler 55 gr, H335 24.0 gr)',
    bcBasis: 'class (M193)', powderBasis: 'Nosler Version 9.0 223 Rem 55 gr sheet', verified: 'est', note: 'stand-in' }),
  // ---------------------------------------------------------------- 7.62x39mm (415 mm AK barrel)
  L('762x39', 'fmj', { name: '123 gr FMJ steel-cased (M43)', bulletGr: 123, bc: 0.286, drag: 'G1', v: 710, construction: 'fmj', pen: 1.1, comp: [30, 23, 70],
    powder: 26.0, powderName: 'factory (Berdan primed)',
    source: 'Soviet M43 57-N-231 ball: 7.97 +/- 0.10 g (123 gr) bullet, 715 +/- 10 m/s at 24 m from a 600 mm proof barrel (Yugoimport M43 datasheet); Russian references list 710 to 725 m/s from the 415 mm AK barrel, 710 m/s used. No BC is published for the M43; 0.286 G1 is the S&B 124 gr FMJ value (Federal AE 124 gr: 0.298). Steel case, Berdan primer',
    bcBasis: 'class (S&B 124 gr FMJ 0.286)', powderBasis: 'none (factory steel-case load)', verified: 'web', steelCase: true }),
  L('762x39', 'brass', { name: '124 gr FMJ brass-cased', bulletGr: 124, bc: 0.286, drag: 'G1', v: fps(2421) - 0.26 * 93, construction: 'fmj', pen: 1.0, comp: [100, 24, 0],
    powder: 24.5, powderName: 'Hodgdon H4198',
    source: 'Sellier & Bellot SB76239A 7.62x39 FMJ 124 gr (labelled; weighed 123 gr): 2,421 fps muzzle, 2,127 at 100 yd, 1,854 at 200 yd from a 20 in test barrel, G1 0.286, G7 0.143 (S&B US product sheet; Federal AE 124 gr is 2,350 fps and 0.298). Velocity is taken to the 415 mm reference barrel with 0.26 m/s per mm (714 m/s). Powder: Nosler Reloading Guide 7.62x39 123 gr, H4198 23.5-25.5 gr (24.5 gr mid, 2,334 fps from a 22 in barrel); H335 is not tabulated by Nosler',
    bcBasis: 'published (S&B)', powderBasis: 'Nosler Version 9.0 7.62x39 123 gr sheet (22 in)', verified: 'web' }),
  L('762x39', 'hp', { name: '123 gr JHP/SP brass-cased', bulletGr: 123, bc: 0.297, drag: 'G1', v: fps(2350) - 0.26 * 93, construction: 'hp', pen: 0.6, comp: [100, 23, 0],
    powder: 24.5, powderName: 'Hodgdon H4198',
    source: 'Federal Fusion 7.62x39 123 gr soft point (F76239FS1): 2,350 fps, G1 0.297 (retailers quoting Federal; Hornady BLACK 123 gr SST 2,350 fps from 20 in, G1 0.295). Velocity is taken from the 20 in test barrel to the 415 mm reference with 0.26 m/s per mm (692 m/s). Powder: Nosler Reloading Guide 7.62x39 123 gr, H4198 24.5 gr mid-range',
    bcBasis: 'published (Federal / Hornady)', powderBasis: 'Nosler Version 9.0 7.62x39 123 gr sheet', verified: 'web' }),
  L('762x39', 'ap', { name: '123 gr steel-core AP (BP)', bulletGr: 123, bc: 0.280, drag: 'G1', v: 710, construction: 'ap', pen: 1.8, comp: [10, 23, 90],
    powder: 26.0, powderName: 'factory (Berdan primed)',
    source: 'Russian 7.62x39 BP armour-piercing, hardened steel core, 7.9 g (122 gr), longer bullet than the PS ball; muzzle velocity about the ball load (about 710 m/s). No manufacturer datasheet with a BC or test barrel was found (only the Arsenal Bulgaria API sheet below), so BC 0.28 G1 is an estimate. Steel case',
    bcBasis: 'estimate (no published BC)', powderBasis: 'none (factory steel-case load)', verified: 'est', steelCase: true }),
  L('762x39', 'inc', { tracer: 'green', name: '122 gr API-T (BZT)', bulletGr: 122, bc: 0.270, drag: 'G1', v: 710, construction: 'apinc', pen: 1.3, comp: [20, 23, 79],
    powder: 26.0, powderName: 'factory (Berdan primed)',
    source: 'BZT is the tracer-fitted version of the Russian BZ API bullet (Russian tracers burn green; US ones red). No separate BZT datasheet was found, so the Arsenal Bulgaria 7.62x39 API figures (bimetal jacket, steel core, incendiary): 112 to 122 gr, 725 to 740 m/s (Arsenal spec sheet via search snippet; the page itself refused automated access); 122 gr and the 710 m/s AK-barrel velocity used. No BC is published: 0.27 G1 is an estimate. Steel case',
    bcBasis: 'estimate (no published BC)', powderBasis: 'none (factory steel-case load)', verified: 'est', steelCase: true }),
  // ---------------------------------------------------------------- 7.62x51mm NATO (24 in / 610 mm test barrel, 78 ft)
  L('762x51', 'fmj', { name: '147 gr M80 FMJ', bulletGr: 147, bc: 0.398, drag: 'G1', v: fps(2750), construction: 'fmj', pen: 1.2, comp: [105, 42, 0],
    powder: 44.5, powderName: 'Hodgdon Varget',
    source: 'M80 ball: 147 gr (Nammo 146 gr, V>810 m/s), 2,750 fps from a 24 in barrel at 78 ft (TM 43-0001-27); Magtech M80 147 gr 2,740 fps from 22 in. G1 0.398 (Magtech M80 listing); published values range 0.398 to 0.421 (JBM, Winchester Q3130) and Federal lists 0.463 for its 149 gr XM80CS, which is high. Powder: Nosler Reloading Guide .308 Win 150 gr, Varget 42.5-46.5 gr (44.5 gr mid, 2,777 fps from a 24 in barrel)',
    bcBasis: 'published (Magtech; Federal 0.463 rejected as inflated)', powderBasis: 'Nosler Version 9.0 308 Win 150/155 gr sheet (24 in Lilja)', verified: 'web' }),
  L('762x51', 'match', { name: '175 gr M118LR OTM', bulletGr: 175, bc: 0.250, drag: 'G7', v: fps(2600), construction: 'match', pen: 1.1, comp: [140, 35, 0],
    powder: 41.5, powderName: 'Hodgdon Varget',
    source: 'M118LR = Sierra 175 gr MatchKing HPBT; Sierra trajectory chart at 2600 fps lists G1 0.485-0.505, G7 0.250 (retail listing). Powder: Nosler Reloading Guide .308 Win 175 gr HPBT, Varget 41.5-43.5 gr (41.5 gr = 2,475 fps, 43.5 max 2,599 fps, 24 in barrel)',
    bcBasis: 'published (Sierra G7)', powderBasis: 'Nosler Version 9.0 308 Win 175/180 gr sheet (24 in)', verified: 'web' }),
  L('762x51', 'hp', { name: '168 gr BTHP', bulletGr: 168, bc: 0.224, drag: 'G7', v: fps(2650), construction: 'hp', pen: 0.7, comp: [135, 33, 0],
    powder: 44.0, powderName: 'Hodgdon Varget',
    source: 'Federal Gold Medal Match GM308M (Sierra MatchKing 168 gr BTHP): 2,650 fps from a 24 in test barrel, 2,460 / 2,277 / 2,103 / 1,936 / 1,778 fps at 100 to 500 yd (Federal LE page le.vistaoutdoor.com id=150); G1 0.462, G7 0.224 (retail listing of the Federal data; Sierra lists G7 0.218). Powder: Nosler Reloading Guide .308 Win 165/168 gr, Varget 42.0-46.0 gr (44.0 gr mid, 2,747 fps from a 24 in barrel)',
    bcBasis: 'published (Federal G7)', powderBasis: 'Nosler Version 9.0 308 Win 165/168 gr sheet (24 in Lilja)', verified: 'web' }),
  L('762x51', 'ap', { name: '128 gr M993 AP', bulletGr: 128, bc: 0.419, drag: 'G1', v: 930, construction: 'ap', pen: 2.2, comp: [6, 30, 92],
    powder: 45.0, powderName: 'factory ball powder',
    source: 'M993 7.62 mm AP: bullet 8.3 g (128 gr), 930 m/s, 18 mm RHA at 100 m (Nammo product page); Yugoimport M993 datasheet: 8.20 g (126.6 gr), 910 +/- 10 m/s at 24 m, G1 0.419 to MIL-PRF-32317. Test barrel not stated (24 in reference assumed). Factory-only load, no handloading data',
    bcBasis: 'published (Yugoimport datasheet)', powderBasis: 'none (factory-only load)', verified: 'web' }),
  L('762x51', 'inc', { tracer: 'red', name: '147 gr incendiary (stand-in)', bulletGr: 147, bc: 0.398, drag: 'G1', v: fps(2750), construction: 'inc', pen: 1.0, comp: [85, 42, 20],
    powder: 44.5, powderName: 'Hodgdon Varget',
    source: 'No current NATO 7.62x51 incendiary is standard issue (historical: the US M1 / M23 incendiary and Soviet-pattern API are not in current catalogues); closest real product is the M62 tracer, whose tracer composition has a secondary incendiary effect. Stand-in keeps the M80 ballistics (G1 0.398) with an incendiary core; powder as M80 (Nosler 150 gr, Varget 44.5 gr)',
    bcBasis: 'class (M80)', powderBasis: 'Nosler Version 9.0 308 Win 150/155 gr sheet', verified: 'est', note: 'stand-in' }),
  // ---------------------------------------------------------------- 12 gauge 2 3/4 in (30 in / 762 mm test barrel)
  L('12ga', 'fmj', { name: '00 buckshot, 9 x .33 in', bulletGr: 486, bc: 0, drag: 'G1', v: fps(1325), construction: 'buck', pen: 0.6, comp: [486, 0, 0],
    pellets: 9, pelletDiameterMm: 8.38, powder: 36.0, powderName: 'Alliant Blue Dot', wad: true,
    source: 'Federal Power-Shok F127 00 Buck, 2 3/4 in, 9 pellets of 00 (.33 in = 8.38 mm), 1325 fps (Federal LE page le.vistaoutdoor.com/ammunition/federal/buckshot/details.aspx?id=1012; the test barrel is not published, 30 in assumed). Pellet mass 54 gr = a .33 in soft-lead sphere (retailers quote 1 3/16 oz for the whole load, which does not fit nine .33 in pellets). Pellet BC DERIVED, no published value exists: smooth-sphere drag (Hoerner / Bailey and Hiatt) integrated at 1325 fps, fitted to a G1 BC over 0 to 45 m gives form factor 1.85 (see PELLET_FORM). Powder: Alliant Reloaders Guide, 12 ga 3 in Federal 00 buckshot, 1,275 fps, Blue Dot 35.5-37.0 gr (36 gr)',
    bcBasis: 'derived (sphere drag, form factor 1.85)', powderBasis: 'Alliant Reloaders Guide (12 ga 3 in 00 buck 1,275 fps)', verified: 'web' }),
  L('12ga', 'buck4', { name: '#4 buckshot, 27 x .24 in', bulletGr: 547, bc: 0, drag: 'G1', v: fps(1325), construction: 'buck', pen: 0.5, comp: [547, 0, 0],
    pellets: 27, pelletDiameterMm: 6.1, powder: 29.5, powderName: 'Alliant Unique', wad: true,
    source: 'Federal Power-Shok F127 4B #4 Buck, 2 3/4 in, 27 pellets of #4 buck (.24 in = 6.1 mm), 1325 fps, 1 1/4 oz = 547 gr (20.3 gr per pellet; retailers quoting Federal). Pellet BC DERIVED from smooth-sphere drag, form factor 1.85 (see PELLET_FORM). Powder: Alliant Reloaders Guide, 12 ga Rem 97 unibody, 33 #4 buckshot, 1,250 fps, Unique 29.5 gr',
    bcBasis: 'derived (sphere drag, form factor 1.85)', powderBasis: 'Alliant Reloaders Guide (12 ga 33 #4 buck 1,250 fps)', verified: 'web' }),
  L('12ga', 'slug', { name: '1 oz Foster slug', bulletGr: 437.5, bc: 0.110, drag: 'G1', v: fps(1610), construction: 'slug', pen: 1.2, comp: [437.5, 0, 0],
    pellets: 1, powder: 36.0, powderName: 'Alliant Herco', wad: true,
    source: 'Federal Power-Shok rifled slug F127 RS, 2 3/4 in, 1 oz (438 gr): 1,610 fps from a 30 in test barrel, 1,467 / 1,340 / 1,229 / 1,139 fps at 25 to 100 yd, G1 BC 0.11 (Federal LE page le.vistaoutdoor.com/ammunition/federal/slug/details.aspx?id=126). Powder: Alliant Reloaders Guide, 12 ga 2 3/4 in 1 oz Lee slug, Herco 36.0 gr = 1,587 fps (Winchester AA hull)',
    bcBasis: 'published (Federal)', powderBasis: 'Alliant Reloaders Guide (1 oz slug, Herco)', verified: 'web' }),
  L('12ga', 'inc', { tracer: 'fire', name: "Dragon's breath (stand-in)", bulletGr: 250, bc: 0, drag: 'G1', v: fps(1250), construction: 'inc', pen: 0.4, comp: [250, 0, 0],
    pellets: 12, pelletDiameterMm: 6.1, powder: 20.0, powderName: 'Hodgdon Universal', wad: true,
    source: "Dragon's breath is a magnesium / zirconium-based pyrotechnic payload in a 12 gauge shell. Closest real products: Holey S Ranch Dragon Breath and Steinel Ammunition dragon's breath; neither publishes velocity, payload weight or pellet count (checked: product pages say 'muzzle velocity not provided' / no specs), and no hand-load data exists. Modelled as 12 light #4-size pellets at about 1250 fps; remains an estimate because no published figure exists",
    bcBasis: 'derived (sphere drag, form factor 1.85)', powderBasis: 'none (no published data)', verified: 'est', note: 'stand-in' }),
  // ---------------------------------------------------------------- .50 BMG (45 in / 1143 mm M2HB barrel)
  L('50bmg', 'fmj', { name: '661 gr M33 ball', bulletGr: 661, bc: 0.350, drag: 'G7', v: fps(2910), construction: 'fmj', pen: 1.5, comp: [100, 220, 341],
    powder: 236.0, powderName: 'Hodgdon H50BMG',
    source: 'Lake City M33 ball, 660-661 gr, 2,910 fps nominal from the 45 in M2HB barrel; Barrett lists 661 gr at 2,750 fps from 29 in (consistent with 0.12 m/s per mm). BC: Federal XM33C 660 gr, G7 0.350 / G1 0.707 (retail listing of the Federal data; forum values 0.65 to 0.68 G1); the G7 value is used because the boat-tail G1 figures are inflated. Powder: Hodgdon data for a 655 gr FMJ, H50BMG 224-248 gr (236 gr mid), as tabulated by xxlreloading.com',
    bcBasis: 'published (Federal XM33C G7)', powderBasis: 'Hodgdon 655 gr ADI FMJ data via xxlreloading.com', verified: 'web' }),
  L('50bmg', 'ap', { name: '707 gr M2 AP', bulletGr: 707, bc: 0.374, drag: 'G7', v: fps(2810), construction: 'ap', pen: 2.2, comp: [20, 190, 497],
    powder: 236.0, powderName: 'Hodgdon H50BMG',
    source: 'M2 AP: 706.7 gr (45.8 g), 2,810 fps (856 m/s) from a 45 in barrel (US military reference data). No BC is published; DERIVED from the M33 G7 0.350 by sectional density (706.7 / 661 same bullet family, form factor 1.037 -> G7 0.374). Powder: same Hodgdon 655 gr FMJ data (236 gr), the 707 gr AP is loaded to the same pressure at a slightly lower velocity',
    bcBasis: 'derived (M33 G7 scaled by sectional density)', powderBasis: 'Hodgdon 655 gr ADI FMJ data via xxlreloading.com', verified: 'web' }),
  L('50bmg', 'inc', { tracer: 'red', name: '619 gr M20 APIT', bulletGr: 619, bc: 0.328, drag: 'G7', v: fps(2930), construction: 'apinc', pen: 1.8, comp: [70, 180, 369],
    powder: 236.0, powderName: 'Hodgdon H50BMG',
    source: 'M20 armour-piercing incendiary tracer (APIT), a real tracer (red): Lake City M20, 619 gr, about 2,930 fps (retail listing of the Lake City data, kirammo.com); Nammo 12.7x99 API-T datasheet: 40 g (617 gr), 903 m/s. No BC is published; DERIVED from the M33 G7 0.350 by sectional density (619 / 661 -> G7 0.328). Powder: Hodgdon 655 gr FMJ data, H50BMG 236 gr',
    bcBasis: 'derived (M33 G7 scaled by sectional density)', powderBasis: 'Hodgdon 655 gr ADI FMJ data via xxlreloading.com', verified: 'web' }),
];
LOADS.push(...V06G.LOADS);
LOADS.push(...V052.LOADS);   // 0.520: .303 British
LOADS.push(...V053_TOK.LOADS);   // 0.520 pre.4: 7.62x25mm Tokarev
LOADS.push(...V053R.LOADS);   // 0.520 pre.4: 7.62x54mmR
LOADS.push(...V053M.LOADS);   // 0.520 pre.4: 7.92x57mm Mauser
// ---------------------------------------------------------------- 0.510 black powder handloads (type 'bp', one per reloadable caliber)
// A handload with black powder (saltpeter, sulfur and charcoal; tools/datagen/gen-handloading.js) in place of blasting powder, in the
// caliber's reloadable standard load (the brass-cased 7.62x39 for that caliber). GAMEPLAY ABSTRACTION, not load data: the same number of
// powder units, the same bullet, BP_VEL x the muzzle velocity (-15 % pistol, -30 % rifle). The energy damage model then gives (0.85^2)^0.6 = 0.82 x (pistol) or (0.7^2)^0.6 = 0.65 x (rifle) the damage
// of the matching standard load, because Shared.Ballistics.MuzzleDamageScale normalises to the caliber's STANDARD load, not to the round's
// own muzzle energy. Shot (12 gauge) shares a shell's damage by energy (linear, no ^0.6), so it takes BP_VEL_SHOT = 0.9 (-10 %, 0.81 x the
// energy): close to the real gap between old black powder shotshells (about 1200 fps) and a modern 1325 fps 00 buck load. In reality black
// powder in a bottleneck rifle case loses far more than 15 %; the flat figure keeps the powder useful in every caliber.
// Revised after review: rifle calibers lose 30 % (BP_VEL_RIFLE 0.70, about 0.65 x the damage), pistol calibers (and the .22 LR) 15 %, the 12 gauge 10 %.
// PISTOL_CALS is the category: every other caliber with a black powder load is a rifle caliber (also used for the crude press batch, gen-handloading.js).
const BP_VEL = 0.85, BP_VEL_RIFLE = 0.7, BP_VEL_SHOT = 0.9;
const PISTOL_CALS = ['22lr', '9mm', '45acp', '50ae', '357', '762x25'];   // 0.520 pre.4: + 7.62x25 Tokarev
const isPistolCal = (cal) => PISTOL_CALS.includes(cal);
const BP_BASE = { '9mm': 'fmj', '45acp': 'fmj', '50ae': 'fmj', '556': 'fmj', '762x39': 'brass', '762x51': 'fmj', '12ga': 'fmj', '50bmg': 'fmj',
  '22lr': 'fmj', '3030': 'fmj', '3006': 'fmj', '357': 'fmj', '303': 'fmj',   // 0.520: .303 British
  '762x25': 'fmj', '762x54r': 'fmj', '792x57': 'fmj' };   // 0.520 pre.4: 7.62x25 Tokarev
for (const [cal, bt] of Object.entries(BP_BASE)) {
  const b = LOADS.find((l) => l.cal === cal && l.type === bt);
  const f = b.pellets > 1 ? BP_VEL_SHOT : isPistolCal(cal) ? BP_VEL : BP_VEL_RIFLE;
  const bp = Object.assign({}, b, {
    type: 'bp', name: cal === '22lr' ? '40 gr lead round nose, black powder' : `${b.name}, black powder`, v: Math.round(b.v * f * 10) / 10, powderName: 'black powder',
    source: `Black powder handload of the ${b.name}: the same bullet and the same powder units, ${Math.round((1 - f) * 100)} % less muzzle velocity (game rule of 0.510: black powder is the weaker, smoky early powder; real black powder loses more than this)`,
    powderBasis: 'game rule (the same powder units as the smokeless handload)', verified: 'est', note: 'black powder', bpOf: b,
  });
  delete bp.steelCase; delete bp.tracer;
  LOADS.push(bp);
}
// ---------------------------------------------------------------- derived values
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
    // v0.6: a load with realPellets (birdshot) simulates `pellets` representative pellets, each standing for k real ones: k x the mass and
    // sqrt(k) x the diameter keep the real pellet's sectional density (BC, drag) and its penetration per energy. pelletDiameterMm is the REAL pellet's.
    const k = l.realPellets ? l.realPellets / l.pellets : 1;
    const d = l.pelletDiameterMm, volCm3 = (4 / 3) * Math.PI * Math.pow(d / 20, 3);
    o.pelletDiameterMm = k > 1 ? Math.round(d * Math.sqrt(k) * 100) / 100 : d;
    o.pelletGr = Math.round(l.bulletGr / l.pellets * 10) / 10;
    const sd = ((o.pelletGr / k) / 7000) / Math.pow(d / 25.4, 2);   // sectional density, lb/in^2 (of the REAL pellet); BC = SD / form factor
    if (k > 1) { o.repK = Math.round(k * 1000) / 1000; o.realPellets = l.realPellets; o.realPelletDiameterMm = d; }
    o.pelletBc = Math.round(sd / PELLET_FORM * 1000) / 1000;
    o.bc = o.pelletBc;
    o.pelletCheckGr = Math.round(volCm3 * LEAD_DENSITY / 0.06479891 * 10) / 10;   // soft-lead sphere of that diameter (sanity check of pelletGr / k)
  }
  if (l.rimfire) o.rimfire = true;     // v0.6: .22 LR (no case to recover or reload)
  if (l.caseKey) o.caseKey = l.caseKey; // v0.6: the spent case is another family (.38 Special fired in the .357)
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
      caseReloadable: !v.rimfire, maxReloads: v.maxReloads, caseMaterial: v.caseMaterial, standardLoad: std.code, primer: v.primer, splitByTier: v.split,
      reloadableLoads: v.rimfire ? [] : LOADS.filter((l) => l.cal === c && !l.steelCase).map((l) => l.code),
    };
    if (std.steelCase) calibers[c].caseReloadable = true;   // the caliber is reloadable (brass loads exist); the steel-cased loads are listed out of reloadableLoads
  }
  return { version: 1, atmosphere: { airDensity: 1.225, speedOfSound: 343 }, powderUnitGr: GR_PER_POWDER, metalBitGr: BIT_GR, loads, calibers };
}

function write() {
  fs.mkdirSync(path.dirname(OUT), { recursive: true });
  fs.writeFileSync(OUT, JSON.stringify(build(), null, '\t') + '\n');
}

module.exports = { LOADS, CALIBERS, CASES, BATCH: Object.assign({}, V06G.BATCH, V052.BATCH, V053_TOK.BATCH, V053R.BATCH, V053M.BATCH), BP_VEL, BP_VEL_RIFLE, BP_VEL_SHOT, PISTOL_CALS, isPistolCal, BP_BASE, GR_PER_POWDER, BIT_GR, INGOT_GR, VERIFY_TEXT, loadOf, energyJ, derive, build, write, kg, OUT };
if (require.main === module) { write(); console.log(`ballistics-data: ${LOADS.length} loads -> ${path.relative(ROOT, OUT)}`); }
