// Gore part maps (W3, docs/GORE_ARCHITECTURE.md §5.3): which subtrees of a vanilla creature's shape can come off.
//
//   node tools/gore/gen-partmaps.js            -> writes ModernArsenal/assets/modernarsenal/config/gore/parts/<family>.json
//   node tools/gore/gen-partmaps.js --check    -> only validates (exit 1 on any problem)
//   node tools/gore/gen-partmaps.js --dump <shape-substring>   -> prints the element tree of matching shapes
//   node tools/gore/gen-partmaps.js --list     -> every creature entity code -> resolved shape(s)
//   node tools/gore/gen-partmaps.js --backrooms-list | --backrooms-dump <code-substring>   -> the same for the Backrooms mod
//
// v0.5 (hitbox): an optional per-family "headshot" list (element names whose subtrees are the headshot zone; default = the
// head-kind parts minus their neck elements) is validated too. A second family list, partmaps-backrooms.js, covers the
// creatures of the "Backrooms: Survival Story" mod (mod id backroomsss, asset domain backrooms), read from BACKROOMS_ASSETS
// (default: the author's checkout, READ ONLY). Those maps match by entity code ("backrooms:hound"), carry requiresMod
// "backroomsss" (the game skips them unless that mod is loaded) and are written as backrooms-<family>.json. Without the
// Backrooms assets the generator leaves the existing backrooms-*.json files alone and --check only checks their structure.
//
// How it works: every vanilla entity type under assets/survival/entities is expanded into its variants (variantgroups,
// skipVariants / allowedVariants, shapeByType wildcards, {placeholder} substitution, shape alternates). Each FAMILY below
// names the shapes it covers and its parts by element name. For every shape of the family the script checks that:
//   - every part root exists (case-insensitive, like Shape.GetElementByName) exactly once,
//   - no two part subtrees overlap and no part contains a torso element,
//   - stumpOn (or the root's parent) exists,
//   - each torso element exists.
// Then it writes one map per family, listing the exact shape locations it was verified against (matching by shape is
// more precise than by entity code: several entity codes share shapes and some codes switch shapes per variant).
'use strict';
const fs = require('fs'), path = require('path');

const ROOT = path.resolve(__dirname, '..', '..');
const VS = process.env.VS_PATH || 'G:/Games/Vintagestory';
const SURV = path.join(VS, 'assets/survival');
const OUT = path.join(ROOT, 'ModernArsenal/assets/modernarsenal/config/gore/parts');

function readJsonLoose(file) {
  const t = fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '');
  try { return JSON.parse(t); } catch { return (0, eval)('(' + t + ')'); } // vanilla files are JSON5-ish
}
function walk(dir, out = []) {
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) walk(p, out); else if (e.name.endsWith('.json')) out.push(p);
  }
  return out;
}
// VS WildcardUtil: '*' = any sequence; case-insensitive.
function wild(pattern, s) {
  const re = new RegExp('^' + pattern.split('*').map(x => x.replace(/[.+?^${}()|[\]\\]/g, '\\$&')).join('.*') + '$', 'i');
  return re.test(s);
}
function byType(obj, key, code) {
  if (obj[key] !== undefined) return obj[key];
  const bt = obj[key + 'ByType'] || obj[key + 'bytype'];
  if (!bt) return undefined;
  for (const k of Object.keys(bt)) if (wild(k, code)) return bt[k];
  return undefined;
}
function subst(s, vars) { return s.replace(/\{(\w+)\}/g, (m, k) => (vars[k] !== undefined ? vars[k] : m)); }

// ------------------------------------------------------------------ entity types -> shapes
function expandVariants(et) {
  const groups = et.variantgroups || et.variantGroups || [];
  let combos = [{ code: et.code, vars: {} }];
  for (const g of groups) {
    const states = g.states || [];
    const next = [];
    for (const c of combos) for (const s of states) next.push({ code: c.code + '-' + s, vars: Object.assign({}, c.vars, { [g.code]: s }) });
    if (states.length) combos = next;
  }
  const allowed = et.allowedVariants || et.allowedvariants, skip = et.skipVariants || et.skipvariants;
  return combos.filter(c => (!allowed || allowed.some(w => wild(w, c.code))) && (!skip || !skip.some(w => wild(w, c.code))));
}
function hasHealth(et, code) {
  const srv = et.server || {};
  const beh = byType(srv, 'behaviors', code) || srv.behaviors || [];
  return beh.some(b => b && b.code === 'health');
}
function listCreatures() {
  const out = [];
  for (const f of walk(path.join(SURV, 'entities'))) {
    let et;
    try { et = readJsonLoose(f); } catch (e) { continue; }
    if (!et || !et.code) continue;
    for (const v of expandVariants(et)) {
      if (!hasHealth(et, v.code)) continue;
      const cl = et.client || {};
      const shape = byType(cl, 'shape', v.code);
      if (!shape || !shape.base) continue;
      const bases = [shape.base].concat((shape.alternates || []).map(a => a.base)).map(b => subst(b, v.vars));
      out.push({ code: 'game:' + v.code, file: path.relative(SURV, f), shapes: bases.map(b => (b.includes(':') ? b : 'game:' + b)) });
    }
  }
  return out;
}

// ------------------------------------------------------------------ Backrooms mod (read only)
const BACKROOMS = process.env.BACKROOMS_ASSETS || require('path').join(__dirname, '..', '..', '..', 'VS Backrooms', 'assets', 'backrooms')   // sibling checkout of the Backrooms mod, if present;
const BACKROOMS_MODID = 'backroomsss';
/** Every Backrooms entity variant with a Shape renderer (health or not: an EntityAgent is shootable either way). */
function listBackroomsCreatures() {
  const out = [];
  for (const f of walk(path.join(BACKROOMS, 'entities'))) {
    let et;
    try { et = readJsonLoose(f); } catch (e) { continue; }
    if (!et || !et.code) continue;
    if (/projectile/i.test(path.relative(BACKROOMS, f)) || /projectile/i.test(et.class || '')) continue;
    for (const v of expandVariants(et)) {
      let cl = et.client;
      if (!cl && et.clientByType) for (const k of Object.keys(et.clientByType)) if (wild(k, v.code)) { cl = et.clientByType[k]; break; }
      cl = cl || {};
      const shape = byType(cl, 'shape', v.code);
      if (!shape || !shape.base) continue;
      const bases = [shape.base].concat((shape.alternates || []).map(a => a.base)).map(b => subst(b, v.vars));
      out.push({ code: 'backrooms:' + v.code, renderer: cl.renderer || '', file: path.relative(BACKROOMS, f), shapes: bases.map(b => (b.includes(':') ? b : 'backrooms:' + b)) });
    }
  }
  return out;
}

// ------------------------------------------------------------------ shapes
const shapeCache = new Map();
function loadShape(loc) {
  if (shapeCache.has(loc)) return shapeCache.get(loc);
  if (loc.startsWith('backrooms:')) {
    const bf = path.join(BACKROOMS, 'shapes', loc.slice('backrooms:'.length) + '.json');
    let bs = null;
    if (fs.existsSync(bf)) { try { bs = readJsonLoose(bf); } catch (e) { bs = null; } }
    shapeCache.set(loc, bs);
    return bs;
  }
  const p = loc.replace(/^game:/, '');
  let f = path.join(SURV, 'shapes', p + '.json');
  if (!fs.existsSync(f)) f = path.join(VS, 'assets/game/shapes', p + '.json');
  let s = null;
  if (fs.existsSync(f)) {
    try { s = readJsonLoose(f); } catch (e) { s = null; }
  }
  shapeCache.set(loc, s);
  return s;
}
function indexShape(shape) {
  const byName = new Map(); // lower name -> [{el, parent, path}]
  const all = [];
  const stack = [];
  (function rec(els, parent, pth) {
    for (const el of els || []) {
      const p2 = pth ? pth + '/' + el.name : el.name;
      const rec0 = { el, parent, path: p2, parentRec: stack.length ? stack[stack.length - 1] : null };
      all.push(rec0);
      const k = String(el.name || '').toLowerCase();
      if (!byName.has(k)) byName.set(k, []);
      byName.get(k).push(rec0);
      stack.push(rec0); rec(el.children, el, p2); stack.pop();
    }
  })(shape.elements, null, '');
  return { byName, all };
}
function isInside(rec, rootEl) { for (let r = rec; r; r = r.parentRec) if (r.el === rootEl) return true; return false; }
function subtreeNames(el, out = []) { out.push(el.name); for (const c of el.children || []) subtreeNames(c, out); return out; }
function dumpTree(shape, maxDepth = 99) {
  const lines = [];
  (function rec(els, d) {
    for (const el of els || []) {
      const sz = el.from && el.to ? el.to.map((t, i) => +(t - el.from[i]).toFixed(2)).join('x') : '?';
      lines.push('  '.repeat(d) + el.name + '  [' + sz + ']' + (el.attachmentpoints ? ' AP:' + el.attachmentpoints.map(a => a.code).join(',') : ''));
      if (d < maxDepth) rec(el.children, d + 1);
    }
  })(shape.elements, 0);
  return lines.join('\n');
}

// ------------------------------------------------------------------ families
// shapes: wildcards over shape locations (game:entity/...). Parts: code, root, kind, share, optional stumpOn.
// Shares: the four legs + head + tail of a quadruped sum to ~0.40; the torso keeps the rest (corpse / gib chunks).
const Q = (head, fl, fr, hl, hr, tail, shares = {}) => {
  const s = Object.assign({ head: 0.08, leg: 0.07, tail: 0.02 }, shares);
  const parts = [];
  if (head) parts.push(Object.assign({ code: 'head', root: head, kind: 'head', harvestShare: s.head }, s.headStump ? { stumpOn: s.headStump } : {}));
  if (fl) parts.push({ code: 'legFL', root: fl, kind: 'limb', harvestShare: s.leg });
  if (fr) parts.push({ code: 'legFR', root: fr, kind: 'limb', harvestShare: s.leg });
  if (hl) parts.push({ code: 'legHL', root: hl, kind: 'limb', harvestShare: s.leg });
  if (hr) parts.push({ code: 'legHR', root: hr, kind: 'limb', harvestShare: s.leg });
  if (tail) parts.push({ code: 'tail', root: tail, kind: 'tail', harvestShare: s.tail });
  return parts;
};
const FAMILIES = require('./partmaps-families.js')(Q);

// ------------------------------------------------------------------ main
function validateFamily(fam, shapes, problems) {
  const ok = [];
  for (const loc of shapes) {
    const sh = loadShape(loc);
    if (!sh) { problems.push(`${fam.family}: shape ${loc} not found`); continue; }
    const idx = indexShape(sh);
    const owner = new Map(); // element (lower) -> part code
    let bad = false;
    const torso = new Set((fam.torso || []).map(x => x.toLowerCase()));
    for (const t of fam.torso || []) {
      if (!idx.byName.has(t.toLowerCase())) { problems.push(`${fam.family}: ${loc}: torso element "${t}" missing`); bad = true; }
    }
    for (const hs of fam.headshot || []) {
      if (!idx.byName.has(hs.toLowerCase())) { problems.push(`${fam.family}: ${loc}: headshot element "${hs}" missing`); bad = true; }
    }
    for (const p of fam.parts) {
      const hits = idx.byName.get(p.root.toLowerCase());
      if (!hits) { problems.push(`${fam.family}: ${loc}: part ${p.code} root "${p.root}" missing`); bad = true; continue; }
      if (hits.length > 1) { problems.push(`${fam.family}: ${loc}: part ${p.code} root "${p.root}" exists ${hits.length}x`); bad = true; continue; }
      const h = hits[0];
      if (!h.parent && !p.stumpOn) { problems.push(`${fam.family}: ${loc}: part ${p.code} root "${p.root}" is a top-level element (nothing would stay)`); bad = true; }
      if (p.stumpOn && !idx.byName.has(p.stumpOn.toLowerCase())) { problems.push(`${fam.family}: ${loc}: part ${p.code} stumpOn "${p.stumpOn}" missing`); bad = true; }
      for (const n of subtreeNames(h.el)) {
        const k = n.toLowerCase();
        if (torso.has(k)) { problems.push(`${fam.family}: ${loc}: part ${p.code} contains torso element "${n}"`); bad = true; }
        const same = idx.byName.get(k) || [];
        if (same.length > 1 && same.some(r => !isInside(r, h.el))) { problems.push(`${fam.family}: ${loc}: part ${p.code} element "${n}" shares its name with an element outside the part (removal by name would delete both)`); bad = true; }
        if (owner.has(k) && owner.get(k) !== p.code) { problems.push(`${fam.family}: ${loc}: parts ${owner.get(k)} and ${p.code} overlap at "${n}"`); bad = true; }
        owner.set(k, p.code);
      }
    }
    if (!bad) ok.push(loc);
  }
  return ok;
}

/**
 * Backrooms families (partmaps-backrooms.js): each names entity code wildcards; every matching creature's shape(s) must
 * validate, and every Backrooms creature must be claimed by exactly one family (first match in file order wins).
 */
function runBackrooms(check) {
  const problems = [];
  const famFile = path.join(__dirname, 'partmaps-backrooms.js');
  if (!fs.existsSync(path.join(BACKROOMS, 'entities'))) {
    // no Backrooms checkout here: structural check of what was generated before
    let n = 0;
    for (const f of fs.existsSync(OUT) ? fs.readdirSync(OUT) : []) {
      if (!/^backrooms-.*\.json$/.test(f)) continue;
      n++;
      try {
        const m = JSON.parse(fs.readFileSync(path.join(OUT, f), 'utf8'));
        if (m.requiresMod !== BACKROOMS_MODID) problems.push(`${f}: requiresMod must be "${BACKROOMS_MODID}"`);
        if (!Array.isArray(m.entities) || !m.entities.length || m.entities.some(e => !String(e).startsWith('backrooms:'))) problems.push(`${f}: entities must be backrooms: codes`);
        if (!Array.isArray(m.parts)) problems.push(`${f}: parts missing`);
      } catch (e) { problems.push(`${f}: ${e.message}`); }
    }
    console.log(`backrooms: assets not found at ${BACKROOMS} (set BACKROOMS_ASSETS); structural check of ${n} existing backrooms-*.json map(s)`);
    return problems;
  }
  const FAMS = require(famFile)(Q);
  const creatures = listBackroomsCreatures();
  const claimed = new Map();
  const perFamily = new Map(FAMS.map(f => [f.family, { codes: [], shapes: new Set() }]));
  for (const c of creatures) {
    const fam = FAMS.find(f => f.entities.some(w => wild(w, c.code)));
    if (!fam) { problems.push(`backrooms: ${c.code} (${c.shapes.join(', ')}) is not covered by any family`); continue; }
    const p = [];
    const ok = validateFamily(fam, c.shapes, p);
    if (ok.length !== c.shapes.length) { problems.push(...p.map(x => 'backrooms ' + c.code + ': ' + x)); continue; }
    claimed.set(c.code, fam.family);
    perFamily.get(fam.family).codes.push(c.code);
    for (const s of c.shapes) perFamily.get(fam.family).shapes.add(s);
  }
  for (const fam of FAMS) if (!perFamily.get(fam.family).codes.length) problems.push(`backrooms ${fam.family}: claims no creature`);
  if (problems.length) console.error('BACKROOMS PROBLEMS:\n  ' + problems.join('\n  '));
  console.log(`backrooms: creatures: ${creatures.length}, covered: ${claimed.size}, families: ${FAMS.length}`);
  if (check) return problems;
  for (const fam of FAMS) {
    const r = perFamily.get(fam.family);
    if (!r.codes.length) continue;
    const map = {
      _comment: (fam.comment ? fam.comment + ' ' : '') + 'Generated by tools/gore/gen-partmaps.js from partmaps-backrooms.js (Backrooms: Survival Story creatures; only loaded when that mod is). Covers: ' + r.codes.join(', ') + '.',
      requiresMod: BACKROOMS_MODID,
      entities: fam.entities,
      shapes: [],
      parts: fam.parts,
      torso: fam.torso || [],
      gibChunks: fam.gibChunks === undefined ? 4 : fam.gibChunks,
    };
    if (fam.headshot) map.headshot = fam.headshot;
    fs.writeFileSync(path.join(OUT, 'backrooms-' + fam.family + '.json'), JSON.stringify(map, null, 2) + '\n');
  }
  console.log('wrote ' + FAMS.filter(f => perFamily.get(f.family).codes.length).length + ' Backrooms part maps');
  return problems;
}

function main() {
  const args = process.argv.slice(2);
  if (args[0] === '--backrooms-list') {
    for (const c of listBackroomsCreatures()) console.log(c.code.padEnd(36), c.renderer.padEnd(8), c.shapes.join(', '));
    return;
  }
  if (args[0] === '--backrooms-dump') {
    const needle = (args[1] || '').toLowerCase();
    const seen = new Set();
    for (const c of listBackroomsCreatures()) for (const s of c.shapes) {
      if (seen.has(s) || !(c.code.toLowerCase().includes(needle) || s.toLowerCase().includes(needle))) continue;
      seen.add(s);
      const sh = loadShape(s);
      console.log('==== ' + s + '   (' + c.code + ')');
      console.log(sh ? dumpTree(sh, +(args[2] || 99)) : '  (missing)');
    }
    return;
  }
  if (args[0] === '--list') {
    for (const c of listCreatures()) console.log(c.code.padEnd(48), c.shapes.join(', '));
    return;
  }
  if (args[0] === '--dump') {
    const needle = (args[1] || '').toLowerCase();
    const seen = new Set();
    for (const c of listCreatures()) for (const s of c.shapes) {
      if (seen.has(s) || !s.toLowerCase().includes(needle)) continue;
      seen.add(s);
      const sh = loadShape(s);
      console.log('==== ' + s + '   (e.g. ' + c.code + ')');
      console.log(sh ? dumpTree(sh, +(args[2] || 99)) : '  (missing)');
    }
    return;
  }
  const check = args[0] === '--check';
  const creatures = listCreatures();
  const allShapes = [...new Set(creatures.flatMap(c => c.shapes))].sort();
  const problems = [];
  const claimed = new Map();
  const perFamily = new Map(FAMILIES.map(f => [f.family, []]));
  // A shape is claimed by the FIRST family (in file order) whose wildcard matches and whose parts all validate.
  for (const s of allShapes) {
    const cands = FAMILIES.filter(fam => fam.shapes.some(w => wild(w, s)));
    if (!cands.length) continue;
    const local = [];
    for (const fam of cands) {
      const p = [];
      if (validateFamily(fam, [s], p).length) { claimed.set(s, fam.family); perFamily.get(fam.family).push(s); break; }
      local.push(...p);
    }
    if (!claimed.has(s)) problems.push(...local);
  }
  for (const fam of FAMILIES) if (!perFamily.get(fam.family).length) problems.push(`${fam.family}: claims no shape`);
  const results = FAMILIES.map(fam => ({ fam, shapes: perFamily.get(fam.family) }));
  // creature shapes no family covers (they fall back to the runtime heuristic)
  const uncovered = allShapes.filter(s => !claimed.has(s) && !s.includes("/fish/")); // fish are ignored by materials.json
  const codesFor = s => creatures.filter(c => c.shapes.includes(s)).map(c => c.code);
  if (problems.length) {
    console.error('PROBLEMS:\n  ' + problems.join('\n  '));
  }
  console.log(`creature types: ${creatures.length}, shapes: ${allShapes.length}, families: ${results.length}, uncovered shapes: ${uncovered.length}`);
  for (const s of uncovered) console.log('  uncovered: ' + s + '  <- ' + codesFor(s).slice(0, 3).join(', '));
  problems.push(...runBackrooms(check));
  if (check) { process.exit(problems.length ? 1 : 0); }
  fs.mkdirSync(OUT, { recursive: true });
  for (const r of results) {
    if (!r.shapes.length) continue;
    const file = path.join(OUT, r.fam.family + '.json');
    const map = {
      _comment: r.fam.comment || ('Generated by tools/gore/gen-partmaps.js (family ' + r.fam.family + '). Edit partmaps-families.js, not this file.'),
      entities: r.fam.entities || [],
      shapes: r.shapes,
      parts: r.fam.parts,
      torso: r.fam.torso || [],
      gibChunks: r.fam.gibChunks === undefined ? 4 : r.fam.gibChunks,
    };
    if (r.fam.headshot) map.headshot = r.fam.headshot;
    fs.writeFileSync(file, JSON.stringify(map, null, 2) + '\n');
  }
  console.log('wrote ' + results.filter(r => r.shapes.length).length + ' part maps to ' + path.relative(ROOT, OUT));
  if (problems.length) process.exit(1);
}

main();
