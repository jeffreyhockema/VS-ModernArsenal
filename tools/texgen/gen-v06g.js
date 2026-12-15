// v0.6 "1915+" gun pack: three NEW palette materials for the 1922-1948 guns (pure Node, same 64x64 PNG palette format as
// tools/texgen/gen.js; written next to the existing tiles in textures/item/gun/mat/ under new names, nothing existing is touched).
//   case-hardened.png   bone/charcoal case colours (Winchester 21 frame): mottled straw, blue, purple-brown and grey on steel
//   parkerized-dark.png WWII manganese phosphate (M1 Garand, BAR): darker, greener gray than the modern parkerized tile
//   wood-checkered.png  walnut with a hand-cut 20 lpi diamond checkering (Model 70 and Model 21 grips)
// The gun shapes (tools/modelgen/gen-v06g.js) paint their per-gun detail atlases procedurally from the AVERAGE colour of these tiles
// plus the same pattern rules, so these tiles also define the colour the generator uses.
// Run: node tools/texgen/gen-v06g.js
'use strict';
const fs = require('fs'), path = require('path');
const { encodePng } = require('../modelgen/lib');
const MAT = path.resolve(__dirname, '..', '..', 'ModernArsenal/assets/modernarsenal/textures/item/gun/mat');
const N = 64; // palette tiles are 64x64 (32 units x 2)
const clamp = v => Math.max(0, Math.min(255, Math.round(v)));
function h2(i, j, s) { let h = Math.imul(i | 0, 374761393) ^ Math.imul(j | 0, 668265263) ^ Math.imul(s | 0, 1442695041); h = Math.imul(h ^ (h >>> 13), 1274126177); h ^= h >>> 16; return (h >>> 0) / 4294967296; }
// seamless value noise: P cells across the tile
function vn(x, y, P, s) {
  const c = N / P, gx = x / c, gy = y / c, i = Math.floor(gx), j = Math.floor(gy), fx = gx - i, fy = gy - j;
  const u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy), m = a => ((a % P) + P) % P;
  const a = h2(m(i), m(j), s), b = h2(m(i + 1), m(j), s), c2 = h2(m(i), m(j + 1), s), d = h2(m(i + 1), m(j + 1), s);
  return a + (b - a) * u + (c2 - a) * v + (a - b - c2 + d) * u * v;
}
const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
function tile(fn) { const buf = Buffer.alloc(N * N * 4); for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) { const c = fn(x, y), o = (y * N + x) * 4; buf[o] = clamp(c[0]); buf[o + 1] = clamp(c[1]); buf[o + 2] = clamp(c[2]); buf[o + 3] = 255; } return buf; }

// Case colours: two noise fields pick between the four classic tones; the steel shows through where both are low.
const CASE = [[62, 82, 138], [184, 146, 72], [118, 70, 108], [128, 130, 136]];
function caseCol(x, y) {
  const a = vn(x, y, 4, 3) * 0.6 + vn(x, y, 8, 4) * 0.4, b = vn(x, y, 4, 7) * 0.6 + vn(x, y, 16, 8) * 0.4;
  let c = mix(CASE[3], CASE[0], Math.max(0, Math.min(1, (a - 0.3) * 3.0)));
  c = mix(c, CASE[1], Math.max(0, Math.min(1, (b - 0.5) * 3.2)));
  c = mix(c, CASE[2], Math.max(0, Math.min(1, (a + b - 1.05) * 2.5)));
  const g = (h2(x, y, 9) - 0.5) * 8; return c.map(v => v + g);
}
function parkDark(x, y) { const st = (h2(0, y, 2) - 0.5) * 5, n = (h2(x, y, 3) - 0.5) * 10, m = (vn(x, y, 8, 5) - 0.5) * 8; return [58 + st + n + m, 61 + st + n + m, 56 + st + n + m]; }
function checkered(x, y) {
  const warp = (vn(x, y, 4, 11) - 0.5) * 1.2, g = Math.sin(2 * Math.PI * (y * 6 / N + warp));
  let c = mix([100, 60, 35], [58, 33, 18], Math.pow(0.5 + 0.5 * g, 5) * 0.8);
  const d1 = ((x + y) % 4 + 4) % 4, d2 = ((x - y) % 4 + 4) % 4; // diamonds 4 px across (2 units at the 2x palette density)
  if (d1 === 0 || d2 === 0) c = c.map(v => v * 0.55); else if (d1 === 1 && d2 === 1) c = c.map(v => v * 1.12);
  return c;
}
// v053-mp40: MP40 bakelite (phenolic resin) lower housing: dark maroon-brown with soft darker clouds and a few lighter flow streaks along
// the moulding (the photographed Erma 1943 gun, Wikimedia "MP 40 AYF 2.JPG": about RGB 72-95, 40-55, 35-45 in the unlit parts)
function bakelite(x, y) {
  const a = vn(x, y, 4, 21) * 0.6 + vn(x, y, 8, 22) * 0.4, s = Math.sin((x + vn(x, y, 4, 23) * 18) * 2 * Math.PI / 32) * 0.5 + 0.5;
  let c = mix([84, 42, 34], [54, 26, 21], Math.max(0, Math.min(1, (a - 0.35) * 2.2)));
  c = mix(c, [104, 56, 44], Math.pow(s, 6) * 0.35);
  const g = (h2(x, y, 24) - 0.5) * 5; return c.map(v => v + g);
}
if (require.main === module) for (const [name, fn] of [['case-hardened', caseCol], ['parkerized-dark', parkDark], ['wood-checkered', checkered], ['bakelite', bakelite]]) {   // v053-mp40: bakelite
  fs.writeFileSync(path.join(MAT, name + '.png'), encodePng(N, N, tile(fn)));
  console.log('wrote textures/item/gun/mat/' + name + '.png');
}
module.exports = { caseCol, parkDark, checkered, bakelite };
