#!/usr/bin/env node
// v06p-pistols: in-game check of the hand-normalized pistol hip pose and the S&W Model 27 fire pose. Per pistol: hip, sprint, ADS, a real
// shot (consecutive frames from the shot frame: the revolver plays its hammer / cylinder "shot" clip), the reload and the inspect clip.
// Usage: node tools/shapepreview/autoshot/v06p-pistols-shots.js <out.json> <shotsDir> [gun,gun,...|all] [shot-name regex]
//        then tools/shapepreview/autoshot/run.ps1 inside the AutoShot lock (%TEMP%\ma-autoshot.lock)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter, nameRe] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v06p-pistols-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }
const MAG = { m1911: 7, m9: 15, deagle: 7, sw27: 6 };
// reload: [clip (role or name), seconds, [t...]]; a frozen clip starts with the arms' 0.15 s cross-fade, so LEAD throwaway captures
// 0.01 apart come before the first real keyframe (v06g-polish.md)
const RELOAD = {
  m1911: [['reloadEmpty', 2.2, [0.3, 0.5, 0.86]]], m9: [['reloadEmpty', 2.2, [0.3, 0.5, 0.86]]], deagle: [['reloadEmpty', 2.4, [0.3, 0.5, 0.86]]],
  sw27: [['revolver-open', 0.45, [0.6, 1]], ['revolver-insert', 0.5, [0.45]]],
};
const LEAD = 5;
const lead = ts => { const l = []; for (let i = LEAD; i >= 1; i--) l.push(Math.max(0, +(ts[0] - 0.01 * i - 0.001).toFixed(3))); return l.concat(ts); };
const only = filter && filter !== 'all' ? new Set(filter.split(',')) : null;
const shots = [];
for (const id of Object.keys(MAG)) {
  if (only && !only.has(id)) continue;
  const b = { gun: id, ammo: MAG[id] };
  shots.push(Object.assign({ name: id + '_a_hip', settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_b_sprint', sprint: true, settle: 1.2 }, b));
  shots.push(Object.assign({ name: id + '_c_ads', ads: true, settle: 1.0 }, b));
  shots.push(Object.assign({ name: id + '_d_fire', fire: 8, fireGap: 2, settle: 0.8 }, b));
  shots.push(Object.assign({ name: id + '_h_adsfire', ads: true, fire: 8, fireGap: 2, settle: 1.0 }, b));   // the hands are on screen at ADS
  for (const [clip, secs, ts] of RELOAD[id]) shots.push(Object.assign({ name: id + '_e_' + clip, clip, clipSeconds: secs, clipT: lead(ts), settle: 0.6 }, b));
  shots.push(Object.assign({ name: id + '_f_inspect', clip: 'inspect', clipT: lead([0.3, 0.6]), settle: 0.6 }, b));
  if (id === 'sw27') shots.push(Object.assign({ name: id + '_g_shotclip', clip: 'revolver-shot', clipSeconds: 0.35, clipT: lead([0.08, 0.3]), kick: 0.6, settle: 0.6 }, b));
}
if (nameRe) { const re = new RegExp(nameRe); for (let i = shots.length - 1; i >= 0; i--) if (!re.test(shots[i].name)) shots.splice(i, 1); }
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 15, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
