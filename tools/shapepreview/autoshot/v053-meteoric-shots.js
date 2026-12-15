#!/usr/bin/env node
// v053-meteoric: in-game check of the meteoric iron look (AutoShot). Every iron-tier gun twice, plain and built from meteoric parts
// ("camo": "meteoric" marks the given gun), with identical shots so the pairs can be put side by side: first person in daylight and in
// the torch-lit cave, third person side, then both versions together on a gun rack (block-atlas path) in daylight and in the cave, both
// dropped on the ground, and the hotbar icons. Also crafts an M1911A1 in the player's grid from meteoric parts and from mixed parts
// (the log shows "(meteoric)" on the output of the first only).
// Usage: node tools/shapepreview/autoshot/v053-meteoric-shots.js <out.json> <shotsDir> [gun,gun,...]
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v053-meteoric-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }

const GUNS = ['win21', 'marlin39a', 'r870', 'm1911'];
const MAG = { win21: 2, marlin39a: 19, r870: 4, m1911: 7 };
const only = filter ? new Set(filter.split(',')) : null;
const guns = GUNS.filter((g) => !only || only.has(g));
const V = [['iron', '-'], ['met', 'meteoric']];
const shots = [];
const add = (s) => shots.push(s);

// 1. crafting: the mark goes from the parts to the gun (M1911A1 = "Br,MG": barrel short, receiver small / mechanism, grip)
add({ name: 'craft_check', scene: 'day', hud: false, hotbar: [], cmds: [
  'grid gunpart-barrelshort-iron!met gunpart-receiversmall-iron!met - gunpart-mechanism-iron!met gunpart-grip - - - -',
  'grid gunpart-barrelshort-iron gunpart-receiversmall-iron!met - gunpart-mechanism-iron!met gunpart-grip - - - -',
  'grid gunpart-barrelshort-steel gunpart-receiversmall-iron!met - gunpart-mechanism-iron!met gunpart-grip - - - -',
  'grid - - - - - - - - -'], settle: 0.5 });

// 2. per scene (day, then the cave: the cave scene must be visited ONCE, a second "scene cave" lands on its roof, because the scene height is
//    taken from the rain map): first and third person, both versions on a gun rack (plain left / top, meteoric right / below), dropped
const pairs = (list) => list.flatMap((g) => [g, g + '@meteoric']);
for (const scene of ['day', 'cave']) {
  for (const g of guns) for (const [v, camo] of V) {
    add({ name: `${g}_${scene}_fp_${v}`, scene, gun: g, ammo: MAG[g], camo, hud: false, yaw: 180, pitch: 0, settle: 1.0 });
    if (scene === 'day') add({ name: `${g}_${scene}_tpside_${v}`, scene, gun: g, ammo: MAG[g], camo, hud: false, cam: 'tpside', tpDist: 2.0, yaw: 180, pitch: 0, settle: 1.2 });
  }
  const clearAir = scene === 'day' ? ['fill air -3 0 -5 4 3 -1'] : [];   // the cave room is empty already
  add({ name: `drop_${scene}`, scene, hud: false, hotbar: ['game:stick'], cmds: clearAir.concat(['clear',
    'dropat gun-win21 -0.55 0.05 -2.6', 'dropat gun-win21!met 0.55 0.05 -2.6', 'dropat gun-m1911 -0.4 0.05 -1.9', 'dropat gun-m1911!met 0.4 0.05 -1.9']),
    waitMs: 1500, cam: 'fp', yaw: 180, pitch: 45, fov: 40, settle: 1.5 });   // round 1: at 0.9 m the creative player picked the pistols up
  if (scene === 'day') add({ name: 'hotbar_day', scene: 'day', hud: true, cmds: ['clear', 'invset hotbar 0 ' + guns.flatMap((g) => ['gun-' + g, 'gun-' + g + '!met']).join(' ')], waitMs: 800, cam: 'fp', yaw: 180, pitch: -30, settle: 1.2 });
  add({ name: `rack_${scene}_long`, scene, hud: false, hotbar: [], cmds: ['clear'].concat(clearAir, ['fill game:rock-granite -1 0 -3 1 2 -3', 'rack 0 0 -2 north ' + pairs(['win21', 'marlin39a']).join(' ')]), waitMs: 800, cam: 'fp', yaw: 180, pitch: 18, fov: 30, settle: 1.2 });
  add({ name: `rack_${scene}_r870`, scene, hud: false, hotbar: [], cmds: ['rack 0 0 -2 north ' + pairs(['r870']).join(' ') + ' - -'], waitMs: 800, cam: 'fp', yaw: 180, pitch: 18, fov: 30, settle: 1.2 });
}

const list = {
  out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 15,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true },
  shots,
};
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', shots.length, '->', outFile);
