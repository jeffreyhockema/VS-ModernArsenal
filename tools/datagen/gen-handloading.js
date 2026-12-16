// Handloading (v0.4, real loads + case wear in 0.5, the ammunition chain in 0.510): spent cases, reloading components, tools, the case dies
// and every recipe that makes a cartridge.
//   itemtypes/handloading/{casing,hull,primer*,primingcompound,reloadingpress,bulletmould,crudepress,casedie,blackpowder}.json
//   recipes/grid/handloading/*.json, recipes/smithing/casedie-*.json
//   docs/lang-keys-handloading.json            (item names + descriptions of 0.4 / 0.5; merged by merge-lang.js)
//   docs/lang-keys-v051-ammo.json              (the keys that are NEW in 0.510: dies, crude press, black powder, .22 cases, black powder rounds)
// Called by tools/datagen/gen.js (run(ctx), after the ammo items); RELOAD / RELOAD_CRUDE / DRAW / RIMFIRE / STEEL / MELT / COMPONENTS are pure
// data, also read by gen-guide.js (the handbook page), tools/docs/gen-readme-tables.js and the unit tests (tests/ModernArsenal.Tests read the
// generated recipe JSON).
//
// Real data (tools/datagen/ballistics-data.js): every load has a powder charge in grains (1 blasting powder = 100 gr), a bullet made of
// lead + jacket + core metal (1 metal bit = 150 gr), a primer type, and a case that wears.
//
// 0.510 AMMUNITION CHAIN (docs/reports/v051-ammo.md). There is no grid recipe for a finished cartridge any more ("factory ammo" is gone):
//   1. a smithed CASE DIE per caliber (iron / meteoric iron / steel on the anvil) draws NEW cases from brass (DRAW): the batch follows the real
//      brass mass of the case (CASE_GR) at DRAW_EFF, so a .50 BMG case costs 14 times the brass of a 9mm case. New cases are once-fired tier
//      cases: the normal reload recipes take them. The .357 die also draws the shorter .38 Special case. 12 gauge hulls: brass bits for the head
//      and parchment for the tube.
//   2. every cartridge is case + primer + powder + bullet in a press: the iron Reloading Press (full batch, RELOAD) or the copper-age CRUDE PRESS
//      (5 rounds, 10 for pistol calibers, about 1 case in 10 crushed, 25 crafts; RELOAD_CRUDE). The crush loss is a deterministic expected yield (more cases in, see
//      crudeCases), not a random crafting hook.
//   3. the .22 LR is rimfire and never reloadable: the RIMFIRE DIE makes whole rounds (brass bits, priming compound, powder, lead; RIMFIRE).
//      Its spent case (casing-22lr, one tier) is recovered and melts down to brass.
//   4. steel-cased (Berdan) 7.62x39 is drawn and loaded in one go in the 7.62x39 die from an iron or steel ingot (STEEL).
//   5. BLACK POWDER (saltpeter + sulfur + charcoal) replaces blasting powder 1:1 in the 'bp' loads: -15 % velocity pistol (0.82 x damage), -30 % rifle (0.65 x), -10 % 12 gauge, smoky.
//   6. MELT: tired cases and .22 cases melt to brass in a crucible; never more brass than drawing them cost (MELT_EFF, checked below).
//
// CASE WEAR. A case is a stack of one of three wear-tier items: once-fired (`casing-<cal>`, the v0.4 code), worn (`-worn`), tired
// (`-tired`). A reload recipe takes cases of one tier and gives rounds with the stack attribute `casetier` = that tier (fresh ammo has
// none, so it keeps merging). Firing a round returns its case through Shared/Handloading.cs CaseWear.NextTier: tier 0 -> 1; tier t
// advances with probability 1/length(t), where the tier lengths come from maxReloads (so on average a case lasts maxReloads reloads);
// a tired case is scrapped with probability 1/length(3) per firing. Split chance at the press = 1 - yield: tiers lose 3..35 % of the cases.
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const AT = require('./ammo-types.js');
const BD = require('./ballistics-data.js');

const TIERS = [{ tier: 1, suffix: '', word: 'Once-fired', adj: 'once-fired' }, { tier: 2, suffix: '-worn', word: 'Worn', adj: 'worn' }, { tier: 3, suffix: '-tired', word: 'Tired', adj: 'tired' }];
// MUST match CaseWear.TierLengths in Handloading.cs (C#): lengths in reloads, summing to maxReloads
function tierLengths(m) {
  const r = (x) => Math.floor(x + 0.5);
  const l1 = Math.max(1, r(m * 0.3)), l2 = Math.max(1, r(m * 0.4));
  return [l1, l2, Math.max(1, m - l1 - l2)];
}
// cases per batch (a batch of reloads) by caliber: 30 small pistol, 20 rifle / large pistol, 10 for the shotgun and .50 BMG
const BATCH = Object.assign({ '9mm': 30, '45acp': 20, '50ae': 20, '556': 20, '762x39': 20, '762x51': 20, '12ga': 10, '50bmg': 10 }, BD.BATCH);   // v0.6: 3030 20, 3006 20, 357 30, 38spl 30
// reload row 3 (the bullet row) per load type; 'J' jacket bits, 'S' steel core bits, 'Z' sulfur, 'F' wad. Unique among the loads of a caliber.
// 0.510: 'bp' (black powder) uses the standard round's bullet row; its powder cell holds black powder, so the layout is still unique.
const ROW3 = { fmj: 'J__', hp: '_J_', sub: '__J', plusp: '__J', brass: 'J__', m193: '__J', match: 'JJ_', ap: 'JS_', inc: 'JZ_', tip: '_J_', '38spl': '___', bp: 'J__' };   // v0.6: tip, 38spl (plain lead: no jacket cell)
const ROW3_SHELL = { fmj: 'F__', buck4: '_F_', slug: '__F', inc: 'FZ_', bird: 'FF_', bp: 'F__' };   // v0.6: bird (two wad cells)
const casingOf = (key) => AT.CASING[key] || AT.CASING_BY_KEY[key];   // key = caliber, or a load's caseKey (v0.6)
const caseCode = (cal, tier) => casingOf(cal) + TIERS[tier - 1].suffix;
const CAL_NAME = { '9mm': '9mm', '45acp': '.45 ACP', '50ae': '.50 AE', '556': '5.56x45mm', '762x39': '7.62x39mm', '762x51': '7.62x51mm', '50bmg': '.50 BMG', '12ga': '12 gauge', '3030': '.30-30', '3006': '.30-06', '357': '.357 Magnum', '38spl': '.38 Special', '22lr': '.22 LR', '303': '.303 British', '762x25': '7.62x25mm Tokarev', '762x54r': '7.62x54mmR', '792x57': '7.92x57mm Mauser' };
const CASE_AMMO = { '38spl': 'ammo-357-38spl' };   // v0.6: the ammo item a case family reloads into (default ammo-<key>)
const CASING_CALS = Object.keys(AT.CASING).filter((c) => AT.CASING[c].startsWith('casing-')).concat(Object.keys(AT.CASING_BY_KEY));   // v0.6: + case families

const PRIMERS = {   // item code -> display name, recipe pattern (metal bit B, priming compound C), yield
  primer: { name: 'Small Pistol Primers', short: 'small pistol', yield: 16, pattern: 'BC', bit: ['copper', 'brass'] },
  'primer-smallrifle': { name: 'Small Rifle Primers', short: 'small rifle', yield: 16, pattern: 'BBC', bit: ['copper', 'brass'] },
  'primer-largepistol': { name: 'Large Pistol Primers', short: 'large pistol', yield: 12, pattern: 'BCC', bit: ['copper', 'brass'] },
  'primer-largerifle': { name: 'Large Rifle Primers', short: 'large rifle', yield: 12, pattern: 'BBC,_C_', bit: ['copper', 'brass'] },
  'primer-shotshell': { name: 'Shotshell Primers', short: 'shotshell', yield: 8, pattern: 'BC,_C', bit: ['brass'] },
  'primer-50bmg': { name: '.50 BMG Primers', short: '.50 BMG', yield: 6, pattern: 'BBC,CC_', bit: ['brass'] },
};
const PRIMER_WHY = {
  primer: 'The small pistol size: 9mm.',
  'primer-smallrifle': 'The small rifle size has a thicker cup than the pistol primer, for rifle pressures: 5.56x45mm.',
  'primer-largepistol': 'The large pistol size: .45 ACP and .50 AE.',
  'primer-largerifle': 'The large rifle size, with a thick cup and a bigger charge: 7.62x39mm and 7.62x51mm.',
  'primer-shotshell': 'The 209 shotshell primer, a brass cup with a big flash charge: 12 gauge.',
  'primer-50bmg': 'The .50 BMG primer, the biggest of all.',
};
const COMPONENTS = {
  primingcompound: { yield: 4, altYield: 2 },
  reloadingpress: { durability: 400 },
  bulletmould: { durability: 300 },
  // 0.510
  crudepress: { durability: 25, out: 5, outPistol: 10, crush: 0.10 },   // copper age: 5 rounds per craft (10 for pistol calibers), about 1 case in 10 crushed, about 25 crafts
  casedie: { durability: 300 },                          // like the bullet mould: 1 point per batch
  blackpowder: { yield: 4, saltpeter: 3, sulfur: 1, charcoal: 1 },
};
const POWDER = { blastingpowder: { code: 'blastingpowder', name: 'blasting powder' }, blackpowder: { code: 'modernarsenal:blackpowder', name: 'black powder' } };
const powderOf = (l) => (l.type === 'bp' ? POWDER.blackpowder : POWDER.blastingpowder);
// whole units, whichever of floor / ceil is closer to the real charge (at least 1)
const powderUnits = (outRounds, powderGr) => { const x = outRounds * powderGr / BD.GR_PER_POWDER; return Math.max(1, Math.abs(Math.floor(x) - x) <= Math.abs(Math.ceil(x) - x) ? Math.floor(x) : Math.ceil(x)); };
const bits = (outRounds, gr) => (gr > 0 ? Math.max(1, Math.ceil(outRounds * gr / BD.BIT_GR)) : 0);

// ---------------------------------------------------------------- 0.510 brass: case dies, melting
// Real mass of one new brass case in grains (typical published weights of new commercial / military brass, rounded; the 12 gauge figure is the
// brass head of a paper hull only). The game ingot is INGOT_GR = 3000 gr, 100 crucible units, so 1 unit = 30 gr of brass.
const CASE_GR = { '9mm': 60, '45acp': 90, '50ae': 165, '556': 95, '762x39': 110, '762x51': 170, '50bmg': 850, '3030': 120, '3006': 195, '357': 80, '38spl': 70, '22lr': 10, '12ga': 30, '303': 185, '762x25': 72, '762x54r': 190, '792x57': 190 };   // 0.520: .303 British about 180 to 190 gr; 0.520 pre.4: 7.62x25 estimate (no published weight found: a bottleneck case between the 9mm, 60, and the longer .357, 80); 7.92x57mm Mauser about 190 gr (like the .30-06)
const DRAW_EFF = 0.8;    // share of the brass that ends up in the drawn cases (the rest is blanking and trimming scrap)
const MELT_EFF = 0.9;    // share of a case's brass that comes back when it is melted (dross, burnt primer residue)
const MIN_DRAW = 10;     // a die batch draws at least this many cases: the .50 BMG die takes 4 ingots
const UNIT_GR = BD.INGOT_GR / 100;
const caseStack = (key) => ((AT.CAL[key] || AT.CAL[BD.CASES[key].parent])[1] >= 64 ? 64 : 32);   // v0.6: a case family sizes its stack like its parent caliber
const DIE_CALS = ['9mm', '45acp', '50ae', '556', '762x39', '762x51', '50bmg', '12ga', '22lr', '3030', '3006', '357', '303', '762x25', '762x54r', '792x57'];   // one die per caliber; the .357 die also draws .38 Special
const CASE_ORDER = ['9mm', '45acp', '50ae', '556', '762x39', '762x51', '50bmg', '3030', '3006', '357', '38spl', '303', '762x25', '762x54r', '792x57'].filter((k) => CASING_CALS.includes(k));   // display order (Object.keys puts '357' first)
if (CASE_ORDER.length !== CASING_CALS.length) throw new Error('CASE_ORDER misses a case family: ' + CASING_CALS.filter((k) => !CASE_ORDER.includes(k)));
const dieOf = (key) => `casedie-${key === '38spl' ? '357' : key}`;
// DRAW: brass ingots -> new once-fired-tier cases, per case family; 12 gauge: brass bits (heads) + parchment (tubes)
function draws() {
  const res = [];
  for (const k of CASE_ORDER) {
    const m = CASE_GR[k], per = BD.INGOT_GR * DRAW_EFF / m;
    let n = 1; while (Math.floor(n * per) < MIN_DRAW) n++;
    const out = Math.min(caseStack(k), Math.floor(n * per));
    res.push({ key: k, die: dieOf(k), casing: casingOf(k), brass: 'ingot-brass', n, out, units: n * 100, layout: k === '38spl' ? 'DB' : 'D,B' });
  }
  const hullBits = 2, hulls = Math.floor(hullBits * BD.BIT_GR * DRAW_EFF / CASE_GR['12ga']);
  res.push({ key: '12ga', die: dieOf('12ga'), casing: 'hull-12ga', brass: 'metalbit-brass', n: hullBits, out: hulls, units: hullBits * 5, paper: 1, layout: 'DB,P_' });
  return res;
}
const DRAW = draws();
// RIMFIRE: the .22 LR die makes whole rounds (the priming compound is spun into the rim, there is no primer); brass bits for the cases
const RIM = { brassBits: 5, compound: 3 };
RIM.out = Math.floor(RIM.brassBits * BD.BIT_GR * DRAW_EFF / CASE_GR['22lr']);   // 60
const RIM_ROW = { fmj: '', hp: 'J__', sub: '__W', bp: '' };   // hp: a copper plating bit; sub: a lead bullet lubed with fat (W)
function rimfire() {
  return BD.LOADS.filter((l) => l.rimfire).map((l) => ({
    key: l.code.replace(/^ammo-/, ''), load: l, ammo: l.code, type: l.type, out: RIM.out, brassBits: RIM.brassBits, compound: RIM.compound,
    powder: powderUnits(RIM.out, l.powder), powderItem: powderOf(l), leadBits: bits(RIM.out, l.comp[0]), jacketBits: l.type === 'hp' ? 1 : 0, fat: l.type === 'sub' ? 1 : 0,
    row3: RIM_ROW[l.type],
  }));
}
const RIMFIRE = rimfire();
// STEEL: steel-cased, Berdan-primed 7.62x39 (standard, AP, API): the 7.62x39 die draws a steel case from an iron or steel ingot and the round is
// loaded in the same craft (the case is never reloadable, so there is no case item). Same mass rule as brass.
function steel() {
  const out = Math.floor(BD.INGOT_GR * DRAW_EFF / CASE_GR['762x39']);
  return BD.LOADS.filter((l) => l.steelCase).map((l) => ({
    key: l.code.replace(/^ammo-/, ''), load: l, ammo: l.code, type: l.type, out, primer: BD.CALIBERS[l.cal].primer,
    powder: powderUnits(out, l.powder), leadBits: bits(out, l.comp[0]), jacketBits: bits(out, l.comp[1]), coreBits: ROW3[l.type].includes('S') ? bits(out, l.comp[2]) : 0,
    sulfur: l.type === 'inc' ? Math.max(1, Math.ceil(out / 6)) : 0, row3: ROW3[l.type],
  }));
}
const STEEL = steel();
// MELT: tired cases and spent .22 cases melt to brass in a crucible (combustibleProps like vanilla metal bits). smeltedRatio = cases per ingot.
function melts() {
  const res = [];
  for (const k of CASE_ORDER.concat(['22lr'])) {
    const ratio = Math.ceil(BD.INGOT_GR / (MELT_EFF * CASE_GR[k]));
    const d = k === '22lr' ? { units: RIM.brassBits * 5, out: RIM.out } : DRAW.find((x) => x.key === k);
    res.push({ key: k, item: k === '22lr' ? AT.RIMFIRE_CASING['22lr'] : casingOf(k) + '-tired', ratio, unitsPerCase: 100 / ratio, drawUnitsPerCase: d.units / d.out });
  }
  return res;
}
const MELT = melts();

// every reload recipe: one per reloadable ammo item and wear tier, in the iron press (RELOAD) and in the crude press (RELOAD_CRUDE)
// a crude-press batch of 5 rounds rounds its powder to the nearest unit like the iron press, but never below 70 % of the real charge (rounded up then)
// and never below the iron press's per-round powder (pistol and rifle batches alike, since 0.520.0-pre.4; a 10-round pistol batch rounds up to whole units)
const crudePowder = (outRounds, powderGr, batch, split, pistol) => {
  let p = powderUnits(outRounds, powderGr);
  if (p * BD.GR_PER_POWDER / outRounds < 0.7 * powderGr) p = Math.ceil(outRounds * powderGr / BD.GR_PER_POWDER);
  const ironOut = Math.max(1, Math.floor(batch * (1 - split) + 1e-9)), ironPerRound = powderUnits(ironOut, powderGr) / ironOut;
  return Math.max(p, Math.ceil(ironPerRound * outRounds - 1e-9));   // 0.520.0-pre.4: the iron floor applies to the rifle batches too (they used to use less powder per round than the iron press)
};
const crudeOut = (cal) => (BD.isPistolCal(cal) && cal !== '22lr' ? COMPONENTS.crudepress.outPistol : COMPONENTS.crudepress.out);
const crudeCases = (split, o) => { return Math.max(o + 1, Math.round(o / ((1 - split) * (1 - COMPONENTS.crudepress.crush)))); };
function reloads(press) {
  const res = [];
  for (const l of BD.LOADS) {
    const ck = l.caseKey || l.cal;   // v0.6: case family
    if (l.steelCase || l.rimfire || !casingOf(ck)) continue;
    const cal = l.cal, c = BD.CASES[ck] || BD.CALIBERS[cal], batch = BATCH[ck];
    for (const T of TIERS) {
      const split = c.split[T.tier - 1];
      const crude = press === 'crude';
      const out = crude ? crudeOut(cal) : Math.max(1, Math.floor(batch * (1 - split) + 1e-9));
      const cases = crude ? crudeCases(split, out) : batch;
      const [lead, jacket, core] = l.comp;
      const shell = cal === '12ga';
      const r = {
        key: `${l.code.replace(/^ammo-/, '')}-t${T.tier}${crude ? '-crude' : ''}`, press, load: l, cal, ck, type: l.type, ammo: l.code, tier: T.tier,
        casing: caseCode(ck, T.tier), cases, out, split,
        primer: c.primer, powder: crude ? crudePowder(out, l.powder, batch, split, BD.isPistolCal(cal) && cal !== '22lr') : powderUnits(out, l.powder), powderGr: l.powder, powderItem: powderOf(l),
        leadBits: bits(out, lead), jacketBits: shell ? 0 : bits(out, jacket), coreBits: shell || !(ROW3[l.type] || '').includes('S') ? 0 : bits(out, core),   // only the AP layout has a steel cell: other loads' core bits would mislead
        sulfur: l.type === 'inc' ? Math.max(1, Math.ceil(out / 6)) : 0,
        wad: shell ? out : 0,
        row3: (shell ? ROW3_SHELL : ROW3)[l.type],
      };
      if (!r.row3) throw new Error('no reload layout for ' + l.code);
      res.push(r);
    }
  }
  return res;
}
const RELOAD = reloads('iron');
const RELOAD_CRUDE = reloads('crude');

// black powder velocity factor of a caliber and the damage text it gives (pistol / .22 0.82 x, rifle 0.65 x, 12 gauge 0.81 x)
const bpVelOf = (cal) => (cal === '12ga' ? BD.BP_VEL_SHOT : BD.isPistolCal(cal) ? BD.BP_VEL : BD.BP_VEL_RIFLE);
const bpDmgText = (cal) => (cal === '12ga' ? 'a fifth' : BD.isPistolCal(cal) ? 'a fifth' : 'a third');
function run(ctx) {
  const { w, D, TAB, storage, groundStorable, G, ing, out } = ctx;
  const lang = {}, langNew = {};
  // drop recipes of earlier generator versions (0.4 wrote reload-<cal>.json files)
  const rdir = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'recipes', 'grid', 'handloading');
  if (fs.existsSync(rdir)) for (const f of fs.readdirSync(rdir)) fs.unlinkSync(path.join(rdir, f));
  const sdir = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'recipes', 'smithing');
  if (fs.existsSync(sdir)) for (const f of fs.readdirSync(sdir)) if (/^casedie-/.test(f)) fs.unlinkSync(path.join(sdir, f));

  // ---------------------------------------------------------------- items
  // spent cases: one variant per caliber and wear tier (the 12 gauge hull is its own item, the rocket leaves nothing); 0.510: + the .22 LR
  // rimfire case, one tier only. Tired cases and .22 cases melt down to brass (MELT).
  const casingAttr = {}, casingStack = {}, casingShape = {}, casingStates = [], casingMelt = {};
  const meltProps = (m) => ({ meltingPoint: 920, meltingDuration: 30, smeltedRatio: m.ratio, smeltedStack: { type: 'item', code: 'game:ingot-brass' } });   // vanilla metalbit-brass: 920 C, 30 s per ingot
  for (const cal of CASING_CALS) for (const T of TIERS) {
    const st = cal + T.suffix, code = `casing-${st}`;
    casingStates.push(st);
    casingStack[code] = caseStack(cal);
    casingShape[code] = { base: `${D}:item/casing/${cal}` };
    casingAttr[code] = Object.assign({ casing: { caliber: cal, tier: T.tier, ammo: `${D}:ammo-${cal}` } },
      storage(`item/casing/${cal}`, 'Messy12', { shelf: true, groupBy: ['casing-*'] }).attributes);
    casingAttr[code].casing.ammo = `${D}:${CASE_AMMO[cal] || 'ammo-' + cal}`;   // v0.6: .38 Special cases reload into ammo-357-38spl
    if (T.tier === 3) casingMelt[code] = meltProps(MELT.find((m) => m.key === cal));
  }
  {
    const st = '22lr', code = AT.RIMFIRE_CASING[st];
    casingStates.push(st);
    casingStack[code] = 128;   // like vanilla metal bits: 4 crucible slots hold 512 cases, 153 units of brass
    casingShape[code] = { base: `${D}:item/casing/22lr` };
    casingAttr[code] = Object.assign({ casing: { caliber: '22lr', tier: 1, rimfire: true } }, storage('item/casing/22lr', 'Messy12', { shelf: true, groupBy: ['casing-*'] }).attributes);
    casingMelt[code] = meltProps(MELT.find((m) => m.key === '22lr'));
  }
  w('itemtypes/handloading/casing.json', {
    code: 'casing', class: 'Item',
    variantgroups: [{ code: 'caliber', states: casingStates }],
    behaviors: groundStorable('Messy12'),
    maxstacksizeByType: casingStack,
    shapeByType: casingShape,
    attributesByType: casingAttr,
    combustiblePropsByType: casingMelt,
    materialDensity: 2000,
    creativeinventory: TAB,
  });
  const hullStates = TIERS.map((T) => '12ga' + T.suffix);
  w('itemtypes/handloading/hull.json', {
    code: 'hull', class: 'Item',
    variantgroups: [{ code: 'gauge', states: hullStates }],
    behaviors: groundStorable('Messy12'),
    maxstacksize: 32,
    shape: { base: `${D}:item/casing/12ga` },
    attributesByType: Object.fromEntries(TIERS.map((T) => [`hull-12ga${T.suffix}`, Object.assign({ casing: { caliber: '12ga', tier: T.tier, ammo: `${D}:ammo-12ga` } }, storage('item/casing/12ga', 'Messy12', { shelf: true }).attributes)])),
    materialDensity: 900,
    creativeinventory: TAB,
  });
  const simple = (code, shape, extra) => w(`itemtypes/handloading/${code}.json`, Object.assign({
    code, class: 'Item',
    behaviors: groundStorable(extra.maxstacksize === 1 ? 'Quadrants' : 'Messy12'),
    shape: { base: `${D}:item/handloading/${shape}` },
    attributes: storage(`item/handloading/${shape}`, extra.maxstacksize === 1 ? 'Quadrants' : 'Messy12', { shelf: true, groupBy: extra.groupBy }).attributes,
    creativeinventory: TAB,
  }, extra, { groupBy: undefined }, extra.shapeByType ? { shape: undefined } : {}));
  for (const code of Object.keys(PRIMERS)) simple(code, code, {   // 0.510 art: one model per primer size (label colour, cup metal)
     maxstacksize: 64, materialDensity: 3000 });
  simple('primingcompound', 'primingcompound', { maxstacksize: 64, materialDensity: 1200 });
  simple('reloadingpress', 'reloadingpress', { maxstacksize: 1, durability: COMPONENTS.reloadingpress.durability, materialDensity: 7000 });
  simple('bulletmould', 'bulletmould', { maxstacksize: 1, durability: COMPONENTS.bulletmould.durability, materialDensity: 7000 });
  // 0.510
  simple('crudepress', 'crudepress', { maxstacksize: 1, durability: COMPONENTS.crudepress.durability, materialDensity: 3000 });
  simple('blackpowder', 'blackpowder', { maxstacksize: 64, materialDensity: 1000 });
  simple('casedie', 'casedie', { shapeByType: Object.fromEntries(DIE_CALS.map((c) => [`casedie-${c}`, { base: `${D}:item/handloading/casedie-${c}` }])), maxstacksize: 1, durability: COMPONENTS.casedie.durability, materialDensity: 7800, variantgroups: [{ code: 'caliber', states: DIE_CALS }], groupBy: ['casedie-*'] });

  // ---------------------------------------------------------------- recipes (every vanilla code verified in assets/survival 1.22.7)
  const tool = (code) => ({ type: 'item', code: `${D}:${code}`, isTool: true, toolDurabilityCost: 1 });
  const PRESS = tool('reloadingpress'), CRUDE = tool('crudepress'), MOULD = tool('bulletmould');
  const q = (o, n) => (n > 1 ? { ...o, quantity: n } : o);
  const pw = (p, n) => q(ing(p.code), n);
  const recipes = [];
  const R = (file, pattern, ings, output, extra) => { G(`handloading/${file}`, pattern, ings, output, extra); recipes.push({ file, pattern, ings, output }); };

  // priming compound: cinnabar (mercury, as in early fulminate caps) + saltpeter + sulfur; fallback without cinnabar: a saltpeter /
  // sulfur / charcoal mix (the chlorate-style "Forsyth" powder; weaker, so twice the salts for half the yield)
  R('primingcompound', 'XSZ', { X: ing('ore-cinnabar'), S: ing('saltpeter'), Z: ing('powder-sulfur') }, out('primingcompound', COMPONENTS.primingcompound.yield));
  R('primingcompound-nocinnabar', 'SZ,SC', { S: ing('saltpeter'), Z: ing('powder-sulfur'), C: ing('charcoal') }, out('primingcompound', COMPONENTS.primingcompound.altYield));
  // 0.510 black powder: about 75 % saltpeter, 15 % charcoal, 10 % sulfur, ground together (shapeless, like vanilla blasting powder, which
  // needs bituminous coal instead of charcoal)
  { const b = COMPONENTS.blackpowder;
    R('blackpowder', 'SZC', { S: q(ing('saltpeter'), b.saltpeter), Z: q(ing('powder-sulfur'), b.sulfur), C: q(ing('charcoal'), b.charcoal) }, out('blackpowder', b.yield), { shapeless: true }); }
  // primers by size: metal bit cups (rifle primers need thicker cups = two bits) charged with the compound (large and big primers more)
  for (const [code, p] of Object.entries(PRIMERS)) {
    R(code, p.pattern, { B: ing('metalbit-*', { allowedVariants: p.bit }), C: ing(`${D}:primingcompound`) }, out(code, p.yield));
  }
  // tools
  R('reloadingpress', 'III,_M_,PPP', { I: ing('ingot-*', { allowedVariants: ['iron', 'meteoriciron', 'steel'] }), M: ing(`${D}:gunpart-mechanism-*`, { allowedVariants: ['iron', 'steel'] }), P: ing('plank-*') }, out('reloadingpress'));
  R('bulletmould', 'IS,IS', { I: ing('ingot-*', { allowedVariants: ['copper', 'brass', 'iron'] }), S: ing('stick') }, out('bulletmould'));
  // 0.510 crude press: a copper frame and screw on a plank base, no anvil part (copper age)
  R('crudepress', 'CSC,_C_,PPP', { C: ing('ingot-*', { allowedVariants: ['copper', 'tinbronze', 'bismuthbronze', 'blackbronze'] }), S: ing('stick'), P: ing('plank-*') }, out('crudepress'));
  // 0.510 case dies: smithed on the anvil from one iron, meteoric iron or steel ingot (a thick ring with the die bore); one recipe per caliber
  const DIE_PATTERN = [['_###_', '#####', '##_##', '#####', '_###_'], ['_###_', '#####', '##_##', '#####', '_###_']];
  for (const cal of DIE_CALS) {
    w(`recipes/smithing/casedie-${cal}.json`, {
      ingredient: { type: 'item', code: 'game:ingot-*', name: 'metal', allowedVariants: ['iron', 'meteoriciron', 'steel'] },
      pattern: DIE_PATTERN,
      name: `casedie-${cal}`,
      code: `casedie-${cal}-{metal}`,   // unique per expanded recipe (1.22 warns otherwise)
      output: { type: 'item', code: `${D}:casedie-${cal}` },
    });
  }
  // 0.510 drawing new cases from brass (the die is a tool and stays in the grid)
  for (const d of DRAW) {
    const ings = { D: tool(d.die), B: q(ing(d.brass), d.n) };
    if (d.paper) ings.P = q(ing('paper-parchment'), d.paper);
    R(`draw-${d.key}`, d.layout, ings, out(d.casing, d.out));
  }
  // 0.510 rimfire .22 LR rounds: die, brass bits, priming compound / powder, lead bits, the mould
  for (const r of RIMFIRE) {
    const ings = { D: tool(dieOf('22lr')), B: q(ing('metalbit-brass'), r.brassBits), C: q(ing(`${D}:primingcompound`), r.compound), P: pw(r.powderItem, r.powder), L: q(ing('metalbit-lead'), r.leadBits), M: MOULD };
    if (r.row3.includes('J')) ings.J = q(ing('metalbit-copper'), r.jacketBits);
    if (r.row3.includes('W')) ings.W = q(ing('fat'), r.fat);
    R(`rimfire-${r.key}`, 'DBC,PLM' + (r.row3 ? ',' + r.row3 : ''), ings, out(r.ammo, r.out));
  }
  // 0.510 steel-cased 7.62x39: the die draws the case from an iron or steel ingot, the round is loaded in the same craft
  for (const r of STEEL) {
    const ings = { D: tool(dieOf('762x39')), I: ing('ingot-*', { allowedVariants: ['iron', 'meteoriciron', 'steel'] }), R: q(ing(`${D}:${r.primer}`), r.out), P: pw(POWDER.blastingpowder, r.powder), L: q(ing('metalbit-lead'), r.leadBits), M: MOULD };
    if (r.row3.includes('J')) ings.J = q(ing('metalbit-*', { allowedVariants: ['copper', 'brass'] }), r.jacketBits);
    if (r.row3.includes('S')) ings.S = q(ing('metalbit-steel'), r.coreBits);
    if (r.row3.includes('Z')) ings.Z = q(ing('powder-sulfur'), r.sulfur);
    R(`steelcase-${r.key}`, `DIR,PLM,${r.row3}`, ings, out(r.ammo, r.out));
  }
  // reloads (iron press and crude press)
  for (const r of RELOAD.concat(RELOAD_CRUDE)) {
    const ings = {
      C: q(ing(`${D}:${r.casing}`), r.cases), R: q(ing(`${D}:${r.primer}`), r.out), P: pw(r.powderItem, r.powder),
      L: q(ing('metalbit-lead'), r.leadBits), X: r.press === 'crude' ? CRUDE : PRESS, M: MOULD,
    };
    const jackets = r.row3.split('').filter((c) => c === 'J').length;
    if (jackets) ings.J = q(ing('metalbit-*', { allowedVariants: ['copper', 'brass'] }), Math.max(1, Math.ceil(r.jacketBits / jackets)));
    if (r.row3.includes('S')) ings.S = q(ing('metalbit-steel'), r.coreBits);
    if (r.row3.includes('Z')) ings.Z = q(ing('powder-sulfur'), r.sulfur);
    if (r.row3.includes('F')) ings.F = q(ing('flaxfibers'), Math.max(1, Math.ceil(r.wad / r.row3.split('').filter((c) => c === 'F').length)));   // v0.6: bird has two wad cells
    if (r.row3.includes('S') && !r.coreBits) throw new Error('core row without core bits: ' + r.key);
    const output = out(r.ammo, r.out);
    output.attributes = { casetier: r.tier };
    R(`reload-${r.key}`, `CRX,PLM,${r.row3}`, ings, output);
  }

  // ---------------------------------------------------------------- invariants (fail the generator, not the game)
  for (const r of RELOAD.concat(RELOAD_CRUDE)) {
    if (!(r.out < r.cases)) throw new Error(`reload ${r.key}: yield ${r.out} must be below the ${r.cases} cases put in`);
    // the integer powder count must stay within 30 % of the real charge per round (grains); a crude-press batch of 5 pistol rounds may round up to 1 unit (0.520.0-pre.4: a crude batch of 5 rifle rounds may exceed it up to 2 x, the iron press floor rounds the powder up to whole units)
    const gr = r.powder * BD.GR_PER_POWDER / r.out;
    if (gr < 0.7 * r.powderGr || (gr > (r.press === 'crude' ? 2.2 : 1.5) * r.powderGr && !(r.press === 'crude' && r.powder === 1))) throw new Error(`reload ${r.key}: ${gr.toFixed(1)} gr per round vs the real ${r.powderGr} gr`);
  }
  for (const cal of CASING_CALS.concat(['12ga'])) {
    const first = RELOAD.find((r) => (r.ck || r.cal) === cal).ammo, std = RELOAD.filter((r) => r.ammo === first);
    const ys = std.map((r) => r.out);
    if (ys.length !== 3 || !(ys[0] >= ys[1] && ys[1] >= ys[2] && ys[0] > ys[2])) throw new Error('yield must fall with wear: ' + cal + ' ' + ys);
    const cs = RELOAD_CRUDE.filter((r) => r.ammo === first).map((r) => r.cases);   // crude press: the same 5 rounds need more cases as they wear
    if (cs.length !== 3 || !(cs[0] <= cs[1] && cs[1] <= cs[2] && cs[0] < cs[2])) throw new Error('crude press cases must rise with wear: ' + cal + ' ' + cs);
  }
  for (const m of MELT) if (!(m.unitsPerCase <= m.drawUnitsPerCase)) throw new Error(`melting ${m.item} gives ${m.unitsPerCase.toFixed(3)} units of brass, drawing it cost ${m.drawUnitsPerCase.toFixed(3)}`);
  for (const d of DRAW) if (!(d.out >= MIN_DRAW - 2 && d.out <= caseStack(d.key))) throw new Error('die batch out of range: ' + d.key + ' ' + d.out);

  // ---------------------------------------------------------------- lang (names + descriptions)
  const drawOf = (k) => DRAW.find((d) => d.key === k);
  for (const cal of CASING_CALS) for (const T of TIERS) {
    const m = (BD.CASES[cal] || BD.CALIBERS[cal]).maxReloads, d = drawOf(cal), mt = MELT.find((x) => x.key === cal);
    lang[`item-casing-${cal}${T.suffix}`] = `${T.word} ${CAL_NAME[cal]} Cases`;
    lang[`itemdesc-casing-${cal}${T.suffix}`] = `${T.tier === 1 ? `Brass from a fired round, or new from the ${CAL_NAME[cal === '38spl' ? '357' : cal]} case die (${d.n > 1 ? d.n + ' brass ingots' : 'a brass ingot'} for ${d.out}).` : T.tier === 2 ? 'Reloaded a few times: some of these split at the press.' : `Nearly worn out: many split at the press and they will soon be scrap. Melts down to brass in a crucible (${mt.ratio} cases make an ingot).`} A ${CAL_NAME[cal]} case lasts about ${m} reloads. Reload ${RELOAD.find((r) => (r.ck || r.cal) === cal && r.tier === T.tier).cases} of them with primers, powder, lead and jacket metal in a reloading press, or ${RELOAD_CRUDE.find((r) => (r.ck || r.cal) === cal && r.tier === T.tier).cases} in a crude press.`;
  }
  { const d = drawOf('12ga');
    for (const T of TIERS) {
      lang[`item-hull-12ga${T.suffix}`] = `${T.word} 12 Gauge Hulls`;
      lang[`itemdesc-hull-12ga${T.suffix}`] = `${T.tier === 1 ? `Fired shotgun hulls, crimp open, or new ones from the 12 gauge hull die (${d.n} brass bits and parchment for ${d.out}).` : T.tier === 2 ? 'Reloaded hulls with a weakened crimp.' : 'Brittle hulls that will not take many more shots.'} Shotgun hulls wear fast: about ${BD.CALIBERS['12ga'].maxReloads} reloads. Reload them with a primer, powder, shot or a slug and flax-fiber wads.`;
    } }
  for (const [code, p] of Object.entries(PRIMERS)) {
    lang[`item-${code}`] = p.name;
    const bits2 = p.pattern.split(',')[0].split('').filter((c) => c === 'B').length;
    lang[`itemdesc-${code}`] = `${PRIMER_WHY[code]} ${p.yield} from ${bits2 > 1 ? 'two' : 'one'} ${p.bit.length === 1 ? 'brass' : 'copper or brass'} metal bit${bits2 > 1 ? 's' : ''} and ${p.pattern.split(',').join('').split('').filter((c) => c === 'C').length} priming compound; one per reloaded round.`;
  }
  lang['item-primingcompound'] = 'Priming Compound';
  lang['itemdesc-primingcompound'] = 'A shock-sensitive paste of ground cinnabar, saltpeter and sulfur that fires the primer, and primes the rims of new .22 LR rounds. Without cinnabar, a weaker saltpeter, sulfur and charcoal mix works too.';
  lang['item-reloadingpress'] = 'Reloading Press';
  lang['itemdesc-reloadingpress'] = 'An iron bench press that resizes spent cases, seats new primers and presses the bullets in, a full batch at a time. Used up slowly by every reloading recipe.';
  lang['item-bulletmould'] = 'Bullet Mould';
  lang['itemdesc-bulletmould'] = 'A two-cavity iron mould for casting lead bullets and shot. Used up slowly by every recipe that makes a cartridge.';
  // ---- 0.510 keys (docs/lang-keys-v051-ammo.json)
  const cp = COMPONENTS.crudepress, bpw = COMPONENTS.blackpowder;
  langNew['item-crudepress'] = 'Crude Reloading Press';
  langNew['itemdesc-crudepress'] = `A small press of copper and wood, no anvil work needed. It reloads only ${cp.out} rounds at a time (${cp.outPistol} for pistol calibers) and crushes about one case in ten, and it wears out after about ${cp.durability} batches. The iron Reloading Press loads a full batch and splits fewer cases.`;
  langNew['item-blackpowder'] = 'Black Powder';
  langNew['itemdesc-blackpowder'] = `The old gunpowder: ${bpw.saltpeter} saltpeter, ${bpw.sulfur} sulfur powder and ${bpw.charcoal} charcoal make ${bpw.yield}. It replaces blasting powder one for one in handloads and new .22 LR rounds, but those rounds are slower (pistol about ${Math.round((1 - BD.BP_VEL) * 100)} %, rifle ${Math.round((1 - BD.BP_VEL_RIFLE) * 100)} %), hit for a fifth to a third less and leave a thick cloud of smoke.`;
  langNew['item-casing-22lr'] = 'Spent .22 LR Cases';
  langNew['itemdesc-casing-22lr'] = `Thin rimfire brass. The priming was spun into the rim, so a fired .22 LR case can never be reloaded. Melt it down to brass in a crucible: ${MELT.find((m) => m.key === '22lr').ratio} cases make an ingot.`;
  for (const cal of DIE_CALS) {
    const n = CAL_NAME[cal];
    langNew[`item-casedie-${cal}`] = cal === '22lr' ? '.22 LR Rimfire Die' : cal === '12ga' ? '12 Gauge Hull Die' : `${n} Case Die`;
    let txt;
    if (cal === '22lr') txt = `Draws thin .22 LR cases from brass bits and spins the priming compound into their rims. With powder, lead bits and a bullet mould it makes ${RIM.out} rounds per batch (${RIM.brassBits} brass bits, ${RIM.compound} priming compound).`;
    else if (cal === '12ga') { const d = drawOf('12ga'); txt = `Presses the brass heads and rolls the parchment tubes of new shotgun hulls: ${d.n} brass bits and ${d.paper} parchment make ${d.out}.`; }
    else {
      const d = drawOf(cal);
      txt = `Draws new ${n} cases from brass: ${d.n > 1 ? d.n + ' brass ingots make ' : 'one brass ingot makes '}${d.out}.`;
      if (cal === '357') { const s = drawOf('38spl'); txt += ` It also draws the shorter .38 Special case (one ingot makes ${s.out}).`; }
      if (cal === '303') txt += ' The .303 is a rimmed case: it headspaces on its rim, like the .30-30.';   // 0.520
      if (cal === '762x25') txt += ' The 7.62x25mm is a small bottleneck case: its neck splits sooner than straight pistol brass.';   // 0.520 pre.4
      if (cal === '762x54r') txt += ' The 7.62x54mmR is a rimmed case: it headspaces on its rim, like the .303.';   // 0.520 pre.4
      if (cal === '792x57') txt += ' The 7.92x57mm is a rimless case: it headspaces on its shoulder, like the .30-06.';   // 0.520 pre.4
      if (cal === '762x39') txt += ` With an iron or steel ingot it draws the steel cases of the military rounds and loads them in the same craft (${STEEL[0].out} rounds).`;
    }
    langNew[`itemdesc-casedie-${cal}`] = `${txt} Smith it on an anvil from an iron or steel ingot; it wears by one point per batch.`;
  }
  // black powder rounds (the type name comes from ammo-types.js)
  for (const it of AT.allItems().filter((i) => i.type === 'bp')) {
    const short = AT.CAL[it.cal][0].replace(/ (Rounds|Shells)$/, '');
    langNew[`item-${it.code}`] = it.cal === '12ga' ? '12 Gauge Black Powder Buckshot' : `${short} Black Powder Rounds`;
    langNew[`itemdesc-${it.code}`] = `${it.cal === '22lr' ? 'Rimfire rounds made with' : 'Handloaded with'} black powder instead of blasting powder: about ${Math.round((1 - bpVelOf(it.cal)) * 100)} % slower and ${bpDmgText(it.cal)} less damage than the standard round, and every shot leaves a thick cloud of smoke.${it.cal === '22lr' ? '' : ' The case comes back like any other.'}`;
  }
  fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-handloading.json'), JSON.stringify(Object.assign(lang, UI_LANG), null, '\t') + '\n');
  fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-v051-ammo.json'), JSON.stringify(Object.assign(langNew, UI_LANG_V051), null, '\t') + '\n');

  // duplicate layouts among ALL grid recipes generated so far (VS does not match mirrored layouts, so identical cells only)
  if (ctx.ALL_GRID) {
    const key = (v) => (v ? JSON.stringify([v.type, v.code || null, v.tags || null, v.allowedVariants || null]) : '_');
    const sig = (r) => JSON.stringify(r.pattern.split(',').map((row) => row.split('').map((c) => (c === '_' ? '_' : key(r.ingredients[c])))));
    const all = ctx.ALL_GRID.map((r) => [r.file, sig(r)]);
    for (const r of recipes) {
      const me = sig({ pattern: r.pattern, ingredients: r.ings });
      const dup = all.filter(([f, s2]) => s2 === me && f !== 'handloading/' + r.file);
      if (dup.length) throw new Error('duplicate grid recipe layout: handloading/' + r.file + ' / ' + dup.map((d) => d[0]).join(', '));
    }
  }
  return { recipes: recipes.length + DIE_CALS.length, items: casingStates.length + hullStates.length + Object.keys(PRIMERS).length + 5 + DIE_CALS.length };
}

// UI strings of the C# side (server status line, config validation, tooltip)
const UI_LANG = {
  'admin-status-handloading': 'Handloading: casing recovery {0}, chance {1}',
  'admin-casing-mode-inventory': 'into the inventory',
  'admin-casing-mode-ground': 'dropped on the ground',
  'admin-casing-mode-off': 'off',
  'admin-config-err-casingmode': 'Expected inventory, ground or off.',
  'tooltip-reloaded': 'Reloaded: {0} case',
  'casetier-1': 'once-fired',
  'casetier-2': 'worn',
  'casetier-3': 'tired',
  'tooltip-ammoload': '{0} · {1} m/s · {2} J',
};
// 0.510 UI strings (MAItemAmmo tooltip)
const UI_LANG_V051 = {
  'tooltip-ammo-blackpowder': 'Black powder: slower, weaker and very smoky',
};

module.exports = { crudeOut, bpVelOf, run, RELOAD, RELOAD_CRUDE, DRAW, RIMFIRE, STEEL, MELT, RIM, CASE_GR, DRAW_EFF, MELT_EFF, UNIT_GR, DIE_CALS, POWDER, TIERS, PRIMERS, PRIMER_WHY, COMPONENTS, CASING_CALS, CAL_NAME, BATCH, casingOf, caseCode, dieOf, tierLengths, powderUnits, crudeCases };
