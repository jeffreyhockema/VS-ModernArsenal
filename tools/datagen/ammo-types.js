// Ammo type table shared by tools/datagen/gen.js (items, recipes, lang) and tools/merge/merge-transforms.js (transforms, textures).
// Item codes: the standard round keeps `ammo-<caliber>`; special rounds are `ammo-<caliber>-<type>` (the variant "caliber" state is
// "<caliber>-<type>"; the real caliber / type live in attributes.ammo, which the code reads).
'use strict';

// caliber -> [display name, max stack]
const CAL = {
  '9mm': ['9mm Parabellum Rounds', 64], '45acp': ['.45 ACP Rounds', 64], '50ae': ['.50 AE Rounds', 64],
  '556': ['5.56x45mm NATO Rounds', 64], '762x39': ['7.62x39mm Rounds', 64], '762x51': ['7.62x51mm NATO Rounds', 64],
  '12ga': ['12 Gauge Shells', 32], '50bmg': ['.50 BMG Rounds', 32], 'rocket': ['PG-7V Rocket', 4],
};

// DamageSource.DamageTier of the standard round (VS armour loses protection per tier above its own protectionTier; vanilla armour is 0..4)
const BASE_TIER = { '9mm': 2, '45acp': 2, '50ae': 3, '556': 3, '762x39': 3, '762x51': 4, '12ga': 1, '50bmg': 5, 'rocket': 0 };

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
  slug: { tag: 'SLUG', name: 'Slug', tier: 3, damageMult: 7, rangeMult: 2.2, spreadMult: 0.4, minDamageMult: 0.5, pellets: 1 },
};
// per caliber overrides of the AP tier bonus (heavy AP rounds are worth two tiers)
const AP_DELTA = { '762x51': 2 };
const CAL_TYPES = {
  '9mm': ['ap', 'hp', 'sub'], '45acp': ['hp', 'plusp'], '50ae': ['ap', 'hp'],
  '556': ['ap', 'hp', 'inc', 'm193', 'match'], '762x39': ['ap', 'hp', 'inc', 'brass'], '762x51': ['ap', 'hp', 'inc', 'match'],
  '12ga': ['slug', 'inc', 'buck4'], '50bmg': ['ap', 'inc'], 'rocket': [],
};
// spent case each caliber leaves behind (handloading, tools/datagen/gen-handloading.js; read by the server's casing recovery from
// attributes.ammo.casing). Every type of a caliber shares the case of its standard round; the rocket leaves none.
const CASING = { '9mm': 'casing-9mm', '45acp': 'casing-45acp', '50ae': 'casing-50ae', '556': 'casing-556', '762x39': 'casing-762x39',
  '762x51': 'casing-762x51', '50bmg': 'casing-50bmg', '12ga': 'hull-12ga' };
// the 12 gauge standard round is buckshot
const FMJ_TAG = { '12ga': 'BUCK' };

// texture key of the bullet tip / hull that the special types recolour (the other keys are left alone)
// 9mm, 7.62x51 and .50 AE use the "jacket" texture for the whole bullet, the others have a dedicated tip texture
const TIP_KEY = { '9mm': 'jacket', '762x51': 'jacket', '50ae': 'jacket', '556': 'orange-tip', '762x39': 'steel-worn', '50bmg': 'orange-tip', '45acp': 'leadj' };
const TEX = {   // type -> { key kind -> generated texture (tools/texgen/ammo-types.js) }
  sub: { tip: 'tip-sub' }, m193: { tip: 'tip-m193' }, match: { tip: 'tip-match' }, plusp: { tip: 'tip-plusp' }, brass: { tip: 'tip-brass' }, buck4: { hull: 'shell-buck4' },
  ap: { tip: 'tip-ap' }, hp: { tip: 'tip-hp' }, inc: { tip: 'tip-inc', hull: 'shell-inc' }, slug: { hull: 'shell-slug' },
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
        if (CASING[cal] && !ld.steelCase) props.casing = 'modernarsenal:' + CASING[cal];
        else if (ld.steelCase) props.steelCase = true;
        props.reloads = BD.CALIBERS[cal].maxReloads;
        props.load = ld.name; props.v0 = Math.round(ld.v); props.energyJ = Math.round(BD.energyJ(ld));
        for (const k of ['damageMult', 'armouredMult', 'rangeMult', 'spreadMult', 'patternMult', 'minDamageMult', 'pellets', 'penetrates', 'incendiary']) if (t[k] !== undefined) props[k] = t[k];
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

module.exports = { CASING, CAL, BASE_TIER, TYPES, CAL_TYPES, FMJ_TAG, TEX, codeOf, stateOf, allItems, texOverrides };
