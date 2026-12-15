#!/usr/bin/env node
// v053-mp40: in-game check of the MP40 (AutoShot). Both first-person arm styles (gloved, native with a long shirt; native bare arms
// for the hip / ADS / reload): hip, ADS at the horizon and at the wall scene's target, sprint, kick, fire with the cocking handle
// running (afterMs), a live reload from partial and one from empty (real reload key), frozen keyframes of the clips (empty reload,
// tactical reload, unjam, per-shot handle, inspect). Gloved only: lighting scenes, third person front / side / back at hip and ADS,
// hotbar icon, the gun and the rusted gun dropped, leaning on a wall, the rusted gun in hand.
// Usage: node tools/shapepreview/autoshot/v053-mp40-shots.js <out.json> <shotsDir> [set]   set: all (default) | fp | world
//        powershell -File tools/shapepreview/autoshot/v053-mp40-run.ps1   (takes both client locks, runs, releases them)
// Env SHOT_FILTER=<regex> keeps only matching shot names.
'use strict';
const fs = require('fs');
const [outFile, shotsDir, set = 'all'] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v053-mp40-shots.js <out.json> <shotsDir> [all|fp|world]'); process.exit(2); }

const ID = 'mp40', MAG = 32, RELOAD = 2.5;
const OUTFITS = {
  shirt: ['wear UpperBodyOver none', 'wear Hand none', 'wear Arm none', 'wear UpperBody game:clothes-upperbody-hunter-shirt', 'skin skin4'],
  bare: ['wear UpperBody none', 'wear UpperBodyOver none', 'wear Hand none', 'wear Arm none', 'skin skin5'],
};
const count = ['count modernarsenal:ammo-9mm'];
const shots = [];
let style = null, outfit = null, first = true;
const add = (st, of, s) => {
  const cmds = [];
  if (first) { cmds.push('/gamemode survival', 'clear', 'stack modernarsenal:ammo-9mm 64 1'); first = false; }
  if (st && style !== st) { cmds.push('cfg FpArmsStyle ' + st); style = st; }
  if (of && outfit !== of) { cmds.push(...OUTFITS[of], 'stack modernarsenal:ammo-9mm 64 1'); outfit = of; }   // restock: round 1's bare-arm shots ran with 0 reserve
  if (cmds.length) { s.cmds = cmds.concat(s.cmds || []); s.waitMs = Math.max(s.waitMs || 0, 2500); }
  shots.push({ scene: 'day', gun: ID, ammo: MAG, ...s, name: (st ? st + '_' : '') + s.name });
};

if (set === 'all' || set === 'fp') {
  for (const [st, of] of [['gloved', 'shirt'], ['native', 'shirt'], ['native', 'bare']]) {
    const full = of === 'shirt';
    const p = of === 'bare' ? 'bare_' : '';
    add(st, of, { name: p + '00hip', settle: 1.0 });
    add(st, of, { name: p + '00ads', ads: true, settle: 1.0 });
    add(st, of, { name: p + '00ads_target', scene: 'wall', ads: true, settle: 1.0 });
    if (full) {
      add(st, of, { name: '00sprint', sprint: true, settle: 0.9 });
      add(st, of, { name: '00kick', kick: 1.0, settle: 0.3 });
      add(st, of, { name: '01fire', fire: 4, settle: 0.6, afterMs: [40, 80, 160, 300] });
      add(st, of, { name: '01fire_ads', ads: true, fire: 3, settle: 1.0, afterMs: [40, 90, 200] });
      add(st, of, { name: '02partial', reloadKey: 'tap', settle: 0.3, seq: { frames: 12, everyMs: 230 }, waitMs2: 600, post: count });
      add(st, of, { name: '04last', ammo: 1, fire: 1, settle: 1.0, afterMs: [100, 250] });
      add(st, of, { name: '05empty', ammo: 1, reloadKey: 'tap', settle: 0.5, seq: { frames: 14, everyMs: 230 }, waitMs2: 1500, post: count });
      add(st, of, { name: '06fireafter', ammo: 1, fire: 1, settle: 0.5, afterMs: [150] });
    }
    const T = [0.08, 0.2, 0.3, 0.42, 0.52, 0.62, 0.7, 0.76, 0.8, 0.86, 0.95];
    add(st, of, { name: p + 'k_rle', ammo: 0, clip: 'reloadEmpty', clipSeconds: RELOAD, clipT: full ? T : [0.3, 0.56, 0.78], settle: 0.6 });
    if (full) {
      add(st, of, { name: 'k_rlt', clip: 'reloadTactical', clipSeconds: RELOAD * 0.8, clipT: [0.12, 0.3, 0.5, 0.65, 0.75, 0.9], settle: 0.6 });
      // the clip by NAME: viewmodel.json also has a generic clip called "unjam", and AutoShot plays a clip with that name before it
      // looks up the role, so clip: 'unjam' showed the generic clip, not the MP40's (rounds 1-3). In play the role resolves to mp40-unjam.
      add(st, of, { name: 'k_unjam', clip: 'mp40-unjam', clipSeconds: 1.0, clipT: [0.2, 0.3, 0.42, 0.5, 0.62, 0.8], settle: 0.6 });
      add(st, of, { name: 'k_unjamlive', clip: 'mp40-unjam', clipSeconds: 1.0, seq: { frames: 10, everyMs: 90 }, settle: 0.6 });
      add(st, of, { name: 'k_shot', clip: 'shot', clipSeconds: 0.12, clipT: [0.35, 0.7], settle: 0.6 });
      add(st, of, { name: 'k_inspect', clip: 'inspect', clipT: [0.08, 0.2, 0.32, 0.45, 0.58, 0.7, 0.82, 0.95], settle: 0.6 });
    }
  }
}
if (set === 'all' || set === 'world') {
  for (const sc of ['wall', 'shade', 'cave', 'dusk', 'night']) {
    add('gloved', 'shirt', { name: 'light_' + sc, scene: sc, settle: 0.8 });
    if (sc === 'night' || sc === 'cave') add('gloved', 'shirt', { name: 'light_' + sc + '_fire', scene: sc, fire: 2, settle: 0.6, afterMs: [40] });
  }
  add('gloved', 'shirt', { name: 'tpfront', scene: 'wall', cam: 'tpfront', tpDist: 2.4, settle: 1.0 });
  add('gloved', 'shirt', { name: 'tpfront_ads', scene: 'wall', cam: 'tpfront', tpDist: 2.4, ads: true, settle: 1.0 });
  add('gloved', 'shirt', { name: 'tpside', scene: 'wall', cam: 'tpside', tpDist: 2.2, settle: 1.0 });
  add('gloved', 'shirt', { name: 'tpside_ads', scene: 'wall', cam: 'tpside', tpDist: 2.2, ads: true, settle: 1.0 });
  add('gloved', 'shirt', { name: 'tpback', scene: 'wall', cam: 'tp', tpDist: 2.6, settle: 1.0 });
  add('gloved', 'shirt', { name: 'tpback_ads', scene: 'wall', cam: 'tp', tpDist: 2.6, ads: true, settle: 1.0 });
  add('gloved', 'shirt', { name: 'tpside_reload', scene: 'wall', cam: 'tpside', tpDist: 2.2, ammo: 0, cmds: ['stack modernarsenal:ammo-9mm 64 1'], reloadKey: 'tap', settle: 0.5, seq: { frames: 5, everyMs: 400 } });
  add(null, null, { name: 'hotbar', scene: 'wall', gun: undefined, ammo: undefined, hotbar: ['thompson', 'mp40', 'mp5', 'ump45', 'modernarsenal:rustedgun-mp40', 'lewis', 'smle'], hud: true, settle: 1.5 });
  add(null, null, { name: 'ground', scene: 'wall', gun: undefined, ammo: undefined, hotbar: [], pitch: 38, drop: true, dropGun: ID, dropDist: 2.6, hud: false, settle: 0.6 });
  add(null, null, { name: 'ground_rusted', scene: 'wall', gun: undefined, ammo: undefined, hotbar: [], pitch: 38, drop: true, dropGun: 'rustedgun-mp40', dropDist: 2.6, hud: false, settle: 0.6 });
  const OPEN = 'fill air -4 0 -6 4 4 -1', WALL = 'fill game:rock-granite -4 0 -3 4 3 -3';
  add(null, null, { name: 'wall_lean', gun: 'm4a1', ammo: 30, hud: false, cmds: [OPEN, WALL, 'lean -2 0 -3 south thompson', 'lean 0 0 -3 south mp40', 'lean 2 0 -3 south rusted:mp40'], waitMs: 1500, cam: 'tp', tpDist: 3.2, yaw: 180, pitch: 8, settle: 1.2 });
  add(null, null, { name: 'wall_lean_close', hud: false, hotbar: [], cam: 'fp', yaw: 180, pitch: 14, settle: 1.0 });
  add(null, null, { name: 'wall_clear', hud: false, cmds: [OPEN], waitMs: 400, settle: 0.4 });
  add('gloved', 'shirt', { name: 'rusted_hand', gun: undefined, ammo: undefined, item: 'modernarsenal:rustedgun-mp40', settle: 1.0 });
}
for (const s of shots) for (const k of Object.keys(s)) if (s[k] === undefined) delete s[k];
const flt = process.env.SHOT_FILTER ? new RegExp(process.env.SHOT_FILTER) : null;
if (flt) for (let i = shots.length - 1; i >= 0; i--) if (!flt.test(shots[i].name)) shots.splice(i, 1);
const list = {
  out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true, cam: 'fp' },
  shots,
};
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', shots.length, '->', outFile);
