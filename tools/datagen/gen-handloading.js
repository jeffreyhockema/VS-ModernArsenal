// Handloading (v0.4): spent cases, reloading components, tools and the reloading recipes.
//   itemtypes/handloading/{casing,hull,primer,primingcompound,reloadingpress,bulletmould}.json
//   recipes/grid/handloading/*.json
//   docs/lang-keys-handloading.json            (item names + descriptions; merged by merge-lang.js)
// Called by tools/datagen/gen.js (run(ctx), after the ammo recipes); RELOAD / COMPONENTS are pure data, also read by gen-guide.js
// (the handbook page) and the unit tests (tests/ModernArsenal.Tests/HandloadingTests.cs read the generated recipe JSON).
//
// Balance (grounded survival): reloading saves the casing metal (one brass / copper ingot per fresh batch) but not the powder or
// the lead: every reload recipe uses at least ~85 % of the fresh recipe's powder and lead PER ROUND, plus one primer per round and
// wear on the press and the mould. Yield = 90% of the cases (split / cracked necks are culled before priming, so primers = yield).
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const AT = require('./ammo-types.js');

// cal -> [ammo code, cases in, rounds out, blasting powder, lead ingots, wad (12 ga), grid pattern]
// Pattern letters: C cases, R primers, P blasting powder, L lead ingot, X reloading press (tool), M bullet mould (tool), F wad.
const RELOAD = {
  '9mm':       { ammo: 'ammo-9mm',       cases: 30, out: 27, powder: 1, lead: 1, pattern: 'CRX,PLM' },
  '45acp':     { ammo: 'ammo-45acp',     cases: 20, out: 18, powder: 1, lead: 1, pattern: 'CRX,PLM' },
  '50ae':      { ammo: 'ammo-50ae',      cases: 20, out: 18, powder: 3, lead: 2, pattern: 'CRX,PLM' },
  '556':       { ammo: 'ammo-556',       cases: 20, out: 18, powder: 2, lead: 1, pattern: 'CRX,PLM' },
  '762x39':    { ammo: 'ammo-762x39',    cases: 20, out: 18, powder: 2, lead: 1, pattern: 'CRX,PLM' },
  '762x51':    { ammo: 'ammo-762x51',    cases: 20, out: 18, powder: 4, lead: 1, pattern: 'CRX,PLM' },
  '50bmg':     { ammo: 'ammo-50bmg',     cases: 10, out: 9,  powder: 5, lead: 2, pattern: 'CRX,PLM' },
  // shotgun: shot cast from lead, a flax-fiber wad between powder and shot; the slug is cast in one piece (two lead cells)
  '12ga':      { ammo: 'ammo-12ga',      cases: 10, out: 9,  powder: 2, lead: 1, wad: 1, pattern: 'CRX,PLM,F__' },
  '12ga-slug': { ammo: 'ammo-12ga-slug', cases: 10, out: 9,  powder: 2, lead: 2, wad: 1, pattern: 'CRX,PLM,FL_' },
};
const casingOf = (cal) => AT.CASING[cal.split('-')[0]];
// the fresh recipe of each reloaded round (tools/datagen/gen.js AMMO / SPECIAL) for the balance check: [powder cells, lead cells, yield]
const FRESH = {
  '9mm': [1, 1, 30], '45acp': [1, 1, 24], '50ae': [2, 1, 12], '556': [2, 1, 24], '762x39': [2, 1, 20], '762x51': [3, 1, 16],
  '50bmg': [3, 1, 5], '12ga': [2, 1, 12], '12ga-slug': [2, 2, 8],
};
// components and tools (codes without domain)
const COMPONENTS = {
  primingcompound: { yield: 4, altYield: 2 },
  primer: { yield: 16 },
  reloadingpress: { durability: 400 },
  bulletmould: { durability: 300 },
};

const CAL_NAME = { '9mm': '9mm', '45acp': '.45 ACP', '50ae': '.50 AE', '556': '5.56x45mm', '762x39': '7.62x39mm', '762x51': '7.62x51mm', '50bmg': '.50 BMG' };
const CASING_CALS = Object.keys(AT.CASING).filter((c) => AT.CASING[c].startsWith('casing-')).map((c) => c);

function run(ctx) {
  const { w, D, TAB, storage, groundStorable, G, ing, out } = ctx;
  const lang = {};

  // ---------------------------------------------------------------- items
  // spent cases (one variant per caliber; the 12 gauge hull is its own item, the rocket leaves nothing)
  const caseStack = (cal) => (AT.CAL[cal][1] >= 64 ? 64 : 32);
  const casingAttr = {}, casingStack = {}, casingShape = {};
  for (const cal of CASING_CALS) {
    const code = `casing-${cal}`;
    casingStack[code] = caseStack(cal);
    casingShape[code] = { base: `${D}:item/casing/${cal}` };
    casingAttr[code] = Object.assign({ casing: { caliber: cal, ammo: `${D}:ammo-${cal}` } },
      storage(`item/casing/${cal}`, 'Messy12', { shelf: true, groupBy: ['casing-*'] }).attributes);
  }
  w('itemtypes/handloading/casing.json', {
    code: 'casing', class: 'Item',
    variantgroups: [{ code: 'caliber', states: CASING_CALS }],
    behaviors: groundStorable('Messy12'),
    maxstacksizeByType: casingStack,
    shapeByType: casingShape,
    attributesByType: casingAttr,
    materialDensity: 2000,
    creativeinventory: TAB,
  });
  w('itemtypes/handloading/hull.json', {
    code: 'hull', class: 'Item',
    variantgroups: [{ code: 'gauge', states: ['12ga'] }],
    behaviors: groundStorable('Messy12'),
    maxstacksize: 32,
    shape: { base: `${D}:item/casing/12ga` },
    attributes: Object.assign({ casing: { caliber: '12ga', ammo: `${D}:ammo-12ga` } }, storage('item/casing/12ga', 'Messy12', { shelf: true }).attributes),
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
  simple('primer', 'primer', { maxstacksize: 64, materialDensity: 3000 });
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
  // primers: one copper or brass bit (vanilla: chisel + ingot = 20 bits) is drawn into 16 cups and charged with the compound
  R('primer', 'BC', { B: ing('metalbit-*', { allowedVariants: ['copper', 'brass'] }), C: ing(`${D}:primingcompound`) }, out('primer', COMPONENTS.primer.yield));
  // tools
  R('reloadingpress', 'III,_M_,PPP', { I: ing('ingot-*', { allowedVariants: ['iron', 'meteoriciron', 'steel'] }), M: ing(`${D}:gunpart-mechanism-*`, { allowedVariants: ['iron', 'steel'] }), P: ing('plank-*') }, out('reloadingpress'));
  R('bulletmould', 'IS,IS', { I: ing('ingot-*', { allowedVariants: ['copper', 'brass', 'iron'] }), S: ing('stick') }, out('bulletmould'));
  // reloads
  for (const [key, r] of Object.entries(RELOAD)) {
    const cal = key.split('-')[0], cc = casingOf(cal);
    const ings = {
      C: q(ing(`${D}:${cc}`), r.cases), R: q(ing(`${D}:primer`), r.out), P: q(ing('blastingpowder'), r.powder),
      L: ing('ingot-lead'), X: PRESS, M: MOULD,
    };
    const leadCells = r.pattern.split('').filter((c) => c === 'L').length;
    if (leadCells === 1) ings.L = q(ings.L, r.lead);
    else if (leadCells !== r.lead) throw new Error(`reload ${key}: ${r.lead} lead over ${leadCells} cells`);
    if (r.wad) ings.F = q(ing('flaxfibers'), r.wad);
    R(`reload-${key}`, r.pattern, ings, out(r.ammo, r.out));
  }

  // ---------------------------------------------------------------- invariants (fail the generator, not the game)
  for (const [key, r] of Object.entries(RELOAD)) {
    if (!casingOf(key.split('-')[0])) throw new Error('reload without a casing: ' + key);
    if (!(r.out < r.cases)) throw new Error(`reload ${key}: yield ${r.out} must be below the ${r.cases} cases put in`);
    const [fp, fl, fy] = FRESH[key];
    if (r.powder / r.out < 0.85 * fp / fy) throw new Error(`reload ${key}: powder per round below the fresh recipe`);
    if (r.lead / r.out < 0.85 * fl / fy) throw new Error(`reload ${key}: lead per round below the fresh recipe`);
  }
  for (const cal of Object.keys(AT.CASING)) if (!RELOAD[cal]) throw new Error('reloadable caliber without a reload recipe: ' + cal);

  // ---------------------------------------------------------------- lang (names + descriptions)
  for (const cal of CASING_CALS) {
    lang[`item-casing-${cal}`] = `Spent ${CAL_NAME[cal]} Cases`;
    const r = RELOAD[cal];
    lang[`itemdesc-casing-${cal}`] = `Empty brass from fired ${CAL_NAME[cal]} rounds. Reload ${r.cases} of them with primers, blasting powder and lead, using a reloading press and a bullet mould, into ${r.out} rounds.`;
  }
  lang['item-hull-12ga'] = 'Spent 12 Gauge Hulls';
  lang['itemdesc-hull-12ga'] = `Fired shotgun hulls, crimp open. Reload ${RELOAD['12ga'].cases} of them with primers, blasting powder, lead and a flax-fiber wad into ${RELOAD['12ga'].out} buckshot shells or slugs.`;
  lang['item-primer'] = 'Primers';
  lang['itemdesc-primer'] = `Copper percussion caps charged with priming compound; one per reloaded round, shotgun shells included. ${COMPONENTS.primer.yield} from a copper or brass metal bit and one priming compound.`;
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
  return { recipes: recipes.length, items: CASING_CALS.length + 5 };
}

// UI strings of the C# side (server status line, config validation)
const UI_LANG = {
  'admin-status-handloading': 'Handloading: casing recovery {0}, chance {1}',
  'admin-casing-mode-inventory': 'into the inventory',
  'admin-casing-mode-ground': 'dropped on the ground',
  'admin-casing-mode-off': 'off',
  'admin-config-err-casingmode': 'Expected inventory, ground or off.',
};

module.exports = { run, RELOAD, FRESH, COMPONENTS, CASING_CALS, CAL_NAME, casingOf };
