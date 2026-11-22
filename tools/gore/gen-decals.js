#!/usr/bin/env node
// Procedural gore decal atlas (pure Node, deterministic).
// Output: ModernArsenal/assets/modernarsenal/textures/gore/decalatlas.png (1024x1024 RGBA, straight alpha, 4 px gutters)
//         ModernArsenal/assets/modernarsenal/config/gore/decalatlas.json  { width, height, sets: { "<set>": [[x,y,w,h], ...] } }
//         tools/gore/out/atlas-{dark,chalk}.png, sets-{dark,chalk}.png  (contact sheets with --sheets, magnified x2 where it fits; git-ignored)
// Sets and variant counts are the contract in docs/GORE_ARCHITECTURE.md 5.4. Tile sizes differ from the doc's nominal 128 px
// (splats are 96 px) so that everything fits one 1024x1024 texture: consumers must use the rects from the index.
// Variant convention (every set): the first variants are FRESH (wet, glossy, saturated), the last one or two are DRIED
// (dark, matte, cracked). Colours are baked in: tint with white (or a gentle age darkening), do not tint with the fluid colour.
// Usage: node tools/gore/gen-decals.js [--sheets]
'use strict';
const path = require('path');
const { ASSETS, clamp, smooth, mix, mixc, rng, noiser, Img, writeFile, writeJson } = require('./lib.js');

const GUTTER = 4;
const ATLAS = 1024;

// ------------------------------------------------------------------------------------------------ fluids
const FLUID = {
  blood: { thin: [168, 20, 22], thick: [118, 6, 10], dark: [64, 2, 6], hi: [236, 120, 108], dried: [78, 16, 12], driedHi: [104, 32, 22], alpha: 1, glint: 0 },
  ichor: { thin: [74, 52, 98], thick: [38, 22, 56], dark: [14, 8, 24], hi: [120, 232, 252], dried: [30, 22, 40], driedHi: [44, 34, 58], alpha: 1, glint: 1 },
  oil: { thin: [52, 42, 28], thick: [22, 18, 14], dark: [6, 5, 4], hi: [130, 140, 160], dried: [36, 30, 22], driedHi: [52, 44, 32], alpha: 1, glint: 0.4 },
  juice: { thin: [230, 74, 90], thick: [192, 34, 54], dark: [124, 16, 32], hi: [255, 214, 210], dried: [152, 52, 62], driedHi: [176, 76, 82], alpha: 0.95, glint: 0 },
  gel: { thin: [246, 232, 188], thick: [226, 206, 142], dark: [190, 166, 98], hi: [255, 255, 238], dried: [196, 176, 120], driedHi: [214, 196, 140], alpha: 0.78, glint: 0 },
};

// ------------------------------------------------------------------------------------------------ fields (coverage + thickness)
// A field is { w, h, cov: Float32Array, thick: Float32Array }; cov is the soft shape mask 0..1, thick 0..1 where the fluid pools.
function newField(w, h) { return { w, h, cov: new Float32Array(w * h), thick: new Float32Array(w * h) }; }
function addD(f, x, y, d, thickD) { // union of a signed-distance sample (pixels, >0 inside)
  const i = y * f.w + x, c = smooth(-0.9, 0.9, d);
  if (c > f.cov[i]) f.cov[i] = c;
  const t = clamp(thickD === undefined ? d / 6 : thickD);
  if (t > f.thick[i]) f.thick[i] = t;
}

function fieldSplat(S, seed) {
  const R = rng(seed), N = noiser(seed * 7 + 3), f = newField(S, S), half = S / 2, k = S / 96;
  const mainR = half * (0.26 + R() * 0.12);
  const nArms = 6 + (R() * 7 | 0);
  const arms = [];
  for (let i = 0; i < nArms; i++) {
    const long = R() < 0.4;
    arms.push({ a: R() * Math.PI * 2, L: half * (long ? 0.62 + R() * 0.3 : 0.36 + R() * 0.2), w0: k * (0.9 + R() * 1.8), wob: R() * 50 });
  }
  const sats = [];
  const nSat = 10 + (R() * 14 | 0);
  for (let i = 0; i < nSat; i++) {
    const near = R() < 0.55, a = R() * Math.PI * 2;
    const dist = mainR * (1.25 + R() * 0.6) + (near ? 0 : half * R() * 0.5);
    const rad = k * (0.7 + R() * (near ? 2.4 : 1.4));
    sats.push({ x: Math.cos(a) * dist, y: Math.sin(a) * dist, rad, ex: 1 + R() * 0.9, a });
  }
  // arm-tip drops
  for (const ar of arms) if (R() < 0.7) { const dd = ar.L + k * (1 + R() * 3); sats.push({ x: Math.cos(ar.a) * dd, y: Math.sin(ar.a) * dd, rad: k * (0.8 + R() * 1.3), ex: 1.5, a: ar.a }); }
  const lobes = 3 + (R() * 3 | 0), lobePh = R() * 6.28;
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const dx = x + 0.5 - half, dy = y + 0.5 - half, r = Math.hypot(dx, dy), th = Math.atan2(dy, dx);
    const cs = Math.cos(th), sn = Math.sin(th);
    const bnd = mainR * (1 + 0.55 * (N.fbm(cs * 1.6 + 9, sn * 1.6 + 4, 3) - 0.5) + 0.18 * Math.sin(th * lobes + lobePh));
    let d = bnd - r, td = (bnd - r) / (mainR * 0.55);
    for (const ar of arms) {
      const ca = Math.cos(ar.a), sa = Math.sin(ar.a);
      const t = dx * ca + dy * sa, perp = Math.abs(-dx * sa + dy * ca) + 0.7 * k * (N.n2(t * 0.12 + ar.wob, ar.wob) - 0.5) * 2;
      if (t <= 0 || t > ar.L) continue;
      const u = t / ar.L, w = ar.w0 * Math.pow(1 - u, 0.8) + 0.25 * k + (1 - smooth(0, 0.2, u)) * k * 1.5;
      const dk = w - perp;
      if (dk > d) { d = dk; td = Math.max(td, dk / (2 * k)); }
    }
    for (const s of sats) {
      const ox = dx - s.x, oy = dy - s.y, c = Math.cos(s.a), si = Math.sin(s.a);
      const ax = (ox * c + oy * si) / s.ex, ay = -ox * si + oy * c, ds = s.rad - Math.hypot(ax, ay);
      if (ds > d) { d = ds; td = Math.max(td, ds / (s.rad * 1.3)); }
    }
    addD(f, x, y, d, td);
  }
  return f;
}

function fieldDrop(S, seed) { // a splash from a falling drop: blob, ragged rim, small crown droplets
  const R = rng(seed), N = noiser(seed * 5 + 1), f = newField(S, S), half = S / 2, k = S / 48;
  const mainR = half * (0.28 + R() * 0.16);
  const nSat = 3 + (R() * 5 | 0), sats = [];
  for (let i = 0; i < nSat; i++) { const a = R() * 6.28, dist = mainR * (1.2 + R() * 0.7); sats.push({ x: Math.cos(a) * dist, y: Math.sin(a) * dist, rad: k * (0.5 + R() * 1.1) }); }
  const ph = R() * 6.28, spikes = 5 + (R() * 4 | 0);
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const dx = x + 0.5 - half, dy = y + 0.5 - half, r = Math.hypot(dx, dy), th = Math.atan2(dy, dx);
    const spike = Math.max(0, Math.sin(th * spikes + ph)); // crown fingers
    const bnd = mainR * (1 + 0.35 * (N.fbm(Math.cos(th) * 2 + 3, Math.sin(th) * 2, 3) - 0.5) + 0.3 * spike * spike);
    let d = bnd - r, td = d / (mainR * 0.6);
    for (const s of sats) { const ds = s.rad - Math.hypot(dx - s.x, dy - s.y); if (ds > d) { d = ds; td = ds / s.rad; } }
    addD(f, x, y, d, td);
  }
  return f;
}

function fieldSmear(W, H, seed, variant) { // elongated along +x: a heavier head on the left, thinning run-down to the right
  const R = rng(seed), N = noiser(seed * 3 + 11), f = newField(W, H), cy = H / 2;
  const headR = H * (0.24 + R() * 0.08), len = W * (0.7 + R() * 0.2);
  const fingers = [];
  const nf = 2 + (R() * 3 | 0);
  for (let i = 0; i < nf; i++) fingers.push({ y: (R() - 0.5) * H * 0.35, L: len * (0.55 + R() * 0.45), w: 0.8 + R() * 1.6, ph: R() * 40 });
  const head = W * (0.14 + R() * 0.08);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const px = x + 0.5, py = y + 0.5 - cy;
    // body: ellipse-ish lens whose half-width falls along x
    const u = (px - head) / (len - head);
    const wob = (N.fbm(px * 0.06, seed, 3) - 0.5) * H * 0.3;
    const bodyW = headR * (u < 0 ? Math.sqrt(Math.max(0, 1 - (u * (len - head) / head) ** 2)) : Math.pow(Math.max(0, 1 - u), 0.75)) * (0.85 + 0.3 * N.n2(px * 0.1, 5));
    let d = bodyW - Math.abs(py - wob * (u > 0 ? u : 0)), td = d / (headR * 0.7);
    for (const g of fingers) {
      if (px < head * 0.5 || px > g.L) continue;
      const uu = px / g.L, w = g.w * (1 - uu * 0.6) * (0.8 + 0.4 * N.n2(px * 0.2 + g.ph, g.ph)), dk = w - Math.abs(py - g.y - wob * 0.4 * uu);
      if (dk > d) { d = dk; td = Math.max(td, dk / 2); }
    }
    if (variant === 1) { const dd = headR * 0.55 - Math.hypot(px - len * 0.96, py - wob * 0.8); if (dd > d) { d = dd; td = dd / (headR * 0.5); } }
    addD(f, x, y, d, td);
  }
  return f;
}

function fieldPool(S, seed, round) {
  const R = rng(seed), N = noiser(seed * 9 + 2), f = newField(S, S), half = S / 2;
  const base = half * (round ? 0.62 : 0.5), nl = round ? 3 : 5 + (R() * 3 | 0), ph = R() * 6.28, amp = round ? 0.07 : 0.22;
  const ph2 = R() * 6.28;
  for (let y = 0; y < S; y++) for (let x = 0; x < S; x++) {
    const dx = x + 0.5 - half, dy = y + 0.5 - half, r = Math.hypot(dx, dy), th = Math.atan2(dy, dx);
    const bnd = base * (1 + amp * Math.sin(th * nl + ph) + amp * 0.6 * Math.sin(th * (nl + 2) + ph2) + 0.45 * (N.fbm(Math.cos(th) * 1.8 + 7, Math.sin(th) * 1.8, 3) - 0.5));
    addD(f, x, y, bnd - r, (bnd - r) / (base * 0.5));
  }
  return f;
}

// ------------------------------------------------------------------------------------------------ fluid shading
function shadeFluid(f, fl, seed, dried) {
  const { w, h } = f, N = noiser(seed * 13 + 5), R = rng(seed * 31 + 7), N2 = noiser(seed * 17 + 9);
  const spots = [];
  if (!dried) for (let i = 0; i < 3; i++) spots.push({ x: w * (0.3 + R() * 0.4), y: h * (0.3 + R() * 0.4), r: Math.min(w, h) * (0.03 + R() * 0.04), sx: 1 + R() * 1.5 });
  const cell = 9, cs = [];
  const vor = (x, y) => { // distance gap F2-F1 on a jittered grid (crack network)
    const gx = Math.floor(x / cell), gy = Math.floor(y / cell); let d1 = 1e9, d2 = 1e9;
    for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) {
      const cx = (gx + i + 0.15 + 0.7 * hashf(gx + i, gy + j, seed)) * cell, cy = (gy + j + 0.15 + 0.7 * hashf(gx + i + 91, gy + j + 17, seed)) * cell;
      const d = Math.hypot(x - cx, y - cy); if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
    }
    return d2 - d1;
  };
  return Img.paint(w, h, (x, y) => {
    const i = y * w + x, cov = f.cov[i]; if (cov < 0.004) return null;
    const th = Math.pow(f.thick[i], 0.8), n = N.fbm(x * 0.13, y * 0.13, 3), n2 = N2.fbm(x * 0.3, y * 0.3, 2);
    let col, a;
    if (!dried) {
      col = mixc(fl.thin, fl.thick, smooth(0.0, 0.6, th));
      col = mixc(col, fl.dark, smooth(0.7, 1.0, th) * (0.35 + 0.5 * n));
      const sh = 0.88 + 0.24 * n; col = [col[0] * sh, col[1] * sh, col[2] * sh];
      let hl = 0;
      for (const s of spots) { const dx = (x - s.x) / s.sx, dy = y - s.y; hl = Math.max(hl, Math.exp(-(dx * dx + dy * dy) / (s.r * s.r))); }
      hl *= smooth(0.3, 0.7, th) * 0.75;
      const sheen = smooth(0.66, 0.74, n2) * smooth(0.45, 0.8, th) * 0.5; // small wet glints
      col = mixc(col, fl.hi, clamp(hl + sheen));
      if (fl.glint && n2 > 0.72 && th > 0.25 && hashf(x, y, seed + 3) < 0.5) col = mixc(col, fl.hi, fl.glint);
      a = cov * mix(0.8, 0.97, smooth(0, 0.45, th)) * fl.alpha;
    } else {
      col = mixc(fl.dried, fl.driedHi, smooth(0.2, 0.9, n));
      const edge = 1 - smooth(0.0, 0.35, th); col = mixc(col, fl.dried, edge * 0.5);
      if (th > 0.28) { const crack = 1 - smooth(0.0, 1.1, vor(x + 3.1, y - 2.3)); col = mixc(col, [col[0] * 0.5, col[1] * 0.5, col[2] * 0.5], crack * 0.8); }
      col = mixc(col, [col[0] * 0.8, col[1] * 0.8, col[2] * 0.8], 0.3 * n2);
      a = cov * mix(0.82, 0.96, smooth(0, 0.35, th)) * fl.alpha;
    }
    return [col[0], col[1], col[2], clamp(a)];
  });
}
function hashf(x, y, s) { return require('./lib.js').hash2(x | 0, y | 0, s | 0); }

// ------------------------------------------------------------------------------------------------ wounds
// Generic radial helpers: boundary radius at angle with noise + tears.
function ringShape(S, seed, o) {
  const R = rng(seed), N = noiser(seed * 3 + 1);
  const tears = []; const nt = o.tears || 0;
  for (let i = 0; i < nt; i++) tears.push({ a: R() * 6.28, w: 0.18 + R() * 0.25, len: o.tearLen * (0.6 + R() * 0.8) });
  const ph = R() * 6.28;
  return (dx, dy) => {
    const r = Math.hypot(dx, dy), th = Math.atan2(dy, dx);
    let bnd = o.r * (1 + o.rough * (N.fbm(Math.cos(th) * 2.2 + 5, Math.sin(th) * 2.2 + 1, 3) - 0.5) + (o.lobe || 0) * Math.sin(th * (o.lobes || 4) + ph));
    for (const t of tears) { let da = Math.abs(((th - t.a + Math.PI * 3) % (Math.PI * 2)) - Math.PI); const g = Math.exp(-(da * da) / (t.w * t.w)); bnd += t.len * g; }
    return { r, th, bnd };
  };
}

function woundFlesh(S, seed, exit, o = {}) {
  const k = S / 64, half = S / 2, R = rng(seed * 5 + 2), N = noiser(seed + 40), Nf = noiser(seed + 90);
  const sh = ringShape(S, seed, { r: (exit ? 8.5 : 5) * k, rough: exit ? 0.5 : 0.28, tears: exit ? 4 + (R() * 3 | 0) : 1 + (R() * 3 | 0), tearLen: (exit ? 6 : 3) * k, lobe: exit ? 0.12 : 0.04, lobes: 3 + (R() * 3 | 0) });
  const dark = o.dark || [28, 0, 3], wet = o.wet || [128, 10, 14], rim = o.rim || [186, 70, 72], bruise = o.bruise || [96, 18, 26], hi = o.hi || [255, 190, 180];
  const dots = []; const nd = exit ? 12 : 5;
  for (let i = 0; i < nd; i++) { const a = R() * 6.28, d = (exit ? 11 : 8) * k + R() * 10 * k; dots.push({ x: Math.cos(a) * d, y: Math.sin(a) * d, r: (0.6 + R() * 1.1) * k }); }
  return Img.paint(S, S, (x, y) => {
    const dx = x + 0.5 - half, dy = y + 0.5 - half, { r, bnd } = sh(dx, dy);
    const dHole = bnd - r;                                  // >0 inside the torn hole
    const dRim = bnd * 1.55 + 1.2 * k - r;                  // wet torn flesh around
    const dHalo = bnd * 2.6 + 2 * k * N.fbm(x * 0.15, y * 0.15, 2) - r; // soft bruise / abrasion collar
    let c = null;
    // satellite droplets
    let dd = -9; for (const q of dots) dd = Math.max(dd, q.r - Math.hypot(dx - q.x, dy - q.y));
    if (dHalo > 0) c = [bruise[0], bruise[1], bruise[2], 0.32 * smooth(0, 5 * k, dHalo) * (exit ? 0.8 : 1) * (1 - smooth(half * 0.62, half * 0.97, r))];
    if (dd > -0.9) c = over(c, [wet[0], wet[1], wet[2], smooth(-0.9, 0.9, dd) * 0.92]);
    if (dRim > -0.9) {
      const t = smooth(0, bnd * 0.6, dRim), flesh = mixc(rim, wet, t * 0.8 + 0.2 * N.fbm(x * 0.4, y * 0.4, 2));
      let col = flesh; const rimH = smooth(0.6, 0.8, Nf.fbm(x * 0.5, y * 0.5, 2)) * 0.5; col = mixc(col, hi, rimH * (1 - t));
      c = over(c, [col[0], col[1], col[2], smooth(-0.9, 0.9, dRim) * 0.97]);
    }
    if (dHole > -0.9) {
      const t = smooth(0, bnd * 0.9, dHole), col = mixc(wet, dark, 0.5 + 0.5 * t);
      c = over(c, [col[0], col[1], col[2], smooth(-0.9, 0.9, dHole)]);
      // wet glint on the lower lip of the hole
      const g = Math.exp(-((dx + 0.25 * bnd) ** 2 + (dy - bnd * 0.75) ** 2) / (k * k * 1.4)) * smooth(-0.5, 1, dHole);
      if (g > 0.05) c = over(c, [hi[0], hi[1], hi[2], g * 0.5]);
    }
    return c;
  }).bleed();
}
function over(c, s) { // composite s over c (both [r,g,b,a]); c may be null
  if (!c) return s;
  const sa = s[3], oa = sa + c[3] * (1 - sa); if (oa <= 0) return null;
  return [(s[0] * sa + c[0] * c[3] * (1 - sa)) / oa, (s[1] * sa + c[1] * c[3] * (1 - sa)) / oa, (s[2] * sa + c[2] * c[3] * (1 - sa)) / oa, oa];
}

function woundIchor(S, seed, exit) {
  return woundFlesh(S, seed + 500, exit, { dark: [10, 4, 18], wet: [44, 26, 66], rim: [92, 66, 124], bruise: [30, 18, 50], hi: [120, 235, 255] });
}

function woundMetal(S, seed) {
  const k = S / 64, half = S / 2, R = rng(seed * 11 + 4), N = noiser(seed + 70);
  const petals = 5 + (R() * 4 | 0), ph = R() * 6.28, scr = [];
  for (let i = 0; i < 9; i++) scr.push({ a: R() * 6.28, from: (6 + R() * 3) * k, to: (11 + R() * 10) * k, w: 0.4 * k });
  const r0 = (4.6 + R() * 1.6) * k;
  return Img.paint(S, S, (x, y) => {
    const dx = x + 0.5 - half, dy = y + 0.5 - half, r = Math.hypot(dx, dy), th = Math.atan2(dy, dx);
    const petal = Math.pow(Math.abs(Math.sin(th * petals * 0.5 + ph)), 2.4);
    const bnd = r0 * (1 + 0.22 * (N.fbm(Math.cos(th) * 2 + 1, Math.sin(th) * 2, 3) - 0.5)), rimR = bnd * (1.5 + 0.9 * petal);
    let c = null;
    const soot = bnd * 3.0 + 2 * k * N.fbm(x * 0.2, y * 0.2, 2) - r;
    if (soot > 0) c = [18, 16, 14, 0.34 * smooth(0, 6 * k, soot)];
    const dRim = rimR - r;
    if (dRim > -0.9) {
      // bent-back metal: lit from the upper left
      const lit = 0.5 + 0.5 * (-(dx + dy) / (r + 0.001)), base = mixc([96, 102, 112], [214, 220, 230], lit * (0.4 + 0.6 * petal));
      c = over(c, [base[0], base[1], base[2], smooth(-0.9, 0.9, dRim)]);
    }
    for (const s of scr) {
      const ca = Math.cos(s.a), sa = Math.sin(s.a), t = dx * ca + dy * sa, pr = Math.abs(-dx * sa + dy * ca);
      if (t > s.from && t < s.to && pr < s.w + 0.4) c = over(c, [236, 240, 246, 0.7 * (1 - (t - s.from) / (s.to - s.from))]);
    }
    const dh = bnd - r;
    if (dh > -0.9) c = over(c, [8, 8, 10, smooth(-0.9, 0.9, dh)]);
    return c;
  }).bleed();
}

function stump(S, seed, kind) { // cut cap of a limb: a disc, ragged edge
  const k = S / 64, half = S / 2, R = rng(seed * 7 + 1), N = noiser(seed + 31), Nf = noiser(seed + 63);
  const sh = ringShape(S, seed, { r: 26 * k, rough: 0.16, tears: 3, tearLen: 3 * k });
  const pal = {
    flesh: { skin: [112, 70, 50], mus: [146, 20, 24], mus2: [102, 8, 12], bone: [228, 214, 186], marrow: [160, 40, 40], blood: [120, 8, 12] },
    ichor: { skin: [60, 52, 70], mus: [64, 40, 92], mus2: [34, 20, 52], bone: [160, 200, 190], marrow: [80, 180, 190], blood: [40, 24, 60] },
    metal: { skin: [74, 78, 88], mus: [120, 126, 136], mus2: [60, 64, 72], bone: [196, 202, 212], marrow: [20, 20, 24], blood: [26, 22, 18] },
  }[kind];
  const wires = []; if (kind === 'metal') for (let i = 0; i < 9; i++) { const a = R() * 6.28, d = R() * 15 * k; wires.push({ x: Math.cos(a) * d, y: Math.sin(a) * d, c: [[220, 60, 40], [60, 140, 220], [230, 190, 60], [60, 200, 90]][i % 4] }); }
  return Img.paint(S, S, (x, y) => {
    const dx = x + 0.5 - half, dy = y + 0.5 - half, { r, th, bnd } = sh(dx, dy), d = bnd - r;
    if (d < -0.9) return null;
    let col;
    const fib = Nf.fbm(Math.cos(th) * 4 + r * 0.04, Math.sin(th) * 4 + r * 0.04, 3); // radial muscle fibres
    const ringT = smooth(bnd * 0.82, bnd * 0.98, r);
    col = mixc(pal.mus, pal.mus2, fib * 0.8 + 0.2 * N.fbm(x * 0.3, y * 0.3, 2));
    col = mixc(col, pal.skin, ringT);
    const boneR = bnd * 0.34, dB = boneR * (1 + 0.15 * (N.fbm(Math.cos(th) * 2 + 4, Math.sin(th) * 2, 2) - 0.5)) - r;
    if (dB > -0.8) { let b = mixc(pal.bone, [pal.bone[0] * 0.8, pal.bone[1] * 0.8, pal.bone[2] * 0.8], smooth(0, boneR * 0.5, dB) * 0 + 0.4 * N.fbm(x * 0.3, y * 0.3, 2)); b = mixc(b, pal.marrow, smooth(boneR * 0.45, boneR * 0.1, r) * 0.9); col = mixc(col, b, smooth(-0.8, 0.8, dB)); }
    for (const w of wires) { const e = 1.6 * k - Math.hypot(dx - w.x, dy - w.y); if (e > -0.5) col = mixc(col, w.c, smooth(-0.5, 0.5, e)); }
    // wet highlight + blood film
    const hl = smooth(0.68, 0.76, Nf.fbm(x * 0.3 + 4, y * 0.3, 2)) * 0.4; col = mixc(col, [255, 220, 210], hl * (kind === 'metal' ? 0.5 : 1));
    col = mixc(col, pal.blood, smooth(bnd * 0.7, bnd, r) * 0.35);
    return [col[0], col[1], col[2], smooth(-0.9, 0.9, d) * 0.97];
  }).bleed();
}

function graze(W, H, seed) { // 64x32 elongated torn streak along +x
  const R = rng(seed * 3 + 5), N = noiser(seed + 11), cy = H / 2, len = W * 0.46, k = H / 32;
  return Img.paint(W, H, (x, y) => {
    const px = x + 0.5 - W / 2, py = y + 0.5 - cy, u = px / len;
    if (Math.abs(u) > 1.1) return null;
    const w = (5.5 * k) * Math.pow(Math.max(0, 1 - u * u), 0.55) * (0.8 + 0.4 * N.fbm(px * 0.12 + seed, 3, 3)) + 0.4;
    const wob = (N.fbm(px * 0.07, seed * 3, 3) - 0.5) * 3 * k, d = w - Math.abs(py - wob);
    if (d < -0.9) return null;
    const t = clamp(d / (w + 0.1));
    let col = mixc([186, 66, 66], [128, 8, 12], smooth(0, 0.55, t)); col = mixc(col, [36, 0, 4], smooth(0.75, 1, t) * 0.6);
    const hl = smooth(0.7, 0.8, N.fbm(px * 0.35, py * 0.35 + 9, 2)) * 0.4; col = mixc(col, [255, 200, 190], hl * t);
    // abrasion halo
    const halo = (w * 2.1 - Math.abs(py - wob)); let c = halo > 0 ? [96, 18, 26, 0.3 * smooth(0, 2 * k, halo)] : null;
    return over(c, [col[0], col[1], col[2], smooth(-0.9, 0.9, d) * 0.96]);
  }).bleed();
}

// ------------------------------------------------------------------------------------------------ holes (bullet impact decals per material)
function polar(S, fn) { const half = S / 2; return Img.paint(S, S, (x, y) => { const dx = x + 0.5 - half, dy = y + 0.5 - half; return fn(dx, dy, Math.hypot(dx, dy), Math.atan2(dy, dx), x, y); }).bleed(); }
function rays(R, n, minL, maxL, minW, maxW) { const a = []; for (let i = 0; i < n; i++) a.push({ a: R() * 6.28, L: minL + R() * (maxL - minL), w: minW + R() * (maxW - minW), ph: R() * 30 }); return a; }
function rayCov(dx, dy, ray, from) { const ca = Math.cos(ray.a), sa = Math.sin(ray.a), t = dx * ca + dy * sa, pr = Math.abs(-dx * sa + dy * ca); if (t < from || t > ray.L) return -9; const u = (t - from) / (ray.L - from); return ray.w * (1 - u * 0.85) - pr; }

function holeStone(S, seed) {
  const k = S / 64, R = rng(seed * 3 + 1), N = noiser(seed + 5), cr = rays(R, 9, 12 * k, 28 * k, 0.45 * k, 0.9 * k), chips = [];
  for (let i = 0; i < 7; i++) { const a = R() * 6.28, d = (7 + R() * 9) * k; chips.push({ x: Math.cos(a) * d, y: Math.sin(a) * d, r: (1 + R() * 2.2) * k, ex: 1 + R()}); }
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const dust = (15 * k * (0.8 + 0.5 * N.fbm(Math.cos(th) * 2 + 4, Math.sin(th) * 2, 3))) - r;
    if (dust > 0) c = [206, 202, 194, 0.55 * smooth(0, 7 * k, dust) * (0.6 + 0.4 * N.fbm(dx * 0.3 + 40, dy * 0.3, 2))];
    for (const q of chips) { const d = q.r - Math.hypot((dx - q.x) / q.ex, dy - q.y); if (d > -0.9) c = over(c, [226, 222, 214, smooth(-0.9, 0.9, d) * 0.9]); }
    for (const ry of cr) { const d = rayCov(dx, dy, ry, 3 * k); if (d > -0.8) c = over(c, [30, 30, 32, smooth(-0.8, 0.8, d) * 0.75]); }
    const rr = 6 * k * (1 + 0.3 * (N.fbm(Math.cos(th) * 2.5 + 9, Math.sin(th) * 2.5, 3) - 0.5)), d = rr - r;
    if (d > -0.9) { c = over(c, [14, 14, 16, smooth(-0.9, 0.9, d)]); }
    else if (rr * 1.5 - r > 0) c = over(c, [60, 58, 56, 0.6 * smooth(0, 3 * k, rr * 1.5 - r)]);
    return c;
  });
}
function holeWood(S, seed) {
  const k = S / 64, R = rng(seed * 5 + 3), N = noiser(seed + 8), sp = [];
  for (let i = 0; i < 12; i++) { const side = R() < 0.5 ? 1 : -1; sp.push({ y: (R() - 0.5) * 18 * k, x0: (3 + R() * 4) * k * side, L: (8 + R() * 14) * k * side, w: (0.5 + R() * 1.1) * k, c: [[196, 156, 100], [220, 186, 128], [154, 112, 66]][i % 3] }); }
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const burn = 11 * k * (0.8 + 0.5 * N.fbm(Math.cos(th) * 2 + 1, Math.sin(th) * 2, 3)) - r;
    if (burn > 0) c = [42, 24, 12, 0.42 * smooth(0, 5 * k, burn)];
    for (const s of sp) { // splinters run along the grain (x axis), pointing outward
      const t = (dx - s.x0) / (s.L - s.x0); if (t < 0 || t > 1) continue;
      const d = s.w * (1 - t * 0.85) - Math.abs(dy - s.y); if (d > -0.7) c = over(c, [s.c[0], s.c[1], s.c[2], smooth(-0.7, 0.7, d) * 0.95]);
    }
    const rr = 5.2 * k * (1 + 0.25 * (N.fbm(Math.cos(th) * 2.5, Math.sin(th) * 2.5 + 3, 3) - 0.5)), d = rr - r;
    if (d > -0.9) c = over(c, [14, 7, 3, smooth(-0.9, 0.9, d)]);
    if (d > -0.9 && d < 2 * k) c = over(c, [190, 150, 98, 0.55 * (1 - smooth(0, 2 * k, d)) * smooth(-0.9, 0.2, d)]); // torn pale rim
    return c;
  });
}
function holeDirt(S, seed) {
  const k = S / 64, R = rng(seed * 7 + 5), N = noiser(seed + 12), ej = rays(R, 10, 14 * k, 26 * k, 0.6 * k, 1.4 * k), clods = [];
  for (let i = 0; i < 9; i++) { const a = R() * 6.28, d = (9 + R() * 12) * k; clods.push({ x: Math.cos(a) * d, y: Math.sin(a) * d, r: (0.8 + R() * 1.8) * k }); }
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const cr = 17 * k * (0.75 + 0.5 * N.fbm(Math.cos(th) * 2 + 7, Math.sin(th) * 2, 3)) - r;
    if (cr > 0) c = [58, 42, 28, 0.75 * smooth(0, 9 * k, cr)];
    for (const ry of ej) { const d = rayCov(dx, dy, ry, 6 * k); if (d > -0.8) c = over(c, [132, 102, 70, smooth(-0.8, 0.8, d) * 0.8]); }
    for (const q of clods) { const d = q.r - Math.hypot(dx - q.x, dy - q.y); if (d > -0.9) c = over(c, [118 + 20 * N.n2(q.x, q.y), 90, 62, smooth(-0.9, 0.9, d) * 0.9]); }
    const d = 5.6 * k * (1 + 0.3 * (N.fbm(Math.cos(th) * 2, Math.sin(th) * 2 + 5, 3) - 0.5)) - r;
    if (d > -0.9) c = over(c, [22, 14, 9, smooth(-0.9, 0.9, d)]);
    return c;
  });
}
function holeMetal(S, seed) {
  const k = S / 64, R = rng(seed * 9 + 7), N = noiser(seed + 21), scr = rays(R, 6, 12 * k, 22 * k, 0.4 * k, 0.6 * k);
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const dent = 17 * k * (0.9 + 0.2 * N.fbm(Math.cos(th) * 2, Math.sin(th) * 2, 2)) - r;
    if (dent > 0) c = [96, 102, 112, 0.34 * smooth(0, 8 * k, dent)];
    const ringIn = 6.5 * k, ringOut = 11 * k * (0.9 + 0.25 * (N.fbm(Math.cos(th) * 3 + 2, Math.sin(th) * 3, 2) - 0.5));
    if (r > ringIn - 1 && r < ringOut + 1) {
      const t = smooth(ringIn, ringOut, r), lit = 0.5 + 0.5 * (-(dx + dy) / (r + 0.01)); // upper-left lip lit, lower-right in shadow
      const col = mixc([74, 78, 88], [232, 238, 246], clamp(lit * (1 - t * 0.5) + (1 - t) * 0.2));
      c = over(c, [col[0], col[1], col[2], smooth(ringIn - 1, ringIn, r) * (1 - smooth(ringOut, ringOut + 1, r)) * 0.95]);
    }
    for (const ry of scr) { const d = rayCov(dx, dy, ry, 8 * k); if (d > -0.8) c = over(c, [210, 216, 226, smooth(-0.8, 0.8, d) * 0.6]); }
    const d = ringIn - r; if (d > -0.9) c = over(c, [10, 10, 12, smooth(-0.9, 0.9, d)]);
    return c;
  });
}
function holeGlass(S, seed) {
  const k = S / 64, R = rng(seed * 11 + 9), N = noiser(seed + 30);
  const nr = 10 + (R() * 5 | 0), spokes = [];
  for (let i = 0; i < nr; i++) spokes.push({ a: (i / nr) * 6.28 + (R() - 0.5) * 0.35, L: (12 + R() * 18) * k, w: (0.45 + R() * 0.35) * k, ph: R() * 20 });
  const rings = [{ r: (7 + R() * 2) * k, arc: 0.7 }, { r: (13 + R() * 3) * k, arc: 0.5 }];
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    for (const s of spokes) {
      const ca = Math.cos(s.a), sa = Math.sin(s.a), t = dx * ca + dy * sa, pr = Math.abs(-dx * sa + dy * ca) + 0.5 * k * (N.n2(t * 0.25 + s.ph, s.ph) - 0.5);
      if (t < 2 * k || t > s.L) continue; const u = t / s.L, d = s.w * (1 - u * 0.7) - pr;
      if (d > -0.8) c = over(c, [236, 246, 252, smooth(-0.8, 0.8, d) * (0.9 - 0.4 * u)]);
    }
    for (const ring of rings) { // broken polygonal rings between spokes
      const seg = ((th / 6.28 + 1) % 1) * nr, f = seg - Math.floor(seg); if (f > ring.arc + 0.15) continue;
      const d = 0.55 * k - Math.abs(r - ring.r * (1 + 0.1 * Math.cos(f * 6.28))); if (d > -0.8) c = over(c, [226, 240, 250, smooth(-0.8, 0.8, d) * 0.75]);
    }
    const hole = 4.4 * k * (1 + 0.35 * (N.fbm(Math.cos(th) * 3, Math.sin(th) * 3, 2) - 0.5)) - r;
    if (hole > -0.9) c = over(c, [48, 74, 92, smooth(-0.9, 0.9, hole) * 0.75]);
    if (r < 6 * k && r > 3.6 * k) c = over(c, [255, 255, 255, 0.35 * (1 - smooth(3.6 * k, 6 * k, r))]);
    return c;
  });
}
function holeSnow(S, seed) {
  const k = S / 64, R = rng(seed * 13 + 1), N = noiser(seed + 40), pw = [];
  for (let i = 0; i < 12; i++) { const a = R() * 6.28, d = (10 + R() * 14) * k; pw.push({ x: Math.cos(a) * d, y: Math.sin(a) * d, r: (0.7 + R() * 1.5) * k }); }
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const pit = 15 * k * (0.8 + 0.4 * N.fbm(Math.cos(th) * 2 + 6, Math.sin(th) * 2, 3)) - r;
    if (pit > 0) { const lit = 0.5 + 0.5 * (-(dx + dy) / (r + 0.01)); c = [mixc([120, 138, 164], [248, 252, 255], lit)[0], mixc([120, 138, 164], [248, 252, 255], lit)[1], mixc([120, 138, 164], [248, 252, 255], lit)[2], 0.78 * smooth(0, 6 * k, pit)]; }
    for (const q of pw) { const d = q.r - Math.hypot(dx - q.x, dy - q.y); if (d > -0.9) c = over(c, [246, 250, 255, smooth(-0.9, 0.9, d) * 0.85]); }
    const d = 4.6 * k * (1 + 0.3 * (N.fbm(Math.cos(th) * 2, Math.sin(th) * 2 + 2, 3) - 0.5)) - r;
    if (d > -0.9) c = over(c, [88, 106, 134, smooth(-0.9, 0.9, d) * 0.95]);
    return c;
  });
}
function holeIce(S, seed) {
  const k = S / 64, R = rng(seed * 17 + 3), N = noiser(seed + 50), sp = rays(R, 9, 12 * k, 28 * k, 0.5 * k, 1.0 * k);
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const frost = 12 * k * (0.8 + 0.5 * N.fbm(Math.cos(th) * 2 + 3, Math.sin(th) * 2, 3)) - r;
    if (frost > 0) c = [232, 244, 255, 0.6 * smooth(0, 6 * k, frost) * (0.7 + 0.3 * N.fbm(dx * 0.4, dy * 0.4, 2))];
    for (const s of sp) { const d = rayCov(dx, dy, s, 2 * k); if (d > -0.8) c = over(c, [250, 254, 255, smooth(-0.8, 0.8, d) * 0.9]); }
    const d = 3.6 * k * (1 + 0.3 * (N.fbm(Math.cos(th) * 3, Math.sin(th) * 3, 2) - 0.5)) - r;
    if (d > -0.9) c = over(c, [60, 100, 140, smooth(-0.9, 0.9, d) * 0.85]);
    return c;
  });
}
function holeCloth(S, seed) {
  const k = S / 64, R = rng(seed * 19 + 5), N = noiser(seed + 60), th_ = [];
  for (let i = 0; i < 22; i++) th_.push({ a: R() * 6.28, from: (4.5 + R() * 2) * k, L: (8 + R() * 11) * k, w: (0.3 + R() * 0.3) * k, curl: (R() - 0.5) * 0.5, c: [[196, 180, 150], [166, 148, 118], [214, 202, 176]][i % 3] });
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const wear = 11 * k * (0.8 + 0.4 * N.fbm(Math.cos(th) * 2, Math.sin(th) * 2 + 7, 3)) - r;
    if (wear > 0) c = [60, 46, 34, 0.35 * smooth(0, 5 * k, wear)];
    for (const t of th_) { const a = t.a + t.curl * (r / (12 * k)), ca = Math.cos(a), sa = Math.sin(a), tt = dx * ca + dy * sa, pr = Math.abs(-dx * sa + dy * ca); if (tt < t.from || tt > t.L) continue; const d = t.w - pr; if (d > -0.6) c = over(c, [t.c[0], t.c[1], t.c[2], smooth(-0.6, 0.6, d) * 0.9]); }
    const d = 4.8 * k * (1 + 0.45 * (N.fbm(Math.cos(th) * 3 + 1, Math.sin(th) * 3, 3) - 0.5)) - r;
    if (d > -0.9) c = over(c, [14, 10, 8, smooth(-0.9, 0.9, d)]);
    return c;
  });
}
function holeGel(S, seed) { // translucent, glossy: a pale ring + short darker core, so it reads as a clear channel in the block
  const k = S / 64, R = rng(seed * 23 + 7), N = noiser(seed + 70), sp = rays(R, 6, 8 * k, 14 * k, 0.4 * k, 0.7 * k);
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const ring = 9 * k * (0.9 + 0.2 * N.fbm(Math.cos(th) * 2, Math.sin(th) * 2, 2)) - r;
    if (ring > 0) c = [255, 248, 214, 0.35 * smooth(0, 3 * k, ring)];
    for (const s of sp) { const d = rayCov(dx, dy, s, 4 * k); if (d > -0.8) c = over(c, [255, 252, 232, smooth(-0.8, 0.8, d) * 0.55]); }
    const d = 3.4 * k * (1 + 0.3 * (N.fbm(Math.cos(th) * 3, Math.sin(th) * 3 + 4, 2) - 0.5)) - r;
    if (d > -0.9) { const lit = clamp(0.5 + 0.5 * (-(dx + dy) / (r + 0.01))); const col = mixc([176, 140, 70], [255, 244, 200], lit * 0.7); c = over(c, [col[0], col[1], col[2], smooth(-0.9, 0.9, d) * 0.9]); }
    if (r > 3.2 * k && r < 5 * k) c = over(c, [255, 255, 240, 0.5 * (1 - smooth(3.2 * k, 5 * k, r)) * smooth(-0.5, 0.5, -(dx + dy) / (r + 0.01))]);
    return c;
  });
}
function holeMelon(S, seed) {
  const k = S / 64, R = rng(seed * 29 + 9), N = noiser(seed + 80), bits = [];
  for (let i = 0; i < 11; i++) { const a = R() * 6.28, d = (9 + R() * 13) * k; bits.push({ x: Math.cos(a) * d, y: Math.sin(a) * d, r: (0.9 + R() * 1.6) * k, c: i % 3 === 0 ? [58, 128, 52] : i % 3 === 1 ? [236, 240, 206] : [214, 70, 82] }); }
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const wet = 14 * k * (0.8 + 0.45 * N.fbm(Math.cos(th) * 2 + 3, Math.sin(th) * 2, 3)) - r;
    if (wet > 0) c = [226, 84, 98, 0.6 * smooth(0, 5 * k, wet)];
    const rind = 9.4 * k * (0.9 + 0.3 * N.fbm(Math.cos(th) * 2 + 8, Math.sin(th) * 2, 2)) - r;
    if (rind > -0.9 && rind < 2.2 * k) c = over(c, [232, 238, 204, smooth(-0.9, 0.9, rind) * 0.9]); // pale pith ring
    if (rind > -0.9 && rind < 4.2 * k && rind > 2 * k) c = over(c, [64, 132, 54, 0.5 * smooth(2 * k, 4.2 * k, rind) * 0 + 0.0]);
    for (const q of bits) { const d = q.r - Math.hypot(dx - q.x, dy - q.y); if (d > -0.9) c = over(c, [q.c[0], q.c[1], q.c[2], smooth(-0.9, 0.9, d) * 0.92]); }
    const d = 6.2 * k * (1 + 0.3 * (N.fbm(Math.cos(th) * 3, Math.sin(th) * 3 + 1, 3) - 0.5)) - r;
    if (d > -0.9) c = over(c, [150, 26, 40, smooth(-0.9, 0.9, d)]);
    const g = Math.exp(-((dx + 2 * k) ** 2 + (dy + 2 * k) ** 2) / (k * k * 2)) * smooth(-0.2, 1, d); if (g > 0.05) c = over(c, [255, 190, 190, g * 0.5]);
    return c;
  });
}

function leadSplash(S, seed) {
  const k = S / 64, R = rng(seed * 31 + 3), N = noiser(seed + 90), nar = 9 + (R() * 7 | 0), arms = rays(R, nar, 10 * k, 27 * k, 0.8 * k, 2.2 * k), sats = [];
  for (let i = 0; i < 14; i++) { const a = R() * 6.28, d = (9 + R() * 20) * k; sats.push({ x: Math.cos(a) * d, y: Math.sin(a) * d, r: (0.5 + R() * 1.3) * k }); }
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const smoke = 18 * k * (0.7 + 0.5 * N.fbm(Math.cos(th) * 2 + 2, Math.sin(th) * 2, 3)) - r;
    if (smoke > 0) c = [56, 58, 64, 0.3 * smooth(0, 9 * k, smoke)];
    let d = 6 * k * (1 + 0.5 * (N.fbm(Math.cos(th) * 2.5 + 7, Math.sin(th) * 2.5, 3) - 0.5)) - r;
    for (const a of arms) d = Math.max(d, rayCov(dx, dy, a, 3 * k));
    for (const q of sats) d = Math.max(d, q.r - Math.hypot(dx - q.x, dy - q.y));
    if (d > -0.9) {
      const n = N.fbm(dx * 0.35, dy * 0.35, 2), lit = 0.5 + 0.5 * (-(dx + dy) / (r + 0.01));
      const col = mixc([108, 110, 118], [212, 216, 224], clamp(0.25 + 0.5 * n + 0.3 * lit * smooth(0, 1.2, d / k)));
      c = over(c, [col[0], col[1], col[2], smooth(-0.9, 0.9, d) * 0.95]);
    }
    return c;
  });
}

function scorch(S, seed) {
  const k = S / 128, R = rng(seed * 37 + 11), N = noiser(seed + 100), Nr = noiser(seed + 200), nStreak = 14 + (R() * 8 | 0), st = rays(R, nStreak, 40 * k, 62 * k, 1.2 * k, 3.6 * k);
  return polar(S, (dx, dy, r, th) => {
    let c = null;
    const reach = 54 * k * (0.7 + 0.6 * (N.fbm(Math.cos(th) * 1.4 + 1, Math.sin(th) * 1.4 + 5, 4) - 0.35)), edge = N.fbm(dx * 0.09, dy * 0.09, 4);
    const outer = (reach * 1.35 - r) / (reach * 0.5);
    if (outer > 0) c = [62, 56, 48, 0.2 * clamp(outer) * (0.5 + 0.8 * edge)];
    const core = (reach - r) / (reach * 0.55) + (edge - 0.5) * 0.9; // noise-masked so the rim is frayed
    if (core > 0) {
      const a = clamp(core) * 0.93, tone = N.fbm(dx * 0.2 + 30, dy * 0.2, 3), col = mixc([10, 9, 8], [46, 40, 34], tone * (1 - clamp(core)) * 1.4 + 0.2 * tone);
      c = over(c, [col[0], col[1], col[2], Math.min(0.95, a)]);
    }
    for (const s of st) { const d = rayCov(dx, dy, s, reach * 0.55); if (d > -0.8) c = over(c, [14, 12, 10, smooth(-0.8, 0.8, d) * 0.5 * (0.5 + Nr.n2(dx * 0.1, dy * 0.1))]); }
    return c;
  });
}

// ------------------------------------------------------------------------------------------------ sets
function build() {
  const sets = []; // { name, tiles: [Img] }
  const add = (name, tiles) => sets.push({ name, tiles });
  const fluids = ['blood', 'ichor', 'oil', 'juice', 'gel'];

  for (const f of fluids) {
    const tiles = [];
    for (let v = 0; v < 8; v++) { const dried = v >= 6, seed = 1000 + fluids.indexOf(f) * 97 + v * 13; tiles.push(shadeFluid(fieldSplat(92, seed), FLUID[f], seed, dried).bleed()); }
    add('splat-' + f, tiles);
  }
  for (const f of ['blood', 'ichor', 'oil']) {
    const dr = []; for (let v = 0; v < 4; v++) { const seed = 2000 + fluids.indexOf(f) * 31 + v; dr.push(shadeFluid(fieldDrop(48, seed), FLUID[f], seed, v === 3).bleed()); }
    add('drip-' + f, dr);
  }
  for (const f of ['blood', 'ichor', 'oil']) {
    const sm = []; for (let v = 0; v < 3; v++) { const seed = 3000 + fluids.indexOf(f) * 17 + v; sm.push(shadeFluid(fieldSmear(92, 46, seed, v % 2), FLUID[f], seed, v === 2).bleed()); }
    add('smear-' + f, sm);
  }
  for (const f of ['blood', 'ichor', 'oil']) {
    const pl = []; for (let v = 0; v < 2; v++) { const seed = 4000 + fluids.indexOf(f) * 19 + v; pl.push(shadeFluid(fieldPool(92, seed, v === 1), FLUID[f], seed, v === 1).bleed()); }
    add('pool-' + f, pl);
  }
  add('wound-flesh', [0, 1, 2, 3, 4, 5].map(v => woundFlesh(64, 5000 + v * 7, v >= 3)));
  add('wound-ichor', [0, 1, 2, 3].map(v => woundIchor(64, 5100 + v * 7, v >= 2)));
  add('wound-metal', [0, 1, 2, 3].map(v => woundMetal(64, 5200 + v * 7)));
  add('stump-flesh', [0, 1].map(v => stump(64, 5300 + v * 11, 'flesh')));
  add('stump-ichor', [0, 1].map(v => stump(64, 5400 + v * 11, 'ichor')));
  add('stump-metal', [0, 1].map(v => stump(64, 5500 + v * 11, 'metal')));
  add('graze-flesh', [0, 1].map(v => graze(64, 32, 5600 + v * 5)));
  const holeFns = { stone: holeStone, wood: holeWood, dirt: holeDirt, metal: holeMetal, glass: holeGlass, snow: holeSnow, ice: holeIce, cloth: holeCloth, gel: holeGel, melon: holeMelon };
  let hi = 0;
  for (const [m, fn] of Object.entries(holeFns)) { add('hole-' + m, [0, 1, 2, 3].map(v => fn(64, 6000 + hi * 41 + v * 3))); hi++; }
  add('lead-splash', [0, 1, 2].map(v => leadSplash(64, 7000 + v * 5)));
  add('scorch', [0, 1, 2].map(v => scorch(128, 8000 + v * 9)));
  return sets;
}

// Shelf packer with gutters (tiles sorted by height). Returns { atlas, index }.
function pack(sets) {
  const items = [];
  for (const s of sets) s.tiles.forEach((img, v) => items.push({ set: s.name, v, img }));
  const order = items.slice().sort((a, b) => b.img.h - a.img.h || b.img.w - a.img.w);
  const atlas = new Img(ATLAS, ATLAS);
  let x = 0, y = 0, rowH = 0;
  const G = GUTTER;
  for (const it of order) {
    const w = it.img.w + 2 * G, h = it.img.h + 2 * G;
    if (x + w > ATLAS) { x = 0; y += rowH; rowH = 0; }
    if (y + h > ATLAS) throw new Error('atlas full at ' + it.set + ' (' + y + ')');
    atlas.blit(it.img, x + G, y + G, G);
    it.rect = [x + G, y + G, it.img.w, it.img.h];
    x += w; rowH = Math.max(rowH, h);
  }
  const index = { width: ATLAS, height: ATLAS, sets: {} };
  for (const s of sets) index.sets[s.name] = items.filter(i => i.set === s.name).sort((a, b) => a.v - b.v).map(i => i.rect);
  return { atlas, index, usedRows: y + rowH };
}

// Contact sheet: every set on its own row (tiles magnified 2x where small), on a given background.
function sheet(sets, bg, scale = 2) {
  const pad = 6; let W = 0, rows = [];
  for (const s of sets) { const w = s.tiles.reduce((a, t) => a + t.w * scale + pad, pad); const h = Math.max(...s.tiles.map(t => t.h)) * scale + pad; rows.push({ s, w, h }); W = Math.max(W, w); }
  // wrap long rows at 1400 px
  const maxW = 1500, lines = [];
  for (const r of rows) {
    let cur = { x: pad, items: [], h: 0 };
    for (const t of r.s.tiles) { const tw = t.w * scale; if (cur.x + tw + pad > maxW && cur.items.length) { lines.push(cur); cur = { x: pad, items: [], h: 0 }; } cur.items.push({ t, x: cur.x }); cur.x += tw + pad; cur.h = Math.max(cur.h, t.h * scale + pad); }
    lines.push(cur);
  }
  const H = lines.reduce((a, l) => a + l.h, pad), out = Img.paint(maxW, H, () => [bg[0], bg[1], bg[2], 1]);
  let y = pad;
  for (const l of lines) { for (const it of l.items) { const big = it.t.scaled(scale); for (let yy = 0; yy < big.h; yy++) for (let xx = 0; xx < big.w; xx++) { const q = (yy * big.w + xx) * 4; out.over(it.x + xx, y + yy, [big.d[q], big.d[q + 1], big.d[q + 2], big.d[q + 3]]); } } y += l.h; }
  return out;
}

function main() {
  const sets = build();
  const { atlas, index, usedRows } = pack(sets);
  writeFile(path.join(ASSETS, 'textures', 'gore', 'decalatlas.png'), atlas.png());
  writeJson(path.join(ASSETS, 'config', 'gore', 'decalatlas.json'), index);
  console.log('decalatlas.png written; ' + Object.keys(index.sets).length + ' sets, ' + Object.values(index.sets).reduce((a, v) => a + v.length, 0) + ' tiles, rows used ' + usedRows + '/' + ATLAS);
  if (process.argv.includes('--sheets')) {
    const dir = path.join(__dirname, 'out');
    // the real atlas, as the shader will see it, on dark and chalk
    writeFile(path.join(dir, 'atlas-dark.png'), atlas.onto([24, 24, 28]).png());
    writeFile(path.join(dir, 'atlas-chalk.png'), atlas.onto([226, 222, 210]).png());
    const dk = sheet(sets, [24, 24, 28], 2), ch = sheet(sets, [226, 222, 210], 2);
    writeFile(path.join(dir, 'sets-dark.png'), dk.png());
    writeFile(path.join(dir, 'sets-chalk.png'), ch.png());
    console.log('contact sheets -> tools/gore/out/');
  }
}
if (require.main === module) main();
module.exports = { build, pack, FLUID, fieldDrop, fieldSplat, fieldSmear, fieldPool, shadeFluid };
