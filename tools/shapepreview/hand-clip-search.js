#!/usr/bin/env node
// v052-win21hand: random + local search of a support-hand anchor that does not go through the gun. For one gun and one anchor spec
// (derive-anchors.js SPECS.<id>.<key>, or its ads / sprint variant with --pose) it varies the hand frame (rise / yaw / roll as in
// pose-search.js), the hold point along / up the part (at x / y), the palm offset (pad), the knuckle offset (palm) and the thumb-side
// shift (z), and with --curl the finger curls (MCP / PIP / DIP of the middle finger; the others follow with the 'grip' pose's offsets,
// the thumb is the spec pose's). Per candidate (hand-clip.js boxes, wrist-audit.js bends):
//   steel = deepest penetration of the left hand / fingers into any gun box that is not the held wood (--wood regex, default ^forend):
//           barrels, rib, frame, receiver ...: a hard bound (--steel 0.03). Steel inside the wood boxes is cut away first (hand-clip.js
//           scene opt.wood: the barrels' lower halves buried in a forend are hidden like the wood);
//   palm  = signed distance of the palm pad to the wood (want touching: --palmlo .. --palmhi, + = sunk in);
//   tips  = signed distance of each distal finger segment to the gun (want resting on it: --tiplo .. --tiphi), a soft term;
//   top   = highest finger / thumb vertex in the gun frame (shape u), bounded by --tiptop (keep the fingers below the barrel top);
//   side  = finger segments 2 / 3 left of the held wood's centre line, thumb right of it (shape u, summed; --sidew 10 per unit): the
//           fingers wrap the far side, the thumb lies along the near side (not the fingers curling back out of the near side);
//   bend  = left wrist bend at the pose and half-way into it (hip / ADS / half ADS for the base anchor), the main objective;
//   sight = ADS left-hand pixels above the gun silhouette / in the sight window (wrist-audit.js adsAbove), in the refinement only.
//   node tools/shapepreview/hand-clip-search.js <id> [--key gripL] [--pose ads|sprint] [--n 4000] [--refine 8] [--top 8] [--wood ^forend]
//        [--rise a:b] [--yaw a:b] [--roll a:b] [--atx a:b] [--aty a:b] [--pad a:b] [--palm a:b] [--z a:b] [--curl m0:m1,p0:p1,d0:d1]
//        [--tiptop 6.15] [--yz 0.3] [--yy 0.3] [--palmlo -0.12] [--palmhi 0.3] [--tiplo -0.25] [--tiphi 0.35] [--steel 0.03]
//        [--start '<spec json>'] [--half] [--devmax deg] [--target deg] [--tipw 10] [--palmw 15] [--fix '{"rAxis":[1,0,0]}'] [--seed 1]
// --half: the steel bound also applies half-way into the pose (the runtime blend of the hip and variant anchors).
// --devmax: penalty 3 per degree of wrist deviation (ulnar or radial) above it in any measured pose. --start: refine from this spec too.
// --target: the wrist bend becomes a bound (3 per degree above it, 0.05 per degree below), so contact / clearance pick the frame.
// Prints the best candidates as spec overrides (JSON; with --curl also the finger pose) with their numbers; check them with
// hand-clip-sheet.js and hand-clip.js --clips.
'use strict';
const DA = require('./derive-anchors.js'), WA = require('./wrist-audit.js'), VE = require('./viewmodel-emu.js'), HC = require('./hand-clip.js');
const D2R = Math.PI / 180;
const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const id = args[0];
if (!id || id.startsWith('--')) { console.error('usage: hand-clip-search.js <id> [options] (see the header)'); process.exit(2); }
const key = opt('key', 'gripL'), pose = opt('pose', null), N = +opt('n', 4000), top = +opt('top', 8), nRef = +opt('refine', 8), wood = new RegExp(opt('wood', '^forend'));
const halfSteel = args.includes('--half');
const steelMax = +opt('steel', 0.03), fix = JSON.parse(opt('fix', '{}')), tipTop = opt('tiptop', null) != null ? +opt('tiptop') : null;
const yzMax = +opt('yz', 0.3), yyMax = +opt('yy', 0.3), target = opt('target', null) != null ? +opt('target') : null, tipW = +opt('tipw', 10), palmW = +opt('palmw', 15), devMax = opt('devmax', null) != null ? +opt('devmax') : null, sideW = +opt('sidew', 10);
const palmLo = +opt('palmlo', -0.12), palmHi = +opt('palmhi', 0.3), tipLo = +opt('tiplo', -0.25), tipHi = +opt('tiphi', 0.35);
let seed = +opt('seed', 1); const rnd = () => { seed = (seed * 16807) % 2147483647; return (seed - 1) / 2147483646; };
const R = (n, a, b) => { const s = opt(n, null); return s ? s.split(':').map(Number) : [a, b]; };
const norm = a => { const l = Math.hypot(...a); return a.map(v => v / l); };
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
function rotAxis(v, a, deg) { const c = Math.cos(deg * D2R), s = Math.sin(deg * D2R), d = dot(a, v), cr = cross(a, v); return v.map((q, i) => q * c + cr[i] * s + a[i] * d * (1 - c)); }
function frame(rise, yaw, roll) {
  const X = norm([Math.cos(rise * D2R) * Math.cos(yaw * D2R), Math.sin(rise * D2R), Math.cos(rise * D2R) * Math.sin(yaw * D2R)]);
  const d = [0, -1, 0]; const Y = norm(d.map((v, i) => v - X[i] * dot(d, X)));
  return { x: X.map(v => +v.toFixed(3)), y: norm(rotAxis(Y, X, roll)).map(v => +v.toFixed(3)) };
}
/** the frame angles of an x / y pair (inverse of frame()) */
function angles(x, y) {
  const X = norm(x), rise = Math.asin(X[1]) / D2R, yaw = Math.atan2(X[2], X[0]) / D2R;
  const d = [0, -1, 0], Y0 = norm(d.map((v, i) => v - X[i] * dot(d, X))), Yn = norm(y);
  const roll = Math.atan2(dot(cross(Y0, Yn), X), dot(Y0, Yn)) / D2R;
  return { rise, yaw, roll };
}
const CFG = VE.CFG, poses = CFG.arms.poses;
const S = VE.gunSetup(id), orig = { ...DA.SPECS[id] }, base = orig[key];
const cur = pose ? { ...base, ...(base[pose] || {}) } : base;
const curPose = cur.pose || (pose ? S.G.anchors[key].pose : null) || 'grip';
/** a finger pose from the middle finger's MCP / PIP / DIP curl: index / ring / pinky keep the grip pose's offsets from its middle finger */
function curlPose(m, p, d) {
  const g = poses.grip, src = poses[curPose], o = { thumb: src.thumb || g.thumb };
  for (const f of ['index', 'middle', 'ring', 'pinky']) o[f] = [m + g[f][0] - g.middle[0], p + g[f][1] - g.middle[1], d + g[f][2] - g.middle[2], g[f][3]].map(v => +v.toFixed(1));
  return o;
}
const curl = opt('curl', null) ? opt('curl').split(',').map(s => s.split(':').map(Number)) : null;
const ST = pose === 'ads' ? [{ ads: 1 }, { ads: 0.5 }] : pose === 'sprint' ? [{ sprint: 1 }, { sprint: 0.5 }] : [{}, { ads: 1 }, { ads: 0.5 }];
const PST = pose === 'ads' ? { ads: 1 } : pose === 'sprint' ? { sprint: 1 } : {};
function anchorOf(o) {
  const spec = pose ? { ...base, [pose]: { ...(base[pose] || {}), ...o } } : { ...base, ...o };
  DA.SPECS[id] = { ...orig, [key]: spec };
  const an = DA.derive(id)[key];
  DA.SPECS[id] = { ...orig };
  return an;
}
const FING = /^(index|middle|ring|pinky)3$/, ANYF = /^(thumb|index|middle|ring|pinky)/;
function evaluate(o, fp, withSight) {
  if (fp) { poses.search_curl = fp; if (!pose) o = { ...o, pose: 'search_curl' }; }
  const an = anchorOf(o);
  S.G.anchors = { ...S.G.anchors, [key]: an };
  const sc = HC.scene(S, { ammo: 5, ...PST }, { wood });   // shape frame of the anchor's base; steel buried in the wood cut away
  const gunY = p => p[1];
  let steel = 0, steelAt = '', palm = -Infinity, hi = -Infinity; const tips = {};
  // side: the finger segments 2 / 3 belong on the far (right) side of the held wood, the thumb on the near (left) side: how far (shape u)
  // their centres stand on the wrong side of the wood's centre line (summed)
  let wz0 = Infinity, wz1 = -Infinity; for (const g of sc.gun) if (g.wood) { wz0 = Math.min(wz0, g.bb.lo[2]); wz1 = Math.max(wz1, g.bb.hi[2]); }
  const wmid = (wz0 + wz1) / 2; let side = 0;
  for (const hb of sc.hand) {
    const cz = hb.pts.reduce((a, p) => a + p[2], 0) / hb.pts.length;
    if (/^(index|middle|ring|pinky)[23]$/.test(hb.bone)) side += Math.max(0, wmid - cz);
    if (hb.bone === 'thumb2') side += Math.max(0, cz - wmid);
  }
  for (const hb of sc.hand) {
    if (ANYF.test(hb.bone)) for (const p of hb.pts) hi = Math.max(hi, gunY(p));
    for (const g of sc.gun) {
      const near = hb.bb.lo.every((v, i) => v <= g.bb.hi[i] + 0.05) && g.bb.lo.every((v, i) => v <= hb.bb.hi[i] + 0.05);
      if (!near && hb.name !== 'hand_palmpad' && !FING.test(hb.bone)) continue;
      const d = HC.satSigned(hb, g) * sc.unit;
      if (!g.wood && d > steel) { steel = d; steelAt = hb.bone + '/' + g.name; }
      if (hb.name === 'hand_palmpad' && g.wood) palm = Math.max(palm, d);
      if (FING.test(hb.bone)) tips[hb.bone] = Math.max(tips[hb.bone] ?? -Infinity, d);
    }
  }
  if (halfSteel) {   // --half: the steel bound also half-way into the pose (the runtime blends the hip and variant anchors)
    const sh = HC.scene(S, { ammo: 5, ...ST[ST.length - 1] }, { wood });
    for (const hb of sh.hand) for (const g of sh.gun) { if (g.wood) continue; const d = HC.satSigned(hb, g) * sh.unit; if (d > steel) { steel = d; steelAt = hb.bone + '/' + g.name + ' (half)'; } }
  }
  const w = ST.map(st => WA.measure(S, { ammo: 5, ...st }).L);
  const bend = Math.max(...w.map(q => q.bend));
  const tipCost = Object.values(tips).reduce((a, d) => a + (d < tipLo ? tipLo - d : d > tipHi ? d - tipHi : 0), 0);
  const palmCost = palm < palmLo ? palmLo - palm : palm > palmHi ? palm - palmHi : 0;
  const bendCost = target != null ? 3 * Math.max(0, bend - target) + 0.05 * bend : bend;
  const cost = bendCost + 300 * Math.max(0, steel - steelMax) + tipW * tipCost + palmW * palmCost + 200 * Math.max(0, w[0].stretch - 1.28)
    + 100 * Math.max(0, o.y[2] - yzMax) + 100 * Math.max(0, o.y[1] - yyMax)   // back of the hand not to the right / up (pose-search.js limits)
    + (tipTop != null ? 40 * Math.max(0, hi - tipTop) : 0)
    + sideW * side
    + (devMax != null ? 3 * Math.max(0, Math.max(...w.map(q => Math.abs(q.dev))) - devMax) : 0);
  const r = { o, steel, steelAt, palm, tips, hi, side, w: w.map(q => +q.bend.toFixed(1)), dev: w.map(q => +q.dev.toFixed(0)), bend, cost };
  if (withSight && (!pose || pose === 'ads')) { const sg = WA.adsAbove(S); r.sight = sg; r.cost = cost + sg.win * 0.1 + sg.above * 0.01; }
  return r;
}
const ranges = { rise: R('rise', -30, 40), yaw: R('yaw', 0, 80), roll: R('roll', -60, 60), atx: R('atx', 0.1, 0.45), aty: R('aty', -0.8, 0.5),
  pad: R('pad', -0.2, 0.8), palm: R('palm', 1.2, 2.6), z: R('z', -0.8, 0.8) };
if (curl) Object.assign(ranges, { cm: curl[0], cp: curl[1], cd: curl[2] });
const a0 = angles(cur.x, cur.y), g0 = poses[curPose].middle || poses.grip.middle;
const P0 = { rise: a0.rise, yaw: a0.yaw, roll: a0.roll, atx: (cur.at || [0.4, 0.42, 0.5])[0], aty: (cur.at || [0.4, 0.42, 0.5])[1], pad: cur.pad || 0, palm: cur.palm ?? 1.9, z: cur.z || 0 };
if (curl) Object.assign(P0, { cm: g0[0], cp: g0[1], cd: g0[2] });
function spec(p) {
  const f = frame(p.rise, p.yaw, p.roll), at = [+p.atx.toFixed(3), +p.aty.toFixed(3), (cur.at || [0, 0, 0.5])[2]];
  return { ...f, at, pad: +p.pad.toFixed(3), palm: +p.palm.toFixed(3), z: +p.z.toFixed(3), rAxis: [1, 0, 0], ...fix };
}
function run(p, sight) { const s = spec(p), fp = curl ? curlPose(p.cm, p.cp, p.cd) : null; const r = evaluate(s, fp, sight); r.p = p; r.spec = s; r.fp = fp; return r; }
const fmt = r => `cost ${r.cost.toFixed(1)} bend ${r.w.join('/')} dev ${r.dev.join('/')} steel ${r.steel.toFixed(2)} ${r.steelAt} palm ${r.palm.toFixed(2)} tips ${Object.values(r.tips).map(v => v.toFixed(2)).join(',')} top ${r.hi.toFixed(2)} side ${r.side.toFixed(2)}` + (r.sight ? ` sight above ${r.sight.above} win ${r.sight.win}` : '');
console.log('current', fmt(run(P0, true)));
const pool = [];
if (opt('start', null)) {   // --start: a spec (x, y, at, pad, palm, z) to refine from (added to the random starts, picked first)
  const st = JSON.parse(opt('start')), a = angles(st.x, st.y);
  const p = { ...P0, rise: a.rise, yaw: a.yaw, roll: a.roll, atx: st.at[0], aty: st.at[1], pad: st.pad ?? 0, palm: st.palm ?? 1.9, z: st.z ?? 0 };
  const r = run(p, false); r.cost = -1e9; pool.push(r);
}
for (let i = 0; i < N; i++) { const p = {}; for (const [k, [a, b]] of Object.entries(ranges)) p[k] = a + (b - a) * rnd(); pool.push(run(p, false)); }
pool.sort((a, b) => a.cost - b.cost);
if (pool[0] && pool[0].cost === -1e9) pool[0].cost = run(pool[0].p, false).cost;
// local refinement of the best few (coordinate steps, shrinking), the sight term included
const STEP = { rise: 6, yaw: 6, roll: 8, atx: 0.04, aty: 0.1, pad: 0.1, palm: 0.15, z: 0.12, cm: 8, cp: 8, cd: 8 };
const picked = [];
for (const r0 of pool) {   // distinct starts: skip a start whose frame is close to one already picked
  if (picked.length >= nRef) break;
  if (picked.some(q => Math.abs(q.p.rise - r0.p.rise) < 6 && Math.abs(q.p.yaw - r0.p.yaw) < 6 && Math.abs(q.p.roll - r0.p.roll) < 8)) continue;
  picked.push(r0);
}
const best = [];
for (const r0 of picked) {
  let r = run(r0.p, true);
  for (let sc = 1; sc > 0.12; sc /= 2) {
    let improved = true;
    while (improved) {
      improved = false;
      for (const k of Object.keys(ranges)) for (const sg of [-1, 1]) {
        const p = { ...r.p, [k]: r.p[k] + sg * STEP[k] * sc };
        const [a, b] = ranges[k]; if (p[k] < a || p[k] > b) continue;
        const q = run(p, true); if (q.cost < r.cost - 1e-3) { r = q; improved = true; }
      }
    }
  }
  best.push(r);
}
best.sort((a, b) => a.cost - b.cost);
for (const r of best.slice(0, top)) console.log(fmt(r), '\n   ', JSON.stringify(r.spec), ' angles', ['rise', 'yaw', 'roll'].map(k => r.p[k].toFixed(0)).join('/'), r.fp ? '\n    pose ' + JSON.stringify(r.fp) : '');
