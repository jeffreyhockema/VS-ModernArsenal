#!/usr/bin/env node
// v06p-gorefix: shot list for wound marks on corpses (the "blood spots float above the corpse" report).
// Wounds are shot into a creature, it is killed, and the corpse is captured looking straight at it and slightly away, with and
// without a LIVING creature of the same type in view (they share the animator's element-pose tree), at two distances.
// Usage: node tools/gore/make-shots-corpse.js <out.json> <shotsDir> [bear|wolf|deer|all] [--relog]
//   powershell -File tools/shapepreview/autoshot/run.ps1 -DataPath <scratch> -ShotList <out.json>
// --relog: no setup, only the captures (run it a second time on the same -DataPath: the corpses were saved with the world).
'use strict';
const fs = require('fs');
const args = process.argv.slice(2);
const relog = args.includes('--relog');
const [outFile, shotsDir, which = 'bear'] = args.filter((a) => !a.startsWith('--'));
if (!outFile || !shotsDir) { console.error('usage: make-shots-corpse.js <out.json> <shotsDir> [bear|wolf|deer|all] [--relog]'); process.exit(2); }

const CREATURES = {
  bear: { code: 'game:bear-brown-adult-male', dist: 5, aimH: 0.35 },
  wolf: { code: 'game:wolf-eurasian-adult-male', dist: 5, aimH: 0.25 },
  deer: { code: 'game:deer-whitetail-adult-male', dist: 5, aimH: 0.3 },
};
const list = which === 'all' ? Object.keys(CREATURES) : [which];
const shots = [];
const add = (s) => shots.push({ scene: 'day', time: 'lunch', hud: true, ...s });

for (const key of list) {
  const c = CREATURES[key];
  const d = c.dist;
  const look = (name, extra = {}) => add({ name: `${key}_${name}`, aim: [d, c.aimH], settle: 0.8, fov: 40, ...extra });
  if (!relog) {
    // wounds: chest and head from the front, legs, then the flank
    add({ name: `${key}_shoot_front`, gun: 'm4a1', ammo: 30, cmds: ['gore clear', `spawn ${c.code} ${d} inert`], waitMs: 2500, aimAt: 'chest', fire: 5, fireGap: 10, afterMs: [400] });
    add({ name: `${key}_shoot_head`, gun: 'm4a1', ammo: 30, aimAt: 'head', fire: 1, afterMs: [300] });
    add({ name: `${key}_shoot_legs`, gun: 'm4a1', ammo: 30, aimAt: '0.25', aimLateral: 0.25, fire: 2, fireGap: 10, afterMs: [300] });
    add({ name: `${key}_shoot_flank`, gun: 'm4a1', ammo: 30, cmds: ['turn 90'], waitMs: 600, aimAt: '0.6', fire: 3, fireGap: 10, afterMs: [300] });
    add({ name: `${key}_shoot_flank2`, gun: 'm4a1', ammo: 30, aimAt: '0.45', aimLateral: -0.4, fire: 2, fireGap: 10, afterMs: [300] });
    add({ name: `${key}_alive_wounds`, gun: 'm4a1', aimAt: 'chest', settle: 0.5 });
    // kill: the corpse lies down (die animation, held)
    add({ name: `${key}_dying`, cmds: [`kill ${d}`], aim: [d, c.aimH], seq: { frames: 4, everyMs: 700 } });
  }
  // the corpse alone: crosshair on it, then off it to both sides and above it
  look('corpse_alone_on', { waitMs: relog ? 4000 : 2500 });
  look('corpse_alone_offL', { yaw: 200 });
  look('corpse_alone_offR', { yaw: 162 });
  look('corpse_alone_up', { pitch: -12 });
  // a LIVING creature of the same type 4 blocks further and 5 to the right (in view when looking straight or a little right)
  look('withlive_on', { cmds: relog ? [] : [`spawn ${c.code} ${d + 4} inert 5`], waitMs: 2500 });
  look('withlive_offL', { yaw: 200 });
  look('withlive_offR', { yaw: 162 });
  look('withlive_up', { pitch: -12 });
  // the living one out of the view frustum (turned 27 degrees left at fov 40): the corpse is at the right edge
  look('withlive_hidden', { yaw: 207 });
  // further away (teleport 6 blocks back = 12+ blocks)
  look('far_on', { cmds: ['/tp ~ ~ ~6'], waitMs: 1500, aim: [d + 6, c.aimH] });
  look('far_offL', { yaw: 195, aim: [d + 6, c.aimH] });
  look('far_offR', { yaw: 168, aim: [d + 6, c.aimH], post: ['/tp ~ ~ ~-6'] });
}

const out = { out: shotsDir.replace(/\\/g, '/'), width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.7, hud: true }, shots };
fs.mkdirSync(require('path').dirname(outFile), { recursive: true });
fs.writeFileSync(outFile, JSON.stringify(out, null, 2));
console.log('wrote ' + shots.length + ' shots -> ' + outFile);
