#!/usr/bin/env node
// v0.700: in-game check of the per-gun extended magazines, the smaller pistol attachments and the Simple Ammo handbook.
// Usage: node tools/shapepreview/autoshot/v0601-attach-shots.js <out.json> <shotsDir> [set,set,...]   (sets: mags pistol book)
//        powershell -File tools/shapepreview/autoshot/v0601-attach-run.ps1 [-Classic]   (takes the client locks, runs, cleans up)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v0601-attach-shots.js <out.json> <shotsDir> [set,...]'); process.exit(2); }
const only = filter ? new Set(filter.split(',')) : null;
const want = (s) => !only || only.has(s);
const shots = [];
const add = (s) => shots.push(s);
const ext = ['extmag'];
const guns = { m1911: 10, m9: 20, deagle: 10, mp5: 40, ump45: 30, thompson: 30, m4a1: 40, ak47: 40, scarh: 30, m40a3: 10, barrett: 10 };
if (want('mags')) {
  for (const [id, mag] of Object.entries(guns)) {
    add({ name: 'mag_' + id + '_hip', gun: id, att: ext, ammo: mag, settle: 0.8 });
    add({ name: 'mag_' + id + '_tpside', gun: id, att: ext, ammo: mag, cam: 'tpside', settle: 0.8 });
  }
  add({ name: 'mag_m4a1_plain', gun: 'm4a1', ammo: 30, cam: 'tpside', settle: 0.8 });
  add({ name: 'mag_m4a1_camo', gun: 'm4a1', att: ext, camo: 'woodland', ammo: 40, cam: 'tpside', settle: 0.8 });
  add({ name: 'mag_ak47_drop', gun: 'ak47', att: ext, ammo: 40, drop: true, settle: 0.8 });
  for (const [id, ammo] of [['m4a1', 'rifle'], ['ak47', 'rifle'], ['m9', 'pistol']])
    add({ name: 'mag_' + id + '_reload', gun: id, att: ext, ammo: 0, cmds: [`stack modernarsenal:ammo-${ammo} 60 1`], reloadKey: 'tap', settle: 0.5, seq: { frames: 9, everyMs: 350 }, waitMs2: 800 });
}
if (want('pistol')) {
  for (const id of ['m9', 'm1911']) {
    add({ name: 'pistol_' + id + '_hip', gun: id, att: ['suppressor', 'laser'], settle: 0.8 });
    add({ name: 'pistol_' + id + '_tpside', gun: id, att: ['suppressor', 'laser'], cam: 'tpside', settle: 0.8 });
  }
  add({ name: 'pistol_m9_ads', gun: 'm9', att: ['suppressor', 'laser'], ads: true, settle: 0.8 });
  add({ name: 'pistol_m4a1_hip', gun: 'm4a1', att: ['suppressor', 'laser'], settle: 0.8 });
}
if (want('book')) {
  for (const [n, page] of Object.entries({ ammo: 'modernarsenal-ammo', handloading: 'modernarsenal-handloading', simple: 'modernarsenal-simpleammo', redirect556: 'item-modernarsenal:ammo-556', redirectcase: 'item-modernarsenal:casing-9mm', rifle: 'item-modernarsenal:ammo-rifle' }))
    add({ name: 'book_' + n, handbook: page, hud: true, waitMs: 900, settle: 0.6 });
  for (const p of require('../../datagen/handbook-layout.js').PAGES.map((x) => x[0])) for (const y of [0, 700])   // every guide page: top and further down
    add({ name: 'guide_' + p + '_' + y, handbook: 'modernarsenal-' + p, hud: true, hbScroll: y, waitMs: 700, settle: 0.4 });
  add({ name: 'book_ap', handbook: 'item-modernarsenal:ammo-rifle-ap', hud: true, waitMs: 900, settle: 0.6 });
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 15, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
