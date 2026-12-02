#!/usr/bin/env node
// v052-m4sight: M4A1 iron-sight check: hip + ADS with far targets (50 m 1x2 post, 100 m 2x4 pillar, dead ahead) and a near one (10 m).
// Usage: node v052-m4sight-shots.js <out.json> <shotsDir>
'use strict';
const fs = require('fs');
const [outFile, shotsDir] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-m4sight-shots.js <out.json> <shotsDir>'); process.exit(2); }
const B = 'game:rock-granite';

const near = [`fill ${B} 0 0 -10 0 1 -10`];
const b = { gun: 'm4a1', ammo: 5, settle: 1.2 };
const shots = [];
const add = (name, o, cmds) => shots.push(Object.assign({ name }, b, o, cmds ? { cmds, waitMs: 1200 } : {}));
add('m4a1_far_hip', { ads: false }, ['fill ' + B + ' 0 0 -100 1 3 -100', `fill ${B} 0 0 -50 0 1 -50`]);
add('m4a1_far_ads', { ads: true });
add('m4a1_far_ads_m203', { ads: true, att: ['m203'], cmds: ['gl on load fmj'], waitMs: 600 });
add('m4a1_near_hip', { ads: false }, near);
add('m4a1_near_ads', { ads: true });
const list = { out: shotsDir, width: 1600, height: 900, startDelay: 10, timeoutMinutes: 15, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: false }, shots };
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(outFile + ': ' + shots.length + ' shots');
