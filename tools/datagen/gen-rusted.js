// Generates the "rusted guns in ruins" data (run AFTER tools/datagen/gen.js and tools/texgen/rust.js; it reads the generated gun items):
//   itemtypes/rustedgun/<id>.json        one rusted variant per gun (class MAItemRustedGun, rust texture overrides)
//   itemtypes/rustedpart.json            rusted mechanism / barrel (loot, accepted by the bench as iron-tier parts)
//   config/rustedloot.json               loot rolls per loot-vessel type (read by MABlockBehaviorRustedLoot)
//   config/ruinloot.json                 extra chest and crate loot (read by RuinChestLoot)
//   config/realworld-ruinloot.json       loot for the ruins of the Real World mod, which reads it (keys: Restoration/RealWorldLoot.cs)
//   patches/lootvessel.json              adds the MARustedLoot behaviour to the vanilla ruin loot vessel
//   (the guide pages are joined from the texts by handbook-layout.js)
//   docs/lang-keys-rusted.json           all lang keys (merged into lang/en.json by gen.js)
// Run: node tools/datagen/gen-rusted.js
const fs = require('fs');
const path = require('path');
const ROOT = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const DOCS = path.resolve(__dirname, '..', '..', 'docs');
const D = 'modernarsenal';
const rd = (rel) => JSON.parse(fs.readFileSync(path.join(ROOT, rel), 'utf8'));
function w(rel, obj) {
  const p = path.join(ROOT, rel);
  fs.mkdirSync(path.dirname(p), { recursive: true });
  fs.writeFileSync(p, JSON.stringify(obj, null, '\t') + '\n');
}

// ---------------------------------------------------------------- tuning
// restoration: seconds and fat per gun category
const BY_CAT = {
  pistol: { seconds: 6, fat: 1 },
  smg: { seconds: 8, fat: 2 },
  shotgun: { seconds: 8, fat: 2 },
  rifle: { seconds: 10, fat: 3 },
  battle: { seconds: 10, fat: 3 },
  sniper: { seconds: 12, fat: 4 },
  lmg: { seconds: 12, fat: 4 },
  launcher: { seconds: 12, fat: 4 },
  hunting: { seconds: 10, fat: 3 },   // v06g-gunpack
};
const DUR_MIN = 0.4, DUR_MAX = 0.6;
// loot: relative weight of each gun inside the "gun" roll (pistols and shotguns common, rifles rarer, Barrett/M249/RPG-7 very rare)
const GUN_WEIGHT = { m9: 18, m1911: 18, deagle: 7, r870: 11, spas12: 4, mp5: 7, ump45: 7, ak47: 8, m4a1: 4, scarh: 2.5, m40a3: 2.5, m249: 0.8, barrett: 0.5, rpg7: 0.5,
  m79: 0.6,   // v06-launchers: M79 very rare
  // v06g-gunpack: farm and hunting guns are common finds, the war guns rare (the Thompson and Garand like the SCAR, the BAR like the M249)
  marlin39a: 12, win21: 6, sw27: 5, marlin336: 5, model70: 3, thompson: 2.5, garand: 2.5, bar: 0.8, lewis: 0.6,   // 0.520: the Lewis, rarer than the BAR
  smle: 3,   // 0.520 (v052-303): the SMLE, a common service rifle (like the Model 70)
  ppsh: 3,   // 0.600 pre.1 (v053-ppsh): the PPSh-41, about six million made (more common than the Thompson)
  mp40: 2.5,   // v053-mp40: the MP40, a common war find like the Thompson
  mosin: 4, svd: 1,   // 0.600 pre.1 (v053-54r): the Mosin, the most common surplus rifle of all (37 million made); the SVD a rare sniper rifle (Barrett 0.5, M40A3 2.5)
  kar98k: 3,   // 0.600 pre.1 (v053-mauser): the Kar98k, a common service rifle (14.6 million made), like the SMLE
  tt33: 6, mg42: 0.6 };   // v0.700: the TT-33, a common war pistol (the M1911A1 18, the Deagle 7); the MG 42 as rare as the Lewis
// loot-vessel rolls: chance = probability per broken vessel of that type (multiplied by RustedGunLootMult)
const AMMO_LOOT = { '9mm': [28, 3, 8], '45acp': [20, 3, 7], '12ga': [16, 2, 5], '762x39': [12, 3, 8], '556': [10, 3, 8], '50ae': [4, 2, 4], '762x51': [6, 2, 5], '50bmg': [1, 1, 2],
  '22lr': [60, 5, 15], '3030': [6, 2, 5], '3006': [6, 2, 5], '357': [8, 3, 8],
  '303': [5, 2, 5],   // 0.520: .303 British (SMLE, Lewis gun)
  '762x25': [5, 3, 8], '762x54r': [7, 2, 5], '792x57': [5, 2, 5] };   // 0.600.0-pre.1: 7.62x25 Tokarev (PPSh-41), 7.62x54R (Mosin, SVD), 7.92x57mm Mauser (Kar98k)   // v06g-gunpack (.22 LR is rimfire: no spent brass, see BRASS_LOOT)
// handloading (v0.4): a handful of spent cases to reload (same weights as the rounds; the hull is the 12 gauge's)
const casingCode = (c) => require('./ammo-types.js').CASING[c];
const BRASS_LOOT = Object.fromEntries(Object.entries(AMMO_LOOT).filter(([c]) => casingCode(c)).map(([c, [wt]]) => [c, [wt, 4, 12]]));   // v06g-gunpack: only calibers that leave a case
// v051 (0.510 loot, docs/reports/v051-loot.md): the starter caliber is weighted up (.22 LR 14 -> 60 of the ammo list, 5-15 rounds), new "rimfire" (spent .22 cases,
// item modernarsenal:casing-22lr from the ammo branch; skipped with one warning while it does not exist) and "primers" groups. Rusted guns and parts unchanged.
const VESSELS = {
  tool: { gun: 0.045, ammo: 0.07, parts: 0.05, brass: 0.06, rimfire: 0.04, primers: 0.03 },
  ore: { ammo: 0.03, parts: 0.04, brass: 0.03, rimfire: 0.02, primers: 0.015 },
};
const CASE_22 = 'casing-22lr';
const PRIMER_LOOT = { 'primer': [5, 6, 14], 'primer-largepistol': [4, 6, 14], 'primer-smallrifle': [3, 6, 14], 'primer-largerifle': [2, 6, 14], 'primer-shotshell': [2, 6, 14] };
// chests, crates and other containers filled by vanilla stack randomizers (ItemStackRandomizer): probability P per roll of that randomizer (config/ruinloot.json, RuinChestLoot.cs)
// v051-bridge: every loose ROUND in ruin loot (vessels, chests, the gun / part bundles) is a corroded round, ammocorroded-<cal> (gen-v07-bridge.js); cases and
// primers stay as they are. The C# loot code swaps a corroded round for the plain one while EnableAmmoTypes is off (CorrodedRounds.LootCode).
const OLD = (cal) => `ammocorroded-${cal}`;
const R = (code, p, min, max, kind) => ({ code: code.includes(':') ? code : `${D}:${code}`, P: p, Min: min, Max: max, Kind: kind || 'ammo' });
const chestPrimers = (k) => [R('primer', 0.010 * k, 6, 14), R('primer-largepistol', 0.008 * k, 6, 14), R('primer-smallrifle', 0.006 * k, 6, 14), R('primer-largerifle', 0.004 * k, 6, 14), R('primer-shotshell', 0.004 * k, 6, 14)];
const weaponList = (parts) => [R(OLD('22lr'), 0.03, 5, 12), R(CASE_22, 0.02, 3, 8), R(OLD('9mm'), 0.015, 3, 6), R(OLD('45acp'), 0.015, 3, 6), R(OLD('12ga'), 0.01, 2, 5), R(OLD('357'), 0.01, 3, 6), R(OLD('3030'), 0.01, 2, 5)]
  .concat(parts ? [R('rustedpart-mechanism', 0.01, 1, 1, 'part'), R('rustedpart-barrel', 0.01, 1, 1, 'part')] : []);
const CHESTS = {
  resource: [R(OLD('22lr'), 0.02, 6, 14), R(CASE_22, 0.02, 3, 10)].concat(chestPrimers(1)),
  gear: [R(CASE_22, 0.012, 3, 8), R(OLD('22lr'), 0.008, 5, 12), R('rustedpart-mechanism', 0.003, 1, 1, 'part'), R('rustedpart-barrel', 0.003, 1, 1, 'part')].concat(chestPrimers(0.5)),
  'materials-mining': [R(OLD('22lr'), 0.03, 6, 14), R(OLD('9mm'), 0.015, 3, 6), R(OLD('45acp'), 0.01, 3, 6), R(OLD('12ga'), 0.01, 2, 5)].concat(chestPrimers(1)),
  copperweapon: weaponList(true), ruinedweapon: weaponList(true), coppertool: weaponList(false),
};

// ---------------------------------------------------------------- guns
const gunDir = path.join(ROOT, 'itemtypes', 'gun');
// v0.700: a gun without a grid recipe (the sawn-off Winchester 21, cut at the bench) has no rusted version: restore the full gun and saw that
const ids = fs.readdirSync(gunDir).filter((f) => f.endsWith('.json')).map((f) => f.replace(/\.json$/, '')).sort()
  .filter((id) => fs.existsSync(path.join(ROOT, 'recipes', 'grid', `gun-${id}.json`)));
const en = rd('lang/en.json');
const lang = {};

function recipeNeeds(id) {
  const r = rd(`recipes/grid/gun-${id}.json`);
  let mech = null, barrel = null;
  for (const ing of Object.values(r.ingredients)) {
    const m = /^modernarsenal:gunpart-(mechanism|barrelshort|barrellong|barrelheavy|launchtube)-(\*|iron|steel)$/.exec(ing.code || '');
    if (!m) continue;
    const tiers = m[2] === '*' ? (ing.allowedVariants || ['iron', 'steel']) : [m[2]];
    if (m[1] === 'mechanism') mech = mech || tiers;
    else barrel = barrel || { kind: m[1], tiers };
  }
  if (!mech || !barrel) throw new Error('recipe of ' + id + ' has no mechanism/barrel');
  return { mech, barrel };
}

const remap = (base, id) => base
  .replace('modernarsenal:item/gun/mat/', 'modernarsenal:item/gun/rust/mat/')
  .replace(`modernarsenal:item/gun/${id}/detail`, `modernarsenal:item/gun/rust/${id}/detail`)
  .replace(/^modernarsenal:item\/gunpart\/(iron|iron-bright)$/, 'modernarsenal:item/gunpart/rust/$1');   // v060-fix-rust: the iron parts' textures (were left clean)

// v060-fix-rust: per-gun material corrections (tools/texgen/rust-materials.js). A palette material the gun has as aluminium points at the
// anodised tile (rust/anod/<mat>); elements overridden one by one get their own texture key in a derived shape shapes/item/rustedgun/<id>.json
// (a copy of the gun's shape with only those faces' texture keys changed; the element names stay, so the view model's parts still match).
const RM = require('../texgen/rust-materials.js');
const matOf = (p) => (/^modernarsenal:item\/gun\/mat\/(.+)$/.exec(p) || [])[1];
const rustTile = (kind, mat) => {
  if (kind !== 'anod') return `modernarsenal:item/gun/rust/mat/${kind}`;
  if (!RM.ANOD_TILES.includes(mat)) throw new Error(`gen-rusted: no anodised rust tile for ${mat} (add it to ANOD_TILES in tools/texgen/rust-materials.js)`);
  return `modernarsenal:item/gun/rust/anod/${mat}`;
};
const RUSTED_SHAPES = path.join(ROOT, 'shapes', 'item', 'rustedgun');
function rustedLook(id, g) {
  const textures = {};
  for (const [k, v] of Object.entries(g.textures)) {
    const mat = matOf(v.base), kind = mat && RM.MAT[id] && RM.MAT[id][mat];
    textures[k] = { base: kind ? rustTile(kind, mat) : remap(v.base, id) };
  }
  const rules = RM.EL[id];
  if (!rules) { if (fs.existsSync(path.join(RUSTED_SHAPES, id + '.json'))) fs.unlinkSync(path.join(RUSTED_SHAPES, id + '.json')); return { shape: g.shape, textures }; }
  const shapeRel = g.shape.base.replace(/^modernarsenal:/, '');
  const shape = rd(`shapes/${shapeRel}.json`);
  let changed = 0, matched = 0;
  const walk = (els) => { for (const e of els || []) {
    const kind = RM.override(id, null, e.name);
    if (kind) matched++;
    if (kind) for (const f of Object.values(e.faces || {})) {
      if (!f || !f.texture || f.texture === '#detail') continue;
      const key = f.texture.slice(1), mat = matOf(g.textures[key] ? g.textures[key].base : shape.textures[key]);
      if (!mat) continue;
      const nk = `rust-${kind === 'anod' ? 'anod-' + mat : kind}`;
      textures[nk] = { base: rustTile(kind, mat) };
      shape.textures[nk] = textures[nk].base;
      f.texture = '#' + nk; changed++;
    }
    walk(e.children);
  } };
  walk(shape.elements);
  if (!matched) throw new Error(`gen-rusted: the element overrides of ${id} (rust-materials.js EL) match no element of its shape`);
  if (!changed) { if (fs.existsSync(path.join(RUSTED_SHAPES, id + '.json'))) fs.unlinkSync(path.join(RUSTED_SHAPES, id + '.json')); return { shape: g.shape, textures }; }   // detail regions only (rust.js)
  fs.mkdirSync(RUSTED_SHAPES, { recursive: true });
  fs.writeFileSync(path.join(RUSTED_SHAPES, id + '.json'), JSON.stringify(shape, null, 1));
  return { shape: Object.assign({}, g.shape, { base: `modernarsenal:item/rustedgun/${id}` }), textures };
}

for (const id of ids) {
  const g = rd(`itemtypes/gun/${id}.json`);
  const fa = g.attributes.firearm;
  const cat = BY_CAT[fa.category];
  if (!cat) throw new Error('unknown category ' + fa.category);
  const need = recipeNeeds(id);
  const attrs = JSON.parse(JSON.stringify(g.attributes));
  delete attrs.firearm;   // no firearm block: nothing treats this as a weapon
  attrs.rusted = {
    gun: `${D}:gun-${id}`,
    mechTiers: need.mech,
    barrel: need.barrel.kind,
    barrelTiers: need.barrel.tiers,
    fat: cat.fat,
    seconds: cat.seconds,
    durMin: DUR_MIN,
    durMax: DUR_MAX,
  };
  const look = rustedLook(id, g), textures = look.textures;
  const out = {
    code: `rustedgun-${id}`,
    class: 'MAItemRustedGun',
    maxstacksize: 1,
    shape: look.shape,
    creativeinventory: g.creativeinventory,
    attributes: attrs,
    behaviors: g.behaviors,
    heldTpIdleAnimation: fa.holdAnimation || 'holdinglanternrighthand',
    guiTransform: g.guiTransform,
    tpHandTransform: g.tpHandTransform,
    groundTransform: g.groundTransform,
    textures,
  };
  w(`itemtypes/rustedgun/${id}.json`, out);

  const name = en[`item-gun-${id}`] || id;
  lang[`item-rustedgun-${id}`] = `Rusted ${name}`;
  lang[`itemdesc-rustedgun-${id}`] = `A pre-storm ${name}, seized solid with rust. Beyond firing as it is, but a gunsmith could still bring it back.`;
}

// ---------------------------------------------------------------- rusted parts
const gp = rd('itemtypes/gunpart.json');
const PARTS = { mechanism: 'gunpart-mechanism-iron', barrel: 'gunpart-barrelshort-iron' };
const part = {
  code: 'rustedpart',
  class: 'Item',
  variantgroups: [{ code: 'type', states: Object.keys(PARTS) }],
  behaviors: gp.behaviors,
  creativeinventory: gp.creativeinventory,
  attributesByType: {}, shapeByType: {}, guiTransformByType: {}, tpHandTransformByType: {}, groundTransformByType: {}, texturesByType: {},
};
for (const [kind, src] of Object.entries(PARTS)) {
  const t = `rustedpart-${kind}`;
  const at = JSON.parse(JSON.stringify(gp.attributesByType[src]));
  if (at.handbook) at.handbook = { groupBy: ['rustedpart-*'] };
  part.attributesByType[t] = at;
  part.shapeByType[t] = gp.shapeByType[src];
  part.guiTransformByType[t] = gp.guiTransformByType[src];
  part.tpHandTransformByType[t] = gp.tpHandTransformByType[src];
  part.groundTransformByType[t] = gp.groundTransformByType[src];
  const tx = {};
  for (const [k, v] of Object.entries(gp.texturesByType[src])) tx[k] = { base: remap(v.base, '') };
  part.texturesByType[t] = tx;
  // v060-fix-items: the first-person hold, as the clean part's
  const fp = gp.attributes && gp.attributes.maFpHand && gp.attributes.maFpHand[src];
  if (fp) ((part.attributes || (part.attributes = { maFpHand: {} })).maFpHand)[t] = fp;
}
w('itemtypes/rustedpart.json', part);
Object.assign(lang, {
  'item-rustedpart-mechanism': 'Rusted Firing Mechanism',
  'itemdesc-rustedpart-mechanism': 'A seized firing mechanism salvaged from the ruins. The bench can clean it up and use it as an iron-grade mechanism in a restoration.',
  'item-rustedpart-barrel': 'Rusted Barrel',
  'itemdesc-rustedpart-barrel': 'A pitted barrel salvaged from the ruins. The bench can clean it up and use it as an iron-grade barrel in a restoration (not for launch tubes).',
});

// ---------------------------------------------------------------- loot table
const gunGroup = ids.map((id) => ({ code: `${D}:rustedgun-${id}`, weight: GUN_WEIGHT[id] ?? 1, min: 1, max: 1 }));
// v07-bridge: the corroded ammo roll gives the corroded rounds (ammocorroded-<cal>, gen-v07-bridge.js); the loot code swaps them for plain rounds when ammo types are off
const ammoGroup = Object.entries(AMMO_LOOT).map(([c, [wt, mn, mx]]) => ({ code: `${D}:${OLD(c)}`, weight: wt, min: mn, max: mx }));
const brassGroup = Object.entries(BRASS_LOOT).map(([c, [wt, mn, mx]]) => ({ code: `${D}:${casingCode(c)}`, weight: wt, min: mn, max: mx }));
const partGroup = [{ code: `${D}:rustedpart-mechanism`, weight: 1, min: 1, max: 1 }, { code: `${D}:rustedpart-barrel`, weight: 1, min: 1, max: 1 }];
// v051 bundles: a rusted gun in a vessel usually brings rounds of its caliber (about half to one magazine, capped for big calibers), sometimes spent cases;
// a rusted part has no caliber, so it brings a plausible mix (about 45%). Companions are rolled in the same vessel (scaled by RuinAmmoLootMult only).
const CAP = { '22lr': 15, '9mm': 12, '45acp': 10, '357': 6, '3030': 6, '3006': 6, '762x39': 10, '556': 10, '762x51': 6, '50ae': 4, '50bmg': 2, '12ga': 5, '303': 6, '762x25': 12, '762x54r': 6, '792x57': 6 };
const GUN_CHANCE = 0.8, GUN_CASE_CHANCE = 0.25, PART_CHANCE = 0.45;
const caseOf = (c) => (c === '22lr' ? CASE_22 : casingCode(c));
const companions = {};
for (const id of ids) {
  const fa = rd(`itemtypes/gun/${id}.json`).attributes.firearm;
  const cal = fa.caliber;
  if (!CAP[cal]) continue;   // rocket and 40 mm rounds are never in loot
  const hi = Math.min(CAP[cal], fa.magSize), lo = Math.min(hi, Math.max(1, Math.round(fa.magSize / 2)));
  const groups = [{ name: 'matching rounds', chance: GUN_CHANCE, kind: 'ammo', entries: [{ code: `${D}:${OLD(cal)}`, weight: 1, min: lo, max: hi }] }];   // v051-bridge: corroded
  if (caseOf(cal)) groups.push({ name: 'matching cases', chance: GUN_CASE_CHANCE, kind: 'ammo', entries: [{ code: `${D}:${caseOf(cal)}`, weight: 1, min: Math.max(1, Math.floor(lo / 2)), max: Math.max(1, Math.ceil(hi * 0.6)) }] });
  companions[`${D}:rustedgun-${id}`] = groups;
}
const partMix = (cals) => cals.flatMap((c) => [{ code: `${D}:${OLD(c)}`, weight: AMMO_LOOT[c][0], min: 3, max: 8 }].concat(caseOf(c) ? [{ code: `${D}:${caseOf(c)}`, weight: Math.round(AMMO_LOOT[c][0] * 4) / 10, min: 3, max: 8 }] : []));
companions[`${D}:rustedpart-mechanism`] = [{ name: 'some rounds', chance: PART_CHANCE, kind: 'ammo', entries: partMix(['9mm', '45acp', '12ga', '556', '762x39', '22lr', '3030']) }];
companions[`${D}:rustedpart-barrel`] = [{ name: 'some rounds', chance: PART_CHANCE, kind: 'ammo', entries: partMix(['9mm', '45acp', '22lr', '3030', '3006', '556', '762x51']) }];
const vessels = {};
for (const [type, rolls] of Object.entries(VESSELS)) {
  vessels[type] = [];
  if (rolls.gun) vessels[type].push({ name: 'rusted gun', chance: rolls.gun, entries: gunGroup });
  if (rolls.ammo) vessels[type].push({ name: 'corroded ammo', chance: rolls.ammo, kind: 'ammo', entries: ammoGroup });
  if (rolls.brass) vessels[type].push({ name: 'spent brass', chance: rolls.brass, kind: 'ammo', entries: brassGroup });
  if (rolls.rimfire) vessels[type].push({ name: 'spent rimfire', chance: rolls.rimfire, kind: 'ammo', entries: [{ code: `${D}:${CASE_22}`, weight: 1, min: 4, max: 10 }] });
  if (rolls.primers) vessels[type].push({ name: 'primers', chance: rolls.primers, kind: 'ammo', entries: Object.entries(PRIMER_LOOT).map(([c, [wt, mn, mx]]) => ({ code: `${D}:${c}`, weight: wt, min: mn, max: mx })) });
  if (rolls.parts) vessels[type].push({ name: 'rusted parts', chance: rolls.parts, entries: partGroup });
}
// v051-bridge: every round code in the loot must be a corroded round that gen-v07-bridge.js makes (CALIBERS = CorrodedRounds.Calibers); no plain round is left
{
  const corrodedCals = new Set(require('./gen-v07-bridge.js').CALIBERS);
  const codes = [...Object.values(vessels).flat(), ...Object.values(companions).flat()].flatMap((g) => g.entries.map((e) => e.code))
    .concat(Object.values(CHESTS).flat().map((e) => e.code));
  for (const c of codes) {
    const p = c.split(':')[1];
    if (p.startsWith('ammo-')) throw new Error(`gen-rusted: plain round ${c} in ruin loot (should be ${D}:ammocorroded-...)`);
    if (p.startsWith('ammocorroded-') && !corrodedCals.has(p.slice('ammocorroded-'.length))) throw new Error(`gen-rusted: ${c} has no corroded variant in gen-v07-bridge.js`);
  }
}
w('config/rustedloot.json', { vessels, companions });
w('config/ruinloot.json', { randomizers: CHESTS });

// ---------------------------------------------------------------- Real World's ruins (docs/API_NOTES.md, "Ruin loot for Real World")
// config/realworld-ruinloot.json: the entries the Real World mod (mod id realworld) reads and places in its ruined buildings; its format is that mod's contract,
// version 1. Every entry rolls once per building of its kinds. Real World gives the codes as written, so each entry also names world config keys that
// Restoration/RealWorldLoot.cs sets from the server options: ruinGunMult / ruinAmmoMult / ruinGunAmmoMult (the rounds beside a gun), and loot-<item> = 0 for an item this world does not give (disabled
// gun, past the gun era, the other ammo mode, corroded or plain rounds). So the rounds are listed as corroded AND plain, per caliber AND per Simple Ammo class.
// Gun weights: what people on the US West Coast had (hunting rifles, shotguns, handguns far ahead of military arms). A gun left out is never found there.
const RW_HOME = { r870: 20, marlin39a: 16, m1911: 14, m9: 10, marlin336: 10, model70: 10, sw27: 8, win21: 4, mosin: 3, garand: 2, smle: 1.5, kar98k: 1.2, deagle: 1, ak47: 1, m4a1: 1, spas12: 0.5,
  m40a3: 0.3, scarh: 0.2, barrett: 0.15, thompson: 0.15, ump45: 0.1, mp5: 0.1, svd: 0.1, mp40: 0.08, ppsh: 0.08, bar: 0.05, lewis: 0.03,
  tt33: 1, mg42: 0.02 };   // v0.700
// gun = chance of a rusted gun per building; rusted parts are as likely. Ammunition finds are about five times that: 3x rounds, 1.2x spent cases, 0.8x primers
// (only where people reload), each capped at 0.25. gunshop, outdoor, police and military come beside the broader kinds (a police station is also civic).
const RW_CAP = 0.25, RW_ROUNDS = 3, RW_CASES = 1.2, RW_PRIMERS = 0.8;
const RW_PLACES = [
  { kinds: ['home', 'industrial'], gun: 0.002, primers: true, guns: RW_HOME },
  { kinds: ['farm'], gun: 0.004, primers: true, guns: { marlin39a: 22, r870: 22, marlin336: 20, model70: 12, win21: 8, sw27: 6, m1911: 4, m9: 2, mosin: 2, garand: 1.5, smle: 1.5, kar98k: 1, ak47: 0.5 } },
  { kinds: ['commercial', 'big'], gun: 0.003, guns: { r870: 20, m9: 20, m1911: 18, sw27: 14, win21: 3, marlin39a: 3, marlin336: 2, model70: 2, deagle: 1, spas12: 0.5, m4a1: 0.3 } },
  { kinds: ['civic'], gun: 0.001, guns: { r870: 20, marlin39a: 16, m1911: 14, m9: 10, marlin336: 10, model70: 10, sw27: 8, win21: 4 } },   // schools, churches, hospitals: rare, civilian guns only (a police station is also 'police')
  { kinds: ['outdoor'], gun: 0.05, primers: true, guns: { marlin39a: 20, model70: 20, r870: 18, marlin336: 16, win21: 10, sw27: 4, m1911: 3, m9: 3, mosin: 3, garand: 1, smle: 1, kar98k: 1 } },
  { kinds: ['gunshop'], gun: 0.15, primers: true, guns: Object.assign({}, RW_HOME, { deagle: 3, ak47: 3, m4a1: 3, garand: 3, spas12: 1, m40a3: 1, scarh: 1, barrett: 0.6, svd: 0.4, thompson: 0.4, mp40: 0.3, ppsh: 0.3 }) },
  { kinds: ['police'], gun: 0.1, guns: { r870: 26, m9: 26, m4a1: 10, m1911: 8, sw27: 8, mp5: 7, ump45: 4, m40a3: 3, spas12: 0.5, thompson: 0.3 } },
  { kinds: ['military'], gun: 0.1, guns: { m4a1: 26, m9: 24, m249: 8, r870: 6, m40a3: 4, scarh: 4, m1911: 4, m79: 3, barrett: 2, mp5: 2, garand: 1, ak47: 0.5, rpg7: 0.4, bar: 0.3 } },
];
const RW_22 = 2;   // .22 LR is found twice as often as its share of the guns
{
  const SA = rd('config/simpleammo.json');
  const classes = Object.values(SA.classes).filter((c) => c.reference);
  const calOf = Object.fromEntries(ids.map((id) => [id, rd(`itemtypes/gun/${id}.json`).attributes.firearm.caliber]));
  const entries = [], num = (x) => +x.toPrecision(4);
  // A gun brings its own rounds (always, the user's wish: the vessels do at 80 %) and sometimes spent cases, as many as in a vessel. In a building they replace the
  // loose ones of the same group. Every form of the item is listed (corroded, plain, per caliber, per Simple Ammo class); the loot-<item> keys leave one.
  const beside = (gunPath) => {
    const list = [], [rounds, cases] = (companions[`${D}:${gunPath}`] || []).map((g) => g.entries[0]);
    const add = (code, chance, group, e) => list.push({ code, chance, min: e.min, max: e.max, group, scaleBy: [`${D}:ruinGunAmmoMult`, code.replace(':', ':loot-')] });
    const forms = (code, prefix) => { const cal = code.slice(`${D}:${prefix}`.length), c = classes.find((x) => x.calibers.includes(cal)); return c && code.startsWith(`${D}:${prefix}`) ? [cal, c.key] : [cal]; };
    if (rounds) for (const prefix of ['ammocorroded-', 'ammo-']) for (const k of forms(rounds.code, 'ammocorroded-')) add(`${D}:${prefix}${k}`, 1, 'rounds', rounds);
    if (cases) { add(cases.code, GUN_CASE_CHANCE, 'cases', cases); for (const k of forms(cases.code, 'casing-').slice(1)) add(`${D}:casing-${k}`, GUN_CASE_CHANCE, 'cases', cases); }
    return list;
  };
  // Of one group Real World places the first entry, in file order, that wins its roll. The chance is therefore raised by what the entries before it took, so that
  // each entry ends up with its share of the rate. before = the share already taken (the entries that both ammo modes have come first).
  const roll = (kinds, group, mult, rate, list, total, before = 0) => {
    for (const e of list.slice().sort((a, b) => b.wt - a.wt || (a.path < b.path ? -1 : 1))) {
      const p = rate * e.wt / total;
      entries.push({ code: `${D}:${e.path}`, kinds, chance: num(p / (1 - before)), min: e.min, max: e.max, group, scaleBy: [`${D}:${mult}`].concat(mult === 'ruinGunMult' && group === 'part' ? [] : [`${D}:loot-${e.path}`]) });
      const w = group === 'gun' ? beside(e.path) : [];
      if (w.length) entries[entries.length - 1].with = w;
      before += p;
    }
    return before;
  };
  const sum = (l) => l.reduce((a, e) => a + e.wt, 0);
  // items: { wt, min, max, path, cls }; cls = the item that replaces it in a Simple Ammo world (null = the same item in both)
  const both = (kinds, group, rate, items) => {
    const total = sum(items);
    const taken = roll(kinds, group, 'ruinAmmoMult', rate, items.filter((e) => !e.cls), total);
    roll(kinds, group, 'ruinAmmoMult', rate, items.filter((e) => e.cls), total, taken);
    const merged = [...new Set(items.map((e) => e.cls).filter(Boolean))].map((path) => {
      const m = items.filter((e) => e.cls === path), wt = sum(m), mean = (k) => Math.round(m.reduce((a, e) => a + e.wt * e[k], 0) / wt);
      return { path, wt, min: mean('min'), max: mean('max') };
    });
    roll(kinds, group, 'ruinAmmoMult', rate, merged, total, taken);
  };
  for (const pl of RW_PLACES) {
    for (const id of Object.keys(pl.guns)) if (!ids.includes(id)) throw new Error('gen-rusted: Real World loot names an unknown gun ' + id);
    const guns = Object.entries(pl.guns).map(([id, wt]) => ({ path: 'rustedgun-' + id, wt, min: 1, max: 1 }));
    roll(pl.kinds, 'gun', 'ruinGunMult', pl.gun, guns, sum(guns));
    roll(pl.kinds, 'part', 'ruinGunMult', pl.gun, Object.keys(PARTS).map((t) => ({ path: 'rustedpart-' + t, wt: 1, min: 1, max: 1 })), 2);
    // the ammunition found in a place fits the guns found there
    const cals = {};
    for (const [id, wt] of Object.entries(pl.guns)) if (AMMO_LOOT[calOf[id]]) cals[calOf[id]] = (cals[calOf[id]] || 0) + wt * (calOf[id] === '22lr' ? RW_22 : 1);
    const perCal = (path, stack) => Object.entries(cals).map(([cal, wt]) => {
      const c = classes.find((x) => x.calibers.includes(cal)), [min, max] = stack(cal);
      return { path: path(cal), wt, min, max, cls: c ? path(c.key) : null };
    });
    const rounds = Math.min(RW_CAP, pl.gun * RW_ROUNDS);
    for (const prefix of ['ammocorroded-', 'ammo-']) both(pl.kinds, 'rounds', rounds, perCal((k) => prefix + k, (cal) => AMMO_LOOT[cal].slice(1)));
    both(pl.kinds, 'cases', Math.min(RW_CAP, pl.gun * RW_CASES), perCal((k) => (classes.some((c) => c.key === k) ? 'casing-' + k : caseOf(k)), () => [4, 12]));
    if (pl.primers) both(pl.kinds, 'primers', Math.min(RW_CAP, pl.gun * RW_PRIMERS), Object.entries(PRIMER_LOOT).map(([path, [wt, min, max]]) => ({ path, wt, min, max, cls: (classes.find((c) => c.primersReplaced.includes(path)) || {}).primer || null })));
  }
  const missing = ids.filter((id) => !RW_PLACES.some((pl) => pl.guns[id]));
  if (missing.length) throw new Error('gen-rusted: no place in Real World has ' + missing.join(', ') + ' (add it to RW_PLACES)');
  // one entry per line
  fs.writeFileSync(path.join(ROOT, 'config', 'realworld-ruinloot.json'), '{\n\t"version": 1,\n\t"entries": [\n' + entries.map((e) => '\t\t' + JSON.stringify(e)).join(',\n') + '\n\t]\n}\n');
}

// the vanilla vessel only gets a block behaviour (MARustedLoot adds the rolls above when a vessel is broken; an 'add' patch coexists with other mods)
w('patches/lootvessel.json', [{
  op: 'add',
  path: '/behaviors/-',
  value: { name: 'MARustedLoot' },
  file: 'game:blocktypes/clay/lootvessel.json',
  side: 'Universal',
  dependsOn: [{ modid: 'survival' }],
}]);

// ---------------------------------------------------------------- handbook + lang
const HB = [
  '<strong>Rusted guns</strong><br><i>Relics of the old world.</i><br><br>',
  'Before the Rust storms, people stocked the ruins with firearms. Some of them are still there: smash the clay loot vessels in ruins and dungeons and, now and then, a <strong>rusted gun</strong> falls out. Pistols and shotguns are the most common, rifles are rarer, and the Barrett, the M249 and the RPG-7 are almost never found. Vessels also hold a few rounds of old ammunition and <strong>rusted parts</strong> (firing mechanisms and barrels).<br><br>',
  '<strong>Ammunition in the ruins</strong><br>A rusted gun seldom lies alone: most of the time a few old rounds of its caliber turn up in the same vessel, and sometimes spent cases too. Every round found in the ruins is <a href="handbook://modernarsenal-corroded">corroded</a>: it still fires, but it misfires now and then and hits a little softer. Loose finds are rare but worth the search. Corroded <strong>.22 LR</strong> rounds and spent <strong>.22 cases</strong> (they melt down to brass) are the most common, and <strong>primers</strong> turn up now and then. Chests and crates in underground ruins, translocator sites and ruined houses can hold the same: a handful of rounds, spent cases, primers and, rarely, a rusted gun part. Expect a small find every hour or two of exploring and a rusted gun every dozen hours or so. Only newly generated ruins carry the chest loot.<br><br>',
  'A rusted gun cannot be fired and its tooltip lists what it needs. You can only restore it at a <strong>Gunsmith Bench</strong>.<br><br>',
  '<strong>Restoring a gun</strong><br>1. Put the rusted gun in the bench\'s firearm slot: the restore panel appears.<br>2. Fill the three part slots: a <strong>firing mechanism</strong>, a <strong>barrel</strong> of the right type, and <strong>fat</strong> (1 to 4, bigger guns need more). Iron-tier guns (M1911A1, Remington 870, Winchester Model 21, Marlin 39A) take iron or steel parts, steel-tier guns (all the others, including the M9, MP5, UMP45 and AK-47) need steel parts. A rusted part from the ruins counts as an iron part, but never for a steel-tier gun or a launch tube. A part smithed from meteoric iron is an iron part too; with a meteoric mechanism and barrel the restored gun gets the faint blue-grey of a meteoric gun.<br>3. Put a <strong>Gun Repair Kit</strong> in the kit slot. A restoration takes 2 of the 4 uses of the kit (it needs at least 2 left); the bench tells you how many remain.<br>4. Press <strong>Restore</strong>. The bench works for 6 to 12 seconds (longer for heavier guns); the slots are locked meanwhile, and nothing is used up unless the gun comes out.<br><br>',
  'The result is the real gun at 40 to 60 percent durability, still <strong>worn</strong>: it jams noticeably more often until you repair it fully once with a Gun Repair Kit at the bench. Then it is a normal gun.<br><br>',
  '<strong>Server settings</strong><br>RustedGunLoot (true/false) turns all of the ruin loot on or off and RustedGunLootMult scales how often it appears (0 = never, 2 = twice as often). RuinAmmoLootMult scales only the ammunition, cases and primers (on top of RustedGunLootMult; 0 = no loose ammunition). They are in ModConfig/modernarsenal.json; the chest loot is read when the server starts.',
].join('');
Object.assign(lang, {
  'handbook-rusted-title': 'Modern Arsenal: Rusted Guns',
  'rusted-tt-cannot-fire': 'Rusted solid: cannot be fired.',
  'rusted-tt-restore': 'Restore it at a Gunsmith Bench.',
  'rusted-tt-needs': 'Restoration needs:',
  'rusted-tt-result': 'Result: the working gun at {0}-{1}% durability, worn until fully repaired once.',
  'rusted-tier-iron': 'iron or steel',
  'rusted-tier-steel': 'steel',
  'rusted-need-kit': 'Gun Repair Kit (2 of its 4 uses)',
  'rusted-need-mech': '{0} firing mechanism',
  'rusted-need-barrel': '{0} {1}',
  'rusted-need-fat': '{0}x fat',
  'rusted-barrel-barrelshort': 'short barrel',
  'rusted-barrel-barrellong': 'long barrel',
  'rusted-barrel-barrelheavy': 'heavy barrel',
  'rusted-barrel-launchtube': 'launch tube',
  // keys the bench code already used but no lang file defined (found by validate-refs)
  'bench-slots-supported': 'Slots: {0}',
  'bench-slot-short-optic': 'Optic',
  'bench-slot-short-muzzle': 'Muzzle',
  'bench-slot-short-magazine': 'Mag',
  'bench-slot-short-underbarrel': 'Under',
  'bench-help-open': 'Open',
  'bench-help-open-armed': 'Open (while holding a gun)',
  'bench-part-short-mechanism': 'Mechanism',
  'bench-part-short-barrel': 'Barrel',
  'bench-part-short-fat': 'Fat',
  'bench-rusted-info': 'Rusted: restore it before it can take attachments.',
  'bench-restore': 'Restore',
  'bench-restore-title': 'Restoration',
  'bench-restore-time': 'Takes {0} seconds.',
  'bench-restore-hint': 'Add the parts, fat and a Gun Repair Kit, then press Restore.',
  'bench-restore-ready': 'Ready: press Restore.',
  'bench-restoring': 'Restoring... {0}%',
  'tooltip-worn': 'Worn: jams more often until fully repaired once at a Gunsmith Bench',
  'bench-worn': 'WORN: jams more often until fully repaired once',
  'bench-err-restore-no-gun': 'Place a rusted gun on the bench first.',
  'bench-err-restore-mech': 'It needs the right firing mechanism in the Mechanism slot.',
  'bench-err-restore-barrel': 'It needs the right barrel in the Barrel slot.',
  'bench-err-restore-fat': 'It needs more fat in the Fat slot.',
  'bench-err-restore-gun-missing': 'This gun cannot be restored on this server.',
  'bench-err-part-mechanism': 'Only firing mechanisms fit here.',
  'bench-err-part-barrel': 'Only barrels and launch tubes fit here.',
  'bench-err-part-fat': 'Only fat fits here.',
});
// 0.510 loot: the changed handbook text lives in its own lang file (normal lang files never change an existing en.json value, so it is also written there)
fs.writeFileSync(path.join(DOCS, 'lang-keys-v051-loot.json'), JSON.stringify({ 'handbook-rusted-text': HB }, null, 2) + '\n');
{ const enPath = path.join(ROOT, 'lang', 'en.json'); const en2 = JSON.parse(fs.readFileSync(enPath, 'utf8')); if (en2['handbook-rusted-text'] !== HB) { en2['handbook-rusted-text'] = HB; fs.writeFileSync(enPath, JSON.stringify(en2, null, '\t') + '\n'); } }
fs.writeFileSync(path.join(DOCS, 'lang-keys-rusted.json'), JSON.stringify(lang, null, 2) + '\n');
console.log('rusted: guns', ids.length, 'lang keys', Object.keys(lang).length);
