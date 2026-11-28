#!/usr/bin/env node
// v051-hands3: grid search of a PER-POSE anchor variant (derive-anchors.js spec key 'ads' or 'sprint', see withVariants) for one or more
// guns: the hand frame of that pose (rise / yaw / roll like wrist-search.js) and optionally the hold point along the part (--atx). The
// hip anchor is not touched (a variant only acts at ADS / sprint weights > 0), so the hip numbers cannot regress.
//   node tools/shapepreview/pose-search.js <id,id,...> --pose ads|sprint [--key gripL] [--top 10] [--rise a:b:s] [--yaw a:b:s]
//        [--roll a:b:s] [--atx a:b:s] [--aty a:b:s] [--wrap 25] [--palm 0.6] [--yz 0.3] [--yzmin -1] [--yy 0.3] [--sightw 1] [--tipw 8]
//        [--nearw 0.05] [--rvisw 0] [--fix '{"palm":2}'] [--norax] [--cfg '{"marlin39a":{"adsDist":0.14}}']
// --key gripR: the firing hand (frame from rise / yaw / roll with the back of the hand to the right); --rvisw: penalty per 100 visible
// right-arm pixels at ADS (the firing glove in the sight picture); --turnw / --shiftw: penalty per degree the variant turns the hand / per
// shape unit it moves the wrist away from the hip anchor (a smaller change reads as the same grip shifting, not a new one); --winw: penalty
// per hand pixel in the ADS sight window (90 x 60 px round the crosshair) beyond the base frame's (--abswin: every pixel); --target deg:
// treat the bend as a bound (3 per degree above it) so the other terms (--turnw: the smallest turn from the hip hand) pick the frame.
// Cost per gun: max(bend at the pose, bend half-way into it, bend of the cycle clip at ADS (--pose ads)) + penalties: ADS hand pixels above
// the gun / in the sight window beyond the base frame (--sightw per 100 px), fingertips above the held part in the pose (--tipw per unit,
// sprint), arm near-plane cuts at ADS (--nearw per px), stretch over 1.3 (always 100 per 0.01) and any reach gap (100 per unit).
// --cfg: in-memory overrides of guns.<id> in viewmodel.json (try an adsDist / adsFov before writing it); --fix: overrides of the variant spec.
'use strict';
const DA = require('./derive-anchors.js'), WA = require('./wrist-audit.js'), VE = require('./viewmodel-emu.js'), NC = require('./near-clip.js');
const D2R = Math.PI / 180;
const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
if (!args[0] || args[0].startsWith('--')) { console.error('usage: pose-search.js <id,id,...> --pose ads|sprint [options] (see the header)'); process.exit(2); }
const ids = args[0].split(','), pose = opt('pose', 'ads'), key = opt('key', 'gripL');
const rng = s => { if (s == null) return [null]; const [a, b, st] = s.split(':').map(Number); const o = []; for (let v = a; v <= b + 1e-9; v += st) o.push(+v.toFixed(4)); return o; };
const fix = JSON.parse(opt('fix', '{}')), cfg = JSON.parse(opt('cfg', '{}'));
for (const [id, o] of Object.entries(cfg)) Object.assign(VE.CFG.guns[id], o);
const target = opt('target', null) != null ? +opt('target') : null, winW = +opt('winw', 0.2), absWin = args.includes('--abswin'), turnW = +opt('turnw', 0), shiftW = +opt('shiftw', 0), rvisW = +opt('rvisw', 0), sightW = +opt('sightw', 1), tipW = +opt('tipw', pose === 'sprint' ? 8 : 0), nearW = +opt('nearw', 0.05), top = +opt('top', 10);
const wrapMin = +opt('wrap', 25), palmMax = +opt('palm', 0.6), yzMax = +opt('yz', 0.3), yzMin = +opt('yzmin', -1), yyMax = +opt('yy', 0.3);
const rax = args.includes('--norax') ? undefined : [1, 0, 0];
const norm = a => { const l = Math.hypot(...a); return a.map(v => v / l); };
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
function rotAxis(v, a, deg) { const c = Math.cos(deg * D2R), s = Math.sin(deg * D2R), d = dot(a, v), cr = cross(a, v); return v.map((q, i) => q * c + cr[i] * s + a[i] * d * (1 - c)); }
function frame(rise, yaw, roll, right) {
  const X = norm([Math.cos(rise * D2R) * Math.cos(yaw * D2R), Math.sin(rise * D2R), Math.cos(rise * D2R) * Math.sin(yaw * D2R)]);
  const d = right ? [0, 0, 1] : [0, -1, 0]; let Y = norm(d.map((v, i) => v - X[i] * dot(d, X)));
  return { X, Y: norm(rotAxis(Y, X, roll)) };
}
const ST = pose === 'ads' ? [{ ads: 1 }, { ads: 0.5 }] : [{ sprint: 1 }, { sprint: 0.5 }];
const G = ids.map(id => {
  const S = VE.gunSetup(id), orig = { ...DA.SPECS[id] }, base = orig[key];
  const cyc = pose === 'ads' && S.G.clips.cycle && VE.CFG.clips[S.G.clips.cycle] ? S.G.clips.cycle : null;
  const g = { id, S, orig, base, cyc, right: base.hand === 'R' };
  apply(g, null); g.s0 = WA.adsAbove(S); g.a0 = S.G.anchors[key]; return g;
});
function apply(g, variant) {
  DA.SPECS[g.id] = { ...g.orig, [key]: variant ? { ...g.base, [pose]: variant } : g.base };
  const an = DA.derive(g.id);
  g.S.G.anchors = { ...g.S.G.anchors, [key]: an[key] };
  if (key === 'gripR' && an.lever) g.S.G.anchors.lever = an.lever;   // the lever anchor is gripR carried by the lever (derive())
  DA.SPECS[g.id] = { ...g.orig };
}
function measureAll(g) {
  const S = g.S, w = ST.map(st => WA.measure(S, { ammo: 5, ...st })), hand = g.right ? 'R' : 'L';
  let cyc = 0; if (g.cyc) for (let t = 0; t <= 1.0001; t += 0.1) cyc = Math.max(cyc, WA.measure(S, { ammo: 5, ads: 1, clip: g.cyc, t })[hand].bend);
  const sg = pose === 'ads' ? WA.adsAbove(S) : null;
  const nc = pose === 'ads' ? NC.nearClip(S, { ads: 1 }) : null;
  const tip = !g.right && g.base.elems ? WA.tipAbove(S, g.base.elems, key, ST[0]) : 0;
  const v = g.S.G.anchors[key][pose] || g.a0, ang = (p, q) => Math.acos(Math.max(-1, Math.min(1, dot(norm(p), norm(q))))) / D2R;
  const turn = Math.max(ang(v.x, g.a0.x), ang(v.y, g.a0.y)), shift = Math.hypot(...v.pos.map((q, i) => q - g.a0.pos[i]));   // how far the hand moves from its hip anchor
  return { a: w[0][hand], h: w[1][hand], cyc, sg, nc, tip, turn, shift };
}
function cost(g, m) {
  const worst = Math.max(m.a.bend, m.h.bend, m.cyc);
  let c = target != null ? 3 * Math.max(0, worst - target) + 0.02 * worst : worst + 0.15 * (m.a.bend + m.h.bend);   // --target: a bound, not an objective
  if (m.sg) c += sightW * Math.max(0, m.sg.above - g.s0.above) / 100 + winW * (absWin ? m.sg.win : Math.max(0, m.sg.win - g.s0.win));
  if (m.nc) c += nearW * m.nc.arms;
  if (m.sg) c += rvisW * m.sg.rvis / 100;
  c += tipW * Math.max(0, m.tip) + turnW * m.turn + shiftW * m.shift;
  c += 100 * Math.max(0, Math.max(m.a.stretch, m.h.stretch) - 1.3) / 0.01 + 100 * Math.max(m.a.gap, m.h.gap);
  return c;
}
const f0 = w => `${w.bend.toFixed(0)}(${w.ext.toFixed(0)}/${w.dev.toFixed(0)})`;
const line = (g, m) => `   ${g.id.padEnd(9)} ${pose} ${f0(m.a)} half ${f0(m.h)}${g.cyc ? ' cycle ' + m.cyc.toFixed(0) : ''} turn ${m.turn.toFixed(0)} shift ${m.shift.toFixed(2)} K ${m.a.stretch.toFixed(2)} gap ${m.a.gap.toFixed(2)} tip ${m.tip.toFixed(2)}` +
  (m.sg ? ` sight ${m.sg.above}/${m.sg.win}/${m.sg.hiY} (base ${g.s0.above}/${g.s0.win}) Rvis ${m.sg.rvis}` : '') + (m.nc ? ` near ${m.nc.gun}/${m.nc.arms}` : '');
for (const g of G) { apply(g, null); console.log('BASE (no variant)', line(g, measureAll(g))); }
const res = [];
for (const rise of rng(opt('rise', '-10:60:10'))) for (const yaw of rng(opt('yaw', g0yaw()))) {
  for (const roll of rng(opt('roll', '-90:90:15'))) {
    const { X, Y } = frame(rise, yaw, roll, G[0].right);
    if (!G[0].right) {
      const wrap = Math.acos(Math.cos(rise * D2R) * Math.cos(yaw * D2R)) / D2R;
      if (wrap < wrapMin || Math.abs(Y[0]) > palmMax || Y[2] > yzMax || Y[2] < yzMin || Y[1] > yyMax) continue;
    }
    for (const ax of rng(opt('atx', null))) for (const ay of rng(opt('aty', null))) {
      const v = { x: X.map(q => +q.toFixed(3)), y: Y.map(q => +q.toFixed(3)), ...(G[0].right ? {} : { rAxis: rax }), ...fix };
      if (ax != null || ay != null) v.at = [ax ?? G[0].base.at[0], ay ?? G[0].base.at[1], G[0].base.at[2]];
      const per = G.map(g => { apply(g, v); const m = measureAll(g); return { m, c: cost(g, m) }; });
      res.push({ rise, yaw, roll, v, per, cost: Math.max(...per.map(p => p.c)) + 0.2 * per.reduce((a, p) => a + p.c, 0) / per.length });
    }
  }
}
function g0yaw() { return G[0].right ? '-60:60:15' : '0:80:10'; }
res.sort((a, b) => a.cost - b.cost);
for (const r of res.slice(0, top)) {
  console.log(`rise ${r.rise} yaw ${r.yaw} roll ${r.roll} cost ${r.cost.toFixed(1)} ${JSON.stringify(r.v)}`);
  G.forEach((g, i) => console.log(line(g, r.per[i].m)));
}
