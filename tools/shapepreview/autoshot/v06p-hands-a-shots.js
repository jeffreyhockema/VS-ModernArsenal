#!/usr/bin/env node
// v06p-hands-a: in-game check of the hands of the Marlin 39A, Marlin 336, Winchester Model 70 and Winchester Model 21: hip, ADS, sprint,
// every reload / cycle clip at several phases (frozen keyframes, with LEAD throwaway captures first: the arms cross-fade for 0.15 s, see
// v06g-polish.md), and third person (hold, aim, sprint, reload).
// Usage: node tools/shapepreview/autoshot/v06p-hands-a-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v06p-hands-a-run.ps1 -Tag before|after   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v06p-hands-a-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }
const MAG = { marlin39a: 19, marlin336: 6, model70: 5, win21: 2, r870: 6 };   // v06p-win21: r870 as the shotgun reference
// [clip (role or name), seconds (the real duration), [t...]]
const CLIPS = {
  marlin39a: [['lever-cycle-39a', 0.45, [0.15, 0.3, 0.45, 0.65, 0.85]], ['shellInsert', 0.4, [0.1, 0.3, 0.5, 0.7, 0.9]]],
  marlin336: [['lever-cycle-336', 0.6, [0.15, 0.3, 0.45, 0.65, 0.85]], ['shellInsert', 0.6, [0.1, 0.3, 0.5, 0.7, 0.9]]],
  model70: [['m70-bolt-cycle', 1.1, [0.2, 0.3, 0.45, 0.7, 0.85]], ['m70-bolt-open', 0.35, [0.3, 0.6, 1]], ['shellInsert', 0.75, [0.2, 0.4, 0.58, 0.85]], ['m70-bolt-close', 0.4, [0.2, 0.45, 0.8]]],
  r870: [['shell-insert', 0.6, [0.2, 0.45, 0.6, 0.85]], ['pump-rack', 0.5, [0.3, 0.6]]],
  win21: [['break-open', 0.5, [0.15, 0.3, 0.7, 1]], ['shellInsert', 0.6, [0.2, 0.45, 0.6, 0.85]], ['break-insert-l', 0.6, [0.3, 0.6]], ['break-close', 0.4, [0.3, 0.6]]],
};
const LEAD = 5;
const lead = ts => { const l = []; for (let i = LEAD; i >= 1; i--) l.push(Math.max(0, +(ts[0] - 0.01 * i - 0.001).toFixed(3))); return l.concat(ts); };
const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
for (const id of Object.keys(MAG)) {
  if (only && !only.has(id)) continue;
  const b = { gun: id, ammo: MAG[id] };
  shots.push(Object.assign({ name: id + '_a_hip', settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_b_ads', ads: true, settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_c_sprint', sprint: true, settle: 1.2 }, b));
  CLIPS[id].forEach(([clip, secs, ts], i) => shots.push(Object.assign({ name: id + '_d' + i + '_' + clip, clip, clipSeconds: secs, clipT: lead(ts), settle: 0.6 }, b)));
  for (const [n, pose, cam] of [['hold', 'hold', 'tpside'], ['aim', 'aim', 'tpside'], ['front', 'hold', 'tpfront'], ['sprint', 'sprint', 'tpside'], ['reload', 'reload', 'tpside']])
    shots.push(Object.assign({ name: id + '_t_' + n, cam, tpDist: 2.2, tpPose: pose, hud: false, settle: 1.2 }, b));
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 20, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
