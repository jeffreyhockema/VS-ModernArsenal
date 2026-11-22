#!/usr/bin/env node
// Shot list for the 0.5 ammo work (docs/reports/v05-ammo.md): the new ammo icons, the case wear tiers and primers in the hotbar,
// the handbook pages (Ballistics & loads, Handloading, a reload recipe) and the case tiers recovered after firing reloaded rounds.
// Usage: node tools/shapepreview/autoshot/make-ammo-shotlist.js <out.json> <shotsDir>
'use strict';
const fs = require('fs'), path = require('path');
const [outFile, shotsDir] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: make-ammo-shotlist.js <out.json> <shotsDir>'); process.exit(1); }
const stack = (code, n, slot, tier) => `stack modernarsenal:${code} ${n} ${slot}${tier ? ' ' + tier : ''}`;
const shots = [];
const add = (s) => shots.push(s);
add({ name: 'ammo_icons_a', scene: 'wall', hud: true, settle: 1.2, cmds: [
  stack('ammo-9mm-sub', 16, 0), stack('ammo-556-m193', 30, 1), stack('ammo-556-match', 12, 2), stack('ammo-45acp-plusp', 20, 3), stack('ammo-762x39-brass', 20, 4),
  stack('ammo-762x39', 30, 5), stack('ammo-762x51-match', 10, 6), stack('ammo-12ga-buck4', 8, 7), stack('ammo-12ga', 8, 8), stack('ammo-556', 30, 9)] });
add({ name: 'ammo_icons_b_cases_primers', scene: 'wall', hud: true, settle: 1.2, cmds: [
  stack('casing-556', 24, 0), stack('casing-556-worn', 18, 1), stack('casing-556-tired', 9, 2), stack('hull-12ga', 8, 3), stack('hull-12ga-worn', 6, 4), stack('hull-12ga-tired', 3, 5),
  stack('primer', 20, 6), stack('primer-smallrifle', 20, 7), stack('primer-largerifle', 20, 8), stack('primer-50bmg', 20, 9)] });
add({ name: 'handbook_ballistics', scene: 'wall', handbook: 'modernarsenal-ballistics', settle: 1.2 });
add({ name: 'handbook_handloading', scene: 'wall', handbook: 'modernarsenal-handloading', settle: 1.2 });
add({ name: 'handbook_reload_recipe', scene: 'wall', handbook: 'item-modernarsenal:ammo-556-match', settle: 1.2 });
add({ name: 'handbook_casing_worn', scene: 'wall', handbook: 'item-modernarsenal:casing-556-worn', settle: 1.2 });
// fire a magazine of reloaded rounds (case tier 2 = loaded in a worn case): the recovered cases come back worn or tired
add({ name: 'wear_fire_m4a1', scene: 'wall', gun: 'm4a1', ammo: -1, hold: 1.5, cmds: ['tier 2'], post: ['count modernarsenal:casing-'], afterMs: [600] });
add({ name: 'wear_fire_r870', scene: 'wall', gun: 'r870', ammo: -1, fire: 4, fireGap: 25, cmds: ['tier 1'], post: ['count modernarsenal:hull-'], afterMs: [1500] });
const list = { out: path.resolve(shotsDir), width: 1600, height: 900, startDelay: 12, timeoutMinutes: 30, defaults: { yaw: 180, pitch: 0, settle: 0.7, hud: true, cam: 'fp' }, shots };
fs.mkdirSync(path.dirname(path.resolve(outFile)), { recursive: true });
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log(`${shots.length} shots -> ${outFile}`);
