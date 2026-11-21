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
const tBone = (() => { const R = rng(31), N = noiser(31); return px(16, 16, (x, y) => { const n = N.fbm(x * 0.3, y * 0.3, 3); const c = mixc([236, 226, 200], [188, 172, 140], n); const m = Math.hypot(x - 8, y - 8) < 2.2; return sh(m ? [170, 70, 64] : c, (R() - 0.5) * 12); }); })();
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
function box(name, c, s, rot, tex) {
  const from = [c[0] - s[0] / 2, c[1] - s[1] / 2, c[2] - s[2] / 2].map(r2), to = [c[0] + s[0] / 2, c[1] + s[1] / 2, c[2] + s[2] / 2].map(r2);
  const f = (w, h) => ({ texture: '#tex', uv: [0, 0, Math.min(16, r2(w)), Math.min(16, r2(h))] });
  const e = { name, from, to, faces: { north: f(s[0], s[1]), south: f(s[0], s[1]), east: f(s[2], s[1]), west: f(s[2], s[1]), up: f(s[0], s[2]), down: f(s[0], s[2]) } };
  if (rot) { e.rotationOrigin = c.map(r2); if (rot[0]) e.rotationX = rot[0]; if (rot[1]) e.rotationY = rot[1]; if (rot[2]) e.rotationZ = rot[2]; }
  return e;
}
function shape(tex, elements) { return { editor: { allAngles: false, entityTextureMode: false }, textureWidth: 16, textureHeight: 16, textures: { tex: 'modernarsenal:gore/chunk/' + tex }, elements }; }

function chunk(setName, v) {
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
