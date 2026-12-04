#!/usr/bin/env node
// v052-heavy: in-game check of the machine gun pack (AutoShot).
//  - Bipods (M249, BAR, Lewis): a 3-wide granite wall one block high right in front of the player. Standing with ADS (too low: folded),
//    crouched with ADS (real sneak key: the Ground rule) and standing at a block + slab (the Ledge rule), first and third person.
//    The client logs every deploy / fold click ("[ModernArsenal] bipod ..." in client-main.log, dev harness only).
//  - The Thompson 50-round drum: hip, ADS, third person, the drum reload (frozen keyframes and a live reload from empty),
//    on the gun rack and slung on the back.
//  - Barrel smoke: a long M249 burst, then the cooling barrel in third and first person ("barrel heat ..." log lines every 10 rounds).
// Usage: node tools/shapepreview/autoshot/v052-heavy-shots.js <out.json> <shotsDir> [bipod,drum,smoke]
//        powershell -File tools/shapepreview/autoshot/v052-heavy-run.ps1   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v052-heavy-shots.js <out.json> <shotsDir> [bipod,drum,smoke]'); process.exit(2); }
const only = filter ? new Set(filter.split(',')) : null;
const want = (k) => !only || only.has(k);

const WALL = 'fill game:rock-granite -1 0 -1 1 0 -1';
const SLAB = 'fill game:cobblestoneslab-granite-down-free -1 1 -1 1 1 -1';
const GLASS = 'fill game:glass-plain -1 0 -1 1 0 -1', GLASS_SLAB = 'fill game:glassslab-plain-down-free -1 1 -1 1 1 -1';
const CLEAR = 'fill air -2 0 -3 2 2 -1';
const shots = [];
const add = (s) => shots.push(s);

if (want('bipod')) {
  const MAG = { m249: 100, bar: 20, lewis: 47 };
  for (const g of ['m249', 'bar', 'lewis']) {
    const b = { gun: g, ammo: MAG[g] - 5, ads: true, hud: false };
    // standing at a one-block wall: too low for the standing rule, the legs stay folded
    add({ ...b, name: g + '_1fold_fp', cmds: [CLEAR, WALL], waitMs: 600, settle: 1.2 });
    add({ ...b, name: g + '_1fold_tpside', cam: 'tpside', tpDist: 2.4, pitch: 0, settle: 0.8 });
    // crouched behind the wall: the Ground rule
    add({ ...b, name: g + '_2ground_fp', sneak: true, crouch: true, waitMs: 600, settle: 1.4 });
    add({ ...b, name: g + '_2ground_tpside', sneak: true, crouch: true, cam: 'tpside', tpDist: 2.4, pitch: 0, settle: 0.8 });
    add({ ...b, name: g + '_2ground_tpfront', sneak: true, crouch: true, cam: 'tpfront', tpDist: 2.6, pitch: 0, settle: 0.8 });
    // the same through a glass wall: the third-person legs inside the support
    add({ ...b, name: g + '_2ground_glass_tpside', sneak: true, crouch: true, cmds: [CLEAR, GLASS], waitMs: 600, cam: 'tpside', tpDist: 2.4, pitch: 0, settle: 1.2 });
    add({ ...b, name: g + '_2ground_glass_tpclose', sneak: true, crouch: true, cam: 'tpside', tpDist: 1.4, pitch: 0, settle: 0.8 });
    add({ ...b, name: g + '_2ground_glass_tpfront', sneak: true, crouch: true, cam: 'tpfront', tpDist: 2.6, pitch: 0, settle: 0.8 });
    // a reload keeps a standing bipod: the sights drop and the first-person legs show
    add({ ...b, name: g + '_2ground_reload', sneak: true, crouch: true, cmds: [CLEAR, WALL], waitMs: 600, settle: 1.2, reloadKey: 'tap', seq: { frames: 6, everyMs: 350 }, waitMs2: 2500 });
    // standing at a block and a slab: the Ledge rule
    add({ ...b, name: g + '_3ledge_fp', cmds: [SLAB], waitMs: 600, settle: 1.4 });
    add({ ...b, name: g + '_3ledge_tpside', cam: 'tpside', tpDist: 2.4, pitch: 0, settle: 0.8 });
    add({ ...b, name: g + '_3ledge_glass_tpside', cmds: [CLEAR, GLASS, GLASS_SLAB], waitMs: 600, cam: 'tpside', tpDist: 2.4, pitch: 0, settle: 1.2 });
    add({ ...b, name: g + '_3ledge_glass_tpclose', cam: 'tpside', tpDist: 1.4, pitch: 0, settle: 0.8 });
    // hip fire folds it again
    add({ ...b, name: g + '_4hip_tpside', ads: false, cam: 'tpside', tpDist: 2.4, pitch: 0, settle: 1.2, post: [CLEAR] });
  }
}

if (want('drum')) {
  const d = { gun: 'thompson', att: ['drum50'], ammo: 50, hud: false };
  add({ ...d, name: 'tommy_drum_hip', cmds: [CLEAR], settle: 1.0 });
  add({ ...d, name: 'tommy_drum_ads', ads: true, settle: 1.0 });
  add({ ...d, name: 'tommy_drum_tpside', cam: 'tpside', tpDist: 2.2, pitch: 5, hud: false });
  add({ ...d, name: 'tommy_drum_tpfront', cam: 'tpfront', tpDist: 2.4, pitch: 5, hud: false });
  add({ ...d, name: 'tommy_drum_inspect', clip: 'inspect', clipSeconds: 3.0, clipT: [0.3, 0.5, 0.7], hud: false, settle: 0.6 });
  add({ ...d, name: 'tommy_drum_k', clip: 'tommy-drum-empty', clipSeconds: 4.0, clipT: [0.15, 0.35, 0.55, 0.75, 0.92], settle: 0.6 });
  add({ ...d, name: 'tommy_drum_live', ammo: 1, fire: 1, settle: 0.6 });
  add({ ...d, name: 'tommy_drum_reload', ammo: 1, reloadKey: 'tap', settle: 0.4, seq: { frames: 10, everyMs: 400 }, waitMs2: 1200 });
  add({ name: 'tommy_drum_rack', hud: false, hotbar: [], cmds: ['fill air -3 0 -5 4 3 -1', 'fill game:rock-granite -1 0 -3 1 2 -3', 'rack 0 0 -2 north thompson+drum50 thompson - -'], waitMs: 800, cam: 'fp', yaw: 180, pitch: 20, settle: 1 });
  add({ name: 'tommy_drum_sling', hud: false, hotbar: [], cmds: ['/maholster equip', '/maholster sling thompson drum50'], waitMs: 1500, cam: 'tp', tpDist: 2.4, pitch: 8 });
  add({ name: 'tommy_drum_sling_side', hud: false, cam: 'tpside', tpDist: 2.4, pitch: 5, post: ['/maholster sling - -'] });
}

if (want('smoke')) {
  const m = { gun: 'm249', ammo: 100, hud: false, scene: 'day' };
  add({ ...m, name: 'smoke_0cold', cmds: [CLEAR, 'fill air -3 0 -5 4 3 -1'], cam: 'tpside', tpDist: 2.0, pitch: 15, settle: 1.0 });
  add({ ...m, name: 'smoke_1burst', cam: 'tpside', tpDist: 2.0, pitch: 15, autoMs: 10000, autoEveryMs: 3300 });
  for (const [n, t] of [['a', 0.4], ['b', 0.8], ['c', 0.8], ['d', 1.2]]) add({ ...m, name: 'smoke_2tp_' + n, cam: 'tpside', tpDist: 2.0, pitch: 15, settle: t });
  add({ ...m, name: 'smoke_3fp', cam: 'fp', pitch: 15, settle: 0.4 });
  add({ ...m, name: 'smoke_4fp_late', cam: 'fp', pitch: 15, settle: 1.5 });
}

const list = {
  out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 20,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.7, hud: true, cam: 'fp' },
  shots,
};
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', shots.length, '->', outFile);
