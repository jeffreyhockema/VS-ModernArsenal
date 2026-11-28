#!/usr/bin/env node
// v051-hands3: grid search of a loading hand (derive-anchors.js 'shell' anchor of the Marlin 39A by default) that keeps the loose round
// VISIBLE while the clip carries it to the port. Per candidate frame (rise / yaw / roll of the metacarpals, back of the hand rolled about
// them) and hold point along the round (--atx), it renders the shell-insert clip at several phases in the emulator (640 x 360, the round
// magenta, gun and both arms as occluders) and counts the visible round pixels, plus the left wrist bend and arm stretch.
//   node tools/shapepreview/shell-search.js [id] [--clip tube-insert-front] [--ts 0.2,0.3,0.4,0.5] [--rise a:b:s] [--yaw a:b:s]
//        [--roll a:b:s] [--atx a:b:s] [--palm a:b:s] [--bendw 2] [--top 10]
// Cost = -min visible round px over the phases + bendw * max(0, wrist bend - 35) + 50 per 0.01 of stretch over 1.3.
'use strict';
const DA = require('./derive-anchors.js'), VE = require('./viewmodel-emu.js'), WA = require('./wrist-audit.js'), ARMS = require('./arms-emu.js');
const E = require('./vsemu.js'); const M = E.M, D2R = E.D2R;
const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const id = args[0] && !args[0].startsWith('--') ? args[0] : 'marlin39a';
const clipName = opt('clip', 'tube-insert-front'), ts = opt('ts', '0.2,0.3,0.4,0.5').split(',').map(Number), bendW = +opt('bendw', 2), top = +opt('top', 10);
const rng = s => { const [a, b, st] = s.split(':').map(Number); const o = []; for (let v = a; v <= b + 1e-9; v += st) o.push(+v.toFixed(4)); return o; };
const norm = a => { const l = Math.hypot(...a); return a.map(v => v / l); };
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
function rotAxis(v, a, deg) { const c = Math.cos(deg * D2R), s = Math.sin(deg * D2R), d = dot(a, v), cr = cross(a, v); return v.map((q, i) => q * c + cr[i] * s + a[i] * d * (1 - c)); }
function frame(rise, yaw, roll) {
  const X = norm([Math.cos(rise * D2R) * Math.cos(yaw * D2R), Math.sin(rise * D2R), Math.cos(rise * D2R) * Math.sin(yaw * D2R)]);
  const d = [0, -1, 0]; let Y = norm(d.map((v, i) => v - X[i] * dot(d, X)));
  return { X, Y: norm(rotAxis(Y, X, roll)) };
}
const S = VE.gunSetup(id), orig = { ...DA.SPECS[id] };
const base = { hand: 'L', elems: [orig.shell.elem || orig.shell], frame: 'box', at: [0.2, 0.3, 0.5], palm: 2.45, pose: 'pinch', part: 'shell', ...(typeof orig.shell === 'object' ? orig.shell : {}) };
delete base.elem;
let meshes = null;
function roundPx(st) {
  if (!meshes) meshes = ARMS.boneMeshes(ARMS.OUTFITS.field);
  const ev = VE.evaluate(S, { ammo: 3, ...st });
  const W = 640, H = 360, vp = [0, 0, W, H], proj = M.perspective(ev.fov * D2R, W / H, 0.069, 1000);
  const flat = (tris, c) => tris.map(t => ({ ...t, tex: null, col: c }));
  const cv = new E.Canvas(W, H, [0, 0, 0]);
  E.drawMesh(cv, flat(S.meshes.body, [255, 0, 0]), ev.m, proj, { viewport: vp, ambient: 1 });
  for (const p of Object.keys(S.G.parts)) if (!ev.hidden(p)) E.drawMesh(cv, flat(S.meshes[p], p === 'shell' ? [255, 0, 255] : [255, 0, 0]), ev.partMats[p], proj, { viewport: vp, ambient: 1 });
  const motion = M.T(M.ident(), ev.mot.pos[0], ev.mot.pos[1], -ev.mot.pos[2]);
  const res = ARMS.solve({ CFG: VE.CFG, cat: S.cat, gun: ev.m, partMats: ev.partMats, anchors: S.G.anchors, restL: 'gripL', scale: S.G.scale, motion, clip: ev.C, t: st.t || 0, sprint: 0, ads: 0 });
  for (const h of ['R', 'L']) for (const [b, m] of Object.entries(res[h].mats)) if (meshes[b]) E.drawMesh(cv, flat(meshes[b], [0, 255, 0]), m, proj, { viewport: vp, ambient: 1 });
  let n = 0; for (let i = 0; i < W * H; i++) if (cv.data[i * 4] === 255 && cv.data[i * 4 + 2] === 255) n++;
  return n;
}
function evalSpec(spec) {
  DA.SPECS[id] = { ...orig, shell: spec }; S.G.anchors = { ...S.G.anchors, shell: DA.derive(id).shell }; DA.SPECS[id] = { ...orig };
  let vis = Infinity, bend = 0, k = 0; const per = [];
  for (const t of ts) { const st = { clip: clipName, t, shell: 1 }; const px = roundPx(st), w = WA.measure(S, { ammo: 3, ...st }).L; per.push(px); vis = Math.min(vis, px); bend = Math.max(bend, w.bend); k = Math.max(k, w.stretch); }
  return { vis, per, bend, k, cost: -vis + bendW * Math.max(0, bend - 35) + 50 * Math.max(0, k - 1.3) / 0.01 };
}
const b0 = evalSpec(base);
console.log('BASE', JSON.stringify({ x: base.x, y: base.y, at: base.at, palm: base.palm }), 'round px', b0.per.join('/'), 'bend', b0.bend.toFixed(0), 'K', b0.k.toFixed(2));
const res = [];
for (const rise of rng(opt('rise', '-60:60:15'))) for (const yaw of rng(opt('yaw', '-60:90:15'))) for (const roll of rng(opt('roll', '-180:150:30')))
  for (const ax of rng(opt('atx', '0.2:0.2:1'))) for (const palm of rng(opt('palm', '2.45:2.45:1'))) {
    const { X, Y } = frame(rise, yaw, roll);
    const spec = { ...base, x: X.map(q => +q.toFixed(3)), y: Y.map(q => +q.toFixed(3)), at: [ax, base.at[1], base.at[2]], palm };
    res.push({ rise, yaw, roll, spec, ...evalSpec(spec) });
  }
res.sort((a, b) => a.cost - b.cost);
for (const r of res.slice(0, top)) console.log(`rise ${r.rise} yaw ${r.yaw} roll ${r.roll} cost ${r.cost.toFixed(0)} round px ${r.per.join('/')} bend ${r.bend.toFixed(0)} K ${r.k.toFixed(2)} ${JSON.stringify({ x: r.spec.x, y: r.spec.y, at: r.spec.at, palm: r.spec.palm })}`);
