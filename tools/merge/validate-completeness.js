// "No dead ends" validator (WS-C C2). Checks that every item/block of the mod is complete and reachable:
//   names + descriptions in lang, a SOURCE (grid/smithing recipe, ruin loot, trader, or the allow-list below), a USE
//   (ammo is fired by a gun, parts are used by a recipe or restoration, attachments fit a gun, rusted guns restore to a real gun),
//   per gun: fire/reload/dry/jam sounds exist and the gun is not hidden from the handbook, every file under sounds/ is a real Ogg
//   (VS decodes everything there as Ogg: one .md killed the async sound loader), and orphan assets (unreferenced shapes/textures/sounds).
// Usage: node tools/merge/validate-completeness.js [--json] [--strict]   (exit 1 on errors; --strict also fails on warnings)
// Errors = real dead ends. Warnings = orphan assets and soft gaps (the orphan scan is heuristic: dynamic names built in C# are matched by directory).
// Env: MA_ASSETS overrides the mod assets folder (used to test against a scratch copy).
'use strict';
const fs = require('fs'), path = require('path');
const PROJ = path.resolve(__dirname, '..', '..');
const MOD = process.env.MA_ASSETS || path.join(PROJ, 'ModernArsenal', 'assets', 'modernarsenal');
const SRC = path.join(PROJ, 'ModernArsenal', 'src');
const JSON_OUT = process.argv.includes('--json'), STRICT = process.argv.includes('--strict');

// Items that legitimately have no recipe/loot/trader source (creative / test menu only, or produced by other items).
const NO_SOURCE_OK = {
  'leanedgun': 'placed by leaning a gun against a wall (MABehaviorLeanable); not an item, never in an inventory',
  'melontarget': 'test-menu / creative target (gore W4)',
  // 0.5 case wear: worn / tired cases only come from firing reloaded rounds (CaseWear.NextTier)
  ...Object.fromEntries(['9mm', '45acp', '50ae', '556', '762x39', '762x51', '50bmg'].flatMap((c) => ['worn', 'tired'].map((t) => ['casing-' + c + '-' + t, 'case wear tier: recovered from fired reloaded rounds']))),
  // v06g-gunpack: the pack's calibers; .38 Special is its own case family (casing-38spl, once-fired too: only fired .38 rounds leave it)
  ...Object.fromEntries(['3030', '3006', '357', '38spl', '303', '762x25', '762x54r', '792x57'].flatMap((c) => ['worn', 'tired'].map((t) => ['casing-' + c + '-' + t, 'case wear tier: recovered from fired reloaded rounds']))),
  'casing-38spl': 'recovered from fired .38 Special rounds (ammo-357-38spl)',
  'casing-22lr': 'recovered from fired .22 LR rounds (0.510: rimfire, one wear tier, melts to brass)',
  'hull-12ga-worn': 'case wear tier: recovered from fired reloaded shells',
  'hull-12ga-tired': 'case wear tier: recovered from fired reloaded shells',
};
// Codes that legitimately have no use in a recipe (end products). 0.510: casing-22lr is used by melting it down (combustibleProps), not by a recipe.
const NO_USE_OK = /^(gun-|grenade-|gunkit$|gunrack-|gunsmithbench-|steeltarget-|geltarget$|melontarget$|rustedgun-|ammo-|casing-22lr$)/;

const errors = [], warns = [];
const err = (code, msg) => errors.push({ code, msg });
const warn = (code, msg) => warns.push({ code, msg });

const walk = (d, f) => { if (!fs.existsSync(d)) return; for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); e.isDirectory() ? walk(p, f) : f(p); } };
const rd = (p) => fs.readFileSync(p, 'utf8');
const rj = (p) => JSON.parse(rd(p));
const rel = (p) => path.relative(MOD, p).split(path.sep).join('/');
const rx = (pat) => new RegExp('^' + pat.replace(/[.+^$()|[\]\\]/g, '\\$&').replace(/\{[^}]+\}/g, '.+').replace(/\*/g, '.*') + '$');

// ---------------------------------------------------------------- load
const files = {};
walk(MOD, (p) => { if (p.endsWith('.json')) { try { files[rel(p)] = rj(p); } catch (e) { err('json', rel(p) + ': ' + e.message); } } });
const lang = files['lang/en.json'] || {};

// Expand item/block type files into concrete codes (variantgroups cross product, honouring skipVariants / allowedVariants roughly).
function expand(o) {
  let combos = [o.code];
  for (const g of o.variantgroups || []) {
    const states = g.states || [];
    combos = combos.flatMap((c) => states.map((s) => c + '-' + s));
  }
  const skip = (o.skipVariants || []).map(rx);
  combos = combos.filter((c) => !skip.some((r) => r.test(c)));
  if (o.allowedVariants && o.allowedVariants.length) { const al = o.allowedVariants.map(rx); combos = combos.filter((c) => al.some((r) => r.test(c))); }
  return combos;
}
const entries = [];   // { code, kind: item|block, file, def }
for (const [f, o] of Object.entries(files)) {
  const isItem = f.startsWith('itemtypes/'), isBlock = f.startsWith('blocktypes/');
  if (!(isItem || isBlock) || !o || !o.code) continue;
  for (const c of expand(o)) entries.push({ code: c, kind: isItem ? 'item' : 'block', file: f, def: o });
}
const byCode = new Map(entries.map((e) => [e.code, e]));
const gunEntries = entries.filter((e) => /^gun-/.test(e.code));

// ---------------------------------------------------------------- sources
const sourceOf = new Map();   // code -> reason
const addSource = (code, why) => { if (code && !sourceOf.has(code)) sourceOf.set(code, why); };
const stripDomain = (c) => (c || '').replace(/^modernarsenal:/, '');
const ingredientUse = new Set();   // codes (or wildcard patterns) used as ingredients / restoration inputs
function outputsOf(r) {
  const out = [];
  if (r.output && r.output.code) out.push(r.output.code);
  return out;
}
for (const [f, o] of Object.entries(files)) {
  if (!f.startsWith('recipes/')) continue;
  const list = Array.isArray(o) ? o : [o];
  for (const r of list) {
    if (!r || typeof r !== 'object') continue;
    const kind = f.startsWith('recipes/smithing/') ? 'smithing' : 'grid';
    for (const out of outputsOf(r)) {
      if (!out.startsWith('modernarsenal:')) continue;
      const pat = rx(stripDomain(out));
      for (const e of entries) if (pat.test(e.code)) addSource(e.code, kind + ' recipe ' + f);
      // smithing: "{metal}" outputs expand over allowedVariants
      if (/\{[^}]+\}/.test(out) && r.ingredient && r.ingredient.allowedVariants)
        for (const v of r.ingredient.allowedVariants) addSource(stripDomain(out).replace(/\{[^}]+\}/g, v), kind + ' recipe ' + f);
    }
    for (const ing of [...Object.values(r.ingredients || {}), ...(r.ingredient ? [r.ingredient] : [])]) if (ing && ing.code) ingredientUse.add(stripDomain(ing.code));
  }
}
const loot = files['config/rustedloot.json'];
const lootCodes = new Set();
(function scan(o) { if (!o || typeof o !== 'object') return; if (typeof o.code === 'string') lootCodes.add(stripDomain(o.code)); for (const v of Object.values(o)) scan(v); })(loot);
for (const c of lootCodes) addSource(c, 'ruin loot (config/rustedloot.json)');
const traders = files['patches/traders.json'];
(function scan(o) { if (!o || typeof o !== 'object') return; if (typeof o.code === 'string' && o.code.startsWith('modernarsenal:')) addSource(stripDomain(o.code), 'trader (patches/traders.json)'); for (const v of Object.values(o)) scan(v); })(traders);
// rusted guns can also be found as the loot of vessels via the gun list; the loot file may list them by wildcard-free code only.
for (const [c, why] of Object.entries(NO_SOURCE_OK)) addSource(c, 'allow-list: ' + why);
// v0.700: a gun named by another gun's attributes.firearm.sawOff is made from it at the Gunsmith Bench (SawOff.cs)
for (const [f, o] of Object.entries(files)) if (/^itemtypes\/gun\//.test(f)) { const t = o && o.attributes && o.attributes.firearm && o.attributes.firearm.sawOff; if (t) addSource(stripDomain(t), 'cut down at the bench from ' + f); }
// v053-simpleammo: in a Simple Ammo world ruin loot and rusted-gun ammo of a mapped caliber turn into the class item (SimpleAmmoRules.ConvertCode),
// the class trader rows live in patches/traders-simpleammo.json, and class cases wear like the per-caliber ones
const SA = files['config/simpleammo.json'] || { classes: {}, caliberAlias: {} };
const saClassOf = (cal) => { cal = (SA.caliberAlias || {})[cal] || cal; return Object.values(SA.classes).find((c) => (c.calibers || []).includes(cal)); };
for (const c of lootCodes) {
  const m = c.match(/^(ammo|ammocorroded|casing)-([a-z0-9]+)(.*)$/); const k = m && saClassOf(m[2]);
  if (k && k.key !== m[2]) addSource(m[1] + '-' + k.key + m[3], 'ruin loot converted in Simple Ammo worlds (' + c + ')');
}
(function scan(o) { if (!o || typeof o !== 'object') return; if (typeof o.code === 'string' && o.code.startsWith('modernarsenal:')) addSource(stripDomain(o.code), 'trader (patches/traders-simpleammo.json)'); for (const v of Object.values(o)) scan(v); })(files['patches/traders-simpleammo.json']);
for (const c of Object.values(SA.classes)) if ((c.calibers || []).length > 1) for (const t of ['worn', 'tired']) addSource('casing-' + c.key + '-' + t, 'case wear tier: recovered from fired reloaded class rounds (Simple Ammo)');

// ---------------------------------------------------------------- guns, calibers, attachments
const guns = gunEntries.map((e) => ({ code: e.code, id: e.code.replace(/^gun-/, ''), fa: (e.def.attributes || {}).firearm || {}, def: e.def }));
const calibers = new Set(guns.map((g) => g.fa.caliber).filter(Boolean));
// v053-simpleammo: a class round is fired by every gun of a mapped caliber in a Simple Ammo world
for (const g of [...calibers]) { const k = saClassOf(g); if (k) calibers.add(k.key); }
const categories = new Set(guns.map((g) => g.fa.category).filter(Boolean));
const gunSlots = new Set(guns.flatMap((g) => g.fa.attachmentSlots || []));

function attributesOf(e) {
  const d = e.def;
  if (d.attributes) return d.attributes;
  if (d.attributesByType) { for (const [k, v] of Object.entries(d.attributesByType)) if (rx(k).test(e.code)) return v; }
  return {};
}

const report = { items: entries.length, guns: guns.length, checked: {} };

// (guard) Every gun item must carry textures, tpHandTransform and holdAnimation (gen.js once lost its tail and silently dropped them).
{
  const hasKey = (o, k) => o && typeof o === 'object' && (k in o || Object.values(o).some((v) => hasKey(v, k)));
  for (const g of guns) for (const k of ['textures', 'tpHandTransform', 'holdAnimation']) {
    if (!hasKey(g.def, k)) err(g.code, `gun item JSON lacks "${k}" (truncated or mis-generated tools/datagen/gen.js?)`);
  }
}

for (const e of entries) {
  const code = e.code, attr = attributesOf(e);
  // (a) name + description
  if (!lang[e.kind + '-' + code]) err(code, `no name (lang key ${e.kind}-${code})`);
  if (!lang[e.kind + 'desc-' + code]) warn(code, `no description (lang key ${e.kind}desc-${code})`);
  // (b) source (rotation/side variants of a block share the family's source)
  if (!sourceOf.has(code) && !(e.kind === 'block' && (e.def.variantgroups || []).some((g) => g.code === 'side') && [...sourceOf.keys()].some((k) => k.replace(/-(north|east|south|west)$/, '') === code.replace(/-(north|east|south|west)$/, '')))) err(code, 'no source (no grid/smithing recipe, ruin loot, trader entry or allow-list entry)');
  // (c) use
  if (attr.ammo) {
    const cal = attr.ammo.caliber;
    if (!calibers.has(cal)) err(code, `ammo caliber "${cal}" is fired by no gun`);
  } else if (attr.attachment) {
    const a = attr.attachment;
    if (!gunSlots.has(a.slot)) err(code, `attachment slot "${a.slot}" exists on no gun`);
    else if (!(a.compatible || []).some((c) => guns.some((g) => g.fa.category === c && (g.fa.attachmentSlots || []).includes(a.slot) && !(a.slot === 'optic' && g.fa.integralScope))))
      err(code, `attachment fits no gun (slot ${a.slot}, compatible ${JSON.stringify(a.compatible)})`);
  } else if (attr.rusted) {
    if (!byCode.has(stripDomain(attr.rusted.gun))) err(code, `restores to unknown gun ${attr.rusted.gun}`);
  } else if (/^(gunpart|rustedpart)-/.test(code)) {
    const used = [...ingredientUse].some((i) => rx(i).test(code)) || /^rustedpart-/.test(code) && guns.length > 0 || /^gunpart-/.test(code) && usedByRestore(code);
    if (!used) err(code, 'part is used by no recipe and no restoration');
  } else if (!NO_USE_OK.test(code) && ![...ingredientUse].some((i) => rx(i).test(code))) {   // e.g. handloading components: used as recipe ingredients / tools
    warn(code, 'no detected use (not an end-product pattern)');
  }
}
// gun parts used for restoration: derived from rustedgun attributes (mechTiers/barrel/barrelTiers) and fat
function usedByRestore(code) {
  return entries.some((e) => {
    const r = attributesOf(e).rusted; if (!r) return false;
    const m = code.match(/^gunpart-(mechanism)-(\w+)$/), b = code.match(/^gunpart-(barrel\w+|launchtube)-(\w+)$/);
    if (m) return (r.mechTiers || []).includes(m[2]);
    if (b) return r.barrel === b[1] && (r.barrelTiers || []).includes(b[2]);
    return false;
  });
}
// every ammo caliber has an ammo item; every gun caliber has plain ammo
for (const cal of calibers) if (!byCode.has('ammo-' + cal)) err('ammo-' + cal, `gun caliber "${cal}" has no ammo item`);

// ---------------------------------------------------------------- per-gun sounds + handbook
const soundFiles = new Set();
walk(path.join(MOD, 'sounds'), (p) => soundFiles.add(rel(p)));
function soundExists(loc) {
  if (!loc) return false;
  let p = loc.replace(/^[a-z]+:/, '').replace(/\*$/, '');
  if (!p.startsWith('sounds/')) p = 'sounds/' + p;
  if (soundFiles.has(p + '.ogg')) return true;
  const re = new RegExp('^' + p.replace(/[.+^$()|[\]\\]/g, '\\$&') + '\\d*\\.ogg$');
  for (const f of soundFiles) if (re.test(f)) return true;
  return false;
}
const guidePages = Object.keys(files).filter((f) => f.startsWith('config/handbook/'));
for (const g of guns) {
  const s = g.fa.sounds || {};
  for (const k of ['fire', 'dry', 'jam']) if (!soundExists(s[k])) err(g.code, `sound "${k}" missing (${s[k] || 'not set'})`);
  if (!soundExists(s.reload) && g.fa.reloadType !== 'single') err(g.code, `sound "reload" missing (${s.reload || 'not set'})`);
  if (g.fa.reloadType === 'single' && !soundExists(s.reload) && !g.fa.reloadSounds) warn(g.code, 'no reload sound (shell reload)');
  if (g.fa.sounds && s.fireSuppressed !== undefined && s.fireSuppressed !== null && !soundExists(s.fireSuppressed)) err(g.code, `sound "fireSuppressed" missing (${s.fireSuppressed})`);
  const hb = (g.def.attributes || {}).handbook;
  if (hb && hb.exclude) err(g.code, 'hidden from the handbook (attributes.handbook.exclude)');
}
if (!guidePages.length) err('handbook', 'no handbook guide pages under config/handbook');
for (const f of guidePages) {
  const o = files[f];
  for (const k of ['title', 'text']) {
    const v = o && o[k]; if (typeof v === 'string' && /^modernarsenal:/.test(v) && !(v.replace('modernarsenal:', '') in lang)) err(f, `handbook ${k} lang key missing: ${v}`);
  }
}

// ---------------------------------------------------------------- sounds folder hygiene
const OGG = Buffer.from('OggS');
walk(path.join(MOD, '..'), (p) => {
  const r = path.relative(path.join(MOD, '..'), p).split(path.sep).join('/');
  if (!/^[^/]+\/sounds\//.test(r)) return;
  if (path.extname(p).toLowerCase() !== '.ogg') { err(r, 'non-.ogg file under a sounds folder (VS decodes every file there as Ogg and the sound loader dies)'); return; }
  const fd = fs.openSync(p, 'r'), b = Buffer.alloc(4); fs.readSync(fd, b, 0, 4, 0); fs.closeSync(fd);
  if (!b.equals(OGG)) err(r, 'not a valid Ogg (missing OggS header)');
});

// ---------------------------------------------------------------- orphan assets (heuristic, warnings)
const corpusParts = [];
for (const [f, o] of Object.entries(files)) if (!f.startsWith('lang/')) corpusParts.push(JSON.stringify(o));
walk(SRC, (p) => { if (p.endsWith('.cs')) corpusParts.push(rd(p)); });
// the tool generators name assets dynamically: treat scripts that write into the asset tree as references
const corpus = corpusParts.join('\n');
const refd = (needle) => corpus.includes(needle);
// dynamic names: C# builds "textures/<dir>/" + name, so a mention of the parent or grandparent directory (>= 2 segments) or of "<dir>/<prefix>-" counts
function dynamicRef(text, r) {
  const seg = r.split('/'); const base = seg.pop();
  if (seg.length >= 1 && text.includes(seg.join('/') + '/' + base.split('-')[0] + '-')) return true;
  for (let n = seg.length; n >= Math.max(2, seg.length - 1); n--) if (text.includes(seg.slice(0, n).join('/'))) return true;
  return false;
}
const orphans = { shapes: [], textures: [], sounds: [] };
walk(path.join(MOD, 'shapes'), (p) => {
  if (!p.endsWith('.json')) return;
  const r = rel(p).replace(/^shapes\//, '').replace(/\.json$/, '');
  if (!refd(r) && !refd(r.replace(/\//g, '/')) && !refd(path.basename(r) + '"')) orphans.shapes.push(rel(p));
});
// textures referenced by shape texture maps count too
const shapeTexts = [];
walk(path.join(MOD, 'shapes'), (p) => { if (p.endsWith('.json')) { try { const o = rj(p); if (o.textures) shapeTexts.push(JSON.stringify(o.textures)); } catch (e) { /* reported by validate-json */ } } });
const texCorpus = corpus + '\n' + shapeTexts.join('\n');
walk(path.join(MOD, 'textures'), (p) => {
  if (!p.endsWith('.png')) return;
  const r = rel(p).replace(/^textures\//, '').replace(/\.png$/, '');
  const base = r.split('/').pop();
  if (texCorpus.includes(r) || dynamicRef(texCorpus, r)) return;
  orphans.textures.push(rel(p));
});
const soundRefs = corpus;
for (const f of soundFiles) {
  if (!f.endsWith('.ogg')) continue;
  const r = f.replace(/\.ogg$/, '');
  const stem = r.replace(/\d+$/, '');
  if (soundRefs.includes(r) || soundRefs.includes(stem)) continue;
  // directory-wise dynamic use: code that resolves a whole folder by name prefix
  const dir = r.split('/').slice(0, -1).join('/') + '/';
  const base = r.split('/').pop().replace(/\d+$/, '');
  if (soundRefs.includes(dir) && soundRefs.includes(base)) continue;
  orphans.sounds.push(f);
}
for (const [k, list] of Object.entries(orphans)) for (const f of list) warn(f, `orphan ${k.slice(0, -1)} (referenced by no JSON/C# source)`);

// ---------------------------------------------------------------- output
report.errors = errors; report.warnings = warns;
if (JSON_OUT) {
  console.log(JSON.stringify(report, null, 1));
} else {
  console.log(`completeness: ${entries.length} item/block codes, ${guns.length} guns, ${soundFiles.size} sound files`);
  for (const e of errors) console.log(`ERROR ${e.code}: ${e.msg}`);
  for (const w of warns) console.log(`WARN  ${w.code}: ${w.msg}`);
  console.log(`completeness: ${errors.length} error(s), ${warns.length} warning(s)`);
}
process.exit(errors.length || (STRICT && warns.length) ? 1 : 0);
