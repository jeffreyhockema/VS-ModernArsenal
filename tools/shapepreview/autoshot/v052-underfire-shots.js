#!/usr/bin/env node
// v052-underfire: in-game check of suppression (scripted shooter and blast without a shooter), close impacts (own shots at walls within 3 m by
// material, plus a scripted remote hit) and brass by surface (cases and hulls over stone, planks, soil, sand, snow, water; an M249 burst for the
// voice cap). Sound is muted in the harness: the proof of the sounds is the log lines ("brass landing", "close impact snap", "suppression").
// Usage: node tools/shapepreview/autoshot/v052-underfire-shots.js <out.json> <shotsDir> [set]   sets: suppress, impact, brass (default: all)
//        powershell -File tools/shapepreview/autoshot/v052-underfire-run.ps1   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, setArg] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-underfire-shots.js <out.json> <shotsDir> [set]'); process.exit(2); }
const want = new Set((setArg || 'suppress,impact,brass').split(','));
const shots = [], add = (s) => shots.push(s);
const MATS = { stone: 'game:rock-granite', wood: 'game:planks-oak-ud', soil: 'game:soil-medium-none', snow: 'game:snowblock', sand: 'game:sand-granite', water: 'game:water-still-7' };
const wall = (code) => [`fill air -3 0 -3 3 3 -3`, `fill ${code} -2 0 -3 2 2 -3`];

add({ name: 'uf_load', gun: 'm4a1', ammo: 30, hud: false, settle: 1.2 });

if (want.has('suppress')) {
  add({ name: 'uf_s00_base', gun: 'm4a1', ammo: 30, hud: false, settle: 0.6 });
  // one close rifle round, then five in a burst: vignette builds up, flinches in the log, then decays (half-life 3 s)
  add({ name: 'uf_s01_pass1', gun: 'm4a1', ammo: 30, hud: true, cmds: ['suppress pass 0.6'], settle: 0.12 });
  add({ name: 'uf_s02_burst', gun: 'm4a1', ammo: 30, hud: true, cmds: ['suppress pass 0.5', 'suppress pass 0.4', 'suppress pass 0.7', 'suppress pass 0.3', 'suppress pass 0.6'], seq: { frames: 6, everyMs: 650 } });
  add({ name: 'uf_s03_pistol', gun: 'm4a1', ammo: 30, hud: true, cmds: ['suppress pass 0.6 m1911 ammo-45acp', 'suppress pass 0.6 barrett ammo-50bmg'], settle: 0.15 });
  add({ name: 'uf_s04_miss', gun: 'm4a1', ammo: 30, hud: true, cmds: ['suppress pass 4.5'], settle: 0.3 });   // beyond 3 m: no suppression (crack only)
  add({ name: 'uf_s05_blast_near', gun: 'm4a1', ammo: 30, hud: true, cmds: ['suppress blast 4 3 0 3'], seq: { frames: 4, everyMs: 500 } });
  add({ name: 'uf_s06_blast_mid', gun: 'm4a1', ammo: 30, hud: true, cmds: ['suppress blast 4 9 0 0'], settle: 0.2 });
  add({ name: 'uf_s07_blast_far', gun: 'm4a1', ammo: 30, hud: true, cmds: ['suppress blast 4 30 0 0'], settle: 0.4 });   // out of reach: nothing
  add({ name: 'uf_s08_off', gun: 'm4a1', ammo: 30, hud: true, cmds: ['cfg SuppressionEffect 0', 'suppress pass 0.4', 'suppress blast 4 2 0 2'], settle: 0.3, post: ['cfg SuppressionEffect 1'] });
  add({ name: 'uf_s09_ads', gun: 'm4a1', ammo: 30, hud: true, ads: true, cmds: ['suppress pass 0.5'], settle: 0.15 });
}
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
  add({ name: 'uf_i_remote', gun: 'm4a1', ammo: 30, hud: false, cmds: ['gore clear'].concat(wall(MATS.stone), ['suppress hit 2.8']), seq: { frames: 4, everyMs: 150 }, post: ['fill air -3 0 -3 3 3 -3'] });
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
