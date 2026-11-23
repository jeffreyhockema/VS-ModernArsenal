#!/usr/bin/env node
// v06g-polish: in-game frozen keyframes of the gun-pack clips after the framing pass (same style as v06g-mech-shots.js, keyframes only:
// the mechanics themselves are unchanged and were checked by the MECH run). Hip shot first per gun (the rest pose must not change).
// Usage: node tools/shapepreview/autoshot/v06g-polish-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v06g-polish-run.ps1   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v06g-polish-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }
// gun: [clip, seconds, [t...]] (seconds = the real clip duration: cycleTime, reloadTime per round, stage times)
const MAG = { marlin39a: 19, marlin336: 6, win21: 2, sw27: 6, model70: 5, garand: 8 };
const KEYFRAMES = {
  model70: [['m70-bolt-cycle', 1.1, [0.2, 0.3, 0.45, 0.7]], ['m70-bolt-open', 0.35, [0.45, 1]], ['m70-round-insert', 0.75, [0.3, 0.58]], ['m70-bolt-close', 0.4, [0.3, 0.6]]],
  garand: [['enbloc-ping', 0.6, [0.1, 0.3]], ['enbloc-reload', 1.7, [0.2, 0.45, 0.6, 0.7, 0.8]], ['enbloc-eject-reload', 2.2, [0.15, 0.5]]],
  sw27: [['revolver-open', 0.45, [0.5, 1]], ['revolver-eject', 0.6, [0.3, 0.45, 0.9]], ['revolver-insert', 0.5, [0.2, 0.45, 0.6]], ['revolver-close', 0.4, [0.3, 0.7]]],
  marlin39a: [['lever-cycle-39a', 0.45, [0.2, 0.4, 0.6]]],
  marlin336: [['lever-cycle-336', 0.6, [0.2, 0.4, 0.6]]],
  win21: [['break-open', 0.5, [0.3, 0.7, 1]], ['break-insert-r', 0.6, [0.2, 0.45]], ['break-insert-l', 0.6, [0.45]], ['break-close', 0.4, [0.3, 0.6]]],
};
const LEAD = 5;
const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
for (const [id, kf] of Object.entries(KEYFRAMES)) {
  if (only && !only.has(id)) continue;
  shots.push({ name: id + '_00hip', gun: id, ammo: MAG[id], settle: 1.0 });
  // LEAD-in captures before the real keyframes: a frozen clip starts with the arms' 0.15 s cross-fade from the previous hands
  // (ArmsRig.ClipChanged) and, for an unchained clip, the gun's; each capture advances only ~3 frames, so the first keyframe of a clip used
  // to show stale hands. The lead-ins sit 0.01 apart just before it (own file names: the same name twice fails, the file is still open);
  // the lead-in files (_t of the five hundredths before the first keyframe) are throwaways.
  for (const [clip, secs, ts] of kf) {
    const lead = []; for (let i = LEAD; i >= 1; i--) lead.push(Math.max(0, +(ts[0] - 0.01 * i - 0.001).toFixed(3)));
    shots.push({ name: id + '_k_' + clip, gun: id, ammo: MAG[id], clip, clipSeconds: secs, clipT: lead.concat(ts), settle: 0.6 });
  }
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 20, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
