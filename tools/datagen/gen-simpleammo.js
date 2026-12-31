#!/usr/bin/env node
'use strict';
// v053-simpleammo: the class rounds of the "Simple Ammo" world setting (worldconfig.json maSimpleAmmo; config/simpleammo.json; docs/reports/v053-simpleammo.md).
//   itemtypes/simpleammo/<code>.json           one file per item, no variant groups (the codes ammo-pistol, ammo-pistol-hp, casing-rifle-worn ... never clash
//                                              with the variant codes of ammo.json / casing.json): class rounds, corroded class rounds, class cases (3 wear
//                                              tiers), class case dies and the class primers. Each is a copy of the class's REFERENCE caliber item
//                                              (config/simpleammo.json "reference": 9mm for pistol, 7.62x51 for rifle): same model, transforms, storage,
//                                              stack size and case data, with the tray / label / die band / primer label in the class colour
//                                              (tools/texgen-misc.js). The rounds carry no load name, velocity or energy: a class round fires as the
//                                              gun's own load (Shared/SimpleAmmoRules.cs, AmmoProps.ForGun).
//   recipes/grid/simpleammo/*.json             drawing class cases, iron and crude press reloads per load and wear tier, the class primers, the pull-down of a
//   recipes/smithing/casedie-<class>.json      corroded class round: the reference caliber's recipes (tools/datagen/gen-handloading.js data) with the class items.
//   patches/traders-simpleammo.json            the class rows of the trade lists (from patches/traders.json: every ammo / case row of a mapped caliber becomes the
//                                              class row, first row of a class item per list wins).
//   (the "Simple Ammo" handbook section of every gun of a class is patched in by gen-guide.js; only its text comes from here)
//   + docs/lang-keys-v053-simpleammo.json
// Both item sets are ALWAYS registered; the server removes the recipes of the other mode before the clients get them and filters loot, traders and the
// starting kit (Shared/SimpleAmmoSystem.cs). Run after gen.js, gen-rusted.js and gen-v07-bridge.js (reads the generated ammo, corroded, casing, case die and
// primer items) and before gen-guide.js / merge-lang.js.
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..');
const MOD = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const D = 'modernarsenal';
const SA = JSON.parse(fs.readFileSync(path.join(MOD, 'config', 'simpleammo.json'), 'utf8'));
const AT = require('./ammo-types.js');
const BD = require('./ballistics-data.js');
const HL = require('./gen-handloading.js');
const BR = require('./gen-v07-bridge.js');

const rd = (rel) => JSON.parse(fs.readFileSync(path.join(MOD, rel), 'utf8'));
function w(rel, obj) {
  const p = path.join(MOD, rel);
  fs.mkdirSync(path.dirname(p), { recursive: true });
  fs.writeFileSync(p, JSON.stringify(obj, null, '\t') + '\n');
}

// ---------------------------------------------------------------- the data
// classes with items of their own (a class whose key is a caliber keeps that caliber's items)
const CLASSES = Object.entries(SA.classes).filter(([, c]) => c.reference).map(([id, c]) => Object.assign({ id }, c));
const NAME = { pistol: 'Pistol', rifle: 'Rifle' };
const LOWER = { pistol: 'pistol', rifle: 'rifle' };
// caliber -> class (every mapped caliber, also the ones no gun fires yet)
const CLASS_OF = {};
for (const [id, c] of Object.entries(SA.classes)) for (const cal of c.calibers) CLASS_OF[cal] = Object.assign({ id }, c);
const classOfCal = (cal) => CLASS_OF[(SA.caliberAlias || {})[cal] || cal];

// the class type a native load maps to (loot, traders): the same type when the class has it, else the class type whose fallback list names it, else fmj
function classType(cls, type) {
  if (!cls.types || cls.types.includes(type)) return type;
  for (const t of cls.types) if ((SA.typeFallback[t] || []).includes(type)) return t;
  return 'fmj';
}
// "modernarsenal:ammo-9mm-hp" -> "modernarsenal:ammo-pistol-hp" (ammo, corroded rounds and cases of a caliber of a class with items); null = no class item
function classCode(code) {
  const p = code.replace(/^modernarsenal:/, '');
  let m = /^ammo-([^-]+)(?:-(.+))?$/.exec(p);
  if (m) { const c = classOfCal(m[1]); if (!c || !c.reference) return null; const t = classType(c, m[2] || 'fmj'); return `${D}:${AT.codeOf(c.key, t)}`; }
  m = /^ammocorroded-([^-]+)$/.exec(p);
  if (m) { const c = classOfCal(m[1]); return c && c.reference ? `${D}:ammocorroded-${c.key}` : null; }
  m = /^casing-([^-]+)(-worn|-tired)?$/.exec(p);
  if (m) { const c = classOfCal(m[1]); return c && c.reference ? `${D}:casing-${c.key}${m[2] || ''}` : null; }
  return null;
}

// VS-style "ByType" resolution of one variant of a generated item type: exact key first, then wildcard keys in file order
const glob = (pat, s) => new RegExp('^' + pat.split('*').map((x) => x.replace(/[.+?^${}()|[\]\\]/g, '\\$&')).join('.*') + '$').test(s);
function resolveVariant(json, fullCode) {
  const o = {};
  for (const [k, v] of Object.entries(json)) {
    if (k === 'variantgroups' || k === 'variantGroups' || k === 'code') continue;
    if (k.endsWith('ByType') && v && typeof v === 'object' && !Array.isArray(v)) {
      let hit;
      if (Object.prototype.hasOwnProperty.call(v, fullCode)) hit = v[fullCode];
      else { const key = Object.keys(v).find((p) => p.includes('*') && glob(p, fullCode)); if (key !== undefined) hit = v[key]; }
      if (hit !== undefined) {
        // as VS does: a ByType object merges into the plain key (attributes + attributesByType), in either file order
        const key = k.slice(0, -'ByType'.length), val = JSON.parse(JSON.stringify(hit));
        o[key] = isObj(o[key]) && isObj(val) ? Object.assign(o[key], val) : val;
      }
    } else {
      const val = JSON.parse(JSON.stringify(v));
      o[k] = isObj(o[k]) && isObj(val) ? Object.assign(val, o[k]) : val;
    }
  }
  // v060-fix-items: the first-person hold map (attributes.maFpHand, keyed by item code) narrows to this item's own entry
  const fp = o.attributes && o.attributes.maFpHand;
  if (fp) { if (fp[fullCode]) o.attributes.maFpHand = { '*': fp[fullCode] }; else if (!fp['*']) delete o.attributes.maFpHand; }
  return o;
}
const isObj = (v) => v && typeof v === 'object' && !Array.isArray(v);
// an item file with code first (VS reads any order; this keeps the files readable)
const itemFile = (code, body) => Object.assign({ code }, body);
// texture block: the shape's own keys, with per-key overrides (the class colours)
function retexture(item, rename) {
  const t = item.textures || {};
  for (const [k, v] of Object.entries(rename)) if (t[k]) t[k] = { base: v };
  item.textures = t;
  return item;
}

const AMMO = rd('itemtypes/ammo.json'), CORRODED = rd('itemtypes/ammocorroded.json'), CASING = rd('itemtypes/handloading/casing.json'), DIE = rd('itemtypes/handloading/casedie.json');
const TYPE_WORD = { fmj: '', hp: 'HP ', ap: 'AP ', sub: 'Subsonic ', bp: 'Black Powder ', inc: 'Incendiary ', match: 'Match ' };
const TYPE_DESC = {
  fmj: 'Standard full metal jacket rounds',
  hp: 'Hollow point rounds: more damage to unarmored targets, poor against armor, never pass through a second target',
  ap: 'Armor-piercing rounds: a higher armor tier than the gun\'s standard round, slightly less damage to flesh',
  sub: 'Subsonic rounds: below the speed of sound where the gun\'s own caliber has such a load, nearly silent with a suppressor, shorter reach',
  bp: 'Handloaded with black powder instead of blasting powder: slower, weaker and every shot leaves a thick cloud of smoke',
  inc: 'Incendiary rounds: slightly more damage, set the target on fire and double as tracers',
  match: 'Match rounds: tighter spread at long range',
};
// generic armour tier step of a type (ammo-types.js TYPES; the 7.62x51's heavy AP +2 is not generic)
const tierDelta = (type) => (type === 'ap' ? 1 : (AT.TYPES[type].tierDelta || 0));

function gunsOfClass(cls) {
  const out = [];
  for (const f of fs.readdirSync(path.join(MOD, 'itemtypes', 'gun')).filter((n) => n.endsWith('.json')).sort()) {
    const j = JSON.parse(fs.readFileSync(path.join(MOD, 'itemtypes', 'gun', f), 'utf8'));
    const cal = j.attributes && j.attributes.firearm && j.attributes.firearm.caliber;
    if (cal && cls.calibers.includes(cal)) out.push({ id: f.replace(/\.json$/, ''), cal });
  }
  return out;
}

function run() {
  const lang = {};
  const page = (code, text) => `<a href="handbook://${code}">${text}</a>`;
  const link = (code, text) => `<a href="handbook://item-${D}:${code}">${text}</a>`;
  const IDIR = path.join(MOD, 'itemtypes', 'simpleammo');
  if (fs.existsSync(IDIR)) for (const f of fs.readdirSync(IDIR)) fs.unlinkSync(path.join(IDIR, f));
  const RDIR = path.join(MOD, 'recipes', 'grid', 'simpleammo');
  if (fs.existsSync(RDIR)) for (const f of fs.readdirSync(RDIR)) fs.unlinkSync(path.join(RDIR, f));
  let items = 0, recipes = 0;
  const gridR = (file, pattern, ingredients, output, extra = {}) => {
    const rows = pattern.split(',');
    w(`recipes/grid/simpleammo/${file}.json`, Object.assign({ ingredientPattern: pattern, ingredients, width: rows[0].length, height: rows.length, output }, extra));
    recipes++;
  };
  const ing = (code, extra = {}) => Object.assign({ type: 'item', code: code.includes(':') ? code : `game:${code}` }, extra);
  const out = (code, quantity = 1) => ({ type: 'item', code: code.includes(':') ? code : `${D}:${code}`, quantity });
  const q = (o, n) => (n > 1 ? Object.assign({}, o, { quantity: n }) : o);
  const tool = (code) => ({ type: 'item', code: `${D}:${code}`, isTool: true, toolDurabilityCost: 1 });

  for (const c of CLASSES) {
    const ref = c.reference, key = c.key, N = NAME[c.id], low = LOWER[c.id];
    const guns = gunsOfClass(c);
    const calNames = c.calibers.filter((cal) => HL.CAL_NAME[cal]).map((cal) => HL.CAL_NAME[cal]);
    const remap = { [`tray-${ref}`]: `${D}:item/ammo/tray-${key}`, [`traylabel-${ref}`]: `${D}:item/ammo/traylabel-${key}` };
    lang[`caliber-${key}`] = `${N} (Simple Ammo)`;
    lang[`simpleammo-class-${key}`] = `${low} rounds`;
    lang[`simpleammo-name-${key}`] = N;
    lang[`handbook-extra-source-simpleammo-${key}`] = `Only in a world with ${page('modernarsenal-simpleammo', 'Simple Ammo')} turned on: handloaded with ${N.toLowerCase()} cases (${link('casedie-' + key, 'the ' + low + ' case die')}), found in the ruins and sold by traders where the ${calNames.join(', ')} rounds would be.`;
    const EN = rd('lang/en.json');
    const gunName = (id) => EN[`item-gun-${id}`] || id;
    lang[`handbook-extra-firedby-simpleammo-${key}`] = `Every ${low} gun of a Simple Ammo world: ${guns.map((g) => link('gun-' + g.id, gunName(g.id))).join(', ')}. Each fires it as a load of its own caliber.`;
    const sections = (kind) => [
      { title: `${D}:handbook-extra-source-title`, text: `${D}:handbook-extra-source-simpleammo-${key}` },
      { title: `${D}:handbook-extra-firedby-title`, text: `${D}:handbook-extra-firedby-simpleammo-${key}` },
    ];

    // ---------------- rounds
    for (const type of c.types) {
      const refCode = AT.codeOf(ref, type), code = AT.codeOf(key, type);
      const st = AT.stateOf(ref, type);
      if (!AMMO.variantgroups[0].states.includes(st)) throw new Error(`${c.id}: the reference ${ref} has no ${type} load (${refCode})`);
      const it = resolveVariant(AMMO, refCode);
      const a = it.attributes.ammo;
      a.caliber = key; a.type = type; a.tag = AT.TYPES[type].tag; a.tierDelta = tierDelta(type); a.simpleClass = true;
      if (a.casing) a.casing = `${D}:casing-${key}`;
      delete a.load; delete a.v0; delete a.energyJ; delete a.steelCase;
      it.attributes.handbook = { groupBy: ['ammo-*'], extraSections: sections('ammo') };
      retexture(it, remap);
      w(`itemtypes/simpleammo/${code}.json`, itemFile(code, it)); items++;
      lang[`item-${code}`] = `${N} ${TYPE_WORD[type]}Rounds`;
      lang[`itemdesc-${code}`] = `${TYPE_DESC[type]}, for every ${low} gun of a Simple Ammo world (${calNames.join(', ')}). Each gun fires it as the matching load of its own caliber, so a ${c.id === 'rifle' ? '5.56 rifle and a .30-06 rifle' : '9mm pistol and a .50 AE pistol'} still hit as hard as they always did.`;
    }
    // ---------------- corroded round
    {
      const code = `ammocorroded-${key}`, it = resolveVariant(CORRODED, `ammocorroded-${ref}`);
      Object.assign(it.attributes.ammo, { caliber: key, simpleClass: true, tierDelta: 0 });
      if (it.attributes.ammo.casing) it.attributes.ammo.casing = `${D}:casing-${key}`;
      delete it.attributes.ammo.load; delete it.attributes.ammo.v0; delete it.attributes.ammo.energyJ;
      it.attributes.handbook = { groupBy: ['ammocorroded-*'], extraSections: sections('corroded') };
      retexture(it, remap);
      w(`itemtypes/simpleammo/${code}.json`, itemFile(code, it)); items++;
      const pd = BR.PULLDOWN[ref];
      lang[`item-${code}`] = `Corroded ${N} Rounds`;
      lang[`itemdesc-${code}`] = `Old, pitted ${low} rounds from the ruins of a Simple Ammo world. Fit every ${low} gun and are selected with the ammo type key (tag OLD). About ${Math.round(BR.MISFIRE * 100)} percent of them misfire (the gun jams, press R) and the rest hit about ${Math.round((1 - BR.DAMAGE) * 100)} percent softer. Can be pulled down with a knife for ${pd.lead > 1 ? pd.lead + ' lead bits' : 'a lead bit'} and a worn case.`;
      // pull-down: as the reference caliber's (gen-v07-bridge.js), with the class's worn case
      const round = { type: 'item', code: `${D}:${code}` };
      if (pd.casing) round.returnedStack = { type: 'item', code: `${D}:casing-${key}-worn` };
      gridR(`pulldown-${key}`, 'RK', { R: round, K: { type: 'item', tags: ['tool-knife'], isTool: true, toolDurabilityCost: 1 } }, { type: 'item', code: 'game:metalbit-lead', quantity: pd.lead });
    }
    // ---------------- cases (three wear tiers)
    const dr = HL.DRAW.find((d) => d.key === ref), mt = HL.MELT.find((m) => m.key === ref);
    const maxReloads = (BD.CALIBERS[ref]).maxReloads;
    for (const T of HL.TIERS) {
      const code = `casing-${key}${T.suffix}`, it = resolveVariant(CASING, `casing-${ref}${T.suffix}`);
      it.attributes.casing = Object.assign({}, it.attributes.casing, { caliber: key, ammo: `${D}:ammo-${key}` });
      if (!it.attributes.handbook) it.attributes.handbook = { groupBy: ['casing-*'] };
      w(`itemtypes/simpleammo/${code}.json`, itemFile(code, it)); items++;
      const rel = HL.RELOAD.find((r) => r.cal === ref && r.ck === ref && r.tier === T.tier), crude = HL.RELOAD_CRUDE.find((r) => r.cal === ref && r.ck === ref && r.tier === T.tier);
      lang[`item-${code}`] = `${T.word} ${N} Cases`;
      lang[`itemdesc-${code}`] = `${T.tier === 1 ? `The one ${low} case of a Simple Ammo world: brass from a fired ${low} round, or new from the ${low} case die (${dr.n > 1 ? dr.n + ' brass ingots' : 'a brass ingot'} for ${dr.out}).` : T.tier === 2 ? 'Reloaded a few times: some of these split at the press.' : `Nearly worn out: many split at the press and they will soon be scrap. Melts down to brass in a crucible (${mt.ratio} cases make an ingot).`} A ${low} case lasts about ${maxReloads} reloads. Reload ${rel.cases} of them with ${low} primers, powder, lead and jacket metal in a reloading press, or ${crude.cases} in a crude press.`;
    }
    // ---------------- case die
    {
      const code = `casedie-${key}`, it = resolveVariant(DIE, `casedie-${ref}`);
      retexture(it, { [`dieband-${ref}`]: `${D}:item/handloading/dieband-${key}` });
      if (it.attributes && it.attributes.handbook) it.attributes.handbook = { groupBy: ['casedie-*'] };
      w(`itemtypes/simpleammo/${code}.json`, itemFile(code, it)); items++;
      lang[`item-${code}`] = `${N} Case Die`;
      lang[`itemdesc-${code}`] = `Draws the ${low} cases of a Simple Ammo world from brass: ${dr.n > 1 ? dr.n + ' brass ingots make ' : 'one brass ingot makes '}${dr.out}. One die for every ${low} caliber. Smith it on an anvil from an iron or steel ingot; it wears by one point per batch.`;
      w(`recipes/smithing/casedie-${key}.json`, {
        ingredient: { type: 'item', code: 'game:ingot-*', name: 'metal', allowedVariants: ['iron', 'meteoriciron', 'steel'] },
        pattern: rd(`recipes/smithing/casedie-${ref}.json`).pattern,
        name: `casedie-${key}`,
        code: `casedie-${key}-{metal}`,
        output: { type: 'item', code: `${D}:casedie-${key}` },
      }); recipes++;
      gridR(`draw-${key}`, dr.layout, { D: tool(code), B: q(ing(dr.brass), dr.n) }, out(`casing-${key}`, dr.out));
    }
    // ---------------- primer
    {
      const code = c.primer, from = rd(`itemtypes/handloading/${c.primerFrom}.json`);
      const it = resolveVariant(from, c.primerFrom);
      const lab = Object.keys(it.textures || {}).find((k) => k.startsWith('plabel-')), cup = Object.keys(it.textures || {}).find((k) => k.startsWith('pcup-'));
      retexture(it, { [lab]: `${D}:item/handloading/primerlabel-${key}`, [cup]: `${D}:item/handloading/primercup-${key}` });
      w(`itemtypes/simpleammo/${code}.json`, itemFile(code, it)); items++;
      const p = HL.PRIMERS[c.primerFrom];
      const bits2 = p.pattern.split(',')[0].split('').filter((x) => x === 'B').length, comp = p.pattern.split(',').join('').split('').filter((x) => x === 'C').length;
      lang[`item-${code}`] = `${N} Primers`;
      lang[`itemdesc-${code}`] = `The one ${low} primer of a Simple Ammo world. ${p.yield} from ${bits2 > 1 ? 'two' : 'one'} ${p.bit.length === 1 ? 'brass' : 'copper or brass'} metal bit${bits2 > 1 ? 's' : ''} and ${comp} priming compound; one per reloaded round.`;
      gridR(`primer-${key}`, p.pattern, { B: ing('metalbit-*', { allowedVariants: p.bit }), C: ing(`${D}:primingcompound`) }, out(code, p.yield));
    }
    // ---------------- reloads (iron press and crude press): the reference caliber's loads of the class types
    for (const r of HL.RELOAD.concat(HL.RELOAD_CRUDE)) {
      if (r.cal !== ref || r.ck !== ref || !c.types.includes(r.type)) continue;
      const ammo = AT.codeOf(key, r.type);
      const ings = {
        C: q(ing(`${D}:casing-${key}${HL.TIERS[r.tier - 1].suffix}`), r.cases), R: q(ing(`${D}:${c.primer}`), r.out), P: q(ing(r.powderItem.code), r.powder),
        L: q(ing('metalbit-lead'), r.leadBits), X: tool(r.press === 'crude' ? 'crudepress' : 'reloadingpress'), M: tool('bulletmould'),
      };
      const jackets = r.row3.split('').filter((x) => x === 'J').length;
      if (jackets) ings.J = q(ing('metalbit-*', { allowedVariants: ['copper', 'brass'] }), Math.max(1, Math.ceil(r.jacketBits / jackets)));
      if (r.row3.includes('S')) ings.S = q(ing('metalbit-steel'), r.coreBits);
      if (r.row3.includes('Z')) ings.Z = q(ing('powder-sulfur'), r.sulfur);
      if (r.row3.includes('F')) ings.F = q(ing('flaxfibers'), Math.max(1, Math.ceil(r.wad / r.row3.split('').filter((x) => x === 'F').length)));
      const output = out(ammo, r.out);
      output.attributes = { casetier: r.tier };
      gridR(`reload-${key}${r.type === 'fmj' ? '' : '-' + r.type}-t${r.tier}${r.press === 'crude' ? '-crude' : ''}`, `CRX,PLM,${r.row3}`, ings, output);
    }
  }
  // every class type must have a reload recipe in both presses for all three tiers
  for (const c of CLASSES) for (const type of c.types) {
    const n = fs.readdirSync(RDIR).filter((f) => f.startsWith(`reload-${c.key}${type === 'fmj' ? '' : '-' + type}-t`)).length;
    if (n !== 6) throw new Error(`${c.id} ${type}: ${n} reload recipes, expected 6 (3 tiers x 2 presses)`);
  }

  // ---------------------------------------------------------------- traders: the class rows (TraderFilter drops the rows of the other mode)
  const traders = rd('patches/traders.json'), ops = [], seen = new Set();
  for (const o of traders) {
    const code = o.value && o.value.code, cc = code && classCode(code);
    if (!cc) continue;
    const k = o.file + '|' + o.path + '|' + cc;
    if (seen.has(k)) continue;
    seen.add(k);
    ops.push(Object.assign({}, o, { value: Object.assign({}, o.value, { code: cc }) }));
  }
  w('patches/traders-simpleammo.json', ops);

  // ---------------------------------------------------------------- handbook: the text of the Simple Ammo section of every gun of a class (gen-guide.js puts it into patches/handbook-extra.json); the page
  const EN = rd('lang/en.json');
  for (const [id, c] of Object.entries(SA.classes)) {
    for (const g of gunsOfClass(Object.assign({ id }, c))) {
      const ammoLink = c.reference ? link(`ammo-${c.key}`, `${NAME[id].toLowerCase()} rounds`) : link(`ammo-${c.key}`, HL.CAL_NAME[c.key] + ' rounds');
      lang[`handbook-extra-simpleammo-${g.id}`] = c.reference
        ? `In a world with ${page('modernarsenal-simpleammo', 'Simple Ammo')} turned on, the ${EN['item-gun-' + g.id] || g.id} takes ${ammoLink} (every ${NAME[id].toLowerCase()} gun shares them) and fires them as its own ${HL.CAL_NAME[g.cal] || g.cal} loads.`
        : `In a world with ${page('modernarsenal-simpleammo', 'Simple Ammo')} turned on, nothing changes for the ${EN['item-gun-' + g.id] || g.id}: it keeps its ${ammoLink}.`;
    }
  }
  lang['handbook-extra-simpleammo-title'] = 'Simple Ammo';

  const P = (...t) => t.join('') + '<br><br>';
  const H = (t) => `<strong>${t}</strong><br>`;
  const classLine = (id) => {
    const c = SA.classes[id];
    const names = c.calibers.filter((cal) => HL.CAL_NAME[cal]).map((cal) => HL.CAL_NAME[cal]);
    return c.reference ? `<strong>${NAME[id]}</strong> (${link('ammo-' + c.key, NAME[id] + ' Rounds')}): ${names.join(', ')}` : `<strong>${id === '22' ? '.22' : 'Shotgun'}</strong>: ${names.join(', ')} (unchanged)`;
  };
  lang['handbook-simpleammo-title'] = 'Simple Ammo';
  // v0.700: put in front of the ammunition pages by src/Shared/SimpleAmmoHandbook.cs
  lang['handbook-simpleammo-note-on'] = "<strong>This world uses <a href=\"handbook://modernarsenal-simpleammo\">Simple Ammo</a>.</strong> Every pistol and submachine gun takes <a href=\"handbook://item-modernarsenal:ammo-pistol\">pistol rounds</a> and every rifle <a href=\"handbook://item-modernarsenal:ammo-rifle\">rifle rounds</a>. Where these pages name one of their calibers, use the shared rounds, cases, dies and primers.";
  lang['handbook-simpleammo-note-off'] = "<strong>This world has a round for every caliber.</strong> If that is too much, a new world can use <a href=\"handbook://modernarsenal-simpleammo\">Simple Ammo</a>: one pistol round and one rifle round for all of them.";
  lang['handbook-simpleammo-text'] =
    P('<i>Four boxes instead of fourteen.</i>') +
    P('Simple Ammo is a world setting (Create World, Customize, Modern Arsenal tab, "Simple Ammo"; on by default). It is fixed when the world is created. In a Simple Ammo world the guns share their rounds by class:') +
    ['22', 'pistol', 'rifle', 'shotgun'].map(classLine).join('<br>') + '<br>' +
    P('The .50 BMG, the 40 mm grenades and the RPG-7 rocket keep their own ammunition.') +
    H('Every gun keeps its own punch') +
    P('A class round has no caliber of its own: each gun fires it as the matching load of its own caliber, with that gun\'s velocity, drop, damage and armor tier. A rifle round in an M4A1 flies like 5.56 NATO and in a Garand like .30-06 M2 ball, so the heavy rifles still hit harder. The load types stay: FMJ, HP, AP, subsonic, incendiary, match and black powder, whichever the class has (', link('ammo-pistol', 'pistol'), ': FMJ, HP, AP, subsonic, black powder; ', link('ammo-rifle', 'rifle'), ': FMJ, HP, AP, incendiary, match, black powder). Where a gun\'s own caliber never had that load (AP in a .45, for example), it fires its standard load with the class load\'s effect: the armor tier step, the damage and the smoke.') +
    H('Handloading') +
    P('One case per class: ', link('casing-pistol', 'pistol cases'), ' and ', link('casing-rifle', 'rifle cases'), ', drawn in the ', link('casedie-pistol', 'pistol'), ' and ', link('casedie-rifle', 'rifle case dies'), ' and primed with ', link('primer-pistol', 'pistol'), ' or ', link('primer-rifle', 'rifle primers'), '. The bullet mould, both presses, black powder and the case wear work as always (see ', page('modernarsenal-handloading', 'Handloading'), '). The 12 gauge keeps its hull and the .22 stays rimfire with its own die. The per-caliber dies, cases and recipes are not used in such a world.') +
    H('Loot, traders and the starting kit') +
    P('Ruins, rusted guns and traders give the class rounds and cases where they would give a caliber\'s; the starting kit is unchanged (the Marlin 39A and its .22). With a ', page('modernarsenal-era', 'gun era limit'), ', a class is there as soon as any allowed gun uses it.') +
    H('Server settings') +
    P('SimpleAmmo in ModConfig/modernarsenal.json: 0 follows the world setting (default), 1 turns Simple Ammo on and -1 off whatever the world says. Rounds already in a world are never converted: after switching, the other mode\'s rounds stay in the inventories but the guns no longer take them.');

  // ---------------------------------------------------------------- code-side strings
  Object.assign(lang, {
    'tooltip-simpleammo-fires': 'Fires as the gun\'s own load (Simple Ammo)',
    'tooltip-simpleammo-onlyclass': 'Only used in a Simple Ammo world',
    'tooltip-simpleammo-notused': 'Not used in this Simple Ammo world: the guns take {0}',
    'tooltip-simpleammo-gun': 'Simple Ammo: takes {0}',
    'admin-status-simpleammo': 'Simple Ammo: {0}',
    'admin-status-simpleammo-on': 'on (pistol, rifle, .22 and shotgun rounds)',
    'admin-status-simpleammo-off': 'off (every caliber has its own rounds)',
  });
  fs.writeFileSync(path.join(ROOT, 'docs', 'lang-keys-v053-simpleammo.json'), JSON.stringify(lang, null, '\t') + '\n');
  // merge-lang never changes an existing key: refresh the keys in en.json directly so one full run settles (like gen-v07-bridge.js)
  {
    const enFile = path.join(MOD, 'lang', 'en.json');
    const EN2 = JSON.parse(fs.readFileSync(enFile, 'utf8'));
    let changed = false;
    for (const [k, v] of Object.entries(lang)) if (k in EN2 && EN2[k] !== v) { EN2[k] = v; changed = true; }
    if (changed) fs.writeFileSync(enFile, JSON.stringify(EN2, null, '\t') + '\n');
  }
  return { items, recipes, traderRows: ops.length, gunSections: hb.length, keys: Object.keys(lang).length };
}

module.exports = { SA, CLASSES, classCode, classType, classOfCal, run };
if (require.main === module) {
  const r = run();
  console.log(`gen-simpleammo: ${r.items} class items, ${r.recipes} recipes, ${r.traderRows} trader rows, ${r.gunSections} gun handbook sections, ${r.keys} lang keys -> docs/lang-keys-v053-simpleammo.json`);
  if (!process.argv.includes('--no-merge')) require('child_process').execFileSync(process.execPath, [path.join(__dirname, 'merge-lang.js')], { stdio: 'inherit' });
}
