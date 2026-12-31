#!/usr/bin/env node
// Builds a shot list for the in-game AutoShot harness (src/Debug/Client/AutoShot*.cs).
// Usage: node tools/shapepreview/autoshot/make-shotlist.js <out.json> <shotsDir> [preset] [gun,gun,...]
//   presets: full (default; every gun, every state), quick (hip/ads/sprint), lighting, tp, icons, anim, fire, gore
//   gore: creatures, dummy and targets shot with a pistol, rifle and Barrett (spawn, setblock, per-shot cmds, waitMs, afterMs captures).
//   Env SHOT_FILTER=<regex> keeps only the shots whose name matches.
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
  // v06g-gunpack (reload times / clips follow the closest existing class)
  marlin39a: 'rifle', marlin336: 'rifle', model70: 'rifle', garand: 'rifle', bar: 'lmg', lewis: 'lmg', smle: 'rifle', thompson: 'smg', ppsh: 'smg', mp40: 'smg', win21: 'shotgun', sw27: 'pistol', sawnoff: 'shotgun', tt33: 'pistol', mg42: 'lmg',
  mosin: 'rifle', svd: 'sniper', kar98k: 'rifle',   // v053-54r; v053-mauser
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

const CREATURES = {
  drifter: { code: 'game:drifter-normal', chest: 1.25, head: 1.72 },
  wolf: { code: 'game:wolf-eurasian-adult-male', chest: 0.7, head: 0.95 },
  locust: { code: 'game:locust-bronze', chest: 0.45, head: 0.55 },
  bear: { code: 'game:bear-brown-adult-male', chest: 1.0, head: 1.3 },
  dummy: { code: 'modernarsenal:targetdummy', chest: 1.1, head: 1.6 },
};

// v0.4 wound marks from every side (docs/reports/v04-gore.md): per creature and gun, shots from the front, the side, the back
// and from above (the creature is turned / moved with /mashot turn|place), then four views of the marks, the server raygrid and
// the client wound check (/mawoundsdev, client log). Plus .50 BMG head bursts.
function goreFaceShots(add, gunsOnly) {
  const guns = gunsOnly || ['m9', 'scarh'];
  const bodies = {
    boar: { code: 'game:pig-eurasian-adult-male', dist: 4, view: 1.7, top: 1.2 },
    polarbear: { code: 'game:bear-polar-adult-male', dist: 5.5, view: 3.2, top: 2.1 },
    dummy: { code: 'modernarsenal:targetdummy', dist: 4, view: 1.8, top: 1.2 },
  };
  for (const [bn, b] of Object.entries(bodies)) for (const g of guns) {
    const n = `faces_${bn}_${g}`, aimEntity = b.code;
    const shot = (suffix, cmds, extra = {}) => add(Object.assign({ name: n + '_' + suffix, scene: 'wall', gun: g, ammo: -1, aimAt: 'chest', aimEntity, cmds, waitMs: 700, fire: 1, afterMs: [250] }, extra));
    shot('front', ['gore clear', `spawn ${b.code} ${b.dist} inert`], { waitMs: 1200 });
    shot('side', ['turn 90']);
    shot('back', ['turn 90']);
    shot('top', ['turn 90', `place ${bn === 'polarbear' ? 1.9 : 1.3}`], { aimAt: 0.45, waitMs: 900 });
    const view = (suffix, cmds) => add({ name: n + '_view_' + suffix, scene: 'wall', gun: g, hud: false, aimAt: 0.45, aimEntity, cmds, waitMs: 900, settle: 0.5 });
    view('front', [`place ${b.view}`, 'turn 90', '/arsenal gore raygrid 12 elements', '/mawoundsdev 16']);
    view('side', ['turn 90']);
    view('back', ['turn 90']);
    view('otherside', ['turn 90']);
    view('top', ['turn 90', `place ${b.top}`]);
  }
  // raygrid on the other required bodies (server log only) + the player
  for (const [bn, code] of [['wolf', 'game:wolf-eurasian-adult-male'], ['deer', 'game:deer-whitetail-adult-male'], ['drifter', 'game:drifter-normal']]) {
    add({ name: `faces_diag_${bn}`, scene: 'wall', gun: 'm9', hud: false, aimAt: 'chest', aimEntity: code,
          cmds: ['gore clear', `spawn ${code} 4 inert`], waitMs: 1500, settle: 0.3 });
    add({ name: `faces_diag_${bn}_grid`, scene: 'wall', gun: 'm9', hud: false, aimAt: 'chest', aimEntity: code, cmds: ['/arsenal gore raygrid 12 elements'], waitMs: 400, settle: 0.2 });
  }
  add({ name: 'faces_diag_player', scene: 'wall', gun: 'm9', hud: false, cmds: ['gore clear', '/arsenal gore raygrid 12 self'], waitMs: 400, settle: 0.2 });
  // head hits (aimPart = the head element as the client draws it): .50 BMG / Deagle point blank burst the head (never an
  // intact head); the 9mm never does; 7.62x51 sometimes (several boars). After each burst: a plain view of the headless body.
  const heads = [
    ['boar', 'game:pig-eurasian-adult-male', 'Head', 10, 'barrett'], ['polarbear', 'game:bear-polar-adult-male', 'head', 12, 'barrett'],
    ['wolf', 'game:wolf-eurasian-adult-male', 'Head', 10, 'barrett'], ['boar', 'game:pig-eurasian-adult-male', 'Head', 2.2, 'deagle'],
    ['boar', 'game:pig-eurasian-adult-male', 'Head', 3, 'm9'],
    ['boar', 'game:pig-eurasian-adult-male', 'Head', 4, 'm40a3'], ['boar2', 'game:pig-eurasian-adult-male', 'Head', 4, 'm40a3'],
    ['boar3', 'game:pig-eurasian-adult-male', 'Head', 4, 'm40a3'], ['boar4', 'game:pig-eurasian-adult-male', 'Head', 4, 'm40a3'],
  ];
  for (const [bn, code, part, dist, gun] of heads) {
    const name = `burst_${bn}_${gun}`;
    add({ name, scene: 'wall', gun, ads: gun === 'barrett', ammo: -1, aimAt: 0.5, aimPart: part, aimEntity: code,
          cmds: ['gore clear', `spawn ${code} ${dist} inert`], waitMs: 1200, fire: 1, afterMs: gun === 'barrett' ? [120, 400] : [120, 400, 1200] });
    add({ name: name + '_view', scene: 'wall', gun, hud: false, aimAt: 0.35, aimEntity: code, cmds: ['place 2.4', 'turn 60'], waitMs: 1200, settle: 0.3 });
  }
}

// Damage visuals (docs/GORE_ARCHITECTURE.md 9.0). Scene 'wall': target 6 blocks ahead, chalk wall 12 blocks ahead.
function goreShots(add, gunsOnly) {
  const AFTER = [150, 700, 2500];
  const guns = gunsOnly || ['m1911', 'm4a1', 'barrett'];
  const hit = (name, gun, mon, part, extra = {}) => {
    const c = CREATURES[mon];
    const dist = extra.dist || 4.5;
    add({
      name, scene: extra.scene || 'wall', gun, ammo: extra.ammo || -1,
      aimAt: part || 'chest', aimEntity: c.code,
      cmds: ['gore clear', `spawn ${c.code} ${dist} inert`, ...(extra.cmds || [])],
      waitMs: 900, fire: 1, afterMs: extra.afterMs || AFTER,
    });
  };
  // 1. every material x pistol / rifle / Barrett, chest
  for (const g of guns) for (const m of ['drifter', 'wolf', 'locust', 'dummy', 'bear']) hit(`gore_${m}_${g}`, g, m);
  // 2. headshots
  for (const g of guns) for (const m of ['drifter', 'wolf']) hit(`gore_head_${m}_${g}`, g, m, 'head');
  // 3. point blank kills (blood on the gun) and the scope lens
  hit('gore_pb_wolf_m4a1', 'm4a1', 'wolf', 'chest', { dist: 1.8, afterMs: [200, 900, 3000] });
  hit('gore_pb_drifter_barrett', 'barrett', 'drifter', 'chest', { dist: 2, afterMs: [200, 900, 3000] });
  hit('gore_pb_wolf_barrett', 'barrett', 'wolf', 'chest', { dist: 2, afterMs: [200, 900, 3000] });
  add({ name: 'gore_lens_wolf_m40a3', scene: 'wall', gun: 'm40a3', att: ['scope'], ads: true, aimAt: 'chest', aimEntity: 'game:wolf-*',
        cmds: ['gore clear', 'spawn game:wolf-eurasian-adult-male 2.5 inert'], waitMs: 900, fire: 1, afterMs: [300, 1000, 3000] });
  add({ name: 'gore_lens_m40a3', scene: 'wall', gun: 'm40a3', att: ['scope'], ads: true, aimAt: 'chest',
        cmds: ['gore clear', 'spawn game:drifter-normal 2 inert'], waitMs: 900, fire: 1, afterMs: [300, 1000, 3000] });
  // 3b. wall splats: the target stands 2.5 blocks in front of the chalk wall, exit sprays and gibs paint it
  hit('gore_wall_drifter_barrett', 'barrett', 'drifter', 'chest', { dist: 9.5, afterMs: [300, 1500, 4000] });
  hit('gore_wall_wolf_m4a1', 'm4a1', 'wolf', 'chest', { dist: 9.5, afterMs: [300, 1500, 4000] });
  hit('gore_wall_bear_barrett', 'barrett', 'bear', 'chest', { dist: 9.5, afterMs: [300, 1500, 4000] });
  // 4. corpse shot, RPG, trail
  add({ name: 'gore_corpse_m40a3', scene: 'wall', gun: 'm40a3', aimAt: 'chest',
        cmds: ['gore clear', 'spawn game:wolf-eurasian-adult-male 6 inert', 'kill 6'], waitMs: 3000, fire: 1, afterMs: AFTER });
  add({ name: 'gore_rpg_drifter', scene: 'wall', gun: 'rpg7', aimAt: 'chest',
        cmds: ['gore clear', 'spawn game:drifter-normal 10 inert'], waitMs: 900, fire: 1, afterMs: [200, 800, 2500] });
  add({ name: 'gore_trail_wolf', scene: 'wall', gun: 'm4a1', aimAt: 'chest',
        cmds: ['gore clear', 'spawn game:wolf-eurasian-adult-male 6 passive'], waitMs: 900, fire: 1, afterMs: [800, 3000, 6000] });
  // 4b. perf: 4 s of M249 full auto into 5 wolves, and the same without targets (frame-time probe, see "perf" lines in autoshot.log)
  add({ name: 'gore_perf_m249_wolves', scene: 'wall', gun: 'm249', aimAt: 'chest', aimEntity: 'game:wolf-*', hold: 4,
        cmds: ['gore clear', 'spawn game:wolf-eurasian-adult-male 8 inert -4', 'spawn game:wolf-eurasian-adult-male 8 inert -2', 'spawn game:wolf-eurasian-adult-male 8 inert 0',
               'spawn game:wolf-eurasian-adult-male 8 inert 2', 'spawn game:wolf-eurasian-adult-male 8 inert 4'], waitMs: 1200, afterMs: [500, 2500] });
  add({ name: 'gore_perf_m249_baseline', scene: 'wall', gun: 'm249', cmds: ['gore clear'], waitMs: 600, hold: 4 });
  // 5. lighting
  for (const sc of ['night', 'cave']) hit(`gore_${sc}_drifter_m4a1`, 'm4a1', 'drifter', 'chest', { scene: sc, dist: sc === 'cave' ? 5 : 6 });
  // 6. targets (W4 blocks, placed 6 blocks ahead = -Z of the player)
  for (const [n, code] of [['steel', 'modernarsenal:steeltarget-south'], ['gel', 'modernarsenal:geltarget'], ['melon', 'modernarsenal:melontarget']])
    for (const g of guns)
      add({ name: `gore_target_${n}_${g}`, scene: 'wall', gun: g, aim: [6, 0.5], cmds: ['gore clear', `setblock ${code} 0 0 -6`],
            waitMs: 700, fire: 1, afterMs: AFTER, post: ['setblock air 0 0 -6'] });
}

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

  // ---- parts (v0.5 gunparts): test menu tabs, hotbar icons, ground close-ups of every gun part variant and the grip in hand
  if (preset === 'parts') {
    const PARTS = ['barrelshort-iron', 'barrelshort-steel', 'barrellong-iron', 'barrellong-steel', 'barrelheavy-steel', 'receiversmall-iron', 'receiversmall-steel',
      'receiverlarge-iron', 'receiverlarge-steel', 'mechanism-iron', 'mechanism-steel', 'launchtube-steel', 'stock', 'grip', 'lens'].map((x) => 'gunpart-' + x);
    const ALL = [...PARTS, 'rustedpart-mechanism', 'rustedpart-barrel', 'gunkit'];
    add({ scene: 'wall', name: 'menu_parts', menuTab: 3, hud: true, settle: 1.2 });
    add({ scene: 'wall', name: 'menu_misc', menuTab: 4, hud: true, settle: 1.2 });
    for (let i = 0; i < ALL.length; i += 9) add({ scene: 'wall', name: 'hotbar_parts' + (i / 9 + 1), hotbar: ALL.slice(i, i + 9).map((c) => 'modernarsenal:' + c), hud: true, settle: 1.5 });
    for (const c of ALL) add({ scene: 'wall', name: 'ground_' + c, hotbar: [], pitch: 55, drop: true, dropGun: c, dropDist: 1.5, hud: false, settle: 0.6 });
    add({ scene: 'wall', name: 'hand_grip', item: 'modernarsenal:gunpart-grip', hud: true, settle: 1.2 });
    add({ scene: 'wall', name: 'hand_grip_tp', item: 'modernarsenal:gunpart-grip', cam: 'tpfront', tpDist: 1.6, settle: 1.2 });
  }
  if (preset === 'gore') goreShots(add, only ? only.split(',') : null);
  if (preset === 'gorefaces') goreFaceShots(add, only ? only.split(',') : null);
  const flt = process.env.SHOT_FILTER ? new RegExp(process.env.SHOT_FILTER) : null;
  if (flt) for (let i = shots.length - 1; i >= 0; i--) if (!flt.test(shots[i].name || '')) shots.splice(i, 1);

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
