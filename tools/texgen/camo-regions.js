#!/usr/bin/env node
'use strict';
// Finds out which material every region of each gun's detail atlas was painted from, so camo.js can recolour only the polymer /
// wood / paint regions. The shape generators (tools/modelgen/gen-a.js, gen-b.js, lib.js) do not record that, so they are run here in a
// sandbox: every fs write is swallowed, the generator source is patched in memory (gen-a: element material + decal uv; gen-b: swatch
// tiles) and lib.js's detailed-cuboid builder is wrapped. The generators are NOT modified and nothing under assets/ is written.
// Usage: node tools/texgen/camo-regions.js            -> prints a summary and writes tools/texgen/camo-regions.json
//        require('./camo-regions').extract()          -> { <gunId>: [{ uv:[u0,v0,u1,v1], mat:'polymer-black', el:'receiver' }, ...] } (el: painted parts only)
const fs = require('fs');
const path = require('path');
const Module = require('module');

const MG = path.resolve(__dirname, '..', 'modelgen');
const LIB_MAT = { gm: 'gunmetal', blued: 'blued-steel', steel: 'steel-worn', park: 'parkerized', poly: 'polymer-black', tan: 'polymer-tan', olive: 'polymer-olive',
  wood: 'wood-walnut', woodl: 'wood-light', brass: 'brass', rubber: 'rubber-grip', glass: 'glass-lens', rail: 'rail', knurl: 'knurled', alu: 'aluminum',
  leather: 'leather', black: 'black-paint', rpg: 'rpg-olive', warhead: 'warhead-olive', orange: 'orange-tip', card: 'cardboard', chrome: 'chrome',
  // v060-fix-rust: the keys only tools/modelgen/gen-v06g.js uses (its MATN). Without them every painted part of those materials had no region, so
  // rust.js rusted the Lewis / PPSh / SVD walnut (woodg) and the MP40 bakelite (bake) like steel
  woodg: 'wood-walnut', parkd: 'parkerized-dark', case: 'case-hardened', check: 'wood-checkered', bake: 'bakelite', copper: 'copper', lead: 'lead', shellred: 'shell-red' };

function extract() {
  const REG = [];
  globalThis.__REG = REG;
  const realW = fs.writeFileSync, realM = fs.mkdirSync;
  fs.writeFileSync = () => {}; fs.mkdirSync = () => {};
  const log = console.log; console.log = () => {};
  try {
    // lib.js: wrap the detailed-cuboid builder (used by gen-b guns)
    const lib = require(path.join(MG, 'lib.js'));
    const origD = lib.Gun.prototype.d;
    lib.Gun.prototype.d = function (name, tex, ...rest) {
      const before = this.el.length;
      const r = origD.call(this, name, tex, ...rest);
      const e = this.el[this.el.length - 1];
      if (this.el.length > before && e) for (const f of Object.values(e.faces)) if (f && f.texture === '#detail') REG.push({ gun: this.id, uv: f.uv.slice(), mat: LIB_MAT[tex], el: e.name });
      return r;
    };
    const run = (file, patches) => {
      let src = fs.readFileSync(path.join(MG, file), 'utf8');
      for (const [a, b] of patches) { if (!src.includes(a)) throw new Error(file + ': patch anchor not found: ' + a); src = src.replace(a, b); }
      const m = new Module(path.join(MG, file), module);
      m.filename = path.join(MG, file); m.paths = Module._nodeModulePaths(MG);
      m._compile(src, path.join(MG, file));
    };
    run('gen-a.js', [
      ['const D = deco || {};', 'const D = deco || {}; e.__t = t;'],
      ['f.uv = pos[f._d]; delete f._d;', 'f.uv = pos[f._d]; globalThis.__REG.push({ gun: this.id, uv: pos[f._d].slice(), mat: MAT[e.__t], el: e.name }); delete f._d;'],
    ]);
    run('gen-b.js', [
      ['tiles[key]=pos;', "tiles[key]=pos;globalThis.__REG.push({gun:g.id,uv:[pos.x,pos.y,pos.x+T,pos.y+T],mat:MATN[key]});"],
    ]);
    // v06g-gunpack: the 1915+ gun pack shapes (tools/modelgen/gen-v06g.js, same swatch-tile pass as gen-b). rust.js needs these regions;
    // camo.js skips the pack guns (SKIP_CAMO there): wood-stocked hunting and WWII guns get no camo finishes.
    run('gen-v06g.js', [
      ['tiles[key] = pos;', 'tiles[key] = pos; globalThis.__REG.push({ gun: g.id, uv: [pos.x, pos.y, pos.x + T, pos.y + T], mat: MATN[key] });'],
    ]);
  } finally {
    fs.writeFileSync = realW; fs.mkdirSync = realM; console.log = log;
  }
  const out = {};
  const seen = new Set();
  for (const r of REG) {
    if (!r.mat) continue;
    const k = r.gun + '|' + r.uv.join(',');
    if (seen.has(k)) continue;
    seen.add(k);
    (out[r.gun] = out[r.gun] || []).push(r.el ? { uv: r.uv, mat: r.mat, el: r.el } : { uv: r.uv, mat: r.mat });   // el: the first element that samples it (v060-fix-rust: per-element rust overrides)
  }
  annotateSizes(out);
  return out;
}

// Adds to every region the world size of the faces that sample it, so camo.js / rust.js can make their noise the same size in the
// world whatever the texel density is:  uvPerU = shape-UV units per model unit (median over the region's faces; atlas px/u =
// uvPerU * atlasWidth / uvSize),  size = [w, h] in model units of the biggest face (null when no face of the shape uses the region).
function annotateSizes(out) {
  for (const [gun, regs] of Object.entries(out)) {
    const file = path.join(MG, '..', '..', 'ModernArsenal', 'assets', 'modernarsenal', 'shapes', 'item', 'gun', gun + '.json');
    let faces = [];
    try {
      const shape = JSON.parse(fs.readFileSync(file, 'utf8'));
      for (const e of shape.elements || []) {
        const d = [e.to[0] - e.from[0], e.to[1] - e.from[1], e.to[2] - e.from[2]];
        const dims = { north: [d[0], d[1]], south: [d[0], d[1]], east: [d[2], d[1]], west: [d[2], d[1]], up: [d[0], d[2]], down: [d[0], d[2]] };
        for (const [k, fc] of Object.entries(e.faces || {})) if (fc && fc.texture === '#detail' && dims[k]) {
          const u0 = Math.min(fc.uv[0], fc.uv[2]), u1 = Math.max(fc.uv[0], fc.uv[2]), v0 = Math.min(fc.uv[1], fc.uv[3]), v1 = Math.max(fc.uv[1], fc.uv[3]);
          faces.push({ u0, u1, v0, v1, w: dims[k][0], h: dims[k][1] });
        }
      }
    } catch (err) { faces = []; }
    for (const r of regs) {
      const tol = 0.02, inside = faces.filter((q) => q.u0 >= r.uv[0] - tol && q.u1 <= r.uv[2] + tol && q.v0 >= r.uv[1] - tol && q.v1 <= r.uv[3] + tol);
      const ratios = [];
      for (const q of inside) { if (q.w > 0.2 && q.u1 - q.u0 > 0.05) ratios.push((q.u1 - q.u0) / q.w); if (q.h > 0.2 && q.v1 - q.v0 > 0.05) ratios.push((q.v1 - q.v0) / q.h); }
      ratios.sort((x, y) => x - y);
      r.uvPerU = ratios.length ? ratios[ratios.length >> 1] : null;
      r.size = inside.length ? [Math.max(...inside.map((q) => q.w)), Math.max(...inside.map((q) => q.h))] : null;
    }
  }
}

module.exports = { extract };

if (require.main === module) {
  const out = extract();
  for (const [g, list] of Object.entries(out)) {
    const t = {}; for (const r of list) t[r.mat] = (t[r.mat] || 0) + 1;
    console.log(g.padEnd(8), list.length, JSON.stringify(t));
  }
  fs.writeFileSync(path.join(__dirname, 'camo-regions.json'), JSON.stringify(out));
}
