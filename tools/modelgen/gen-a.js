// Model generator A (proportion-corrected, 2x resolution; canonical since the merge, see docs/reports/proportions-a.md): m1911 m9 deagle mp5 ump45 m4a1 ak47  (shapes + mount points + per-gun detail atlas)
// Run: node tools/modelgen/gen-a.js
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const { resolveZFight } = require('./lib');
const ROOT = path.resolve(__dirname, '..', '..');
const AS = path.join(ROOT, 'ModernArsenal/assets/modernarsenal'); // LIVE assets (palette, mountpoints)
const OUT = AS; // LIVE output (was tools/proportion/staged during the proportion audit)
const SHAPE_DIR = path.join(OUT, 'shapes/item/gun'), MP_DIR = path.join(OUT, 'config/mountpoints');
fs.mkdirSync(SHAPE_DIR, { recursive: true }); fs.mkdirSync(MP_DIR, { recursive: true });
const MAT = { gm: 'gunmetal', bl: 'blued-steel', sw: 'steel-worn', pk: 'parkerized', pb: 'polymer-black', wd: 'wood-walnut', wl: 'wood-light',
  rail: 'rail', rg: 'rubber-grip', ch: 'chrome', kn: 'knurled', bp: 'black-paint', br: 'brass', al: 'aluminum' };
const KEY = { gm: 'gunmetal', bl: 'blued', sw: 'steelworn', pk: 'parkerized', pb: 'polymer', wd: 'walnut', wl: 'woodlight', rail: 'rail', rg: 'rubber', ch: 'chrome', kn: 'knurled', bp: 'blackpaint', br: 'brass', al: 'aluminum' };
const ATLAS = 128; // detail atlas PNG size (shape UV space stays 64x64 -> 2x texel density)
const r2 = v => Math.round(v * 1000) / 1000;
const rad = d => d * Math.PI / 180;

// ---------- PNG io ----------
function decodePng(buf) {
  let p = 8, w, h, ct, idat = [];
  while (p < buf.length) {
    const len = buf.readUInt32BE(p), type = buf.toString('ascii', p + 4, p + 8), data = buf.slice(p + 8, p + 8 + len);
    if (type === 'IHDR') { w = data.readUInt32BE(0); h = data.readUInt32BE(4); ct = data[9]; } else if (type === 'IDAT') idat.push(data); else if (type === 'IEND') break;
    p += 12 + len;
  }
  const ch = { 0: 1, 2: 3, 4: 2, 6: 4 }[ct]; const raw = zlib.inflateSync(Buffer.concat(idat));
  const stride = w * ch, out = []; let prev = Buffer.alloc(stride);
  for (let y = 0; y < h; y++) {
    const f = raw[y * (stride + 1)], line = Buffer.from(raw.slice(y * (stride + 1) + 1, (y + 1) * (stride + 1)));
    for (let i = 0; i < stride; i++) {
      const a = i >= ch ? line[i - ch] : 0, b = prev[i], c = i >= ch ? prev[i - ch] : 0;
      if (f === 1) line[i] = (line[i] + a) & 255; else if (f === 2) line[i] = (line[i] + b) & 255; else if (f === 3) line[i] = (line[i] + ((a + b) >> 1)) & 255;
      else if (f === 4) { const pp = a + b - c, pa = Math.abs(pp - a), pb = Math.abs(pp - b), pc = Math.abs(pp - c); line[i] = (line[i] + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c)) & 255; }
    }
    for (let x = 0; x < w; x++) out.push([line[x * ch], line[x * ch + (ch >= 3 ? 1 : 0)], line[x * ch + (ch >= 3 ? 2 : 0)]]);
    prev = line;
  }
  return out;
}
const crcT = (() => { const t = []; for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
function crc32(b) { let c = 0xFFFFFFFF; for (const x of b) c = crcT[(c ^ x) & 255] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; }
function encodePng(w, h, rgba) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (w * 4 + 1)] = 0; rgba.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4); }
  const chunk = (t, d) => { const b = Buffer.alloc(12 + d.length); b.writeUInt32BE(d.length, 0); b.write(t, 4, 'ascii'); d.copy(b, 8); b.writeUInt32BE(crc32(b.slice(4, 8 + d.length)), 8 + d.length); return b; };
  const ih = Buffer.alloc(13); ih.writeUInt32BE(w, 0); ih.writeUInt32BE(h, 4); ih[8] = 8; ih[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ih), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}
// palette average colours
const COL = {};
for (const k of Object.keys(MAT)) {
  try { const px = decodePng(fs.readFileSync(path.join(AS, 'textures/item/gun/mat', MAT[k] + '.png'))); let r = 0, g = 0, b = 0; px.forEach(p => { r += p[0]; g += p[1]; b += p[2]; }); COL[k] = [r / px.length, g / px.length, b / px.length].map(Math.round); }
  catch (e) { COL[k] = [70, 70, 70]; }
}
const lt = (c, n) => c.map(v => Math.max(0, Math.min(255, v + n)));
let PLATE_N = 3; // decal noise cap (rifles/SMGs run at 2: smooth next to the 2 px/u palette faces)
let seed = 1; const rnd = () => (seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296;

class Canvas {
  constructor(w, h) { this.w = w; this.h = h; this.d = Array.from({ length: w * h }, () => [0, 0, 0, 0]); }
  set(x, y, c) { if (x >= 0 && y >= 0 && x < this.w && y < this.h) this.d[y * this.w + x] = [c[0], c[1], c[2], 255]; }
  get(x, y) { return this.d[y * this.w + x]; }
  rect(x, y, w, h, c) { for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) this.set(x + i, y + j, c); }
  plate(c, n = 3, hi = 16, lo = 14) { n = Math.min(n, PLATE_N); for (let y = 0; y < this.h; y++) for (let x = 0; x < this.w; x++) { let v = (rnd() - 0.5) * 2 * n - 9 * Math.pow(y / this.h, 2) + (x === 0 || x === this.w - 1 ? -3 : 0); if (y === 0) v += hi; if (y === this.h - 1 && this.h > 2) v -= lo; this.set(x, y, lt(c, Math.round(v))); } }
  shade(x, y, w, h, n) { for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) { const p = this.get(x + i, y + j); if (p && p[3]) this.set(x + i, y + j, lt(p, n)); } }
  vlines(x0, x1, y0, y1, step, n) { for (let x = x0; x <= x1; x += step) this.shade(x, y0, 1, y1 - y0 + 1, n); }
  hlines(x0, x1, y0, y1, step, n) { for (let y = y0; y <= y1; y += step) this.shade(x0, y, x1 - x0 + 1, 1, n); }
  border(x, y, w, h, n) { this.shade(x, y, w, 1, n); this.shade(x, y + h - 1, w, 1, n); this.shade(x, y, 1, h, n); this.shade(x + w - 1, y, 1, h, n); }
  checker(x, y, w, h, n) { for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) if ((i + j) % 2 === 0) this.shade(x + i, y + j, 1, 1, n); }
  flipX() { const o = new Canvas(this.w, this.h); for (let y = 0; y < this.h; y++) for (let x = 0; x < this.w; x++) o.d[y * this.w + x] = this.d[y * this.w + (this.w - 1 - x)]; return o; }
}

class Gun {
  constructor(id, S) { this.id = id; this.S = S; this.els = []; this.used = new Set(); this.painters = {}; this.reg = {}; }
  P(name, fn) { this.painters[name] = fn; }
  // deco: {side|R|L: name, up: name, ...}. R = +z (south) face, L = -z (north) face (mirrored automatically).
  b(name, x1, y1, z1, x2, y2, z2, t, rz, org, deco) {
    if (this.T) for (const [re, nk, ok] of this.T) if (re.test(name) && (!ok || ok === t)) { t = nk; break; }
    this.used.add(t);
    const dx = x2 - x1, dy = y2 - y1, dz = z2 - z1, cl = v => r2(Math.min(64, Math.max(0.25, v)));
    const pal = (w, h) => ({ texture: '#' + KEY[t], uv: [0, 0, cl(w * 2), cl(h * 2)] }); // 2 px/u (= gen-b density)
    const e = { name, from: [r2(x1), r2(y1), r2(z1)], to: [r2(x2), r2(y2), r2(z2)] };
    if (rz) { e.rotationOrigin = (org || [(x1 + x2) / 2, (y1 + y2) / 2, 8]).map(r2); e.rotationZ = rz; }
    e.faces = { north: pal(dx, dy), east: pal(dz, dy), south: pal(dx, dy), west: pal(dz, dy), up: pal(dx, dz), down: pal(dx, dz) };
    const D = deco || {};
    const put = (face, dn, m, fw, fh, kind) => { const key = dn + (m ? '|m' : ''); e.faces[face] = { _d: key }; if (!this.reg[dn]) this.reg[dn] = { w: Math.max(2, Math.round(fw * this.S)), h: Math.max(2, Math.round(fh * this.S)), x1, y1, y2, z1, kind }; this.reg[dn].used = true; (this.reg[dn].keys = this.reg[dn].keys || new Set()).add(key); };
    if (D.side) { put('south', D.side, 0, dx, dy, 'side'); put('north', D.side, 1, dx, dy, 'side'); }
    if (D.R) put('south', D.R, 0, dx, dy, 'side');
    if (D.L) put('north', D.L, 1, dx, dy, 'side');
    if (D.up) put('up', D.up, 0, dx, dz, 'top');
    if (D.W) put('west', D.W, 0, dz, dy, 'side');
    this.els.push(e); return e;
  }
  seg(name, px, py, w, len, z1, z2, t, ang, deco) { // rear-top corner pivot (curved mags)
    this.b(name, px, py - len, z1, px + w, py, z2, t, ang, [px, py, 8], deco);
    const a = rad(ang || 0); return [px + len * Math.sin(a), py - len * Math.cos(a)];
  }
  chain(prefix, px, py, w, lens, z1, z2, t, angles, deco) {
    let p = [px, py]; angles.forEach((a, i) => { p = this.seg(prefix + (i + 1), p[0], p[1], w, lens[i] || lens[0], z1, z2, t, a, deco); }); return p;
  }
  gseg(name, cx, cy, w, len, z1, z2, t, ang, deco, ext) { // top-centre pivot (grips); ext = extra length above pivot (hidden inside receiver)
    this.b(name, cx - w / 2, cy - len, z1, cx + w / 2, cy + (ext || 0), z2, t, ang, [cx, cy, 8], deco);
  }
  // bore-relative helpers: this.M = [muzzle x, bore y]; dx/dy relative to it
  r(name, dx1, dy1, dx2, dy2, z1, z2, t, rz, orgRel, deco) { const [mx, my] = this.M; return this.b(name, mx + dx1, my + dy1, z1, mx + dx2, my + dy2, z2, t, rz, orgRel ? [mx + orgRel[0], my + orgRel[1], 8] : undefined, deco); }
  // grip slab: top-centre pivot (dx,dy), width w, length len below the pivot, ext above; ang about pivot
  rg(name, cdx, cdy, w, len, z1, z2, t, ang, deco, ext) { const [mx, my] = this.M; this.b(name, mx + cdx - w / 2, my + cdy - len, z1, mx + cdx + w / 2, my + cdy + (ext || 0), z2, t, ang, [mx + cdx, my + cdy, 8], deco); }
  // curved mag chain from a rear-top corner given relative to bore
  rchain(prefix, pdx, pdy, w, lens, z1, z2, t, angles, deco) { const [mx, my] = this.M; return this.chain(prefix, mx + pdx, my + pdy, w, lens, z1, z2, t, angles, deco); }
  write(mp) {
    // ground the gun: shift everything up so the lowest rotated corner is at y = 0
    let minY = 1e9; for (const e of this.els) { const [x1, y1] = e.from, [x2, y2] = e.to; const pts = [[x1, y1], [x2, y1], [x1, y2], [x2, y2]]; for (const [x, y] of pts) { let py = y; if (e.rotationZ) { const a = e.rotationZ * Math.PI / 180, o = e.rotationOrigin; py = o[1] + (x - o[0]) * Math.sin(a) + (y - o[1]) * Math.cos(a); } minY = Math.min(minY, py); } }
    const sh = -minY; if (Math.abs(sh) > 1e-6) { for (const e of this.els) { e.from[1] = r2(e.from[1] + sh); e.to[1] = r2(e.to[1] + sh); if (e.rotationOrigin) e.rotationOrigin[1] = r2(e.rotationOrigin[1] + sh); } for (const k of Object.keys(mp)) if (Array.isArray(mp[k])) mp[k][1] = r2(mp[k][1] + sh); }
    this.zfixes = resolveZFight(this.els); // separate coplanar overlapping faces by 0.03 u (detail protrudes over host)
    PLATE_N = this.S === 6 ? 2 : 3;
    // paint + pack decals
    const items = [];
    for (const [dn, r] of Object.entries(this.reg)) {
      const c = new Canvas(r.w, r.h); const S = this.S;
      const ctx = { X: u => Math.round((u - r.x1) * S), Y: u => Math.round((r.y2 - u) * S), Z: u => Math.round((u - r.z1) * S), w: r.w, h: r.h, S };
      if (!this.painters[dn]) throw new Error('no painter ' + dn); this.painters[dn](c, ctx);
      r.canvas = c;
      for (const k of r.keys) items.push({ key: k, c: k.endsWith('|m') ? c.flipX() : c });
    }
    items.sort((a, b) => b.c.h - a.c.h || b.c.w - a.c.w);
    const AW = ATLAS, pos = {}; let x = 1, y = 1, rowH = 0;
    for (const it of items) {
      if (x + it.c.w + 1 > AW) { x = 1; y += rowH + 1; rowH = 0; }
      if (y + it.c.h + 1 > ATLAS) throw new Error(this.id + ' atlas overflow at ' + it.key);
      pos[it.key] = [x / 2, y / 2, (x + it.c.w) / 2, (y + it.c.h) / 2]; it.x = x; it.y = y; x += it.c.w + 1; rowH = Math.max(rowH, it.c.h);
    }
    const atlas = new Canvas(ATLAS, ATLAS);
    for (const it of items) for (let j = 0; j < it.c.h; j++) for (let i = 0; i < it.c.w; i++) { const p = it.c.get(i, j); if (p[3]) atlas.set(it.x + i, it.y + j, p); }
    const buf = Buffer.alloc(ATLAS * ATLAS * 4); atlas.d.forEach((p, i) => { buf[i * 4] = p[0]; buf[i * 4 + 1] = p[1]; buf[i * 4 + 2] = p[2]; buf[i * 4 + 3] = p[3]; });
    const tdir = path.join(OUT, 'textures/item/gun', this.id); fs.mkdirSync(tdir, { recursive: true });
    fs.writeFileSync(path.join(tdir, 'detail.png'), encodePng(ATLAS, ATLAS, buf));
    this.els.forEach(e => { for (const f of Object.values(e.faces)) if (f._d) { f.texture = '#detail'; f.uv = pos[f._d]; delete f._d; } });
    const textures = {}; this.used.forEach(t => textures[KEY[t]] = 'modernarsenal:item/gun/mat/' + MAT[t]);
    textures.detail = 'modernarsenal:item/gun/' + this.id + '/detail';
    const shape = { editor: { allAngles: false }, textureWidth: 64, textureHeight: 64, textures, elements: this.els };
    fs.writeFileSync(path.join(SHAPE_DIR, this.id + '.json'), JSON.stringify(shape, null, 1));
    let live = {}; try { live = JSON.parse(fs.readFileSync(path.join(AS, 'config/mountpoints', this.id + '.json'), 'utf8')); } catch (e) { }
    // Only the 6 mount-point keys are generated; every other key (transforms, holdAnimation, viewModel, view: written by
    // tools/shapepreview/derive-transforms.js) is preserved.
    fs.writeFileSync(path.join(MP_DIR, this.id + '.json'), JSON.stringify(Object.assign({}, live, mp), null, 1));
    let maxX = -1e9, minX = 1e9, maxY = -1e9;
    this.els.forEach(e => { maxX = Math.max(maxX, e.from[0], e.to[0]); minX = Math.min(minX, e.from[0], e.to[0]); maxY = Math.max(maxY, e.to[1]); });
    console.log(this.id, 'elements', this.els.length, 'len', r2(maxX - minX), 'atlas rows used to y', y + rowH, 'height', r2(maxY));
  }
}
function tfm(cat, L, H, gx, gy) {
  const gs = Math.min(16 / L, 16 / (H * 1.4)) * 0.9, hs = cat === 'pistol' ? 0.55 : cat === 'smg' ? 0.5 : 0.45;
  const o = { x: r2(gx / 16), y: r2(gy / 16), z: 0.5 };
  const fp = { pistol: { translation: { x: 0.05, y: -0.25, z: -0.45 }, rotation: { x: 0, y: 90, z: 0 } }, smg: { translation: { x: 0.05, y: -0.3, z: -0.55 }, rotation: { x: 0, y: 90, z: 0 } }, rifle: { translation: { x: 0.05, y: -0.3, z: -0.6 }, rotation: { x: 0, y: 90, z: 0 } } }[cat];
  const tp = { pistol: { translation: { x: -0.9, y: -0.1, z: -0.5 }, rotation: { x: 0, y: -90, z: 90 } }, smg: { translation: { x: -1.0, y: -0.1, z: -0.5 }, rotation: { x: 0, y: -90, z: 90 } }, rifle: { translation: { x: -1.05, y: -0.05, z: -0.5 }, rotation: { x: 0, y: -90, z: 90 } } }[cat];
  return {
    fpHandTransform: { translation: fp.translation, rotation: fp.rotation, origin: o, scale: hs },
    tpHandTransform: { translation: tp.translation, rotation: tp.rotation, origin: o, scale: hs },
    guiTransform: { translation: { x: 0, y: 0, z: 0 }, rotation: { x: -12, y: -20, z: 0 }, origin: { x: r2(L / 32), y: r2(H / 32), z: 0.5 }, scale: r2(gs) },
    groundTransform: { translation: { x: 0, y: 0, z: 0 }, rotation: { x: 0, y: 0, z: 90 }, origin: { x: r2(L / 32), y: r2(H / 32), z: 0.5 }, scale: cat === 'pistol' ? 1.0 : cat === 'smg' ? 0.8 : 0.7 }
  };
}
const mp = (cat, L, H, gx, gy, m) => m;
const DOT = { white: [235, 235, 235], red: [210, 40, 40], yellow: [225, 200, 60], green: [60, 170, 70] };
const dot = (c, x, y, col) => c.set(x, y, col);
// generic painters
const panelP = (base, bord) => (c, { w, h }) => { c.plate(base, 4, 8, 10); c.border(0, 0, w, h, -14); if (w > 4 && h > 4) { c.checker(1, 1, w - 2, h - 2, bord); c.set(Math.floor(w / 2), 1, [150, 150, 155]); } };


// ---- painter helpers (units based; ctx = {X,Y,Z,S,w,h}) ----
const RIVET = [150, 150, 155], BLACK = [10, 10, 12];
const grooves = (c, x0, x1, pitch, y0, y1, n) => { for (let x = x0; x <= x1; x += pitch) c.shade(Math.round(x), y0, 1, Math.max(1, y1 - y0), n); };
const hgrooves = (c, y0, y1, pitch, x0, x1, n) => { for (let y = y0; y <= y1; y += pitch) c.shade(x0, Math.round(y), Math.max(1, x1 - x0), 1, n); };
const dark = (c, x, y, w, h, hi) => { c.rect(x, y, Math.max(1, w), Math.max(1, h), BLACK); if (hi) c.shade(x, y, Math.max(1, w), 1, 16); };
const screw = (c, x, y) => { c.set(x, y, RIVET); };
const panelDecal = (base, n) => (c, { w, h, S }) => { c.plate(base, 4, 8, 10); c.border(0, 0, w, h, -16); const st = Math.max(2, Math.round(S * 0.18)); for (let y = 2; y < h - 2; y += st) for (let x = 2; x < w - 2; x += st) { c.shade(x, y, 1, 1, n); c.shade(x + (st >> 1), y + (st >> 1), 1, 1, -n); } screw(c, w >> 1, 2); screw(c, w >> 1, h - 3); };

// ===================================================== M1911 (12 px/u)
{
  const g = new Gun('m1911', 12); g.M = [6.9, 3.8]; const BL = COL.gm, FR = COL.sw; g.T = [[/^(frame|dust_cover_tip|guard_|grip_frame|beavertail|grip_safety|recoil_plug)/, 'sw'], [/^mag_baseplate/, 'bp'], [/./, 'gm', 'bl']]; const A = d => g.M[0] + d, B = d => g.M[1] + d;
  g.P('slide_R', (c, { X, Y, w, h, S }) => { c.plate(BL, 3); grooves(c, X(A(-1.4)), X(A(-0.55)), 2, 1, h - 1, -20); dark(c, X(A(-4.6)), Y(B(0.5)), X(A(-3.2)) - X(A(-4.6)), Y(B(0.05)) - Y(B(0.5)), true); c.set(X(A(-3.0)), Y(B(0.3)), [150, 150, 155]); c.hlines(1, w - 2, h - 1, h - 1, 1, -14); });
  g.P('slide_L', (c, { X, Y, w, h }) => { c.plate(BL, 3); grooves(c, X(A(-1.4)), X(A(-0.55)), 2, 1, h - 1, -20); c.hlines(1, w - 2, h - 1, h - 1, 1, -14); });
  g.P('slide_top', (c, { X, w, h }) => { c.plate(BL, 2); c.rect(0, 0, w, 1, lt(BL, 22)); c.rect(0, h - 1, w, 1, lt(BL, -14)); });
  g.P('frame_side', (c, { X, Y, w, h }) => { c.plate(FR, 3); c.hlines(1, w - 2, h - 1, h - 1, 1, -12); dark(c, X(A(-4.4)), 2, X(A(-3.7)) - X(A(-4.4)), 2, false); screw(c, X(A(-5.9)), h - 3); });
  g.P('panel', panelDecal(COL.wd, 16));
  g.P('ridge', (c, { w, h }) => { c.plate(BL, 3, 22, 0); });
  g.r('frame', -6.2, -0.62, -1.45, -0.3, 7.6, 8.4, 'bl', 0, 0, { side: 'frame_side' });
  g.r('dust_cover_tip', -1.5, -0.62, -1.2, -0.3, 7.7, 8.3, 'bl');
  g.r('slide', -6.4, -0.3, -0.1, 0.5, 7.6, 8.4, 'bl', 0, 0, { R: 'slide_R', L: 'slide_L' });
  g.r('slide_serr_bevel', -6.4, 0.5, -0.1, 0.6, 7.72, 8.28, 'bl', 0, 0, { up: 'slide_top' });
  for (let i = 0; i < 4; i++) { const x = -5.85 + i * 0.3; g.r('slide_serr_R' + (i + 1), x, -0.2, x + 0.2, 0.55, 8.4, 8.55, 'bl', 0, 0, { up: 'ridge' }); g.r('slide_serr_L' + (i + 1), x, -0.2, x + 0.2, 0.55, 7.45, 7.6, 'bl', 0, 0, { up: 'ridge' }); }
  g.r('barrel_bushing', -0.9, -0.3, 0.0, 0.3, 7.7, 8.3, 'sw');
  g.r('barrel_tip', -0.25, -0.25, 0.0, 0.25, 7.75, 8.25, 'bp');
  g.r('recoil_plug', -1.2, -0.62, -0.6, -0.3, 7.75, 8.25, 'sw');
  g.r('sight_front', -0.95, 0.6, -0.5, 0.85, 7.875, 8.125, 'bl');
  g.r('sight_rear_base', -5.9, 0.6, -5.4, 0.7, 7.65, 8.35, 'bl');
  g.r('sight_rear_L', -5.9, 0.6, -5.4, 0.85, 7.65, 7.9, 'bl');
  g.r('sight_rear_R', -5.9, 0.6, -5.4, 0.85, 8.1, 8.35, 'bl');
  g.r('hammer_stem', -6.5, -0.3, -6.0, 0.35, 7.85, 8.15, 'bp');
  g.r('hammer_spur', -6.9, 0.05, -6.4, 0.4, 7.8, 8.2, 'bp');
  g.r('beavertail', -7.0, -0.62, -5.8, -0.3, 7.7, 8.3, 'bl');
  g.r('grip_safety', -6.4, -1.3, -5.7, -0.62, 7.85, 8.15, 'bl');
  g.r('thumb_safety', -5.6, -0.3, -4.8, 0.1, 7.4, 7.6, 'bl');
  g.r('slide_stop', -4.4, -0.55, -3.6, -0.3, 7.4, 7.6, 'bl');
  g.r('mag_release', -4.9, -1.5, -4.55, -1.15, 7.4, 7.6, 'sw');
  g.r('trigger', -4.15, -1.4, -3.85, -0.62, 7.85, 8.15, 'ch');
  g.r('trigger_shoe', -4.0, -1.4, -3.7, -1.05, 7.85, 8.15, 'ch');
  g.r('guard_bottom', -4.55, -1.7, -3.0, -1.35, 7.75, 8.25, 'bl');
  g.r('guard_front', -3.35, -1.7, -3.0, -0.62, 7.75, 8.25, 'bl');
  g.r('guard_rear', -4.7, -1.7, -4.4, -0.62, 7.75, 8.25, 'bl');
  g.rg('grip_frame', -4.95, -0.62, 1.3, 3.1, 7.7, 8.3, 'bl', -22.5, null, 0.8);
  g.rg('grip_panel_L', -5.0, -0.8, 1.15, 2.6, 7.45, 7.7, 'wd', -22.5, { L: 'panel' });
  g.rg('grip_panel_R', -5.0, -0.8, 1.15, 2.6, 8.3, 8.55, 'wd', -22.5, { R: 'panel' });
  g.r('mag_baseplate', -5.8, -4.02, -4.1, -3.72, 7.65, 8.35, 'bp', -22.5, [-4.95, -0.62]);
  g.write({ muzzle: [6.9, 3.8, 8], eject: [A(-3.6), B(0.4), 8.4], optic: [A(-3.2), B(0.6), 8], muzzleAttach: [6.9, 3.8, 8], underbarrel: [A(-1.4), B(-0.62), 8], magazine: [0.8, 0, 8] });
}
// ===================================================== M9 (12 px/u)
{
  const g = new Gun('m9', 12); g.M = [6.8, 4.25]; const BP = COL.bp, SL = COL.gm; g.T = [[/^(slide_rear|wall_|slide_front|slide_top_rear|slide_serr|sight_)/, 'gm'], [/^(decocker|hammer|slide_stop|mag_release)/, 'sw', 'bl']]; const A = d => g.M[0] + d, B = d => g.M[1] + d;
  g.P('rear_R', (c, { X, Y, w, h }) => { c.plate(SL, 2); grooves(c, X(A(-5.4)), X(A(-4.4)), 2, 1, h - 1, 12); c.set(X(A(-3.9)), 2, RIVET); });
  g.P('rear_L', (c, { X, Y, w, h }) => { c.plate(SL, 2); grooves(c, X(A(-5.4)), X(A(-4.4)), 2, 1, h - 1, 12); });
  g.P('wall_R', (c, { X, Y, w, h }) => { c.plate(SL, 2); dark(c, X(A(-3.2)), 2, X(A(-1.6)) - X(A(-3.2)), Math.max(2, h - 5), true); c.set(X(A(-1.0)), 3, [230, 230, 230]); });
  g.P('wall_L', (c, { w, h }) => { c.plate(SL, 2); });
  g.P('frame_side', (c, { X, Y, w, h }) => { c.plate(BP, 2); c.shade(X(A(-3.5)), 1, X(A(-0.3)) - X(A(-3.5)), 1, 12); hgrooves(c, 2, h - 2, 2, X(A(-4.9)), X(A(-3.4)), -8); c.rect(X(A(-3.9)), 2, 3, 2, RIVET); });
  g.P('panel', panelDecal(COL.rg, 10));
  g.P('rear_W', (c, { Z, X, Y, w, h }) => { c.plate(SL, 2); for (const z of [7.6, 7.7, 7.8, 8.2, 8.3, 8.4]) c.shade(Z(z), 1, 1, Math.max(1, h - 5), -22); c.shade(0, Y(B(0.15)), w, 1, -26); });
  g.P('ridge', (c) => { c.plate(SL, 2, 18, 0); });
  g.r('frame', -6.4, -0.95, -0.15, -0.5, 7.55, 8.45, 'bp', 0, 0, { side: 'frame_side' });
  g.r('frame_rear', -6.6, -1.35, -5.0, -0.95, 7.6, 8.4, 'bp');
  g.r('slide_rear', -6.0, -0.5, -3.9, 0.3, 7.5, 8.5, 'bp', 0, 0, { R: 'rear_R', L: 'rear_L', W: 'rear_W' });
  g.r('wall_L', -3.9, -0.5, -1.0, 0.15, 7.5, 7.8, 'bp', 0, 0, { L: 'wall_L' });
  g.r('wall_R', -3.9, -0.5, -1.0, 0.15, 8.2, 8.5, 'bp', 0, 0, { R: 'wall_R' });
  g.r('slide_front', -1.0, -0.5, -0.1, 0.25, 7.5, 8.5, 'bp');
  g.r('barrel', -3.9, -0.25, -0.1, 0.2, 7.75, 8.25, 'ch');
  g.r('barrel_lock', -3.7, 0.2, -2.6, 0.38, 7.7, 8.3, 'sw');
  g.r('slide_top_rear', -6.0, 0.3, -3.9, 0.4, 7.6, 8.4, 'bp');
  g.r('barrel_tip', -0.1, -0.25, 0.0, 0.2, 7.75, 8.25, 'bp');
  for (let i = 0; i < 4; i++) { const x = -5.35 + i * 0.3; g.r('slide_serr_R' + (i + 1), x, -0.4, x + 0.2, 0.2, 8.5, 8.65, 'bp', 0, 0, { up: 'ridge' }); g.r('slide_serr_L' + (i + 1), x, -0.4, x + 0.2, 0.2, 7.35, 7.5, 'bp', 0, 0, { up: 'ridge' }); }
  g.r('sight_front', -0.9, 0.2, -0.4, 0.45, 7.875, 8.125, 'bp');
  g.r('sight_rear_L', -5.9, 0.4, -5.4, 0.65, 7.68, 7.85, 'bp'); // art pass: thinner M9 ears, 0.3 u notch
  g.r('sight_rear_R', -5.9, 0.4, -5.4, 0.65, 8.15, 8.32, 'bp');
  g.r('hammer', -6.5, -0.45, -5.8, 0.15, 7.85, 8.15, 'bl');
  g.r('decocker', -5.6, -0.25, -4.8, 0.1, 8.5, 8.7, 'bl');
  g.r('decocker_L', -5.6, -0.25, -4.8, 0.1, 7.3, 7.5, 'bl');
  g.r('slide_stop', -4.2, -0.8, -3.4, -0.5, 7.4, 7.6, 'bl');
  g.r('mag_release', -4.8, -1.55, -4.45, -1.2, 8.4, 8.6, 'bl');
  g.r('trigger', -4.2, -1.95, -3.85, -0.95, 7.85, 8.15, 'ch');
  g.r('trigger_shoe', -4.05, -1.95, -3.7, -1.5, 7.85, 8.15, 'ch');
  g.r('guard_bottom', -4.6, -2.15, -2.7, -1.8, 7.7, 8.3, 'bp');
  g.r('guard_front', -3.1, -2.15, -2.7, -0.95, 7.7, 8.3, 'bp');
  g.r('guard_rear', -4.75, -2.15, -4.4, -0.95, 7.7, 8.3, 'bp');
  g.rg('grip_frame', -4.7, -0.95, 1.4, 3.3, 7.6, 8.4, 'bp', -22.5, null, 0.8);
  g.rg('grip_panel_L', -4.75, -1.1, 1.25, 2.8, 7.35, 7.6, 'rg', -22.5, { L: 'panel' });
  g.rg('grip_panel_R', -4.75, -1.1, 1.25, 2.8, 8.4, 8.65, 'rg', -22.5, { R: 'panel' });
  g.r('mag_baseplate', -5.55, -4.55, -3.85, -4.25, 7.55, 8.45, 'bp', -22.5, [-4.7, -0.95]);
  g.write({ muzzle: [6.8, 4.25, 8], eject: [A(-2.4), B(0.15), 8.5], optic: [A(-4.8), B(0.4), 8], muzzleAttach: [6.8, 4.25, 8], underbarrel: [A(-1.6), B(-0.95), 8], magazine: [0.9, 0, 8] });
}
// ===================================================== DEAGLE (12 px/u)
{
  const g = new Gun('deagle', 12); g.M = [8.5, 4.2]; const GM = COL.gm; g.T = [[/^(slide$|slide_front|slide_serr)/, 'sw'], [/^(frame|guard_|grip_frame|mag_baseplate)/, 'gm', 'gm'], [/^shroud_(upper|mid)/, 'ch', 'ch']]; const A = d => g.M[0] + d, B = d => g.M[1] + d;
  g.P('slide_R', (c, { X, Y, w, h }) => { c.plate(COL.sw, 3); dark(c, X(A(-5.0)), Y(B(0.15)), X(A(-3.1)) - X(A(-5.0)), Y(B(-0.3)) - Y(B(0.15)), true); hgrooves(c, 2, h - 2, 3, X(A(-2.9)), X(A(-0.9)), 14); });
  g.P('slide_L', (c, { X, Y, w, h }) => { c.plate(COL.sw, 3); hgrooves(c, 2, h - 2, 3, X(A(-2.9)), X(A(-0.9)), 14); });
  g.P('shroud', (c, { w, h }) => { c.plate(COL.ch, 4); hgrooves(c, 2, h - 2, 4, 1, w - 2, -24); });
  g.P('rail_top', (c, { w, h }) => { c.plate(COL.rail, 2); grooves(c, 1, w - 2, 3, 0, h, -18); });
  g.P('panel', panelDecal(COL.rg, 12));
  g.P('slide_W', (c, { Z, Y, w, h }) => { c.plate(COL.sw, 3); for (const z of [7.4, 7.55, 7.7, 8.3, 8.45, 8.6]) c.shade(Z(z), 2, 1, Math.max(1, h - 6), -24); c.shade(0, Y(B(0.2)), w, 1, -26); });
  g.P('frame_side', (c, { X, Y, w, h }) => { c.plate(COL.gm, 3); c.hlines(1, w - 2, h - 1, h - 1, 1, -10); screw(c, X(A(-5.0)), 3); });
  g.P('ridge', (c) => { c.plate(COL.sw, 3, 22, 0); });
  g.P('rib', (c) => { c.plate(COL.rail, 2, 14, 0); });
  g.r('frame', -7.0, -1.0, -4.5, -0.45, 7.4, 8.6, 'gm', 0, 0, { side: 'frame_side' });
  g.r('frame_front', -4.5, -0.75, -0.25, -0.45, 7.5, 8.5, 'gm', 0, 0, { side: 'frame_side' });
  g.r('frame_front_low', -4.2, -1.0, -0.4, -0.75, 7.8, 8.2, 'gm');
  g.r('slide', -7.6, -0.45, -4.9, 0.35, 7.2, 8.8, 'gm', 0, 0, { R: 'slide_R', L: 'slide_L', W: 'slide_W' });
  g.r('slide_serr_bevel', -7.6, 0.35, -4.9, 0.45, 7.4, 8.6, 'gm');
  g.r('slide_front', -4.9, -0.45, -0.8, 0.3, 7.3, 8.7, 'gm', 0, 0, { R: 'slide_R', L: 'slide_L' });
  g.r('shroud_upper', -0.9, -0.05, 0.0, 0.4, 7.45, 8.55, 'ch', 0, 0, { side: 'shroud' });
  g.r('shroud_mid', -0.9, -0.55, 0.0, -0.05, 7.6, 8.4, 'ch', 0, 0, { side: 'shroud' });
  g.r('shroud_lower', -0.9, -0.95, 0.0, -0.55, 7.8, 8.2, 'ch');
  g.r('muzzle_ring', -0.25, -0.35, 0.0, 0.35, 7.75, 8.25, 'sw');
  g.r('rail_base', -4.9, 0.25, -0.1, 0.35, 7.7, 8.3, 'rail', 0, 0, { up: 'rail_top' });
  // v0.600 fix: low, wider rail ribs (0.15 u, were 0.25 u battlements at the hip)
  for (let i = 0; i < 9; i++) { const x = -4.75 + i * 0.5; g.r('rail_rib' + (i + 1), x, 0.35, x + 0.3, 0.5, 7.7, 8.3, 'rail', 0, 0, { up: 'rib' }); }
  for (let i = 0; i < 5; i++) { const x = -6.0 + i * 0.3; g.r('slide_serr_R' + (i + 1), x, -0.35, x + 0.2, 0.4, 8.8, 8.95, 'gm', 0, 0, { up: 'ridge' }); g.r('slide_serr_L' + (i + 1), x, -0.35, x + 0.2, 0.4, 7.05, 7.2, 'gm', 0, 0, { up: 'ridge' }); }
  // v0.600 fix: the rear sight is one dovetailed blade (0.8 u wide, 0.25 u deep) with a 0.3 u notch, not two black dice; same top and notch
  g.r('sight_rear_L', -7.35, 0.45, -7.1, 0.75, 7.6, 7.85, 'bp');
  g.r('sight_rear_R', -7.35, 0.45, -7.1, 0.75, 8.15, 8.4, 'bp');
  g.r('sight_rear_B', -7.35, 0.45, -7.1, 0.56, 7.85, 8.15, 'bp');
  g.r('sight_front', -0.8, 0.35, -0.35, 0.8, 7.875, 8.125, 'bp');   // down to the rail base (the ribs are lower now)
  // v0.600 fix: the frame tang / beavertail runs 1.2 u behind the slide like the real gun (the rear was ~0.8 u short in the photo overlay)
  g.r('frame_tang', -8.8, -1.05, -6.95, -0.45, 7.55, 8.45, 'gm', 0, 0, { side: 'frame_side' });
  g.r('hammer', -7.95, -0.45, -7.55, 0.3, 7.85, 8.15, 'gm');
  g.r('safety', -6.9, -0.1, -6.0, 0.35, 8.8, 9.0, 'ch');
  g.r('safety_L', -6.9, -0.1, -6.0, 0.35, 7.0, 7.2, 'ch');
  g.r('slide_stop', -5.0, -0.7, -4.2, -0.4, 8.6, 8.85, 'ch');
  g.r('mag_release', -5.2, -1.2, -4.85, -0.85, 8.5, 8.75, 'ch');
  g.r('trigger', -5.25, -1.85, -4.9, -0.45, 7.85, 8.15, 'ch');
  g.r('trigger_shoe', -5.1, -1.85, -4.75, -1.35, 7.85, 8.15, 'ch');
  g.r('guard_bottom', -5.2, -2.0, -3.3, -1.65, 7.7, 8.3, 'gm');
  g.r('guard_front', -3.6, -2.0, -3.25, -0.45, 7.7, 8.3, 'gm');
  g.r('guard_rear', -5.4, -2.0, -5.05, -0.45, 7.7, 8.3, 'gm');
  g.rg('grip_frame', -6.5, -1.5, 2.0, 2.7, 7.5, 8.5, 'gm', -22.5, null, 1.0);
  g.rg('grip_panel_L', -6.55, -1.6, 1.8, 2.4, 7.25, 7.5, 'rg', -22.5, { L: 'panel' });
  g.rg('grip_panel_R', -6.55, -1.6, 1.8, 2.4, 8.5, 8.75, 'rg', -22.5, { R: 'panel' });
  g.r('mag_baseplate', -7.7, -4.5, -5.3, -4.2, 7.45, 8.55, 'gm', -22.5, [-6.5, -1.5]);
  g.write({ muzzle: [8.5, 4.2, 8], eject: [A(-4.0), B(0.3), 8.8], optic: [A(-3.0), B(0.55), 8], muzzleAttach: [8.5, 4.2, 8], underbarrel: [A(-2.0), B(-1.0), 8], magazine: [1.7, 0, 8] });
}

// ===================================================== MP5 A3-style (6 px/u)
{
  const g = new Gun('mp5', 6); g.M = [21.3, 6.6]; const GM = COL.gm, PB = COL.pb, PK = COL.pk; g.T = [[/^(receiver|rear_sight_base|cocking_tube|handguard_cap)/, 'pk'], [/./, 'gm', 'bl']]; const A = d => g.M[0] + d, B = d => g.M[1] + d;
  g.P('recv_R', (c, { X, Y, w, h }) => { c.plate(PK, 3); c.hlines(1, w - 2, Y(B(0.3)), Y(B(0.3)), 1, -18); dark(c, X(A(-11.2)), Y(B(0.7)), X(A(-8.9)) - X(A(-11.2)), Y(B(0.0)) - Y(B(0.7)), true); grooves(c, X(A(-12.6)), X(A(-11.6)), 2, 1, h - 1, -12); screw(c, X(A(-14.6)), h - 3); screw(c, X(A(-6.4)), h - 3); });
  g.P('recv_L', (c, { X, Y, w, h }) => { c.plate(PK, 3); c.hlines(1, w - 2, Y(B(0.3)), Y(B(0.3)), 1, -18); grooves(c, X(A(-12.6)), X(A(-11.6)), 2, 1, h - 1, -12); screw(c, X(A(-14.6)), h - 3); });
  g.P('hous_R', (c, { X, w, h }) => { c.plate(PB, 3); dot(c, X(A(-14.2)), 3, DOT.white); dot(c, X(A(-13.7)), 3, DOT.yellow); dot(c, X(A(-13.2)), 3, DOT.red); c.hlines(0, w - 1, h - 1, h - 1, 1, -10); });
  g.P('hous_L', (c, { X, w, h }) => { c.plate(PB, 3); dot(c, X(A(-14.2)), 3, DOT.white); dot(c, X(A(-13.7)), 3, DOT.yellow); dot(c, X(A(-13.2)), 3, DOT.red); });
  g.P('hguard', (c, { X, Y, w, h }) => { c.plate(PB, 3); for (let x = 3; x < w - 3; x += 3) { c.shade(x, 1, 1, 2, -20); c.shade(x, 3, 1, 2, -20); } c.border(0, 0, w, h, 6); }); // 2 rows of vertical slots
  g.P('tube', (c, { w, h }) => { c.plate(GM, 3); grooves(c, 2, w - 2, 4, 0, h, -10); });
  g.P('plate', (c, { w, h }) => { c.plate(COL.rg, 3); c.checker(1, 1, Math.max(1, w - 2), Math.max(1, h - 2), 9); });
  g.P('mag', (c, { w, h }) => { c.plate(COL.gm, 3); c.rect(w - 2, 1, 1, Math.max(1, h - 2), [20, 20, 24]); c.rect(2, 1, 1, Math.max(1, h - 2), lt(COL.gm, 14)); if (h > 5) { dot(c, w >> 1, 2, [210, 200, 170]); dot(c, w >> 1, h - 3, [210, 200, 170]); } });
  g.P('gripP', (c, { w, h }) => { c.plate(PB, 3); c.checker(1, 1, Math.max(1, w - 2), Math.max(1, h - 2), 10); });
  g.P('topP', (c, { X, Z, w, h }) => { c.plate(PK, 3); grooves(c, 1, w - 2, 4, 0, h, -12); for (const dx of [-13.6, -11.6, -9.6, -7.6]) { c.shade(X(A(dx)), Z(7.75), 1, 1, -34); c.shade(X(A(dx)), Z(8.25), 1, 1, -34); } c.shade(0, 0, w, 1, 12); c.shade(0, h - 1, w, 1, 12); }); // HK claw-mount dimples + edge highlights
  g.P('rib', (c) => { c.plate(GM, 3, 16, 0); });
  g.r('buttpad', -21.3, -2.95, -20.8, 0.7, 7.3, 8.7, 'rg', 0, 0, { side: 'plate' });
  g.r('stock_hook', -20.8, 0.2, -20.2, 0.7, 7.5, 8.5, 'rg');
  g.r('stock_a', -20.8, -0.4, -15.0, 0.3, 7.7, 8.3, 'gm', 0, 0, { side: 'tube' });
  g.r('stock_b', -20.8, -0.25, -15.0, 0.15, 7.6, 8.4, 'gm');
  g.r('stock_c', -16.2, -0.6, -15.0, 0.55, 7.2, 8.8, 'gm');
  g.r('receiver', -14.9, -0.5, -6.2, 0.8, 7.2, 8.8, 'gm', 0, 0, { R: 'recv_R', L: 'recv_L' });
  g.r('receiver_top', -14.5, 0.8, -6.2, 1.15, 7.5, 8.5, 'gm', 0, 0, { up: 'topP' });
  g.r('trigger_housing', -15.1, -2.0, -7.2, -0.5, 7.3, 8.7, 'pb', 0, 0, { R: 'hous_R', L: 'hous_L' });
  g.r('rear_sight_base', -13.3, 1.15, -11.9, 1.4, 7.5, 8.5, 'gm');
  // v0.600 fix: the diopter drum is a ring around a 0.34 u aperture on the sight line (y B(1.91)), so at ADS the front hood sits inside the
  // rear aperture like the real MP5 (it was a solid block the eye looked over)
  g.r('rear_sight_drum', -13.0, 1.4, -12.2, 1.74, 7.7, 8.3, 'gm');
  g.r('rear_sight_drum_t', -13.0, 2.08, -12.2, 2.3, 7.7, 8.3, 'gm');
  g.r('rear_sight_drum_L', -13.0, 1.74, -12.2, 2.08, 7.7, 7.83, 'gm');
  g.r('rear_sight_drum_R', -13.0, 1.74, -12.2, 2.08, 8.17, 8.3, 'gm');
  g.r('rear_sight_drum_capL', -12.9, 1.5, -12.3, 2.2, 7.6, 7.7, 'gm');
  g.r('rear_sight_drum_capR', -12.9, 1.5, -12.3, 2.2, 8.3, 8.4, 'gm');
  g.r('rear_sight_hole_L', -12.8, 1.7, -12.4, 2.0, 7.5, 7.6, 'sw');
  g.r('rear_sight_hole_R', -12.8, 1.7, -12.4, 2.0, 8.4, 8.5, 'sw');
  g.r('cocking_tube', -10.0, 0.25, -6.5, 0.6, 6.9, 7.25, 'gm');
  g.r('cocking_handle', -10.1, 0.55, -9.4, 1.15, 6.5, 7.2, 'bl');
  g.r('handguard', -6.2, -0.45, -1.6, 0.6, 7.0, 9.0, 'pb', 0, 0, { side: 'hguard' });
  g.r('handguard_top', -6.0, 0.6, -1.8, 0.75, 7.3, 8.7, 'pb');
  g.r('handguard_belly', -6.0, -0.65, -1.8, -0.45, 7.3, 8.7, 'pb');
  g.r('handguard_cap', -1.9, -0.55, -1.5, 0.7, 7.3, 8.7, 'gm');
  g.r('barrel', -1.6, -0.25, 0.0, 0.25, 7.75, 8.25, 'gm');
  g.r('muzzle_tip', -0.9, -0.3, 0.0, 0.3, 7.7, 8.3, 'bp');
  g.r('sight_base', -1.9, 0.7, -1.2, 0.95, 7.6, 8.4, 'gm');
  g.r('hood_L', -1.8, 0.95, -1.3, 2.0, 7.55, 7.8, 'gm');
  g.r('hood_R', -1.8, 0.95, -1.3, 2.0, 8.2, 8.45, 'gm');
  g.r('hood_top', -1.8, 1.9, -1.3, 2.1, 7.55, 8.45, 'gm');
  g.r('front_post', -1.65, 0.95, -1.45, 1.9, 7.9, 8.1, 'bp');
  g.rg('pistol_grip', -12.0, -2.1, 1.8, 3.1, 7.3, 8.7, 'pb', -22.5, null, 0.8);
  g.rg('grip_pad_L', -12.1, -2.2, 1.5, 2.6, 7.15, 7.3, 'rg', -22.5, { L: 'gripP' });
  g.rg('grip_pad_R', -12.1, -2.2, 1.5, 2.6, 8.7, 8.85, 'rg', -22.5, { R: 'gripP' });
  g.r('guard_bottom', -11.0, -3.3, -9.4, -2.95, 7.75, 8.25, 'pb');
  g.r('guard_front', -9.7, -3.3, -9.4, -2.0, 7.75, 8.25, 'pb');
  g.r('trigger', -10.9, -2.9, -10.55, -2.0, 7.85, 8.15, 'ch');
  g.r('selector', -14.6, -1.2, -13.5, -0.8, 8.7, 8.9, 'bl');
  g.r('selector_L', -14.6, -1.2, -13.5, -0.8, 7.1, 7.3, 'bl');
  g.r('magwell', -8.8, -2.2, -7.0, -0.5, 7.3, 8.7, 'pb');
  g.r('mag_paddle_R', -9.1, -2.4, -8.5, -1.9, 8.7, 9.2, 'bl');
  g.r('mag_paddle_L', -9.1, -2.4, -8.5, -1.9, 6.8, 7.3, 'bl');
  g.rchain('mag', -8.5, -1.5, 1.0, [1.6, 1.9, 1.9], 7.2, 8.8, 'bl', [0, 22.5, 22.5], { side: 'mag' });
  g.r('sling_loop_R', -4.3, -0.55, -3.7, -0.25, 8.95, 9.3, 'sw');
  g.r('sling_loop_L', -4.3, -0.55, -3.7, -0.25, 6.7, 7.05, 'sw');
  g.write({ muzzle: [21.3, 6.6, 8], eject: [A(-10.0), B(0.2), 8.8], optic: [A(-10.0), B(1.15), 8], muzzleAttach: [21.3, 6.6, 8], underbarrel: [A(-3.9), B(-0.65), 8], magazine: [A(-7.9), B(-2.2), 8] });
}
// ===================================================== UMP45 (6 px/u)
{
  const g = new Gun('ump45', 6); g.M = [21.6, 7.8]; const PB = COL.pb, UG = COL.gm; g.T = [[/^(receiver$|receiver_cover|handguard$|handguard_belly)/, 'gm'], [/./, 'gm', 'bl']]; const A = d => g.M[0] + d, B = d => g.M[1] + d;
  const umpPanel = (c, X, Y) => { const x0 = X(A(-15.0)), y0 = Y(B(0.7)), pw = X(A(-12.0)) - x0, ph = Y(B(-0.3)) - y0; for (let i = 0; i < 3; i++) c.border(x0 + i, y0 + i, pw - 2 * i, ph - 2 * i, -12); }; // moulded panel
  g.P('recv_R', (c, { X, Y, w, h }) => { c.plate(UG, 3); umpPanel(c, X, Y); dark(c, X(A(-11.4)), Y(B(0.9)), X(A(-8.4)) - X(A(-11.4)), Y(B(-0.1)) - Y(B(0.9)), true); c.hlines(1, w - 2, Y(B(0.0)), Y(B(0.0)), 1, -12); screw(c, X(A(-15.3)), 3); screw(c, X(A(-2.9)), 3); });
  g.P('recv_L', (c, { X, Y, w, h }) => { c.plate(UG, 3); umpPanel(c, X, Y); c.hlines(1, w - 2, Y(B(0.0)), Y(B(0.0)), 1, -12); screw(c, X(A(-15.3)), 3); });
  g.P('hguard', (c, { X, Y, w, h }) => { c.plate(UG, 3); for (let x = X(A(-5.6)); x < X(A(-3.0)); x += 4) dark(c, x, Y(B(0.3)), 2, Y(B(-0.3)) - Y(B(0.3)), false); screw(c, 3, 3); });
  g.P('gripP', (c, { w, h }) => { c.plate(PB, 3); c.checker(1, 1, Math.max(1, w - 2), Math.max(1, h - 2), 10); });
  g.P('mag', (c, { w, h }) => { c.plate(PB, 3); c.rect(2, 2, Math.max(1, w - 4), Math.max(1, h - 5), [56, 60, 64]); for (let y = 4; y < h - 4; y += 5) c.set(w - 3, y, [215, 205, 175]); for (const f of [1 / 3, 2 / 3]) c.shade(1, Math.round(h * f), Math.max(1, w - 2), 1, -14); c.rect(0, 0, 2, h, lt(PB, 10)); });
  g.P('pad', (c, { w, h }) => { c.plate(COL.rg, 3); for (const f of [0.25, 0.5, 0.75]) c.shade(0, Math.round(h * f), w, 2, -18); });
  g.P('chtop', (c, { w, h }) => { c.plate(UG, 3); c.rect(0, 0, w, 1, lt(UG, 22)); });
  g.P('topU', (c, { w, h }) => { c.plate(UG, 2, 20, 0); grooves(c, 3, w - 3, 6, 0, h, -10); });
  g.P('top', (c, { w, h }) => { c.plate(COL.rail, 2); });
  g.P('rib', (c) => { c.plate(COL.rail, 2, 16, 0); });
  g.P('arm', (c) => { c.plate(COL.gm, 3); });
  g.P('hood', (c, { w, h }) => { c.plate(COL.gm, 3); c.rect(w >> 1, h >> 1, 2, 2, BLACK); });
  g.r('buttplate', -21.6, -2.5, -21.1, 0.65, 7.45, 8.55, 'rg', 0, 0, { side: 'pad' });
  g.r('stock_arm_top', -21.1, 0.15, -16.0, 0.65, 7.6, 8.4, 'gm', 0, 0, { up: 'arm' });
  g.r('stock_arm_low', -21.1, -2.5, -18.0, -2.0, 7.6, 8.4, 'gm');
  g.r('stock_strut', -20.8, -2.25, -17.35, -1.75, 7.6, 8.4, 'gm', 38.5, [-20.8, -2.0]); // one diagonal strut (was 3 stair steps)
  g.r('stock_hinge', -17.2, -0.9, -15.9, 0.65, 7.4, 8.6, 'pb');
  g.r('receiver', -15.9, -0.5, -2.4, 1.0, 7.2, 8.8, 'pb', 0, 0, { R: 'recv_R', L: 'recv_L' });
  g.r('receiver_top', -15.9, 1.0, -2.4, 1.18, 7.5, 8.5, 'pb', 0, 0, { up: 'topU' });
  g.r('receiver_rib_L', -15.5, 0.0, -7.6, 0.25, 7.08, 7.2, 'pb');
  g.r('receiver_rib_R', -15.5, 0.0, -7.6, 0.25, 8.8, 8.92, 'pb');
  g.r('receiver_lower', -14.0, -1.8, -7.4, -0.5, 7.3, 8.7, 'pb');
  g.r('rail_base', -12.8, 1.18, -6.8, 1.35, 7.55, 8.45, 'rail', 0, 0, { up: 'top' });
  for (let i = 0; i < 12; i++) { const x = -12.7 + i * 0.5; g.r('rail_rib' + (i + 1), x, 1.35, x + 0.25, 1.48, 7.6, 8.4, 'rail', 0, 0, { up: 'rib' }); }
  // HK rotary diopter: short base, two short ears (7.9..8.1 sight gap), lighter drum so it reads as a part, not a slab
  g.r('sight_rear_base', -14.4, 1.18, -13.4, 1.45, 7.7, 8.3, 'bp');
  g.r('sight_rear_drum', -14.3, 1.45, -13.5, 1.7, 7.85, 8.15, 'gm'); // art pass: low drum + thin ears leave a 0.3 u notch the front post shows in
  g.r('sight_rear_L', -14.2, 1.45, -13.7, 2.05, 7.74, 7.85, 'bp');
  g.r('sight_rear_R', -14.2, 1.45, -13.7, 2.05, 8.15, 8.26, 'bp');
  g.r('charge_handle', -7.0, 0.4, -5.9, 1.0, 6.6, 7.2, 'gm', 0, 0, { up: 'chtop' });
  g.r('handguard', -6.3, -0.9, -2.2, 0.6, 7.1, 8.9, 'pb', 0, 0, { side: 'hguard' });
  g.r('accessory_rail', -6.0, -1.15, -2.4, -0.9, 7.6, 8.4, 'rail');
  g.r('side_rail_R', -5.8, -0.2, -2.6, 0.2, 8.9, 9.2, 'rail');
  g.r('side_rail_L', -5.8, -0.2, -2.6, 0.2, 6.8, 7.1, 'rail');
  // Visual pass: hooded front sight with a thin post (the old solid block hid the post at ADS). Post tip = sight line B(2.0).
  g.r('front_sight', -3.2, 0.6, -2.5, 1.0, 7.7, 8.3, 'bp', 0, 0, { side: 'hood' });
  g.r('front_sight_ear_L', -3.2, 1.0, -2.5, 2.3, 7.7, 7.85, 'bp');
  g.r('front_sight_ear_R', -3.2, 1.0, -2.5, 2.3, 8.15, 8.3, 'bp');
  g.r('front_sight_hood_top', -3.2, 2.15, -2.5, 2.3, 7.85, 8.15, 'bp');
  g.r('front_sight_post', -3.0, 1.0, -2.7, 2.0, 7.94, 8.06, 'bp');
  g.r('barrel', -2.4, -0.3, -1.9, 0.3, 7.7, 8.3, 'gm');
  g.r('muzzle_collar', -2.2, -0.6, -1.9, 0.6, 7.4, 8.6, 'bp');
  g.r('muzzle_hider', -1.9, -0.5, 0.0, 0.5, 7.5, 8.5, 'gm');
  g.r('muzzle_slot_R', -1.4, -0.2, -0.3, 0.2, 8.5, 8.65, 'bp');
  g.r('muzzle_slot_L', -1.4, -0.2, -0.3, 0.2, 7.35, 7.5, 'bp');
  g.rg('pistol_grip', -12.4, -1.7, 1.7, 2.9, 7.3, 8.7, 'pb', -22.5, null, 0.8);
  g.rg('grip_pad_L', -12.5, -1.8, 1.4, 2.4, 7.15, 7.3, 'rg', -22.5, { L: 'gripP' });
  g.rg('grip_pad_R', -12.5, -1.8, 1.4, 2.4, 8.7, 8.85, 'rg', -22.5, { R: 'gripP' });
  g.r('guard_bottom', -12.1, -2.6, -9.9, -2.25, 7.75, 8.25, 'pb');
  g.r('guard_front', -10.2, -2.6, -9.9, -1.8, 7.75, 8.25, 'pb');
  g.r('trigger', -11.6, -2.5, -11.3, -1.8, 7.85, 8.15, 'ch');
  g.r('selector', -12.4, -1.0, -11.5, -0.5, 8.7, 8.95, 'bl');
  g.r('selector_L', -12.4, -1.0, -11.5, -0.5, 7.05, 7.3, 'bl');
  g.r('magwell', -9.9, -2.0, -7.4, -0.5, 7.3, 8.7, 'pb');
  g.r('mag', -8.4, -6.0, -7.2, -1.2, 7.35, 8.65, 'pb', 0, 0, { side: 'mag' });
  g.r('mag_floor', -8.55, -6.0, -7.05, -5.7, 7.3, 8.7, 'bp');
  g.write({ muzzle: [21.6, 7.8, 8], eject: [A(-9.0), B(0.5), 8.85], optic: [A(-9.8), B(1.6), 8], muzzleAttach: [21.6, 7.8, 8], underbarrel: [A(-4.2), B(-1.15), 8], magazine: [A(-7.8), B(-2.0), 8] });
}
// ===================================================== M4A1 (6 px/u)
{
  const g = new Gun('m4a1', 6); g.M = [27.0, 7.45]; const BP = COL.bp, PK = COL.pk; g.T = [[/^(upper_receiver|lower_receiver|ejection|forward_assist|charge_|sight_rear|bolt_release)/, 'pk'], [/^(handguard_core|stock_latch)/, 'pb'], [/^(hg_rail|rail_base|rail_rib)/, 'gm'], [/^mag\d/, 'pb']]; const A = d => g.M[0] + d, B = d => g.M[1] + d;
  g.P('upper_R', (c, { X, Y, w, h }) => { c.plate(PK, 2); dark(c, X(A(-15.3)), Y(B(0.5)), X(A(-12.8)) - X(A(-15.3)), Y(B(-0.2)) - Y(B(0.5)), true); c.border(X(A(-15.3)), Y(B(0.5)), X(A(-12.8)) - X(A(-15.3)), Y(B(-0.2)) - Y(B(0.5)), 10); screw(c, X(A(-16.9)), Y(B(-0.8))); screw(c, X(A(-11.2)), Y(B(-0.5))); c.hlines(1, w - 2, h - 2, h - 2, 1, -12); });
  g.P('upper_L', (c, { X, Y, w, h }) => { c.plate(PK, 2); screw(c, X(A(-16.9)), Y(B(-0.8))); screw(c, X(A(-11.2)), Y(B(-0.5))); c.hlines(1, w - 2, h - 2, h - 2, 1, -12); });
  g.P('lower_R', (c, { X, Y, w, h }) => { c.plate(PK, 2); c.hlines(0, w - 1, 0, 0, 1, -18); screw(c, X(A(-16.6)), Y(B(-1.8))); screw(c, X(A(-11.6)), Y(B(-1.8))); dot(c, X(A(-16.0)), Y(B(-2.1)), DOT.white); dot(c, X(A(-15.4)), Y(B(-2.1)), DOT.red); });
  g.P('lower_L', (c, { X, Y, w, h }) => { c.plate(PK, 2); c.hlines(0, w - 1, 0, 0, 1, -18); screw(c, X(A(-16.6)), Y(B(-1.8))); screw(c, X(A(-11.6)), Y(B(-1.8))); });
  const stockRibs = (c, w, h) => { for (const f of [1 / 3, 2 / 3]) c.shade(1, Math.round(h * f), Math.max(1, w - 2), 1, 10); };
  g.P('stock', (c, { w, h }) => { c.plate(COL.pb, 3); stockRibs(c, w, h); });
  g.P('stock_a', (c, { w, h }) => { c.plate(COL.pb, 3); stockRibs(c, w, h); dark(c, 4, h - 5, 4, 2, false); }); // sling slot near the butt
  g.P('tube', (c, { w, h }) => { c.plate(COL.gm, 3); grooves(c, 2, w - 2, 5, 0, h, -10); });
  g.P('gripP', (c, { w, h }) => { c.plate(COL.rg, 3); c.checker(1, 1, Math.max(1, w - 2), Math.max(1, h - 2), 10); });
  g.P('mag', (c, { w, h }) => { c.plate(COL.pb, 3); hgrooves(c, 3, h - 2, 4, 2, w - 2, -10); c.rect(w - 2, 0, 1, h, lt(COL.pb, -14)); });
  g.P('rail_s', (c, { w, h }) => { c.plate(COL.gm, 2); grooves(c, 2, w - 2, 3, 1, h - 1, -18); });
  g.P('hider', (c, { w, h }) => { c.plate(BP, 2); dark(c, Math.max(1, w - 6), 1, 4, Math.max(1, h - 3), false); });
  g.P('hg_core', (c, { w, h }) => { c.plate(COL.pb, 2); for (let x = 3; x < w - 2; x += 5) dark(c, x, 2, 3, Math.max(1, h - 5), false); });
  g.P('rib', (c) => { c.plate(COL.gm, 2, 16, 0); });
  g.r('buttpad', -27.0, -3.8, -26.5, 0.4, 7.2, 8.8, 'rg');
  g.r('stock_a', -26.5, -3.7, -24.0, 0.3, 7.25, 8.75, 'pb', 0, 0, { side: 'stock_a' });
  g.r('stock_body', -24.2, -1.5, -19.4, 0.3, 7.3, 8.7, 'pb', 0, 0, { side: 'stock' });
  g.r('stock_belly', -24.2, -3.3, -20.2, -1.3, 7.3, 8.7, 'pb', 18, [-24.2, -3.3], { side: 'stock' });
  g.r('stock_cheek', -26.5, 0.3, -19.5, 0.4, 7.5, 8.5, 'pb');
  g.r('stock_latch', -21.0, -2.4, -19.8, -1.9, 7.7, 8.3, 'bp');
  g.r('buffer_tube', -19.5, -0.6, -17.9, 0.3, 7.5, 8.5, 'gm', 0, 0, { side: 'tube' });
  g.r('endplate_qd', -18.0, -1.2, -17.6, 0.5, 7.3, 8.7, 'gm');
  g.r('qd_loop', -18.4, -1.0, -17.8, -0.5, 8.7, 9.1, 'sw');
  g.r('lower_receiver', -17.5, -2.7, -10.9, -1.25, 7.3, 8.7, 'bp', 0, 0, { R: 'lower_R', L: 'lower_L' });
  g.r('upper_receiver', -17.9, -1.25, -10.7, 0.55, 7.35, 8.65, 'bp', 0, 0, { R: 'upper_R', L: 'upper_L' });
  g.r('upper_receiver_top', -17.9, 0.55, -10.7, 0.7, 7.5, 8.5, 'bp');
  g.r('rail_base', -17.9, 0.7, -10.7, 0.85, 7.55, 8.45, 'rail');
  for (let i = 0; i < 14; i++) { const x = -17.8 + i * 0.5; g.r('rail_rib' + (i + 1), x, 0.85, x + 0.25, 1.1, 7.55, 8.45, 'rail', 0, 0, { up: 'rib' }); }
  g.r('ejection_cover', -15.3, -0.2, -12.8, 0.5, 8.65, 8.75, 'gm');
  g.r('dc_hinge_rod', -15.3, -0.25, -12.8, -0.15, 8.72, 8.85, 'sw');
  g.r('ejection_deflector', -14.6, -0.5, -14.0, -0.1, 8.65, 8.95, 'bp');
  g.r('forward_assist', -12.3, 0.0, -11.5, 0.5, 8.65, 9.0, 'bp');
  g.r('fwd_assist_cap', -12.2, 0.1, -11.6, 0.4, 8.97, 9.1, 'sw');
  g.r('charge_handle', -18.3, 1.05, -17.3, 1.25, 7.5, 8.5, 'bp');
  g.r('charge_latch', -18.0, 0.9, -17.3, 1.05, 7.75, 8.25, 'bp');
  g.r('sight_rear_base', -17.0, 1.05, -16.2, 1.3, 7.7, 8.3, 'bp');
  // Ghost-ring flip-up peep (v052-m4sight; was a 0.56 x 0.9 u housing with a 0.3 x 0.3 hole and a 0.15 u top cap that read as a screen-filling
  // box at ADS): 0.08 u walls, a 0.36 x 0.44 u aperture centred on the sight line (B(1.9) = sight y 9.35), 0.08 u top bar. Same six part names (foldWithOptic).
  g.r('sight_rear_L', -16.9, 1.3, -16.6, 2.12, 7.74, 7.82, 'bp');
  g.r('sight_rear_R', -16.9, 1.3, -16.6, 2.12, 8.18, 8.26, 'bp');
  g.r('sight_rear_cap_L', -16.9, 2.12, -16.6, 2.2, 7.74, 7.82, 'bp');
  g.r('sight_rear_cap_R', -16.9, 2.12, -16.6, 2.2, 8.18, 8.26, 'bp');
  g.r('sight_rear_low', -16.9, 1.3, -16.6, 1.68, 7.82, 8.18, 'bp');
  g.r('sight_rear_top', -16.9, 2.12, -16.6, 2.2, 7.82, 8.18, 'bp');
  g.r('delta_ring', -10.7, -0.95, -10.0, 0.9, 7.0, 9.0, 'gm');
  g.r('handguard_core', -10.0, -0.65, -4.9, 0.55, 7.2, 8.8, 'bp', 0, 0, { side: 'hg_core' });
  g.r('hg_rail_top', -10.0, 0.55, -4.9, 0.7, 7.5, 8.5, 'rail');
  for (let i = 0; i < 10; i++) { const x = -9.9 + i * 0.5; g.r('hg_rail_rib' + (i + 1), x, 0.7, x + 0.25, 0.95, 7.5, 8.5, 'rail', 0, 0, { up: 'rib' }); }
  g.r('hg_rail_bottom', -10.0, -0.85, -4.9, -0.65, 7.5, 8.5, 'rail');
  g.r('hg_rail_L', -10.0, -0.3, -4.9, 0.3, 6.9, 7.2, 'rail', 0, 0, { L: 'rail_s' });
  g.r('hg_rail_R', -10.0, -0.3, -4.9, 0.3, 8.8, 9.1, 'rail', 0, 0, { R: 'rail_s' });
  g.r('sling_plate', -6.0, -1.0, -5.4, -0.85, 7.7, 8.3, 'sw');
  g.r('gas_block', -4.9, -0.4, -4.0, 0.75, 7.6, 8.4, 'gm');
  g.r('sight_front_base', -4.9, 0.75, -4.2, 1.0, 7.6, 8.4, 'bp');
  g.r('sight_front_post', -4.7, 1.0, -4.4, 2.05, 7.85, 8.15, 'bp');
  g.r('sight_front_wing_L', -4.9, 1.0, -4.2, 1.5, 7.55, 7.8, 'bp');
  g.r('sight_front_wing_R', -4.9, 1.0, -4.2, 1.5, 8.2, 8.45, 'bp');
  g.r('barrel', -4.0, -0.25, -1.4, 0.3, 7.75, 8.25, 'gm');
  g.r('flash_hider', -1.4, -0.45, 0.0, 0.5, 7.55, 8.45, 'bp', 0, 0, { side: 'hider' });
  g.r('flash_ring', -1.5, -0.5, -1.3, 0.55, 7.5, 8.5, 'gm');
  g.rg('pistol_grip', -16.4, -2.95, 1.6, 3.1, 7.35, 8.65, 'rg', -22.5, { side: 'gripP' }, 0.8);
  g.r('guard_bottom', -15.6, -3.0, -13.7, -2.65, 7.75, 8.25, 'bp');
  g.r('guard_front', -14.0, -3.0, -13.7, -2.5, 7.75, 8.25, 'bp');
  g.r('trigger', -14.9, -2.9, -14.55, -1.5, 7.85, 8.15, 'ch');
  g.r('magwell', -13.6, -2.95, -10.9, -1.25, 7.2, 8.8, 'bp');
  g.r('mag_release', -11.0, -2.1, -10.4, -1.6, 8.8, 9.05, 'gm');
  g.rchain('mag', -13.4, -2.5, 2.2, [3.6, 1.3], 7.35, 8.65, 'gm', [0, 22.5], { side: 'mag' });
  g.r('bolt_release', -15.0, -2.0, -14.3, -1.6, 7.05, 7.3, 'gm');
  g.r('selector', -16.8, -1.75, -15.9, -1.35, 8.7, 8.95, 'gm');
  g.write({ muzzle: [27.0, 7.45, 8], eject: [A(-14.2), B(0.25), 8.8], optic: [A(-13.5), B(1.05), 8], muzzleAttach: [27.0, 7.45, 8], underbarrel: [A(-7.4), B(-0.85), 8], magazine: [A(-12.3), B(-2.95), 8] });
}
// ===================================================== AK-47 (6 px/u)
{
  const g = new Gun('ak47', 6); g.M = [27.5, 6.55]; const BL = COL.bl, WD = COL.wd, GK = COL.gm; g.T = [[/^barrel$/, 'bl', 'bl'], [/./, 'gm', 'bl']]; const A = d => g.M[0] + d, B = d => g.M[1] + d;
  g.P('recv_R', (c, { X, Y, w, h }) => { c.plate(GK, 3); c.hlines(X(A(-19.5)), X(A(-12.0)), Y(B(0.4)), Y(B(0.4)), 1, -20); c.hlines(X(A(-19.5)), X(A(-12.0)), Y(B(0.4)) + 1, Y(B(0.4)) + 1, 1, 10); for (const rx of [-19.6, -18.0, -16.4, -12.6]) screw(c, X(A(rx)), Y(B(-0.6))); screw(c, X(A(-18.8)), Y(B(0.7))); dark(c, X(A(-18.0)), Y(B(0.0)), X(A(-15.0)) - X(A(-18.0)), 2, false); c.hlines(1, w - 2, h - 2, h - 2, 1, -12); });
  g.P('recv_L', (c, { X, Y, w, h }) => { c.plate(GK, 3); c.hlines(X(A(-19.5)), X(A(-12.0)), Y(B(0.4)), Y(B(0.4)), 1, -20); for (const rx of [-19.6, -18.0, -16.4, -12.6]) screw(c, X(A(rx)), Y(B(-0.6))); c.hlines(1, w - 2, h - 2, h - 2, 1, -12); });
  g.P('dust_top', (c, { w, h }) => { c.plate(GK, 3); grooves(c, 2, w - 3, 4, 0, h, -16); });
  g.P('dust_side', (c, { w, h }) => { c.plate(GK, 3); grooves(c, 2, w - 3, 5, 1, h, -10); });
  g.P('wood', (c, { w, h }) => { c.plate(WD, 5, 12, 10); for (let y = 2; y < h - 1; y += 3) c.shade(0, y, w, 1, y % 6 === 2 ? -9 : 7); });
  g.P('hg_wood', (c, { w, h }) => { c.plate(WD, 5, 12, 10); for (let y = 2; y < h - 1; y += 3) c.shade(0, y, w, 1, -8); for (let x = 3; x < w - 2; x += 5) c.shade(x, h - 3, 1, 2, -22); });
  g.P('hg_top', (c, { w, h }) => { c.plate(WD, 5, 12, 10); grooves(c, 1, w - 2, 3, 0, h, -16); });
  g.P('gripP', (c, { w, h }) => { c.plate(WD, 5, 12, 10); grooves(c, 2, w - 3, 3, 2, h - 2, -12); });
  g.P('mag', (c, { w, h }) => { c.plate(COL.pk, 3); grooves(c, 2, w - 3, 3, 0, h, -16); c.rect(0, 0, w, 1, lt(COL.pk, 14)); });
  g.P('barrel', (c) => { c.plate(BL, 2); });
  g.P('nut', (c, { w, h }) => { c.plate(GK, 3); grooves(c, 1, w - 2, 3, 1, h - 1, -22); });
  g.P('tube', (c, { w, h }) => { c.plate(GK, 3); for (let x = 3; x < w - 2; x += 5) dark(c, x, 1, 2, Math.max(1, h - 2), false); });
  g.r('buttplate', -27.5, -4.3, -27.2, -0.3, 7.3, 8.7, 'bp');
  const steps = [[-27.2, -26.2, -4.3], [-26.2, -24.9, -3.95], [-24.9, -23.6, -3.55], [-23.6, -22.3, -3.15], [-22.3, -21.0, -2.7], [-21.0, -20.1, -2.3]];
  steps.forEach((s, i) => g.r('stock_' + 'abcdef'[i], s[0], s[2], s[1], -0.2, 7.35, 8.65, 'wd', 0, 0, { side: 'wood' }));
  g.r('stock_comb', -26.2, -0.2, -20.1, 0.05, 7.5, 8.5, 'wd');
  g.r('stock_ferrule', -20.4, -2.4, -20.0, -0.2, 7.3, 8.7, 'bl');
  g.r('receiver', -20.2, -1.1, -11.5, 0.75, 7.3, 8.7, 'bl', 0, 0, { R: 'recv_R', L: 'recv_L' });
  g.r('dust_cover', -19.4, 0.75, -12.4, 1.0, 7.4, 8.6, 'bl', 0, 0, { up: 'dust_top', side: 'dust_side' });
  g.r('dust_cover_rib', -19.0, 1.0, -13.0, 1.05, 7.7, 8.3, 'gm');
  g.r('mag_trunk', -15.6, -1.9, -13.2, -1.1, 7.25, 8.75, 'bl');
  g.r('rear_sight_base', -12.3, 0.75, -10.3, 1.2, 7.6, 8.4, 'bl'); // merge fix: base reaches down onto the receiver (was floating 0.2 u)
  g.r('rear_sight_leaf_L', -12.0, 1.2, -10.5, 1.5, 7.75, 7.875, 'bl');
  g.r('rear_sight_leaf_R', -12.0, 1.2, -10.5, 1.5, 8.125, 8.25, 'bl');
  g.r('rear_sight_leaf_base', -12.0, 1.2, -10.5, 1.3, 7.75, 8.25, 'bl');
  g.r('trunnion', -11.6, -1.0, -10.7, 0.8, 7.3, 8.7, 'bl');
  g.r('gas_tube_core', -6.7, 0.15, -4.4, 0.95, 7.65, 8.35, 'bl', 0, 0, { side: 'tube' });
  g.r('gas_tube_cap', -6.7, 0.95, -4.4, 1.1, 7.85, 8.15, 'bl');
  g.r('lower_handguard', -11.3, -1.1, -6.7, 0.3, 7.15, 8.85, 'wd', 0, 0, { side: 'hg_wood' });
  g.r('lower_hg_ridge', -10.9, -1.35, -7.1, -1.1, 7.45, 8.55, 'wd');
  g.r('upper_handguard', -10.05, 0.3, -6.65, 1.17, 7.4, 8.6, 'wd', 0, 0, { side: 'hg_wood', up: 'hg_top' });
  g.r('hg_clamp', -6.75, -0.4, -6.45, 1.0, 7.4, 8.6, 'bl');
  g.r('barrel', -6.7, -0.27, -1.4, 0.25, 7.75, 8.25, 'bl', 0, 0, { side: 'barrel' });
  g.r('gas_block', -4.3, -0.55, -3.2, 0.9, 7.5, 8.5, 'bl');
  g.r('bayonet_lug', -3.6, -0.85, -3.0, -0.55, 7.7, 8.3, 'bl');
  g.r('cleaning_rod', -6.7, -0.6, -0.95, -0.3, 7.85, 8.15, 'sw');
  g.r('rod_cap', -0.95, -0.65, -0.7, -0.25, 7.8, 8.2, 'sw');
  g.r('front_sight_base', -1.35, 0.25, -0.4, 0.7, 7.65, 8.35, 'bl');
  g.r('front_sight_post', -0.95, 0.7, -0.65, 1.55, 7.85, 8.15, 'bl');
  g.r('front_sight_ear_L', -1.2, 0.7, -0.5, 1.25, 7.6, 7.85, 'bl');
  g.r('front_sight_ear_R', -1.2, 0.7, -0.5, 1.25, 8.15, 8.4, 'bl');
  g.r('muzzle_nut', -1.3, -0.4, -0.7, 0.4, 7.6, 8.4, 'bl', 0, 0, { side: 'nut' });
  g.r('muzzle_brake', -0.8, -0.5, 0.0, 0.5, 7.5, 8.5, 'bl', 0, 0, { side: 'nut' });
  g.rg('pistol_grip', -18.5, -1.3, 1.7, 3.4, 7.4, 8.6, 'wd', -11.25, { side: 'gripP' }, 0.6);
  g.r('guard_bottom', -17.7, -2.3, -15.4, -1.95, 7.75, 8.25, 'bl');
  g.r('guard_rear', -17.8, -2.3, -17.4, -1.1, 7.75, 8.25, 'bl');
  g.r('guard_front', -15.7, -2.3, -15.35, -1.1, 7.75, 8.25, 'bl');
  g.r('trigger', -16.7, -2.0, -16.35, -1.1, 7.85, 8.15, 'bl');
  g.r('selector', -19.5, -0.1, -16.0, 0.2, 8.7, 9.0, 'sw');
  g.r('charging_handle', -16.8, 0.3, -15.6, 0.7, 8.7, 9.3, 'bl');
  g.r('mag_catch', -13.2, -1.8, -12.6, -1.3, 8.7, 8.95, 'bl');
  g.rchain('mag', -15.3, -0.9, 1.85, [1.5, 1.45, 1.35, 1.3], 7.3, 8.7, 'pk', [0, 22.5, 22.5, 45], { side: 'mag' });
  g.r('sling_loop', -9.6, -1.4, -9.0, -1.1, 7.8, 8.2, 'sw');
  g.r('sling_loop_rear', -26.6, -4.6, -26.0, -4.3, 7.8, 8.2, 'sw');
  g.write({ muzzle: [27.5, 6.55, 8], eject: [A(-16.5), B(0.4), 8.8], optic: [A(-15.5), B(1.1), 8], muzzleAttach: [27.5, 6.55, 8], underbarrel: [A(-8.9), B(-1.1), 8], magazine: [A(-14.4), B(-1.9), 8] });
}
