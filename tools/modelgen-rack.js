#!/usr/bin/env node
'use strict';
// Gun rack model + textures. Run: node tools/modelgen-rack.js
// Writes shapes/block/gunrack.json and textures/block/gunrack/{wood,iron}.png.
// Conventions (docs/DEVELOPMENT.md): 16 units per block, no coplanar overlapping faces (zfight 0, checked at the end with
// tools/modelgen/zfight.js), every element connected (checked here, same rule as tools/modelgen/conn.js).
// Orientation: the wall plate is on the +z (south) side, the guns hang in front of it (-z). The block's `rotateY` turns it for the other
// walls (same convention as the vanilla tool rack). src/Showcase/RackLayout.cs repeats PEG_TOP / constants below: keep them in sync.
const fs = require('fs');
const path = require('path');
const { encodePng } = require('./modelgen/lib.js');

const AS = path.resolve(__dirname, '..', 'ModernArsenal', 'assets', 'modernarsenal');
const R2 = (v) => Math.round(v * 100) / 100;

// ---------------------------------------------------------------- layout (units)
const PEG_TOP = [12.2, 8.6, 5.0, 1.4];   // top of the peg pair of slot 0..3 (slot 0 is the top row); a gun's bottom rests here
const PEG_X = [[3.2, 4.6], [11.4, 12.8]];
const PEG_Z = [11.6, 15.2];               // sticks out of the wall plate (z 14.5..16)

// ---------------------------------------------------------------- shape
const els = [];
const TEXUV = 16; // UV space; textures are 32 px (2 px per unit, like the gun palette)
function box(name, tex, from, to) {
  const d = [to[0] - from[0], to[1] - from[1], to[2] - from[2]];
  const c = (w, h) => [0, 0, Math.min(TEXUV, R2(w)), Math.min(TEXUV, R2(h))];
  const f = (u) => ({ texture: '#' + tex, uv: u });
  els.push({ name, from: from.map(R2), to: to.map(R2), faces: { north: f(c(d[0], d[1])), east: f(c(d[2], d[1])), south: f(c(d[0], d[1])), west: f(c(d[2], d[1])), up: f(c(d[0], d[2])), down: f(c(d[0], d[2])) } });
}
box('plate', 'wood', [0.2, 0.2, 14.5], [15.8, 15.8, 16]);
box('rail_top', 'wood', [0, 14.8, 14], [16, 16, 15]);
box('rail_bottom', 'wood', [0, 0, 14], [16, 1.2, 15]);
box('post_l', 'wood', [0, 1.2, 14], [1.2, 14.8, 15]);
box('post_r', 'wood', [14.8, 1.2, 14], [16, 14.8, 15]);
PEG_TOP.forEach((top, i) => {
  PEG_X.forEach((x, k) => {
    const side = k === 0 ? 'l' : 'r';
    box(`peg_${i}_${side}`, 'iron', [x[0], top - 0.8, PEG_Z[0]], [x[1], top, PEG_Z[1]]);
    box(`lip_${i}_${side}`, 'iron', [x[0] + 0.15, top - 0.4, PEG_Z[0] + 0.1], [x[1] - 0.15, top + 0.6, PEG_Z[0] + 0.9]);
  });
});
const shape = { editor: { allAngles: false }, textureWidth: TEXUV, textureHeight: TEXUV, textures: { wood: 'modernarsenal:block/gunrack/wood', iron: 'modernarsenal:block/gunrack/iron', particle: 'modernarsenal:block/gunrack/wood' }, elements: els };
fs.mkdirSync(path.join(AS, 'shapes', 'block'), { recursive: true });
fs.writeFileSync(path.join(AS, 'shapes', 'block', 'gunrack.json'), JSON.stringify(shape, null, 1));

// connectivity (AABB touch / overlap)
{
  const par = els.map((_, i) => i); const find = (i) => (par[i] === i ? i : (par[i] = find(par[i])));
  for (let i = 0; i < els.length; i++) for (let j = i + 1; j < els.length; j++) {
    const a = els[i], b = els[j]; let ok = true;
    for (let k = 0; k < 3; k++) if (a.from[k] > b.to[k] + 0.02 || b.from[k] > a.to[k] + 0.02) ok = false;
    if (ok) par[find(i)] = find(j);
  }
  const comps = new Set(els.map((_, i) => find(i)));
  console.log('gunrack: ' + els.length + ' elements, ' + comps.size + ' connected component(s)');
  if (comps.size !== 1) process.exitCode = 1;
}

// ---------------------------------------------------------------- textures (32x32, deterministic)
const hash = (i, j, s) => { let h = Math.imul(i | 0, 374761393) ^ Math.imul(j | 0, 668265263) ^ Math.imul(s | 0, 1442695041); h = Math.imul(h ^ (h >>> 13), 1274126177); h ^= h >>> 16; return (h >>> 0) / 4294967296; };
const clamp = (v) => Math.max(0, Math.min(255, v));
function write(name, fn) {
  const W = 32, buf = Buffer.alloc(W * W * 4);
  for (let y = 0; y < W; y++) for (let x = 0; x < W; x++) { const c = fn(x, y); const o = (y * W + x) * 4; buf[o] = clamp(c[0]); buf[o + 1] = clamp(c[1]); buf[o + 2] = clamp(c[2]); buf[o + 3] = 255; }
  const dir = path.join(AS, 'textures', 'block', 'gunrack'); fs.mkdirSync(dir, { recursive: true });
  fs.writeFileSync(path.join(dir, name + '.png'), encodePng(W, W, buf));
}
// weathered planks: 4 horizontal boards of 8 px, per-board tint, long grain streaks, dark seams, a few knots
write('wood', (x, y) => {
  const board = Math.floor(y / 8), by = y % 8;
  const tint = (hash(board, 0, 5) - 0.5) * 22;
  const grain = (hash(Math.floor((x + board * 7) / 6), y, 9) - 0.5) * 16 + (hash(x, y, 3) - 0.5) * 7;
  let r = 112 + tint + grain, g = 82 + tint * 0.8 + grain * 0.8, b = 52 + tint * 0.6 + grain * 0.6;
  if (by === 0) { r -= 34; g -= 26; b -= 18; } else if (by === 7) { r -= 12; g -= 9; b -= 6; }
  const kx = (board * 13 + 9) % 32, ky = board * 8 + 4;
  if ((x - kx) * (x - kx) + (y - ky) * (y - ky) < 3.2) { r -= 30; g -= 24; b -= 16; }
  return [r, g, b];
});
write('iron', (x, y) => {
  const n = (hash(x, y, 21) - 0.5) * 14, s = (hash(Math.floor(x / 4), Math.floor(y / 4), 23) - 0.5) * 8;
  const v = 62 + n + s;
  return [v, v + 1, v + 4];
});

// ---------------------------------------------------------------- z-fight check (exit code 1 on any z-fight)
const { spawnSync } = require('child_process');
const z = spawnSync(process.execPath, [path.join(__dirname, 'modelgen', 'zfight.js'), path.join(AS, 'shapes', 'block')], { encoding: 'utf8' });
process.stdout.write(z.stdout || '');
if (z.status !== 0) { process.stderr.write(z.stderr || ''); process.exitCode = 1; }
