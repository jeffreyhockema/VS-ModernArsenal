#!/usr/bin/env node
'use strict';
// v053-meteoric: the faint blue-grey look of a gun built from meteoric iron parts (pure Node, no dependencies).
// Usage: node tools/texgen/meteoric.js
// Reads   textures/item/gun/mat/<metal>.png and textures/item/gun/<id>/detail.png of the iron-tier guns
// Writes  textures/item/gun/meteoric/mat-<metal>.png and textures/item/gun/meteoric/<id>.png
// Shared/CamoUtil.cs remaps the texture keys of a gun stack with the ma:meteoric attribute to these files, exactly as a finish does
// (a finish, which paints over the steel, wins where both apply). Only bare metal changes: the steel finishes below and, in the detail
// atlases, the regions camo-regions.js finds were painted from them. Wood, polymer, rubber, paint, brass, copper and glass keep their
// pixels. The shift is small on purpose (user, 2026-12-15): a slight cool blue-grey, visible next to a plain iron gun in daylight.
// Iron-tier guns = the guns whose grid recipe takes an iron gun part (recipes/grid/gun-*.json); only those can be built from meteoric
// parts, so only their detail atlases get a copy. Deterministic (no noise).

const fs = require('fs');
const path = require('path');
const { decodePng, encodePng } = require('../modelgen/lib.js');
const { extract } = require('./camo-regions.js');

const AS = path.resolve(__dirname, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal');
const TEX = path.join(AS, 'textures', 'item', 'gun');
const OUT = path.join(TEX, 'meteoric');

// bare steel finishes and how strongly each takes the shift (chrome / bright steel less: it is mostly reflection)
const METAL = { 'blued-steel': 1, gunmetal: 1, 'steel-worn': 1, parkerized: 1, 'parkerized-dark': 1, knurled: 1, rail: 1, 'case-hardened': 0.6, chrome: 0.5 };

// The shift: toward a cool grey of the same brightness (a touch darker, as bluing is), mixed in by STRENGTH.
const STRENGTH = 0.6;
const COOL = [0.86, 0.97, 1.16];   // per-channel multipliers of the pixel's luminance (blue-grey, not blue)
const LIFT = [-2, 0, 6];
// AutoShot round 1: on the blue-black blued steel of the Win 21 and Marlin 39A the shift above was invisible in first person. Dark metal
// also gets a grey-blue sheen that grows as the pixel gets darker (0 from mid grey up), so it reads a shade lighter and cooler there.
const DARK_LIFT = [3, 6, 11];
function tint(r, g, b, w) {
  const L = 0.3 * r + 0.59 * g + 0.11 * b;
  const k = STRENGTH * w;
  const t = [L * COOL[0] * 0.97, L * COOL[1] * 0.97, L * COOL[2] * 0.97];
  const dk = Math.max(0, Math.min(1, 1 - L / 128)) * w;
  // + a small fixed cool lift, and the dark sheen, so the already blue-black blued steel (Win 21, Marlin 39A) still reads greyer-blue
  return [0, 1, 2].map((i) => [r, g, b][i] + (t[i] - [r, g, b][i]) * k + LIFT[i] * w + DARK_LIFT[i] * dk).map((v) => Math.max(0, Math.min(255, Math.round(v))));
}

function ironTierGuns() {
  const dir = path.join(AS, 'recipes', 'grid');
  const out = [];
  for (const f of fs.readdirSync(dir)) {
    const m = /^gun-(.+)\.json$/.exec(f);
    if (!m) continue;
    const r = JSON.parse(fs.readFileSync(path.join(dir, f), 'utf8'));
    const iron = Object.values(r.ingredients || {}).some((i) => /:gunpart-/.test(i.code || '') && (i.allowedVariants || []).includes('iron'));
    if (iron) out.push(m[1]);
  }
  return out.sort();
}

function main() {
  fs.mkdirSync(OUT, { recursive: true });
  const keep = new Set();
  let mats = 0, atlases = 0;
  for (const [name, w] of Object.entries(METAL)) {
    const src = path.join(TEX, 'mat', name + '.png');
    if (!fs.existsSync(src)) continue;
    const img = decodePng(fs.readFileSync(src));
    const out = Buffer.from(img.data);
    for (let o = 0; o < out.length; o += 4) {
      if (out[o + 3] === 0) continue;
      const c = tint(out[o], out[o + 1], out[o + 2], w);
      out[o] = c[0]; out[o + 1] = c[1]; out[o + 2] = c[2];
    }
    const f = 'mat-' + name + '.png';
    fs.writeFileSync(path.join(OUT, f), encodePng(img.w, img.h, out));
    keep.add(f); mats++;
  }

  const regions = extract();
  const guns = ironTierGuns();
  for (const gun of guns) {
    const regs = regions[gun];
    const det = path.join(TEX, gun, 'detail.png');
    if (!regs || !fs.existsSync(det)) { console.log('  ' + gun + ': no detail regions, palette materials only'); continue; }
    const atlas = decodePng(fs.readFileSync(det));
    const shape = JSON.parse(fs.readFileSync(path.join(AS, 'shapes', 'item', 'gun', gun + '.json'), 'utf8'));
    const uvSize = (shape.textureSizes && shape.textureSizes.detail ? shape.textureSizes.detail[0] : shape.textureWidth) || 64;
    const scale = atlas.w / uvSize;
    const weight = new Float32Array(atlas.w * atlas.h);   // one shift per pixel even where regions overlap
    for (const r of regs) {
      const w = METAL[r.mat];
      if (!w) continue;
      const x0 = Math.floor(r.uv[0] * scale), y0 = Math.floor(r.uv[1] * scale), x1 = Math.ceil(r.uv[2] * scale), y1 = Math.ceil(r.uv[3] * scale);
      for (let y = Math.max(0, y0); y < Math.min(atlas.h, y1); y++) for (let x = Math.max(0, x0); x < Math.min(atlas.w, x1); x++) weight[y * atlas.w + x] = Math.max(weight[y * atlas.w + x], w);
    }
    const out = Buffer.from(atlas.data);
    let changed = 0;
    for (let i = 0; i < weight.length; i++) {
      const o = i * 4;
      if (!weight[i] || out[o + 3] === 0) continue;
      const c = tint(out[o], out[o + 1], out[o + 2], weight[i]);
      out[o] = c[0]; out[o + 1] = c[1]; out[o + 2] = c[2];
      changed++;
    }
    if (changed === 0) continue;
    const f = gun + '.png';
    fs.writeFileSync(path.join(OUT, f), encodePng(atlas.w, atlas.h, out));
    keep.add(f); atlases++;
  }
  for (const f of fs.readdirSync(OUT)) if (f.endsWith('.png') && !keep.has(f)) fs.unlinkSync(path.join(OUT, f));   // a gun that left the iron tier
  console.log('meteoric textures: ' + mats + ' metal tiles, ' + atlases + ' detail atlases (iron tier: ' + guns.join(', ') + ')');
}
main();
