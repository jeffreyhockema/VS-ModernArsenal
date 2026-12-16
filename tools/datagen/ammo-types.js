// Ammo type table shared by tools/datagen/gen.js (items, recipes, lang) and tools/merge/merge-transforms.js (transforms, textures).
// Item codes: the standard round keeps `ammo-<caliber>`; special rounds are `ammo-<caliber>-<type>` (the variant "caliber" state is
// "<caliber>-<type>"; the real caliber / type live in attributes.ammo, which the code reads).
'use strict';

// caliber -> [display name, max stack]
const CAL = {
  '9mm': ['9mm Parabellum Rounds', 64], '45acp': ['.45 ACP Rounds', 64], '50ae': ['.50 AE Rounds', 64],
  '556': ['5.56x45mm NATO Rounds', 64], '762x39': ['7.62x39mm Rounds', 64], '762x51': ['7.62x51mm NATO Rounds', 64],
  '12ga': ['12 Gauge Shells', 32], '50bmg': ['.50 BMG Rounds', 32], 'rocket': ['PG-7V Rocket', 4],
  // v0.6 gun pack
  '22lr': ['.22 LR Rounds', 100], '3030': ['.30-30 Winchester Rounds', 64], '3006': ['.30-06 Springfield Rounds', 64], '357': ['.357 Magnum Rounds', 64],
  '303': ['.303 British Rounds', 64],   // 0.520 (v052-303)
  '762x25': ['7.62x25mm Tokarev Rounds', 64],   // 0.600 pre.1 (v053-ppsh)
  '762x54r': ['7.62x54mmR Rounds', 64],   // 0.600 pre.1 (v053-54r)
  '792x57': ['7.92x57mm Mauser Rounds', 64],   // 0.600 pre.1 (v053-mauser)
};

// DamageSource.DamageTier of the standard round (VS armour loses protection per tier above its own protectionTier; vanilla armour is 0..4)
const BASE_TIER = { '9mm': 2, '45acp': 2, '50ae': 3, '556': 3, '762x39': 3, '762x51': 4, '12ga': 1, '50bmg': 5, 'rocket': 0,
  '22lr': 1, '3030': 3, '3006': 4, '357': 3,   // v0.6
  '303': 4,   // 0.520: like the .30-06 and 7.62x51 (Mk VII 2,300 ft-lbf)
  '762x25': 3, '762x54r': 4, '792x57': 4 };   // 0.600 pre.1: like the .357 Magnum (490 ft-lbf, a small fast bullet in a steel jacket, known for its penetration); 7.92x57 like the .30-06 (s.S. 2,727 ft-lbf)

// type -> stats. tierDelta is added to the caliber's base tier (tier: absolute overrides it). damageMult scales flesh damage,
// armouredMult is the extra factor against armoured targets, penetrates:false = never goes through a second target.
const BD = require('./ballistics-data.js');
const TYPES = {
  fmj:  { tag: 'FMJ' },
  ap:   { tag: 'AP', name: 'AP', tierDelta: 1, damageMult: 0.85, armouredMult: 1.15 },
  hp:   { tag: 'HP', name: 'HP', tierDelta: -1, damageMult: 1.25, armouredMult: 0.75, penetrates: false },
  inc:  { tag: 'INC', name: 'Incendiary', tierDelta: 0, damageMult: 1.1, incendiary: true },
  // 0.5 loads (real-world data: ballistics-data.js)
  sub:   { tag: 'SUB', name: 'Subsonic', tierDelta: 0, damageMult: 0.9, rangeMult: 0.85 },
  m193:  { tag: 'M193', name: 'M193', tierDelta: 0, damageMult: 1.0, rangeMult: 1.1 },
  match: { tag: 'MATCH', name: 'Match', tierDelta: 0, damageMult: 1.05, rangeMult: 1.25, spreadMult: 0.8 },
  plusp: { tag: '+P', name: '+P', tierDelta: 0, damageMult: 1.15, rangeMult: 1.1 },
  buck4: { tag: '#4', name: '#4 Buck', tierDelta: 0, damageMult: 0.75, patternMult: 1.15 },
  brass: { tag: 'BRASS', name: 'Brass-cased', tierDelta: 0 },
  // v0.6 gun pack
  '38spl': { tag: '.38', name: '.38 Special', tierDelta: -1, damageMult: 0.8, rangeMult: 0.9 },
  bird: { tag: 'BIRD', name: 'Birdshot', tierDelta: -1, damageMult: 0.35, patternMult: 1.0, rangeMult: 0.5, pellets: 12 },   // hitscan fallback; realistic mode: the load's 24 representative pellets
  tip:  { tag: 'TIP', name: 'Polymer tip', tierDelta: 0, damageMult: 1.15, rangeMult: 1.2 },
  slug: { tag: 'SLUG', name: 'Slug', tier: 3, damageMult: 7, rangeMult: 2.2, spreadMult: 0.4, minDamageMult: 0.5, pellets: 1 },
  // 0.510: black powder handloads (ballistics-data.js BP_BASE). Realistic ballistics: the -15 % muzzle velocity alone gives 0.82 x the damage;
  // damageMult / rangeMult are the hitscan-mode equivalents. blackPowder: heavy muzzle smoke (FirearmEffects).
  bp: { tag: 'BP', name: 'Black Powder', tierDelta: 0, damageMult: 0.82, rangeMult: 0.85, blackPowder: true },
};
// per caliber overrides of the AP tier bonus (heavy AP rounds are worth two tiers)
const AP_DELTA = { '762x51': 2 };
const CAL_TYPES = {
  '9mm': ['ap', 'hp', 'sub'], '45acp': ['hp', 'plusp'], '50ae': ['ap', 'hp'],
  '556': ['ap', 'hp', 'inc', 'm193', 'match'], '762x39': ['ap', 'hp', 'inc', 'brass'], '762x51': ['ap', 'hp', 'inc', 'match'],
  '12ga': ['slug', 'inc', 'buck4', 'bird'], '50bmg': ['ap', 'inc'], 'rocket': [],
  '22lr': ['hp', 'sub'], '3030': ['tip'], '3006': ['ap', 'hp'], '357': ['hp', '38spl'],   // v0.6
  '303': ['ap', 'hp'],   // 0.520: Mk VII ball, W Mk I AP, 180 gr soft point (the .30-06 set)
  '762x25': ['ap'], '762x54r': ['ap', 'hp', 'inc', 'match'], '792x57': ['ap', 'hp'],   // 0.600 pre.1: Type P ball, Pst steel core; 7.92x57: s.S. ball, S.m.K. AP, 170 gr soft point
};
// 0.510: every caliber with a black powder load (ballistics-data.js BP_BASE) gets the 'bp' type, last in its list
for (const cal of Object.keys(BD.BP_BASE)) CAL_TYPES[cal].push('bp');
// spent case each caliber leaves behind (handloading, tools/datagen/gen-handloading.js; read by the server's casing recovery from
// attributes.ammo.casing). Every type of a caliber shares the case of its standard round; the rocket leaves none.
const CASING = { '9mm': 'casing-9mm', '45acp': 'casing-45acp', '50ae': 'casing-50ae', '556': 'casing-556', '762x39': 'casing-762x39',
  '762x51': 'casing-762x51', '50bmg': 'casing-50bmg', '12ga': 'hull-12ga',
  '3030': 'casing-3030', '3006': 'casing-3006', '357': 'casing-357',   // v0.6; the .22 LR (rimfire) has none
  '303': 'casing-303',   // 0.520
  '762x25': 'casing-762x25', '762x54r': 'casing-762x54r', '792x57': 'casing-792x57' };   // 0.600 pre.1
const CASING_BY_KEY = { '38spl': 'casing-38spl' };   // v0.6: loads with a caseKey (the .38 Special fired in the .357)
// 0.510: the spent .22 LR rimfire case is recovered too (one wear tier only, never reloadable; it melts down to brass). Kept OUT of CASING,
// which lists the reloadable case families (gen-handloading.js reload recipes, gen-rusted.js spent-brass loot).
const RIMFIRE_CASING = { '22lr': 'casing-22lr' };
// the 12 gauge standard round is buckshot
const FMJ_TAG = { '12ga': 'BUCK', '22lr': 'LRN', '3030': 'SP', '357': 'JSP' };

// texture key of the bullet tip / hull that the special types recolour (the other keys are left alone)
// 9mm, 7.62x51 and .50 AE use the "jacket" texture for the whole bullet, the others have a dedicated tip texture
const TIP_KEY = { '9mm': 'jacket', '762x51': 'jacket', '50ae': 'jacket', '556': 'orange-tip', '762x39': 'steel-worn', '50bmg': 'orange-tip', '45acp': 'leadj',
  '22lr': 'leadj', '3030': 'leadj', '3006': 'jacket', '357': 'jacket',   // v0.6
  '303': 'jacket',   // 0.520
  '762x25': 'jacket', '762x54r': 'jacket', '792x57': 'jacket' };   // 0.600 pre.1
const TEX = {   // type -> { key kind -> generated texture (tools/texgen/ammo-types.js) }
  sub: { tip: 'tip-sub' }, m193: { tip: 'tip-m193' }, match: { tip: 'tip-match' }, plusp: { tip: 'tip-plusp' }, brass: { tip: 'tip-brass' }, buck4: { hull: 'shell-buck4' },
  ap: { tip: 'tip-ap' }, hp: { tip: 'tip-hp' }, inc: { tip: 'tip-inc', hull: 'shell-inc' }, slug: { hull: 'shell-slug' },
  tip: { tip: 'tip-ftx' }, '38spl': { tip: 'tip-lead' }, bird: { hull: 'shell-bird' },   // v0.6 (textures: tools/texgen/ammo-types.js JOBS)
  bp: { tip: 'tip-bp', hull: 'shell-bp' },   // 0.510: sooty lead-grey tip, brown paper hull
};

const codeOf = (cal, type) => (type === 'fmj' ? `ammo-${cal}` : `ammo-${cal}-${type}`);
const stateOf = (cal, type) => (type === 'fmj' ? cal : `${cal}-${type}`);

// every item: { cal, type, code, state, props } where props is the attributes.ammo block
function allItems() {
  const out = [];
  for (const cal of Object.keys(CAL)) {
    for (const type of ['fmj', ...CAL_TYPES[cal]]) {
      const t = TYPES[type];
      const props = { caliber: cal, type, tag: type === 'fmj' ? (FMJ_TAG[cal] || t.tag) : t.tag };
      if (cal !== 'rocket') {
        props.tier = t.tier !== undefined ? t.tier : BASE_TIER[cal] + (type === 'ap' ? (AP_DELTA[cal] || t.tierDelta) : (t.tierDelta || 0));
        const ld = BD.loadOf(codeOf(cal, type));
        if (!ld) throw new Error('no ballistics data for ' + codeOf(cal, type));
        // steel-cased, Berdan-primed military loads leave scrap: no spent case to recover or reload
        const caseCode = ld.caseKey ? CASING_BY_KEY[ld.caseKey] : CASING[cal];
        if (caseCode && !ld.steelCase && !ld.rimfire) props.casing = 'modernarsenal:' + caseCode;
        else if (ld.steelCase) props.steelCase = true;
        else if (ld.rimfire) { props.rimfire = true; if (RIMFIRE_CASING[cal]) props.casing = 'modernarsenal:' + RIMFIRE_CASING[cal]; }   // 0.510: the .22 LR case is recovered (scrap brass, not reloadable)
        props.reloads = (ld.caseKey ? BD.CASES[ld.caseKey] : BD.CALIBERS[cal]).maxReloads;
        props.load = ld.name; props.v0 = Math.round(ld.v); props.energyJ = Math.round(BD.energyJ(ld));
        for (const k of ['damageMult', 'armouredMult', 'rangeMult', 'spreadMult', 'patternMult', 'minDamageMult', 'pellets', 'penetrates', 'incendiary', 'blackPowder']) if (t[k] !== undefined) props[k] = t[k];
        if (type === 'bp') {
          // 0.510 (after review): hitscan mode matches the realistic energy model per caliber class. The velocity factor is the
          // one ballistics-data.js uses (pistol 0.85, rifle 0.70, 12 gauge 0.90); damage = (v^2)^0.6 for bullets (pistol 0.82x,
          // rifle 0.65x) and v^2 for shot (0.81x, a shell's energy is shared linearly by the pellets); range follows the velocity.
          const shot = cal === '12ga';
          const f = shot ? BD.BP_VEL_SHOT : BD.isPistolCal(cal) ? BD.BP_VEL : BD.BP_VEL_RIFLE;
          props.damageMult = Math.round((shot ? f * f : Math.pow(f * f, 0.6)) * 100) / 100;
          props.rangeMult = f;
        }
      }
      out.push({ cal, type, code: codeOf(cal, type), state: stateOf(cal, type), props });
    }
  }
  return out;
}

// texture overrides of one item (key -> "modernarsenal:item/ammo/<name>")
function texOverrides(cal, type) {
  const o = {};
  const tx = TEX[type];
  if (!tx) return o;
  if (cal === '12ga') { if (tx.hull) o.shell = `modernarsenal:item/ammo/${tx.hull}`; }
  else if (tx.tip && TIP_KEY[cal]) o[TIP_KEY[cal]] = `modernarsenal:item/ammo/${tx.tip}`;
  return o;
}

module.exports = { CASING, CASING_BY_KEY, RIMFIRE_CASING, CAL, BASE_TIER, TYPES, CAL_TYPES, FMJ_TAG, TEX, codeOf, stateOf, allItems, texOverrides };
