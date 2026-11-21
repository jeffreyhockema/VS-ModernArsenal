// Shared helpers for the gore asset generators (pure Node, deterministic, no dependencies).
'use strict';
const fs = require('fs'), path = require('path'), zlib = require('zlib');

const REPO = path.resolve(__dirname, '..', '..');
const ASSETS = path.join(REPO, 'ModernArsenal', 'assets', 'modernarsenal');
const DOCS = path.join(REPO, 'docs');

// ---- PNG ----
const CRC = (() => { const t = new Uint32Array(256); for (let n = 0; n < 256; n++) { let c = n; for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1; t[n] = c >>> 0; } return t; })();
function crc32(b) { let c = 0xffffffff; for (let i = 0; i < b.length; i++) c = CRC[(c ^ b[i]) & 255] ^ (c >>> 8); return (c ^ 0xffffffff) >>> 0; }
function encodePng(w, h, rgba) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (w * 4 + 1)] = 0; rgba.copy(raw, y * (w * 4 + 1) + 1, y * w * 4, (y + 1) * w * 4); }
  const chunk = (t, d) => { const l = Buffer.alloc(4); l.writeUInt32BE(d.length); const td = Buffer.concat([Buffer.from(t), d]); const c = Buffer.alloc(4); c.writeUInt32BE(crc32(td)); return Buffer.concat([l, td, c]); };
  const ih = Buffer.alloc(13); ih.writeUInt32BE(w, 0); ih.writeUInt32BE(h, 4); ih[8] = 8; ih[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ih), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]);
}

// ---- math ----
const clamp = (v, a = 0, b = 1) => v < a ? a : v > b ? b : v;
const smooth = (e0, e1, x) => { const t = clamp((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t); };
const mix = (a, b, t) => a + (b - a) * t;
const mixc = (a, b, t) => [mix(a[0], b[0], t), mix(a[1], b[1], t), mix(a[2], b[2], t)];
function rng(seed) { let s = (seed >>> 0) || 1; return () => { s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; }; }
function hash2(x, y, seed) { let h = (Math.imul(x, 374761393) + Math.imul(y, 668265263) + Math.imul(seed, 1442695041)) | 0; h = Math.imul(h ^ (h >>> 13), 1274126177); h ^= h >>> 16; return (h >>> 0) / 4294967296; }
function noiser(seed) {
  const n2 = (x, y) => {
    const xi = Math.floor(x), yi = Math.floor(y), xf = x - xi, yf = y - yi, u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
    const a = hash2(xi, yi, seed), b = hash2(xi + 1, yi, seed), c = hash2(xi, yi + 1, seed), d = hash2(xi + 1, yi + 1, seed);
    return mix(mix(a, b, u), mix(c, d, u), v);
  };
  const fbm = (x, y, oct = 4) => { let s = 0, a = 0.5, f = 1, n = 0; for (let i = 0; i < oct; i++) { s += a * n2(x * f, y * f); n += a; a *= 0.5; f *= 2; } return s / n; };
  return { n2, fbm };
}

// ---- image: float RGBA, rgb 0..255, a 0..1 (straight alpha) ----
class Img {
  constructor(w, h) { this.w = w; this.h = h; this.d = new Float32Array(w * h * 4); }
  /** fn(x, y) -> [r, g, b, a] or null */
  static paint(w, h, fn) {
    const im = new Img(w, h);
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const c = fn(x, y); if (!c) continue; const o = (y * w + x) * 4; im.d[o] = c[0]; im.d[o + 1] = c[1]; im.d[o + 2] = c[2]; im.d[o + 3] = c[3] === undefined ? 1 : c[3]; }
    return im;
  }
  over(x, y, c) { // composite colour c = [r,g,b,a] over pixel
    if (x < 0 || y < 0 || x >= this.w || y >= this.h) return;
    const o = (y * this.w + x) * 4, d = this.d, sa = c[3], da = d[o + 3], oa = sa + da * (1 - sa);
    if (oa <= 0) return;
    d[o] = (c[0] * sa + d[o] * da * (1 - sa)) / oa; d[o + 1] = (c[1] * sa + d[o + 1] * da * (1 - sa)) / oa; d[o + 2] = (c[2] * sa + d[o + 2] * da * (1 - sa)) / oa; d[o + 3] = oa;
  }
  /** Fills the RGB of (almost) transparent pixels with the nearest opaque colour so mip-maps / bilinear filtering never bleed black or white halos. */
  bleed(passes = 6) {
    const { w, h, d } = this;
    const has = new Uint8Array(w * h); for (let i = 0; i < w * h; i++) has[i] = d[i * 4 + 3] > 0.02 ? 1 : 0;
    for (let p = 0; p < passes; p++) {
      const add = [];
      for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
        if (has[y * w + x]) continue;
        let r = 0, g = 0, b = 0, n = 0;
        for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
          const xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= w || yy >= h || !has[yy * w + xx]) continue;
          const q = (yy * w + xx) * 4; r += d[q]; g += d[q + 1]; b += d[q + 2]; n++;
        }
        if (n) add.push([y * w + x, r / n, g / n, b / n]);
      }
      for (const [i, r, g, b] of add) { d[i * 4] = r; d[i * 4 + 1] = g; d[i * 4 + 2] = b; has[i] = 1; }
    }
    return this;
  }
  /** Copies img into this at (ox, oy), plain copy (no blending), plus an extruded gutter of g pixels. */
  blit(img, ox, oy, g = 0) {
    for (let y = -g; y < img.h + g; y++) for (let x = -g; x < img.w + g; x++) {
      const sx = clamp(x, 0, img.w - 1), sy = clamp(y, 0, img.h - 1), dx = ox + x, dy = oy + y;
      if (dx < 0 || dy < 0 || dx >= this.w || dy >= this.h) continue;
      const s = (sy * img.w + sx) * 4, o = (dy * this.w + dx) * 4;
      for (let k = 0; k < 4; k++) this.d[o + k] = img.d[s + k];
      if (g && (x < 0 || y < 0 || x >= img.w || y >= img.h)) this.d[o + 3] = img.d[s + 3]; // gutter keeps the edge alpha (edges are transparent by design)
    }
  }
  toBuffer() {
    const b = Buffer.alloc(this.w * this.h * 4);
    for (let i = 0; i < this.w * this.h; i++) {
      b[i * 4] = clamp(Math.round(this.d[i * 4]), 0, 255); b[i * 4 + 1] = clamp(Math.round(this.d[i * 4 + 1]), 0, 255);
      b[i * 4 + 2] = clamp(Math.round(this.d[i * 4 + 2]), 0, 255); b[i * 4 + 3] = clamp(Math.round(this.d[i * 4 + 3] * 255), 0, 255);
    }
    return b;
  }
  png() { return encodePng(this.w, this.h, this.toBuffer()); }
  /** Composite onto a solid background, returns a new opaque Img. */
  onto(bg) { const o = Img.paint(this.w, this.h, () => [bg[0], bg[1], bg[2], 1]); for (let y = 0; y < this.h; y++) for (let x = 0; x < this.w; x++) { const q = (y * this.w + x) * 4; o.over(x, y, [this.d[q], this.d[q + 1], this.d[q + 2], this.d[q + 3]]); } return o; }
  /** Nearest-neighbour upscale (preview sheets). */
  scaled(k) { return Img.paint(this.w * k, this.h * k, (x, y) => { const q = ((y / k | 0) * this.w + (x / k | 0)) * 4; return [this.d[q], this.d[q + 1], this.d[q + 2], this.d[q + 3]]; }); }
}

function writeFile(p, data) { fs.mkdirSync(path.dirname(p), { recursive: true }); fs.writeFileSync(p, data); }
function writeJson(p, obj) { writeFile(p, JSON.stringify(obj, null, '\t') + '\n'); }

module.exports = { REPO, ASSETS, DOCS, encodePng, clamp, smooth, mix, mixc, rng, hash2, noiser, Img, writeFile, writeJson };
