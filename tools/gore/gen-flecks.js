#!/usr/bin/env node
// Blood flecks for the first-person gun (textures/gore/gunflecks.png, 4x4 tiles of 32 px) and the scope lens
// (textures/gore/lensflecks.png, 2x2 soft smears of 256 px), plus a preview sheet in tools/gore/out/flecks-dark.png (git-ignored).
// Pure Node. Usage: node tools/gore/gen-flecks.js
'use strict';
const path = require('path');
const { ASSETS, clamp, smooth, mix, rng, noiser, Img, writeFile } = require('./lib.js');
const D = require('./gen-decals.js');

// ---- gun flecks: 16 tiles; 0-9 fresh drops/splashes, 10-12 elongated streaks, 13-15 dried specks
const gun = new Img(128, 128);
for (let i = 0; i < 16; i++) {
  const seed = 9100 + i * 7;
  let tile;
  if (i < 10) tile = D.shadeFluid(D.fieldDrop(32, seed), D.FLUID.blood, seed, false);
  else if (i < 13) tile = D.shadeFluid(D.fieldSmear(32, 32, seed, i % 2), D.FLUID.blood, seed, false);
  else tile = D.shadeFluid(D.fieldDrop(32, seed), D.FLUID.blood, seed, true);
  tile.bleed();
  gun.blit(tile, (i % 4) * 32, Math.floor(i / 4) * 32, 0);
}
writeFile(path.join(ASSETS, 'textures', 'gore', 'gunflecks.png'), gun.png());

// ---- lens smears: soft, translucent red blobs with a wipe streak; premultiplied-friendly (colour bled into transparent pixels)
const S = 256, lens = new Img(512, 512);
for (let t = 0; t < 4; t++) {
  const R = rng(9300 + t * 13), N = noiser(9300 + t * 17), N2 = noiser(9400 + t);
  const blobs = []; const nb = 3 + (R() * 3 | 0);
  for (let i = 0; i < nb; i++) blobs.push({ x: S * (0.3 + R() * 0.4), y: S * (0.3 + R() * 0.4), r: S * (0.07 + R() * 0.12) });
  const wipe = R() * 6.28;
  const tile = Img.paint(S, S, (x, y) => {
    let d = -9;
    for (const b of blobs) d = Math.max(d, 1 - Math.hypot(x - b.x, y - b.y) / (b.r * (0.8 + 0.5 * N.fbm(x * 0.03, y * 0.03, 3))));
    // wipe streak: smear directional drift of the blobs
    const ca = Math.cos(wipe), sa = Math.sin(wipe);
    for (const b of blobs) { const dx = x - b.x, dy = y - b.y, tt = dx * ca + dy * sa, pr = Math.abs(-dx * sa + dy * ca); if (tt > 0 && tt < b.r * 3.2) d = Math.max(d, (1 - tt / (b.r * 3.2)) * 0.55 - pr / (b.r * 1.4) + 0.1); }
    // edge fade so smears never touch the tile border
    const e = Math.min(x, y, S - 1 - x, S - 1 - y) / 24; d *= smooth(0, 1, e);
    if (d <= 0) return null;
    const th = clamp(d), n = N2.fbm(x * 0.05, y * 0.05, 3);
    const col = [mix(168, 110, th * (0.6 + 0.4 * n)), mix(22, 6, th), mix(24, 10, th)];
    return [col[0], col[1], col[2], smooth(0, 0.5, d) * mix(0.35, 0.72, th)];
  }).bleed(10);
  lens.blit(tile, (t % 2) * S, Math.floor(t / 2) * S, 0);
}
writeFile(path.join(ASSETS, 'textures', 'gore', 'lensflecks.png'), lens.png());
writeFile(path.join(__dirname, 'out', 'flecks-dark.png'), (() => { const o = new Img(128 * 3 + 512, 512); const g = gun.onto([40, 40, 44]).scaled(3); const l = lens.onto([60, 70, 80]); for (let y = 0; y < 512; y++) for (let x = 0; x < 128 * 3 + 512; x++) { if (x < 384 && y < 384) { const q = (y * 384 + x) * 4; o.d.set(g.d.slice(q, q + 4), (y * o.w + x) * 4); } else if (x >= 384) { const q = (y * 512 + (x - 384)) * 4; o.d.set(l.d.slice(q, q + 4), (y * o.w + x) * 4); } } return o.png(); })());
console.log('gunflecks.png, lensflecks.png written');
