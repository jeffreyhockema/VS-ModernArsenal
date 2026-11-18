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
