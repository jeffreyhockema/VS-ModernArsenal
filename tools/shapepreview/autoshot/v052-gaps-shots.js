#!/usr/bin/env node
// v052-gaps: AutoShot shot list for the third-person gaps (docs/reports/v052-gaps.md):
//   stab    the bayonet thrust in third person (side, back, front), frame sequences
//   block   the thrust into granite cobblestone (loose rock collapses: UnstableRock), oak planks, soil and a steel target (first person, chips / sparks; the log proves the sound)
//   draw    rifle from the sling over the shoulder and back, pistol from the hip holster and back (side view, frame sequences)
//   sling   slung rifles with a bayonet and the long guns (Barrett, Lewis, M249, SMLE): back, looking up (side view), crouched, walking, sprinting
// Usage: node v052-gaps-shots.js <list.json> <outDir> [sets=stab,block,draw,sling]
'use strict';
const fs = require('fs'), path = require('path');
const [listFile, outDir, setsArg] = process.argv.slice(2);
const sets = (setsArg || 'stab,block,draw,sling').split(',');
const shots = [];
const add = (s) => shots.push(Object.assign({ hud: false, scene: 'day' }, s));

if (sets.includes('stab')) {
  const ak = { gun: 'ak47', att: ['bayonet-6kh2'], ammo: 30 };
  add({ ...ak, name: 'stab_side', cam: 'tpside', tpDist: 2.3, settle: 1.2, bayonet: true, seq: { frames: 12, everyMs: 45 } });
  add({ ...ak, name: 'stab_back', cam: 'tp', tpDist: 2.5, pitch: 6, settle: 1.2, bayonet: true, seq: { frames: 10, everyMs: 50 } });
  add({ gun: 'm4a1', att: ['bayonet-m9'], ammo: 30, name: 'stab_m4_front', cam: 'tpfront', tpDist: 2.5, settle: 1.2, bayonet: true, seq: { frames: 10, everyMs: 50 } });
}
if (sets.includes('block')) {
  const ak = { gun: 'ak47', att: ['bayonet-6kh2'], ammo: 30 };
  for (const [mat, code] of [['stone', 'game:cobblestone-granite'], ['wood', 'game:planks-oak-ud'], ['soil', 'game:soil-medium-none'], ['metal', 'modernarsenal:steeltarget-north']]) {
    // a block 2 north of the player at chest height (yaw 180 = north); the thrust reaches it (2.8 blocks from the eye)
    add({ ...ak, name: 'block_' + mat, cam: 'fp', yaw: 180, pitch: 12, cmds: ['placeblock ' + code + ' 0 1 -2'], waitMs: 500, settle: 1.1, bayonet: true, seq: { frames: 6, everyMs: 60 } });
  }
  add({ ...ak, name: 'block_stone_tp', cam: 'tpside', tpDist: 2.4, yaw: 180, pitch: 12, cmds: ['placeblock game:cobblestone-granite 0 1 -2'], waitMs: 400, settle: 1.1, bayonet: true, seq: { frames: 8, everyMs: 50 } });
  add({ ...ak, name: 'block_clear', cam: 'fp', cmds: ['placeblock air 0 1 -2'], waitMs: 300 });
}
if (sets.includes('draw')) {
  // HolsterRules.Plan: empty hand -> draw the long gun; long gun in hand -> sling it and draw the pistol (if any); pistol in hand ->
  // holster it and draw the long gun. A pure stow needs the other place empty.
  add({ name: 'draw_slung', hotbar: [], cmds: ['/maholster equip', '/maholster sling ak47 bayonet-6kh2', '/maholster holster m1911'], waitMs: 1500, cam: 'tpside', tpDist: 2.4, settle: 0.8 });
  add({ name: 'draw_rifle', cam: 'tpside', tpDist: 2.4, cmds: ['/maholster press'], settle: 0.0, seq: { frames: 16, everyMs: 60 } });
  add({ name: 'draw_swap_pistol', cam: 'tpside', tpDist: 2.2, cmds: ['/maholster press'], settle: 0.0, seq: { frames: 10, everyMs: 55 } });   // rifle to the sling, pistol from the hip
  add({ name: 'draw_swap_rifle_back', cam: 'tp', tpDist: 2.5, pitch: 6, cmds: ['/maholster press'], settle: 0.0, seq: { frames: 14, everyMs: 65 } });   // pistol to the holster, rifle over the shoulder
  add({ name: 'draw_stow_rifle', cam: 'tpside', tpDist: 2.4, cmds: ['/maholster holster -', '/maholster press'], settle: 0.0, seq: { frames: 10, everyMs: 60 } });   // pure stow (holster empty)
  add({ name: 'draw_pistol', hotbar: [], cam: 'tpside', tpDist: 2.2, cmds: ['/maholster sling - -', '/maholster holster m1911'], waitMs: 900, settle: 0.6 });
  add({ name: 'draw_pistol_go', cam: 'tpside', tpDist: 2.2, cmds: ['/maholster press'], settle: 0.0, seq: { frames: 10, everyMs: 50 } });
  add({ name: 'draw_stow_pistol', cam: 'tpside', tpDist: 2.2, cmds: ['/maholster press'], settle: 0.0, seq: { frames: 8, everyMs: 60 } });
  add({ name: 'draw_end', cam: 'tpside', tpDist: 2.4, settle: 0.8 });
}
if (sets.includes('sling')) {
  const first = [true];
  const sling = (g, a) => {
    const n = 'sling_' + g + (a === '-' ? '' : '_' + a.replace(/,/g, '-'));
    const c = first[0] ? ['/maholster equip', '/maholster holster -'] : []; first[0] = false;
    add({ name: n + '_back', hotbar: [], cmds: [...c, `/maholster sling ${g} ${a}`], waitMs: 900, cam: 'tp', tpDist: 2.3, pitch: 8 });
    // looking up, seen from the side: a camera behind the player orbits under the head when it pitches up (round 2 showed only the gun
    // or the hair); AutoShot zeroes the head yaw and turns the body with the camera, so a sideways look is left to the emulator check
    add({ name: n + '_lookup', cam: 'tpside', tpDist: 2.3, pitch: -60, settle: 0.9 });
    add({ name: n + '_crouch', cam: 'tpside', tpDist: 2.3, tpSneak: true, settle: 1.0 });
    add({ name: n + '_crouch_lookup', cam: 'tpside', tpDist: 2.3, pitch: -60, tpSneak: true, settle: 1.0 });
    add({ name: n + '_walk', cam: 'tpside', tpDist: 2.6, walk: true, settle: 1.0, seq: { frames: 3, everyMs: 180 } });
    add({ name: n + '_sprint', cam: 'tpside', tpDist: 2.6, walk: true, walkSprint: true, settle: 1.0, seq: { frames: 3, everyMs: 150 } });
    add({ name: n + '_sprint_back', cam: 'tp', tpDist: 2.6, pitch: 6, walk: true, walkSprint: true, settle: 0.8 });
  };
  sling('ak47', 'bayonet-6kh2');
  sling('m4a1', 'acog,bayonet-m9');
  for (const g of ['barrett', 'lewis', 'm249', 'smle']) sling(g, '-');
}
const list = { out: outDir, width: 1280, height: 720, startDelay: 8, timeoutMinutes: 30, defaults: { yaw: 180, pitch: 0, settle: 0.7 }, shots };
fs.mkdirSync(path.dirname(path.resolve(listFile)), { recursive: true });
fs.writeFileSync(listFile, JSON.stringify(list, null, 1));
console.log('wrote', shots.length, 'shots to', listFile);
