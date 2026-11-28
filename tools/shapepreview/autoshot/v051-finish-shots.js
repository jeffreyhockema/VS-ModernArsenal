#!/usr/bin/env node
// v051-art-finish: in-game ADS check of the scope / ACOG / PGO-7 overlays at 1600x900. Usage: node v051-finish-shots.js <out.json> <shotsDir>
'use strict';
const fs = require('fs');
const [outFile, shotsDir] = process.argv.slice(2);
const b = { ammo: 5, ads: true, settle: 1.2 };
const shots = [
  Object.assign({ name: 'm40a3_ads', gun: 'm40a3' }, b),
  Object.assign({ name: 'barrett_ads', gun: 'barrett' }, b),
  Object.assign({ name: 'm4a1_ads_acog', gun: 'm4a1', att: ['acog'] }, b),
  Object.assign({ name: 'm4a1_ads_scope', gun: 'm4a1', att: ['scope'] }, b),
  Object.assign({ name: 'rpg7_ads', gun: 'rpg7', ammo: 1, ads: true, settle: 1.2 }),
];
fs.writeFileSync(outFile, JSON.stringify({ out: shotsDir, width: 1600, height: 900, startDelay: 10, timeoutMinutes: 15, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots }, null, 1));
