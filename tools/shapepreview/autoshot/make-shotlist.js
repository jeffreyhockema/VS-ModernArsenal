#!/usr/bin/env node
// Builds a shot list for the in-game AutoShot harness (src/Debug/Client/AutoShot*.cs).
// Usage: node tools/shapepreview/autoshot/make-shotlist.js <out.json> <shotsDir> [preset] [gun,gun,...]
//   presets: full (default; every gun, every state), quick (hip/ads/sprint/reload strip), lighting, tp, icons, anim, fire
// See docs/DEVELOPMENT.md "In-game screenshot harness".
'use strict';
const fs = require('fs');
const path = require('path');

const GUNS = {
  m1911: 'pistol', m9: 'pistol', deagle: 'pistol',
  mp5: 'smg', ump45: 'smg',
  m4a1: 'rifle', ak47: 'rifle', scarh: 'rifle',
  r870: 'shotgun', spas12: 'shotgun',
  m40a3: 'sniper', barrett: 'sniper',
  m249: 'lmg', rpg7: 'launcher',
};
// Attachment combos to check (per gun)
const ATT = {
  m4a1: [['reddot', 'suppressor', 'foregrip'], ['acog', 'laser', 'extmag'], ['scope']],
  ak47: [['reddot', 'suppressor']],
  mp5: [['reddot', 'suppressor']],
  scarh: [['acog', 'foregrip']],
  m9: [['suppressor']],
  m1911: [['laser']],
  r870: [['reddot']],
  m249: [['reddot']],
};
const RELOAD_T = [0.04, 0.12, 0.2, 0.28, 0.36, 0.44, 0.52, 0.6, 0.68, 0.76, 0.84, 0.92, 0.98];
const STRIP_T = [0.1, 0.25, 0.4, 0.55, 0.7, 0.85, 0.97];
const RELOAD_S = { pistol: 1.6, smg: 2.2, rifle: 2.4, shotgun: 0.55, sniper: 3.2, lmg: 5.5, launcher: 3.2 };

function main() {
  const [outFile, shotsDir, preset = 'full', only] = process.argv.slice(2);
  if (!outFile || !shotsDir) {
    console.error('usage: make-shotlist.js <out.json> <shotsDir> [preset] [gun,...]');
    process.exit(2);
  }
  const ids = only ? only.split(',') : Object.keys(GUNS);
  const shots = [];
  const add = (s) => shots.push(s);
  const want = (p) => preset === 'full' || preset === p;

  // Scene/lighting order: group shots by scene to avoid teleports.
  // ---- day, first person
  for (const id of ids) {
    const cat = GUNS[id];
    const base = { gun: id, scene: 'day' };
    if (want('quick') || want('anim') || want('fire') || want('lighting')) {
      add({ ...base, name: `${id}_hip` });
    }
    if (want('quick')) {
      add({ ...base, name: `${id}_ads`, ads: true, settle: 0.9 });
      add({ ...base, name: `${id}_sprint`, sprint: true, settle: 0.9 });
      add({ ...base, name: `${id}_crouch`, crouch: true, settle: 0.6 });
      add({ ...base, name: `${id}_kick`, kick: 1.0, settle: 0.3 });
      for (const [i, ph] of [0, 1.5708, 3.1416, 4.7124].entries())
        add({ ...base, name: `${id}_bob${i}`, bob: [ph, 1.0], settle: 0.3 });
      add({ ...base, name: `${id}_adsin`, settle: 0.6, seq: { frames: 10, everyMs: 30, adsIn: true } });
      add({ ...base, name: `${id}_sprintin`, settle: 0.6, seq: { frames: 10, everyMs: 40, sprint: true } });
    }
    if (want('quick') || want('anim')) {
      const isShell = cat === 'shotgun';
      if (isShell) {
        add({ ...base, name: `${id}_shell`, ammo: 2, clip: 'shellInsert', clipSeconds: RELOAD_S.shotgun, clipT: STRIP_T });
        add({ ...base, name: `${id}_rack`, ammo: 0, clip: 'pumpRack', clipSeconds: 0.6, clipT: STRIP_T });
      } else {
        add({ ...base, name: `${id}_rle`, ammo: 0, clip: 'reloadEmpty', clipSeconds: RELOAD_S[cat], clipT: RELOAD_T });
      }
    }
    if (want('anim')) {
      if (cat !== 'shotgun' && cat !== 'launcher')
        add({ ...base, name: `${id}_rlt`, clip: 'reloadTactical', clipSeconds: RELOAD_S[cat] * 0.8, clipT: STRIP_T });
      if (id === 'r870' || id === 'm40a3')
        add({ ...base, name: `${id}_cycle`, clip: 'cycle', clipSeconds: id === 'r870' ? 0.75 : 1.2, clipT: STRIP_T });
      add({ ...base, name: `${id}_unjam`, clip: 'unjam', clipSeconds: 1.0, clipT: STRIP_T });
      add({ ...base, name: `${id}_firemode`, clip: 'firemode', clipSeconds: 0.3, clipT: [0.3, 0.6] });
      add({ ...base, name: `${id}_inspect`, clip: 'inspect', clipT: [0.08, 0.2, 0.32, 0.45, 0.58, 0.7, 0.82, 0.95] });
      if (cat === 'pistol') add({ ...base, name: `${id}_slidelock`, ammo: 0, settle: 0.6 });
    }
    if (want('fire')) {
      add({ ...base, name: `${id}_fire`, fire: 4, settle: 0.6 });
    }
    if (want('quick') || want('att')) {
      for (const [i, a] of (ATT[id] || []).entries()) {
        add({ ...base, name: `${id}_att${i}_hip`, att: a });
        add({ ...base, name: `${id}_att${i}_ads`, att: a, ads: true, settle: 1.0 });
      }
    }
  }
  // ---- lighting: wall backdrop, shade, cave, night, dusk
  if (want('lighting') || want('quick')) {
    const L = ['m4a1', 'ak47', 'm1911', 'r870', 'm40a3', 'scarh'].filter((g) => ids.includes(g));
    for (const sc of ['wall', 'shade', 'cave', 'dusk', 'night']) {
      for (const id of L) {
        add({ gun: id, scene: sc, name: `light_${sc}_${id}` });
      }
      if (want('fire') || preset === 'lighting' || preset === 'full')
        for (const id of L.slice(0, 2)) add({ gun: id, scene: sc, name: `light_${sc}_${id}_fire`, fire: 2, settle: 0.6 });
    }
  }
  // ---- third person
  if (want('tp')) {
    for (const id of ids) {
      add({ gun: id, scene: 'wall', cam: 'tpfront', tpDist: 2.4, name: `${id}_tpfront`, settle: 1.0 });
      add({ gun: id, scene: 'wall', cam: 'tpfront', tpDist: 2.4, ads: true, name: `${id}_tpfront_ads`, settle: 1.0 });
      add({ gun: id, scene: 'wall', cam: 'tpside', tpDist: 2.2, name: `${id}_tpside`, settle: 1.0 });
      add({ gun: id, scene: 'wall', cam: 'tp', tpDist: 2.6, name: `${id}_tpback`, settle: 1.0 });
    }
  }
  // ---- icons: hotbar + ground
  if (want('icons')) {
    const all = Object.keys(GUNS);
    add({ scene: 'wall', name: 'hotbar_1', hotbar: all.slice(0, 7), hud: true, settle: 1.5 });
    add({ scene: 'wall', name: 'hotbar_2', hotbar: all.slice(7), hud: true, settle: 1.5 });
    for (const id of ids) add({ scene: 'wall', name: `${id}_ground`, hotbar: [], pitch: 38, drop: true, dropGun: id, dropDist: 3.2, hud: false, settle: 0.5 });
  }

  const list = {
    out: path.resolve(shotsDir),
    width: 1600, height: 900,
    startDelay: 12, timeoutMinutes: 60,
    defaults: { yaw: 180, pitch: 0, settle: 0.7, hud: true, cam: 'fp' },
    shots,
  };
  fs.mkdirSync(path.dirname(path.resolve(outFile)), { recursive: true });
  fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
  console.log(`${shots.length} shots -> ${outFile}`);
}

main();
