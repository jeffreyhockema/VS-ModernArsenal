// v052-heavy: data of the "heavy weapons" pack (bipods, barrel heat), written into every gun's attributes.firearm by gen.js
// (HEAVY.patchGun, called once per gun after the pack hooks) and into config/viewmodel.json by tools/shapepreview/v06g-mech-clips.js
// (bipod parts, pivots and the deployed pose: HEAVY.vmBipod).
//
// attributes.firearm.bipod = { fwd, drop, leg } in METRES, measured on the gun's own shape (1 u = 1/32 m, real dimensions):
//   fwd  = from the shooter's eye to the bipod hinge along the bore (eye = the cheek-weld eye point EYE_X u from the butt plate,
//          about 25 cm: behind the rear sight, over the comb / wrist),
//   drop = from the sight line (viewmodel.json guns.<id>.sight y) down to the hinge,
//   leg  = hinge to the tip of the foot (the longest leg element corner).
// Shared/BipodRules.cs turns these into the two deploy rules (rested on a ledge, on the ground while crouched).
//
// attributes.firearm.heat = { perShot, coolSec, lmg }:
//   perShot = powder charge of the caliber's reference FMJ load (config/ballistics/loads.json powderGr) / (HEAT_K x barrel mass),
//             barrel mass = barrelMm x the category's linear density (kg/m); 1.0 is "as hot as the mod lets a barrel get";
//   coolSec = time constant of the exponential cooling: 25 s + 35 s per kg of barrel (light barrels cool faster), x COOL_SHROUD for
//             the Lewis gun's aluminium radiator and casing;
//   lmg     = true for the three guns whose rate of fire and jam chance follow the heat (BAR, Lewis, M249; Shared/BarrelHeat.cs).
// docs/reports/v052-heavy.md has the numbers and why.
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.join(__dirname, '..', '..');
const A = path.join(ROOT, 'ModernArsenal/assets/modernarsenal');

const U = 1 / 32;   // m per shape unit (the gun models are real size at 32 u = 1 m)
// pivot = hinge pin of the legs (shape units x, y; z of the leg's own centre is taken from its elements), fold = turn about the gun's
// z axis that swings the folded leg down (+ for legs folded back, - for legs folded forward; 5 deg past vertical so the feet stand a
// little ahead of the hinge), splay = outward turn of each leg after the fold (deg), eyeX = cheek-weld eye point (u from the butt plate).
const BIPOD = {
  m249: { pivot: [26.0, 5.6], fold: 95, splay: 14, eyeX: 8.0, r: ['bipod_leg_r', 'bipod_foot_r'], l: ['bipod_leg_l', 'bipod_foot_l'] },
  lewis: { pivot: [32.6, 4.47], fold: 95, splay: 18, eyeX: 7.0, r: ['bipod_leg_r', 'bipod_foot_r'], l: ['bipod_leg_l', 'bipod_foot_l'] },
  bar: { pivot: [26.0, 4.68], fold: -85, splay: 15, eyeX: 8.0, r: ['bipod_leg_r', 'bipod_foot_r'], l: ['bipod_leg_l', 'bipod_foot_l'] },
};

const HEAT_K = 4444;            // perShot = powderGr / (HEAT_K * kg): 5.56 FMJ (24 gr) in the M249's 1.3 kg barrel = 0.0042 per round
const DENSITY = { pistol: 1.0, smg: 1.4, rifle: 2.0, battle: 2.2, hunting: 1.8, shotgun: 1.2, sniper: 3.0, lmg: 2.8 };   // kg per m of barrel
const COOL_BASE = 25, COOL_PER_KG = 35, COOL_SHROUD = 0.6;
const LMG = new Set(['bar', 'lewis', 'm249']);
const SHROUD = new Set(['lewis']);

const r3 = (v) => Math.round(v * 1000) / 1000, r4 = (v) => Math.round(v * 10000) / 10000;

function elements(id) {
  const s = JSON.parse(fs.readFileSync(path.join(A, 'shapes/item/gun', id + '.json'), 'utf8'));
  const all = [];
  const walk = (es) => { for (const e of es || []) { all.push(e); walk(e.children); } };
  walk(s.elements);
  return all;
}

/** Bipod numbers measured on the shape (metres), plus the leg pivots (shape units) for the view model. */
function bipodOf(id) {
  const b = BIPOD[id];
  if (!b) return null;
  const els = elements(id);
  const pick = (names) => els.filter((e) => names.includes(e.name));
  let leg = 0;
  const pivots = {};
  for (const [side, names] of [['R', b.r], ['L', b.l]]) {
    const es = pick(names);
    if (es.length !== names.length) throw new Error('gen-v052-heavy: ' + id + ' is missing bipod elements ' + names.join(', '));
    let z0 = Infinity, z1 = -Infinity;
    for (const e of es) {
      for (const x of [e.from[0], e.to[0]]) for (const y of [e.from[1], e.to[1]]) leg = Math.max(leg, Math.hypot(x - b.pivot[0], y - b.pivot[1]));
      z0 = Math.min(z0, e.from[2]); z1 = Math.max(z1, e.to[2]);
    }
    pivots['bipod' + side] = [b.pivot[0], b.pivot[1], r3((z0 + z1) / 2)];
  }
  const vm = JSON.parse(fs.readFileSync(path.join(A, 'config/viewmodel.json'), 'utf8'));
  const sight = vm.guns[id] && vm.guns[id].sight;
  if (!sight) throw new Error('gen-v052-heavy: viewmodel.json guns.' + id + '.sight missing');
  return { spec: { fwd: r3((b.pivot[0] - b.eyeX) * U), drop: r3((sight[1] - b.pivot[1]) * U), leg: r3(leg * U) }, pivots, cfg: b };
}

/** The view-model keys of a bipod gun: parts (element lists), pivots and bipodParts (the deployed pose); null for other guns. */
function vmBipod(id) {
  const m = bipodOf(id);
  if (!m) return null;
  const b = m.cfg;
  return {
    parts: { bipodR: b.r, bipodL: b.l },
    pivots: m.pivots,
    bipodParts: { bipodR: { fold: b.fold, splay: -b.splay }, bipodL: { fold: b.fold, splay: b.splay } },
  };
}

let loadsCache = null;
function powderOf(caliber) {
  if (!loadsCache) loadsCache = JSON.parse(fs.readFileSync(path.join(A, 'config/ballistics/loads.json'), 'utf8')).loads;
  let first = null;
  for (const l of Object.values(loadsCache)) {
    if (l.caliber !== caliber) continue;
    if (!first) first = l;
    if (l.construction === 'fmj') return l.powderGr;
  }
  return first ? first.powderGr : 0;
}

/** Heat numbers of a gun (null for launchers and anything without load data). */
function heatOf(id, cat, caliber, barrelMm) {
  const gr = powderOf(caliber);
  if (!gr || !barrelMm || !DENSITY[cat]) return null;
  const kg = barrelMm / 1000 * DENSITY[cat];
  const cool = (COOL_BASE + COOL_PER_KG * kg) * (SHROUD.has(id) ? COOL_SHROUD : 1);
  return { perShot: r4(gr / (HEAT_K * kg)), coolSec: Math.round(cool), lmg: LMG.has(id) };
}

/** gen.js hook: adds bipod and heat to a gun's attributes.firearm (in place). */
function patchGun(id, firearm, cat) {
  const b = bipodOf(id);
  if (b) {
    const vm = vmBipod(id);
    firearm.bipod = Object.assign({}, b.spec, {
      legs: Object.keys(vm.parts).map((k) => ({ elems: vm.parts[k], pivot: vm.pivots[k], fold: vm.bipodParts[k].fold, splay: vm.bipodParts[k].splay })),
    });
  }
  const h = heatOf(id, cat, firearm.caliber, firearm.barrelMm);
  if (h) firearm.heat = h;
}

// ---------------------------------------------------------------- handbook page + lang (run as main: release.ps1, after gen.js)
const D = 'modernarsenal';
const H = (t) => `<strong>${t}</strong><br>`;
const gunLink = (code, label) => `<a href="handbook://item-${D}:gun-${code}">${label}</a>`;
function handbook() {
  const sec = [];
  sec.push(H('Bipods') +
    `The ${gunLink('m249', 'M249')}, the ${gunLink('lewis', 'Lewis gun')} and the ${gunLink('bar', 'BAR')} carry a bipod under the barrel. It folds out by itself when the gun has something to stand on: aim down the sights, stand still, and rest the legs on a block edge in front of you. Two ways work:<br>` +
    `<strong>On the ground, crouched</strong>: crouch behind a wall, a rock or a step one block high and aim over it. This is the usual firing position (real gunners lie prone; the game's crouch stands in for it).<br>` +
    `<strong>On a ledge, standing</strong>: stand at a chest-high support (a block with a slab on it, a fence, a wall top with your floor one step lower) and aim over it.<br>` +
    `You hear a click as the legs lock. While the bipod stands the gun kicks less than half as much, sways a third as much and spreads less (recoil x0.4, sway x0.3, spread x0.7 by default). Moving, jumping, sprinting or leaving the sights folds it again; a reload keeps it up. A gun on the ${'<a href="handbook://modernarsenal-tripod">M192 tripod</a>'} uses the tripod instead.<br><br>`);
  sec.push(H('Barrel heat') +
    `Every shot heats the barrel a little, more for big powder charges and thin barrels, and the barrel cools by itself between shots (fast at first, then slower; a light barrel cools quicker). The heat stays with the gun when you put it away. After a long burst you see thin smoke curling from the muzzle for a few seconds.<br>` +
    `The machine guns feel it: once the barrel of the BAR, the Lewis gun or the M249 is hot, the rate of fire drops step by step (at most about 15 % slower) and jams become more likely (up to twice as often). One magazine or a short belt does not do it; several in a row do. Fire in bursts and let it cool. The Lewis gun's aluminium radiator cools its barrel faster than the BAR's.<br><br>`);
  sec.push(H('The Thompson drum') +
    `The ${'<a href="handbook://item-modernarsenal:attachment-drum50">Thompson 50-Round Drum</a>'} is the Type L drum magazine of the ${gunLink('thompson', 'Thompson')}: 50 rounds instead of the 20 of the stick magazine. Craft it from four steel ingots and a steel firing mechanism and fit it in the magazine slot at the Gunsmith Bench (it fits no other gun). It is heavy and slow: a reload takes half as long again, because the drum slides out of the receiver sideways and the next one has to be slid in with the bolt held back, and the gun comes up to the shoulder a little slower.<br><br>`);
  return sec.join('');
}
const HEAVY_PAGE = '30-modernarsenal-heavy.json';
function lang() {
  return {
    'handbook-heavy-title': 'Modern Arsenal 23: Machine guns',
    'handbook-heavy-text': handbook(),
    'item-attachment-drum50': 'Thompson 50-Round Drum',
    'itemdesc-attachment-drum50': 'Type L drum magazine for the Thompson: 50 rounds instead of 20, but slower to reload and a little slower to aim. Install at a Gunsmith Bench.',
    'admin-sec-heavy': 'Machine guns: bipods and barrel heat',
    'soundtest-t-bipods': 'Bipods',
    'soundtest-h-bipods': 'Crouch behind a one-block wall (or stand at a chest-high ledge) with the M249, the BAR or the Lewis gun and aim over it: the legs fold out with a click-thunk. Move or stop aiming to fold them.',
  };
}

// ---------------------------------------------------------------- the Thompson 50-round drum (Type L)
// 20-round stick x2.5 = 50; reloads take 1.5x as long (wind the spring, slide the drum in sideways with the bolt back); a loaded drum
// weighs about 2.2 kg against 0.6 kg for a stick, so the gun comes up a little slower. It replaces the stick magazine of the model.
const ATT = {
  drum50: { slot: 'magazine', compatible: ['smg'], compatibleGuns: ['thompson'], magMult: 2.5, reloadMult: 1.5, adsTimeMult: 1.1, hideGunElements: ['mag', 'mag_base', 'mag_rib'] },
};
/** gen.js hook: the drum's grid recipe (steel tier: four steel ingots around a steel mechanism, the spring and winding gear). */
function recipes({ G, INGOT, part, out, STEEL }) {
  G('attachment-drum50', '_S_,SMS,_S_', { S: INGOT('steel'), M: part('mechanism', STEEL) }, out('attachment-drum50'));
}

module.exports = { BIPOD, LMG, ATT, patchGun, vmBipod, bipodOf, heatOf, lang, recipes };

if (require.main === module) {
  const NL = String.fromCharCode(10);
  fs.writeFileSync(path.join(A, 'config/handbook', HEAVY_PAGE),
    JSON.stringify({ pageCode: 'modernarsenal-heavy', title: `${D}:handbook-heavy-title`, text: `${D}:handbook-heavy-text` }, null, 2) + NL);
  const L = lang();
  fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-v052-heavy.json'), JSON.stringify(L, null, 2) + NL);
  console.log('v052-heavy: handbook page ' + HEAVY_PAGE + ', ' + Object.keys(L).length + ' lang keys');
  for (const id of Object.keys(BIPOD)) console.log('  bipod ' + id, JSON.stringify(bipodOf(id).spec));
}
