// Handloading (v0.4, real loads + case wear in 0.5): spent cases, reloading components, tools and the reloading recipes.
//   itemtypes/handloading/{casing,hull,primer*,primingcompound,reloadingpress,bulletmould}.json
//   recipes/grid/handloading/*.json
//   docs/lang-keys-handloading.json            (item names + descriptions; merged by merge-lang.js)
// Called by tools/datagen/gen.js (run(ctx), after the ammo recipes); RELOAD / COMPONENTS are pure data, also read by gen-guide.js
// (the handbook page) and the unit tests (tests/ModernArsenal.Tests/HandloadingTests.cs read the generated recipe JSON).
//
// Real data (tools/datagen/ballistics-data.js): every load has a powder charge in grains (1 blasting powder = 100 gr), a bullet made of
// lead + jacket + core metal (1 metal bit = 150 gr), a primer type, and a case that wears.
//
// CASE WEAR. A case is a stack of one of three wear-tier items: once-fired (`casing-<cal>`, the v0.4 code), worn (`-worn`), tired
// (`-tired`). A reload recipe takes cases of one tier and gives rounds with the stack attribute `casetier` = that tier (fresh ammo has
// none, so it keeps merging). Firing a round returns its case through Shared/Handloading.cs CaseWear.NextTier: tier 0 -> 1; tier t
// advances with probability 1/length(t), where the tier lengths come from maxReloads (so on average a case lasts maxReloads reloads);
// a tired case is scrapped with probability 1/length(3) per firing. Split chance at the press = 1 - yield: tiers lose 3..35 % of the cases.
//
// Balance (grounded survival): reloading saves the casing metal but not the powder, and costs a primer per round, press and mould wear.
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
const ROW3 = { fmj: 'J__', hp: '_J_', sub: '__J', plusp: '__J', brass: 'J__', m193: '__J', match: 'JJ_', ap: 'JS_', inc: 'JZ_', tip: '_J_', '38spl': '___' };   // v0.6: tip, 38spl (plain lead: no jacket cell)
const ROW3_SHELL = { fmj: 'F__', buck4: '_F_', slug: '__F', inc: 'FZ_', bird: 'FF_' };   // v0.6: bird (two wad cells)
const casingOf = (key) => AT.CASING[key] || AT.CASING_BY_KEY[key];   // key = caliber, or a load's caseKey (v0.6)
const caseCode = (cal, tier) => casingOf(cal) + TIERS[tier - 1].suffix;
const CAL_NAME = { '9mm': '9mm', '45acp': '.45 ACP', '50ae': '.50 AE', '556': '5.56x45mm', '762x39': '7.62x39mm', '762x51': '7.62x51mm', '50bmg': '.50 BMG', '12ga': '12 gauge', '3030': '.30-30', '3006': '.30-06', '357': '.357 Magnum', '38spl': '.38 Special' };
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
};
// whole units, whichever of floor / ceil is closer to the real charge (at least 1)
const powderUnits = (outRounds, powderGr) => { const x = outRounds * powderGr / BD.GR_PER_POWDER; return Math.max(1, Math.abs(Math.floor(x) - x) <= Math.abs(Math.ceil(x) - x) ? Math.floor(x) : Math.ceil(x)); };
const bits = (outRounds, gr) => (gr > 0 ? Math.max(1, Math.ceil(outRounds * gr / BD.BIT_GR)) : 0);

// every reload recipe: one per reloadable ammo item and wear tier
function reloads() {
  const res = [];
  for (const l of BD.LOADS) {
    const ck = l.caseKey || l.cal;   // v0.6: case family
    if (l.steelCase || l.rimfire || !casingOf(ck)) continue;
    const cal = l.cal, c = BD.CASES[ck] || BD.CALIBERS[cal], batch = BATCH[ck];
    for (const T of TIERS) {
      const out = Math.max(1, Math.floor(batch * (1 - c.split[T.tier - 1]) + 1e-9));
      const [lead, jacket, core] = l.comp;
      const shell = cal === '12ga';
      const r = {
        key: `${l.code.replace(/^ammo-/, '')}-t${T.tier}`, load: l, cal, ck, type: l.type, ammo: l.code, tier: T.tier,
        casing: caseCode(ck, T.tier), cases: batch, out, split: c.split[T.tier - 1],
        primer: c.primer, powder: powderUnits(out, l.powder), powderGr: l.powder,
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
const RELOAD = reloads();

function run(ctx) {
  const { w, D, TAB, storage, groundStorable, G, ing, out, FRESH } = ctx;
  const lang = {};
  // drop recipes of earlier generator versions (0.4 wrote reload-<cal>.json files)
  const rdir = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'recipes', 'grid', 'handloading');
  if (fs.existsSync(rdir)) for (const f of fs.readdirSync(rdir)) fs.unlinkSync(path.join(rdir, f));

  // ---------------------------------------------------------------- items
  // spent cases: one variant per caliber and wear tier (the 12 gauge hull is its own item, the rocket leaves nothing)
  const caseStack = (key) => ((AT.CAL[key] || AT.CAL[BD.CASES[key].parent])[1] >= 64 ? 64 : 32);   // v0.6: a case family sizes its stack like its parent caliber
  const casingAttr = {}, casingStack = {}, casingShape = {}, casingStates = [];
  for (const cal of CASING_CALS) for (const T of TIERS) {
    const st = cal + T.suffix, code = `casing-${st}`;
    casingStates.push(st);
    casingStack[code] = caseStack(cal);
    casingShape[code] = { base: `${D}:item/casing/${cal}` };
    casingAttr[code] = Object.assign({ casing: { caliber: cal, tier: T.tier, ammo: `${D}:ammo-${cal}` } },
      storage(`item/casing/${cal}`, 'Messy12', { shelf: true, groupBy: ['casing-*'] }).attributes);
    casingAttr[code].casing.ammo = `${D}:${CASE_AMMO[cal] || 'ammo-' + cal}`;   // v0.6: .38 Special cases reload into ammo-357-38spl
  }
  w('itemtypes/handloading/casing.json', {
    code: 'casing', class: 'Item',
    variantgroups: [{ code: 'caliber', states: casingStates }],
    behaviors: groundStorable('Messy12'),
    maxstacksizeByType: casingStack,
    shapeByType: casingShape,
    attributesByType: casingAttr,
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
    attributes: storage(`item/handloading/${shape}`, extra.maxstacksize === 1 ? 'Quadrants' : 'Messy12', { shelf: true }).attributes,
    creativeinventory: TAB,
  }, extra));
  for (const code of Object.keys(PRIMERS)) simple(code, 'primer', { maxstacksize: 64, materialDensity: 3000 });
  simple('primingcompound', 'primingcompound', { maxstacksize: 64, materialDensity: 1200 });
  simple('reloadingpress', 'reloadingpress', { maxstacksize: 1, durability: COMPONENTS.reloadingpress.durability, materialDensity: 7000 });
  simple('bulletmould', 'bulletmould', { maxstacksize: 1, durability: COMPONENTS.bulletmould.durability, materialDensity: 7000 });

  // ---------------------------------------------------------------- recipes (every vanilla code verified in assets/survival 1.22.7)
  const PRESS = { type: 'item', code: `${D}:reloadingpress`, isTool: true, toolDurabilityCost: 1 };
  const MOULD = { type: 'item', code: `${D}:bulletmould`, isTool: true, toolDurabilityCost: 1 };
  const q = (o, n) => (n > 1 ? { ...o, quantity: n } : o);
  const recipes = [];
  const R = (file, pattern, ings, output, extra) => { G(`handloading/${file}`, pattern, ings, output, extra); recipes.push({ file, pattern, ings, output }); };

  // priming compound: cinnabar (mercury, as in early fulminate caps) + saltpeter + sulfur; fallback without cinnabar: a saltpeter /
  // sulfur / charcoal mix (the chlorate-style "Forsyth" powder; weaker, so twice the salts for half the yield)
  R('primingcompound', 'XSZ', { X: ing('ore-cinnabar'), S: ing('saltpeter'), Z: ing('powder-sulfur') }, out('primingcompound', COMPONENTS.primingcompound.yield));
  R('primingcompound-nocinnabar', 'SZ,SC', { S: ing('saltpeter'), Z: ing('powder-sulfur'), C: ing('charcoal') }, out('primingcompound', COMPONENTS.primingcompound.altYield));
  // primers by size: metal bit cups (rifle primers need thicker cups = two bits) charged with the compound (large and big primers more)
  for (const [code, p] of Object.entries(PRIMERS)) {
    R(code, p.pattern, { B: ing('metalbit-*', { allowedVariants: p.bit }), C: ing(`${D}:primingcompound`) }, out(code, p.yield));
  }
  // tools
  R('reloadingpress', 'III,_M_,PPP', { I: ing('ingot-*', { allowedVariants: ['iron', 'meteoriciron', 'steel'] }), M: ing(`${D}:gunpart-mechanism-*`, { allowedVariants: ['iron', 'steel'] }), P: ing('plank-*') }, out('reloadingpress'));
  R('bulletmould', 'IS,IS', { I: ing('ingot-*', { allowedVariants: ['copper', 'brass', 'iron'] }), S: ing('stick') }, out('bulletmould'));
  // reloads
  for (const r of RELOAD) {
    const ings = {
      C: q(ing(`${D}:${r.casing}`), r.cases), R: q(ing(`${D}:${r.primer}`), r.out), P: q(ing('blastingpowder'), r.powder),
      L: q(ing('metalbit-lead'), r.leadBits), X: PRESS, M: MOULD,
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
  for (const r of RELOAD) {
    if (!(r.out < r.cases)) throw new Error(`reload ${r.key}: yield ${r.out} must be below the ${r.cases} cases put in`);
    // the integer powder count must stay within 30 % of the real charge per round (grains)
    const gr = r.powder * BD.GR_PER_POWDER / r.out;
    if (gr < 0.7 * r.powderGr || gr > 1.5 * r.powderGr) throw new Error(`reload ${r.key}: ${gr.toFixed(1)} gr per round vs the real ${r.powderGr} gr`);
  }
  for (const cal of CASING_CALS.concat(['12ga'])) {
    const first = RELOAD.find((r) => (r.ck || r.cal) === cal).ammo, std = RELOAD.filter((r) => r.ammo === first);
    const ys = std.map((r) => r.out);
    if (ys.length !== 3 || !(ys[0] >= ys[1] && ys[1] >= ys[2] && ys[0] > ys[2])) throw new Error('yield must fall with wear: ' + cal + ' ' + ys);
  }

  // ---------------------------------------------------------------- lang (names + descriptions)
  for (const cal of CASING_CALS) for (const T of TIERS) {
    const m = (BD.CASES[cal] || BD.CALIBERS[cal]).maxReloads;
    lang[`item-casing-${cal}${T.suffix}`] = `${T.word} ${CAL_NAME[cal]} Cases`;
    lang[`itemdesc-casing-${cal}${T.suffix}`] = `${T.tier === 1 ? 'Brass from a fired round, still in good shape.' : T.tier === 2 ? 'Reloaded a few times: some of these split at the press.' : 'Nearly worn out: many split at the press and they will soon be scrap.'} A ${CAL_NAME[cal]} case lasts about ${m} reloads. Reload ${RELOAD.find((r) => (r.ck || r.cal) === cal && r.tier === T.tier).cases} of them with primers, powder, lead and jacket metal in a reloading press.`;
  }
  for (const T of TIERS) {
    lang[`item-hull-12ga${T.suffix}`] = `${T.word} 12 Gauge Hulls`;
    lang[`itemdesc-hull-12ga${T.suffix}`] = `${T.tier === 1 ? 'Fired shotgun hulls, crimp open.' : T.tier === 2 ? 'Reloaded hulls with a weakened crimp.' : 'Brittle hulls that will not take many more shots.'} Shotgun hulls wear fast: about ${BD.CALIBERS['12ga'].maxReloads} reloads. Reload them with a primer, powder, shot or a slug and flax-fiber wads.`;
  }
  for (const [code, p] of Object.entries(PRIMERS)) {
    lang[`item-${code}`] = p.name;
    const bits2 = p.pattern.split(',')[0].split('').filter((c) => c === 'B').length;
    lang[`itemdesc-${code}`] = `${PRIMER_WHY[code]} ${p.yield} from ${bits2 > 1 ? 'two' : 'one'} ${p.bit.length === 1 ? 'brass' : 'copper or brass'} metal bit${bits2 > 1 ? 's' : ''} and ${p.pattern.split(',').join('').split('').filter((c) => c === 'C').length} priming compound; one per reloaded round.`;
  }
  lang['item-primingcompound'] = 'Priming Compound';
  lang['itemdesc-primingcompound'] = 'A shock-sensitive paste of ground cinnabar, saltpeter and sulfur that fires the primer. Without cinnabar, a weaker saltpeter, sulfur and charcoal mix works too.';
  lang['item-reloadingpress'] = 'Reloading Press';
  lang['itemdesc-reloadingpress'] = 'A bench press that resizes spent cases, seats new primers and presses the bullets in. Used up slowly by every reloading recipe.';
  lang['item-bulletmould'] = 'Bullet Mould';
  lang['itemdesc-bulletmould'] = 'A two-cavity iron mould for casting lead bullets and shot. Used up slowly by every reloading recipe.';
  fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-handloading.json'), JSON.stringify(Object.assign(lang, UI_LANG), null, '\t') + '\n');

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
  return { recipes: recipes.length, items: casingStates.length + hullStates.length + Object.keys(PRIMERS).length + 3 };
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

module.exports = { run, RELOAD, TIERS, PRIMERS, PRIMER_WHY, COMPONENTS, CASING_CALS, CAL_NAME, BATCH, casingOf, caseCode, tierLengths, powderUnits };
