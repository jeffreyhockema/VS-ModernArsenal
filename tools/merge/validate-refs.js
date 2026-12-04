// Reference validator: shapes, textures (incl. shape-internal maps + face refs), sounds (json + code),
// lang keys (items/blocks/entities + Lang.Get in src), recipe ingredient/output codes (own + vanilla), patches.
// Usage: node tools/merge/validate-refs.js   (exit 1 on errors)
const fs = require('fs'), path = require('path'), vm = require('vm');
const PROJ = path.resolve(__dirname, '..', '..');
const MOD = path.join(PROJ, 'ModernArsenal', 'assets', 'modernarsenal');
const VROOT = process.env.VS_ASSETS || 'G:/Games/Vintagestory/assets';
const DOMAINS = { modernarsenal: MOD, game: path.join(VROOT, 'game'), survival: path.join(VROOT, 'survival'), creative: path.join(VROOT, 'creative') };
let errors = 0, warns = 0;
const err = (m) => { errors++; console.log('ERROR ' + m); };
const warn = (m) => { warns++; console.log('WARN  ' + m); };
const walk = (d, f) => { if (!fs.existsSync(d)) return; for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); e.isDirectory() ? walk(p, f) : f(p); } };
const rel = (p) => path.relative(MOD, p).split(path.sep).join('/');
function parseLoose(text) { try { return JSON.parse(text); } catch (e) { return vm.runInNewContext('(' + text + ')', {}, { timeout: 2000 }); } }
const readJson = (p) => parseLoose(fs.readFileSync(p, 'utf8'));
function splitLoc(s, defDomain) { const i = s.indexOf(':'); return i < 0 ? [defDomain, s] : [s.slice(0, i), s.slice(i + 1)]; }
// vanilla 'game' domain = assets/game + assets/survival + assets/creative merged
const fileExists = (dom, sub) => (dom === 'game' ? ['game', 'survival', 'creative'] : [dom]).some((d) => DOMAINS[d] && fs.existsSync(path.join(DOMAINS[d], sub)));
const esc = (s) => s.replace(/[.+^${}()|[\]\\]/g, '\\$&');
const wild = (pat) => new RegExp('^' + esc(pat).replace(/\*/g, '.*') + '$');

// ---------- own codes + variant expansion ----------
function expand(o) {
  let combos = [{ code: o.code, vars: {} }];
  for (let g of o.variantgroups || []) {
    if (g.loadFromProperties) g = { ...g, states: [...(g.states || []), '*'] };
    if (!g.states) { combos = combos.map((c) => ({ code: c.code + '-*', vars: { ...c.vars, [g.code]: '*' } })); continue; }
    combos = combos.flatMap((c) => g.states.map((s) => ({ code: c.code + '-' + s, vars: { ...c.vars, [g.code]: s } })));
  }
  return combos;
}
const sub = (s, vars) => s.replace(/\{(\w+)\}/g, (m, k) => (k in vars ? vars[k] : m));
function byType(o, key, code) {
  if (o[key] !== undefined) return o[key];
  const bt = o[key + 'ByType']; if (!bt) return undefined;
  for (const [pat, v] of Object.entries(bt)) if (wild(pat).test(code)) return v;
  return undefined;
}
const own = { item: [], block: [], entity: [] };
for (const [dir, kind] of [['itemtypes', 'item'], ['blocktypes', 'block'], ['entities', 'entity']]) {
  walk(path.join(MOD, dir), (p) => { if (!p.endsWith('.json')) return; const o = readJson(p); for (const c of expand(o)) own[kind].push({ ...c, def: o, file: rel(p) }); });
}
const ownCodes = (k) => own[k].map((c) => c.code);

// ---------- shapes & textures ----------
const checkedShapes = new Map();
function checkTexturePath(texPath, where, defDomain) {
  const [dom, p] = splitLoc(texPath, defDomain);
  if (!fileExists(dom, 'textures/' + p + '.png')) err(`${where}: texture missing ${texPath}`);
}
function checkShape(shapeBase, where, defDomain) {
  const [dom, p] = splitLoc(shapeBase, defDomain);
  const key = dom + ':' + p;
  if (!fileExists(dom, 'shapes/' + p + '.json')) { err(`${where}: shape missing ${shapeBase}`); return null; }
  if (checkedShapes.has(key)) return checkedShapes.get(key);
  const s = readJson(path.join(DOMAINS[dom], 'shapes', p + '.json'));
  checkedShapes.set(key, s);
  const tex = s.textures || {};
  for (const [k, v] of Object.entries(tex)) checkTexturePath(v, `shape ${key} texture '${k}'`, dom);
  const used = new Set();
  (function walkEl(els) { for (const e of els || []) { for (const f of Object.values(e.faces || {})) { const t = (f.texture || '').replace(/^#/, ''); used.add(t); if (!(t in tex)) err(`shape ${key}: face uses #${t} not in textures map`); } walkEl(e.children); } })(s.elements);
  for (const k of Object.keys(tex)) if (!used.has(k)) warn(`shape ${key}: texture '${k}' declared but unused`);
  return s;
}
for (const kind of ['item', 'block', 'entity']) {
  for (const c of own[kind]) {
    let shape = kind === 'entity' ? c.def.client && c.def.client.shape : byType(c.def, 'shape', c.code);
    if (!shape) { warn(`${c.file} ${c.code}: no shape`); continue; }
    const s = checkShape(sub(shape.base, c.vars), `${c.file} ${c.code}`, 'modernarsenal');
    const itex = (kind === 'entity' ? c.def.client && c.def.client.textures : byType(c.def, 'textures', c.code)) || {};
    for (const [k, v] of Object.entries(itex)) checkTexturePath(sub(v.base || v, c.vars), `${c.file} ${c.code} textures.${k}`, 'modernarsenal');
    if (s && kind !== 'block') { // item/entity textures block must cover every key of the shape (we require it for robustness)
      for (const k of Object.keys(s.textures || {})) if (!(k in itex)) warn(`${c.code}: shape texture key '${k}' not in item textures block (falls back to shape.textures)`);
    }
  }
}

// ---------- sounds / textures referenced from json and src ----------
const refs = [];
walk(MOD, (p) => {
  if (!p.endsWith('.json') || /[\\/](shapes|lang)[\\/]/.test(p)) return;
  (function scan(o) { if (typeof o === 'string') { if (/^modernarsenal:/.test(o)) refs.push([o, rel(p)]); } else if (o && typeof o === 'object') Object.values(o).forEach(scan); })(readJson(p));
});
const srcFiles = []; walk(path.join(PROJ, 'ModernArsenal', 'src'), (p) => { if (p.endsWith('.cs')) srcFiles.push(p); });
const srcText = Object.fromEntries(srcFiles.map((p) => [p, fs.readFileSync(p, 'utf8')]));
for (const [p, t] of Object.entries(srcText)) for (const m of t.matchAll(/"((?:modernarsenal:)?(?:textures|sounds)\/[^"]+)"/g)) refs.push([m[1].includes(':') ? m[1] : 'modernarsenal:' + m[1], path.basename(p)]);
function soundExists(loc) {
  let [dom, p] = splitLoc(loc, 'game'); p = p.replace(/\.ogg$/, '').replace(/^sounds\//, '');
  if (p.endsWith('*')) { const base = p.slice(0, -1); return fileExists(dom, `sounds/${base}1.ogg`) || fileExists(dom, `sounds/${base}.ogg`); }
  return fileExists(dom, `sounds/${p}.ogg`) || fileExists(dom, `sounds/${p}1.ogg`);
}
const seen = new Set();
for (const [r, where] of refs) {
  const k = r + '|' + where; if (seen.has(k) || /[-/]$/.test(r)) continue; seen.add(k);
  if (/^modernarsenal:sounds\//.test(r)) { if (!soundExists(r)) err(`${where}: sound missing ${r}`); }
  else if (/^modernarsenal:textures\//.test(r)) { const [, p] = splitLoc(r); if (!fileExists('modernarsenal', p.endsWith('.png') ? p : p + '.png')) err(`${where}: texture missing ${r}`); }
}
walk(MOD, (p) => {
  if (!/(blocktypes|itemtypes)/.test(p)) return;
  (function scan(x, key) { if (key === 'sounds' && x && typeof x === 'object') { for (const v of Object.values(x)) if (typeof v === 'string' && v.startsWith('game:') && !soundExists(v)) err(`${rel(p)}: vanilla sound missing ${v}`); } else if (x && typeof x === 'object') for (const [k, v] of Object.entries(x)) scan(v, k); })(readJson(p));
});
for (const s of ['optic', 'muzzle', 'magazine', 'underbarrel', 'bayonet', 'gun', 'kit']) if (!fileExists('modernarsenal', `textures/gui/slot-${s}.png`)) err(`gui slot icon missing slot-${s}.png`);
for (const g of ['scope-overlay', 'hitmarker']) if (!fileExists('modernarsenal', `textures/gui/${g}.png`)) err(`gui texture missing ${g}`);

// ---------- lang ----------
const lang = readJson(path.join(MOD, 'lang', 'en.json'));
const hasLang = (k) => k in lang;
for (const kind of ['item', 'block']) for (const c of own[kind]) { const k = `${kind}-${c.code}`; if (!hasLang(k)) err(`lang: ${k} missing`); }
for (const c of own.entity) if (!hasLang('item-' + c.code) && !hasLang('entity-' + c.code)) warn(`lang: entity-${c.code} missing (only needed if shown)`);
if (!hasLang('game:tabname-modernarsenal')) err('lang: game:tabname-modernarsenal missing');
const used = new Set();
for (const [p, t] of Object.entries(srcText)) {
  const b = path.basename(p);
  for (const m of t.matchAll(/Lang\.(?:Get|GetL|GetMatching|GetUnformatted)\(\s*"([^"]+)"/g)) {
    const k = m[1].replace(/^modernarsenal:/, ''); used.add(k);
    if (/[-:]$/.test(m[1]) || k === '') continue; // dynamic prefix, covered by the family checks below
    if (!m[1].includes(':')) warn(`${b}: Lang call without domain "${m[1]}"`);
    if (!hasLang(k) && !hasLang(m[1])) err(`${b}: lang key missing "${m[1]}"`);
  }
  for (const m of t.matchAll(/"modernarsenal:([a-z0-9-]+)"/g)) if (/^(attach|hud|tooltip|err|hotkey|heldhelp|caliber|firemode|bench|kit|grenade|gun-category)-/.test(m[1])) { used.add(m[1]); if (!hasLang(m[1]) && !/-$/.test(m[1])) err(`${b}: lang key missing "${m[1]}"`); }
  for (const m of t.matchAll(/"modernarsenal:([a-z0-9-]+-)"\s*\+/g)) if (!Object.keys(lang).some((k) => k.startsWith(m[1]))) err(`${b}: no lang keys with prefix ${m[1]}`);
}
for (const f of ['9mm', '45acp', '50ae', '556', '762x39', '762x51', '12ga', '50bmg', 'rocket']) if (!hasLang('caliber-' + f)) err('lang caliber-' + f);
for (const f of ['pistol', 'smg', 'rifle', 'battle', 'shotgun', 'sniper', 'lmg', 'launcher']) if (!hasLang('gun-category-' + f)) err('lang gun-category-' + f);
for (const f of ['auto', 'burst', 'semi']) if (!hasLang('firemode-' + f)) err('lang firemode-' + f);
for (const f of ['optic', 'muzzle', 'magazine', 'underbarrel', 'bayonet']) if (!hasLang('attach-slot-' + f)) err('lang attach-slot-' + f);
if (process.env.VERBOSE) for (const k of Object.keys(lang)) if (!used.has(k) && !/^(item|itemdesc|block|blockdesc|entity|game:)/.test(k)) warn(`lang key not referenced literally in src: ${k}`);

// ---------- vanilla codes ----------
const vanilla = { item: [], block: [] };
for (const dom of ['game', 'survival', 'creative']) for (const [d, kind] of [['itemtypes', 'item'], ['blocktypes', 'block']]) {
  walk(path.join(DOMAINS[dom], d), (p) => { if (!p.endsWith('.json')) return; try { const o = readJson(p); if (o && o.code) for (const c of expand(o)) vanilla[kind].push(c.code); } catch (e) { warn('vanilla parse failed ' + p); } });
}
const vset = { item: new Set(vanilla.item), block: new Set(vanilla.block) };
function existsCode(type, code, where) {
  const [dom, c] = splitLoc(code, 'modernarsenal'); // bare recipe codes resolve to the MOD's domain at runtime (server log: 'modernarsenal:ingot-iron')
  for (const k of type ? [type] : ['item', 'block']) {
    if (dom === 'modernarsenal') { const re = wild(c.replace(/\{[^}]+\}/g, '*')); if (ownCodes(k).some((x) => re.test(x))) return true; }
    else if (vset[k].has(c)) return true;
    else if (c.includes('*')) { const re = wild(c); if (vanilla[k].some((x) => re.test(x))) return true; }
    else if (vanilla[k].some((x) => x.includes('*') && wild(x).test(c))) return true; // loadFromProperties groups
  }
  err(`${where}: unresolved ${type || 'item/block'} code ${code}`); return false;
}
walk(path.join(MOD, 'recipes'), (p) => {
  const o = readJson(p), w = rel(p);
  const ing = (v, name) => {
    if (!v.code) { if (!v.tags) err(`${w} ingredient ${name}: neither code nor tags`); return; }
    existsCode(v.type, v.code, `${w} ingredient ${name}`);
    const [adom, bare] = splitLoc(v.code, 'modernarsenal');
    for (const a of v.allowedVariants || []) {
      if (!bare.endsWith('*')) continue;
      const cand = bare.slice(0, -1) + a, k = v.type || 'item';
      const ok = adom === 'modernarsenal' ? ownCodes(k).includes(cand) : (vset[k].has(cand) || vanilla[k].some((x) => x.includes('*') && wild(x).test(cand)));
      if (!ok) err(`${w}: allowedVariant ${a} yields no code`);
    }
  };
  if (o.ingredients) for (const [k, v] of Object.entries(o.ingredients)) ing(v, k);
  if (o.ingredient) ing(o.ingredient, 'ingredient');
  if (o.output && o.output.code) existsCode(o.output.type, o.output.code.replace(/\{\w+\}/, '*'), w + ' output');
});

// ---------- patches ----------
walk(path.join(MOD, 'patches'), (p) => {
  for (const op of readJson(p)) { if (!op.file) { err(rel(p) + ': patch without file'); continue; } const [d, f] = splitLoc(op.file, 'game'); if (d !== 'game' && d !== 'modernarsenal' && (op.dependsOn || []).some((m) => m && m.modid)) continue; /* soft compat patch into another mod (v052-compat): only applied when that mod is loaded */ if (!fileExists(d, f)) err(`${rel(p)}: patch target missing ${op.file}`); }
});

// ---------- player pose animations (patches/player-tppose.json, tools/tppose/gen-tppose.js) ----------
// Every gun's hold/aim/sprint/reload animation (and rusted guns' heldTpIdleAnimation) must exist as player animation metadata
// (game:entities/humanoid/player.json client.animations, vanilla or patched in) AND as a seraph shape animation; keyframed
// elements must exist in the seraph; patched codes must not collide with vanilla ones.
{
  const VSA = path.join(VROOT, 'game');
  const seraph = JSON.parse(fs.readFileSync(path.join(VSA, 'shapes/entity/humanoid/seraph-faceless.json'), 'utf8'));
  let player = null;
  try { player = readJson(path.join(VSA, 'entities/humanoid/player.json')); } catch (e) { warn('player.json not parsed: ' + e.message); }
  const elems = new Set(); (function w(l) { for (const e of l || []) { elems.add(e.name); w(e.children); } })(seraph.elements);
  const vanillaAnims = new Set((seraph.animations || []).map((a) => a.code));
  const vanillaMeta = new Set(player ? player.client.animations.map((a) => a.code) : []);
  const shapeAnims = new Set(vanillaAnims), meta = new Map(player ? player.client.animations.map((a) => [a.code, a]) : []);
  walk(path.join(MOD, 'patches'), (p) => {
    for (const op of readJson(p)) {
      if (op.file === 'game:shapes/entity/humanoid/seraph-faceless.json' && op.path === '/animations/-' && op.value) {
        const a = op.value;
        if (vanillaAnims.has(a.code)) err(`${rel(p)}: shape animation '${a.code}' collides with a vanilla one`);
        shapeAnims.add(a.code);
        for (const kf of a.keyframes || []) for (const n of Object.keys(kf.elements || {})) if (!elems.has(n)) err(`${rel(p)}: animation '${a.code}' keys unknown element '${n}'`);
      }
      if (op.file === 'game:entities/humanoid/player.json' && op.path === '/client/animations/-' && op.value) {
        if (vanillaMeta.has(op.value.code)) err(`${rel(p)}: animation metadata '${op.value.code}' collides with a vanilla one`);
        meta.set(op.value.code, op.value);
      }
    }
  });
  const checkAnim = (where, code) => {
    if (!code || !player) return;
    const m = meta.get(code); if (!m) { err(`${where}: player animation '${code}' not registered in player.json client.animations`); return; }
    if (!shapeAnims.has(m.animation || code)) err(`${where}: player animation '${code}' -> shape animation '${m.animation || code}' missing from the seraph`);
    const fp = meta.get(code + '-fp'); if (fp && !shapeAnims.has(fp.animation || fp.code)) err(`${where}: '${code}-fp' -> shape animation '${fp.animation}' missing`);
  };
  for (const dir of ['gun', 'rustedgun']) {
    const d = path.join(MOD, 'itemtypes', dir); if (!fs.existsSync(d)) continue;
    for (const f of fs.readdirSync(d).filter((n) => n.endsWith('.json'))) {
      const o = readJson(path.join(d, f)), fa = (o.attributes || {}).firearm || {};
      for (const k of ['holdAnimation', 'aimAnimation', 'sprintAnimation', 'reloadAnimation', 'stabAnimation', 'drawAnimation']) checkAnim(`${dir}/${f} ${k}`, fa[k]);   // v052-gaps: stab / draw
      checkAnim(`${dir}/${f} heldTpIdleAnimation`, o.heldTpIdleAnimation);
    }
  }
  // v052-gaps: the stow animations are started by code (src/Holster/HolsterServer.cs, TpPose.StowLong / StowPistol)
  for (const code of ['ma-stow-long', 'ma-stow-pistol']) checkAnim('TpPose stow', code);
}

// ---------- first-person view model (config/viewmodel.json): clips, parts, component sounds ----------
{
  const vp = path.join(MOD, 'config', 'viewmodel.json');
  if (fs.existsSync(vp)) {
    const vmc = readJson(vp), clips = vmc.clips || {};
    const sndPath = (map, key) => { const f = map[key] !== undefined ? map[key] : key; return f && (f.includes(':') ? f : 'modernarsenal:sounds/weapon/' + f); };
    const checkGun = (where, cat, g) => {
      const sounds = Object.assign({}, cat.sounds, g.sounds), roles = Object.assign({}, cat.clips, g.clips);
      for (const [role, name] of Object.entries(roles)) {
        if (name === null) continue;
        const c = clips[name]; if (!c) { err(`viewmodel.json ${where}: clip ${role} -> '${name}' missing`); continue; }
        // component sounds are optional: the code falls back to the gun's single reload/cycle sound when none exist
        for (const ev of c.events || []) { const s = sndPath(sounds, ev.sound); if (s && !soundExists(s)) warn(`viewmodel.json ${where}: component sound '${ev.sound}' -> ${s} not found (fallback sound will play)`); }
      }
    };
    for (const [id, cat] of Object.entries(vmc.categories || {})) checkGun('category ' + id, cat, {});
    for (const [id, g] of Object.entries(vmc.guns || {})) {
      const nade = id.startsWith('grenade-');   // grenade view model (GrenadeViewModel.cs): itemtypes/grenade.json, shapes/item/grenade/<type>
      const ip = nade ? path.join(MOD, 'itemtypes', 'grenade.json') : path.join(MOD, 'itemtypes', 'gun', id + '.json'), sp = nade ? path.join(MOD, 'shapes', 'item', 'grenade', id.slice(8) + '.json') : path.join(MOD, 'shapes', 'item', 'gun', id + '.json');
      if (!fs.existsSync(ip) || !fs.existsSync(sp)) { err(`viewmodel.json guns.${id}: no item / shape for it`); continue; }
      const cat = (vmc.categories || {})[nade ? 'grenade' : readJson(ip).attributes.firearm.category] || {};
      const names = []; (function w(l) { for (const e of l || []) { names.push(e.name); w(e.children); } })(readJson(sp).elements);
      for (const [part, pats] of Object.entries(g.parts || {})) for (const pat of pats) if (!names.some((n) => n === pat || (pat.endsWith('*') && n.startsWith(pat.slice(0, -1))))) err(`viewmodel.json guns.${id}.parts.${part}: element '${pat}' not in the shape`);
      if (Object.keys(g.sounds || {}).length || Object.keys(g.clips || {}).length) checkGun('guns.' + id, cat, g);
    }
  }
}

// ---------- z-fighting (coplanar overlapping faces flicker in game): tools/modelgen/zfight.js must find none ----------
{
  const zf = path.join(PROJ, 'tools', 'modelgen', 'zfight.js');
  if (fs.existsSync(zf)) {
    const r = require('child_process').spawnSync(process.execPath, [zf, path.join(MOD, 'shapes')], { encoding: 'utf8' });
    if (r.status !== 0) {
      const summary = (r.stdout || '').trim().split('\n').filter((l) => /^zfight:|z-fighting face pair/.test(l));
      for (const l of summary.slice(-12)) err('zfight: ' + l.trim());
      if (!summary.length) err('zfight.js failed: ' + (r.stderr || r.stdout || '').trim().split('\n').slice(-3).join(' | '));
    }
  } else warn('tools/modelgen/zfight.js missing, z-fighting not checked');
}

// ---------- every face texture key / file / UV / alpha of every item, block and entity variant (validate-shape-textures.js) ----------
{
  const st = path.join(PROJ, 'tools', 'merge', 'validate-shape-textures.js');
  const r = require('child_process').spawnSync(process.execPath, [st], { encoding: 'utf8' });
  const NL = String.fromCharCode(10);
  const lines = (r.stdout || '').split(NL).filter((l) => /^ERROR|^WARN/.test(l));
  for (const l of lines.filter((l) => l.startsWith('ERROR')).slice(0, 15)) err('shape-textures: ' + l.slice(6).trim());
  if (r.status !== 0 && !lines.length) err('validate-shape-textures.js failed: ' + (r.stderr || r.stdout || '').trim().split(NL).slice(-3).join(' | '));
  for (const l of lines.filter((l) => l.startsWith('WARN')).slice(0, 10)) warn('shape-textures: ' + l.slice(5).trim());
}

console.log(`\nvalidate-refs: ${errors} error(s), ${warns} warning(s)`);
process.exit(errors ? 1 : 0);
