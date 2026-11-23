// v06-tripod: AutoShot shot list for the M192 tripod (fighting position and ground stance, third and first person, auto fire,
// arc clamping, stepping off). Uses the tester command /matripod (src/Tripod/TripodModSystem.cs).
// Usage: node tools/shapepreview/autoshot/tripod-shots.js <out.json> <shotsDir>
//        powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath <scratch> -ShotList <out.json>   (inside the AutoShot lock)
'use strict';
const fs = require('fs'), path = require('path');
const [out, dir] = process.argv.slice(2);
if (!out || !dir) { console.error('usage: tripod-shots.js <out.json> <shotsDir>'); process.exit(2); }
const b = { scene: 'day', hud: false };
const shots = [
  { ...b, name: 'emp_tpside', hotbar: [], cmds: ['/matripod emplaced man'], waitMs: 3500, cam: 'tpside', tpDist: 3.2, pitch: 5 },
  { ...b, name: 'emp_tpfront', cam: 'tpfront', tpDist: 3.4, pitch: 8 },
  { ...b, name: 'emp_tpback', cam: 'tp', tpDist: 2.8, pitch: 12 },
  { ...b, name: 'emp_tp_clampR', cam: 'tp', tpDist: 2.8, yaw: 230, pitch: -35 },   // beyond the arc: clamped to +25.3 / +17.4
  { ...b, name: 'emp_tp_clampL', cam: 'tp', tpDist: 2.8, yaw: 140, pitch: 30 },
  { ...b, name: 'emp_fp', cam: 'fp', hud: true },
  { ...b, name: 'emp_ads', cam: 'fp', ads: true, hud: true, settle: 1.2 },
  { ...b, name: 'emp_fp_auto', cam: 'fp', ads: true, hud: true, autoMs: 1300, autoEveryMs: 320 },
  { ...b, name: 'emp_tpside_auto', cam: 'tpside', tpDist: 3.2, autoMs: 900, autoEveryMs: 300 },
  { ...b, name: 'emp_left', cmds: ['/matripod leave'], waitMs: 1500, cam: 'tpside', tpDist: 3.2, pitch: 5 },
  { ...b, name: 'gnd_tpside', gun: 'm249', cmds: ['/matripod ground man'], waitMs: 3500, cam: 'tpside', tpDist: 2.6, pitch: 5 },
  { ...b, name: 'gnd_tpfront', cam: 'tpfront', tpDist: 2.8, pitch: 10 },
  { ...b, name: 'gnd_tp_turn', cam: 'tpside', tpDist: 2.6, yaw: 215, pitch: -10 },
  { ...b, name: 'gnd_fp_auto', cam: 'fp', hud: true, autoMs: 900, autoEveryMs: 300 },
  { ...b, name: 'gnd_left', cmds: ['/matripod leave'], waitMs: 1500, cam: 'tpside', tpDist: 3.2, pitch: 5 },
];
const list = { out: path.resolve(dir), width: 1600, height: 900, startDelay: 12, timeoutMinutes: 12, defaults: { yaw: 180, pitch: 0, settle: 0.8, hud: false, cam: 'tp' }, shots };
fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true });
fs.writeFileSync(out, JSON.stringify(list, null, 1));
console.log(shots.length + ' shots -> ' + out);
