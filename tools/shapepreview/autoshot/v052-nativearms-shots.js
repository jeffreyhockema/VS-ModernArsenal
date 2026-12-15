// v052-nativearms: AutoShot shot list for the first-person arm styles (FpArmsStyle native / gloved, docs/reports/v052-nativearms.md).
// Usage: node v052-nativearms-shots.js <out.json> <shotsDir> [set]   set: all (default) | sweep | outfits | extra
//   sweep:   both styles, a long-sleeved shirt: every gun at hip and ADS, a reload frame per category
//   outfits: both styles, bare arms (no shirt), long shirt, short shirt + gloves: M4A1 hip / reload, M1911, R870 shell, grenade cook
//   skincheck: bare arms in skin5 (pale) and skin8 (dark): native next to the vanilla first-person hand (KeepFpHands) and the
//            character in third person, same scene and light (is the native arm the character's real skin?)
//   extra:   native only: sprint, grenade throw, flashbang, bipod (crouched behind a wall), tripod gunner, cave light, live switching
// Env SHOT_FILTER=<regex> keeps only matching shot names.
'use strict';
const fs = require('fs'), path = require('path');
const [out, dir, set = 'all'] = process.argv.slice(2);
if (!out || !dir) { console.error('usage: v052-nativearms-shots.js <out.json> <shotsDir> [all|sweep|outfits|skincheck|extra]'); process.exit(2); }
const GUNS = { m1911: 'pistol', m9: 'pistol', deagle: 'pistol', sw27: 'pistol', mp5: 'smg', ump45: 'smg', thompson: 'smg',
  m4a1: 'rifle', ak47: 'rifle', scarh: 'rifle', garand: 'rifle', smle: 'rifle', model70: 'rifle', marlin39a: 'lever', marlin336: 'lever',
  r870: 'shotgun', spas12: 'shotgun', win21: 'shotgun', m40a3: 'sniper', barrett: 'sniper', m249: 'lmg', bar: 'lmg', lewis: 'lmg',
  m79: 'launcher', rpg7: 'launcher' };
const RELOAD = { m1911: ['reloadEmpty', 1.6], mp5: ['reloadEmpty', 2.2], m4a1: ['reloadEmpty', 2.4], marlin336: ['shellInsert', 0.55],
  r870: ['shellInsert', 0.55], win21: ['reloadEmpty', 2.4], barrett: ['reloadEmpty', 3.2], m249: ['reloadEmpty', 5.5], rpg7: ['reloadEmpty', 3.2], sw27: ['reloadEject', 1.0] };
const OUTFITS = {
  bare: ['wear UpperBody none', 'wear UpperBodyOver none', 'wear Hand none', 'wear Arm none', 'skin skin5'],
  shirt: ['wear UpperBodyOver none', 'wear Hand none', 'wear Arm none', 'wear UpperBody game:clothes-upperbody-hunter-shirt', 'skin skin4'],
  shortgloves: ['wear UpperBodyOver none', 'wear Arm none', 'wear UpperBody game:clothes-upperbody-commoner-shirt', 'wear Hand game:clothes-hand-hunter-gloves', 'skin skin14'],
};
const shots = [];
let style = null, outfit = null;
const add = (set0, st, of, s) => {
  if (set !== 'all' && set !== set0) return;
  const cmds = [];
  if (style !== st) { cmds.push('cfg FpArmsStyle ' + st); style = st; }
  if (outfit !== of) { cmds.push(...OUTFITS[of]); outfit = of; }
  if (cmds.length) { s.cmds = cmds.concat(s.cmds || []); s.waitMs = Math.max(s.waitMs || 0, 2500); }
  shots.push({ scene: 'day', ...s, name: st + '_' + s.name });
};
for (const st of ['gloved', 'native']) {
  for (const [g, cat] of Object.entries(GUNS)) {
    add('sweep', st, 'shirt', { gun: g, name: `sweep_${g}_hip` });
    add('sweep', st, 'shirt', { gun: g, name: `sweep_${g}_ads`, ads: true, settle: 0.9 });
    if (RELOAD[g]) add('sweep', st, 'shirt', { gun: g, name: `sweep_${g}_rl`, ammo: 0, clip: RELOAD[g][0], clipSeconds: RELOAD[g][1], clipT: [0.3, 0.56, 0.8] });
  }
  for (const of of ['bare', 'shirt', 'shortgloves']) {
    add('outfits', st, of, { gun: 'm4a1', name: `${of}_m4a1_hip` });
    add('outfits', st, of, { gun: 'm4a1', name: `${of}_m4a1_rl`, ammo: 0, clip: 'reloadEmpty', clipSeconds: 2.4, clipT: [0.3, 0.56] });
    add('outfits', st, of, { gun: 'm1911', name: `${of}_m1911_hip` });
    add('outfits', st, of, { gun: 'r870', name: `${of}_r870_shell`, ammo: 2, clip: 'shellInsert', clipSeconds: 0.55, clipT: [0.5] });
    add('outfits', st, of, { name: `${of}_grenade_cook`, cmds: ['item modernarsenal:grenade-frag'], waitMs: 1500, clip: 'grenade-cook', clipSeconds: 0.8, clipT: [0.42, 0.78] });
  }
}
// native only: the rest of the categories and situations
const WALL = 'fill game:rock-granite -1 0 -1 1 0 -1', CLEAR = 'fill air -2 0 -3 2 2 -1';
add('extra', 'native', 'bare', { gun: 'm4a1', name: 'x_m4a1_sprint', sprint: true, settle: 0.9 });
add('extra', 'native', 'bare', { gun: 'm1911', name: 'x_m1911_sprint', sprint: true, settle: 0.9 });
add('extra', 'native', 'bare', { gun: 'm4a1', name: 'x_m4a1_inspect', clip: 'inspect', clipT: [0.2, 0.4, 0.6, 0.78] });
add('extra', 'native', 'bare', { gun: 'm4a1', name: 'x_m4a1_foregrip', att: ['foregrip', 'reddot'], ads: true, settle: 1.0 });
add('extra', 'native', 'bare', { name: 'x_grenade_hip', cmds: ['item modernarsenal:grenade-frag'], waitMs: 1500, settle: 1.2 });
add('extra', 'native', 'bare', { name: 'x_grenade_throw', clip: 'grenade-throw', clipSeconds: 0.62, clipT: [0.1, 0.28, 0.6] });
add('extra', 'native', 'bare', { name: 'x_flash_hip', cmds: ['item modernarsenal:grenade-flash'], waitMs: 1500, settle: 1.2 });
add('extra', 'native', 'shirt', { gun: 'm249', name: 'x_m249_bipod', ammo: 95, ads: true, sneak: true, crouch: true, cmds: [CLEAR, WALL], waitMs: 600, settle: 1.4 });
add('extra', 'native', 'shirt', { gun: 'lewis', name: 'x_lewis_bipod', ammo: 40, ads: true, sneak: true, crouch: true, settle: 1.4, post: [CLEAR] });
add('extra', 'native', 'shirt', { name: 'x_tripod_fp', hotbar: [], cmds: ['/matripod emplaced man'], waitMs: 3500, cam: 'fp', settle: 1.2 });
add('extra', 'native', 'shirt', { name: 'x_tripod_ads', cam: 'fp', ads: true, settle: 1.2, post: ['/matripod leave'] });
add('extra', 'native', 'shirt', { gun: 'm4a1', scene: 'cave', name: 'x_cave_m4a1', waitMs: 1500 });
// live switching: the same held gun, no re-equip, style flipped by the setting only
add('extra', 'native', 'shirt', { gun: 'ak47', name: 'x_live_a_native' });
add('extra', 'gloved', 'shirt', { gun: 'ak47', name: 'x_live_b_gloved', waitMs: 300 });
add('extra', 'native', 'shirt', { gun: 'ak47', name: 'x_live_c_native', waitMs: 300 });

// skin check: the native arm against the vanilla hand and the third-person body of the same character
for (const sk of ['skin5', 'skin8']) {
  OUTFITS['bare_' + sk] = OUTFITS.bare.slice(0, -1).concat('skin ' + sk);
  add('skincheck', 'native', 'bare_' + sk, { gun: 'm4a1', name: 'skin_' + sk + '_native_hip' });
  add('skincheck', 'native', 'bare_' + sk, { gun: 'm4a1', name: 'skin_' + sk + '_native_tpside', cam: 'tpside', tpDist: 1.6, pitch: 0 });
  add('skincheck', 'native', 'bare_' + sk, { gun: 'm4a1', name: 'skin_' + sk + '_vanilla_hip', cmds: ['cfg KeepFpHands true'], waitMs: 800, post: ['cfg KeepFpHands false'] });
  add('skincheck', 'native', 'bare_' + sk, { name: 'skin_' + sk + '_vanilla_empty', hotbar: [], cmds: ['cfg KeepFpHands true'], waitMs: 1200, post: ['cfg KeepFpHands false'] });
}
const flt = process.env.SHOT_FILTER ? new RegExp(process.env.SHOT_FILTER) : null;
const list = { out: path.resolve(dir), width: 1600, height: 900, startDelay: 12, timeoutMinutes: 45,
  defaults: { yaw: 180, pitch: 0, settle: 0.7, hud: false, cam: 'fp' }, shots: flt ? shots.filter(s => flt.test(s.name)) : shots };
fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true });
fs.writeFileSync(out, JSON.stringify(list, null, 1));
console.log(list.shots.length + ' shots -> ' + out);
