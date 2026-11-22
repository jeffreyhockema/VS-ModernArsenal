// Shape/texture resolution validator. For EVERY item, block and entity of the mod, for EVERY variant:
//   1. every face texture key (#key) of the resolved shape resolves to a texture path, from the item's textures/texturesByType
//      or else the shape's own textures map (VS falls back to the shape map; a key in neither shows the pink/black "unknown" texture)
//   2. the resolved texture file exists
//   3. every face UV lies inside the texture area (shape textureWidth/Height, or textureSizes[key]); a UV outside it samples the
//      NEIGHBOURING texture in the atlas (the "random blue/pink" faces: gunpart shapes had negative v from a signed-shift hash)
//   4. the texture area a face samples has no transparent pixels (alpha < 128): on the opaque render pass they show as holes
// Usage: node tools/merge/validate-shape-textures.js   (exit 1 on errors). Also run by validate-refs.js.
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const PROJ = path.resolve(__dirname, '..', '..');
const MOD = path.join(PROJ, 'ModernArsenal', 'assets', 'modernarsenal');
const VROOT = process.env.VS_ASSETS || 'G:/Games/Vintagestory/assets';
const DOMAINS = { modernarsenal: [MOD], game: ['game', 'survival', 'creative'].map((d) => path.join(VROOT, d)) };
let errors = 0, warns = 0;
const seen = new Set();
const err = (m) => { if (seen.has(m)) return; seen.add(m); errors++; console.log('ERROR ' + m); };
const warn = (m) => { if (seen.has(m)) return; seen.add(m); warns++; console.log('WARN  ' + m); };
const walk = (d, f) => { if (!fs.existsSync(d)) return; for (const e of fs.readdirSync(d, { withFileTypes: true })) { const p = path.join(d, e.name); e.isDirectory() ? walk(p, f) : f(p); } };
const readJson = (p) => { const t = fs.readFileSync(p, 'utf8'); try { return JSON.parse(t); } catch (e) { return require('vm').runInNewContext('(' + t + ')', {}, { timeout: 2000 }); } };
const esc = (s) => s.replace(/[.+^${}()|[\]\\]/g, '\\$&');
const wild = (pat) => new RegExp('^' + esc(pat).replace(/\*/g, '.*') + '$');
const sub = (s, vars) => s.replace(/\{(\w+)\}/g, (m, k) => (k in vars ? vars[k] : m));
const splitLoc = (s, d) => { const i = s.indexOf(':'); return i < 0 ? [d, s] : [s.slice(0, i), s.slice(i + 1)]; };
const findFile = (dom, sp) => { for (const root of DOMAINS[dom] || []) { const p = path.join(root, sp); if (fs.existsSync(p)) return p; } return null; };

function expand(o) {
  let combos = [{ code: o.code, vars: {} }];
  for (const g of o.variantgroups || []) {
    if (!g.states) continue;   // loadFromProperties: cannot enumerate here
    combos = combos.flatMap((c) => g.states.map((s) => ({ code: c.code + '-' + s, vars: { ...c.vars, [g.code]: s } })));
  }
  return combos;
}
function byType(o, key, code) {
  if (o[key] !== undefined) return o[key];
  const bt = o[key + 'ByType']; if (!bt) return undefined;
  for (const [pat, v] of Object.entries(bt)) if (wild(pat).test(code)) return v;
  return undefined;
}

// minimal PNG decoder (8-bit), cached
const pngCache = new Map();
function loadPng(p) {
  if (pngCache.has(p)) return pngCache.get(p);
  let res = null;
  try {
    const b = fs.readFileSync(p); let pos = 8, w = 0, h = 0, ct = 0, bd = 0; const idat = []; let plte = null, trns = null;
    while (pos < b.length) {
      const len = b.readUInt32BE(pos), type = b.toString('ascii', pos + 4, pos + 8), d = b.slice(pos + 8, pos + 8 + len);
      if (type === 'IHDR') { w = d.readUInt32BE(0); h = d.readUInt32BE(4); bd = d[8]; ct = d[9]; } else if (type === 'IDAT') idat.push(d); else if (type === 'PLTE') plte = d; else if (type === 'tRNS') trns = d;
      pos += 12 + len;
    }
    res = { w, h, alpha: null };
    if (bd === 8) {
      const ch = { 0: 1, 2: 3, 3: 1, 4: 2, 6: 4 }[ct], raw = zlib.inflateSync(Buffer.concat(idat)), stride = w * ch, a = Buffer.alloc(w * h, 255);
      let prev = Buffer.alloc(stride);
      for (let y = 0; y < h; y++) {
        const f = raw[y * (stride + 1)], line = Buffer.from(raw.slice(y * (stride + 1) + 1, (y + 1) * (stride + 1)));
        for (let i = 0; i < stride; i++) {
          const l = i >= ch ? line[i - ch] : 0, u = prev[i], c = i >= ch ? prev[i - ch] : 0;
          if (f === 1) line[i] = (line[i] + l) & 255; else if (f === 2) line[i] = (line[i] + u) & 255; else if (f === 3) line[i] = (line[i] + ((l + u) >> 1)) & 255;
          else if (f === 4) { const pp = l + u - c, pa = Math.abs(pp - l), pb = Math.abs(pp - u), pc = Math.abs(pp - c); line[i] = (line[i] + (pa <= pb && pa <= pc ? l : pb <= pc ? u : c)) & 255; }
        }
        for (let x = 0; x < w; x++) {
          if (ct === 6) a[y * w + x] = line[x * 4 + 3]; else if (ct === 4) a[y * w + x] = line[x * 2 + 1];
          else if (ct === 3 && trns) { const k = line[x]; a[y * w + x] = k < trns.length ? trns[k] : 255; }
        }
        prev = line;
      }
      res.alpha = a;
    }
  } catch (e) { res = null; }
  pngCache.set(p, res); return res;
}

const shapeCache = new Map();
function loadShape(base, defDom) {
  const [dom, p] = splitLoc(base, defDom), key = dom + ':' + p;
  if (!shapeCache.has(key)) { const f = findFile(dom, 'shapes/' + p + '.json'); shapeCache.set(key, f ? readJson(f) : null); }
  return shapeCache.get(key);
}
const texPathOf = (v) => (typeof v === 'string' ? v : v && (v.base || (v.alternates && v.alternates[0]))) || null;

const checked = new Set();
function checkCombo(file, code, shapeBase, itex, vars, isBlock) {
  const shape = loadShape(sub(shapeBase, vars), 'modernarsenal');
  if (!shape) return;   // missing shapes are reported by validate-refs
  const stex = shape.textures || {};
  const W = shape.textureWidth || 16, H = shape.textureHeight || 16, sizes = shape.textureSizes || {};
  const sig = file + '|' + code;
  if (checked.has(sig)) return; checked.add(sig);
  (function walkEl(els) {
    for (const e of els || []) {
      for (const [fn, f] of Object.entries(e.faces || {})) {
        if (f.texture === undefined || f.enabled === false) continue;
        const key = String(f.texture).replace(/^#/, '');
        const raw = itex[key] !== undefined ? itex[key] : stex[key] !== undefined ? stex[key] : isBlock && itex.all !== undefined ? itex.all : undefined;
        const where = `${code} (${file}) element '${e.name}' face ${fn} texture #${key}`;
        if (raw === undefined) { err(`${where}: key resolves nowhere (not in item textures nor shape textures): pink/black unknown texture`); continue; }
        const tp = texPathOf(raw);
        if (!tp) continue;
        const [dom, p] = splitLoc(sub(tp, vars), 'modernarsenal');
        if (/[{*]/.test(p)) continue;
        const tf = findFile(dom, 'textures/' + p + '.png');
        if (!tf) { err(`${where}: texture file missing ${tp}`); continue; }
        if (!f.uv) continue;
        const [tw, th] = sizes[key] || [W, H];
        const [u0, v0, u1, v1] = f.uv, eps = 0.01;
        if (Math.min(u0, u1) < -eps || Math.max(u0, u1) > tw + eps || Math.min(v0, v1) < -eps || Math.max(v0, v1) > th + eps)
          err(`${where}: uv [${f.uv.join(', ')}] outside the ${tw}x${th} texture area: samples the neighbouring atlas texture (random colours)`);
        const png = loadPng(tf);
        if (png && png.alpha) {
          const x0 = Math.max(0, Math.floor(Math.min(u0, u1) / tw * png.w)), x1 = Math.min(png.w, Math.max(x0 + 1, Math.ceil(Math.max(u0, u1) / tw * png.w)));
          const y0 = Math.max(0, Math.floor(Math.min(v0, v1) / th * png.h)), y1 = Math.min(png.h, Math.max(y0 + 1, Math.ceil(Math.max(v0, v1) / th * png.h)));
          let clear = 0, n = 0;
          for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) { n++; if (png.alpha[y * png.w + x] < 128) clear++; }
          if (n && clear) {
            const rp = (isBlock ? 'block' : 'item');
            warn(`${rp} ${code} (${file}): face ${e.name}/${fn} samples ${clear}/${n} transparent texels of ${tp} (hole on the opaque render pass unless the texture is meant to be see-through)`);
          }
        }
      }
      walkEl(e.children);
    }
  })(shape.elements);
}

for (const [dir, kind] of [['itemtypes', 'item'], ['blocktypes', 'block'], ['entities', 'entity']]) {
  walk(path.join(MOD, dir), (p) => {
    if (!p.endsWith('.json')) return;
    const o = readJson(p), file = path.relative(MOD, p).split(path.sep).join('/');
    for (const c of expand(o)) {
      const shape = kind === 'entity' ? o.client && o.client.shape : byType(o, 'shape', c.code);
      if (!shape || !shape.base) continue;
      const itex = (kind === 'entity' ? o.client && o.client.textures : byType(o, 'textures', c.code)) || {};
      checkCombo(file, c.code, shape.base, itex, c.vars, kind === 'block');
    }
  });
}
console.log(`\nvalidate-shape-textures: ${errors} error(s), ${warns} warning(s)`);
process.exitCode = errors ? 1 : 0;
