#!/usr/bin/env node
// v0.700: the extended magazine as fitted: one shape per gun (shapes/item/gunmag/<gun>.json) made from the gun's own magazine, lengthened to
// its size (attachment.magSizes). The shapes are in the gun's coordinates and use the gun's texture codes: the game draws them with the gun's
// textures (camo, meteoric) in place of the elements listed in `hide` (attachment.gunModels, written by tools/datagen/gen.js from SPEC below).
// Usage: node tools/modelgen/gen-extmags.js   (after the gun models)
'use strict';
const fs = require('fs'), path = require('path');
const SHAPES = path.join(__dirname, '../../ModernArsenal/assets/modernarsenal/shapes/item');
const r4 = (v) => +v.toFixed(4), clone = (o) => JSON.parse(JSON.stringify(o)), rad = (d) => d * Math.PI / 180;

// add: how much longer (shape units, 32 = 1 m). straight: the tube elements; base: moved down with it. curve: the segments top to bottom,
// after: the segment the new ones follow, with their lengths and angles. grip: a pistol magazine that sticks out of the grip.
// box: a detachable box under a rifle with an internal magazine (nothing hidden).
const SPEC = {
  m1911: { hide: ['mag_baseplate'], grip: 'mag_baseplate', add: 0.95, body: 'steelworn' },
  m9: { hide: ['mag_baseplate'], grip: 'mag_baseplate', add: 1.1, body: 'steelworn' },
  deagle: { hide: ['mag_baseplate'], grip: 'mag_baseplate', add: 1.2, body: 'steelworn' },
  mp5: { hide: ['mag1', 'mag2', 'mag3'], curve: ['mag1', 'mag2', 'mag3'], after: 'mag3', add: [[1.7, 32]] },
  ump45: { hide: ['mag', 'mag_floor'], straight: ['mag'], base: ['mag_floor'], add: 0.95 },
  thompson: { hide: ['mag', 'mag_base', 'mag_rib'], straight: ['mag', 'mag_rib'], base: ['mag_base'], add: 2 },
  m4a1: { hide: ['mag1', 'mag2'], curve: ['mag1', 'mag2'], after: 'mag2', add: [[1.5, 32]] },
  ak47: { hide: ['mag1', 'mag2', 'mag3', 'mag4'], curve: ['mag1', 'mag2', 'mag3', 'mag4'], after: 'mag3', add: [[1.3, 34]] },
  scarh: { hide: ['mag', 'mag_base'], straight: ['mag'], base: ['mag_base'], add: 2 },
  m40a3: { hide: [], box: true },
  barrett: { hide: ['mag', 'mag_base'], straight: ['mag'], base: ['mag_base'], add: 1.8 },
};

const face = (tex, w, h) => ({ texture: '#' + tex, uv: [0, 0, r4(w), r4(h)] });
/** A box with one tiled material, `k` texture units per shape unit (2 on the 64 px guns, 1 on the 32 px ones). */
function box(name, from, to, tex, k, rot) {
  const [w, h, d] = to.map((v, i) => (v - from[i]) * k);
  return Object.assign({ name, from: from.map(r4), to: to.map(r4) }, rot || {},
    { faces: { north: face(tex, w, h), south: face(tex, w, h), east: face(tex, d, h), west: face(tex, d, h), up: face(tex, w, d), down: face(tex, w, d) } });
}
const moved = (e, d) => { const o = clone(e); o.from[1] = r4(o.from[1] - d); o.to[1] = r4(o.to[1] - d); return o; };
/** The lowest `d` units of a tube again, below it: the same pixels, so the texture is not stretched. */
function lower(e, d) {
  const len = e.to[1] - e.from[1], o = clone(e), f = Math.min(1, d / len);
  o.name = e.name + '_ext'; o.to[1] = e.from[1]; o.from[1] = r4(e.from[1] - d);
  for (const s of ['north', 'south', 'east', 'west']) { const u = o.faces[s].uv; u[1] = r4(u[3] - (u[3] - u[1]) * f); }
  delete o.faces.up;   // inside the joint
  return o;
}
/** Top of the next segment of a curved magazine: segments turn about their upper front corner. */
const nextTop = (top, len, deg) => [top[0] + Math.sin(rad(deg)) * len, top[1] - Math.cos(rad(deg)) * len];

function build(id) {
  const s = SPEC[id], gun = JSON.parse(fs.readFileSync(path.join(SHAPES, 'gun', id + '.json'), 'utf8'));
  const by = {}; (function walk(l) { for (const e of l || []) { by[e.name] = e; walk(e.children); } })(gun.elements);
  const get = (n) => { if (!by[n]) throw new Error(id + ': no element ' + n); return by[n]; };
  const k = 128 / (gun.textureWidth || 16) === 4 ? 1 : 2, out = [];
  if (s.straight) {
    for (const n of s.straight) out.push(clone(get(n)), lower(get(n), s.add));
    for (const n of s.base) out.push(moved(get(n), s.add));
  } else if (s.curve) {
    let top = null;
    for (const n of s.curve) {
      const e = clone(get(n)), w = e.to[0] - e.from[0], len = e.to[1] - e.from[1];
      if (top) { e.from = [r4(top[0]), r4(top[1] - len), e.from[2]]; e.to = [r4(top[0] + w), r4(top[1]), e.to[2]]; e.rotationOrigin = [r4(top[0]), r4(top[1]), 8]; }
      out.push(e);
      if (n === s.after) {
        let t = nextTop([e.from[0], e.to[1]], len, e.rotationZ || 0);
        s.add.forEach(([l, deg], i) => {
          const x = clone(get(n)); x.name = 'mag_ext' + (i + 1); const h = 0.01 * (i + 1);   // a hair narrower: no two sides in one plane
          x.from = [r4(t[0]), r4(t[1] - l), r4(x.from[2] + h)]; x.to = [r4(t[0] + w), r4(t[1]), r4(x.to[2] - h)]; x.rotationOrigin = [r4(t[0]), r4(t[1]), 8]; x.rotationZ = deg;
          out.push(x); t = nextTop(t, l, deg);
        });
        top = t;
      } else top = null;
    }
  } else if (s.grip) {
    const p = get(s.grip), rot = { rotationOrigin: p.rotationOrigin, rotationZ: p.rotationZ }, in1 = 0.14;
    out.push(box('mag_ext', [p.from[0] + in1, p.to[1] - s.add, p.from[2] + 0.06], [p.to[0] - in1, p.to[1], p.to[2] - 0.06], s.body, k, rot), moved(p, s.add));
  } else if (s.box) {
    out.push(box('mag_ext', [15.7, 0.75, 7.56], [18.8, 2.8, 8.44], 'black', k), box('mag_ext_rib', [16.2, 0.95, 7.5], [16.5, 2.6, 8.5], 'steel', k),
      box('mag_ext_rib2', [18, 0.95, 7.5], [18.3, 2.6, 8.5], 'steel', k), box('mag_ext_base', [15.55, 0.5, 7.42], [18.95, 0.75, 8.58], 'steel', k));
  }
  const used = new Set(); for (const e of out) for (const f of Object.values(e.faces)) used.add(f.texture.slice(1));
  const shape = { textureWidth: gun.textureWidth, textureHeight: gun.textureHeight };
  if (gun.textureSizes) shape.textureSizes = gun.textureSizes;
  shape.textures = Object.fromEntries(Object.entries(gun.textures).filter(([c]) => used.has(c)));
  for (const u of used) if (!shape.textures[u]) throw new Error(id + ': no texture ' + u);
  shape.elements = out;
  return shape;
}

module.exports = { SPEC, gunModels: () => Object.fromEntries(Object.entries(SPEC).map(([id, s]) => [id, { shape: 'modernarsenal:item/gunmag/' + id, hide: s.hide }])) };
if (require.main === module) {
  fs.mkdirSync(path.join(SHAPES, 'gunmag'), { recursive: true });
  for (const id of Object.keys(SPEC)) fs.writeFileSync(path.join(SHAPES, 'gunmag', id + '.json'), JSON.stringify(build(id), null, '\t') + '\n');
  console.log('gen-extmags: ' + Object.keys(SPEC).length + ' fitted extended magazines');
}
