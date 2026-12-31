#!/usr/bin/env node
'use strict';
// Camo / finish textures for the gunsmith bench (pure Node, no dependencies).
// Usage: node tools/texgen/camo.js            (also writes tools/shapepreview/out/camo-sheet.png, a contact sheet)
// Writes  textures/item/gun/camo/<finish>/mat-<material>.png   seamless 64x64 tile per replaced palette material (the pattern
//                                                               multiplied by the original material's relative brightness, so grain
//                                                               and knurling survive)
//         textures/item/gun/camo/<finish>/<gun>.png            the gun's detail atlas with the polymer / wood / paint / receiver
//                                                               regions recoloured (regions found by camo-regions.js)
// Patterns are drawn at the palette density (64 px tile = 32 shape-UV units); on gun detail atlases they are resampled per region so the
// blobs have the same world size whatever the region's texel density (camo-regions.js gives each region's uvPerU). Deterministic.

const fs = require('fs');
const path = require('path');
const { decodePng, encodePng } = require('../modelgen/lib.js');
const { FINISHES } = require('./camo-defs.js');
const { extract } = require('./camo-regions.js');

const AS = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const MAT_DIR = path.join(AS, 'textures', 'item', 'gun', 'mat');
const OUT = path.join(AS, 'textures', 'item', 'gun', 'camo');
const T = 64;
const TARGET_PX_PER_U = 2;   // palette density: the patterns are authored for 2 texels per model unit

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
    let c = n < 0.38 ? '#9a7c4e' : n < 0.62 ? '#b79b6a' : '#cbb487';   // v060-fix-rust: a darker sand (the old top tone washed out to near white in daylight)
    if (n > 0.28 && n < 0.34 && m > 0.5) c = '#7e6240';
    // v051: breakup: long brown sprayed bands (the "three-colour desert" scheme) and a few windblown dust specks, so it is not one flat tan
    const band = vnoise(x, y, 3, 14, 12);
    if (band > 0.58 && n < 0.72) c = band > 0.7 ? '#6e5234' : '#8a6c44';   // v060-fix-rust: wider, darker brown bands
    else if (hash(x, y, 14) > 0.985) c = '#e9dcb8';
    return hx(c);
  },
  arctic: (x, y) => {
    const [wx, wy] = warp(x, y, 8, 3);
    const n = fbm(wx, wy, 4, 4, 11);
    let c = n < 0.36 ? '#83909e' : n < 0.6 ? '#a6b1bd' : '#cbd3db';   // v060-fix-rust: a grey-blue mid tone carries most of the surface (was a flat white slab)
    // v051: a cooler blue-grey shadow layer in thin drifts and a little grime, so the white is not a flat sheet
    const drift = vnoise(x, y, 4, 12, 15);
    if (drift > 0.7 && n > 0.3) c = '#8795a6'; else if (hash(x, y, 16) > 0.99) c = '#7d8086';
    return hx(c);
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
    let c = n < 0.34 ? '#323d20' : n < 0.52 ? '#475930' : n < 0.66 ? '#53402c' : '#68764a';   // natural, slightly grey moss (the old light tone read as lime on pale wood)
    if (sp > 0.97) c = '#7f8c58'; else if (sp < 0.025) c = '#241e12';
    return hx(c);
  },
  rustred: (x, y, mat) => {
    const [wx, wy] = warp(x, y, 5, 5);
    const n = fbm(wx, wy, 5, 5, 31), pit = vnoise(x, y, 24, 24, 33), sp = hash(x, y, 35);
    // v051: corroded oxide, not a dye: a dark red-brown ramp (less saturated, lower value), black scale where the crust flakes, a thin lighter
    // oxide rim round each flake, and pitting
    let c = n < 0.3 ? '#2e0e08' : n < 0.5 ? '#552012' : n < 0.68 ? '#74301a' : '#8d4326';
    const flake = fbm(wx * 1.4 + 3, wy * 1.4, 7, 7, 39);
    if (flake > 0.7) c = '#1b130e'; else if (flake > 0.675) c = '#a85a32';
    if (pit > 0.82) c = '#1e0a06';
    // rare temporal shimmer: metal / polymer only (cyan flecks on wood grain read as texture corruption), a quarter as dense as before
    if (!/^wood/.test(mat || '')) {
      // temporal glint: thin cyan veins along a noise ridge plus a few bright flecks, so the finish has its own identity next to plain rust
      const ridge = Math.abs(fbm(wx * 1.3 + 7, wy * 1.3, 6, 6, 37) - 0.5);
      if (ridge < 0.0055) c = '#3fe3d4'; else if (ridge < 0.01) c = '#1f7f78';
      if (sp > 0.998) c = '#a6fff4'; else if (sp > 0.9963) c = '#2f8f86';
    }
    return hx(c);
  },
  cerakote: (x, y, mat) => {
    const n = vnoise(x, y, 32, 32, 41), g = hash(x, y, 43);
    // v060-fix-rust: graphite (value ~0.2), not near-pure black: the receiver, rails, polymer and wood had merged into one silhouette. The
    // furniture (polymer / wood) is a shade darker and warmer than the metal, so the parts stay apart.
    const soft = /^(polymer|wood|rubber)/.test(mat || '');
    let v = (soft ? 40 : 50) + n * 8 + (g - 0.5) * 3;
    // v051: ceramic coatings wear: the grey base shows through in soft patches and a few fine scuffs, otherwise it is one flat black
    const wear = fbm(x, y, 6, 6, 45);
    if (wear > 0.68) v += (wear - 0.68) * 140;
    else if (hash(x, y, 47) > 0.99) v += 32;
    return soft ? [v + 2, v + 1, v] : [v, v + 1, v + 4];
  },
  // brushed gold: long horizontal streaks in three golds with a slow sheen
  gilded: (x, y, mat) => {
    // polished gold: warm, saturated, with a wide dark-to-glint ramp and bright specular bands so it reads as metal, not sand
    const streak = vnoise(x * 0.2, y, 4, 64, 51) * 0.55 + vnoise(x * 0.5, y, 8, 32, 52) * 0.45;
    const band = vnoise(x, y, 3, 3, 53);
    const k = Math.max(0, Math.min(1, (streak * 0.65 + band * 0.35 - 0.5) * 1.7 + 0.5));
    const stops = [hx('#4f3205'), hx('#9a6a0e'), hx('#e0a41c'), hx('#ffd84a'), hx('#fff3b8')];
    const p = k * (stops.length - 1), i = Math.min(stops.length - 2, Math.floor(p)), u = p - i;
    return stops[i].map((v, c) => v + (stops[i + 1][c] - v) * u);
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
// (px, py) = pattern coordinates (default: the pixel itself); mat = palette material name
function recolor(finish, matAvg, x, y, r, g, b, mat, px = x, py = y) {
  const base = P[finish](mod(px, T), mod(py, T), mat);
  const ratio = lum(r, g, b) / matAvg;
  if (finish === 'gilded') {
    // metal value ramp: steeper curve and a wider range so edges and highlights flash, plus a brushed streak along x
    const kk = Math.pow(Math.max(0.4, Math.min(1.7, ratio)), 1.5) * 0.92;
    const brush = (hash(0, Math.floor(py), 77) - 0.5) * 16;
    return [clamp(base[0] * kk + brush), clamp(base[1] * kk + brush * 0.9), clamp(base[2] * kk + brush * 0.6)];
  }
  const k = Math.max(0.55, Math.min(/^(moss|arctic|desert)$/.test(finish) ? 1.2 : 1.5, ratio));   // v060-fix-rust: light finishes on bright steel no longer blow out to white
  const kk = Math.pow(k, 0.85);
  return [clamp(base[0] * kk), clamp(base[1] * kk), clamp(base[2] * kk)];
}

// ---------------------------------------------------------------- run
const regions = extract();
const SKIP_CAMO = new Set(['marlin39a', 'win21', 'sw27', 'model70', 'marlin336', 'thompson', 'garand', 'bar', 'lewis', 'smle', 'ppsh', 'mp40', 'mosin', 'svd', 'kar98k', 'sawnoff', 'tt33', 'mg42']);   // v06g-gunpack; 0.600 pre.1: ppsh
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
      const c = recolor(F.id, m.avg, x, y, src.data[o], src.data[o + 1], src.data[o + 2], mat);
      out[o] = c[0]; out[o + 1] = c[1]; out[o + 2] = c[2]; out[o + 3] = src.data[o + 3];
    }
    fs.writeFileSync(path.join(dir, 'mat-' + mat + '.png'), encodePng(src.w, src.h, out));
    tiles++;
    if (mat === 'polymer-black') sheetTiles.push({ id: F.id, px: out, w: src.w });
  }
  for (const [gun, regs] of Object.entries(regions)) {
    if (SKIP_CAMO.has(gun)) continue;   // v06g-gunpack: no camo finishes for the 1915+ pack (regions are only extracted for rust.js)
    const atlas = decodePng(fs.readFileSync(path.join(AS, 'textures', 'item', 'gun', gun, 'detail.png')));
    const shape = JSON.parse(fs.readFileSync(path.join(AS, 'shapes', 'item', 'gun', gun + '.json'), 'utf8'));
    const uvSize = (shape.textureSizes && shape.textureSizes.detail ? shape.textureSizes.detail[0] : shape.textureWidth) || 64;
    const scale = atlas.w / uvSize;
    const out = Buffer.from(atlas.data);
    let changed = 0;
    for (let ri = 0; ri < regs.length; ri++) {
      const r = regs[ri];
      if (!F.mats.includes(r.mat)) continue;
      if (r.size && r.size[0] < 0.5 && r.size[1] < 0.5) continue;   // tiny parts (sights, levers) keep their own colour
      const m = loadMat(r.mat);
      // same pattern size in the world on every face: sample at TARGET_PX_PER_U regardless of the region's texel density, with a per-region offset
      const pxPerU = r.uvPerU ? r.uvPerU * scale : null, sc = pxPerU ? TARGET_PX_PER_U / pxPerU : 1;
      const ox = hash(ri, 1, 91) * T, oy = hash(ri, 2, 92) * T;
      const x0 = Math.floor(r.uv[0] * scale), y0 = Math.floor(r.uv[1] * scale), x1 = Math.ceil(r.uv[2] * scale), y1 = Math.ceil(r.uv[3] * scale);
      for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) {
        const o = (y * atlas.w + x) * 4;
        if (atlas.data[o + 3] === 0) continue;
        const c = recolor(F.id, m.avg, x, y, atlas.data[o], atlas.data[o + 1], atlas.data[o + 2], r.mat, (x - x0) * sc + ox, (y - y0) * sc + oy);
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
