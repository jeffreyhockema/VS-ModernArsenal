#!/usr/bin/env node
// v052-win21hand: orthographic box "blueprint" of the support hand on the gun, in the gun's shape frame (hand-clip.js scene, wood mode):
// BACK (looking down the bore from behind, as the shooter: y up, the gun's right on the right),
// SIDE (from the left: x forward to the left), TOP (x forward up). Gun boxes near the hand are drawn as outlines (wood
// brown, steel grey; steel buried in the wood is already cut away), the hand bones filled in their debug colours (hand red, thumb yellow,
// index green, middle cyan, ring purple, pinky white), drawn far to near, and the gun box outlines over them (wood orange, steel white;
// the BACK view shows only the boxes overlapping the hand's x range: the section there). One row per candidate spec (derive-anchors.js overrides).
//   node tools/shapepreview/hand-clip-ortho.js <id> <out.png> <label=jsonSpec> [...] [--key gripL] [--state '{"ads":1}'] [--pose name=json]
// --pose name=json: define / override a finger pose in memory (viewmodel.json arms.poses) before solving.
'use strict';
const DA = require('./derive-anchors.js'), VE = require('./viewmodel-emu.js'), HC = require('./hand-clip.js');
const E = require('./vsemu.js');
const args = process.argv.slice(2);
const val = (n, d) => { const i = args.indexOf('--' + n); if (i < 0) return d; const v = args[i + 1]; args.splice(i, 2); return v; };
const key = val('key', 'gripL'), st = JSON.parse(val('state', '{}')), wood = new RegExp(val('wood', '^forend'));
let pd; while ((pd = val('pose', null))) { const i = pd.indexOf('='); VE.CFG.arms.poses[pd.slice(0, i)] = JSON.parse(pd.slice(i + 1)); }
const [id, out, ...cands] = args;
const orig = { ...DA.SPECS[id] };
const COL = { hand: [210, 50, 50], thumb: [240, 220, 40], index: [40, 200, 60], middle: [40, 200, 200], ring: [170, 60, 220], pinky: [250, 250, 250] };
const colOf = b => COL[Object.keys(COL).find(k => b.startsWith(k))] || [255, 0, 255];
const SC = 48, VW = 7.5 * SC, VH = 5.5 * SC;   // px per shape unit, view size
function hull(pts) {
  pts = pts.slice().sort((a, b) => a[0] - b[0] || a[1] - b[1]);
  const cr = (o, a, b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
  const lo = [], up = [];
  for (const p of pts) { while (lo.length >= 2 && cr(lo[lo.length - 2], lo[lo.length - 1], p) <= 0) lo.pop(); lo.push(p); }
  for (const p of pts.reverse()) { while (up.length >= 2 && cr(up[up.length - 2], up[up.length - 1], p) <= 0) up.pop(); up.push(p); }
  return lo.slice(0, -1).concat(up.slice(0, -1));
}
function fillPoly(cv, poly, c, clip) {
  if (poly.length < 3) return;
  const ys = poly.map(p => p[1]), y0 = Math.max(clip[1], Math.floor(Math.min(...ys))), y1 = Math.min(clip[1] + clip[3] - 1, Math.ceil(Math.max(...ys)));
  for (let y = y0; y <= y1; y++) {
    const xs = [];
    for (let i = 0; i < poly.length; i++) { const a = poly[i], b = poly[(i + 1) % poly.length]; if ((a[1] <= y && b[1] > y) || (b[1] <= y && a[1] > y)) xs.push(a[0] + (y - a[1]) / (b[1] - a[1]) * (b[0] - a[0])); }
    xs.sort((a, b) => a - b);
    for (let k = 0; k + 1 < xs.length; k += 2) for (let x = Math.max(clip[0], Math.ceil(xs[k])); x <= Math.min(clip[0] + clip[2] - 1, xs[k + 1]); x++) cv.px(x, y, c);
  }
}
function strokePoly(cv, poly, c, clip) {
  for (let i = 0; i < poly.length; i++) {
    const a = poly[i], b = poly[(i + 1) % poly.length], n = Math.ceil(Math.hypot(b[0] - a[0], b[1] - a[1])) + 1;
    for (let k = 0; k <= n; k++) { const x = a[0] + (b[0] - a[0]) * k / n, y = a[1] + (b[1] - a[1]) * k / n; if (x >= clip[0] && y >= clip[1] && x < clip[0] + clip[2] && y < clip[1] + clip[3]) cv.px(x, y, c); }
  }
}
const rows = cands.map(c => { const i = c.indexOf('='); return [c.slice(0, i), JSON.parse(c.slice(i + 1))]; });
const cv = new E.Canvas(3 * (VW + 6) + 6, rows.length * (VH + 6) + 6, [24, 26, 30]);
rows.forEach(([label, o], r) => {
  DA.SPECS[id] = { ...orig, [key]: { ...orig[key], ...o } };
  const S = VE.gunSetup(id); S.G.anchors = { ...S.G.anchors, ...DA.derive(id) }; DA.SPECS[id] = { ...orig };
  const sc = HC.scene(S, { ammo: 5, ...st }, { wood });
  const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
  for (const b of sc.hand) if (b.kind !== 'arm') for (let i = 0; i < 3; i++) { lo[i] = Math.min(lo[i], b.bb.lo[i]); hi[i] = Math.max(hi[i], b.bb.hi[i]); }
  const c = lo.map((v, i) => (v + hi[i]) / 2);
  // views: [u axis, sign, v axis (up), depth axis, depth sign (larger = nearer)]
  const VIEWS = [['BACK (bore view from the shooter, gun right = right)', 2, 1, 1, 0, -1], ['SIDE (from the left, muzzle left)', 0, -1, 1, 2, -1], ['TOP (muzzle up, gun right = right)', 2, 1, 0, 1, 1]];
  VIEWS.forEach(([name, u, us, v, d, ds], k) => {
    const x0 = 6 + k * (VW + 6), y0 = 6 + r * (VH + 6), clip = [x0, y0, VW, VH];
    for (let y = y0; y < y0 + VH; y++) for (let x = x0; x < x0 + VW; x++) cv.px(x, y, [40, 44, 52]);
    const P = p => [x0 + VW / 2 + (p[u] - c[u]) * us * SC, y0 + VH / 2 - (p[v] - c[v]) * SC];
    // gun boxes near the hand (BACK view: only those overlapping the hand's x range = the section there), outlines drawn over the hand
    const near = b => b.bb.hi.every((q, i) => q > lo[i] - (k === 0 && i === 0 ? 0 : 1.5)) && b.bb.lo.every((q, i) => q < hi[i] + (k === 0 && i === 0 ? 0 : 1.5));
    const hand = sc.hand.filter(b => b.kind !== 'arm').sort((a, b2) => ds * ((a.bb.lo[d] + a.bb.hi[d]) - (b2.bb.lo[d] + b2.bb.hi[d])));
    for (const b of hand) { const poly = hull(b.pts.map(P)); fillPoly(cv, poly, colOf(b.bone), clip); strokePoly(cv, poly, colOf(b.bone).map(q => q * 0.55), clip); }
    for (const b of sc.gun.filter(near)) { const poly = hull(b.pts.map(P)); strokePoly(cv, poly, b.wood ? [235, 140, 50] : [235, 235, 245], clip); if (!b.wood) strokePoly(cv, poly.map(p => [p[0] + 1, p[1]]), [235, 235, 245], clip); }
    E.text(cv, (k === 0 ? label + '  ' : '') + name, x0 + 4, y0 + 4, [230, 230, 230], 1);
  });
});
cv.save(out); console.log(out);
