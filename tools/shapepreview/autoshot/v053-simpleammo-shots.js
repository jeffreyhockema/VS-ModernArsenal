#!/usr/bin/env node
// v053-simpleammo: in-game proof of the Simple Ammo world option through AutoShot (run it on a world with Simple Ammo on: the run
// script writes ModConfig SimpleAmmo 1 into the scratch data path). Checks:
//   - empty guns of five calibers reload from the class rounds (pistol / rifle) in the hotbar; "count" logs what is left
//   - a gun refuses the per-caliber round in a Simple Ammo world (ammo-9mm stays untouched)
//   - the HUD shows the class name next to the load
//   - handloading: the class reload, the class primer and the class pull-down recipes match in the crafting grid, the per-caliber reload does not
//   - the handbook page and /arsenal status
// Usage: node v053-simpleammo-shots.js <out.json> <shotsDir> [only: name prefixes, comma-separated]
'use strict';
const fs = require('fs');
const [outFile, shotsDir, only = ''] = process.argv.slice(2);   // only: comma-separated shot name prefixes (a short re-check)
const shots = [];
const add = (s) => shots.push(s);

// ---------------------------------------------------------------- reload from class rounds
const reload = (gun, ammo, extra = {}) => add({
  name: 'reload_' + gun, gun, ammo: 0, cam: 'fp',
  cmds: ['/gamemode survival', 'clear', `stack modernarsenal:${ammo} 60 1`, `stack =modernarsenal:ammo-9mm 60 2`],
  reloadKey: 'tap', seq: { frames: 3, everyMs: 1800 },
  post: ['count modernarsenal:ammo-'], ...extra,
});
reload('m9', 'ammo-pistol');
reload('m1911', 'ammo-pistol-hp');
reload('deagle', 'ammo-pistol');
reload('m4a1', 'ammo-rifle');
reload('ak47', 'ammo-rifle-ap');
reload('m40a3', 'ammo-rifle-match');
// survival mode (set in the cmds): a reload takes the rounds from the hotbar, so "count" shows what it took
// fire the reloaded M4 (class round, own ballistics): a shot and the HUD after it
add({ name: 'fire_m4a1_class', gun: 'm4a1', ammo: 0, cam: 'fp', cmds: ['/gamemode survival', 'clear', 'stack modernarsenal:ammo-rifle 60 1'], reloadKey: 'tap',
  seq: { frames: 1, everyMs: 3600 } });
add({ name: 'fire_m4a1_class_shot', cam: 'fp', fire: 2, fireGap: 6, afterMs: [400], post: ['count modernarsenal:ammo-'] });

// ---------------------------------------------------------------- the per-caliber round is refused
add({ name: 'refuse_m9_9mm', gun: 'm9', ammo: 0, cam: 'fp', cmds: ['/gamemode survival', 'clear', 'stack =modernarsenal:ammo-9mm 60 1', 'stack modernarsenal:ammo-556 60 2'],
  reloadKey: 'tap', seq: { frames: 2, everyMs: 1500 }, post: ['count modernarsenal:ammo-'] });

// ---------------------------------------------------------------- handloading in the crafting grid
// class reload (iron press, tier 1): CRX / PLM / J__
add({ name: 'craft_reload_pistol', cam: 'fp', hud: true, ui: 'inventory',
  cmds: ['grid casing-pistol*30 primer-pistol*29 reloadingpress game:blastingpowder game:metalbit-lead*21 bulletmould game:metalbit-copper*4 - -'] });
add({ name: 'craft_reload_rifle', cam: 'fp', hud: true, ui: 'inventory',
  cmds: ['grid casing-rifle*20 primer-rifle*19 reloadingpress game:blastingpowder*8 game:metalbit-lead*14 bulletmould game:metalbit-copper*6 - -'] });
// the per-caliber reload of a mapped caliber is not made in this world
add({ name: 'craft_reload_9mm_gone', cam: 'fp', hud: true, ui: 'inventory',
  cmds: ['grid casing-9mm*30 primer*29 reloadingpress game:blastingpowder game:metalbit-lead*21 bulletmould game:metalbit-copper*4 - -'] });
add({ name: 'craft_reload_762x51_gone', cam: 'fp', hud: true, ui: 'inventory',
  cmds: ['grid casing-762x51*20 primer-largerifle*19 reloadingpress game:blastingpowder*8 game:metalbit-lead*14 bulletmould game:metalbit-copper*6 - -'] });
// class primer: copper bit + priming compound
add({ name: 'craft_primer_pistol', cam: 'fp', hud: true, ui: 'inventory', cmds: ['grid game:metalbit-copper primingcompound'] });
// .22 stays its own caliber, 12 gauge too
add({ name: 'reload_marlin39a_22lr', gun: 'marlin39a', ammo: 0, cam: 'fp', cmds: ['/gamemode survival', 'clear', 'stack modernarsenal:ammo-22lr 60 1'],
  reloadKey: 'tap', seq: { frames: 2, everyMs: 2500 }, post: ['count modernarsenal:ammo-'] });

// ---------------------------------------------------------------- handbook + status
add({ name: 'handbook_simpleammo', handbook: 'modernarsenal-simpleammo', hud: true });
add({ name: 'handbook_ammo_pistol', handbook: 'item-modernarsenal:ammo-pistol', hud: true });
add({ name: 'handbook_m4a1', handbook: 'item-modernarsenal:gun-m4a1', hud: true, hbScroll: 900 });
add({ name: 'status', cam: 'fp', cmds: ['/arsenal status'] });

fs.writeFileSync(outFile, JSON.stringify({ out: shotsDir, width: 1600, height: 900, startDelay: 10, timeoutMinutes: 15,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true },
  shots: only ? shots.filter((x) => only.split(',').some((p) => x.name.startsWith(p))) : shots }, null, 1));
console.log('wrote', outFile, shots.length, 'shots');
