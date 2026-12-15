#!/usr/bin/env node
// v052-wallgun: in-game check of guns leaning against a wall (AutoShot). A granite wall 3 blocks ahead; the staging command `lean`
// runs the same code the sneak + ctrl + right click on the side of a block runs (Valid + Place). Guns: short to long, a rusted one,
// two guns in one wall block, a pistol (refused: floor only).
// Usage: node tools/shapepreview/autoshot/v052-wallgun-shots.js <out.json> <shotsDir>
'use strict';
const fs = require('fs');
const [outFile, shotsDir] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-wallgun-shots.js <out.json> <shotsDir>'); process.exit(2); }
const shots = [], add = (s) => shots.push(s);
const OPEN = 'fill air -9 0 -6 9 4 -1';
const WALL = 'fill game:rock-granite -9 0 -3 9 3 -3';
const GUNS = ['marlin39a', 'ak47', 'm249', 'barrett', 'rpg7', 'win21', 'mp5', 'm79'];
const leanCmds = GUNS.map((g, i) => `lean ${-7 + 2 * i} 0 -3 south ${g}`);
add({ name: 'wall_load', gun: 'm4a1', ammo: 30, hud: false, cmds: [OPEN], settle: 1.2 });
add({ name: 'wall_row', hud: false, hotbar: [], cmds: [OPEN, WALL, ...leanCmds], waitMs: 1200, cam: 'tp', tpDist: 3.5, yaw: 180, pitch: 8, settle: 1.2 });
add({ name: 'wall_row_tp', hud: false, hotbar: [], cam: 'tp', tpDist: 4.5, yaw: 165, pitch: 12, settle: 1.0 });
add({ name: 'wall_two', hud: false, hotbar: [], cmds: [OPEN, 'fill game:rock-granite -2 0 -3 2 3 -3', 'lean -1 0 -3 south ak47', 'lean -1 0 -3 south m249', 'lean 1 0 -3 south m1911', 'lean 1 0 -3 south rusted:ak47', 'lean 0 0 -3 south rusted:m249'], waitMs: 1200, cam: 'fp', yaw: 180, pitch: 12, settle: 1.2 });
// close view: a short wall two blocks ahead, an AK-47 and a Barrett, first person
add({ name: 'wall_close', hud: false, hotbar: [], cmds: [OPEN, 'fill game:rock-granite -2 0 -3 2 3 -3', 'lean -1 0 -3 south ak47', 'lean 1 0 -3 south barrett', 'lean 0 0 -3 south marlin39a'], waitMs: 1200, cam: 'fp', yaw: 180, pitch: 12, settle: 1.2 });
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 15, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true, cam: 'fp' }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', shots.length, '->', outFile);
