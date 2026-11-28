#!/usr/bin/env node
// v051-hands2: in-game check of the left (support) wrist of every long gun whose support hand sits on a handguard / forend (the
// derive-anchors.js guardL guns) plus the Thompson, the M4A1 with the M203 and the Marlin 39A as the reference: hip, hip looking
// down, ADS, sprint and one action clip at two or three frozen phases (with LEAD throwaway captures first: the arms cross-fade).
// Usage: node tools/shapepreview/autoshot/v051-hands2-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v051-hands2-run.ps1 -Tag before|after   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v051-hands2-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }
// id: [ammo, attachments, [clip (role or name), seconds, [t...]]]
const GUNS = {
  mp5: [4, [], ['reloadTactical', 2.2, [0.3, 0.92]]],
  ump45: [4, [], ['reloadTactical', 2.2, [0.3, 0.92]]],
  m4a1: [4, [], ['reloadTactical', 2.2, [0.3, 0.92]]],
  m4a1gl: [4, ['m203'], ['glReload', 2.0, [0.5]]],
  ak47: [4, [], ['reloadTactical', 2.4, [0.3, 0.92]]],
  scarh: [4, [], ['reloadTactical', 2.4, [0.3, 0.92]]],
  r870: [4, [], ['pumpRack', 0.6, [0.36, 0.6]]],
  spas12: [4, [], ['pumpRack', 0.6, [0.36, 0.6]]],
  m40a3: [4, [], ['cycle', 1.2, [0.2, 0.45]]],
  barrett: [4, [], ['reloadTactical', 3.0, [0.04, 0.92]]],
  m249: [4, [], ['reloadEmpty', 4.0, [0.5, 0.9]]],
  m79: [1, [], ['reloadEmpty', 2.0, [0.1, 0.5]]],
  win21: [2, [], ['break-open', 0.5, [0.2, 1]]],
  model70: [4, [], ['m70-bolt-cycle', 1.1, [0.3, 0.7]]],
  garand: [4, [], ['unjam', 1.0, [0.2, 0.6]]],
  bar: [4, [], ['reloadTactical', 3.0, [0.12, 0.92]]],
  thompson: [4, [], ['reloadTactical', 2.4, [0.3, 0.92]]],
  marlin39a: [4, [], ['lever-cycle-39a', 0.45, [0.3]]],
};
const LEAD = 5;
const lead = ts => { const l = []; for (let i = LEAD; i >= 1; i--) l.push(Math.max(0, +(ts[0] - 0.01 * i - 0.001).toFixed(3))); return l.concat(ts); };
const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
for (const [key, [ammo, att, [clip, secs, ts]]] of Object.entries(GUNS)) {
  if (only && !only.has(key)) continue;
  const b = { gun: key.replace(/gl$/, ''), ammo, att };
  shots.push(Object.assign({ name: key + '_a_hip', settle: 1.0 }, b));
  shots.push(Object.assign({ name: key + '_a_hipdown', pitch: 25, settle: 1.0 }, b));
  shots.push(Object.assign({ name: key + '_c_ads', ads: true, settle: 1.0 }, b));
  shots.push(Object.assign({ name: key + '_c_sprint', sprint: true, settle: 1.2 }, b));
  shots.push(Object.assign({ name: key + '_d_' + clip, clip, clipSeconds: secs, clipT: lead(ts), settle: 0.6 }, b));
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 30, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
