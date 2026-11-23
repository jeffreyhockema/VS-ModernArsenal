// v06-visual: shot lists of the v0.6 in-game visual verification pass (docs/reports/v06-visual.md).
// Usage: node tools/shapepreview/autoshot/v06-visual-shots.js <out.json> <shotsDir> <set> [regex]
//   sets: fb (impact puffs by material and distance), fb2 (muzzle smoke, backblast, blast, body hit), launch, holster, tripod, bayonet, ui, bench
//   MA_VIEWDIST=448 for the 200 m walls; run inside the AutoShot lock: run.ps1 -DataPath <scratch> -ShotList <out.json>
'use strict';
const fs = require('fs'), path = require('path');
const [outFile, dir, set, filter] = process.argv.slice(2);
if (!outFile || !dir || !set) { console.error('usage: v06-visual-shots.js <out.json> <shotsDir> <set> [regex]'); process.exit(2); }
const shots = [], add = (s) => shots.push(s);
const W = (code, d, half = 2, h = 4) => `groundfill ${code} 0 ${-d} ${half} ${h}`;
const MATS = { soil: 'game:soil-medium-none', stone: 'game:rock-granite', wood: 'game:planks-oak-ud', leaves: 'game:leaves-placed-oak' };

// Walls are placed relative to the player's block (fill, NOT groundfill: groundfill stacks on top of earlier walls because the terrain height
// includes them). One wall per material at its own lateral slot, so all of them stand (and are meshed) before the first shot.
const SLOT = { soil: -48, stone: -24, wood: 0, leaves: 24, water: 48 };
const OFF = (d) => (d <= 50 ? 0 : d <= 100 ? 6 : 12);   // walls of one material at different distances do not stand behind each other
const XAT = (m, d) => SLOT[m] + OFF(d);
function buildRange(dists) {
  const cmds = [];
  for (const d of dists) for (const m of Object.keys(SLOT)) {
    const x = XAT(m, d);
    cmds.push(`fill air ${x - 3} 0 ${-d - 2} ${x + 3} 22 ${-d + 2}`);
    if (m === 'water') cmds.push(`fill game:water-still-7 ${x - 3} -1 ${-d - 3} ${x + 3} -1 ${-d + 3}`);
    else cmds.push(`fill ${MATS[m]} ${x - 2} 0 ${-d} ${x + 2} 3 ${-d}`);
  }
  return cmds;
}
function impacts(gun, att, dists, mats, times, extra = {}) {
  const tag = att && att[0] === 'acog' ? 'acog' : gun;
  let flip = 0;
  for (const d of dists) for (const m of mats) {
    const x = XAT(m, d);   // the player steps sideways in front of that material's wall (a yaw offset is not reliable: the ADS camera scales it)
    add({ name: `fb_${tag}_${d}_${m}${extra.sfx || ''}`, gun, att, ammo: 4 + (flip++ % 2), ads: true, cmds: ['gore clear', `/tp ~${x} ~ ~`, ...(gun === 'm40a3' ? [`zero ${d}`] : [])], waitMs: 600, aim: [d, m === 'water' ? -0.1 : 1.5], fire: 1, afterMs: times, post: [`/tp ~${-x} ~ ~`], ...(extra.s || {}) });
  }
}

if (set === 'fb') {
  const D = [50, 100, 200];
  add({ name: 'fb_load', gun: 'm40a3', cmds: buildRange(D), waitMs: 14000 });   // the walls are set; far chunks load and mesh
  add({ name: 'fb_overview', gun: 'm40a3', cam: 'tp', tpDist: 3, yaw: 180, hud: false, waitMs: 500 });
  impacts('m40a3', undefined, D, ['soil', 'stone', 'wood', 'water', 'leaves'], [500, 1500]);
  impacts('m4a1', ['acog'], [100, 200], ['soil', 'stone', 'wood', 'water', 'leaves'], [600, 1600]);
}
if (set === 'fb2') {
  add({ name: 'fb_load', gun: 'm4a1', cmds: ['fill air -3 0 -210 3 0 -190'], waitMs: 3000 });
  // body hit at gore level 0 and 2 (hip fire at a wolf 10 m away: the iron sights would hide it), then a scoped shot at 40 m
  for (const lvl of [0, 2]) {
    add({ name: `fb_body_g${lvl}`, gun: 'm4a1', ammo: 30 - lvl, ads: false, cmds: [`cfg GoreLevel ${lvl}`, 'gore clear', 'spawn game:wolf-eurasian-adult-male 10 inert'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 1, afterMs: [150, 600, 1500] });
  }
  add({ name: 'fb_body_g2_far', gun: 'm40a3', ads: true, hud: false, cmds: ['cfg GoreLevel 2', 'gore clear', 'spawn game:wolf-eurasian-adult-male 40 inert', 'zero 100'], waitMs: 1500, aimAt: 'chest', aimEntity: 'game:wolf-*', fire: 1, afterMs: [200, 700, 1500] });
  // muzzle smoke: one shot and sustained fire, third / first person, day / dusk / cave
  for (const [sc, tm, nm] of [['day', 'lunch', 'day'], ['day', '19:15', 'dusk'], ['cave', 'lunch', 'cave']]) {
    add({ name: `fb_muz1_${nm}_tp`, scene: sc, time: tm, gun: 'm4a1', ammo: 30, cam: 'tpside', tpDist: 2.2, hud: false, cmds: ['cfg GoreLevel 2', 'gore clear'], fire: 1, afterMs: [250, 800, 1800] });
    add({ name: `fb_m249_${nm}_tp`, scene: sc, time: tm, gun: 'm249', cam: 'tpside', tpDist: 2.6, hud: false, autoMs: 2400, autoEveryMs: 600 });
    add({ name: `fb_m249_${nm}_fp`, scene: sc, time: tm, gun: 'm249', cam: 'fp', autoMs: 2400, autoEveryMs: 800 });
  }
  add({ name: 'fb_m249_wind', scene: 'day', gun: 'm249', cam: 'tpfront', tpDist: 3, autoMs: 2400, autoEveryMs: 800 });
  // RPG backblast + rocket trail (third person side / front, first person), grenade blast
  add({ name: 'fb_rpg_tpside', scene: 'day', gun: 'rpg7', cam: 'tpside', tpDist: 3.2, hud: false, aim: [60, 1.5], fire: 1, afterMs: [150, 400, 900, 2000, 3500] });
  add({ name: 'fb_rpg_tpfront', scene: 'day', gun: 'rpg7', ammo: 1, cam: 'tpfront', tpDist: 3.4, hud: false, aim: [60, 1.5], fire: 1, afterMs: [150, 600, 1500, 2500] });
  add({ name: 'fb_rpg_fp', scene: 'day', gun: 'rpg7', cam: 'fp', hud: true, aim: [60, 1.5], fire: 1, afterMs: [150, 500, 1500] });
  add({ name: 'fb_blast_day_seq', scene: 'day', cam: 'fp', hud: false, cmds: ['blast 4 0 0 -14'], seq: { frames: 6, everyMs: 450 } });
}
if (set === 'launch') {
  const b = { scene: 'day', hud: true, cam: 'fp' };
  add({ name: 'l_load', gun: 'm79', cmds: ['fill air -3 0 -60 3 0 -20'], waitMs: 4000 });
  // M79 HE: flight and explosion beyond the arming distance (40 m), third person side so the arc is visible
  add({ ...b, name: 'l_m79_he40_tpside', gun: 'm79', ammo: 1, cam: 'tpside', tpDist: 3.5, hud: false, cmds: ['gore clear', 'zero 50', W('game:rock-granite', 40)], waitMs: 600, aim: [40, 3.0], fire: 1, afterMs: [150, 350, 600, 900, 1300, 2000, 3200] });
  add({ ...b, name: 'l_m79_he40_fp', gun: 'm79', ammo: 1, ads: true, cmds: ['zero 50'], waitMs: 600, aim: [40, 3.0], fire: 1, afterMs: [300, 700, 1200, 2000] });
  // dud inside 14 m
  add({ ...b, name: 'l_m79_dud10', gun: 'm79', ammo: 1, hud: false, cmds: ['gore clear', 'zero 50', W('game:rock-granite', 10)], waitMs: 600, aim: [10, 2.0], fire: 1, afterMs: [200, 600, 1500] });
  // M576 buckshot at 12 m
  add({ ...b, name: 'l_m79_buck12', gun: 'm79', ammo: 1, ammoType: 'buck4', hud: false, cmds: ['gore clear', W('game:planks-oak-ud', 12)], waitMs: 600, aim: [12, 1.8], fire: 1, afterMs: [100, 400, 1500] });
  // M79 views
  add({ ...b, name: 'l_m79_hip', gun: 'm79', ammo: 1, cmds: ['gore clear'], waitMs: 300 });
  add({ ...b, name: 'l_m79_ads', gun: 'm79', ammo: 1, ads: true, cmds: ['zero 100'], waitMs: 300 });
  add({ ...b, name: 'l_m79_tp', gun: 'm79', ammo: 1, cam: 'tp', tpDist: 2.4, hud: false });
  add({ ...b, name: 'l_m79_tpside', gun: 'm79', ammo: 1, cam: 'tpside', tpDist: 2.4, hud: false });
  // M4A1 with M203, optic, magazine, bayonet
  const full = ['acog', 'extmag', 'bayonet-m9', 'm203'];
  add({ ...b, name: 'l_m4m203_hip', gun: 'm4a1', att: full, cmds: ['gl on load fmj'], waitMs: 600 });
  add({ ...b, name: 'l_m4m203_ads', gun: 'm4a1', att: full, ads: true, cmds: ['gl on load fmj'], waitMs: 600 });
  add({ ...b, name: 'l_m4m203_rifle_hip', gun: 'm4a1', att: full, cmds: ['gl off'], waitMs: 400 });
  add({ ...b, name: 'l_m4m203_tp', gun: 'm4a1', att: full, cam: 'tp', tpDist: 2.4, hud: false });
  add({ ...b, name: 'l_m4m203_tpside', gun: 'm4a1', att: full, cam: 'tpside', tpDist: 2.4, hud: false });
  add({ ...b, name: 'l_m4m203_tpfront', gun: 'm4a1', att: full, cam: 'tpfront', tpDist: 2.6, hud: false });
  add({ ...b, name: 'l_m4m203_gl_fire', gun: 'm4a1', att: full, cmds: ['gl on load fmj', W('game:rock-granite', 40)], waitMs: 600, aim: [40, 3.0], fire: 1, afterMs: [150, 500, 1200, 2200] });
  // GL HUD (counter, leaf label) with the plain M203 (no optic so the HUD is readable)
  add({ ...b, name: 'l_hud_gl', gun: 'm4a1', att: ['m203'], cmds: ['gl on load fmj'], waitMs: 600 });
  add({ ...b, name: 'l_hud_gl_ads', gun: 'm4a1', att: ['m203'], ads: true, cmds: ['gl on load fmj'], waitMs: 600 });
  add({ ...b, name: 'l_hud_gl_empty', gun: 'm4a1', att: ['m203'], cmds: ['gl on'], waitMs: 600 });
  // bench and rack with the full M4A1; slung on the back
  add({ ...b, name: 'l_bench_m4', hud: true, cmds: ['bench 0 0 -2 north m4a1+acog,extmag,bayonet-m9,m203 - - -', 'turn 0'], waitMs: 800, ui: 'bench', hotbar: [] });
  add({ name: 'l_rack_m4', scene: 'day', hud: false, hotbar: [], cmds: ['rack 2 0 -3 north m4a1+acog,extmag,bayonet-m9,m203 m79 ak47+bayonet-6kh2 -'], waitMs: 800, cam: 'fp', yaw: 180, pitch: 2, settle: 1 });
  add({ name: 'l_sling_m4', hud: false, hotbar: [], cmds: ['/maholster equip', '/maholster sling m4a1 acog,extmag,bayonet-m9,m203'], waitMs: 1500, cam: 'tp', tpDist: 2.4 });
  add({ name: 'l_sling_m4_side', hud: false, cam: 'tpside', tpDist: 2.4 });
}
if (set === 'holster') {
  const guns = [['ak47', 'bayonet-6kh2'], ['m4a1', 'bayonet-m9'], ['m4a1', 'acog,m203'], ['m4a1', 'acog,extmag,bayonet-m9,m203'], ['m79', '-'], ['m40a3', '-'], ['barrett', '-'], ['scarh', 'acog'], ['m249', '-'], ['r870', '-'], ['spas12', '-'], ['mp5', '-'], ['ump45', '-'], ['rpg7', '-']];
  let first = true;
  guns.forEach(([g, a], i) => {
    const n = `h_${g}${a === '-' ? '' : '_' + a.replace(/,/g, '-')}`;
    const c = first ? ['/maholster equip'] : []; first = false;
    add({ name: n + '_back', hud: false, cmds: [...c, `/maholster sling ${g} ${a}`], waitMs: 900, cam: 'tp', tpDist: 2.3, pitch: 8 });
    add({ name: n + '_side', hud: false, cam: 'tpside', tpDist: 2.3, pitch: 5 });
    add({ name: n + '_front', hud: false, cam: 'tpfront', tpDist: 2.3, pitch: 5 });
    add({ name: n + '_look', hud: false, cam: 'tp', tpDist: 2.3, pitch: -50 });   // looking up: head vs muzzle / scope
  });
  add({ name: 'h_pistol_side', hud: false, cmds: ['/maholster sling - -', '/maholster holster m1911'], waitMs: 900, cam: 'tpside', tpDist: 2.3 });
  add({ name: 'h_pistol_back', hud: false, cam: 'tp', tpDist: 2.3 });
  add({ name: 'h_pistol_walk', hud: false, cam: 'tpside', tpDist: 2.6, walk: true, settle: 1.2 });
  add({ name: 'h_deagle_walk', hud: false, cmds: ['/maholster holster deagle'], waitMs: 700, cam: 'tpside', tpDist: 2.6, walk: true, settle: 1.2 });
  add({ name: 'h_both_back', hud: false, cmds: ['/maholster sling ak47 bayonet-6kh2', '/maholster holster m1911'], waitMs: 900, cam: 'tp', tpDist: 2.3 });
  add({ name: 'h_both_walk', hud: false, cam: 'tpside', tpDist: 2.6, walk: true, settle: 1.2 });
}
if (set === 'bayonet') {
  const b = { scene: 'day', hud: false };
  for (const [g, a] of [['ak47', 'bayonet-6kh2'], ['m4a1', 'bayonet-m9']]) {
    add({ ...b, name: `by_${g}_hip`, gun: g, att: [a], cam: 'fp', hud: true, waitMs: 300 });
    add({ ...b, name: `by_${g}_ads`, gun: g, att: [a], cam: 'fp', ads: true, hud: true });
    add({ ...b, name: `by_${g}_thrust_fp`, gun: g, att: [a], cam: 'fp', bayonet: true, seq: { frames: 8, everyMs: 60 }, settle: 1.0 });
    add({ ...b, name: `by_${g}_thrust_tpside`, gun: g, att: [a], cam: 'tpside', tpDist: 2.6, bayonet: true, seq: { frames: 8, everyMs: 70 }, settle: 1.0 });
    add({ ...b, name: `by_${g}_thrust_tpfront`, gun: g, att: [a], cam: 'tpfront', tpDist: 2.8, bayonet: true, seq: { frames: 6, everyMs: 90 }, settle: 1.0 });
    add({ ...b, name: `by_${g}_tp_hold`, gun: g, att: [a], cam: 'tpside', tpDist: 2.4 });
  }
  add({ ...b, name: 'by_thrust_dummy', gun: 'ak47', att: ['bayonet-6kh2'], cam: 'fp', hud: true, cmds: ['gore clear', 'spawn modernarsenal:targetdummy 2.2 inert'], waitMs: 1200, aimAt: 'chest', aimEntity: 'modernarsenal:targetdummy', bayonet: true, seq: { frames: 6, everyMs: 80 } });
  add({ ...b, name: 'by_rack', hotbar: [], cmds: ['rack 0 0 -3 north ak47+bayonet-6kh2 m4a1+bayonet-m9 - -'], waitMs: 800, yaw: 180, pitch: 2, settle: 1 });
  add({ ...b, name: 'by_bench', hud: true, cmds: ['bench 0 0 -2 north ak47+bayonet-6kh2'], waitMs: 800, ui: 'bench' });
}
if (set === 'ui') {
  for (const [tab, nm] of [[0, 'aiming'], [1, 'viewmodel'], [2, 'feedback'], [3, 'hud'], [4, 'gore'], [5, 'access']])
    add({ name: `ui_${process.env.MA_W || 1600}_${tab}_${nm}`, scene: 'day', hud: true, hotbar: [], ui: 'config:' + tab, settle: 0.8 });
}
if (set === 'bench') {
  add({ name: 'bench_m4_full', scene: 'day', hud: true, hotbar: [], cmds: ['bench 0 0 -2 north m4a1+acog,suppressor,extmag,m203,bayonet-m9 gunkit - - -'], waitMs: 800, ui: 'bench', settle: 1 });
  add({ name: 'bench_m4_nogl', scene: 'day', hud: true, cmds: ['bench 0 0 -2 north m4a1+reddot,suppressor,extmag,foregrip,bayonet-m9'], waitMs: 800, ui: 'bench', settle: 1 });
}
const re = filter ? new RegExp(filter) : null;
const list = { out: path.resolve(dir).split(path.sep).join('/'), width: +(process.env.MA_W || 1600), height: +(process.env.MA_H || 900), startDelay: 10, timeoutMinutes: 25,
  defaults: { scene: 'day', yaw: 180, pitch: 0, settle: 0.6, hud: true, cam: 'fp' }, shots: shots.filter((s) => !re || re.test(s.name)) };
fs.mkdirSync(path.dirname(path.resolve(outFile)), { recursive: true });
fs.writeFileSync(outFile, JSON.stringify(list, null, 1));
console.log('wrote ' + list.shots.length + ' shots -> ' + outFile);
