#!/usr/bin/env node
// Shot list for the crash sweeps (docs/reports/v06-reliability.md): every handbook page and every creative tooltip of the mod.
// Usage: node tools/reliability/make-sweep-shotlist.js <out.json> <outDir> [handbook|tooltips|both] [domain]
'use strict';
const fs = require('fs'), path = require('path');
const [outFile, outDir, what = 'both', domain = 'modernarsenal'] = process.argv.slice(2);
if (!outFile || !outDir) { console.error('usage: make-sweep-shotlist.js <out.json> <outDir> [handbook|tooltips|both] [domain]'); process.exit(1); }
const shots = [];
if (what !== 'handbook') shots.push({ name: 'sweep_tooltips', sweep: 'tooltips', domain });
if (what !== 'tooltips') shots.push({ name: 'sweep_handbook', sweep: 'handbook', domain, frames: 4 });
const list = { out: path.resolve(outDir), width: 1280, height: 720, startDelay: 8, timeoutMinutes: 25, defaults: { settle: 0.2, hud: true, cam: 'fp' }, shots };
fs.mkdirSync(path.dirname(path.resolve(outFile)), { recursive: true });
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(`${shots.length} sweeps -> ${outFile}`);
