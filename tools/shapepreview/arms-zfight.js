#!/usr/bin/env node
// v060-handflicker: z-fighting check of the POSED first-person arms (tools/modelgen/zfight.js only sees shape JSON; the Native arms
// are built at runtime from the player's own shape, cut at the wrist and drawn piece by piece with the IK bone matrices).
// For every gun of config/viewmodel.json and every outfit it solves the arms with the view-model emulator (viewmodel-emu.js +
// arms-emu.js, the same math as ArmsRig.cs) at the hip, ADS and sprint (--clips: also every action clip, sampled), puts every face of
// both arms into eye space and looks for pairs of faces from different boxes that lie in the same plane (normals parallel or
// anti-parallel: the view model is drawn with face culling off) and overlap in area. Overlap that sits strictly inside another closed
// box of the arms, or where either face is transparent (alpha test), is not visible and is ignored.
//   node tools/shapepreview/arms-zfight.js [gun ...] [--outfits nfield,nshort,nbare,nshirt,ngloves,field,short] [--clips] [--near] [-v]
// Fails (exit 1) on visible coplanar overlap (plane gap < --tol, default 1e-4 blocks = 0.1 mm; the garment shells sit 0.34 mm and more apart and a 24-bit depth buffer
// separates 0.01 mm at the view-model distances). --near also lists (without failing) pairs closer than --near-tol (default 1.25e-3 blocks, about 0.02 seraph units).
'use strict';
const VE = require('./viewmodel-emu.js');
const ARMS = require('./arms-emu.js');
const NA = require('./native-arms.js');
const E = require('./vsemu.js');
const M = E.M;
const CFG = VE.CFG;

const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]];
const mul = (a, k) => [a[0] * k, a[1] * k, a[2] * k];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const norm = a => { const l = Math.hypot(a[0], a[1], a[2]); return l > 1e-12 ? mul(a, 1 / l) : [0, 0, 0]; };
const smooth = x => x * x * (3 - 2 * x);

const NATIVE_OUTFITS = ['nfield', 'nshort', 'nbare', 'nshirt', 'ngloves'];
const GLOVED_OUTFITS = ['field', 'short'];

/** bone-local meshes of an outfit: native -> { R: { upper, fore, hand }, L: {...} }; gloved -> { bone: tris } (both hands) */
const meshCache = {};
function outfitMeshes(name) {
  if (meshCache[name]) return meshCache[name];
  const o = ARMS.OUTFITS[name];
  return meshCache[name] = o.native ? NA.meshes(o) : ARMS.boneMeshes(o);
}

/** faces (quads) of one arm in eye space: { key (box id), label, pts[4], n, tris[2] } */
function armFaces(meshes, native, hand, mats) {
  const out = [];
  for (const [bone, m] of Object.entries(mats)) {
    const tris = native ? meshes[hand][bone] : meshes[bone];
    if (!tris) continue;
    for (let i = 0; i + 1 < tris.length; i += 2) {
      const a = tris[i], b = tris[i + 1];
      const P = [a.p[0], a.p[1], a.p[2], b.p[2]].map(p => M.pt(m, p).slice(0, 3));
      const tw = [a, b].map(t => ({ ...t, p: t.p.map(p => M.pt(m, p).slice(0, 3)) }));
      const n = norm(cross(sub(P[1], P[0]), sub(P[2], P[0])));
      if (n[0] === 0 && n[1] === 0 && n[2] === 0) continue;
      const box = hand + ':' + bone + ':' + (a.el || a.name);
      out.push({ key: box, label: hand + ' ' + bone + ' ' + a.name + ' ' + (a.face || '?'), pts: P, n, d: dot(n, P[0]), tris: tw });
    }
  }
  return out;
}

/** closed boxes (6 faces) as inward-facing plane sets, for the "hidden inside another box" test */
function boxes(faces) {
  const by = new Map();
  for (const f of faces) { if (!by.has(f.key)) by.set(f.key, []); by.get(f.key).push(f); }
  const out = [];
  for (const [key, fs] of by) {
    if (fs.length !== 6) continue;
    const c = mul(fs.reduce((s, f) => add(s, f.pts.reduce((q, p) => add(q, p), [0, 0, 0])), [0, 0, 0]), 1 / 24);
    out.push({ key, planes: fs.map(f => { const s = dot(f.n, c) - f.d < 0 ? 1 : -1; return { n: mul(f.n, s), d: f.d * s }; }) });   // outward
  }
  return out;
}
const inside = (b, p, margin) => b.planes.every(pl => dot(pl.n, p) - pl.d < -margin);

/** convex polygon clip (Sutherland-Hodgman), 2D, both counter-clockwise */
function clip2(subject, clipper) {
  let out = subject;
  for (let i = 0; i < clipper.length && out.length; i++) {
    const A = clipper[i], B = clipper[(i + 1) % clipper.length];
    const side = p => (B[0] - A[0]) * (p[1] - A[1]) - (B[1] - A[1]) * (p[0] - A[0]);
    const inp = out; out = [];
    for (let j = 0; j < inp.length; j++) {
      const P = inp[j], Q = inp[(j + 1) % inp.length], sp = side(P), sq = side(Q);
      if (sp >= 0) out.push(P);
      if ((sp >= 0) !== (sq >= 0)) { const t = sp / (sp - sq); out.push([P[0] + (Q[0] - P[0]) * t, P[1] + (Q[1] - P[1]) * t]); }
    }
  }
  return out;
}
const area2 = poly => { let s = 0; for (let i = 0; i < poly.length; i++) { const a = poly[i], b = poly[(i + 1) % poly.length]; s += a[0] * b[1] - b[0] * a[1]; } return s / 2; };
const ccw = poly => (area2(poly) < 0 ? poly.slice().reverse() : poly);

/** texture alpha of a face at an eye-space point on it (null texture / uv = opaque) */
function alphaAt(f, p) {
  for (const t of f.tris) {
    if (!t.tex || !t.uv) return 255;
    const [a, b, c] = t.p, v0 = sub(b, a), v1 = sub(c, a), v2 = sub(p, a);
    const d00 = dot(v0, v0), d01 = dot(v0, v1), d11 = dot(v1, v1), d20 = dot(v2, v0), d21 = dot(v2, v1), den = d00 * d11 - d01 * d01;
    if (Math.abs(den) < 1e-18) continue;
    const v = (d11 * d20 - d01 * d21) / den, w = (d00 * d21 - d01 * d20) / den, u = 1 - v - w;
    if (u < -1e-4 || v < -1e-4 || w < -1e-4) continue;
    const uu = t.uv[0][0] * u + t.uv[1][0] * v + t.uv[2][0] * w, vv = t.uv[0][1] * u + t.uv[1][1] * v + t.uv[2][1] * w;
    const x = Math.min(t.tex.w - 1, Math.max(0, Math.floor(uu * t.tex.w))), y = Math.min(t.tex.h - 1, Math.max(0, Math.floor(vv * t.tex.h)));
    return t.tex.data[(y * t.tex.w + x) * 4 + 3];
  }
  return 255;
}

/**
 * Coplanar overlapping face pairs of a set of eye-space faces. Returns [{ a, b, gap, area, visArea }] (blocks, blocks^2), visArea =
 * the overlap area that is neither inside another closed box nor transparent on either face.
 */
function coplanar(faces, tol) {
  const bx = boxes(faces), res = [];
  for (let i = 0; i < faces.length; i++) {
    const A = faces[i];
    for (let j = i + 1; j < faces.length; j++) {
      const B = faces[j];
      if (A.key === B.key) continue;
      const nd = dot(A.n, B.n);
      if (Math.abs(nd) < 0.99985) continue;                       // ~1 degree
      let gap = 0; for (const p of B.pts) gap = Math.max(gap, Math.abs(dot(A.n, p) - A.d));
      if (gap > tol) continue;
      const u = norm(sub(A.pts[1], A.pts[0])), v = cross(A.n, u), o = A.pts[0];
      const to2 = p => { const q = sub(p, o); return [dot(q, u), dot(q, v)]; };
      const poly = clip2(ccw(B.pts.map(to2)), ccw(A.pts.map(to2)));
      if (poly.length < 3) continue;
      const area = Math.abs(area2(poly));
      if (area < 1e-9) continue;                                   // < 0.001 mm^2 x 1000: edges touching
      // visible part: sample the overlap polygon (fan triangles, barycentric grid)
      const P3 = q => add(o, add(mul(u, q[0]), mul(v, q[1])));
      let tot = 0, vis = 0;
      for (let k = 1; k + 1 < poly.length; k++) {
        const t0 = poly[0], t1 = poly[k], t2 = poly[k + 1], N = 6;
        for (let a = 0; a < N; a++) for (let b = 0; b < N - a; b++) {
          const wa = (a + 1 / 3) / N, wb = (b + 1 / 3) / N, wc = 1 - wa - wb;
          const q = [t0[0] * wc + t1[0] * wa + t2[0] * wb, t0[1] * wc + t1[1] * wa + t2[1] * wb], p = P3(q);
          tot++;
          // hidden when the arms' solid (the union of the closed boxes, the pair's own included) is on both sides of the point:
          // inside a third box, between two touching boxes (back-to-back faces) or under the forearm (a cap inside the sleeve)
          const fr = add(p, mul(A.n, 1e-4)), bk = sub(p, mul(A.n, 1e-4));
          if (bx.some(b2 => inside(b2, fr, 0)) && bx.some(b2 => inside(b2, bk, 0))) continue;
          if (alphaAt(A, p) < 13 || alphaAt(B, p) < 13) continue;   // alphaTest 0.05 discards it
          vis++;
        }
      }
      res.push({ a: A.label, b: B.label, gap, area, visArea: tot ? area * vis / tot : 0, opposite: nd < 0 });
    }
  }
  return res;
}

// ------------------------------------------------------------------ poses
const restOf = S => S.G.leftRest || (S.gl && S.G.anchors.gripLgl ? 'gripLgl' : S.foregrip && S.G.anchors.gripLfg ? 'gripLfg' : 'gripL');
function solvePose(S, st) {
  const ev = VE.evaluate(S, st);
  const motion = M.T(M.ident(), ev.mot.pos[0], ev.mot.pos[1], -ev.mot.pos[2]);
  return ARMS.solve({ CFG, cat: S.cat, gun: ev.m, partMats: ev.partMats, anchors: S.G.anchors, restL: restOf(S), scale: S.G.scale, motion, clip: ev.C, t: st.t || 0, sprint: smooth(st.sprint || 0), ads: smooth(st.ads || 0), adsShoulder: S.G.adsShoulder });
}
function poses(S, clips) {
  const out = [['hip', { ammo: 5 }], ['ads', { ammo: 5, ads: 1 }], ['sprint', { ammo: 5, sprint: 1 }]];
  if (clips) {
    const seen = new Set();
    for (const [role, name] of Object.entries(S.G.clips || {})) {
      if (!name || !CFG.clips[name] || seen.has(name)) continue;
      seen.add(name);
      for (const t of [0.1, 0.25, 0.4, 0.55, 0.7, 0.85]) out.push([role + '@' + t, { ammo: 5, clip: name, t, shell: role.startsWith('shellInsert') ? 1 : 0 }]);
    }
  }
  return out;
}

/** native-only boxes the gloved rig has as well: whether an outfit is the Native style */
const isNative = o => !!ARMS.OUTFITS[o].native;

function run(opts = {}) {
  const ids = opts.ids && opts.ids.length ? opts.ids : Object.keys(CFG.guns || {});
  const outfits = opts.outfits || NATIVE_OUTFITS.concat(GLOVED_OUTFITS);
  const tol = opts.tol ?? 1e-4, nearTol = opts.near ? (opts.nearTol ?? 1.25e-3) : tol;
  const agg = new Map();   // signature -> { outfit, kind, a, b, n, maxVis, gap, where }
  let poseCount = 0;
  const skipped = new Set();
  for (const id of ids) {
    let S;
    try { S = VE.gunSetup(id, []); } catch (e) { if (opts.verbose) console.log('skip', id, e.message); continue; }
    if (!S.G || !S.G.anchors || !S.G.anchors.gripR) { if (opts.verbose) console.log('skip', id, '(no hand anchors)'); continue; }
    for (const [pname, st] of poses(S, opts.clips)) {
      let res;
      try { res = solvePose(S, st); } catch (e) { if (opts.verbose) console.log('skip', id, pname, e.message); continue; }
      poseCount++;
      for (const of of outfits) {
        let meshes;
        try { meshes = outfitMeshes(of); } catch (e) { if (!skipped.has(of)) { skipped.add(of); console.log('arms-zfight: outfit ' + of + ' skipped (' + e.message + ')'); } continue; }   // --seraph outfits need the game's assets
        const nat = isNative(of);
        const faces = armFaces(meshes, nat, 'R', res.R.mats).concat(armFaces(meshes, nat, 'L', res.L.mats));
        for (const r of coplanar(faces, nearTol)) {
          if (r.visArea < 1e-8) continue;                          // 0.01 mm^2: hidden
          const kind = r.gap < tol ? 'coplanar' : 'near';
          const sig = of + '|' + kind + '|' + [r.a, r.b].sort().join(' <> ');
          const g = agg.get(sig) || { outfit: of, kind, a: r.a, b: r.b, n: 0, maxVis: 0, gap: r.gap, where: '' };
          g.n++; if (r.visArea > g.maxVis) { g.maxVis = r.visArea; g.where = id + ' ' + pname; } g.gap = Math.max(g.gap, r.gap);
          agg.set(sig, g);
        }
      }
    }
  }
  return { poseCount, ids, outfits, list: [...agg.values()].sort((x, y) => (x.kind === y.kind ? y.maxVis - x.maxVis : x.kind === 'coplanar' ? -1 : 1)) };
}

if (require.main === module) {
  const args = process.argv.slice(2);
  const val = k => { const i = args.indexOf(k); if (i < 0) return null; const v = args[i + 1]; args.splice(i, 2); return v; };
  const outfits = val('--outfits'), tol = val('--tol'), nearTol = val('--near-tol');
  const opts = { outfits: outfits ? outfits.split(',') : null, tol: tol ? +tol : undefined, nearTol: nearTol ? +nearTol : undefined, clips: args.includes('--clips'), near: args.includes('--near'), verbose: args.includes('-v') };
  opts.ids = args.filter(a => !a.startsWith('-'));
  const t0 = Date.now();
  const r = run(opts);
  const bad = r.list.filter(g => g.kind === 'coplanar');
  for (const g of r.list) console.log(`${g.kind.padEnd(8)} ${g.outfit.padEnd(7)} ${g.a}  <>  ${g.b}   poses ${g.n}, visible up to ${(g.maxVis * 1e6).toFixed(2)} mm^2 (${g.where}), gap ${(g.gap * 1000).toFixed(3)} mm`);
  console.log(`arms-zfight: ${r.ids.length} guns, ${r.poseCount} poses, outfits ${r.outfits.join(',')}: ${bad.length} visible coplanar face pair(s)` + (opts.near ? `, ${r.list.length - bad.length} near pair(s)` : '') + ` (${((Date.now() - t0) / 1000).toFixed(1)} s)`);
  process.exit(bad.length ? 1 : 0);
}
module.exports = { run, coplanar, armFaces };
