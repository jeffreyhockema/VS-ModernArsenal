#!/usr/bin/env node
// v0.700: in-game check of the sawn-off, TT-33 and MG 42 (hip, sights, fire, both reloads, third person), the Thompson's drum and its
// reloads from empty, and the bench's "Saw off barrels" button. Survival mode with real ammo stacks.
// Usage: node tools/shapepreview/autoshot/v0601-guns-shots.js <out.json> <shotsDir> [set,set,...]   (sets: sawnoff tt33 mg42 thompson bench)
//        powershell -File tools/shapepreview/autoshot/v0601-guns-run.ps1   (takes the client locks, runs, cleans up)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v0601-guns-shots.js <out.json> <shotsDir> [set,...]'); process.exit(2); }
const only = filter ? new Set(filter.split(',')) : null;
const want = (s) => !only || only.has(s);
const shots = [];
const add = (s) => shots.push(s);

// live reload captures: [frames, everyMs]
const G = {
  sawnoff: { mag: 2, ammo: '12ga', partial: [8, 180], empty: [10, 220] },
  tt33: { mag: 8, ammo: '762x25', partial: [7, 230], empty: [8, 260] },
  mg42: { mag: 50, ammo: '792x57', partial: [14, 480], empty: [15, 480], auto: true },
};
for (const [id, g] of Object.entries(G)) {
  if (!want(id)) continue;
  const stack = `stack modernarsenal:ammo-${g.ammo} 60 1`;
  add({ name: id + '_00hip', gun: id, ammo: g.mag, cmds: ['clear', stack], settle: 1 });
  add({ name: id + '_01ads', gun: id, ammo: g.mag, ads: true, settle: 1 });
  if (g.auto) add({ name: id + '_02auto', gun: id, ammo: g.mag, autoMs: 700, autoEveryMs: 200 });
  else add({ name: id + '_02fire', gun: id, ammo: g.mag, fire: 2, afterMs: [120] });
  add({ name: id + '_03partial', gun: id, ammo: Math.max(1, g.mag >> 1), cmds: [stack], reloadKey: 'tap', settle: 0.5, seq: { frames: g.partial[0], everyMs: g.partial[1] }, waitMs2: 800 });
  add({ name: id + '_04empty', gun: id, ammo: 0, cmds: [stack], reloadKey: 'tap', settle: 0.5, seq: { frames: g.empty[0], everyMs: g.empty[1] }, waitMs2: 1000 });
  add({ name: id + '_04fireafter', gun: id, ammo: 0, fire: 1, settle: 0.5, afterMs: [150] });   // same gun spec: the reloaded gun fires
  for (const cam of ['tpfront', 'tpside']) add({ name: id + '_05' + cam, gun: id, ammo: g.mag, cam, settle: 1 });
}
if (want('thompson')) {
  const stack = 'stack modernarsenal:ammo-45acp 60 1', drum = ['drum50'];
  add({ name: 'thompson_00drum', gun: 'thompson', att: drum, ammo: 50, cmds: ['clear', stack], settle: 1 });
  for (const cam of ['tpfront', 'tpside']) add({ name: 'thompson_01drum_' + cam, gun: 'thompson', att: drum, ammo: 50, cam, settle: 1 });
  add({ name: 'thompson_02drumempty', gun: 'thompson', att: drum, ammo: 0, cmds: [stack], reloadKey: 'tap', settle: 0.5, seq: { frames: 14, everyMs: 400 }, waitMs2: 1000 });
  add({ name: 'thompson_02drumfire', gun: 'thompson', att: drum, ammo: 0, fire: 1, settle: 0.5, afterMs: [150] });
  add({ name: 'thompson_03stickempty', gun: 'thompson', ammo: 0, cmds: [stack], reloadKey: 'tap', settle: 0.5, seq: { frames: 10, everyMs: 300 }, waitMs2: 1000 });
}
if (want('bench')) {
  const bench = 'bench 0 0 -2 north ';
  const b = { hud: true, hotbar: [], waitMs: 1800, settle: 0.6 };
  add({ ...b, name: 'bench_00nosaw', cmds: ['clear', bench + 'win21'], ui: 'bench' });
  add({ ...b, name: 'bench_01ready', cmds: [bench + 'win21', 'item game:saw-copper 2'], ui: 'bench' });
  add({ ...b, name: 'bench_02confirm', cmds: [bench + 'win21', 'item game:saw-copper 2'], ui: 'bench-saw:1' });
  add({ ...b, name: 'bench_03cut', cmds: [bench + 'win21', 'item game:saw-copper 2'], ui: 'bench-saw:2', waitMs: 2600 });
}
if (shots.length) shots[0].cmds = ['/gamemode survival'].concat(shots[0].cmds || []);
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 20, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
