#!/usr/bin/env node
'use strict';
// Camo / finish textures for the gunsmith bench (pure Node, no dependencies).
// Usage: node tools/texgen/camo.js            (also writes tools/shapepreview/out/camo-sheet.png, a contact sheet)
// Writes  textures/item/gun/camo/<finish>/mat-<material>.png   seamless 64x64 tile per replaced palette material (the pattern
//                                                               multiplied by the original material's relative brightness, so grain
//                                                               and knurling survive)
//         textures/item/gun/camo/<finish>/<gun>.png            the gun's detail atlas with the polymer / wood / paint / receiver
//                                                               regions recoloured (regions found by camo-regions.js)
// Patterns are drawn at the palette density (64 px tile = 32 shape-UV units). Deterministic.

const fs = require('fs');
const path = require('path');
const { decodePng, encodePng } = require('../modelgen/lib.js');
const { FINISHES } = require('./camo-defs.js');
const { extract } = require('./camo-regions.js');

const AS = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const MAT_DIR = path.join(AS, 'textures', 'item', 'gun', 'mat');
const OUT = path.join(AS, 'textures', 'item', 'gun', 'camo');
const T = 64;

// ---------------------------------------------------------------- periodic noise (seamless on the 64 px torus)
const hash = (i, j, s) => {
  let h = Math.imul(i | 0, 374761393) ^ Math.imul(j | 0, 668265263) ^ Math.imul(s | 0, 1442695041);
  h = Math.imul(h ^ (h >>> 13), 1274126177); h ^= h >>> 16;
  return (h >>> 0) / 4294967296;
};
const mod = (a, n) => ((a % n) + n) % n;
function vnoise(x, y, px, py, s) { // x,y in 0..T ; px,py = lattice cells per tile
  const gx = x / T * px, gy = y / T * py;
  const i = Math.floor(gx), j = Math.floor(gy), fx = gx - i, fy = gy - j;
  const u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
  const a = hash(mod(i, px), mod(j, py), s), b = hash(mod(i + 1, px), mod(j, py), s), c = hash(mod(i, px), mod(j + 1, py), s), d = hash(mod(i + 1, px), mod(j + 1, py), s);
  return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
}
const fbm = (x, y, px, py, s) => vnoise(x, y, px, py, s) * 0.55 + vnoise(x, y, px * 2, py * 2, s + 1) * 0.3 + vnoise(x, y, px * 4, py * 4, s + 2) * 0.15;
const warp = (x, y, amt, s) => [x + (vnoise(x, y, 4, 4, s + 40) - 0.5) * amt, y + (vnoise(x, y, 4, 4, s + 41) - 0.5) * amt];
const hx = (s) => [parseInt(s.slice(1, 3), 16), parseInt(s.slice(3, 5), 16), parseInt(s.slice(5, 7), 16)];
const clamp = (v) => Math.max(0, Math.min(255, v));

// ---------------------------------------------------------------- patterns: (x, y) -> [r,g,b]
const P = {
  // organic brush blotches: four colours from two stretched, domain-warped noise layers, plus a few dark flecks
  woodland: (x, y) => {
    const [wx, wy] = warp(x, y, 7, 1);
    const n = fbm(wx, wy, 4, 6, 3), m = fbm(wx + 11, wy * 1.2 + 5, 3, 5, 9);
    let c;
    if (n < 0.33) c = '#2b3321'; else if (n < 0.48) c = '#55662f'; else if (n < 0.62) c = '#6d5a35'; else c = '#9a8a5e';
    if (m > 0.66 && n > 0.4 && n < 0.58) c = '#2b3321';
    return hx(c);
  },
  desert: (x, y) => {
    const [wx, wy] = warp(x, y, 6, 2);
    const n = fbm(wx, wy, 3, 4, 5), m = vnoise(x, y, 16, 16, 7);
    let c = n < 0.38 ? '#a98a58' : n < 0.62 ? '#c9ae7c' : '#dcc99e';
    if (n > 0.28 && n < 0.34 && m > 0.5) c = '#7e6240';
    return hx(c);
  },
  arctic: (x, y) => {
    const [wx, wy] = warp(x, y, 8, 3);
    const n = fbm(wx, wy, 4, 4, 11);
    return hx(n < 0.36 ? '#98a3ae' : n < 0.55 ? '#c4ccd4' : '#e9eef2');
  },
  // digital: 4x4 pixel cells, noise thresholded onto a grey ramp
  urban: (x, y) => {
    const cx = Math.floor(x / 4) * 4, cy = Math.floor(y / 4) * 4;
    const big = vnoise(Math.floor(x / 8) * 8, Math.floor(y / 8) * 8, 8, 8, 13);
    const n = vnoise(cx, cy, 16, 16, 17) * 0.6 + big * 0.4;
    return hx(n < 0.3 ? '#2f3236' : n < 0.5 ? '#5b5f64' : n < 0.7 ? '#84888c' : '#b4b7b9');
  },
  moss: (x, y) => {
    const [wx, wy] = warp(x, y, 6, 4);
    const n = fbm(wx, wy, 5, 5, 21), sp = hash(x, y, 5);
    let c = n < 0.34 ? '#3d4a24' : n < 0.52 ? '#56703a' : n < 0.66 ? '#5b4630' : '#82954f';
    if (sp > 0.97) c = '#a9b86a'; else if (sp < 0.025) c = '#2a2214';
    return hx(c);
  },
  rustred: (x, y) => {
    const [wx, wy] = warp(x, y, 5, 5);
    const n = fbm(wx, wy, 5, 5, 31), pit = vnoise(x, y, 24, 24, 33), sp = hash(x, y, 35);
    let c = n < 0.3 ? '#43190c' : n < 0.5 ? '#7a3418' : n < 0.68 ? '#9d4a1f' : '#c0662a';
    if (pit > 0.82) c = '#2c1109';
    if (sp > 0.992) c = '#5fe0d0'; else if (sp > 0.985) c = '#2f8f86';   // rare temporal shimmer
    return hx(c);
  },
  cerakote: (x, y) => {
    const n = vnoise(x, y, 32, 32, 41), g = hash(x, y, 43);
    const v = 26 + n * 7 + (g - 0.5) * 3;
    return [v, v + 0.5, v + 2];
  },
  // brushed gold: long horizontal streaks in three golds with a slow sheen
  gilded: (x, y) => {
    const streak = vnoise(x * 0.25, y, 4, 64, 51) * 0.6 + vnoise(x * 0.5, y, 8, 32, 52) * 0.4;
    const sheen = vnoise(x, y, 2, 2, 53);
    const k = streak * 0.7 + sheen * 0.3;
    const lo = hx('#9a7421'), mid = hx('#d4a93a'), hi = hx('#f3d97a');
    const t = Math.max(0, Math.min(1, k));
    const a = t < 0.5 ? lo : mid, b = t < 0.5 ? mid : hi, u = t < 0.5 ? t / 0.5 : (t - 0.5) / 0.5;
    return [a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u, a[2] + (b[2] - a[2]) * u];
  },
};

// ---------------------------------------------------------------- material helpers
const lum = (r, g, b) => 0.299 * r + 0.587 * g + 0.114 * b;
const matCache = {};
function loadMat(name) {
  if (matCache[name]) return matCache[name];
  const png = decodePng(fs.readFileSync(path.join(MAT_DIR, name + '.png')));
  let s = 0, n = 0;
  for (let i = 0; i < png.data.length; i += 4) if (png.data[i + 3] > 0) { s += lum(png.data[i], png.data[i + 1], png.data[i + 2]); n++; }
  return (matCache[name] = { png, avg: Math.max(1, s / Math.max(1, n)) });
}
// pattern colour modulated by how much brighter/darker the original pixel is than its material's mean
function recolor(finish, matAvg, x, y, r, g, b) {
  const base = P[finish](mod(x, T), mod(y, T));
  const k = Math.max(0.55, Math.min(1.5, lum(r, g, b) / matAvg));
  const kk = Math.pow(k, 0.85);
  return [clamp(base[0] * kk), clamp(base[1] * kk), clamp(base[2] * kk)];
}

// ---------------------------------------------------------------- run
const regions = extract();
fs.mkdirSync(OUT, { recursive: true });
let tiles = 0, atlases = 0;
const sheetTiles = [];
for (const F of FINISHES) {
  const dir = path.join(OUT, F.id);
  fs.mkdirSync(dir, { recursive: true });
  for (const mat of F.mats) {
    const m = loadMat(mat), src = m.png, out = Buffer.alloc(src.w * src.h * 4);
    for (let y = 0; y < src.h; y++) for (let x = 0; x < src.w; x++) {
      const o = (y * src.w + x) * 4;
      const c = recolor(F.id, m.avg, x, y, src.data[o], src.data[o + 1], src.data[o + 2]);
      out[o] = c[0]; out[o + 1] = c[1]; out[o + 2] = c[2]; out[o + 3] = src.data[o + 3];
    }
    fs.writeFileSync(path.join(dir, 'mat-' + mat + '.png'), encodePng(src.w, src.h, out));
    tiles++;
    if (mat === 'polymer-black') sheetTiles.push({ id: F.id, px: out, w: src.w });
  }
  for (const [gun, regs] of Object.entries(regions)) {
    const atlas = decodePng(fs.readFileSync(path.join(AS, 'textures', 'item', 'gun', gun, 'detail.png')));
    const shape = JSON.parse(fs.readFileSync(path.join(AS, 'shapes', 'item', 'gun', gun + '.json'), 'utf8'));
    const uvSize = (shape.textureSizes && shape.textureSizes.detail ? shape.textureSizes.detail[0] : shape.textureWidth) || 64;
    const scale = atlas.w / uvSize;
    const out = Buffer.from(atlas.data);
    let changed = 0;
    for (const r of regs) {
      if (!F.mats.includes(r.mat)) continue;
      const m = loadMat(r.mat);
      const x0 = Math.floor(r.uv[0] * scale), y0 = Math.floor(r.uv[1] * scale), x1 = Math.ceil(r.uv[2] * scale), y1 = Math.ceil(r.uv[3] * scale);
      for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) {
        const o = (y * atlas.w + x) * 4;
        if (atlas.data[o + 3] === 0) continue;
        const c = recolor(F.id, m.avg, x, y, atlas.data[o], atlas.data[o + 1], atlas.data[o + 2]);
        out[o] = c[0]; out[o + 1] = c[1]; out[o + 2] = c[2];
        changed++;
      }
    }
    const f = path.join(dir, gun + '.png');
    if (changed > 0) { fs.writeFileSync(f, encodePng(atlas.w, atlas.h, out)); atlases++; } else if (fs.existsSync(f)) fs.unlinkSync(f);
  }
}
console.log('camo textures: ' + tiles + ' material tiles, ' + atlases + ' gun detail atlases (' + FINISHES.length + ' finishes)');

// ---------------------------------------------------------------- contact sheet: each finish tiled 2x2 at 3x
{
  const S = 3, cell = T * 2 * S, pad = 6, cols = 4, rows = Math.ceil(sheetTiles.length / cols);
  const W = cols * (cell + pad) + pad, H = rows * (cell + pad) + pad;
  const img = Buffer.alloc(W * H * 4, 40);
  for (let i = 3; i < img.length; i += 4) img[i] = 255;
  sheetTiles.forEach((t, idx) => {
    const ox = pad + (idx % cols) * (cell + pad), oy = pad + Math.floor(idx / cols) * (cell + pad);
    for (let y = 0; y < cell; y++) for (let x = 0; x < cell; x++) {
      const sx = Math.floor(x / S) % t.w, sy = Math.floor(y / S) % t.w, so = (sy * t.w + sx) * 4, d = ((oy + y) * W + ox + x) * 4;
      img[d] = t.px[so]; img[d + 1] = t.px[so + 1]; img[d + 2] = t.px[so + 2]; img[d + 3] = 255;
    }
  });
  const sheetDir = path.resolve(__dirname, '..', 'shapepreview', 'out');
  fs.mkdirSync(sheetDir, { recursive: true });
  fs.writeFileSync(path.join(sheetDir, 'camo-sheet.png'), encodePng(W, H, img));
  console.log('contact sheet: tools/shapepreview/out/camo-sheet.png (' + sheetTiles.map((t) => t.id).join(', ') + ')');
}
