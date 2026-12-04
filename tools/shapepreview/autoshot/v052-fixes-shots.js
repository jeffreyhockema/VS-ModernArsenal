#!/usr/bin/env node
// v052-fixes: in-game check of the bipod fixes. M249 crouched behind a one-block wall: the bipod deploys on the ground; the same
// with the sprint key held while standing still must not flicker (client log "[ModernArsenal] bipod deploy|fold" lines).
// Usage: node v052-fixes-shots.js <out.json> <shotsDir>
'use strict';
const fs = require('fs');
const [outFile, shotsDir] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-fixes-shots.js <out.json> <shotsDir>'); process.exit(2); }
const WALL = 'fill game:rock-granite -1 0 -1 1 0 -1', CLEAR = 'fill air -2 0 -3 2 2 -1';
const b = { gun: 'm249', ammo: 95, ads: true, hud: false };
const shots = [
  { ...b, name: 'fix_ground_crouch', cmds: [CLEAR, WALL], waitMs: 600, sneak: true, crouch: true, cam: 'tpside', tpDist: 2.4, pitch: 0, settle: 1.4 },
  { ...b, name: 'fix_ground_crouch_sprintkey', sneak: true, crouch: true, standSprint: true, cam: 'tpside', tpDist: 2.4, pitch: 0, settle: 3.0, post: [CLEAR] },
];
fs.writeFileSync(outFile, JSON.stringify({ out: shotsDir, width: 960, height: 540, startDelay: 10, timeoutMinutes: 10,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.7, hud: true, cam: 'fp' }, shots }, null, 1));
