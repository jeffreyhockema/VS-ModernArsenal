#!/usr/bin/env node
// Shot list for the v0.5 ballistics checks (AutoShot harness): long-range drop and zero, block penetration with a body behind,
// a ricochet off stone, shotgun patterns at 10 and 25 m. The server log gets one "ballistic shot" line per pellet (end point,
// time of flight, speed, ricochets, penetrations) while the harness runs.
// Usage: node tools/ballistics/make-shots.js <out.json> <shotsDir> [filter-regex]
//   set MA_VIEWDIST=448 (the 400 m wall must be loaded), then
//   powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath <scratch> -ShotList <out.json> -BuildTag ballistics
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: make-shots.js <out.json> <shotsDir> [regex]'); process.exit(2); }
const shots = [];
const add = (s) => shots.push(s);

// ---- long range: drop without the right zero, on target with it
function longRange(gun, dist, zeroWrong, zeroRight, lift) {
  const r = `range ${dist} ${lift}`, v = `rangeview ${dist} ${lift} 3`;
  add({ name: `b_${gun}_${dist}_load`, gun, cmds: ['trail on', r], waitMs: 9000 });   // the far chunk loads, then build again
  for (const z of [zeroWrong, zeroRight]) {
    add({ name: `b_${gun}_${dist}_z${z}`, gun, ads: true, cmds: ['gore clear', r, `zero ${z}`], waitMs: 1500, aim: [dist, 1.5], fire: 1, afterMs: [dist * 1.2, dist * 2.0] });
    add({ name: `b_${gun}_${dist}_z${z}_wall`, gun, cmds: [v], waitMs: 2500, aim: [3, 1.5] });
  }
}
longRange('m40a3', 300, 100, 300, 40);
longRange('barrett', 360, 100, 400, 60);   // 400 m is beyond the singleplayer chunk radius

// ---- penetration: plank wall with a dummy behind (M4), glass pane with a dummy behind (M9); the debug trail stays 8 s, so a second
// capture from the side (7 blocks east of the line, looking west) shows the path through the wall into the body
const planks = (dz) => `fill game:planks-oak-ud -1 0 ${dz} 1 2 ${dz}`, noPlanks = (dz) => `fill air -1 0 ${dz} 1 2 ${dz}`;
const side = (name, dz, pitch, post, scene = 'wall') => add({ name, scene, cmds: [`/tp ~7 ~1 ~${dz}`], waitMs: 400, yaw: 270, pitch, settle: 0.3, post: [`/tp ~-7 ~-1 ~${-dz}`, ...post] });
add({ name: 'b_pen_planks', scene: 'wall', gun: 'm4a1', cmds: ['trail on', 'gore clear', planks(-5), 'spawn modernarsenal:targetdummy 8 inert'], waitMs: 1200, aim: [5, 1.3], fire: 1, afterMs: [80, 600] });
side('b_pen_planks_side', -6, 12, [noPlanks(-5), 'kill 8']);
add({ name: 'b_pen_glass', scene: 'wall', gun: 'm9', cmds: ['gore clear', 'fill game:glasspane-leaded-aged-ew -1 0 -4 1 2 -4', 'spawn modernarsenal:targetdummy 7 inert'], waitMs: 1200, aim: [4, 1.3], fire: 1, afterMs: [80, 600] });
side('b_pen_glass_side', -5, 12, ['fill air -1 0 -4 1 2 -4', 'kill 7']);
add({ name: 'b_pen_9mm_planks', scene: 'wall', gun: 'm9', cmds: ['gore clear', planks(-5), 'spawn modernarsenal:targetdummy 8 inert'], waitMs: 1200, aim: [5, 1.3], fire: 3, fireGap: 20, afterMs: [80, 600] });
side('b_pen_9mm_planks_side', -6, 12, [noPlanks(-5), 'kill 8']);
add({ name: 'b_pen_50_planks', scene: 'wall', gun: 'barrett', cmds: ['gore clear', 'fill game:planks-oak-ud -1 0 -3 1 2 -7'], waitMs: 1200, aim: [3, 1.3], fire: 1, afterMs: [80, 600] });
side('b_pen_50_planks_side', -5, 12, ['fill air -1 0 -3 1 2 -7']);

// ---- ricochet: a granite strip, the shot grazes it about 20 blocks ahead (about 4.5 deg)
add({ name: 'b_ricochet', scene: 'day', gun: 'm4a1', cmds: ['trail on', 'fill game:rock-granite -2 -1 -1 2 -1 -40'], waitMs: 1200, aim: [20, 0], fire: 3, fireGap: 25, afterMs: [60, 300] });
side('b_ricochet_side', -20, 10, [], 'day');

// ---- shotgun patterns at 10 and 25 m (00 buck), then a close look at each wall
for (const [d, lift] of [[10, 20], [25, 30]]) {
  add({ name: `b_r870_${d}`, gun: 'r870', ads: true, cmds: ['trail on', 'gore clear', `range ${d} ${lift}`], waitMs: 1200, aim: [d, 3.2], fire: 1, afterMs: [100, 600] });
  add({ name: `b_r870_${d}_wall`, gun: 'r870', cmds: ['trail off', `rangeview ${d} ${lift} 3`], waitMs: 9000, aim: [3, 2.6] });
}

// ---- v05-fixup: bodies behind walls (hitscan mode: wall only), tracer glow on a long shot
add({ name: 'f_hitscan_planks', scene: 'wall', gun: 'm4a1', cmds: ['/arsenal config BallisticsMode hitscan', 'gore clear', planks(-5), 'spawn modernarsenal:targetdummy 8 inert'], waitMs: 1500, aim: [5, 1.3], fire: 1, afterMs: [80, 600], post: ['/arsenal config BallisticsMode realistic'] });
side('f_hitscan_planks_side', -6, 12, [noPlanks(-5), 'kill 8']);
add({ name: 'f_tracer_load', gun: 'm4a1', ammoType: 'inc', cmds: ['range 300 40'], waitMs: 9000 });
add({ name: 'f_tracer_556', gun: 'm4a1', ammoType: 'inc', cmds: ['gore clear', 'range 300 40'], waitMs: 1500, aim: [200, 1.5], fire: 1, afterMs: [60, 150, 300, 600] });
add({ name: 'f_tracer_556_fp', gun: 'm4a1', ammoType: 'inc', cmds: ['gore clear', 'range 300 40'], waitMs: 1500, aim: [200, 1.5], fire: 1, afterMs: [25, 45, 70, 110] });
add({ name: 'f_tracer_762x39_green_fp', gun: 'ak47', ammoType: 'inc', cmds: ['gore clear', 'range 300 40'], waitMs: 1500, aim: [200, 1.5], fire: 1, afterMs: [25, 45, 70, 110] });
add({ name: 'f_tracer_556_tp', gun: 'm4a1', ammoType: 'inc', cam: 'tp', tpDist: 2.2, cmds: ['gore clear', 'range 300 40'], waitMs: 1500, aim: [200, 1.5], fire: 1, afterMs: [60, 150, 300, 600] });
add({ name: 'f_tracer_762x39_green_tp', gun: 'ak47', ammoType: 'inc', cam: 'tp', tpDist: 2.2, cmds: ['gore clear', 'range 300 40'], waitMs: 1500, aim: [200, 1.5], fire: 1, afterMs: [60, 150, 300, 600] });
add({ name: 'f_dragon_tp', gun: 'r870', ammoType: 'inc', cam: 'tp', tpDist: 2.2, cmds: ['gore clear', 'range 25 30'], waitMs: 1500, aim: [25, 1.5], fire: 1, afterMs: [30, 80, 200] });
add({ name: 'f_r870_25_buck4', gun: 'r870', ammoType: 'buck4', ads: true, cmds: ['gore clear', 'range 25 30'], waitMs: 1500, aim: [25, 3.2], fire: 1, afterMs: [100, 600] });
add({ name: 'f_r870_25_buck4_wall', gun: 'r870', ammoType: 'buck4', cmds: ['trail off', 'rangeview 25 30 3'], waitMs: 9000, aim: [3, 2.6] });
add({ name: 'f_spas_25', gun: 'spas12', ads: true, cmds: ['gore clear', 'range 25 30'], waitMs: 1500, aim: [25, 3.2], fire: 1, afterMs: [100, 600] });
add({ name: 'f_spas_25_wall', gun: 'spas12', cmds: ['trail off', 'rangeview 25 30 3'], waitMs: 9000, aim: [3, 2.6] });

const re = filter ? new RegExp(filter) : null;
const list = { out: shotsDir.replace(/\\/g, '/'), width: 1600, height: 900, startDelay: 10, timeoutMinutes: 20,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.7, hud: true }, shots: shots.filter((s) => !re || re.test(s.name)) };
fs.mkdirSync(require('path').dirname(outFile), { recursive: true });
fs.writeFileSync(outFile, JSON.stringify(list, null, 2));
console.log('wrote ' + list.shots.length + ' shots -> ' + outFile);
