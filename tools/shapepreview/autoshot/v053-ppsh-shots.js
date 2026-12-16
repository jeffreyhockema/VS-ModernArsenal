#!/usr/bin/env node
// 0.600 pre.1 (v053-ppsh): in-game check of the PPSh-41 and its 71-round drum (AutoShot). Hip, ADS at the horizon and at the wall scene's
// target, sprint, a burst with the cocking handle captured, a tactical drum change and one from empty (real reload key, captured live),
// unjam, inspect, the fire-mode switch, frozen keyframes of the drum clips, the lighting scenes, third person (side / front / back, hip
// and ADS), the hotbar icon, the dropped gun, the gun leaning on a wall and the rusted gun. Survival mode with real 7.62x25 stacks, so
// the server's case recovery shows in the log ("count" commands).
// Usage: node tools/shapepreview/autoshot/v053-ppsh-shots.js <out.json> <shotsDir> [part,part,...]   (parts: fp, clips, light, tp, world)
//        powershell -File tools/shapepreview/autoshot/v053-ppsh-run.ps1   (takes the AutoShot lock, runs, releases it)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, filter] = process.argv.slice(2);
if (!outFile || !shotsDir) { console.error('usage: v053-ppsh-shots.js <out.json> <shotsDir> [part,...]'); process.exit(2); }
const only = filter ? new Set(filter.split(',')) : null;
const want = (p) => !only || only.has(p);

const id = 'ppsh', MAG = 71;
const shots = [], add = (s) => shots.push(Object.assign({ gun: id, ammo: MAG }, s));
const count = ['count modernarsenal:ammo-762x25', 'count modernarsenal:casing-762x25'];
// [clip, real seconds (gun data: reload 4.0 s), [t ...]]
const KEYFRAMES = [['ppsh-drum-empty', 4.0, [0.08, 0.2, 0.32, 0.5, 0.62, 0.7, 0.8, 0.88, 0.95]], ['ppsh-drum-tactical', 3.2, [0.2, 0.45, 0.75, 0.85]],
  ['ppsh-unjam', 1.0, [0.2, 0.38, 0.46, 0.6]], ['ppsh-shot', 0.06, [0.0, 0.35, 0.7]]];

if (want('fp')) {
  add({ name: 'ppsh_00hip', cmds: ['/gamemode survival', 'clear', 'stack modernarsenal:ammo-762x25 64 1', 'stack modernarsenal:ammo-762x25 64 2'], settle: 1.0, post: count });
  add({ name: 'ppsh_00ads', ads: true, settle: 1.0 });
  add({ name: 'ppsh_00ads_target', scene: 'wall', ads: true, settle: 1.0 });
  add({ name: 'ppsh_00sprint', sprint: true, settle: 0.9 });
  add({ name: 'ppsh_01burst', fire: 6, settle: 0.4, afterMs: [20, 50, 90, 140, 260] });
  add({ name: 'ppsh_01burst_ads', ads: true, fire: 6, settle: 0.8, afterMs: [40, 120, 300] });
  add({ name: 'ppsh_02tactical', reloadKey: 'tap', settle: 0.3, seq: { frames: 13, everyMs: 280 }, waitMs2: 600, post: count });
  add({ name: 'ppsh_04last', ammo: 1, settle: 1.0, fire: 1, afterMs: [100, 300] });
  add({ name: 'ppsh_05empty', ammo: 1, reloadKey: 'tap', settle: 0.5, seq: { frames: 17, everyMs: 280 }, waitMs2: 1500, post: count });
  add({ name: 'ppsh_06fireafter', ammo: 5, fire: 1, settle: 0.5, afterMs: [150] });
  add({ name: 'ppsh_07unjam', clip: 'ppsh-unjam', clipSeconds: 1.0, clipT: [0.2, 0.42], settle: 0.6 });
  add({ name: 'ppsh_08inspect', clip: 'inspect', clipSeconds: 3.0, clipT: [0.3, 0.6, 0.8], settle: 0.6 });
  add({ name: 'ppsh_09firemode', clip: 'firemode', clipSeconds: 0.6, clipT: [0.4], settle: 0.6 });
}
if (want('clips')) for (const [clip, secs, ts] of KEYFRAMES) add({ name: 'ppsh_k_' + clip, ammo: clip === 'ppsh-drum-empty' ? 0 : MAG, clip, clipSeconds: secs, clipT: ts, settle: 0.6 });
if (want('light')) for (const sc of ['dusk', 'night', 'cave']) { add({ name: 'ppsh_l_' + sc, scene: sc, settle: 1.0 }); add({ name: 'ppsh_l_' + sc + '_ads', scene: sc, ads: true, settle: 1.0 }); }
if (want('tp')) {
  for (const [cam, dist, yaw] of [['tpside', 2.3, 180], ['tpfront', 2.5, 180], ['tp', 2.4, 180]]) {
    add({ name: `ppsh_t_${cam}_hip`, cam, tpDist: dist, yaw, pitch: 6, settle: 1.0 });
    add({ name: `ppsh_t_${cam}_ads`, cam, tpDist: dist, yaw, pitch: 6, ads: true, settle: 1.0 });
  }
  add({ name: 'ppsh_t_tpside_reload', cam: 'tpside', tpDist: 2.3, ammo: 1, reloadKey: 'tap', settle: 0.4, seq: { frames: 6, everyMs: 600 } });
}
if (want('world')) {
  add({ name: 'ppsh_w_hotbar', hotbar: [id, 'thompson', 'mp5'], settle: 0.8 });
  add({ name: 'ppsh_w_ground', scene: 'wall', hotbar: [], pitch: 38, drop: true, dropGun: id, dropDist: 2.6, hud: false, settle: 0.6 });
  const OPEN = 'fill air -4 0 -5 4 3 -1', WALL = 'fill game:rock-granite -3 0 -3 3 3 -3';
  add({ name: 'ppsh_w_lean', hud: false, hotbar: [], cmds: [OPEN, WALL, 'lean -1 0 -3 south ppsh', 'lean 1 0 -3 south thompson', 'lean 0 0 -3 south rusted:ppsh'], waitMs: 1200, cam: 'fp', yaw: 180, pitch: 12, settle: 1.2 });
  add({ name: 'ppsh_w_lean_tp', hud: false, hotbar: [], cam: 'tp', tpDist: 3.2, yaw: 165, pitch: 10, settle: 1.0 });
  add({ name: 'ppsh_w_rusted', gun: undefined, item: 'modernarsenal:rustedgun-ppsh', hotbar: [], settle: 0.9 });
}
const list = {
  out: shotsDir, width: 1280, height: 720, startDelay: 10, timeoutMinutes: 25,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true },
  shots,
};
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('shots', shots.length, '->', outFile);
