// v052-nativearms: the "Native" first-person arm style for the view-model emulator. A 1:1 port of the geometry pipeline in
// ModernArsenal/src/Firearms/Client/ViewModel/NativeArms.cs (same config: config/fparms.json "native", written by
// tools/modelgen/gen-arms.js): the upper / lower arm element subtrees of a seraph-layout shape, flattened (rest rotation of the
// arm ignored), the lower arm cut at the wrist into forearm + hand (the hand piece reaches `overlap` back into the forearm), each
// piece mapped into its IK bone frame (X distal, Y dorsal, mesh -Z = thumb side; the left arm mirrored like the gloved rig).
// Sources: the generated fallback shape (shapes/entity/fparms-native.json, tinted) or, with --seraph, the vanilla seraph arms with a
// skin texture and optional vanilla garments step-parented on (what the game composes from the player's own shape).
'use strict';
const fs = require('fs'), path = require('path');
const E = require('./vsemu.js');
const M = E.M;
const A = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal');
const RIG = JSON.parse(fs.readFileSync(path.join(A, 'config/fparms.json'), 'utf8'));
const N = RIG.native;

const FACE_KEYS = ['north', 'east', 'south', 'west', 'up', 'down'];
// side faces: which uv entries run along the element's Y axis (bottom, top) for uv rotation 0 / 90 / 180 / 270 (ShapeTesselator +
// CubeMeshUtil.CubeUvCoords: rotation 0 = v from uv[3] at the bottom to uv[1] at the top)
const Y_UV = [[3, 1], [2, 0], [1, 3], [0, 2]];
const rotIdx = f => ((Math.round((f.rotation || 0) / 90) % 4) + 4) % 4;

function find(list, name) {
  for (const e of list || []) { if (e.name === name) return e; const c = find(e.children, name); if (c) return c; }
  return null;
}
const isRigid = e => (e.rotationX || 0) !== 0 || (e.rotationY || 0) !== 0 || (e.rotationZ || 0) !== 0 || (e.scaleX ?? 1) !== 1 || (e.scaleY ?? 1) !== 1 || (e.scaleZ ?? 1) !== 1 || e.from[1] > e.to[1];
const addV = (a, b) => a.map((v, i) => v + b[i]);
/** flat (unrotated) copies of every element in absolute coordinates of the root's parent frame; rotated sub-trees stay whole (rigid) */
function flatten(e, off, root, skip, keep, flat, rigid) {
  if (e === skip || !keep(e)) return;
  if (!root && isRigid(e)) {
    const c = JSON.parse(JSON.stringify(e));
    c.from = addV(e.from, off); c.to = addV(e.to, off); c.rotationOrigin = addV(e.rotationOrigin || [0, 0, 0], off);
    rigid.push(c); return;
  }
  const f = { name: e.name, from: addV(e.from, off), to: addV(e.to, off), faces: e.faces };
  if (e.faces && Object.keys(e.faces).length) flat.push(f);
  for (const ch of e.children || []) flatten(ch, addV(off, e.from), false, skip, keep, flat, rigid);
}
/** the part of a flat element between heights lo..hi (absolute y), side-face uvs cut to match, caps = the original up / down faces */
function slice(f, lo, hi) {
  const y0 = f.from[1], y1 = f.to[1], h = y1 - y0, a = (lo - y0) / h, b = (hi - y0) / h;
  const faces = {};
  for (const [k, fc] of Object.entries(f.faces || {})) {
    const i = FACE_KEYS.findIndex(q => q === k || q[0] === k);
    if (i < 0 || i >= 4 || !fc.uv) { faces[k] = fc; continue; }
    const [bi, ti] = Y_UV[rotIdx(fc)], uv = fc.uv.slice(), ub = fc.uv[bi], ut = fc.uv[ti];
    uv[bi] = ub + (ut - ub) * a; uv[ti] = ub + (ut - ub) * b;
    faces[k] = Object.assign({}, fc, { uv });
  }
  return { name: f.name, from: [f.from[0], lo, f.from[2]], to: [f.to[0], hi, f.to[2]], faces };
}
/**
 * v060-handflicker: the flat elements that a cut at height `plane` slices (they reach past it on both sides) -> their rank by cross
 * section (smallest first, then element order). A slice keeps the element's own up / down face as its cap, so without this every layer
 * (skin, sleeve, cuff, glove) put a cap in the SAME plane and they z-fought where the cap shows: under the wrist (the hand piece's
 * proximal caps below the forearm) and on the back / thumb side (the forearm's distal caps beside the hand). Each rank moves the cap
 * capStep further out of its piece, so a bigger shell's cap covers the smaller ones like closed nested boxes.
 */
function capRanks(els, plane) {
  const area = f => Math.abs((f.to[0] - f.from[0]) * (f.to[2] - f.from[2]));
  const cut = els.map((f, i) => [f, i]).filter(([f]) => f.from[1] < plane - 1e-4 && f.to[1] > plane + 1e-4);
  cut.sort((a, b) => area(a[0]) - area(b[0]) || a[1] - b[1]);
  return new Map(cut.map(([f], k) => [f, k]));
}
/** column-major matrix: seraph coords (blocks = units / 16) -> bone-local mesh units */
function pieceMat(ls, g, py, cx, cz, left, off) {
  const s = left ? 1 : -1, o = off || [0, 0, 0];
  return [0, 0, g, 0, -ls, 0, 0, 0, 0, s * g, 0, 0, ls * py / 16 + o[0] / 16, -s * g * cz / 16 + o[1] / 16, -g * cx / 16 + o[2] / 16, 1];
}

/** Every piece of one arm: { upper, fore, hand } lists of shape elements + their matrices (same numbers as NativeArms.cs). */
function pieces(shape, side, keep = () => true) {
  const names = N.arms[side], U = find(shape.elements, names.upper), L = U && find(U.children, names.lower);
  if (!U || !L) return null;
  const left = side === 'L';
  const up = [], upR = [], lo = [], loR = [];
  flatten(U, [0, 0, 0], true, L, keep, up, upR);
  flatten(L, [0, 0, 0], true, null, keep, lo, loR);
  const sp = U.rotationOrigin, ep = addV(U.from, L.rotationOrigin);
  const elbowLen = sp[1] - ep[1];
  const ux = (U.from[0] + U.to[0]) / 2, uz = (U.from[2] + U.to[2]) / 2;
  const lp = L.rotationOrigin, lx = (L.from[0] + L.to[0]) / 2, lz = (L.from[2] + L.to[2]) / 2;
  const distal = Math.min(L.from[1], L.to[1]), cut = distal + N.handLen, foreLen = lp[1] - cut, ov = cut + N.overlap;
  const fore = [], hand = [];
  // v060-handflicker: the layers cut at one plane (skin, sleeve, cuff, glove) get their caps staggered (capRanks)
  const step = N.capStep ?? 0.02, rc = capRanks(lo, cut), ro = capRanks(lo, ov);
  for (const f of lo) {
    const y0 = f.from[1], y1 = f.to[1];
    const c0 = Math.max(y0, cut - (rc.get(f) || 0) * step), c1 = Math.min(y1, ov + (ro.get(f) || 0) * step);
    if (y1 > cut + 1e-4) fore.push(y0 >= c0 ? f : slice(f, c0, y1));
    if (y0 < ov - 1e-4) hand.push(y1 <= c1 ? f : slice(f, y0, c1));
  }
  for (const r of loR) ((r.from[1] + r.to[1]) / 2 < cut ? hand : fore).push(r);
  const H = N.hand;
  return {
    upper: { els: up.concat(upR), mat: pieceMat(RIG.upperLen / elbowLen, N.upperGirth, sp[1], ux, uz, left) },
    fore: { els: fore, mat: pieceMat(RIG.foreLen / foreLen, N.foreGirth, lp[1], lx, lz, left) },
    hand: { els: hand, mat: pieceMat(H.len, H.girth, cut, lx, lz, left, left && H.offsetL ? H.offsetL : H.offset) },   // v0.600: own offset for the support hand
    box: { hand: [L.to[0] - L.from[0], N.handLen, L.to[2] - L.from[2]] },
  };
}

// ------------------------------------------------------------------ emulator meshes
const tintCache = new Map();
function tinted(tex, c) {
  if (!tex || !c) return tex;
  const key = c.join(','); let m = tintCache.get(tex); if (!m) tintCache.set(tex, m = new Map());
  if (m.has(key)) return m.get(key);
  const d = Buffer.from(tex.data); for (let i = 0; i < d.length; i += 4) { d[i] = Math.min(255, d[i] * c[0]); d[i + 1] = Math.min(255, d[i + 1] * c[1]); d[i + 2] = Math.min(255, d[i + 2] * c[2]); }
  const t = { w: tex.w, h: tex.h, data: d }; m.set(key, t); return t;
}
/** step-parent garment shapes onto a seraph shape (Shape.StepParentShape: an element with stepParentName becomes a child of it) */
function stepParent(shape, garment, prefix) {
  const out = JSON.parse(JSON.stringify(shape));
  const g = JSON.parse(JSON.stringify(garment));
  const ren = e => { for (const f of Object.values(e.faces || {})) if (f.texture) f.texture = '#' + prefix + f.texture.replace(/^#/, ''); (e.children || []).forEach(ren); };
  for (const e of g.elements) {
    ren(e);
    const p = e.stepParentName && find(out.elements, e.stepParentName);
    if (p) (p.children = p.children || []).push(e);
  }
  out.textures = Object.assign({}, out.textures);
  out.textureSizes = Object.assign({}, out.textureSizes);
  for (const [k, v] of Object.entries(g.textures || {})) { out.textures[prefix + k] = v; out.textureSizes[prefix + k] = (g.textureSizes || {})[k] || [g.textureWidth || 16, g.textureHeight || 16]; }
  return out;
}
/**
 * outfit: { native: 'fallback', bare, sleeve, skin } (fallback shape, tinted) or { native: 'seraph', skinTex: 'game:entity/humanoid/seraphskinparts/body/skin5',
 * garments: [{ shape: 'game:entity/humanoid/seraph/clothing/upperbody/longsleeve', textures: { shirt: 'game:entity/...' } }] }
 * -> { R: { upper, fore, hand }, L: {...} } triangles in bone-local mesh units
 */
function meshes(outfit) {
  let shape, domain = 'modernarsenal', texOverride = {}, keep = () => true, tintOf = () => null;
  if (outfit.native === 'seraph') {
    shape = E.loadShape('entity/humanoid/seraph-faceless');
    domain = 'game';
    texOverride.seraph = outfit.skinTex || 'game:entity/humanoid/seraphskinparts/body/skin5';
    shape.textureSizes = Object.assign({}, shape.textureSizes, { seraph: [32, 76] });
    (outfit.garments || []).forEach((g, i) => {
      const gs = E.loadShape(g.shape.replace(/^game:/, ''));
      for (const [k, v] of Object.entries(g.textures || {})) gs.textures = Object.assign({}, gs.textures, { [k]: v });
      shape = stepParent(shape, gs, 'g' + i + '-');
    });
  } else {
    shape = E.loadShape(N.fallbackShape.replace('shapes/', '').replace('.json', ''), 'modernarsenal');
    const variant = outfit.bare ? 'short' : 'long';
    keep = e => { const fe = N.fallbackElements[e.name]; return !fe || fe.variant === 'all' || fe.variant === variant; };
    tintOf = name => { const fe = N.fallbackElements[name]; if (!fe) return null; return fe.tint === 'sleeve' ? outfit.sleeve : fe.tint === 'cuff' ? outfit.sleeve.map(v => v * 0.78) : fe.tint === 'skin' ? outfit.skin : null; };
  }
  const out = {};
  for (const side of ['R', 'L']) {
    const P = pieces(shape, side, keep);
    out[side] = {};
    if (!P) continue;
    for (const k of ['upper', 'fore', 'hand']) {
      // one element at a time: every triangle carries el = '<piece>:<element index>' (arms-zfight.js tells the boxes apart by it)
      out[side][k] = P[k].els.flatMap((el, i) => {
        const sh = { elements: [el], textures: shape.textures, textureSizes: shape.textureSizes, textureWidth: shape.textureWidth, textureHeight: shape.textureHeight };
        return E.tesselate(sh, { domain, textures: texOverride }).map(t => ({ ...t, el: k + ':' + i, p: t.p.map(p => M.pt(P[k].mat, p).slice(0, 3)), tex: tinted(t.tex, tintOf(t.name)) }));
      });
    }
  }
  return out;
}
module.exports = { meshes, pieces, slice, flatten, pieceMat, N };
