#!/usr/bin/env node
// v053-54r: in-game check of the Mosin-Nagant M91/30 (stripper clip loading, spike bayonet) and the SVD Dragunov (integral PSO-1, AK-pattern
// magazine) in 7.62x54mmR (AutoShot). Per gun: hip, ADS on the horizon and at the wall scene's target, sprint, a shot with the cycle,
// a reload from partial and one from empty (real reload key, captured live), inspect, unjam, frozen keyframes of the gun's own clips,
// the lighting scenes (dusk, night, cave), third person back / front / side at hip and ADS, the gloved arm style (hip, ADS, a reload
// frame), the hotbar icons, the dropped gun, the gun leaning on a wall, the rusted variant in the hand; the Mosin also with the bayonet
// (hip, ADS, the thrust in first and third person). Survival mode with real 7.62x54R stacks, so the rounds taken per stripper clip / magazine
// and the recovered cases show in the log ("count" commands).
// Usage: node tools/shapepreview/autoshot/v053-54r-shots.js <out.json> <shotsDir> [gun,gun,...] [set]   set: all (default) | core | look
//        powershell -File tools/shapepreview/autoshot/v053-54r-run.ps1   (takes both client locks, runs, releases them)
// Env SHOT_FILTER=<regex> keeps only matching shot names.
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter, set = 'all'] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v053-54r-shots.js <out.json> <shotsDir> [gun,...] [all|core|look]'); process.exit(2); }

// mag, rounds to fire before the partial reload, live capture plans (frames, everyMs), afterMs captures of a shot
const G = {
  // empty reload: bolt open 0.3 s + 1 stripper clip 1.2 s + bolt close 0.35 s = 1.85 s; partial (after 2 shots): one clip
  mosin: { mag: 5, pre: 2, partial: [9, 230], empty: [10, 220], after: [150, 300, 450, 600, 800] },
  svd: { mag: 10, pre: 2, partial: [12, 230], empty: [14, 230], after: [60, 150, 300] },
};
const KEYFRAMES = {
  mosin: [['mosin-bolt-cycle', 0.8, [0.27, 0.45, 0.62]], ['mosin-bolt-open', 0.3, [0.5, 1]],
    ['mosin-charger-insert', 1.2, [0.08, 0.24, 0.45, 0.68, 0.8, 0.95]], ['mosin-bolt-close', 0.35, [0.3, 0.6]]],
  svd: [['reloadEmpty', 2.6, [0.15, 0.35, 0.55, 0.75, 0.9]], ['reloadTactical', 2.6, [0.2, 0.5, 0.8]]],
};
const only = filter && filter !== '-' ? new Set(filter.split(',')) : null;
const shots = [];
const count = ['count modernarsenal:ammo-762x54r', 'count modernarsenal:casing-762x54r'];
const OPEN = 'fill air -6 0 -6 6 4 -1';
// outfits as v052-nativearms-shots.js: bare arms (native style default) and a shirt sleeve
const BARE = ['wear UpperBody none', 'wear UpperBodyOver none', 'wear Hand none', 'wear Arm none', 'skin skin5'];
const SHIRT = ['wear UpperBodyOver none', 'wear Hand none', 'wear Arm none', 'wear UpperBody game:clothes-upperbody-hunter-shirt', 'skin skin4'];
let first = true;
const core = set === 'all' || set === 'core', look = set === 'all' || set === 'look';
for (const [id, g] of Object.entries(G)) {
  if (only && !only.has(id)) continue;
  const add = (s) => shots.push(Object.assign({ gun: id, ammo: g.mag }, s));
  const fire = (name, extra) => add(Object.assign({ name, fire: 1, settle: 0.4, afterMs: g.after }, extra || {}));
  add({ name: id + '_00hip', cmds: (first ? ['/gamemode survival', 'cfg FpArmsStyle native', ...BARE] : []).concat([OPEN, 'clear', 'stack modernarsenal:ammo-762x54r 40 1']), waitMs: first ? 2500 : 0, settle: 1.0, post: count });
  first = false;
  add({ name: id + '_00ads', ads: true, settle: 1.0 });
  add({ name: id + '_00ads_target', scene: 'wall', ads: true, settle: 1.0 });
  add({ name: id + '_00sprint', sprint: true, settle: 0.9 });
  if (core) {
    for (let i = 0; i < g.pre; i++) fire(id + '_01fire' + i, { settle: 0.9 });
    add({ name: id + '_02partial', reloadKey: 'tap', settle: 0.3, seq: { frames: g.partial[0], everyMs: g.partial[1] }, waitMs2: 600, post: count });
    fire(id + '_03fireagain', { settle: 0.8 });
    add({ name: id + '_04last', ammo: 1, settle: 1.0, fire: 1, afterMs: [100, 250] });
    add({ name: id + '_05empty', ammo: 1, reloadKey: 'tap', settle: 0.5, seq: { frames: g.empty[0], everyMs: g.empty[1] }, waitMs2: 1500, post: count });
    add({ name: id + '_06fireafter', ammo: 1, fire: 1, settle: 0.5, afterMs: [150] });
    add({ name: id + '_07inspect', clip: 'inspect', clipSeconds: 3.2, clipT: [0.2, 0.45, 0.7], settle: 0.6 });
    add({ name: id + '_08unjam', clip: 'unjam', clipSeconds: 1.6, clipT: [0.2, 0.4, 0.6, 0.8], settle: 0.6 });
    for (const [clip, secs, ts] of KEYFRAMES[id] || []) add({ name: id + '_k_' + clip, clip, clipSeconds: secs, clipT: ts, settle: 0.6 });
  }
  if (look) {
    for (const sc of ['dusk', 'night', 'cave']) add({ name: id + '_10' + sc, scene: sc, settle: 1.2 });
    for (const [cam, d] of [['tp', 2.6], ['tpfront', 2.6], ['tpside', 2.4]]) {
      add({ name: id + '_11' + cam + '_hip', cam, tpDist: d, hud: false, settle: 1.0 });
      add({ name: id + '_11' + cam + '_ads', cam, tpDist: d, hud: false, ads: true, settle: 1.0 });
    }
    // native arms in a shirt, then the gloved arm style (default above: native, bare arms)
    add({ name: id + '_12shirt_hip', cmds: SHIRT, waitMs: 2500, settle: 1.0 });
    add({ name: id + '_12shirt_reload', ammo: 0, clip: id === 'mosin' ? 'shellInsert' : 'reloadEmpty', clipSeconds: id === 'mosin' ? 1.2 : 2.6, clipT: [0.3, 0.6], settle: 0.6 });
    add({ name: id + '_12gloved_hip', cmds: ['cfg FpArmsStyle gloved'], waitMs: 2500, settle: 1.0 });
    add({ name: id + '_12gloved_ads', ads: true, settle: 1.0 });
    add({ name: id + '_12gloved_reload', ammo: 0, clip: id === 'mosin' ? 'shellInsert' : 'reloadEmpty', clipSeconds: id === 'mosin' ? 1.2 : 2.6, clipT: [0.3, 0.6], settle: 0.6 });
    add({ name: id + '_12gloved_sprint', sprint: true, settle: 0.9, post: ['cfg FpArmsStyle native', ...BARE] });
    // the gun in the world: on the ground, leaning on a wall, the rusted find in the hand
    shots.push({ name: id + '_13dropped', scene: 'wall', hotbar: [], pitch: 38, drop: true, dropGun: id, dropDist: 3.2, hud: false, settle: 0.8 });
    shots.push({ name: id + '_14lean', hud: false, hotbar: [], cmds: [OPEN, 'fill game:rock-granite -2 0 -3 2 3 -3', `lean 0 0 -3 south ${id}`, `lean 1 0 -3 south rusted:${id}`].concat(id === 'mosin' ? ['lean -1 0 -3 south mosin+bayonet-mosin'] : []), waitMs: 1200, cam: 'fp', yaw: 180, pitch: 14, settle: 1.2 });
    shots.push({ name: id + '_14lean_tp', hud: false, hotbar: [], cam: 'tp', tpDist: 3.2, yaw: 170, pitch: 10, settle: 1.0 });
    shots.push({ name: id + '_15rusted', item: 'modernarsenal:rustedgun-' + id, cmds: [OPEN], waitMs: 600, settle: 1.0 });
    shots.push({ name: id + '_15rusted_tp', item: 'modernarsenal:rustedgun-' + id, cam: 'tpside', tpDist: 2.4, hud: false, settle: 1.0 });
  }
  if (look && id === 'mosin') {
    const b = { att: ['bayonet-mosin'] };
    add({ ...b, name: 'mosin_20bayonet_hip', settle: 1.0 });
    add({ ...b, name: 'mosin_20bayonet_ads', ads: true, settle: 1.0 });
    add({ ...b, name: 'mosin_21stab_fp', bayonet: true, seq: { frames: 8, everyMs: 60 }, settle: 1.0 });
    add({ ...b, name: 'mosin_21stab_tpside', cam: 'tpside', tpDist: 2.8, hud: false, bayonet: true, seq: { frames: 8, everyMs: 70 }, settle: 1.0 });
    add({ ...b, name: 'mosin_22bayonet_tpside', cam: 'tpside', tpDist: 2.6, hud: false, settle: 1.0 });
    add({ ...b, name: 'mosin_22bayonet_tpfront', cam: 'tpfront', tpDist: 2.8, hud: false, settle: 1.0 });
  }
}
if (look && (!only || only.has('mosin') || only.has('svd'))) {
  shots.push({ name: 'z_hotbar', scene: 'day', hud: true, hotbar: ['mosin', 'svd', 'modernarsenal:attachment-bayonet-mosin', 'modernarsenal:rustedgun-mosin', 'modernarsenal:rustedgun-svd',
    'modernarsenal:ammo-762x54r', 'modernarsenal:casing-762x54r', 'modernarsenal:casedie-762x54r', 'modernarsenal:ammocorroded-762x54r'], settle: 1.0 });
}
const re = process.env.SHOT_FILTER ? new RegExp(process.env.SHOT_FILTER) : null;
const list = {
  out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 30,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true, cam: 'fp' },
  shots: shots.filter((s) => !re || re.test(s.name)),
};
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', list.shots.length, '->', outFile);
