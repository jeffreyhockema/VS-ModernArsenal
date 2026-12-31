// Model generator v06g: the eight guns of the v0.6 "1915+" pack (1922-1948), same style, scale and pipeline as gen-b.js.
//   marlin39a win21 sw27 model70 marlin336 thompson garand bar
// Writes shapes/item/gun/<id>.json, textures/item/gun/<id>/detail.png, config/mountpoints/<id>.json (the 6 mount-point keys only,
// other keys preserved) and tools/modelgen/v06g-parts.json (moving parts, pivots, sight points: input for the phase-2 viewmodel rows).
// Run: node tools/texgen/gen-v06g.js (palette tiles) then node tools/modelgen/gen-v06g.js [id ...]
//
// Conventions (identical to gen-a / gen-b): 32 u = 1 m (U = 0.032 u/mm, 1 in = 0.8128 u); +X = muzzle, X = 0 at the butt; +Y up;
// Z centred on 8, +Z = the gun's RIGHT side (ejection ports, bolt handles). Real dimensions are cited per gun below and in
// docs/reports/v06g-models.md.
// Reuses lib.js (Gun cuboid builder, painter, PNG io, generic z-fight resolver) through a subclass; the material swatch system and
// the "game art" grime pass are the same rules as gen-b.js (re-implemented here because gen-b.js runs on require).
// Moving parts: every part is a group of elements sharing a name prefix (the view model selects parts by element name / prefix*,
// see ViewModelMeshes.cs). Every UNROTATED element of a part carries rotationOrigin = the part's real pivot (no rotation), so the
// pivot travels with the shape; rotated elements keep their own static rotation origin. The pivots are also listed in
// v06g-parts.json for guns.<id>.pivots.
'use strict';
const fs = require('fs'), path = require('path');
const { Gun, C, decodePng, encodePng, resolveZFight } = require('./lib');
const TEXV = require('../texgen/gen-v06g');
const ROOT = path.resolve(__dirname, '..', '..');
const AS = path.join(ROOT, 'ModernArsenal/assets/modernarsenal');
const SH = path.join(AS, 'shapes/item/gun'), MP = path.join(AS, 'config/mountpoints'), MATDIR = path.join(AS, 'textures/item/gun/mat');
const r3 = v => Math.round(v * 1000) / 1000;
const IN = 0.8128; // u per inch

// ---------------- materials (lib keys + the three v06g tiles + existing tiles lib does not map)
const MATN = { gm: 'gunmetal', blued: 'blued-steel', steel: 'steel-worn', park: 'parkerized', poly: 'polymer-black', wood: 'wood-walnut', woodg: 'wood-walnut', woodl: 'wood-light',
  brass: 'brass', rubber: 'rubber-grip', glass: 'glass-lens', knurl: 'knurled', black: 'black-paint', chrome: 'chrome',
  alu: 'aluminum', case: 'case-hardened', parkd: 'parkerized-dark', check: 'wood-checkered', copper: 'copper', lead: 'lead', shellred: 'shell-red',
  bake: 'bakelite' };   // v053-mp40: the MP40's bakelite lower (tools/texgen/gen-v06g.js)
const avgC = {};
function avg(key) {
  if (avgC[key]) return avgC[key]; let a = [90, 90, 90];
  const fn = { case: TEXV.caseCol, parkd: TEXV.parkDark, check: TEXV.checkered, bake: TEXV.bakelite }[key];   // v053-mp40: bake   // v06g tiles: same functions as the PNGs (no file-order dependency)
  if (fn) { let r = 0, g = 0, b = 0; for (let y = 0; y < 64; y++) for (let x = 0; x < 64; x++) { const c = fn(x, y); r += c[0]; g += c[1]; b += c[2]; } return avgC[key] = [r / 4096, g / 4096, b / 4096]; }
  try { const P = decodePng(fs.readFileSync(path.join(MATDIR, MATN[key] + '.png'))); let r = 0, g = 0, b = 0, n = 0; for (let i = 0; i < P.data.length; i += 4) if (P.data[i + 3] > 40) { r += P.data[i]; g += P.data[i + 1]; b += P.data[i + 2]; n++; } if (n) a = [r / n, g / n, b / n]; } catch (e) { }
  return avgC[key] = a;
}
const hash = (x, y, s) => { let h = (x * 374761393 + y * 668265263 + s * 2147483647) | 0; h = (h ^ (h >>> 13)) * 1274126177 | 0; h ^= h >>> 16; return ((h >>> 0) % 10007) / 10007; };
const POLY = new Set(['brass', 'chrome', 'copper', 'lead', 'shellred', 'poly']);
const METAL = new Set(['gm', 'blued', 'steel', 'park', 'parkd', 'black', 'alu']);
// Same swatch rules as gen-b.js (fine stipple / brushed streaks / long grain), plus case colours and checkering from gen-v06g texgen.
// v06p: the three hunting rifles of the polish pass (marlin39a, marlin336, model70) use finer, truer finishes (SKIN is set per gun in the G6
// constructor; every other gun keeps the exact old swatches): walnut with cathedral figure and pores, deep blue-black blueing with polish
// lines, and a finer (3 px) checkering.
const SKINNED = new Set(['marlin39a', 'marlin336', 'model70', 'win21', 'sw27', 'lewis', 'smle', 'ppsh', 'mp40', 'mosin', 'svd', 'sawnoff', 'tt33', 'mg42']);   // v051-art-finish: sw27 too (its flat unskinned blued swatch merged into one mass)   // v06p-win21: the Winchester 21 too
let SKIN = false;
function skinPix(key, x, y) {
  const a = avg(key);
  if (key === 'woodg') {   // v06p-win21: the Winchester 21's stock: warmer, lighter figured walnut (the photographed gun's reddish stock), same kind of figure as 'wood'
    const L = [1.36, 1.33, 1.24], row = (hash(0, y, 4) - 0.5) * 8,   // v051-art-pack: was [1.5, 1.45, 1.3], visibly more orange than the other walnut (audit P3)
      fig = Math.sin(y * 0.45 + 5 * Math.sin(x * 0.04 + y * 0.02 + hash(0, 0, 22) * 6)) * 8,
      low = Math.sin(x * 0.07 + hash(0, y, 5) * 6) * 3, grain = (hash(x, y, 6) - 0.5) * 3;
    let d = row + fig + low + grain; if (hash(Math.floor(x / 9), y, 12) < 0.04) d -= 10;            // v051: long, light pore dashes (was 3 px, -18: black 8x8 screen-pixel holes)
    if (hash(Math.floor(x / 40), Math.floor(y / 4), 13) < 0.08) d -= 8;
    return [a[0] * L[0] + d * 1.2, a[1] * L[1] + d * 0.9, a[2] * L[2] + d * 0.6];
  }
  if (key === 'wood' || key === 'woodl') {
    const row = (hash(0, y, 4) - 0.5) * 7, fig = Math.sin(y * 0.5 + 4.2 * Math.sin(x * 0.045 + y * 0.018 + hash(0, 0, 21) * 6)) * 5.5,
      low = Math.sin(x * 0.07 + hash(0, y, 5) * 6) * 2.5, grain = (hash(x, y, 6) - 0.5) * 3;
    let d = row + fig + low + grain; if (hash(Math.floor(x / 9), y, 12) < 0.04) d -= 8;            // open pores: long light dashes along the grain (v051: were 3 px dark flecks that rendered as black holes at 2 px/u)
    if (hash(Math.floor(x / 40), Math.floor(y / 4), 13) < 0.07) d -= 6;                                // darker mineral streaks, 40 px long so the grain does not restart on every slab
    return [a[0] + d * 1.12, a[1] + d * 0.86, a[2] + d * 0.6];
  }
  if (key === 'blued') {
    const st = (hash(0, y, 2) - 0.5) * 5 + (y % 11 === 0 ? 5 : 0), n = (hash(x, y, 3) - 0.5) * 2.5, hi = Math.max(0, Math.sin(y * 0.35 + x * 0.004)) * 9;   // polish lines + a soft sheen
    return [a[0] - 5 + st + n + hi * 0.7, a[1] - 3 + st + n + hi * 0.9, a[2] + 6 + st + n + hi * 1.4];
  }
  if (key === 'check') {   // fine diamond checkering (3 px) over walnut grain
    const warp = Math.sin(y * 0.5 + 3 * Math.sin(x * 0.05)) * 0.5, base = 0.78 + 0.1 * warp, d1 = ((x + y) % 3 + 3) % 3, d2 = ((x - y) % 3 + 3) % 3;
    let c = [100, 60, 35].map(v => v * base);
    if (d1 === 0 || d2 === 0) c = c.map(v => v * 0.5); else if (d1 === 1 && d2 === 1) c = c.map(v => v * 1.18);
    return c;
  }
  return null;
}
function matPix(key, x, y) {
  if (SKIN) { const p = skinPix(key, x, y); if (p) return p; }
  const a = avg(key); let d = 0;
  if (key === 'case') return TEXV.caseCol(x * 4, y * 4);   // ~1-2 u colour patches
  if (key === 'bake') return TEXV.bakelite(x * 3, y * 3);   // v053-mp40: bakelite clouds about 2-3 u across
  if (key === 'check') return TEXV.checkered(x, y);
  if (POLY.has(key)) d = (hash(x, y, 1) - 0.5) * 9;
  else if (METAL.has(key)) { const st = (hash(0, y, 2) - 0.5) * (key === 'steel' ? 9 : 6); d = st + (hash(x, y, 3) - 0.5) * 3; }
  else if (key === 'wood' || key === 'woodl' || key === 'woodg') { const row = (hash(0, y, 4) - 0.5) * 8, lowf = Math.sin(x * 0.07 + hash(0, y, 5) * 6) * 3 + Math.sin(x * Math.PI * 2 / 40) * 4; d = row + lowf + (hash(x, y, 6) - 0.5) * 3; if (hash(Math.floor(x / 20), y, 7) < 0.03) d -= 16; }
  else if (key === 'rubber') d = hash(x, y, 8) < 0.14 ? 10 : (hash(x, y, 9) < 0.3 ? -4 : 0);
  else if (key === 'knurl') { d = ((x + y) & 1) ? 5 : -5; d += (hash(x, y, 10) - 0.5) * 3; }
  else d = (hash(x, y, 11) - 0.5) * 6;
  const L = key === 'woodg' ? [1.34, 1.3, 1.22] : [1, 1, 1];   // v06p: issue walnut, lighter and warmer than the dark furniture tile
  return [a[0] * L[0] + d, a[1] * L[1] + d, a[2] * L[2] + d];
}
const PORT = [30, 31, 34, 255], BOLT = [105, 108, 114, 255], DKW = [28, 14, 6, 150];
const RIVETC = [40, 42, 47, 255];   // v0.700: rivet heads on pressed steel (MG 42)
const SCREW = [84, 88, 98, 255], BOLT_HI = [128, 132, 140, 255];   // v051-art-pack: dark screw heads / pins, a lit polish line on dark bolts

class G6 extends Gun {
  constructor(id) { super(id); SKIN = SKINNED.has(id); this.AT = 128; this.atlas = Buffer.alloc(this.AT * this.R * this.AT * this.R * 4); this.parts = {}; this.cur = null; this.meta = {}; }
  base(name, tex, x, y, z, rot) {
    const e = super.base(name, tex, x, y, z, rot);
    if (this.cur) { this.cur.elements.push(name); if (!e.rotationOrigin) e.rotationOrigin = this.cur.pivot.slice(); }
    return e;
  }
  /** start a moving part: pivot [x, y, zRel] in shape units (zRel from the centre line), motion = note for the animator */
  part(name, pivot, motion) { this.cur = this.parts[name] = { pivot: [r3(pivot[0]), r3(pivot[1]), r3(8 + (pivot[2] || 0))], motion, elements: [] }; return this; }
  end() { this.cur = null; return this; }
  /** exact (unsnapped) cuboid: round parts, cartridges and thin parts that the 0.25 u grid would distort */
  x(name, tex, x, y, z, rot) {
    const e = this.base(name, tex, x, y, z, rot), zz = typeof z === 'number' ? [-z, z] : z;
    e.from = [x[0], y[0], 8 + zz[0]].map(r3); e.to = [x[1], y[1], 8 + zz[1]].map(r3); fixUv(e); return this;
  }
  /** exact octagon (two crossed cuboids) along X */
  ro(name, tex, x, cy, rad, cz = 0) {
    const k = Math.max(0.1, rad * 0.42);
    this.x(name, tex, x, [cy - rad, cy + rad], [cz - k, cz + k]);
    this.x(name + '_b', tex, [x[0] + 0.02, x[1] - 0.02], [cy - k, cy + k], [cz - rad, cz + rad]);
    return this;
  }
  /** painted cuboid resized to exact bounds after painting */
  dx(name, tex, x, y, z, ops, opts) { this.d(name, tex, x, y, z, ops, opts); const e = this.el[this.el.length - 1], zz = typeof z === 'number' ? [-z, z] : z; e.from = [x[0], y[0], 8 + zz[0]].map(r3); e.to = [x[1], y[1], 8 + zz[1]].map(r3); fixUv(e); return this; }
  // gen-b "game art" finishing on big painted parts: bottom grime, top-edge wear highlight, light top-face wear
  d(name, tex, x, y, z, ops, opts = {}) {
    const extra = [];
    if (!opts.nograime && x[1] - x[0] >= 1.5 && y[1] - y[0] >= 0.75) {
      extra.push(['sh', 'sn', [x[0], x[1]], [y[0], y[0] + 0.35], -16]); extra.push(['sh', 'sn', [x[0], x[1]], [y[1] - 0.25, y[1]], 12]);
      extra.push(['noise', 'up', Math.floor(x[0] * 13 + y[0] * 7 + 1), 0.05, 6]);
      const zz = typeof z === 'number' ? [-z, z] : z;
      if (zz[1] - zz[0] >= 0.9) { extra.push(['sh', 'up', [x[0], x[1]], [zz[0], zz[1]], 6]); extra.push(['sh', 'up', [x[0], x[1]], [zz[0], zz[0] + 0.25], 14]); extra.push(['sh', 'up', [x[0], x[1]], [zz[1] - 0.25, zz[1]], 14]); extra.push(['sh', 'sn', [x[0], x[1]], [y[1] - 0.5, y[1] - 0.25], 7]); }
    }
    return super.d(name, tex, x, y, z, [...ops, ...extra], opts);
  }
  canvas(pos, pw, ph, tex, flat) {
    const cv = super.canvas(pos, pw, ph, tex, true), A = this.atlas, AT = this.AT * this.R;
    for (let y = 0; y < ph; y++) for (let x = 0; x < pw; x++) { const o = ((pos.y + y) * AT + pos.x + x) * 4, c = matPix(tex, pos.x + x, pos.y + y); A[o] = cl(c[0]); A[o + 1] = cl(c[1]); A[o + 2] = cl(c[2]); A[o + 3] = 255; }
    return cv;
  }
  save(mp, meta) {
    // z-fight: lib's generic resolver (rotationZ aware); rotationX parts (bolt handles) are kept clear by construction and checked by zfight.js
    const fixes = resolveZFight(this.el.filter(e => !e.rotationX && !e.rotationY));
    swatches(this);
    const textures = {}; for (const k of this.used) textures[k] = 'modernarsenal:item/gun/mat/' + MATN[k];
    textures.detail = 'modernarsenal:item/gun/' + this.id + '/detail';
    const shape = { textureWidth: 32, textureHeight: 32, textureSizes: { detail: [this.AT, this.AT] }, textures, elements: this.el };
    const d = path.join(AS, 'textures/item/gun', this.id); fs.mkdirSync(d, { recursive: true });
    fs.writeFileSync(path.join(d, 'detail.png'), encodePng(this.AT * this.R, this.AT * this.R, this.atlas));
    fs.mkdirSync(SH, { recursive: true }); fs.writeFileSync(path.join(SH, this.id + '.json'), JSON.stringify(shape, null, 1));
    let live = {}; try { live = JSON.parse(fs.readFileSync(path.join(MP, this.id + '.json'))); } catch (e) { }
    const mpr = {}; for (const [k, v] of Object.entries(mp)) mpr[k] = v.map(r3);
    fs.mkdirSync(MP, { recursive: true }); fs.writeFileSync(path.join(MP, this.id + '.json'), JSON.stringify(Object.assign({}, live, mpr), null, 1) + '\n');
    const L = Math.max(...this.el.map(e => e.to[0]));
    console.log(this.id.padEnd(10), 'elements', this.el.length, 'length', L, '(' + Math.round(L / 0.032) + ' mm)', 'z-fight fixes', fixes, 'atlas rows to y', this.sy + this.rowH);
    MANIFEST[this.id] = Object.assign({ length: L, mountpoints: mpr, parts: this.parts }, meta);
  }
}
const cl = v => Math.max(0, Math.min(255, v));
function fixUv(e) {
  const dx = e.to[0] - e.from[0], dy = e.to[1] - e.from[1], dz = e.to[2] - e.from[2], c = v => Math.min(32, Math.max(0.5, Math.round(v * 100) / 100));
  const S = { north: [dx, dy], south: [dx, dy], east: [dz, dy], west: [dz, dy], up: [dx, dz], down: [dx, dz] };
  for (const [fn, f] of Object.entries(e.faces)) if (f.texture !== '#detail') f.uv = [0, 0, c(S[fn][0]), c(S[fn][1])];
}
// gen-b swatch pass: every non-painted face samples a clean procedural tile of its material in the per-gun atlas
function swatches(g) {
  const tiles = {}, T = 24, R = g.R, AT = g.AT * R;
  const get = key => {
    if (tiles[key]) return tiles[key]; const pos = g.alloc(T, T); tiles[key] = pos;
    for (let y = 0; y < T * R; y++) for (let x = 0; x < T * R; x++) { const o = ((pos.y * R + y) * AT + pos.x * R + x) * 4, c = matPix(key, x, y); g.atlas[o] = cl(c[0]); g.atlas[o + 1] = cl(c[1]); g.atlas[o + 2] = cl(c[2]); g.atlas[o + 3] = 255; }
    return pos;
  };
  for (const e of g.el) for (const fn of Object.keys(e.faces)) {
    const f = e.faces[fn]; if (!f || !f.texture) continue; const key = f.texture.replace(/^#/, '');
    if (key === 'detail' || !MATN[key]) continue;
    const pos = get(key), w = Math.min(T, f.uv[2] - f.uv[0]), h = Math.min(T, f.uv[3] - f.uv[1]);
    f.texture = '#detail'; f.uv = [pos.x, pos.y, pos.x + w, pos.y + h];
  }
  g.usedDetail = true;
}
const MANIFEST = {};
const mk = B => ({ B, Y: (a, b) => [B + a, B + b], y: v => B + v });
const GR = s => [['grain', 'sn', s, 14, 8, -20], ['grain', 'sn', s + 3, 8, 6, 12]]; // wood figure on the side faces
/** cartridge along X: case [x0, x0+caseL] + bullet/tip [.., +tipL]; exact, centred at (yc, zc), half size r */
function cart(g, name, x0, caseL, tipL, yc, zc, r, tip = 'copper', body = 'brass') {
  g.x(name, body, [x0, x0 + caseL], [yc - r, yc + r], [zc - r, zc + r]);
  g.x(name + '_tip', tip, [x0 + caseL, x0 + caseL + tipL], [yc - r * 0.75, yc + r * 0.75], [zc - r * 0.75, zc + r * 0.75]);
}
// v06g-poses: real sight openings. The first-person ADS puts the sight line on the view axis with the bore parallel to it, so the eye
// looks THROUGH the rear notch / aperture and the front hood: a solid blade with a painted notch hid the front sight completely.
/** open rear notch: blade [y0, yn] full width (half width hz), two ears [yn, y1] with a gap of half width nz */
function notchSight(g, name, tex, x, y0, yn, y1, hz, nz) {
  g.x(name, tex, x, [y0, yn], hz);
  g.x(name + '_ear_l', tex, x, [yn, y1], [-hz, -nz]);
  g.x(name + '_ear_r', tex, x, [yn, y1], [nz, hz]);
}
/** v051-art-pack: semi-buckhorn rear sight of the Marlins / Model 70, built for the first-person sight picture: a thin blade (x) with a wide
 *  U notch whose bottom sits `depth` under the sight line SL, so the front bead (its top ON the line) rests in the bottom of the notch with
 *  light on both sides; the notch shoulders reach SL + 0.03 and short horns rise at the outer ends (the semi-buckhorn ears). A light diamond
 *  (the Marlin elevation-blade insert) under the notch is the second reference. The old notchSight (0.45 u deep block, 0.16 u notch, the
 *  shoulders 0.12 over the line) read as a solid lump with the bead on top of it at ADS. Elements: name, name_ear_l/_r, name_horn_l/_r,
 *  name_diamond. */
function buckhornSight(g, name, tex, x, y0, SL, o = {}) {
  const hz = o.hz || 0.34, nz = o.nz || 0.11, depth = o.depth || 0.1, sh = SL + 0.03, horn = o.horn ?? 0.1, hw = o.hw || 0.1;
  g.x(name, tex, x, [y0, SL - depth], hz);
  g.x(name + '_ear_l', tex, x, [SL - depth, sh], [-hz, -nz]);
  g.x(name + '_ear_r', tex, x, [SL - depth, sh], [nz, hz]);
  if (horn > 0) { g.x(name + '_horn_l', tex, x, [sh, sh + horn], [-hz, -hz + hw]); g.x(name + '_horn_r', tex, x, [sh, sh + horn], [hz - hw, hz]); }
  if (o.diamond !== false) {   // a 0.075 u square turned 45 deg about the bore axis, just proud of the blade's rear face
    const dy = o.diamondY ?? (SL - depth - 0.075), d = 0.0375;
    g.x(name + '_diamond', o.diamondTex || 'chrome', [x[0] - 0.02, x[0] - 0.003], [dy - d, dy + d], d, ['x', 45, [x[0] - 0.01, dy, 8]]);
  }
}
/** v051-art-pack: front sight without a hood (the hood's top plate stood inside the rear notch at ADS as a bar over the bead): a thin post
 *  on the ramp and a brass bead whose top is the sight line SL. Elements: name (post), name_bead. */
function beadSight(g, name, x, y0, SL, o = {}) {
  const bz = o.bz || 0.085, bh = o.bh || 0.17, pz = o.pz || 0.05, bx = o.bx || [x[0] + 0.03, x[1] - 0.03];
  g.x(name, o.tex || 'blued', x, [y0, SL - bh + 0.02], pz);
  g.x(name + '_bead', 'brass', bx, [SL - bh, SL], bz);
}
/** v051-art-pack: a box that only carries a NAME for derive-anchors (the firing-hand anchor is a fixed fraction of the 'stock_wrist'
 *  element's box, 45 % height; the visible wood cannot reach low enough without filling the lever loop). Only its top face is enabled, and
 *  the box is placed so that face lies inside / under the wrist wood (never seen): the tools that take the grip point from the TESSELATED
 *  element (GRIP_ELEMS: view-model kick pivot, third-person poses, item transforms) need at least one face, and they read the grip height at
 *  that face. The wrist wood itself is a separate element. */
function anchorBox(g, name, x, y, z, rot) {
  g.x(name, 'wood', x, y, z, rot);
  const e = g.el[g.el.length - 1]; for (const [fn, f] of Object.entries(e.faces)) if (fn !== 'up') f.enabled = false;
}
/** v051-art-pack: a round knob whose axis is the gun's Z (a side knob): two crossed boxes in the x-y plane (rounded octagon), z range z. */
function discZ(g, name, tex, cx, cy, r, z) {
  g.x(name, tex, [cx - r, cx + r], [cy - r * 0.62, cy + r * 0.62], z);
  g.x(name + '_b', tex, [cx - r * 0.62, cx + r * 0.62], [cy - r, cy + r], z);
}
/** v051-art-pack2: slanted slab whose TOP edge runs from a to b ([x, y] shape units), thickness t below that line, half width / z range z
 *  (the Win 21's local sl() for any gun). Used for the sloped receiver backs of the lever guns. */
function slab(g, name, tex, a, b, t, z, hi) {
  const L = Math.hypot(b[0] - a[0], b[1] - a[1]), ang = r3(Math.atan2(b[1] - a[1], b[0] - a[0]) * 180 / Math.PI), rot = ['z', ang, [a[0], a[1], 8]];
  if (!hi) { g.x(name, tex, [a[0], a[0] + L], [a[1] - t, a[1]], z, rot); return; }
  // hi: a polished highlight on the top face, brightest along the upper (front) edge, like the worn radius of a blued receiver
  const zz = typeof z === 'number' ? [-z, z] : z, x0 = a[0], x1 = a[0] + L;
  g.dx(name, tex, [x0, x1], [a[1] - t, a[1]], z, [['r', 'up', [x0 + L * 0.45, x1], zz, hi[0]], ['r', 'up', [x0 + L * 0.8, x1], zz, hi[1]], ['r', 'up', [x0, x0 + L * 0.12], zz, C.seam]], { rot, nograime: true });
}
const RADIUS_HI = [[58, 65, 82, 255], [82, 90, 110, 255]];   // v051-art-pack2: blued edge sheen of the sloped receiver backs
/** aperture (peep) in a plate [y0, y1] x [-hz, hz]: a square hole centred at yc with half size hr (four frame pieces) */
function peepSight(g, name, tex, x, y0, y1, hz, yc, hr) {
  g.x(name, tex, x, [y0, yc - hr], hz);
  g.x(name + '_top', tex, x, [yc + hr, y1], hz);
  g.x(name + '_l', tex, x, [yc - hr, yc + hr], [-hz, -hr]);
  g.x(name + '_r', tex, x, [yc - hr, yc + hr], [hr, hz]);
}
/** front-sight hood open front and back: top plate [yt, y1] and two side walls [y0, yt] (wall thickness t, outer half width hz) */
function hoodSight(g, name, tex, x, y0, yt, y1, hz, t) {
  g.x(name, tex, x, [yt, y1], hz);
  g.x(name + '_l', tex, x, [y0, yt], [-hz, -hz + t]);
  g.x(name + '_r', tex, x, [y0, yt], [hz - t, hz]);
}
/** Marlin lever loop (lever + trigger guard in one piece), z +-0.2. q: pin x/y(rel), loop front/rear x, loop bottom y(rel), tail start x, bar y(rel) */
function marlinLever(g, { y }, q) {
  g.part('lever', [q.px, y(q.py), 0], 'rotates about the lever pin (Z axis): the loop swings DOWN and forward ~50 deg, then back');
  g.x('lever_hub', 'blued', [q.px - 0.3, q.px + 0.3], [y(q.py) - 0.28, y(q.py) + 0.22], 0.22);
  g.x('lever_bar', 'blued', [q.front, q.px], [y(q.bar) - 0.22, y(q.bar)], 0.2);
  g.x('lever_front', 'blued', [q.front, q.front + 0.26], [y(q.bot) + 0.22, y(q.bar) - 0.1], 0.2);
  g.x('lever_bottom', 'blued', [q.rear, q.front + 0.26], [y(q.bot), y(q.bot) + 0.24], 0.2);
  g.x('lever_rear', 'blued', [q.rear, q.rear + 0.26], [y(q.bot) + 0.1, y(q.tailY)], 0.2);
  g.x('lever_tail', 'blued', [q.tail, q.rear + 0.26], [y(q.tailY) - 0.22, y(q.tailY)], 0.2);
  g.end();
}
/** v06p: Marlin lever loop from the photographed shape: top bar under the receiver, vertical front and rear arms, SLANTED bottom (low at the rear,
 *  rising to the front, like the real 39A / 336). Same element names as marlinLever (lever_hub/_bar/_front/_bottom/_rear) so the clips keep working.
 *  q: px/py pin, front/rear arm x, botF/botR bottom y (rel) at the front/rear arm, bar y (rel, top of the bar), tailOut = extra bar length past the rear arm */
function marlinLeverSlant(g, { y }, q) {
  g.part('lever', [q.px, y(q.py), 0], 'rotates about the lever pin (Z axis): the loop swings DOWN and forward ~50 deg, then back');
  const D = 180 / Math.PI, fx = q.front + 0.26, ang = Math.atan((q.botF - q.botR) / (fx - q.rear));
  g.x('lever_hub', 'blued', [q.px - 0.3, q.px + 0.3], [y(q.py) - 0.28, y(q.py) + 0.22], 0.22);
  g.x('lever_bar', 'blued', [q.rear, q.px], [y(q.bar) - 0.22, y(q.bar)], 0.2);
  g.x('lever_front', 'blued', [q.front, fx], [y(q.botF) + 0.1, y(q.bar) - 0.1], 0.2);
  g.x('lever_bottom', 'blued', [q.rear, fx], [y(q.botF) - 0.04, y(q.botF) + 0.2], 0.2, ['z', r3(ang * D), [fx, y(q.botF) + 0.08, 8]]);
  g.x('lever_rear', 'blued', [q.rear, q.rear + 0.26], [y(q.botR) - 0.04, y(q.bar)], 0.2);
  g.end();
}
/** Buttstock from its real profile (y values relative to the bore): heel = top of the butt, comb = top at the wrist (x1), toe = bottom
 *  of the butt, belly = bottom at the grip (xb). Comb and belly are rotated slabs (smooth lines, like gen-b); the belly slab is made
 *  thick enough to overlap the comb slab everywhere behind the wrist, so the stock has no see-through gap. ct = comb slab thickness. */
function stock(g, { y }, o) {
  const D = 180 / Math.PI, w = o.w || 0.75, ct = o.ct || 1.5, s = o.seed || 3;
  const a1 = Math.atan((o.comb - o.heel) / (o.x1 - 0.25)), a2 = Math.atan((o.belly - o.toe) / (o.xb - 0.25)), xs = o.xs || 2.25;   // v053-ppsh: o.xs = butt box length
  const yc = o.comb - ct - (o.x1 - xs) * Math.tan(a1), bt = Math.max(1.0, yc + 0.25 - o.belly + (o.xb - xs) * Math.tan(a2));
  g.b(o.padName || 'butt_plate', o.pad || 'steel', [0, 0.25], [y(o.toe), y(o.heel)], w);
  g.d('stock_butt', o.wood || 'wood', [0.25, o.bx || xs], [y(o.toe), y(o.heel)], w, GR(s));   // v053-54r: o.bx = a shorter butt box only (the Mosin; the comb and belly lines keep xs)
  g.d('stock_comb', o.wood || 'wood', [0.25, o.x1], [y(o.comb - ct), y(o.comb)], w, GR(s + 2), { rot: ['z', r3(a1 * D), [o.x1, y(o.comb), 8]] });
  g.d('stock_belly', o.wood || 'wood', [0.25, o.xb], [y(o.belly), y(o.belly + bt)], w, GR(s + 4), { rot: ['z', r3(a2 * D), [o.xb, y(o.belly), 8]] });
  if (o.swivel) g.x('swivel_rear', 'steel', [o.swivel, o.swivel + 0.35], [y(o.belly) - 0.38, y(o.belly) + 0.05], 0.1, ['z', r3(a2 * D), [o.xb, y(o.belly), 8]]);
}
const ONLY = process.argv.slice(2);
const want = id => !ONLY.length || ONLY.includes(id);

// =====================================================================================================================================
// Marlin 39A (1938; Model 39 from 1922), .22 LR. OAL 40 in = 1016 mm = 32.5 u, barrel 24 in = 610 mm = 19.5 u (Wikipedia
// "Marlin Model 39A" infobox), LOP ~13.6 in = 11.1 u, receiver ~7 in incl. tang, full-length tube under the barrel (19 LR),
// loaded through the front: the inner tube is pulled out at the muzzle end and rounds drop into the loading port in the outer tube.
// Solid top, side ejection on the right, semi-pistol-grip walnut stock, curved finger lever.
if (want('marlin39a')) (() => {
  // v06p proportion pass (overlay on the Wikimedia Commons photo "Marlin 39A.jpg", CC BY-SA 3.0, scaled to 40 in): receiver is 3.75 u long
  // (10.45..14.2, was 5 u) and the forend starts right at its front; the wrist rises to the tang (comb -0.1 at the receiver, was a blocky
  // -0.5 step); toe and belly 0.3 u higher; the lever loop is deeper (bottom -3.15 at the rear) with a slanted bottom; the rear sight sits on
  // the barrel just ahead of the receiver (x 15.4), not 7 u further forward; the left side has the take-down screw.
  const Q = mk(5.0), { B, Y, y } = Q; const g = new G6('marlin39a');
  stock(g, Q, { pad: 'black', heel: -1.2, x1: 10.2, comb: -0.1, toe: -4.9, xb: 7.6, belly: -3.0, ct: 1.5, seed: 3 });
  g.b('butt_spacer', 'woodl', [0.25, 0.4], Y(-4.9, -1.2), 0.75);            // maple spacer line behind the plate (the white line in the photos)
  // v051-art-pack: exact bounds, top 0.15 under the comb line at the grip (the 0.25 grid snapped the old box up to the bore, 0.3 over the
  // comb: a wood step whose dark rear face sat under the sights at ADS); the firing-hand anchor (derive-anchors, 45 % height) drops 0.15
  g.dx('stock_wrist_wood', 'wood', [7.6, 10.45], Y(-1.9, -0.45), 0.5, GR(11));
  anchorBox(g, 'stock_wrist', [7.6, 10.45], Y(-2.55, -0.55), 0.45);   // the firing-hand anchor: the hand low on the wrist / grip, fingers in the loop
  g.b('stock_grip', 'wood', [7.6, 9.4], Y(-3.0, -1.75), 0.5, ['z', -14, [8.5, y(-1.75), 8]]);                  // semi pistol grip
  g.b('upper_tang', 'blued', [9.4, 10.45], Y(-0.12, -0.02), 0.25);
  // receiver: solid top, ejection port cut into the right wall (the bolt shows through it and slides back out of the receiver)
  // v051-art-pack: exact bounds (the 0.25 grid had snapped the top to +0.5, only 0.16 under the sight line, so at ADS the receiver's rear face
  // stood right under the notch); screw heads and pins in a dark steel tone with a slot instead of light-grey squares
  // v051-art-pack2: the receiver back slopes down to the tang (receiver_back + receiver_hump, ~39 deg, like the rounded rear of the real
  // receiver): with the cheek-weld ADS eye 5 u behind it, the old square rear face (1 u wide, 0.85 u tall) was a dark block under the notch;
  // the slope faces up toward the light and the eye
  g.dx('receiver_back', 'blued', [10.45, 11.0], Y(-1.25, -0.08), 0.5, [['r', 'north', [10.6, 10.9], Y(-0.45, -0.15), SCREW], ['r', 'north', [10.45, 11.0], Y(-1.25, -1.15), C.seam]], { nograime: true });
  slab(g, 'receiver_hump', 'blued', [10.45, y(-0.08)], [11.05, y(0.4)], 0.55, 0.5, RADIUS_HI);
  g.dx('receiver', 'blued', [11.0, 14.2], Y(-1.25, 0.4), [-0.5, 0.25], [['r', 'south', [11.5, 13.5], Y(-0.5, 0.25), PORT],
    ['r', 'up', [11.0, 14.2], [-0.06, 0.06], C.seam], ['r', 'north', [11.0, 14.2], Y(-1.25, -1.15), C.seam],
    ['r', 'north', [11.35, 11.85], Y(-0.8, -0.3), SCREW], ['r', 'north', [11.4, 11.8], Y(-0.58, -0.52), C.dk],   // take-down screw (left side, with its slot)
    ['r', 'north', [13.0, 13.4], Y(-1.0, -0.7), SCREW], ['r', 'north', [13.05, 13.35], Y(-0.88, -0.82), C.dk]], { nograime: true });
  g.x('receiver_r_rear', 'blued', [11.0, 11.5], Y(-1.25, 0.4), [0.25, 0.5]);
  g.dx('receiver_r_front', 'blued', [13.5, 14.2], Y(-1.25, 0.4), [0.25, 0.5], [['r', 'south', [13.8, 14.05], Y(-0.85, -0.55), SCREW], ['r', 'south', [13.8, 14.05], Y(-0.73, -0.67), C.dk]], { nograime: true });
  g.x('receiver_r_low', 'blued', [11.5, 13.5], Y(-1.25, -0.5), [0.25, 0.5]);
  g.x('receiver_r_top', 'blued', [11.5, 13.5], Y(0.25, 0.4), [0.25, 0.5]);
  g.x('receiver_collar', 'blued', [14.2, 14.5], [y(-0.33), y(0.36)], 0.34);          // the barrel's shoulder in front of the receiver
  g.x('lever_pin_head_r', 'gm', [13.05, 13.35], [y(-1.12), y(-0.82)], [0.5, 0.54]);   // lever pin heads, both sides (v051-art-pack: dark steel, flatter)
  g.x('lever_pin_head_l', 'gm', [13.05, 13.35], [y(-1.12), y(-0.82)], [-0.54, -0.5]);
  // hammer: spur curls back over the tang, like the photo; it was 0.5 u behind the receiver. v051-art-pack: exact (blued; gunmetal read as a grey
  // square under the notch at ADS), spur top level with the receiver top + 0.05 (the grid had it at +0.5)
  g.x('hammer', 'blued', [10.05, 10.55], Y(-0.25, 0.28), 0.13);
  g.x('hammer_spur', 'blued', [9.75, 10.45], Y(0.2, 0.45), 0.15);
  g.b('trigger', 'brass', [11.15, 11.4], Y(-1.95, -1.15), 0.12);   // Golden 39A: gold-plated trigger
  g.part('bolt', [12.1, B, 0], 'slides straight back 1.6 u (rear end comes out of the receiver over the tang) when the lever opens');
  // v051-art-pack: dark polished bolt (gunmetal) with a thin lit edge instead of the light-grey steel block that read as a white/black checker
  // v051-art-pack2: the bolt starts at 10.95, its rear end under the sloped receiver back at rest
  g.dx('bolt', 'gm', [10.95, 13.85], Y(-0.48, 0.23), [-0.2, 0.45], [['r', 'south', [10.95, 13.85], Y(0.12, 0.17), BOLT_HI], ['r', 'south', [10.95, 13.85], Y(-0.15, -0.09), C.seam], ['r', 'south', [13.45, 13.75], Y(-0.05, 0.08), C.dk]], { nograime: true });
  g.end();
  marlinLeverSlant(g, Q, { px: 13.2, py: -1.0, front: 12.3, rear: 9.3, botF: -2.25, botR: -3.15, bar: -1.2 });
  // barrel (round, 0.62 in at the muzzle) and full-length magazine tube
  g.ro('barrel', 'blued', [14.2, 32.5], B, 0.3);
  g.ro('mag_tube', 'blued', [14.2, 31.95], y(-0.6), 0.24);
  g.dx('mag_tube_port', 'blued', [30.6, 31.8], [y(-0.6) - 0.1, y(-0.6) + 0.1], [0.08, 0.27], [['r', 'south', [30.6, 31.8], [y(-0.7), y(-0.5)], PORT]], { nograime: true }); // loading port slot
  g.ro('mag_plunger', 'brass', [31.95, 32.45], y(-0.6), 0.2);    // inner-tube knob (pulled out to load)
  g.d('forend', 'wood', [14.2, 22.25], Y(-1.25, 0.12), 0.5, [...GR(21), ['r', 'sn', [14.2, 22.25], Y(-1.25, -1.15), C.seam]]);
  g.b('forend_cap', 'steel', [22.25, 22.5], Y(-1.25, 0.12), 0.5);
  g.x('barrel_band', 'blued', [30.1, 30.5], [y(-0.9), y(0.36)], 0.36);
  g.x('rear_sight_base', 'blued', [15.0, 17.4], [y(0.26), y(0.38)], 0.2);   // the dovetail base the photo shows on top of the barrel (v051-art-pack: 0.08 lower, more blade shows)
  buckhornSight(g, 'rear_sight', 'black', [15.45, 15.6], y(0.3), y(0.66));   // v051-art-pack: semi-buckhorn, wide U notch, diamond (was notchSight)
  g.x('front_sight_ramp', 'blued', [31.3, 32.2], [y(0.25), y(0.45)], 0.14);
  beadSight(g, 'front_sight', [31.75, 31.95], y(0.4), y(0.66));   // v051-art-pack: post + 0.17 u brass bead, no hood
  // hidden helper: one .22 LR (25 mm = 0.8 u) inside the front of the tube, for the loading animation
  g.part('round_load', [31.6, y(-0.6), 0], 'hidden at rest inside the tube front; the loading clip shows it at the loading port and drops it in');
  cart(g, 'round_load', 31.1, 0.5, 0.3, y(-0.6), 0, 0.1, 'lead');
  g.end();
  g.save({ muzzle: [32.5, B, 8], eject: [12.5, y(-0.1), 8.6], optic: [12.5, y(0.4), 8], muzzleAttach: [32.5, B, 8], underbarrel: [19, y(-1.15), 8], magazine: [31.6, y(-0.6), 8] },
    { sight: [12.5, y(0.66), 8], grip: 'stock_wrist', handguard: 'forend', notes: 'tube magazine: "magazine" mount point = loading port at the tube front' });
})();

// =====================================================================================================================================
// Marlin 336 (1948), .30-30 Win, 336C carbine: OAL 38.5 in = 978 mm = 31.3 u, barrel 20 in = 508 mm = 16.25 u (Wikipedia "Marlin Model
// 336" infobox: 38.5-42.5 in, 20-24 in barrels), 6-round full-length tube, loading gate on the right of the receiver, side ejection,
// round bolt, pistol-grip walnut stock. Receiver ~7.5 in incl. tang; .30-30 cartridge 2.55 in = 65 mm = 2.07 u.
if (want('marlin336')) (() => {
  // v06p photo2: overlay on the Wikimedia Commons photo "Marlin 336W.png" (GFDL / own work, 20 in barrel, 38.5 in = 978 mm, tilt levelled): the
  // receiver is 10.4..15.5 (5.1 u, it was 9.8..14.4), the forend 15.5..23.7 with the retaining band at its front (22.5), the comb is nearly
  // straight (-1.33 heel, -0.83 at u 7) and dips to -1.18 behind the receiver where the tang rises, toe -4.8, belly -3.55, rear sight and
  // loading gate 1.2 u / 0.6 u further forward, hammer behind the receiver, deeper lever loop (-3.65).
  const Q = mk(5.0), { B, Y, y } = Q; const g = new G6('marlin336');
  stock(g, Q, { pad: 'rubber', padName: 'butt_pad', heel: -1.33, x1: 7.0, comb: -0.83, toe: -4.8, xb: 7.4, belly: -3.55, ct: 1.5, seed: 4, swivel: 3.0 });
  g.d('stock_wrist_wood', 'wood', [7.0, 9.0], Y(-2.0, -1.15), 0.5, GR(12));
  // v051-art-pack: the firing-hand anchor (an invisible named box, see anchorBox): the hand low on the pistol grip at the rear of the loop, not
  // high on the wrist with its back and cuff standing over the comb (the dark mass right of the sights at ADS, behind the stock at the hip)
  anchorBox(g, 'stock_wrist', [7.2, 10.25], [2.25, 3.7], 0.5);
  g.b('wrist_tang', 'wood', [8.6, 10.5], Y(-1.45, -1.2), 0.5, ['z', 22, [8.6, y(-1.2), 8]]);      // the wood rises to the receiver tang
  g.b('stock_grip', 'wood', [7.2, 9.2], Y(-3.55, -2.0), 0.5, ['z', -16, [8.2, y(-2.0), 8]]);
  g.b('grip_cap', 'black', [7.2, 9.2], Y(-3.8, -3.55), 0.5, ['z', -16, [8.2, y(-2.0), 8]]);
  g.b('upper_tang', 'blued', [9.2, 10.5], Y(-1.2, -1.1), 0.25, ['z', 22, [8.6, y(-1.2), 8]]);
  // v051-art-pack: exact top at +0.4 (the 0.25 grid had it at +0.5, 0.2 under the sight line); screw heads dark with a slot
  // v051-art-pack2: the receiver back slopes down to the tang (45 deg; the square rear face was a 1.1 u tall dark block under the notch at
  // the cheek-weld ADS); the hammer stands in it as on the real rifle
  g.dx('receiver_back', 'blued', [10.4, 11.3], Y(-1.5, -0.55), 0.5, [['r', 'sn', [10.4, 11.3], Y(-1.5, -1.4), C.seam]], { nograime: true });
  slab(g, 'receiver_hump', 'blued', [10.4, y(-0.55)], [11.35, y(0.4)], 0.6, 0.5, RADIUS_HI);
  g.dx('receiver', 'blued', [11.3, 15.5], Y(-1.5, 0.4), [-0.5, 0.25], [['r', 'south', [12.6, 14.8], Y(-0.5, 0.25), PORT], ['r', 'north', [11.3, 15.5], Y(-1.5, -1.4), C.seam],
    ['r', 'north', [12.5, 12.8], Y(-0.95, -0.65), SCREW], ['r', 'north', [12.5, 12.8], Y(-0.83, -0.77), C.dk], ['r', 'north', [14.6, 14.9], Y(-0.3, 0.0), SCREW], ['r', 'north', [14.6, 14.9], Y(-0.18, -0.12), C.dk],
    ['r', 'up', [11.3, 15.5], [-0.06, 0.06], C.seam], ['r', 'north', [11.4, 12.1], Y(-0.9, -0.3), C.seam]], { nograime: true });   // the two take-down seams of the left plate
  g.x('receiver_r_rear', 'blued', [11.3, 12.6], Y(-1.5, 0.4), [0.25, 0.5]);
  g.x('receiver_r_front', 'blued', [14.8, 15.5], Y(-1.5, 0.4), [0.25, 0.5]);
  g.x('receiver_r_low', 'blued', [12.6, 14.8], Y(-1.5, -0.5), [0.25, 0.5]);
  g.x('receiver_r_top', 'blued', [12.6, 14.8], Y(0.25, 0.4), [0.25, 0.5]);
  g.x('receiver_collar', 'blued', [15.5, 15.8], [y(-0.37), y(0.4)], 0.38);
  g.x('saddle_ring_stud', 'gm', [12.3, 12.6], [y(-0.35), y(-0.05)], [-0.68, -0.5]);   // 336 carbine: saddle-ring stud on the left of the receiver
  // v051-art-pack: an open ring (four wires) in dark steel instead of a solid light-grey plate
  g.x('saddle_ring', 'gm', [11.8, 13.1], [y(-0.3), y(-0.2)], [-0.72, -0.66]);
  g.x('saddle_ring_b', 'gm', [11.8, 13.1], [y(-0.9), y(-0.8)], [-0.72, -0.66]);
  g.x('saddle_ring_f', 'gm', [13.0, 13.1], [y(-0.8), y(-0.3)], [-0.72, -0.66]);
  g.x('saddle_ring_r', 'gm', [11.8, 11.9], [y(-0.8), y(-0.3)], [-0.72, -0.66]);
  g.x('lever_pin_head_r', 'gm', [13.2, 13.5], [y(-1.45), y(-1.15)], [0.5, 0.54]);
  g.x('lever_pin_head_l', 'gm', [13.2, 13.5], [y(-1.45), y(-1.15)], [-0.54, -0.5]);
  // loading gate: spring cover on the right, lower front of the receiver (rounds are pushed in nose first through it)
  g.dx('loading_gate', 'blued', [13.4, 14.7], [y(-0.85), y(-0.37)], [0.5, 0.56], [['r', 'south', [13.4, 14.7], [y(-0.85), y(-0.75)], C.seam], ['r', 'south', [13.6, 13.9], [y(-0.7), y(-0.5)], C.dk]], { nograime: true });
  g.x('hammer', 'blued', [10.6, 11.15], [y(-0.35), y(0.3)], 0.13);   // (v051-art-pack: a lighter hammer read as a grey square under the notch at ADS)
  g.x('hammer_spur', 'blued', [10.45, 11.1], [y(0.12), y(0.45)], 0.16);
  g.b('trigger', 'steel', [11.3, 11.55], Y(-2.2, -1.4), 0.12);
  g.part('bolt', [12.9, B, 0], 'slides straight back 2.9 u (the .30-30 is 2.07 u long), the rear comes out over the tang');
  g.ro('bolt', 'gm', [11.3, 14.9], y(-0.12), 0.34);   // v051-art-pack2: rear end under the sloped back at rest            // round bolt, visible in the port (v051-art-pack: dark steel, was light grey)
  g.end();
  marlinLeverSlant(g, Q, { px: 13.35, py: -1.45, front: 12.55, rear: 9.05, botF: -2.55, botR: -3.65, bar: -1.65 });
  g.ro('barrel', 'blued', [15.5, 31.3], B, 0.31);
  g.ro('mag_tube', 'blued', [15.5, 30.6], y(-0.63), 0.27);
  g.ro('mag_cap', 'steel', [30.6, 30.95], y(-0.63), 0.25);
  g.d('forend', 'wood', [15.5, 23.55], Y(-1.3, 0.05), 0.5, [...GR(22), ['r', 'sn', [15.5, 23.55], Y(-1.3, -1.2), C.seam]]);
  g.b('forend_cap', 'steel', [23.55, 23.8], Y(-1.3, 0.05), 0.5);
  g.x('barrel_band', 'blued', [22.45, 22.8], [y(-1.32), y(0.38)], 0.54);   // forend retaining band with the sling swivel (photo: u 22.6)
  g.x('swivel_front', 'steel', [22.5, 22.75], [y(-1.9), y(-1.3)], 0.1);
  g.x('muzzle_band', 'blued', [29.9, 30.3], [y(-0.95), y(0.38)], 0.38);
  g.x('rear_sight_base', 'blued', [17.4, 19.2], [y(0.28), y(0.38)], 0.2);
  buckhornSight(g, 'rear_sight', 'black', [17.5, 17.65], y(0.3), y(0.7), { depth: 0.11 });   // v051-art-pack: semi-buckhorn, wide U notch, diamond
  g.x('front_sight_ramp', 'blued', [30.1, 31.1], [y(0.28), y(0.48)], 0.15);
  beadSight(g, 'front_sight', [30.6, 30.8], y(0.43), y(0.7));   // v051-art-pack: post + 0.17 u brass bead, no hood
  g.part('round_load', [13.85, y(-0.85), 0.2], 'hidden at rest inside the receiver behind the loading gate; the loading clip brings it in nose first from the right');
  cart(g, 'round_load', 13.95, 1.45, 0.6, y(-0.85), 0.2, 0.17, 'copper');   // .30-30 FN: 2.07 u, points FORWARD... loading clip pushes it in base first
  g.end();
  g.save({ muzzle: [31.3, B, 8], eject: [13.6, y(-0.1), 8.6], optic: [12.5, y(0.5), 8], muzzleAttach: [31.3, B, 8], underbarrel: [19.5, y(-1.3), 8], magazine: [14.0, y(-0.85), 8.6] },
    { sight: [12.5, y(0.7), 8], grip: 'stock_wrist', handguard: 'forend', notes: 'magazine mount point = loading gate' });
})();

// =====================================================================================================================================
// Winchester Model 21 (1931), 12 ga side-by-side. Barrels 26-32 in (Wikipedia "Winchester Model 21"); v06p-win21: 30 in = 762 mm = 24.4 u
// (barrel-to-overall ratio measured on a side photo of a real gun: 0.643 -> 30 in barrels, OAL ~46.75 in = 1187 mm = 38.0 u, see
// docs/reports/v06p-win21.md); LOP 14 in; drop at comb ~1.8 in, at heel ~2.8 in (photo, from the rib line).
// Blued boxlock frame (the standing breech and the sides run from x 13.4 to the forend at 17.6, hinge pin at 17.05), top lever on the
// top tang + tang safety, SINGLE trigger in a rounded guard, full pistol-grip walnut stock with a grip cap and a checkered wrist band,
// long slim splinter forend (to x 27.4), solid matted rib, plain bead. 12 ga tubes ~0.8 in at the muzzle; 2.75 in shell = 70 mm = 2.24 u.
// v0.700: the same block builds the sawn-off (id sawnoff): the barrels cut to 12 in (305 mm = 9.75 u) and the stock sawn through behind the pistol grip.
// SAW switches the parts that change; the finished gun is moved back by SAW_DX so its cut grip starts at x 0.
const SAW_MUZ = 23.35, SAW_DX = 7.6;
for (const SAW of [false, true]) if (want(SAW ? 'sawnoff' : 'win21')) (() => {
  const Q = mk(6.0), { B, Y, y } = Q; const g = new G6(SAW ? 'sawnoff' : 'win21'); const BO = 0.4;   // BO: breech half spacing of the two tubes
  const D = 180 / Math.PI;
  /** slanted slab along the line a -> b; t > 0: body on the left of the direction (up for a rightward line), t < 0: on the right (below) */
  const sl = (name, tex, a, b, t, z, ops, extra = 0) => {
    const L = Math.hypot(b[0] - a[0], b[1] - a[1]) + extra, ang = r3(Math.atan2(b[1] - a[1], b[0] - a[0]) * D), ro = ['z', ang, [a[0], a[1], 8]];
    const yy = t >= 0 ? [a[1], a[1] + t] : [a[1] + t, a[1]];
    if (ops) g.dx(name, tex, [a[0], a[0] + L], yy, z, ops, { rot: ro, nograime: true }); else g.x(name, tex, [a[0], a[0] + L], yy, z, ro);
  };
  const P = (x, r) => [x, B + r];   // point from x and a y relative to the bore
  // ---- stock (photo profile): comb line -1.885 (heel) -> -1.09 (x 8.3), toe line -6.35 (x 0.25) -> -3.34 (x 7.8). One line from the heel to the frame:
  // the slabs overlap everywhere (comb slab along the top line, belly slab along the toe line, three narrow boxes for the heel end, core boxes in the grip,
  // the wrist slabs climbing to the tang and the head slab under the tang plate); tools: no gap inside the silhouette from x 0.25 to 13.4
  const TOE = x => -6.35 + 0.3986 * (x - 0.25), TANG = x => -0.60 + 0.2917 * (x - 11.0);
  if (SAW) {
    // the raw saw cut, straight down behind the grip: a pale end-grain face, and the wood between it and the grip parts below
    g.x('stock_cut', 'woodl', [7.6, 7.68], Y(-3.36, -1.2), 0.56);
    g.x('stock_stub', 'woodg', [7.68, 8.6], Y(-3.4, -1.14), 0.6);
  } else {
  g.b('butt_pad', 'rubber', [0, 0.25], [y(-6.35), y(-1.885)], 0.75);
  sl('stock_comb', 'woodg', P(0.25, -1.885), P(8.3, -1.09), -2.3, 0.75, null, 0.05);
  [[0.25, 0.55], [0.55, 0.85], [0.85, 1.15]].forEach(([p, q], i) => g.x('stock_butt' + (i + 1), 'woodg', [p, q], [y(TOE((p + q) / 2)), y(-2.0)], 0.75));   // heel end: the toe line in 0.1 u steps
  sl('stock_belly', 'woodg', P(0.98, TOE(0.98)), P(7.8, -3.34), 1.95, 0.75);
  }
  sl('stock_dip', 'woodg', P(8.2, -1.06), P(9.0, -1.32), -1.3, 0.62, null, 0.05);                 // the wrist dips behind the comb nose
  sl('stock_wrist_top', 'woodg', P(9.0, -1.32), P(11.6, -0.35), -1.0, 0.55, null, 0.05);          // and climbs to the tang
  g.x('grip_core1', 'woodg', [7.9, 9.4], Y(-3.3, -1.4), 0.5);          // fills the grip between the cap, the belly slab and the wrist slabs
  g.x('grip_core2', 'woodg', [9.3, 10.7], Y(-2.3, -1.4), 0.5);
  g.x('grip_core3', 'woodg', [11.0, 11.7], Y(-1.9, -1.4), 0.5);
  g.x('stock_wrist', 'woodg', [9.6, 11.4], Y(-2.0, -1.3), 0.45);          // anchor block of the right hand (inside the wood above)
  sl('stock_head', 'woodg', P(11.5, TANG(11.5)), P(13.4, TANG(13.4)), -1.2, 0.75);          // head of the stock under the tang plate, up to the standing breech
  g.x('stock_head_low', 'woodg', [11.6, 13.4], Y(-1.55, -0.9), 0.7);
  // pistol grip: the front edge climbs in three straight runs (steep, medium, shallow); the checkered band follows it on both sides
  sl('grip_cap', 'woodg', P(8.0, -3.42), P(9.1, -3.8), 0.5, 0.5, null, 0.1);                   // the grip cap, bottom sloping down to the front
  const GRIP = [[P(9.3, -3.62), P(9.6, -3.0), 1.5], [P(9.6, -3.0), P(10.3, -2.37), 1.5], [P(10.3, -2.37), P(11.45, -1.98), 1.2]];
  GRIP.forEach(([a, b, t], i) => {
    sl('grip_front' + (i + 1), 'woodg', a, b, t, 0.5, null, 0.12);
    for (const zs of [1, -1]) sl('grip_check' + (i + 1) + (zs > 0 ? '_r' : '_l'), 'check', [a[0] + (b[0] - a[0]) * 0.03, a[1] + (b[1] - a[1]) * 0.03], [b[0] - (b[0] - a[0]) * 0.03, b[1] - (b[1] - a[1]) * 0.03], 0.75, zs > 0 ? [0.5, 0.54] : [-0.54, -0.5]);
  });
  // ---- top tang, safety, top lever (the lever lies on the tang; its spur is the thumb piece at the rear)
  sl('top_tang', 'blued', P(11.0, -0.60), P(13.4, 0.10), 0.09, 0.28);
  g.x('safety', 'steel', [11.5, 11.95], [y(-0.34), y(-0.2)], 0.1);
  // ---- frame: blued boxlock. Standing breech 13.4..13.6, side plates 13.4..17.6 outside the barrel pair, water table under the barrels
  g.dx('frame_breech', 'blued', [13.4, 13.6], Y(-1.5, 0.2), 0.8, [['r', 'sn', [13.4, 13.6], Y(-1.5, -1.4), C.seam]], { nograime: true });
  g.dx('frame_bar', 'blued', [13.6, 17.6], Y(-1.5, -0.5), 0.8, [['r', 'sn', [15.4, 17.6], Y(-1.15, -1.1), [20, 20, 28, 150]]], { nograime: true });
  for (const [s, zs] of [['r', 1], ['l', -1]]) {
    const fc = zs > 0 ? 'south' : 'north';
    g.dx('frame_plate_' + s, 'blued', [13.4, 17.6], Y(-1.5, 0.2), zs > 0 ? [0.8, 0.86] : [-0.86, -0.8], [['r', fc, [13.6, 17.6], Y(-1.5, -1.42), C.seam],
      ['r', fc, [15.4, 17.6], Y(-1.08, -1.02), [20, 20, 28, 170]],        // water-table line, the lobe of the side plate points forward at 15.4
      ['r', fc, [13.75, 13.9], Y(-1.28, -1.1), [150, 152, 158, 255]], ['r', fc, [14.55, 14.7], Y(-1.2, -1.05), [150, 152, 158, 255]], ['r', fc, [17.4, 17.55], Y(-0.8, -0.65), [150, 152, 158, 255]]], { nograime: true });
    // hinge pin head (octagon in the side view): the barrels pivot on this pin
    const hx = 17.05, hy = y(-0.97), hz = zs > 0 ? [0.86, 0.9] : [-0.9, -0.86];
    g.x('hinge_pin_' + s, 'steel', [hx - 0.17, hx + 0.17], [hy - 0.07, hy + 0.07], hz);
    g.x('hinge_pin_' + s + '_b', 'steel', [hx - 0.07, hx + 0.07], [hy - 0.17, hy + 0.17], hz);
    g.x('hinge_pin_' + s + '_c', 'steel', [hx - 0.12, hx + 0.12], [hy - 0.12, hy + 0.12], hz, ['z', 45, [hx, hy, 8]]);
  }
  g.part('top_lever', [13.1, y(0.0), 0], 'rotates about a VERTICAL axis (Y) at its front end: the spur swings ~70 deg to the right to unlock the barrels');
  g.x('top_lever', 'blued', [12.3, 13.2], [y(-0.1), y(0.09)], 0.14);
  g.x('top_lever_spur', 'blued', [11.85, 12.4], [y(-0.22), y(0.15)], [-0.1, 0.22]);
  g.end();
  // ---- trigger group: plate, ONE trigger, rounded oval guard (twelve wire segments)
  g.b('trigger_plate', 'blued', [11.6, 13.4], Y(-1.75, -1.5), 0.45);
  sl('trigger', 'steel', P(12.25, -1.6), P(12.5, -2.45), 0.12, 0.07);
  { const cx = 12.7, cy = B - 2.15, a = 1.3, b = 0.62, N = 12, pts = [];
    for (let i = 0; i < N; i++) { const t = Math.PI * 2 * i / N; pts.push([cx + a * Math.cos(t), cy + b * Math.sin(t)]); }
    for (let i = 0; i < N; i++) { const p = pts[i], q = pts[(i + 1) % N]; if (p[1] > cy + 0.5 && q[1] > cy + 0.5) continue; sl('guard_' + i, 'steel', p, q, 0.1, 0.06, null, 0.05); } }
  // ---- barrels (the whole group tips about the hinge pin; the forend rides with them). Tapered tubes, tangent at the centre line.
  g.part('barrels', [17.05, y(-0.97), 0], 'rotates about the hinge pin (Z axis): muzzles DOWN ~35 deg, the breech rises out of the frame');
  const TUBE = SAW ? [['', 13.6, 20.5, 0.4], ['_mid', 20.5, SAW_MUZ, 0.39]] : [['', 13.6, 20.5, 0.4], ['_mid', 20.5, 28.0, 0.39], ['_front', 28.0, 35.0, 0.355], ['_tip', 35.0, 38.0, 0.315]];
  for (const [s, zs] of [['r', 1], ['l', -1]]) {
    for (const [n, x0, x1, rad] of TUBE) g.ro('barrel_' + s + n, 'blued', [x0, x1], B, rad, zs * rad);
    g.x('barrel_' + s + '_chamber', 'black', [13.58, 13.6], [B - 0.3, B + 0.3], [zs * BO - 0.3, zs * BO + 0.3]);   // shows when broken open
  }
  if (SAW) {
    // bright sawn steel at the new muzzle, the two bores, the rib and the splinter forend cut down with them; no bead is left
    for (const [s, zs] of [['r', 1], ['l', -1]]) {
      g.ro('barrel_' + s + '_cut', 'steel', [SAW_MUZ, SAW_MUZ + 0.03], B, 0.37, zs * 0.39);
      g.x('barrel_' + s + '_bore', 'black', [SAW_MUZ + 0.02, SAW_MUZ + 0.04], [B - 0.24, B + 0.24], [zs * 0.39 - 0.24, zs * 0.39 + 0.24]);
    }
    g.dx('barrel_rib', 'black', [13.8, SAW_MUZ], [B + 0.25, B + 0.39], 0.14, [['grid', 'up', [14.0, SAW_MUZ - 0.2], [-0.14, 0.14], 0.12, 0.12, 0.06, 0.06, [60, 60, 66, 255]]], { nograime: true, k: 2 });
    g.x('barrel_rib_low', 'blued', [17.6, SAW_MUZ], [B - 0.4, B - 0.25], 0.16);
    g.x('barrel_lump', 'blued', [13.62, 16.9], [y(-0.5), y(-0.3)], 0.5);
    g.d('forend', 'wood', [17.6, 22.3], Y(-0.75, 0.0), 0.85, GR(17), { nograime: true });
    sl('forend_belly', 'wood', P(17.6, -1.31), P(22.3, -0.95), 0.9, 0.6, GR(19));
    g.x('forend_tip', 'wood', [22.1, 22.4], [B - 0.85, B - 0.05], 0.6);
    g.x('forend_catch', 'steel', [20.2, 21.1], [y(-1.22), y(-1.0)], 0.18);
    g.end();
  } else {
  // the rib: a narrow matted strip in the groove between the tubes, its top level with the tube tops at the breech and a hair above them at the muzzle
  g.dx('barrel_rib', 'black', [13.8, 28.0], [B + 0.25, B + 0.39], 0.14, [['grid', 'up', [14.0, 27.8], [-0.14, 0.14], 0.12, 0.12, 0.06, 0.06, [60, 60, 66, 255]]], { nograime: true, k: 2 });
  g.dx('barrel_rib_front', 'black', [28.0, 37.8], [B + 0.25, B + 0.39], 0.12, [['grid', 'up', [28.2, 37.6], [-0.12, 0.12], 0.12, 0.12, 0.06, 0.06, [60, 60, 66, 255]]], { nograime: true, k: 2 });
  g.x('barrel_rib_low', 'blued', [17.6, 28.0], [B - 0.4, B - 0.25], 0.16);
  g.x('barrel_rib_low_front', 'blued', [28.0, 37.7], [B - 0.35, B - 0.25], 0.14);
  g.x('barrel_bead', 'brass', [37.75, 37.95], [B + 0.39, B + 0.55], 0.04);
  g.x('barrel_lump', 'blued', [13.62, 16.9], [y(-0.5), y(-0.3)], 0.5);
  // splinter forend: long and slim, its top at the bore line, the belly slab tapering up to the tip (photo bottom line 4.69 at the frame -> 5.25 at the tip)
  g.d('forend', 'wood', [17.6, 27.4], Y(-0.75, 0.0), 0.85, GR(17), { nograime: true });
  sl('forend_belly', 'wood', P(17.6, -1.31), P(27.4, -0.75), 0.9, 0.6, GR(19));
  g.x('forend_tip', 'wood', [27.2, 27.5], [B - 0.7, B - 0.05], 0.6);
  g.x('forend_catch', 'steel', [24.4, 25.3], [y(-1.02), y(-0.94)], 0.18);
  g.end();
  }
  // hidden helpers: one 2.75 in shell in each chamber (r = right barrel, 2 = left barrel)
  for (const [n, zs] of [['shell_load', 1], ['shell_load2', -1]]) {
    g.part(n, [14.8, B, zs * BO], 'hidden in the ' + (zs > 0 ? 'right' : 'left') + ' chamber; the loading clip slides it into the open breech');
    g.x(n, 'shellred', [13.95, 15.85], [B - 0.15, B + 0.15], [zs * BO - 0.15, zs * BO + 0.15]);     // inside the octagon (union of both slabs)
    g.x(n + '_head', 'brass', [13.7, 13.95], [B - 0.16, B + 0.16], [zs * BO - 0.16, zs * BO + 0.16]);
    g.end();
  }
  if (SAW) {
    const mv = (v) => [r3(v[0] - SAW_DX), v[1], v[2]], MX = SAW_MUZ + 0.04;
    for (const e of g.el) { e.from = mv(e.from); e.to = mv(e.to); if (e.rotationOrigin) e.rotationOrigin = mv(e.rotationOrigin); }
    for (const p of Object.values(g.parts)) p.pivot = mv(p.pivot);
    g.save({ muzzle: mv([MX, B, 8]), eject: mv([13.6, B, 8]), optic: mv([15, y(0.42), 8]), muzzleAttach: mv([MX, B, 8]), underbarrel: mv([20, y(-1.2), 8]), magazine: mv([13.6, B, 8]) },
      { sight: mv([13.0, y(0.6), 8]), grip: 'stock_wrist', handguard: 'forend', notes: 'the Winchester 21 with 12 in barrels and no butt: the same parts and clips, every x is ' + SAW_DX + ' u less' });
    return;
  }
  g.save({ muzzle: [38.0, B, 8], eject: [13.6, B, 8], optic: [15, y(0.42), 8], muzzleAttach: [38.0, B, 8], underbarrel: [22, y(-1.0), 8], magazine: [13.6, B, 8] },
    { sight: [13.0, y(0.6), 8], grip: 'stock_wrist', handguard: 'forend', notes: 'two barrels: muzzle mount point is between them; eject = breech face' });
})();

// =====================================================================================================================================
// Smith & Wesson .357 Magnum (1935, Model 27 from 1957), N-frame, 6 in barrel (offered 3.5-8 3/8 in; Wikipedia "Smith & Wesson Model
// 27"): OAL ~11.3 in = 287 mm = 9.2 u, barrel 6 in = 153 mm = 4.9 u, cylinder 1.73 in dia x 1.67 in = 1.41 x 1.36 u (6 chambers,
// fluted), checkered top rib, ejector rod with a short shroud (front lock), wide target hammer spur, walnut Magna grips.
// Bore 0.5 u above the cylinder axis (chamber circle). The crane hinges on the LEFT: the cylinder + crane swing out to the left.
if (want('sw27')) (() => {
  const { B } = mk(4.5); const g = new G6('sw27'); const AX = 4.0, R = 0.72; // cylinder axis y, cylinder radius (1.73 in dia)
  // frame: top strap over the cylinder window, frame under it, round recoil shield, side plate + hammer hump behind
  g.dx('top_strap', 'blued', [2.75, 5.6], [4.75, 5.0], 0.25, [['r', 'up', [2.75, 5.6], [-0.05, 0.05], C.dk]], { nograime: true });
  g.x('frame_front', 'blued', [4.65, 5.6], [4.2, 5.0], 0.36);
  g.x('frame_front_lower', 'blued', [4.95, 5.6], [3.3, 4.25], 0.3);   // yoke / barrel-lug web ahead of the crane
  g.dx('frame_lower', 'blued', [2.6, 4.95], [2.95, 3.3], 0.4, [['r', 'sn', [3.9, 4.1], [3.05, 3.15], [150, 152, 158, 255]], ['r', 'sn', [3.0, 3.3], [3.1, 3.12], C.seam]], { nograime: true });   // v06p: yoke screw + frame joint line
  g.x('recoil_shield', 'blued', [2.56, 2.93], [AX - 0.68, AX + 0.9], 0.3);
  g.x('recoil_shield_b', 'blued', [2.57, 2.92], [AX - 0.3, AX + 0.3], 0.68);
  g.x('recoil_shield_c', 'blued', [2.58, 2.91], [AX - 0.5, AX + 0.6], 0.5);
  g.dx('side_plate', 'blued', [1.85, 2.6], [2.95, 4.75], 0.38, [['r', 'south', [2.0, 2.5], [3.3, 3.4], C.seam], ['r', 'south', [2.17, 2.27], [3.88, 3.98], [150, 152, 158, 255]]], { nograime: true, k: 4 });
  g.x('frame_hump', 'blued', [1.85, 2.75], [4.75, 4.95], 0.26);
  g.x('rear_sight_base', 'black', [2.75, 3.35], [5.0, 5.16], 0.24);
  g.x('rear_sight_ear_l', 'black', [2.75, 2.92], [5.16, 5.36], [-0.24, -0.06]);
  g.x('rear_sight_ear_r', 'black', [2.75, 2.92], [5.16, 5.36], [0.06, 0.24]);
  g.x('thumb_latch', 'knurl', [2.0, 2.55], [3.95, 4.22], [-0.48, -0.38]);
  g.x('trigger', 'steel', [2.95, 3.2], [2.38, 2.96], 0.17);
  g.x('guard_bottom', 'blued', [2.42, 3.92], [2.1, 2.3], 0.14);
  g.x('guard_front', 'blued', [3.7, 3.92], [2.1, 2.96], 0.14);
  g.x('guard_bow', 'blued', [3.85, 4.1], [2.9, 3.3], 0.14);   // v06p: guard front joins the frame
  // grip: steel grip frame (front/back straps show), walnut Magna panels; raked 20 deg
  // v06p: re-fitted to the photo overlay: pivot (1.83, 3.3) at the top centre, rake 19 deg (was 18), box 1.4 wide x 2.75 tall (was 1.12 x 2.7), so the back strap
  // runs up behind the sideplate and the toe reaches back to x ~0.3 (real butt ~0.13)
  const GRp = ['z', -19, [1.83, 3.3, 8]];
  g.x('grip_frame', 'blued', [1.13, 2.53], [0.85, 3.6], 0.3, GRp);
  g.d('grip_panel_r', 'wood', [1.2, 2.46], [0.8, 3.3], [0.3, 0.56], [...GR(31), ['grid', 'south', [1.36, 2.3], [1.05, 3.05], 0.25, 0.25, 0.125, 0.125, DKW], ['r', 'south', [1.6, 1.8], [2.8, 3.0], [200, 200, 200, 90]]], { rot: GRp, k: 4 });
  g.d('grip_panel_l', 'wood', [1.2, 2.46], [0.8, 3.3], [-0.56, -0.3], [...GR(33), ['grid', 'north', [1.36, 2.3], [1.05, 3.05], 0.25, 0.25, 0.125, 0.125, DKW], ['r', 'north', [1.6, 1.8], [2.8, 3.0], [200, 200, 200, 90]]], { rot: GRp, k: 4 });
  // barrel (6 in), checkered rib, short ejector shroud (front lock), Baughman front sight on a ramp
  // v06p: tapered barrel (N-frame 6 in: ~0.95 in at the frame to ~0.8 in at the muzzle), rib stands a hair proud of it
  g.ro('barrel', 'blued', [5.6, 7.0], B, 0.37);
  g.ro('barrel_front', 'blued', [7.0, 9.2], B, 0.32);
  g.dx('barrel_rib', 'blued', [5.3, 9.05], [B + 0.3, B + 0.46], 0.17, [['grid', 'up', [5.4, 9.0], [-0.17, 0.17], 0.25, 0.25, 0.125, 0.125, C.dk]], { nograime: true, k: 2 });
  g.x('ejector_shroud', 'blued', [5.6, 7.7], [AX - 0.4, B - 0.2], 0.22);   // v06p: underlug from the frame to 7.7 (photo: it runs 2.2 u, bottom ~0.4 under the cylinder axis)
  g.x('front_sight_ramp', 'blued', [8.2, 8.65], [B + 0.46, B + 0.62], 0.07);
  g.x('front_sight', 'blued', [8.6, 9.05], [B + 0.46, B + 0.9], 0.07);
  g.x('front_sight_insert', 'shellred', [9.04, 9.08], [B + 0.62, B + 0.86], 0.05);   // v06p: red Baughman insert (shows from the front)
  // hammer (pivot: hammer pin), wide checkered target spur
  g.part('hammer', [2.2, 3.95, 0], 'rotates about the hammer pin (Z axis): cocking swings the spur back and down ~35 deg');
  g.x('hammer', 'blued', [2.0, 2.45], [4.4, 5.05], 0.14);
  g.dx('hammer_spur', 'blued', [1.45, 2.15], [4.85, 5.15], 0.24, [['grid', 'up', [1.5, 2.1], [-0.24, 0.24], 0.15, 0.15, 0.075, 0.075, C.dk]], { nograime: true, k: 3 });
  g.end();
  // cylinder: three crossed slabs (16-sided section), 3 visible flutes per side, 6 chambers on the front face
  g.part('cylinder', [3.9, AX, 0], 'rotates 60 deg per shot about its own axis (X); swings out to the LEFT with the crane (parent: crane)');
  const FL = [0, 0, 0, 150], HOLE = C.hole;
  // v06p: chamber ring radius 0.5 (the top chamber is in line with the bore at B = AX + 0.5; was 0.43)
  const chambers = (sel) => [[0, 0.5], [0, -0.5], [0.433, 0.25], [0.433, -0.25], [-0.433, 0.25], [-0.433, -0.25]].filter(sel)
    .map(([zc, yc]) => ['r', 'east', [zc - 0.1, zc + 0.1], [AX + yc - 0.1, AX + yc + 0.1], HOLE]);
  g.dx('cylinder', 'blued', [3.1, 4.65], [AX - R, AX + R], R * 0.42, [...chambers(([z]) => z === 0), ['r', 'up', [3.5, 4.4], [-0.05, 0.05], FL], ['r', 'down', [3.5, 4.4], [-0.05, 0.05], FL]], { nograime: true, k: 2 });
  g.dx('cylinder_b', 'blued', [3.12, 4.63], [AX - R * 0.42, AX + R * 0.42], R, [...chambers(([z]) => z !== 0), ['r', 'sn', [3.5, 4.4], [AX - 0.08, AX + 0.08], FL]], { nograime: true, k: 2 });
  g.dx('cylinder_c', 'blued', [3.14, 4.61], [AX - R * 0.71, AX + R * 0.71], R * 0.71, [['r', 'sn', [3.5, 4.4], [AX + 0.32, AX + 0.46], FL], ['r', 'sn', [3.5, 4.4], [AX - 0.46, AX - 0.32], FL]], { nograime: true, k: 2 });
  g.end();
  g.part('crane', [4.8, 3.4, -0.4], 'rotates about the crane axis (X, lower left of the cylinder): cylinder + crane + ejector rod swing out ~85 deg to the LEFT');
  g.x('crane', 'blued', [4.65, 4.95], [3.28, 4.18], [-0.48, 0.24]);
  g.x('crane_tube', 'blued', [4.65, 5.05], [AX - 0.17, AX + 0.17], 0.17);
  g.end();
  g.part('ejector_rod', [5.9, AX, 0], 'slides BACK 1.3 u through the cylinder (the star kicks the cases out); parent: cylinder');
  g.x('ejector_rod', 'steel', [5.05, 6.9], [AX - 0.09, AX + 0.09], 0.09);
  g.end();
  g.part('round_load', [3.9, AX + 0.5, 0], 'hidden at rest in the top chamber; the loading clip drops it in from behind the swung-out cylinder');
  cart(g, 'round_load', 3.14, 1.0, 0.24, AX + 0.5, 0, 0.13, 'lead');
  g.end();
  g.save({ muzzle: [9.2, B, 8], eject: [3.9, AX, 8], optic: [3.9, 5.0, 8], muzzleAttach: [9.2, B, 8], underbarrel: [6.5, AX - 0.25, 8], magazine: [3.9, AX, 8] },
    { sight: [3.7, 5.36, 8], grip: 'grip_frame', notes: 'revolver: eject/magazine mount points = cylinder centre; optic point on the top strap (no optic slot)' });
})();

// =====================================================================================================================================
// Winchester Model 70 (1936, pre-64 Standard), .30-06. Barrel 24 in = 610 mm = 19.5 u (Wikipedia "Winchester Model 70": 20-28 in),
// OAL 44.5 in = 1130 mm = 36.2 u, LOP 13.5 in, receiver 8.75 in, 5-round internal box magazine with hinged floorplate, loaded from
// the top through the action; bolt handle swept low and back; wing safety on the bolt shroud. Sporter walnut stock with checkered
// pistol grip. Receiver bridges flat on top for scope bases: the existing scope attachment (base rail -3.25..+3.25 u around the
// mount point, tube axis 1.5 u above it = opticSightHeight) sits on them, mount point placed so the lifted bolt knob clears ring A.
if (want('model70')) (() => {
  // v06p proportion pass. Variant: Winchester Model 70 with the 24 in sporter barrel (44.5 in = 1131 mm, the pre-64 Standard / Classic Featherweight
  // .300 WSM pattern). Overlay on the Commons photo "Winchester Model 70 Classic Featherweight .300 WSM.jpg" (CC BY 4.0), aligned at the butt:
  // the stock was far too deep (heel -1.4 / toe -5.25 / belly -3.75 against the photo's -0.55 / -3.9 / -2.9), the comb now sits at -0.35 (it was
  // -0.75), the forend was 1.25 u deep and 3 u too long (tip 28.0, photo 24.9; it deepens toward the receiver), the guard and floorplate were
  // 0.5 u too low, and the grip leans more. The rear sight moves to the real sight radius (~15 in).
  const Q = mk(4.75), { B, Y, y } = Q; const g = new G6('model70');
  stock(g, Q, { pad: 'black', heel: -0.55, x1: 9.0, comb: -0.35, toe: -3.9, xb: 7.4, belly: -2.9, ct: 1.25, seed: 5, swivel: 3.2 });
  g.b('butt_spacer', 'woodl', [0.25, 0.4], Y(-3.9, -0.55), 0.75);
  g.d('stock_neck', 'wood', [7.4, 10.6], Y(-2.3, -0.3), 0.5, GR(13));
  g.d('pistol_grip', 'check', [8.2, 9.9], Y(-2.9, -1.0), 0.5, [], { rot: ['z', -26, [9.0, y(-1.0), 8]], nograime: true });
  g.b('grip_cap', 'black', [8.2, 9.9], Y(-3.12, -2.9), 0.5, ['z', -26, [9.0, y(-1.0), 8]]);
  g.d('stock_mid', 'wood', [10.5, 17.5], Y(-1.4, -0.5), 0.6, GR(15));
  g.d('forend', 'wood', [17.5, 24.9], Y(-0.6, 0.1), 0.5, GR(17));
  // belly of the forend: deepest at the receiver (-1.35), rising to -0.78 at the tip, with the checkering panel (fleur-cut in the real one)
  g.d('forend_belly', 'wood', [17.5, 24.9], Y(-0.78, 0.0), 0.5, [...GR(18), ['grid', 'sn', [18.4, 23.8], Y(-0.7, -0.15), 0.5, 0.5, 0.25, 0.25, DKW]], { rot: ['z', 4.4, [24.9, y(-0.78), 8]] });
  g.b('forend_tip', 'black', [24.7, 24.95], Y(-0.8, 0.1), 0.52);          // ebony-style tip cap
  g.x('swivel_front', 'gm', [23.3, 23.65], [y(-1.2), y(-0.8)], 0.1);   // v051-art-pack: dark steel, reaches into the forend belly
  // checkered panels on both sides of the wrist (the photo's fleur-cut panels)
  for (const [s, zr] of [['r', [0.5, 0.53]], ['l', [-0.53, -0.5]]]) g.x('wrist_checker_' + s, 'check', [8.7, 10.3], [y(-1.45), y(-0.55)], zr);
  // receiver: rear bridge, open top (loading/ejection port, the bolt and the top round show), front ring; walls on both sides
  // v051-art-pack2: the rear bridge's back slopes down (receiver_rear_low + receiver_rear_hump, ~39 deg, the real bridge is rounded): at the
  // cheek-weld ADS its square rear face and the square shroud in front of it read as one dark block under the notch
  g.dx('receiver_rear_low', 'blued', [10.5, 10.95], Y(-0.75, 0.1), 0.5, [['r', 'south', [10.5, 10.95], Y(-0.3, 0.1), PORT]], { nograime: true });
  slab(g, 'receiver_rear_hump', 'blued', [10.5, y(0.1)], [11.0, y(0.5)], 0.5, 0.5, RADIUS_HI);
  g.dx('receiver_rear', 'blued', [10.95, 12.5], Y(-0.75, 0.5), 0.5, [['r', 'south', [10.95, 11.2], Y(-0.3, 0.3), PORT], ['r', 'up', [11.0, 12.4], [-0.3, 0.3], [255, 255, 255, 20]]], { nograime: true });
  g.b('receiver_l', 'blued', [12.5, 15.75], Y(-0.75, 0.25), [-0.5, -0.25]);
  g.b('receiver_r', 'blued', [12.5, 15.75], Y(-0.75, -0.25), [0.25, 0.5]);
  g.d('receiver_ring', 'blued', [15.75, 17.5], Y(-0.75, 0.5), 0.5, [['r', 'sn', [16.6, 16.8], Y(-0.6, 0.4), C.seam]], { nograime: true });
  g.b('receiver_tang', 'blued', [9.5, 10.5], Y(-0.5, -0.25), 0.25);
  // v051-art-pack: the small steel parts in dark steel (the light-grey squares stood in the sight line at ADS and read as cubes at the hip)
  g.x('bolt_stop', 'gm', [12.0, 12.7], [y(-0.1), y(0.2)], [-0.54, -0.5]);       // left-rear bolt stop
  g.x('receiver_rear_screw', 'gm', [11.6, 11.9], [y(0.05), y(0.3)], [0.5, 0.53]);
  g.x('mag_follower', 'parkd', [12.55, 15.7], [y(-0.75), y(-0.55)], 0.24);
  cart(g, 'mag_round', 12.65, 2.0, 0.65, y(-0.38), 0.07, 0.17);    // top round of the magazine (visible when the bolt is back)
  g.b('floorplate', 'blued', [12.5, 15.75], Y(-1.1, -0.85), 0.4);   // v051-art-pack: blued bottom metal (was light grey)
  g.x('guard_bottom', 'blued', [10.2, 12.0], [y(-2.2), y(-2.0)], 0.15);
  g.x('guard_rear', 'blued', [10.2, 10.45], [y(-2.2), y(-0.9)], 0.15);
  g.x('guard_front', 'blued', [11.8, 12.05], [y(-2.2), y(-0.9)], 0.15);
  g.x('guard_release', 'gm', [12.0, 12.4], [y(-1.12), y(-0.9)], 0.18);        // floorplate release button in front of the guard
  g.x('trigger', 'gm', [11.0, 11.25], [y(-1.95), y(-0.9)], 0.12);
  // bolt: body + shroud + handle; lifts 90 deg about the BORE axis (X), then slides back 3.4 u. Handle at rest swept 32 deg down.
  g.part('bolt', [11.0, B, 0], 'rotates about the bore axis (X) ~90 deg (handle up), then slides straight back 3.4 u; shroud and safety do not rotate on the real gun');
  // v051-art-pack: the bolt body, shroud, cocking piece and safety blued: at ADS they sit just under the
  // sight line, where the light-grey steel read as two grey squares; the knob was a light cube at the hip
  g.ro('bolt_body', 'blued', [10.0, 15.73], B, 0.27);
  g.x('bolt_shroud', 'blued', [9.3, 10.05], [B - 0.3, B + 0.3], 0.19);   // v051-art-pack2: rounded (two crossed boxes), was a square block from behind
  g.x('bolt_shroud_b', 'blued', [9.32, 10.03], [B - 0.19, B + 0.19], 0.3);
  g.x('bolt_body_cocking', 'blued', [9.05, 9.35], [B - 0.12, B + 0.12], 0.12);     // cocking piece sticking out of the shroud
  g.x('bolt_safety', 'blued', [9.4, 9.8], [B + 0.3, B + 0.46], [-0.05, 0.25]);
  const HR = ['x', 32, [11.0, B, 8]];   // static droop of the handle about the bore axis (rotationX > 0 turns +Z down)
  g.x('bolt_stem', 'gm', [10.65, 11.1], [B - 0.11, B + 0.11], [0.25, 1.95], HR);
  g.x('bolt_knob', 'gm', [10.25, 11.15], [B - 0.27, B + 0.27], [1.6, 2.25], HR);
  g.end();
  // barrel: 1.1 in breech, sporter taper to 0.6 in
  g.ro('barrel', 'blued', [17.5, 21.5], B, 0.45);
  g.ro('barrel_mid', 'blued', [21.5, 28.5], B, 0.37);
  g.ro('barrel_front', 'blued', [28.5, 36.2], B, 0.31);
  g.x('rear_sight_base', 'blued', [20.0, 21.3], [y(0.35), y(0.5)], 0.2);
  buckhornSight(g, 'rear_sight', 'black', [20.5, 20.65], y(0.45), y(0.75), { depth: 0.11 });   // v051-art-pack: semi-buckhorn, wide U notch, diamond
  g.x('front_sight_ramp', 'blued', [34.9, 35.9], [y(0.28), y(0.5)], 0.14);
  beadSight(g, 'front_sight', [35.35, 35.55], y(0.45), y(0.75));   // v051-art-pack: post + brass bead; the open hood floated 0.1 u off the bead and stood in the notch
  g.part('round_load', [13.9, y(-1.2), 0], 'hidden at rest inside the stock under the magazine; the loading clip presses it down through the open top');
  cart(g, 'round_load', 12.65, 2.0, 0.65, y(-1.2), 0, 0.15);
  g.end();
  g.save({ muzzle: [36.2, B, 8], eject: [13.5, y(0.2), 8.6], optic: [14.5, y(0.5), 8], muzzleAttach: [36.2, B, 8], underbarrel: [22, y(-1.2), 8], magazine: [14, y(-1.1), 8] },
    { sight: [14.5, y(0.75), 8], grip: 'pistol_grip', handguard: 'forend', notes: 'takes the existing scope attachment on the optic mount point (bridges flat at y(0.5)); bolt handle lifted 90 deg clears the scope ring' });
})();

// =====================================================================================================================================
// Thompson M1928A1 (1928/1938), .45 ACP. OAL 33.7 in = 860 mm = 27.5 u with compensator, barrel 10.52 in = 267 mm = 8.55 u (12 in with
// the Cutts compensator; Wikipedia "Thompson submachine gun" infobox), 20-round stick magazine (~7 in long, ~4.3 in below the frame),
// finned barrel (~4.5 in of fins), Cutts compensator, vertical walnut fore grip, actuator (cocking) knob on TOP, detachable buttstock.
// Fires from an open bolt: the knob is FORWARD here (bolt closed, as shown on an unloaded gun); cocking pulls it back 3.6 u.
if (want('thompson')) (() => {
  const Q = mk(6.0), { B, Y, y } = Q; const g = new G6('thompson');
  // v06p: fitted to a museum side photo (overlay, true scale): the bore sits just under the receiver top (receiver y -1.15..+0.1 about
  // the bore), the receiver reaches back to x 6.9, the stock hangs far below the bore line (heel -2.85, toe -5.85), grip, trigger and
  // magazine well are ~1.8 u further forward than the first model had them.
  stock(g, Q, { pad: 'blued', heel: -2.85, x1: 7.3, comb: -1.15, toe: -5.85, xb: 9.0, belly: -2.2, ct: 1.35, w: 0.6, seed: 3, wood: 'woodg', swivel: 3.2 });
  g.b('stock_mount', 'blued', [6.9, 7.5], Y(-1.6, 0.1), 0.55);
  g.d('receiver', 'blued', [6.9, 17.4], Y(-1.15, 0.1), 0.5, [['r', 'south', [12.8, 15.2], Y(-0.85, -0.2), PORT], ['r', 'south', [13.4, 14.5], Y(-0.7, -0.4), BOLT],
    ['r', 'up', [10.5, 15.8], [-0.1, 0.1], PORT], ['r', 'sn', [16.6, 16.8], Y(-1.15, 0.1), C.seam], ['r', 'north', [8.6, 9.0], Y(-0.5, -0.1), SCREW]]);
  g.d('frame', 'blued', [9.6, 14.9], Y(-1.95, -1.15), 0.5, [['r', 'sn', [9.6, 14.9], Y(-1.3, -1.15), C.seam], ['r', 'north', [12.0, 12.3], Y(-1.8, -1.4), SCREW]]);
  g.b('pistol_grip', 'woodg', [11.0, 12.85], Y(-4.85, -1.15), 0.45, ['z', -20, [11.9, y(-1.15), 8]]);
  g.x('swivel_frame', 'steel', [9.8, 10.25], [y(-2.25), y(-1.95)], 0.1);   // rear sling swivel under the frame heel
  g.x('trigger', 'steel', [13.2, 13.45], [y(-2.5), y(-1.9)], 0.12);
  g.x('guard_bottom', 'blued', [12.0, 14.9], [y(-2.75), y(-2.52)], 0.16);
  g.x('guard_front', 'blued', [14.67, 14.9], [y(-2.75), y(-1.9)], 0.16);
  g.x('selector_L', 'steel', [10.8, 11.5], [y(-1.05), y(-0.8)], [-0.65, -0.5]);
  g.x('safety_L', 'steel', [12.6, 13.3], [y(-1.05), y(-0.8)], [-0.65, -0.5]);
  g.x('mag_catch', 'steel', [14.45, 14.7], [y(-1.85), y(-1.3)], [0.4, 0.6]);
  g.b('magwell', 'blued', [14.0, 15.7], Y(-1.85, -1.15), 0.5);
  g.part('mag', [14.8, y(-3.0), 0], 'slides straight DOWN out of the frame (side-mounted guides, no tilt)');
  g.dx('mag', 'blued', [14.2, 15.4], [y(-5.3), y(-1.3)], 0.39, [['grid', 'sn', [14.3, 15.3], Y(-4.95, -2.0), 1.0, 0.5, 0.35, 0.12, C.seam], ['r', 'sn', [14.2, 14.3], Y(-5.3, -1.6), SCREW]], { nograime: true, k: 4 });
  g.x('mag_rib', 'blued', [15.4, 15.5], [y(-5.2), y(-1.5)], 0.07);   // the stick's front stiffening rib; 20-rd stick is ~5.7 in long
  g.x('mag_base', 'steel', [14.15, 15.45], [y(-5.45), y(-5.3)], 0.42);
  g.end();
  g.part('charging_handle', [14.1, y(0.4), 0], 'slides straight BACK 3.6 u along the top slot (cocks the open bolt)');
  // v051-art-pack: the stem stands in the top slot (the 0.25 grid put the receiver top at +0.0, so the stem floated 0.1 u over it) and the
  // knob is blued, not a light-grey cube
  g.x('charging_handle', 'blued', [13.8, 14.4], [y(-0.1), y(0.3)], 0.12);
  g.x('charging_handle_knob', 'gm', [13.75, 14.45], [y(0.28), y(0.72)], 0.22);
  g.end();
  // rear sight: long low base on the receiver rear, upright peep leaf (Lyman-pattern aperture)
  g.b('rear_sight_base', 'blued', [6.9, 8.7], Y(0.1, 0.45), 0.5);
  g.x('rear_sight_ear_r', 'blued', [7.05, 7.85], [y(0.45), y(1.0)], [0.25, 0.42]);
  g.x('rear_sight_ear_l', 'blued', [7.05, 7.85], [y(0.45), y(1.0)], [-0.42, -0.25]);
  peepSight(g, 'rear_sight_leaf', 'black', [7.3, 7.5], y(0.45), y(1.2), 0.2, y(0.95), 0.1);   // aperture on the sight line (+0.95 about the bore)
  // finned barrel, fore grip clamp, Cutts compensator
  g.ro('barrel_nut', 'blued', [17.4, 17.9], B, 0.56);   // v06p: barrel nut / fin root at the receiver face
  g.ro('barrel', 'blued', [17.4, 25.1], B, 0.29);
  let i = 0; for (let x = 17.55; x < 22.0; x += 0.38, i++) { if (x > 19.2 && x < 20.8) continue; g.ro('barrel_fin' + i, 'blued', [x, x + 0.18], B, 0.42); }
  g.x('grip_front_clamp', 'blued', [19.3, 20.9], [y(-0.65), y(0.42)], 0.4);
  g.d('grip_front', 'woodg', [19.4, 20.95], Y(-3.5, -0.5), 0.45, [['grid', 'south', [19.4, 19.7], Y(-3.2, -1.0), 1, 0.55, 0.25, 0.2, DKW], ['grid', 'north', [19.4, 19.7], Y(-3.2, -1.0), 1, 0.55, 0.25, 0.2, DKW]], { rot: ['z', 4, [20.1, y(-0.5), 8]] });
  // v06g-poses: the blade reaches the sight line (y 1.45 = 7.45; the receiver top and the cocking knob are at 7.0 / 7.38, so the line
  // of sight cannot be lower): the old 0.85 blade sat 0.6 u under the aperture and the ADS showed no front sight
  g.x('front_sight_base', 'blued', [24.45, 24.95], [y(0.2), y(0.5)], 0.15);
  g.x('front_sight', 'blued', [24.55, 24.85], [y(0.29), y(0.95)], 0.07);
  g.dx('compensator', 'blued', [25.1, 27.5], [y(-0.47), y(0.47)], 0.47, [['grid', 'up', [25.5, 27.2], [-0.25, 0.25], 0.4, 1, 0.2, 0.5, C.hole], ['r', 'east', [-0.18, 0.18], Y(-0.18, 0.18), C.hole]], { nograime: true, k: 2 });
  g.x('compensator_ring', 'blued', [25.05, 25.35], [y(-0.52), y(0.52)], 0.52);
  g.save({ muzzle: [27.5, B, 8], eject: [14.2, y(-0.5), 8.55], optic: [12.0, y(0.1), 8], muzzleAttach: [27.5, B, 8], underbarrel: [20.1, y(-0.65), 8], magazine: [14.8, y(-5.3), 8] },
    { sight: [13.0, y(0.95), 8], grip: 'pistol_grip', handguard: 'grip_front', notes: 'left hand: vertical grip_front (derive-anchors S.vgripL); underbarrel mount at the grip clamp (the fore grip IS the underbarrel item)' });
})();

// =====================================================================================================================================
// M1 Garand (1936), .30-06. OAL 43.6 in = 1107 mm = 35.4 u, barrel 24 in = 610 mm = 19.5 u (Wikipedia "M1 Garand"), 8-round en-bloc
// clip (2.25 x 0.72 in, rounds 3.34 in = 2.71 u), receiver ~9.2 in, op rod with its handle on the right, gas cylinder + front sight
// at the muzzle, rear aperture sight with windage/elevation knobs on the receiver heel, wooden rear and front handguards over the
// barrel, one-piece walnut stock to the lower band. Clip visible in the open receiver top behind the bolt.
if (want('garand')) (() => {
  const Q = mk(5.5), { B, Y, y } = Q; const g = new G6('garand');
  stock(g, Q, { pad: 'parkd', heel: -1.0, x1: 9.0, comb: -0.5, toe: -5.0, xb: 8.4, belly: -3.25, ct: 1.75, seed: 3, swivel: 2.9 });
  g.d('stock_wrist', 'woodg', [8.4, 10.5], Y(-2.25, -0.5), 0.5, GR(11));
  g.b('stock_grip', 'woodg', [8.6, 10.0], Y(-3.0, -2.0), 0.5, ['z', -10, [9.3, y(-2.0), 8]]);
  g.d('stock_mid', 'woodg', [10.5, 17.5], Y(-1.75, -0.5), 0.6, GR(13));
  g.d('forend', 'woodg', [17.5, 24.25], Y(-1.5, -0.4), 0.55, [...GR(15), ['r', 'sn', [17.5, 24.25], Y(-1.5, -1.4), C.seam]]);
  // receiver
  g.d('receiver_heel', 'parkd', [10.0, 11.4], Y(-0.75, 0.5), 0.5, [['r', 'sn', [10.0, 11.4], Y(-0.75, -0.65), C.seam]], { nograime: true });
  g.d('receiver_l', 'parkd', [11.4, 16.4], Y(-0.75, 0.5), [-0.5, -0.25], [['r', 'north', [11.4, 16.4], Y(0.44, 0.5), [255, 255, 255, 40]], ['r', 'north', [12.0, 12.6], Y(-0.6, -0.35), C.dk]], { nograime: true, k: 4 });
  g.d('receiver_r', 'parkd', [11.4, 16.4], Y(-0.75, 0.5), [0.25, 0.5], [['r', 'south', [11.4, 16.4], Y(0.44, 0.5), [255, 255, 255, 40]]], { nograime: true, k: 4 });
  g.ro('receiver_ring', 'parkd', [16.4, 17.6], B, 0.55);   // v06p: receiver face at 17.6 (was 18.3; real receiver ~9.6 in)
  g.x('receiver_latch', 'parkd', [11.5, 12.1], [y(-0.6), y(-0.3)], [-0.62, -0.5]);
  g.b('trigger_housing', 'parkd', [10.25, 14.75], Y(-1.25, -0.75), 0.5);
  g.x('guard_bottom', 'parkd', [10.6, 12.8], [y(-2.65), y(-2.4)], 0.2);   // v06p: the real guard bow is ~0.5 u deeper
  g.x('guard_front', 'parkd', [12.55, 12.8], [y(-2.65), y(-1.75)], 0.2);
  g.x('guard_rear', 'parkd', [10.6, 10.85], [y(-2.65), y(-1.75)], 0.2);
  g.x('safety', 'parkd', [12.55, 12.95], [y(-1.75), y(-1.45)], 0.12);
  g.x('trigger', 'steel', [11.4, 11.65], [y(-2.45), y(-1.6)], 0.12);
  // rear aperture sight with knobs
  g.b('rear_sight_base', 'parkd', [11.0, 12.0], Y(0.5, 0.75), 0.5);   // v06p: the real aperture sits ~1.4 u further forward (overlay)
  g.x('rear_sight_ear_r', 'parkd', [11.15, 11.95], [y(0.75), y(1.35)], [0.27, 0.45]);
  g.x('rear_sight_ear_l', 'parkd', [11.15, 11.95], [y(0.75), y(1.35)], [-0.45, -0.27]);
  peepSight(g, 'rear_sight_aperture', 'parkd', [11.45, 11.6], y(0.75), y(1.3), 0.25, y(1.05), 0.17);   // v06g-poses: real hole, centred on the front post top
  // v06p-hands-b: hole radius 0.1 -> 0.17 (0.34 u = 10.6 mm across; the real one is 1.5 mm, but it is seen blurred and much larger at
  // 3 in from the eye). With 0.2 u the ADS picture was a dark block with a pinhole; now it reads like the M4A1 aperture (ring, post inside).
  // v051-art-pack: windage (right) and elevation (left) knobs turn about the gun's Z axis: round discs on the sides of the sight base. They
  // were octagons along the BORE (x 11.2..11.9), so at ADS their cross-sections stood either side of the aperture as two big "+" crosses.
  discZ(g, 'rear_sight_knob_r', 'knurl', 11.55, y(0.85), 0.22, [0.45, 0.66]);
  discZ(g, 'rear_sight_knob_l', 'knurl', 11.55, y(0.85), 0.22, [-0.66, -0.45]);
  // bolt (closed) and op rod (handle on the right), both slide back 3.3 u together
  g.part('bolt', [15.0, B, 0], 'slides straight back 3.3 u with the op rod (the en-bloc clip and the top round show behind/under it)');
  g.dx('bolt', 'steel', [13.62, 16.38], [y(-0.25), y(0.42)], 0.24, [['r', 'up', [13.7, 16.3], [-0.05, 0.05], C.seam], ['r', 'west', [-0.12, 0.12], [y(-0.1), y(0.2)], C.dk]], { nograime: true });
  g.x('bolt_roller', 'steel', [14.6, 15.0], [y(0.2), y(0.45)], [0.24, 0.42]);
  g.end();
  g.part('op_rod', [16.0, y(0.0), 0.8], 'slides straight back 3.3 u (the handle on the right is what the hand pulls)');
  g.x('op_rod_handle', 'parkd', [15.5, 16.6], [y(-0.32), y(0.28)], [0.5, 1.05]);
  g.x('op_rod_hump', 'parkd', [15.6, 16.45], [y(0.28), y(0.48)], [0.75, 1.05]);
  g.x('op_rod_bend', 'parkd', [16.6, 18.4], [y(-0.42), y(-0.15)], [0.45, 0.72]);
  g.x('op_rod', 'parkd', [18.4, 31.0], [y(-0.45), y(-0.2)], [0.32, 0.56]);
  g.end();
  // en-bloc clip with 8 rounds (staggered columns), seated in the magazine well behind the bolt
  g.part('clip', [12.9, y(-0.6), 0], 'clip + rounds: the insert clip pushes it DOWN into the well; after the last shot the empty clip (clip_l/_r/_base only) flies UP and out');
  g.x('clip_l', 'park', [11.6, 14.1], [y(-1.45), y(0.08)], [-0.24, -0.2]);
  g.x('clip_r', 'park', [11.6, 14.1], [y(-1.45), y(0.08)], [0.2, 0.24]);
  g.x('clip_base', 'park', [11.6, 11.75], [y(-1.45), y(0.0)], [-0.2, 0.2]);
  for (let k = 0; k < 8; k++) cart(g, 'clip_round' + k, 11.75, 2.0, 0.68, y(-0.12) - k * 0.17, k % 2 ? -0.07 : 0.07, 0.13);
  g.end();
  // handguards, lower band, barrel, gas cylinder + front sight
  g.b('handguard_ferrule', 'parkd', [17.6, 17.95], Y(-0.25, 0.55), 0.5);
  g.d('handguard_rear', 'woodg', [17.95, 24.0], Y(-0.15, 0.6), 0.5, [...GR(19), ['r', 'sn', [17.95, 24.0], Y(-0.15, -0.05), C.seam]]);
  g.b('lower_band', 'parkd', [24.0, 24.5], Y(-1.5, 0.65), 0.55);
  g.x('swivel_front', 'steel', [24.05, 24.45], [y(-1.85), y(-1.5)], 0.1);
  g.d('handguard_front', 'woodg', [24.5, 30.25], Y(-0.85, 0.5), 0.52, GR(23));   // v06p: the real front handguard is ~1.35 u deep (overlay)
  g.ro('barrel', 'parkd', [17.6, 35.4], B, 0.34);
  g.ro('gas_cylinder', 'parkd', [30.4, 33.6], y(-0.125), 0.62);   // v06p: round cylinder (was a box); the front handguard cap and a seam ring close the joint
  g.b('handguard_front_cap', 'parkd', [30.2, 30.5], Y(-0.2, 0.6), 0.52);
  g.b('handguard_clip_band', 'parkd', [27.4, 27.75], Y(-0.2, 0.62), 0.52);   // v06p: handguard retaining band
  g.x('bayonet_lug', 'parkd', [31.0, 31.8], [y(-1.0), y(-0.75)], 0.13);
  g.x('front_sight_ear_r', 'parkd', [33.6, 34.3], [y(0.3), y(1.1)], [0.2, 0.36]);   // v06p: the sight stands on the gas-lock end (x ~34), not 1 u behind it
  g.x('front_sight_ear_l', 'parkd', [33.6, 34.3], [y(0.3), y(1.1)], [-0.36, -0.2]);
  g.x('front_sight', 'parkd', [33.85, 34.05], [y(0.3), y(1.05)], 0.07);
  g.ro('gas_lock', 'parkd', [33.6, 34.0], y(-0.1), 0.42);
  g.save({ muzzle: [35.4, B, 8], eject: [14.5, y(0.5), 8.3], optic: [13.5, y(0.5), 8], muzzleAttach: [35.4, B, 8], underbarrel: [21, y(-1.5), 8], magazine: [12.9, y(-0.6), 8] },
    { sight: [13.0, y(1.05), 8], grip: 'stock_wrist', handguard: 'forend', notes: 'eject = top (the Garand throws cases up and right); magazine = en-bloc clip centre' });
})();

// =====================================================================================================================================
// Browning Automatic Rifle M1918 (v06p: original 1918 pattern, plain muzzle: no A2 flash hider or bipod, to match the item name), .30-06. OAL 47 in = 1194 mm = 38.2 u, barrel 24 in = 610 mm = 19.5 u
// (Wikipedia "M1918 Browning Automatic Rifle": M1918 1194 mm, A2 1215 mm), 20-round box magazine FORWARD of the trigger guard
// (~3.6 x 1.1 in, ~3 in below the receiver), long receiver (~13 in), charging handle on the LEFT, gas cylinder under the barrel in a
// wooden forearm, straight-wrist walnut buttstock, leaf rear sight on the receiver. v052-heavy: an M1918A1-pattern bipod, legs folded forward.
if (want('bar')) (() => {
  const Q = mk(6.0), { B, Y, y } = Q; const g = new G6('bar');
  stock(g, Q, { pad: 'parkd', heel: -0.75, x1: 10.0, comb: -0.25, toe: -4.5, xb: 9.5, belly: -2.25, ct: 1.75, seed: 2, swivel: 3.0 });
  g.d('stock_wrist', 'woodg', [9.0, 10.5], Y(-2.0, -0.25), 0.6, GR(9));
  g.d('receiver', 'parkd', [10.5, 19.6], Y(-1.25, 0.6), 0.6, [['r', 'south', [15.0, 18.0], Y(-0.35, 0.3), PORT], ['r', 'south', [15.6, 17.4], Y(-0.2, 0.1), BOLT],
    ['r', 'north', [12.2, 17.6], Y(-0.5, -0.3), PORT], ['r', 'sn', [10.5, 21.0], Y(-1.25, -1.15), C.seam], ['r', 'sn', [18.4, 18.6], Y(-1.25, 0.6), C.seam], ['r', 'sn', [11.2, 11.4], Y(-0.9, 0.4), C.seam]]);
  g.b('trigger_housing', 'parkd', [10.6, 13.0], Y(-1.75, -1.25), 0.45);
  g.x('guard_bottom', 'parkd', [10.8, 12.8], [y(-2.4), y(-2.15)], 0.2);
  g.x('guard_front', 'parkd', [12.55, 12.8], [y(-2.4), y(-1.75)], 0.2);
  g.x('guard_rear', 'parkd', [10.8, 11.05], [y(-2.4), y(-1.75)], 0.2);
  g.x('trigger', 'steel', [12.0, 12.25], [y(-2.15), y(-1.55)], 0.12);
  g.x('selector_L', 'steel', [11.0, 11.7], [y(-0.85), y(-0.5)], [-0.62, -0.48]);
  g.x('mag_release', 'parkd', [12.95, 13.35], [y(-1.75), y(-1.15)], 0.15);   // v051-art-pack: joined to the trigger housing / receiver (floated 0.15 u, light grey)
  g.part('mag', [15.4, y(-2.5), 0], 'slides straight DOWN out of the receiver');   // v06p: mag 0.7 u further forward, 2.95 u long, reaches -5.0 (overlay)
  g.d('mag', 'parkd', [13.95, 16.9], Y(-5.0, -1.0), 0.45, [['grid', 'sn', [14.2, 16.65], Y(-4.6, -1.5), 0.75, 1.0, 0.25, 0.75, C.seam], ['r', 'sn', [13.95, 16.9], Y(-1.5, -1.25), SCREW]], { nograime: true });
  g.b('mag_base', 'parkd', [13.7, 17.15], Y(-5.25, -5.0), 0.5);
  g.end();
  g.part('charging_handle', [16.9, y(-0.4), -0.8], 'slides straight BACK 4.4 u along the slot on the LEFT of the receiver');
  g.x('charging_handle', 'parkd', [16.45, 17.35], [y(-0.55), y(-0.25)], [-0.95, -0.48]);
  g.x('charging_handle_knob', 'steel', [16.55, 17.25], [y(-0.7), y(-0.1)], [-1.25, -0.9]);
  g.end();
  // leaf rear sight on the receiver heel
  g.b('rear_sight_base', 'parkd', [10.5, 11.5], Y(0.6, 0.75), 0.5);
  g.x('rear_sight_ear_r', 'parkd', [10.6, 11.4], [y(0.75), y(1.25)], [0.27, 0.45]);
  g.x('rear_sight_ear_l', 'parkd', [10.6, 11.4], [y(0.75), y(1.25)], [-0.45, -0.27]);
  peepSight(g, 'rear_sight_leaf', 'parkd', [10.85, 11.05], y(0.75), y(1.45), 0.25, y(0.95), 0.15);   // v06g-poses: real hole, centred on the front post top
  // v06p-hands-b: hole radius 0.1 -> 0.15 (the bottom bar keeps 0.05 u): same reason as the Garand aperture
  // forearm over the gas cylinder, barrel on top, gas block, front sight, flash hider
  g.d('forend', 'woodg', [18.6, 25.4], Y(-2.1, -0.15), 0.55, [...GR(13), ['grid', 'sn', [21.5, 27.0], Y(-1.25, -0.4), 0.5, 3, 0.25, 3, DKW]]);
  g.b('forend_ferrule', 'parkd', [25.4, 25.65], Y(-2.0, -0.1), 0.5);
  g.ro('gas_cylinder', 'parkd', [25.65, 31.6], y(-0.78), 0.27);
  g.ro('barrel_collar', 'parkd', [19.6, 20.15], B, 0.52);   // v06p: barrel collar at the receiver face
  g.ro('barrel', 'parkd', [19.6, 38.2], B, 0.37);
  g.ro('muzzle_ring', 'parkd', [37.7, 38.2], B, 0.43);   // v06p: plain crowned muzzle (M1918 has no flash hider)
  g.b('receiver_top_cover', 'parkd', [11.6, 19.4], Y(0.6, 0.75), 0.32);   // v06p: raised receiver top cover
  g.d('gas_block', 'parkd', [31.4, 32.4], Y(-1.15, 0.45), 0.45, [['r', 'sn', [31.6, 32.2], Y(-0.95, -0.65), SCREW]], { nograime: true });   // v051-art-pack: dark marks (SCREW) instead of C.lt light-grey rectangles (also on the Thompson receiver, frame and magazine and the BAR magazine)
  g.x('swivel_front', 'parkd', [24.8, 25.2], [y(-2.4), y(-1.95)], 0.1);   // v051-art-pack: reaches into the forearm (floated 0.1 u), dark
  g.x('front_sight_ear_r', 'parkd', [34.4, 35.0], [y(0.35), y(1.0)], [0.2, 0.34]);
  g.x('front_sight_ear_l', 'parkd', [34.4, 35.0], [y(0.35), y(1.0)], [-0.34, -0.2]);
  g.x('front_sight', 'parkd', [34.6, 34.8], [y(0.35), y(0.95)], 0.07);
  g.x('front_sight_base', 'parkd', [34.3, 35.1], [y(0.25), y(0.4)], 0.36);
  // v052-heavy: light bipod of the M1918A1 pattern (1937; the closest fit to the 1918 receiver and its plain muzzle, the A2 carried
  // its bipod at the flash hider): a clamp ring on the gas cylinder at the front of the forearm, a yoke under it and two spiked legs
  // that fold FORWARD along the gas cylinder (legs 10.2 u = 32 cm; real 12-13 in). Parts bipodL / bipodR turn about the yoke pins
  // (x 26.0, y(-1.32)) when the bipod is set up (viewmodel.json bipodParts, tools/datagen/gen-v052-heavy.js).
  g.ro('bipod_clamp', 'parkd', [25.75, 26.3], y(-0.78), 0.36);
  g.x('bipod_yoke', 'parkd', [25.8, 26.25], [y(-1.5), y(-1.1)], 0.52);
  g.x('bipod_leg_r', 'parkd', [25.9, 35.3], [y(-1.42), y(-1.22)], [0.3, 0.46]);
  g.x('bipod_leg_l', 'parkd', [25.9, 35.3], [y(-1.42), y(-1.22)], [-0.46, -0.3]);
  g.x('bipod_foot_r', 'steel', [35.3, 36.1], [y(-1.38), y(-1.26)], [0.33, 0.43]);
  g.x('bipod_foot_l', 'steel', [35.3, 36.1], [y(-1.38), y(-1.26)], [-0.43, -0.33]);
  g.save({ muzzle: [38.2, B, 8], eject: [16.5, y(0.0), 8.65], optic: [15.5, y(0.6), 8], muzzleAttach: [38.2, B, 8], underbarrel: [24, y(-1.4), 8], magazine: [15.45, y(-5.25), 8] },
    { sight: [13.5, y(0.95), 8], grip: 'stock_wrist', handguard: 'forend', notes: 'charging handle on the LEFT (left hand hooks it: S.hookL side -1)' });
})();

// LEWIS-BLOCK-START
// =====================================================================================================================================
// Lewis gun (v0.52). Lewis automatic machine gun Mk I (British, 1915, .303 British; 0.520.0-pre.1 / pre.2 called it the U.S. Model 1917 in
// .30-06, which differs only in its markings, sight graduation and bolt / feed details, none of them visible at 1 u = 31 mm: the shape was
// traced from a Mk I photo from the start, so v052-303 changed no geometry):
// OAL 50.5 in = 1283 mm = 41.06 u, barrel 26.25 in = 667 mm (inside the radiator casing), 47-round pan magazine on TOP (8.3 in = 212 mm
// across, 1.4 in deep; it turns one round per shot), aluminium radiator in a steel casing 3.2 in across that necks down to a 2.7 in
// front casing (the mouth draws cooling air over the fins), clock-type return spring in the round casing under the receiver, cocking
// handle on the LEFT here (it fits either side), tangent leaf rear sight raised, blade front sight on the casing band, wooden butt and
// pistol grip, field-mount bipod folded back under the casing. Proportions: photo overlay, see docs/reports/v052-lewis.md.
/** true octagon along X: four slabs (two square to the axes, two turned 45 deg about X), ends staggered 0.01 u. o.paint(kind 'ud' | 'sn',
 *  x, y, z) returns painter ops for that slab's two outer faces; o.st = end stagger step. */
function octX(g, name, tex, x, cy, r, o = {}) {
  const w = r3(r * 0.4142), cz = o.cz || 0, org = [x[0], cy, 8 + cz], st = o.st === undefined ? 0.01 : o.st;
  const mkd = (n, i, yy, zz, rot, kind) => {
    const xx = [x[0] + st * i, x[1] - st * i];
    if (o.paint) g.dx(n, tex, xx, yy, zz, o.paint(kind, xx, yy, zz), { rot, nograime: true, k: o.k || 1 }); else g.x(n, tex, xx, yy, zz, rot);
  };
  mkd(name, 0, [cy - r, cy + r], [cz - w, cz + w], null, 'ud');
  mkd(name + '_b', 1, [cy - w, cy + w], [cz - r, cz + r], null, 'sn');
  mkd(name + '_c', 2, [cy - r, cy + r], [cz - w, cz + w], ['x', 45, org], 'ud');
  mkd(name + '_d', 3, [cy - w, cy + w], [cz - r, cz + r], ['x', 45, org], 'sn');
}
/** painter for octX: dark rings at [x0, x1] and an optional sheen line along the middle of every flat */
const tubePaint = (rings, hi) => (kind, xx, yy, zz) => {
  const ops = [], F = kind === 'ud' ? ['up', 'down'] : ['south', 'north'], Bn = kind === 'ud' ? zz : yy, m = (Bn[0] + Bn[1]) / 2;
  for (const f of F) { if (hi) ops.push(['sh', f, xx, [m - 0.14, m + 0.14], hi]); for (const [a, b, col] of rings) ops.push(['r', f, [a, b], Bn, col]); }
  return ops;
};
/** true octagon disc whose axis is the gun's Z (a side drum): four slabs turned 0 / 45 / 90 / 135 deg about Z, z faces staggered */
function discZ8(g, name, tex, cx, cy, r, z) {
  const w = r3(r * 0.4142);
  for (let i = 0; i < 4; i++) g.x(name + (i ? '_' + 'bcd'[i - 1] : ''), tex, [cx - r, cx + r], [cy - w, cy + w], [z[0] - 0.01 * i, z[1] + 0.01 * i], i ? ['z', 45 * i, [cx, cy, 8]] : undefined);
}
if (want('lewis')) (() => {
  const Q = mk(6.0), { B, Y, y } = Q; const g = new G6('lewis');
  const RING = [0, 0, 0, 120], SHEEN = 12;
  // ---- butt: straight-combed walnut butt, wrist rising to the receiver's butt cap (photo: heel -0.46, toe -4.4, comb nose at x 4.5)
  // (not the shared stock() helper: exact, unsnapped slabs and a finer grain at twice the texel density, so the three slabs read as one piece)
  const WOOD = s => [['grain', 'sn', s, 22, 10, -11], ['grain', 'sn', s + 3, 12, 8, 8]];
  {
    const D = 180 / Math.PI, heel = -0.42, comb = -0.1, x1 = 4.6, toe = -4.35, xb = 5.2, belly = -2.35, ct = 1.75, w = 0.75, xs = 2.25;
    const a1 = Math.atan((comb - heel) / (x1 - 0.25)), a2 = Math.atan((belly - toe) / (xb - 0.25));
    const yc = comb - ct - (x1 - xs) * Math.tan(a1), bt = Math.max(1.0, yc + 0.25 - belly + (xb - xs) * Math.tan(a2));
    g.x('butt_plate', 'gm', [0, 0.25], [y(toe), y(heel)], w);
    g.dx('stock_butt', 'woodg', [0.25, 2.25], [y(-3.55), y(heel)], w, WOOD(5), { k: 2 });   // the core stops above the belly line (the belly slab closes the toe)
    g.dx('stock_comb', 'woodg', [0.25, x1], [y(comb - ct), y(comb)], w, WOOD(7), { rot: ['z', r3(a1 * D), [x1, y(comb), 8]], k: 2 });
    g.dx('stock_belly', 'woodg', [0.25, xb], [y(belly), y(belly + bt)], w, WOOD(9), { rot: ['z', r3(a2 * D), [xb, y(belly), 8]], k: 2 });
    g.x('stock_toe', 'woodg', [0.25, 0.6], [y(toe), y(-3.6)], w);   // closes the corner between the butt plate and the belly slab
    g.x('swivel_rear', 'gm', [1.5, 1.85], [y(belly) - 0.38, y(belly) + 0.05], 0.1, ['z', r3(a2 * D), [xb, y(belly), 8]]);
  }
  { // wrist: a slab whose top runs from behind the comb nose up to the butt cap
    const a = [4.4, y(-0.62)], b = [8.95, y(0.42)], L = Math.hypot(b[0] - a[0], b[1] - a[1]), ang = r3(Math.atan2(b[1] - a[1], b[0] - a[0]) * 180 / Math.PI), rot = ['z', ang, [a[0], a[1], 8]];
    g.dx('stock_wrist', 'woodg', [a[0], a[0] + L], [a[1] - 1.85, a[1]], 0.55, WOOD(11), { rot, k: 2 });
    g.x('butt_tang_r', 'gm', [a[0] + 3.0, a[0] + L - 0.1], [a[1] - 1.1, a[1] - 0.8], [0.55, 0.6], rot);    // the butt tang straps
    g.x('butt_tang_l', 'gm', [a[0] + 3.0, a[0] + L - 0.1], [a[1] - 1.1, a[1] - 0.8], [-0.6, -0.55], rot);
  }
  discZ(g, 'butt_disc', 'brass', 3.1, y(-2.35), 0.26, [0.74, 0.79]);   // brass marking disc on the right of the butt
  // ---- receiver: butt cap, body (rear part to the feed cover, front part under the pan), trigger frame
  g.d('butt_cap', 'blued', [8.75, 9.45], Y(-1.7, 0.78), 0.82, [['r', 'sn', [9.3, 9.45], Y(-1.7, 0.78), C.seam], ['r', 'sn', [8.95, 9.15], Y(-0.6, -0.4), SCREW]], { nograime: true });
  g.x('butt_latch', 'steel', [8.85, 9.2], [y(-2.0), y(-1.7)], 0.16);
  g.dx('receiver', 'blued', [9.45, 13.7], Y(-1.3, 0.69), 0.78, [
    ['r', 'sn', [9.9, 13.7], Y(-1.08, -0.9), PORT],                       // the cocking-handle slot (both sides)
    ['r', 'sn', [9.45, 13.7], Y(-0.5, -0.44), C.seam], ['r', 'sn', [9.45, 13.7], Y(0.3, 0.36), [70, 78, 98, 255]],
    ['r', 'sn', [10.3, 10.5], Y(-0.3, -0.1), SCREW], ['r', 'sn', [12.9, 13.1], Y(-0.3, -0.1), SCREW]]);
  g.dx('receiver_front', 'blued', [13.7, 18.9], Y(-1.3, 0.5), 0.78, [
    ['r', 'sn', [13.7, 14.6], Y(-1.08, -0.9), PORT],
    ['r', 'south', [14.3, 16.8], Y(-0.32, 0.2), PORT], ['r', 'south', [14.8, 16.3], Y(-0.18, 0.04), BOLT], ['r', 'south', [14.8, 16.3], Y(0.0, 0.04), BOLT_HI],   // ejection opening, bolt
    ['r', 'sn', [13.7, 18.9], Y(-0.5, -0.44), C.seam], ['r', 'north', [15.0, 17.6], Y(-0.2, 0.1), [70, 78, 98, 255]],
    ['r', 'sn', [18.3, 18.5], Y(-1.3, 0.5), C.seam],
    ['r', 'up', [15.9, 18.0], [-0.34, 0.34], PORT], ['r', 'up', [16.2, 17.7], [-0.16, 0.16], C.brass]]);   // feed opening under the pan (seen with the pan off)
  g.b('guard_frame', 'blued', [9.45, 15.3], Y(-1.62, -1.3), 0.5);
  // rear sight: bed on the body cover, tangent leaf RAISED at its rear hinge, aperture on the sight line
  g.d('rear_sight_bed', 'blued', [9.5, 12.3], Y(0.69, 1.3), 0.5, [['r', 'up', [10.2, 12.1], [-0.3, 0.3], PORT], ['grid', 'up', [10.4, 12.0], [-0.3, 0.3], 0.4, 99, 0.08, 99, [78, 84, 98, 255]], ['r', 'sn', [9.5, 12.3], Y(0.95, 1.0), C.seam]], { nograime: true, k: 2 });
  g.x('rear_sight_ear_r', 'blued', [9.55, 10.3], [y(1.3), y(1.52)], [0.36, 0.5]);
  g.x('rear_sight_ear_l', 'blued', [9.55, 10.3], [y(1.3), y(1.52)], [-0.5, -0.36]);
  // ladder leaf: two uprights and a top bar, the slide with the aperture between them (open under the slide, like the real frame)
  g.x('rear_sight_leaf_l', 'blued', [9.72, 9.86], [y(1.3), y(2.44)], [-0.27, -0.2]);
  g.x('rear_sight_leaf_r', 'blued', [9.72, 9.86], [y(1.3), y(2.44)], [0.2, 0.27]);
  g.x('rear_sight_leaf_top', 'blued', [9.72, 9.86], [y(2.44), y(2.52)], 0.27);
  peepSight(g, 'rear_sight_slide', 'blued', [9.7, 9.88], y(1.74), y(2.2), 0.2, y(1.94), 0.1);
  g.x('rear_sight_slide_knob', 'steel', [9.72, 9.86], [y(1.84), y(1.98)], [0.27, 0.4]);
  discZ(g, 'rear_sight_knob', 'steel', 9.8, y(1.4), 0.17, [0.5, 0.74]);
  g.b('feed_cover', 'blued', [12.3, 13.65], Y(0.69, 1.05), 0.62);
  g.x('feed_cover_latch', 'steel', [12.45, 12.85], [y(1.05), y(1.2)], 0.2);
  g.x('feed_pawl', 'gm', [13.15, 13.62], [y(1.05), y(1.2)], [0.12, 0.56]);          // feed arm pawl housing beside the pan
  g.x('safety_r', 'gm', [10.6, 13.2], [y(-1.27), y(-1.13)], [0.78, 0.84]);          // the safety slides under the cocking slot, both sides
  g.x('safety_l', 'gm', [10.6, 13.2], [y(-1.27), y(-1.13)], [-0.84, -0.78]);
  g.x('safety_stud_l', 'steel', [11.7, 12.0], [y(-1.3), y(-1.1)], [-0.93, -0.84]);
  g.x('mag_post', 'steel', [16.74, 17.26], [y(0.5), y(1.62)], 0.26);       // the magazine post the pan sits on
  g.x('mag_post_b', 'steel', [16.75, 17.25], [y(0.51), y(1.61)], 0.25, ['y', 45, [17.0, y(1.0), 8]]);
  // pistol grip (9.6 deg rake), guard, trigger
  g.dx('pistol_grip', 'wood', [11.12, 12.75], Y(-4.75, -1.6), 0.5, [['r', 'sn', [11.8, 12.05], Y(-3.0, -2.75), SCREW], ['sh', 'sn', [11.12, 12.75], Y(-4.75, -4.55), -18], ['sh', 'sn', [11.12, 11.3], Y(-4.75, -1.6), -10], ['sh', 'sn', [12.5, 12.75], Y(-4.75, -1.6), 10]], { rot: ['z', -9.6, [11.97, y(-1.6), 8]], nograime: true, k: 2 });
  g.x('grip_cap', 'gm', [11.05, 12.82], [y(-1.72), y(-1.58)], 0.54, ['z', -9.6, [11.97, y(-1.6), 8]]);   // the steel strap the grip hangs from
  g.x('guard_bottom', 'blued', [12.6, 14.33], [y(-2.62), y(-2.42)], 0.18);
  g.x('guard_front', 'blued', [14.1, 14.33], [y(-2.62), y(-1.62)], 0.18);
  g.x('trigger', 'steel', [13.3, 13.52], [y(-2.32), y(-1.6)], 0.1);
  // return-spring casing (the "clock spring") under the receiver, tension pin heads both sides
  discZ8(g, 'spring_casing', 'blued', 16.3, y(-2.0), 1.0, [-0.5, 0.5]);
  discZ(g, 'spring_pin_r', 'steel', 16.3, y(-2.0), 0.3, [0.53, 0.62]);
  discZ(g, 'spring_pin_l', 'steel', 16.3, y(-2.0), 0.3, [-0.62, -0.53]);
  // cocking handle, LEFT side, forward (bolt closed)
  g.part('charging_handle', [14.4, y(-1.0), -0.8], 'slides straight BACK 3.6 u along the slot on the LEFT of the receiver');
  g.x('charging_handle', 'blued', [14.15, 14.65], [y(-1.12), y(-0.88)], [-1.0, -0.76]);
  g.x('charging_handle_knob', 'steel', [14.08, 14.72], [y(-1.2), y(-0.8)], [-1.5, -1.0]);
  g.end();
  // ---- pan magazine: a 16-sided drum (8 slabs through the centre, turned 22.5 deg apart about the post), corrugation ribs, hub and catch
  const PX = 17.0, PR = 3.23, PW = r3(PR * Math.tan(Math.PI / 16)), PB = y(0.56), PT = y(1.7);
  g.part('pan', [PX, PB, 0], 'lifts straight UP off the magazine post (1.2 u) and away; turns about the post (Y axis), one round = 7.66 deg per shot');
  for (let i = 0; i < 8; i++) {
    const st = 0.012 * i, x = [PX - PR, PX + PR], rot = ['y', 22.5 * i, [PX, PB, 8]], ops = [];
    for (const f of ['east', 'west']) ops.push(['r', f, [-PW, PW], [PB, PB + 0.14], RING], ['sh', f, [-PW, PW], [PT - 0.2, PT], 16],
      ['r', f, [-PW, -PW + 0.09], [PB, PT], C.seam], ['r', f, [-0.05, 0.05], [PB + 0.14, PT - 0.2], C.seam],
      ['r', f, [-0.4, -0.28], [PB + 0.3, PB + 0.42], SCREW], ['r', f, [0.28, 0.4], [PB + 0.3, PB + 0.42], SCREW]);
    ops.push(['r', 'up', x, [-PW, -PW + 0.1], C.seam], ['r', 'up', x, [PW - 0.1, PW], C.seam], ['sh', 'up', [x[0], x[0] + 0.22], [-PW, PW], 18], ['sh', 'up', [x[1] - 0.22, x[1]], [-PW, PW], 18]);
    for (const out of [true, false]) {   // the rounds seen from below: cases outwards, bullets towards the post
      const a = out ? x[0] + 0.3 : x[1] - 2.4, b = a + 2.1;
      ops.push(['r', 'down', [a, b], [-0.42, 0.42], PORT]);
      ops.push(['r', 'down', out ? [a + 0.05, a + 1.55] : [b - 1.55, b - 0.05], [-0.24, 0.24], C.brass], ['r', 'down', out ? [a + 1.55, a + 2.05] : [b - 2.05, b - 1.55], [-0.17, 0.17], [176, 104, 62, 255]]);
    }
    g.dx('drum' + (i ? '_s' + i : ''), 'park', x, [PB + st, PT - st], [-PW, PW], ops, { rot, nograime: true, k: 2 });
    g.x('drum_rib' + i, 'park', [PX - PR + 0.1, PX + PR - 0.1], [PT - 0.12 - 0.006 * i, PT + 0.08 - 0.006 * i], [-0.2, 0.2], rot);
  }
  { // hub: a true octagon (4 slabs about the post), a dark ring groove and the bright centre plate with the catch
    const HR = 1.5, HW = r3(HR * 0.4142);
    for (let i = 0; i < 4; i++) g.dx('pan_hub' + (i ? '_' + 'bcd'[i - 1] : ''), 'park', [PX - HR, PX + HR], [PT - 0.2 - 0.008 * i, PT + 0.13 - 0.008 * i], [-HW, HW],
      [['r', 'up', [PX - 1.16, PX + 1.16], [-HW, HW], RING], ['r', 'up', [PX - 1.0, PX + 1.0], [-HW, HW], [104, 108, 102, 255]], ['sh', 'up', [PX - HR, PX - HR + 0.16], [-HW, HW], 16], ['sh', 'up', [PX + HR - 0.16, PX + HR], [-HW, HW], 16]],
      { rot: ['y', 45 * i, [PX, PB, 8]], nograime: true, k: 2 });
  }
  g.dx('pan_catch', 'steel', [PX - 0.42, PX + 0.42], [PT, PT + 0.2], [-0.42, 0.42], [['r', 'up', [PX - 0.16, PX + 0.16], [-0.16, 0.16], C.hole]], { nograime: true, k: 4 });
  g.end();
  // ---- radiator casing: bright aluminium fins flaring out of the receiver, rear band, main casing, bipod band, sight band, front casing, mouth
  const FIN = (kind, xx, yy, zz) => { const Bn = kind === 'ud' ? zz : yy, ops = []; for (const f of kind === 'ud' ? ['up', 'down'] : ['south', 'north']) ops.push(['grid', f, xx, Bn, 99, 0.25, 99, 0.09, [60, 62, 66, 200]]); return ops; };
  octX(g, 'radiator', 'alu', [18.9, 19.7], B, 0.86, { paint: FIN, k: 4 });
  octX(g, 'radiator_flare', 'alu', [19.7, 20.45], B, 1.12, { paint: FIN, k: 4 });
  g.ro('gas_cylinder', 'blued', [18.86, 20.5], y(-0.95), 0.36);   // gas cylinder / piston housing running into the casing under the barrel
  octX(g, 'jacket_neck', 'black', [34.9, 35.7], B, 1.2);
  octX(g, 'jacket_rear', 'black', [20.4, 22.65], B, 1.38, { paint: tubePaint([], SHEEN), k: 2 });
  octX(g, 'jacket_ring_a', 'gm', [20.5, 20.8], B, 1.45);       // the two beads of the rear clamp ring
  octX(g, 'jacket_ring_b', 'gm', [22.3, 22.6], B, 1.45);
  octX(g, 'jacket', 'black', [22.6, 35.0], B, 1.28, { paint: tubePaint([[28.4, 28.5, [0, 0, 0, 60]]], SHEEN), k: 2 });
  octX(g, 'bipod_band', 'gm', [32.15, 33.0], B, 1.37);
  g.x('bipod_clamp', 'gm', [32.3, 32.85], [y(1.3), y(1.58)], 0.2);
  g.x('bipod_clamp_screw', 'steel', [32.45, 32.7], [y(1.4), y(1.52)], [-0.32, 0.32]);
  octX(g, 'front_sight_band', 'gm', [34.4, 35.05], B, 1.4);
  octX(g, 'jacket_front', 'black', [35.0, 40.35], B, 1.1, { paint: tubePaint([[37.6, 37.72, [0, 0, 0, 60]]], SHEEN), k: 2 });
  octX(g, 'jacket_mouth', 'black', [40.3, 41.06], B, 1.2);
  octX(g, 'jacket_bore', 'black', [40.9, 41.1], B, 0.94, { st: 0.008 });   // the open mouth (the muzzle is 3 u inside)
  g.x('front_sight_base', 'blued', [34.45, 35.0], [y(1.3), y(1.56)], 0.28);
  g.x('front_sight', 'blued', [34.62, 34.8], [y(1.5), y(1.94)], 0.06);
  g.x('swivel_front', 'steel', [39.4, 39.8], [y(-1.5), y(-1.05)], 0.1);
  g.x('gas_regulator', 'steel', [30.9, 31.6], [y(-1.5), y(-1.2)], 0.22);
  // field-mount bipod, legs folded back under the casing
  g.x('bipod_yoke', 'gm', [32.2, 32.95], [y(-1.72), y(-1.3)], 0.66);
  g.x('bipod_leg_r', 'parkd', [23.9, 32.6], [y(-1.66), y(-1.4)], [0.36, 0.6]);
  g.x('bipod_leg_l', 'parkd', [23.9, 32.6], [y(-1.66), y(-1.4)], [-0.6, -0.36]);
  g.x('bipod_foot_r', 'gm', [23.4, 24.1], [y(-1.9), y(-1.38)], [0.3, 0.66]);
  g.x('bipod_foot_l', 'gm', [23.4, 24.1], [y(-1.9), y(-1.38)], [-0.66, -0.3]);
  g.x('bipod_strap', 'gm', [26.3, 26.6], [y(-1.7), y(-1.25)], 0.66);
  anchorBox(g, 'forend', [20.6, 26.0], [y(-1.7), y(0.6)], 1.2);   // name only: the support hand cradles the rear of the casing
  g.save({ muzzle: [41.06, B, 8], eject: [15.5, y(-0.05), 8.8], optic: [11.0, y(1.0), 8], muzzleAttach: [41.06, B, 8], underbarrel: [28, y(-1.4), 8], magazine: [PX, y(1.1), 8] },
    { sight: [9.8, y(1.94), 8], grip: 'pistol_grip', handguard: 'forend', notes: 'pan magazine on top (part pan, pivot = the post); cocking handle on the LEFT (S.hookL side -1); no attachments' });
})();
// LEWIS-BLOCK-END
// SMLE-BLOCK-START
// =====================================================================================================================================
// Lee-Enfield SMLE Mk III* (v052-303): the Short Magazine Lee-Enfield Mk III (1907) in its simplified wartime form of January 1916 (no volley
// sights, no magazine cut-off), .303 British. OAL 44.57 in = 1132 mm = 36.22 u, barrel 25.2 in = 640 mm, 3.96 kg (en.wikipedia.org/wiki/
// Lee-Enfield, fetched). 10-round detachable box (two staggered columns) under the action, filled from the top with two 5-round chargers
// pressed down through the charger bridge; rear-locking bolt that cocks on closing, the handle lifts about 60 deg and the bolt runs back
// about 3 in. Full-length wood: butt with a brass butt plate and the marking disc, semi-pistol grip, fore-end to the muzzle under two
// upper handguards, a middle band with the front swivel, the steel nose cap with the bayonet boss under the muzzle and the two protecting
// ears round the front blade; tangent-leaf rear sight on the barrel ahead of the receiver (laid flat: battle sight, U notch).
// Proportions: overlay on the Armemuseum photo "Lee-Enfield Mk III (No 1 Mk 3) - AM.032056" (Wikimedia Commons, public domain), scaled to
// 1132 mm butt to muzzle, aligned at the butt, levelled 1.17 deg (refs-v06p.json 'smle'); docs/reports/v052-303.md.
// Measured (u, rel = height over the bore): butt heel -1.44, toe -5.06, comb -1.0 at x 8 rising to -0.4 at the socket (x 10.3); grip bottom
// -2.7; socket band x 10.25-10.95; receiver top +0.36, charger bridge x 12.5-13.1 top +0.69, ring x 14.6-15.3; trigger guard x 10.3-12.2,
// bottom -2.88; magazine x 12.3-14.9, bottom -2.95 at the rear to -2.55 at the front; handguard top +0.53 behind the rear sight (x 19.2-20.1),
// +0.45 ahead of it; fore-end bottom -1.42 at x 16 to -1.02 at x 32; middle band x 26.0-26.4; nose cap x 31.9-35.95; ears x 34.75-35.6 up to
// +0.9; bayonet boss centre -0.72 to x 36.22.
if (want('smle')) (() => {
  const Q = mk(5.75), { B, Y, y } = Q; const g = new G6('smle');
  const SL = 0.78;   // sight line over the bore: front blade top; the rear U notch is cut SL - 0.08 deep with its shoulders at SL + 0.03
  // ---- butt, wrist, semi-pistol grip
  stock(g, Q, { pad: 'brass', heel: -1.44, x1: 8.0, comb: -1.0, toe: -5.06, xb: 7.75, belly: -3.0, ct: 1.4, w: 0.72, seed: 7, swivel: 2.0 });
  discZ(g, 'butt_disc', 'brass', 1.9, y(-3.2), 0.36, [0.72, 0.75]);   // the brass marking disc on the right of the butt
  slab(g, 'stock_wrist_top', 'wood', [7.7, y(-0.98)], [10.45, y(-0.38)], 0.9, 0.6);   // the comb line rises steeply to the socket
  g.dx('stock_wrist', 'wood', [7.6, 10.45], Y(-2.55, -1.1), 0.6, GR(9));
  g.dx('pistol_grip', 'wood', [8.45, 10.1], Y(-2.72, -1.2), 0.56, GR(11), { rot: ['z', -18, [9.3, y(-1.2), 8]] });   // firing-hand anchor
  // ---- socket, receiver ("body"), charger bridge, ring
  g.dx('socket', 'blued', [10.25, 10.95], Y(-1.8, 0.05), 0.63, [['r', 'sn', [10.3, 10.9], Y(-1.75, -1.7), C.seam]], { nograime: true });
  g.x('receiver_l', 'blued', [10.95, 12.5], Y(-0.5, 0.36), [-0.42, -0.24]);
  g.x('receiver_l_front', 'blued', [13.1, 14.6], Y(-0.5, 0.2), [-0.42, -0.24]);
  g.x('receiver_r', 'blued', [10.95, 12.5], Y(-0.5, 0.18), [0.24, 0.42]);
  g.x('receiver_r_front', 'blued', [13.1, 14.6], Y(-0.5, -0.02), [0.24, 0.42]);   // loading / ejection opening ahead of the bridge
  g.x('receiver_floor', 'blued', [10.95, 14.6], Y(-0.55, -0.27), 0.24);
  g.x('charger_bridge_l', 'blued', [12.5, 13.1], Y(-0.5, 0.69), [-0.44, -0.2]);   // the charger guide is the gap between the two cheeks
  g.x('charger_bridge_r', 'blued', [12.5, 13.1], Y(-0.5, 0.69), [0.2, 0.44]);
  g.ro('receiver_ring', 'blued', [14.6, 15.3], B, 0.44);
  g.ro('barrel_knox', 'blued', [15.3, 16.1], B, 0.38);
  g.x('safety', 'gm', [11.3, 11.9], Y(-0.02, 0.24), [-0.5, -0.42]);   // safety catch, left rear of the receiver
  // ---- bolt (bright): body, cocking piece, handle with the round knob, turned down over the right of the wrist
  g.part('bolt', [10.6, B, 0], 'the handle lifts about 60 deg about the bore axis (X), then the bolt slides straight back 3.0 u; cocks on closing');
  g.ro('bolt_body', 'steel', [10.3, 14.95], B, 0.26);
  g.x('bolt_cock', 'blued', [9.45, 10.3], [B - 0.32, B + 0.2], 0.2);   // cocking piece
  g.x('bolt_cock_grip', 'knurl', [9.55, 10.15], [B - 0.22, B + 0.26], 0.14);
  const HR = ['x', 25, [10.6, B, 8]];   // static droop of the handle about the bore axis (rotationX > 0 turns +Z down)
  g.x('bolt_stem', 'steel', [10.42, 10.78], [B - 0.1, B + 0.1], [0.24, 1.25], HR);
  g.x('bolt_knob', 'steel', [10.3, 10.9], [B - 0.19, B + 0.19], [1.05, 1.62], HR);
  g.x('bolt_knob_b', 'steel', [10.41, 10.79], [B - 0.3, B + 0.3], [1.08, 1.59], HR);
  g.end();
  // ---- wood: fore-end from the socket to the nose cap, the two upper handguards
  g.dx('stock_fore_rear', 'wood', [10.95, 16.05], Y(-1.45, -0.12), 0.55, GR(13));
  g.dx('forend', 'wood', [16.05, 33.95], Y(-0.95, -0.05), 0.5, GR(15));   // runs on inside the nose cap sleeve
  g.dx('forend_belly', 'wood', [16.05, 32.0], Y(-1.02, -0.4), 0.5, GR(17), { rot: ['z', 1.43, [32.0, y(-1.02), 8]], nograime: true });   // bottom -1.42 at the rear, -1.02 at the front
  g.dx('handguard_rear', 'wood', [16.1, 19.2], Y(-0.1, 0.53), 0.42, GR(19));
  g.dx('handguard', 'wood', [20.1, 34.05], Y(-0.1, 0.45), 0.42, GR(21));
  g.x('forend_screw', 'gm', [23.55, 23.85], Y(-0.6, -0.3), [0.5, 0.52]);
  // ---- rear sight: bed on the barrel, the leaf laid forward (battle sight), the U notch on its hinge end
  g.ro('barrel_rs', 'blued', [19.15, 20.15], B, 0.3);   // the barrel shows between the handguards under the sight bed
  g.x('rear_sight_bed', 'blued', [19.2, 20.1], Y(0.2, 0.6), 0.3);
  buckhornSight(g, 'rear_sight', 'blued', [19.5, 19.58], y(0.6), y(SL), { hz: 0.3, nz: 0.1, depth: 0.08, horn: 0, diamond: false });
  g.x('rear_sight_leaf', 'blued', [20.1, 22.3], Y(0.46, 0.54), 0.15);
  g.x('rear_sight_slide', 'blued', [21.75, 22.25], Y(0.46, 0.64), 0.19);
  // ---- middle band and swivel
  g.x('band_middle', 'blued', [26.0, 26.4], Y(-1.1, 0.5), 0.53);
  g.x('swivel_front', 'gm', [25.98, 26.38], Y(-1.68, -1.05), 0.07);
  // ---- nose cap: sleeve over the fore-end, the cap round the muzzle, protecting ears and front blade, bayonet bar and boss
  g.x('nosecap_lower', 'blued', [31.9, 35.95], Y(-1.06, -0.35), 0.52);
  g.x('nosecap', 'blued', [34.0, 35.95], Y(-0.4, 0.47), 0.45);
  for (const [s, z] of [['l', [-0.36, -0.25]], ['r', [0.25, 0.36]]]) {
    g.x('sight_ear_' + s, 'blued', [34.75, 35.6], Y(0.45, 0.82), z);
    g.x('sight_ear_top_' + s, 'blued', [34.9, 35.45], Y(0.8, 0.9), z);
  }
  g.x('front_sight_base', 'blued', [34.95, 35.4], Y(0.45, 0.52), 0.14);
  g.x('front_sight', 'black', [35.1, 35.22], Y(0.5, SL), 0.075);   // the blade: its top is the sight line (0.15 u wide: about 6 px at the ADS lens; 0.11 hid under the crosshair)
  g.x('bayonet_bar', 'blued', [32.5, 33.6], Y(-1.25, -1.0), 0.13);
  g.ro('bayonet_boss', 'blued', [35.9, 36.22], y(-0.72), 0.2);
  g.ro('muzzle', 'blued', [35.9, 36.05], B, 0.27);
  // ---- trigger guard, magazine
  g.x('guard_bottom', 'blued', [10.3, 12.2], Y(-2.88, -2.7), 0.15);
  g.x('guard_rear', 'blued', [10.3, 10.5], Y(-2.88, -1.4), 0.15);
  g.x('guard_front', 'blued', [12.0, 12.2], Y(-2.88, -1.4), 0.15);
  g.x('trigger', 'gm', [10.95, 11.2], Y(-2.4, -1.4), 0.1);
  g.x('guard_plate', 'blued', [12.2, 15.05], Y(-1.55, -1.38), 0.42);
  g.dx('mag', 'blued', [12.3, 14.9], Y(-2.55, -1.45), 0.36, [['r', 'sn', [13.95, 14.02], Y(-2.5, -1.5), C.seam]], { nograime: true });
  g.x('mag_base', 'blued', [12.3, 14.9], Y(-2.55, -2.0), 0.36, ['z', 8.75, [14.9, y(-2.55), 8]]);   // the bottom slants up to the front
  // ---- the loading charger and its five rounds: at rest in the magazine and the wood (never seen); the charger clip lifts them into the
  // guide of the bridge (+0.3, +2.29) and the thumb strips the rounds down into the magazine
  const CL = 2.222 * IN, TL = (3.075 - 2.222) * IN;
  g.part('charger', [12.34, y(-1.16), 0], 'hidden at rest; the insert clip lifts it into the bridge guide (+0.3, +2.29) and hides it after the rounds are stripped');
  g.x('charger_clip', 'brass', [12.3, 12.38], Y(-2.05, -0.3), 0.2);
  g.end();
  g.part('round_load', [13.6, y(-1.16), 0], 'hidden at rest in the magazine; the insert clip lifts the five rounds into the guide and the thumb presses them down');
  for (let i = 0; i < 5; i++) cart(g, 'round_load' + (i ? '_' + i : ''), 12.38, CL, TL, y(-0.48 - 0.34 * i), 0, 0.165);
  g.end();
  g.save({ muzzle: [36.05, B, 8], eject: [13.8, y(0.3), 8.6], optic: [13.0, y(0.7), 8], muzzleAttach: [36.05, B, 8], underbarrel: [24, y(-1.3), 8], magazine: [13.6, y(-2.0), 8] },
    { sight: [19.54, y(SL), 8], grip: 'pistol_grip', handguard: 'forend', notes: 'charger-loaded bolt action: parts bolt (action + handle), charger and round_load (hidden at rest); no attachments' });
})();
// SMLE-BLOCK-END
// PPSH-BLOCK-START
// =====================================================================================================================================
// PPSh-41 (v053-ppsh): Soviet submachine gun, adopted 21 December 1940, made from 1941, 7.62x25mm Tokarev. OAL 843 mm = 26.98 u, barrel
// 269 mm inside a ventilated sheet-steel barrel jacket whose slanted front end is the muzzle brake / compensator, 3.63 kg empty (en.wikipedia
// .org/wiki/PPSh-41, ru.wiki, modernfirearms.net; fetched). Blowback, open bolt: the cocking handle runs in a slot on the RIGHT of the receiver
// (rest pose = cocked, handle back: a loaded open-bolt gun waits with the bolt to the rear); the receiver hinges open at the front. 71-round
// drum magazine under the receiver ahead of the trigger guard (its axis parallel to the bore: seen edge-on from the side), the drum catch
// behind it; birch stock with a semi-pistol-grip wrist and a short fore-end under the receiver, steel butt plate; selector lever inside the
// trigger guard ahead of the trigger; L-flip rear sight (100 / 200 m) on a pyramid base at the front of the receiver cover, hooded post front
// sight on the jacket.
// Proportions: overlay on "PPSh-41 from soviet.jpg" (Wikimedia Commons, Lposka, CC BY-SA 3.0; right side, white background), scaled to 843 mm
// butt to compensator, aligned at the butt, levelled 1.3 deg (refs-v06p.json 'ppsh'); cross-check "Пистолет-пулемет системы Шпагина обр.
// 1941.jpg" (George Shuklin, CC BY-SA 1.0). docs/reports/v053-ppsh.md. Measured (u, rel = height over the bore): butt heel -1.22, toe -4.9,
// comb -0.74 at x 5.6, wrist top -0.94 at x 7, grip bottom -3.3 at x 6.2-7, receiver cap x 9.2, wood top under the receiver +0.1, wood bottom
// -1.2, receiver cover top +0.82 (x 9.3-11.6), rear sight base x 11.6-13.2 (+0.9), L-flip leaf top +1.22 at x 12.3-12.5, front receiver and
// jacket top +0.62 / bottom -0.6, magazine housing x 14.1-17.3 down to -1.5, drum x 15.35-17.05 from -0.3 to -5.16 (152 mm across, 53 mm
// thick), trigger guard x 9.9-12.3 bottom -2.6, jacket vents x 18.4-19.9 / 20.2-21.7 / 22.0-23.5 / 23.85-25.3, side port x 25.75-26.45, front
// sight hood x 24.05-24.5 top +1.34, the slanted front face from x 26.5 (bottom) to 26.98 (top).
if (want('ppsh')) (() => {
  const Q = mk(6.0), { B, Y, y } = Q; const g = new G6('ppsh');
  const SL = 1.17;   // sight line over the bore: the front post tip; the L-flip notch bottom SL - 0.08, its shoulders SL + 0.03
  const VENTS = [[18.4, 19.9], [20.2, 21.7], [22.0, 23.5], [23.85, 25.3]], RC = [0, 0, 0, 110], BAR = [78, 80, 86, 255];
  // ---- stock: butt with a steel butt plate, comb, belly; the wrist with its semi-pistol grip (firing hand), the fore-stock under the receiver
  stock(g, Q, { pad: 'steel', heel: -1.22, x1: 5.6, comb: -0.74, toe: -4.9, xb: 6.1, belly: -3.3, ct: 2.2, w: 0.64, seed: 5, wood: 'woodg', xs: 0.9 });   // ct 2.2: a deep comb slab keeps the belly slab thin enough not to poke out behind the butt plate
  g.dx('stock_wrist', 'woodg', [5.55, 7.4], Y(-3.3, -0.92), 0.52, GR(9), { k: 4 });   // firing-hand anchor (derive-anchors WR frame): the swell of the semi-pistol grip
  slab(g, 'stock_grip', 'woodg', [9.15, y(-1.25)], [7.3, y(-3.1)], 1.0, 0.5);   // the front of the grip: its edge rises to the trigger guard (thickness up and back)
  slab(g, 'stock_wrist_top', 'woodg', [7.6, y(-0.94)], [9.25, y(0.1)], 1.2, 0.53);   // the top of the wrist climbs to the receiver
  g.x('stock_wrist_mid', 'woodg', [7.3, 8.1], Y(-1.9, -0.94), 0.51);   // fills the wrist between the grip box and the rising top
  g.dx('stock_fore', 'woodg', [9.15, 12.3], Y(-1.32, 0.1), 0.55, GR(13), { k: 4 });   // k 4 (AutoShot round 1): at k 1 the 3 x 1 texel face read as dark vertical stripes
  g.dx('forend', 'woodg', [12.3, 14.05], Y(-1.32, 0.1), 0.55, GR(15), { k: 4 });   // support-hand anchor: the short fore-end behind the drum
  g.x('stock_screw', 'gm', [12.9, 13.2], Y(-0.6, -0.3), [0.55, 0.57]);
  // ---- receiver: rounded cap, the hinged cover, the rear sight base, the front receiver over the magazine housing; cocking slot on the right
  const SLOT = (x0, x1) => [['r', 'south', [Math.max(x0, 11.35), Math.min(x1, 13.85)], Y(0.16, 0.4), PORT]];
  g.x('receiver_cap', 'blued', [9.36, 9.5], Y(0.12, 0.5), 0.42);
  slab(g, 'receiver_round', 'blued', [9.42, y(0.5)], [9.75, y(0.8)], 0.35, 0.4);   // the rounded back of the cover
  g.dx('receiver', 'blued', [9.45, 13.2], Y(0.05, 0.62), 0.5, [...SLOT(9.45, 13.2), ['r', 'north', [9.95, 10.15], Y(0.3, 0.45), SCREW], ['r', 'sn', [9.45, 13.2], Y(0.05, 0.1), C.seam]], { nograime: true });
  g.dx('receiver_cover', 'blued', [9.7, 11.6], Y(0.62, 0.82), 0.4, [['sh', 'up', [9.7, 11.6], [-0.1, 0.1], 10]], { nograime: true });
  g.dx('receiver_front', 'blued', [13.2, 17.3], Y(0.05, 0.62), 0.5, [...SLOT(13.2, 17.3), ['r', 'up', [13.35, 14.5], [-0.15, 0.3], PORT], ['r', 'sn', [16.85, 17.2], Y(-0.1, 0.25), SCREW]], { nograime: true });
  g.dx('magwell', 'blued', [14.1, 17.3], Y(-0.95, 0.05), 0.48, [['r', 'sn', [14.1, 14.2], Y(-0.95, 0.05), C.seam]], { nograime: true });
  g.dx('magwell_rear', 'blued', [14.1, 15.3], Y(-1.45, -0.95), 0.46, [['r', 'sn', [14.1, 14.2], Y(-1.45, -0.95), C.seam]], { nograime: true });   // the catch housing behind the drum
  g.x('mag_catch', 'gm', [14.0, 15.0], Y(-1.78, -1.5), 0.15);   // the drum catch behind the drum (thumb lever)
  g.x('mag_catch_tab', 'gm', [14.0, 14.25], Y(-1.95, -1.6), 0.15);
  // ---- rear sight: pyramid base on the front of the cover, the L-flip leaf with its U notch (the 100 m leaf up)
  g.x('rear_sight_base', 'blued', [11.6, 13.2], Y(0.62, 0.88), 0.42);
  g.x('rear_guard_l', 'blued', [12.12, 12.64], Y(0.88, 1.04), [-0.42, -0.32]);   // low guards either side of the leaf
  g.x('rear_guard_r', 'blued', [12.12, 12.64], Y(0.88, 1.04), [0.32, 0.42]);
  buckhornSight(g, 'rear_sight', 'blued', [12.32, 12.44], y(0.86), y(SL), { hz: 0.28, nz: 0.085, depth: 0.08, horn: 0, diamond: false });
  // ---- cocking handle (right side, part 'action'): cocked = at the rear of the slot; slides 2.2 u forward when the bolt runs home
  g.part('charging_handle', [11.6, y(0.28), 0.6], 'slides straight FORWARD 1.95 u along the right-side slot when the bolt closes (rest pose = cocked, back)');
  g.x('charging_handle', 'steel', [11.45, 11.75], Y(0.17, 0.39), [0.45, 0.72]);
  g.x('charging_handle_knob', 'gm', [11.4, 11.8], Y(0.12, 0.5), [0.7, 0.86]);
  g.x('charging_handle_safety', 'steel', [11.5, 11.7], Y(0.5, 0.6), [0.5, 0.7]);   // the safety slider on the handle
  g.end();
  // ---- barrel jacket: collar at the receiver, the round jacket with four vents a side (the barrel shows through them), the side port
  g.x('jacket_collar', 'blued', [17.3, 18.3], Y(-0.85, 0.6), 0.56);
  const jp = (kind, xx, yy, zz) => {
    const ops = [];
    if (kind === 'sn') for (const f of ['south', 'north']) { ops.push(['sh', f, xx, [B - 0.05, B + 0.05], 10]); for (const [a, b] of VENTS) { ops.push(['r', f, [a, b], [B - 0.24, B + 0.24], PORT]); ops.push(['r', f, [a + 0.12, b - 0.12], [B - 0.09, B + 0.05], BAR]); } }
    else { ops.push(['sh', 'up', xx, [-0.05, 0.05], 10]); for (const [a, b] of VENTS) ops.push(['r', 'down', [a + 0.3, b - 0.3], [-0.12, 0.12], PORT]); }
    return ops;
  };
  octX(g, 'jacket', 'blued', [18.2, 25.62], B, 0.61, { paint: jp, k: 2 });
  // ---- compensator: the jacket's front end, cut slanted (the top reaches furthest), a port in each side, the brake face with the bore hole
  g.dx('comp_top', 'blued', [25.55, 26.86], Y(0.36, 0.61), 0.42, [], { nograime: true });
  for (const [s, z] of [['l', [-0.6, -0.46]], ['r', [0.46, 0.6]]]) g.dx('comp_side_' + s, 'blued', [25.55, 26.55], Y(-0.55, 0.42), z, [['r', 'sn', [25.75, 26.22], Y(-0.22, 0.22), PORT]], { nograime: true });
  g.dx('comp_bottom', 'blued', [25.55, 26.5], Y(-0.61, -0.4), 0.42, [], { nograime: true });
  g.x('comp_face', 'blued', [26.6, 26.74], Y(-0.64, 0.64), 0.6, ['z', -21.8, [26.74, B, 8]]);   // the brake face, tilted top forward (26.98 at the top, 26.5 at the bottom)
  g.x('comp_hole', 'black', [26.6, 26.78], Y(-0.13, 0.13), 0.13);
  // ---- front sight: base on the jacket, the hood ring, the post (its tip is the sight line)
  g.x('front_sight_base', 'blued', [23.6, 25.1], Y(0.5, 0.72), 0.24);
  hoodSight(g, 'front_hood', 'blued', [23.95, 24.75], y(0.72), y(1.26), y(1.35), 0.28, 0.07);
  g.x('front_sight', 'black', [24.2, 24.36], Y(0.72, SL), 0.08);   // 0.16 wide (AutoShot round 1: at 0.12 the post hid under the crosshair, as the SMLE blade did)
  // ---- trigger group: plate under the wood, guard, trigger, the selector lever ahead of the trigger
  g.x('trigger_plate', 'blued', [9.8, 13.9], Y(-1.42, -1.32), 0.3);
  g.x('guard_bottom', 'blued', [9.9, 12.3], Y(-2.6, -2.46), 0.12);
  g.x('guard_rear', 'blued', [9.9, 10.04], Y(-2.6, -1.42), 0.12);
  g.x('guard_front', 'blued', [12.16, 12.3], Y(-2.6, -1.42), 0.12);
  g.x('trigger', 'gm', [10.5, 10.72], Y(-2.2, -1.42), 0.08, ['z', 16, [10.61, y(-1.42), 8]]);   // the tip curls forward
  g.x('selector', 'gm', [11.48, 11.62], Y(-2.1, -1.6), 0.07);   // the selector: pushed forward = automatic, back = single shots
  g.x('selector_tab', 'gm', [11.15, 11.72], Y(-1.6, -1.42), 0.1);
  // ---- drum (part 'mag'): edge-on from the side; the cover's latch hub and winding knob on the front face, the feed tower on top
  g.part('mag', [16.12, y(-2.73), 0], 'the drum: pulled DOWN out of the magazine housing (feed tower clear) and away; a full one pushed up until the catch clicks');
  octX(g, 'drum', 'blued', [15.27, 16.97], y(-2.73), 2.43, { paint: tubePaint([[15.54, 15.62, RC], [16.62, 16.7, RC]], 9), k: 2 });
  octX(g, 'drum_hub', 'gm', [16.95, 17.07], y(-2.73), 0.42);
  g.x('drum_key', 'steel', [17.06, 17.13], [y(-2.73) - 0.07, y(-2.73) + 0.07], 0.32);   // the winding key across the hub
  g.x('drum_tower', 'blued', [15.67, 16.57], Y(-0.6, -0.05), 0.3);
  g.end();
  g.save({ muzzle: [26.74, B, 8], eject: [14.0, y(0.62), 8.1], optic: [12.4, y(0.9), 8], muzzleAttach: [26.74, B, 8], underbarrel: [20.5, y(-0.61), 8], magazine: [16.12, y(-5.16), 8] },
    { sight: [12.38, y(SL), 8], grip: 'stock_wrist', handguard: 'forend', notes: 'open bolt: part action = the cocking handle (cocked at rest, emptyLock forward); part mag = the 71-round drum; no attachments' });
})();
// PPSH-BLOCK-END
////// MP40-BLOCK-START
// =====================================================================================================================================
// MP40 (v053-mp40): Maschinenpistole 40 (Erma, German Army 1940), 9x19 mm Parabellum. OAL 833 mm = 26.66 u with the stock unfolded (630 mm
// folded), barrel 251 mm, 3.97 kg, 32-round single-feed stick magazine, blowback, fires from an open bolt, automatic only, about 500 rpm
// (en.wikipedia.org/wiki/MP_40). Receiver: a smooth round tube (the MP 38 had grooves along it; the MP 40 dropped them) ending in a cap and the rear plate with the sling slot
// and the stock hinge; the cocking handle runs in a long slot on the LEFT of the tube (forward = bolt closed, as on an unloaded gun; the
// hook at the rear of the slot is the safety notch); ejection port on the right above the magazine housing; magazine housing with four
// pressed ribs and the release button on its left; bakelite (phenolic) lower housing with the ribbed front panel; steel grip frame with
// black ribbed grip panels; barrel nut, barrel with the resting bar under it (the hook keeps the barrel off a vehicle's edge); hooded front
// post, flip rear sight (fixed 100 m notch between two ears, the 200 m leaf folded forward). The folding stock is shown unfolded (folding is
// not a mechanic): two struts from the hinge and the butt loop (an oval steel loop across the gun, seen edge-on from the side).
// Proportions: overlay on the Wikimedia Commons photo "Maschinenpistole MP40.jpg" (Stefan Kuehn, CC BY-SA 3.0; a true side view, the butt
// loop edge-on), scaled to 833 mm butt to muzzle, aligned at the butt (refs-v06p.json 'mp40'); cross-checked with "MP 40 AYF 2.JPG"
// (Quickload, CC BY-SA 3.0, refs 'mp40_b'); docs/reports/v053-mp40.md.
// Measured (u, rel = height over the bore): tube top +0.68; barrel nut x 20.3-21.2; bands x 19.0-19.35, 16.6-17.0; magazine housing x 16.8-19.1
// (lower part 17.6-19.1) down to -2.14; magazine x 17.86-18.99, bottom -7.64; lower housing bottom -1.93 from x 16.5 back; trigger guard
// x 10.0-11.86, bottom -3.0; grip front edge (9.95, -2.3) to (8.43, -5.13), 28.5 deg rake; stock hinge (8.0, -1.25); strut centre -1.42 at
// x 7.4 to -2.6 at x 1.0; butt loop top (0, -0.95), bottom (0.75, -4.75); rear sight x 13.0-13.9, ears +0.98; front hood x 25.45-26.15, top
// +1.18; resting-bar hook x 24.2-25.2 down to -0.82; muzzle x 26.65.
if (want('mp40')) (() => {
  const Q = mk(7.75), { B, Y, y } = Q; const g = new G6('mp40');
  const SL = 0.92;   // sight line over the bore: front post top = bottom of the rear notch
  const RING = [0, 0, 0, 110], SHEEN = 12;
  /** straight bar between two side-view points p0 -> p1 (shape x, rel y), thickness t across the line, z range z */
  const seg = (name, tex, p0, p1, t, z) => {
    const a = [p0[0], y(p0[1])], b = [p1[0], y(p1[1])], L = Math.hypot(b[0] - a[0], b[1] - a[1]), ang = r3(Math.atan2(b[1] - a[1], b[0] - a[0]) * 180 / Math.PI);
    g.x(name, tex, [a[0], a[0] + L], [a[1] - t / 2, a[1] + t / 2], z, ['z', ang, [a[0], a[1], 8]]);
  };
  // ---- butt loop (edge-on from the side) and the two stock struts
  for (const [s, z] of [['l', [-0.66, -0.5]], ['r', [0.5, 0.66]]]) {
    seg('butt_loop_up_' + s, 'blued', [0.02, -0.98], [0.52, -2.62], 0.22, z);
    g.x('butt_loop_dn_' + s, 'blued', [0.5, 0.76], Y(-4.72, -2.55), z);   // the lower half of the loop is near-vertical (0.26 u lean over 2.1 u: inside the 0.3 u tolerance)
  }
  g.x('butt_loop_top', 'blued', [0.0, 0.26], Y(-1.08, -0.9), 0.66);
  g.x('butt_loop_bottom', 'blued', [0.5, 0.82], Y(-4.8, -4.62), 0.66);
  g.x('butt_pivot', 'gm', [0.55, 1.05], Y(-2.78, -2.42), 0.36);
  for (const [s, z] of [['l', [-0.7, -0.54]], ['r', [0.54, 0.7]]]) seg('stock_strut_' + s, 'blued', [0.8, -2.6], [7.85, -1.36], 0.3, z);
  // ---- rear plate (sling slot, stock hinge), receiver end cap
  g.dx('end_plate', 'blued', [7.6, 8.55], Y(-1.6, 0.28), 0.6, [['r', 'sn', [7.85, 8.3], Y(-0.05, 0.12), C.hole], ['r', 'sn', [7.6, 7.7], Y(-1.6, 0.28), C.seam]], { nograime: true, k: 2 });
  slab(g, 'end_plate_top', 'blued', [7.62, y(0.2)], [8.25, y(0.64)], 0.5, 0.58);
  g.x('end_plate_back', 'blued', [7.42, 7.62], Y(-1.55, -0.35), 0.52);
  seg('end_plate_low', 'blued', [7.84, -1.36], [8.54, -1.91], 0.6, 0.58);   // the lower rear corner rounds into the grip frame
  g.x('end_plate_foot', 'blued', [8.3, 8.6], Y(-2.05, -1.55), 0.56);
  discZ8(g, 'stock_hinge', 'gm', 8.0, y(-1.25), 0.4, [-0.76, 0.76]);
  discZ(g, 'stock_hinge_pin', 'steel', 8.0, y(-1.25), 0.16, [-0.8, 0.8]);
  octX(g, 'end_cap', 'blued', [8.5, 9.85], B, 0.71, { paint: tubePaint([[9.55, 9.62, RING]], SHEEN), k: 2 });
  // ---- receiver tube (smooth, no MP 38 grooves): the cocking slot on the left (with the safety notch), the ejection port on the right
  const TUBE = (kind, xx, yy, zz) => {
    const ops = tubePaint([], SHEEN)(kind, xx, yy, zz);
    if (kind === 'sn') {
      ops.push(['r', 'north', [11.7, 16.45], Y(0.03, 0.2), PORT], ['r', 'north', [11.7, 11.95], Y(0.2, 0.27), PORT]);   // slot, notch
      ops.push(['r', 'south', [17.2, 18.95], Y(-0.12, 0.27), PORT], ['r', 'south', [17.4, 18.7], Y(-0.06, 0.2), BOLT], ['r', 'south', [17.4, 18.7], Y(0.16, 0.2), BOLT_HI]);   // port, bolt
    }
    return ops;
  };
  octX(g, 'receiver', 'blued', [9.85, 19.0], B, 0.66, { paint: TUBE, k: 2 });
  octX(g, 'receiver_front', 'blued', [19.35, 20.3], B, 0.64, { paint: tubePaint([[19.95, 20.02, RING]], SHEEN), k: 2 });
  octX(g, 'band_front', 'blued', [19.0, 19.35], B, 0.7);
  octX(g, 'band_rear', 'blued', [16.6, 17.0], B, 0.7);
  // ---- barrel nut, barrel, resting bar, muzzle
  octX(g, 'barrel_nut', 'gm', [20.3, 21.2], B, 0.6, { paint: tubePaint([[20.3, 20.36, RING]], 8), k: 2 });
  octX(g, 'barrel_nut_cone', 'gm', [21.2, 21.45], B, 0.47);
  octX(g, 'barrel', 'blued', [21.45, 24.0], B, 0.37, { paint: tubePaint([], SHEEN), k: 2 });
  octX(g, 'barrel_front', 'blued', [24.0, 26.2], B, 0.33);
  octX(g, 'muzzle', 'gm', [26.2, 26.66], B, 0.36, { paint: tubePaint([[26.6, 26.66, [0, 0, 0, 200]]], 6), k: 4 });
  g.x('rest_bar', 'blued', [21.2, 24.35], Y(-0.56, -0.31), 0.14);
  g.x('rest_hook', 'blued', [24.2, 24.46], Y(-0.84, -0.3), 0.13);
  seg('rest_hook_front', 'blued', [25.25, -0.3], [24.3, -0.8], 0.24, 0.12);
  // ---- front sight: clamp on the barrel, hood (open front and back), post; rear sight: base with two ears, fixed 100 m leaf, 200 m leaf folded
  g.x('front_sight_base', 'blued', [25.45, 26.12], Y(0.22, 0.56), 0.3);
  hoodSight(g, 'front_hood', 'blued', [25.5, 26.05], y(0.56), y(1.1), y(1.18), 0.3, 0.07);
  g.x('front_sight', 'black', [25.72, 25.84], Y(0.5, SL), 0.06);
  g.x('rear_sight_base', 'blued', [13.0, 13.9], Y(0.6, 0.78), 0.32);
  g.x('rear_sight_wing_l', 'blued', [13.05, 13.85], Y(0.78, 0.98), [-0.32, -0.23]);
  g.x('rear_sight_wing_r', 'blued', [13.05, 13.85], Y(0.78, 0.98), [0.23, 0.32]);
  buckhornSight(g, 'rear_sight', 'black', [13.42, 13.5], y(0.78), y(SL), { hz: 0.2, nz: 0.07, depth: 0.07, horn: 0, diamond: false });
  g.x('rear_sight_leaf', 'blued', [13.52, 13.86], Y(0.78, 0.84), 0.17);
  // ---- magazine housing: upper block (release button on the left), the ribbed lower part, the lip
  const RIB = []; for (const yy of [-0.69, -1.05, -1.43, -1.8]) RIB.push(['sh', 'sn', [17.95, 18.85], Y(yy, yy + 0.1), 22], ['r', 'sn', [17.95, 18.85], Y(yy - 0.06, yy), [0, 0, 0, 90]]);
  g.dx('magwell_top', 'blued', [16.75, 19.1], Y(-1.25, -0.45), 0.52, RIB.filter((o) => o[3][1] > y(-1.25)), { nograime: true, k: 2 });
  g.dx('magwell', 'blued', [17.6, 19.1], Y(-2.08, -1.25), 0.5, RIB.filter((o) => o[3][0] < y(-1.2)), { nograime: true, k: 2 });
  g.x('magwell_lip', 'blued', [17.55, 19.17], Y(-2.2, -2.06), 0.55);
  discZ(g, 'mag_release', 'steel', 17.15, y(-0.95), 0.22, [-0.62, -0.52]);
  g.part('mag', [18.42, y(-4.0), 0], 'slides straight DOWN out of the magazine housing');
  g.dx('mag', 'blued', [17.86, 18.99], Y(-7.55, -0.6), 0.37, [['r', 'sn', [18.2, 18.28], Y(-7.3, -2.4), [0, 0, 0, 80]], ['r', 'sn', [18.58, 18.66], Y(-7.3, -2.4), [0, 0, 0, 80]],
    ['sh', 'sn', [18.28, 18.33], Y(-7.3, -2.4), 18], ['sh', 'sn', [18.66, 18.71], Y(-7.3, -2.4), 18]], { nograime: true, k: 2 });
  g.x('mag_base', 'steel', [17.82, 19.03], Y(-7.66, -7.55), 0.4);
  g.end();
  // ---- bakelite lower housing (ribbed front panel), steel grip frame, trigger guard, trigger, grip with black ribbed panels
  const BAKE = [['sh', 'sn', [8.5, 16.0], Y(-0.3, -0.15), 14], ['r', 'sn', [8.5, 16.0], Y(-1.0, -0.96), [0, 0, 0, 70]]];
  for (let i = 0; i < 7; i++) { const yy = -1.12 - i * 0.09; BAKE.push(['r', 'sn', [13.0, 16.0], Y(yy - 0.035, yy), [0, 0, 0, 90]]); }
  g.dx('lower', 'bake', [8.5, 16.0], Y(-1.93, -0.15), 0.68, BAKE, { k: 2 });
  g.x('lower_front', 'bake', [16.0, 16.6], Y(-1.33, -0.15), 0.67);
  seg('lower_corner', 'bake', [15.68, -1.81], [16.4, -1.09], 0.5, 0.66);   // the rounded front-lower corner (outer edge (16.0, -1.93) to (16.6, -1.33))
  g.x('trigger_housing', 'blued', [9.1, 12.0], Y(-2.08, -1.9), 0.4);
  g.x('guard_bottom', 'blued', [9.95, 11.6], Y(-3.0, -2.82), 0.16);
  seg('guard_front', 'blued', [11.85, -2.0], [11.55, -2.96], 0.2, 0.16);
  g.x('trigger', 'steel', [10.48, 10.68], Y(-2.55, -2.0), 0.1);
  seg('trigger_tip', 'steel', [10.6, -2.5], [10.4, -2.78], 0.18, 0.1);
  const GRIP = []; for (let i = 0; i < 12; i++) { const yy = -4.9 + i * 0.25; GRIP.push(['r', 'sn', [8.9, 10.0], Y(yy, yy + 0.08), [0, 0, 0, 120]]); }
  GRIP.push(['r', 'sn', [8.72, 8.9], Y(-5.5, -2.0), SCREW], ['r', 'sn', [10.0, 10.15], Y(-5.5, -2.0), SCREW], ['r', 'sn', [9.35, 9.55], Y(-3.6, -3.4), SCREW]);
  g.dx('pistol_grip', 'poly', [8.72, 10.15], Y(-5.55, -1.93), 0.5, GRIP, { rot: ['z', -28.5, [10.15, y(-1.93), 8]], nograime: true, k: 2 });
  g.x('grip_frame', 'blued', [8.0, 9.6], Y(-2.25, -1.9), 0.42);
  // ---- cocking handle, LEFT side, forward (bolt closed)
  g.part('charging_handle', [16.17, y(0.13), -0.9], 'slides straight BACK 4.4 u along the slot on the LEFT of the tube (cocks the open bolt)');
  g.x('charging_handle', 'steel', [16.04, 16.3], Y(0.04, 0.22), [-1.05, -0.55]);
  discZ(g, 'charging_handle_knob', 'gm', 16.17, y(0.13), 0.27, [-1.32, -1.02]);
  g.end();
  g.save({ muzzle: [26.66, B, 8], eject: [18.1, y(0.15), 8.7], optic: [13.4, y(0.7), 8], muzzleAttach: [26.66, B, 8], underbarrel: [22.5, y(-0.5), 8], magazine: [18.42, y(-2.2), 8] },
    { sight: [13.46, y(SL), 8], grip: 'pistol_grip', handguard: 'magwell', notes: 'support hand on the magazine housing (derive-anchors S.vgripL); cocking handle on the LEFT (part charging_handle); stock unfolded; no attachments' });
})();
// MP40-BLOCK-END
// MOSIN-BLOCK-START
// =====================================================================================================================================
// Mosin-Nagant M91/30 (v053-54r): the 1891 three-line rifle in its 1930 Red Army form (dragoon length, hooded front post, metric tangent
// rear sight), 7.62x54mmR. OAL 1232 mm = 39.42 u (without the bayonet), barrel 730 mm, 4.0 kg (en.wikipedia.org/wiki/Mosin-Nagant). Fixed
// 5-round box magazine filled from the top with a stripper clip pressed down through the guides of the rear receiver bridge; cock-on-opening
// bolt with a straight handle sticking out to the right, the cocking knob behind the receiver over the tang. Full-length birch / walnut stock
// with a straight wrist, two spring-held barrel bands, sling slots through the butt and the fore-end, cleaning rod under the barrel; the
// socket spike bayonet is an attachment (bayonet-mosin, muzzleAttach).
// Proportions: overlay on "Mosin-Nagant-9130.jpg" (Picanox, Wikimedia Commons, CC BY-SA 4.0; the whole rifle, muzzle included), scaled to
// 1232 mm butt to muzzle, aligned at the butt, levelled 0.64 deg (refs-v06p.json 'mosin'); the butt and magazine cross-checked on
// "M1891 30-rifle-USSR.jpg" (Josiah Purtlebaugh, CC BY 2.0; its muzzle is cut off, so the front half reads ~0.3 u long: 'mosin_b');
// docs/reports/v053-54r.md.
// Measured (u, rel = height over the bore): heel -1.79, toe -5.0, comb -1.3 from x 3 to 8 rising to -0.3 at the receiver (x 10.45); belly
// straight to -2.1 at x 10.4; cocking knob x 10.06-10.44; bolt handle root x 13.35; receiver ring x 15.5-17.3 top +0.4; trigger guard
// x 10.56-12.56; magazine x 12.5-16.95, bottom -2.65 at the rear (photo d: -2.81) rising to -1.65 at the front; rear sight x 18.85-21.65
// (notch end at the rear, top +0.7); handguard ring x 21.8-22.45; rear band x 22.5-22.8; mid stock bottom -1.6 rising to -1.08 at x 22.8;
// fore-end top +0.31, bottom -0.82; front band x 33.2-33.5; wood ends x 35.3 (cap 35.3-35.9); front sight hood x 37.95-38.5, top +0.92;
// cleaning rod head to x 38.63; muzzle x 39.42.
if (want('mosin')) (() => {
  const Q = mk(5.75), { B, Y, y } = Q; const g = new G6('mosin');
  const SL = 0.66;   // sight line over the bore: front post top; the rear notch is cut SL - 0.08 deep with its shoulders at SL + 0.03
  // ---- butt, straight wrist (the 'pistol_grip' box is the firing-hand anchor inside the wrist)
  stock(g, Q, { pad: 'blued', bx: 0.7, heel: -1.79, x1: 3.2, comb: -1.32, toe: -5.0, xb: 10.4, belly: -2.1, ct: 1.7, w: 0.7, seed: 9 });
  slab(g, 'stock_comb2', 'wood', [3.1, y(-1.3)], [8.05, y(-1.3)], 1.4, 0.7);
  slab(g, 'stock_wrist_top', 'wood', [8.0, y(-1.31)], [10.5, y(-0.3)], 0.9, 0.6);
  g.dx('stock_wrist', 'wood', [7.6, 10.45], Y(-2.08, -1.3), 0.6, GR(10));
  g.dx('pistol_grip', 'wood', [8.6, 10.0], Y(-2.18, -1.15), 0.58, GR(11));   // firing-hand anchor (the wrist itself: the M91/30 has no grip)
  for (const [s, z] of [['l', [-0.71, -0.69]], ['r', [0.69, 0.71]]]) {   // rear sling slot through the butt, steel-lined
    g.x('sling_slot_butt_' + s, 'steel', [4.75, 5.65], Y(-2.78, -2.52), z);
    g.x('sling_slot_butt_hole_' + s, 'black', [4.85, 5.55], Y(-2.72, -2.58), [z[0] + (s === 'l' ? -0.01 : 0.01), z[1] + (s === 'l' ? -0.01 : 0.01)]);
  }
  // ---- tang, receiver body with the charger guides of the rear bridge, loading port, round receiver ring
  g.x('tang', 'blued', [10.4, 13.2], Y(-0.45, -0.27), 0.27);
  g.x('tang_screw', 'gm', [11.2, 11.5], Y(-0.26, -0.24), 0.1);
  g.x('receiver_l', 'blued', [13.2, 15.5], Y(-0.5, 0.32), [-0.42, -0.22]);
  g.x('receiver_r', 'blued', [13.2, 15.5], Y(-0.5, -0.06), [0.22, 0.42]);   // the right wall stays low: the bolt shows in the port
  g.x('receiver_floor', 'blued', [13.2, 15.5], Y(-0.55, -0.27), 0.22);
  g.x('charger_guide_l', 'blued', [13.55, 14.05], Y(-0.06, 0.42), [-0.44, -0.2]);   // the clip slides down between the two cheeks
  g.x('charger_guide_r', 'blued', [13.55, 14.05], Y(-0.06, 0.42), [0.2, 0.44]);
  g.ro('receiver_ring', 'blued', [15.5, 17.3], B, 0.42);
  g.x('receiver_flat', 'blued', [15.6, 17.2], Y(0.34, 0.4), 0.26);   // the hex-receiver top flat
  g.ro('barrel_shank', 'blued', [17.3, 18.9], B, 0.36);
  // ---- bolt (bright): cocking knob, body, straight handle with the ball knob sticking out to the right
  g.part('bolt', [13.35, B, 0], 'the straight handle lifts 90 deg about the bore axis (X), cocking the striker, then the bolt slides straight back 3.0 u');
  g.ro('bolt_body', 'steel', [10.44, 15.5], B, 0.24);
  g.ro('bolt_cock', 'steel', [10.06, 10.44], y(-0.03), 0.28);   // cocking knob
  g.x('bolt_cock_grip', 'knurl', [10.12, 10.38], [y(-0.33), y(0.27)], 0.12);
  const HR = ['x', 6, [13.35, B, 8]];   // the handle stands out nearly level (rotationX > 0 turns +Z down)
  g.x('bolt_stem', 'steel', [13.22, 13.48], [B - 0.1, B + 0.1], [0.22, 1.6], HR);
  g.x('bolt_knob', 'steel', [13.07, 13.63], [B - 0.2, B + 0.2], [1.5, 2.06], HR);
  g.x('bolt_knob_b', 'steel', [13.15, 13.55], [B - 0.28, B + 0.28], [1.56, 2.0], HR);
  g.end();
  // ---- wood: fore-end round the action, the deep middle section to the rear band, the slim fore-end and upper handguard to the cap
  g.dx('stock_fore_rear', 'wood', [10.45, 17.0], Y(-1.7, -0.05), 0.56, GR(13));
  g.dx('stock_fore_mid', 'wood', [17.0, 22.8], Y(-1.08, 0.02), 0.54, GR(15));
  g.dx('forend_belly_rear', 'wood', [17.0, 22.8], Y(-1.08, -0.5), 0.54, GR(17), { rot: ['z', 5.1, [22.8, y(-1.08), 8]], nograime: true });   // -1.6 at the rear, -1.08 at the band
  g.dx('forend', 'wood', [22.8, 35.3], Y(-0.82, 0.02), 0.48, GR(19));
  g.dx('handguard', 'wood', [22.45, 35.3], Y(0.0, 0.31), 0.36, GR(21));
  for (const [s, z] of [['l', [-0.57, -0.55]], ['r', [0.55, 0.57]]]) {   // the long steel-lined finger groove / slot ahead of the receiver
    g.x('stock_slot_' + s, 'steel', [15.9, 19.3], Y(-0.5, -0.2), z);
    g.x('stock_slot_in_' + s, 'black', [16.05, 19.15], Y(-0.44, -0.26), [z[0] + (s === 'l' ? -0.01 : 0.01), z[1] + (s === 'l' ? -0.01 : 0.01)]);
  }
  for (const [s, z] of [['l', [-0.5, -0.48]], ['r', [0.48, 0.5]]]) {
    g.x('sling_slot_' + s, 'black', [23.4, 24.3], Y(-0.42, -0.28), z);   // front sling slot through the fore-end
    g.x('forend_escutcheon_' + s, 'brass', [30.4, 31.1], Y(-0.5, -0.4), z);
  }
  // ---- rear sight: the base on the barrel, the leaf hinged at its front and laid back, the notch on its rear end, the slider
  g.x('rear_sight_base', 'blued', [18.85, 21.65], Y(0.15, 0.44), 0.32);
  g.x('rear_sight_leaf', 'blued', [19.0, 21.4], Y(0.44, 0.52), 0.17);
  buckhornSight(g, 'rear_sight', 'blued', [18.9, 18.98], y(0.44), y(SL), { hz: 0.24, nz: 0.08, depth: 0.08, horn: 0, diamond: false });
  g.x('rear_sight_slider', 'blued', [19.9, 20.35], Y(0.42, 0.6), 0.3);
  g.x('rear_sight_hinge', 'blued', [21.05, 21.6], Y(0.44, 0.62), 0.22);
  g.ro('barrel_rs', 'blued', [21.6, 21.85], B, 0.34);
  g.ro('handguard_ring', 'steel', [21.8, 22.45], B, 0.38);
  // ---- bands, fore-end cap, cleaning rod, bare barrel, hooded front post
  g.x('band_rear', 'blued', [22.5, 22.8], Y(-1.14, 0.38), 0.55);
  g.x('band_front', 'blued', [33.2, 33.5], Y(-0.88, 0.36), 0.5);
  g.x('forend_cap', 'blued', [35.3, 35.9], Y(-0.68, 0.3), 0.36);
  g.x('rod_stop', 'blued', [35.9, 36.5], Y(-0.8, -0.35), 0.16);
  g.x('cleaning_rod', 'steel', [36.5, 38.45], Y(-0.76, -0.58), 0.09);
  g.x('cleaning_rod_head', 'steel', [38.45, 38.63], Y(-0.8, -0.54), 0.13);
  g.ro('barrel', 'blued', [35.9, 39.3], B, 0.24);
  g.ro('muzzle', 'blued', [39.3, 39.42], B, 0.25);
  g.x('front_sight_base', 'blued', [37.9, 38.55], Y(0.15, 0.36), 0.2);
  hoodSight(g, 'front_hood', 'blued', [37.95, 38.5], y(0.3), y(0.84), y(0.92), 0.27, 0.06);
  g.x('front_sight', 'black', [38.16, 38.28], Y(0.36, SL), 0.06);   // the post: its top is the sight line
  // ---- trigger guard and the magazine box in one piece under the action
  g.x('guard_bottom', 'blued', [10.56, 12.6], Y(-2.85, -2.67), 0.15);
  g.x('guard_rear', 'blued', [10.56, 10.76], Y(-2.85, -1.6), 0.15);
  g.x('trigger', 'gm', [11.2, 11.42], Y(-2.63, -1.6), 0.1);
  g.x('guard_plate', 'blued', [10.5, 12.6], Y(-1.82, -1.68), 0.36);
  g.dx('mag', 'blued', [12.5, 16.95], Y(-1.95, -1.62), 0.42, [['r', 'sn', [15.2, 15.27], Y(-2.0, -1.68), C.seam]], { nograime: true });
  g.x('mag_base', 'blued', [12.6, 16.6], Y(-2.65, -1.9), 0.42, ['z', 12.8, [12.6, y(-2.65), 8]]);   // the floor plate rises to the front
  // ---- the stripper clip and its five rounds: at rest inside the magazine and the wood (never seen); the charger clip lifts them into the
  // guides of the bridge (+0.3, +2.29) and the thumb strips the rounds down into the magazine
  const CL = 53.7 * 0.032, TL = (77.16 - 53.7) * 0.032;
  g.part('charger', [13.29, y(-1.16), 0], 'hidden at rest; the insert clip lifts it into the bridge guides (+0.3, +2.29) and hides it after the rounds are stripped');
  g.x('charger_clip', 'brass', [13.25, 13.33], Y(-2.05, -0.3), 0.2);
  g.end();
  g.part('round_load', [14.55, y(-1.16), 0], 'hidden at rest in the magazine; the insert clip lifts the five rounds into the guides and the thumb presses them down');
  for (let i = 0; i < 5; i++) cart(g, 'round_load' + (i ? '_' + i : ''), 13.33, CL, TL, y(-0.48 - 0.34 * i), 0, 0.17);
  g.end();
  g.save({ muzzle: [39.42, B, 8], eject: [14.8, y(0.3), 8.6], optic: [14.6, y(0.7), 8], muzzleAttach: [39.42, B, 8], underbarrel: [27, y(-1.0), 8], magazine: [14.6, y(-2.0), 8] },
    { sight: [18.94, y(SL), 8], grip: 'pistol_grip', handguard: 'forend', notes: 'stripper-clip bolt action: parts bolt (action + handle), charger and round_load (hidden at rest); attachment: the spike bayonet on muzzleAttach' });
})();
// MOSIN-BLOCK-END
// SVD-BLOCK-START
// =====================================================================================================================================
// SVD Dragunov (v053-54r): Snayperskaya Vintovka Dragunova, adopted 1963, 7.62x54mmR. OAL 1225 mm = 39.2 u (with the flash hider), barrel
// 620 mm, 4.3 kg with the scope (en.wikipedia.org/wiki/SVD_(rifle)). Short-stroke gas piston over the barrel, rotating bolt in an AK-pattern
// receiver with the charging handle on the right; 10-round detachable box magazine (ribbed steel); skeleton "thumbhole" stock with a
// removable cheek rest; wooden handguard with three upper and three lower vent slots per side; long slotted flash hider; backup tangent rear
// sight on the handguard retainer and a hooded front post on the front sight base. The PSO-1 4x24 sight is integral here (side mount on the
// left receiver rail; the reticle is the ADS overlay textures/gui/pso1-overlay.png, guns.svd.adsOverlay).
// Proportions: overlay on "SVD Dragunov.jpg" (Hokos, Wikimedia Commons, CC BY-SA 4.0), mirrored, scaled to 1225 mm butt to muzzle, aligned at
// the butt, levelled 0.67 deg (refs-v06p.json 'svd'); docs/reports/v053-54r.md.
// Measured (u, rel = height over the bore): butt -0.22 to -3.72, sling slot in the butt x 0.8-1.45; cheek rest x 2.2-6.15 top +0.52; thumbhole
// x 3.9-7.1 between -1.0 and -2.75; lower bar bottom -3.5; grip bottom -3.9 at x 7.1-8.6, its front edge up to (9.75, -1.4); receiver x 7.9-
// 17.05, cover top +0.81, bottom -1.25; trigger guard x 9.75-11.4 bottom -2.44; magazine x 13.2-16.05, bottom -4.0 at the rear, -3.45 at the
// front; handguard x 17.5-26.06, top +1.1, bottom -0.81 to -0.6; gas tube +0.66 to the gas block (x 28.75-29.5); front sight x 35.2-36.12, hood
// top +1.55; flash hider x 36.5-39.2, r 0.32. PSO-1 axis +2.08: eyecup x 5.3, body x 9.75-14.9, elevation drum top +3.25, objective to x 18.9 (r 0.8).
if (want('svd')) (() => {
  const Q = mk(5.0), { B, Y, y } = Q; const g = new G6('svd');
  const SLI = 1.25;          // backup iron sight line (rear notch bottom + 0.08, front post top)
  const SC = y(2.08);        // PSO-1 optical axis (centred over the bore)
  // ---- skeleton stock: butt with the sling slot, cheek rest on the comb, thumbhole, lower bar, raked grip
  g.x('butt_pad', 'rubber', [0, 0.22], Y(-3.72, -0.22), 0.62);
  g.dx('stock_butt', 'woodg', [0.22, 0.8], Y(-3.72, -0.22), 0.6, GR(5));
  g.dx('stock_butt_top', 'woodg', [0.8, 1.45], Y(-0.88, -0.22), 0.6, GR(6));
  g.dx('stock_butt_bot', 'woodg', [0.8, 1.45], Y(-3.68, -2.44), 0.6, GR(7));
  g.dx('stock_mid', 'woodg', [1.45, 3.9], Y(-3.58, -0.22), 0.58, GR(8));
  g.dx('stock_comb', 'woodg', [3.9, 9.75], Y(-1.0, -0.22), 0.5, GR(9));
  g.dx('stock_lower', 'woodg', [3.9, 7.1], Y(-3.5, -2.75), 0.45, GR(10), { nograime: true });
  g.dx('stock_grip_rear', 'woodg', [7.0, 8.6], Y(-3.87, -1.0), 0.5, GR(11));
  g.dx('stock_neck', 'woodg', [7.0, 9.8], Y(-1.6, -0.9), 0.5, GR(12), { nograime: true });
  g.dx('pistol_grip', 'woodg', [7.6, 8.6], Y(-3.9, -1.0), 0.5, GR(13), { rot: ['z', -25.6, [8.6, y(-3.9), 8]] });   // firing-hand anchor; front edge (8.6, -3.9) to (9.85, -1.28)
  g.x('cheek_rest', 'rubber', [2.2, 6.0], Y(-0.22, 0.52), 0.48);
  g.x('cheek_rest_nose', 'rubber', [6.0, 6.15], Y(-0.22, 0.4), 0.44);
  g.x('cheek_rest_clamp', 'blued', [3.8, 4.5], Y(-0.98, -0.5), [-0.53, -0.5]);
  // ---- receiver, top cover, left scope rail, selector lever (right), magazine well and catch, trigger guard
  g.dx('receiver', 'blued', [7.9, 17.05], Y(-1.25, 0.55), 0.45, [
    ['r', 'south', [12.3, 15.0], Y(-0.1, 0.5), PORT], ['r', 'south', [12.5, 14.8], Y(0.05, 0.35), BOLT], ['r', 'south', [12.5, 14.8], Y(0.3, 0.35), BOLT_HI],
    ['r', 'north', [9.3, 11.0], Y(0.12, 0.22), C.seam], ['r', 'north', [9.3, 11.0], Y(-0.3, -0.2), C.seam], ['r', 'north', [14.8, 16.8], Y(-0.3, -0.2), C.seam],
    ['r', 'sn', [7.9, 17.05], Y(0.45, 0.55), C.seam], ['r', 'sn', [16.2, 16.3], Y(-1.25, 0.45), C.seam]], { nograime: true });
  g.x('receiver_cover', 'blued', [8.0, 17.05], Y(0.55, 0.76), 0.43);
  g.x('receiver_cover_top', 'blued', [8.1, 17.0], Y(0.76, 0.81), 0.3);
  g.x('cover_latch', 'gm', [7.75, 8.05], Y(0.15, 0.6), 0.2);
  g.x('scope_rail', 'blued', [11.2, 14.5], Y(-0.65, 0.3), [-0.6, -0.45]);
  g.x('selector', 'gm', [9.2, 13.2], Y(0.05, 0.28), [0.45, 0.52]);
  g.x('selector_tab', 'gm', [9.2, 9.7], Y(-0.35, 0.28), [0.45, 0.53]);
  g.x('mag_trunk', 'blued', [13.05, 16.1], Y(-1.45, -1.2), 0.46);
  g.x('mag_catch', 'gm', [12.6, 13.08], Y(-1.95, -1.25), 0.18);
  g.x('guard_bottom', 'blued', [9.75, 11.4], Y(-2.44, -2.3), 0.12);
  g.x('guard_front', 'blued', [11.25, 11.4], Y(-2.44, -1.25), 0.12);
  g.x('trigger', 'gm', [10.1, 10.35], Y(-2.1, -1.25), 0.1);
  // ---- magazine (ribbed steel, 10 rounds): AK-style, rocks out forward and down
  g.part('mag', [14.6, y(-2.5), 0], 'rocks forward about the front lug and drops out (AK pattern; the generic rifle magazine clips)');
  g.dx('mag', 'blued', [13.2, 16.0], Y(-3.5, -1.0), 0.4, [['grid', 'sn', [13.45, 15.8], Y(-3.25, -1.45), 0.62, 0.95, 0.42, 0.7, C.seam]], { nograime: true });
  g.x('mag_base', 'blued', [13.25, 16.05], Y(-3.45, -2.9), 0.42, ['z', 11.7, [16.05, y(-3.45), 8]]);   // the bottom rises to the front
  g.end();
  // ---- charging handle on the right of the bolt carrier
  g.part('charging_handle', [15.3, y(0.25), 0.7], 'slides straight BACK 3.0 u along the right of the receiver (AK pattern)');
  g.x('charging_handle', 'steel', [15.05, 15.55], Y(0.12, 0.38), [0.45, 0.95]);
  g.x('charging_handle_knob', 'steel', [14.95, 15.65], Y(0.05, 0.45), [0.8, 1.05]);
  g.end();
  // ---- backup rear sight on the rear handguard retainer (tangent leaf, notch at its rear end)
  g.x('handguard_retainer_rear', 'blued', [17.05, 17.5], Y(-0.95, 1.12), 0.62);
  g.x('rear_sight_base', 'blued', [16.95, 17.6], Y(0.81, 1.0), 0.32);
  buckhornSight(g, 'rear_sight', 'blued', [17.0, 17.08], y(1.0), y(SLI), { hz: 0.2, nz: 0.06, depth: 0.08, horn: 0, diamond: false });
  g.x('rear_sight_leaf', 'blued', [17.08, 18.9], Y(1.12, 1.2), 0.17);
  g.x('rear_sight_slider', 'blued', [17.7, 18.1], Y(1.1, 1.28), 0.26);
  // ---- handguard (two wood halves round the gas tube) with the vent slots, front retainer, gas tube and block, barrel
  const SLOT = [];
  for (const [a, b] of [[21.5, 22.3], [23.2, 24.0], [25.0, 25.8]]) SLOT.push(['r', 'sn', [a, b], Y(0.35, 0.53), PORT]);
  for (const [a, b] of [[20.6, 21.45], [22.3, 23.2], [24.1, 24.95]]) SLOT.push(['r', 'sn', [a, b], Y(-0.1, 0.08), PORT]);
  g.dx('forend', 'woodg', [17.5, 26.06], Y(-0.6, 0.9), 0.6, [...GR(15), ...SLOT]);   // support-hand anchor
  g.dx('handguard_top', 'woodg', [17.5, 26.06], Y(0.9, 1.1), 0.46, GR(17), { nograime: true });
  g.dx('forend_belly', 'woodg', [17.5, 26.0], Y(-0.6, -0.2), 0.58, GR(19), { rot: ['z', 1.42, [26.0, y(-0.6), 8]], nograime: true });   // -0.81 at the rear
  g.x('handguard_retainer_front', 'blued', [26.06, 26.5], Y(-0.65, 1.1), 0.58);
  g.ro('gas_tube', 'gm', [26.5, 28.0], y(0.66), 0.2);
  g.ro('gas_regulator', 'gm', [28.0, 28.95], y(0.66), 0.24);
  g.x('gas_block', 'blued', [28.75, 29.5], Y(-0.36, 0.86), 0.3);
  g.x('sling_swivel_front', 'steel', [28.55, 28.95], Y(-0.75, -0.3), 0.06);
  g.ro('barrel', 'blued', [17.05, 36.55], B, 0.27);
  // ---- front sight base, hooded post, bayonet lug, slotted flash hider
  g.x('front_sight_base', 'blued', [35.2, 36.12], Y(-0.56, 0.6), 0.3);
  g.x('bayonet_lug', 'blued', [35.25, 35.6], Y(-0.75, -0.5), 0.12);
  hoodSight(g, 'front_hood', 'blued', [35.45, 36.1], y(0.6), y(1.45), y(1.55), 0.3, 0.07);
  g.x('front_sight', 'black', [35.72, 35.84], Y(0.6, SLI), 0.06);
  g.ro('flash_hider_collar', 'blued', [36.5, 37.0], B, 0.35);
  g.ro('flash_hider', 'blued', [37.0, 39.2], B, 0.32);
  g.x('flash_slot_l', 'black', [37.4, 38.95], Y(-0.05, 0.05), [-0.33, -0.32]);
  g.x('flash_slot_r', 'black', [37.4, 38.95], Y(-0.05, 0.05), [0.32, 0.33]);
  g.x('flash_slot_t', 'black', [37.4, 38.95], Y(0.32, 0.33), 0.05);
  // ---- PSO-1 4x24 on its side mount (left rail): eyecup, eyepiece, body with the elevation drum (top) and windage knob (left), objective
  // v0.600 fix: the eyecup is a rubber ring (four strips) around a dark eyepiece lens recessed 0.67 u inside it; the old flush glass-lens
  // octagon was a bright cyan "+" next to the ammo counter in every non-ADS first-person frame
  g.x('scope_eyecup_t', 'rubber', [5.3, 6.0], [SC + 0.42, SC + 0.8], 0.62);
  g.x('scope_eyecup_b', 'rubber', [5.3, 6.0], [SC - 0.8, SC - 0.42], 0.62);
  g.x('scope_eyecup_l', 'rubber', [5.3, 6.0], [SC - 0.42, SC + 0.42], [-0.8, -0.42]);
  g.x('scope_eyecup_r', 'rubber', [5.3, 6.0], [SC - 0.42, SC + 0.42], [0.42, 0.8]);
  g.ro('scope_eyecup_neck', 'rubber', [6.0, 6.45], SC, 0.74);
  g.ro('scope_eyepiece', 'black', [6.45, 8.6], SC, 0.68);
  g.ro('scope_eyepiece_ring', 'black', [7.0, 7.12], SC, 0.71);
  g.ro('scope_eyepiece_ring2', 'black', [7.75, 7.87], SC, 0.71);
  g.ro('scope_tube_rear', 'black', [8.6, 9.75], SC, 0.42);
  g.x('scope_body', 'black', [9.75, 14.9], [SC - 0.63, SC + 0.64], 0.62);
  g.x('scope_turret_elev', 'black', [12.2, 13.0], [SC + 0.64, SC + 1.12], 0.4);
  g.x('scope_turret_elev_cap', 'knurl', [12.25, 12.95], [SC + 1.12, SC + 1.17], 0.35);
  g.x('scope_turret_wind', 'black', [13.0, 13.45], [SC + 0.17, SC + 0.63], [-0.95, -0.62]);
  g.x('scope_turret_wind_cap', 'knurl', [13.04, 13.41], [SC + 0.21, SC + 0.59], [-1.0, -0.95]);
  g.ro('scope_objective_cone', 'black', [14.9, 15.6], SC, 0.68);
  g.ro('scope_objective', 'black', [15.6, 18.0], SC, 0.78);
  g.ro('scope_sunshade', 'black', [18.0, 18.9], SC, 0.88);
  // v0.600 fix: dark coated glass with one small glint (front and rear), not the saturated glass-lens tile
  g.dx('scope_lens', 'black', [18.9, 18.92], [SC - 0.5, SC + 0.5], 0.5, [['full', 'east', [34, 52, 66, 255]], ['r', 'east', [-0.35, -0.1], [SC + 0.1, SC + 0.35], [110, 135, 150, 255]]], { nograime: true, noedge: true });
  g.dx('scope_lens_rear', 'black', [5.97, 6.0], [SC - 0.42, SC + 0.42], 0.42, [['full', 'west', [22, 32, 40, 255]], ['r', 'west', [-0.3, -0.12], [SC + 0.12, SC + 0.3], [80, 98, 108, 255]]], { nograime: true, noedge: true });
  g.x('scope_mount_bar', 'blued', [11.05, 14.6], [y(1.2), SC - 0.6], [-0.75, 0.0]);
  g.x('scope_mount_rear', 'blued', [11.05, 12.0], Y(-0.95, 1.25), [-0.75, -0.6]);
  g.x('scope_mount_front', 'blued', [13.6, 14.6], Y(-0.6, 1.25), [-0.75, -0.6]);
  g.x('scope_mount_lever', 'blued', [11.3, 12.6], Y(0.2, 0.45), [-0.82, -0.75]);
  g.x('scope_mount_screw', 'chrome', [11.35, 11.6], Y(-0.28, -0.03), [-0.78, -0.75]);
  g.x('scope_mount_screw2', 'chrome', [13.85, 14.1], Y(-0.28, -0.03), [-0.78, -0.75]);
  g.save({ muzzle: [39.2, B, 8], eject: [13.6, y(0.3), 8.6], optic: [12.5, SC, 8], muzzleAttach: [39.2, B, 8], underbarrel: [22, y(-0.9), 8], magazine: [14.6, y(-2.5), 8] },
    { sight: [5.3, SC, 8], grip: 'pistol_grip', handguard: 'forend', notes: 'semi-auto, AK-pattern action: parts mag (mag, mag_base) and charging_handle; integral PSO-1 (ADS = the pso1 overlay); no attachments' });
})();
// SVD-BLOCK-END
// KAR98K-BLOCK-START
// =====================================================================================================================================
// Mauser Karabiner 98k (v053-mauser): the German service rifle adopted on 21 June 1935, 7.92x57mm Mauser. OAL 1110 mm = 35.52 u, barrel
// 600 mm = 19.2 u (bolt face at x 16.32), 3.7-4.1 kg, sight radius 500 mm (en.wikipedia.org/wiki/Karabiner_98k). Mauser 98 action:
// two front locking lugs, the bolt turns 90 deg and runs back about 3.3 u; the handle is TURNED DOWN (bent towards the stock, the knob in a
// relief cut in the wood). 5 rounds in the internal staggered magazine under a flush floorplate, filled from a 5-round stripper clip
// (Ladestreifen) in the guides at the front of the receiver bridge; closing the bolt throws the empty clip out. Semi-pistol-grip stock with
// the sling slot and the disassembly disc in the butt, the upper handguard from the rear sight to the lower band, the H-shaped nose cap
// with the bayonet lug under the barrel and the cleaning rod below it. Tangent rear sight (V notch, 100-2000 m) on the barrel ahead of the
// receiver ring, the leaf hinged at its front end, the notch at the rear end; barleycorn front post on a ramp band, under the sheet-steel
// hood fitted from 1939.
// Proportions: overlay on the Armemuseum photo "Kar 98K - AM.021488" (Wikimedia Commons, public domain; the lower view of the two, muzzle
// left), scaled to 1110 mm butt to muzzle, aligned at the butt, levelled 2.29 deg (refs-v06p.json 'kar98k'); docs/reports/v053-mauser.md.
// Measured (u, rel = height over the bore): butt heel -1.46, toe -5.1, comb -0.70 at x 6.9 dipping to -0.95 at the wrist (x 7.9) and rising
// to -0.29 at x 10.3; grip bottom -3.03 at x 8.1; receiver ring x 15.82-17.28, top +0.61; thumb cut x 14.2-15.82; bridge x 11.8-14.2;
// cocking piece rear x 9.34; stock bottom -1.55 under the magazine; rear sight base x 18.85-21.85 (notch +0.66 at x 18.95); handguard top
// +0.55; lower band x 26.95-27.4; nose cap x 29.9-31.3 (+0.3 / -0.9); lug x 31.4-32.6 (-0.41); cleaning rod tip x 34.8 (-0.62); front
// post top +0.66 at x 34.9.
SKINNED.add('kar98k');
if (want('kar98k')) (() => {
  const Q = mk(5.6), { B, Y, y } = Q; const g = new G6('kar98k');
  const SL = 0.66;   // sight line over the bore: front post top = rear V-notch bottom (the tangent leaf laid down at 100 m)
  // ---- butt, wrist, semi-pistol grip (steel butt plate; sling slot and the disassembly disc on the side of the butt)
  // the butt plate SLANTS (the toe 0.52 u ahead of the heel, as in the photo), so the butt is built here instead of with stock(): the plate is a
  // slab along heel H -> toe T, a wood core behind it, the comb and belly slabs (their ends stay inside the plate and the core) and a filler
  const D = 180 / Math.PI, H = [0.1, -1.45], T = [0.62, -5.15], W = 0.74;
  const wslab = (name, a, b, t, seed, z) => { const L = Math.hypot(b[0] - a[0], b[1] - a[1]), ang = r3(Math.atan2(b[1] - a[1], b[0] - a[0]) * D);
    g.dx(name, 'wood', [a[0], a[0] + L], [y(a[1]) - t, y(a[1])], z || W, GR(seed), { rot: ['z', ang, [a[0], y(a[1]), 8]] }); };
  slab(g, 'butt_plate', 'blued', [T[0], y(T[1])], [H[0], y(H[1])], 0.22, 0.76);   // steel butt plate (its thickness runs forward from the line)
  { const L = Math.hypot(H[0] - T[0], H[1] - T[1]), u = [(H[0] - T[0]) / L, (H[1] - T[1]) / L], n = [-u[1], u[0]].map(v => -v);   // up the plate, into the stock
    const at = (p, s) => [p[0] + 0.22 * n[0] + s * u[0], p[1] + 0.22 * n[1] + s * u[1]];
    wslab('stock_butt', at(T, 0.33), at(H, -0.15), 1.3, 9); }                          // the core behind the plate (shortened so its corners stay inside)
  { const a1 = Math.atan((-0.72 - H[1]) / (6.9 - H[0])), Lc = (6.9 - 0.2) / Math.cos(a1);   // comb: heel -> -0.72 at x 6.9, 1.4 thick
    g.dx('stock_comb', 'wood', [6.9 - Lc, 6.9], [y(-0.72) - 1.4, y(-0.72)], W, GR(11), { rot: ['z', r3(a1 * D), [6.9, y(-0.72), 8]] }); }
  { const a2 = Math.atan((-3.0 - T[1]) / (7.6 - T[0])), Lb = (7.6 - 0.84) / Math.cos(a2);   // belly: toe -> -3.0 at x 7.6, 1.4 thick
    g.dx('stock_belly', 'wood', [7.6 - Lb, 7.6], [y(-3.0), y(-3.0) + 1.4], W, GR(13), { rot: ['z', r3(a2 * D), [7.6, y(-3.0), 8]] }); }
  g.dx('stock_butt_fill', 'wood', [1.3, 5.2], Y(-3.6, -2.45), 0.72, GR(15));       // fills between the comb and belly slabs
  discZ(g, 'butt_disc', 'steel', 4.16, y(-2.39), 0.3, [0.74, 0.78]);          // the bolt-disassembly disc (a steel washer with a hole)
  discZ(g, 'butt_disc_hole', 'black', 4.16, y(-2.39), 0.1, [0.78, 0.79]);
  g.x('sling_slot', 'black', [5.68, 5.92], [y(-2.35), y(-1.6)], [0.74, 0.76]);   // the sling slot through the butt (both sides)
  g.x('sling_slot_l', 'black', [5.68, 5.92], [y(-2.35), y(-1.6)], [-0.76, -0.74]);
  slab(g, 'stock_wrist_top', 'wood', [6.8, y(-0.72)], [7.9, y(-0.95)], 0.9, 0.6);    // the comb dips into the wrist ...
  slab(g, 'stock_wrist_rise', 'wood', [7.85, y(-0.95)], [10.45, y(-0.25)], 0.9, 0.6);   // ... and rises to the receiver tang
  g.dx('stock_wrist', 'wood', [7.2, 10.45], Y(-2.45, -1.1), 0.6, GR(9));
  g.dx('pistol_grip', 'wood', [7.35, 9.0], Y(-3.08, -1.3), 0.58, GR(17));   // firing-hand anchor: the flat-bottomed semi-pistol grip
  g.dx('pistol_grip_nose', 'wood', [8.85, 9.45], Y(-2.72, -1.5), 0.56, GR(19));   // its front curving up to the guard
  // ---- receiver: tang, bridge with the stripper-clip guides, thumb cut, ring; the walls sit in the wood
  g.x('receiver_tang', 'blued', [9.9, 11.0], Y(-0.42, -0.2), 0.24);
  // the port runs 13.25-15.88 (2.63 u = 82 mm: room for the 80.6 mm round), the bridge 11.8-13.25 (photo: 11.8-13.3, top +0.53)
  g.dx('receiver_bridge', 'blued', [11.8, 13.25], Y(-0.45, 0.45), 0.44, [['r', 'sn', [13.0, 13.25], Y(0.2, 0.45), PORT]], { nograime: true });
  g.x('receiver_bridge_top', 'blued', [11.85, 13.2], Y(0.45, 0.53), 0.3);   // rounded top of the bridge
  g.x('clip_guide_l', 'blued', [13.0, 13.3], Y(0.25, 0.55), [-0.34, -0.15]);  // the stripper-clip guide: two cheeks with the slot between them
  g.x('clip_guide_r', 'blued', [13.0, 13.3], Y(0.25, 0.55), [0.15, 0.34]);
  g.x('receiver_l', 'blued', [13.25, 15.88], Y(-0.45, 0.12), [-0.44, -0.24]);  // the left wall with the thumb cut
  g.x('receiver_r_front', 'blued', [13.25, 15.88], Y(-0.45, 0.3), [0.24, 0.44]); // the right wall (loading / ejection port above it)
  g.x('receiver_floor', 'blued', [13.25, 15.88], Y(-0.5, -0.27), 0.24);
  g.ro('receiver_ring', 'blued', [15.88, 17.28], B, 0.57);
  g.x('bolt_stop', 'steel', [11.9, 13.0], Y(0.0, 0.32), [-0.5, -0.44]);        // the bolt stop on the left of the bridge (bright in the photo)
  // ---- bolt: body, sleeve (shroud) with the wing safety, cocking piece; the turned-down handle at the rear, behind the bridge
  g.part('bolt', [11.1, B, 0], 'the handle lifts 90 deg about the bore axis (X), then the bolt slides straight back 3.3 u');
  g.ro('bolt_body', 'steel', [10.6, 16.3], B, 0.28);
  g.ro('bolt_sleeve', 'blued', [9.75, 10.65], B, 0.31);
  g.x('bolt_cock', 'blued', [9.34, 9.8], [B - 0.3, B + 0.18], 0.2);            // cocking piece
  g.x('bolt_safety', 'steel', [9.95, 10.3], [B + 0.05, B + 0.17], [-0.62, -0.12]); // the wing safety laid to the left = fire (upright it would stand in the sight line: AutoShot round 1)
  const HR = ['x', 48, [11.1, B, 8]];   // the handle is bent down: about 48 deg below the horizontal at rest (rotationX > 0 turns +Z down)
  g.x('bolt_stem', 'steel', [10.92, 11.26], [B - 0.1, B + 0.1], [0.24, 1.42], HR);
  g.x('bolt_knob', 'steel', [10.82, 11.4], [B - 0.27, B + 0.27], [1.25, 1.86], HR);   // the round knob (20 mm)
  g.x('bolt_knob_b', 'steel', [10.95, 11.3], [B - 0.33, B + 0.33], [1.29, 1.82], HR);
  g.end();
  // ---- wood: the stock under the action, the fore-end to the nose cap, the upper handguard
  g.dx('stock_mid', 'wood', [10.4, 16.0], Y(-1.55, -0.05), 0.62, GR(21));
  discZ(g, 'stock_crossbolt', 'steel', 16.35, y(-0.6), 0.22, [0.52, 0.55]);        // the steel washer of the cross bolt under the receiver ring (both sides)
  discZ(g, 'stock_crossbolt_l', 'steel', 16.35, y(-0.6), 0.22, [-0.55, -0.52]);
  g.dx('forend', 'wood', [16.0, 30.0], Y(-0.95, 0.02), 0.52, GR(15));              // support-hand anchor
  g.dx('forend_belly', 'wood', [16.0, 29.95], Y(-1.0, -0.5), 0.52, GR(17), { rot: ['z', 2.0, [29.95, y(-1.0), 8]], nograime: true });   // bottom -1.5 at the magazine, -1.0 at the nose cap
  g.dx('handguard', 'wood', [21.9, 26.95], Y(-0.05, 0.55), 0.4, GR(19));
  g.dx('handguard_rear', 'wood', [17.3, 18.85], Y(-0.05, 0.47), 0.42, GR(21));     // the short piece between the ring and the sight base
  // ---- barrel, rear sight, lower band, nose cap, bayonet lug, cleaning rod, front sight
  g.ro('barrel', 'blued', [17.28, 21.9], B, 0.4);
  g.ro('barrel_mid', 'blued', [26.9, 30.0], B, 0.32);
  g.ro('barrel_front', 'blued', [31.2, 35.52], B, 0.25);
  g.x('rear_sight_base', 'blued', [18.85, 21.85], Y(0.2, 0.44), 0.3);
  g.x('rear_sight_hinge', 'blued', [21.3, 21.75], Y(0.44, 0.62), 0.24);
  g.x('rear_sight_leaf', 'blued', [19.15, 21.4], Y(0.44, 0.52), 0.17);
  g.x('rear_sight_slide', 'blued', [19.15, 19.55], Y(0.44, 0.6), [-0.22, 0.26]);
  buckhornSight(g, 'rear_sight', 'blued', [18.9, 19.0], y(0.44), y(SL), { hz: 0.26, nz: 0.07, depth: 0.1, horn: 0, diamond: false });   // the V notch (0.14 u wide at the top)
  g.x('band_lower', 'blued', [26.95, 27.55], Y(-1.08, 0.58), 0.56);
  g.x('swivel_band', 'gm', [27.05, 27.45], Y(-1.0, -0.4), [-0.7, -0.56]);           // the sling swivel on the left of the lower band
  g.dx('nosecap', 'blued', [29.9, 31.3], Y(-0.92, 0.32), 0.5, [['r', 'sn', [30.45, 30.75], Y(-0.6, 0.1), PORT]], { nograime: true });   // the H-shaped nose cap (its side window)
  g.x('bayonet_lug', 'steel', [31.3, 32.6], Y(-0.55, -0.24), 0.13);
  g.x('cleaning_rod', 'steel', [31.3, 34.8], Y(-0.71, -0.53), 0.09);
  g.x('cleaning_rod_head', 'steel', [34.6, 34.8], Y(-0.74, -0.5), 0.12);
  g.ro('front_sight_band', 'blued', [34.55, 35.2], B, 0.31);
  g.x('front_sight_ramp', 'blued', [34.6, 35.15], Y(0.25, 0.4), 0.12);
  g.x('front_sight', 'black', [34.82, 34.97], Y(0.36, SL), 0.065);   // barleycorn post: its top is the sight line
  // the hood (1939): a sheet-steel arch over the post, open front and back; the side walls and the top stand clear of the post
  hoodSight(g, 'front_hood', 'blued', [34.6, 35.15], y(0.08), y(SL + 0.12), y(SL + 0.18), 0.25, 0.04);
  g.ro('muzzle', 'blued', [35.38, 35.52], B, 0.26);
  // ---- trigger guard, floorplate (flush with the wood), trigger
  g.x('guard_bottom', 'blued', [10.45, 12.3], Y(-2.6, -2.44), 0.15);
  g.x('guard_rear', 'blued', [10.45, 10.65], Y(-2.6, -1.5), 0.15);
  g.x('guard_front', 'blued', [12.1, 12.3], Y(-2.6, -1.5), 0.15);
  g.x('trigger', 'gm', [11.05, 11.3], Y(-2.25, -1.5), 0.1);
  g.x('floorplate', 'blued', [12.25, 15.6], Y(-1.6, -1.48), 0.4);
  // ---- the stripper clip and its five rounds: hidden at rest INSIDE THE BUTT (the magazine under the port is too shallow for the five-round
  // stack, and the walls of the open port would show it); the insert clip moves them to the clip guide (+12.1, +3.85 over the rest
  // position), the thumb strips the rounds down into the magazine (+12.1, +2.2) and they are hidden there
  const CL = 57.0 * 0.032, TL = (80.6 - 57.0) * 0.032;
  g.part('charger', [1.05, y(-2.85), 0], 'hidden at rest in the butt; the insert clip moves it into the bridge guide and hides it after the rounds are stripped');
  g.x('charger_clip', 'steel', [1.0, 1.09], Y(-3.7, -2.0), 0.2);
  g.end();
  g.part('round_load', [2.4, y(-2.8), 0], 'hidden at rest in the butt; the insert clip moves the five rounds into the guide and the thumb presses them down');
  for (let i = 0; i < 5; i++) cart(g, 'round_load' + (i ? '_' + i : ''), 1.09, CL, TL, y(-2.2 - 0.3 * i), 0, 0.17);
  g.end();
  g.save({ muzzle: [35.52, B, 8], eject: [14.6, y(0.3), 8.6], optic: [13.0, y(0.62), 8], muzzleAttach: [35.52, B, 8], underbarrel: [24, y(-1.3), 8], magazine: [14.0, y(-1.6), 8] },
    { sight: [18.95, y(SL), 8], grip: 'pistol_grip', handguard: 'forend', notes: 'stripper-clip loaded Mauser 98 bolt action: parts bolt (action + handle), charger and round_load (hidden at rest); attachment: the S84/98 bayonet only' });
})();
// KAR98K-BLOCK-END

// TT33-BLOCK-START
// =====================================================================================================================================
// Tokarev TT-33 (v0.700). Soviet service pistol, 7.62x25 mm, 1933: OAL 195 mm = 6.24 u, barrel 116 mm = 3.7 u, height 134 mm = 4.3 u, 8-round
// magazine, short recoil. Browning layout with a small round-burr hammer in a removable housing, no manual safety, a flat slide whose sides drop
// over the recoil spring ahead of the frame, narrow vertical cocking grooves, a half-moon front blade, a thin raked grip with vertically
// ribbed black panels and the star, a round magazine catch behind the trigger and a lanyard loop at the left of the heel.
// Proportions from two museum / collector photos (docs/reports/v0601-guns.md).
if (want('tt33')) (() => {
  const Q = mk(3.72), { B, Y, y } = Q; const g = new G6('tt33');
  const RK = ['z', -12, [1.45, y(-0.6), 8]], SL = y(0.62);
  const GRV = [16, 17, 22, 190];
  // frame: rails, dust cover up to the slide's step, tang and the hammer housing
  g.dx('frame', 'blued', [0.45, 4.6], Y(-0.66, -0.22), 0.4, [['r', 'sn', [0.5, 4.5], Y(-0.26, -0.22), C.seam], ['r', 'north', [3.2, 3.36], Y(-0.5, -0.36), SCREW]], { nograime: true, k: 3 });
  g.x('frame_tang', 'blued', [0.12, 0.95], Y(-0.72, -0.42), 0.3);
  g.x('frame_tang_low', 'blued', [0.3, 1.0], Y(-1.0, -0.66), 0.28);
  g.x('dust_cover', 'blued', [2.3, 4.62], Y(-0.8, -0.62), 0.34);
  // slide (part action): the rear with its grooves, the front whose cheeks drop beside the spring, bushing, sights
  g.part('slide', [3.2, B, 0], 'recoils straight back 1.7 u and locks open on the empty magazine');
  g.dx('slide', 'blued', [0.35, 4.62], Y(-0.22, 0.4), 0.42, [['grid', 'sn', [0.72, 1.86], Y(-0.18, 0.34), 0.095, 9, 0.045, 9, GRV],
    ['r', 'south', [2.55, 3.5], Y(0.02, 0.3), PORT], ['r', 'south', [2.6, 3.45], Y(0.06, 0.2), BOLT], ['r', 'sn', [1.95, 4.6], Y(-0.22, -0.19), C.seam]], { nograime: true, k: 4 });
  g.dx('slide_front', 'blued', [4.62, 6.1], Y(-0.7, 0.4), 0.42, [['r', 'sn', [4.62, 6.0], Y(-0.24, -0.21), C.seam]], { nograime: true, k: 3 });
  g.x('slide_top', 'blued', [0.45, 6.08], Y(0.4, 0.46), 0.3);
  g.x('slide_heel', 'blued', [0.25, 0.36], Y(-0.18, 0.3), 0.34);
  g.x('sight_front', 'blued', [5.62, 5.92], [y(0.46), SL], 0.05);
  notchSight(g, 'sight_rear', 'blued', [0.62, 0.86], y(0.46), y(0.52), SL, 0.24, 0.07);
  g.x('slide_bushing', 'steel', [6.1, 6.18], Y(-0.24, 0.26), 0.26);
  g.x('slide_plug', 'steel', [6.1, 6.15], Y(-0.62, -0.32), 0.16);
  g.end();
  g.ro('barrel_tip', 'steel', [3.6, 6.24], B, 0.18);
  g.x('barrel_bore', 'black', [6.24, 6.25], Y(-0.1, 0.1), 0.1);
  // the small burr hammer
  g.part('hammer', [0.55, y(-0.3), 0], 'rotates about its pin (Z axis)');
  g.x('hammer', 'steel', [0.12, 0.42], Y(-0.42, 0.12), 0.09);
  g.x('hammer_burr', 'steel', [0.0, 0.26], Y(-0.02, 0.24), 0.12);
  g.end();
  // controls on the left: the slide stop with its ribbed thumb piece, the round magazine catch
  g.x('slide_stop', 'blued', [2.3, 3.4], Y(-0.42, -0.3), [-0.48, -0.4]);
  g.x('slide_stop_pad', 'knurl', [2.12, 2.52], Y(-0.6, -0.38), [-0.52, -0.4]);
  discZ(g, 'mag_release', 'steel', 2.1, y(-1.06), 0.1, [-0.42, -0.3]);
  // trigger and the rounded guard
  g.x('trigger', 'steel', [2.62, 2.84], Y(-1.32, -0.7), 0.1);
  g.x('trigger_toe', 'steel', [2.72, 2.95], Y(-1.46, -1.2), 0.1);
  g.x('guard_front', 'blued', [3.62, 3.8], Y(-1.5, -0.75), 0.14);
  g.x('guard_front_low', 'blued', [3.38, 3.68], Y(-1.68, -1.44), 0.14);
  g.x('guard_bottom', 'blued', [2.3, 3.42], Y(-1.74, -1.58), 0.14);
  // grip: steel straps, ribbed panels with the star, the lanyard loop
  g.x('grip_frame', 'blued', [0.62, 2.16], Y(-3.62, -0.5), 0.3, RK);
  const rib = (f) => [['grid', f, [0.78, 1.94], Y(-3.3, -0.86), 0.12, 9, 0.05, 9, [6, 6, 8, 255]], ['r', f, [1.18, 1.54], Y(-2.22, -1.86), [64, 65, 70, 255]], ['r', f, [1.28, 1.44], Y(-2.12, -1.96), [20, 20, 24, 255]]];
  g.dx('grip_panel_r', 'poly', [0.74, 1.98], Y(-3.36, -0.8), [0.3, 0.46], rib('south'), { rot: RK, nograime: true, k: 4 });
  g.dx('grip_panel_l', 'poly', [0.74, 1.98], Y(-3.36, -0.8), [-0.46, -0.3], rib('north'), { rot: RK, nograime: true, k: 4 });
  g.x('lanyard_loop', 'steel', [0.5, 0.66], Y(-3.5, -3.16), [-0.36, -0.28], RK);
  // magazine: its base plate shows; the body is inside the grip (seen when it comes out)
  g.part('mag', [1.4, y(-2.2), 0], 'slides DOWN along the raked grip');
  g.x('mag_baseplate', 'blued', [0.54, 2.2], Y(-3.74, -3.62), 0.33, RK);
  g.x('mag_body', 'steel', [0.78, 2.0], Y(-3.62, -0.75), 0.22, RK);
  g.end();
  g.save({ muzzle: [6.24, B, 8], eject: [3.0, y(0.3), 8.4], optic: [2.4, y(0.46), 8], muzzleAttach: [6.24, B, 8], underbarrel: [4.0, y(-0.8), 8], magazine: [0.75, y(-3.74), 8] },
    { sight: [2.4, SL, 8], grip: 'grip_frame', notes: 'pistol: parts slide (action), mag, hammer; no manual safety; no optic, laser or magazine slot' });
})();
// TT33-BLOCK-END

// MG42-BLOCK-START
// =====================================================================================================================================
// MG 42 (v0.700). German general-purpose machine gun, 7.92x57 mm, 1942: OAL 1220 mm = 39.04 u, barrel 533 mm (inside the slotted jacket), 11.6 kg
// with the bipod, about 1200 rounds a minute, automatic only, short recoil with roller locking. Pressed-steel receiver and square barrel jacket
// with long oval slots, a recoil-booster cone at the muzzle, a hump-backed feed cover hinged at its front, the cocking handle on the right, a
// raked pistol grip with red-brown bakelite panels and a fishtail butt. Fed from the 50-round belt drum (Gurttrommel 34) on the left of the
// feed: the belt is rolled with the rounds parallel to the bore, so the drum's round faces look fore and aft.
// Traced from the sectional drawing in the Bundeswehr manual ZDv 3/14 (MG 3, the same receiver, jacket, butt and grip; Wikimedia Commons)
// and photos of MG 42s; bore y on the drawing 193 px, 0.0359 u per px. docs/reports/v0601-guns.md.
if (want('mg42')) (() => {
  const Q = mk(4.75), { B, Y, y } = Q; const g = new G6('mg42');
  const SL = 2.2, HOLE = [12, 12, 14, 255], BAR = [70, 72, 78, 255];
  // ---- butt: a slim neck, then the fishtail that rises over the shoulder and hooks under it
  g.x('stock_neck', 'wood', [3.2, 8.1], Y(-0.8, 0.98), 0.56);
  g.x('stock_butt', 'wood', [0.3, 3.4], Y(-1.75, 1.1), 0.62);
  slab(g, 'stock_heel', 'wood', [0.35, y(2.36)], [3.7, y(1.0)], 1.0, 0.6);
  slab(g, 'stock_toe', 'wood', [0.5, y(-1.55)], [2.9, y(-0.9)], 1.05, 0.58);
  g.x('stock_toe_hook', 'wood', [2.3, 3.35], Y(-1.85, -0.7), 0.54);
  g.x('butt_plate', 'gm', [0.04, 0.34], Y(-2.3, 2.3), 0.63);
  g.x('stock_ferrule', 'gm', [7.7, 8.35], Y(-0.88, 1.06), 0.66);
  // ---- receiver: a pressed box with folded seams and the grip housing under it
  g.dx('receiver', 'gm', [8.3, 21.4], Y(-0.86, 0.72), 0.72, [['r', 'sn', [8.4, 21.3], Y(-0.3, -0.24), C.seam], ['r', 'sn', [8.4, 21.3], Y(-0.84, -0.78), C.seam],
    ['r', 'south', [12.6, 17.6], Y(-0.12, 0.08), PORT], ['r', 'sn', [15.3, 18.3], Y(0.2, 0.72), PORT], ['r', 'sn', [15.7, 17.9], Y(0.28, 0.44), BOLT],
    ['r', 'sn', [9.2, 9.4], Y(0.1, 0.3), RIVETC], ['r', 'sn', [11.0, 11.2], Y(0.1, 0.3), RIVETC], ['r', 'sn', [13.4, 13.6], Y(0.3, 0.5), RIVETC], ['r', 'sn', [19.4, 19.6], Y(-0.65, -0.45), RIVETC], ['r', 'sn', [20.6, 20.8], Y(0.0, 0.2), RIVETC]]);
  g.x('receiver_eject', 'gm', [14.6, 17.2], Y(-1.0, -0.84), 0.5);
  g.x('feed_block', 'gm', [18.25, 18.85], Y(-0.7, 1.15), 0.82);                    // the feed-cover hinge block (a full collar round the receiver)
  g.x('cover_latch', 'steel', [8.95, 9.35], Y(1.0, 1.24), 0.2);
  // ---- feed cover (part lid): hinged at its FRONT end, humped over the feed, sloping down to the latch
  g.part('lid', [18.6, y(1.05), 0], 'rotates about the hinge at its front end (Z axis): the rear swings up');
  slab(g, 'feed_cover', 'gm', [9.1, y(0.98)], [15.0, y(1.42)], 0.62, 0.62);
  g.x('feed_cover_hump', 'gm', [14.9, 18.2], Y(0.72, 1.5), 0.7);
  g.x('feed_cover_top', 'gm', [15.4, 18.0], Y(1.5, 1.62), 0.5);
  for (let i = 0; i < 3; i++) g.x('feed_cover_rivet' + i, 'steel', [15.65 + i * 0.85, 15.9 + i * 0.85], Y(1.62, 1.66), 0.13);
  g.x('feed_cover_tab', 'steel', [9.0, 9.5], Y(0.9, 1.02), 0.36);
  g.end();
  // ---- barrel jacket: square with rounded corners, six long ovals a side; the barrel shows through them
  const OV = [22.9, 24.5, 26.1, 27.7, 29.3, 30.9];
  const slots = [];
  for (const f of ['south', 'north', 'down']) for (const x0 of OV) { const c = f === 'down' ? [-0.2, 0.2] : Y(-0.32, 0.12);
    slots.push(['r', f, [x0 + 0.1, x0 + 1.05], c, HOLE], ['r', f, [x0, x0 + 1.15], [c[0] + 0.1, c[1] - 0.1], HOLE], ['r', f, [x0 + 0.05, x0 + 1.1], [(c[0] + c[1]) / 2 - 0.05, (c[0] + c[1]) / 2 + 0.05], BAR]); }
  g.dx('handguard', 'gm', [21.4, 32.2], Y(-0.72, 0.6), 0.74, slots, { nograime: true, k: 2 });
  g.x('handguard_v', 'gm', [21.38, 32.18], Y(-0.84, 0.72), 0.52);
  g.x('jacket_catch', 'gm', [20.2, 22.6], Y(-0.4, 0.3), [0.74, 0.84]);             // the barrel-change latch on the right
  g.dx('jacket_front', 'gm', [32.2, 34.0], Y(-0.62, 0.52), 0.64, [['r', 'sn', [32.5, 33.0], Y(-0.3, 0.1), HOLE]], { nograime: true });
  g.x('jacket_nose', 'gm', [34.0, 35.2], Y(-0.54, 0.46), 0.54);
  // ---- booster and the flared flash hider
  octX(g, 'booster', 'gm', [35.2, 37.3], B, 0.6);
  for (let i = 0; i < 4; i++) octX(g, 'booster_ring' + i, 'gm', [35.45 + i * 0.42, 35.68 + i * 0.42], B, 0.67);
  octX(g, 'flash_neck', 'gm', [37.3, 38.0], B, 0.34);
  octX(g, 'flash_cone', 'gm', [38.0, 38.55], B, 0.44);
  octX(g, 'flash_tip', 'gm', [38.55, 39.04], B, 0.55);
  g.x('muzzle_bore', 'black', [39.04, 39.05], Y(-0.33, 0.33), 0.33);
  // ---- sights: a folding post on the jacket nose, a tangent leaf with a V notch on the receiver ring; the sight line SL u over the bore
  g.x('front_sight_base', 'gm', [33.0, 34.1], Y(0.5, 0.86), 0.24);
  g.x('front_sight_stem', 'gm', [33.45, 33.75], Y(0.84, SL - 0.42), 0.13);
  g.x('front_sight', 'black', [33.5, 33.68], Y(SL - 0.44, SL), 0.055);
  g.x('rear_sight_base', 'gm', [19.3, 22.8], Y(0.7, 1.05), 0.3);
  slab(g, 'rear_sight_leaf', 'gm', [19.7, y(SL - 0.34)], [22.5, y(1.12)], 0.14, 0.17);
  g.x('rear_sight_stand', 'gm', [19.6, 19.95], Y(1.0, SL - 0.36), 0.1);
  notchSight(g, 'rear_sight', 'black', [19.6, 19.75], y(SL - 0.4), y(SL - 0.14), y(SL), 0.3, 0.09);
  // ---- cocking handle (part action) on the right
  g.part('charging_handle', [16.9, y(-0.02), 1.2], 'slides straight BACK 4.6 u along the slot on the right and is pushed forward again');
  g.x('charging_handle', 'gm', [16.7, 17.3], Y(-0.14, 0.1), [0.72, 1.25]);
  g.x('charging_knob', 'steel', [16.75, 17.25], Y(-0.22, 0.18), [1.2, 1.95]);
  g.end();
  // ---- grip, guard, trigger
  const RK = ['z', -14, [11.75, y(-1.0), 8]];
  g.dx('trigger_housing', 'gm', [10.0, 14.6], Y(-1.32, -0.84), 0.5, [['r', 'sn', [10.4, 10.6], Y(-1.2, -1.0), RIVETC], ['r', 'sn', [14.1, 14.3], Y(-1.2, -1.0), RIVETC]], { nograime: true });
  g.x('grip_strap', 'gm', [10.85, 12.6], Y(-4.35, -1.1), 0.34, RK);
  const rib = (f) => [['grid', f, [11.05, 12.4], Y(-4.0, -1.5), 9, 0.22, 9, 0.09, [60, 22, 12, 255]], ['r', f, [11.6, 11.85], Y(-1.62, -1.4), SCREW]];
  g.dx('pistol_grip', 'bake', [10.95, 12.5], Y(-4.2, -1.3), 0.5, [...rib('south'), ...rib('north')], { rot: RK, nograime: true, k: 3 });
  g.x('guard_rear', 'gm', [12.35, 12.6], Y(-2.35, -1.25), 0.15);
  g.x('guard_bottom', 'gm', [12.4, 14.4], Y(-2.5, -2.32), 0.15);
  g.x('guard_front', 'gm', [14.25, 14.45], Y(-2.35, -1.25), 0.15);
  g.x('trigger', 'steel', [13.25, 13.5], Y(-2.05, -1.25), 0.1);
  g.x('trigger_toe', 'steel', [13.35, 13.62], Y(-2.2, -1.95), 0.1);
  // ---- the belt drum (part box): a round can on the left with its belt running up into the feed
  const DC = [y(-1.15), -2.95], DR = 2.0;
  g.part('box', [16.8, DC[0], DC[1]], 'the 50-round belt drum: unhooks from the feed block and swings down and left');
  octX(g, 'belt_drum', 'gm', [15.3, 18.2], DC[0], DR, { cz: DC[1] });
  octX(g, 'belt_drum_rim_r', 'gm', [15.14, 15.4], DC[0], DR + 0.1, { cz: DC[1] });
  octX(g, 'belt_drum_rim_f', 'gm', [18.1, 18.36], DC[0], DR + 0.1, { cz: DC[1] });
  octX(g, 'belt_drum_hub_f', 'steel', [18.36, 18.46], DC[0], 0.5, { cz: DC[1] });
  octX(g, 'belt_drum_hub_r', 'steel', [15.04, 15.14], DC[0], 0.5, { cz: DC[1] });
  g.x('belt_drum_neck', 'gm', [15.4, 18.0], Y(-0.35, 0.32), [-2.3, -1.0]);           // the mouth reaching to the feed tray
  g.x('belt_drum_hook', 'gm', [16.2, 17.2], Y(-0.1, 0.26), [-1.05, -0.72]);
  g.x('belt_drum_handle', 'gm', [16.0, 17.5], [DC[0] + 2.3, DC[0] + 2.45], [DC[1] - 0.2, DC[1] + 0.2]);
  g.x('belt_drum_handle_a', 'gm', [16.0, 16.2], [DC[0] + 1.9, DC[0] + 2.4], [DC[1] - 0.2, DC[1] + 0.2]);
  g.x('belt_drum_handle_b', 'gm', [17.3, 17.5], [DC[0] + 1.9, DC[0] + 2.4], [DC[1] - 0.2, DC[1] + 0.2]);
  const CL = 57 * 0.032, TL = 23.6 * 0.032;   // 7.92x57 rounds in their steel links, nose forward
  for (let i = 0; i < 6; i++) { const z = -1.95 + i * 0.4, yy = y(0.5) - (i < 2 ? 0.1 * (2 - i) : 0); cart(g, 'belt_' + i, 15.35, CL, TL, yy, z, 0.15); g.x('belt_link' + i, 'steel', [15.75, 16.6], [yy - 0.17, yy + 0.17], [z - 0.17, z + 0.17]); }
  g.end();
  // ---- bipod: a yoke under the jacket nose, two pressed legs folded BACK along the jacket
  g.x('bipod_mount', 'gm', [32.0, 32.9], Y(-1.0, -0.6), 0.36);
  g.x('bipod_yoke', 'gm', [32.15, 32.75], Y(-1.32, -0.95), 0.72);
  for (const [s, zs] of [['r', 1], ['l', -1]]) {
    const z = (a, b) => zs > 0 ? [a, b] : [-b, -a];
    g.x('bipod_leg_' + s, 'gm', [23.6, 32.6], Y(-1.3, -1.0), z(0.44, 0.74));
    g.x('bipod_foot_' + s, 'steel', [22.9, 23.7], Y(-1.42, -0.94), z(0.38, 0.8));
  }
  g.save({ muzzle: [39.04, B, 8], eject: [16.0, y(-0.95), 8], optic: [17.0, y(1.62), 8], muzzleAttach: [39.04, B, 8], underbarrel: [26, y(-0.84), 8], magazine: [16.8, DC[0] - DR, 8 + DC[1]] },
    { sight: [15.0, y(SL), 8], grip: 'pistol_grip', handguard: 'handguard', notes: 'empties fall out of the BOTTOM of the receiver; parts lid (front hinge), box (belt drum on the left), action (right), bipodL / bipodR (fold back)' });
})();
// MG42-BLOCK-END

// parts manifest for phase 2 (viewmodel.json guns.<id>.parts / pivots / sight, derive-anchors SPECS)
const MF = path.join(__dirname, 'v06g-parts.json');
let prev = {}; try { prev = JSON.parse(fs.readFileSync(MF, 'utf8')); } catch (e) { }
fs.writeFileSync(MF, JSON.stringify(Object.assign(prev, MANIFEST), null, 1) + '\n');
