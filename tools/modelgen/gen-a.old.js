// OBSOLETE: superseded by gen-a.js / gen-b.js (proportion-corrected, 2x resolution). Kept for reference.
// Model agent A generator: m1911 m9 deagle mp5 ump45 m4a1 ak47  (shapes + mount points + per-gun detail atlas)
// Run: node tools/modelgen/gen-a.js
'use strict';
if (!process.argv.includes('--force-old')) { console.error('OBSOLETE generator (pre-proportion models). It writes the LIVE assets; use gen-a.js / gen-b.js. Pass --force-old to run anyway.'); process.exit(1); }
const fs = require('fs'), path = require('path'), zlib = require('zlib');
const ROOT = path.resolve(__dirname, '..', '..');
const AS = path.join(ROOT, 'ModernArsenal/assets/modernarsenal');
const SHAPE_DIR = path.join(AS, 'shapes/item/gun'), MP_DIR = path.join(AS, 'config/mountpoints');
fs.mkdirSync(SHAPE_DIR, { recursive: true }); fs.mkdirSync(MP_DIR, { recursive: true });
const MAT = { gm: 'gunmetal', bl: 'blued-steel', sw: 'steel-worn', pk: 'parkerized', pb: 'polymer-black', wd: 'wood-walnut', wl: 'wood-light',
  rail: 'rail', rg: 'rubber-grip', ch: 'chrome', kn: 'knurled', bp: 'black-paint', br: 'brass', al: 'aluminum' };
const KEY = { gm: 'gunmetal', bl: 'blued', sw: 'steelworn', pk: 'parkerized', pb: 'polymer', wd: 'walnut', wl: 'woodlight', rail: 'rail', rg: 'rubber', ch: 'chrome', kn: 'knurled', bp: 'blackpaint', br: 'brass', al: 'aluminum' };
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
let seed = 1; const rnd = () => (seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296;

class Canvas {
  constructor(w, h) { this.w = w; this.h = h; this.d = Array.from({ length: w * h }, () => [0, 0, 0, 0]); }
  set(x, y, c) { if (x >= 0 && y >= 0 && x < this.w && y < this.h) this.d[y * this.w + x] = [c[0], c[1], c[2], 255]; }
  get(x, y) { return this.d[y * this.w + x]; }
  rect(x, y, w, h, c) { for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) this.set(x + i, y + j, c); }
  plate(c, n = 3, hi = 16, lo = 14) { for (let y = 0; y < this.h; y++) for (let x = 0; x < this.w; x++) { let v = (rnd() - 0.5) * 2 * n; if (y === 0) v += hi; if (y === this.h - 1 && this.h > 2) v -= lo; this.set(x, y, lt(c, Math.round(v))); } }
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
    this.used.add(t);
    const dx = x2 - x1, dy = y2 - y1, dz = z2 - z1, cl = v => r2(Math.min(32, Math.max(0.25, v)));
    const pal = (w, h) => ({ texture: '#' + KEY[t], uv: [0, 0, cl(w), cl(h)] });
    const e = { name, from: [r2(x1), r2(y1), r2(z1)], to: [r2(x2), r2(y2), r2(z2)] };
    if (rz) { e.rotationOrigin = (org || [(x1 + x2) / 2, (y1 + y2) / 2, 8]).map(r2); e.rotationZ = rz; }
    e.faces = { north: pal(dx, dy), east: pal(dz, dy), south: pal(dx, dy), west: pal(dz, dy), up: pal(dx, dz), down: pal(dx, dz) };
    const D = deco || {};
    const put = (face, dn, m, fw, fh, kind) => { const key = dn + (m ? '|m' : ''); e.faces[face] = { _d: key }; if (!this.reg[dn]) this.reg[dn] = { w: Math.max(2, Math.round(fw * this.S)), h: Math.max(2, Math.round(fh * this.S)), x1, y1, y2, z1, kind }; this.reg[dn].used = true; (this.reg[dn].keys = this.reg[dn].keys || new Set()).add(key); };
    if (D.side) { put('south', D.side, 0, dx, dy, 'side'); put('north', D.side, 1, dx, dy, 'side'); }
    if (D.R) put('south', D.R, 0, dx, dy, 'side');
    if (D.L) put('north', D.L, 1, dx, dy, 'side');
    if (D.up) put('up', D.up, 0, dx, dz, 'top');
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
  write(mp) {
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
    const AW = 64, pos = {}; let x = 1, y = 1, rowH = 0;
    for (const it of items) {
      if (x + it.c.w + 1 > AW) { x = 1; y += rowH + 1; rowH = 0; }
      if (y + it.c.h + 1 > 64) throw new Error(this.id + ' atlas overflow at ' + it.key);
      pos[it.key] = [x, y, x + it.c.w, y + it.c.h]; it.x = x; it.y = y; x += it.c.w + 1; rowH = Math.max(rowH, it.c.h);
    }
    const atlas = new Canvas(64, 64);
    for (const it of items) for (let j = 0; j < it.c.h; j++) for (let i = 0; i < it.c.w; i++) { const p = it.c.get(i, j); if (p[3]) atlas.set(it.x + i, it.y + j, p); }
    const buf = Buffer.alloc(64 * 64 * 4); atlas.d.forEach((p, i) => { buf[i * 4] = p[0]; buf[i * 4 + 1] = p[1]; buf[i * 4 + 2] = p[2]; buf[i * 4 + 3] = p[3]; });
    const tdir = path.join(AS, 'textures/item/gun', this.id); fs.mkdirSync(tdir, { recursive: true });
    fs.writeFileSync(path.join(tdir, 'detail.png'), encodePng(64, 64, buf));
    this.els.forEach(e => { for (const f of Object.values(e.faces)) if (f._d) { f.texture = '#detail'; f.uv = pos[f._d]; delete f._d; } });
    const textures = {}; this.used.forEach(t => textures[KEY[t]] = 'modernarsenal:item/gun/mat/' + MAT[t]);
    textures.detail = 'modernarsenal:item/gun/' + this.id + '/detail';
    const shape = { editor: { allAngles: false }, textureWidth: 64, textureHeight: 64, textures, elements: this.els };
    fs.writeFileSync(path.join(SHAPE_DIR, this.id + '.json'), JSON.stringify(shape, null, 1));
    fs.writeFileSync(path.join(MP_DIR, this.id + '.json'), JSON.stringify(mp, null, 1));
    let maxX = -1e9, minX = 1e9, minY = 1e9, maxY = -1e9;
    this.els.forEach(e => { maxX = Math.max(maxX, e.from[0], e.to[0]); minX = Math.min(minX, e.from[0], e.to[0]); minY = Math.min(minY, e.from[1]); maxY = Math.max(maxY, e.to[1]); });
    console.log(this.id, 'elements', this.els.length, 'len', r2(maxX - minX), 'atlas rows used to y', y + rowH, 'height', r2(maxY - minY));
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
const mp = (cat, L, H, gx, gy, m) => Object.assign({}, m, { transforms: tfm(cat, L, H, gx, gy) });
const DOT = { white: [235, 235, 235], red: [210, 40, 40], yellow: [225, 200, 60], green: [60, 170, 70] };
const dot = (c, x, y, col) => c.set(x, y, col);
// generic painters
const panelP = (base, bord) => (c, { w, h }) => { c.plate(base, 4, 8, 10); c.border(0, 0, w, h, -14); if (w > 4 && h > 4) { c.checker(1, 1, w - 2, h - 2, bord); c.set(Math.floor(w / 2), 1, [150, 150, 155]); } };

// ===================================================== M1911 (S=4)
{
  const g = new Gun('m1911', 6), BL = COL.bl;
  g.P('slide_R', (c, { X, Y, w, h }) => { c.plate(BL, 3); c.vlines(X(1.1), X(2.4), 0, h - 1, 1, 0); for (let x = X(1.1); x <= X(2.4); x += 2) c.shade(x, 1, 1, h - 1, -18); for (let x = X(5.3); x <= X(6.0); x += 2) c.shade(x, 1, 1, h - 1, -18);
    c.rect(X(3.0), Y(4.15), X(4.4) - X(3.0), Y(3.55) - Y(4.15), [10, 10, 12]); c.shade(X(3.0), Y(4.15), X(4.4) - X(3.0), 1, 14); c.rect(X(4.4), Y(3.8), 1, 2, [20, 20, 22]); });
  g.P('slide_L', (c, { X, h }) => { c.plate(BL, 3); for (let x = X(1.1); x <= X(2.4); x += 2) c.shade(x, 1, 1, h - 1, -18); for (let x = X(5.3); x <= X(6.0); x += 2) c.shade(x, 1, 1, h - 1, -18); });
  g.P('frame_side', (c, { X, w, h }) => { c.plate(BL, 3); c.shade(0, h - 1, w, 1, -8); c.rect(X(2.6), 1, 3, 1, [14, 14, 16]); c.set(X(1.2), h - 2, [150, 150, 155]); c.hlines(X(3.8), X(5.9), 1, 1, 1, -22); });
  g.P('panel', panelP(COL.wd, -16));
  g.P('slide_top', (c, { X, w, h }) => { c.plate(BL, 2); c.rect(0, 0, w, 1, lt(BL, 20)); for (let x = X(1.1); x <= X(2.4); x += 2) c.shade(x, 0, 1, h, -14); });
  g.b('frame', 0.7, 2.5, 7.55, 6.0, 3.3, 8.45, 'bl', 0, 0, { side: 'frame_side' });
  g.b('slide', 0.85, 3.3, 7.5, 6.55, 4.25, 8.5, 'bl', 0, 0, { R: 'slide_R', L: 'slide_L', up: 'slide_top' });
  g.b('barrel_bushing', 6.55, 3.45, 7.7, 6.95, 4.05, 8.3, 'sw');
  g.b('barrel_tip', 6.95, 3.6, 7.85, 7.0, 3.9, 8.15, 'bp');
  g.b('recoil_plug', 6.0, 2.8, 7.75, 6.5, 3.3, 8.25, 'sw');
  g.b('sight_front', 6.0, 4.25, 7.85, 6.4, 4.55, 8.15, 'bl');
  g.b('sight_rear_L', 1.0, 4.25, 7.6, 1.5, 4.55, 7.95, 'bl');
  g.b('sight_rear_R', 1.0, 4.25, 8.05, 1.5, 4.55, 8.4, 'bl');
  g.b('hammer_stem', 0.3, 3.4, 7.85, 0.85, 4.05, 8.15, 'bp');
  g.b('hammer_spur', 0.15, 3.85, 7.8, 0.5, 4.3, 8.2, 'bp');
  g.b('beavertail', 0.35, 3.1, 7.7, 1.2, 3.55, 8.3, 'bl');
  g.b('grip_safety', 0.5, 2.5, 7.85, 1.3, 3.4, 8.15, 'bl');
  g.b('thumb_safety', 1.3, 3.1, 8.5, 2.1, 3.5, 8.85, 'bl');
  g.b('slide_stop', 2.8, 3.05, 8.45, 3.5, 3.3, 8.7, 'bl');
  g.b('trigger', 3.55, 2.2, 7.85, 3.9, 3.0, 8.15, 'ch');
  g.b('guard_bottom', 2.45, 1.95, 7.7, 4.9, 2.3, 8.3, 'bl');
  g.b('guard_front', 4.55, 1.95, 7.7, 4.9, 2.5, 8.3, 'bl');
  g.b('guard_rear', 2.45, 2.0, 7.7, 2.85, 2.5, 8.3, 'bl');
  g.gseg('grip_frame', 1.8, 2.5, 1.7, 2.25, 7.55, 8.45, 'bl', -22.5, null, 0.8);
  g.gseg('grip_panel_L', 1.75, 2.45, 1.5, 2.15, 7.2, 7.55, 'wd', -22.5, { L: 'panel' });
  g.gseg('grip_panel_R', 1.75, 2.45, 1.5, 2.15, 8.45, 8.8, 'wd', -22.5, { R: 'panel' });
  g.b('mag_baseplate', 0.85, 0.0, 7.6, 2.75, 0.25, 8.4, 'bp', -22.5, [1.8, 2.5, 8]);
  g.write(mp('pistol', 7.0, 4.6, 2.2, 2.5, { muzzle: [7.0, 3.85, 8], eject: [3.7, 4.2, 8.5], optic: [3.7, 4.25, 8], muzzleAttach: [7.0, 3.85, 8], underbarrel: [5.2, 2.5, 8], magazine: [0.8, 0, 8] }));
}
// ===================================================== M9 (S=4)
{
  const g = new Gun('m9', 6), BP = COL.bp;
  g.P('slide_rear_R', (c, { X, Y, w, h }) => { c.plate(BP, 2); for (let x = X(1.2); x <= X(2.6); x += 2) c.shade(x, 1, 1, h - 1, 14); c.rect(X(2.3), Y(4.2), 2, 1, [140, 140, 145]); });
  g.P('slide_rear_L', (c, { X, h }) => { c.plate(BP, 2); for (let x = X(1.2); x <= X(2.6); x += 2) c.shade(x, 1, 1, h - 1, 14); });
  g.P('wall_R', (c, { X, Y, w, h }) => { c.plate(BP, 2); c.rect(X(3.3), Y(3.95), X(4.9) - X(3.3), 2, [8, 8, 10]); c.set(X(5.5), 1, [230, 230, 230]); });
  g.P('wall_L', (c, { w, h }) => { c.plate(BP, 2); });
  g.P('frame_side', (c, { X, w, h }) => { c.plate(BP, 2); c.shade(X(3.7), 1, X(6.7) - X(3.7), 1, 10); c.rect(X(2.8), 1, 2, 2, [150, 150, 155]); c.hlines(X(3.8), X(6.6), h - 2, h - 2, 1, -10); });
  g.P('panel', panelP(COL.rg, 10));
  g.b('frame', 0.7, 2.4, 7.55, 6.8, 3.35, 8.45, 'bp', 0, 0, { side: 'frame_side' });
  g.b('slide_rear', 0.85, 3.35, 7.45, 2.9, 4.3, 8.55, 'bp', 0, 0, { R: 'slide_rear_R', L: 'slide_rear_L' });
  g.b('wall_L', 2.9, 3.35, 7.45, 6.4, 4.0, 7.8, 'bp', 0, 0, { L: 'wall_L' });
  g.b('wall_R', 2.9, 3.35, 8.2, 6.4, 4.0, 8.55, 'bp', 0, 0, { R: 'wall_R' });
  g.b('slide_front', 6.0, 3.35, 7.45, 6.7, 4.0, 8.55, 'bp');
  g.b('barrel', 2.9, 3.6, 7.8, 6.7, 4.2, 8.2, 'ch');
  g.b('barrel_lock', 3.3, 4.2, 7.7, 5.3, 4.45, 8.3, 'sw');
  g.b('slide_top_rear', 0.85, 4.3, 7.6, 2.9, 4.45, 8.4, 'bp');
  g.b('barrel_tip', 6.7, 3.6, 7.85, 6.8, 3.95, 8.15, 'bp');
  g.b('sight_front', 6.0, 4.0, 7.85, 6.5, 4.4, 8.15, 'bp');
  g.b('sight_rear_L', 0.95, 4.45, 7.6, 1.45, 4.75, 7.95, 'bp');
  g.b('sight_rear_R', 0.95, 4.45, 8.05, 1.45, 4.75, 8.4, 'bp');
  g.b('hammer', 0.2, 3.5, 7.85, 0.9, 4.2, 8.15, 'bl');
  g.b('decocker', 1.4, 3.55, 8.45, 2.3, 4.0, 8.9, 'bl');
  g.b('slide_stop', 3.3, 3.05, 8.45, 3.9, 3.3, 8.7, 'bl');
  g.b('mag_release', 2.8, 2.45, 8.45, 3.2, 2.85, 8.7, 'bl');
  g.b('trigger', 3.6, 1.9, 7.85, 3.95, 2.8, 8.15, 'ch');
  g.b('guard_bottom', 2.5, 1.55, 7.7, 5.35, 1.9, 8.3, 'bp');
  g.b('guard_front', 5.0, 1.55, 7.7, 5.35, 2.4, 8.3, 'bp');
  g.b('guard_lip', 4.7, 2.2, 7.7, 5.35, 2.4, 8.3, 'bp');
  g.b('guard_rear', 2.5, 1.65, 7.7, 2.85, 2.4, 8.3, 'bp');
  g.gseg('grip_frame', 1.95, 2.4, 1.8, 2.15, 7.6, 8.4, 'bp', -22.5, null, 0.8);
  g.gseg('grip_panel_L', 1.9, 2.35, 1.6, 2.05, 7.25, 7.6, 'rg', -22.5, { L: 'panel' });
  g.gseg('grip_panel_R', 1.9, 2.35, 1.6, 2.05, 8.4, 8.75, 'rg', -22.5, { R: 'panel' });
  g.b('mag_baseplate', 1.05, 0.0, 7.6, 2.85, 0.25, 8.4, 'bp', -22.5, [1.95, 2.4, 8]);
  g.write(mp('pistol', 6.8, 4.7, 2.3, 2.4, { muzzle: [6.8, 3.8, 8], eject: [3.5, 4.0, 8.5], optic: [3.8, 4.45, 8], muzzleAttach: [6.8, 3.8, 8], underbarrel: [5.0, 2.4, 8], magazine: [1.0, 0, 8] }));
}
// ===================================================== DEAGLE (S=4)
{
  const g = new Gun('deagle', 6), GM = COL.gm;
  g.P('slide_R', (c, { X, Y, w, h }) => { c.plate(GM, 3); for (let x = X(1.2); x <= X(2.6); x += 2) c.shade(x, 1, 1, h - 1, -18);
    c.rect(X(3.0), Y(4.5), X(4.9) - X(3.0), Y(3.8) - Y(4.5), [10, 10, 12]); c.shade(X(3.0), Y(4.5), X(4.9) - X(3.0), 1, 12); c.hlines(X(5.1), X(5.75), 1, h - 2, 2, 14); });
  g.P('slide_L', (c, { X, w, h }) => { c.plate(GM, 3); for (let x = X(1.2); x <= X(2.6); x += 2) c.shade(x, 1, 1, h - 1, -18); c.hlines(X(3.0), X(5.75), 1, h - 2, 2, 12); });
  g.P('shroud', (c, { w, h }) => { c.plate(COL.ch, 4); c.hlines(1, w - 2, 1, h - 1, 3, -26); c.set(w - 2, 1, [30, 30, 32]); });
  g.P('rail_top', (c, { w, h }) => { c.plate(COL.rail, 2); c.vlines(1, w - 2, 0, h - 1, 2, -14); });
  g.P('panel', panelP(COL.rg, 12));
  g.P('frame_side', (c, { X, w, h }) => { c.plate(GM, 3); c.shade(0, h - 1, w, 1, -8); c.set(X(1.3), h - 2, [150, 150, 155]); });
  g.b('frame', 0.8, 2.7, 7.4, 6.8, 3.5, 8.6, 'gm', 0, 0, { side: 'frame_side' });
  g.b('frame_front', 6.0, 2.7, 7.6, 7.3, 3.2, 8.4, 'gm');
  g.b('slide', 0.9, 3.5, 7.2, 5.8, 4.65, 8.8, 'gm', 0, 0, { R: 'slide_R', L: 'slide_L' });
  g.b('shroud_upper', 5.8, 4.0, 7.4, 8.4, 4.65, 8.6, 'ch', 0, 0, { side: 'shroud' });
  g.b('shroud_mid', 5.8, 3.5, 7.65, 8.3, 4.0, 8.35, 'ch', 0, 0, { side: 'shroud' });
  g.b('shroud_lower', 5.8, 3.15, 7.85, 8.2, 3.5, 8.15, 'ch');
  g.b('muzzle_ring', 8.2, 3.7, 7.7, 8.4, 4.5, 8.3, 'sw');
  g.b('rail_top', 1.2, 4.65, 7.65, 8.3, 4.95, 8.35, 'rail', 0, 0, { up: 'rail_top' });
  g.b('sight_rear_L', 1.1, 4.95, 7.6, 1.7, 5.25, 7.95, 'bp');
  g.b('sight_rear_R', 1.1, 4.95, 8.05, 1.7, 5.25, 8.4, 'bp');
  g.b('sight_front', 7.5, 4.95, 7.85, 7.9, 5.25, 8.15, 'bp');
  g.b('hammer', 0.35, 3.7, 7.8, 0.95, 4.5, 8.2, 'gm');
  g.b('safety', 1.3, 3.5, 8.8, 2.2, 3.95, 9.1, 'ch');
  g.b('slide_stop', 3.0, 3.25, 8.6, 3.8, 3.55, 8.9, 'ch');
  g.b('mag_release', 3.0, 2.75, 8.6, 3.4, 3.1, 8.85, 'ch');
  g.b('trigger', 3.9, 2.0, 7.85, 4.3, 2.9, 8.15, 'ch');
  g.b('guard_bottom', 3.0, 1.65, 7.7, 5.5, 2.0, 8.3, 'gm');
  g.b('guard_front', 5.15, 1.65, 7.7, 5.5, 2.7, 8.3, 'gm');
  g.b('guard_rear', 3.0, 1.75, 7.7, 3.35, 2.7, 8.3, 'gm');
  g.gseg('grip_frame', 2.4, 2.7, 2.1, 2.45, 7.4, 8.6, 'gm', -22.5, null, 0.8);
  g.gseg('grip_panel_L', 2.35, 2.65, 1.85, 2.3, 7.0, 7.4, 'rg', -22.5, { L: 'panel' });
  g.gseg('grip_panel_R', 2.35, 2.65, 1.85, 2.3, 8.6, 9.0, 'rg', -22.5, { R: 'panel' });
  g.b('mag_baseplate', 1.3, 0.0, 7.45, 3.5, 0.25, 8.55, 'gm', -22.5, [2.4, 2.7, 8]);
  g.write(mp('pistol', 8.4, 5.3, 2.8, 2.7, { muzzle: [8.4, 4.0, 8], eject: [4.0, 4.4, 8.8], optic: [4.5, 4.95, 8], muzzleAttach: [8.4, 4.0, 8], underbarrel: [6.8, 2.7, 8], magazine: [1.4, 0, 8] }));
}
// ===================================================== MP5 (S=2)
{
  const g = new Gun('mp5', 3), GM = COL.gm, PB = COL.pb;
  g.P('recv_R', (c, { X, Y, w, h }) => { c.plate(GM, 3); c.hlines(1, w - 2, Y(6.4), Y(6.4), 1, -16); c.rect(X(10.0), Y(7.9), X(12.4) - X(10.0), Y(7.0) - Y(7.9), [12, 12, 14]); c.shade(X(10.0), Y(7.9), X(12.4) - X(10.0), 1, 14);
    for (let x = X(7.0); x < X(9.6); x += 3) c.shade(x, 0, 1, h, -12); for (let x = X(12.6); x < X(15.4); x += 2) c.shade(x, 1, 1, h - 2, -10); c.set(X(6.9), h - 2, [150, 150, 155]); c.set(X(15.3), h - 2, [150, 150, 155]); });
  g.P('recv_L', (c, { X, Y, w, h }) => { c.plate(GM, 3); c.hlines(1, w - 2, Y(6.4), Y(6.4), 1, -16); for (let x = X(7.0); x < X(9.6); x += 3) c.shade(x, 0, 1, h, -12); c.set(X(6.9), h - 2, [150, 150, 155]); });
  g.P('hous_R', (c, { X, w, h }) => { c.plate(PB, 3); dot(c, X(8.4), 1, DOT.white); dot(c, X(9.2), 1, DOT.yellow); dot(c, X(10.0), 1, DOT.red); c.hlines(0, w - 1, h - 1, h - 1, 1, -8); });
  g.P('hous_L', (c, { X, w, h }) => { c.plate(PB, 3); dot(c, X(8.4), 1, DOT.white); dot(c, X(9.2), 1, DOT.yellow); dot(c, X(10.0), 1, DOT.red); });
  g.P('hguard', (c, { X, w, h }) => { c.plate(PB, 3); for (let x = X(16.2); x < X(19.2); x += 2) c.rect(x, Math.floor(h * 0.25), 1, Math.ceil(h * 0.45), [10, 10, 12]); c.set(X(15.8), h - 2, [150, 150, 155]); });
  g.P('stock', (c, { w, h }) => { c.plate(PB, 3); c.hlines(1, w - 2, Math.floor(h / 2), Math.floor(h / 2), 3, 8); });
  g.P('mag', (c, { w, h }) => { c.plate(COL.bl, 3); c.vlines(1, w - 2, 1, h - 2, 2, -12); c.rect(w - 2, 1, 1, Math.max(1, h - 2), [20, 20, 24]); if (h > 2) dot(c, 1, 1, [210, 200, 170]); });
  g.P('gripP', (c, { w, h }) => { c.plate(PB, 3); c.checker(1, 1, Math.max(1, w - 2), Math.max(1, h - 2), 9); });
  g.P('topP', (c, { X, w, h }) => { c.plate(GM, 3); c.vlines(1, w - 2, 0, h - 1, 3, -12); });
  g.b('buttpad', 0.0, 3.8, 7.2, 0.6, 8.2, 8.8, 'rg');
  g.b('stock_a', 0.6, 4.1, 7.2, 2.6, 8.1, 8.8, 'pb', 0, 0, { side: 'stock' });
  g.b('stock_b', 2.6, 4.6, 7.3, 4.6, 8.0, 8.7, 'pb', 0, 0, { side: 'stock' });
  g.b('stock_c', 4.6, 5.2, 7.4, 6.6, 7.9, 8.6, 'pb', 0, 0, { side: 'stock' });
  g.b('receiver', 6.6, 5.7, 7.2, 15.6, 8.2, 8.8, 'gm', 0, 0, { R: 'recv_R', L: 'recv_L' });
  g.b('receiver_top', 7.0, 8.2, 7.45, 14.8, 8.4, 8.55, 'gm', 0, 0, { up: 'topP' });
  g.b('trigger_housing', 8.0, 4.6, 7.3, 13.0, 5.7, 8.7, 'pb', 0, 0, { R: 'hous_R', L: 'hous_L' });
  g.b('rear_sight_drum', 7.2, 8.4, 7.5, 8.8, 9.3, 8.5, 'gm');
  g.b('rear_sight_hole_L', 7.5, 8.7, 7.35, 8.5, 9.1, 7.5, 'bp');
  g.b('rear_sight_hole_R', 7.5, 8.7, 8.5, 8.5, 9.1, 8.65, 'bp');
  g.b('cocking_tube', 12.0, 7.4, 6.85, 15.4, 8.0, 7.25, 'gm');
  g.b('cocking_handle', 12.4, 7.6, 6.3, 13.2, 8.3, 6.9, 'bl');
  g.b('handguard', 15.6, 5.5, 6.9, 19.7, 8.1, 9.1, 'pb', 0, 0, { side: 'hguard' });
  g.b('handguard_belly', 15.9, 5.1, 7.3, 19.3, 5.5, 8.7, 'pb');
  g.b('barrel', 19.7, 6.5, 7.55, 21.3, 7.4, 8.45, 'gm');
  g.b('sight_base', 19.8, 8.1, 7.6, 20.9, 8.4, 8.4, 'gm');
  g.b('hood_top', 20.0, 8.9, 7.6, 20.9, 9.2, 8.4, 'gm');
  g.b('hood_L', 20.0, 8.4, 7.5, 20.9, 9.2, 7.75, 'gm');
  g.b('hood_R', 20.0, 8.4, 8.25, 20.9, 9.2, 8.5, 'gm');
  g.b('front_post', 20.4, 8.4, 7.9, 20.55, 8.9, 8.1, 'bp');
  g.gseg('pistol_grip', 9.6, 4.8, 1.9, 4.6, 7.3, 8.7, 'pb', -22.5, null, 0.8);
  g.gseg('grip_pad_L', 9.5, 4.7, 1.6, 3.8, 7.15, 7.3, 'rg', -22.5, { L: 'gripP' });
  g.gseg('grip_pad_R', 9.5, 4.7, 1.6, 3.8, 8.7, 8.85, 'rg', -22.5, { R: 'gripP' });
  g.b('guard_bottom', 10.4, 3.9, 7.7, 12.4, 4.3, 8.3, 'pb');
  g.b('guard_front', 12.0, 3.9, 7.7, 12.4, 4.8, 8.3, 'pb');
  g.b('trigger', 10.9, 4.2, 7.85, 11.2, 5.2, 8.15, 'ch');
  g.b('selector', 9.2, 5.7, 8.7, 10.2, 6.2, 9.0, 'bl');
  g.b('magwell', 12.2, 3.7, 7.3, 14.4, 5.7, 8.7, 'pb');
  g.b('mag_paddle_R', 11.9, 4.0, 8.7, 12.5, 4.6, 9.3, 'bl');
  g.b('mag_paddle_L', 11.9, 4.0, 6.7, 12.5, 4.6, 7.3, 'bl');
  g.chain('mag', 12.5, 5.0, 1.8, [2.0, 1.5, 1.5], 7.25, 8.75, 'bl', [0, 22.5, 22.5], { side: 'mag' });
  g.b('sling_loop', 17.6, 5.3, 8.7, 18.3, 5.7, 9.1, 'sw');
  g.b('sling_loop_L', 17.6, 5.3, 6.9, 18.3, 5.7, 7.3, 'sw');
  g.write(mp('smg', 21.3, 9.3, 9.6, 4.8, { muzzle: [21.3, 6.95, 8], eject: [11.2, 7.5, 8.85], optic: [11.0, 8.4, 8], muzzleAttach: [21.3, 6.95, 8], underbarrel: [17.6, 5.1, 8], magazine: [13.3, 4.2, 8] }));
}
// ===================================================== UMP45 (S=2)
{
  const g = new Gun('ump45', 3), PB = COL.pb;
  g.P('recv_R', (c, { X, Y, w, h }) => { c.plate(PB, 3); c.rect(X(10.0), Y(7.9), X(12.8) - X(10.0), Y(6.4) - Y(7.9), [10, 10, 12]); c.shade(X(10.0), Y(7.9), X(12.8) - X(10.0), 1, 12); c.hlines(1, w - 2, Y(6.0), Y(6.0), 1, -10); c.set(X(7.4), 1, [150, 150, 155]); c.set(X(15.6), 1, [150, 150, 155]); });
  g.P('recv_L', (c, { X, Y, w, h }) => { c.plate(PB, 3); c.hlines(1, w - 2, Y(6.0), Y(6.0), 1, -10); c.set(X(7.4), 1, [150, 150, 155]); });
  g.P('hguard', (c, { X, Y, w, h }) => { c.plate(PB, 3); for (let x = X(16.8); x < X(19.0); x += 2) c.rect(x, Y(7.5), 1, Y(6.3) - Y(7.5), [8, 8, 10]); });
  g.P('gripP', (c, { w, h }) => { c.plate(PB, 3); c.checker(1, 1, Math.max(1, w - 2), Math.max(1, h - 2), 10); dot(c, 1, 1, DOT.white); });
  g.P('mag', (c, { w, h }) => { c.plate(PB, 3); c.rect(1, 1, Math.max(1, w - 2), Math.max(1, h - 4), [58, 62, 66]); for (let y = 2; y < h - 3; y += 2) c.set(w - 2, y, [210, 200, 170]); c.shade(0, h - 2, w, 1, 10); });
  g.P('top', (c, { w, h }) => { c.plate(COL.rail, 2); c.vlines(1, w - 2, 0, h - 1, 2, -14); });
  g.P('rod', (c, { w, h }) => { c.plate(COL.gm, 3); });
  g.b('buttplate', 0.0, 3.4, 7.2, 0.6, 8.6, 8.8, 'rg');
  g.b('stock_rod_top_L', 0.6, 7.6, 7.15, 7.2, 8.2, 7.7, 'gm');
  g.b('stock_rod_top_R', 0.6, 7.6, 8.3, 7.2, 8.2, 8.85, 'gm');
  g.b('stock_rod_low_L', 0.6, 3.4, 7.15, 5.4, 3.9, 7.7, 'gm');
  g.b('stock_rod_low_R', 0.6, 3.4, 8.3, 5.4, 3.9, 8.85, 'gm');
  g.b('stock_cross_low', 0.6, 3.4, 7.7, 1.1, 3.9, 8.3, 'gm');
  g.b('stock_strut_L', 0.6, 3.9, 7.15, 1.1, 7.6, 7.7, 'gm');
  g.b('stock_strut_R', 0.6, 3.9, 8.3, 1.1, 7.6, 8.85, 'gm');
  g.b('stock_brace_L', 4.9, 3.9, 7.15, 5.4, 7.6, 7.7, 'gm');
  g.b('stock_brace_R', 4.9, 3.9, 8.3, 5.4, 7.6, 8.85, 'gm');
  g.b('stock_rear_post', 5.4, 5.5, 7.5, 7.0, 7.6, 8.5, 'pb');
  g.b('receiver', 7.0, 5.5, 7.0, 16.0, 8.4, 9.0, 'pb', 0, 0, { R: 'recv_R', L: 'recv_L' });
  g.b('receiver_cover', 7.0, 8.4, 7.3, 16.0, 8.7, 8.7, 'pb');
  g.b('rail_top', 7.4, 8.7, 7.55, 16.6, 9.05, 8.45, 'rail', 0, 0, { up: 'top' });
  g.b('sight_rear_base', 8.0, 9.05, 7.6, 9.2, 9.3, 8.4, 'bp');
  g.b('sight_rear_L', 8.0, 9.3, 7.6, 9.2, 9.8, 7.9, 'bp');
  g.b('sight_rear_R', 8.0, 9.3, 8.1, 9.2, 9.8, 8.4, 'bp');
  g.b('charge_handle', 12.8, 7.3, 6.5, 14.2, 7.9, 7.0, 'gm');
  g.b('handguard', 16.0, 5.7, 7.1, 19.4, 8.2, 8.9, 'pb', 0, 0, { side: 'hguard' });
  g.b('handguard_belly', 16.6, 5.2, 7.4, 19.4, 5.7, 8.6, 'pb');
  g.b('side_rail_R', 16.6, 6.7, 8.9, 18.8, 7.1, 9.2, 'rail');
  g.b('side_rail_L', 16.6, 6.7, 6.8, 18.8, 7.1, 7.1, 'rail');
  g.b('front_sight', 18.5, 8.2, 7.8, 19.2, 8.9, 8.2, 'bp');
  g.b('barrel', 19.4, 6.4, 7.5, 21.6, 7.5, 8.5, 'gm');
  g.b('muzzle_ring', 20.9, 6.3, 7.4, 21.6, 7.6, 8.6, 'bp');
  g.gseg('pistol_grip', 9.9, 5.5, 2.0, 4.9, 7.3, 8.7, 'pb', -22.5, null, 0.8);
  g.gseg('grip_pad_L', 9.8, 5.4, 1.6, 4.0, 7.15, 7.3, 'rg', -22.5, { L: 'gripP' });
  g.gseg('grip_pad_R', 9.8, 5.4, 1.6, 4.0, 8.7, 8.85, 'rg', -22.5, { R: 'gripP' });
  g.b('guard_bottom', 10.6, 4.5, 7.7, 13.4, 4.9, 8.3, 'pb');
  g.b('guard_front', 13.0, 4.5, 7.7, 13.4, 5.5, 8.3, 'pb');
  g.b('trigger', 11.4, 4.8, 7.85, 11.7, 5.7, 8.15, 'ch');
  g.b('selector', 9.8, 6.0, 8.95, 10.6, 6.5, 9.2, 'bl');
  g.b('magwell', 13.4, 3.7, 7.3, 15.8, 5.5, 8.7, 'pb');
  g.b('mag', 13.6, 0.5, 7.3, 15.6, 5.0, 8.7, 'pb', 0, 0, { side: 'mag' });
  g.b('mag_floor', 13.5, 0.0, 7.25, 15.7, 0.5, 8.75, 'bp');
  g.write(mp('smg', 21.6, 9.8, 9.9, 5.0, { muzzle: [21.6, 6.95, 8], eject: [11.4, 7.2, 9.05], optic: [12.0, 9.05, 8], muzzleAttach: [21.6, 6.95, 8], underbarrel: [17.8, 5.2, 8], magazine: [14.6, 4.4, 8] }));
}
// ===================================================== M4A1 (S=2)
{
  const g = new Gun('m4a1', 3), BP = COL.bp;
  g.P('upper_R', (c, { X, Y, w, h }) => { c.plate(BP, 2); c.rect(X(11.8), Y(8.4), X(14.4) - X(11.8), Y(7.2) - Y(8.4), [20, 20, 22]); c.border(X(11.8), Y(8.4), X(14.4) - X(11.8), Y(7.2) - Y(8.4), 10); c.set(X(10.5), Y(7.0), [150, 150, 155]); c.set(X(19.3), Y(7.5), [150, 150, 155]); c.hlines(1, w - 2, h - 2, h - 2, 1, -12); });
  g.P('upper_L', (c, { X, Y, w, h }) => { c.plate(BP, 2); c.set(X(10.5), Y(7.0), [150, 150, 155]); c.set(X(19.3), Y(7.5), [150, 150, 155]); c.hlines(1, w - 2, h - 2, h - 2, 1, -12); });
  g.P('lower_R', (c, { X, Y, w, h }) => { c.plate(BP, 2); c.hlines(0, w - 1, 0, 0, 1, -18); c.set(X(11.2), Y(5.9), [150, 150, 155]); c.set(X(15.5), Y(5.9), [150, 150, 155]); dot(c, X(10.3), Y(5.5), DOT.white); dot(c, X(10.6), Y(5.5), DOT.red); });
  g.P('lower_L', (c, { X, Y, w, h }) => { c.plate(BP, 2); c.hlines(0, w - 1, 0, 0, 1, -18); c.set(X(11.2), Y(5.9), [150, 150, 155]); c.set(X(15.5), Y(5.9), [150, 150, 155]); });
  g.P('stock', (c, { w, h }) => { c.plate(COL.pb, 3); c.hlines(1, w - 2, 2, h - 3, 3, 8); });
  g.P('tube', (c, { w, h }) => { c.plate(COL.gm, 3); c.vlines(1, w - 2, 0, h - 1, 3, -10); });
  g.P('gripP', (c, { w, h }) => { c.plate(COL.rg, 3); c.checker(1, 1, Math.max(1, w - 2), Math.max(1, h - 2), 10); });
  g.P('mag', (c, { w, h }) => { c.plate(COL.gm, 3); c.hlines(1, w - 2, 1, h - 2, 2, -10); c.rect(w - 2, 0, 1, h, lt(COL.gm, -14)); });
  g.P('rail_s', (c, { w, h }) => { c.plate(COL.rail, 2); c.vlines(1, w - 2, 0, h - 1, 2, -16); });
  g.P('hider', (c, { X, w, h }) => { c.plate(BP, 2); c.rect(Math.max(1, w - 3), 1, 1, 1, [4, 4, 4]); });
  g.P('hg_core', (c, { w, h }) => { c.plate(BP, 2); c.vlines(2, w - 3, 1, h - 2, 3, -10); });
  g.b('buttpad', 0.0, 3.6, 7.0, 0.5, 8.3, 9.0, 'rg');
  g.b('stock_rear', 0.5, 3.8, 7.0, 3.0, 8.2, 9.0, 'pb', 0, 0, { side: 'stock' });
  g.b('stock_mid', 3.0, 4.7, 7.2, 6.0, 7.9, 8.8, 'pb', 0, 0, { side: 'stock' });
  g.b('stock_latch', 5.8, 4.4, 7.7, 7.2, 4.8, 8.3, 'bp');
  g.b('buffer_tube', 6.0, 6.4, 7.4, 10.0, 7.7, 8.6, 'gm', 0, 0, { side: 'tube' });
  g.b('endplate_qd', 9.0, 5.2, 7.2, 9.6, 6.4, 8.8, 'gm');
  g.b('qd_loop', 8.4, 5.4, 8.7, 9.0, 6.0, 9.1, 'sw');
  g.b('lower_receiver', 9.5, 4.5, 7.3, 16.5, 6.8, 8.7, 'bp', 0, 0, { R: 'lower_R', L: 'lower_L' });
  g.b('upper_receiver', 10.0, 6.8, 7.35, 20.0, 8.8, 8.65, 'bp', 0, 0, { R: 'upper_R', L: 'upper_L' });
  g.b('rail_top', 10.0, 8.8, 7.5, 20.0, 9.2, 8.5, 'rail');
  g.b('ejection_deflector', 12.0, 6.9, 8.65, 12.6, 7.4, 8.9, 'bp');
  g.b('forward_assist', 10.3, 7.4, 8.65, 11.0, 8.0, 9.0, 'bp');
  g.b('charge_handle', 9.2, 9.0, 7.4, 10.4, 9.35, 8.6, 'bp');
  g.b('charge_latch', 9.2, 8.8, 7.85, 10.0, 9.0, 8.15, 'bp');
  g.b('sight_rear_base', 10.5, 9.2, 7.6, 11.6, 9.5, 8.4, 'bp');
  g.b('sight_rear_L', 10.5, 9.5, 7.6, 11.2, 9.9, 7.85, 'bp');
  g.b('sight_rear_R', 10.5, 9.5, 8.15, 11.2, 9.9, 8.4, 'bp');
  g.b('delta_ring', 19.6, 6.8, 7.2, 20.3, 8.6, 8.8, 'gm');
  g.b('handguard_core', 20.0, 6.7, 7.2, 25.6, 8.5, 8.8, 'bp', 0, 0, { side: 'hg_core' });
  g.b('hg_rail_top', 20.0, 8.5, 7.5, 25.6, 8.9, 8.5, 'rail');
  g.b('hg_rail_bottom', 20.0, 6.3, 7.5, 25.6, 6.7, 8.5, 'rail');
  g.b('hg_rail_L', 20.0, 7.2, 6.8, 25.6, 8.0, 7.2, 'rail', 0, 0, { L: 'rail_s' });
  g.b('hg_rail_R', 20.0, 7.2, 8.8, 25.6, 8.0, 9.2, 'rail', 0, 0, { R: 'rail_s' });
  g.b('sling_plate', 22.2, 5.9, 7.7, 22.9, 6.3, 8.3, 'sw');
  g.b('gas_block', 24.2, 7.2, 7.6, 25.4, 8.9, 8.4, 'gm');
  g.b('sight_front_base', 24.3, 8.9, 7.6, 25.5, 9.4, 8.4, 'bp');
  g.b('sight_front_post', 24.7, 9.4, 7.9, 25.1, 10.2, 8.1, 'bp');
  g.b('sight_front_wing_L', 24.7, 9.4, 7.6, 25.1, 9.9, 7.85, 'bp');
  g.b('sight_front_wing_R', 24.7, 9.4, 8.15, 25.1, 9.9, 8.4, 'bp');
  g.b('barrel', 25.6, 7.2, 7.7, 26.3, 8.0, 8.3, 'gm');
  g.b('flash_hider', 26.3, 7.1, 7.6, 27.1, 8.1, 8.4, 'bp', 0, 0, { side: 'hider' });
  g.gseg('pistol_grip', 11.3, 4.6, 2.0, 3.9, 7.35, 8.65, 'rg', -22.5, { side: 'gripP' }, 0.8);
  g.b('guard_bottom', 11.8, 3.7, 7.7, 13.2, 4.1, 8.3, 'bp');
  g.b('guard_rear', 11.5, 3.8, 7.7, 11.9, 4.6, 8.3, 'bp');
  g.b('trigger', 12.3, 4.0, 7.85, 12.6, 4.9, 8.15, 'ch');
  g.b('magwell', 13.0, 3.5, 7.25, 15.8, 5.0, 8.75, 'bp');
  g.b('mag_release', 15.8, 3.9, 8.7, 16.4, 4.4, 8.95, 'gm');
  g.chain('mag', 13.3, 4.6, 2.2, [3.6, 1.0], 7.35, 8.65, 'gm', [0, 22.5], { side: 'mag' });
  g.b('bolt_release', 10.6, 5.6, 7.1, 11.2, 6.0, 7.3, 'gm');
  g.b('selector', 10.0, 5.3, 8.7, 10.9, 5.8, 8.95, 'gm');
  g.write(mp('rifle', 27.1, 10.2, 11.3, 4.8, { muzzle: [27.1, 7.6, 8], eject: [13.1, 7.9, 8.8], optic: [15.0, 9.2, 8], muzzleAttach: [27.1, 7.6, 8], underbarrel: [22.8, 6.3, 8], magazine: [14.4, 3.6, 8] }));
}
// ===================================================== AK-47 (S=2)
{
  const g = new Gun('ak47', 3), BL = COL.bl, WD = COL.wd;
  g.P('recv_R', (c, { X, Y, w, h }) => { c.plate(BL, 3); c.hlines(X(9.0), X(16.5), Y(7.2), Y(7.2), 1, -20); c.hlines(X(9.0), X(16.5), Y(7.2) + 1, Y(7.2) + 1, 1, 10);
    for (const rx of [8.6, 10.4, 12.2, 16.8]) c.set(X(rx), Y(6.5), [150, 150, 155]); c.set(X(9.2), Y(7.9), [150, 150, 155]); c.rect(X(9.6), Y(7.9), X(12.0) - X(9.6), 1, [10, 10, 12]); c.hlines(1, w - 2, h - 2, h - 2, 1, -12); });
  g.P('recv_L', (c, { X, Y, w, h }) => { c.plate(BL, 3); c.hlines(X(9.0), X(16.5), Y(7.2), Y(7.2), 1, -20); for (const rx of [8.6, 10.4, 12.2, 16.8]) c.set(X(rx), Y(6.5), [150, 150, 155]); c.hlines(1, w - 2, h - 2, h - 2, 1, -12); });
  g.P('dust_top', (c, { X, w, h }) => { c.plate(BL, 3); c.vlines(2, w - 3, 0, h - 1, 3, -16); });
  g.P('dust_side', (c, { X, w, h }) => { c.plate(BL, 3); c.vlines(1, w - 2, 1, h - 1, 3, -10); });
  g.P('wood', (c, { w, h }) => { c.plate(WD, 5, 12, 10); for (let y = 1; y < h - 1; y += 2) c.shade(0, y, w, 1, y % 4 === 1 ? -8 : 6); });
  g.P('hg_wood', (c, { X, w, h }) => { c.plate(WD, 5, 12, 10); for (let y = 2; y < h - 1; y += 3) c.shade(0, y, w, 1, -8); for (let x = X(20.0); x < w - 2; x += 3) c.shade(x, h - 2, 1, 1, -20); });
  g.P('hg_top', (c, { w, h }) => { c.plate(WD, 5, 12, 10); c.vlines(1, w - 2, 0, h - 1, 2, -16); });
  g.P('gripP', (c, { w, h }) => { c.plate(WD, 5, 12, 10); c.vlines(1, w - 2, 1, h - 2, 2, -12); });
  g.P('mag', (c, { w, h }) => { c.plate(COL.pk, 3); c.vlines(1, w - 2, 0, h - 1, 3, -16); c.rect(0, 0, w, 1, lt(COL.pk, 14)); });
  g.P('barrel', (c, { w, h }) => { c.plate(BL, 2); });
  g.P('nut', (c, { w, h }) => { c.plate(BL, 3); c.vlines(1, w - 2, 1, h - 2, 2, -22); });
  g.b('buttplate', 0.0, 3.5, 7.2, 0.4, 8.1, 8.8, 'bp');
  g.b('stock_a', 0.4, 3.7, 7.25, 3.0, 8.1, 8.75, 'wd', 0, 0, { side: 'wood' });
  g.b('stock_b', 3.0, 4.2, 7.3, 6.0, 7.9, 8.7, 'wd', 0, 0, { side: 'wood' });
  g.b('stock_c', 6.0, 5.2, 7.3, 8.2, 7.8, 8.7, 'wd', 0, 0, { side: 'wood' });
  g.b('receiver', 8.0, 6.0, 7.2, 17.6, 8.2, 8.8, 'bl', 0, 0, { R: 'recv_R', L: 'recv_L' });
  g.b('dust_cover', 8.4, 8.2, 7.4, 16.6, 8.65, 8.6, 'bl', 0, 0, { up: 'dust_top', side: 'dust_side' });
  g.b('dust_cover_rib', 9.0, 8.65, 7.7, 15.8, 8.8, 8.3, 'sw');
  g.b('mag_trunk', 12.4, 5.2, 7.25, 15.0, 6.1, 8.75, 'bl');
  g.b('rear_sight_base', 15.4, 8.65, 7.6, 17.2, 9.1, 8.4, 'bl');
  g.b('rear_sight_leaf', 15.8, 9.1, 7.7, 17.0, 9.4, 8.3, 'bl');
  g.b('trunnion', 17.6, 6.2, 7.3, 18.6, 8.3, 8.7, 'bl');
  g.b('gas_tube_core', 17.6, 8.3, 7.7, 19.0, 8.9, 8.3, 'bl');
  g.b('gas_tube_cap', 17.6, 8.9, 7.85, 19.0, 9.05, 8.15, 'bl');
  g.b('lower_handguard', 18.6, 5.9, 7.1, 22.2, 7.8, 8.9, 'wd', 0, 0, { side: 'hg_wood' });
  g.b('lower_hg_ridge', 18.9, 5.6, 7.45, 21.9, 5.9, 8.55, 'wd');
  g.b('upper_handguard', 19.0, 7.8, 7.3, 23.2, 9.0, 8.7, 'wd', 0, 0, { side: 'hg_wood', up: 'hg_top' });
  g.b('upper_hg_top', 19.3, 9.0, 7.65, 22.9, 9.2, 8.35, 'wd', 0, 0, { up: 'hg_top' });
  g.b('hg_clamp', 22.2, 6.8, 7.4, 22.8, 8.9, 8.6, 'bl');
  g.b('barrel', 22.2, 7.1, 7.6, 27.0, 7.9, 8.4, 'bl', 0, 0, { side: 'barrel' });
  g.b('gas_block', 23.2, 7.0, 7.5, 24.2, 8.9, 8.5, 'bl');
  g.b('front_sight_base', 23.4, 8.9, 7.6, 24.2, 9.4, 8.4, 'bl');
  g.b('front_sight_post', 23.7, 9.4, 7.85, 24.0, 10.2, 8.15, 'bl');
  g.b('bayonet_lug', 24.4, 6.5, 7.7, 25.2, 7.1, 8.3, 'bl');
  g.b('cleaning_rod', 22.8, 6.7, 7.85, 25.6, 7.1, 8.15, 'sw');
  g.b('rod_cap', 25.6, 6.6, 7.8, 25.9, 7.2, 8.2, 'sw');
  g.b('muzzle_nut', 26.0, 6.9, 7.5, 26.6, 8.1, 8.5, 'bl', 0, 0, { side: 'nut' });
  g.b('muzzle_brake', 26.6, 7.0, 7.55, 27.6, 8.0, 8.45, 'bl', 0, 0, { side: 'nut' });
  g.gseg('pistol_grip', 11.0, 6.3, 2.0, 4.1, 7.4, 8.6, 'wd', -22.5, { side: 'gripP' }, 0.8);
  g.b('guard_bottom', 11.4, 4.9, 7.7, 12.8, 5.3, 8.3, 'bl');
  g.b('guard_rear', 11.0, 5.0, 7.7, 11.4, 6.0, 8.3, 'bl');
  g.b('guard_front', 12.4, 5.0, 7.7, 12.8, 6.0, 8.3, 'bl');
  g.b('trigger', 11.8, 5.2, 7.85, 12.1, 6.0, 8.15, 'bl');
  g.b('selector', 10.4, 7.0, 8.8, 13.4, 7.3, 9.1, 'sw');
  g.b('charging_handle', 11.0, 7.6, 8.8, 12.2, 8.1, 9.4, 'bl');
  g.b('mag_catch', 14.6, 5.4, 8.7, 15.2, 5.9, 8.95, 'bl');
  g.chain('mag', 12.8, 5.9, 2.0, [1.9, 1.6, 1.6, 1.4], 7.3, 8.7, 'pk', [0, 22.5, 22.5, 45], { side: 'mag' });
  g.b('sling_loop', 18.2, 5.5, 7.8, 18.8, 5.9, 8.2, 'sw');
  g.b('sling_loop_rear', 0.4, 3.0, 7.8, 1.0, 3.7, 8.2, 'sw');
  g.write(mp('rifle', 27.6, 10.2, 11.0, 5.0, { muzzle: [27.6, 7.5, 8], eject: [10.8, 7.5, 8.85], optic: [13.0, 8.8, 8], muzzleAttach: [27.6, 7.5, 8], underbarrel: [20.4, 5.6, 8], magazine: [13.8, 5.6, 8] }));
}
