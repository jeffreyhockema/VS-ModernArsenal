#!/usr/bin/env node
// Gib chunk shapes + textures.
//   textures/gore/chunk/{flesh,ichor,scrap,bone,bundle}.png        16x16 (VS-style pixel art), bundle 16x16 with 4 regions
//   shapes/entity/gore/chunk-{flesh,ichor,scrap,bone}-{0..3}.json   3-6 cuboids each, <= 0.3 block (4.8 units)
//   shapes/entity/gore/chunk-bundle.json                           wrapped carcass bundle (gore level Off/Reduced gibs)
// Shapes are centred on (8, y, 8) like vanilla entity shapes; texture key "tex" -> modernarsenal:gore/chunk/<set>.
// Usage: node tools/gore/gen-chunks.js
'use strict';
const path = require('path');
const { ASSETS, clamp, mixc, rng, noiser, Img, writeFile, writeJson } = require('./lib.js');

const TEX = path.join(ASSETS, 'textures', 'gore', 'chunk'), SH = path.join(ASSETS, 'shapes', 'entity', 'gore');
const px = (w, h, fn) => Img.paint(w, h, fn);
const sh = (c, d) => [c[0] + d, c[1] + d, c[2] + d, 1];

function texFlesh(seed, base, fat, dark) {
  const R = rng(seed), N = noiser(seed);
  return px(16, 16, (x, y) => {
    const n = N.fbm(x * 0.35, y * 0.35, 3), s = N.fbm(x * 0.15 + 20, y * 0.7, 2);
    let c = mixc(base, dark, clamp((n - 0.35) * 1.6));
    if (s > 0.62) c = mixc(c, fat, clamp((s - 0.62) * 6)); // pale fat / sinew streaks
    const d = (R() - 0.5) * 14; return sh(c, d);
  });
}
const tFlesh = texFlesh(11, [150, 34, 36], [222, 190, 170], [96, 12, 20]);
const tIchor = texFlesh(21, [58, 40, 84], [120, 190, 200], [26, 14, 42]);
// v0.600 fix pass: the bone was one flat cream colour (its boxes sampled a plain corner of a texture whose only detail was a red dot in the
// middle), so the bone chunk read as a block of tofu. Now three regions, picked per face by chunk() below:
//   v 0..8   shaft: darker ivory, lengthwise grain, a few pores, blood smears
//   u 0..8, v 8..16   joint end (epiphysis): paler, knobbly, a cartilage sheen
//   u 8..16, v 8..16  broken end: spongy bone around red marrow
const tBone = (() => { const R = rng(31), N = noiser(31); return px(16, 16, (x, y) => {
  const ivory = [212, 196, 160], shade = [168, 148, 112], blood = [128, 30, 30];
  let c;
  if (y < 8) {
    const g = N.fbm(x * 0.9, y * 0.18, 3);                                   // lengthwise grain
    c = mixc(ivory, shade, clamp((g - 0.3) * 1.5));
    if (N.n2(x * 0.7 + 30, y * 0.7) > 0.84) c = mixc(c, [120, 56, 44], 0.45); // a few faint smears (bright red ones banded the slim shaft)
    if (R() < 0.05) c = mixc(c, [110, 90, 70], 0.6);                         // pores
  } else if (x < 8) {
    const k = N.fbm(x * 0.5 + 9, y * 0.5, 3);
    c = mixc([226, 216, 190], [178, 160, 126], clamp((k - 0.35) * 1.8));     // knobbly joint, paler
    if (N.n2(x * 0.6 + 70, y * 0.6) > 0.78) c = mixc(c, blood, 0.6);
  } else {
    const d = Math.hypot(x - 11.5, y - 11.5);
    if (d < 1.8) c = [112, 24, 26];                                          // marrow
    else if (d < 3.2) c = mixc([150, 60, 48], [196, 160, 128], R());        // spongy bone, blood-soaked
    else c = mixc(ivory, shade, N.fbm(x * 0.4, y * 0.4, 2));                 // the cortex rim
  }
  return sh(c, (R() - 0.5) * 10); }); })();
const tScrap = (() => { const R = rng(41), N = noiser(41); return px(16, 16, (x, y) => { const n = N.fbm(x * 0.4, y * 0.4, 3); let c = mixc([92, 96, 104], [158, 162, 170], n); if (((x * 3 + y * 5) % 17) === 0) c = [196, 120, 60]; if (N.n2(x * 0.5 + 50, y * 0.5) > 0.78) c = [48, 40, 34]; return sh(c, (R() - 0.5) * 10); }); })();
const tBundle = (() => { const R = rng(51), N = noiser(51); return px(16, 16, (x, y) => {
  const reg = (x < 8 ? 0 : 1) + (y < 8 ? 0 : 2); // 0 burlap, 1 rope, 2 stained cloth, 3 dark ends
  const weave = ((x + y) % 2 ? 7 : -7) + (((x >> 1) + (y >> 1)) % 2 ? 6 : 0);
  let c;
  if (reg === 0) c = [188, 160, 108];
  else if (reg === 1) c = [150, 118, 74];
  else if (reg === 2) c = mixc([168, 140, 96], [120, 34, 34], clamp(N.fbm(x * 0.3, y * 0.3, 2) * 1.6 - 0.3));
  else c = [96, 72, 48];
  return sh(c, weave + (R() - 0.5) * 8); }); })();
for (const [n, t] of [['flesh', tFlesh], ['ichor', tIchor], ['bone', tBone], ['scrap', tScrap], ['bundle', tBundle]]) writeFile(path.join(TEX, n + '.png'), t.png());

// ---- shapes
const r2 = v => Math.round(v * 100) / 100;
// uvAt(face, w, h) -> [u0, v0] picks the texture window of each face (default: a random window, so the faces do not all show
// the texture's top-left corner); the window is clipped to the texture
function box(name, c, s, rot, uvAt) {
  const from = [c[0] - s[0] / 2, c[1] - s[1] / 2, c[2] - s[2] / 2].map(r2), to = [c[0] + s[0] / 2, c[1] + s[1] / 2, c[2] + s[2] / 2].map(r2);
  const R = rng(Math.round((c[0] * 131 + c[1] * 71 + c[2] * 37 + s[0] * 13) * 100));
  let face = '';
  const f = (w, h) => {
    w = Math.min(16, r2(w)); h = Math.min(16, r2(h));
    const [u0, v0] = uvAt ? uvAt(face, w, h) : [R() * (16 - w), R() * (16 - h)];
    const u = Math.min(r2(u0), 16 - w), v = Math.min(r2(v0), 16 - h);
    return { texture: '#tex', uv: [r2(u), r2(v), r2(u + w), r2(v + h)] };
  };
  const F = (n, w, h) => { face = n; return f(w, h); };
  const e = { name, from, to, faces: { north: F('north', s[0], s[1]), south: F('south', s[0], s[1]), east: F('east', s[2], s[1]), west: F('west', s[2], s[1]), up: F('up', s[0], s[2]), down: F('down', s[0], s[2]) } };
  if (rot) { e.rotationOrigin = c.map(r2); if (rot[0]) e.rotationX = rot[0]; if (rot[1]) e.rotationY = rot[1]; if (rot[2]) e.rotationZ = rot[2]; }
  return e;
}
function shape(tex, elements) { return { editor: { allAngles: false, entityTextureMode: false }, textureWidth: 16, textureHeight: 16, textures: { tex: 'modernarsenal:gore/chunk/' + tex }, elements }; }

// v0.600 fix pass: a bone chunk is a broken bone: a slim shaft (along Z) with a knobbed joint at one end and a splintered, marrow-red
// break at the other, about 0.25 block long (it was a 0.3 block pale cuboid with lumps, bigger than the flesh chunks)
function boneChunk(v) {
  const R = rng(900 + v * 17), els = [];
  const L = 3.0 + R() * 0.8, t = 0.8 + R() * 0.25, y = t / 2 + 0.02;     // shaft length and thickness
  const z0 = 8 - L / 2, z1 = 8 + L / 2;
  const shaft = (face, w, h) => [R() * (16 - w), R() * (8 - Math.min(8, h))];
  const joint = (face, w, h) => [R() * (8 - Math.min(8, w)), 8 + R() * (8 - Math.min(8, h))];
  const brk = (face, w, h) => (face === 'south' ? [11.5 - w / 2, 11.5 - h / 2] : [8 + R() * (8 - Math.min(8, w)), 8 + R() * (8 - Math.min(8, h))]);
  const tilt = 0;   // the gib entity spins the chunk; the parts stay straight so the shaft, joint and splinters meet
  els.push(box('shaft', [8, y, 8], [t, t, L], [0, tilt, 0], (f, w, h) => (f === 'south' ? brk(f, w, h) : shaft(f, w, h))));
  // joint: two condyles side by side (v % 2: a ball-like head instead)
  const jz = z0 - 0.45, jy = (t + 0.5) / 2;   // the joint rests on the ground, the shaft just above it (no shared bottom face)
  if (v % 2 === 0) {
    els.push(box('condyle_a', [8 - 0.42, jy, jz], [0.95, t + 0.5, 1.0], [0, tilt, 0], joint));
    els.push(box('condyle_b', [8 + 0.42, (t + 0.4) / 2 + 0.03, jz + 0.1], [0.95, t + 0.4, 1.0], [0, tilt, 0], joint));
  } else {
    els.push(box('head', [8, jy, jz], [t + 0.55, t + 0.5, 1.05], [0, tilt + 20, 0], joint));
  }
  // break: two splinters past the end of the shaft
  els.push(box('splinter_a', [8 - t * 0.2, y + t * 0.15, z1 + 0.35], [t * 0.45, t * 0.5, 0.9], [8, tilt + 10, 0], brk));
  if (v !== 3) els.push(box('splinter_b', [8 + t * 0.22, y - t * 0.1, z1 + 0.2], [t * 0.35, t * 0.4, 0.55], [-6, tilt - 12, 0], brk));
  return shape('bone', els);
}
function chunk(setName, v) {
  if (setName === 'bone') return boneChunk(v);
  const R = rng(700 + v * 31 + setName.length * 7), els = [];
  const big = setName === 'bone' ? [1.6 + R() * 0.5, 1.4 + R() * 0.4, 4.1 + R() * 0.6] : [3.2 + R() * 1.2, 2.6 + R() * 1.0, 3.0 + R() * 1.2];
  const n = 3 + (v % 4);                                    // 3..6 cuboids
  els.push(box('core', [8, big[1] / 2 + 0.01, 8], big, [0, (R() - 0.5) * 50, 0]));
  for (let i = 1; i < n; i++) {
    const s = setName === 'bone' ? [1.1 + R() * 0.5, 1.0 + R() * 0.4, 1.4 + R() * 1.4] : [1.4 + R() * 1.7, 1.2 + R() * 1.4, 1.3 + R() * 1.6];
    const a = R() * 6.28, d = (setName === 'bone' ? 0.9 : 1.2) + R() * 0.7;
    const c = [8 + Math.cos(a) * d * big[0] / 3.5, Math.max(s[1] / 2 + 0.03 * i, 0.4 + R() * big[1] * 0.8), 8 + Math.sin(a) * d * big[2] / 3.5];
    els.push(box('lump' + i, c, s, [(R() - 0.5) * 70, (R() - 0.5) * 120, (R() - 0.5) * 70]));
  }
  return shape(setName, els);
}
for (const set of ['flesh', 'ichor', 'scrap', 'bone']) for (let v = 0; v < 4; v++) writeJson(path.join(SH, `chunk-${set}-${v}.json`), chunk(set, v));

// wrapped carcass bundle (a neutral, non-gory stand-in for gibs at gore level Off / Reduced), ~0.5 x 0.3 x 0.3
(() => {
  const els = [];
  const uv = (a) => ({ texture: '#tex', uv: a });
  const mk = (name, from, to, regionUv) => ({ name, from, to, faces: Object.fromEntries(['north', 'east', 'south', 'west', 'up', 'down'].map(f => [f, uv(regionUv)])) });
  els.push(mk('body', [4, 0, 5.5], [12, 5, 10.5], [0, 0, 8, 8]));
  els.push(mk('endL', [3.4, 0.6, 6], [4, 4.4, 10], [0, 8, 8, 16]));
  els.push(mk('endR', [12, 0.6, 6], [12.6, 4.4, 10], [0, 8, 8, 16]));
  els.push(mk('bandA', [5.5, -0.15, 5.35], [6.5, 5.15, 10.65], [8, 0, 16, 8]));
  els.push(mk('bandB', [9, -0.15, 5.35], [10, 5.15, 10.65], [8, 0, 16, 8]));
  els.push(mk('stain', [6.8, 5, 6.5], [9, 5.4, 9.5], [0, 8, 8, 16]));
  writeJson(path.join(SH, 'chunk-bundle.json'), { editor: { allAngles: false, entityTextureMode: false }, textureWidth: 16, textureHeight: 16, textures: { tex: 'modernarsenal:gore/chunk/bundle' }, elements: els });
})();
console.log('chunk textures + 17 shapes written');
