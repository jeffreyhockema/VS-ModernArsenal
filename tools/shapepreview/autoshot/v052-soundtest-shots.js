#!/usr/bin/env node
// v052-soundtest: in-game check of the sound test (panel, HUD strip, equip, preview, gain changes) through AutoShot.
// Usage: node v052-soundtest-shots.js <out.json> <shotsDir> [WxH]   (default 1600x900; run again with 1280x720)
// The test indices are read from src/Debug/SoundTestCatalog.cs, so the list follows the catalog.
'use strict';
const fs = require('fs');
const path = require('path');
const [outFile, shotsDir, size] = process.argv.slice(2);
const [width, height] = (size || '1600x900').split('x').map(Number);
const cat = fs.readFileSync(path.join(__dirname, '..', '..', '..', 'ModernArsenal', 'src', 'Debug', 'SoundTestCatalog.cs'), 'utf8');
const ids = [...cat.matchAll(/\b(?:Gun|Add)\("([a-z0-9-]+)", "[a-z]+"/g)].map(m => m[1]);
const ix = id => { const i = ids.indexOf(id); if (i < 0) throw new Error('no test ' + id); return i; };
const tag = `${width}x${height}`;
const shots = [];
for (const id of ['m1911', 'm249', 'gore-targets', 'flight']) shots.push({ name: `panel_${id}_${tag}`, ui: `soundtest:${ix(id)}`, settle: 1.0 });
// HUD strip while holding the equipped gun, then the key actions (the log lines show equip, preview and gain changes)
shots.push({ name: `hud_m4a1_${tag}`, ui: `soundtest-hud:${ix('m4a1')}`, settle: 2.0 });
shots.push({ name: `hud_preview_${tag}`, ui: 'soundtest-act:preview', settle: 0.5 });
shots.push({ name: `hud_nudge_up_${tag}`, ui: 'soundtest-act:nudge+', settle: 0.4 });
shots.push({ name: `hud_nudge_up2_${tag}`, ui: 'soundtest-act:nudge+', settle: 0.4 });
shots.push({ name: `hud_fire_${tag}`, fire: 2, settle: 0.4 });
shots.push({ name: `hud_nextsound_${tag}`, ui: 'soundtest-act:sound', settle: 0.4 });
shots.push({ name: `hud_nudge_down_${tag}`, ui: 'soundtest-act:nudge-', settle: 0.4 });
shots.push({ name: `hud_vanilla_${tag}`, ui: 'soundtest-act:vanilla', settle: 0.4 });
shots.push({ name: `hud_nexttest_${tag}`, ui: 'soundtest-act:next', settle: 2.0 });
shots.push({ name: `hud_end_${tag}`, ui: 'soundtest-act:end', settle: 0.5 });
fs.writeFileSync(outFile, JSON.stringify({ out: shotsDir, width, height, startDelay: 10, timeoutMinutes: 15, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots }, null, 1));
console.log('wrote', outFile, shots.length, 'shots');
