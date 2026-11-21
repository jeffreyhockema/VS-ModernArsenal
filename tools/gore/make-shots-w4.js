#!/usr/bin/env node
// Shot list for the W4 targets (steel plate, gel, melon, dummy), for the in-game AutoShot harness.
// Usage: node tools/gore/make-shots-w4.js <out.json> <shotsDir> [filter-regex]
//   powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath <scratch> -ShotList <out.json>
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: make-shots-w4.js <out.json> <shotsDir> [regex]'); process.exit(2); }
const D = 'modernarsenal:';
const shots = [];
const add = (s) => shots.push({ scene: 'wall', ...s });
const place = (code, dist, dx = 0) => `setblock ${D}${code} ${dx} 0 -${dist}`;
const clean = (dist, dx = 0) => `setblock air ${dx} 0 -${dist}`;
const T = (ms) => ms;

// orientation check: four plates side by side (no shooting)
add({ name: 'w4_steel_orient', aim: [8, 0.5], cmds: ['gore clear', place('steeltarget-north', 8, -3), place('steeltarget-east', 8, -1), place('steeltarget-south', 8, 1), place('steeltarget-west', 8, 3)], waitMs: 800,
      post: [clean(8, -3), clean(8, -1), clean(8, 1), clean(8, 3)] });
// steel: pistol at range, swing time-lapse
add({ name: 'w4_steel_m1911', gun: 'm1911', aim: [6, 0.5], cmds: ['gore clear', place('steeltarget-north', 6)], waitMs: 800, fire: 1, afterMs: [120, 260, 420, 640, 1000, 2000], post: [clean(6)] });
add({ name: 'w4_steel_m1911_marks', gun: 'm1911', aim: [5, 0.5], cmds: ['gore clear', place('steeltarget-north', 5)], waitMs: 800, fire: 4, fireGap: 14, afterMs: [200, 1500], post: [clean(5)] });
add({ name: 'w4_steel_barrett', gun: 'barrett', ads: true, aim: [10, 0.5], cmds: ['gore clear', place('steeltarget-south', 10)], waitMs: 800, fire: 1, afterMs: [80, 200, 400, 800, 1500, 3000, 7500], post: [clean(10)] });
// east/west plates seen from the side: does the plate fall away from the shooter? (yaw 90 / 270, plates at dx -5 / +5)
for (const yaw of [90, 270]) add({ name: 'w4_steel_east_yaw' + yaw, gun: 'barrett', yaw, aim: [5, 0.5], cmds: ['gore clear', 'setblock modernarsenal:steeltarget-east -5 0 0', 'setblock modernarsenal:steeltarget-east 5 0 0'], waitMs: 800, fire: 1, afterMs: [200, 600, 1500], post: ['setblock air -5 0 0', 'setblock air 5 0 0'] });
// gel: pistol (holes) vs Barrett (burst)
add({ name: 'w4_gel_m1911', gun: 'm1911', aim: [4, 0.4], cmds: ['gore clear', place('geltarget', 4)], waitMs: 800, fire: 4, fireGap: 12, afterMs: [200, 1500], post: [clean(4)] });
add({ name: 'w4_gel_barrett', gun: 'barrett', ads: true, aim: [7, 0.4], cmds: ['gore clear', place('geltarget', 7)], waitMs: 800, fire: 1, afterMs: [60, 200, 500, 1200, 3500], post: [clean(7)] });
add({ name: 'w4_gel_scarh', gun: 'scarh', aim: [4, 0.4], cmds: ['gore clear', place('geltarget', 4)], waitMs: 800, fire: 1, afterMs: [60, 200, 500, 1200, 3500], post: [clean(4)] });
// melon: shotgun (buckshot at 3 blocks, slug at range), pistol hits
add({ name: 'w4_melon_r870', gun: 'r870', aim: [3, 0.3], cmds: ['gore clear', place('melontarget', 3)], waitMs: 800, fire: 1, afterMs: [60, 200, 500, 1200, 3500], post: [clean(3)] });
add({ name: 'w4_melon_r870_slug', gun: 'r870', ammoType: 'slug', aim: [6, 0.3], cmds: ['gore clear', place('melontarget', 6)], waitMs: 800, fire: 1, afterMs: [60, 200, 500, 1200, 3500], post: [clean(6)] });
add({ name: 'w4_melon_m1911', gun: 'm1911', aim: [5, 0.3], cmds: ['gore clear', place('melontarget', 5)], waitMs: 800, fire: 3, fireGap: 12, afterMs: [200, 1500], post: [clean(5)] });
// dummy: holes + splinters
add({ name: 'w4_dummy_m4a1', gun: 'm4a1', aim: [6, 1.1], cmds: ['gore clear', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 900, fire: 6, fireGap: 4, afterMs: [200, 1500] });

const re = filter ? new RegExp(filter) : null;
const list = { out: shotsDir.replace(/\\/g, '/'), width: 1600, height: 900, startDelay: 10, timeoutMinutes: 30,
  defaults: { scene: 'wall', yaw: 180, pitch: 0, settle: 0.7, hud: true }, shots: shots.filter((s) => !re || re.test(s.name)) };
fs.mkdirSync(require('path').dirname(outFile), { recursive: true });
fs.writeFileSync(outFile, JSON.stringify(list, null, 2));
console.log('wrote ' + list.shots.length + ' shots -> ' + outFile);
