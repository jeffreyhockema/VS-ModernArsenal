#!/usr/bin/env node
// First-person arms textures (CoD-style tactical gloves + outfit-tinted sleeves). Pure Node, deterministic.
// Usage: node tools/texgen/arms.js   -> ModernArsenal/assets/modernarsenal/textures/entity/fparms/*.png (+ tools/texgen/out/arms-sheet.png, git-ignored)
// All textures are 128 px for a 32-unit UV space (shapes/entity/fparms.json: textureWidth/Height 32), i.e. 4 px per shape unit.
// Tinted materials (sleeve, sleevecuff, skin) are painted in light neutral greys: the view-model renderer multiplies them with
// the outfit colour (sampled from the worn upper-body clothing) or the character's skin colour through vertex colours.
'use strict';
const fs = require('fs'), path = require('path');
const { encodePng } = require('../modelgen/lib.js');

const ROOT = path.resolve(__dirname, '..', '..');
const OUT = path.join(ROOT, 'ModernArsenal/assets/modernarsenal/textures/entity/fparms');
const N = 128;

function rng(seed) { let s = seed >>> 0 || 1; return () => { s ^= s << 13; s >>>= 0; s ^= s >>> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; }; }
const clamp = v => Math.max(0, Math.min(255, Math.round(v)));
class Tex {
  constructor(seed) { this.d = new Float32Array(N * N * 3); this.r = rng(seed); }
  fill(c) { for (let i = 0; i < N * N; i++) { this.d[i * 3] = c[0]; this.d[i * 3 + 1] = c[1]; this.d[i * 3 + 2] = c[2]; } return this; }
  get(x, y) { x = ((x % N) + N) % N; y = ((y % N) + N) % N; const o = (y * N + x) * 3; return [this.d[o], this.d[o + 1], this.d[o + 2]]; }
  set(x, y, c) { x = ((x % N) + N) % N; y = ((y % N) + N) % N; const o = (y * N + x) * 3; this.d[o] = c[0]; this.d[o + 1] = c[1]; this.d[o + 2] = c[2]; }
  mul(x, y, k) { const c = this.get(x, y); this.set(x, y, [c[0] * k, c[1] * k, c[2] * k]); }
  add(x, y, a) { const c = this.get(x, y); this.set(x, y, [c[0] + a, c[1] + a, c[2] + a]); }
  /** per-pixel grain (amplitude a) */
  grain(a) { for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) this.add(x, y, (this.r() - 0.5) * 2 * a); return this; }
  /** low-frequency blotches (value noise), amplitude a, cell size s px */
  blotch(a, s) {
    const g = [], gw = Math.ceil(N / s) + 1;
    for (let i = 0; i < gw * gw; i++) g.push(this.r() - 0.5);
    const at = (i, j) => g[(j % gw) * gw + (i % gw)];
    for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
      const fx = x / s, fy = y / s, i = Math.floor(fx), j = Math.floor(fy), u = fx - i, v = fy - j;
      const sm = t => t * t * (3 - 2 * t);
      const a0 = at(i, j) + (at(i + 1, j) - at(i, j)) * sm(u), a1 = at(i, j + 1) + (at(i + 1, j + 1) - at(i, j + 1)) * sm(u);
      this.add(x, y, (a0 + (a1 - a0) * sm(v)) * 2 * a);
    }
    return this;
  }
  png() {
    const b = Buffer.alloc(N * N * 4);
    for (let i = 0; i < N * N; i++) { b[i * 4] = clamp(this.d[i * 3]); b[i * 4 + 1] = clamp(this.d[i * 3 + 1]); b[i * 4 + 2] = clamp(this.d[i * 3 + 2]); b[i * 4 + 3] = 255; }
    return encodePng(N, N, b);
  }
}

// ------------------------------------------------------------------ materials
/** Glove back: dark charcoal stretch fabric (fine diagonal weave) with stitched panel seams every 16-24 px. */
function gloveBack() {
  const t = new Tex(11).fill([66, 68, 72]);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) if (((x + y) & 3) === 0) t.add(x, y, -5); else if (((x + y) & 3) === 2) t.add(x, y, 3);
  t.blotch(4, 16).grain(3);
  // panel seams: dark groove + light stitches beside it
  for (const sy of [14, 38, 63, 89, 112]) for (let x = 0; x < N; x++) { t.mul(x, sy, 0.55); t.mul(x, sy + 1, 0.8); if ((x % 4) < 2) t.add(x, sy + 3, 22); }
  for (const sx of [21, 54, 87, 118]) for (let y = 0; y < N; y++) { t.mul(sx, y, 0.6); if ((y % 4) < 2) t.add(sx - 2, y, 18); }
  return t;
}
/** Palm: coyote-tan synthetic leather (two-tone tactical glove), pebbled grain with a few creases. */
function glovePalm() {
  const t = new Tex(23).fill([138, 116, 84]).blotch(7, 10).grain(6);
  const r = rng(5);
  for (let i = 0; i < 260; i++) { const x = r() * N | 0, y = r() * N | 0; t.add(x, y, -9); t.add(x + 1, y, -5); }
  for (let k = 0; k < 7; k++) { let x = r() * N, y = r() * N; const dx = r() - 0.5, dy = 0.3 + r() * 0.4; for (let s = 0; s < 40; s++) { t.mul(x | 0, y | 0, 0.82); x += dx; y += dy; } }
  for (const sy of [30, 70, 104]) for (let x = 0; x < N; x++) { t.mul(x, sy, 0.6); if ((x % 4) < 2) t.add(x, sy + 2, 16); }
  return t;
}
/** Molded knuckle / finger pads (TPR): near-black with raised ribs (light top edge, dark bottom edge). */
function knuckle() {
  const t = new Tex(31).fill([40, 41, 44]).grain(2);
  for (let y = 0; y < N; y++) {
    const ph = y % 6;
    for (let x = 0; x < N; x++) { if (ph === 0) t.add(x, y, 26); else if (ph === 1) t.add(x, y, 12); else if (ph === 4) t.add(x, y, -10); }
  }
  for (let x = 0; x < N; x += 32) for (let y = 0; y < N; y++) { t.mul(x, y, 0.5); t.mul(x + 1, y, 0.75); }
  return t;
}
/** Back-of-hand padding: dark grey quilted panel. */
function glovePad() {
  const t = new Tex(37).fill([96, 98, 102]).blotch(3, 12).grain(3);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const qx = x % 10, qy = y % 10;
    if (qx === 0 || qy === 0) t.mul(x, y, 0.62); else if (qx === 1 || qy === 1) t.add(x, y, 10);
  }
  return t;
}
/** Glove cuff: neoprene with a velcro strap band (hook texture) and a rubber pull tab line. */
function gloveCuff() {
  const t = new Tex(41).fill([45, 46, 49]).grain(4).blotch(3, 8);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) { if ((y % 32) < 3) t.add(x, y, 14); if ((y % 32) === 3) t.mul(x, y, 0.6); }
  const r = rng(9); for (let i = 0; i < 900; i++) t.add(r() * N | 0, r() * N | 0, (r() - 0.5) * 30);
  return t;
}
/** Sleeve: light neutral cloth (tinted per outfit): clear ripstop weave, strong long fold creases along the arm, stitched seams.
 * Contrast is deliberately high (sd ~22): the vertex tint multiplies it and exposure 0.88 flattens it again in game. */
function sleeve() {
  const t = new Tex(53).fill([198, 198, 196]);
  // plain weave: 4 px threads alternate over/under, ripstop reinforcement lines every 16 px
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const o = (((x >> 2) + (y >> 2)) & 1) ? 12 : -12; t.add(x, y, o);
    if (x % 16 === 0 || y % 16 === 0) t.add(x, y, -26); else if (x % 16 === 1 || y % 16 === 1) t.add(x, y, 8);
  }
  t.blotch(14, 24).grain(6);
  // folds: wide soft creases (diagonal, long) with a lit ridge and a dark valley
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const f = Math.sin((x * 0.5 + y * 0.9) / 9.0) + 0.7 * Math.sin((x * 1.1 - y * 0.5) / 6.0);
    t.add(x, y, f * 17);
  }
  // sharp crease lines
  const r = rng(77);
  for (let k = 0; k < 6; k++) { let x = r() * N, y = r() * N; const dx = 0.5 + r() * 0.8, dy = (r() - 0.5) * 0.5; for (let s = 0; s < 70; s++) { t.mul(x | 0, y | 0, 0.66); t.mul((x | 0) + 1, y | 0, 0.86); t.add((x | 0) - 2, (y | 0) - 1, 14); x += dx; y += dy; } }
  // seams: dark groove, light topstitch row either side
  for (const sx of [40, 104]) for (let y = 0; y < N; y++) { t.mul(sx, y, 0.5); t.mul(sx + 1, y, 0.78); if ((y % 5) < 3) { t.add(sx + 3, y, -34); t.add(sx - 3, y, 24); } }
  return t;
}
/** Sleeve cuff: ribbed knit / elastic band (tinted, a bit darker than the sleeve). */
function sleeveCuff() {
  const t = new Tex(59).fill([160, 160, 158]).grain(5);
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) { const p = x % 4; if (p === 0) t.add(x, y, 26); else if (p === 2) t.add(x, y, -26); }
  for (let y = 0; y < N; y += 16) for (let x = 0; x < N; x++) t.mul(x, y, 0.7);
  return t;
}
/** Skin: neutral light (tinted with the character's skin colour), soft blotches and a few hair/pore specks. */
function skin() {
  const t = new Tex(67).fill([200, 196, 192]).blotch(8, 14).grain(3);
  const r = rng(3); for (let i = 0; i < 180; i++) t.add(r() * N | 0, r() * N | 0, -18);
  return t;
}
/** Velcro loop patch (olive drab, not tinted). */
function patch() {
  const t = new Tex(71).fill([74, 78, 58]).grain(10).blotch(4, 6);
  for (let x = 0; x < N; x++) for (const y of [0, 1, N - 2, N - 1]) t.mul(x, y, 0.6);
  return t;
}

const TEX = { 'glove': gloveBack, 'glove-palm': glovePalm, 'knuckle': knuckle, 'glove-pad': glovePad, 'glove-cuff': gloveCuff,
  'sleeve': sleeve, 'sleeve-cuff': sleeveCuff, 'skin': skin, 'patch': patch };

if (require.main === module) {
  fs.mkdirSync(OUT, { recursive: true });
  const names = Object.keys(TEX), sheet = Buffer.alloc(N * names.length * N * 4);
  names.forEach((n, i) => {
    const t = TEX[n]();
    fs.writeFileSync(path.join(OUT, n + '.png'), t.png());
    for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
      const o = (y * N * names.length + i * N + x) * 4, c = t.get(x, y);
      sheet[o] = clamp(c[0]); sheet[o + 1] = clamp(c[1]); sheet[o + 2] = clamp(c[2]); sheet[o + 3] = 255;
    }
  });
  fs.mkdirSync(path.join(__dirname, 'out'), { recursive: true });
  fs.writeFileSync(path.join(__dirname, 'out', 'arms-sheet.png'), encodePng(N * names.length, N, sheet));
  console.log('wrote', names.length, 'textures to', OUT);
}
module.exports = { TEX };
