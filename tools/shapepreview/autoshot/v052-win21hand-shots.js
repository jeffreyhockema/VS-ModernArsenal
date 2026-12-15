#!/usr/bin/env node
// v052-win21hand: in-game check of the support hand on the Winchester Model 21 (ModDB report: "the left hand clips a bit on the
// barrel") and the other guns whose forend top is close to the bore line: hip, hip looking down (the support hand from above, where
// the fingertips came out over the barrels), two walk-bob phases, ADS, sprint, a fired frame, inspect and the action / reload clips at
// a few phases (frozen keyframes, after LEAD throwaway captures: the arms cross-fade for 0.15 s).
// Usage: node tools/shapepreview/autoshot/v052-win21hand-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v052-win21hand-run.ps1 -Tag before|after   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-win21hand-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }
const MAG = { win21: 2, model70: 5, marlin336: 6, marlin39a: 19, smle: 10, garand: 8, r870: 4, spas12: 8 };
// [clip (role or name), seconds (the real duration), [t...]]
const CLIPS = {
  win21: [['break-open', 0.5, [0.3, 1]], ['shellInsert', 0.6, [0.2, 0.6]], ['break-close', 0.4, [0.3, 0.6]], ['inspect', 3.6, [0.3, 0.6]]],
  model70: [['m70-bolt-cycle', 1.1, [0.3, 0.7]], ['shellInsert', 0.75, [0.4]], ['inspect', 3.2, [0.3, 0.6]]],
  marlin336: [['lever-cycle-336', 0.6, [0.45]]],
  marlin39a: [['lever-cycle-39a', 0.45, [0.45]]],
  smle: [['inspect', 3.2, [0.3]]],
  garand: [['inspect', 3.2, [0.3]]],
  r870: [['pumpRack', 0.5, [0.4]]],
  spas12: [['pumpRack', 0.5, [0.4]]],
};
const FULL = new Set(['win21', 'model70']);   // the guns with the full set; the others: hip, hip down, ADS, sprint, one clip
const LEAD = 5;
const lead = ts => { const l = []; for (let i = LEAD; i >= 1; i--) l.push(Math.max(0, +(ts[0] - 0.01 * i - 0.001).toFixed(3))); return l.concat(ts); };
const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
for (const id of Object.keys(MAG)) {
  if (only && !only.has(id)) continue;
  const b = { gun: id, ammo: MAG[id] };
  shots.push(Object.assign({ name: id + '_a_hip', settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_a_hipdown', pitch: 30, settle: 1.0 }, b));
  if (FULL.has(id)) [0, 3.14].forEach((ph, i) => shots.push(Object.assign({ name: id + '_b_walk' + i, bob: [ph, 1.0], settle: 0.4 }, b)));
  shots.push(Object.assign({ name: id + '_c_ads', ads: true, settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_c_sprint', sprint: true, settle: 1.2 }, b));
  if (FULL.has(id)) shots.push(Object.assign({ name: id + '_e_fire', fire: 1, settle: 1.0 }, b));
  CLIPS[id].forEach(([clip, secs, ts], i) => shots.push(Object.assign({ name: id + '_d' + i + '_' + clip, clip, clipSeconds: secs, clipT: lead(ts), settle: 0.6 }, b)));
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 20, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: false }, shots };   // no HUD: the first-join tip and the hotbar covered the hands
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
