#!/usr/bin/env node
// v052-303: in-game check of the Lee-Enfield SMLE (charger loading) and the Lewis gun in .303 British (AutoShot). Per gun: hip, ADS in
// daylight (horizon) and at the wall scene's target, fire with the bolt cycle captured, a reload from partial and one from empty
// (real reload key, captured live), then frozen keyframes of the new clips. Survival mode with real .303 stacks, so the server's case
// recovery and the rounds taken per charger show in the log ("count" commands).
// Usage: node tools/shapepreview/autoshot/v052-303-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v052-303-run.ps1   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-303-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }

// mag, rounds to fire before the partial reload, live capture plans (frames, everyMs), afterMs captures of a shot
const G = {
  // empty reload: bolt open 0.3 s + 2 chargers x 1.2 s + bolt close 0.35 s = 3.05 s; partial (after 3 shots): one charger
  smle: { mag: 10, pre: 3, partial: [9, 230], empty: [15, 220], after: [150, 300, 450, 600] },
  lewis: { mag: 47, pre: 2, partial: [12, 330], empty: [14, 330], after: [60, 200] },
};
const KEYFRAMES = {
  smle: [['smle-bolt-cycle', 0.8, [0.27, 0.45, 0.62]], ['smle-bolt-open', 0.3, [0.5, 1]],
    ['smle-charger-insert', 1.2, [0.08, 0.24, 0.45, 0.68, 0.8, 0.95]], ['smle-bolt-close', 0.35, [0.3, 0.6]]],
  lewis: [['lewis-pan-empty', 4.2, [0.16, 0.4, 0.6, 0.8]]],
};

const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
const count = ['count modernarsenal:ammo-303', 'count modernarsenal:casing-303'];
let first = true;
for (const [id, g] of Object.entries(G)) {
  if (only && !only.has(id)) continue;
  const fire = (name, extra) => shots.push(Object.assign({ name, gun: id, ammo: g.mag, fire: 1, settle: 0.4, afterMs: g.after }, extra || {}));
  shots.push({ name: id + '_00hip', gun: id, ammo: g.mag, cmds: (first ? ['/gamemode survival'] : []).concat(['clear', 'stack modernarsenal:ammo-303 40 1']), settle: 1.0, post: count });
  first = false;
  shots.push({ name: id + '_00ads', gun: id, ammo: g.mag, ads: true, settle: 1.0 });
  shots.push({ name: id + '_00ads_target', gun: id, ammo: g.mag, scene: 'wall', ads: true, settle: 1.0 });
  shots.push({ name: id + '_00sprint', gun: id, ammo: g.mag, sprint: true, settle: 0.9 });
  for (let i = 0; i < g.pre; i++) fire(id + '_01fire' + i, { settle: 0.9 });
  shots.push({ name: id + '_02partial', gun: id, ammo: g.mag, reloadKey: 'tap', settle: 0.3, seq: { frames: g.partial[0], everyMs: g.partial[1] }, waitMs2: 600, post: count });
  fire(id + '_03fireagain', { settle: 0.8 });
  shots.push({ name: id + '_04last', gun: id, ammo: 1, settle: 1.0, fire: 1, afterMs: [100, 250] });
  shots.push({ name: id + '_05empty', gun: id, ammo: 1, reloadKey: 'tap', settle: 0.5, seq: { frames: g.empty[0], everyMs: g.empty[1] }, waitMs2: 1500, post: count });
  shots.push({ name: id + '_06fireafter', gun: id, ammo: 1, fire: 1, settle: 0.5, afterMs: [150] });
  for (const [clip, secs, ts] of KEYFRAMES[id] || []) shots.push({ name: id + '_k_' + clip, gun: id, ammo: g.mag, clip, clipSeconds: secs, clipT: ts, settle: 0.6 });
}
const list = {
  out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true },
  shots,
};
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', shots.length, '->', outFile);
