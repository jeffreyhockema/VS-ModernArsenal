// AutoShot shot list for the third-person gun poses (see docs/DEVELOPMENT.md "In-game screenshot harness").
// Usage: node tools/tppose/shots.js <out.json> <shotsDir> [gun,gun,...] [--quick]
//   per gun: front / side / back third-person views of hold, aim, sprint and reload (forced with "tpPose"), walking (real
//   movement: legs + server controls) and full-auto fire (trigger held, frames every 150 ms) for automatic guns.
'use strict';
const fs = require('fs'), path = require('path');
const args = process.argv.slice(2).filter(a => !a.startsWith('--'));
const quick = process.argv.includes('--quick');
const [outFile, shotsDir, only] = args;
if (!outFile || !shotsDir) { console.error('usage: shots.js <out.json> <shotsDir> [gun,...] [--quick]'); process.exit(2); }
const AUTO = { m4a1: 1, ak47: 1, scarh: 1, mp5: 1, ump45: 1, m249: 1 };
const guns = (only || 'm4a1,ak47,barrett,m249,r870,m1911,rpg7').split(',');
const CAMS = quick ? [['tpside', 2.2], ['tp', 2.6]] : [['tpfront', 2.4], ['tpside', 2.2], ['tp', 2.6]];
const shots = [];
for (const g of guns) {
  for (const st of ['hold', 'aim', 'sprint', 'reload'])
    for (const [cam, d] of CAMS) shots.push({ name: `${g}_${st}_${cam}`, gun: g, scene: 'wall', cam, tpDist: d, tpPose: st, settle: 0.8, hud: false });
  // looking up / down while aiming (the arms do not follow the pitch in vanilla; check what it looks like)
  shots.push({ name: `${g}_aim_up_tpside`, gun: g, scene: 'wall', cam: 'tpside', tpDist: 2.2, tpPose: 'aim', pitch: -30, settle: 0.8, hud: false });
  // walking (real key press), hold and aim
  for (const st of ['hold', 'aim'])
    shots.push({ name: `${g}_walk_${st}_tpside`, gun: g, scene: 'day', cmds: ['scene day'], cam: 'tpside', tpDist: 2.4, tpPose: st, walk: true, settle: 1.2, hud: false });
  shots.push({ name: `${g}_run_sprint_tpside`, gun: g, scene: 'day', cmds: ['scene day'], cam: 'tpside', tpDist: 2.4, walk: true, walkSprint: true, sprint: true, settle: 1.2, hud: false });
  // full auto (or one shot for the others): the pose must hold while the trigger is down
  if (AUTO[g]) for (const cam of ['tpside', 'tp']) shots.push({ name: `${g}_auto_${cam}`, gun: g, scene: 'wall', cam, tpDist: 2.4, autoMs: 1500, autoEveryMs: 250, settle: 0.6, hud: false });
  else shots.push({ name: `${g}_fire_tpside`, gun: g, scene: 'wall', cam: 'tpside', tpDist: 2.4, fire: 3, fireGap: 4, settle: 0.6, hud: false });
}
const list = { out: path.resolve(shotsDir), width: 1600, height: 900, startDelay: 12, timeoutMinutes: 30,
  defaults: { yaw: 180, pitch: 0, settle: 0.8, hud: false, cam: 'tp' }, shots };
fs.mkdirSync(path.dirname(path.resolve(outFile)), { recursive: true });
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(`${shots.length} shots -> ${outFile}`);
