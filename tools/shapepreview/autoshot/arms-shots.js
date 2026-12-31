#!/usr/bin/env node
// Shot list for the first-person ARMS checks (docs/reports/fp-arms.md) for the in-game AutoShot harness.
// Usage: node tools/shapepreview/autoshot/arms-shots.js <out.json> <shotsDir> [round] [gun,gun,...]
//   Every gun at hip / ADS / sprint, reload keyframe strips (magazine carried by the hand), shotgun shell feeding, the bolt cycle,
//   the pistol slide rack, inspect, fire mode, unjam, attachments (foregrip), with 3 outfits (no clothes = field jacket default,
//   a long-sleeved shirt, a short-sleeved shirt + another skin tone). Outfits are set with /mashot wear / skin.
//   Env SHOT_FILTER=<regex> keeps only matching shot names.
'use strict';
const fs = require('fs'), path = require('path');
const GUNS = { m1911: 'pistol', m9: 'pistol', deagle: 'pistol', mp5: 'smg', ump45: 'smg', m4a1: 'rifle', ak47: 'rifle', scarh: 'rifle',
  r870: 'shotgun', spas12: 'shotgun', m40a3: 'sniper', barrett: 'sniper', m249: 'lmg', rpg7: 'launcher',
  marlin39a: 'rifle', marlin336: 'rifle', model70: 'rifle', garand: 'rifle', bar: 'lmg', lewis: 'lmg', smle: 'rifle', thompson: 'smg', ppsh: 'smg', mp40: 'smg', win21: 'shotgun', sw27: 'pistol', sawnoff: 'shotgun', tt33: 'pistol', mg42: 'lmg', mosin: 'rifle', svd: 'sniper', kar98k: 'rifle' };   // v06g-gunpack; 0.600 pre.1: ppsh
const RELOAD_S = { pistol: 1.6, smg: 2.2, rifle: 2.4, shotgun: 0.55, sniper: 3.2, lmg: 5.5, launcher: 3.2 };
const STRIP = [0.08, 0.16, 0.24, 0.32, 0.4, 0.48, 0.56, 0.62, 0.7, 0.78, 0.82, 0.86, 0.92];
const OUTFITS = {
  field: ['wear 2 none', 'wear 11 none', 'skin skin4'],
  hunter: ['wear 11 none', 'wear 2 game:clothes-upperbody-hunter-shirt', 'skin skin4'],
  short: ['wear 11 none', 'wear 2 game:clothes-upperbody-commoner-shirt', 'skin skin14'],
};

const [outFile, shotsDir, round = 'r1', only] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: arms-shots.js <out.json> <shotsDir> [round] [gun,...]'); process.exit(2); }
const ids = only ? only.split(',') : Object.keys(GUNS);
const shots = [];
const add = s => shots.push(s);
let outfit = null;
const dress = (name, s) => { if (outfit !== name) { s.cmds = (s.cmds || []).concat(OUTFITS[name]); s.waitMs = 1500; outfit = name; } return s; };

// ---- default outfit (field jacket): every gun, hip / ads / sprint + strips
for (const id of ids) {
  const cat = GUNS[id], base = { gun: id, scene: 'day' };
  add(dress('field', { ...base, name: `${id}_hip` }));
  add({ ...base, name: `${id}_ads`, ads: true, settle: 0.9 });
  add({ ...base, name: `${id}_sprint`, sprint: true, settle: 0.9 });
  if (cat === 'shotgun') {
    add({ ...base, name: `${id}_shell`, ammo: 2, clip: 'shellInsert', clipSeconds: RELOAD_S.shotgun, clipT: [0.05, 0.25, 0.4, 0.5, 0.6, 0.75, 0.9] });
    add({ ...base, name: `${id}_rack`, ammo: 0, clip: 'pumpRack', clipSeconds: 0.6, clipT: [0.2, 0.4, 0.6] });
    if (id === 'r870') add({ ...base, name: `${id}_cycle`, clip: 'cycle', clipSeconds: 0.75, clipT: [0.3, 0.45, 0.6] });
  } else add({ ...base, name: `${id}_rle`, ammo: 0, clip: 'reloadEmpty', clipSeconds: RELOAD_S[cat], clipT: STRIP });
  if (id === 'm40a3') add({ ...base, name: `${id}_cycle`, clip: 'cycle', clipSeconds: 1.2, clipT: [0.2, 0.3, 0.42, 0.55, 0.66, 0.8] });
  if (['m4a1', 'm1911', 'ak47', 'm249'].includes(id)) add({ ...base, name: `${id}_rlt`, clip: 'reloadTactical', clipSeconds: RELOAD_S[cat] * 0.8, clipT: [0.2, 0.35, 0.5, 0.62, 0.72, 0.8] });
  if (['m4a1', 'm1911', 'r870', 'rpg7'].includes(id)) add({ ...base, name: `${id}_inspect`, clip: 'inspect', clipT: [0.2, 0.4, 0.6, 0.78] });
  if (['m4a1', 'ak47', 'm9'].includes(id)) add({ ...base, name: `${id}_unjam`, clip: 'unjam', clipSeconds: 1.0, clipT: [0.25, 0.36, 0.6] });
  if (id === 'm4a1') add({ ...base, name: `${id}_firemode`, clip: 'firemode', clipSeconds: 0.3, clipT: [0.4] });
  if (id === 'm4a1' || id === 'scarh') { add({ ...base, name: `${id}_foregrip_hip`, att: ['foregrip', 'reddot'] }); add({ ...base, name: `${id}_foregrip_ads`, att: ['foregrip', 'reddot'], ads: true, settle: 1.0 }); }
}
// ---- other outfits: a few guns
for (const o of ['hunter', 'short']) for (const id of ['m4a1', 'm1911', 'r870'].filter(g => ids.includes(g))) {
  add(dress(o, { gun: id, scene: 'day', name: `${o}_${id}_hip` }));
  add({ gun: id, scene: 'day', name: `${o}_${id}_rle`, ammo: 0, clip: GUNS[id] === 'shotgun' ? 'shellInsert' : 'reloadEmpty', clipSeconds: RELOAD_S[GUNS[id]], clipT: [0.3, 0.56] });
}
// ---- grenade view model: idle, sprint, cook (pin pull + wind-up), throw
add(dress('field', { scene: 'day', name: 'grenade_hip', cmds: ['item modernarsenal:grenade-frag'], waitMs: 1500, settle: 1.2 }));
add({ scene: 'day', name: 'grenade_sprint', sprint: true, settle: 0.9 });
add({ scene: 'day', name: 'grenade_cook', clip: 'grenade-cook', clipSeconds: 0.8, clipT: [0.1, 0.2, 0.3, 0.42, 0.52, 0.62, 0.78, 1.0] });
add({ scene: 'day', name: 'grenade_throw', clip: 'grenade-throw', clipSeconds: 0.62, clipT: [0.1, 0.2, 0.28, 0.4, 0.6] });
add({ scene: 'day', name: 'flash_hip', cmds: ['item modernarsenal:grenade-flash'], waitMs: 1500, settle: 1.2 });
// ---- lighting sanity (night / cave)
for (const sc of ['cave', 'night']) add(dress('field', { gun: 'm4a1', scene: sc, name: `light_${sc}_m4a1` }));

const flt = process.env.SHOT_FILTER ? new RegExp(process.env.SHOT_FILTER) : null;
const list = { out: path.resolve(shotsDir), width: 1600, height: 900, startDelay: 12, timeoutMinutes: 60,
  defaults: { yaw: 180, pitch: 0, settle: 0.7, hud: true, cam: 'fp' }, shots: flt ? shots.filter(s => flt.test(s.name)) : shots };
fs.mkdirSync(path.dirname(path.resolve(outFile)), { recursive: true });
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(`${list.shots.length} shots (${round}) -> ${outFile}`);
