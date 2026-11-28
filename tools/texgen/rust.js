#!/usr/bin/env node
'use strict';
// Rust / corrosion pass for the gun textures (pure Node, no dependencies).
// Usage: node tools/texgen/rust.js
// Reads   textures/item/gun/mat/*.png and textures/item/gun/<id>/detail.png
// Writes  textures/item/gun/rust/mat/*.png and textures/item/gun/rust/<id>/detail.png
// The rusted guns/parts (tools/datagen/gen-rusted.js) point their texture overrides at these files.
// Every texture is blended with: a dull finish, orange-brown rust patches (value-noise coverage, colour modulated by the
// original luminance so edges and markings survive), dark pitting, flaking paint, and per-material patina (verdigris on
// brass/copper, grey oxide on aluminium, dry cracked rubber/leather, weathered wood). Deterministic (seeded by file name).

const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const TEX = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'textures', 'item', 'gun');

// ---------------------------------------------------------------- PNG io
const CRC = new Uint32Array(256);
for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = (c & 1) ? (0xEDB88320 ^ (c >>> 1)) : (c >>> 1); CRC[n] = c >>> 0; }
const crc32 = (b) => { let c = 0xFFFFFFFF; for (let i = 0; i < b.length; i++) c = CRC[(c ^ b[i]) & 255] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; };
function chunk(type, data) {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length, 0);
  const td = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td), 0);
  return Buffer.concat([len, td, crc]);
}
function encodePNG(w, h, px) {
  const stride = w * 4, raw = Buffer.alloc((stride + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (stride + 1)] = 0; px.copy(raw, y * (stride + 1) + 1, y * stride, (y + 1) * stride); }
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}
function decodePng(buf) {
  let p = 8, w, h, ct, bd; const idat = [];
  while (p < buf.length) {
    const len = buf.readUInt32BE(p), type = buf.toString('ascii', p + 4, p + 8), data = buf.slice(p + 8, p + 8 + len);
    if (type === 'IHDR') { w = data.readUInt32BE(0); h = data.readUInt32BE(4); bd = data[8]; ct = data[9]; }
    else if (type === 'IDAT') idat.push(data); else if (type === 'IEND') break;
    p += 12 + len;
  }
  if (bd !== 8 || ct !== 6) throw new Error('only 8-bit RGBA PNG supported');
  const raw = zlib.inflateSync(Buffer.concat(idat)), stride = w * 4, out = Buffer.alloc(w * h * 4);
  let prev = Buffer.alloc(stride);
  for (let y = 0; y < h; y++) {
    const f = raw[y * (stride + 1)], line = Buffer.from(raw.slice(y * (stride + 1) + 1, (y + 1) * (stride + 1)));
    for (let i = 0; i < stride; i++) {
      const a = i >= 4 ? line[i - 4] : 0, b = prev[i], c = i >= 4 ? prev[i - 4] : 0;
      if (f === 1) line[i] = (line[i] + a) & 255; else if (f === 2) line[i] = (line[i] + b) & 255;
      else if (f === 3) line[i] = (line[i] + ((a + b) >> 1)) & 255;
      else if (f === 4) { const pp = a + b - c, pa = Math.abs(pp - a), pb = Math.abs(pp - b), pc = Math.abs(pp - c); line[i] = (line[i] + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c)) & 255; }
    }
    line.copy(out, y * stride); prev = line;
  }
  return { w, h, data: out };
}

const REGIONS = require('./camo-regions.js').extract();

// ---------------------------------------------------------------- noise
const hash = (i, j, s) => {
  let h = Math.imul(i | 0, 374761393) ^ Math.imul(j | 0, 668265263) ^ Math.imul(s | 0, 1442695041);
  h = Math.imul(h ^ (h >>> 13), 1274126177); h ^= h >>> 16;
  return (h >>> 0) / 4294967296;
};
function vnoise(x, y, s) {
  const i = Math.floor(x), j = Math.floor(y), fx = x - i, fy = y - j;
  const u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
  const a = hash(i, j, s), b = hash(i + 1, j, s), c = hash(i, j + 1, s), d = hash(i + 1, j + 1, s);
  return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
}
const fbm = (x, y, s) => vnoise(x, y, s) * 0.5 + vnoise(x * 2, y * 2, s + 1) * 0.3 + vnoise(x * 4, y * 4, s + 2) * 0.2;
const smooth = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const lerp = (a, b, t) => a + (b - a) * t;
const mix3 = (a, b, t) => [lerp(a[0], b[0], t), lerp(a[1], b[1], t), lerp(a[2], b[2], t)];
const seedOf = (s) => { let h = 7; for (const ch of s) h = Math.imul(h ^ ch.charCodeAt(0), 16777619); return h >>> 0; };

// rust colour ramp: dark brown -> orange-brown -> bright orange (sparse)
const R_DARK = [70, 33, 16], R_MID = [138, 64, 26], R_ORG = [182, 92, 36], R_BRIGHT = [212, 126, 56];
function rustColor(t) {
  if (t < 0.5) return mix3(R_DARK, R_MID, t / 0.5);
  if (t < 0.85) return mix3(R_MID, R_ORG, (t - 0.5) / 0.35);
  return mix3(R_ORG, R_BRIGHT, (t - 0.85) / 0.15);
}

// material profiles: kind, rust bias (0..1, higher = more covered), grain scale
function profileOf(name) {
  if (name === 'detail') return { kind: 'detail', bias: 0.45 };
  if (/^(black-paint|rpg-olive|warhead-olive|orange-tip|shell-red)$/.test(name)) return { kind: 'paint', bias: 0.5 };
  if (/^polymer/.test(name)) return { kind: 'polymer', bias: 0.12 };
  if (name === 'rubber-grip') return { kind: 'rubber', bias: 0.1 };
  if (/^wood/.test(name)) return { kind: 'wood', bias: 0.2 };
  if (name === 'leather') return { kind: 'leather', bias: 0.1 };
  if (name === 'brass') return { kind: 'brass', bias: 0.4 };
  if (name === 'copper') return { kind: 'brass', bias: 0.35 };
  if (name === 'aluminum') return { kind: 'alu', bias: 0.2 };
  if (name === 'lead') return { kind: 'lead', bias: 0.2 };
  if (/^glass/.test(name)) return { kind: 'glass', bias: 0 };
  if (name === 'cardboard') return { kind: 'cardboard', bias: 0.2 };
  if (name === 'chrome') return { kind: 'metal', bias: 0.34 };
  return { kind: 'metal', bias: 0.52 };
}

// ctx (detail atlases only): { map: Int16Array(w*h) region index per pixel or -1, regs: [{ prof, sc, ox, oy, x0, y0 }] } from camo-regions.js, so
// every region is rusted according to the material it was painted from (metal rusts, polymer fades, rubber cracks, wood greys) and the
// noise lattice is scaled by the region's texel density (patches are the same world size on a 12 px/u pistol decal and a 2 px/u rifle face).
// v051: coverage is normalised. The rust threshold is no longer a fixed noise cut (which left a receiver panel clean and a barrel eaten
// depending on where the noise lobes fell, and the heavy-metal guns far more orange than the polymer ones); every region of a rusting kind
// (metal / detail / paint / brass) is thresholded at the quantile of its own noise that gives a target coverage, and the target of a whole
// atlas rises when little of the gun is metal (SCAR-H, SPAS-12, RPG-7 are mostly polymer and wood, which weather but do not rust).
const RUSTING = /^(metal|detail|paint|brass)$/;
function targetCover(P, metalFrac) {
  const base = P.kind === 'paint' ? 0.5 : P.kind === 'brass' ? 0.45 : 0.55;
  return Math.min(0.78, base + 0.2 * (1 - smooth(0.12, 0.5, metalFrac)));
}
function rustify(img, name, seedName, ctx) {
  const { w, h, data } = img;
  const out = Buffer.from(data);
  const P0 = profileOf(name), S = seedOf(seedName || name);
  // pass 1: the rust noise of every pixel, grouped by region (or the whole image), and the metal share of the atlas
  const tArr = new Float32Array(w * h), groups = new Map();
  let opaque = 0, metalPx = 0;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const o = (y * w + x) * 4; if (data[o + 3] === 0) continue;
    const ri = ctx ? ctx.map[y * w + x] : -1, rg = ri >= 0 ? ctx.regs[ri] : null, P = rg ? rg.prof : P0;
    const nx = rg ? (x - rg.x0) * rg.sc + rg.ox : x, ny = rg ? (y - rg.y0) * rg.sc + rg.oy : y;
    const t = fbm(nx / 9, ny / 9, S) * 0.62 + fbm(nx / 4.5, ny / 4.5, S + 7) * 0.28 + vnoise(nx / 1.6, ny / 1.6, S + 13) * 0.10;
    tArr[y * w + x] = t; opaque++;
    if (RUSTING.test(P.kind)) { metalPx++; if (!groups.has(ri)) groups.set(ri, []); groups.get(ri).push(t); }
  }
  const metalFrac = ctx ? metalPx / Math.max(1, opaque) : 0.5;
  const thOf = new Map();
  for (const [ri, arr] of groups) {
    const P = ri >= 0 ? ctx.regs[ri].prof : P0;
    arr.sort((a, b) => a - b);
    thOf.set(ri, arr[Math.min(arr.length - 1, Math.floor(arr.length * (1 - targetCover(P, metalFrac))))]);
  }
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const o = (y * w + x) * 4, a = data[o + 3];
      if (a === 0) continue;
      const ri = ctx ? ctx.map[y * w + x] : -1, rg = ri >= 0 ? ctx.regs[ri] : null;
      const P = rg ? rg.prof : P0;
      const nx = rg ? (x - rg.x0) * rg.sc + rg.ox : x, ny = rg ? (y - rg.y0) * rg.sc + rg.oy : y;
      const base = [data[o], data[o + 1], data[o + 2]];
      const lum = (0.3 * base[0] + 0.59 * base[1] + 0.11 * base[2]) / 255;
      const big = fbm(nx / 9, ny / 9, S), mid = fbm(nx / 4.5, ny / 4.5, S + 7), fine = vnoise(nx / 1.6, ny / 1.6, S + 13);
      const hh = hash(x, y, S + 31);
      const t = big * 0.62 + mid * 0.28 + fine * 0.10;
      const th = thOf.has(ri) ? thOf.get(ri) : 1 - P.bias;
      const cover = smooth(th - 0.08, th + 0.08, t);
      const tone = Math.min(1, Math.max(0, mid * 0.6 + fine * 0.5 + (hh - 0.5) * 0.35));
      const rc = rustColor(tone);
      const lm = 0.62 + 0.75 * Math.min(0.75, lum);   // original shading survives under the rust
      const rust = [rc[0] * lm, rc[1] * lm, rc[2] * lm];
      const grey = (v) => [v, v * 0.97, v * 0.93];
      let col = base;

      switch (P.kind) {
        case 'metal':
        case 'detail': {
          const dull = mix3(base, grey(lum * 255 * 0.8 + 18), 0.35);
          col = mix3(dull, rust, cover * (P.kind === 'detail' ? 0.8 : 0.92));
          // dark pitting inside and next to the rust
          if (cover > 0.25 && hh > 0.94) col = mix3(col, [34, 20, 14], 0.85);
          else if (cover > 0.6 && hh < 0.04) col = mix3(col, R_BRIGHT, 0.55);
          // faint scratches / dried grime
          if (cover < 0.2 && fine > 0.7) col = mix3(col, [90, 70, 55], 0.25);
          break;
        }
        case 'paint': {
          // faded chalky paint, flaking away to bare rusty metal
          const flakeN = fbm(nx / 3.2, ny / 3.2, S + 21) * 0.6 + big * 0.4;
          const flake = smooth(0.5, 0.58, flakeN + (cover - 0.5) * 0.35);
          const faded = mix3(base, grey(Math.min(255, lum * 255 * 1.05 + 50)), 0.3);
          const withDirt = mix3(faded, [74, 58, 44], smooth(0.55, 0.8, mid) * 0.35);
          col = mix3(withDirt, rust, flake * 0.95);
          if (flake > 0.3 && hh > 0.93) col = mix3(col, [34, 20, 14], 0.8);
          break;
        }
        case 'polymer': {
          // sun-faded, chalky, grimy plastic
          // (+15 % luminance, -40 % saturation, grime, light scuffs; never orange: the rust stays on the metal)
          const l255 = lum * 255, sat = mix3([l255, l255, l255], base, 0.6);
          const faded = sat.map((v) => Math.min(255, v * 1.15 + 14));
          col = mix3(faded, [92, 84, 72], smooth(0.5, 0.75, big) * 0.3);
          col = mix3(col, [102, 66, 42], smooth(0.55, 0.8, t) * 0.22);   // v051: rust-brown runoff stains from the steel next to it (a tint, never an orange crust)
          if (fine > 0.74 && hh > 0.3) col = mix3(col, [Math.min(255, l255 * 1.5 + 50), Math.min(255, l255 * 1.5 + 48), Math.min(255, l255 * 1.5 + 44)], 0.35);   // scuffs
          break;
        }
        case 'rubber': {
          const dry = mix3(base, [78, 74, 68], 0.5);
          col = mix3(dry, [40, 38, 34], smooth(0.62, 0.7, fine) * 0.7);   // cracks
          break;
        }
        case 'wood': {
          // v051: dried-out brown wood, not the old ghost grey-beige (a 0.75 grey mix lifted by +34 turned every dark stock into pale ash):
          // half of the walnut stays, the sheen goes, grey silvering shows in the streaks and the dark stains are a real rot
          const weathered = mix3(base, grey(lum * 255 * 0.82 + 12), 0.5);
          col = mix3(weathered, [48, 40, 32], smooth(0.5, 0.8, big) * 0.5);    // dark stains / rot
          col = mix3(col, [128, 118, 100], smooth(0.62, 0.8, fine) * 0.22);     // silvered open grain
          col = mix3(col, [88, 96, 78], smooth(0.72, 0.85, mid) * 0.2);         // mildew
          break;   // weathering only, no orange
        }
        case 'leather': {
          col = mix3(base, [66, 50, 38], 0.4);
          col = mix3(col, [30, 24, 18], smooth(0.62, 0.7, fine) * 0.6);          // cracks
          col = mix3(col, [86, 100, 80], smooth(0.7, 0.85, big) * 0.2);
          break;
        }
        case 'brass': {
          // verdigris patina on a dull dark base
          const dark = mix3(base, [74, 56, 30], 0.5);
          const green = [70, 130, 104], greenDk = [46, 92, 76];
          const g = smooth(1 - P.bias - 0.08, 1 - P.bias + 0.1, t);
          col = mix3(dark, mix3(greenDk, green, tone), g * 0.85);
          col = mix3(col, rust, cover * 0.2);
          if (g > 0.3 && hh > 0.95) col = mix3(col, [30, 22, 16], 0.7);
          break;
        }
        case 'alu': {
          const oxide = mix3(base, [150, 148, 140], 0.5);
          col = mix3(oxide, [196, 194, 186], smooth(0.6, 0.8, big) * 0.5);     // white powdery corrosion
          if (hh > 0.93) col = mix3(col, [60, 58, 54], 0.7);                   // pits
          col = mix3(col, rust, cover * 0.25);
          break;
        }
        case 'lead': {
          col = mix3(base, [120, 124, 120], 0.5);
          col = mix3(col, [176, 178, 170], smooth(0.6, 0.8, big) * 0.4);
          break;
        }
        case 'glass': {
          col = mix3(base, [74, 72, 60], 0.55);
          col = mix3(col, [40, 36, 28], smooth(0.55, 0.8, big) * 0.5);        // grime
          break;
        }
        case 'cardboard': {
          col = mix3(base, [96, 82, 62], 0.5);
          col = mix3(col, [50, 40, 30], smooth(0.55, 0.8, big) * 0.5);
          break;
        }
        default: break;
      }
      out[o] = Math.max(0, Math.min(255, Math.round(col[0])));
      out[o + 1] = Math.max(0, Math.min(255, Math.round(col[1])));
      out[o + 2] = Math.max(0, Math.min(255, Math.round(col[2])));
    }
  }
  return { w, h, data: out };
}

function regionCtx(gun, img) {
  const regs0 = REGIONS[gun];
  if (!regs0) return null;
  let uvSize = img.w;
  try { const shape = JSON.parse(fs.readFileSync(path.join(TEX, '..', '..', '..', 'shapes', 'item', 'gun', gun + '.json'), 'utf8')); uvSize = (shape.textureSizes && shape.textureSizes.detail ? shape.textureSizes.detail[0] : shape.textureWidth) || 64; } catch (e) { return null; }
  const scale = img.w / uvSize, map = new Int16Array(img.w * img.h).fill(-1), regs = [];
  regs0.forEach((r, i) => {
    const x0 = Math.floor(r.uv[0] * scale), y0 = Math.floor(r.uv[1] * scale), x1 = Math.ceil(r.uv[2] * scale), y1 = Math.ceil(r.uv[3] * scale);
    const base = profileOf(r.mat), prof = base.kind === 'metal' ? { kind: 'detail', bias: 0.45 } : base;
    const pxPerU = r.uvPerU ? r.uvPerU * scale : null;
    regs.push({ prof, sc: pxPerU ? 2 / pxPerU : 1, ox: hash(i, 3, 93) * 64, oy: hash(i, 4, 94) * 64, x0, y0 });
    for (let y = y0; y < y1 && y < img.h; y++) for (let x = x0; x < x1 && x < img.w; x++) map[y * img.w + x] = regs.length - 1;
  });
  return { map, regs };
}

function main() {
  let n = 0;
  const jobs = [];
  for (const f of fs.readdirSync(path.join(TEX, 'mat'))) if (f.endsWith('.png')) jobs.push({ src: path.join(TEX, 'mat', f), dst: path.join(TEX, 'rust', 'mat', f), name: f.replace(/\.png$/, '') });
  for (const d of fs.readdirSync(TEX, { withFileTypes: true })) {
    if (!d.isDirectory() || d.name === 'mat' || d.name === 'rust') continue;
    const det = path.join(TEX, d.name, 'detail.png');
    if (fs.existsSync(det)) jobs.push({ src: det, dst: path.join(TEX, 'rust', d.name, 'detail.png'), name: 'detail', seed: d.name + '/detail', gun: d.name });
  }
  for (const j of jobs) {
    const img = decodePng(fs.readFileSync(j.src));
    const res = rustify(img, j.name, j.seed, j.gun ? regionCtx(j.gun, img) : null);
    fs.mkdirSync(path.dirname(j.dst), { recursive: true });
    fs.writeFileSync(j.dst, encodePNG(res.w, res.h, res.data));
    n++;
  }
  console.log('rust textures written:', n);
}
main();
