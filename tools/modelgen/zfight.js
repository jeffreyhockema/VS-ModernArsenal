// Z-fighting detector for VS shape JSON.
// Finds pairs of ENABLED faces (from different elements) that face the same direction, lie in the same plane
// (within EPS) and overlap in area. Those flicker in game ("z-fighting"). Faces that are coplanar but back-to-back
// (opposite normals) are ignored (backface culling hides one of them).
// Usage: node tools/modelgen/zfight.js <shape.json | dir> [...more] [--eps 0.004] [--min-area 0.0025] [--json]
// Exit code 1 when any z-fight is found.
'use strict';
const fs = require('fs'), path = require('path');

const args = process.argv.slice(2);
const opt = (k, d) => { const i = args.indexOf(k); return i >= 0 ? +args[i + 1] : d; };
const EPS = opt('--eps', 0.004), MIN_AREA = opt('--min-area', 0.0025), asJson = args.includes('--json');
const inputs = args.filter((a, i) => !a.startsWith('--') && !(i > 0 && args[i - 1].startsWith('--') && args[i - 1] !== '--json'));

function collect(p) {
  const st = fs.statSync(p);
  if (st.isDirectory()) return fs.readdirSync(p).flatMap(f => collect(path.join(p, f)));
  return p.endsWith('.json') ? [p] : [];
}

const rad = d => d * Math.PI / 180;
const rotX = (v, a) => { const c = Math.cos(a), s = Math.sin(a); return [v[0], v[1] * c - v[2] * s, v[1] * s + v[2] * c]; };
const rotY = (v, a) => { const c = Math.cos(a), s = Math.sin(a); return [v[0] * c + v[2] * s, v[1], -v[0] * s + v[2] * c]; };
const rotZ = (v, a) => { const c = Math.cos(a), s = Math.sin(a); return [v[0] * c - v[1] * s, v[0] * s + v[1] * c, v[2]]; };
function applyChain(p, chain) {
  for (let i = chain.length - 1; i >= 0; i--) {
    const t = chain[i]; let v = [p[0] - t.o[0], p[1] - t.o[1], p[2] - t.o[2]];
    if (t.rx) v = rotX(v, rad(t.rx)); if (t.ry) v = rotY(v, rad(t.ry)); if (t.rz) v = rotZ(v, rad(t.rz));
    p = [v[0] + t.o[0], v[1] + t.o[1], v[2] + t.o[2]];
  }
  return p;
}
const FACE_DEF = {
  north: [[1, 0, 0], [0, 0, 0], [0, 1, 0], [1, 1, 0]], south: [[0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]],
  east: [[1, 0, 1], [1, 0, 0], [1, 1, 0], [1, 1, 1]], west: [[0, 0, 0], [0, 0, 1], [0, 1, 1], [0, 1, 0]],
  up: [[0, 1, 1], [1, 1, 1], [1, 1, 0], [0, 1, 0]], down: [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]] };
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const norm = a => { const l = Math.hypot(...a) || 1; return a.map(x => x / l); };

function facesOf(shape) {
  const out = [];
  (function walk(elems, offset, chain) {
    for (const e of elems || []) {
      const from = e.from.map((v, i) => v + offset[i]), to = e.to.map((v, i) => v + offset[i]);
      const ro = e.rotationOrigin ? e.rotationOrigin.map((v, i) => v + offset[i]) : from;
      const myChain = chain.concat([{ o: ro, rx: e.rotationX || 0, ry: e.rotationY || 0, rz: e.rotationZ || 0 }]);
      for (const [fname, def] of Object.entries(FACE_DEF)) {
        const f = (e.faces || {})[fname]; if (!f || f.enabled === false) continue;
        const pts = def.map(c => applyChain([c[0] ? to[0] : from[0], c[1] ? to[1] : from[1], c[2] ? to[2] : from[2]], myChain));
        const u = norm(sub(pts[1], pts[0])), n = norm(cross(sub(pts[1], pts[0]), sub(pts[2], pts[0])));
        if (!isFinite(n[0]) || Math.hypot(...cross(sub(pts[1], pts[0]), sub(pts[2], pts[0]))) < 1e-9) continue; // degenerate
        out.push({ elem: e.name || '(unnamed)', face: fname, tex: f.texture, pts, n, u, v: cross(n, u), d: dot(n, pts[0]) });
      }
      if (e.children) walk(e.children, from, myChain);
    }
  })(shape.elements, [0, 0, 0], []);
  return out;
}

function overlapArea(a, b) {
  // project both quads into a's (u,v) plane basis and intersect their 2D AABBs (exact for same-orientation rectangles)
  const pr = q => q.pts.map(p => [dot(p, a.u), dot(p, a.v)]);
  const A = pr(a), B = pr(b);
  const bb = P => [Math.min(...P.map(p => p[0])), Math.max(...P.map(p => p[0])), Math.min(...P.map(p => p[1])), Math.max(...P.map(p => p[1]))];
  const [ax0, ax1, ay0, ay1] = bb(A), [bx0, bx1, by0, by1] = bb(B);
  const w = Math.min(ax1, bx1) - Math.max(ax0, bx0), h = Math.min(ay1, by1) - Math.max(ay0, by0);
  return w > 0 && h > 0 ? { area: w * h, rect: [Math.max(ax0, bx0), Math.max(ay0, by0), Math.min(ax1, bx1), Math.min(ay1, by1)] } : null;
}

let total = 0; const report = {};
for (const file of inputs.flatMap(collect)) {
  let shape; try { shape = JSON.parse(fs.readFileSync(file, 'utf8').replace(/^﻿/, '')); } catch { continue; }
  if (!Array.isArray(shape.elements)) continue;
  const faces = facesOf(shape), hits = [];
  for (let i = 0; i < faces.length; i++) for (let j = i + 1; j < faces.length; j++) {
    const a = faces[i], b = faces[j];
    if (a.elem === b.elem && a.face === b.face) continue;
    if (dot(a.n, b.n) < 0.9995) continue;        // must face the same way
    if (Math.abs(a.d - b.d) > EPS) continue;      // must be (almost) the same plane
    const ov = overlapArea(a, b); if (!ov || ov.area < MIN_AREA) continue;
    hits.push({ a: `${a.elem}.${a.face}`, b: `${b.elem}.${b.face}`, texA: a.tex, texB: b.tex, sameTexture: a.tex === b.tex, area: +ov.area.toFixed(4), planeGap: +Math.abs(a.d - b.d).toFixed(5) });
  }
  if (hits.length) { report[file] = hits; total += hits.length; }
}

if (asJson) console.log(JSON.stringify(report, null, 1));
else {
  for (const [file, hits] of Object.entries(report)) {
    console.log(`\n${path.relative(process.cwd(), file)}  (${hits.length} z-fighting face pair(s))`);
    for (const h of hits.sort((x, y) => y.area - x.area))
      console.log(`  ${h.a}  <->  ${h.b}   area ${h.area} u²${h.sameTexture ? '  [same texture: less visible]' : ''}`);
  }
  console.log(`\nzfight: ${total} face pair(s) in ${Object.keys(report).length} shape(s)`);
}
process.exit(total ? 1 : 0);
