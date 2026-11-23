#!/usr/bin/env node
// v06p-ads: in-game ADS sight-picture check of the 15 older guns (default FOV), each optic guns also with red dot / ACOG / scope,
// and the M4A1 with the M203 in grenade mode. Usage: node v06p-ads-shots.js <out.json> <shotsDir> [gun,gun,...]
//        powershell -File tools/shapepreview/autoshot/v06p-ads-run.ps1 -Tag before|after
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v06p-ads-shots.js <out.json> <shotsDir> [gun,...]'); process.exit(2); }
const GUNS = ['m1911', 'm9', 'deagle', 'mp5', 'ump45', 'm4a1', 'ak47', 'scarh', 'r870', 'spas12', 'm40a3', 'barrett', 'm249', 'rpg7', 'm79'];
const OPTIC = new Set(['mp5', 'ump45', 'm4a1', 'ak47', 'scarh', 'r870', 'spas12', 'm249']);
const only = filter ? new Set(filter.split(',')) : null;
const shots = [];
for (const id of GUNS) {
  if (only && !only.has(id)) continue;
  const b = { gun: id, ammo: id === 'rpg7' || id === 'm79' ? 1 : 5, ads: true, settle: 1.2 };
  shots.push(Object.assign({ name: id + '_ads' }, b));
  if (OPTIC.has(id)) for (const o of ['reddot', 'acog', 'scope']) shots.push(Object.assign({ name: id + '_ads_' + o, att: [o] }, b));
  if (id === 'm4a1') shots.push(Object.assign({ name: id + '_ads_m203', att: ['m203'], cmds: ['gl on load fmj'], waitMs: 600 }, b));
}
const list = { out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 20, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
