// First-person arms for the view-model emulator. Mirrors Firearms/Client/ViewModel/ArmsRig.cs + ArmsPose.cs (same config,
// same solve): hand targets from the gun anchors (config/viewmodel.json guns.<id>.anchors, derive-anchors.js) or the clip
// hand tracks, two-bone IK from a fixed shoulder (eye space, moves with sway/bob) with an elbow pole, finger poses.
'use strict';
const fs = require('fs'), path = require('path');
const E = require('./vsemu.js');
const M = E.M, D2R = E.D2R;
const A = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal');
const RIG = JSON.parse(fs.readFileSync(path.join(A, 'config/fparms.json'), 'utf8'));
const FINGERS = ['index', 'middle', 'ring', 'pinky'];

// ------------------------------------------------------------------ vectors
const add = (a, b) => a.map((v, i) => v + b[i]), sub = (a, b) => a.map((v, i) => v - b[i]), mul = (a, k) => a.map(v => v * k);
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = a => Math.hypot(a[0], a[1], a[2]);
const norm = a => { const l = len(a); return l > 1e-9 ? a.map(v => v / l) : [0, 0, 0]; };
const lerp = (a, b, t) => a + (b - a) * t, lerpV = (a, b, t) => a.map((v, i) => lerp(v, b[i], t));
/** column-major 4x4 from basis columns + translation */
const basis = (X, Y, Z, T) => [X[0], X[1], X[2], 0, Y[0], Y[1], Y[2], 0, Z[0], Z[1], Z[2], 0, T[0], T[1], T[2], 1];
const rotDir = (m, d) => norm(M.dir(m, d));

// ------------------------------------------------------------------ meshes (bone-local, mesh units)
const tintCache = new Map();
function tinted(tex, c) {
  if (!tex || !c) return tex;
  const k = tex; let m = tintCache.get(k); if (!m) tintCache.set(k, m = new Map());
  const key = c.join(','); if (m.has(key)) return m.get(key);
  const d = Buffer.from(tex.data); for (let i = 0; i < d.length; i += 4) { d[i] = Math.min(255, d[i] * c[0]); d[i + 1] = Math.min(255, d[i + 1] * c[1]); d[i + 2] = Math.min(255, d[i + 2] * c[2]); }
  const t = { w: tex.w, h: tex.h, data: d }; m.set(key, t); return t;
}
let shapeTris = null;
const DBG = { upper: [120, 120, 120], fore: [60, 90, 200], hand: [210, 50, 50], thumb: [240, 220, 40], index: [40, 200, 60], middle: [40, 200, 200], ring: [170, 60, 220], pinky: [250, 250, 250] };
function debugCol(el) { if (el.name === 'hand_wrist') return [240, 140, 40]; const k = Object.keys(DBG).find(q => el.bone.startsWith(q)); return k ? DBG[k] : [255, 0, 255]; }
/** bone name -> triangles in bone-local mesh units, for an outfit { bare, sleeve: [r,g,b], skin: [r,g,b] } */
function boneMeshes(outfit) {
  if (!shapeTris) shapeTris = E.tesselate(E.loadShape(RIG.shape.replace('shapes/', '').replace('.json', '')), { domain: 'modernarsenal' });
  const variant = outfit.bare ? 'bare' : 'sleeve';
  const out = {};
  for (const b of RIG.bones) out[b.alias || b.name] = out[b.alias || b.name] || [];
  for (const el of RIG.elements) {
    if (el.variant !== 'all' && el.variant !== variant) continue;
    const b = RIG.bones.find(q => q.name === el.bone), o = b.layout.map(v => v / 16);
    const col = el.tint === 'sleeve' ? outfit.sleeve : el.tint === 'cuff' ? outfit.sleeve.map(v => v * 0.78) : el.tint === 'skin' ? outfit.skin : null;
    const dbg = process.env.ARMS_DEBUG === '1' ? debugCol(el) : null; // ARMS_DEBUG=1: flat colour per bone; =palm: palm leather magenta (hand study)
    const palmTex = process.env.ARMS_DEBUG === 'palm' ? E.loadTexture('modernarsenal:entity/fparms/glove-palm', 'modernarsenal') : null;
    for (const t of shapeTris) if (t.name === el.name) out[b.alias || b.name].push({ ...t, p: t.p.map(p => sub(p, o)), tex: dbg || (palmTex && t.tex === palmTex) ? null : tinted(t.tex, col), col: dbg || (palmTex && t.tex === palmTex ? [255, 0, 200] : t.col) });
  }
  return out;
}

// ------------------------------------------------------------------ config
function armsCfg(CFG, cat) {
  const a = CFG.arms || {}, c = (a.categories || {})[cat] || {};
  const g = k => c[k] ?? a[k];
  return { shoulderR: g('shoulderR'), shoulderL: g('shoulderL'), poleR: g('poleR'), poleL: g('poleL'), stretchMax: g('stretchMax') ?? 1.2, handScale: g('handScale') ?? 1, armScale: g('armScale') ?? g('handScale') ?? 1, poses: a.poses || {} };
}
function pose(cfg, name) {
  const p = cfg.poses[name] || cfg.poses.grip || {};
  const base = p.base ? pose(cfg, p.base) : null;
  const f = k => p[k] || (base && base[k]) || [0, 0, 0, 0];
  return { thumb: f('thumb'), index: f('index'), middle: f('middle'), ring: f('ring'), pinky: f('pinky') };
}
const lerpPose = (a, b, t) => { const o = {}; for (const k of Object.keys(a)) o[k] = lerpV(a[k], b[k], t); return o; };

// ------------------------------------------------------------------ hand targets
/** anchor -> { W (wrist, eye), X, Y } using the current gun / part matrices. key: { at, off:[shape u], rot:[deg], space:'eye', pos, x, y } */
function target(ctx, hand, key) {
  if (key.space === 'eye') {
    const W = [key.pos[0], key.pos[1], -key.pos[2]];
    return orth({ W, X: norm([key.x[0], key.x[1], -key.x[2]]), Y: norm([key.y[0], key.y[1], -key.y[2]]) }, key.rot, hand);
  }
  const an = anchorFor(ctx, hand, key.at);
  if (!an) return null;
  const base = an.part && ctx.partMats[an.part] ? ctx.partMats[an.part] : ctx.gun;
  const v = variantBlend(an, ctx.ads || 0, ctx.sprint || 0, ctx.native);   // v051-hands3: per-pose variants (ADS / sprint)
  const pos = key.off ? add(v.pos, key.off) : v.pos;
  return orth({ W: M.pt(base, pos.map(q => q / 16)).slice(0, 3), X: rotDir(base, v.x), Y: rotDir(base, v.y) }, key.rot, hand);
}
/** v051-hands3 (VmAnchor.Resolve): the anchor blended hip -> ads (smoothed ADS weight) -> sprint (smoothed sprint weight); a missing variant
 *  (or a missing x / y in it) = the anchor itself. Unnormalized axes (target() normalizes). */
function variantBlend(an, ads, sprint, native) {
  let pos = native && an.native ? an.native.pos : an.pos, x = an.x, y = an.y;   // v060-fix-aim: VmAnchor.NativePos (Native arm style)
  const step = (v, w) => { if (!v || !(w > 0)) return; pos = lerpV(pos, v.pos, w); x = lerpV(x, v.x || an.x, w); y = lerpV(y, v.y || an.y, w); };
  step(an.ads, ads); step(an.sprint, sprint);
  return { pos, x, y };
}
function anchorFor(ctx, hand, at) {
  const A = ctx.anchors || {};
  if (!at || at === 'rest') at = hand === 'R' ? 'gripR' : ctx.restL;
  return A[at] || A[hand === 'R' ? 'gripR' : ctx.restL] || null;
}
function orth(t, rot, hand) {
  let { X, Y } = t;
  Y = norm(sub(Y, mul(X, dot(X, Y))));
  if (rot && (rot[0] || rot[1] || rot[2])) { // extra rotation about the hand-local axes (X, Y, mesh Z)
    const Z = hand === 'R' ? cross(X, Y) : mul(cross(X, Y), -1);
    let m = basis(X, Y, Z, [0, 0, 0]); m = M.RX(m, rot[0] * D2R); m = M.RY(m, rot[1] * D2R); m = M.RZ(m, rot[2] * D2R);
    X = norm(M.dir(m, [1, 0, 0])); Y = norm(M.dir(m, [0, 1, 0]));
  }
  return { W: t.W, X, Y };
}
function blendTarget(a, b, t) {
  const X = norm(lerpV(a.X, b.X, t)); let Y = lerpV(a.Y, b.Y, t); Y = norm(sub(Y, mul(X, dot(X, Y))));
  return { W: lerpV(a.W, b.W, t), X, Y };
}
const EASE = { linear: x => x, in: x => x * x, out: x => 1 - (1 - x) * (1 - x), inout: x => x * x * (3 - 2 * x), snap: x => (x < 1 ? 0 : 1),
  back: x => { const c = 1.70158; const y = x - 1; return 1 + (c + 1) * y * y * y + c * y * y; } };
/** sample a hand track at t: keys [{t, at, off, rot, pose, ease}] -> { target, pose } */
function sampleHand(ctx, cfg, hand, keys, t, defPose) {
  const tgt = k => target(ctx, hand, k) || target(ctx, hand, { at: 'rest' });
  const ps = k => pose(cfg, k.pose || defPose(k));
  if (!keys || !keys.length) { const k = { at: 'rest' }; return { target: tgt(k), pose: ps(k) }; }
  if (t <= keys[0].t) return { target: tgt(keys[0]), pose: ps(keys[0]) };
  for (let i = 0; i + 1 < keys.length; i++) {
    const a = keys[i], b = keys[i + 1];
    if (t > b.t) continue;
    const x = b.t - a.t <= 1e-6 ? 1 : (t - a.t) / (b.t - a.t), e = (EASE[b.ease] || EASE.inout)(x);
    return { target: blendTarget(tgt(a), tgt(b), e), pose: lerpPose(ps(a), ps(b), e) };
  }
  const l = keys[keys.length - 1]; return { target: tgt(l), pose: ps(l) };
}

// ------------------------------------------------------------------ IK + skeleton
/** returns { bone: matrix } (eye space) for one arm */
function solveArm(hand, tg, P, shoulder, pole, s, stretchMax, hs = 1, as = hs) {
  const mirror = hand === 'L' ? -1 : 1;
  const L1 = RIG.upperLen / 16 * s, L2 = RIG.foreLen / 16 * s;
  const S = shoulder, W = tg.W;
  let d = len(sub(W, S)); const u = norm(sub(W, S));
  let k = 1; if (d > (L1 + L2) * 0.999) k = Math.min(stretchMax, d / ((L1 + L2) * 0.999));
  const l1 = L1 * k, l2 = L2 * k; d = Math.min(d, (l1 + l2) * 0.999);
  const a = (l1 * l1 - l2 * l2 + d * d) / (2 * d), h = Math.sqrt(Math.max(0, l1 * l1 - a * a));
  let p = sub(pole, mul(u, dot(pole, u))); p = len(p) < 1e-6 ? norm(cross(u, [0, 0, 1])) : norm(p);
  const El = add(add(S, mul(u, a)), mul(p, h));
  const Wr = add(S, mul(u, d));                                   // where the forearm actually ends (== W unless out of reach)
  const Xf = norm(sub(Wr, El)); let Yf = sub(tg.Y, mul(Xf, dot(tg.Y, Xf))); Yf = len(Yf) < 1e-4 ? norm(cross(p, Xf)) : norm(Yf);
  const Xu = norm(sub(El, S)); let Yu = sub(Yf, mul(Xu, dot(Yf, Xu))); Yu = len(Yu) < 1e-4 ? norm(cross(p, Xu)) : norm(Yu);
  const Z = (X, Y) => mul(cross(X, Y), mirror);
  const g = s * hs, sc = (m, kx) => M.S(m, s * kx, s * as, s * as);
  const mats = {};
  mats.upper = sc(basis(Xu, Yu, Z(Xu, Yu), S), k);
  mats.fore = sc(basis(Xf, Yf, Z(Xf, Yf), El), k);
  mats.hand = M.S(basis(tg.X, tg.Y, Z(tg.X, tg.Y), W), g, g, g);
  // fingers
  const ps = P, child = (parent, b, rot) => { let m = M.T(mats[parent], b.joint[0] / 16, b.joint[1] / 16, b.joint[2] / 16); for (const [ax, deg] of rot) m = M['R' + ax](m, deg * D2R); return m; };
  const B = n => RIG.bones.find(q => q.name === n);
  const th = ps.thumb;
  mats.thumb1 = child('hand', B('thumb1'), [['Y', th[0]], ['Z', -th[1]], ['X', th[2]]]);
  mats.thumb2 = child('thumb1', B('thumb2'), [['Z', -th[3]]]);
  for (const f of FINGERS) {
    const v = ps[f];
    mats[f + '1'] = child('hand', B(f + '1'), [['Y', -(v[3] || 0)], ['Z', -v[0]]]);
    mats[f + '2'] = child(f + '1', B(f + '2'), [['Z', -v[1]]]);
    mats[f + '3'] = child(f + '2', B(f + '3'), [['Z', -v[2]]]);
  }
  return { mats, elbow: El, stretch: k, reach: len(sub(W, Wr)) };
}

/**
 * Full arms solve for one view-model frame.
 * ctx: { gun (matrix), partMats, anchors, restL, scale, cat, motion (eye matrix applied to the shoulders), clip ({hands}), t, sprint, ads, CFG }
 * (sprint / ads = the smoothed pose weights; ads drives the anchors' ADS variants, v051-hands3)
 */
function solve(ctx) {
  const cfg = armsCfg(ctx.CFG, ctx.cat), s = ctx.scale;
  // v06p-pistols: a "grip" clip (revolver shot) leaves the hands as if no clip played; offPose = the grip pose's own "off" variant (ArmsConfig.OffPose)
  const handClip = !!(ctx.clip && !ctx.clip.grip);
  const tracks = (handClip && ctx.clip.hands) || {};
  const offPose = n => (n && cfg.poses[n] && cfg.poses[n].off) || 'triggerOff';
  const res = {};
  for (const hand of ['R', 'L']) {
    const keys = tracks[hand];
    const defPose = k => {
      const an = anchorFor(ctx, hand, k.at);
      if (hand === 'R' && (!k.at || k.at === 'rest' || k.at === 'gripR')) return handClip ? offPose(an && an.pose) : (an && an.pose) || 'grip';
      return (an && an.pose) || 'grip';
    };
    let { target: tg, pose: ps } = sampleHand(ctx, cfg, hand, keys, ctx.t || 0, defPose);
    if (hand === 'R' && !keys && ctx.sprint) { const ra = anchorFor(ctx, 'R', 'rest'); ps = lerpPose(ps, pose(cfg, offPose(ra && ra.pose)), ctx.sprint); }
    let sh = hand === 'R' ? cfg.shoulderR : cfg.shoulderL; const po = hand === 'R' ? cfg.poleR : cfg.poleL;
    if (ctx.adsShoulder && ctx.ads) sh = sh.map((v, i) => v + ctx.adsShoulder[i] * ctx.ads);   // v051-hands3: guns.<id>.adsShoulder (head forward on the comb at ADS)
    const S = M.pt(ctx.motion, [sh[0], sh[1], -sh[2]]).slice(0, 3), Pl = norm(M.dir(ctx.motion, [po[0], po[1], -po[2]]));
    res[hand] = solveArm(hand, tg, ps, S, Pl, s, cfg.stretchMax, cfg.handScale, cfg.armScale);
  }
  return res;
}

let meshCache = {};
function draw(cv, ctx, proj, vp, outfit) {
  const key = JSON.stringify(outfit);
  // v052-nativearms: outfit.native = the Native style (blocky VS arm, no fingers; native-arms.js), meshes per arm side
  const meshes = meshCache[key] || (meshCache[key] = outfit.native ? require('./native-arms.js').meshes(outfit) : boneMeshes(outfit));
  const res = solve(Object.assign({}, ctx, { native: !!outfit.native }));   // v060-fix-aim: native-only wrist positions
  for (const hand of ['R', 'L']) for (const [b, m] of Object.entries(res[hand].mats)) {
    const tris = outfit.native ? meshes[hand][b] : meshes[b]; if (!tris || !tris.length) continue;
    E.drawMesh(cv, tris, m, proj, { viewport: vp, backTint: false, flipNormal: hand === 'L' });
  }
  return res;
}
const OUTFITS = {
  field: { bare: false, sleeve: [0.55, 0.56, 0.44], skin: [0.92, 0.74, 0.62] },
  navy: { bare: false, sleeve: [0.3, 0.34, 0.46], skin: [0.62, 0.45, 0.34] },
  tan: { bare: false, sleeve: [0.8, 0.68, 0.5], skin: [0.95, 0.8, 0.7] },
  short: { bare: true, sleeve: [0.62, 0.3, 0.26], skin: [0.78, 0.58, 0.45] },
  // v052-nativearms: the Native style (fallback shape tinted, or the vanilla seraph arms with a skin and vanilla garments step-parented on)
  nfield: { native: 'fallback', bare: false, sleeve: [0.55, 0.56, 0.44], skin: [0.92, 0.74, 0.62] },
  nshort: { native: 'fallback', bare: true, sleeve: [0.62, 0.3, 0.26], skin: [0.78, 0.58, 0.45] },
  nbare: { native: 'seraph', skinTex: 'game:entity/humanoid/seraphskinparts/body/skin5' },
  nshirt: { native: 'seraph', skinTex: 'game:entity/humanoid/seraphskinparts/body/skin14', garments: [{ shape: 'game:entity/humanoid/seraph/clothing/upperbody/longsleeve', textures: { shirt: 'game:entity/humanoid/seraphclothes/upperbody/merchant-shirt' } }] },
  ngloves: { native: 'seraph', skinTex: 'game:entity/humanoid/seraphskinparts/body/skin3', garments: [{ shape: 'game:entity/humanoid/seraph/clothing/upperbody/shortsleeve', textures: {} }, { shape: 'game:entity/humanoid/seraph/clothing/hand/gloves4816', textures: {} }] },
};
module.exports = { solve, draw, boneMeshes, OUTFITS, RIG, target, armsCfg, variantBlend };
