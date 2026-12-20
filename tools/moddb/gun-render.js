#!/usr/bin/env node
/*
 * Transparent, anti-aliased PNG of a gun's real in-game model and textures (the meshes of tools/shapepreview), for the ModDB logo.
 *   node tools/moddb/gun-render.js <gun id> <out.png> [--w 1400] [--yaw 0] [--pitch 12] [--flip 1]
 * The gun lies along the width, muzzle to the right (--flip 1: to the left); the image is cropped to it. yaw turns the muzzle towards (+)
 * or away from the viewer, pitch > 0 looks down on it.
 */
'use strict';
const path = require('path');
const { execFileSync } = require('child_process');
const E = require('../shapepreview/vsemu.js');
const R = require('../shapepreview/emu-render.js');

const [id, out, ...rest] = process.argv.slice(2);
const o = { w: 1400, yaw: 0, pitch: 12, flip: 0 };
for (let i = 0; i < rest.length; i += 2) o[rest[i].slice(2)] = +rest[i + 1];
const item = R.modItems().find(m => m.code === 'gun-' + id);
const it = R.resolveItem(item.file, item.code, item.vars, 'modernarsenal');
const tris = R.meshOf(it);
const SS = 3, D = Math.PI / 180, M = E.M;

// view: look along -Z at the XY plane, muzzle (the far X end of the long axis) to the right
let m = M.ident();
m = M.RX(m, o.pitch * D); m = M.RY(m, o.yaw * D + (o.flip ? Math.PI : 0));
const pts = tris.flatMap(t => t.p.map(p => M.pt(m, p)));
const lo = [0, 1, 2].map(i => Math.min(...[].concat(pts.map(p => p[i])).slice(0, 1))), hi = lo.slice();
for (const p of pts) for (let i = 0; i < 3; i++) { if (p[i] < lo[i]) lo[i] = p[i]; if (p[i] > hi[i]) hi[i] = p[i]; }
const k = (o.w - 8) * SS / (hi[0] - lo[0]);
const W = o.w * SS, H = Math.ceil(((hi[1] - lo[1]) * k) / SS + 8) * SS;
const z = new Float32Array(W * H).fill(-Infinity), px = new Float32Array(W * H * 3);
const norm = v => { const l = Math.hypot(...v) || 1; return v.map(q => q / l); };
const KEY = norm([-0.35, 0.75, 0.6]), RIM = norm([0.6, 0.5, -0.4]);
for (const t of tris) {
  const p = t.p.map(q => M.pt(m, q));
  const a = [0, 1, 2].map(i => p[1][i] - p[0][i]), b = [0, 1, 2].map(i => p[2][i] - p[0][i]);
  const n = norm([a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]);
  const dot = l => Math.max(0, n[0] * l[0] + n[1] * l[1] + n[2] * l[2]);
  const key = 0.62 + 0.75 * dot(KEY), rim = 0.35 * dot(RIM);
  const s = p.map(q => [(q[0] - lo[0]) * k + 4 * SS, (hi[1] - q[1]) * k + 4 * SS, q[2]]);
  const den = (s[1][1] - s[2][1]) * (s[0][0] - s[2][0]) + (s[2][0] - s[1][0]) * (s[0][1] - s[2][1]);
  if (Math.abs(den) < 1e-9) continue;
  const x0 = Math.max(0, Math.floor(Math.min(s[0][0], s[1][0], s[2][0]))), x1 = Math.min(W - 1, Math.ceil(Math.max(s[0][0], s[1][0], s[2][0])));
  const y0 = Math.max(0, Math.floor(Math.min(s[0][1], s[1][1], s[2][1]))), y1 = Math.min(H - 1, Math.ceil(Math.max(s[0][1], s[1][1], s[2][1])));
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) {
    const w1 = ((s[1][1] - s[2][1]) * (x + 0.5 - s[2][0]) + (s[2][0] - s[1][0]) * (y + 0.5 - s[2][1])) / den;
    const w2 = ((s[2][1] - s[0][1]) * (x + 0.5 - s[2][0]) + (s[0][0] - s[2][0]) * (y + 0.5 - s[2][1])) / den, w3 = 1 - w1 - w2;
    if (w1 < -1e-6 || w2 < -1e-6 || w3 < -1e-6) continue;
    const d = w1 * s[0][2] + w2 * s[1][2] + w3 * s[2][2], i = y * W + x;
    if (d <= z[i]) continue;
    let c = t.col || [128, 128, 128];
    if (t.tex && t.uv) {
      const u = w1 * t.uv[0][0] + w2 * t.uv[1][0] + w3 * t.uv[2][0], v = w1 * t.uv[0][1] + w2 * t.uv[1][1] + w3 * t.uv[2][1];
      const tx = Math.min(t.tex.w - 1, Math.max(0, Math.floor(u * t.tex.w - 1e-6))), ty = Math.min(t.tex.h - 1, Math.max(0, Math.floor(v * t.tex.h - 1e-6)));
      const q = (ty * t.tex.w + tx) * 4; if (t.tex.data[q + 3] < 8) continue;
      c = [t.tex.data[q], t.tex.data[q + 1], t.tex.data[q + 2]];
    }
    z[i] = d;
    px[i * 3] = c[0] * key + 255 * rim * 0.30; px[i * 3 + 1] = c[1] * key + 200 * rim * 0.30; px[i * 3 + 2] = c[2] * key + 120 * rim * 0.30;
  }
}
const w = o.w, h = H / SS, data = Buffer.alloc(w * h * 4);
for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
  let r = 0, g = 0, b = 0, a = 0;
  for (let j = 0; j < SS; j++) for (let i = 0; i < SS; i++) { const q = (y * SS + j) * W + x * SS + i; if (z[q] > -Infinity) { a++; r += Math.min(255, px[q * 3]); g += Math.min(255, px[q * 3 + 1]); b += Math.min(255, px[q * 3 + 2]); } }
  const q = (y * w + x) * 4; if (a) { data[q] = r / a; data[q + 1] = g / a; data[q + 2] = b / a; data[q + 3] = 255 * a / (SS * SS); }
}
require('fs').mkdirSync(path.dirname(path.resolve(out)), { recursive: true });
require('fs').writeFileSync(out, E.encodePng({ w, h, data }));
console.log(`${out} ${w}x${h}`);
