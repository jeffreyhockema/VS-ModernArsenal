#!/usr/bin/env node
'use strict';
// Modern Arsenal procedural texture generator (pure Node, no dependencies).
// Usage: node tools/texgen/gen.js
// Writes every texture listed in docs/DESIGN.md section 7 plus a contact sheet
// for the material palette (tools/texgen/out/contact-sheet.png, git-ignored).

const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const ROOT = path.resolve(__dirname, '..', '..');
const TEX = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal', 'textures');
const ICON = path.join(ROOT, 'ModernArsenal', 'modicon.png');
const SHEET = path.join(__dirname, 'out', 'contact-sheet.png');

// ---------------------------------------------------------------- PNG encoding
const CRC_TABLE = new Uint32Array(256);
for (let n = 0; n < 256; n++) {
  let c = n;
  for (let k = 0; k < 8; k++) c = (c & 1) ? (0xEDB88320 ^ (c >>> 1)) : (c >>> 1);
  CRC_TABLE[n] = c >>> 0;
}
function crc32(buf) {
  let c = 0xFFFFFFFF;
  for (let i = 0; i < buf.length; i++) c = CRC_TABLE[(c ^ buf[i]) & 0xFF] ^ (c >>> 8);
  return (c ^ 0xFFFFFFFF) >>> 0;
}
function pngChunk(type, data) {
  const len = Buffer.alloc(4);
  len.writeUInt32BE(data.length, 0);
  const td = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4);
  crc.writeUInt32BE(crc32(td), 0);
  return Buffer.concat([len, td, crc]);
}
function encodePNG(w, h, px) {
  const stride = w * 4;
  const raw = Buffer.alloc((stride + 1) * h);
  for (let y = 0; y < h; y++) {
    raw[y * (stride + 1)] = 0; // filter type: none
    raw.set(px.subarray(y * stride, (y + 1) * stride), y * (stride + 1) + 1);
  }
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(w, 0);
  ihdr.writeUInt32BE(h, 4);
  ihdr[8] = 8; // bit depth
  ihdr[9] = 6; // RGBA
  ihdr[10] = 0; ihdr[11] = 0; ihdr[12] = 0;
  return Buffer.concat([
    Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]),
    pngChunk('IHDR', ihdr),
    pngChunk('IDAT', zlib.deflateSync(raw, { level: 9 })),
    pngChunk('IEND', Buffer.alloc(0)),
  ]);
}

// ---------------------------------------------------------------- canvas
class Canvas {
  constructor(w, h) {
    this.w = w;
    this.h = h;
    this.d = new Float32Array(w * h * 4); // straight RGBA, colour 0..255, alpha 0..255
  }
  set(x, y, r, g, b, a = 1) {
    const i = (y * this.w + x) * 4;
    this.d[i] = r; this.d[i + 1] = g; this.d[i + 2] = b; this.d[i + 3] = a * 255;
  }
  // straight-alpha "over" composite, a in 0..1
  over(x, y, r, g, b, a) {
    if (a <= 0) return;
    const i = (y * this.w + x) * 4;
    const da = this.d[i + 3] / 255;
    const oa = a + da * (1 - a);
    if (oa <= 0) return;
    const k = da * (1 - a);
    this.d[i] = (r * a + this.d[i] * k) / oa;
    this.d[i + 1] = (g * a + this.d[i + 1] * k) / oa;
    this.d[i + 2] = (b * a + this.d[i + 2] * k) / oa;
    this.d[i + 3] = oa * 255;
  }
  toRGBA() {
    const out = new Uint8Array(this.w * this.h * 4);
    for (let i = 0; i < out.length; i++) out[i] = Math.round(clamp(this.d[i], 0, 255));
    return out;
  }
}

// ---------------------------------------------------------------- math / noise
const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);
const smooth = (e0, e1, x) => { const t = clamp((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t); };
const mix = (a, b, t) => a + (b - a) * t;
const mixC = (a, b, t) => [mix(a[0], b[0], t), mix(a[1], b[1], t), mix(a[2], b[2], t)];
const hex = (s) => [parseInt(s.substr(1, 2), 16), parseInt(s.substr(3, 2), 16), parseInt(s.substr(5, 2), 16)];
const mod = (a, n) => ((a % n) + n) % n;
// wrapped distance between a and b on a circle of period P
const wrapDist = (a, b, P) => { const d = mod(a - b, P); return Math.min(d, P - d); };
// SCALE = texels per 32-unit tile edge. The shared palette is authored at 2 (64x64); block/GUI stay at 1.
// Pattern math runs in 32-unit coordinates so feature sizes per tile do not change with resolution.
let SCALE = 1;
const T = () => 32 * SCALE;
// per-texel hash: integer texel coordinates at the current SCALE
const h2p = (u, v, s) => h2(Math.round(u * SCALE), Math.round(v * SCALE), s);

// integer hash -> [0,1)
function h2(i, j, s) {
  let h = Math.imul(i | 0, 374761393) ^ Math.imul(j | 0, 668265263) ^ Math.imul(s | 0, 1442695041);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  h ^= h >>> 16;
  return (h >>> 0) / 4294967296;
}
// periodic value noise over the 32-texel tile: P cells per tile (P divides 32 -> seamless)
function vn(x, y, P, s) {
  const c = 32 / P;
  const gx = x / c, gy = y / c;
  const i = Math.floor(gx), j = Math.floor(gy);
  const fx = gx - i, fy = gy - j;
  const u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
  const i0 = mod(i, P), i1 = mod(i + 1, P), j0 = mod(j, P), j1 = mod(j + 1, P);
  const a = h2(i0, j0, s), b = h2(i1, j0, s), c2 = h2(i0, j1, s), d = h2(i1, j1, s);
  return a + (b - a) * u + (c2 - a) * v + (a - b - c2 + d) * u * v;
}
// seamless fractal noise, ~0..1 centred on 0.5
function fbm(x, y, s) {
  return vn(x, y, 2, s) * 0.5 + vn(x, y, 4, s + 1) * 0.3 + vn(x, y, 8, s + 2) * 0.2;
}
function mulberry(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6D2B79F5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// build a canvas from a per-pixel colour function returning [r,g,b,a(0..1)]
function paint(w, h, fn) {
  const c = new Canvas(w, h);
  const K = w / 32;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const p = fn(x / K, y / K);
    c.set(x, y, p[0], p[1], p[2], p[3] === undefined ? 1 : p[3]);
  }
  return c;
}

// supersampled rasteriser for shape predicates (pixel-space, inclusive)
function raster(w, h, ss, inside, rgb, alphaScale = 1) {
  const c = new Canvas(w, h);
  const n = ss * ss;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    let cov = 0;
    for (let j = 0; j < ss; j++) for (let i = 0; i < ss; i++) {
      if (inside(x + (i + 0.5) / ss, y + (j + 0.5) / ss)) cov++;
    }
    const a = (cov / n) * alphaScale;
    if (a > 0) c.over(x, y, rgb[0], rgb[1], rgb[2], a);
  }
  return c;
}

// shape predicates
function segDist(px, py, ax, ay, bx, by) {
  const dx = bx - ax, dy = by - ay;
  const t = clamp(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy), 0, 1);
  return Math.hypot(ax + dx * t - px, ay + dy * t - py);
}
const S = {
  rect: (x0, y0, x1, y1) => (px, py) => px >= x0 && px <= x1 && py >= y0 && py <= y1,
  rrect: (x0, y0, x1, y1, r) => (px, py) => {
    const cx = clamp(px, x0 + r, x1 - r), cy = clamp(py, y0 + r, y1 - r);
    const dx = px - cx, dy = py - cy;
    return dx * dx + dy * dy <= r * r;
  },
  circle: (cx, cy, r) => (px, py) => (px - cx) ** 2 + (py - cy) ** 2 <= r * r,
  capsule: (ax, ay, bx, by, r) => (px, py) => segDist(px, py, ax, ay, bx, by) <= r,
  poly: (pts) => (px, py) => {
    let inside = false;
    for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) {
      const [xi, yi] = pts[i], [xj, yj] = pts[j];
      if ((yi > py) !== (yj > py) && px < ((xj - xi) * (py - yi)) / (yj - yi) + xi) inside = !inside;
    }
    return inside;
  },
  union: (...fs) => (px, py) => fs.some((f) => f(px, py)),
  minus: (a, b) => (px, py) => a(px, py) && !b(px, py),
};

// ---------------------------------------------------------------- material helpers
function scratchMarks(c, seed, n, base, light) {
  const rnd = mulberry(seed * 131 + 7);
  const col = light ? mixC(base, [255, 255, 255], 0.45) : mixC(base, [0, 0, 0], 0.35);
  for (let i = 0; i < n; i++) {
    const T = c.w, K = T / 32;
    const x0 = rnd() * T, y0 = rnd() * T;
    const ang = (rnd() - 0.5) * 0.9;
    const steps = Math.round((3 + rnd() * 8) * K * 2);
    const a = 0.22 + 0.3 * rnd();
    for (let k = 0; k <= steps; k++) {
      const t = k / 2;
      const px = mod(Math.round(x0 + Math.cos(ang) * t), T);
      const py = mod(Math.round(y0 + Math.sin(ang) * t), T);
      c.over(px, py, col[0], col[1], col[2], a);
    }
  }
}

// metal / polymer surface: mottling, grain, brushing, worn spots, scratches
function metal(hexBase, o) {
  return () => {
    const base = hex(hexBase), s = o.seed;
    const c = paint(T(), T(), (x, y) => {
      let f = 1;
      f += (o.mot || 0) * (fbm(x, y, s) - 0.5) * 4;
      f += (o.grain || 0) * (h2p(x, y, s + 7) - 0.5) * 2;
      f += (o.brush || 0) * (h2p(0, y, s + 3) - 0.5) * 2;
      if (o.sheen) f += o.sheen * Math.sin(2 * Math.PI * (2 * x / 32 + (fbm(x, y, s + 5) - 0.5) * 0.4));
      if (o.sheenDiag) f += o.sheenDiag * Math.sin(2 * Math.PI * (x + y) / 32);
      if (o.speck && h2p(x, y, s + 40) > 0.9) f *= 1 + o.speck;
      if (o.wear) f *= 1 + 0.5 * o.wear * smooth(0.6, 0.78, vn(x, y, 8, s + 11));
      if (o.stip) {
        const r = h2p(x, y, s + 17);
        if (r > 0.965) f *= 1 + o.stip; else if (r < 0.035) f *= 1 - o.stip;
      }
      let col = [base[0] * f, base[1] * f, base[2] * f];
      if (o.oxide) {
        const ox = smooth(0.6, 0.8, vn(x, y, 4, s + 30)) * o.oxide;
        col = mixC(col, [58, 78, 66], ox);
      }
      return [clamp(col[0], 0, 255), clamp(col[1], 0, 255), clamp(col[2], 0, 255), 1];
    });
    scratchMarks(c, s, o.scratches || 0, base, o.lightScratch !== false);
    return c;
  };
}

// wood: warped ring grain running along X, optional plank seams and stains
function wood(hexBase, hexDark, o) {
  return () => {
    const base = hex(hexBase), dark = hex(hexDark), s = o.seed;
    return paint(T(), T(), (x, y) => {
      const warp = (fbm(x, y, s) - 0.5) * (o.warp || 1.6);
      const g = Math.sin(2 * Math.PI * ((y * (o.rings || 6)) / 32 + warp));
      const line = Math.pow(0.5 + 0.5 * g, o.sharp || 4);
      const fib = (vn(x, y, 4, s + 4) - 0.5) * 0.12;
      const fineLine = o.fine ? Math.pow(0.5 + 0.5 * Math.sin(2 * Math.PI * ((y * (o.rings || 6) * 2) / 32 + warp * 2)), 6) * o.fine : 0;
      let c = mixC(base, dark, clamp(line * (o.lineAmt || 0.8) + fineLine, 0, 1));
      const k = 1 + fib + (h2p(x, y, s + 9) - 0.5) * (o.grain || 0.05) * 2;
      c = c.map((v) => v * k);
      if (o.stains) {
        const m = vn(x, y, 4, s + 20);
        const st = smooth(0.66, 0.8, m) * 0.2;
        c = c.map((v) => v * (1 - st));
      }
      if (o.seam) {
        const yp = Math.round(y * SCALE), sp = o.seam * SCALE;
        if (yp % sp === 0) c = c.map((v) => v * 0.5);
        else if (yp % sp === 1) c = c.map((v) => v * 1.08);
      }
      if (h2p(x, y, s + 30) > 0.985) c = c.map((v) => v * 0.6);
      return [clamp(c[0], 0, 255), clamp(c[1], 0, 255), clamp(c[2], 0, 255), 1];
    });
  };
}

// ---------------------------------------------------------------- material palette (32x32 seamless)
const MATS = {
  'gunmetal': () => metal('#46484c', { seed: 11, mot: 0.08, grain: 0.035, brush: 0.02, wear: 0.14, scratches: 5 })(),
  'blued-steel': () => metal('#343a46', { seed: 12, mot: 0.07, grain: 0.03, wear: 0.1, scratches: 3, lightScratch: false })(),
  'steel-worn': () => metal('#787a7d', { seed: 13, mot: 0.1, grain: 0.04, brush: 0.03, wear: 0.12, scratches: 10 })(),
  'parkerized': () => metal('#50524e', { seed: 14, mot: 0.08, grain: 0.07, scratches: 0 })(),
  'chrome': () => metal('#bec0c4', { seed: 15, mot: 0.04, grain: 0.015, sheen: 0.05, scratches: 2 })(),
  'polymer-black': () => metal('#323236', { seed: 16, mot: 0.08, grain: 0.04, stip: 0.12, scratches: 0 })(),
  'polymer-tan': () => metal('#aa966e', { seed: 17, mot: 0.08, grain: 0.04, stip: 0.1, speck: 0.07, scratches: 0 })(),
  'polymer-olive': () => metal('#5a5f3c', { seed: 18, mot: 0.08, grain: 0.04, stip: 0.1, speck: 0.07, scratches: 0 })(),
  'wood-walnut': wood('#643c23', '#3a2112', { seed: 19, rings: 6, lineAmt: 0.8, sharp: 5, grain: 0.04, fine: 0.3 }),
  'wood-light': wood('#aa7d50', '#7e5530', { seed: 21, rings: 5, lineAmt: 0.6, sharp: 4, grain: 0.04, fine: 0.25 }),
  'brass': () => metal('#b5a060', { seed: 23, mot: 0.06, grain: 0.02, wear: 0.1, scratches: 4, sheen: 0.05, sheenDiag: 0.07 })(),
  'copper': () => metal('#b87333', { seed: 24, mot: 0.08, grain: 0.025, wear: 0.1, scratches: 3, oxide: 0.14, sheen: 0.04 })(),
  'lead': () => metal('#6e6e78', { seed: 25, mot: 0.1, grain: 0.03, scratches: 2, lightScratch: false })(),
  'rubber-grip': () => paint(T(), T(), (x, y) => {
    const s = 41;
    const r = h2p(x, y, s);
    let v = 0x2c; // lifted from 0x1e: VS item lighting turned the old value into solid black
    if (r < 0.1) v = 0x44; else if (r > 0.97) v = 0x16;
    const m = 1 + (fbm(x, y, s + 1) - 0.5) * 0.2;
    return [clamp(v * m, 0, 255), clamp(v * m, 0, 255), clamp(v * m, 0, 255), 1];
  }),
  'glass-lens': () => paint(T(), T(), (x, y) => {
    // blue tint, alpha ~140, with a diagonal specular highlight
    const w = wrapDist(x - y, 9, 32);
    const hl = Math.exp(-(w * w) / (2 * 1.2 * 1.2)) * 0.5;
    const tint = mixC([70, 150, 225], [235, 245, 255], hl);
    const a = (140 + 60 * hl) / 255;
    const m = 1 + (fbm(x, y, 51) - 0.5) * 0.1;
    return [clamp(tint[0] * m, 0, 255), clamp(tint[1] * m, 0, 255), clamp(tint[2] * m, 0, 255), clamp(a, 0, 1)];
  }),
  'glass-red': () => paint(T(), T(), (x, y) => {
    const body = mixC([74, 10, 10], [122, 20, 18], fbm(x, y, 52));
    const dx = wrapDist(x, 16, 32), dy = wrapDist(y, 16, 32), d2 = dx * dx + dy * dy;
    const glow = Math.min(1, 0.9 * Math.exp(-d2 / (2 * 2.5 * 2.5)) + 0.3 * Math.exp(-d2 / (2 * 6 * 6)));
    let col = mixC(body, [255, 110, 90], glow);
    col = mixC(col, [255, 225, 215], Math.exp(-d2 / (2 * 1.2 * 1.2)));
    const w = wrapDist(x - y, 10, 32);
    col = mixC(col, [255, 255, 255], 0.14 * Math.exp(-(w * w) / (2 * 0.7 * 0.7)));
    return [clamp(col[0], 0, 255), clamp(col[1], 0, 255), clamp(col[2], 0, 255), 1];
  }),
  'rpg-olive': () => metal('#55593a', { seed: 61, mot: 0.08, grain: 0.05, wear: 0.08, scratches: 2 })(),
  'warhead-olive': () => metal('#4b5532', { seed: 62, mot: 0.1, grain: 0.04, wear: 0.1, scratches: 2 })(),
  'shell-red': () => paint(T(), T(), (x, y) => {
    const crimp = 1 + 0.05 * Math.sin(2 * Math.PI * y / 8);
    const m = 1 + (fbm(x, y, 63) - 0.5) * 0.14 + (h2p(x, y, 64) - 0.5) * 0.04;
    const f = crimp * m;
    return [clamp(170 * f, 0, 255), clamp(30 * f, 0, 255), clamp(30 * f, 0, 255), 1];
  }),
  'cardboard': () => paint(T(), T(), (x, y) => {
    const s = 65;
    const fib = vn(x, y, 16, s) * 0.5 + vn(x, y, 4, s + 3) * 0.5;
    let f = 1 + (fib - 0.5) * 0.2 + (h2p(x, y, s + 5) - 0.5) * 0.08;
    if (h2p(x, y, s + 9) > 0.93) f *= 0.82;
    return [clamp(160 * f, 0, 255), clamp(125 * f, 0, 255), clamp(85 * f, 0, 255), 1];
  }),
  'leather': () => paint(T(), T(), (x, y) => {
    const s = 71;
    const peb = vn(x, y, 8, s);
    let f = 0.86 + 0.26 * peb + (h2p(x, y, s + 2) - 0.5) * 0.08;
        return [clamp(120 * f, 0, 255), clamp(75 * f, 0, 255), clamp(45 * f, 0, 255), 1];
  }),
  'aluminum': () => metal('#a5a8ac', { seed: 81, mot: 0.08, grain: 0.02, brush: 0.05, wear: 0.06, scratches: 4 })(),
  'rail': () => paint(T(), T(), (x, y) => {
    // picatinny: raised ridges across X, 8px pitch, 4 per tile
    const p = (x % 8) / 8;
    const f = 0.5 + 0.5 * Math.cos(2 * Math.PI * p); // 1 on ridge crest, 0 in slot
    const shade = 0.72 + 0.42 * f * f;
    const n = 1 + (h2p(x, y, 91) - 0.5) * 0.06 + (fbm(x, y, 92) - 0.5) * 0.08;
    const k = shade * n;
    return [clamp(62 * k, 0, 255), clamp(66 * k, 0, 255), clamp(70 * k, 0, 255), 1];
  }),
  'knurled': () => paint(T(), T(), (x, y) => {
    // diamond checkering: 8px pitch along both diagonals
    const a = mod(x + y, 8) / 8;
    const b = mod(x - y, 8) / 8;
    const ta = 1 - Math.abs(2 * a - 1);
    const tb = 1 - Math.abs(2 * b - 1);
    const h = Math.min(ta, tb);
    const k = (0.72 + 0.36 * h + 0.06 * (ta - tb)) * (1 + (h2p(x, y, 101) - 0.5) * 0.05);
    return [clamp(95 * k, 0, 255), clamp(98 * k, 0, 255), clamp(102 * k, 0, 255), 1];
  }),
  'black-paint': () => metal('#2c2c2e', { seed: 111, mot: 0.05, grain: 0.04, wear: 0.1, scratches: 3 })(),
  'orange-tip': () => metal('#e6781e', { seed: 121, mot: 0.05, grain: 0.035, wear: 0.05, scratches: 0 })(),
};

// ---------------------------------------------------------------- GUI
function genScope() {
  const N = 1024, c = N / 2, R = 0.425 * N;
  const cv = new Canvas(N, N);
  const thin = 1.5; // half-width 1.5 -> ~2px line with AA
  const posts = 3.5;
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const px = x + 0.5 - c, py = y + 0.5 - c;
    const d = Math.hypot(px, py);
    const aOut = smooth(R - 12, R, d); // soft 12px edge into opaque black
    const vig = 0.42 * smooth(R * 0.7, R - 12, d); // inner vignette
    let a = 1 - (1 - aOut) * (1 - vig);
    // crosshair: thin lines through the centre, thicker posts further out, mil-dots
    let l = Math.max(clamp(thin - Math.abs(py), 0, 1), clamp(thin - Math.abs(px), 0, 1));
    const ax = Math.abs(px), ay = Math.abs(py);
    if (ax > 0.45 * R && ax < 0.9 * R) l = Math.max(l, clamp(posts - ay, 0, 1));
    if (ay > 0.45 * R && ay < 0.9 * R) l = Math.max(l, clamp(posts - ax, 0, 1));
    const step = 0.085 * R;
    for (let k = 1; k <= 4; k++) {
      const r = 3.5;
      const dots = [[k * step, 0], [-k * step, 0], [0, k * step], [0, -k * step]];
      for (const [dx, dy] of dots) {
        l = Math.max(l, clamp(r + 0.5 - Math.hypot(px - dx, py - dy), 0, 1));
      }
    }
    a = 1 - (1 - a) * (1 - l);
    cv.set(x, y, 0, 0, 0, a);
  }
  return cv;
}

function genHitmarker() {
  const c = 32, dist = [9, 24], s = Math.SQRT1_2;
  const segs = [[-1, -1], [1, -1], [-1, 1], [1, 1]].map(([sx, sy]) =>
    S.capsule(c + sx * dist[0] * s, c + sy * dist[0] * s, c + sx * dist[1] * s, c + sy * dist[1] * s, 2.1));
  return raster(64, 64, 4, S.union(...segs), [255, 255, 255], 1);
}

function genSlot(kind) {
  const a = 110 / 255;
  const shapes = {
    optic: S.union(
      S.rrect(2, 13, 27, 19, 2.5), S.rrect(23, 10, 30, 22, 3), S.rrect(0, 12, 3, 20, 1),
      S.rect(9, 19, 12, 25), S.rect(18, 19, 21, 25)),
    muzzle: S.union(
      S.rrect(5, 11, 27, 21, 4.5), S.rect(1, 14, 5, 18), S.rect(12, 21, 19, 26)),
    magazine: S.union(
      S.poly([[9, 2], [23, 2], [22, 20], [20, 29], [12, 29], [10, 20]])),
    underbarrel: S.union(
      S.rrect(11, 4, 21, 11, 1.5), S.poly([[12, 11], [20, 11], [19, 27], [13, 27]])),
    bayonet: S.union(
      S.rrect(2, 17, 12, 24, 1.5), S.rect(12, 14, 15, 26), S.poly([[15, 17], [28, 18], [31, 20], [15, 22]])),
    gun: S.union(
      S.poly([[1, 11], [9, 12], [10, 19], [2, 22]]),
      S.rrect(9, 10, 23, 18, 2),
      S.rrect(14, 11, 26, 17, 1),
      S.rect(24, 13.5, 31, 15.5),
      S.poly([[10, 18], [15, 18], [13, 26], [9, 25]]),
      S.poly([[15, 17], [20, 17], [18, 28], [14, 28]])),
    kit: S.union(
      S.capsule(6, 26, 17, 15, 2.4),
      S.minus(S.circle(22, 10, 7), S.capsule(22, 10, 30, 3, 2.0))),
  };
  return raster(32, 32, 4, shapes[kind], [255, 255, 255], a);
}

function genGunsmithBench() {
  const out = {};
  // top: worn planks along X with stains and scratches
  const top = wood('#9a6c44', '#5a3a20', { seed: 201, rings: 6, lineAmt: 0.7, sharp: 3, grain: 0.05, seam: 16, stains: true })();
  // art triage: cream streaks read as bird droppings. Now: at most 4 one-pixel scratches that only lift the local wood by ~18 value,
  // plus 2 soft dark oil stains.
  {
    const rnd = mulberry(202 * 131 + 7);
    for (let i = 0; i < 4; i++) {
      const x0 = rnd() * 32, y0 = rnd() * 32, ang = (rnd() - 0.5) * 0.5, len = 5 + Math.floor(rnd() * 7);
      for (let k = 0; k <= len; k++) {
        const px = mod(Math.round(x0 + Math.cos(ang) * k), 32), py = mod(Math.round(y0 + Math.sin(ang) * k), 32), j = (py * 32 + px) * 4;
        for (let q = 0; q < 3; q++) top.d[j + q] = Math.min(255, top.d[j + q] + 18);
      }
    }
    for (const [ox, oy, rr] of [[9, 21, 3.4], [24, 8, 2.8]]) {
      for (let y = 0; y < 32; y++) for (let x = 0; x < 32; x++) {
        const d = Math.hypot(wrapDist(x, ox, 32), wrapDist(y, oy, 32)), k = Math.max(0, 1 - d / rr), j = (y * 32 + x) * 4;
        for (let q = 0; q < 3; q++) top.d[j + q] = Math.max(0, top.d[j + q] - 25 * k * k);
      }
    }
  }
  out.top = top;
  // side: horizontal planks
  out.side = wood('#7a5030', '#4a2e1a', { seed: 211, rings: 4, lineAmt: 0.75, sharp: 4, grain: 0.05, seam: 8 })();
  // metal vise plate with bolt holes
  const metalC = metal('#2b2f35', { seed: 221, mot: 0.12, grain: 0.04, brush: 0.03, wear: 0.2, scratches: 4 })();
  for (const [hx, hy] of [[6, 6], [25, 6], [6, 25], [25, 25]]) {
    for (let y = 0; y < 32; y++) for (let x = 0; x < 32; x++) {
      const d = Math.hypot(x - hx, y - hy);
      const i = (y * 32 + x) * 4;
      if (d < 1.6) { metalC.d[i] *= 0.35; metalC.d[i + 1] *= 0.35; metalC.d[i + 2] *= 0.35; }
      else if (d < 2.6) { metalC.d[i] *= 1.45; metalC.d[i + 1] *= 1.45; metalC.d[i + 2] *= 1.45; }
    }
  }
  out.metal = metalC;
  // front: wood with two drawer outlines and pulls
  const front = wood('#8a5e3a', '#55381f', { seed: 231, rings: 5, lineAmt: 0.6, sharp: 4, grain: 0.04 })();
  const edit = (x, y, k) => { const i = (y * 32 + x) * 4; front.d[i] *= k; front.d[i + 1] *= k; front.d[i + 2] *= k; };
  for (const [y0, y1] of [[2, 14], [17, 29]]) {
    for (let x = 2; x <= 29; x++) { edit(x, y0, 0.55); edit(x, y1, 0.55); }
    for (let y = y0; y <= y1; y++) { edit(2, y, 0.55); edit(29, y, 0.55); }
    // drawer bevel highlight inside the outline
    for (let x = 3; x <= 28; x++) { edit(x, y0 + 1, 1.12); }
  }
  for (const py of [7, 22]) {
    for (let x = 12; x <= 19; x++) { edit(x, py, 1.35); edit(x, py + 1, 0.6); }
  }
  out.front = front;
  return out;
}

function genModicon() {
  const N = 128;
  const sil = S.union(
    S.poly([[10, 54], [12, 53], [40, 57], [40, 68], [14, 71], [10, 70]]), // stock
    S.rrect(36, 56, 52, 64, 2),                                          // buffer tube
    S.rrect(46, 48, 84, 68, 3),                                          // receiver
    S.rrect(56, 41, 76, 50, 2),                                          // carry handle
    S.rect(104, 51, 107, 59),                                            // front sight
    S.rrect(84, 54, 108, 67, 2),                                         // handguard
    S.rect(84, 60.5, 117, 63.5),                                         // barrel
    S.rrect(116, 58, 123, 66, 1.5),                                      // flash hider
    S.poly([[62, 66], [74, 66], [68, 84], [56, 84]]),                    // pistol grip
    S.poly([[86, 67], [96, 67], [100, 88], [92, 88]]),                   // magazine
  );
  const cv = new Canvas(N, N);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    // background: dark radial gradient + vignette
    const v = clamp(Math.hypot((x + 0.5 - 64) / 80, (y + 0.5 - 60) / 70), 0, 1);
    const bg = mixC([38, 44, 52], [9, 10, 13], Math.pow(v, 1.1));
    cv.set(x, y, bg[0], bg[1], bg[2], 1);
  }
  // silhouette with supersampling, light vertical gradient
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    let cov = 0;
    for (let j = 0; j < 4; j++) for (let i = 0; i < 4; i++) {
      if (sil(x + (i + 0.5) / 4, y + (j + 0.5) / 4)) cov++;
    }
    if (cov === 0) continue;
    const t = clamp((y - 40) / 45, 0, 1);
    const col = mixC([236, 239, 243], [150, 158, 168], t);
    cv.over(x, y, col[0], col[1], col[2], cov / 16);
  }
  return cv;
}

// ---------------------------------------------------------------- contact sheet
const DIGITS = [
  '111101101101111', '010110010010111', '111001111100111', '111001111001111', '101101111001001',
  '111100111001111', '111100111101111', '111001010010010', '111101111101111', '111101111001111',
];
function drawText(c, text, x0, y0, scale, col) {
  let x = x0;
  for (const ch of text) {
    const g = DIGITS[+ch];
    if (g) {
      for (let r = 0; r < 5; r++) for (let q = 0; q < 3; q++) {
        if (g[r * 3 + q] === '1') {
          for (let sy = 0; sy < scale; sy++) for (let sx = 0; sx < scale; sx++) {
            const px = x + q * scale + sx, py = y0 + r * scale + sy;
            if (px >= 0 && py >= 0 && px < c.w && py < c.h) c.set(px, py, col[0], col[1], col[2], 1);
          }
        }
      }
    }
    x += 4 * scale;
  }
}
function buildSheet(names) {
  const cell = 256, pad = 14, cols = 6;
  const rows = Math.ceil(names.length / cols);
  const W = cols * (cell + pad) + pad, H = rows * (cell + pad) + pad;
  const sheet = new Canvas(W, H);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) sheet.set(x, y, 22, 24, 28, 1);
  names.forEach((name, idx) => {
    const m = MATS[name]();
    const ox = pad + (idx % cols) * (cell + pad), oy = pad + Math.floor(idx / cols) * (cell + pad);
    for (let y = 0; y < cell; y++) for (let x = 0; x < cell; x++) {
      // 2x2 tiling, scaled 4x: source texel is (x/4 mod 32)*... over a 64px tile
      const TT = m.w, sc = 256 / (2 * TT);
      const sx = Math.floor(x / sc) % TT, sy = Math.floor(y / sc) % TT;
      const i = (sy * TT + sx) * 4;
      const a = m.d[i + 3] / 255;
      // dark checker underlay so transparent glass is visible
      const chk = ((x >> 4) + (y >> 4)) % 2 ? 40 : 30;
      const r = m.d[i] * a + chk * (1 - a), g = m.d[i + 1] * a + chk * (1 - a), b = m.d[i + 2] * a + chk * (1 - a);
      sheet.set(ox + x, oy + y, r, g, b, 1);
    }
    // label: index number in a dark box, top-left
    const label = String(idx + 1);
    const lw = label.length * 4 * 3 + 4, lh = 5 * 3 + 6;
    for (let y = 0; y < lh; y++) for (let x = 0; x < lw; x++) sheet.set(ox + x + 2, oy + y + 2, 0, 0, 0, 1);
    drawText(sheet, label, ox + 4, oy + 5, 3, [255, 210, 80]);
  });
  return sheet;
}

// ---------------------------------------------------------------- main
function save(file, canvas) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, encodePNG(canvas.w, canvas.h, canvas.toRGBA()));
  console.log('wrote', path.relative(ROOT, file).replace(/\\/g, '/'), `${canvas.w}x${canvas.h}`);
}

function main() {
  SCALE = 2; // palette authored at 64x64
  const matDir = path.join(TEX, 'item', 'gun', 'mat');
  const names = Object.keys(MATS);
  for (const n of names) save(path.join(matDir, n + '.png'), MATS[n]());

  SCALE = 1;
  const guiDir = path.join(TEX, 'gui');
  save(path.join(guiDir, 'scope-overlay.png'), genScope());
  save(path.join(guiDir, 'hitmarker.png'), genHitmarker());
  for (const k of ['optic', 'muzzle', 'magazine', 'underbarrel', 'bayonet', 'gun', 'kit']) {
    save(path.join(guiDir, `slot-${k}.png`), genSlot(k));
  }

  const bench = genGunsmithBench();
  const benchDir = path.join(TEX, 'block', 'gunsmithbench');
  for (const k of ['top', 'side', 'metal', 'front']) save(path.join(benchDir, k + '.png'), bench[k]);

  save(ICON, genModicon());

  // contact sheet: each palette tile shown 2x2 and scaled 4x, labelled by index
  const sheetNames = names;
  SCALE = 2;
  const sheet = buildSheet(sheetNames);
  SCALE = 1;
  save(SHEET, sheet);
  console.log('\nContact sheet order:');
  sheetNames.forEach((n, i) => console.log(`  ${i + 1}. ${n}`));
}

main();
