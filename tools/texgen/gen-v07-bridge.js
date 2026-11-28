#!/usr/bin/env node
'use strict';
// v07-bridge: textures of the corroded rounds (pure Node, no dependencies). Run AFTER texgen-misc and ammo-types (it reads their output).
//   Reads   textures/item/ammo/{case,jacket,lead,shell,shellbase,shellcrimp}.png, textures/item/gun/mat/{steel-worn,orange-tip}.png
//   Writes  textures/item/ammo/corroded/<same name>.png   (+ rust-tip.png, steel-rust.png for the two gun-mat tips)
// Each source keeps its luminance grain (so edges and the shell crimp survive) and is dulled, tinted and blotched: brass and copper go
// dark with verdigris and rust spots, lead gets chalky white oxide, the plastic hull fades and stains. Deterministic (seeded by file name).
// Usage: node tools/texgen/gen-v07-bridge.js
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const TEX = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'textures', 'item');
const OUT = path.join(TEX, 'ammo', 'corroded');

const CRC = new Uint32Array(256);
for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = (c & 1) ? (0xEDB88320 ^ (c >>> 1)) : (c >>> 1); CRC[n] = c >>> 0; }
const crc32 = (b) => { let c = 0xFFFFFFFF; for (let i = 0; i < b.length; i++) c = CRC[(c ^ b[i]) & 255] ^ (c >>> 8); return (c ^ 0xFFFFFFFF) >>> 0; };
function chunk(type, data) {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length, 0);
  const td = Buffer.concat([Buffer.from(type, 'ascii'), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td), 0);
  return Buffer.concat([len, td, crc]);
}
function encode(w, h, px) {
  const stride = w * 4, raw = Buffer.alloc((stride + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (stride + 1)] = 0; px.copy(raw, y * (stride + 1) + 1, y * stride, (y + 1) * stride); }
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}
function decode(buf) {
  let off = 8, w = 0, h = 0; const idat = [];
  while (off < buf.length) {
    const len = buf.readUInt32BE(off), type = buf.toString('ascii', off + 4, off + 8), data = buf.subarray(off + 8, off + 8 + len);
    if (type === 'IHDR') { w = data.readUInt32BE(0); h = data.readUInt32BE(4); if (data[8] !== 8 || data[9] !== 6 || data[12] !== 0) throw new Error('unsupported PNG'); }
    else if (type === 'IDAT') idat.push(data);
    off += 12 + len;
  }
  const raw = zlib.inflateSync(Buffer.concat(idat)), stride = w * 4, px = Buffer.alloc(stride * h);
  for (let y = 0; y < h; y++) {
    const f = raw[y * (stride + 1)];
    for (let x = 0; x < stride; x++) {
      const v = raw[y * (stride + 1) + 1 + x];
      const a = x >= 4 ? px[y * stride + x - 4] : 0, b = y > 0 ? px[(y - 1) * stride + x] : 0, c = x >= 4 && y > 0 ? px[(y - 1) * stride + x - 4] : 0;
      let r = v;
      if (f === 1) r = v + a; else if (f === 2) r = v + b; else if (f === 3) r = v + ((a + b) >> 1);
      else if (f === 4) { const p = a + b - c, pa = Math.abs(p - a), pb = Math.abs(p - b), pc = Math.abs(p - c); r = v + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c); }
      px[y * stride + x] = r & 255;
    }
  }
  return { w, h, px };
}

// ---- deterministic value noise (tileable over the texture, so the texture wraps without a seam)
function hash(x, y, seed) { let h = (x * 374761393 + y * 668265263 + seed * 2147483647) | 0; h = Math.imul(h ^ (h >>> 13), 1274126177); return ((h ^ (h >>> 16)) >>> 0) / 4294967296; }
function vnoise(u, v, cells, seed) {
  const x = u * cells, y = v * cells, x0 = Math.floor(x), y0 = Math.floor(y), fx = x - x0, fy = y - y0;
  const sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
  const g = (i, j) => hash(((x0 + i) % cells + cells) % cells, ((y0 + j) % cells + cells) % cells, seed);
  return (g(0, 0) * (1 - sx) + g(1, 0) * sx) * (1 - sy) + (g(0, 1) * (1 - sx) + g(1, 1) * sx) * sy;
}
const fbm = (u, v, seed) => 0.55 * vnoise(u, v, 4, seed) + 0.3 * vnoise(u, v, 8, seed + 1) + 0.15 * vnoise(u, v, 16, seed + 2);
const hex = (h) => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];
const mix = (a, b, t) => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
const seedOf = (s) => { let h = 7; for (const c of s) h = (h * 31 + c.charCodeAt(0)) | 0; return h; };

// kind: base colour the grain is recoloured to, the two corrosion colours and how much of the surface they cover
const KINDS = {
  brass:  { base: '#6e6238', a: '#4d7d68', b: '#6b3c20', covA: 0.38, covB: 0.30 },   // dark tarnished brass, verdigris + rust
  copper: { base: '#7a5a3c', a: '#4f8a6d', b: '#5e3320', covA: 0.45, covB: 0.28 },   // jacket: copper goes green
  lead:   { base: '#7d7f7c', a: '#c9c8bf', b: '#5a5c5a', covA: 0.45, covB: 0.20 },   // lead oxide: chalky white blooms
  hull:   { base: '#8a4f44', a: '#b9a98a', b: '#4a3a34', covA: 0.30, covB: 0.30 },   // faded, water-stained plastic hull
  steel:  { base: '#6d3a22', a: '#8c5a33', b: '#3d2415', covA: 0.40, covB: 0.35 },   // steel and painted tips: orange rust
};
const JOBS = [
  ['ammo/case', 'case', 'brass'], ['ammo/jacket', 'jacket', 'copper'], ['ammo/lead', 'lead', 'lead'], ['ammo/shell', 'shell', 'hull'],
  ['ammo/shellbase', 'shellbase', 'brass'], ['ammo/shellcrimp', 'shellcrimp', 'hull'],
  ['gun/mat/orange-tip', 'rust-tip', 'steel'], ['gun/mat/steel-worn', 'steel-rust', 'steel'],
];

function corrode(src, kind, name) {
  const k = KINDS[kind], seed = seedOf(name), base = hex(k.base), ca = hex(k.a), cb = hex(k.b);
  const out = Buffer.alloc(src.px.length);
  let mean = 0, n = 0;
  for (let i = 0; i < src.px.length; i += 4) if (src.px[i + 3] > 0) { mean += 0.3 * src.px[i] + 0.59 * src.px[i + 1] + 0.11 * src.px[i + 2]; n++; }
  mean = n ? mean / n : 128;
  for (let y = 0; y < src.h; y++) for (let x = 0; x < src.w; x++) {
    const i = (y * src.w + x) * 4, u = x / src.w, v = y / src.h;
    const l = (0.3 * src.px[i] + 0.59 * src.px[i + 1] + 0.11 * src.px[i + 2]) / mean;
    const grain = Math.max(0.6, Math.min(1.35, Math.pow(l, 0.7)));
    let c = base.map((q) => q * grain);
    const nA = fbm(u, v, seed), nB = fbm(u, v, seed + 17);
    const tA = Math.max(0, Math.min(1, (nA - (1 - k.covA)) * 7)), tB = Math.max(0, Math.min(1, (nB - (1 - k.covB)) * 7));
    c = mix(c, ca.map((q) => q * (0.8 + 0.4 * grain * 0.5)), tA * 0.85);
    c = mix(c, cb.map((q) => q * (0.7 + 0.3 * grain)), tB * 0.8);
    const pit = hash(x, y, seed + 5) < 0.05 ? 0.55 : 1;   // pitting
    out[i] = Math.max(0, Math.min(255, Math.round(c[0] * pit)));
    out[i + 1] = Math.max(0, Math.min(255, Math.round(c[1] * pit)));
    out[i + 2] = Math.max(0, Math.min(255, Math.round(c[2] * pit)));
    out[i + 3] = src.px[i + 3];
  }
  return { w: src.w, h: src.h, px: out };
}

fs.mkdirSync(OUT, { recursive: true });
for (const [from, to, kind] of JOBS) {
  const t = corrode(decode(fs.readFileSync(path.join(TEX, from + '.png'))), kind, to);
  fs.writeFileSync(path.join(OUT, to + '.png'), encode(t.w, t.h, t.px));
  console.log('wrote item/ammo/corroded/' + to + '.png');
}
