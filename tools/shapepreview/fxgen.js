#!/usr/bin/env node
// Procedural first-person muzzle-flash sprites (pure Node, deterministic).
// Output: ModernArsenal/assets/modernarsenal/textures/effect/muzzleflash.png, a 256x64 RGBA atlas of four 64x64 tiles:
//   0, 1 = front "star" (seen down the barrel, camera-facing), 2, 3 = side flame (along the barrel, muzzle at the left edge).
// Drawn additively by Firearms/Client/ViewModel/MuzzleFlashFx.cs (one random variant per shot, random roll).
'use strict';
const fs = require('fs');
const path = require('path');
const { encodePng } = require('../modelgen/lib.js');

const W = 256, H = 64;
const buf = Buffer.alloc(W * H * 4);
let seed = 1337;
const rnd = () => ((seed = (seed * 1103515245 + 12345) >>> 0) / 4294967296);

// hot white core -> yellow -> orange -> transparent
function ramp(t) {
  t = Math.max(0, Math.min(1, t));
  const stops = [[0, [255, 95, 20]], [0.4, [255, 150, 45]], [0.72, [255, 205, 100]], [1, [255, 245, 215]]];
  for (let i = 0; i + 1 < stops.length; i++) {
    const [a, ca] = stops[i], [b, cb] = stops[i + 1];
    if (t <= b) { const k = (t - a) / (b - a); return ca.map((c, j) => c + (cb[j] - c) * k); }
  }
  return stops[stops.length - 1][1];
}
function put(x, y, i) {
  if (i <= 0.003) return;
  const o = (y * W + x) * 4, c = ramp(Math.pow(i, 0.8));
  buf[o] = c[0]; buf[o + 1] = c[1]; buf[o + 2] = c[2]; buf[o + 3] = Math.round(255 * Math.min(1, i));
}
const smooth = (e0, e1, x) => { const t = Math.max(0, Math.min(1, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t); };

function star(tile, points) {
  const phase = rnd() * Math.PI * 2;
  const len = Array.from({ length: points }, () => 0.75 + rnd() * 0.25);
  for (let y = 0; y < 64; y++) for (let x = 0; x < 64; x++) {
    const dx = x + 0.5 - 32, dy = y + 0.5 - 32, r = Math.hypot(dx, dy) / 32, a = Math.atan2(dy, dx) - phase;
    const seg = ((a / (2 * Math.PI)) * points % points + points) % points, k = Math.floor(seg), f = seg - k;
    const spike = Math.pow(Math.abs(Math.cos(f * Math.PI - Math.PI / 2)), 1) ; // 0 at segment edges, 1 mid
    const reach = 0.22 + 0.78 * Math.pow(spike, 7) * len[k];
    const petal = 1 - smooth(reach * 0.55, reach, r);
    const core = Math.exp(-Math.pow(r / 0.2, 2));
    const glow = 0.35 * Math.exp(-Math.pow(r / 0.45, 2));
    put(tile * 64 + x, y, Math.min(1, core + 0.85 * petal * (1 - r * 0.6) + glow));
  }
}

function side(tile) {
  const lobes = [0.22 + rnd() * 0.08, 0.5 + rnd() * 0.1];
  for (let y = 0; y < 64; y++) for (let x = 0; x < 64; x++) {
    const u = (x + 0.5) / 64, v = Math.abs(y + 0.5 - 32) / 32;
    // width envelope: opens fast from the muzzle, two pressure lobes, tapers to a point
    let w = 0.24 * Math.sqrt(u) * Math.pow(1 - u, 0.7);
    for (const c of lobes) w += 0.3 * Math.exp(-Math.pow((u - c) / 0.09, 2));
    const body = 1 - smooth(w * 0.55, w, v);
    const core = Math.exp(-Math.pow(v / 0.07, 2)) * Math.pow(1 - u, 1.4) * smooth(0, 0.06, u);
    const fade = smooth(1, 0.55, u);
    put(tile * 64 + x, y, Math.min(1, (0.75 * body + core) * fade));
  }
}

star(0, 5);
star(1, 6);
side(2);
side(3);
const out = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/textures/effect/muzzleflash.png');
fs.mkdirSync(path.dirname(out), { recursive: true });
fs.writeFileSync(out, encodePng(W, H, buf));
console.log('wrote ' + out);

// ---------------------------------------------------------------------------------------------------------------------
// PGO-7 optic overlay for the RPG-7 (textures/gui/pgo7-overlay.png, 1024x1024, same layout as scope-overlay.png: a circular
// field of view, black outside). Used through viewmodel.json guns.rpg7.adsOverlay. Reticle: the column of range chevrons
// (200-500 m), lead ticks left and right of the main chevron, and the stadiametric range-finder curve at the lower left.
{
  const N = 1024, R = 0.38 * N, C = N / 2;   // v051: 0.43 -> 0.38 so the circle clears the hotbar strip
  const px = Buffer.alloc(N * N * 4);
  const ink = (x, y, a) => {
    x = Math.round(x); y = Math.round(y);
    if (x < 0 || y < 0 || x >= N || y >= N) return;
    const o = (y * N + x) * 4;
    px[o] = 10; px[o + 1] = 8; px[o + 2] = 6; px[o + 3] = Math.max(px[o + 3], Math.round(255 * a));
  };
  // v051: strokes 1.4x thicker (they were ~1-2 screen px at 1600x900 and vanished on the sky)
  const line = (x0, y0, x1, y1, w = 3.1) => {
    const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0) * 2);
    for (let i = 0; i <= n; i++) {
      const x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n;
      for (let dx = -w; dx <= w; dx += 0.5) for (let dy = -w; dy <= w; dy += 0.5) {
        const d = Math.hypot(dx, dy); if (d <= w) ink(x + dx, y + dy, Math.min(1, (w - d) + 0.4));
      }
    }
  };
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const d = Math.hypot(x + 0.5 - C, y + 0.5 - C), o = (y * N + x) * 4;
    const edge = Math.min(1, Math.max(0, (d - R) / 18));                 // soft black edge
    const vign = Math.pow(Math.min(1, d / R), 6) * 0.35;                  // slight darkening toward the rim
    const a = Math.max(edge, vign);
    px[o] = 4; px[o + 1] = 3; px[o + 2] = 2; px[o + 3] = Math.round(255 * Math.min(1, a));
  }
  const u = N / 100;   // 1 % of the texture
  // range chevrons (main = 200 m at the centre, then 300/400/500 below)
  for (let i = 0; i < 4; i++) {
    const y = C + i * 4.2 * u, s = (i === 0 ? 2.6 : 1.9) * u;
    line(C - s, y + s * 0.8, C, y); line(C, y, C + s, y + s * 0.8);
  }
  // lead ticks (left and right of the main chevron)
  for (let k = 1; k <= 4; k++) for (const sg of [-1, 1]) {
    const x = C + sg * k * 5.2 * u; line(x, C - 1.2 * u, x, C + (k % 2 ? 1.2 : 2.2) * u, 2.6);
  }
  line(C - 22 * u, C, C - 6 * u, C, 2.2); line(C + 6 * u, C, C + 22 * u, C, 2.2);
  // stadiametric range finder (lower left): a dashed curve that narrows with range
  for (let t = 0; t < 1; t += 0.06) {
    const x0 = C - 30 * u + t * 16 * u, y0 = C + 18 * u - t * t * 8 * u;
    const x1 = C - 30 * u + (t + 0.035) * 16 * u, y1 = C + 18 * u - (t + 0.035) * (t + 0.035) * 8 * u;
    line(x0, y0, x1, y1, 2.4);
  }
  line(C - 30 * u, C + 21 * u, C - 14 * u, C + 21 * u, 2.4);
  // v0.600: the range numbers of the real reticle (hundreds of metres): 3 / 4 / 5 right of the lower chevrons, 2 .. 8 under the
  // range-finder base line (the curve spans a 2.7 m tall target from 200 m at the left to 800 m at the right). Stroke font as the PSO-1.
  const GLYPH = {
    2: [[0, 0, 1, 0], [1, 0, 1, 1], [1, 1, 0, 1], [0, 1, 0, 2], [0, 2, 1, 2]], 3: [[0, 0, 1, 0], [1, 0, 1, 2], [0, 1, 1, 1], [0, 2, 1, 2]],
    4: [[0, 0, 0, 1], [0, 1, 1, 1], [1, 0, 1, 2]], 5: [[1, 0, 0, 0], [0, 0, 0, 1], [0, 1, 1, 1], [1, 1, 1, 2], [1, 2, 0, 2]],
    6: [[1, 0, 0, 0], [0, 0, 0, 2], [0, 2, 1, 2], [1, 2, 1, 1], [1, 1, 0, 1]], 8: [[0, 0, 1, 0], [1, 0, 1, 2], [1, 2, 0, 2], [0, 2, 0, 0], [0, 1, 1, 1]],
  };
  const digit = (ch, cx, top, h) => { const k = h / 2; for (const [a, b, c, d] of GLYPH[ch]) line(cx - k / 2 + a * k, top + b * k, cx - k / 2 + c * k, top + d * k, 2.2); };
  for (let i = 1; i < 4; i++) digit(String(i + 2), C + 3.6 * u, C + i * 4.2 * u - 0.4 * u, 2.4 * u);
  ['2', '4', '6', '8'].forEach((ch, i) => digit(ch, C - 30 * u + i * 16 * u / 3, C + 22.2 * u, 2.4 * u));
  const out2 = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/textures/gui/pgo7-overlay.png');
  fs.writeFileSync(out2, encodePng(N, N, px));
  console.log('wrote ' + out2);
}

// ---------------------------------------------------------------------------------------------------------------------
// ACOG (TA31-style) overlay: textures/gui/acog-overlay.png, used through viewmodel.json opticOverlay["attachment-acog"].
// Red chevron with a centre dot, the bullet-drop ladder below it (300-600 m), and fine horizontal stadia. Soft black housing.
{
  const N = 1024, R = 0.38 * N, C = N / 2;   // v051: 0.4 -> 0.38 so the circle clears the hotbar strip
  const px = Buffer.alloc(N * N * 4);
  const dot = (x, y, a, col) => {
    x = Math.round(x); y = Math.round(y);
    if (x < 0 || y < 0 || x >= N || y >= N) return;
    const o = (y * N + x) * 4;
    if (a * 255 < px[o + 3] && px[o] < 50) return;
    px[o] = col[0]; px[o + 1] = col[1]; px[o + 2] = col[2]; px[o + 3] = Math.max(px[o + 3], Math.round(255 * a));
  };
  const line = (x0, y0, x1, y1, w, col) => {
    const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0) * 2);
    for (let i = 0; i <= n; i++) {
      const x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n;
      for (let dx = -w; dx <= w; dx += 0.5) for (let dy = -w; dy <= w; dy += 0.5) {
        const d = Math.hypot(dx, dy); if (d <= w) dot(x + dx, y + dy, Math.min(1, (w - d) + 0.45), col);
      }
    }
  };
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const d = Math.hypot(x + 0.5 - C, y + 0.5 - C), o = (y * N + x) * 4;
    const edge = Math.min(1, Math.max(0, (d - R) / 14));
    const vign = Math.pow(Math.min(1, d / R), 5) * 0.3;
    px[o] = 3; px[o + 1] = 3; px[o + 2] = 3; px[o + 3] = Math.round(255 * Math.min(1, Math.max(edge, vign)));
  }
  const u = N / 100, RED = [235, 40, 30], BLK = [12, 10, 8];
  // chevron (apex = point of aim at the centre)
  line(C - 3.2 * u, C + 3.4 * u, C, C, 3.6, RED); line(C, C, C + 3.2 * u, C + 3.4 * u, 3.6, RED);
  // bullet-drop ladder: vertical post with shrinking cross bars
  line(C, C + 4.2 * u, C, C + 20 * u, 2.1, BLK);
  [[8, 3.2], [12, 2.5], [16, 1.9], [20, 1.4]].forEach(([dy, w]) => line(C - w * u, C + dy * u, C + w * u, C + dy * u, 2.1, BLK));
  // horizontal stadia
  line(C - 34 * u, C, C - 9 * u, C, 2.2, BLK); line(C + 9 * u, C, C + 34 * u, C, 2.2, BLK);
  line(C, C - 34 * u, C, C - 12 * u, 2.1, BLK);
  const out3 = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/textures/gui/acog-overlay.png');
  fs.writeFileSync(out3, encodePng(N, N, px));
  console.log('wrote ' + out3);
}

// ---------------------------------------------------------------------------------------------------------------------
// v053-54r: PSO-1 overlay for the SVD's integral scope (textures/gui/pso1-overlay.png, 1024x1024, same layout as the PGO-7 / scope
// overlays: a circular field of view, black outside). Used through viewmodel.json guns.svd.adsOverlay (FirearmClient: an integral scope
// with its own adsOverlay draws that texture instead of the generic scope). Reticle from the PSO-1 manual scheme: the main aiming chevron
// at the centre (zeroed range), three chevrons below it for 1100-1300 m, the vertical post under them, the windage scale left and right
// of the main chevron (ticks every 1 thousandth, long ticks at 5, labelled 10 at the ends, the shoulders of the scale line out to the
// sides) and the stadiametric range finder at the lower left: a dashed curve over a 1.7 m target base line, labelled 2-10 (hundreds
// of metres). All lengths in units of the field radius R measured on the scheme (Kilinkie, Wikimedia Commons, CC BY-SA 4.0).
{
  const N = 1024, R = 0.38 * N, C = N / 2;
  const px = Buffer.alloc(N * N * 4);
  const ink = (x, y, a) => {
    x = Math.round(x); y = Math.round(y);
    if (x < 0 || y < 0 || x >= N || y >= N) return;
    const o = (y * N + x) * 4;
    px[o] = 10; px[o + 1] = 8; px[o + 2] = 6; px[o + 3] = Math.max(px[o + 3], Math.round(255 * a));
  };
  const line = (x0, y0, x1, y1, w = 2.6) => {
    const n = Math.ceil(Math.hypot(x1 - x0, y1 - y0) * 2);
    for (let i = 0; i <= n; i++) {
      const x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n;
      for (let dx = -w; dx <= w; dx += 0.5) for (let dy = -w; dy <= w; dy += 0.5) {
        const d = Math.hypot(dx, dy); if (d <= w) ink(x + dx, y + dy, Math.min(1, (w - d) + 0.4));
      }
    }
  };
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const d = Math.hypot(x + 0.5 - C, y + 0.5 - C), o = (y * N + x) * 4;
    const edge = Math.min(1, Math.max(0, (d - R) / 18));
    const vign = Math.pow(Math.min(1, d / R), 6) * 0.35;
    px[o] = 4; px[o + 1] = 3; px[o + 2] = 2; px[o + 3] = Math.round(255 * Math.min(1, Math.max(edge, vign)));
  }
  // a small stroke font for the scale numbers (digits and the point; cell 0.5 x 1, origin at the top left)
  const GLYPH = {
    0: [[0, 0, 1, 0], [1, 0, 1, 2], [1, 2, 0, 2], [0, 2, 0, 0]], 1: [[0.5, 0, 0.5, 2], [0.2, 0.3, 0.5, 0]], 2: [[0, 0, 1, 0], [1, 0, 1, 1], [1, 1, 0, 1], [0, 1, 0, 2], [0, 2, 1, 2]],
    4: [[0, 0, 0, 1], [0, 1, 1, 1], [1, 0, 1, 2]], 6: [[1, 0, 0, 0], [0, 0, 0, 2], [0, 2, 1, 2], [1, 2, 1, 1], [1, 1, 0, 1]],
    7: [[0, 0, 1, 0], [1, 0, 0.4, 2]], 8: [[0, 0, 1, 0], [1, 0, 1, 2], [1, 2, 0, 2], [0, 2, 0, 0], [0, 1, 1, 1]], '.': [[0.45, 1.85, 0.55, 2]],
  };
  const text = (s, x, y, h, w = 2.2) => {   // h = glyph height in px, x = left, y = top
    const k = h / 2; let cx = x;
    for (const ch of String(s)) { for (const [a, b, c, d] of GLYPH[ch] || []) line(cx + a * k, y + b * k, cx + c * k, y + d * k, w); cx += (ch === '.' ? 0.7 : 1.5) * k; }
  };
  const textC = (s, x, y, h, w) => { const k = h / 2, wd = [...String(s)].reduce((a, ch) => a + (ch === '.' ? 0.7 : 1.5) * k, 0) - 0.5 * k; text(s, x - wd / 2, y, h, w); };
  const r = R;   // scheme units
  // chevrons: the main one (apex = point of aim) and three below
  const chev = (dy) => { line(C - 0.046 * r, C + dy + 0.073 * r, C, C + dy, 2.8); line(C, C + dy, C + 0.046 * r, C + dy + 0.073 * r, 2.8); };
  chev(0); chev(0.119 * r); chev(0.219 * r);
  line(C, C + 0.302 * r, C, C + 0.777 * r, 2.6);   // the vertical post
  // windage scale: ticks every 1 thousandth (0.027 R) to 10 each side, long at 5 and 10; the shoulders and the outer lines
  const T = 0.027 * r;
  for (let k = 1; k <= 10; k++) for (const sg of [-1, 1]) {
    const x = C + sg * k * T; if (k === 10) continue;
    line(x, C - 0.005 * r, x, C + (k === 5 ? 0.083 : 0.03) * r, k === 5 ? 2.4 : 1.9);
  }
  for (const sg of [-1, 1]) {
    const x = C + sg * 10 * T;
    line(x, C - 0.005 * r, x, C + 0.087 * r, 2.6);            // the scale end (long tick, 10)
    line(x, C - 0.005 * r, C + sg * 0.456 * r, C - 0.005 * r, 2.6);   // shoulder line out to the side
    textC('10', x, C + 0.11 * r, 0.055 * r, 2.0);
  }
  // range finder: a 1.7 m target base line (ticks every 100 m) under a dashed curve h = 0.6 R / D (D in hundreds of metres, 2 to 10)
  const xOf = (D) => C - 0.135 * r - (D - 2) / 8 * 0.53 * r, yB = C + 0.656 * r;
  line(xOf(10), yB, xOf(2), yB, 2.2);
  for (let D = 2; D <= 10; D++) line(xOf(D), yB, xOf(D), yB - (D % 2 ? 0.02 : 0.03) * r, 1.9);
  line(xOf(10), yB, xOf(10), yB - 0.06 * r, 2.2); line(xOf(2), yB, xOf(2), yB - 0.035 * r, 2.2);
  for (let D = 2; D < 10; D += 0.24) {
    const a = D, b = Math.min(10, D + 0.12);
    line(xOf(a), yB - 0.6 * r / a, xOf(b), yB - 0.6 * r / b, 2.2);
  }
  for (const D of [2, 4, 6, 8, 10]) { const x = xOf(D), y = yB - 0.6 * r / D; line(x, y, x, y + 0.025 * r, 2.0); textC(String(D), x, y - 0.085 * r, 0.05 * r, 1.9); }
  text('1.7', xOf(2) + 0.03 * r, yB - 0.07 * r, 0.05 * r, 1.9);
  const out4 = path.resolve(__dirname, '../../ModernArsenal/assets/modernarsenal/textures/gui/pso1-overlay.png');
  fs.writeFileSync(out4, encodePng(N, N, px));
  console.log('wrote ' + out4);
}
