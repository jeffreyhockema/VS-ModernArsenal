#!/usr/bin/env node
// v06p-hands-b: in-game check of the hands of the Thompson, M1 Garand, BAR and S&W Model 27. Per gun: hip, ADS, sprint, every reload /
// unjam / inspect clip frozen at its keyframes (by ROLE, so the same list shoots the before and the after state), and third person
// (hold / aim / sprint / reload, side and front).
// Usage: node tools/shapepreview/autoshot/v06p-hands-b-shots.js <out.json> <shotsDir> [gun,gun,...] [shot-name regex]
//        powershell -File tools/shapepreview/autoshot/v06p-hands-b-run.ps1   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter, nameRe] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v06p-hands-b-shots.js <out.json> <shotsDir> [gun,...] [regex]'); process.exit(2); }
const MAG = { thompson: 20, garand: 8, bar: 20, sw27: 6 };
// [role, seconds (the real duration), [t ...], extra]. The unjam clips are given by NAME: AutoShot plays a value that is also a clip name
// as that clip, and the generic category clip is called "unjam" (for the before state: unjam for the Thompson / Garand / BAR, unjam-pistol
// for the S&W)
const CLIPS = {
  thompson: [['reloadEmpty', 2.6, [0.1, 0.24, 0.4, 0.55, 0.7, 0.85]], ['reloadTactical', 2.08, [0.2, 0.45, 0.7]], ['tommy-unjam', 1.0, [0.3, 0.5]], ['inspect', 3, [0.3, 0.6]]],
  garand: [['enblocPing', 0.6, [0.1, 0.3], { ammo: 0 }], ['reloadEmpty', 1.7, [0.12, 0.32, 0.5, 0.62, 0.72, 0.85], { ammo: 0 }],
    ['reloadTactical', 2.2, [0.06, 0.14, 0.22, 0.45, 0.7]], ['garand-unjam', 1.0, [0.3, 0.5]], ['inspect', 3.2, [0.3, 0.6]]],
  bar: [['reloadEmpty', 3.0, [0.08, 0.2, 0.32, 0.45, 0.6, 0.75, 0.9]], ['reloadTactical', 2.4, [0.2, 0.45, 0.7]], ['bar-unjam', 1.0, [0.3, 0.5]], ['inspect', 3.6, [0.3, 0.6]]],
  sw27: [['reloadOpen', 0.45, [0.5, 1]], ['reloadEject', 0.6, [0.3, 0.45, 0.8]], ['shellInsert', 0.5, [0.2, 0.45, 0.7]], ['reloadClose', 0.4, [0.3, 0.7]],
    ['revolver-unjam', 1.0, [0.3, 0.55]], ['inspect', 2.6, [0.3, 0.6]]],
};
const LEAD = 5;
const lead = (ts) => { const l = []; for (let i = LEAD; i >= 1; i--) l.push(Math.max(0, +(ts[0] - 0.01 * i - 0.001).toFixed(3))); return l.concat(ts); };
const only = filter && filter !== 'all' ? new Set(filter.split(',')) : null;
const shots = [];
for (const id of Object.keys(MAG)) {
  if (only && !only.has(id)) continue;
  const b = { gun: id, ammo: MAG[id] };
  shots.push(Object.assign({ name: id + '_a_hip', settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_b_ads', ads: true, settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_c_sprint', sprint: true, settle: 1.2 }, b));
  CLIPS[id].forEach(([clip, secs, ts, extra], i) => shots.push(Object.assign({ name: id + '_d' + i + '_' + clip, clip, clipSeconds: secs, clipT: lead(ts), settle: 0.6 }, b, extra || {})));
  for (const [cam, dist] of [['tpside', 2.2], ['tpfront', 2.4]])
    for (const pose of ['hold', 'aim', 'sprint', 'reload']) shots.push(Object.assign({ name: id + '_t_' + cam + '_' + pose, scene: 'wall', cam, tpDist: dist, tpPose: pose, ads: pose === 'aim', settle: 1.2 }, b));
}
if (nameRe) { const re = new RegExp(nameRe); for (let i = shots.length - 1; i >= 0; i--) if (!re.test(shots[i].name)) shots.splice(i, 1); }
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
