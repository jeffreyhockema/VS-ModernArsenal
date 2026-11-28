#!/usr/bin/env node
// v051-hands3: in-game check of the per-pose hand anchors and the cheek-weld ADS: for every long gun hip, ADS and sprint; for the hunting
// rifles also the ADS-in sequence (real time, 10 frames, the stock tilt and the hand blend), the cycle clip at ADS and, for the Marlin 39A,
// the tube load at five phases (with LEAD throwaway captures first: the arms cross-fade), plus a sprint-in sequence on three guns.
// Usage: node tools/shapepreview/autoshot/v051-hands3-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v051-hands3-run.ps1 -Tag before|after   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v051-hands3-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }
const LONG = ['marlin39a', 'marlin336', 'model70', 'win21', 'garand', 'bar', 'thompson', 'mp5', 'ump45', 'm4a1', 'ak47', 'scarh', 'r870', 'spas12', 'm40a3', 'barrett', 'm249', 'm79'];
const HUNT = { marlin39a: 'lever-cycle-39a', marlin336: 'lever-cycle-336', model70: 'm70-bolt-cycle', win21: null, garand: null };
const AMMO = { win21: 2, m79: 1 };
const LEAD = 5;
const lead = ts => { const l = []; for (let i = LEAD; i >= 1; i--) l.push(Math.max(0, +(ts[0] - 0.01 * i - 0.001).toFixed(3))); return l.concat(ts); };
const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
// warm-up: the first-join tip covers the first captures of a run
shots.push({ name: 'zz_warmup', gun: 'm4a1', ammo: 4, settle: 6 });
for (const gun of LONG) {
  if (only && !only.has(gun)) continue;
  const b = { gun, ammo: AMMO[gun] || 4, att: [] };
  shots.push({ name: gun + '_a_hip', settle: 1.0, ...b });
  shots.push({ name: gun + '_c_ads', ads: true, settle: 1.2, ...b });
  shots.push({ name: gun + '_c_sprint', sprint: true, settle: 1.2, ...b });
  if (gun in HUNT) {
    shots.push({ name: gun + '_e_adsin', settle: 0.8, seq: { frames: 10, everyMs: 30, adsIn: true }, ...b });
    if (HUNT[gun]) shots.push({ name: gun + '_f_adscycle', ads: true, clip: HUNT[gun], clipSeconds: 0.6, clipT: lead([0.3, 0.6]), settle: 1.0, ...b });
  }
  if (gun === 'marlin39a') shots.push({ name: gun + '_g_tube', clip: 'shellInsert', clipSeconds: 0.9, clipT: lead([0.15, 0.3, 0.4, 0.5, 0.6]), settle: 0.6, ...b, ammo: 3 });
  if (['marlin39a', 'garand', 'm4a1'].includes(gun)) shots.push({ name: gun + '_h_sprintin', settle: 0.8, seq: { frames: 10, everyMs: 40, sprint: true }, ...b });
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 35, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
