#!/usr/bin/env node
/*
 * ModDB release screenshots: AutoShot shot lists for the fixed-seed world made by make-world.ps1 (seed 421337, survival terrain).
 *
 *   node tools/moddb/shots.js <out.json> <shotsDir> <set>
 *   powershell -File tools/moddb/run-shots.ps1 -ShotList <out.json>
 *
 * Sets (see SETS below) group shots by place and time so each run stays short. Candidates are captured per slot; the picks and their
 * crops live in picks.json (finish.js turns them into docs/moddb/img). Positions are blocks from the world spawn (goto dx dz), yaw
 * 0 = south (+Z), 90 = east, 180 = north, 270 = west; pitch > 0 looks down. Several sets may be joined with commas.
 *
 * The 0.500.0-pre.1 gallery was shot in this order (run folder: sets): r1 studio,scout2 / r2 land / r3 siteA,siteA2 (now siteC) /
 * r4 siteB / r5 siteC / r6 siteB2 / r7 final1 / r8 gui2 / r9 final2 / r10 final3 / r11 final4 / r12 final5 / r13 final6.
 * The sets build things in the world (walls, racks, a hut, targets) and mow grass, so a re-take on a fresh world should run them in
 * that order, or at least run each set's own setup shot first. picks.json names the frames that were used.
 * Known quirks: the sky at site A sometimes turns crimson / orange at 18:30-18:50 and sometimes stays blue (weather); creatures
 * spawned 80+ blocks away never showed up on the client in these runs (aimAt found nothing), so the long-range shot uses blocks.
 */
'use strict';
const fs = require('fs');

const [outFile, shotsDir, setName] = process.argv.slice(2);
const SETS = {};

// The player's outfit: the first-person sleeves take the worn clothing's colour (the green spice merchant's coat), dark trousers,
// boots and gloves for third person.
const OUTFIT = [
  'wear UpperBodyOver game:clothes-upperbodyover-spice-merchants-coat',
  'wear UpperBody game:clothes-upperbody-woolen-shirt',
  'wear LowerBody game:clothes-lowerbody-commoner-trousers',
  'wear Foot game:clothes-foot-soldier-boots',
  'wear Hand game:clothes-hand-heavy-leather-gloves',
  'skin skin11',   // the seraph skins are fantasy tones; 11 is the closest to tan
];
// Clear sky everywhere that is loaded (the harness's own setir only changes the spawn region; setprecip -1 removes the rain clouds).
const SKY = ['/weather setprecip -1', '/weather seti clearsky'];
const BASE = ['/gamemode creative', 'fly off', ...SKY, ...OUTFIT];
/** go to a spot (blocks from the spawn), hovering dy above the ground, then clear the sky of the regions loaded there */
const go = (x, z, dy = 0) => ['fly on', `goto ${x} ${z} ${dy}`];

SETS.land = () => {
  const s = [{ name: 'setup', cmds: BASE, waitMs: 2000 }];
  const sites = [
    { x: -40, z: 120, dy: 0, yaws: [240, 270, 300] },
    { x: 0, z: -200, dy: 6, yaws: [330, 0, 30] },
    { x: 60, z: -60, dy: 3, yaws: [0, 200, 240] },
    { x: -60, z: 30, dy: 3, yaws: [0, 200, 250] },
  ];
  for (const st of sites) {
    const tag = `x${st.x}_z${st.z}`;
    s.push({ name: `land_${tag}_load`, cmds: [...go(st.x, st.z, st.dy)], waitMs: 9000, yaw: st.yaws[0], time: '18:40', gun: 'm4a1', att: ['reddot'] });
    s.push({ name: `land_${tag}_sky`, cmds: SKY, waitMs: 4000, yaw: st.yaws[0], time: '18:40', gun: 'm4a1', att: ['reddot'] });
    for (const t of ['18:40', '19:20'])
      for (const y of st.yaws) s.push({ name: `land_${tag}_${t.replace(':', '')}_h${y}`, time: t, yaw: y, pitch: -2, gun: 'm4a1', att: ['reddot'], settle: 2 });
  }
  return s;
};

// ---------------------------------------------------------------- site A: the grassland 200 blocks north of the spawn, facing the
// big waterfall mesa to the south (yaw ~330 .. 0). The sky there goes crimson / orange at 18:40.
const A = { x: 0, z: -200 };

SETS.siteA = () => {
  const s = [{ name: 'a_setup', cmds: BASE, waitMs: 1500 }];
  const W = { gun: 'm4a1', att: ['reddot'] };
  // ---- hero + first-person hero (hover 6 blocks up: a rise over the grass)
  s.push({ name: 'a_load', cmds: [...go(A.x, A.z, 6)], waitMs: 9000, yaw: 330, time: '18:40', ...W });
  s.push({ name: 'a_sky', cmds: SKY, waitMs: 3000, yaw: 330, time: '18:40', ...W });
  for (const [gun, att] of [['m4a1', ['reddot']], ['scarh', ['acog']], ['m4a1', []], ['ak47', []]])
    for (const t of ['18:30', '18:45'])
      for (const y of [320, 335, 350])
        s.push({ name: `hero_${gun}${att.length ? '_' + att[0] : ''}_${t.replace(':', '')}_h${y}`, time: t, yaw: y, pitch: -3, gun, att, settle: 1.5 });
  // ---- third person, over the shoulder towards the mesa (on the ground, no hover)
  s.push({ name: 'a_ground', cmds: ['fly off', `goto ${A.x} ${A.z} 0`], waitMs: 4000, time: '18:40', yaw: 335, ...W });
  for (const cam of ['tp', 'tpside', 'tpfront'])
    for (const pose of ['aim', 'hold'])
      s.push({ name: `tp_${cam}_${pose}`, cam, tpPose: pose, time: '18:40', yaw: 335, pitch: -2, gun: 'm4a1', att: ['reddot'], settle: 1.5 });
  s.push({ name: 'tp_scar_tp_aim', cam: 'tp', tpPose: 'aim', time: '18:40', yaw: 320, pitch: -4, gun: 'scarh', att: ['acog'], camo: 'desert', settle: 1.5 });
  // ---- long range: M40A3 scope on a deer 150-250 m out (spawned at eye height, it drops to the ground), zero indicator in the HUD
  s.push({ name: 'a_hover', cmds: [...go(A.x, A.z, 6)], waitMs: 3000, yaw: 345, time: '17:30', gun: 'm40a3' });
  for (const d of [150, 220])
    for (const hud of [true, false])
      s.push({
        name: `lr_m40a3_${d}_${hud ? 'hud' : 'nohud'}`, time: '17:30', yaw: 345, gun: 'm40a3', ads: true, hud,
        cmds: hud ? ['gore clear', `spawn game:deer-elk-adult-male ${d} inert`, 'zero 200'] : ['zero 200'], waitMs: hud ? 6000 : 500,
        aimAt: 'chest', aimEntity: 'game:deer-*', settle: 2,
      });
  s.push({ name: 'lr_barrett_220', time: '17:30', yaw: 345, gun: 'barrett', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimAt: 'chest', aimEntity: 'game:deer-*', settle: 2, post: ['gore clear'] });
  // ---- tracers at dusk: M249 (red) and AK-47 API-T (green), full auto towards the mesa
  for (const [gun, t] of [['m249', '19:40'], ['m249', '20:05'], ['ak47', '19:55']])
    s.push({ name: `tr_${gun}_${t.replace(':', '')}`, time: t, yaw: 340, pitch: -2, gun, ammoType: 'inc', hud: false, autoMs: 1300, autoEveryMs: 60, settle: 1.2 });
  return s;
};

// ---------------------------------------------------------------- site C: the grassland next to site A, mown (the tall grass hid
// everything in first person). Look south, yaw 0: ahead = +Z; fill / blast offsets are world axes from the player's block.
SETS.siteC = () => {
  const s = [{ name: 'k_setup', cmds: [...BASE, 'fly off', `goto ${A.x + 12} ${A.z - 14} 0`], waitMs: 9000, yaw: 0, time: '17:45' }];
  s.push({ name: 'k_mow', cmds: ['fill air -16 0 -10 16 2 30'], waitMs: 2500, yaw: 0, time: '17:45' });
  const clear = 'fill air -4 0 2 4 5 18';
  // ---- penetration: a .50 BMG through an oak plank wall (5 ahead) into the target dummy (7 ahead), then views of both
  s.push({
    name: 'pen_bmg', time: '17:45', yaw: 0, gun: 'barrett', hud: false,
    cmds: ['gore clear', clear, 'fill game:planks-oak-ud -1 0 5 1 2 5', 'spawn modernarsenal:targetdummy 7 inert'], waitMs: 1500,
    aim: [5, 1.25], fire: 2, fireGap: 40, afterMs: [60, 900],
  });
  for (const [n, dx, dz, yaw, pitch] of [['dummy34', 2, 5.2, 312, 14], ['behind', 2.5, 8.5, 225, 12], ['front34', 2.5, 2.5, 320, 8], ['dummyclose', 1.3, 5.6, 300, 18]])
    s.push({ name: `pen_bmg_${n}`, cmds: [`/tp ~${dx} ~0 ~${dz}`], waitMs: 700, yaw, pitch, settle: 0.5, hud: false, post: [`/tp ~${-dx} ~0 ~${-dz}`] });
  // 5.56 through a leaded glass pane into the dummy
  s.push({
    name: 'pen_glass', time: '17:45', yaw: 0, gun: 'm4a1', hud: false,
    cmds: ['gore clear', clear, 'fill game:glasspane-leaded-aged-ew -1 0 4 1 2 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500,
    aim: [4, 1.25], fire: 3, fireGap: 14, afterMs: [60, 900],
  });
  s.push({ name: 'pen_glass_34', cmds: ['/tp ~2 ~0 ~2.2'], waitMs: 700, yaw: 325, pitch: 10, settle: 0.5, hud: false, post: ['/tp ~-2 ~0 ~-2.2'] });
  s.push({ name: 'pen_glass_dummy', cmds: ['/tp ~1.6 ~0 ~4.6'], waitMs: 700, yaw: 300, pitch: 16, settle: 0.5, hud: false, post: ['/tp ~-1.6 ~0 ~-4.6'] });
  // ---- shotgun: 00 buck pattern on a birch plank wall 6 ahead, close view, and muzzle flashes at dusk
  s.push({
    name: 'sg_pattern', time: '17:45', yaw: 0, gun: 'r870', hud: false,
    cmds: ['gore clear', clear, 'fill game:planks-birch-ud -2 0 6 2 3 6'], waitMs: 1200, aim: [6, 1.5], fire: 1, afterMs: [80, 900],
  });
  s.push({ name: 'sg_pattern_close', cmds: ['/tp ~0 ~0 ~3.3'], waitMs: 600, yaw: 0, pitch: 5, gun: 'r870', settle: 0.5, hud: false, post: ['/tp ~0 ~0 ~-3.3'] });
  for (const t of ['19:20', '19:50'])
    s.push({ name: `sg_fire_${t.replace(':', '')}`, time: t, yaw: 15, pitch: -2, gun: 'r870', hud: false, cmds: [clear], waitMs: 600, fire: 3, fireGap: 1 });
  s.push({ name: 'sg_fire_spas', time: '19:20', yaw: 15, pitch: -2, gun: 'spas12', hud: false, fire: 3, fireGap: 1 });
  // ---- RPG: a small plank shed 14 ahead, then the bare soil 10 ahead
  const shed = ['fill game:planks-oak-ud -2 0 13 2 3 16', 'fill air -1 0 14 1 2 15', 'fill game:planks-oak-ud -2 4 13 2 4 16'];
  s.push({ name: 'bl_shed_before', time: '17:45', yaw: 0, pitch: 2, gun: 'rpg7', hud: false, cmds: [clear, ...shed], waitMs: 1500 });
  s.push({ name: 'bl_shed_rpg', time: '17:45', yaw: 0, gun: 'rpg7', hud: false, aim: [14, 1.5], fire: 1, afterMs: [150, 250, 350, 500, 700, 1000] });
  s.push({ name: 'bl_ground_rpg', time: '17:45', yaw: 20, pitch: 10, gun: 'rpg7', hud: false, waitMs: 500, fire: 1, afterMs: [150, 250, 350, 500, 700] });
  // ---- gore: one wolf, one 5.56 round, on the mown grass
  s.push({
    name: 'gore_wolf', time: '17:45', yaw: 340, gun: 'm4a1', hud: false,
    cmds: ['gore clear', 'spawn game:wolf-eurasian-adult-male 5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 1, afterMs: [150, 600, 1500, 3000],
  });
  s.push({ name: 'gore_wolf_turn', time: '17:45', yaw: 340, gun: 'm4a1', hud: false, cmds: ['turn 60'], waitMs: 900, aimAt: 'chest', aimEntity: 'game:wolf-*', post: ['gore clear'] });
  // ---- third person (telephoto), shouldered rifle in the evening light
  for (const [cam, yaw] of [['tp', 335], ['tpside', 335], ['tpfront', 335], ['tpside', 250]])
    for (const fov of [40, 55])
      s.push({ name: `tp_${cam}_${yaw}_f${fov}`, cam, tpPose: 'aim', fov, time: '18:35', yaw, pitch: -2, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, settle: 1.5 });
  s.push({ name: 'tp_m4_tpside', cam: 'tpside', tpPose: 'aim', fov: 45, time: '18:35', yaw: 335, pitch: -2, gun: 'm4a1', att: ['reddot', 'foregrip'], hud: false, settle: 1.5 });
  // ---- tracers at dusk, seen from the side / behind (the streak crosses the frame)
  for (const [gun, cam] of [['m249', 'tpside'], ['m249', 'tp'], ['ak47', 'tpside']])
    s.push({ name: `tr_${gun}_${cam}`, cam, tpPose: 'aim', fov: 55, time: '20:15', yaw: 335, pitch: -4, gun, ammoType: 'inc', hud: false, autoMs: 1400, autoEveryMs: 70, settle: 1.2 });
  s.push({ name: 'tr_m249_fp', time: '20:15', yaw: 335, pitch: -6, gun: 'm249', ammoType: 'inc', hud: false, autoMs: 1400, autoEveryMs: 70, settle: 1.2 });
  // ---- long range: a deer 130 / 190 m out over the grass; M40A3 scope (HUD on: the scope overlay and the zero by the ammo counter)
  for (const d of [130, 190]) {
    s.push({ name: `lr_spawn_${d}`, cmds: ['fly off', `goto ${A.x} ${A.z} 0`, 'gore clear'], waitMs: 3000, time: '17:30', yaw: 330, gun: 'm40a3' });
    s.push({ name: `lr_spawn2_${d}`, cmds: [`spawn game:deer-elk-adult-male ${d} inert`], waitMs: 5000, time: '17:30', yaw: 330, gun: 'm40a3' });
    s.push({
      name: `lr_m40a3_${d}`, cmds: [...go(A.x, A.z, 12), 'zero 200'], waitMs: 3000, time: '17:30', gun: 'm40a3', ads: true, hud: true,
      aimAt: 'chest', aimEntity: 'game:deer-*', aimRange: 300, settle: 2,
    });
    s.push({ name: `lr_barrett_${d}`, time: '17:30', gun: 'barrett', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimAt: 'chest', aimEntity: 'game:deer-*', aimRange: 300, settle: 2 });
  }
  return s;
};

// ---------------------------------------------------------------- site B: the meadow at the foot of the mesa's north-east face
// (120 blocks south of the spawn), golden haze behind the cliffs at 18:40 when looking west (yaw 240 .. 300)
const B = { x: -40, z: 120 };

SETS.siteB = () => {
  const s = [{ name: 'c_setup', cmds: [...BASE, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '18:40' }];
  // mow the tall grass round the player (it hides the gun and the hands in first person)
  s.push({ name: 'c_mow', cmds: ['fill air -9 0 -9 9 1 9'], waitMs: 1500, yaw: 255, time: '18:40' });
  s.push({ name: 'c_sky', cmds: SKY, waitMs: 2500, yaw: 255, time: '18:40' });
  // ---- first-person clips against the golden cliffs
  s.push({ name: 'gren_pin', time: '18:40', yaw: 255, pitch: -4, item: 'modernarsenal:grenade-frag', hud: false, clip: 'grenade-cook', clipSeconds: 0.8, clipT: [0.3, 0.32, 0.34, 0.38] });
  s.push({ name: 'gren_pin_flash', time: '18:40', yaw: 255, pitch: -4, item: 'modernarsenal:grenade-flash', hud: false, clip: 'grenade-cook', clipSeconds: 0.8, clipT: [0.32] });
  s.push({ name: 'rpg_rl', time: '18:40', yaw: 255, pitch: -4, gun: 'rpg7', ammo: 0, hud: false, clip: 'reloadEmpty', clipSeconds: 3.2, clipT: [0.38, 0.41, 0.44, 0.47, 0.5] });
  for (const [gun, att] of [['m4a1', ['reddot']], ['scarh', ['acog']], ['ak47', []]])
    for (const y of [245, 270])
      s.push({ name: `fp_${gun}_h${y}`, time: '18:40', yaw: y, pitch: -3, gun, att, hud: false, settle: 1.2 });
  // ---- ammunition lineup on a walnut plank floor, seen from above (north of the player, yaw 180)
  const rows = [
    ['ammo-9mm', 'ammo-45acp', 'ammo-50ae', 'ammo-556', 'ammo-762x39'],
    ['ammo-556-ap', 'ammo-556-hp', 'ammo-556-inc', 'ammo-762x51-match', 'ammo-762x39-inc'],
    ['ammo-12ga', 'ammo-12ga-slug', 'ammo-12ga-inc', 'ammo-50bmg', 'ammo-rocket'],
    ['casing-556', 'casing-556-worn', 'primer-smallrifle', 'hull-12ga', 'casing-50bmg'],
  ];
  const drops = [];
  rows.forEach((r, ri) => r.forEach((c, ci) => drops.push(`dropat ${c} ${((ci - 2) * 0.62).toFixed(2)} 0.05 ${(-1.5 - ri * 0.72).toFixed(2)}`)));
  s.push({
    name: 'ammo_floor', time: '17:30', yaw: 180, pitch: 52, hud: false,
    cmds: ['clear', 'fill game:planks-walnut-ud -3 -1 -5 3 -1 -1', 'fill air -3 0 -5 3 2 -1', ...drops], waitMs: 2500, hotbar: [], settle: 1.5,
  });
  s.push({ name: 'ammo_floor_low', time: '17:30', yaw: 180, pitch: 38, hud: false, cmds: ['/tp ~0 ~-0.4 ~0.4'], waitMs: 600, settle: 0.8, post: ['clear', '/tp ~0 ~0.4 ~-0.4'] });
  // ---- gun racks with camo finishes on a walnut wall 4 blocks north, with a short side wall
  const racks = [
    [-3, 1, ['m4a1@woodland', 'scarh@desert', 'ak47']],
    [-1, 1, ['m40a3@arctic', 'm249@urban', 'r870@moss']],
    [1, 1, ['ump45@cerakote', 'mp5', 'spas12@woodland']],
    [3, 1, ['barrett@desert', 'ak47@rustred', 'm4a1@gilded']],
    [0, 2, ['deagle@gilded', 'm1911@rustred', 'm9@cerakote', 'm1911']],
  ];
  s.push({
    name: 'racks_wide', time: '17:30', yaw: 180, pitch: -2, hud: false, hotbar: [],
    cmds: ['/tp ~0 ~0 ~8', 'fill game:planks-walnut-ud -6 0 -4 6 3 -4', 'fill game:planks-walnut-ud -6 0 -3 -6 3 0', 'fill air -5 0 -3 5 3 0',
      ...racks.map(([dx, dy, g]) => `rack ${dx} ${dy} -3 north ${g.join(' ')}`), '/tp ~0 ~0 ~1.5'],
    waitMs: 3000, settle: 1.5,
  });
  s.push({ name: 'racks_close', time: '17:30', yaw: 200, pitch: 4, hud: false, cmds: ['/tp ~0.8 ~0 ~-1.6'], waitMs: 800, settle: 1.0 });
  s.push({ name: 'racks_close2', time: '17:30', yaw: 160, pitch: 4, hud: false, cmds: ['/tp ~-2.2 ~0 ~0'], waitMs: 800, settle: 1.0 });
  s.push({ name: 'racks_held', time: '17:30', yaw: 190, pitch: 6, gun: 'ak47', camo: 'woodland', hud: false, cmds: ['/tp ~1.4 ~0 ~1'], waitMs: 800, settle: 1.0 });
  // ---- night pistol, lit by its own muzzle flash, back on the meadow
  s.push({ name: 'night_go', cmds: [`goto ${B.x} ${B.z} 0`], waitMs: 2500, time: '22:45', yaw: 255, gun: 'm1911', hud: false });
  for (const gun of ['m1911', 'deagle', 'm9'])
    s.push({ name: `night_${gun}`, time: '22:45', yaw: 255, pitch: -3, gun, hud: false, fire: 3, fireGap: 1, settle: 1.2 });
  s.push({ name: 'night_m4_fire', time: '22:45', yaw: 255, pitch: -3, gun: 'm4a1', att: ['reddot'], hud: false, fire: 3, fireGap: 1, settle: 1.2 });
  return s;
};

// ---------------------------------------------------------------- site B, second pass: ammunition on a plank table, gun racks in
// the sun, GUI shots over the golden meadow, the night pistol after the twilight has gone
SETS.siteB2 = () => {
  const s = [{ name: 'e_setup', cmds: [...BASE, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '17:40' }];
  s.push({ name: 'e_mow', cmds: ['fill air -9 0 -9 9 1 9', ...SKY], waitMs: 1500, yaw: 255, time: '17:40' });
  // ---- ammunition: a 7 x 3 walnut table north of the player, the loads in rows, seen close (telephoto)
  const rows = [
    ['ammo-9mm', 'ammo-45acp', 'ammo-50ae', 'ammo-556', 'ammo-762x39', 'ammo-762x51'],
    ['ammo-556-ap', 'ammo-556-hp', 'ammo-556-inc', 'ammo-762x51-match', 'ammo-762x39-inc', 'ammo-50bmg'],
    ['ammo-12ga', 'ammo-12ga-slug', 'ammo-12ga-inc', 'ammo-12ga-buck4', 'casing-556', 'primer-smallrifle'],
  ];
  const drops = [];
  rows.forEach((r, ri) => r.forEach((c, ci) => drops.push(`dropat ${c} ${((ci - 2.5) * 0.46).toFixed(2)} 1.05 ${(-1.25 - ri * 0.55).toFixed(2)}`)));
  s.push({
    name: 'ammo_table', time: '17:40', yaw: 180, pitch: 40, fov: 42, hud: false, hotbar: [],
    cmds: ['clear', 'fill game:planks-walnut-ud -3 0 -3 3 0 -1', ...drops], waitMs: 3000, settle: 1.5,
  });
  s.push({ name: 'ammo_table_b', time: '17:40', yaw: 180, pitch: 32, fov: 36, hud: false, settle: 1.0 });
  s.push({ name: 'ammo_table_c', time: '17:40', yaw: 200, pitch: 36, fov: 40, hud: false, cmds: ['/tp ~0.9 ~0 ~0.2'], waitMs: 600, settle: 1.0, post: ['/tp ~-0.9 ~0 ~-0.2', 'clear', 'fill air -3 0 -3 3 0 -1'] });
  // ---- gun racks: a birch wall 3 north, three racks and a pistol rack, lit by the low sun from the west
  const racks = [
    [-2, 1, ['m4a1@woodland', 'scarh@desert', 'ak47']],
    [0, 1, ['m40a3@arctic', 'm249@urban', 'r870@moss']],
    [2, 1, ['ump45@cerakote', 'barrett@desert', 'm4a1@gilded']],
    [0, 2, ['deagle@gilded', 'm1911@rustred', 'm9@cerakote', 'm1911']],
  ];
  s.push({
    name: 'racks2', time: '16:30', yaw: 180, pitch: 2, fov: 60, hud: false,
    cmds: ['fill air -6 0 -6 6 4 -1', 'fill game:planks-birch-ud -5 0 -4 5 3 -4', ...racks.map(([dx, dy, g]) => `rack ${dx} ${dy} -3 north ${g.join(' ')}`), '/tp ~0 ~0 ~0.4'],
    waitMs: 3000, settle: 1.5,
  });
  s.push({ name: 'racks2_34', time: '16:30', yaw: 205, pitch: 4, fov: 55, hud: false, cmds: ['/tp ~1.6 ~0 ~0'], waitMs: 700, settle: 1.0 });
  s.push({ name: 'racks2_close', time: '16:30', yaw: 180, pitch: 6, fov: 45, hud: false, cmds: ['/tp ~-1.6 ~0 ~0.6'], waitMs: 700, settle: 1.0, post: ['/tp ~0 ~0 ~-1'] });
  // ---- GUI shots over the meadow (HUD on): bench, restoration, handloading grid, ballistics handbook page
  s.push({ name: 'gui_bench', time: '17:40', yaw: 255, pitch: 25, hud: true, hotbar: ['m4a1', 'ak47', 'modernarsenal:attachment-acog', 'modernarsenal:attachment-suppressor', 'modernarsenal:gunkit'],
    cmds: ['bench 1 0 0 east scarh@desert+acog,suppressor,foregrip,extmag gunkit'], waitMs: 1500, ui: 'bench', settle: 1.5 });
  s.push({ name: 'gui_restore', time: '17:40', yaw: 255, pitch: 25, hud: true, hotbar: [],
    cmds: ['bench 1 0 0 east rusted:ak47 gunkit rustedpart-mechanism rustedpart-barrel game:fat*4'], waitMs: 1500, ui: 'bench', settle: 1.5, post: ['placeblock air 1 0 0'] });
  s.push({
    name: 'gui_handloading', time: '17:40', yaw: 255, pitch: 10, hud: true,
    cmds: ['/gamemode survival',
      'grid modernarsenal:casing-556*20 modernarsenal:primer-smallrifle*19 modernarsenal:reloadingpress game:blastingpowder*5 game:metalbit-lead*4 modernarsenal:bulletmould game:metalbit-copper*3 - -',
      'hotbar - modernarsenal:casing-556 modernarsenal:casing-556-worn modernarsenal:casing-762x51 modernarsenal:casing-9mm modernarsenal:hull-12ga modernarsenal:primer-smallrifle modernarsenal:ammo-556 modernarsenal:ammo-556-match game:blastingpowder',
      'stack modernarsenal:casing-556 48 1', 'stack modernarsenal:casing-556-worn 21 2', 'stack modernarsenal:casing-762x51 32 3', 'stack modernarsenal:casing-9mm 57 4',
      'stack modernarsenal:hull-12ga 14 5', 'stack modernarsenal:primer-smallrifle 64 6', 'stack modernarsenal:ammo-556 19 7 1', 'stack modernarsenal:ammo-556-match 30 8', 'stack game:blastingpowder 16 9'],
    waitMs: 1500, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', '/gamemode creative', 'hotbar'],
  });
  s.push({ name: 'gui_handbook', time: '17:40', yaw: 255, pitch: 10, hud: true, hotbar: [], handbook: 'modernarsenal-handloading', settle: 1.5 });
  // ---- night pistol (00:30: the twilight glow is gone)
  for (const gun of ['m1911', 'deagle'])
    s.push({ name: `night2_${gun}`, time: '00:30', yaw: 255, pitch: -3, gun, hud: false, fire: 3, fireGap: 1, settle: 1.5 });
  s.push({ name: 'night2_m1911_h120', time: '00:30', yaw: 120, pitch: -3, gun: 'm1911', hud: false, fire: 3, fireGap: 1, settle: 1.5 });
  return s;
};

// ---------------------------------------------------------------- final pass at site A (outfit as in OUTFIT): hero / cover, third
// person (tpDist now honoured), dusk tracers from the side, long range on a steel target and a deer, penetration with a burst,
// the wolf up close, the ammunition table and the racks close up
const D = { x: A.x - 24, z: A.z - 22 };   // a fresh patch of grassland west of site C (mown before use)
const TP_OUTFITS = {
  coat: [],
  herder: ['wear UpperBodyOver game:clothes-upperbodyover-emeraldreindeerherder'],
  hunter: ['wear UpperBodyOver game:clothes-upperbodyover-arctichunter'],
};
SETS.final1 = () => {
  const s = [{ name: 'f_setup', cmds: [...BASE, ...go(A.x, A.z, 6)], waitMs: 9000, yaw: 330, time: '18:35', gun: 'm4a1', att: ['reddot'] }];
  s.push({ name: 'f_sky', cmds: SKY, waitMs: 2500, yaw: 330, time: '18:35', gun: 'm4a1', att: ['reddot'] });
  // ---- hero, first-person hero and cover candidates (the sky there turns from blue to crimson over the minutes; several takes)
  for (const t of ['18:30', '18:40', '18:50'])
    for (const [gun, att, camo] of [['m4a1', ['reddot'], '-'], ['scarh', ['acog'], 'desert'], ['ak47', [], '-']])
      for (const [y, p] of [[320, -3], [335, -3], [328, -9]])
        s.push({ name: `h_${gun}_${t.replace(':', '')}_h${y}_p${-p}`, time: t, yaw: y, pitch: p, gun, att, camo, hud: false, settle: 1.2 });
  // ---- ground work on the fresh patch: mow it first
  s.push({ name: 'f_ground', cmds: ['fly off', `goto ${D.x} ${D.z} 0`, 'fill air -16 0 -12 16 2 24'], waitMs: 6000, yaw: 335, time: '18:40', gun: 'scarh', att: ['acog'], camo: 'desert' });
  // ---- third person: three outfits, behind / side, close camera
  for (const [k, cmds] of Object.entries(TP_OUTFITS))
    for (const [cam, dist, fov] of [['tp', 2.2, 55], ['tpside', 2.6, 50]])
      s.push({ name: `tp_${k}_${cam}`, cam, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: 335, pitch: -2, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, cmds, waitMs: cmds.length ? 1500 : 0, settle: 1.6 });
  s.push({ name: 'tp_reset', cmds: [OUTFIT[0]], waitMs: 1200, yaw: 335, time: '18:40' });
  // ---- tracers at dusk from the side, camera close
  for (const t of ['19:45', '20:10'])
    for (const gun of ['m249', 'ak47'])
      s.push({ name: `tr_${gun}_${t.replace(':', '')}`, cam: 'tpside', tpDist: 3.2, fov: 60, tpPose: 'aim', time: t, yaw: 335, pitch: -5, gun, ammoType: 'inc', hud: false, autoMs: 1300, autoEveryMs: 65, settle: 1.2 });
  // ---- penetration: an oak plank wall 4 ahead, the dummy 5.5 ahead; a burst of 5.56 through the wall; views
  s.push({
    name: 'pen2', time: '17:45', yaw: 0, gun: 'm4a1', hud: false,
    cmds: ['gore clear', 'fill air -4 0 2 4 4 10', 'fill game:planks-oak-ud -1 0 4 0 2 4', 'spawn modernarsenal:targetdummy 5.5 inert -0.5'], waitMs: 1800,
    aim: [4, 1.15], autoMs: 500, autoEveryMs: 250,
  });
  for (const [n, dx, dz, yaw, pitch] of [['34', 2.2, 2.6, 320, 10], ['side', 2.6, 4.8, 290, 14], ['close', 1.6, 4.9, 300, 18], ['wall', 0.6, 2.3, 350, 12]])
    s.push({ name: `pen2_${n}`, cmds: [`/tp ~${dx} ~0 ~${dz}`], waitMs: 700, yaw, pitch, settle: 0.5, hud: false, post: [`/tp ~${-dx} ~0 ~${-dz}`] });
  // ---- gore: the wolf at 4.5, two 5.56 rounds, then a close look
  s.push({
    name: 'gore2', time: '17:45', yaw: 300, gun: 'm4a1', hud: false,
    cmds: ['gore clear', 'spawn game:wolf-eurasian-adult-male 4.5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 2, fireGap: 20, afterMs: [300, 1500],
  });
  s.push({ name: 'gore2_close', time: '17:45', yaw: 300, gun: 'm4a1', hud: false, cmds: ['place 2.6 0'], waitMs: 900, aimAt: 'chest', aimEntity: 'game:wolf-*', settle: 0.6 });
  s.push({ name: 'gore2_turn', time: '17:45', yaw: 300, gun: 'm4a1', hud: false, cmds: ['turn 50'], waitMs: 900, aimAt: 'chest', aimEntity: 'game:wolf-*', settle: 0.6, post: ['gore clear'] });
  // ---- long range: a steel target 200 ahead and a deer 110 ahead on the ground, seen from 10 above through the M40A3 scope
  s.push({ name: 'lr_place', time: '17:30', yaw: 0, gun: 'm40a3', hud: false, cmds: ['gore clear', 'placeground modernarsenal:steeltarget-north 0 200 0', 'placeground modernarsenal:steeltarget-north 0 200 1'], waitMs: 2500 });
  s.push({ name: 'lr_steel', time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: [...go(D.x, D.z, 10), 'zero 200'], waitMs: 4000, aimMark: 0, settle: 2 });
  s.push({ name: 'lr_steel_barrett', time: '17:30', gun: 'barrett', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimMark: 0, settle: 2 });
  s.push({ name: 'lr_deer_spawn', time: '17:30', yaw: 0, gun: 'm40a3', hud: false, cmds: ['groundspawn game:deer-elk-adult-male -6 110 inert 200'], waitMs: 3000 });
  s.push({ name: 'lr_deer', time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: ['zero 100'], waitMs: 800, aimMark: 0, settle: 2 });
  s.push({ name: 'lr_deer_nohud_hip', time: '17:30', gun: 'm40a3', hud: false, waitMs: 300, aimMark: 0, settle: 1 });
  // ---- the ammunition table again, looked at from a better height, and the racks close up, built on the patch
  const rows = [
    ['ammo-9mm', 'ammo-45acp', 'ammo-50ae', 'ammo-556', 'ammo-762x39', 'ammo-762x51'],
    ['ammo-556-ap', 'ammo-556-hp', 'ammo-556-inc', 'ammo-762x51-match', 'ammo-762x39-inc', 'ammo-50bmg'],
    ['ammo-12ga', 'ammo-12ga-slug', 'ammo-12ga-inc', 'ammo-12ga-buck4', 'casing-556', 'primer-smallrifle'],
  ];
  const drops = [];
  rows.forEach((r, ri) => r.forEach((c, ci) => drops.push(`dropat ${c} ${((ci - 2.5) * 0.46).toFixed(2)} 1.05 ${(1.6 + ri * 0.55).toFixed(2)}`)));
  s.push({
    name: 'ammo2', time: '17:40', yaw: 0, pitch: 24, fov: 36, hud: false, hotbar: [],
    cmds: ['fly off', `goto ${D.x} ${D.z} 0`, 'clear', 'fill game:planks-walnut-ud -3 0 1 3 0 3', ...drops], waitMs: 3500, settle: 1.5,
  });
  s.push({ name: 'ammo2_b', time: '17:40', yaw: 0, pitch: 30, fov: 30, hud: false, settle: 1.0 });
  s.push({ name: 'ammo2_c', time: '17:40', yaw: 20, pitch: 26, fov: 34, hud: false, cmds: ['/tp ~-0.9 ~0 ~0'], waitMs: 600, settle: 1.0, post: ['/tp ~0.9 ~0 ~0', 'clear', 'fill air -3 0 1 3 0 3'] });
  const racks = [
    [-2, 1, ['m4a1@woodland', 'scarh@desert', 'ak47']],
    [0, 1, ['m40a3@arctic', 'm249@urban', 'r870@moss']],
    [2, 1, ['ump45@cerakote', 'barrett@desert', 'm4a1@gilded']],
    [0, 2, ['deagle@gilded', 'm1911@rustred', 'm9@cerakote', 'm1911']],
  ];
  s.push({
    name: 'racks3', time: '16:30', yaw: 0, pitch: 3, fov: 50, hud: false,
    cmds: ['fill air -6 0 1 6 4 6', 'fill game:planks-birch-ud -5 0 4 5 3 4', ...racks.map(([dx, dy, g]) => `rack ${dx} ${dy} 3 south ${g.join(' ')}`)],
    waitMs: 3000, settle: 1.5,
  });
  s.push({ name: 'racks3_mid', time: '16:30', yaw: 0, pitch: 4, fov: 32, hud: false, settle: 1.0 });
  s.push({ name: 'racks3_34', time: '16:30', yaw: 340, pitch: 4, fov: 38, hud: false, cmds: ['/tp ~1.3 ~0 ~0.6'], waitMs: 700, settle: 1.0 });
  s.push({ name: 'racks3_held', time: '16:30', yaw: 350, pitch: 6, fov: 50, gun: 'ak47', camo: 'woodland', hud: false, settle: 1.0 });
  return s;
};

// ---------------------------------------------------------------- GUI, second pass at site B: the handloading grid with full bags,
// the ballistics page scrolled to the rifle loads
SETS.gui2 = () => {
  const s = [{ name: 'g_setup', cmds: [...BASE, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '17:40' }];
  const bagItems = [
    'modernarsenal:casing-556*64', 'modernarsenal:casing-556*37', 'modernarsenal:casing-556-worn*22', 'modernarsenal:casing-556-tired*9',
    'modernarsenal:casing-762x51*40', 'modernarsenal:casing-762x51-worn*12', 'modernarsenal:casing-9mm*64', 'modernarsenal:casing-45acp*28',
    'modernarsenal:hull-12ga*18', 'modernarsenal:hull-12ga-worn*7', 'modernarsenal:casing-50bmg*10', 'modernarsenal:casing-50ae*14',
    'modernarsenal:primer-smallrifle*64', 'modernarsenal:primer-largerifle*48', 'modernarsenal:primer*64', 'modernarsenal:primer-shotshell*30',
    'game:blastingpowder*32', 'game:metalbit-lead*40', 'game:metalbit-copper*24', 'game:metalbit-brass*16',
    'modernarsenal:ammo-556*60*1', 'modernarsenal:ammo-556-match*30', 'modernarsenal:ammo-762x51*40', 'modernarsenal:ammo-9mm*64',
  ];
  s.push({
    name: 'gui_handloading2', time: '17:40', yaw: 255, pitch: 10, hud: true,
    cmds: ['/gamemode survival',
      'grid modernarsenal:casing-556*20 modernarsenal:primer-smallrifle*19 modernarsenal:reloadingpress game:blastingpowder*5 game:metalbit-lead*4 modernarsenal:bulletmould game:metalbit-copper*3 - -',
      'invset backpack 0 game:backpack-sturdy game:backpack-sturdy game:backpack-sturdy game:backpack-sturdy',
      `invset backpack 4 ${bagItems.join(' ')}`,
      'hotbar m4a1 modernarsenal:casing-556 modernarsenal:casing-556-worn modernarsenal:casing-762x51 modernarsenal:casing-9mm modernarsenal:hull-12ga modernarsenal:primer-smallrifle modernarsenal:ammo-556 modernarsenal:ammo-556-match game:blastingpowder',
      'stack modernarsenal:casing-556 48 1', 'stack modernarsenal:casing-556-worn 21 2', 'stack modernarsenal:casing-762x51 32 3', 'stack modernarsenal:casing-9mm 57 4',
      'stack modernarsenal:hull-12ga 14 5', 'stack modernarsenal:primer-smallrifle 64 6', 'stack modernarsenal:ammo-556 19 7 1', 'stack modernarsenal:ammo-556-match 30 8', 'stack game:blastingpowder 16 9'],
    waitMs: 2500, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', 'invset backpack 0 - - - -', '/gamemode creative', 'hotbar'],
  });
  for (const y of [150, 300, 450, 600])
    s.push({ name: `gui_handbook_s${y}`, time: '17:40', yaw: 255, pitch: 10, hud: true, hotbar: [], handbook: 'modernarsenal-handloading', hbScroll: y, settle: 1.0 });
  return s;
};

// ---------------------------------------------------------------- final pass 2 on the patch D: third person and dusk tracers in the
// dark herder coat, the wolf brought down (wounds and blood pool), long-range scope views over open ground in several directions
const TP_LOOK = ['wear UpperBodyOver game:clothes-upperbodyover-emeraldreindeerherder'];
SETS.final2 = () => {
  const s = [{ name: 'q_setup', cmds: [...BASE, ...TP_LOOK, 'fly off', `goto ${D.x} ${D.z} 0`, 'fill air -16 0 -12 16 2 24'], waitMs: 9000, yaw: 335, time: '18:40', gun: 'scarh', att: ['acog'], camo: 'desert' }];
  // ---- third person
  for (const [cam, dist, fov, y] of [['tpside', 2.6, 50, 335], ['tpside', 2.2, 45, 300], ['tp', 2.0, 50, 335], ['tpfront', 2.4, 50, 150]])
    s.push({ name: `tp2_${cam}_${y}_${dist}`, cam, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: y, pitch: -2, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, settle: 1.6 });
  s.push({ name: 'tp2_m4_side', cam: 'tpside', tpDist: 2.4, fov: 48, tpPose: 'aim', time: '18:40', yaw: 335, pitch: -2, gun: 'm4a1', att: ['reddot', 'foregrip'], camo: 'woodland', hud: false, settle: 1.6 });
  // ---- tracers at dusk, aimed a little up so the streaks cross the sky
  for (const t of ['20:20', '20:45'])
    for (const gun of ['m249', 'ak47'])
      s.push({ name: `tr2_${gun}_${t.replace(':', '')}`, cam: 'tpside', tpDist: 3.0, fov: 60, tpPose: 'aim', time: t, yaw: 335, pitch: -9, gun, ammoType: 'inc', hud: false, autoMs: 1500, autoEveryMs: 50, settle: 1.2 });
  // ---- the wolf brought down: four 5.56 rounds, then the body and the blood from closer
  s.push({ name: 'q_fp', cmds: [OUTFIT[0]], waitMs: 1000, yaw: 300, time: '17:45' });
  s.push({
    name: 'gore3', time: '17:45', yaw: 300, gun: 'm4a1', hud: false,
    cmds: ['gore clear', 'spawn game:wolf-eurasian-adult-male 5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 4, fireGap: 8, afterMs: [400, 2500, 5000],
  });
  s.push({ name: 'gore3_near', time: '17:45', yaw: 300, pitch: 30, gun: 'm4a1', hud: false, cmds: ['/tp ~-1.7 ~0 ~1'], waitMs: 1500, aimAt: '0.3', aimEntity: 'game:wolf-*', settle: 0.8 });
  s.push({ name: 'gore3_near_hud', time: '17:45', yaw: 300, pitch: 35, gun: 'm4a1', hud: false, settle: 0.5, post: ['gore clear'] });
  // ---- long range: a steel target 200 out and a deer 150 out in several directions, scoped from 20 above
  for (const yaw of [300, 330, 30, 60, 210]) {
    const r = d => [Math.round(Math.sin(yaw * Math.PI / 180) * d), Math.round(Math.cos(yaw * Math.PI / 180) * d)];
    const [tx, tz] = r(200), [dx, dz] = r(150);
    s.push({ name: `lr2_${yaw}_place`, time: '17:30', yaw, gun: 'm40a3', hud: false, cmds: ['fly off', `goto ${D.x} ${D.z} 0`, `placeground modernarsenal:steeltarget-north ${tx} ${tz} 0`, `placeground modernarsenal:steeltarget-north ${tx} ${tz} 1`], waitMs: 2500 });
    s.push({ name: `lr2_${yaw}_steel`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: [...go(D.x, D.z, 20), 'zero 200'], waitMs: 3000, aimMark: 0.5, settle: 2 });
    s.push({ name: `lr2_${yaw}_deerspawn`, time: '17:30', yaw, gun: 'm40a3', hud: false, cmds: ['fly off', `goto ${D.x} ${D.z} 0`, `groundspawn game:deer-elk-adult-male ${dx} ${dz} inert ${(yaw + 120) % 360}`], waitMs: 2500 });
    s.push({ name: `lr2_${yaw}_deer`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: [...go(D.x, D.z, 20), 'zero 200'], waitMs: 3000, aimMark: 0, settle: 2 });
  }
  return s;
};

// ---------------------------------------------------------------- final pass 3 on patch D: over-penetration made visible: a 7.62x51
// round through a leaded glass pane into a melon target (it bursts), and a .50 BMG through an oak plank wall into one
SETS.final3 = () => {
  const s = [{ name: 'm_setup', cmds: [...BASE, 'fly off', `goto ${D.x} ${D.z} 0`, 'fill air -16 0 -12 16 2 24'], waitMs: 9000, yaw: 0, time: '17:45', gun: 'scarh' }];
  const glass = ['gore clear', 'fill air -4 0 2 4 4 10', 'fill game:glasspane-leaded-aged-ew -1 0 4 1 2 4', 'fill game:planks-oak-ud 0 0 7 0 0 7', 'setblock modernarsenal:melontarget 0 1 7'];
  for (const [cam, extra] of [['fp', {}], ['tp', { cam: 'tp', tpDist: 2.0, fov: 45, tpPose: 'aim' }]])
    s.push({ name: `mel_glass_${cam}`, time: '17:45', yaw: 0, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, cmds: glass, waitMs: 1500, aim: [7, 1.5], fire: 1, afterMs: [40, 90, 160, 300, 700], ...extra });
  const planks = ['gore clear', 'fill air -4 0 2 4 4 10', 'fill game:planks-oak-ud -1 0 4 0 2 4', 'fill game:planks-oak-ud 0 0 7 0 0 7', 'setblock modernarsenal:melontarget 0 1 7'];
  for (const [cam, extra] of [['fp', {}], ['tp', { cam: 'tp', tpDist: 2.0, fov: 45, tpPose: 'aim' }]])
    s.push({ name: `mel_planks_${cam}`, time: '17:45', yaw: 3, gun: 'barrett', hud: false, cmds: planks, waitMs: 1500, aim: [7, 1.5], fire: 1, afterMs: [40, 90, 160, 300, 700], ...extra });
  // the gel block behind glass (holes stay visible in the translucent gel)
  s.push({
    name: 'gel_glass', time: '17:45', yaw: 0, gun: 'm4a1', hud: false,
    cmds: ['gore clear', 'fill air -4 0 2 4 4 10', 'fill game:glasspane-leaded-aged-ew -1 0 4 1 2 4', 'fill game:planks-oak-ud 0 0 6 0 0 6', 'setblock modernarsenal:geltarget 0 1 6'],
    waitMs: 1500, aim: [6, 1.5], fire: 4, fireGap: 10, afterMs: [600],
  });
  // a bigger plank hut 16 ahead for the RPG, first and third person
  const hut = ['fill air -5 0 10 5 6 22', 'fill game:planks-oak-ud -3 0 14 3 4 19', 'fill air -2 0 15 2 3 18', 'fill game:planks-pine-ud -3 5 14 3 5 19', 'fill air -1 0 14 1 2 14'];
  s.push({ name: 'hut_before', time: '17:45', yaw: 0, pitch: 2, gun: 'rpg7', hud: false, cmds: ['gore clear', ...hut], waitMs: 2000 });
  s.push({ name: 'hut_rpg_fp', time: '17:45', yaw: 6, gun: 'rpg7', hud: false, aim: [14, 2.5], fire: 1, afterMs: [200, 300, 400, 500, 650, 850] });
  s.push({ name: 'hut_rebuild', time: '17:45', yaw: 0, gun: 'rpg7', hud: false, cmds: hut, waitMs: 2000 });
  s.push({ name: 'hut_rpg_tp', cam: 'tp', tpDist: 2.4, fov: 50, tpPose: 'aim', time: '17:45', yaw: 354, gun: 'rpg7', hud: false, aim: [14, 2.5], fire: 1, afterMs: [200, 300, 400, 500, 650, 850] });
  s.push({ name: 'gel_glass_34', cmds: ['/tp ~2 ~0 ~2.6'], waitMs: 700, yaw: 330, pitch: 12, settle: 0.5, hud: false, post: ['/tp ~-2 ~0 ~-2.6'] });
  return s;
};

// ---------------------------------------------------------------- final pass 4 at a clean mown patch E east of site A (the patch D
// kept the racks' wall top): third person and dusk tracers in the herder coat, the wolf brought down by 7.62, and the long-range
// scope from 25 above site A over its open grass towards the mesa
const E = { x: A.x + 30, z: A.z + 10 };
SETS.final4 = () => {
  const s = [{ name: 'n_setup', cmds: [...BASE, ...TP_LOOK, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 3 24'], waitMs: 9000, yaw: 335, time: '18:40', gun: 'scarh', att: ['acog'], camo: 'desert' }];
  s.push({ name: 'n_sky', cmds: SKY, waitMs: 2000, yaw: 335, time: '18:40', gun: 'scarh', att: ['acog'], camo: 'desert' });
  for (const [cam, dist, fov, y] of [['tpside', 2.2, 45, 300], ['tpside', 2.6, 50, 335], ['tpside', 2.2, 45, 250], ['tp', 2.0, 50, 335], ['tpfront', 2.4, 50, 150]])
    s.push({ name: `tp3_${cam}_${y}_${dist}`, cam, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: y, pitch: -2, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, settle: 1.6 });
  s.push({ name: 'tp3_m4_side', cam: 'tpside', tpDist: 2.2, fov: 45, tpPose: 'aim', time: '18:40', yaw: 300, pitch: -2, gun: 'm4a1', att: ['reddot', 'foregrip'], camo: 'woodland', hud: false, settle: 1.6 });
  for (const t of ['19:50', '20:15'])
    for (const gun of ['m249', 'ak47'])
      s.push({ name: `tr3_${gun}_${t.replace(':', '')}`, cam: 'tpside', tpDist: 3.0, fov: 60, tpPose: 'aim', time: t, yaw: 300, pitch: -6, gun, ammoType: 'inc', hud: false, autoMs: 1500, autoEveryMs: 50, settle: 1.2 });
  // ---- the wolf brought down by 7.62x51 rounds (first person), then a look at the body and the blood
  s.push({ name: 'n_fp', cmds: [OUTFIT[0]], waitMs: 1000, yaw: 300, time: '17:45' });
  s.push({
    name: 'gore4', time: '17:45', yaw: 300, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false,
    cmds: ['gore clear', 'spawn game:wolf-eurasian-adult-male 5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 5, fireGap: 10, afterMs: [500, 2500, 5000],
  });
  s.push({ name: 'gore4_near', time: '17:45', yaw: 300, pitch: 32, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, cmds: ['/tp ~-1.7 ~0 ~1'], waitMs: 1500, aimAt: '0.2', aimEntity: 'game:wolf-*', settle: 0.8, post: ['gore clear'] });
  // ---- long range from 25 above site A: a deer and a steel target out on the open grass towards the mesa
  for (const [yaw, d] of [[335, 120], [345, 150], [325, 160]]) {
    const r = k => [Math.round(Math.sin(yaw * Math.PI / 180) * k), Math.round(Math.cos(yaw * Math.PI / 180) * k)];
    const [dx, dz] = r(d), [tx, tz] = r(d + 8);
    s.push({ name: `lr3_${yaw}_${d}_place`, time: '17:30', yaw, gun: 'm40a3', hud: false, cmds: ['gore clear', 'fly off', `goto ${A.x} ${A.z} 0`, `placeground modernarsenal:steeltarget-north ${tx + 3} ${tz} 0`, `groundspawn game:deer-elk-adult-male ${dx} ${dz} inert ${(yaw + 100) % 360}`], waitMs: 2500 });
    s.push({ name: `lr3_${yaw}_${d}`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: [...go(A.x, A.z, 25), 'zero 200'], waitMs: 3000, aimMark: 0, settle: 2 });
    s.push({ name: `lr3_${yaw}_${d}_wide`, time: '17:30', gun: 'm40a3', hud: false, waitMs: 300, aimMark: 0, settle: 1 });
  }
  return s;
};

// ---------------------------------------------------------------- final pass 5: long range on a chalk backstop with a steel plate on
// the open grass 200 / 250 m out from 25 above site A (a deer closer in), and the gel block behind a window, close
SETS.final5 = () => {
  const s = [{ name: 'p_setup', cmds: [...BASE, 'fly off', `goto ${A.x} ${A.z} 0`], waitMs: 9000, yaw: 335, time: '17:30', gun: 'm40a3' }];
  for (const [yaw, d] of [[335, 200], [345, 250], [325, 220]]) {
    const r = k => [Math.round(Math.sin(yaw * Math.PI / 180) * k), Math.round(Math.cos(yaw * Math.PI / 180) * k)];
    const [wx, wz] = r(d), [px, pz] = r(d - 2);
    s.push({ name: `lr4_${yaw}_${d}_place`, time: '17:30', yaw, gun: 'm40a3', hud: false, cmds: ['fly off', `goto ${A.x} ${A.z} 0`, `placeground modernarsenal:steeltarget-north ${px} ${pz} 0`, `groundfill game:rock-chalk ${wx} ${wz} 2 3`], waitMs: 2500 });
    s.push({ name: `lr4_${yaw}_${d}`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: [...go(A.x, A.z, 25), 'zero 200'], waitMs: 3500, aimMark: -0.8, settle: 2 });
    s.push({ name: `lr4_${yaw}_${d}_barrett`, time: '17:30', gun: 'barrett', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimMark: -0.8, settle: 2 });
  }
  s.push({ name: 'lr4_deer_place', time: '17:30', yaw: 335, gun: 'm40a3', hud: false, cmds: ['fly off', `goto ${A.x} ${A.z} 0`, 'groundspawn game:deer-elk-adult-male -30 75 inert 90'], waitMs: 2500 });
  s.push({ name: 'lr4_deer', time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: [...go(A.x, A.z, 12), 'zero 100'], waitMs: 3000, aimMark: 0, settle: 2 });
  // ---- the gel block behind a window, close
  s.push({
    name: 'gel2', time: '17:45', yaw: 0, gun: 'm4a1', hud: false,
    cmds: ['fly off', `goto ${E.x} ${E.z} 0`, 'gore clear', 'fill air -4 0 1 4 4 8', 'fill game:glasspane-leaded-aged-ew -1 0 2 1 2 2', 'fill game:planks-oak-ud 0 0 4 0 0 4', 'setblock modernarsenal:geltarget 0 1 4'],
    waitMs: 3000, aim: [4, 1.5], fire: 5, fireGap: 10, afterMs: [80, 800],
  });
  s.push({ name: 'gel2_34', cmds: ['/tp ~1.6 ~0 ~1'], waitMs: 700, yaw: 335, pitch: 14, settle: 0.5, hud: false, post: ['/tp ~-1.6 ~0 ~-1'] });
  s.push({ name: 'gel2_close', cmds: ['/tp ~1.2 ~0 ~2.4'], waitMs: 700, yaw: 330, pitch: 22, settle: 0.5, hud: false, post: ['/tp ~-1.2 ~0 ~-2.4'] });
  return s;
};

// ---------------------------------------------------------------- final pass 6: long range from the top of the mesa down onto the
// mown patch E (~230 m): a steel plate in front of a small chalk backstop, scoped with the M40A3 and the Barrett, HUD on (zero)
SETS.final6 = () => {
  const s = [{ name: 'r_setup', cmds: [...BASE, 'fly off', `goto ${E.x} ${E.z} 0`], waitMs: 9000, yaw: 0, time: '17:30', gun: 'm40a3' }];
  s.push({ name: 'r_place', time: '17:30', yaw: 0, gun: 'm40a3', hud: false, cmds: ['fill air -3 0 6 3 3 9', 'groundfill game:rock-chalk 0 8 2 3', 'placeground modernarsenal:steeltarget-north 0 6 0'], waitMs: 1500 });
  for (const [n, mx, mz] of [['a', -126, -20], ['b', -110, 10], ['c', -140, -40]]) {
    s.push({ name: `lr5_${n}`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: [...go(mx, mz, 2), 'zero 200'], waitMs: 6000, aimMark: 0, settle: 2 });
    s.push({ name: `lr5_${n}_barrett`, time: '17:30', gun: 'barrett', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimMark: 0, settle: 2 });
    s.push({ name: `lr5_${n}_wide`, time: '17:30', gun: 'm40a3', hud: false, waitMs: 300, aimMark: 0, settle: 1 });
  }
  return s;
};

// ---------------------------------------------------------------- re-take 1 (after 0.500.0-pre.1), on patch E: over-penetration into the
// target dummy (through oak planks with the .50 BMG, through a leaded window with 5.56, and a direct hit as the control), the RPG on
// a plank shed to the north, the long-range scope from the mesa top onto a brown bear and an elk standing on patch E (spawned while
// the player is near, then kept on the client by run-shots.ps1 -TrackingRange), gun racks on a west-facing wall in the low sun and
// lantern light, and night tracers. Needs the world of the earlier passes (patch E mown by final4).
SETS.reshoot1 = () => {
  const s = [{ name: 'x_setup', cmds: [...BASE, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 3 24'], waitMs: 9000, yaw: 0, time: '17:45', gun: 'barrett' }];
  const clean = ['gore clear', 'fill air -4 0 1 4 4 10'];
  // views after a penetration shot: from the side (the wall and the dummy), behind the wall in front of the dummy, and close
  const views = (n) => [
    { name: `${n}_side`, cmds: ['/tp ~2.4 ~0 ~1.6'], waitMs: 700, yaw: 328, pitch: 9, settle: 0.5, hud: false, post: ['/tp ~-2.4 ~0 ~-1.6'] },
    { name: `${n}_behind`, cmds: ['/tp ~1.4 ~0 ~4.9'], waitMs: 700, yaw: 308, pitch: 16, settle: 0.5, hud: false, post: ['/tp ~-1.4 ~0 ~-4.9'] },
    { name: `${n}_close`, cmds: ['/tp ~0.9 ~0 ~4.7'], waitMs: 700, yaw: 330, pitch: 22, settle: 0.5, hud: false, post: ['/tp ~-0.9 ~0 ~-4.7'] },
  ];
  // ---- control: 5.56 straight into the dummy 6 ahead
  s.push({ name: 'dd_direct', time: '17:45', yaw: 0, gun: 'm4a1', hud: false, cmds: [...clean, 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500, aim: [6, 1.1], fire: 3, fireGap: 14, afterMs: [800] });
  s.push(...views('dd_direct'));
  // ---- .50 BMG through a one-block oak plank column 4 ahead into the dummy 6 ahead
  s.push({ name: 'dd_bmg', time: '17:45', yaw: 0, gun: 'barrett', hud: false, cmds: [...clean, 'fill game:planks-oak-ud 0 0 4 0 2 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500, aim: [4, 1.2], fire: 2, fireGap: 40, afterMs: [800] });
  s.push(...views('dd_bmg'));
  s.push({ name: 'dd_bmg_tp', cam: 'tpside', tpDist: 3.0, fov: 50, tpPose: 'aim', time: '17:45', yaw: 0, gun: 'barrett', hud: false, settle: 1.0 });
  // ---- 5.56 through a leaded glass pane 4 ahead into the dummy 6 ahead
  s.push({ name: 'dd_glass', time: '17:45', yaw: 0, gun: 'm4a1', hud: false, cmds: [...clean, 'fill game:glasspane-leaded-aged-ew -1 0 4 1 2 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500, aim: [4, 1.2], fire: 3, fireGap: 14, afterMs: [800] });
  s.push(...views('dd_glass'));
  // ---- RPG on a plank shed 13..16 north, first person (crosshair on the right half of the shed: the launcher covers the right of
  // the frame) and third person from the side
  const shed = ['fill air -5 0 -17 5 6 -2', 'fill game:planks-oak-ud -2 0 -16 2 3 -13', 'fill air -1 0 -15 1 2 -14', 'fill game:planks-oak-ud -2 4 -16 2 4 -13'];
  const after = [100, 160, 240, 330, 450, 600, 800, 1050, 1400, 1900, 2600];
  s.push({ name: 'rp_before', time: '17:45', yaw: 174, pitch: 2, gun: 'rpg7', hud: false, cmds: [...clean, ...shed], waitMs: 2000 });
  s.push({ name: 'rp_fp', time: '17:45', yaw: 174, gun: 'rpg7', hud: false, aim: [13, 1.6], fire: 1, afterMs: after });
  s.push({ name: 'rp_rebuild', time: '17:45', yaw: 174, gun: 'rpg7', hud: false, cmds: shed, waitMs: 2000 });
  s.push({ name: 'rp_tpside', cam: 'tpside', tpDist: 3.2, fov: 55, tpPose: 'aim', time: '17:45', yaw: 178, gun: 'rpg7', hud: false, aim: [13, 1.6], fire: 1, afterMs: after });
  s.push({ name: 'rp_rebuild2', time: '17:30', yaw: 174, gun: 'rpg7', hud: false, cmds: shed, waitMs: 2000 });
  s.push({ name: 'rp_fp_1730', time: '17:30', yaw: 172, gun: 'rpg7', hud: false, aim: [13, 2.2], fire: 1, afterMs: after });
  // ---- long range: a brown bear and an elk on patch E (south, 13..15 out), the steel plate beside them; scoped from the mesa top
  // (~230 m), hovering above the canopy
  s.push({
    name: 'lr_place', time: '17:30', yaw: 0, gun: 'm40a3', hud: false,
    cmds: ['gore clear', 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -8 0 10 8 3 18', 'placeground modernarsenal:steeltarget-north -3 15 0',
      'groundspawn game:deer-elk-adult-male 4 14 inert 40', 'groundspawn game:bear-brown-adult-male 0 13 inert 220'],
    waitMs: 3000,
  });
  for (const [n, mx, mz, dy] of [['c', -140, -40, 12], ['d', -130, -30, 14], ['e', -150, -55, 12]]) {
    s.push({ name: `lr_${n}_m40`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: ['fly on', `goto ${mx} ${mz} ${dy}`, 'zero 200'], waitMs: 7000, aimMark: 0, settle: 2 });
    s.push({ name: `lr_${n}_barrett`, time: '17:30', gun: 'barrett', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimMark: 0, settle: 2 });
    s.push({ name: `lr_${n}_wide`, time: '17:30', gun: 'm40a3', hud: false, waitMs: 300, aimMark: 0, settle: 1 });
  }
  // ---- gun racks on a birch wall 4 east of the player (it faces west: the low sun lights it), lanterns between and under the racks
  const racks = [
    [3, 1, -2, ['m4a1@woodland', 'scarh@desert', 'm4a1@gilded']],
    [3, 1, 0, ['m40a3@arctic', 'm249@urban', 'r870@moss']],
    [3, 1, 2, ['ump45@cerakote', 'barrett@desert', 'ak47']],
    [3, 2, 0, ['deagle@gilded', 'm1911@rustred', 'm9@cerakote', 'm1911']],
  ];
  s.push({
    name: 'rk_build', time: '18:35', yaw: 90, pitch: 3, fov: 50, hud: false,
    cmds: ['gore clear', 'fly off', `goto ${E.x - 8} ${E.z} 0`, 'fill air -1 0 -7 5 5 7', 'fill game:planks-birch-ud 4 0 -5 4 3 5',
      ...racks.map(([dx, dy, dz, g]) => `rack ${dx} ${dy} ${dz} east ${g.join(' ')}`),
      'placeblock game:lantern-large-east 3 2 -1', 'placeblock game:lantern-large-east 3 2 1', 'placeblock game:lantern-large-up 3 0 -1', 'placeblock game:lantern-large-up 3 0 1'],
    waitMs: 3000, settle: 1.5,
  });
  for (const t of ['18:35', '19:05', '19:35', '20:10'])
    for (const [n, yaw, fov, tp] of [['w', 90, 50, null], ['m', 90, 34, null], ['a', 72, 40, ['/tp ~0 ~0 ~-1.3', '/tp ~0 ~0 ~1.3']]])
      s.push({ name: `rk_${t.replace(':', '')}_${n}`, time: t, yaw, pitch: 4, fov, hud: false, cmds: tp ? [tp[0]] : [], waitMs: tp ? 700 : 0, settle: 1.2, post: tp ? [tp[1]] : [] });
  // ---- night tracers: M249 and AK-47 incendiary tracers in a burst, first person and from the side, aimed a little up
  s.push({ name: 'tn_go', cmds: ['fly off', `goto ${E.x} ${E.z} 0`], waitMs: 2500, time: '21:00', yaw: 335, gun: 'm249', hud: false });
  for (const t of ['20:40', '21:30'])
    for (const [gun, cam] of [['m249', 'fp'], ['ak47', 'fp'], ['m249', 'tpside']])
      s.push({ name: `tn_${gun}_${cam}_${t.replace(':', '')}`, cam, tpDist: 3.0, fov: cam === 'fp' ? 70 : 55, tpPose: 'aim', time: t, yaw: 335, pitch: -7, gun, ammoType: 'inc', hud: false, autoMs: 1600, autoEveryMs: 60, settle: 1.2 });
  return s;
};

// ---------------------------------------------------------------- re-take 2 on patch E (after reshoot1): over-penetration shot with
// the sights (hip fire spreads ~3.5 degrees with the M4 and ~12 with the Barrett, which is why the dummy behind a wall was missed in
// the earlier passes), the long-range scope on a bear and two elk on re-grassed ground, the RPG on a wider shed (first person and
// from the side), and the gun racks without a gun in hand or lanterns.
SETS.reshoot2 = () => {
  const s = [{ name: 'y_setup', cmds: [...BASE, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 3 24'], waitMs: 9000, yaw: 0, time: '17:45', gun: 'barrett' }];
  const clean = ['gore clear', 'fill air -4 0 1 4 4 10'];
  const views = (n) => [
    { name: `${n}_v1`, cmds: ['/tp ~3.5 ~0 ~2.5'], waitMs: 800, yaw: 315, pitch: 8, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-3.5 ~0 ~-2.5'] },
    { name: `${n}_v2`, cmds: ['/tp ~2.6 ~0 ~1.2'], waitMs: 800, yaw: 324, pitch: 9, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-2.6 ~0 ~-1.2'] },
    { name: `${n}_v3`, cmds: ['/tp ~2.2 ~0 ~4.6'], waitMs: 800, yaw: 302, pitch: 14, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-2.2 ~0 ~-4.6'] },
    { name: `${n}_v4`, cmds: ['/tp ~1.6 ~0 ~0.4'], waitMs: 800, yaw: 340, pitch: 8, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-1.6 ~0 ~-0.4'] },
  ];
  // ---- 5.56 through a leaded window (3 x 3 panes, 4 ahead) into the dummy 6 ahead, aimed down the sights at its chest
  s.push({ name: 'pg_1', time: '17:45', yaw: 0, gun: 'm4a1', ads: true, hud: false, cmds: [...clean, 'fill game:glasspane-leaded-aged-ew -1 0 4 1 2 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500, aim: [6, 1.05], fire: 1, afterMs: [300] });
  s.push({ name: 'pg_2', time: '17:45', yaw: 1.2, gun: 'm4a1', ads: true, hud: false, waitMs: 300, aim: [6, 1.2], fire: 1, afterMs: [300] });
  s.push({ name: 'pg_3', time: '17:45', yaw: 358.8, gun: 'm4a1', ads: true, hud: false, waitMs: 300, aim: [6, 0.92], fire: 1, afterMs: [800] });
  s.push(...views('pg'));
  // ---- .50 BMG through an oak plank wall (3 wide, 2 high, 4 ahead) into the dummy 6 ahead, through the scope
  s.push({ name: 'pb_1', time: '17:45', yaw: 0, gun: 'barrett', ads: true, hud: false, cmds: [...clean, 'fill game:planks-oak-ud -1 0 4 1 1 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500, aim: [6, 1.05], fire: 1, afterMs: [300] });
  s.push({ name: 'pb_2', time: '17:45', yaw: 1.0, gun: 'barrett', ads: true, hud: false, waitMs: 600, aim: [6, 1.22], fire: 1, afterMs: [800] });
  s.push(...views('pb'));
  s.push({ name: 'pb_tp', cam: 'tpside', tpDist: 3.0, fov: 50, tpPose: 'aim', time: '17:45', yaw: 0, pitch: 4, gun: 'barrett', hud: false, settle: 1.0 });
  // ---- RPG on a wider plank shed 11..14 north (x -4..2: it fills the left of the frame, beside the launcher)
  const shed = ['fill air -7 0 -16 5 6 -2', 'fill game:planks-oak-ud -4 0 -14 2 3 -11', 'fill air -3 0 -13 1 2 -12', 'fill game:planks-oak-ud -4 4 -14 2 4 -11'];
  const after = [120, 200, 280, 360, 450, 560, 700, 900];
  s.push({ name: 'rq_before', time: '17:45', yaw: 180, pitch: 2, gun: 'rpg7', hud: false, cmds: [...clean, ...shed], waitMs: 2000 });
  s.push({ name: 'rq_fp', time: '17:45', yaw: 180, gun: 'rpg7', hud: false, aim: [11, 1.7], fire: 1, afterMs: after });
  s.push({ name: 'rq_rebuild', time: '17:45', yaw: 180, gun: 'rpg7', ammo: 1, hud: false, cmds: shed, waitMs: 2000 });
  s.push({ name: 'rq_tpside', cam: 'tpside', tpDist: 3.2, fov: 55, tpPose: 'aim', time: '17:45', yaw: 180, gun: 'rpg7', ammo: 1, hud: false, aim: [11, 1.7], fire: 1, afterMs: after });
  s.push({ name: 'rq_rebuild2', time: '17:45', yaw: 180, gun: 'rpg7', hud: false, cmds: shed, waitMs: 2000 });
  s.push({ name: 'rq_fp_low', time: '17:45', yaw: 182, gun: 'rpg7', hud: false, aim: [11, 0.9], fire: 1, afterMs: after });
  s.push({ name: 'rq_rebuild3', time: '18:40', yaw: 180, gun: 'rpg7', ammo: 1, hud: false, cmds: shed, waitMs: 2000 });
  s.push({ name: 'rq_tpside_1840', cam: 'tpside', tpDist: 3.4, fov: 55, tpPose: 'aim', time: '18:40', yaw: 180, gun: 'rpg7', ammo: 1, hud: false, aim: [11, 1.7], fire: 1, afterMs: after });
  // ---- long range: re-grass the ground on patch E south, then a bear between two elk; scoped from the mesa top (~250 m)
  s.push({
    name: 'ls_place', time: '17:30', yaw: 0, gun: 'm40a3', hud: false,
    cmds: ['gore clear', 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -8 0 8 8 3 20', 'fill game:soil-medium-normal -8 -1 8 8 -1 20',
      'groundspawn game:deer-elk-adult-male -3 14 inert 60', 'groundspawn game:deer-elk-adult-female 4 15 inert 250', 'groundspawn game:bear-brown-adult-male 0 13 inert 300'],
    waitMs: 3000,
  });
  for (const [n, mx, mz, dy] of [['e', -150, -55, 12], ['f', -155, -50, 14], ['g', -146, -62, 12]]) {
    s.push({ name: `ls_${n}_m40`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: ['fly on', `goto ${mx} ${mz} ${dy}`, 'zero 200'], waitMs: 7000, aimMark: 0, settle: 2 });
    s.push({ name: `ls_${n}_barrett`, time: '17:30', gun: 'barrett', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimMark: 0, settle: 2 });
  }
  // ---- gun racks (built by reshoot1 8 west of patch E): no gun in hand, the lanterns removed, the low sun on the wall
  s.push({
    name: 'rr_go', time: '18:20', yaw: 90, pitch: 3, fov: 50, hud: false, hotbar: [],
    cmds: ['fly off', `goto ${E.x - 8} ${E.z} 0`, 'placeblock air 3 2 -1', 'placeblock air 3 2 1', 'placeblock air 3 0 -1', 'placeblock air 3 0 1', 'clear'],
    waitMs: 2500, settle: 1.5,
  });
  for (const t of ['18:20', '18:40'])
    for (const [n, fov, dx] of [['w', 50, 0], ['m', 38, 0], ['b', 45, -1]])
      s.push({ name: `rr_${t.replace(':', '')}_${n}`, time: t, yaw: 90, pitch: 3, fov, hud: false, hotbar: [], cmds: dx ? [`/tp ~${dx} ~0 ~0`] : [], waitMs: dx ? 700 : 0, settle: 1.2, post: dx ? [`/tp ~${-dx} ~0 ~0`] : [] });
  return s;
};

// ---------------------------------------------------------------- re-take 3 (the picks of the 0.500 re-take): the target dummy now
// faces the player it was spawned for (targetdummy.json rotateY 90), so over-penetration through planks / glass leaves its holes on
// the board; the RPG with the softer rocket trail and blast dust; the long-range bear and elk spread across the view; the gun racks
// rebuilt without a gun in hand.
SETS.reshoot3 = () => {
  const s = [{ name: 'z_setup', cmds: [...BASE, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 3 24'], waitMs: 9000, yaw: 0, time: '17:45', gun: 'barrett' }];
  const clean = ['gore clear', 'fill air -5 0 1 5 4 10'];
  // looking south (+Z) east (+X) is on the left of the frame; the views stand east of the wall, beyond its edge
  const views = (n) => [
    { name: `${n}_v1`, cmds: ['/tp ~4 ~0 ~1.5'], waitMs: 800, yaw: 313, pitch: 9, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-4 ~0 ~-1.5'] },
    { name: `${n}_v2`, cmds: ['/tp ~3.2 ~0 ~2.6'], waitMs: 800, yaw: 309, pitch: 11, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-3.2 ~0 ~-2.6'] },
    { name: `${n}_v3`, cmds: ['/tp ~2.2 ~0 ~4.6'], waitMs: 800, yaw: 300, pitch: 13, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-2.2 ~0 ~-4.6'] },
    { name: `${n}_v4`, cmds: ['/tp ~1.2 ~0 ~1.0'], waitMs: 800, yaw: 348, pitch: 9, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-1.2 ~0 ~-1.0'] },
    { name: `${n}_v5`, cmds: ['/tp ~4.8 ~0 ~0.5'], waitMs: 800, yaw: 318, pitch: 7, fov: 55, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-4.8 ~0 ~-0.5'] },
  ];
  const burst = (n, gun, aims) => aims.map(([yaw, h], i) => ({ name: `${n}_${i + 1}`, time: '17:45', yaw, gun, ads: true, hud: false, waitMs: i ? 500 : 0, aim: [6, h], fire: 1, afterMs: [i === aims.length - 1 ? 800 : 250] }));
  // ---- .50 BMG through an oak plank wall (3 wide, 2 high, 4 ahead) into the dummy 6 ahead
  s.push({ name: 'qb_set', time: '17:45', yaw: 0, gun: 'barrett', hud: false, cmds: [...clean, 'fill game:planks-oak-ud -1 0 4 1 1 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500 });
  s.push(...burst('qb', 'barrett', [[0, 1.12], [1.4, 1.25], [358.8, 0.98]]));
  s.push(...views('qb'));
  // ---- 5.56 through a leaded window (3 x 3 panes, 4 ahead) into the dummy 6 ahead
  s.push({ name: 'qg_set', time: '17:45', yaw: 0, gun: 'm4a1', hud: false, cmds: [...clean, 'fill game:glasspane-leaded-aged-ew -1 0 4 1 2 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500 });
  s.push(...burst('qg', 'm4a1', [[0, 1.1], [1.3, 1.22], [358.7, 1.0], [0.6, 0.92]]));
  s.push(...views('qg'));
  // ---- RPG on the wide plank shed 11..14 north (softer trail smoke and blast dust)
  const shed = ['fill air -7 0 -16 5 6 -2', 'fill game:planks-oak-ud -4 0 -14 2 3 -11', 'fill air -3 0 -13 1 2 -12', 'fill game:planks-oak-ud -4 4 -14 2 4 -11'];
  const after = [120, 200, 280, 360, 450, 560, 700, 900, 1200];
  s.push({ name: 'rz_before', time: '17:45', yaw: 180, pitch: 2, gun: 'rpg7', hud: false, cmds: [...clean, 'gore clear', ...shed], waitMs: 2000 });
  s.push({ name: 'rz_fp', time: '17:45', yaw: 180, gun: 'rpg7', hud: false, aim: [11, 1.7], fire: 1, afterMs: after });
  s.push({ name: 'rz_rebuild', time: '17:45', yaw: 180, gun: 'rpg7', ammo: 1, hud: false, cmds: shed, waitMs: 2000 });
  s.push({ name: 'rz_tpside', cam: 'tpside', tpDist: 3.2, fov: 55, tpPose: 'aim', time: '17:45', yaw: 180, gun: 'rpg7', ammo: 1, hud: false, aim: [11, 1.7], fire: 1, afterMs: after });
  s.push({ name: 'rz_rebuild2', time: '17:45', yaw: 180, gun: 'rpg7', hud: false, cmds: shed, waitMs: 2000 });
  s.push({ name: 'rz_fp2', time: '17:45', yaw: 183, gun: 'rpg7', hud: false, aim: [11, 1.2], fire: 1, afterMs: after });
  // the old 5 x 4 shed 13..16 south of the player, looking south towards the mesa (the first gallery's framing)
  const shedS = ['fill air -5 0 11 5 6 18', 'fill game:planks-oak-ud -2 0 13 2 3 16', 'fill air -1 0 14 1 2 15', 'fill game:planks-oak-ud -2 4 13 2 4 16'];
  s.push({ name: 'rz_s_before', time: '17:45', yaw: 0, pitch: 2, gun: 'rpg7', ammo: 1, hud: false, cmds: shedS, waitMs: 2000 });
  s.push({ name: 'rz_s', time: '17:45', yaw: 354, gun: 'rpg7', ammo: 1, hud: false, aim: [13, 1.5], fire: 1, afterMs: after });
  // ---- long range: a brown bear between two elk, spread across the line of sight from the mesa top, broadside
  s.push({
    name: 'lz_place', time: '17:30', yaw: 0, gun: 'm40a3', hud: false,
    cmds: ['gore clear', 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -8 0 6 8 3 22', 'fill game:soil-medium-normal -8 -1 6 8 -1 22',
      'groundspawn game:deer-elk-adult-male -3 9 inert 37', 'groundspawn game:deer-elk-adult-female 4 18 inert 217', 'groundspawn game:bear-brown-adult-male 0 13 inert 37'],
    waitMs: 3000,
  });
  for (const [n, mx, mz, dy] of [['e', -150, -55, 12], ['g', -146, -62, 12], ['h', -152, -64, 10]]) {
    s.push({ name: `lz_${n}_barrett`, time: '17:30', gun: 'barrett', ads: true, hud: true, cmds: ['fly on', `goto ${mx} ${mz} ${dy}`, 'zero 200'], waitMs: 7000, aimMark: 0, settle: 2 });
    s.push({ name: `lz_${n}_m40`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimMark: 0, settle: 2 });
  }
  // ---- gun racks on a birch wall 4 east of the player (faces west, into the low sun), no gun in hand
  const racks = [
    [3, 1, -2, ['m4a1@woodland', 'scarh@desert', 'm4a1@gilded']],
    [3, 1, 0, ['m40a3@arctic', 'm249@urban', 'r870@moss']],
    [3, 1, 2, ['ump45@cerakote', 'barrett@desert', 'ak47']],
    [3, 2, 0, ['deagle@gilded', 'm1911@rustred', 'm9@cerakote', 'm1911']],
  ];
  s.push({
    name: 'rs_build', time: '18:20', yaw: 90, pitch: 3, fov: 50, hud: false, hotbar: [],
    cmds: ['gore clear', 'fly off', `goto ${E.x - 8} ${E.z} 0`, 'clear', 'fill air -2 0 -7 5 5 7', 'fill game:planks-birch-ud 4 0 -5 4 3 5',
      ...racks.map(([dx, dy, dz, g]) => `rack ${dx} ${dy} ${dz} east ${g.join(' ')}`)],
    waitMs: 3000, settle: 1.5,
  });
  for (const t of ['18:10', '18:30', '18:45'])
    for (const [n, fov, dx, yaw] of [['w', 50, 0, 90], ['b', 48, -1, 90], ['a', 42, 0, 78]])
      s.push({ name: `rs_${t.replace(':', '')}_${n}`, time: t, yaw, pitch: 3, fov, hud: false, hotbar: [], cmds: dx ? [`/tp ~${dx} ~0 ~0`] : [], waitMs: dx ? 700 : 0, settle: 1.2, post: dx ? [`/tp ~${-dx} ~0 ~0`] : [] });
  return s;
};

// ---------------------------------------------------------------- re-take 4: the over-penetration shot with the re-authored dummy
// (board on the side that faces the player it is spawned for), and the long-range bear between two elk with the RPG shed cleared
SETS.reshoot4 = () => {
  const s = [{ name: 'w_setup', cmds: [...BASE, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 8 24'], waitMs: 9000, yaw: 0, time: '17:45', gun: 'barrett' }];
  const clean = ['gore clear', 'fill air -5 0 1 5 4 10'];
  // looking south (+Z); the wall is one block wide (x -0.5..0.5), so the views from the east see past its edge to the dummy
  const views = (n) => [
    { name: `${n}_v1`, cmds: ['/tp ~2.5 ~0 ~1.5'], waitMs: 800, yaw: 322, pitch: 10, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-2.5 ~0 ~-1.5'] },
    { name: `${n}_v2`, cmds: ['/tp ~3.2 ~0 ~1.0'], waitMs: 800, yaw: 318, pitch: 8, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-3.2 ~0 ~-1.0'] },
    { name: `${n}_v3`, cmds: ['/tp ~1.9 ~0 ~2.4'], waitMs: 800, yaw: 326, pitch: 12, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-1.9 ~0 ~-2.4'] },
    { name: `${n}_v4`, cmds: ['/tp ~1.6 ~0 ~4.9'], waitMs: 800, yaw: 304, pitch: 14, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-1.6 ~0 ~-4.9'] },
    { name: `${n}_v5`, cmds: ['/tp ~-2.5 ~0 ~1.5'], waitMs: 800, yaw: 38, pitch: 10, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~2.5 ~0 ~-1.5'] },
    { name: `${n}_tp`, cam: 'tp', tpDist: 2.2, fov: 55, tpPose: 'aim', time: '17:45', yaw: 0, pitch: 6, gun: n === 'xb' ? 'barrett' : 'm4a1', hud: false, settle: 1.0 },
  ];
  const burst = (n, gun, aims) => aims.map(([yaw, h], i) => ({ name: `${n}_${i + 1}`, time: '17:45', yaw, gun, ads: true, hud: false, waitMs: i ? 500 : 0, aim: [6, h], fire: 1, afterMs: [i === aims.length - 1 ? 800 : 250] }));
  // ---- .50 BMG through an oak plank column (1 wide, 2 high, 4 ahead) into the dummy 6 ahead
  s.push({ name: 'xb_set', time: '17:45', yaw: 0, gun: 'barrett', hud: false, cmds: [...clean, 'fill game:planks-oak-ud 0 0 4 0 1 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500 });
  s.push(...burst('xb', 'barrett', [[0, 1.12], [2.0, 1.26], [358.2, 1.0]]));
  s.push(...views('xb'));
  // ---- 5.56 through a leaded window (3 x 3 panes, 4 ahead) into the dummy 6 ahead
  s.push({ name: 'xg_set', time: '17:45', yaw: 0, gun: 'm4a1', hud: false, cmds: [...clean, 'fill game:glasspane-leaded-aged-ew -1 0 4 1 2 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500 });
  s.push(...burst('xg', 'm4a1', [[0, 1.1], [2.0, 1.24], [358.0, 1.0], [1.0, 0.94]]));
  s.push(...views('xg'));
  // ---- long range: a brown bear between two elk on patch E south, broadside to the mesa top
  s.push({
    name: 'lw_place', time: '17:30', yaw: 0, gun: 'm40a3', hud: false,
    cmds: ['gore clear', 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -8 0 6 8 3 22', 'fill game:soil-medium-normal -8 -1 6 8 -1 22',
      'groundspawn game:deer-elk-adult-male -3 9 inert 37', 'groundspawn game:deer-elk-adult-male 4 18 inert 217', 'groundspawn game:bear-brown-adult-male 0 13 inert 37'],
    waitMs: 3000,
  });
  for (const [n, mx, mz, dy] of [['e', -150, -55, 12], ['g', -146, -62, 12]]) {
    s.push({ name: `lw_${n}_barrett`, time: '17:30', gun: 'barrett', ads: true, hud: true, cmds: ['fly on', `goto ${mx} ${mz} ${dy}`, 'zero 200'], waitMs: 7000, aimMark: 0, settle: 2 });
    s.push({ name: `lw_${n}_m40`, time: '17:30', gun: 'm40a3', ads: true, hud: true, cmds: ['zero 200'], waitMs: 800, aimMark: 0, settle: 2 });
    s.push({ name: `lw_${n}_barrett_1715`, time: '17:15', gun: 'barrett', ads: true, hud: true, waitMs: 800, aimMark: 0, settle: 2 });
  }
  return s;
};

// ---------------------------------------------------------------- studio: tests and GUI shots near the spawn
SETS.studio = () => {
  const s = [];
  s.push({ name: 'setup', cmds: BASE, waitMs: 2000 });
  // outfit test (sleeve colour)
  const outfits = {
    nomad: 'game:clothes-upperbodyover-nomad-mantle',
    arctic: 'game:clothes-upperbodyover-arctichunter',
    fur: 'game:clothes-upperbodyover-fur-coat',
    forgotten: 'game:clothes-upperbodyover-forgotten',
  };
  for (const [k, code] of Object.entries(outfits))
    s.push({ name: `outfit_${k}`, gun: 'm4a1', att: ['acog'], cmds: [`wear UpperBodyOver ${code}`], waitMs: 2500, yaw: 0, pitch: -4 });
  s.push({ name: 'outfit_back', cmds: [OUTFIT[0]], waitMs: 1500, yaw: 0 });
  // time of day test, same view
  for (const t of ['16:00', '17:30', '18:15', '19:00', '20:00', '22:00'])
    s.push({ name: `time_${t.replace(':', '')}`, time: t, gun: 'm4a1', att: ['acog'], yaw: 0, pitch: -4, settle: 2.5 });
  // GUI shots
  s.push({ name: 'gui_handbook_ballistics', time: 'lunch', handbook: 'modernarsenal-handloading', hud: true, settle: 1.5 });
  s.push({
    name: 'gui_handloading', hud: true, yaw: 0, pitch: 10,
    cmds: ['/gamemode survival',
      'grid modernarsenal:casing-556*20 modernarsenal:primer-smallrifle*19 modernarsenal:reloadingpress game:blastingpowder*5 game:metalbit-lead*4 modernarsenal:bulletmould game:metalbit-copper*3 - -',
      'hotbar - modernarsenal:casing-556 modernarsenal:casing-556-worn modernarsenal:casing-762x51 modernarsenal:casing-9mm modernarsenal:hull-12ga modernarsenal:primer-smallrifle modernarsenal:ammo-556 modernarsenal:ammo-556-match game:blastingpowder',
      'stack modernarsenal:casing-556 48 1', 'stack modernarsenal:casing-556-worn 21 2', 'stack modernarsenal:casing-762x51 32 3', 'stack modernarsenal:casing-9mm 57 4',
      'stack modernarsenal:hull-12ga 14 5', 'stack modernarsenal:primer-smallrifle 64 6', 'stack modernarsenal:ammo-556 19 7 1', 'stack modernarsenal:ammo-556-match 30 8', 'stack game:blastingpowder 16 9'],
    waitMs: 1500, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', '/gamemode creative', 'hotbar'],
  });
  s.push({
    name: 'gui_bench', hud: true, yaw: 180, pitch: 30,
    cmds: ['bench 0 0 -2 north m4a1@woodland+acog,suppressor,foregrip,extmag gunkit'], waitMs: 1500, ui: 'bench', settle: 1.5,
  });
  s.push({
    name: 'gui_bench_restore', hud: true, yaw: 180, pitch: 30,
    cmds: ['bench 0 0 -2 north rusted:ak47 gunkit rustedpart-mechanism rustedpart-barrel game:fat*4'], waitMs: 1500, ui: 'bench', settle: 1.5,
    post: ['placeblock air 0 0 -2'],
  });
  // first-person clips
  s.push({ name: 'grenade_pin', item: 'modernarsenal:grenade-frag', yaw: 0, pitch: -2, clip: 'grenade-cook', clipSeconds: 0.8, clipT: [0.29, 0.32, 0.34, 0.4, 0.46] });
  s.push({ name: 'rpg_reload', gun: 'rpg7', ammo: 0, yaw: 0, pitch: -2, clip: 'reloadEmpty', clipSeconds: 3.2, clipT: [0.38, 0.42, 0.46, 0.5] });
  return s;
};

// ---------------------------------------------------------------- scout2: eye-level candidates at golden hour
SETS.scout2 = () => {
  const s = [];
  const spots = [[-60, 30], [-100, -20], [-141, -141], [-220, -220], [141, 141], [0, -200], [60, -60], [-40, 120]];
  for (const [x, z] of spots) {
    s.push({ name: `g_x${x}_z${z}_h0`, time: 'sunset', gun: 'm4a1', att: ['acog'], cmds: ['fly on', `goto ${x} ${z} 2`], waitMs: 9000, yaw: 0, pitch: -3 });
    for (const h of [90, 180, 270]) s.push({ name: `g_x${x}_z${z}_h${h}`, time: 'sunset', gun: 'm4a1', att: ['acog'], yaw: h, pitch: -3, settle: 1.2 });
  }
  return s;
};

// ---------------------------------------------------------------- 0.510.0-pre.1 re-take (sets v51A .. v51G, run folders v51a ..)
// v51A: site A hero candidates with the wooden guns; v51B: site B on the ground (first person, RPG reload, GUIs, the morning shots);
// v51E: patch E (mown): shotgun, blast, third person, gore, M79; v51F: racks, sling / holster; v51G: tripod, the hit box picture.
SETS.v51A = () => {
  const s = [{ name: 'a_setup', cmds: [...BASE, ...go(A.x, A.z, 6)], waitMs: 9000, yaw: 330, time: '18:35', gun: 'garand' }];
  s.push({ name: 'a_sky', cmds: SKY, waitMs: 2500, yaw: 330, time: '18:35', gun: 'garand' });
  for (const t of ['18:30', '18:42'])
    for (const gun of ['garand', 'marlin39a'])
      for (const [y, p] of [[322, -2], [336, -2], [348, -2], [330, -9]])
        s.push({ name: `hero_${gun}_${t.replace(':', '')}_h${y}_p${-p}`, time: t, yaw: y, pitch: p, gun, hud: false, settle: 1.2 });
  return s;
};

SETS.v51B = () => {
  const s = [{ name: 'c_setup', cmds: [...BASE, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '18:40' }];
  s.push({ name: 'c_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY], waitMs: 2500, yaw: 255, time: '18:40' });
  // 01 first person
  for (const [gun, att, camo] of [['m4a1', ['reddot'], '-'], ['scarh', ['acog'], 'desert'], ['m4a1', ['reddot'], 'woodland']])
    for (const [tm, y] of [['18:40', 255], ['18:55', 255], ['19:05', 245], ['19:05', 270]])
      s.push({ name: `fp_${gun}_${camo}_${tm.replace(':', '')}_h${y}`, time: tm, yaw: y, pitch: -3, gun, att, camo, hud: false, settle: 1.2 });
  // 11 RPG reload
  s.push({ name: 'rpg_rl', time: '18:40', yaw: 255, pitch: -4, gun: 'rpg7', ammo: 0, hud: false, clip: 'reloadEmpty', clipSeconds: 3.2, clipT: [0.36, 0.40, 0.44, 0.48, 0.52] });
  s.push({ name: 'rpg_rl_b', time: '18:40', yaw: 270, pitch: -4, gun: 'rpg7', ammo: 0, hud: false, clip: 'reloadEmpty', clipSeconds: 3.2, clipT: [0.38, 0.42, 0.46, 0.5] });
  // 10 grenade pin
  s.push({ name: 'gren_pin', time: '18:40', yaw: 255, pitch: -4, item: 'modernarsenal:grenade-frag', hud: false, clip: 'grenade-cook', clipSeconds: 0.8, clipT: [0.3, 0.32, 0.34, 0.38] });
  return s;
};

SETS.v51S = () => {
  const s = [{ name: 'c_setup', cmds: [...BASE, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '17:40' }];
  s.push({ name: 'c_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY, 'peace'], waitMs: 2500, yaw: 255, time: '17:40' });
  // 06 / 19 GUIs
  const bagItems = [
    'modernarsenal:casing-556*64', 'modernarsenal:casing-556*37', 'modernarsenal:casing-556-worn*22', 'modernarsenal:casing-556-tired*9',
    'modernarsenal:casing-762x51*40', 'modernarsenal:casing-762x51-worn*12', 'modernarsenal:casing-9mm*64', 'modernarsenal:casing-45acp*28',
    'modernarsenal:hull-12ga*18', 'modernarsenal:hull-12ga-worn*7', 'modernarsenal:casing-22lr*30', 'modernarsenal:casing-357*14',
    'modernarsenal:primer-smallrifle*64', 'modernarsenal:primer-largerifle*48', 'modernarsenal:primer*64', 'modernarsenal:primer-shotshell*30',
    'modernarsenal:blackpowder*32', 'game:blastingpowder*32', 'game:metalbit-lead*40', 'game:metalbit-copper*24',
    'modernarsenal:crudepress', 'modernarsenal:casedie-556', 'modernarsenal:casedie-9mm', 'modernarsenal:casedie-762x51',
    'modernarsenal:reloadingpress', 'modernarsenal:bulletmould', 'modernarsenal:primingcompound*16', 'modernarsenal:ammo-556-bp*20',
  ];
  s.push({
    name: 'gui_handloading3', time: '17:40', yaw: 255, pitch: 10, hud: true,
    cmds: ['peace', '/gamemode survival',
      'grid modernarsenal:casing-556*20 modernarsenal:primer-smallrifle*19 modernarsenal:reloadingpress game:blastingpowder*5 game:metalbit-lead*4 modernarsenal:bulletmould game:metalbit-copper*3 - -',
      'invset backpack 0 game:backpack-sturdy game:backpack-sturdy game:backpack-sturdy game:backpack-sturdy',
      `invset backpack 4 ${bagItems.join(' ')}`,
      'hotbar m4a1 modernarsenal:crudepress modernarsenal:casedie-556 modernarsenal:blackpowder modernarsenal:casing-556-worn modernarsenal:primer-smallrifle modernarsenal:bulletmould modernarsenal:reloadingpress modernarsenal:ammo-556-bp game:metalbit-lead',
      'stack modernarsenal:crudepress 1 1', 'stack modernarsenal:casedie-556 1 2', 'stack modernarsenal:blackpowder 24 3', 'stack modernarsenal:casing-556-worn 21 4', 'stack modernarsenal:primer-smallrifle 64 5',
      'stack modernarsenal:ammo-556-bp 15 8 1', 'stack game:metalbit-lead 30 9'],
    waitMs: 2500, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', 'invset backpack 0 - - - -', '/gamemode creative', 'hotbar'],
  });
  s.push({
    name: 'gui_crudepress', time: '17:40', yaw: 255, pitch: 10, hud: true,
    cmds: ['peace', '/gamemode survival',
      'grid modernarsenal:casing-556*6 modernarsenal:primer-smallrifle*5 modernarsenal:crudepress modernarsenal:blackpowder game:metalbit-lead modernarsenal:bulletmould game:metalbit-copper - -',
      'hotbar - modernarsenal:casing-556-worn modernarsenal:primer-smallrifle modernarsenal:blackpowder game:metalbit-lead game:metalbit-copper modernarsenal:casedie-556 modernarsenal:ammo-556-bp',
      'stack modernarsenal:casing-556-worn 30 1', 'stack modernarsenal:primer-smallrifle 40 2', 'stack modernarsenal:blackpowder 20 3', 'stack game:metalbit-lead 30 4', 'stack game:metalbit-copper 12 5', 'stack modernarsenal:casedie-556 1 6', 'stack modernarsenal:ammo-556-bp 10 7 1'],
    waitMs: 2000, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', '/gamemode creative', 'hotbar'],
  });
  s.push({ name: 'gui_bench', time: '17:40', yaw: 255, pitch: 25, hud: true, hotbar: ['m4a1', 'ak47', 'modernarsenal:attachment-acog', 'modernarsenal:attachment-suppressor', 'modernarsenal:gunkit'],
    cmds: ['bench 1 0 0 east scarh@desert+acog,suppressor,foregrip,extmag gunkit'], waitMs: 1500, ui: 'bench', settle: 1.5, post: ['placeblock air 1 0 0'] });
  // 18 starting kit: the Marlin 39A in the morning, survival HUD with the ammo counter
  s.push({ name: 'sk_set', cmds: ['peace', '/gamemode survival', 'hotbar', 'stack modernarsenal:ammo-22lr 100 1'], waitMs: 1000, yaw: 90, time: '07:10' });
  for (const t of ['07:10', '07:40'])
    for (const y of [70, 100, 120, 290])
      s.push({ name: `sk_${t.replace(':', '')}_h${y}`, time: t, yaw: y, pitch: -3, gun: 'marlin39a', ammo: 19, hud: true, settle: 1.2 });
  s.push({ name: 'sk_nohud', time: '07:40', yaw: 100, pitch: -3, gun: 'marlin39a', ammo: 7, hud: false, settle: 1.2, post: ['/gamemode creative'] });
  return s;
};

const racks510 = (a, b, c, p, side = 'east') => [[3, 1, -2, a], [3, 1, 0, b], [3, 1, 2, c], [3, 2, 0, p]].map(([dx, dy, dz, g]) => `rack ${dx} ${dy} ${dz} ${side} ${g.join(' ')}`);
// 18 starting kit again: a full tube (19 rounds) on the ammo counter
SETS.v51K2 = () => {
  const all = SETS.v51S();
  return [...all.filter(x => /^c_/.test(x.name)), ...all.filter(x => /^sk_/.test(x.name)).map(x => (x.ammo ? { ...x, ammo: 19 } : x))];
};
SETS.v51E = () => {
  const s = [{ name: 'n_setup', cmds: [...BASE, ...TP_LOOK, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 3 24'], waitMs: 9000, yaw: 335, time: '18:40', gun: 'scarh', att: ['acog'], camo: 'desert' }];
  s.push({ name: 'n_sky', cmds: [...SKY, 'fill air -16 4 -16 16 9 24', 'peace'], waitMs: 2000, yaw: 335, time: '18:40' });
  const clean = ['gore clear', 'fill air -5 0 1 5 4 10'];
  // 05 shotgun at dusk
  for (const t of ['19:15', '19:40'])
    for (const [gun, y] of [['r870', 15], ['r870', 340], ['spas12', 15]])
      s.push({ name: `sg_${gun}_${t.replace(':', '')}_h${y}`, time: t, yaw: y, pitch: -2, gun, hud: false, cmds: [OUTFIT[0], ...clean], waitMs: 600, fire: 3, fireGap: 1 });
  // 12 RPG on the shed south
  const shedS = ['fill air -5 0 11 5 6 18', 'fill game:planks-oak-ud -2 0 13 2 3 16', 'fill air -1 0 14 1 2 15', 'fill game:planks-oak-ud -2 4 13 2 4 16'];
  const after = [200, 320, 450, 560, 700, 900];
  s.push({ name: 'rz_s_before', time: '17:45', yaw: 0, pitch: 2, gun: 'rpg7', ammo: 1, hud: false, cmds: shedS, waitMs: 2000 });
  s.push({ name: 'rz_s', time: '17:45', yaw: 354, gun: 'rpg7', ammo: 1, hud: false, aim: [13, 1.5], fire: 1, afterMs: after });
  s.push({ name: 'rz_s2_b', time: '17:45', yaw: 354, gun: 'rpg7', ammo: 1, hud: false, cmds: shedS, waitMs: 2000 });
  s.push({ name: 'rz_s2', time: '17:45', yaw: 6, gun: 'rpg7', ammo: 1, hud: false, aim: [13, 1.3], fire: 1, afterMs: after });
  // 14 third person (and 20: wooden guns in third person)
  s.push({ name: 'tp_set', cmds: ['gore clear', 'fill air -16 0 -16 16 3 24'], waitMs: 800, yaw: 335, time: '18:40' });
  for (const [cam, dist, fov, y] of [['tpside', 2.2, 45, 300], ['tpside', 2.6, 50, 335], ['tpside', 2.2, 45, 250], ['tp', 2.0, 50, 335]])
    s.push({ name: `tp4_${cam}_${y}_${dist}`, cam, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: y, pitch: -2, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, settle: 1.6 });
  s.push({ name: 'tp4_m4_side', cam: 'tpside', tpDist: 2.2, fov: 45, tpPose: 'aim', time: '18:40', yaw: 300, pitch: -2, gun: 'm4a1', att: ['reddot', 'foregrip'], camo: 'woodland', hud: false, settle: 1.6 });
  for (const gun of ['garand', 'thompson', 'model70', 'bar'])
    for (const [cam, dist, fov, y] of [['tpside', 2.2, 45, 300], ['tpside', 2.4, 48, 250]])
      s.push({ name: `tpw_${gun}_${cam}_${y}`, cam, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: y, pitch: -2, gun, hud: false, settle: 1.6 });
  // 16 gore (the wolf, as before)
  s.push({ name: 'n_fp', cmds: [OUTFIT[0]], waitMs: 1000, yaw: 300, time: '17:45' });
  s.push({
    name: 'gore5', time: '17:45', yaw: 300, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false,
    cmds: ['gore clear', 'peace', 'spawn game:wolf-eurasian-adult-male 5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 5, fireGap: 10, afterMs: [500, 2500, 5000],
  });
  s.push({ name: 'gore5_near', time: '17:45', yaw: 300, pitch: 32, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, cmds: ['/tp ~-1.7 ~0 ~1'], waitMs: 1500, aimAt: '0.2', aimEntity: 'game:wolf-*', settle: 0.8 });
  s.push({ name: 'gore5_near2', time: '17:45', yaw: 300, pitch: 28, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, settle: 0.8, post: ['gore clear', '/tp ~1.7 ~0 ~-1'] });
  // 23 M79 / M203 (first person)
  s.push({ name: 'm79_set', cmds: [...clean], waitMs: 600, yaw: 0, time: '18:30' });
  for (const [y, ads] of [[0, false], [20, false], [340, false], [0, true], [20, true]])
    s.push({ name: `m79_h${y}${ads ? '_ads' : ''}`, time: '18:30', yaw: y, pitch: -3, gun: 'm79', ammo: 1, ads, hud: false, settle: 1.4 });
  s.push({ name: 'm203_set', cmds: ['gl on load'], waitMs: 600, yaw: 20, time: '18:30', gun: 'm4a1', att: ['m203', 'reddot'], ammo: 30 });
  for (const [y, ads] of [[0, false], [20, false], [0, true]])
    s.push({ name: `m203_h${y}${ads ? '_ads' : ''}`, time: '18:30', yaw: y, pitch: -3, gun: 'm4a1', att: ['m203', 'reddot'], ammo: 30, ads, hud: false, settle: 1.4, cmds: ['gl on load'], waitMs: 500 });
  return s;
};

SETS.v51E2 = () => SETS.v51E().filter(x => /^(n_|tp|gore|m79|m203)/.test(x.name));

SETS.v51R = () => {
  const s = SETS.v51F().filter(x => /^(f_|rk_build|wk_build)/.test(x.name));
  const views = [[1, 70, 90], [1, 62, 90], [0.5, 75, 90], [2, 85, 90], [1.5, 70, 76], [1.2, 66, 104]];
  const out = [];
  for (const x of s) {
    out.push(x);
    if (x.name === 'rk_build' || x.name === 'wk_build') {
      const pre = x.name.slice(0, 2);
      for (const t of ['18:15', '18:35'])
        for (const [dx, fov, yaw] of views)
          out.push({ name: `${pre}2_${t.replace(':', '')}_d${dx}_f${fov}_y${yaw}`, time: t, yaw, pitch: 2, fov, hud: false, hotbar: [], cmds: [`/tp ~${dx} ~0 ~0`], waitMs: 700, settle: 1.2, post: [`/tp ~${-dx} ~0 ~0`] });
    }
  }
  return out;
};

SETS.v51W = () => {
  const s = [{ name: 'w_setup', cmds: [...BASE, ...TP_LOOK, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 9 24'], waitMs: 9000, yaw: 0, time: '17:50', gun: 'm4a1', hotbar: [] }];
  s.push({ name: 'w_sky', cmds: [...SKY, 'peace'], waitMs: 2000, yaw: 0, time: '17:50' });
  // the bear stands 8 ahead facing the spawn point; the shots are taken from 8 east of it (broadside) and from in front
  s.push({ name: 'w_bear', cmds: ['gore clear', 'spawn game:bear-brown-adult-male 8 inert'], waitMs: 3000, yaw: 0, time: '17:50', gun: 'm4a1', hud: false });
  s.push({ name: 'w_front_plain', time: '17:50', yaw: 0, pitch: 3, fov: 60, gun: 'm4a1', hud: false, settle: 1.2 });
  s.push({ name: 'w_move', cmds: ['/tp ~9 ~0 ~8'], waitMs: 1500, time: '17:50', yaw: 270, pitch: 2, fov: 60, gun: 'm4a1', hud: false, settle: 1.2 });
  s.push({ name: 'w_side_plain', time: '17:50', yaw: 270, pitch: 2, fov: 60, gun: 'm4a1', hud: false, settle: 1.2 });
  s.push({ name: 'w_on', cmds: ['setting wireframethickness 4', 'client .debug wireframe entity'], waitMs: 1000, time: '17:50', yaw: 270, pitch: 2, fov: 60, gun: 'm4a1', hud: false, settle: 1.0 });
  for (const [n, d, fov, pitch, yaw] of [['a', 0, 60, 2, 270], ['b', 0, 50, 4, 262], ['c', 0, 70, 2, 278]])
    s.push({ name: `w_side_wire_${n}`, time: '17:50', yaw, pitch, fov, gun: 'm4a1', hud: false, settle: 1.2 });
  s.push({ name: 'w_tp', cam: 'tpside', tpDist: 2.8, fov: 55, tpPose: 'aim', time: '17:50', yaw: 270, pitch: 3, gun: 'm4a1', hud: false, settle: 1.4 });
  s.push({ name: 'w_front_move', cmds: ['/tp ~-9 ~0 ~-8'], waitMs: 1500, time: '17:50', yaw: 0, pitch: 3, fov: 60, gun: 'm4a1', hud: false, settle: 1.2 });
  s.push({ name: 'w_front_wire', time: '17:50', yaw: 0, pitch: 3, fov: 60, gun: 'm4a1', hud: false, settle: 1.2, cmds: [], post: ['client .debug wireframe entity', 'gore clear'] });
  return s;
};

SETS.v51D = () => {
  const s = [{ name: 'c_setup', cmds: [...BASE, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '17:00' }];
  s.push({ name: 'c_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY, 'peace'], waitMs: 2500, yaw: 255, time: '17:00' });
  for (const tm of ['16:30', '17:20'])
    for (const [gun, att, camo] of [['m4a1', ['reddot'], '-'], ['scarh', ['acog'], 'desert'], ['m4a1', ['reddot', 'foregrip'], 'woodland']])
      for (const y of [250, 265])
        s.push({ name: `fp3_${gun}_${camo}_${tm.replace(':', '')}_h${y}`, time: tm, yaw: y, pitch: -3, gun, att, camo, hud: false, settle: 1.2 });
  for (const tm of ['16:30', '17:20']) {
    s.push({ name: `gren3_${tm.replace(':', '')}`, time: tm, yaw: 255, pitch: -4, item: 'modernarsenal:grenade-frag', hud: false, clip: 'grenade-cook', clipSeconds: 0.8, clipT: [0.3, 0.32, 0.34, 0.36, 0.4] });
    s.push({ name: `rpg3_${tm.replace(':', '')}`, time: tm, yaw: 255, pitch: -4, gun: 'rpg7', ammo: 0, hud: false, clip: 'reloadEmpty', clipSeconds: 3.2, clipT: [0.38, 0.42, 0.46, 0.5] });
  }
  return s;
};

// v052-grenadearms: re-take of 10-grenade.jpg (the 0.510 capture showed the left forearm cut off: the grenade view model was
// shrunk to 0.32 and the arms could not reach the hands). Same place, times and pin-pull frames as the v51D grenade shots.
SETS.v52G = () => {
  const s = [{ name: 'g_setup', cmds: [...BASE, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '17:00' }];
  s.push({ name: 'g_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY, 'peace'], waitMs: 2500, yaw: 255, time: '17:00' });
  for (const tm of ['16:30', '17:20'])
    s.push({ name: `gren4_${tm.replace(':', '')}`, time: tm, yaw: 255, pitch: -4, item: 'modernarsenal:grenade-frag', hud: false, clip: 'grenade-cook', clipSeconds: 0.8, clipT: [0.3, 0.32, 0.34, 0.36, 0.4] });
  return s;
};

SETS.v51W2 = () => {
  const s = [{ name: 'w_setup', cmds: [...BASE, ...TP_LOOK, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 9 24'], waitMs: 9000, yaw: 0, time: '17:30', gun: 'm4a1', hotbar: [] }];
  s.push({ name: 'w_sky', cmds: [...SKY, 'peace'], waitMs: 2000, yaw: 0, time: '17:30' });
  s.push({ name: 'w_bear', cmds: ['gore clear', 'spawn game:bear-brown-adult-male 6 inert'], waitMs: 3000, yaw: 0, time: '17:30', gun: 'm4a1', hud: false });
  s.push({ name: 'w_move', cmds: ['/tp ~-6 ~0 ~6', 'setting wireframethickness 6', 'client .debug wireframe entity'], waitMs: 1500, time: '17:30', yaw: 90, pitch: 2, fov: 55, gun: 'm4a1', hud: false, settle: 1.2 });
  for (const [n, yaw, pitch, fov] of [['a', 90, 2, 55], ['b', 94, 3, 48], ['c', 86, 4, 62], ['d', 90, 6, 40]])
    s.push({ name: `w2_${n}`, time: '17:30', yaw, pitch, fov, gun: 'm4a1', hud: false, settle: 1.2 });
  s.push({ name: 'w_close', cmds: ['/tp ~3 ~0 ~0'], waitMs: 1000, time: '17:30', yaw: 90, pitch: 4, fov: 55, gun: 'm4a1', hud: false, settle: 1.2 });
  for (const [n, yaw, pitch, fov] of [['a', 90, 3, 55], ['b', 96, 5, 60]])
    s.push({ name: `w3_${n}`, time: '17:30', yaw, pitch, fov, gun: 'm4a1', hud: false, settle: 1.2 });
  s.push({ name: 'w_tpside', cam: 'tpside', tpDist: 3.0, fov: 55, tpPose: 'aim', time: '17:30', yaw: 90, pitch: 3, gun: 'm4a1', hud: false, settle: 1.4 });
  s.push({ name: 'w_off', cmds: ['client .debug wireframe entity', 'gore clear'], waitMs: 500, time: '17:30', yaw: 0 });
  return s;
};

SETS.v51S2 = () => {
  const s = SETS.v51S().filter(x => x.name === 'c_setup' || x.name === 'c_mow');
  const bag = ['modernarsenal:casing-556-worn*30', 'modernarsenal:casing-556*18', 'modernarsenal:primer-smallrifle*40', 'modernarsenal:blackpowder*20', 'game:metalbit-lead*30', 'game:metalbit-copper*12', 'modernarsenal:casedie-556', 'modernarsenal:bulletmould', 'game:ingot-copper*6', 'game:stick*12', 'game:plank-oak*8', 'game:charcoal*10', 'game:saltpeter*6', 'game:powder-sulfur*6', 'modernarsenal:ammo-556-bp*10*1'];
  s.push({
    name: 'gui_crudepress2', time: '17:40', yaw: 255, pitch: 10, hud: true,
    cmds: ['peace', '/gamemode survival',
      'grid modernarsenal:casing-556*6 modernarsenal:primer-smallrifle*5 modernarsenal:crudepress modernarsenal:blackpowder game:metalbit-lead modernarsenal:bulletmould game:metalbit-copper - -',
      'invset backpack 0 game:backpack-sturdy game:backpack-sturdy game:backpack-sturdy game:backpack-sturdy', `invset backpack 4 ${bag.join(' ')}`,
      'hotbar'],
    waitMs: 2500, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', 'invset backpack 0 - - - -', '/gamemode creative', 'hotbar'],
  });
  return s;
};

SETS.v51F = () => {
  const s = [{ name: 'f_setup', cmds: [...BASE, ...TP_LOOK, 'fly off', `goto ${E.x - 8} ${E.z} 0`, 'fill air -16 0 -16 16 5 24'], waitMs: 9000, yaw: 90, time: '18:20' }];
  s.push({ name: 'f_sky', cmds: SKY, waitMs: 2000, yaw: 90, time: '18:20' });
  // 09 racks: camo finishes and walnut / blued steel
  s.push({
    name: 'rk_build', time: '18:20', yaw: 90, pitch: 3, fov: 50, hud: false, hotbar: [],
    cmds: ['gore clear', 'clear', 'fill air -2 0 -7 5 5 7', 'fill game:planks-birch-ud 4 0 -5 4 3 5',
      ...racks510(['m4a1@woodland', 'scarh@desert', 'garand'], ['m40a3@arctic', 'model70', 'm249@urban'], ['thompson', 'ak47@rustred', 'barrett@desert'], ['sw27', 'm1911@rustred', 'deagle@gilded', 'm9@cerakote'])],
    waitMs: 3000, settle: 1.5,
  });
  for (const t of ['18:10', '18:30', '18:45'])
    for (const [n, fov, dx, yaw] of [['w', 50, 0, 90], ['b', 48, -1, 90], ['a', 42, 0, 78]])
      s.push({ name: `rk_${t.replace(':', '')}_${n}`, time: t, yaw, pitch: 3, fov, hud: false, hotbar: [], cmds: dx ? [`/tp ~${dx} ~0 ~0`] : [], waitMs: dx ? 700 : 0, settle: 1.2, post: dx ? [`/tp ~${-dx} ~0 ~0`] : [] });
  // 20 wooden guns rack wall
  s.push({
    name: 'wk_build', time: '18:20', yaw: 90, pitch: 3, fov: 50, hud: false, hotbar: [],
    cmds: ['fill game:planks-birch-ud 4 0 -5 4 3 5', ...racks510(['garand', 'thompson', 'bar'], ['model70', 'marlin336', 'win21'], ['marlin39a', '-', '-'], ['sw27', '-', '-', '-'])],
    waitMs: 3000, settle: 1.5,
  });
  for (const t of ['18:10', '18:30', '18:45'])
    for (const [n, fov, dx, yaw] of [['w', 50, 0, 90], ['b', 48, -1, 90], ['a', 42, 0, 78]])
      s.push({ name: `wk_${t.replace(':', '')}_${n}`, time: t, yaw, pitch: 3, fov, hud: false, hotbar: [], cmds: dx ? [`/tp ~${dx} ~0 ~0`] : [], waitMs: dx ? 700 : 0, settle: 1.2, post: dx ? [`/tp ~${-dx} ~0 ~0`] : [] });
  // 21 sling and holster (third person, herder coat)
  s.push({ name: 'sh_set', cmds: ['clear', 'fill air -2 0 -7 5 5 7', 'fill air 4 0 -5 4 3 5', 'fill air 3 0 -5 3 3 5', '/maholster equip', '/maholster sling garand', '/maholster holster sw27'], waitMs: 1500, yaw: 20, time: '18:30', hotbar: [] });
  for (const [cam, dist, fov, y] of [['tp', 2.4, 50, 20], ['tpside', 2.6, 50, 20], ['tpside', 2.4, 48, 200], ['tpfront', 2.6, 50, 200], ['tp', 2.0, 45, 300], ['tpside', 2.2, 45, 290]])
    s.push({ name: `sh_${cam}_${y}_${dist}`, cam, tpDist: dist, fov, time: '18:30', yaw: y, pitch: 2, hud: false, settle: 1.8, hotbar: [] });
  s.push({ name: 'sh2_set', cmds: ['/maholster sling model70', '/maholster holster m1911'], waitMs: 1500, yaw: 20, time: '18:30', hotbar: [] });
  for (const [cam, dist, fov, y] of [['tp', 2.4, 50, 20], ['tpside', 2.6, 50, 20], ['tpside', 2.4, 48, 200]])
    s.push({ name: `sh2_${cam}_${y}_${dist}`, cam, tpDist: dist, fov, time: '18:30', yaw: y, pitch: 2, hud: false, settle: 1.8, hotbar: [] });
  s.push({ name: 'sh_clear', cmds: ['/maholster clear'], waitMs: 500, yaw: 20, time: '18:30' });
  return s;
};

SETS.v51G = () => {
  const s = [{ name: 'g_setup', cmds: [...BASE, ...TP_LOOK, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 5 24'], waitMs: 9000, yaw: 0, time: '18:00', hotbar: [] }];
  s.push({ name: 'g_sky', cmds: SKY, waitMs: 2000, yaw: 0, time: '18:00' });
  // 24 tripod: M249 on the M192, manned (the command builds it 2 blocks ahead)
  s.push({ name: 'tp_emp_set', hotbar: [], cmds: ['/matripod emplaced man'], waitMs: 3500, cam: 'tpside', tpDist: 3.2, pitch: 5, yaw: 0, time: '18:00', hud: false });
  for (const [n, cam, dist, fov, pitch] of [['side', 'tpside', 3.2, 55, 5], ['side2', 'tpside', 2.6, 45, 4], ['front', 'tpfront', 3.4, 55, 8], ['back', 'tp', 2.8, 55, 10], ['side3', 'tpside', 3.6, 60, 2]])
    s.push({ name: `tp_emp_${n}`, hotbar: [], cam, tpDist: dist, fov, pitch, yaw: 0, time: '18:00', hud: false, settle: 1.6 });
  s.push({ name: 'tp_emp_fp', cam: 'fp', hud: true, yaw: 0, pitch: 0, time: '18:00', settle: 1.2 });
  s.push({ name: 'tp_emp_fire', hotbar: [], cam: 'tpside', tpDist: 3.0, fov: 55, pitch: 3, yaw: 0, time: '18:00', hud: false, autoMs: 700, autoEveryMs: 120 });
  s.push({ name: 'tp_emp_left', cmds: ['/matripod leave'], waitMs: 1500, cam: 'tpside', tpDist: 3.2, pitch: 5, yaw: 0, time: '18:00', hud: false });
  s.push({ name: 'tp_gnd_set', hotbar: [], cmds: ['fill air -3 0 -3 3 5 6', '/matripod ground man'], waitMs: 3500, cam: 'tpside', tpDist: 2.8, pitch: 5, yaw: 0, time: '18:00', hud: false });
  for (const [n, cam, dist, fov, pitch] of [['side', 'tpside', 2.8, 50, 5], ['front', 'tpfront', 3.0, 55, 10], ['back', 'tp', 2.6, 55, 12]])
    s.push({ name: `tp_gnd_${n}`, hotbar: [], cam, tpDist: dist, fov, pitch, yaw: 0, time: '18:00', hud: false, settle: 1.6 });
  s.push({ name: 'tp_gnd_left', cmds: ['/matripod leave'], waitMs: 1500, yaw: 0, time: '18:00', hud: false });
  // 22 hit box: a brown bear broadside, then with the entity wireframes on (client command, needs the "client " line in AutoShotRunner.Cmd)
  s.push({ name: 'hb_set', cmds: ['fill air -16 0 -16 16 5 24', 'gore clear', 'groundspawn game:bear-brown-adult-male 4 8 inert 90'], waitMs: 2500, yaw: 0, time: '17:45', gun: 'm4a1', hud: false });
  s.push({ name: 'hb_plain', cam: 'tpside', tpDist: 3.2, fov: 50, tpPose: 'aim', time: '17:45', yaw: 0, pitch: 4, gun: 'm4a1', hud: false, settle: 1.2 });
  s.push({ name: 'hb_wire_on', cmds: ['client .debug wireframe entity'], waitMs: 800, cam: 'tpside', tpDist: 3.2, fov: 50, tpPose: 'aim', time: '17:45', yaw: 0, pitch: 4, gun: 'm4a1', hud: false, settle: 1.2 });
  return s;
};

SETS.v51H = () => {
  const s = [{ name: 'a_setup', cmds: [...BASE, ...go(A.x, A.z, 6)], waitMs: 9000, yaw: 330, time: '18:50', gun: 'garand' }];
  s.push({ name: 'a_sky', cmds: SKY, waitMs: 2500, yaw: 330, time: '18:50', gun: 'garand' });
  for (const t of ['18:48', '18:56', '19:04', '19:12'])
    for (const gun of ['garand', 'marlin39a'])
      for (const [y, p] of [[336, -4], [345, -7], [352, -10]])
        s.push({ name: `hero2_${gun}_${t.replace(':', '')}_h${y}_p${-p}`, time: t, yaw: y, pitch: p, gun, hud: false, settle: 1.2 });
  return s;
};

// ---------------------------------------------------------------- 0.600.0-pre.1 re-take (sets v60B, v60E, v60R, v60A; run folder v60a,
// one launch: node tools/moddb/shots.js <list> <dir> v60B,v60E,v60R,v60A). Everything is built on a fresh world in each set (mown
// patches, walls, sheds, racks), so the sets run on their own. Native first-person arms (the world default), the OUTFIT in first
// person and the herder coat (TP_LOOK) in third person. v60B: site B first person (the new guns at the golden cliffs, reload clips,
// GUIs); v60E: patch E third person, bipod, tracers, shotgun, penetration, RPG, M79, gore, tripod, sling / holster; v60R: the gun
// rack wall and leaned guns 8 west of patch E; v60A: site A hero candidates and the SVD's PSO-1 on deer.
SETS.v60B = () => {
  const s = [{ name: 'b_setup', cmds: [...BASE, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '17:00' }];
  s.push({ name: 'b_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY, 'peace'], waitMs: 2500, yaw: 255, time: '17:00' });
  const guns = [
    ['ppsh', [], '-'], ['mp40', [], '-'], ['kar98k', [], '-'], ['smle', [], '-'], ['thompson', ['drum50'], '-'], ['svd', [], '-'],
    ['mosin', ['bayonet-mosin'], '-'], ['lewis', [], '-'], ['m4a1', ['reddot', 'foregrip', 'suppressor'], 'woodland'], ['scarh', ['acog'], 'desert'],
    ['barrett', [], 'desert'], ['m79', [], '-'],
  ];
  for (const tm of ['16:30', '17:20'])
    for (const [gun, att, camo] of guns)
      for (const y of [250, 265])
        s.push({ name: `fp_${gun}_${tm.replace(':', '')}_h${y}`, time: tm, yaw: y, pitch: -3, gun, att, camo, hud: false, settle: 1.2 });
  // the M203 under the M4A1 (GL mode, a round loaded) and aiming the M79's leaf sight
  s.push({ name: 'fp_m203_1720', time: '17:20', yaw: 255, pitch: -3, gun: 'm4a1', att: ['m203', 'reddot'], ammo: 30, hud: false, cmds: ['gl on load'], waitMs: 600, settle: 1.4 });
  s.push({ name: 'fp_m79_ads_1720', time: '17:20', yaw: 255, pitch: -3, gun: 'm79', ammo: 1, ads: true, hud: false, settle: 1.4 });
  s.push({ name: 'fp_svd_ads_1720', time: '17:20', yaw: 255, pitch: -3, gun: 'svd', ads: true, hud: true, settle: 1.4 });
  // reload clips, frozen frames
  for (const tm of ['16:30', '17:20']) {
    const t = tm.replace(':', '');
    s.push({ name: `rpg_${t}`, time: tm, yaw: 255, pitch: -4, gun: 'rpg7', ammo: 0, hud: false, clip: 'reloadEmpty', clipSeconds: 3.2, clipT: [0.38, 0.42, 0.46, 0.5] });
    s.push({ name: `k98_${t}`, time: tm, yaw: 255, pitch: -4, gun: 'kar98k', ammo: 0, hud: false, clip: 'shellInsert', clipSeconds: 1.2, clipT: [0.25, 0.45, 0.65, 0.8] });
    s.push({ name: `smle_${t}`, time: tm, yaw: 255, pitch: -4, gun: 'smle', ammo: 0, hud: false, clip: 'shellInsert', clipSeconds: 1.2, clipT: [0.25, 0.45, 0.65, 0.8] });
    s.push({ name: `ppshrl_${t}`, time: tm, yaw: 255, pitch: -4, gun: 'ppsh', ammo: 0, hud: false, clip: 'reloadEmpty', clipSeconds: 3.6, clipT: [0.2, 0.35, 0.5, 0.65] });
    s.push({ name: `lewisrl_${t}`, time: tm, yaw: 255, pitch: -4, gun: 'lewis', ammo: 0, hud: false, clip: 'reloadEmpty', clipSeconds: 5.5, clipT: [0.2, 0.35, 0.5, 0.65] });
  }
  // GUIs over the meadow (HUD on): handloading at the press, the restoration of a rusted Kar98k, the bench with attachments and a finish
  const bagItems = [
    'modernarsenal:casing-556*64', 'modernarsenal:casing-556*37', 'modernarsenal:casing-556-worn*22', 'modernarsenal:casing-556-tired*9',
    'modernarsenal:casing-762x51*40', 'modernarsenal:casing-762x51-worn*12', 'modernarsenal:casing-9mm*64', 'modernarsenal:casing-45acp*28',
    'modernarsenal:hull-12ga*18', 'modernarsenal:hull-12ga-worn*7', 'modernarsenal:casing-303*30', 'modernarsenal:casing-792x57*14',
    'modernarsenal:primer-smallrifle*64', 'modernarsenal:primer-largerifle*48', 'modernarsenal:primer*64', 'modernarsenal:primer-shotshell*30',
    'modernarsenal:blackpowder*32', 'game:blastingpowder*32', 'game:metalbit-lead*40', 'game:metalbit-copper*24',
    'modernarsenal:crudepress', 'modernarsenal:casedie-556', 'modernarsenal:casedie-9mm', 'modernarsenal:casedie-762x51',
    'modernarsenal:reloadingpress', 'modernarsenal:bulletmould', 'modernarsenal:primingcompound*16', 'modernarsenal:ammo-556-bp*20',
  ];
  s.push({
    name: 'gui_handloading', time: '17:40', yaw: 255, pitch: 10, hud: true,
    cmds: ['peace', '/gamemode survival',
      'grid modernarsenal:casing-556*20 modernarsenal:primer-smallrifle*19 modernarsenal:reloadingpress game:blastingpowder*5 game:metalbit-lead*4 modernarsenal:bulletmould game:metalbit-copper*3 - -',
      'invset backpack 0 game:backpack-sturdy game:backpack-sturdy game:backpack-sturdy game:backpack-sturdy',
      `invset backpack 4 ${bagItems.join(' ')}`,
      'hotbar m4a1 modernarsenal:crudepress modernarsenal:casedie-556 modernarsenal:blackpowder modernarsenal:casing-556-worn modernarsenal:primer-smallrifle modernarsenal:bulletmould modernarsenal:reloadingpress modernarsenal:ammo-556-bp game:metalbit-lead',
      'stack modernarsenal:crudepress 1 1', 'stack modernarsenal:casedie-556 1 2', 'stack modernarsenal:blackpowder 24 3', 'stack modernarsenal:casing-556-worn 21 4', 'stack modernarsenal:primer-smallrifle 64 5',
      'stack modernarsenal:ammo-556-bp 15 8 1', 'stack game:metalbit-lead 30 9'],
    waitMs: 2500, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', 'invset backpack 0 - - - -', '/gamemode creative', 'hotbar'],
  });
  s.push({ name: 'gui_restore', time: '17:40', yaw: 255, pitch: 25, hud: true, hotbar: [],
    cmds: ['bench 1 0 0 east rusted:kar98k gunkit gunpart-mechanism-steel gunpart-barrellong-steel game:fat*4'], waitMs: 1500, ui: 'bench', settle: 1.5, post: ['placeblock air 1 0 0'] });
  s.push({ name: 'gui_bench', time: '17:40', yaw: 255, pitch: 25, hud: true, hotbar: ['m4a1', 'ak47', 'modernarsenal:attachment-acog', 'modernarsenal:attachment-suppressor', 'modernarsenal:gunkit'],
    cmds: ['bench 1 0 0 east m4a1@woodland+reddot,suppressor,foregrip,extmag gunkit'], waitMs: 1500, ui: 'bench', settle: 1.5, post: ['placeblock air 1 0 0'] });
  s.push({ name: 'gui_handbook', time: '17:40', yaw: 255, pitch: 10, hud: true, hotbar: [], handbook: 'modernarsenal-handloading', hbScroll: 300, settle: 1.0 });
  return s;
};

SETS.v60E = () => {
  const s = [{ name: 'e_setup', cmds: [...BASE, ...TP_LOOK, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 8 24'], waitMs: 9000, yaw: 300, time: '18:40', gun: 'mosin', att: ['bayonet-mosin'] }];
  s.push({ name: 'e_sky', cmds: [...SKY, 'peace'], waitMs: 2000, yaw: 300, time: '18:40' });
  const tp = (name, gun, att, extra = {}) => [['tpside', 2.2, 45, 300], ['tpside', 2.6, 50, 335], ['tpside', 2.2, 45, 250], ['tp', 2.0, 50, 300]]
    .map(([cam, dist, fov, y]) => ({ name: `${name}_${cam}_${y}`, cam, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: y, pitch: -2, gun, att, hud: false, settle: 1.6, ...extra }));
  // ---- third person, aiming: the Mosin with its spike bayonet, the SVD, the PPSh, the Kar98k, the M4A1 in woodland
  s.push(...tp('tp_mosin', 'mosin', ['bayonet-mosin']));
  s.push(...tp('tp_svd', 'svd', []));
  s.push(...tp('tp_ppsh', 'ppsh', []));
  s.push(...tp('tp_k98', 'kar98k', ['bayonet-s8498']));
  s.push(...tp('tp_m4', 'm4a1', ['reddot', 'foregrip'], { camo: 'woodland' }));
  s.push(...tp('tp_barrett', 'barrett', [], { camo: 'desert' }));
  // the bayonet thrust seen from the side
  for (const [gun, att] of [['mosin', ['bayonet-mosin']], ['smle', ['bayonet-p1907']]])
    s.push({ name: `stab_${gun}`, cam: 'tpside', tpDist: 2.6, fov: 50, time: '18:40', yaw: 300, pitch: -2, gun, att, hud: false, settle: 1.2, bayonet: true, seq: { frames: 8, everyMs: 60 } });
  // ---- the Lewis gun on its bipod at a stone ledge (a block and a slab, west of the player), facing the sunset
  const LEDGE = ['fill game:cobblestone-granite -1 0 -1 -1 0 1', 'fill game:cobblestoneslab-granite-down-free -1 1 -1 -1 1 1'];
  s.push({ name: 'lw_set', cmds: LEDGE, waitMs: 800, yaw: 270, time: '18:40', gun: 'lewis', ammo: 42 });
  for (const [cam, dist, fov, y] of [['tpside', 2.4, 45, 270], ['tpside', 2.8, 50, 270], ['tp', 2.2, 50, 270], ['tpfront', 2.8, 50, 270]])
    s.push({ name: `lw_${cam}_${dist}`, cam, tpDist: dist, fov, gun: 'lewis', ammo: 42, ads: true, time: '18:40', yaw: y, pitch: 0, hud: false, settle: 1.6 });
  s.push({ name: 'lw_fp', gun: 'lewis', ammo: 42, ads: true, time: '18:40', yaw: 270, pitch: 0, hud: false, settle: 1.6 });
  s.push({ name: 'lw_fp_hip', gun: 'lewis', ammo: 42, time: '18:40', yaw: 290, pitch: -2, hud: false, settle: 1.6 });
  s.push({ name: 'lw_fire', cam: 'tpside', tpDist: 2.6, fov: 50, gun: 'lewis', ads: true, time: '19:10', yaw: 270, pitch: 0, hud: false, autoMs: 1200, autoEveryMs: 100, post: ['fill air -1 0 -1 -1 1 1'] });
  // ---- dusk: tracers (M249 red, AK-47 green), PPSh and shotgun muzzle flashes
  s.push({ name: 'e_fp', cmds: [OUTFIT[0]], waitMs: 1000, yaw: 300, time: '19:40' });
  for (const t of ['19:50', '20:15'])
    for (const gun of ['m249', 'ak47']) {
      s.push({ name: `tr_${gun}_${t.replace(':', '')}_side`, cam: 'tpside', tpDist: 3.0, fov: 60, tpPose: 'aim', time: t, yaw: 300, pitch: -6, gun, ammoType: 'inc', hud: false, autoMs: 1500, autoEveryMs: 50, settle: 1.2 });
      s.push({ name: `tr_${gun}_${t.replace(':', '')}_fp`, time: t, yaw: 300, pitch: -5, gun, ammoType: 'inc', hud: false, autoMs: 1400, autoEveryMs: 70, settle: 1.2 });
    }
  for (const t of ['19:15', '19:35']) {
    s.push({ name: `ppsh_fire_${t.replace(':', '')}`, time: t, yaw: 300, pitch: -3, gun: 'ppsh', hud: false, autoMs: 900, autoEveryMs: 45, settle: 1.2 });
    s.push({ name: `mp40_fire_${t.replace(':', '')}`, time: t, yaw: 300, pitch: -3, gun: 'mp40', hud: false, autoMs: 900, autoEveryMs: 60, settle: 1.2 });
    s.push({ name: `tommy_fire_${t.replace(':', '')}`, time: t, yaw: 300, pitch: -3, gun: 'thompson', att: ['drum50'], hud: false, autoMs: 900, autoEveryMs: 55, settle: 1.2 });
  }
  // ---- buckshot pattern: 00 buck from the Winchester 21 and the Remington 870 on a birch plank wall 6 ahead, then close
  const clean = ['gore clear', 'fill air -5 0 1 5 4 10'];
  s.push({ name: 'sg_w21', time: '17:45', yaw: 0, gun: 'win21', hud: false, cmds: [OUTFIT[0], ...clean, 'fill game:planks-birch-ud -2 0 6 2 3 6'], waitMs: 1200, aim: [6, 1.5], fire: 1, afterMs: [80, 900] });
  s.push({ name: 'sg_w21_close', cmds: ['/tp ~0 ~0 ~3.3'], waitMs: 600, yaw: 0, pitch: 5, gun: 'win21', settle: 0.5, hud: false, post: ['/tp ~0 ~0 ~-3.3'] });
  s.push({ name: 'sg_r870', time: '17:45', yaw: 0, gun: 'r870', hud: false, cmds: [...clean, 'fill game:planks-birch-ud -2 0 6 2 3 6'], waitMs: 1200, aim: [6, 1.5], fire: 1, afterMs: [80, 900] });
  s.push({ name: 'sg_r870_close', cmds: ['/tp ~0 ~0 ~3.3'], waitMs: 600, yaw: 0, pitch: 5, gun: 'r870', settle: 0.5, hud: false, post: ['/tp ~0 ~0 ~-3.3'] });
  for (const t of ['19:15', '19:40'])
    s.push({ name: `sg_fire_${t.replace(':', '')}`, time: t, yaw: 300, pitch: -2, gun: 'r870', hud: false, cmds: clean, waitMs: 600, fire: 3, fireGap: 1 });
  // ---- penetration: .50 BMG through an oak plank column 4 ahead into the dummy 6 ahead (reshoot4), 5.56 through a leaded window
  const views = (n, gun) => [
    { name: `${n}_v1`, cmds: ['/tp ~2.5 ~0 ~1.5'], waitMs: 800, yaw: 322, pitch: 10, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-2.5 ~0 ~-1.5'] },
    { name: `${n}_v2`, cmds: ['/tp ~3.2 ~0 ~1.0'], waitMs: 800, yaw: 318, pitch: 8, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-3.2 ~0 ~-1.0'] },
    { name: `${n}_v3`, cmds: ['/tp ~1.9 ~0 ~2.4'], waitMs: 800, yaw: 326, pitch: 12, settle: 0.5, hud: false, hotbar: [], post: ['/tp ~-1.9 ~0 ~-2.4'] },
    { name: `${n}_tp`, cam: 'tpside', tpDist: 3.0, fov: 55, tpPose: 'aim', time: '17:45', yaw: 0, pitch: 6, gun, hud: false, settle: 1.0 },
    { name: `${n}_tpb`, cam: 'tp', tpDist: 2.2, fov: 55, tpPose: 'aim', time: '17:45', yaw: 0, pitch: 6, gun, hud: false, settle: 1.0 },
  ];
  const burst = (n, gun, aims) => aims.map(([yaw, h], i) => ({ name: `${n}_${i + 1}`, time: '17:45', yaw, gun, ads: true, hud: false, waitMs: i ? 500 : 0, aim: [6, h], fire: 1, afterMs: [i === aims.length - 1 ? 800 : 250] }));
  s.push({ name: 'xb_set', time: '17:45', yaw: 0, gun: 'barrett', hud: false, cmds: [...clean, 'fill game:planks-oak-ud 0 0 4 0 1 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500 });
  s.push(...burst('xb', 'barrett', [[0, 1.12], [2.0, 1.26], [358.2, 1.0]]));
  s.push(...views('xb', 'barrett'));
  s.push({ name: 'xg_set', time: '17:45', yaw: 0, gun: 'm4a1', hud: false, cmds: [...clean, 'fill game:glasspane-leaded-aged-ew -1 0 4 1 2 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500 });
  s.push(...burst('xg', 'm4a1', [[0, 1.1], [2.0, 1.24], [358.0, 1.0], [1.0, 0.94]]));
  s.push(...views('xg', 'm4a1'));
  // ---- RPG on a plank shed 13..16 south, looking towards the mesa (rz_s of v51E), first person and from the side
  const shedS = ['fill air -5 0 1 5 6 18', 'gore clear', 'peace 40', 'fill game:planks-oak-ud -2 0 13 2 3 16', 'fill air -1 0 14 1 2 15', 'fill game:planks-oak-ud -2 4 13 2 4 16'];
  const after = [150, 250, 350, 450, 560, 700, 900, 1200];
  s.push({ name: 'rz_before', time: '17:45', yaw: 0, pitch: 2, gun: 'rpg7', ammo: 1, hud: false, cmds: shedS, waitMs: 2000 });
  s.push({ name: 'rz_fp', time: '17:45', yaw: 354, gun: 'rpg7', ammo: 1, hud: false, aim: [13, 1.5], fire: 1, afterMs: after });
  s.push({ name: 'rz_rebuild', time: '17:45', yaw: 354, gun: 'rpg7', ammo: 1, hud: false, cmds: shedS, waitMs: 2000 });
  s.push({ name: 'rz_tp', cam: 'tpside', tpDist: 3.2, fov: 55, tpPose: 'aim', time: '17:45', yaw: 354, gun: 'rpg7', ammo: 1, hud: false, aim: [13, 1.5], fire: 1, afterMs: after });
  s.push({ name: 'rz_rebuild2', time: '17:45', yaw: 6, gun: 'm79', ammo: 1, hud: false, cmds: shedS, waitMs: 2000 });
  s.push({ name: 'm79_fire', time: '17:45', yaw: 6, gun: 'm79', ammo: 1, hud: false, aim: [13, 1.0], fire: 1, afterMs: [300, 500, 700, 900, 1200] });
  s.push({ name: 'm79_tp', cam: 'tpside', tpDist: 2.4, fov: 50, tpPose: 'aim', time: '18:40', yaw: 300, pitch: -2, gun: 'm79', ammo: 1, hud: false, cmds: ['fill air -5 0 1 5 6 18', 'gore clear'], waitMs: 1000, settle: 1.4 });
  // ---- gore: the wolf brought down by a PPSh burst and by 7.62x51, then close looks
  s.push({ name: 'gore_ppsh', time: '17:45', yaw: 300, gun: 'ppsh', hud: false, cmds: ['gore clear', 'peace 40', 'spawn game:wolf-eurasian-adult-male 5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', autoMs: 450, autoEveryMs: 150 });
  s.push({ name: 'gore_ppsh_after', time: '17:45', yaw: 300, gun: 'ppsh', hud: false, waitMs: 2500, aimAt: 'chest', aimEntity: 'game:wolf-*', settle: 0.5 });
  s.push({ name: 'gore_ppsh_near', time: '17:45', yaw: 300, pitch: 30, gun: 'ppsh', hud: false, cmds: ['/tp ~-1.7 ~0 ~1'], waitMs: 1500, aimAt: '0.2', aimEntity: 'game:wolf-*', settle: 0.8, post: ['/tp ~1.7 ~0 ~-1'] });
  s.push({
    name: 'gore_scar', time: '17:45', yaw: 300, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false,
    cmds: ['gore clear', 'peace 40', 'spawn game:wolf-eurasian-adult-male 5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 5, fireGap: 10, afterMs: [500, 2500, 5000],
  });
  s.push({ name: 'gore_scar_near', time: '17:45', yaw: 300, pitch: 32, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, cmds: ['/tp ~-1.7 ~0 ~1'], waitMs: 1500, aimAt: '0.2', aimEntity: 'game:wolf-*', settle: 0.8, post: ['gore clear', 'peace 40', '/tp ~1.7 ~0 ~-1'] });
  // ---- the M249 on the M192 tripod, manned (built 2 blocks ahead)
  s.push({ name: 'tri_set', hotbar: [], cmds: [...TP_LOOK, 'fill air -5 0 -5 5 6 18', '/matripod emplaced man'], waitMs: 3500, cam: 'tpside', tpDist: 3.2, pitch: 5, yaw: 300, time: '18:20', hud: false });
  for (const [n, cam, dist, fov, pitch] of [['side', 'tpside', 3.2, 55, 5], ['side2', 'tpside', 2.6, 45, 4], ['front', 'tpfront', 3.4, 55, 8], ['back', 'tp', 2.8, 55, 10]])
    s.push({ name: `tri_${n}`, hotbar: [], cam, tpDist: dist, fov, pitch, yaw: 300, time: '18:20', hud: false, settle: 1.6 });
  s.push({ name: 'tri_fire', hotbar: [], cam: 'tpside', tpDist: 3.0, fov: 55, pitch: 3, yaw: 300, time: '18:20', hud: false, autoMs: 700, autoEveryMs: 120 });
  s.push({ name: 'tri_leave', cmds: ['/matripod leave'], waitMs: 1500, yaw: 300, time: '18:20', hud: false });
  // ---- sling and holster (third person): a Kar98k slung and an M1911 holstered, then the Thompson with its drum and the Model 27
  s.push({ name: 'sh_set', cmds: ['fill air -5 0 -5 5 6 18', 'clear', '/maholster equip', '/maholster sling kar98k', '/maholster holster m1911'], waitMs: 1500, yaw: 20, time: '18:30', hotbar: [] });
  const slv = [['tp', 2.4, 50, 20], ['tpside', 2.6, 50, 20], ['tpside', 2.4, 48, 200], ['tp', 2.0, 45, 300], ['tpside', 2.2, 45, 290]];
  for (const [cam, dist, fov, y] of slv)
    s.push({ name: `sh_${cam}_${y}_${dist}`, cam, tpDist: dist, fov, time: '18:30', yaw: y, pitch: 2, hud: false, settle: 1.8, hotbar: [] });
  s.push({ name: 'sh2_set', cmds: ['/maholster sling thompson drum50', '/maholster holster sw27'], waitMs: 1500, yaw: 20, time: '18:30', hotbar: [] });
  for (const [cam, dist, fov, y] of slv)
    s.push({ name: `sh2_${cam}_${y}_${dist}`, cam, tpDist: dist, fov, time: '18:30', yaw: y, pitch: 2, hud: false, settle: 1.8, hotbar: [] });
  s.push({ name: 'sh3_set', cmds: ['/maholster sling mosin bayonet-mosin', '/maholster holster m1911'], waitMs: 1500, yaw: 20, time: '18:30', hotbar: [] });
  for (const [cam, dist, fov, y] of slv)
    s.push({ name: `sh3_${cam}_${y}_${dist}`, cam, tpDist: dist, fov, time: '18:30', yaw: y, pitch: 2, hud: false, settle: 1.8, hotbar: [] });
  s.push({ name: 'sh_clear', cmds: ['/maholster clear'], waitMs: 500, yaw: 20, time: '18:30' });
  return s;
};

// the rack wall (birch, 4 east of the player, faces west into the low sun) and a short oak wall 4 south with guns leaned on it
SETS.v60R = () => {
  const s = [{ name: 'r_setup', cmds: [...BASE, 'fly off', `goto ${E.x - 8} ${E.z} 0`, 'fill air -6 0 -9 6 5 9', 'peace'], waitMs: 9000, yaw: 90, time: '18:20' }];
  s.push({ name: 'r_sky', cmds: SKY, waitMs: 2000, yaw: 90, time: '18:20' });
  s.push({
    name: 'rk_build', time: '18:20', yaw: 90, pitch: 3, fov: 50, hud: false, hotbar: [],
    cmds: ['clear', 'fill game:planks-birch-ud 4 0 -5 4 3 5',
      ...racks510(['m4a1@woodland+reddot,foregrip', 'scarh@desert+acog', 'r870@meteoric'], ['lewis', 'smle', 'kar98k'], ['ppsh', 'mp40', 'thompson+drum50'],
        ['m1911@meteoric', 'deagle@gilded', 'sw27', 'm9@cerakote'])],
    waitMs: 3000, settle: 1.5,
  });
  const views = [[1, 70, 90], [1, 62, 90], [0.5, 75, 90], [2, 85, 90], [1.5, 70, 76], [1.2, 66, 104], [2.4, 50, 90]];
  for (const t of ['18:15', '18:35'])
    for (const [dx, fov, yaw] of views)
      s.push({ name: `rk_${t.replace(':', '')}_d${dx}_f${fov}_y${yaw}`, time: t, yaw, pitch: 2, fov, hud: false, hotbar: [], cmds: [`/tp ~${dx} ~0 ~0`], waitMs: 700, settle: 1.2, post: [`/tp ~${-dx} ~0 ~0`] });
  // ---- leaned guns: an oak plank wall 4 south (x -3..3, 3 high), two guns to a block, the camera looking south at it
  const lean = [[-2, 'smle+bayonet-p1907'], [-2, 'kar98k'], [-1, 'mosin+bayonet-mosin'], [-1, 'svd'], [0, 'lewis'], [0, 'ppsh'], [1, 'mp40'], [1, 'thompson+drum50'], [2, 'm4a1@woodland+reddot'], [2, 'rusted:ak47']];
  s.push({
    name: 'ln_build', time: '18:20', yaw: 0, pitch: 8, fov: 55, hud: false, hotbar: [],
    cmds: ['fill game:planks-oak-ud -3 0 5 3 2 5', 'fill game:planks-oak-ud -3 3 5 3 3 5', ...lean.map(([dx, g]) => `lean ${dx} 0 5 north ${g}`), 'clear'],
    waitMs: 2500, settle: 1.2,
  });
  for (const t of ['18:00', '18:30'])
    for (const [dx, dz, fov, yaw, pitch] of [[0, 0, 55, 0, 10], [0, 1, 60, 0, 14], [-1.5, 1.2, 50, 20, 12], [1.5, 1.2, 50, 340, 12], [0, 0.5, 45, 0, 12]])
      s.push({ name: `ln_${t.replace(':', '')}_${dx}_${dz}_f${fov}_y${yaw}`, time: t, yaw, pitch, fov, hud: false, hotbar: [], cmds: [`/tp ~${dx} ~0 ~${dz}`], waitMs: 700, settle: 1.2, post: [`/tp ~${-dx} ~0 ~${-dz}`] });
  return s;
};

SETS.v60A = () => {
  const s = [{ name: 'a_setup', cmds: [...BASE, ...go(A.x, A.z, 6)], waitMs: 9000, yaw: 330, time: '18:50', gun: 'lewis' }];
  s.push({ name: 'a_sky', cmds: SKY, waitMs: 2500, yaw: 330, time: '18:50', gun: 'lewis' });
  for (const t of ['18:48', '18:56', '19:04'])
    for (const [gun, att] of [['lewis', []], ['ppsh', []], ['mp40', []], ['mosin', ['bayonet-mosin']], ['smle', []], ['kar98k', []]])
      for (const [y, p] of [[336, -4], [345, -7]])
        s.push({ name: `hero_${gun}_${t.replace(':', '')}_h${y}_p${-p}`, time: t, yaw: y, pitch: p, gun, att, hud: false, settle: 1.2 });
  // ---- the SVD's PSO-1 on a deer 60 / 90 m out over the grass from 8 above site A (zero at 100)
  for (const [yaw, d] of [[335, 60], [345, 90]]) {
    const r = k => [Math.round(Math.sin(yaw * Math.PI / 180) * k), Math.round(Math.cos(yaw * Math.PI / 180) * k)];
    const [dx, dz] = r(d);
    s.push({ name: `svd_${d}_place`, time: '17:30', yaw, gun: 'svd', hud: false, cmds: ['gore clear', 'fly off', `goto ${A.x} ${A.z} 0`, `groundspawn game:deer-elk-adult-male ${dx} ${dz} inert ${(yaw + 100) % 360}`], waitMs: 2500 });
    s.push({ name: `svd_${d}`, time: '17:30', gun: 'svd', ads: true, hud: true, cmds: [...go(A.x, A.z, 8), 'zero 100'], waitMs: 3000, aimMark: 0, aimRange: 150, settle: 2 });
    s.push({ name: `svd_${d}_nohud`, time: '17:30', gun: 'svd', ads: true, hud: false, waitMs: 300, aimMark: 0, aimRange: 150, settle: 1 });
    s.push({ name: `svd_${d}_1800`, time: '18:00', gun: 'svd', ads: true, hud: true, waitMs: 300, aimMark: 0, aimRange: 150, settle: 1.5 });
  }
  return s;
};

// ---------------------------------------------------------------- 0.600.0-pre.1 re-take 2 (sets v60F, v60H; run folder v60b): the hunter
// coat (brown sleeves on the Native arms, which take the worn coat's sleeve texture), third-person views from in front ("tpYaw", the
// camera angle round the player: 0 behind, -90 the tpside view, 180 in front), first person against the crimson dusk sky over patch E
// (19:10 .. 19:30, yaw 300), and fixes of re-take 1: a shot's "post" does not run after "autoMs", so the Lewis gun's ledge stayed
// and blocked the dusk, gore and RPG shots; the handloading grid showed the tooltip of the bag slot under the centred mouse.
const HUNTER = ['wear UpperBodyOver game:clothes-upperbodyover-hunter-coat'];
SETS.v60F = () => {
  const s = [{ name: 'f_setup', cmds: [...BASE, ...HUNTER, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 8 24', 'gore clear', 'peace'], waitMs: 9000, yaw: 300, time: '18:40', gun: 'mosin', att: ['bayonet-mosin'] }];
  s.push({ name: 'f_sky', cmds: [...SKY, 'peace'], waitMs: 2000, yaw: 300, time: '18:40' });
  // ---- third person from in front and to the side, aiming into the low sun (the sun lights the face and the gun)
  const tpGuns = [['mosin', ['bayonet-mosin'], '-'], ['svd', [], '-'], ['ppsh', [], '-'], ['kar98k', [], '-'], ['lewis', [], '-'], ['barrett', [], 'desert'],
    ['m4a1', ['reddot', 'foregrip', 'suppressor'], 'woodland'], ['thompson', ['drum50'], '-'], ['mp40', [], '-'], ['smle', ['bayonet-p1907'], '-'], ['m79', [], '-']];
  for (const [gun, att, camo] of tpGuns)
    for (const [ty, dist, fov] of [[-140, 2.4, 45], [-160, 2.6, 45], [-115, 2.4, 45]])
      s.push({ name: `t3_${gun}_y${-ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: 300, pitch: -2, gun, att, camo, hud: false, settle: 1.5 });
  s.push({ name: 'stab3_mosin', cam: 'tp', tpYaw: -110, tpDist: 2.8, fov: 50, time: '18:40', yaw: 300, pitch: -2, gun: 'mosin', att: ['bayonet-mosin'], hud: false, settle: 1.2, bayonet: true, seq: { frames: 8, everyMs: 60 } });
  // ---- the Lewis gun on its bipod at a stone ledge west of the player, then the ledge is removed by the next shot's cmds
  s.push({ name: 'lw3_set', cmds: ['fill game:cobblestone-granite -1 0 -1 -1 0 1', 'fill game:cobblestoneslab-granite-down-free -1 1 -1 -1 1 1'], waitMs: 800, yaw: 270, time: '18:40', gun: 'lewis', ammo: 42 });
  for (const [ty, dist, fov] of [[-140, 2.6, 45], [-160, 2.8, 45], [-120, 2.6, 45], [150, 2.8, 50]])
    s.push({ name: `lw3_y${ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, gun: 'lewis', ammo: 42, ads: true, time: '18:40', yaw: 270, pitch: 0, hud: false, settle: 1.6 });
  s.push({ name: 'lw3_fire', cam: 'tp', tpYaw: -140, tpDist: 2.6, fov: 45, gun: 'lewis', ammo: 42, ads: true, time: '19:15', yaw: 270, pitch: 0, hud: false, autoMs: 1500, autoEveryMs: 125 });
  s.push({ name: 'lw3_smoke', cam: 'tp', tpYaw: -140, tpDist: 2.6, fov: 45, gun: 'lewis', ammo: 42, ads: true, time: '19:15', yaw: 270, pitch: 0, hud: false, settle: 0.8 });
  s.push({ name: 'lw3_fp', gun: 'lewis', ammo: 42, ads: true, time: '19:15', yaw: 270, pitch: 0, hud: false, settle: 1.2 });
  s.push({ name: 'lw3_clear', cmds: ['fill air -3 0 -3 3 3 3'], waitMs: 800, yaw: 300, time: '19:10' });
  // ---- first person against the crimson dusk (yaw 300)
  const fpGuns = [['ppsh', [], '-'], ['mp40', [], '-'], ['kar98k', [], '-'], ['smle', [], '-'], ['mosin', ['bayonet-mosin'], '-'], ['lewis', [], '-'], ['thompson', ['drum50'], '-'],
    ['svd', [], '-'], ['m4a1', ['reddot', 'foregrip', 'suppressor'], 'woodland'], ['scarh', ['acog'], 'desert'], ['barrett', [], 'desert'], ['m79', [], '-']];
  for (const tm of ['19:10', '19:20'])
    for (const [gun, att, camo] of fpGuns)
      s.push({ name: `d_${gun}_${tm.replace(':', '')}`, time: tm, yaw: 300, pitch: -3, gun, att, camo, hud: false, settle: 1.2 });
  s.push({ name: 'd_m203_1915', time: '19:15', yaw: 300, pitch: -3, gun: 'm4a1', att: ['m203', 'reddot'], ammo: 30, hud: false, cmds: ['gl on load'], waitMs: 600, settle: 1.4 });
  s.push({ name: 'd_m79_ads_1915', time: '19:15', yaw: 300, pitch: -3, gun: 'm79', ammo: 1, ads: true, hud: false, settle: 1.4 });
  s.push({ name: 'd_rpg_1915', time: '19:15', yaw: 300, pitch: -4, gun: 'rpg7', ammo: 0, hud: false, clip: 'reloadEmpty', clipSeconds: 3.2, clipT: [0.38, 0.42, 0.46, 0.5] });
  for (const [gun, att, every] of [['ppsh', [], 45], ['mp40', [], 60], ['thompson', ['drum50'], 55], ['lewis', [], 70]])
    for (const t of ['19:15', '19:25'])
      s.push({ name: `df_${gun}_${t.replace(':', '')}`, time: t, yaw: 300, pitch: -3, gun, att, hud: false, autoMs: 900, autoEveryMs: every, settle: 1.2 });
  for (const t of ['19:15', '19:25'])
    for (const gun of ['r870', 'win21'])
      s.push({ name: `dsg_${gun}_${t.replace(':', '')}`, time: t, yaw: 300, pitch: -2, gun, hud: false, fire: 3, fireGap: 1 });
  // ---- tracers at dusk, the field clear
  for (const t of ['19:50', '20:15'])
    for (const gun of ['m249', 'ak47']) {
      s.push({ name: `tr3_${gun}_${t.replace(':', '')}_side`, cam: 'tpside', tpDist: 3.0, fov: 60, tpPose: 'aim', time: t, yaw: 300, pitch: -6, gun, ammoType: 'inc', hud: false, autoMs: 1500, autoEveryMs: 50, settle: 1.2 });
      s.push({ name: `tr3_${gun}_${t.replace(':', '')}_fp`, time: t, yaw: 300, pitch: -5, gun, ammoType: 'inc', hud: false, autoMs: 1400, autoEveryMs: 70, settle: 1.2 });
      s.push({ name: `tr3_${gun}_${t.replace(':', '')}_front`, cam: 'tp', tpYaw: -150, tpDist: 3.0, fov: 55, tpPose: 'aim', time: t, yaw: 300, pitch: -6, gun, ammoType: 'inc', hud: false, autoMs: 1500, autoEveryMs: 60, settle: 1.2 });
    }
  // ---- penetration (as v60E) on the clear field, the third person view from in front
  const clean = ['gore clear', 'peace 40', 'fill air -5 0 1 5 4 14'];
  const burst = (n, gun, aims) => aims.map(([yaw, h], i) => ({ name: `${n}_${i + 1}`, time: '17:45', yaw, gun, ads: true, hud: false, waitMs: i ? 500 : 0, aim: [6, h], fire: 1, afterMs: [i === aims.length - 1 ? 800 : 250] }));
  s.push({ name: 'xb3_set', time: '17:45', yaw: 0, gun: 'barrett', hud: false, cmds: [...clean, 'fill game:planks-oak-ud 0 0 4 0 1 4', 'spawn modernarsenal:targetdummy 6 inert'], waitMs: 1500 });
  s.push(...burst('xb3', 'barrett', [[0, 1.12], [2.0, 1.26], [358.2, 1.0]]));
  for (const [n, dx, dz, yaw, pitch] of [['v1', 2.5, 1.5, 322, 10], ['v2', 3.2, 1.0, 318, 8], ['v3', 1.9, 2.4, 326, 12], ['v4', 3.6, 2.6, 310, 10]])
    s.push({ name: `xb3_${n}`, cmds: [`/tp ~${dx} ~0 ~${dz}`], waitMs: 800, yaw, pitch, settle: 0.5, hud: false, hotbar: [], post: [`/tp ~${-dx} ~0 ~${-dz}`] });
  s.push({ name: 'xb3_tp', cam: 'tp', tpYaw: -60, tpDist: 3.2, fov: 55, tpPose: 'aim', time: '17:45', yaw: 0, pitch: 6, gun: 'barrett', camo: 'desert', hud: false, settle: 1.0 });
  // ---- buckshot pattern (Winchester 21) on birch planks 6 ahead, then close
  s.push({ name: 'sg3_w21', time: '17:45', yaw: 0, gun: 'win21', hud: false, cmds: [...clean, 'fill game:planks-birch-ud -2 0 6 2 3 6'], waitMs: 1200, aim: [6, 1.5], fire: 1, afterMs: [80, 900] });
  s.push({ name: 'sg3_w21_close', cmds: ['/tp ~0 ~0 ~3.3'], waitMs: 600, yaw: 0, pitch: 5, gun: 'win21', settle: 0.5, hud: false, post: ['/tp ~0 ~0 ~-3.3'] });
  s.push({ name: 'sg3_w21_close2', cmds: ['/tp ~0 ~0 ~4.2'], waitMs: 600, yaw: 0, pitch: 8, hotbar: [], settle: 0.5, hud: false, post: ['/tp ~0 ~0 ~-4.2'] });
  // ---- RPG on a bigger plank hut 9..12 south, first person and from the side-front
  const hut = ['gore clear', 'peace 40', 'fill air -6 0 1 6 7 16', 'fill game:planks-oak-ud -3 0 9 3 3 12', 'fill air -2 0 10 2 2 11', 'fill game:planks-pine-ud -3 4 9 3 4 12'];
  const after = [150, 250, 350, 450, 560, 700, 900, 1200];
  s.push({ name: 'rh_before', time: '17:45', yaw: 0, pitch: 2, gun: 'rpg7', ammo: 1, hud: false, cmds: hut, waitMs: 2000 });
  s.push({ name: 'rh_fp', time: '17:45', yaw: 356, gun: 'rpg7', ammo: 1, hud: false, aim: [9, 1.5], fire: 1, afterMs: after });
  s.push({ name: 'rh_rebuild', time: '17:45', yaw: 356, gun: 'rpg7', ammo: 1, hud: false, cmds: hut, waitMs: 2000 });
  s.push({ name: 'rh_tp', cam: 'tp', tpYaw: -60, tpDist: 3.4, fov: 55, tpPose: 'aim', time: '17:45', yaw: 356, gun: 'rpg7', ammo: 1, hud: false, aim: [9, 1.5], fire: 1, afterMs: after });
  s.push({ name: 'rh_rebuild2', time: '17:45', yaw: 356, gun: 'm79', ammo: 1, hud: false, cmds: hut, waitMs: 2000 });
  s.push({ name: 'rh_m79', time: '17:45', yaw: 356, gun: 'm79', ammo: 1, hud: false, aim: [9, 0.6], fire: 1, afterMs: [250, 400, 550, 700, 900] });
  // ---- gore on the clear field: the wolf, a PPSh burst, then 7.62x51
  s.push({ name: 'g3_clean', cmds: ['gore clear', 'peace 40', 'fill air -8 0 -8 8 7 16'], waitMs: 800, yaw: 300, time: '17:45' });
  s.push({ name: 'g3_ppsh', time: '17:45', yaw: 300, gun: 'ppsh', hud: false, cmds: ['spawn game:wolf-eurasian-adult-male 5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', autoMs: 450, autoEveryMs: 150 });
  s.push({ name: 'g3_ppsh_after', time: '17:45', yaw: 300, gun: 'ppsh', hud: false, waitMs: 2500, aimAt: 'chest', aimEntity: 'game:wolf-*', settle: 0.5 });
  s.push({ name: 'g3_ppsh_near', time: '17:45', yaw: 300, pitch: 30, gun: 'ppsh', hud: false, cmds: ['/tp ~-1.7 ~0 ~1'], waitMs: 1500, aimAt: '0.2', aimEntity: 'game:wolf-*', settle: 0.8, post: ['/tp ~1.7 ~0 ~-1', 'gore clear', 'peace 40'] });
  s.push({
    name: 'g3_scar', time: '17:45', yaw: 300, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false,
    cmds: ['spawn game:wolf-eurasian-adult-male 5 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 5, fireGap: 10, afterMs: [500, 2500, 5000],
  });
  s.push({ name: 'g3_scar_near', time: '17:45', yaw: 300, pitch: 32, gun: 'scarh', att: ['acog'], camo: 'desert', hud: false, cmds: ['/tp ~-1.7 ~0 ~1'], waitMs: 1500, aimAt: '0.2', aimEntity: 'game:wolf-*', settle: 0.8, post: ['gore clear', 'peace 40', '/tp ~1.7 ~0 ~-1'] });
  // ---- the M192 tripod, seen from in front and to the side
  s.push({ name: 'tri3_set', hotbar: [], cmds: ['fill air -6 0 -6 6 6 16', '/matripod emplaced man'], waitMs: 3500, cam: 'tp', tpYaw: -140, tpDist: 3.2, pitch: 5, yaw: 300, time: '18:40', hud: false });
  for (const [ty, dist, fov, pitch] of [[-140, 3.2, 50, 6], [-160, 3.4, 50, 8], [-115, 3.0, 50, 6], [140, 3.2, 50, 6]])
    s.push({ name: `tri3_y${ty}`, hotbar: [], cam: 'tp', tpYaw: ty, tpDist: dist, fov, pitch, yaw: 300, time: '18:40', hud: false, settle: 1.6 });
  s.push({ name: 'tri3_fire', hotbar: [], cam: 'tp', tpYaw: -140, tpDist: 3.2, fov: 50, pitch: 6, yaw: 300, time: '19:15', hud: false, autoMs: 900, autoEveryMs: 110 });
  s.push({ name: 'tri3_leave', cmds: ['/matripod leave'], waitMs: 1500, yaw: 300, time: '18:40', hud: false });
  // ---- sling and holster from behind and to the side (the slung gun on the back, the holster on the hip)
  s.push({ name: 'sh4_set', cmds: ['fill air -6 0 -6 6 6 16', 'clear', '/maholster equip', '/maholster sling mosin bayonet-mosin', '/maholster holster m1911'], waitMs: 1500, yaw: 300, time: '18:40', hotbar: [] });
  const slv = [[25, 2.4, 50], [40, 2.6, 50], [-30, 2.4, 50], [-120, 2.4, 50], [160, 2.6, 50]];
  for (const [ty, dist, fov] of slv)
    s.push({ name: `sh4_mosin_y${ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, time: '18:40', yaw: 300, pitch: 4, hud: false, settle: 1.8, hotbar: [] });
  s.push({ name: 'sh5_set', cmds: ['/maholster sling thompson drum50', '/maholster holster sw27'], waitMs: 1500, yaw: 300, time: '18:40', hotbar: [] });
  for (const [ty, dist, fov] of slv)
    s.push({ name: `sh5_tommy_y${ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, time: '18:40', yaw: 300, pitch: 4, hud: false, settle: 1.8, hotbar: [] });
  s.push({ name: 'sh6_set', cmds: ['/maholster sling kar98k', '/maholster holster m1911'], waitMs: 1500, yaw: 300, time: '18:40', hotbar: [] });
  for (const [ty, dist, fov] of slv)
    s.push({ name: `sh6_k98_y${ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, time: '18:40', yaw: 300, pitch: 4, hud: false, settle: 1.8, hotbar: [] });
  s.push({ name: 'sh_clear3', cmds: ['/maholster clear'], waitMs: 500, yaw: 300, time: '18:40' });
  // ---- leaned guns: an oak wall south of the rack wall (8 west of patch E), facing west into the low sun
  const lean = [[7, 'smle+bayonet-p1907'], [7, 'kar98k'], [8, 'mosin+bayonet-mosin'], [8, 'lewis'], [9, 'ppsh'], [9, 'mp40'], [10, 'thompson+drum50'], [10, 'svd']];
  s.push({
    name: 'ln3_build', time: '18:15', yaw: 90, pitch: 10, fov: 55, hud: false, hotbar: [],
    cmds: ['fly off', `goto ${E.x - 8} ${E.z} 0`, 'fill air -2 0 6 3 4 12', 'fill game:planks-oak-ud 4 0 6 4 2 11', ...lean.map(([dz, g]) => `lean 4 0 ${dz} west ${g}`), 'clear', '/tp ~0 ~0 ~8.5'],
    waitMs: 3000, settle: 1.2,
  });
  for (const t of ['18:15', '18:35'])
    for (const [dx, dz, fov, yaw, pitch] of [[0, 0, 55, 90, 12], [1, 0, 60, 90, 16], [0.5, -1.5, 55, 70, 12], [0.5, 1.5, 55, 110, 12], [1.2, 0, 50, 90, 14]])
      s.push({ name: `ln3_${t.replace(':', '')}_${dx}_${dz}_f${fov}_y${yaw}`, time: t, yaw, pitch, fov, hud: false, hotbar: [], cmds: [`/tp ~${dx} ~0 ~${dz}`], waitMs: 700, settle: 1.2, post: [`/tp ~${-dx} ~0 ~${-dz}`] });
  // ---- handloading GUI (few bag items: the slot under the centred mouse stays empty, no tooltip)
  const bag = ['modernarsenal:casing-556-worn*30', 'modernarsenal:casing-556*18', 'modernarsenal:casing-303*24', 'modernarsenal:casing-792x57*14', 'modernarsenal:primer-smallrifle*40', 'modernarsenal:primer-largerifle*32', 'modernarsenal:blackpowder*20', 'game:blastingpowder*24', 'game:metalbit-lead*30', 'game:metalbit-copper*12', 'modernarsenal:casedie-556', 'modernarsenal:crudepress'];
  s.push({
    name: 'gui3_handloading', time: '17:40', yaw: 90, pitch: 10, hud: true,
    cmds: ['/tp ~0 ~0 ~-8.5', 'peace', '/gamemode survival',
      'grid modernarsenal:casing-556*20 modernarsenal:primer-smallrifle*19 modernarsenal:reloadingpress game:blastingpowder*5 game:metalbit-lead*4 modernarsenal:bulletmould game:metalbit-copper*3 - -',
      'invset backpack 0 game:backpack-sturdy game:backpack-sturdy - -', `invset backpack 4 ${bag.join(' ')}`,
      'hotbar m4a1 modernarsenal:casing-556-worn modernarsenal:primer-smallrifle modernarsenal:blackpowder game:metalbit-lead modernarsenal:bulletmould modernarsenal:ammo-556 modernarsenal:ammo-556-bp',
      'stack modernarsenal:casing-556-worn 21 1', 'stack modernarsenal:primer-smallrifle 64 2', 'stack modernarsenal:blackpowder 24 3', 'stack game:metalbit-lead 30 4', 'stack modernarsenal:ammo-556 19 6 1', 'stack modernarsenal:ammo-556-bp 15 7 1'],
    waitMs: 2500, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', 'invset backpack 0 - - - -', '/gamemode creative', 'hotbar'],
  });
  return s;
};

// hero candidates at site A in the minutes the sky turns crimson
SETS.v60H = () => {
  const s = [{ name: 'h_setup', cmds: [...BASE, ...HUNTER, ...go(A.x, A.z, 6)], waitMs: 9000, yaw: 330, time: '19:05', gun: 'lewis' }];
  s.push({ name: 'h_sky', cmds: SKY, waitMs: 2500, yaw: 330, time: '19:05', gun: 'lewis' });
  for (const t of ['19:08', '19:14', '19:20'])
    for (const [gun, att] of [['lewis', []], ['ppsh', []], ['mosin', ['bayonet-mosin']], ['mp40', []]])
      for (const [y, p] of [[336, -4], [345, -7]])
        s.push({ name: `hero3_${gun}_${t.replace(':', '')}_h${y}_p${-p}`, time: t, yaw: y, pitch: p, gun, att, hud: false, settle: 1.2 });
  return s;
};

// ---------------------------------------------------------------- 0.600.0-pre.1 re-take 3 (set v60J; run folder v60c), after the focus
// guard: a fuller dusk hero (bursts at several times, the sunset colour changes from minute to minute), the M79 at a plank wall 50 m out
// (HE arms after 14-27 m, so the 9 m hut of v60F only puffed), penetration framed close (birch wall, Barrett holes, the dummy behind,
// M249 tracers through the wall at dusk), leaned guns with finishes (re-take 2 leaned only two: the cells in front of the wall stood
// over a water pit, and a leaned gun needs a floor; this time a plank floor), #4 buckshot on a light wall at 10 m, the Barrett crouched
// behind a low wall and through its scope from site A, the MP40 in hand with the Kar98k slung, and the Mosin with its bayonet in frame.
SETS.v60J = () => {
  const s = [{ name: 'j_setup', cmds: [...BASE, ...HUNTER, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -12 0 -12 12 8 20', 'gore clear', 'peace'], waitMs: 9000, yaw: 300, time: '18:40', gun: 'mosin', att: ['bayonet-mosin'] }];
  s.push({ name: 'j_sky', cmds: [...SKY, 'peace'], waitMs: 2000, yaw: 300, time: '18:40' });
  // ---- the Mosin with its bayonet, the whole rifle in frame (side and front three-quarter, further out)
  for (const [ty, dist, fov] of [[-100, 3.4, 50], [-115, 3.6, 50], [-125, 3.4, 55], [-95, 3.8, 45]])
    s.push({ name: `mo4_y${-ty}_d${dist}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: 300, pitch: -2, gun: 'mosin', att: ['bayonet-mosin'], hud: false, settle: 1.5 });
  // ---- WWII: the MP40 in hand, the Kar98k slung on the back
  s.push({ name: 'ww_set', cmds: ['clear', '/maholster equip', '/maholster sling kar98k'], waitMs: 1500, yaw: 300, time: '18:40', gun: 'mp40' });
  for (const [ty, dist, fov, pose] of [[-140, 2.8, 50, 'aim'], [-160, 3.0, 50, 'aim'], [-120, 2.8, 50, 'aim'], [150, 3.0, 50, 'hold'], [-150, 3.2, 50, 'hold']])
    s.push({ name: `ww_y${-ty}_${pose}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, tpPose: pose, time: '18:40', yaw: 300, pitch: -2, gun: 'mp40', hud: false, settle: 1.6 });
  s.push({ name: 'ww_clear', cmds: ['/maholster clear'], waitMs: 500, yaw: 300, time: '18:40', gun: 'kar98k' });
  for (const [ty, dist] of [[-115, 3.4], [-135, 3.2]])
    s.push({ name: `k98_y${-ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov: 50, tpPose: 'aim', time: '18:40', yaw: 300, pitch: -2, gun: 'kar98k', hud: false, settle: 1.5 });
  // ---- the Barrett crouched behind a one-block stone wall to the west, seen from in front
  s.push({ name: 'bw_set', cmds: ['fill game:cobblestone-granite -1 0 -1 -1 0 1'], waitMs: 800, yaw: 270, time: '18:40', gun: 'barrett', camo: 'desert' });
  for (const [ty, dist, fov] of [[-140, 3.0, 50], [-160, 3.2, 50], [-120, 3.0, 50]])
    s.push({ name: `bw_y${-ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, crouch: true, ads: true, time: '18:40', yaw: 270, pitch: 0, gun: 'barrett', camo: 'desert', hud: false, settle: 1.8 });
  s.push({ name: 'bw_clear', cmds: ['fill air -3 0 -3 3 3 3'], waitMs: 800, yaw: 300, time: '18:40' });
  // ---- hero: bursts into the dusk (the colour changes from minute to minute; several times each)
  for (const t of ['19:14', '19:18', '19:22', '19:26', '19:30'])
    for (const [gun, att, every] of [['lewis', [], 70], ['ppsh', [], 45]])
      s.push({ name: `hf_${gun}_${t.replace(':', '')}`, time: t, yaw: 300, pitch: -1, gun, att, hud: false, autoMs: 700, autoEveryMs: every * 2, settle: 1.0 });
  // ---- M79: a plank wall 50 m south on the terrain (groundfill walls run along X, so they face the camera looking south), trees in the line cleared, the leaf at 50, HE; first person aimed, then over the shoulder and from the side
  const wall = 'groundfill game:planks-oak-ud 0 50 2 4';
  s.push({ name: 'm79_set', time: '18:00', yaw: 0, gun: 'm79', ammo: 1, hud: false, cmds: ['gore clear', 'peace 60', 'fill air -4 0 3 4 10 56', wall, 'zero 50'], waitMs: 2500, aimMark: -1.6, settle: 1.0 });
  s.push({ name: 'm79_fp', time: '18:00', gun: 'm79', ammo: 1, ads: true, hud: false, aimMark: -1.6, fire: 1, afterMs: [400, 650, 800, 950, 1100, 1300, 1600, 2000] });
  s.push({ name: 'm79_rebuild', time: '18:00', gun: 'm79', ammo: 1, hud: false, cmds: [wall, 'zero 50'], waitMs: 2000, aimMark: -1.6, settle: 0.5 });
  s.push({ name: 'm79_tp', cam: 'tp', tpYaw: 25, tpDist: 2.6, fov: 50, tpPose: 'aim', time: '18:00', gun: 'm79', ammo: 1, ads: true, hud: false, aimMark: -1.6, fire: 1, afterMs: [150, 400, 650, 800, 950, 1100, 1300, 1600] });
  s.push({ name: 'm79_rebuild2', time: '18:00', gun: 'm79', ammo: 1, hud: false, cmds: [wall, 'zero 50'], waitMs: 2000, aimMark: -1.6, settle: 0.5 });
  s.push({ name: 'm79_side', cam: 'tpside', tpDist: 3.0, fov: 60, tpPose: 'aim', time: '18:00', gun: 'm79', ammo: 1, ads: true, hud: false, aimMark: -1.6, fire: 1, afterMs: [150, 400, 650, 800, 950, 1100, 1300] });
  // ---- penetration, close: a birch wall 5 south, the dummy at 7; five Barrett rounds, then views of the holes and the dummy
  const clean = ['gore clear', 'peace 40', 'fill air -6 0 1 6 4 14'];
  s.push({ name: 'xp_set', time: '17:45', yaw: 0, gun: 'barrett', camo: 'desert', hud: false, cmds: [...clean, 'fill game:planks-birch-ud -1 0 5 1 1 5', 'spawn modernarsenal:targetdummy 7 inert'], waitMs: 1500 });
  const aims = [[0, 1.25], [3.0, 1.35], [357.0, 1.15], [1.5, 1.0], [358.5, 1.45]];
  aims.forEach(([yaw, h], i) => s.push({ name: `xp_${i + 1}`, time: '17:45', yaw, gun: 'barrett', camo: 'desert', ads: true, hud: false, waitMs: i ? 500 : 0, aim: [7, h], fire: 1, afterMs: [i === aims.length - 1 ? 800 : 250] }));
  for (const [n, dx, dz, yaw, pitch, fov] of [['near', 0.3, 3.2, 0, 14, 55], ['near2', -0.6, 3.6, 10, 12, 50], ['side', 2.6, 6.0, 280, 12, 55], ['behind', 2.0, 9.6, 205, 12, 55], ['behind2', 1.2, 9.0, 195, 18, 60]])
    s.push({ name: `xp_v_${n}`, time: '17:45', cmds: [`/tp ~${dx} ~0 ~${dz}`], waitMs: 800, yaw, pitch, fov, settle: 0.6, hud: false, hotbar: [], post: [`/tp ~${-dx} ~0 ~${-dz}`] });
  s.push({ name: 'xp_tp', cam: 'tp', tpYaw: -60, tpDist: 3.0, fov: 55, tpPose: 'aim', time: '17:45', yaw: 0, pitch: 6, gun: 'barrett', camo: 'desert', hud: false, settle: 1.0 });
  // tracers through the same wall at dusk (the dummy behind it)
  for (const t of ['19:50', '20:10']) {
    s.push({ name: `xt_${t.replace(':', '')}_tp`, cam: 'tp', tpYaw: -60, tpDist: 3.2, fov: 60, tpPose: 'aim', time: t, yaw: 0, gun: 'm249', ammoType: 'inc', hud: false, aim: [7, 1.3], autoMs: 1200, autoEveryMs: 60, settle: 1.0 });
    s.push({ name: `xt_${t.replace(':', '')}_side`, cam: 'tpside', tpDist: 3.4, fov: 65, tpPose: 'aim', time: t, yaw: 0, gun: 'm249', ammoType: 'inc', hud: false, aim: [7, 1.3], autoMs: 1200, autoEveryMs: 60, settle: 1.0 });
  }
  // ---- #4 buckshot (27 pellets) from the Remington 870 on a birch wall 10 south, then close
  s.push({ name: 'bk_set', time: '17:45', yaw: 0, gun: 'r870', ammoType: 'buck4', hud: false, cmds: [...clean, 'fill game:planks-birch-ud -2 0 10 2 3 10'], waitMs: 1200 });
  s.push({ name: 'bk_fire', time: '17:45', yaw: 0, gun: 'r870', ammoType: 'buck4', hud: false, aim: [10, 1.6], fire: 1, afterMs: [80, 900] });
  for (const [n, dz, pitch, fov] of [['c1', 8.2, 4, 55], ['c2', 8.8, 2, 50], ['c3', 7.4, 6, 60]])
    s.push({ name: `bk_${n}`, time: '17:45', cmds: [`/tp ~0 ~0 ~${dz}`], waitMs: 700, yaw: 0, pitch, fov, settle: 0.5, hud: false, hotbar: [], post: [`/tp ~0 ~0 ~${-dz}`] });
  s.push({ name: 'bk_fp', time: '17:45', cmds: ['/tp ~0 ~0 ~6'], waitMs: 700, yaw: 0, pitch: 4, gun: 'r870', ammoType: 'buck4', settle: 0.6, hud: false, post: ['/tp ~0 ~0 ~-6'] });
  // ---- leaned guns with finishes: an oak wall 10 east of patch E on a plank floor, facing west into the low sun, the camera 6 west of it
  const lean = [[-1, 'm4a1@woodland+reddot,suppressor'], [-1, 'rusted:ak47'], [0, 'scarh@arctic+acog'], [0, 'r870@meteoric'], [1, 'barrett@desert']];
  s.push({
    name: 'lw_build', time: '18:15', yaw: 90, pitch: 12, fov: 50, hud: false, hotbar: [],
    cmds: ['fly off', `goto ${E.x + 12} ${E.z} 0`, 'gore clear', 'fill air -1 0 -4 7 5 4', 'fill game:planks-oak-ud -1 -1 -4 6 -1 4', 'fill game:planks-birch-ud 7 0 -3 7 2 3', 'fill game:planks-birch-ud 7 3 -3 7 3 3', ...lean.map(([dz, g]) => `lean 7 0 ${dz} west ${g}`), 'clear'],
    waitMs: 3000, settle: 1.2,
  });
  for (const t of ['18:15', '18:35'])
    for (const [dx, dz, fov, yaw, pitch] of [[0, 0, 50, 90, 14], [1, 0, 50, 90, 16], [0.5, -1.2, 50, 80, 14], [2, 0, 55, 90, 22], [1.5, 1.0, 50, 100, 16]])
      s.push({ name: `lw_${t.replace(':', '')}_${dx}_${dz}_f${fov}_y${yaw}`, time: t, yaw, pitch, fov, hud: false, hotbar: [], cmds: [`/tp ~${dx} ~0 ~${dz}`], waitMs: 700, settle: 1.2, post: [`/tp ~${-dx} ~0 ~${-dz}`] });
  // ---- the Barrett's scope from 25 above site A onto a steel plate and chalk backstop 200 m out, and a deer at 90 m (as final5)
  for (const [yaw, d] of [[335, 200], [345, 220]]) {
    const r = k => [Math.round(Math.sin(yaw * Math.PI / 180) * k), Math.round(Math.cos(yaw * Math.PI / 180) * k)];
    const [wx, wz] = r(d), [px, pz] = r(d - 2);
    s.push({ name: `bs_${yaw}_${d}_place`, time: '17:30', yaw, gun: 'barrett', camo: 'desert', hud: false, cmds: ['fly off', `goto ${A.x} ${A.z} 0`, `placeground modernarsenal:steeltarget-north ${px} ${pz} 0`, `groundfill game:rock-chalk ${wx} ${wz} 2 3`], waitMs: 2500 });
    s.push({ name: `bs_${yaw}_${d}`, time: '17:30', gun: 'barrett', camo: 'desert', ads: true, hud: true, cmds: [...go(A.x, A.z, 25), 'zero 200'], waitMs: 3500, aimMark: -0.8, settle: 2 });
  }
  for (const [yaw, d] of [[335, 90], [350, 110]]) {
    const r = k => [Math.round(Math.sin(yaw * Math.PI / 180) * k), Math.round(Math.cos(yaw * Math.PI / 180) * k)];
    const [dx, dz] = r(d);
    s.push({ name: `bd_${d}_place`, time: '17:30', yaw, gun: 'barrett', camo: 'desert', hud: false, cmds: ['fly off', `goto ${A.x} ${A.z} 0`, `groundspawn game:deer-elk-adult-male ${dx} ${dz} inert ${(yaw + 100) % 360}`], waitMs: 2500 });
    s.push({ name: `bd_${d}`, time: '17:30', gun: 'barrett', camo: 'desert', ads: true, hud: true, cmds: [...go(A.x, A.z, 8), 'zero 100'], waitMs: 3000, aimMark: 0, aimRange: 150, settle: 2 });
  }
  return s;
};

// ---------------------------------------------------------------- re-take 3b (set v60K; run folder v60d): the M79 at a plank wall 30 m
// south, aimed at 1 m with the leaf at 50 (the arc climbs about 0.5 m over the line of sight there), seen over either shoulder and from the
// hip (v60J's 50 m wall hid under the raised leaf in first person); penetration on a dry plank floor at the lean site (v60J's views behind
// the wall stood in a water pit): a birch wall 5 north, the dummy at 9, the camera between them to the side so the exit holes and the hits
// on the dummy are both in frame.
SETS.v60K = () => {
  const s = [{ name: 'k_setup', cmds: [...BASE, ...HUNTER, 'fly off', `goto ${E.x} ${E.z} 0`, 'fill air -5 0 3 5 10 34', 'gore clear', 'peace 60'], waitMs: 9000, yaw: 0, time: '18:00', gun: 'm79', ammo: 1 }];
  s.push({ name: 'k_sky', cmds: [...SKY, 'peace 60'], waitMs: 2000, yaw: 0, time: '18:00', gun: 'm79', ammo: 1 });
  const wall = 'groundfill game:planks-oak-ud 0 30 3 4';
  const after = [150, 300, 420, 500, 580, 680, 800, 1000, 1300];
  const views = [['tpr', { cam: 'tp', tpYaw: -30, tpDist: 2.4, fov: 50, tpPose: 'aim' }], ['tpl', { cam: 'tp', tpYaw: 30, tpDist: 2.4, fov: 50, tpPose: 'aim' }],
    ['hip', { fov: 45 }], ['tpr2', { cam: 'tp', tpYaw: -45, tpDist: 2.8, fov: 55, tpPose: 'aim' }]];
  for (const [n, v] of views) {
    s.push({ name: `m7_${n}_build`, time: '18:00', yaw: 0, gun: 'm79', ammo: 1, hud: false, cmds: ['fill air -5 0 28 5 8 33', wall, 'zero 50'], waitMs: 2000, settle: 0.5 });
    s.push({ name: `m7_${n}`, ...v, time: '18:00', yaw: 0, gun: 'm79', ammo: 1, hud: false, aim: [30, 1.0], fire: 1, afterMs: after });
  }
  // ---- penetration on the plank floor of the lean site (E + 12), facing north
  s.push({
    name: 'pn_set', time: '17:45', yaw: 180, gun: 'barrett', camo: 'desert', hud: false,
    cmds: ['fly off', `goto ${E.x + 12} ${E.z} 0`, 'gore clear', 'peace 40', 'fill air -4 0 -13 4 5 -1', 'fill game:planks-oak-ud -4 -1 -13 4 -1 -1', 'fill game:planks-birch-ud -1 0 -5 1 1 -5', 'spawn modernarsenal:targetdummy 9 inert'],
    waitMs: 2500,
  });
  const aims = [[180, 1.25], [183.0, 1.35], [177.0, 1.15], [181.5, 1.0], [178.5, 1.45]];
  aims.forEach(([yaw, h], i) => s.push({ name: `pn_${i + 1}`, time: '17:45', yaw, gun: 'barrett', camo: 'desert', ads: true, hud: false, waitMs: i ? 500 : 0, aim: [9, h], fire: 1, afterMs: [i === aims.length - 1 ? 800 : 250] }));
  for (const [n, dx, dz, yaw, pitch, fov] of [['gap', 3.0, -6.6, 270, 10, 70], ['gap2', 2.4, -7.0, 262, 12, 70], ['gap3', 3.4, -6.2, 280, 8, 65], ['dummy', 1.4, -6.0, 205, 14, 60], ['near', 0.4, -3.4, 180, 12, 55]])
    s.push({ name: `pn_v_${n}`, time: '17:45', cmds: [`/tp ~${dx} ~0 ~${dz}`], waitMs: 800, yaw, pitch, fov, settle: 0.6, hud: false, hotbar: [], post: [`/tp ~${-dx} ~0 ~${-dz}`] });
  s.push({ name: 'pn_tp', cam: 'tp', tpYaw: -60, tpDist: 3.0, fov: 55, tpPose: 'aim', time: '17:45', yaw: 180, pitch: 6, gun: 'barrett', camo: 'desert', hud: false, settle: 1.0 });
  s.push({ name: 'pn_tp2', cam: 'tp', tpYaw: -40, tpDist: 3.6, fov: 60, tpPose: 'aim', time: '17:45', yaw: 180, pitch: 4, gun: 'barrett', camo: 'desert', hud: false, settle: 1.0 });
  return s;
};

// ---------------------------------------------------------------- 0.600.0-pre.1 page revision (set v61S; run folder v61a): the whole
// roster at the golden valley of site B (17:20, yaw 250 / 265), so the hero, the logo and the signature guns are picked from every gun and
// not only from the newest ones. Coats are compared first (the Native arms take the worn coat's sleeves), then the standing frames, bursts
// and shots with muzzle flash, framings with more sky for the logo, and third person in the same light.
SETS.v61S = () => {
  const s = [{ name: 's_setup', cmds: [...BASE, ...HUNTER, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 255, time: '17:00' }];
  s.push({ name: 's_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY, 'peace'], waitMs: 2500, yaw: 255, time: '17:00' });
  for (const c of ['tailor-jacket', 'fur-coat', 'commoner-coat', 'huntsmans-tunic', 'travelers-earthrobe', 'warm-robe', 'hunter-coat'])
    s.push({ name: `coat_${c}`, cmds: [`wear UpperBodyOver game:clothes-upperbodyover-${c}`], waitMs: 900, time: '17:20', yaw: 265, pitch: -3, gun: 'barrett', camo: 'desert', hud: false, settle: 1.2 });
  const G = {
    barrett: [[], 'desert'], m4a1: [['reddot', 'foregrip', 'suppressor'], 'woodland'], scarh: [['acog'], 'desert'], ak47: [[], '-'], garand: [[], '-'],
    thompson: [['drum50'], '-'], lewis: [[], '-'], svd: [[], '-'], ppsh: [[], '-'], mp40: [[], '-'], kar98k: [[], '-'], smle: [[], '-'], m249: [[], '-'],
    bar: [[], '-'], mp5: [[], '-'], spas12: [[], '-'], r870: [[], '-'], win21: [[], '-'], m40a3: [[], '-'], rpg7: [[], '-'], m79: [[], '-'],
    m1911: [[], '-'], deagle: [[], 'gilded'], sw27: [[], '-'], marlin336: [[], '-'], ump45: [[], '-'],
  };
  for (const [gun, [att, camo]] of Object.entries(G)) {
    for (const y of [250, 265]) s.push({ name: `s_${gun}_1720_h${y}`, time: '17:20', yaw: y, pitch: -3, gun, att, camo, hud: false, settle: 1.2 });
    s.push({ name: `s_${gun}_1630_h265`, time: '16:30', yaw: 265, pitch: -3, gun, att, camo, hud: false, settle: 1.2 });
  }
  // more sky over the gun: the square logo and its title
  for (const gun of ['barrett', 'm4a1', 'scarh', 'ak47', 'garand', 'lewis', 'thompson'])
    s.push({ name: `logo_${gun}`, time: '17:20', yaw: 258, pitch: -10, gun, att: G[gun][0], camo: G[gun][1], hud: false, settle: 1.2 });
  // bursts and single shots
  for (const [gun, every] of [['m4a1', 60], ['ak47', 60], ['thompson', 55], ['lewis', 70], ['m249', 50], ['ppsh', 45]])
    s.push({ name: `sf_${gun}`, time: '17:20', yaw: 258, pitch: -3, gun, att: gun === 'm4a1' ? ['reddot', 'foregrip'] : G[gun][0], camo: G[gun][1], hud: false, autoMs: 800, autoEveryMs: every, settle: 1.2 });
  for (const gun of ['barrett', 'deagle', 'spas12', 'garand', 'win21', 'sw27'])
    s.push({ name: `sf_${gun}`, time: '17:20', yaw: 258, pitch: -3, gun, att: G[gun][0], camo: G[gun][1], hud: false, fire: 3, fireGap: 1, settle: 1.2 });
  // third person with the low sun on the shooter
  for (const gun of ['barrett', 'm4a1', 'ak47', 'garand', 'lewis', 'm249', 'kar98k', 'deagle'])
    for (const [ty, dist, fov] of [[-125, 2.4, 45], [-25, 2.0, 55]])
      s.push({ name: `st_${gun}_y${-ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, tpPose: 'aim', time: '16:50', yaw: 258, pitch: -2, gun, att: G[gun][0], camo: G[gun][1], hud: false, settle: 1.5 });
  return s;
};

// the signature guns on nine evenings of September in the v61S world: every jump back in time moves the calendar a day, and the colour of
// the sunset changes with it, so each evening shoots every gun at one time and the best sky is picked per gun (set v61T; run folder v61c).
// Not on a fresh world: there a wolf at the spawn killed the player before the list's creative mode, and every frame was the death view.
SETS.v61T = () => {
  const s = [{ name: 't_setup', cmds: [...BASE, '/time setmonth sep', ...HUNTER, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 250, time: '15:00', gun: 'm4a1' }];
  s.push({ name: 't_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY, 'peace'], waitMs: 2500, yaw: 250, time: '15:00', gun: 'm4a1' });
  const G = [
    ['thompson', ['drum50'], '-'], ['deagle', [], 'gilded'], ['svd', [], '-'], ['rpg7', [], '-'], ['ak47', [], '-'], ['garand', [], '-'], ['lewis', [], '-'], ['spas12', [], '-'],
    ['m4a1', ['reddot', 'foregrip', 'suppressor'], 'woodland'],
  ];
  const TP = [['thompson', ['drum50'], '-'], ['mosin', ['bayonet-mosin'], '-']];
  for (let d = 1; d <= 9; d++) {
    for (const [gun, att, camo] of TP) s.push({ name: `t${d}_tp_${gun}`, cam: 'tp', tpYaw: -125, tpDist: 2.5, fov: 45, tpPose: 'aim', time: '16:20', yaw: 258, pitch: -2, gun, att, camo, hud: false, settle: 1.2 });
    for (const [gun, att, camo] of G) s.push({ name: `t${d}_${gun}`, time: '17:20', yaw: 250, pitch: -3, gun, att, camo, hud: false, settle: 0.9 });
  }
  return s;
};

// the page's hero and the logo with the native hands in view (set v62H; run folder v62b): no gloves (OUTFIT's leather ones hide the
// hand), the coat's sleeves (bare forearms are flat tan sticks). October sets before 17:20 (run v62a was dusk): each evening jumps back
// to 15:00 (the calendar moves a day), shoots first person at 16:20 (held, inspected, reloaded, firing, other well-known guns) and
// third person from the front quarter at 16:45, both hands on the gun.
SETS.v62H = () => {
  const s = [{ name: 'h_setup', cmds: [...BASE, '/time setmonth oct', ...HUNTER, 'wear Hand none', 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 258, time: '15:00', gun: 'm4a1' }];
  s.push({ name: 'h_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY, 'peace'], waitMs: 2500, yaw: 258, time: '15:00', gun: 'm4a1' });
  for (const c of ['tailor-jacket', 'commoner-coat', 'hunter-coat'])
    s.push({ name: `h_coat_${c}`, cmds: [`wear UpperBodyOver game:clothes-upperbodyover-${c}`], waitMs: 900, time: '16:20', yaw: 258, pitch: -3, gun: 'm4a1', att: ['acog'], hud: false, settle: 1.0 });
  for (let d = 1; d <= 6; d++) {
    const v = { time: '16:20', yaw: 258, pitch: -3, hud: false, settle: 0.9 };
    s.push({ ...v, name: `h${d}_day`, time: '15:00', gun: 'm4a1', settle: 0.5 });
    s.push({ ...v, name: `h${d}_m4`, gun: 'm4a1' });
    s.push({ ...v, name: `h${d}_m4acog`, gun: 'm4a1', att: ['acog', 'suppressor'] });
    s.push({ ...v, name: `h${d}_m4wood`, gun: 'm4a1', att: ['acog'], camo: 'woodland' });
    s.push({ ...v, name: `h${d}_m4insp`, gun: 'm4a1', att: ['acog'], clip: 'inspect', clipSeconds: 3, clipT: [0.35, 0.5, 0.65] });
    s.push({ ...v, name: `h${d}_m4rl`, gun: 'm4a1', ammo: 0, clip: 'reloadEmpty', clipSeconds: 2.6, clipT: [0.32, 0.44, 0.56] });
    s.push({ ...v, name: `h${d}_m4f`, gun: 'm4a1', att: ['acog'], autoMs: 300, autoEveryMs: 60 });
    for (const [gun, att, camo] of [['ak47', [], '-'], ['ppsh', [], '-'], ['thompson', ['drum50'], '-'], ['scarh', ['acog'], 'desert'], ['deagle', [], 'gilded']]) s.push({ ...v, name: `h${d}_${gun}`, gun, att, camo });
    for (const [gun, att, tpYaw] of [['m4a1', ['acog'], -125], ['m4a1', ['acog'], 150], ['ak47', [], -125], ['thompson', ['drum50'], -125]])
      s.push({ name: `h${d}_tp_${gun}_${tpYaw}`, cam: 'tp', tpYaw, tpDist: 2.3, fov: 42, tpPose: 'aim', time: '16:45', yaw: 258, pitch: -2, gun, att, hud: false, settle: 1.1 });
  }
  return s;
};

// 0.700.0-pre.1: the frames that no longer matched the game (Thompson drum, Simple Ammo handloading, the bench's magazine size, the rack) and
// the three new guns (set v70P; run folder v70p). The new guns on four September evenings, as in v61T.
SETS.v70P = () => {
  const s = [{ name: 'p_setup', cmds: [...BASE, '/time setmonth sep', ...HUNTER, 'fly off', `goto ${B.x} ${B.z} 0`], waitMs: 9000, yaw: 250, time: '15:00', gun: 'mg42' }];
  s.push({ name: 'p_mow', cmds: ['fill air -9 0 -9 9 6 9', ...SKY, 'peace'], waitMs: 2500, yaw: 250, time: '15:00', gun: 'mg42' });
  const NEW = ['mg42', 'tt33', 'sawnoff'];
  for (let d = 1; d <= 4; d++) {
    s.push({ name: `p${d}_day`, time: '15:00', yaw: 250, gun: 'mg42', hud: false, settle: 0.5 });
    for (const gun of NEW) s.push({ name: `p${d}_${gun}`, time: '17:20', yaw: 250, pitch: -3, gun, att: [], hud: false, settle: 1.0 });
  }
  s.push({ name: 'p_mg42_fire', time: '17:20', yaw: 250, pitch: -3, gun: 'mg42', att: [], hud: false, autoMs: 700, autoEveryMs: 50, settle: 1.0 });
  s.push({ name: 'p_sawnoff_fire', time: '17:20', yaw: 250, pitch: -3, gun: 'sawnoff', att: [], hud: false, fire: 3, fireGap: 1, settle: 1.0 });
  s.push({ name: 'gui_bench', time: '17:40', yaw: 255, pitch: 25, hud: true, hotbar: ['m4a1', 'ak47', 'modernarsenal:attachment-acog', 'modernarsenal:attachment-suppressor', 'modernarsenal:gunkit'],
    cmds: ['bench 1 0 0 east m4a1@woodland+reddot,suppressor,foregrip,extmag gunkit'], waitMs: 1500, ui: 'bench', settle: 1.5, post: ['placeblock air 1 0 0'] });
  // ---- third person at site E, as in v60F (in May: the September sun is down by 18:40)
  s.push({ name: 'e_setup', cmds: ['/time setmonth may', `goto ${E.x} ${E.z} 0`, 'fill air -16 0 -16 16 8 24', 'peace', ...SKY], waitMs: 9000, yaw: 300, time: '18:40', gun: 'thompson', att: ['drum50'] });
  for (const [gun, att] of [['thompson', ['drum50']], ['mg42', []], ['tt33', []], ['sawnoff', []]])
    for (const [ty, dist, fov] of [[-140, 2.4, 45], [-160, 2.6, 45], [-115, 2.4, 45]])
      s.push({ name: `t7_${gun}_y${-ty}`, cam: 'tp', tpYaw: ty, tpDist: dist, fov, tpPose: 'aim', time: '18:40', yaw: 300, pitch: -2, gun, att, hud: false, settle: 1.5 });
  // ---- handloading rifle rounds in a Simple Ammo world (reload-rifle-t1)
  const bag = ['modernarsenal:casing-rifle-worn*30', 'modernarsenal:casing-rifle*18', 'modernarsenal:casing-pistol*42', 'modernarsenal:hull-12ga*14', 'modernarsenal:primer-rifle*40', 'modernarsenal:primer-pistol*32', 'modernarsenal:blackpowder*20', 'game:blastingpowder*24', 'game:metalbit-lead*30', 'game:metalbit-copper*12', 'modernarsenal:casedie-rifle', 'modernarsenal:crudepress'];
  s.push({
    name: 'gui7_handloading', time: '17:40', yaw: 90, pitch: 10, hud: true,
    cmds: ['/tp ~0 ~0 ~-8.5', 'peace', '/gamemode survival',
      'grid modernarsenal:casing-rifle*20 modernarsenal:primer-rifle*19 modernarsenal:reloadingpress game:blastingpowder*8 game:metalbit-lead*14 modernarsenal:bulletmould game:metalbit-copper*6 - -',
      'invset backpack 0 game:backpack-sturdy game:backpack-sturdy - -', `invset backpack 4 ${bag.join(' ')}`],
    waitMs: 2500, ui: 'inventory', settle: 1.5,
    post: ['grid - - - - - - - - -', 'invset backpack 0 - - - -', '/gamemode creative', 'hotbar'],
  });
  return s.concat(SETS.v60R().filter(x => /^(r_|rk_build|rk_18\d\d_d(1|0.5)_)/.test(x.name)));
};

if (require.main === module) {
  if (!outFile || !shotsDir || !setName || setName.split(',').some(n => !SETS[n])) { console.error('usage: shots.js <out.json> <shotsDir> <' + Object.keys(SETS).join('|') + '>'); process.exit(2); }
  const shots = [].concat(...setName.split(',').map(n => SETS[n]()));
  fs.writeFileSync(outFile, JSON.stringify({
    out: shotsDir, width: 1920, height: 1080, startDelay: 15, timeoutMinutes: +(process.env.MA_SHOT_TIMEOUT || 35),
    defaults: { scene: 'day', time: 'lunch', hud: false, settle: 1.0 },
    shots,
  }, null, 1));
  console.log(shots.length + ' shots (' + setName + ') -> ' + outFile);
}
module.exports = { SETS, OUTFIT };
