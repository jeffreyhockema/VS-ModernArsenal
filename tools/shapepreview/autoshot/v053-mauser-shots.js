#!/usr/bin/env node
// v053-mauser: in-game check of the Mauser Kar98k (7.92x57mm, stripper clip), its S84/98 bayonet and the SMLE's Pattern 1907 bayonet
// (AutoShot). Kar98k: hip / ADS (horizon and the wall target) / sprint in both first-person arm styles, fire with the bolt cycle, a
// partial and an empty reload with the real reload key (captured live), frozen keyframes of the new clips, inspect, unjam, the lighting
// scenes, third person (back / side / front, hip and ADS), the dropped gun, the gun leaning on a wall, the rusted variant in the hand.
// Bayonets: fitted (first and third person), the stab (first person, third person side / front, into a target dummy).
// Survival mode with real 7.92x57 stacks, so the rounds taken per clip show in the log ("count" commands).
// Usage: node tools/shapepreview/autoshot/v053-mauser-shots.js <out.json> <shotsDir> [set]   set: all (default) | k98 | bayonet | tp | world
//        powershell -File tools/shapepreview/autoshot/v053-mauser-run.ps1   (takes the locks, runs, releases them)
// Env SHOT_FILTER=<regex> keeps only matching shot names.
'use strict';
const fs = require('fs');
const [outFile, shotsDir, set = 'all'] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v053-mauser-shots.js <out.json> <shotsDir> [all|k98|bayonet|tp|world]'); process.exit(2); }
const shots = [];
const add = (set0, s) => { if (set === 'all' || set === set0) shots.push(s); };
const count = ['count modernarsenal:ammo-792x57', 'count modernarsenal:casing-792x57'];
const id = 'kar98k', mag = 5;
const style = (st) => ['cfg FpArmsStyle ' + st];

// ---- Kar98k first person (both arm styles)
add('k98', { name: 'k_00hip_native', gun: id, ammo: mag, cmds: ['/gamemode survival', 'clear', 'stack modernarsenal:ammo-792x57 30 1', ...style('native')], waitMs: 2500, settle: 1.0, post: count });
add('k98', { name: 'k_00ads_native', gun: id, ammo: mag, ads: true, settle: 1.0 });
add('k98', { name: 'k_00ads_target_native', gun: id, ammo: mag, scene: 'wall', ads: true, settle: 1.0 });
add('k98', { name: 'k_00sprint_native', gun: id, ammo: mag, sprint: true, settle: 0.9 });
add('k98', { name: 'k_00hip_gloved', gun: id, ammo: mag, cmds: style('gloved'), waitMs: 2500, settle: 1.0 });
add('k98', { name: 'k_00ads_gloved', gun: id, ammo: mag, ads: true, settle: 1.0 });
add('k98', { name: 'k_00sprint_gloved', gun: id, ammo: mag, sprint: true, settle: 0.9 });
add('k98', { name: 'k_01fire0', gun: id, ammo: mag, cmds: style('native'), waitMs: 2500, fire: 1, settle: 0.9, afterMs: [150, 350, 550, 750, 950] });
add('k98', { name: 'k_01fire1', gun: id, ammo: mag, fire: 1, settle: 0.9, afterMs: [150, 450] });
// partial reload after 2 shots: open 0.3 + one clip (the 3 the magazine has room for) 1.2 + close 0.35 = 1.85 s
add('k98', { name: 'k_02partial', gun: id, ammo: mag, reloadKey: 'tap', settle: 0.3, seq: { frames: 10, everyMs: 200 }, waitMs2: 600, post: count });
add('k98', { name: 'k_03fireagain', gun: id, ammo: mag, fire: 1, settle: 0.8, afterMs: [150] });
add('k98', { name: 'k_04last', gun: id, ammo: 1, settle: 1.0, fire: 1, afterMs: [100, 250] });
add('k98', { name: 'k_05empty', gun: id, ammo: 1, reloadKey: 'tap', settle: 0.5, seq: { frames: 11, everyMs: 180 }, waitMs2: 1200, post: count });
add('k98', { name: 'k_06fireafter', gun: id, ammo: 1, fire: 1, settle: 0.5, afterMs: [150] });
// round 2: the hands blend 0.15 s into a clip (ArmsRig), so the first clipT frame after the clip starts shows them on the way: t 0.01 takes that
for (const [clip, secs, ts] of [['k98-bolt-cycle', 1.0, [0.01, 0.17, 0.2, 0.22, 0.3, 0.45, 0.62, 0.7, 0.8]], ['k98-bolt-open', 0.3, [0.01, 0.3, 0.5, 1]],
  ['k98-clip-insert', 1.2, [0.01, 0.08, 0.24, 0.45, 0.68, 0.8, 0.95]], ['k98-bolt-close', 0.35, [0.01, 0.3, 0.55, 0.6]], ['inspect', 2.0, [0.3, 0.6, 0.8]], ['unjam', 1.2, [0.2, 0.38, 0.6]]])
  add('k98', { name: 'k_k_' + clip, gun: id, ammo: mag, clip, clipSeconds: secs, clipT: ts, settle: 0.6 });
add('k98', { name: 'k_k_clip_gloved', gun: id, ammo: mag, cmds: style('gloved'), waitMs: 2500, clip: 'k98-clip-insert', clipSeconds: 1.2, clipT: [0.24, 0.45, 0.8], settle: 0.6, post: style('native') });
// lighting
for (const sc of ['dusk', 'cave']) add('k98', { name: 'k_light_' + sc, gun: id, ammo: mag, scene: sc, waitMs: 1500, settle: 1.0 });
add('k98', { name: 'k_light_cave_ads', gun: id, ammo: mag, scene: 'cave', ads: true, settle: 1.0 });

// ---- third person
for (const [cam, d] of [['tp', 2.4], ['tpside', 2.6], ['tpfront', 2.8]]) {
  add('tp', { name: 'k_tp_' + cam, gun: id, ammo: mag, cam, tpDist: d, hud: false, settle: 1.0 });
  add('tp', { name: 'k_tp_' + cam + '_ads', gun: id, ammo: mag, cam, tpDist: d, ads: true, hud: false, settle: 1.0 });
}
add('tp', { name: 'k_tp_reload', gun: id, ammo: 1, cam: 'tpside', tpDist: 2.6, hud: false, reloadKey: 'tap', settle: 0.4, seq: { frames: 6, everyMs: 300 } });

// ---- world: hotbar icon (HUD), dropped, leaning on a wall, the rusted gun
const OPEN = 'fill air -4 0 -5 4 4 -1', WALL = 'fill game:rock-granite -3 0 -3 3 3 -3';
add('world', { name: 'k_hotbar', gun: id, ammo: mag, hud: true, pitch: 30, settle: 0.8 });
add('world', { scene: 'wall', name: 'k_ground', hotbar: [], pitch: 38, drop: true, dropGun: id, dropDist: 3.2, hud: false, settle: 0.6 });
add('world', { name: 'k_lean', hud: false, hotbar: [], cmds: [OPEN, WALL, 'lean -1 0 -3 south kar98k', 'lean 1 0 -3 south smle', 'lean 0 0 -3 south rusted:kar98k'], waitMs: 1200, cam: 'fp', yaw: 180, pitch: 12, settle: 1.2, post: [OPEN] });
add('world', { name: 'k_rusted_hand', hotbar: [], cmds: ['item modernarsenal:rustedgun-kar98k'], waitMs: 1500, hud: true, settle: 1.0 });
add('world', { name: 'k_rusted_tp', hotbar: [], cam: 'tpside', tpDist: 2.4, hud: false, settle: 0.8 });

// ---- bayonets: S84/98 on the Kar98k, Pattern 1907 on the SMLE
for (const [g, a] of [['kar98k', 'bayonet-s8498'], ['smle', 'bayonet-p1907']]) {
  add('bayonet', { name: `b_${g}_hip`, gun: g, att: [a], ammo: 5, hud: true, waitMs: 300 });
  add('bayonet', { name: `b_${g}_ads`, gun: g, att: [a], ammo: 5, ads: true, hud: true, settle: 1.0 });
  add('bayonet', { name: `b_${g}_thrust_fp`, gun: g, att: [a], ammo: 5, bayonet: true, seq: { frames: 8, everyMs: 60 }, settle: 1.0 });
  add('bayonet', { name: `b_${g}_thrust_tpside`, gun: g, att: [a], ammo: 5, cam: 'tpside', tpDist: 2.6, hud: false, bayonet: true, seq: { frames: 8, everyMs: 70 }, settle: 1.0 });
  add('bayonet', { name: `b_${g}_thrust_tpfront`, gun: g, att: [a], ammo: 5, cam: 'tpfront', tpDist: 2.8, hud: false, bayonet: true, seq: { frames: 6, everyMs: 90 }, settle: 1.0 });
  add('bayonet', { name: `b_${g}_tp_hold`, gun: g, att: [a], ammo: 5, cam: 'tpside', tpDist: 2.4, hud: false });
  add('bayonet', { name: `b_${g}_dummy`, gun: g, att: [a], ammo: 5, hud: true, cmds: ['gore clear', 'spawn modernarsenal:targetdummy 2.4 inert'], waitMs: 1200, aimAt: 'chest', aimEntity: 'modernarsenal:targetdummy', bayonet: true, seq: { frames: 6, everyMs: 80 } });
}

const flt = process.env.SHOT_FILTER ? new RegExp(process.env.SHOT_FILTER) : null;
const list = {
  out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true, cam: 'fp' },
  shots: flt ? shots.filter((s) => flt.test(s.name)) : shots,
};
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', list.shots.length, '->', outFile);
