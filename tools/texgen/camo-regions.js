#!/usr/bin/env node
'use strict';
// Finds out which material every region of each gun's detail atlas was painted from, so camo.js can recolour only the polymer /
// wood / paint regions. The shape generators (tools/modelgen/gen-a.js, gen-b.js, lib.js) do not record that, so they are run here in a
// sandbox: every fs write is swallowed, the generator source is patched in memory (gen-a: element material + decal uv; gen-b: swatch
// tiles) and lib.js's detailed-cuboid builder is wrapped. The generators are NOT modified and nothing under assets/ is written.
// Usage: node tools/texgen/camo-regions.js            -> prints a summary and writes tools/texgen/camo-regions.json
//        require('./camo-regions').extract()          -> { <gunId>: [{ uv:[u0,v0,u1,v1], mat:'polymer-black' }, ...] }
const fs = require('fs');
const path = require('path');
const Module = require('module');

const MG = path.resolve(__dirname, '..', 'modelgen');
const LIB_MAT = { gm: 'gunmetal', blued: 'blued-steel', steel: 'steel-worn', park: 'parkerized', poly: 'polymer-black', tan: 'polymer-tan', olive: 'polymer-olive',
  wood: 'wood-walnut', woodl: 'wood-light', brass: 'brass', rubber: 'rubber-grip', glass: 'glass-lens', rail: 'rail', knurl: 'knurled', alu: 'aluminum',
  leather: 'leather', black: 'black-paint', rpg: 'rpg-olive', warhead: 'warhead-olive', orange: 'orange-tip', card: 'cardboard', chrome: 'chrome' };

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
      if (this.el.length > before && e) for (const f of Object.values(e.faces)) if (f && f.texture === '#detail') REG.push({ gun: this.id, uv: f.uv.slice(), mat: LIB_MAT[tex] });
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
      ['f.uv = pos[f._d]; delete f._d;', 'f.uv = pos[f._d]; globalThis.__REG.push({ gun: this.id, uv: pos[f._d].slice(), mat: MAT[e.__t] }); delete f._d;'],
    ]);
    run('gen-b.js', [
      ['tiles[key]=pos;', "tiles[key]=pos;globalThis.__REG.push({gun:g.id,uv:[pos.x,pos.y,pos.x+T,pos.y+T],mat:MATN[key]});"],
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
    (out[r.gun] = out[r.gun] || []).push({ uv: r.uv, mat: r.mat });
  }
  return out;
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
