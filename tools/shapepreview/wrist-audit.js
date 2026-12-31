#!/usr/bin/env node
// v051-hands2: first-person LEFT wrist audit. For every long gun (or the ids given) it solves the arms with the view-model emulator
// (viewmodel-emu.js + arms-emu.js: the same math as ArmsRig.cs) and prints the support-hand wrist bend at the hip, ADS, half ADS and
// sprint and its maximum over every action clip of the gun, plus the left-arm stretch / reach gap and an ADS sight-picture check.
//   node tools/shapepreview/wrist-audit.js [gun ...] [--att m203] [--json out.json] [--clips] [--derive]
// Wrist bend = the angle between the forearm bone and the hand bone (metacarpal axis). ext = extension (+, towards the back of the
// hand) / flexion (-); dev = ulnar (+, towards the little finger) / radial (-) deviation; both as asin of the hand axis' component on
// the forearm's dorsal / ulnar axis (so ext^2 + dev^2 ~ bend^2 for small bends).
// ADS check ("above"): left-hand pixels (hand + fingers, visible, 640x360 ADS frame) that stand ABOVE the gun's top silhouette in their
// column (above the sight line where no gun is drawn): fingertips poking up beside the sights.
'use strict';
const path = require('path');
const VE = require('./viewmodel-emu.js');
const ARMS = require('./arms-emu.js');
const E = require('./vsemu.js');
const M = E.M, D2R = E.D2R;
const CFG = VE.CFG;
const norm = a => { const l = Math.hypot(...a) || 1; return a.map(v => v / l); };
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const col = (m, i) => norm([m[i * 4], m[i * 4 + 1], m[i * 4 + 2]]);
const smooth = x => x * x * (3 - 2 * x);
const DEG = r => r / D2R;

const LONG = ['mp5', 'ump45', 'm4a1', 'ak47', 'scarh', 'r870', 'spas12', 'm40a3', 'barrett', 'm249', 'm79', 'marlin39a', 'marlin336', 'win21', 'mg42', 'model70', 'garand', 'bar', 'thompson', 'lewis', 'smle', 'ppsh', 'mp40', 'mosin', 'svd', 'kar98k'];

function ctxFor(S, st) {
  const ev = VE.evaluate(S, st);
  const restL = S.G.leftRest || (S.gl && S.G.anchors.gripLgl ? 'gripLgl' : S.foregrip && S.G.anchors.gripLfg ? 'gripLfg' : 'gripL');
  const motion = M.T(M.ident(), ev.mot.pos[0], ev.mot.pos[1], -ev.mot.pos[2]);
  return { ev, ctx: { CFG, cat: S.cat, gun: ev.m, partMats: ev.partMats, anchors: S.G.anchors, restL, scale: S.G.scale, motion, clip: ev.C, t: st.t || 0, sprint: smooth(st.sprint || 0), ads: smooth(st.ads || 0), adsShoulder: S.G.adsShoulder } };
}
/** wrist bend of one hand from the solved bone matrices */
function wrist(r, hand = 'L') {
  const mir = hand === 'L' ? -1 : 1;
  const Xf = col(r.mats.fore, 0), Yf = col(r.mats.fore, 1), Zf = norm(cross(Xf, Yf).map(v => v * mir));
  const Xh = col(r.mats.hand, 0);
  return { bend: DEG(Math.acos(Math.max(-1, Math.min(1, dot(Xh, Xf))))), ext: DEG(Math.asin(dot(Xh, Yf))), dev: DEG(Math.asin(dot(Xh, Zf))), stretch: r.stretch, gap: r.reach * 16 };
}
function measure(S, st) { const { ctx } = ctxFor(S, st); const res = ARMS.solve(ctx); return { L: wrist(res.L, 'L'), R: wrist(res.R, 'R') }; }

let handMeshes = null;
/** ADS sight-picture check: count of visible left-hand pixels above the gun's top silhouette (see header) */
function adsAbove(S, st = { ads: 1 }, opt = {}) {
  if (!handMeshes) handMeshes = ARMS.boneMeshes(ARMS.OUTFITS.field);
  const { ev, ctx } = ctxFor(S, { ammo: 5, ...st });
  const res = ARMS.solve(ctx);
  const W = 640, H = 360, vp = [0, 0, W, H];
  const proj = M.perspective(ev.fov * D2R, W / H, 0.069, 1000);
  const flat = (tris, c) => tris.map(t => ({ ...t, tex: null, col: c }));
  const gun = new E.Canvas(W, H, [0, 0, 0]);
  const parts = Object.keys(S.G.parts).filter(p => !ev.hidden(p));
  E.drawMesh(gun, flat(S.meshes.body, [255, 0, 0]), ev.m, proj, { viewport: vp, ambient: 1 });
  for (const p of parts) E.drawMesh(gun, flat(S.meshes[p], [255, 0, 0]), ev.partMats[p], proj, { viewport: vp, ambient: 1 });
  const top = new Array(W).fill(H / 2);
  for (let x = 0; x < W; x++) for (let y = 0; y < H; y++) if (gun.data[(y * W + x) * 4] === 255) { top[x] = y; break; }
  // combined frame: gun + left upper/fore arm (occluders) red, right arm blue (v051-hands3: rvis = its visible pixels), left hand + fingers green
  for (const [b, m] of Object.entries(res.R.mats)) if (handMeshes[b]) E.drawMesh(gun, flat(handMeshes[b], [0, 0, 255]), m, proj, { viewport: vp, ambient: 1 });
  for (const [b, m] of Object.entries(res.L.mats)) if (handMeshes[b]) E.drawMesh(gun, flat(handMeshes[b], b === 'upper' || b === 'fore' ? [255, 0, 0] : [0, 255, 0]), m, proj, { viewport: vp, ambient: 1 });
  // win = the sight window (90 x 60 px round the crosshair: front sight, post, aperture); hiY = rows below the crosshair of the
  // highest visible hand pixel (negative = above it)
  let above = 0, hiY = H, vis = 0, win = 0, rvis = 0;
  for (let x = 0; x < W; x++) for (let y = 0; y < H; y++) {
    const o = (y * W + x) * 4; if (gun.data[o + 2] === 255 && gun.data[o] === 0 && gun.data[o + 1] === 0) rvis++;
    if (!(gun.data[o + 1] === 255 && gun.data[o] === 0)) continue;
    vis++; if (y < top[x]) above++; if (y < hiY) hiY = y; if (Math.abs(x - W / 2) < 45 && Math.abs(y - H / 2) < 30) win++;
  }
  if (opt.save) gun.save(opt.save);
  return { above, vis, win, hiY: hiY - H / 2, rvis };
}

const isRest = k => !k || !k.at || k.at === 'rest' || /^gripL/.test(k.at);
/** is the left hand on its rest anchor (gripL) at clip time t (no left track, or both neighbouring keys on rest)? */
function onRest(keys, t) {
  if (!keys || !keys.length) return true;
  if (t <= keys[0].t) return isRest(keys[0]);
  for (let i = 0; i + 1 < keys.length; i++) if (t <= keys[i + 1].t) return isRest(keys[i]) && isRest(keys[i + 1]);
  return isRest(keys[keys.length - 1]);
}
/** fingertip clearance: how far (shape units) the highest left finger / thumb vertex stands above the top of the held part (the gripL
 *  elements of derive-anchors.js), in the gun frame at the hip. > 0 = the fingers poke out over the top of the handguard / forend
 *  (seen when the gun is canted, e.g. in sprint, or from the side). */
function tipAbove(S, elems, key = 'gripL', st = {}) {   // v051-hands3: st = the pose ({ sprint: 1 }: the anchor's sprint variant)
  if (!handMeshes) handMeshes = ARMS.boneMeshes(ARMS.OUTFITS.field);
  const { ev, ctx } = ctxFor(S, { ammo: 5, ...st });
  const res = ARMS.solve(ctx);
  const an = S.G.anchors[key], base = an && an.part ? ev.partMats[an.part] : ev.m;
  const cx = [0, 1, 2].map(i => [base[i * 4], base[i * 4 + 1], base[i * 4 + 2]]), s2 = dot(cx[0], cx[0]), t = [base[12], base[13], base[14]];
  const toGun = p => { const d = [p[0] - t[0], p[1] - t[1], p[2] - t[2]]; return cx.map(c => dot(c, d) / s2 * 16); };
  let top = -Infinity; for (const m of Object.values(S.meshes)) for (const tr of m) if (elems.includes(tr.name)) for (const p of tr.p) top = Math.max(top, p[1] * 16);
  let hi = -Infinity;
  for (const [b, m] of Object.entries(res.L.mats)) if (/^(thumb|index|middle|ring|pinky)/.test(b) && handMeshes[b]) for (const tr of handMeshes[b]) for (const p of tr.p) hi = Math.max(hi, toGun(M.pt(m, p))[1]);
  return hi - top;
}

/** every clip role of the gun -> max left-wrist bend over t (and where; rest = only while the left hand holds gripL), max stretch / gap */
function clipScan(S, step = 0.02) {
  const out = {};
  const seen = new Set();
  for (const [role, name] of Object.entries(S.G.clips)) {
    if (!name || !CFG.clips[name] || seen.has(name)) continue;
    seen.add(name);
    if (['inspect', 'firemode'].includes(role)) continue;
    const keys = (CFG.clips[name].hands || {}).L;
    let mx = null, mr = null, st = 0, gap = 0;
    for (let t = 0; t <= 1.0001; t += step) {
      const w = measure(S, { ammo: 5, clip: name, t, shell: role.startsWith('shellInsert') ? 1 : 0 }).L;
      if (!mx || w.bend > mx.bend) mx = { ...w, t };
      if (onRest(keys, t) && (!mr || w.bend > mr.bend)) mr = { ...w, t };
      st = Math.max(st, w.stretch); gap = Math.max(gap, w.gap);
    }
    out[role + ':' + name] = { bend: mx.bend, ext: mx.ext, dev: mx.dev, t: mx.t, rest: mr, stretch: st, gap };
  }
  return out;
}

function audit(id, atts = [], opt = {}) {
  const S = opt.S || VE.gunSetup(id, atts);
  if (opt.anchors) S.G.anchors = { ...S.G.anchors, ...opt.anchors };
  const st = { ammo: 5 };
  const r = {
    hip: measure(S, st).L, ads: measure(S, { ...st, ads: 1 }).L, half: measure(S, { ...st, ads: 0.5 }).L, sprint: measure(S, { ...st, sprint: 1 }).L,
  };
  if (!opt.noAds) r.sight = adsAbove(S);
  if (opt.clips) r.clips = clipScan(S);
  return r;
}

const f0 = v => v.toFixed(0).padStart(4), f2 = v => v.toFixed(2);
const fmtW = w => `${f0(w.bend)} (${f0(w.ext)}/${f0(w.dev)})`;
if (require.main === module) {
  const args = process.argv.slice(2);
  const ai = args.indexOf('--att'); let atts = []; if (ai >= 0) { atts = args[ai + 1].split(','); args.splice(ai, 2); }
  const ji = args.indexOf('--json'); let json = null; if (ji >= 0) { json = args[ji + 1]; args.splice(ji, 2); }
  const clips = args.includes('--clips'), fresh = args.includes('--derive'); const ids = args.filter(a => !a.startsWith('--'));
  const all = {};
  for (const id of ids.length ? ids : LONG) {
    // --derive: anchors from derive-anchors.js as it is now (not from viewmodel.json): check a change before --write
    const r = audit(id, atts, { clips, anchors: fresh ? require('./derive-anchors.js').derive(id) : null }); all[id + (atts.length ? '+' + atts.join('+') : '')] = r;
    console.log(id.padEnd(10), 'hip', fmtW(r.hip), ' ads', fmtW(r.ads), ' half', fmtW(r.half), ' sprint', fmtW(r.sprint), ' K hip/ads', f2(r.hip.stretch), f2(r.ads.stretch), ' gap', f2(r.hip.gap), f2(r.ads.gap), ' ADS hand px vis', r.sight.vis, 'above', r.sight.above, 'win', r.sight.win, 'hiY', r.sight.hiY, 'R vis', r.sight.rvis);
    if (clips) for (const [k, c] of Object.entries(r.clips)) console.log('   ', k.padEnd(36), 'on gripL', c.rest ? fmtW(c.rest) + ' @ ' + c.rest.t.toFixed(2) : '   -          ', ' any', fmtW(c), '@', c.t.toFixed(2), ' K', f2(c.stretch), ' gap', f2(c.gap));
  }
  if (json) require('fs').writeFileSync(json, JSON.stringify(all, null, 1));
}
module.exports = { tipAbove, audit, measure, adsAbove, clipScan, LONG };
