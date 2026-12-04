// v052-gaps: one-shot third-person ACTION animations on top of the static pose set of gen-tppose.js:
//   ma-stab-<group>   bayonet thrust (only groups with a gun that takes a bayonet: tools/datagen/gen-v06-bayonet.js BAYONET_OF)
//   ma-draw-<group>   the gun comes off the back over the right shoulder (long guns) or out of the hip holster (pistols)
//   ma-stow-long, ma-stow-pistol   the empty right hand puts a gun away (the gun itself leaves the hand at once)
// Each action is a list of control poses (time 0..1, the gun pose in the body frame, left-hand target, torso / leg offsets). The gun pose
// is interpolated between them (grip position, yaw / pitch / roll, per-segment easing) and BOTH arms are IK-solved at every sampled
// keyframe with the group's fixed hand-to-gun relation (Rrel of the aim pose), warm-started from the previous keyframe so the game's
// linear keyframe interpolation never flips between two arm solutions. Arms blend AddAverage at ACT_W (10x the pose weight, so the
// action dominates the pose that is easing out underneath); torso, head and legs are pure Add offsets.
// Timing (30 fps, quantityframes - 1 frames = the length): stab 0.5 s (FirearmClient.ThrustSeconds, TpPose.StabMs), long draw 0.8 s and
// pistol draw 0.4 s (HolsterRules.LongDrawSeconds / PistolDrawSeconds; C# scales the animation speed by HolsterDrawTimeMult), stow 0.4 s.
'use strict';
const L = require('./lib.js');
const { SV, M } = L;
const r2 = v => Math.round(v * 100) / 100;

const ACT_W = 5000;
const ABW = ACT_W / (ACT_W + 1);
const FPS = 30;

// ------------------------------------------------------------------ control tables (body frame [right, up, forward], blocks)
// at: 'grip' (grip = the right hand) or 'ref' (the group's reference point, as in the pose tables); pose: 'hold' = the group's hold pose.
// left: 'gun' | 'mag' | 'free' | { f } (a point f of the way from the magwell to the support point). ease: easing of the segment
// that ENDS at this control ('io' smooth, 'out' fast start, 'in' slow start, 'lin').
const FREE_L = [-0.27, 0.8, 0.04];   // left hand hanging relaxed by the thigh (body frame)

// Bayonet thrust from the low ready: a short cock (gun drawn back, muzzle up to the target line, torso turned right), a fast lunge (the
// gun goes forward 0.3 blocks and level, the support hand slides back along the handguard, torso leans in, the left foot steps
// forward, hips forward), a short hold and the recovery to the low ready. The peak lands at 0.15 s, where the first-person lunge
// peaks (BayonetRules.ThrustCurve: t = 0.28 of 0.5 s) and right after the server resolved the hit (the packet arrives at the start).
const LUNGE = { LowerTorso: { offsetX: -1.6, offsetY: -0.5 }, UpperTorso: { rotationZ: 14, rotationY: 8 }, Head: { rotationZ: -12 },
  UpperFootL: { rotationZ: -26 }, LowerFootL: { rotationZ: 24 }, UpperFootR: { rotationZ: 12 }, LowerFootR: { rotationZ: 8 } };
const STAB = {
  frames: 16, every: 1, easeIn: 40, easeOut: 16,
  controls: [
    { t: 0, pose: 'hold' },
    { t: 0.1, at: 'ref', ref: [0.14, 1.37, -0.03], yaw: 9, pitch: -6, roll: 2, left: 'gun', ease: 'io',
      add: { UpperTorso: { rotationY: -10, rotationZ: -3 } } },
    { t: 0.3, at: 'ref', ref: [0.07, 1.31, 0.3], yaw: 1, pitch: -1, roll: 0, left: { f: 0.45 }, ease: 'out', add: LUNGE },
    { t: 0.46, at: 'ref', ref: [0.07, 1.31, 0.27], yaw: 2, pitch: -2, roll: 0, left: { f: 0.45 }, ease: 'io', add: LUNGE },
    { t: 1, pose: 'hold', ease: 'io' },
  ],
};
// Long-gun draw (0.8 s): the right hand has the gun behind the right shoulder (pulled up off the sling, muzzle to the sky), swings it
// over the shoulder (muzzle forward and up, gun canted), brings it down in front where the left hand takes the handguard, and settles
// in the group's low ready. The left hand hangs free until the gun is in front.
const DRAW_LONG = {
  frames: 25, every: 2, easeIn: 40, easeOut: 16,
  controls: [
    { t: 0, at: 'grip', grip: [0.27, 1.55, -0.13], yaw: 0, pitch: 96, roll: 0, left: 'free', poleR: [0.6, 0.3, 0.6], add: { UpperTorso: { rotationY: -10 } } },
    { t: 0.2, at: 'grip', grip: [0.27, 1.68, -0.2], yaw: -4, pitch: 98, roll: 0, left: 'free', poleR: [0.6, 0.4, 0.6], ease: 'out', add: { UpperTorso: { rotationY: -14 } } },
    { t: 0.46, at: 'grip', grip: [0.25, 1.68, 0.1], yaw: 4, pitch: 52, roll: -14, left: 'free', poleR: [0.8, -0.2, 0.2], ease: 'io', add: { UpperTorso: { rotationY: -8 } } },
    { t: 0.72, at: 'grip', grip: [0.17, 1.36, 0.3], yaw: 10, pitch: 2, roll: 0, left: 'gun', ease: 'io', add: { UpperTorso: { rotationY: -4 } } },
    { t: 1, pose: 'hold', ease: 'io' },
  ],
};
// Pistol draw (0.4 s): the hand on the grip in the hip holster (muzzle down), straight up out of it, the muzzle rocks forward at the hip,
// then the push out to the two-handed low ready where the left hand meets it.
const DRAW_PISTOL = {
  frames: 13, every: 2, easeIn: 40, easeOut: 16,
  controls: [
    { t: 0, at: 'grip', grip: [0.28, 1.03, -0.06], yaw: 0, pitch: -84, roll: 0, left: 'free', poleR: [0.9, -0.4, -0.5] },
    { t: 0.3, at: 'grip', grip: [0.28, 1.17, -0.05], yaw: 0, pitch: -84, roll: 0, left: 'free', poleR: [0.9, -0.5, -0.4], ease: 'out' },
    { t: 0.6, at: 'grip', grip: [0.2, 1.15, 0.2], yaw: 6, pitch: -8, roll: 0, left: 'free', ease: 'io' },
    { t: 1, pose: 'hold', ease: 'io' },
  ],
};
// Stow: the gun leaves the hand at once (it is already on the sling / in the holster), so only the empty right hand moves: from the
// low-ready grip to behind the right shoulder (sling) or down to the hip holster, and the animation then eases out (EaseOut end).
// Waypoints [t, hand (null = the group's hold grip), elbow pole]: the poles are the draw's (DRAW_LONG / DRAW_PISTOL) in reverse, and
// the long stow is the long draw path in reverse (up in front of the right shoulder, then behind it), so the arm never swings across the
// chest or through the shoulder (with one
// fixed pole the IK flipped to the other elbow solution half way, emulator check in docs/reports/v052-gaps.md).
const STOW = {
  long: { group: 'rifle', frames: 13, every: 1, hand: [[0, null, [0.8, -0.2, 0.2]], [0.35, [0.25, 1.68, 0.1], [0.8, -0.2, 0.2]], [0.65, [0.27, 1.68, -0.2], [0.6, 0.4, 0.6]], [1, [0.27, 1.55, -0.13], [0.6, 0.3, 0.6]]] },
  pistol: { group: 'pistol', frames: 13, every: 2, hand: [[0, null, [0.6, -0.8, -0.2]], [0.55, [0.28, 1.06, -0.06], [0.35, -0.9, -0.5]], [1, [0.28, 1.03, -0.06], [0.35, -0.9, -0.5]]] },
};

const EASE = {
  lin: s => s,
  io: s => s * s * (3 - 2 * s),
  out: s => 1 - (1 - s) * (1 - s),
  in: s => s * s,
};
const lerp = (a, b, s) => a + (b - a) * s;
const lerp3 = (a, b, s) => [0, 1, 2].map(i => lerp(a[i], b[i], s));
const PISTOL_GROUPS = new Set(['pistol', 'revolver']);

/** Control -> resolved world gun pose { gripW, yaw, pitch, roll, add, poleR, poleL, left } for one group. */
function resolveControl(c, sol, T) {
  if (c.pose) {
    const P = T[c.pose];
    const Gw = SV.gunWorldRot(P);
    const refW = L.bodyToWorld(P.ref);
    return { t: c.t, ease: c.ease || 'io', gripW: L.add(refW, M.dir(Gw, sol.G.grip)), yaw: P.yaw, pitch: P.pitch, roll: P.roll, add: P.add || {},
      poleR: P.poleR, poleL: P.poleL || [-0.3, -1, 0], left: P.left === 'grip' ? 'grip' : P.left || 'free' };
  }
  const Gw = SV.gunWorldRot(c);
  const gripW = c.at === 'grip' ? L.bodyToWorld(c.grip) : L.add(L.bodyToWorld(c.ref), M.dir(Gw, sol.G.grip));
  return { t: c.t, ease: c.ease || 'io', gripW, yaw: c.yaw, pitch: c.pitch, roll: c.roll || 0, add: c.add || {},
    poleR: c.poleR || T.hold.poleR, poleL: c.poleL || T.hold.poleL || [-0.3, -1, 0], left: c.left || 'free' };
}

/** World point of a left-hand target for the gun pose (Gw, gripW). */
function leftTarget(spec, G, Gw, gripW) {
  const on = (local) => L.add(gripW, M.dir(Gw, L.sub(local, G.grip)));
  if (spec === 'gun' || spec === 'grip') return on(G.left);
  if (spec === 'mag') return on(G.mag);
  if (spec && typeof spec === 'object' && spec.f !== undefined) return on(lerp3(G.mag, G.left, spec.f));
  return L.bodyToWorld(FREE_L);
}

function addAt(a, b, s, names) {
  const out = {};
  for (const n of names) {
    const A = a[n] || {}, B = b[n] || {}, o = {};
    for (const k of ['rotationX', 'rotationY', 'rotationZ', 'offsetX', 'offsetY', 'offsetZ']) { const v = lerp(A[k] || 0, B[k] || 0, s); if (v !== 0 || A[k] !== undefined || B[k] !== undefined) o[k] = v; }
    out[n] = o;
  }
  return out;
}

/** Samples and IK-solves one gun action for one group. Returns { frames: [{frame, right, left, add}], worst errors }. */
function solveAction(spec, sol, T) {
  const ctl = spec.controls.map(c => resolveControl(c, sol, T));
  const addNames = [...new Set(ctl.flatMap(c => Object.keys(c.add)))];
  const N = spec.frames, out = [];
  let prevR = null, prevL = null, worstR = 0, worstRot = 0, worstL = 0;
  const frames = []; for (let f = 0; f < N; f += spec.every) frames.push(f); if (frames[frames.length - 1] !== N - 1) frames.push(N - 1);
  for (const f of frames) {
    const t = f / (N - 1);
    let i = 0; while (i < ctl.length - 2 && t > ctl[i + 1].t) i++;
    const a = ctl[i], b = ctl[i + 1];
    const s = EASE[b.ease](Math.max(0, Math.min(1, (t - a.t) / Math.max(1e-6, b.t - a.t))));
    const yaw = lerp(a.yaw, b.yaw, s), pitch = lerp(a.pitch, b.pitch, s), roll = lerp(a.roll, b.roll, s);
    const Gw = SV.gunWorldRot({ yaw, pitch, roll });
    const gripW = lerp3(a.gripW, b.gripW, s);
    const add = addAt(a.add, b.add, s, addNames);
    const base = L.keysToPose({}, 1, add);
    const poleR = M.dir(M.ident(), L.bodyToWorld(L.nrm(lerp3(a.poleR, b.poleR, s))));
    const want = M.mul(L.rotOnly(Gw), L.T3(sol.Rrel));
    let right = L.solveArm('R', base, { hand: gripW, rot: want, pole: poleR, bw: ABW, wristWeight: 1, x0: prevR, only: !!prevR });
    if (prevR && (right.handErr > 0.01 || right.rotErr > 3)) {   // the warm start lost the target: full search (logged as a jump)
      const full = L.solveArm('R', base, { hand: gripW, rot: want, pole: poleR, bw: ABW, wristWeight: 1, x0: prevR });
      if (full.cost < right.cost) right = full;
    }
    prevR = right.x;
    const lt = lerp3(leftTarget(a.left, sol.G, Gw, gripW), leftTarget(b.left, sol.G, Gw, gripW), s);
    const baseL = Object.assign({}, base, L.keysToPose(right.keys, ABW));
    const poleL = L.bodyToWorld(L.nrm(lerp3(a.poleL, b.poleL, s)));
    let left = L.solveArm('L', baseL, { hand: lt, pole: poleL, bw: ABW, wristWeight: 1, x0: prevL, only: !!prevL });
    if (prevL && left.handErr > 0.01) { const full = L.solveArm('L', baseL, { hand: lt, pole: poleL, bw: ABW, wristWeight: 1, x0: prevL }); if (full.cost < left.cost) left = full; }
    prevL = left.x;
    worstR = Math.max(worstR, right.handErr); worstRot = Math.max(worstRot, right.rotErr);
    const freeL = a.left === 'free' && b.left === 'free';
    if (!freeL) worstL = Math.max(worstL, left.handErr);
    out.push({ frame: f, right, left, add });
  }
  return { frames: out, N, worstR, worstRot, worstL };
}

/** Right-arm-only action without a gun (stow): hand positions only, frame 0 = the group's hold right arm. */
function solveStow(spec, sol, T) {
  const holdR = sol.states.hold.right;
  const N = spec.frames, out = [];
  let prev = holdR.x, worst = 0;
  const frames = []; for (let f = 0; f < N; f += spec.every) frames.push(f); if (frames[frames.length - 1] !== N - 1) frames.push(N - 1);
  const P = T.hold; const Gw = SV.gunWorldRot(P); const gripHold = L.add(L.bodyToWorld(P.ref), M.dir(Gw, sol.G.grip));
  const pts = spec.hand.map(([t, p, pole]) => [t, p ? L.bodyToWorld(p) : gripHold, pole || [0.7, 0, -0.7]]);
  for (const f of frames) {
    const t = f / (N - 1);
    let i = 0; while (i < pts.length - 2 && t > pts[i + 1][0]) i++;
    const s = EASE.io(Math.max(0, Math.min(1, (t - pts[i][0]) / Math.max(1e-6, pts[i + 1][0] - pts[i][0]))));
    const hand = lerp3(pts[i][1], pts[i + 1][1], s);
    const pole = L.bodyToWorld(L.nrm(lerp3(pts[i][2], pts[i + 1][2], s)));
    const r = f === 0 ? holdR : L.solveArm('R', {}, { hand, pole, bw: ABW, wristWeight: 2, x0: prev, only: true });
    prev = r.x; if (f) worst = Math.max(worst, r.handErr);
    out.push({ frame: f, right: r });
  }
  return { frames: out, N, worst };
}

const keyR = k => Object.fromEntries(Object.entries(k).map(([a, v]) => [a, r2(v)]));

// VS reads all three axes of a group once one is set (Animation.lerpKeyFrameElement: OffsetZ.Value on a key that only set offsetX/Y
// throws "Nullable object must have a value" every server tick), so every key that touches a group gets the whole group
const KEY_GROUPS = [['offsetX', 'offsetY', 'offsetZ', 0], ['rotationX', 'rotationY', 'rotationZ', 0], ['stretchX', 'stretchY', 'stretchZ', 1]];
function completeGroups(k) {
  for (const [x, y, z, d] of KEY_GROUPS) if (k[x] !== undefined || k[y] !== undefined || k[z] !== undefined) for (const a of [x, y, z]) if (k[a] === undefined) k[a] = d;
  return k;
}

function shapeAnim(code, name, N, frames, endHandling) {
  for (const fr of frames) for (const k of Object.values(fr.elements)) completeGroups(k);
  return { name, code, quantityframes: N, onActivityStopped: 'EaseOut', onAnimationEnd: endHandling, keyframes: frames };
}

/** Patch ops (shape + metadata) and per-group codes for every action. bayonetGroups: groups that get a stab. */
function build(sols, GROUPS, bayonetGroups) {
  const shapeOps = [], metaOps = [], codes = {}, report = [];
  const SHAPE = 'game:shapes/entity/humanoid/seraph-faceless.json', ENT = 'game:entities/humanoid/player.json';
  const armEls = ['UpperArmR', 'LowerArmR', 'ItemAnchor', 'UpperArmL', 'LowerArmL'];
  const meta = (code, spec, els) => ({ code, animation: code, blendMode: 'Add', easeInSpeed: spec.easeIn, easeOutSpeed: spec.easeOut,
    elementWeight: Object.fromEntries(els.map(n => [n, ACT_W])), elementBlendMode: Object.fromEntries(els.map(n => [n, 'AddAverage'])) });
  // the first-person variant: the group's static first-person arm (the vanilla first-person path keeps the gun where the poses put it)
  const fpOps = (code, sol) => {
    const fpEls = {}; for (const [n, k] of Object.entries(sol.fp.keys)) fpEls[n] = keyR(k);
    shapeOps.push({ op: 'add', path: '/animations/-', value: shapeAnim(code + '-fp', 'Modern Arsenal ' + code + ' (first person)', 30, [{ frame: 0, elements: fpEls }], 'Repeat'), file: SHAPE, side: 'Universal' });
    metaOps.push({ op: 'add', path: '/client/animations/-', value: { code: code + '-fp', animation: code + '-fp', blendMode: 'Add', easeInSpeed: 10, easeOutSpeed: 10,
      elementWeight: { UpperArmR: 500, LowerArmR: 500, ItemAnchor: 500 }, elementBlendMode: { UpperArmR: 'AddAverage', LowerArmR: 'AddAverage', ItemAnchor: 'AddAverage' } }, file: ENT, side: 'Server' });
  };
  const gunAction = (act, grp, spec, sol) => {
    const T = GROUPS[grp]; const code = `ma-${act}-${grp}`;
    const r = solveAction(spec, sol, T);
    const kfs = r.frames.map(fr => {
      const els = {};
      Object.assign(els, Object.fromEntries(Object.entries(fr.right.keys).map(([n, k]) => [n, keyR(k)])));
      els.UpperArmL = keyR(fr.left.keys.UpperArmL); els.LowerArmL = keyR(fr.left.keys.LowerArmL);
      for (const [n, k] of Object.entries(fr.add)) els[n] = Object.assign({ rotationX: 0, rotationY: 0, rotationZ: 0 }, keyR(k));
      return { frame: fr.frame, elements: els };
    });
    shapeOps.push({ op: 'add', path: '/animations/-', value: shapeAnim(code, `Modern Arsenal ${act} ${grp}`, r.N, kfs, 'Hold'), file: SHAPE, side: 'Universal' });
    metaOps.push({ op: 'add', path: '/client/animations/-', value: meta(code, spec, armEls), file: ENT, side: 'Server' });
    fpOps(code, sol);
    report.push(`${grp.padEnd(8)} ${act.padEnd(6)} ${r.frames.length} keys / ${r.N} frames  R hand max ${(r.worstR * 100).toFixed(1)} cm rot ${r.worstRot.toFixed(1)} deg | L hand max ${(r.worstL * 100).toFixed(1)} cm`);
    return code;
  };
  for (const [grp, sol] of Object.entries(sols)) {
    codes[grp] = {};
    if (bayonetGroups.has(grp)) codes[grp].stab = gunAction('stab', grp, STAB, sol);
    codes[grp].draw = gunAction('draw', grp, PISTOL_GROUPS.has(grp) ? DRAW_PISTOL : DRAW_LONG, sol);
  }
  for (const [kind, spec] of Object.entries(STOW)) {
    const sol = sols[spec.group]; const code = `ma-stow-${kind}`;
    const r = solveStow(spec, sol, GROUPS[spec.group]);
    const kfs = r.frames.map(fr => ({ frame: fr.frame, elements: Object.fromEntries(Object.entries(fr.right.keys).map(([n, k]) => [n, keyR(k)])) }));
    shapeOps.push({ op: 'add', path: '/animations/-', value: shapeAnim(code, `Modern Arsenal stow ${kind}`, r.N, kfs, 'EaseOut'), file: SHAPE, side: 'Universal' });
    metaOps.push({ op: 'add', path: '/client/animations/-', value: meta(code, { easeIn: 30, easeOut: 5 }, ['UpperArmR', 'LowerArmR', 'ItemAnchor']), file: ENT, side: 'Server' });
    // first person: an empty variant (the empty-handed first-person arm must not swing up to the shoulder)
    shapeOps.push({ op: 'add', path: '/animations/-', value: shapeAnim(code + '-fp', `Modern Arsenal stow ${kind} (first person)`, 2, [{ frame: 0, elements: { ItemAnchor: { rotationX: 0, rotationY: 0, rotationZ: 0 } } }], 'EaseOut'), file: SHAPE, side: 'Universal' });
    metaOps.push({ op: 'add', path: '/client/animations/-', value: { code: code + '-fp', animation: code + '-fp', blendMode: 'Add', easeInSpeed: 30, easeOutSpeed: 30 }, file: ENT, side: 'Server' });
    report.push(`stow     ${kind.padEnd(6)} ${r.frames.length} keys / ${r.N} frames  R hand max ${(r.worst * 100).toFixed(1)} cm`);
  }
  return { shapeOps, metaOps, codes, report };
}

module.exports = { completeGroups, build, solveAction, STAB, DRAW_LONG, DRAW_PISTOL, STOW, ACT_W, FPS, FREE_L };
