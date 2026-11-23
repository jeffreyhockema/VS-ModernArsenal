#!/usr/bin/env node
// v06g-mech: in-game check of the 1915+ gun pack actions (AutoShot). For each of the 8 guns: fire, reload from partial (real reload
// key, captured live), fire again, empty the gun, reload from empty, fire again; then frozen keyframes of every new clip. Survival
// mode with real ammo stacks, so the server's case recovery and the returned rounds show in the log ("count" commands).
// Usage: node tools/shapepreview/autoshot/v06g-mech-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v06g-mech-run.ps1   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v06g-mech-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }

// mag, ammo code, rounds to fire before the partial reload, live capture plans (frames, everyMs) for the partial / empty reloads
const G = {
  marlin39a: { mag: 19, ammo: '22lr', pre: 3, partial: [8, 250], empty: [8, 300], after: [90, 200, 320] },
  marlin336: { mag: 6, ammo: '3030', pre: 2, partial: [8, 220], empty: [12, 330], after: [120, 260, 420] },
  win21: { mag: 2, ammo: '12ga', pre: 1, partial: [10, 160], empty: [13, 180] },
  sw27: { mag: 6, ammo: '357', pre: 2, partial: [16, 300], empty: [16, 300] },
  model70: { mag: 5, ammo: '3006', pre: 2, partial: [11, 230], empty: [11, 440], after: [300, 450, 650] },
  thompson: { mag: 20, ammo: '45acp', pre: 3, partial: [9, 300], empty: [10, 300] },
  garand: { mag: 8, ammo: '3006', pre: 3, partial: [12, 230], empty: [10, 200], hold: true, after: [60, 160, 300] },
  bar: { mag: 20, ammo: '3006', pre: 3, partial: [9, 330], empty: [11, 330] },
};
const KEYFRAMES = {
  marlin39a: [['lever-cycle-39a', 0.45, [0.2, 0.4, 0.6]], ['shellInsert', 0.4, [0.3, 0.5]]],
  marlin336: [['lever-cycle-336', 0.6, [0.2, 0.4, 0.6]], ['shellInsert', 0.6, [0.3, 0.5]]],
  win21: [['break-open', 0.5, [0.3, 0.7, 1]], ['break-insert-r', 0.6, [0.2, 0.45]], ['break-insert-l', 0.6, [0.45]], ['break-close', 0.4, [0.3, 0.6]]],
  sw27: [['revolver-open', 0.45, [0.5, 1]], ['revolver-eject', 0.6, [0.3, 0.5]], ['revolver-insert', 0.5, [0.2, 0.45]], ['revolver-close', 0.4, [0.3, 0.7]], ['revolver-shot', 0.35, [0.05, 0.4]]],
  model70: [['m70-bolt-cycle', 1.1, [0.3, 0.45]], ['m70-bolt-open', 0.35, [0.45, 1]], ['m70-round-insert', 0.75, [0.3, 0.58]], ['m70-bolt-close', 0.4, [0.3, 0.6]]],
  garand: [['enbloc-ping', 0.6, [0.1, 0.3]], ['enbloc-reload', 1.7, [0.2, 0.45, 0.6, 0.8]], ['enbloc-eject-reload', 2.2, [0.15]]],
};

const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
const count = (cal) => ['count modernarsenal:ammo-' + cal, cal === '12ga' ? 'count modernarsenal:hull-' : 'count modernarsenal:casing-'];   // 12 gauge hulls are hull-12ga
let first = true;
for (const [id, g] of Object.entries(G)) {
  if (only && !only.has(id)) continue;
  const ammoStack = 'stack modernarsenal:ammo-' + g.ammo + ' 40 1';
  const fire = (name, extra) => shots.push(Object.assign({ name, gun: id, ammo: g.mag, fire: 1, settle: 0.4, afterMs: g.after }, extra || {}));
  // 1. full gun, fire a few
  shots.push({ name: id + '_00hip', gun: id, ammo: g.mag, cmds: (first ? ['/gamemode survival'] : []).concat(['clear', ammoStack]), settle: 1.0, post: count(g.ammo) });
  first = false;
  for (let i = 0; i < g.pre; i++) fire(id + '_01fire' + i, { settle: 0.9 });
  // 2. partial reload (garand: the held key ejects the clip)
  shots.push({ name: id + '_02partial', gun: id, ammo: g.mag, reloadKey: g.hold ? 'hold' : 'tap', settle: 0.3, seq: { frames: g.partial[0], everyMs: g.partial[1] }, waitMs2: 600, post: count(g.ammo) });
  if (g.hold) shots.push({ name: id + '_02tap', gun: id, ammo: g.mag, settle: 0.6, fire: 1, afterMs: [200] }, { name: id + '_02taphint', gun: id, ammo: g.mag, reloadKey: 'tap', settle: 0.1, seq: { frames: 3, everyMs: 250 } });
  fire(id + '_03fireagain', { settle: 0.8 });
  // 3. empty: a fresh gun with 1 round, fire it (the en-bloc clip pings out, the break / revolver keep the hull)
  shots.push({ name: id + '_04last', gun: id, ammo: 1, settle: 1.0, fire: 1, afterMs: g.after || [100, 250] });
  shots.push({ name: id + '_05empty', gun: id, ammo: 1, reloadKey: 'tap', settle: 0.5, seq: { frames: g.empty[0], everyMs: g.empty[1] }, waitMs2: 1500, post: count(g.ammo) });
  shots.push({ name: id + '_06fireafter', gun: id, ammo: 1, fire: 1, settle: 0.5, afterMs: [150] });
  // 4. frozen keyframes of the new clips
  for (const [clip, secs, ts] of KEYFRAMES[id] || []) shots.push({ name: id + '_k_' + clip, gun: id, ammo: g.mag, clip, clipSeconds: secs, clipT: ts, settle: 0.6 });
}
const list = {
  out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true },
  shots,
};
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
