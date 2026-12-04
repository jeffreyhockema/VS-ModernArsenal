#!/usr/bin/env node
// v052-world: in-game proof of the "world reacts" pack through AutoShot (own shots, first and third person):
//   bird flush (a staged crown of leaves), muzzle blast on soil / sand / snow / leaves / water (a one block high step in front of the shooter, so the
//   muzzle is within 1.2 m of it: the harness cannot crouch the real player), the RPG backblast on the ground behind, a bullet hole 300 m away,
//   and the terrain echoes (open plain, a ring of trees, a valley of three granite walls, a suppressed shot, a cave). The echo, blast and bird
//   decisions are logged with MA_FEEDBACK_TRACE=1 (the client log lines "echoes:", "muzzle blast:", "bird flush:").
// Usage: node v052-world-shots.js <out.json> <shotsDir> [part: all|bird|blast|hole|echo]   (run it with MA_VIEWDIST=448, see v052-world-run.ps1)
'use strict';
const fs = require('fs');
const [outFile, shotsDir, part = 'all'] = process.argv.slice(2);
const shots = [];
const add = (s) => shots.push(s);
const want = (p) => part === 'all' || part === p;

// ---------------------------------------------------------------- birds: two crowns of oak leaves on trunks, 10-20 m from the shooter
if (want('bird')) {
  const tree = (cx, cz, h, r, block = 'game:leaves-placed-oak') => [
    `fill game:log-placed-oak-ud ${cx} 0 ${cz} ${cx} ${h} ${cz}`,
    `fill ${block} ${cx - r} ${h - 1} ${cz - r} ${cx + r} ${h + 3} ${cz + r}`,
  ];
  add({ name: 'bird_build', scene: 'day', gun: 'barrett', cmds: [...tree(-6, -14, 5, 3), ...tree(7, -11, 4, 2), ...tree(-1, -19, 6, 3)], waitMs: 2500, settle: 0.4, yaw: 200, pitch: -20, hud: false });
  // the shot, then the flock every few hundred ms; the seeded dice may say no (chance < 1): a second try after the 8 s time bucket changed
  add({ name: 'bird_shot', scene: 'day', gun: 'barrett', yaw: 200, pitch: -20, hud: false, fire: 1, afterMs: [250, 600, 1000, 1500, 2300, 3300], settle: 0.4 });
  add({ name: 'bird_again', scene: 'day', gun: 'barrett', yaw: 200, pitch: -20, hud: false, waitMs: 9000, fire: 1, afterMs: [700, 1500], settle: 0.4 });   // the same canopy: cooldown, nothing happens
  add({ name: "bird_try3", scene: "day", gun: "barrett", yaw: 200, pitch: -20, hud: false, waitMs: 9000, fire: 1, afterMs: [300, 700, 1200, 2000], settle: 0.4 });
  add({ name: "bird_try4", scene: "day", gun: "barrett", yaw: 200, pitch: -20, hud: false, waitMs: 9000, fire: 1, afterMs: [300, 700, 1200, 2000], settle: 0.4 });
}

// ---------------------------------------------------------------- muzzle blast on the ground
if (want('blast')) {
  const step = (block) => [`fill ${block} -2 0 -3 2 0 -1`];
  const base = { scene: 'day', cam: 'tpside', tpDist: 2.6, pitch: 12, yaw: 180, fire: 3, fireGap: 4, afterMs: [250, 600], settle: 0.5 };
  add({ name: 'blast_soil_barrett', ...base, gun: 'barrett', cmds: step('game:soil-medium-normal') });
  add({ name: 'blast_soil_22', ...base, gun: 'marlin39a', cmds: step('game:soil-medium-normal') });
  add({ name: 'blast_soil_m4a1_suppressed', ...base, gun: 'm4a1', att: ['suppressor'], cmds: step('game:soil-medium-normal') });
  add({ name: 'blast_sand_m249', ...base, gun: 'm249', cmds: step('game:sand-granite') });
  add({ name: 'blast_snow_m4a1', ...base, gun: 'm4a1', cmds: step('game:snowblock') });
  add({ name: 'blast_leaves_m4a1', ...base, gun: 'm4a1', cmds: step('game:leaves-placed-oak') });
  add({ name: 'blast_water_m249', ...base, gun: 'm249', pitch: 30, cmds: ['fill game:rock-granite -2 0 -4 2 0 -4', 'fill game:rock-granite -2 0 -3 -2 0 -1', 'fill game:rock-granite 2 0 -3 2 0 -1', 'fill game:water-still-7 -1 0 -3 1 0 -1'] });
  // the RPG-7 on open ground: the cloud behind the shooter (third person from the side)
  add({ name: 'blast_rpg_back', scene: 'day', cam: 'tpside', tpDist: 3.4, gun: 'rpg7', pitch: 3, yaw: 180, cmds: ['fill air -2 0 -3 2 0 -1', 'fill air -2 0 -4 2 0 -4', 'fill game:soil-medium-normal -3 -1 -1 3 -1 4'], fire: 3, fireGap: 4, afterMs: [250, 600, 1100], settle: 0.5 });
  add({ name: 'blast_rpg_back_snow', scene: 'day', cam: 'tpside', tpDist: 3.4, gun: 'rpg7', pitch: 3, yaw: 180, cmds: ['fill game:snowblock -3 -1 -1 3 -1 4'], fire: 3, fireGap: 4, afterMs: [250, 600, 1100], settle: 0.5 });
}

// ---------------------------------------------------------------- a bullet hole 300 m away (the old gate: gore LOD distance 64 m, a fixed 160 m for the whole impact)
if (want('hole')) {
  add({ name: 'hole_load', gun: 'm40a3', cmds: ['range 300 40'], waitMs: 9000 });
  add({ name: 'hole_fire', gun: 'm40a3', ads: true, cmds: ['gore clear', 'range 300 40'], waitMs: 1500, aim: [300, 1.5], fire: 1, afterMs: [700, 1400, 2200] });
  add({ name: 'hole_view', gun: 'm40a3', cmds: ['rangeview 300 40 3'], waitMs: 3000, aim: [3, 0.6] });
  add({ name: 'hole_view_close', gun: 'm40a3', cmds: ['rangeview 300 40 1'], waitMs: 1500, aim: [1, 0.6] });
}

// ---------------------------------------------------------------- terrain echoes
if (want('echo')) {
  // an open plain: nothing within 300 m
  add({ name: 'echo_open', scene: 'day', gun: 'barrett', cmds: [], settle: 0.5, fire: 1, afterMs: [300] });
  // a ring of trees (foliage): a diffuse short tail, no walls
  const ring = (block) => {
    const c = [];
    for (let a = 0; a < 360; a += 30) {
      const x = Math.round(25 * Math.cos(a * Math.PI / 180)), z = Math.round(25 * Math.sin(a * Math.PI / 180));
      if (block === 'air') { c.push(`fill air ${x} 0 ${z} ${x} 8 ${z}`); c.push(`fill air ${x - 1} 2 ${z - 1} ${x + 1} 8 ${z + 1}`); }
      else { c.push(`fill game:log-placed-oak-ud ${x} 0 ${z} ${x} 8 ${z}`); c.push(`fill game:leaves-placed-oak ${x - 1} 2 ${z - 1} ${x + 1} 8 ${z + 1}`); }
    }
    return c;
  };
  add({ name: 'echo_forest', scene: 'day', gun: 'm4a1', cmds: ring('tree'), waitMs: 22000, settle: 0.5, fire: 1, afterMs: [300] });
  // a valley: three granite walls east (80 m), west (150 m) and north (240 m)
  const walls = (b) => [`fill ${b} 80 -1 -40 83 30 40`, `fill ${b} -153 -1 -60 -150 30 60`, `fill ${b} -80 -1 -243 80 30 -240`];
  add({ name: 'echo_walls_load', scene: 'day', gun: 'barrett', cmds: [...ring('air'), ...walls('game:rock-granite')], waitMs: 9000 });
  add({ name: 'echo_walls_build', scene: 'day', gun: 'barrett', cmds: walls('game:rock-granite'), waitMs: 9000 });
  add({ name: 'echo_valley_barrett', scene: 'day', gun: 'barrett', settle: 0.5, waitMs: 22000, fire: 1, afterMs: [300, 2000] });
  add({ name: 'echo_valley_22', scene: 'day', gun: 'marlin39a', settle: 0.5, waitMs: 1000, fire: 1, afterMs: [300] });
  add({ name: 'echo_valley_suppressed', scene: 'day', gun: 'm4a1', att: ['suppressor'], settle: 0.5, waitMs: 1000, fire: 1, afterMs: [300] });
  // a cave: enclosed, no terrain echo
  add({ name: 'echo_cave', scene: 'cave', gun: 'barrett', settle: 0.5, waitMs: 1000, fire: 1, afterMs: [300] });
}

fs.writeFileSync(outFile, JSON.stringify({ out: shotsDir, width: 1600, height: 900, startDelay: 10, timeoutMinutes: 30, defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true }, shots }, null, 1));
console.log('wrote', outFile, shots.length, 'shots');
