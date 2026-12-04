#!/usr/bin/env node
// v052-underfire: in-game check of close impacts (own shots at walls within 3 m by material, plus a scripted remote hit) and brass by surface
// (cases and hulls over stone, planks, soil, sand, snow, water; an M249 burst for the voice cap). Sound is muted in the harness: the proof of
// the sounds is the log lines ("brass landing", "close impact snap"). (v052-trim, 2026-12-03: the suppression set went with the effect.)
// Usage: node tools/shapepreview/autoshot/v052-underfire-shots.js <out.json> <shotsDir> [set]   sets: impact, brass (default: both)
//        powershell -File tools/shapepreview/autoshot/v052-underfire-run.ps1   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, setArg] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-underfire-shots.js <out.json> <shotsDir> [set]'); process.exit(2); }
const want = new Set((setArg || 'impact,brass').split(','));
const shots = [], add = (s) => shots.push(s);
const MATS = { stone: 'game:rock-granite', wood: 'game:planks-oak-ud', soil: 'game:soil-medium-none', snow: 'game:snowblock', sand: 'game:sand-granite', water: 'game:water-still-7' };
const wall = (code) => [`fill air -3 0 -3 3 3 -3`, `fill ${code} -2 0 -3 2 2 -3`];

add({ name: 'uf_load', gun: 'm4a1', ammo: 30, hud: false, settle: 1.2 });

if (want.has('impact')) {
  for (const m of ['stone', 'wood', 'soil', 'snow', 'water']) {
    const water = m === 'water';
    add({ name: `uf_i_${m}`, gun: 'm4a1', ammo: 30, hud: false, ads: false,
      cmds: ['gore clear'].concat(water ? ['fill air -3 0 -3 3 3 -3', `fill ${MATS.water} -2 -1 -4 2 -1 -2`] : wall(MATS[m])),
      waitMs: 600, aim: [2.5, water ? -0.1 : 1.0], fire: 1, afterMs: [50, 140, 300, 600], post: ['fill air -3 0 -3 3 3 -3'] });
  }
  // a shotgun volley on stone (fewer fragments per pellet), then the cap: a burst into the same wall
  add({ name: 'uf_i_shotgun', gun: 'r870', ammo: 5, hud: false, cmds: ['gore clear'].concat(wall(MATS.stone)), waitMs: 600, aim: [2.5, 1.0], fire: 1, afterMs: [60, 200, 500], post: ['fill air -3 0 -3 3 3 -3'] });
  add({ name: 'uf_i_burst', gun: 'm249', ammo: 100, hud: false, cmds: ['gore clear'].concat(wall(MATS.stone)), waitMs: 600, aim: [2.5, 1.0], autoMs: 1600, autoEveryMs: 400, post: ['fill air -3 0 -3 3 3 -3'] });
  // someone else's bullet striking a block at 2.5 m (scripted shooter), and the same block at 8 m (outside 3 m: nothing close)
  add({ name: 'uf_i_remote', gun: 'm4a1', ammo: 30, hud: false, cmds: ['gore clear'].concat(wall(MATS.stone), ['underfire hit 2.8']), seq: { frames: 4, everyMs: 150 }, post: ['fill air -3 0 -3 3 3 -3'] });
  add({ name: 'uf_i_off', gun: 'm4a1', ammo: 30, hud: false, cmds: ['cfg CloseImpactEffects false'].concat(wall(MATS.stone)), waitMs: 600, aim: [2.5, 1.0], fire: 1, afterMs: [60, 200], post: ['cfg CloseImpactEffects true', 'fill air -3 0 -3 3 3 -3'] });
}
if (want.has('brass')) {
  // the ground under the player (dy -1, 5 x 5) is replaced per surface; the log names the surface and the sound chosen for the landing
  const floor = (code) => `fill ${code} -2 -1 -2 2 0 2`;   // two layers: the world has snow layers on the surface block, they are replaced too
  for (const m of ['stone', 'wood', 'soil', 'sand', 'snow', 'water']) {
    add({ name: `uf_b_${m}_case`, gun: 'm4a1', ammo: 30, hud: false, cmds: [floor(MATS[m])], waitMs: 500, fire: 1, afterMs: [700], settle: 0.2 });
  }
  for (const m of ['stone', 'wood', 'soil']) {
    add({ name: `uf_b_${m}_hull`, gun: 'r870', ammo: 5, hud: false, cmds: [floor(MATS[m])], waitMs: 500, fire: 1, afterMs: [700], settle: 0.2 });
  }
  add({ name: 'uf_b_burst_stone', gun: 'm249', ammo: 100, hud: false, cmds: [floor(MATS.stone)], waitMs: 500, autoMs: 3000, autoEveryMs: 1000, post: [floor('game:soil-medium-none')] });
  add({ name: 'uf_b_off', gun: 'm4a1', ammo: 30, hud: false, cmds: ['cfg BrassSurfaceSounds false', floor(MATS.stone)], waitMs: 500, fire: 1, afterMs: [700], post: ['cfg BrassSurfaceSounds true', floor('game:soil-medium-none')] });
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', shots.length, '->', outFile);
