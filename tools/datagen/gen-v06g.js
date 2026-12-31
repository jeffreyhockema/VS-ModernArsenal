// v0.6 "1915+" gun pack: data for the 8 new guns, their ammo texts, trader stock and gun recipes (phase 2a).
// Required by tools/datagen/gen.js (hooks marked "v06g-gunpack"), tools/datagen/gen-rusted.js and tools/datagen/gen-v06g-guide.js.
// Source of the numbers: tools/datagen/v06g-guns-proposal.json and v06g-ammo-proposal.json (phase 1, with sources) plus the lead's
// phase-2 decisions (docs/reports/v06g-gunpack.md): S&W barrel 152 mm, Win 21 pattern 0.65 in/yd with a 28 in barrel, Marlin 39A = 1938.
// The action / reloadType strings (lever, break, revolver, enbloc) are the final ones; their mechanics are phase 2b, see the report.
'use strict';
const fs = require('fs');
const path = require('path');
const GP = require('./v06g-guns-proposal.json');
const AP = require('./v06g-ammo-proposal.json');

const V052 = require('./v052-guns.json');   // 0.520: guns added after the pack (the Lewis gun), same row format
const ALL = GP.guns.concat(V052.guns);
const IDS = ALL.map((g) => g.id);   // marlin39a win21 sw27 model70 marlin336 thompson garand bar (GUNS rows 16-23), 0.520: lewis smle, 0.600 pre.1: ppsh mp40 mosin svd

// per-gun overrides of the phase-1 proposal (the lead's decisions)
const OVERRIDE = {
  // v06g-mech: the break-open and revolver reloads are staged (Shared/GunActions.cs ReloadStages): open, [eject], `reload` seconds PER
  // ROUND, close. Win 21: 0.5 open + 2 x 0.6 + 0.4 close = 2.1 s for both barrels (1.5 s for one). S&W: 0.45 open + 0.6 eject +
  // 6 x 0.5 + 0.4 close = 4.45 s from empty (a practised shooter without a speedloader: 4-6 s). Model 70: 0.35 bolt open + 5 x 0.75 +
  // 0.4 close = 4.5 s. The proposal's per-round values stand.
  win21: { reload: 0.6 },
  marlin39a: { soundRange: 48 },   // v051 sound: the quietest unsuppressed gun carried a larger soundRange (56) than the M1911 (48); v051-loud: 40 -> 48 (pistols 64)
  sw27: { barrelMm: 152, reload: 0.5, soundRange: 80 },   // barrel 152 mm = 6 in, the common hunting length (the proposal had 5 in); v051-loud: soundRange 64 -> 80 (pistols 64)
};
const rows = ALL.map((g) => ({ ...g, ...(OVERRIDE[g.id] || {}) }));
const by = Object.fromEntries(rows.map((g) => [g.id, g]));

// [id, name, cat, caliber, dmg, pellets, rpm, modes, action, cycle, mag, reload, rtype, hip, ads, recP, recY, falloffStart, range, zoom, durability, headshot, reliability]
const GUNS = rows.map((g) => [g.id, g.name, g.cat, g.caliber, g.dmg, g.pellets, g.rpm, g.modes, g.action, g.cycle, g.mag, g.reload, g.rtype, g.hip, g.ads,
  g.recP, g.recY, g.fall, g.range, g.zoom, g.dur, g.hs, g.reliab]);

const BARREL_MM = Object.fromEntries(rows.map((g) => [g.id, g.barrelMm]));
const NOISE = Object.fromEntries(rows.filter((g) => g.noiseRadius).map((g) => [g.id, g.noiseRadius]));
const SOUND_RANGE = Object.fromEntries(rows.filter((g) => g.soundRange).map((g) => [g.id, g.soundRange]));
const PATTERN_IN_PER_YD = Object.fromEntries(rows.filter((g) => g.patternInPerYd).map((g) => [g.id, g.patternInPerYd]));
const SLOTS = Object.fromEntries(rows.map((g) => [g.id, g.attachmentSlots]));
const HELD = Object.fromEntries(rows.filter((g) => g.heldMoveSpeedMult).map((g) => [g.id, g.heldMoveSpeedMult]));
const DESC = Object.fromEntries(rows.map((g) => [g.id, g.description]));

// new gun category (gen.js CAT shape); the matching C# default is in Shared/FirearmProps.cs ApplyCategoryDefaults
const CAT = { hunting: { slots: ['optic'], adsMove: 0.65, adsTime: 0.27, noise: 40, held: 1.0, fire: 'suppressed-rifle', reload: 'reload-rifle', anim: 'holdbothhandslarge' } };
const CAT_NAME = { hunting: 'Hunting Rifle' };
// attachments that accept the new category (gen.js ATT lists); the Model 70 and the 336 take the 8x scope
const ATT_HUNTING = ['scope', 'reddot', 'suppressor'];

// recipes (existing parts only). letters: B short barrel, L long barrel, H heavy barrel, r small receiver, R large receiver, M mechanism,
// S stock, G grip. null = stock / grip part. Iron-tier guns also accept steel parts (partAny in gen.js); steel guns take steel parts only.
const GUNREC = {
  marlin39a: ['LrS,_MG', 'iron', { L: 'barrellong', r: 'receiversmall', S: null, M: 'mechanism', G: null }],
  // the Model 21 is a big boxlock frame: the large receiver (iron or steel) also gives the iron large receiver a use again after the AK-47 moved to steel
  win21:     ['LLR,GMS', 'iron', { L: 'barrellong', R: 'receiverlarge', G: null, M: 'mechanism', S: null }],
  sw27:      ['BrM,_GM', 'iron', { B: 'barrelshort', r: 'receiversmall', M: 'mechanism', G: null }],
  model70:   ['LRS,GM_', 'steel', { L: 'barrellong', R: 'receiverlarge', S: null, G: null, M: 'mechanism' }],
  marlin336: ['LrS,GM_', 'steel', { L: 'barrellong', r: 'receiversmall', S: null, G: null, M: 'mechanism' }],
  thompson:  ['BrS,GMG', 'steel', { B: 'barrelshort', r: 'receiversmall', S: null, G: null, M: 'mechanism' }],
  garand:    ['LRS,RMG', 'steel', { L: 'barrellong', R: 'receiverlarge', S: null, M: 'mechanism', G: null }],
  bar:       ['LHS,RMG,_MT', 'steel', { L: 'barrellong', H: 'barrelheavy', S: null, R: 'receiverlarge', M: 'mechanism', G: null, T: 'PLATE1' }],
  // 0.520 Lewis: two heavy barrels (the barrel and its radiator casing), two large receivers like the M249
  lewis:     ['HHS,RMG,_RT', 'steel', { H: 'barrelheavy', S: null, R: 'receiverlarge', M: 'mechanism', G: null, T: 'PLATE1' }],
  // 0.520 SMLE: like the Model 70 plus a second stock part for the full-length fore-end and handguards to the nose cap
  smle:      ['LRS,GMS', 'steel', { L: 'barrellong', R: 'receiverlarge', S: null, G: null, M: 'mechanism' }],
  // 0.600.0-pre.1 PPSh-41: stamped receiver and barrel jacket (short barrel, small receiver), mechanism, and two stock parts: the birch stock is also
  // the grip; two steel plates in the free cell T: sustained DPS 48.9 at 10 m, the 43+ band of the full-auto plate rule (v052-guns.json balance)
  ppsh:      ['BrS,TMS', 'steel', { B: 'barrelshort', r: 'receiversmall', S: null, M: 'mechanism', T: 'PLATE2' }],
  // v053-mp40 MP40: the submachine-gun parts of the MP5 / UMP45 / Thompson in a layout of its own (the grip ahead of the mechanism), plus one
  // steel plate in the free cell T (v053 balance rule: 5.1 damage x 500 rpm = 42.2 DPS at 10 m, inside the 38-43 band of full-auto guns)
  mp40:      ['BrS,MGT', 'steel', { B: 'barrelshort', r: 'receiversmall', S: null, M: 'mechanism', G: null, T: 'PLATE1' }],
  // 0.600 pre.1 (v053-54r) Mosin M91/30: two stock parts and a plank (the full-length stock and the upper handguard); no pistol grip
  mosin:     ['LRS,SMP', 'steel', { L: 'barrellong', R: 'receiverlarge', S: null, M: 'mechanism', P: 'PLANK' }],
  // 0.600 pre.1 (v053-54r) SVD: the PSO-1 needs a lens (like the M40A3), the skeleton stock and its pistol-grip line
  svd:       ['LRS,NMG', 'steel', { L: 'barrellong', R: 'receiverlarge', S: null, N: 'LENS', M: 'mechanism', G: null }],
  // 0.600 pre.1 (v053-mauser) Kar98k: the same parts as the SMLE (full-length wood: two stock parts), its own layout (gen.js refuses duplicate layouts)
  kar98k:    ['LRS,SMG', 'steel', { L: 'barrellong', R: 'receiverlarge', S: null, G: null, M: 'mechanism' }],
  // v0.700 TT-33: the parts of the M1911A1 (short barrel, small receiver, mechanism, grip) in a layout of its own; iron or steel
  tt33:      ['BMr,__G', 'iron', { B: 'barrelshort', r: 'receiversmall', M: 'mechanism', G: null }],
  // v0.700 MG 42: two heavy barrels (the barrel and its jacket), two large receivers (receiver and feed) and, for 49 sustained DPS at 10 m
  // (the 43+ band of the full-auto plate rule), two steel plates
  mg42:      ['HHS,RMG,TR_', 'steel', { H: 'barrelheavy', S: null, R: 'receiverlarge', M: 'mechanism', G: null, T: 'PLATE2' }],
};

// per-gun sound names (the files exist: sounds/weapon/*). `reload` = the sound the server plays to other players at a reload / per loaded round.
const SOUNDS = {
  marlin39a: { reload: 'round-insert', cycle: 'lever-cycle' },
  marlin336: { reload: 'round-insert', cycle: 'lever-cycle' },
  model70: { reload: 'round-insert' },                    // cycle = bolt-cycle (gen.js: action bolt)
  win21: { reload: 'break-open' },
  sw27: { reload: 'revolver-open' },
  thompson: { reload: 'thompson-magin' },
  garand: { reload: 'enbloc-insert' },
  lewis: { reload: 'reload-lewis' },                      // 0.520: pan off, pan on, cocking handle
  mosin: { reload: 'smle-charger' },                     // 0.600 pre.1: a 5-round stripper clip thumbed into the magazine (the SMLE charger sound; cycle = bolt-cycle)
  svd: { reload: 'reload-rifle' },                        // 0.600 pre.1: magazine out, magazine in, charging handle (not the sniper default with a bolt)
  smle: { reload: 'smle-charger' },                       // 0.520: a 5-round charger stripped into the magazine (cycle = bolt-cycle, gen.js: action bolt)
  ppsh: { reload: 'ppsh-drumin' },                        // 0.600 pre.1: the drum pushed home (cycle: none, open bolt)
  kar98k: { reload: 'smle-charger' },                     // 0.600 pre.1 (v053-mauser): a 5-round stripper clip thumbed into the magazine: the same clip-and-rounds sound as the SMLE charger
  bar: { reload: 'reload-bar' },                          // v051 sound: a magazine rifle, not the LMG belt chain (was reload-lmg, the category default)
  sawnoff: { reload: 'break-open' },                      // v0.700: as the Winchester 21 (the TT-33 and the MG 42 use their category's sounds)
};

/** gen.js hook: per-gun attributes that the shared gun loop does not know about (called with the finished firearm attribute block). */
function patchGun(id, fa, cat) {
  if (!by[id]) return;
  if (SOUND_RANGE[id]) fa.soundRange = SOUND_RANGE[id];
  if (HELD[id]) fa.heldMoveSpeedMult = HELD[id];
  if (id === 'win21') fa.sawOff = 'modernarsenal:gun-sawnoff';   // v0.700: the gun a saw makes of it at the Gunsmith Bench (Gunsmith/SawOff.cs)
  if (id === 'sawnoff') { fa.fitsHolster = true; fa.adsTime = 0.15; fa.adsMoveSpeedMult = 0.8; }   // v0.700: carried and raised like a pistol
  fa.attachmentSlots = require('./gen-v06-bayonet.js').slotsFor(id, SLOTS[id].slice());   // 0.600 pre.1 (v053-mauser): + the bayonet slot of the SMLE and the Kar98k (BAYONET_OF)
  const s = SOUNDS[id] || {};
  if (s.reload) fa.sounds.reload = `modernarsenal:sounds/weapon/${s.reload}`;
  if (s.cycle) fa.sounds.cycle = `modernarsenal:sounds/weapon/${s.cycle}`;
  if (id === 'marlin39a') fa.sounds.fireSuppressed = 'modernarsenal:sounds/weapon/suppressed-pistol';   // a suppressed .22 carbine: the quiet pistol report
}

// ---------------------------------------------------------------- ammo texts (names and descriptions of the new loads)
const AMMO_TEXT = Object.fromEntries(Object.entries(AP.loads).map(([code, e]) => [code, { name: e.name, desc: e.description }]));
for (const [code, e] of Object.entries(V052.ammo || {})) AMMO_TEXT[code] = { name: e.name, desc: e.description };   // 0.520: the .303 British loads

// ---------------------------------------------------------------- traders (patches/traders.json is rewritten by run(): hand-kept base rows stay, v0.6 gun pack rows are replaced)
const FILE = (t) => `game:config/tradelists/trader-${t}.json`;
const entry = (side, trader, code, stacksize, stock, price) => ({
  op: 'add', path: `/${side}/list/-`,
  value: { code: `modernarsenal:${code}`, type: 'item', stacksize, stock, price },
  file: FILE(trader), side: 'Server', dependsOn: [{ modid: 'survival' }],
});
const TRADER_ROWS = [];
for (const [code, e] of Object.entries(AP.loads)) if (e.trader && e.trader.sell) TRADER_ROWS.push(entry('selling', 'survivalgoods', code, e.trader.sell.stacksize, e.trader.sell.stock, e.trader.sell.price));
TRADER_ROWS.push(
  entry('selling', 'survivalgoods', 'gun-marlin39a', 1, { avg: 1, var: 0.5 }, { avg: 25, var: 6 }),   // next to gun-m1911 (35); 0.600.0-pre.1: prices up about 15 %
  entry('selling', 'survivalgoods', 'gun-win21', 1, { avg: 1, var: 0.5 }, { avg: 44, var: 9 }),
  entry('buying', 'commodities', 'casing-3006', 32, { avg: 32, var: 8 }, { avg: 1, var: 0.25 }),
  entry('buying', 'commodities', 'casing-357', 32, { avg: 32, var: 8 }, { avg: 1, var: 0.25 }),
  entry('buying', 'commodities', 'casing-303', 32, { avg: 32, var: 8 }, { avg: 1, var: 0.25 }),   // 0.520: .303 brass, like the .30-06 (the rounds are not sold: war-surplus finds and handloads only)
  entry('buying', 'commodities', 'casing-762x25', 32, { avg: 32, var: 8 }, { avg: 1, var: 0.25 }),   // 0.600 pre.1: 7.62x25 brass, like the .357 (the rounds are not sold: war-surplus finds and handloads only)
  entry('buying', 'commodities', 'casing-762x54r', 32, { avg: 32, var: 8 }, { avg: 1, var: 0.25 }),   // 0.600 pre.1: 7.62x54mmR brass, like the .303
  entry('buying', 'commodities', 'casing-792x57', 32, { avg: 32, var: 8 }, { avg: 1, var: 0.25 }),   // 0.600 pre.1: 7.92x57mm Mauser brass, like the .303 (the rounds are not sold)
);
const TRADE_CODES = new Set(TRADER_ROWS.map((r) => r.value.code));
const GUN_CODES = new Set(IDS.map((i) => `modernarsenal:gun-${i}`));

function run(ROOT) {
  const f = path.join(ROOT, 'patches', 'traders.json');
  const base = JSON.parse(fs.readFileSync(f, 'utf8')).filter((r) => !TRADE_CODES.has(r.value.code));
  fs.writeFileSync(f, JSON.stringify(base.concat(TRADER_ROWS), null, '\t') + '\n');
  return { rows: TRADER_ROWS.length };
}

module.exports = { IDS, GUNS, BARREL_MM, NOISE, SOUND_RANGE, PATTERN_IN_PER_YD, SLOTS, HELD, DESC, CAT, CAT_NAME, ATT_HUNTING, GUNREC, SOUNDS, patchGun, AMMO_TEXT, TRADER_ROWS, GUN_CODES, run, rows, by };
