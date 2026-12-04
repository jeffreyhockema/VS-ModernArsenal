// v052-gapfix: AutoShot shot list for the three fixes (scoped bolt cycle, M203 observer flash, tripod laser).
// Usage: node v052-gapfix-shots.js <out.json> <shotsDir> [set]   set: all (default) | scope | m203 | tripod
// The observer shot of the M203 is a synthetic ShotFxPacket fed to the client's OnShotFx with the player as the "shooter"
// (shot key "observerShot", AutoShotRunner): "gl" = the packet the server now sends, "gl-old" = without the Gl flag (the old behaviour),
// "rifle" = a rifle round. A camera beside the player (tpside) is the second viewpoint.
'use strict';
const fs = require('fs'), path = require('path');
const [out, dir, set = 'all'] = process.argv.slice(2);
if (!out || !dir) { console.error('usage: v052-gapfix-shots.js <out.json> <shotsDir> [all|scope|m203|tripod]'); process.exit(2); }
const b = { scene: 'day', hud: false };
const after = [60, 110, 170, 250, 350, 500, 650, 800, 950, 1100, 1250, 1400, 1650];
const shots = [];
const add = (set0, o) => { if (set === 'all' || set === set0) shots.push({ ...b, ...o }); };
// 1. scoped bolt cycle: M40A3 (integral scope) and a Model 70 with the scope attachment
add('scope', { name: 'm40_scoped_pre', gun: 'm40a3', ammo: 5, cam: 'fp', hud: true, ads: true, settle: 1.6 });
add('scope', { name: 'm40_cycle', gun: 'm40a3', ammo: 5, cam: 'fp', hud: true, ads: true, settle: 1.6, fire: 1, afterMs: after });
add('scope', { name: 'm70_cycle', gun: 'model70', att: ['scope'], ammo: 5, cam: 'fp', hud: true, ads: true, settle: 1.6, fire: 1, afterMs: after });
// 2. M203 seen from beside the shooter
for (const [n, o] of [['gl', 'gl'], ['glold', 'gl-old'], ['rifle', 'rifle']])
  add('m203', { name: 'm203_obs_' + n, gun: 'm4a1', att: ['m203'], cmds: ['gl on load fmj'], waitMs: 600, cam: 'tpside', tpDist: 2.6, pitch: 0, observerShot: o, settle: 0.8, seq: { frames: 6, everyMs: 35 } });
// 3. tripod laser at dusk (M249 with a laser fitted by the tester command)
add('tripod', { name: 'trip_laser_tpside', scene: 'dusk', time: 'sunset', hotbar: [], cmds: ['/matripod emplaced man laser'], waitMs: 3500, cam: 'tpside', tpDist: 3.2, pitch: 3 });
add('tripod', { name: 'trip_laser_tpside2', cam: 'tpside', tpDist: 5, pitch: 6, yaw: 200 });
add('tripod', { name: 'trip_laser_tpfront', cam: 'tpfront', tpDist: 3.6, pitch: 4 });
add('tripod', { name: 'trip_laser_tpback', cam: 'tp', tpDist: 2.4, pitch: 3 });
add('tripod', { name: 'trip_laser_fp', cam: 'fp', hud: true, ads: true, settle: 1.2 });
add('tripod', { name: 'trip_laser_left', cmds: ['/matripod leave'], waitMs: 1500, cam: 'tpside', tpDist: 3.2, pitch: 5 });
const list = { out: path.resolve(dir), width: 1600, height: 900, startDelay: 12, timeoutMinutes: 15, defaults: { yaw: 180, pitch: 0, settle: 0.8, hud: false, cam: 'tp' }, shots };
fs.mkdirSync(path.dirname(path.resolve(out)), { recursive: true });
fs.writeFileSync(out, JSON.stringify(list, null, 1));
console.log(shots.length + ' shots -> ' + out);
