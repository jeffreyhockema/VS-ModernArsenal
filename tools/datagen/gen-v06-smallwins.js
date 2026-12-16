#!/usr/bin/env node
'use strict';
// v0.6 "small wins" generator (run after gen.js: it reads the generated gun items, loads.json and lang/en.json):
//   config/bosses.json                              boss creature code patterns, read by src/Shared/BossRules.cs (server option BossDamageMult)
//   tools/datagen/creature-hp.json                  snapshot of the reference creatures' HP read from the vanilla entity JSON
//                                                   (refreshed whenever the game install is present, used when it is not)
//   config/handbook/27-modernarsenal-shotstokill.json   handbook page 27 "Shots to kill" (generated, never typed)
//   docs/lang-keys-v06-smallwins.json               the page's title and text (merge-lang.js merges it)
// The table: for every gun with the standard load of its caliber, the number of body hits and head hits that kill each reference
// creature at 10 / 50 / 100 m in realistic ballistics mode, with vanilla armour ignored, every projectile hitting, server defaults.
// The damage chain mirrors the C# (Shared/Ballistics.cs MuzzleDamageScale, ShotBallistics.Damage, ServerBallistics.OnEntity):
//     per projectile = gun damage x DamageScale x (E(range) / E_muzzle)^0.6 [x headshotMult for a head hit]
//     DamageScale    = 1 for the standard load of a bullet gun (energy factor of E_ref against itself) x construction multiplier,
//                      shotguns: gun pellets x E_projectile / (E_pellet_std x std pellets) x construction multiplier
// The flight (velocity at range) comes from tools/datagen/ballistics-solver.js, the same point-mass physics as the game.
// Usage: node tools/datagen/gen-v06-smallwins.js [--analysis] [--no-merge]    (--analysis prints the boss / balance tables for the report)
const fs = require('fs'), path = require('path');
const SOLVER = require('./ballistics-solver.js');

const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const VANILLA = process.env.VS_ASSETS || 'G:/Games/Vintagestory/assets/survival/entities';
const D = 'modernarsenal';
const readJ = (p) => JSON.parse(fs.readFileSync(p, 'utf8'));
const writeJ = (p, o) => { fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, JSON.stringify(o, null, '\t') + '\n'); };
const vanillaJ = (p) => { const t = fs.readFileSync(p, 'utf8'); try { return JSON.parse(t); } catch { return (0, eval)('(' + t + ')'); } };   // vanilla files are JSON5-ish

// ---------------------------------------------------------------- constants that mirror the C#
const DAMAGE_EXPONENT = 0.6;            // Shared.Ballistics.DamageExponent
const MIN_SPEED = 45, MIN_ENERGY = 3;   // Flight.MinSpeed / MinEnergy: a slower or weaker projectile ends the flight
const MIN_ENERGY_PELLET = 8;            // v06r-gorebal: Flight.RepresentativePelletMinEnergy (birdshot pellets stop at ~80 m)
const CONSTRUCTION = { hp: 1.25, sp: 1.15, match: 1.1, inc: 1.1, ap: 0.85, apinc: 0.95, slug: 0.7 };   // v06g-gunpack: sp (soft point, the .30-06 hunting load)   // Ballistics.ConstructionMult (default 1)
const RANGES = [10, 50, 100];
const PLAYER_BOX_X = 0.6;               // m, hitbox width of the player
// Target discs a shotgun pattern must land in (bullets are assumed to hit): torso radius = 0.4 x hitbox width (min 0.25 m), head = 0.12 m x hitbox/0.6 (1..3)
const bodyR = (w) => Math.max(0.25, 0.4 * w), headR = (w) => 0.12 * Math.max(1, Math.min(3, w / 0.6));
const BOSS_DAMAGE_MULT = 0.17;          // ArsenalConfig.BossDamageMult default (0.5 before 0.520.0-pre.4, 0.17 since)
const PLAYER_HP = 15;                   // survival default (the vanilla player's maxhealth)

// Extra rare-storm bosses (mobextraspawns.json rareSpawns, groupCode "boss") that carry no boss tag in their entity JSON.
const EXTRA_BOSSES = ['drifter-double-headed', 'shiver-deepsplit'];

// ---------------------------------------------------------------- creature HP from the vanilla entity JSON
const wildMatch = (pat, s) => new RegExp('^' + pat.split('*').map((x) => x.replace(/[.+?^${}()|[\]\\]/g, '\\$&')).join('.*') + '$').test(s);
function byType(map, code) { for (const k of Object.keys(map)) if (wildMatch(k, code)) return map[k]; return undefined; }
function hpOf(file, code) {
  const j = vanillaJ(path.join(VANILLA, file));
  for (const b of (j.server && j.server.behaviors) || []) {
    if (b.code !== 'health') continue;
    const m = b.maxhealthByType ? byType(b.maxhealthByType, code) : b.maxhealth;
    if (m !== undefined) return m;
    const c = b.currenthealthByType ? byType(b.currenthealthByType, code) : b.currenthealth;
    if (c !== undefined) return c;
  }
  throw new Error('no health for ' + code + ' in ' + file);
}
const SNAP = path.join(__dirname, 'creature-hp.json');
const REFS = [   // [key, label, file, entity code]
  ['wolf', 'wolf', 'animal/mammal/wolf-adult.json', 'wolf-eurasian-adult-male'],
  ['bear', 'bear (polar, the toughest)', 'animal/mammal/bear-adult.json', 'bear-polar-adult-male'],
  ['drifter', 'drifter', 'lore/drifter.json', 'drifter-normal'],
  ['deep', 'deep drifter', 'lore/drifter.json', 'drifter-deep'],
  ['tainted', 'tainted drifter', 'lore/drifter.json', 'drifter-tainted'],
  ['corrupt', 'corrupt drifter', 'lore/drifter.json', 'drifter-corrupt'],
  ['nightmare', 'nightmare drifter', 'lore/drifter.json', 'drifter-nightmare'],
  ['player', 'player', null, null],
  ['eidolon', 'Eidolon', 'lore/boss/eidolon-immobilized.json', 'eidolon-immobilized', true],
  ['erel', 'Erel', 'lore/boss/erel.json', 'erel-pristine', true],
  ['dhead', 'double-headed drifter (storm boss)', 'lore/drifter.json', 'drifter-double-headed', true],
  ['deepsplit', 'deepsplit shiver (storm boss)', 'lore/shiver.json', 'shiver-deepsplit', true],
];
function boxX(file, code) {
  const j = vanillaJ(path.join(VANILLA, file));
  // v06r-gorebal BAL-3: the mod's hit test reads entity.SelectionBox (EntityHitTest), so the SELECTION box width comes first (vanilla bear-adult.json has
  // selectionBoxSizeByType and no hitbox keys: polar bear x 2.1); the hitbox is the fallback. VS reads these keys case-insensitively (deer: hitBoxSizeByType).
  const key = (name) => Object.keys(j).find((k) => k.toLowerCase() === name.toLowerCase());
  const sized = (name) => { const k = key(name + 'ByType'), v = k ? byType(j[k], code) : (key(name) ? j[key(name)] : undefined); return v && v.x ? v.x : 0; };
  return sized('selectionBoxSize') || sized('hitboxSize') || 0.6;
}
function loadCreatures() {
  let hp = {}, box = {}, scanned = null;
  if (fs.existsSync(VANILLA)) {
    for (const [key, , file, code] of REFS) if (file) { hp[key] = hpOf(file, code); box[key] = boxX(file, code); }
    hp.player = PLAYER_HP; box.player = PLAYER_BOX_X;
    // every entity file that declares the boss tag or a boss behaviour (to prove the pattern list is complete)
    scanned = [];
    const walk = (d) => { for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); if (e.isDirectory()) walk(p); else if (e.name.endsWith('.json')) { const t = fs.readFileSync(p, 'utf8'); if (/tags:\s*\[[^\]]*"boss"/.test(t) || /code:\s*"boss[A-Za-z]*"/.test(t)) scanned.push(path.relative(VANILLA, p).replace(/\\/g, '/')); } } };
    walk(VANILLA);
    writeJ(SNAP, { note: 'HP of the reference creatures, read from the vanilla survival entity JSON by gen-v06-smallwins.js; used when the game install is absent', bossFiles: scanned, hp, box });
  } else {
    const s = readJ(SNAP); hp = s.hp; box = s.box; scanned = s.bossFiles;
  }
  return { hp, box, scanned };
}

// ---------------------------------------------------------------- gun / load data
function loadGuns() {
  const loads = readJ(path.join(MOD, 'config', 'ballistics', 'loads.json'));
  const en = readJ(path.join(MOD, 'lang', 'en.json'));
  const guns = fs.readdirSync(path.join(MOD, 'itemtypes', 'gun')).filter((f) => f.endsWith('.json')).sort().map((f) => {
    const o = readJ(path.join(MOD, 'itemtypes', 'gun', f)), a = o.attributes.firearm;
    return { id: o.code.replace(/^gun-/, ''), code: o.code, name: en['item-' + o.code] || o.code, cal: a.caliber, dmg: a.damage, pellets: a.pellets || 1, hs: a.headshotMult,
      barrel: a.barrelMm || 0, pattern: a.patternInPerYd || 0, rpm: a.rpm, mag: a.magSize, launcher: !!a.projectile || a.category === 'launcher', cat: a.category };   // v06-integration: the M79 (category launcher, projectile on its ammo) is a launcher too
  });
  return { loads, guns, en };
}
const isShot = (l) => l.pellets > 1 && l.pelletGr > 0 && l.pelletDiameterMm > 0 && l.pelletBc > 0;
const projKg = (l) => (isShot(l) ? l.pelletGr : l.bulletGr) * 0.00006479891;
const energy = (l, v) => 0.5 * projKg(l) * v * v;
function muzzleV(gun, l) {
  let v = l.refVelocity;
  if (gun.barrel > 0 && l.refBarrelMm > 0) v += l.velPerMm * (gun.barrel - l.refBarrelMm);
  return Math.max(l.refVelocity * 0.6, Math.min(l.refVelocity * 1.4, v));
}

// Damage of ONE projectile of `gun` with load `l`, per range; null when the projectile has ended by then.
function perProjectile(gun, l, std, loads) {
  const v0 = Math.fround(muzzleV(gun, l)), eMuz = energy(l, v0);
  const eStd = energy(std, muzzleV(gun, std));
  let scale;
  if (isShot(std)) scale = (gun.pellets * energy(l, v0)) / (eStd * Math.max(1, std.pellets));
  else scale = Math.min(1.25, Math.pow(eMuz / eStd, DAMAGE_EXPONENT));
  scale *= CONSTRUCTION[l.construction] || 1;
  const shot = isShot(l);
  const r = SOLVER.fly({ bc: shot ? l.pelletBc : l.bc, model: shot ? l.pelletDragModel : l.dragModel, v0, ranges: RANGES });
  return RANGES.map((range) => {
    const s = r.find((x) => x.range === range);
    if (!s) return null;
    const e = energy(l, s.v);
    if (s.v < MIN_SPEED || e < (l.realPellets ? MIN_ENERGY_PELLET : MIN_ENERGY)) return null;
    return { range, v: s.v, e, dmg: gun.dmg * scale * (e >= eMuz ? 1 : Math.pow(e / eMuz, DAMAGE_EXPONENT)) };
  });
}

// Expected projectiles landing on a disc of radius `rad` at `range` (shotgun pattern: uniform over the pattern disc, a little pessimistic
// as real patterns are centre-heavy); bullets always count 1.
function hitsOn(gun, l, range, rad) {
  if (!isShot(l)) return 1;
  const half = Math.atan((gun.pattern * 0.0254 / 0.9144) * 0.5);   // ShotPattern.HalfAngleDeg for the standard (1x) pattern
  const rp = range * Math.tan(half);
  return l.pellets * Math.min(1, rp <= 0 ? 1 : (rad * rad) / (rp * rp));
}

function table() {
  const { loads, guns, en } = loadGuns();
  const { hp, box, scanned } = loadCreatures();
  const rows = [];
  for (const g of guns) {
    if (g.launcher || !loads.calibers[g.cal]) continue;   // launchers (RPG-7, M79) and calibers without a ballistic load: blast weapons, not in this table
    const std = loads.loads[loads.calibers[g.cal].standardLoad];
    const per = perProjectile(g, std, std, loads);
    const cells = {};
    for (const [key, , , , boss] of REFS) {
      const mult = boss ? BOSS_DAMAGE_MULT : 1;
      cells[key] = RANGES.map((range, i) => {
        const p = per[i];
        if (!p) return null;
        const bodyHits = hitsOn(g, std, range, bodyR(box[key])), headHits = hitsOn(g, std, range, headR(box[key]));
        const body = p.dmg * mult * bodyHits, head = p.dmg * mult * g.hs * headHits;
        const need = (dmg) => (dmg > 1e-9 ? Math.ceil(hp[key] / dmg - 1e-9) : null);
        return { body: need(body), head: need(head), bodyDmg: body, headDmg: head };
      });
    }
    rows.push({ gun: g, std, per, cells });
  }
  return { rows, hp, box, scanned, en, loads };
}

// ---------------------------------------------------------------- outputs
const num = (n) => (n == null ? '-' : n > 999 ? '999+' : String(n));
const calName = { '556': '5.56x45', '9mm': '9mm', '45acp': '.45 ACP', '50ae': '.50 AE', '762x39': '7.62x39', '762x51': '7.62x51', '12ga': '12 gauge', '50bmg': '.50 BMG',
  '22lr': '.22 LR', '3030': '.30-30', '3006': '.30-06', '357': '.357 Magnum', '303': '.303 British', '762x25': '7.62x25 Tokarev', '762x54r': '7.62x54mmR', '792x57': '7.92x57mm Mauser' };   // v06g-gunpack; 0.520; 0.520 pre.4
const fmt = (x) => (Math.round(x * 10) / 10).toString();

function page(t) {
  const BR = '<br>';
  const rows = t.rows;
  let s = '<strong>How many hits does it take?</strong>' + BR +
    'Standard load of each gun, hits to kill at 10, 50 and 100 m: <strong>body / head</strong>. Realistic ballistics, vanilla armor ignored, every bullet hits, server defaults. Shotgun patterns count the pellets that land in a torso (40 % of the creature width) or head (12 cm radius for a human-sized head, larger on bigger creatures), so a shotgun gets worse fast with range. Damage falls with the bullet energy, so the 100 m column is the long-range cost of a small round. A dash means the bullet is spent before that range.' + BR + BR +
    '<strong>Targets, in the order of the numbers</strong>' + BR +
    REFS.map(([k, label]) => `${label} (${t.hp[k]} HP)`).join(', ') + '.' + BR + BR +
    'Everything from the Eidolon onwards is a boss. The server setting <strong>BossDamageMult</strong> scales all Modern Arsenal damage (guns, grenades, rockets) to bosses; this table uses its default, 0.17 (about a sixth of the damage), so at 1 a boss needs about a sixth of the hits shown. A boss may have no head zone, then the head number does not apply.' + BR + BR;
  for (const r of rows) {
    s += `<strong><a href="handbook://item-${D}:${r.gun.code}">${r.gun.name}</a></strong> (${calName[r.gun.cal] || r.gun.cal}, ${fmt(r.gun.dmg)} damage` + (r.gun.pellets > 1 ? ` x ${r.std.pellets} pellets` : '') + `, headshot x${fmt(r.gun.hs)})` + BR;
    RANGES.forEach((range, i) => {
      s += `${range} m: ` + REFS.map(([k]) => { const c = r.cells[k][i]; return c ? `${num(c.body)}/${num(c.head)}` : '-'; }).join(', ') + BR;
    });
    s += BR;
  }
  s += '<strong>Notes</strong>' + BR +
    'Hits are whole bullets from one gun with no attachments and the standard load: armor-piercing, hollow-point, match and buck-4 rounds change the numbers (see the ammunition page). A bullet that passes through one target keeps its remaining energy for the next. These figures are generated from the game data, so they follow any change to the guns or loads. Server owners can scale everything with GlobalDamageMult, PlayerDamageMult and BossDamageMult.' + BR + BR +
    'See also: <a href="handbook://modernarsenal-ballistics">Ballistics and loads</a>, <a href="handbook://modernarsenal-ammo">Ammunition and armor</a>, <a href="handbook://modernarsenal-server">Server settings</a>.' + BR + BR;
  return s;
}

function analysis(t) {
  const out = [];
  out.push('HP: ' + REFS.map(([k]) => k + '=' + t.hp[k]).join(' '));
  out.push('boss-tagged vanilla files: ' + t.scanned.join(', '));
  for (const r of t.rows) {
    const mags = (key, range) => {
      const c = r.cells[key][range]; if (!c || !c.body) return '-';
      return `${c.body} hits (${(c.body / r.gun.mag).toFixed(1)} mags, ${(c.body * 60 / r.gun.rpm).toFixed(0)} s)`;
    };
    out.push(`${r.gun.id.padEnd(8)} dmg/proj@10/50/100: ${r.per.map((p) => (p ? p.dmg.toFixed(2) : '-')).join(' ')}  eidolon: ${mags('eidolon', 0)} | ${mags('eidolon', 2)}  erel@50: ${mags('erel', 1)}  polar bear: ${num(r.cells.bear[0].body)}/${num(r.cells.bear[0].head)} @10, ${r.cells.bear[2] ? num(r.cells.bear[2].body) + '/' + num(r.cells.bear[2].head) : '-'} @100  wolf@10 ${num(r.cells.wolf[0].body)}/${num(r.cells.wolf[0].head)}`);
  }
  return out.join('\n');
}

function bosses(t) {
  // boss code patterns: the files the scan found (their entity code roots) plus the storm bosses
  const roots = t.scanned.map((f) => path.basename(f, '.json').replace(/-immobilized$/, '')).map((c) => c + '-*');
  const patterns = [...new Set([...roots, ...EXTRA_BOSSES])];
  return { _note: 'Creature code patterns (path part, * wildcard) that BossDamageMult applies to. Generated by tools/datagen/gen-v06-smallwins.js from the vanilla boss-tagged entities plus the rare-storm boss variants.', patterns };
}

function run() {
  const t = table();
  writeJ(path.join(MOD, 'config', 'bosses.json'), bosses(t));
  const L = {
    'handbook-shotstokill-title': 'Modern Arsenal 27: Shots to kill',
    'handbook-shotstokill-text': page(t),
  };
  writeJ(path.join(MOD, 'config', 'handbook', '27-modernarsenal-shotstokill.json'),
    { pageCode: 'modernarsenal-shotstokill', title: `${D}:handbook-shotstokill-title`, text: `${D}:handbook-shotstokill-text` });
  // the lang file is shared with other v0.6 additions of this stream: keep keys that are not ours
  const langFile = path.join(ROOT, 'docs', 'lang-keys-v06-smallwins.json');
  let prev = {}; try { prev = readJ(langFile); } catch { /* new */ }
  writeJ(langFile, Object.assign(prev, L));
  // v06r-integration: merge-lang never changes an existing key and this runs after gen.js, so a changed table reached en.json only on
  // the NEXT full run (the second run was not a fixed point). Refresh the page text in en.json directly, like gen-v06g-guide.js does (the title keeps lang-keys-guide.json's numbered override).
  { const enFile = path.join(MOD, 'lang', 'en.json'), EN = readJ(enFile);
    let changed = false;
    for (const k of ['handbook-shotstokill-text']) if (EN[k] !== L[k]) { EN[k] = L[k]; changed = true; }
    if (changed) writeJ(enFile, EN); }
  return t;
}
module.exports = { run, table, analysis, perProjectile, hitsOn, REFS, loadGuns, hpOf, VANILLA };   // v06g-gunpack: loadGuns, hpOf, VANILLA (the hunting guide page 21 reuses them)
if (require.main === module) {
  const t = run();
  console.log(`gen-v06-smallwins: ${t.rows.length} guns x ${REFS.length} creatures x ${RANGES.length} ranges, bosses.json, page 27`);
  if (process.argv.includes('--analysis')) console.log(analysis(t));
  if (!process.argv.includes('--no-merge')) require('child_process').execFileSync(process.execPath, [path.join(__dirname, 'merge-lang.js')], { stdio: 'inherit' });
}
