#!/usr/bin/env node
// v052-loudset: in-game check of the gunshot set A / B switch and the layered (> 100 %) playback through AutoShot.
// Usage: node v052-loudset-shots.js <out.json> <shotsDir> [WxH]   (default 1600x900)
// The log lines to look for (client-main.log): "gunshot set B", "preview weapon/m4a1-fire ... set B -> modernarsenal:sounds/weapon/loud/...",
// "layered weapon/loud/m4a1-fire file modernarsenal:sounds/weapon/loud/m4a1-fireN x3", and after "seta" the set-A files.
'use strict';
const fs = require('fs');
const path = require('path');
const [outFile, shotsDir, size] = process.argv.slice(2);
const [width, height] = (size || '1600x900').split('x').map(Number);
const cat = fs.readFileSync(path.join(__dirname, '..', '..', '..', 'ModernArsenal', 'src', 'Debug', 'SoundTestCatalog.cs'), 'utf8');
const ids = [...cat.matchAll(/\b(?:Gun|Add)\("([a-z0-9-]+)", "[a-z]+"/g)].map(m => m[1]);
const ix = id => { const i = ids.indexOf(id); if (i < 0) throw new Error('no test ' + id); return i; };
const tag = `${width}x${height}`;
const act = (name, cmd, settle = 0.4) => ({ name: `${name}_${tag}`, ui: 'soundtest-act:' + cmd, settle });
const shots = [];
// panel: set A, then B selected, a gain in the layered zone and a preference
shots.push({ name: `panel_m4a1_setA_${tag}`, ui: `soundtest:${ix('m4a1')}`, settle: 1.0 });
shots.push(act('panel_setb', 'setb', 0.8));
shots.push(act('panel_gain250', 'gain=250', 0.8));
shots.push(act('panel_preferB', 'prefer=B', 0.8));
// the harness closes the panel after each ui shot: reopen it to show set B, 250 % (x3) and the preference
shots.push({ name: `panel_m4a1_setB_${tag}`, ui: `soundtest:${ix('m4a1')}`, settle: 1.0 });
// HUD strip with the equipped M4A1: set B at 250 % (3 voices), fire, preview; set A, fire; back to 100 %, fire (no layering)
shots.push({ name: `hud_m4a1_${tag}`, ui: `soundtest-hud:${ix('m4a1')}`, settle: 2.0 });
shots.push(act('hud_setb', 'setb', 0.6));
shots.push({ name: `hud_fire_b_${tag}`, fire: 2, settle: 0.6 });
shots.push(act('hud_preview_b', 'preview', 0.6));
shots.push(act('hud_toggle_a', 'toggleset', 0.6));
shots.push({ name: `hud_fire_a_${tag}`, fire: 2, settle: 0.6 });
shots.push(act('hud_gain150', 'gain=150', 0.4));
shots.push({ name: `hud_fire_a150_${tag}`, fire: 1, settle: 0.6 });
shots.push(act('hud_gain100', 'gain=100', 0.4));
shots.push(act('hud_toggle_b', 'toggleset', 0.6));
shots.push({ name: `hud_fire_b100_${tag}`, fire: 1, settle: 0.6 });
// a non-gun sound above 100 % through the UI path (PlayUi) is covered by the unit math; end the session (set A again)
shots.push(act('hud_end', 'end', 0.5));
shots.push({ name: `after_end_fire_${tag}`, fire: 1, settle: 0.6 });
fs.writeFileSync(outFile, JSON.stringify({ out: shotsDir, width, height, startDelay: 10, timeoutMinutes: 15, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots }, null, 1));
console.log('wrote', outFile, shots.length, 'shots');
