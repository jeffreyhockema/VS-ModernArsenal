#!/usr/bin/env node
// v06p-ads: emulator audit of the ADS sight picture. Per gun (and optic): coverage of the centre region by the gun, the right hand
// and the left hand (separate renders), the nearest depth of each hand in that region, and the nearest arm point to the eye.
// Usage: node tools/shapepreview/ads-audit.js [--sheet out.png] [gun[:att,att] ...]
'use strict';
const path = require('path');
const E = require('./vsemu.js');
const VM = require('./viewmodel-emu.js');
const ARMS = require('./arms-emu.js');
const M = E.M;
let HAND = 'both';
const orig = ARMS.draw;
ARMS.draw = function (cv, ctx, proj, vp, outfit) {
  if (HAND === 'both') return orig(cv, ctx, proj, vp, outfit);
  const meshes = ARMS.boneMeshes(outfit), res = ARMS.solve(ctx);
  for (const hand of ['R', 'L']) { if (hand !== HAND) continue; for (const [b, m] of Object.entries(res[hand].mats)) { const t = meshes[b]; if (t && t.length) E.drawMesh(cv, t, m, proj, { viewport: vp, backTint: false, flipNormal: hand === 'L' }); } }
  return res;
};
const W = 640, H = 360, vp = [0, 0, W, H];
function render(S, st, hand, noGun) {
  HAND = hand;
  const cv = new E.Canvas(W, H, [0, 0, 0]);
  VM.drawTile(cv, vp, S, Object.assign({ ammo: 5, noFx: true }, st, hand === 'none' ? { noArms: true } : {}), '');
  return cv;
}
// centre region: middle 50 % of the width, middle 60 % of the height
const X0 = W * 0.25, X1 = W * 0.75, Y0 = H * 0.2, Y1 = H * 0.8;
function mask(cv) { const m = new Uint8Array(W * H); for (let i = 0; i < W * H; i++) m[i] = cv.z[i] < Infinity ? 1 : 0; return m; }
function stat(cv) {
  let n = 0, tot = 0, zmin = Infinity; const R = [W, H, 0, 0];
  for (let y = Y0 | 0; y < Y1; y++) for (let x = X0 | 0; x < X1; x++) { tot++; const z = cv.z[y * W + x]; if (z < Infinity) { n++; if (z < zmin) zmin = z; } }
  return { frac: n / tot, zmin };
}
function audit(spec) {
  const [id, a] = spec.split(':'); const atts = a ? a.split(',') : []; const S = VM.gunSetup(id, atts);
  // the tile draws the sky / ground as plain pixels, but the z-buffer is only written by meshes (the tile resets z per viewport)
  const st = { ads: 1 };
  const g = render(S, st, 'none'), r = render(S, st, 'R'), l = render(S, st, 'L');
  const sg = stat(g);
  // arm-only coverage = pixels where z < gun z by arm: render arms without the gun is not supported, so count arm pixels as (hand z-buffer filled where the gun-only z is infinite or farther)
  const cnt = (c) => { let n = 0, tot = 0, zmin = Infinity; for (let y = Y0 | 0; y < Y1; y++) for (let x = X0 | 0; x < X1; x++) { tot++; const i = y * W + x; if (c.z[i] < g.z[i]) { n++; if (c.z[i] < zmin) zmin = c.z[i]; } } return { frac: n / tot, zmin }; };
  return { id, atts, gun: sg.frac, R: cnt(r), L: cnt(l), cvs: { g, r, l } };
}
module.exports = { audit };
if (require.main === module) {
  const args = process.argv.slice(2);
  const si = args.indexOf('--sheet'); let sheet = null; if (si >= 0) { sheet = args[si + 1]; args.splice(si, 2); }
  const rows = [];
  for (const spec of args) { const r = audit(spec); rows.push(r); console.log((r.id + (r.atts.length ? '+' + r.atts.join(',') : '')).padEnd(22), 'gun', (r.gun * 100).toFixed(0).padStart(3) + '%', ' R', (r.R.frac * 100).toFixed(1).padStart(5) + '% z' + r.R.zmin.toFixed(3), ' L', (r.L.frac * 100).toFixed(1).padStart(5) + '% z' + r.L.zmin.toFixed(3)); }
}
/** Contact sheet: one ADS tile per spec (arms on), with the audit numbers under each label. */
module.exports.sheet = function (specs, file, cols = 4) {
  const tw = 480, th = 270, rows = Math.ceil(specs.length / cols);
  const cv = new E.Canvas(cols * tw + (cols + 1) * 4, rows * th + (rows + 1) * 4, [24, 26, 30]);
  specs.forEach((spec, i) => {
    const [id, a] = spec.split(':'); const S = VM.gunSetup(id, a ? a.split(',') : []);
    HAND = 'both';
    VM.drawTile(cv, [4 + (i % cols) * (tw + 4), 4 + Math.floor(i / cols) * (th + 4), tw, th], S, { ammo: 5, ads: 1, noFx: true }, spec);
  });
  cv.save(file);
};
if (require.main === module) { const a = process.argv.slice(2), si = a.indexOf('--sheet'); if (si >= 0) { const f = a[si + 1]; a.splice(si, 2); module.exports.sheet(a, f); console.log(f); } }
