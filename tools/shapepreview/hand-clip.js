#!/usr/bin/env node
// v052-win21hand: first-person HAND-THROUGH-GUN audit. Solves the arms with the view-model emulator (viewmodel-emu.js + arms-emu.js, the
// same math as ArmsRig.cs) and tests every cuboid of the left hand (palm block, wrist cuff, thumb and finger segments; optionally the
// forearm and the right hand) against every visible cuboid of the gun with the separating-axis test (oriented boxes, rotations included).
// Penetration = the smallest overlap over the 15 SAT axes, in gun shape units (1/16 block): how far the two boxes would have to move
// apart to stop intersecting. 0 = touching or clear.
//   node tools/shapepreview/hand-clip.js [gun ...] [--states] [--clips] [--step 0.05] [--min 0.1] [--fore] [--right] [--derive] [--raw] [--json f]
// Default = visible-steel mode: the gun boxes that are not the held wood (WOOD below, default /^forend/) are cut by the wood boxes first
// (steel buried in a forend is hidden like the wood), so "steel" is how far the hand goes into steel that can be seen (barrels over a
// forend, the receiver, a rib); "wood" = the deepest box into the wood (the hand always sinks into its grip a little: the fingers' boxes
// are ~0.55 u thick, so 0.5 = a finger segment fully inside); tipTop / woodTop / steelTop = the highest finger vertex and the highest
// wood / steel box over the hand (shape u, anchor frame); leftOut = how far a finger's middle / tip segment stands out of the wood's
// near (left) face (> 0: the finger came through the wood or curled back round it). --raw: the plain penetration into any box.
// States: hip, ADS, half ADS, sprint, crouch, firing kick, four walk-bob phases (the motion translation the shoulders ride on), and with
// --clips every action clip of the gun (inspect and fire-mode included) at --step. Prints per state the deepest pair; --states lists all.
// The hand and fingers sit exactly on their anchor (+ clip key offset), so hip / ADS / bob / kick only differ through the anchor's ADS /
// sprint variants and the forearm (IK); the clips move the hand relative to the gun parts.
'use strict';
const VE = require('./viewmodel-emu.js');
const ARMS = require('./arms-emu.js');
const E = require('./vsemu.js');
const M = E.M;
const CFG = VE.CFG;
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = a => Math.hypot(a[0], a[1], a[2]);
const norm = a => { const l = len(a); return l > 1e-12 ? a.map(v => v / l) : null; };
const smooth = x => x * x * (3 - 2 * x);

/** triangles -> { name: { pts (unique vertices), axes (3 face / edge directions) } } in the given matrix's space */
function boxes(tris, mat, tag) {
  const by = new Map();
  for (const t of tris) { let b = by.get(t.name); if (!b) by.set(t.name, b = { name: t.name, tag, tris: [] }); b.tris.push(t); }
  const out = [];
  for (const b of by.values()) {
    const pts = [], seen = new Set();
    for (const t of b.tris) for (const p of t.p) { const q = M.pt(mat, p).slice(0, 3), k = q.map(v => v.toFixed(6)).join(','); if (!seen.has(k)) { seen.add(k); pts.push(q); } }
    const axes = [];
    const addAx = a => { const n = norm(a); if (n && !axes.some(x => Math.abs(dot(x, n)) > 0.999)) axes.push(n); };
    for (const t of b.tris) { const p = t.p.map(q => M.pt(mat, q).slice(0, 3)); addAx(cross(sub(p[1], p[0]), sub(p[2], p[0]))); }
    if (axes.length < 3) for (const t of b.tris) { const p = t.p.map(q => M.pt(mat, q).slice(0, 3)); addAx(sub(p[1], p[0])); addAx(sub(p[2], p[1])); }
    if (axes.length < 3 && axes.length === 2) addAx(cross(axes[0], axes[1]));
    out.push({ name: b.name, tag, pts, axes: axes.slice(0, 3) });
  }
  return out;
}
const proj = (pts, a) => { let lo = Infinity, hi = -Infinity; for (const p of pts) { const d = dot(p, a); if (d < lo) lo = d; if (d > hi) hi = d; } return [lo, hi]; };
/** SAT penetration depth of two convex boxes (0 = separated / touching) */
function sat(A, B) {
  let best = Infinity;
  const test = a => { const [a0, a1] = proj(A.pts, a), [b0, b1] = proj(B.pts, a); const o = Math.min(a1, b1) - Math.max(a0, b0); if (o < best) best = o; return o > 0; };
  for (const a of A.axes) if (!test(a)) return 0;
  for (const b of B.axes) if (!test(b)) return 0;
  for (const a of A.axes) for (const b of B.axes) { const c = norm(cross(a, b)); if (c && !test(c)) return 0; }
  return Math.max(0, best);
}
/** signed: > 0 = penetration depth as sat(); < 0 = the largest gap over the 15 axes (a lower bound of the distance between the boxes) */
function satSigned(A, B) {
  let best = Infinity, gap = -Infinity;
  const test = a => { const [a0, a1] = proj(A.pts, a), [b0, b1] = proj(B.pts, a); const o = Math.min(a1, b1) - Math.max(a0, b0); if (o < best) best = o; if (-o > gap) gap = -o; };
  for (const a of A.axes) test(a);
  for (const b of B.axes) test(b);
  for (const a of A.axes) for (const b of B.axes) { const c = norm(cross(a, b)); if (c) test(c); }
  return best > 0 ? best : -gap;
}
const aabb = bx => { const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity]; for (const p of bx.pts) for (let i = 0; i < 3; i++) { lo[i] = Math.min(lo[i], p[i]); hi[i] = Math.max(hi[i], p[i]); } return { lo, hi }; };
const overlapBox = (a, b) => a.lo[0] <= b.hi[0] && b.lo[0] <= a.hi[0] && a.lo[1] <= b.hi[1] && b.lo[1] <= a.hi[1] && a.lo[2] <= b.hi[2] && b.lo[2] <= a.hi[2];

let handMeshes = null;
const FINGER = /^(thumb|index|middle|ring|pinky)/;
/** one view-model state -> { hand: [boxes of the hand bones (bone, kind, h)], gun: [boxes], unit (eye -> shape u) } */
function scene(S, st, opt = {}) {
  if (!handMeshes) handMeshes = ARMS.boneMeshes(ARMS.OUTFITS.field);
  const ev = VE.evaluate(S, { ammo: 5, ...st });
  const restL = S.G.leftRest || (S.gl && S.G.anchors.gripLgl ? 'gripLgl' : S.foregrip && S.G.anchors.gripLfg ? 'gripLfg' : 'gripL');
  const motion = M.T(M.ident(), ev.mot.pos[0], ev.mot.pos[1], -ev.mot.pos[2]);
  const res = ARMS.solve({ CFG, cat: S.cat, gun: ev.m, partMats: ev.partMats, anchors: S.G.anchors, restL, scale: S.G.scale, motion, clip: ev.C, t: st.t || 0, sprint: smooth(st.sprint || 0), ads: smooth(st.ads || 0), adsShoulder: S.G.adsShoulder });
  const unit = 16 / S.G.scale;   // eye blocks -> gun shape units
  const gun = boxes(S.meshes.body, ev.m, 'body');
  for (const p of Object.keys(S.G.parts)) if (!ev.hidden(p) && S.meshes[p].length) gun.push(...boxes(S.meshes[p], ev.partMats[p], p));
  for (const g of gun) g.bb = aabb(g);
  const hands = opt.right ? ['L', 'R'] : ['L'];
  const hand = [];
  for (const h of hands) for (const [bone, m] of Object.entries(res[h].mats)) {
    if (!handMeshes[bone]) continue;
    const kind = bone === 'hand' ? 'hand' : FINGER.test(bone) ? 'finger' : 'arm';
    if (kind === 'arm' && !opt.fore) continue;
    if (bone === 'upper') continue;
    for (const hb of boxes(handMeshes[bone], m, bone)) { hb.h = h; hb.kind = kind; hb.bone = bone; hb.bb = aabb(hb); hand.push(hb); }
  }
  if (!opt.wood) return { hand, gun, unit, res, ev };
  // visible-steel mode: every box into the shape frame of the support anchor's base (gun or its part, shape units), and the gun boxes
  // that are not the held wood (opt.wood regex) cut by the wood boxes: steel buried in the wood (the barrels' lower halves inside a
  // forend) is as hidden as the wood itself, so only the steel OUTSIDE the wood counts (axis-aligned boxes; rotated ones are kept whole)
  const an = S.G.anchors[restL], bm = an && an.part && ev.partMats[an.part] ? ev.partMats[an.part] : ev.m;
  const cx = [0, 1, 2].map(i => [bm[i * 4], bm[i * 4 + 1], bm[i * 4 + 2]]), s2 = dot(cx[0], cx[0]), tr = [bm[12], bm[13], bm[14]];
  const toS = p => { const d = sub(p, tr); return cx.map(c => dot(c, d) / s2 * 16); };
  const conv = b => { const o = { ...b, pts: b.pts.map(toS), axes: b.axes.map(a => norm(cx.map(c => dot(c, a)))) }; o.bb = aabb(o); return o; };
  const aligned = b => b.axes.every(a => Math.max(...a.map(Math.abs)) > 0.9999);
  const corners = (lo, hi) => { const o = []; for (let c = 0; c < 8; c++) o.push([c & 1 ? hi[0] : lo[0], c & 2 ? hi[1] : lo[1], c & 4 ? hi[2] : lo[2]]); return o; };
  const UNIT = [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
  const cut = (box, w) => {   // box minus w, both AABBs -> up to 6 AABBs
    if (!(box.lo[0] < w.hi[0] && w.lo[0] < box.hi[0] && box.lo[1] < w.hi[1] && w.lo[1] < box.hi[1] && box.lo[2] < w.hi[2] && w.lo[2] < box.hi[2])) return [box];
    const out = []; let lo = box.lo.slice(), hi = box.hi.slice();
    for (let i = 0; i < 3; i++) {
      if (lo[i] < w.lo[i]) { const h2 = hi.slice(); h2[i] = w.lo[i]; out.push({ lo: lo.slice(), hi: h2 }); lo[i] = w.lo[i]; }
      if (hi[i] > w.hi[i]) { const l2 = lo.slice(); l2[i] = w.hi[i]; out.push({ lo: l2, hi: hi.slice() }); hi[i] = w.hi[i]; }
    }
    return out.filter(b => b.hi.every((v, i) => v - b.lo[i] > 1e-4));
  };
  const G2 = gun.map(conv), woods = G2.filter(b => opt.wood.test(b.name) && aligned(b)).map(b => b.bb);
  const gun2 = [];
  for (const b of G2) {
    if (opt.wood.test(b.name)) { b.wood = true; gun2.push(b); continue; }
    if (!aligned(b)) { gun2.push(b); continue; }
    let pieces = [b.bb]; for (const w of woods) pieces = pieces.flatMap(p => cut(p, w));
    for (const p of pieces) gun2.push({ name: b.name, tag: b.tag, pts: corners(p.lo, p.hi), axes: UNIT, bb: p });
  }
  return { hand: hand.map(conv).map((b, i) => Object.assign(b, { h: hand[i].h, kind: hand[i].kind, bone: hand[i].bone })), gun: gun2, unit: 1, res, ev, toS };
}
/** one view-model state -> list of { hand bone/elem, gun elem, depth (shape u) } above opt.min, deepest first */
function clipPairs(S, st, opt = {}) {
  const sc = scene(S, st, opt), out = [];
  for (const hb of sc.hand) for (const g of sc.gun) {
    if (!overlapBox(hb.bb, g.bb)) continue;
    const d = sat(hb, g) * sc.unit;
    if (d > (opt.min ?? 0.05)) out.push({ h: hb.h, kind: hb.kind, bone: hb.bone, elem: hb.name, gun: g.name + (g.wood ? '(wood)' : ''), part: g.tag, d, wood: !!g.wood });
  }
  out.sort((a, b) => b.d - a.d);
  return out;
}
/** the states of a gun: name -> state */
function statesOf(S, opt = {}) {
  const st = [['hip', {}], ['ads', { ads: 1 }], ['halfads', { ads: 0.5 }], ['sprint', { sprint: 1 }], ['halfsprint', { sprint: 0.5 }], ['crouch', { crouch: 1 }], ['kick', { kick: 1 }], ['adskick', { ads: 1, kick: 1 }]];
  const m = CFG.motion;
  for (const ph of [0.25, 0.5, 0.75, 1]) { const a = ph * 2 * Math.PI, bs = Math.sin(a), b2 = Math.sin(2 * a); st.push(['bob' + ph, { motion: { pos: [bs * m.bobX, b2 * m.bobY * 0.5 - Math.abs(bs) * m.bobY * 0.5, 0], rot: [0, 0, bs * m.bobRoll] } }]); }
  if (opt.clips) {
    const seen = new Set();
    for (const [role, name] of Object.entries(S.G.clips)) {
      if (!name || !CFG.clips[name] || seen.has(name)) continue; seen.add(name);
      for (let t = 0; t <= 1.0001; t += opt.step || 0.05) st.push([role + ':' + name + '@' + t.toFixed(2), { clip: name, t, shell: role.startsWith('shellInsert') ? 1 : 0 }]);
      if (opt.adsClips) for (let t = 0; t <= 1.0001; t += opt.step || 0.05) st.push(['ads ' + role + ':' + name + '@' + t.toFixed(2), { ads: 1, clip: name, t }]);
    }
  }
  return st;
}
/** held wood per gun (the support hand's part and the wood round it; steel buried in it is hidden): hand-clip scene opt.wood */
const WOOD = { ppsh: /^(forend|stock_fore)/, smle: /^(forend|handguard|stock_fore)/, kar98k: /^(forend|handguard)/, garand: /^(forend|handguard)/, marlin39a: /^forend/, marlin336: /^forend/ };
const woodOf = id => WOOD[id] || /^forend/;
/** one state, visible-steel mode -> { steel: [pairs into the steel outside the wood], wood: max depth into the wood, tipTop, woodTop,
 *  steelTop (shape u, the support anchor's frame: highest finger / thumb vertex, highest wood / steel box over the hand's x range) } */
function stateCheck(S, st, opt = {}) {
  const sc = scene(S, st, { ...opt, wood: opt.wood || woodOf(S.id) }), steel = [];
  let wood = 0, tipTop = -Infinity, woodTop = -Infinity, steelTop = -Infinity;
  const xlo = Math.min(...sc.hand.map(h => h.bb.lo[0])), xhi = Math.max(...sc.hand.map(h => h.bb.hi[0]));
  for (const hb of sc.hand) if (FINGER.test(hb.bone)) for (const p of hb.pts) tipTop = Math.max(tipTop, p[1]);
  let woodL = Infinity;
  for (const g of sc.gun) if (g.bb.lo[0] < xhi && g.bb.hi[0] > xlo && g.bb.hi[1] - g.bb.lo[1] > 0.05) { if (g.wood) { woodTop = Math.max(woodTop, g.bb.hi[1]); woodL = Math.min(woodL, g.bb.lo[2]); } else steelTop = Math.max(steelTop, g.bb.hi[1]); }
  // leftOut: how far a finger's middle / tip segment stands out of the wood's NEAR (left) face (shape u): the fingers wrap the far side,
  // so a finger segment left of the wood came through it (or curled back round it)
  let leftOut = -Infinity;
  for (const hb of sc.hand) if (/^(index|middle|ring|pinky)[23]$/.test(hb.bone)) for (const p of hb.pts) leftOut = Math.max(leftOut, woodL - p[2]);
  for (const hb of sc.hand) for (const g of sc.gun) {
    if (!overlapBox(hb.bb, g.bb)) continue;
    const d = sat(hb, g);
    if (g.wood) { wood = Math.max(wood, d); continue; }
    if (d > (opt.min ?? 0.05)) steel.push({ h: hb.h, kind: hb.kind, bone: hb.bone, elem: hb.name, gun: g.name, part: g.tag, d });
  }
  steel.sort((x, y) => y.d - x.d);
  return { steel, max: steel.length ? steel[0].d : 0, wood, tipTop, woodTop, steelTop, leftOut };
}
function audit(id, opt = {}) {
  const S = opt.S || VE.gunSetup(id, opt.atts || []);
  if (opt.anchors) S.G.anchors = { ...S.G.anchors, ...opt.anchors };
  const rows = [];
  for (const [name, st] of statesOf(S, opt)) {
    if (opt.raw) { const p = clipPairs(S, st, opt); rows.push({ name, pairs: p, max: p.length ? p[0].d : 0 }); continue; }
    const c = stateCheck(S, st, opt); rows.push({ name, pairs: c.steel, max: c.max, wood: c.wood, tipTop: c.tipTop, woodTop: c.woodTop, steelTop: c.steelTop, leftOut: c.leftOut });
  }
  return rows;
}
const fmtP = p => `${p.d.toFixed(2)} ${p.h}.${p.bone}/${p.elem} x ${p.part}.${p.gun}`;
if (require.main === module) {
  const args = process.argv.slice(2);
  const val = (n, d) => { const i = args.indexOf('--' + n); if (i < 0) return d; const v = args[i + 1]; args.splice(i, 2); return v; };
  const step = +val('step', 0.05), min = +val('min', 0.05), json = val('json', null), atts = (val('att', '') || '').split(',').filter(Boolean);
  const opt = { clips: args.includes('--clips'), adsClips: args.includes('--adsclips'), fore: args.includes('--fore'), right: args.includes('--right'), raw: args.includes('--raw'), step, min, atts };
  const all = {};
  const ids = args.filter(a => !a.startsWith('--'));
  const f2 = v => (v == null || !isFinite(v) ? '  -  ' : v.toFixed(2));
  for (const id of ids.length ? ids : ['win21', 'sawnoff', 'model70', 'marlin336', 'marlin39a', 'smle', 'ppsh', 'kar98k', 'garand', 'r870', 'spas12']) {
    const r = audit(id, { ...opt, anchors: args.includes('--derive') ? require('./derive-anchors.js').derive(id) : null });
    all[id] = r;
    const worst = r.reduce((a, b) => (b.max > a.max ? b : a), r[0]);
    const base = r.filter(x => !x.name.includes(':'));
    console.log(id.padEnd(10), opt.raw ? 'RAW (wood counted)' : 'steel outside the wood:', 'poses max', Math.max(...base.map(x => x.max)).toFixed(2), ' overall max', worst.max.toFixed(2), '@', worst.name, worst.pairs[0] ? '(' + fmtP(worst.pairs[0]) + ')' : '');
    const line = x => console.log('   ', x.name.padEnd(36), 'steel', x.max.toFixed(2), opt.raw ? '' : ` leftOut ${f2(x.leftOut)} wood ${f2(x.wood)} tipTop ${f2(x.tipTop)} woodTop ${f2(x.woodTop)} steelTop ${f2(x.steelTop)} `, x.pairs.slice(0, args.includes('--all') ? 99 : 3).map(fmtP).join(' | '));
    if (args.includes('--states')) r.forEach(line);
    else {   // the poses, then per clip its worst phase (steel, then tipTop)
      r.filter(x => !x.name.includes(':')).forEach(line);
      const per = {};
      for (const x of r.filter(q => q.name.includes(':'))) { const k = x.name.split('@')[0]; const p = per[k]; if (!p || x.max > p.max + 1e-6 || (Math.abs(x.max - p.max) < 1e-6 && x.tipTop > p.tipTop)) per[k] = x; }
      Object.values(per).forEach(line);
    }
  }
  if (json) require('fs').writeFileSync(json, JSON.stringify(all, null, 1));
}
module.exports = { clipPairs, scene, stateCheck, woodOf, audit, statesOf, sat, satSigned, boxes };
