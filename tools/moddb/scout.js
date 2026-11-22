#!/usr/bin/env node
// Scouting shot list for the ModDB world (seed in make-world.ps1): aerial and ground views around the spawn, to pick the spots for
// shots.js. Usage: node tools/moddb/scout.js <out.json> <shotsDir> [ring=200] [cx,cz]
'use strict';
const fs = require('fs');
const [outFile, shotsDir, ringArg, centre] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: scout.js <out.json> <shotsDir> [ring] [cx,cz]'); process.exit(2); }
const ring = parseInt(ringArg || '200', 10);
const [cx, cz] = (centre || '0,0').split(',').map(Number);
const shots = [];
const add = s => shots.push(s);
const spots = [[0, 0]];
for (let a = 0; a < 360; a += 45) spots.push([Math.round(cx + ring * Math.sin(a * Math.PI / 180)), Math.round(cz + ring * Math.cos(a * Math.PI / 180))]);
for (const [x, z] of spots) {
  const tag = `x${x}_z${z}`;
  add({ name: `air_${tag}_h0`, cmds: ['fly on', `goto ${x} ${z} 45`], waitMs: 12000, yaw: 0, pitch: 14 });
  for (const h of [90, 180, 270]) add({ name: `air_${tag}_h${h}`, yaw: h, pitch: 14, settle: 1.5 });
}
fs.writeFileSync(outFile, JSON.stringify({
  out: shotsDir, width: 1920, height: 1080, startDelay: 20, timeoutMinutes: 30,
  defaults: { scene: 'day', time: 'lunch', hud: false, settle: 1.0 },
  shots: [{ name: 'gm', cmds: ['/gamemode creative'], waitMs: 500 }].concat(shots),
}, null, 1));
console.log(shots.length + 1 + ' shots -> ' + outFile);
