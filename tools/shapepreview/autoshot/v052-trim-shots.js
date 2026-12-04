#!/usr/bin/env node
// v052-trim: in-game check of what the trim pass could break (AutoShot, one round):
//  - Barrel smoke without barrel heat gameplay: a long M249 burst, then the smoke in third and first person (own gun, client-only heat).
//  - The BAR at its normal cyclic rate when hot: five 20-round magazines back to back; the client logs every 10 rounds the heat and the
//    measured time between rounds ("barrel heat ... measured N ms per round, gun stat 109 ms"), then its smoke.
//  - Close impacts on stone with and without ReducedFlash (fewer, unlit sparks), brass on stone (single case and the M249 voice gate).
//  - Terrain echoes off three granite walls (40, 70 and 100 m) for an own shot: the plan line shows delay and gain (cap 0.5 x direct).
// Sound is muted in the harness: the proof is the log lines (MA_FEEDBACK_TRACE=1, see v052-trim-run.ps1).
// Usage: node tools/shapepreview/autoshot/v052-trim-shots.js <out.json> <shotsDir> [smoke,bar,impact,brass,echo]
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-trim-shots.js <out.json> <shotsDir> [smoke,bar,impact,brass,echo]'); process.exit(2); }
const only = filter ? new Set(filter.split(',')) : null;
const want = (k) => !only || only.has(k);
const shots = [], add = (s) => shots.push(s);
const OPEN = 'fill air -3 0 -5 4 3 -1';
const STONE_WALL = ['fill air -3 0 -3 3 3 -3', 'fill game:rock-granite -2 0 -3 2 2 -3'];
const CLEAR_WALL = 'fill air -3 0 -3 3 3 -3';
const floor = (code) => `fill ${code} -2 -1 -2 2 0 2`;

add({ name: 'trim_load', gun: 'm4a1', ammo: 30, hud: false, cmds: [OPEN], settle: 1.2 });

if (want('bar')) {
  // six full magazines, each a fresh stack (same slot and item: the client's heat track carries on), the trigger held for 2.4 s
  // (20 rounds at 109 ms); the last one in first person with frames of the smoke after it. Round 1 let the harness reload the empty
  // BAR in place, so only every second magazine fired: the explicit give avoids that.
  for (let i = 1; i <= 6; i++) {
    const last = i === 6;
    add({ name: 'bar_mag' + i, gun: 'bar', ammo: 20, hud: !last, cmds: ['give bar 20 - 0 - -'], waitMs: 300, hold: 2.4, afterMs: last ? [500, 1500, 3000] : undefined, settle: 0.2 });
  }
}

if (want('smoke')) {
  // an M249 belt in third person (held 8.8 s: about 100 rounds at 86 ms), frames 0.5 / 1.5 / 3 s after the trigger is let go
  add({ name: 'smoke_0cold', gun: 'm249', ammo: 100, hud: false, cam: 'tpside', tpDist: 2.0, pitch: 15, settle: 1.0 });
  add({ name: 'smoke_1belt', gun: 'm249', ammo: 100, hud: false, cam: 'tpside', tpDist: 2.0, pitch: 15, hold: 8.8, afterMs: [500, 1500, 3000], settle: 0.2 });
  // a second belt on the warm barrel (a jam of the first one is cleared: the harness log says 'gun jammed' when the server jams it)
  add({ name: 'smoke_2belt', gun: 'm249', ammo: 100, hud: false, cam: 'tpside', tpDist: 2.0, pitch: 15, cmds: ['jam 0', 'give m249 100 - 0 - -'], waitMs: 300, hold: 8.8, afterMs: [300, 800, 1500, 2500], settle: 0.2 });
}

if (want('impact')) {
  add({ name: 'imp_stone', gun: 'm4a1', ammo: 30, hud: false, cmds: ['gore clear', ...STONE_WALL], waitMs: 600, aim: [2.5, 1.0], fire: 1, afterMs: [50, 140], post: [CLEAR_WALL] });
  add({ name: 'imp_stone_reduced', gun: 'm4a1', ammo: 30, hud: false, cmds: ['cfg ReducedFlash true', 'gore clear', ...STONE_WALL], waitMs: 600, aim: [2.5, 1.0], fire: 1, afterMs: [50, 140], post: ['cfg ReducedFlash false', CLEAR_WALL] });
}

if (want('brass')) {
  add({ name: 'brass_stone_case', gun: 'm4a1', ammo: 30, hud: false, cmds: [floor('game:rock-granite')], waitMs: 500, fire: 1, afterMs: [700], settle: 0.2 });
  add({ name: 'brass_burst_stone', gun: 'm249', ammo: 100, hud: false, waitMs: 300, autoMs: 3000, autoEveryMs: 1500, post: [floor('game:soil-medium-none')] });
}

if (want('echo')) {
  // three granite walls: east 40 m, west 70 m, north 100 m (well inside the default view distance)
  const walls = [`fill game:rock-granite 40 -1 -30 43 20 30`, `fill game:rock-granite -73 -1 -40 -70 20 40`, `fill game:rock-granite -50 -1 -103 50 20 -100`];
  add({ name: 'echo_walls', gun: 'm4a1', ammo: 30, hud: false, cmds: walls, waitMs: 6000, settle: 0.5 });
  add({ name: 'echo_m4', gun: 'm4a1', ammo: 30, hud: false, waitMs: 21000, settle: 0.5, fire: 1, afterMs: [300] });
  add({ name: 'echo_barrett', gun: 'barrett', hud: false, waitMs: 1000, settle: 0.5, fire: 1, afterMs: [300] });
}

const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true, cam: 'fp' }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', shots.length, '->', outFile);
