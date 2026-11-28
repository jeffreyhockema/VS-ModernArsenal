#!/usr/bin/env node
// v051-hands: in-game check of the left (support) wrist of the Marlin 39A (the starting gun) and of the guns that share its forendL
// orientation (Marlin 336, Winchester Model 21, Winchester Model 70): hip idle, walking (bob phases), ADS, firing (fired frames),
// the lever / bolt cycle, the tube / gate / shell reload and the unjam clip at several phases (frozen keyframes, with LEAD throwaway
// captures first: the arms cross-fade for 0.15 s), plus a left-side close view of the hip hold.
// Usage: node tools/shapepreview/autoshot/v051-hands-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v051-hands-run.ps1 -Tag before|after   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v051-hands-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }
const MAG = { marlin39a: 19, marlin336: 6, win21: 2, model70: 5 };
// [clip (role or name), seconds (the real duration), [t...]]
const CLIPS = {
  marlin39a: [['lever-cycle-39a', 0.45, [0.15, 0.45, 0.85]], ['shellInsert', 0.4, [0.1, 0.5, 0.9]], ['unjam', 1.0, [0.2, 0.38, 0.6]]],
  marlin336: [['lever-cycle-336', 0.6, [0.15, 0.45, 0.85]], ['shellInsert', 0.6, [0.1, 0.5, 0.9]], ['unjam', 1.0, [0.2, 0.38, 0.6]]],
  win21: [['break-open', 0.5, [0.3, 1]], ['shellInsert', 0.6, [0.2, 0.6]], ['break-close', 0.4, [0.3, 0.6]]],
  model70: [['m70-bolt-cycle', 1.1, [0.3, 0.7]], ['shellInsert', 0.75, [0.4, 0.85]], ['unjam', 1.0, [0.2, 0.38, 0.6]]],
};
const LEAD = 5;
const lead = ts => { const l = []; for (let i = LEAD; i >= 1; i--) l.push(Math.max(0, +(ts[0] - 0.01 * i - 0.001).toFixed(3))); return l.concat(ts); };
const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
for (const id of Object.keys(MAG)) {
  if (only && !only.has(id)) continue;
  const b = { gun: id, ammo: MAG[id] };
  shots.push(Object.assign({ name: id + '_a_hip', settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_a_hipdown', pitch: 25, settle: 1.0 }, b));   // looking down: the support hand and wrist fill more of the frame
  [0, 1.57, 3.14, 4.71].forEach((ph, i) => shots.push(Object.assign({ name: id + '_b_walk' + i, bob: [ph, 1.0], settle: 0.4 }, b)));
  shots.push(Object.assign({ name: id + '_c_ads', ads: true, settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_c_sprint', sprint: true, settle: 1.2 }, b));
  shots.push(Object.assign({ name: id + '_e_fire', fire: 3, settle: 1.0 }, b));
  CLIPS[id].forEach(([clip, secs, ts], i) => shots.push(Object.assign({ name: id + '_d' + i + '_' + clip, clip, clipSeconds: secs, clipT: lead(ts), settle: 0.6 }, b)));
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 20, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
