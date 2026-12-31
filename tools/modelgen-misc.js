// Generator for non-gun item shapes (attachments, ammo, grenades, rocket, gunparts, gunkit, bench). Run: node tools/modelgen-misc.js
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..');
const OUT = path.join(ROOT, 'ModernArsenal/assets/modernarsenal/shapes');
const r3 = v => Math.round(v * 1000) / 1000;
const FACES = ['north', 'east', 'south', 'west', 'up', 'down'];

// Detail textures (written by tools/texgen-misc.js). mode: stretch = whole PNG over each face; tile = k texels per unit
const TD = {
  lens: { p: 'modernarsenal:item/attachment/lens', m: 's' }, reddotlens: { p: 'modernarsenal:item/attachment/reddotlens', m: 's' },
  fibre: { p: 'modernarsenal:item/attachment/fibre', m: 's' }, turret: { p: 'modernarsenal:item/attachment/turret', m: 't', k: 8 },
  knurl: { p: 'modernarsenal:item/attachment/knurl', m: 't', k: 8 }, supp: { p: 'modernarsenal:item/attachment/suppressor', m: 't', k: 5 },
  case: { p: 'modernarsenal:item/ammo/case', m: 's' }, jacket: { p: 'modernarsenal:item/ammo/jacket', m: 's' }, leadj: { p: 'modernarsenal:item/ammo/lead', m: 's' },
  headstamp: { p: 'modernarsenal:item/ammo/headstamp', m: 's' }, shell: { p: 'modernarsenal:item/ammo/shell', m: 't', k: 8 }, shellbase: { p: 'modernarsenal:item/ammo/shellbase', m: 't', k: 8 },
  frag: { p: 'modernarsenal:item/grenade/frag', m: 't', k: 6 }, flash: { p: 'modernarsenal:item/grenade/flash', m: 't', k: 6 }, metalx: { p: 'modernarsenal:item/grenade/metal', m: 's' },
  warhead: { p: 'modernarsenal:item/misc/warhead', m: 't', k: 5 }, band: { p: 'modernarsenal:item/misc/band', m: 's' }, cloth: { p: 'modernarsenal:item/misc/cloth', m: 't', k: 6 },
  detail: { p: 'modernarsenal:block/gunsmithbench/detail', m: 's' },
  lensclear: { p: 'modernarsenal:item/attachment/lensclear', m: 's' }, anodized: { p: 'modernarsenal:item/attachment/anodized', m: 't', k: 5 },
  shellcrimp: { p: 'modernarsenal:item/ammo/shellcrimp', m: 's' }, flashhole: { p: 'modernarsenal:item/grenade/hole', m: 's' },
  leathermat: { p: 'modernarsenal:item/misc/leathermat', m: 's' }, traylabel: { p: 'modernarsenal:item/ammo/traylabel', m: 's' }
};
const CALS12 = ['9mm', '45acp', '50ae', '556', '762x39', '762x51', '50bmg', '12ga', '22lr', '3030', '3006', '357', '303', '762x25', '762x54r', '792x57'];   // 0.520: + .303 British, 0.600 pre.1: + 7.62x25 Tokarev (the name stays)
TD.anodblue = { p: 'modernarsenal:item/attachment/anodblue', m: 't', k: 5 }; TD.iron = { p: 'modernarsenal:item/gunpart/iron', m: 't', k: 6 }; TD.ironb = { p: 'modernarsenal:item/gunpart/iron-bright', m: 't', k: 6 };
TD.steel = { p: 'modernarsenal:item/gunpart/steel', m: 't', k: 6 }; TD.steelb = { p: 'modernarsenal:item/gunpart/steel-bright', m: 't', k: 6 };   // v060-fix2-rust2: the steel parts' bare machined steel
for (const f of CALS12) { TD['traylabel-' + f] = { p: 'modernarsenal:item/ammo/traylabel-' + f, m: 's' }; TD['dieband-' + f] = { p: 'modernarsenal:item/handloading/dieband-' + f, m: 's' }; }
for (const k of ['small', 'largepistol', 'smallrifle', 'largerifle', 'shotshell', '50bmg']) { TD['plabel-' + k] = { p: 'modernarsenal:item/handloading/primerlabel-' + k, m: 's' }; TD['pcup-' + k] = { p: 'modernarsenal:item/handloading/primercup-' + k, m: 's' }; }
TD.compoundlabel = { p: 'modernarsenal:item/handloading/compoundlabel', m: 's' }; TD.paste = { p: 'modernarsenal:item/handloading/paste', m: 't', k: 8 };   // v060-fix-items
for (const f of CALS12) TD['tray-' + f] = { p: 'modernarsenal:item/ammo/tray-' + f, m: 't', k: 6 };   // per-caliber card colour (tools/texgen-misc.js)
// every optic's glass: only the face pointing out of the optic carries the lens texture, the other 5 faces take the housing material
const LENS_TEX = new Set(['lens', 'lensclear', 'reddotlens', 'glass-lens', 'glass-red']);
const LENS_OUT = [[/^lens_(front|red)(_[bc])?$|^emitter/, 'east'], [/^lens_rear(_[bc])?$/, 'west']];   // the stepped-octagon cylinder adds _b/_c slices that must follow the same rule
class Shape {
  constructor(size, bench) { this.size = size; this.bench = bench; this.els = []; this.tex = {}; this.sx = 0; this.sy = 0; this.sz = 0; this.map = {}; this.nameMap = []; this.housing = 'black-paint'; }
  box(name, f, t, tex, rot) {
    const off = [this.sx, this.sy, this.sz];
    const from = [0, 1, 2].map(i => Math.min(f[i], t[i]) + off[i]);
    const to = [0, 1, 2].map(i => Math.max(f[i], t[i]) + off[i]);
    for (const [re, to2] of this.nameMap) if (re.test(name)) { tex = to2; break; }
    if (this.map[tex]) tex = this.map[tex];
    this.tex[tex] = true;
    let lensOut = null, housing = null;
    if (LENS_TEX.has(tex)) {
      for (const [re, face] of LENS_OUT) if (re.test(name)) { lensOut = face; break; }
      if (lensOut) { housing = this.map[this.housing] || this.housing; this.tex[housing] = true; }
    }
    const d = [to[0] - from[0], to[1] - from[1], to[2] - from[2]];
    const dims = { north: [d[0], d[1]], south: [d[0], d[1]], east: [d[2], d[1]], west: [d[2], d[1]], up: [d[0], d[2]], down: [d[0], d[2]] };
    const faces = {};
    const S = this.size;
    for (const k of FACES) {
      let [w, h] = dims[k]; let uv;
      let ftex = tex, td = TD[tex];
      if (lensOut && k !== lensOut) { ftex = housing; td = TD[housing]; }
      if (td && td.m === 's') uv = [0, 0, S, S];
      else if (td) { const kk = td.k; w = Math.min(Math.max(w * kk, 1), S); h = Math.min(Math.max(h * kk, 1), S); uv = [0, 0, w, h]; }
      else {
        w = Math.min(Math.max(w, 0.1), S); h = Math.min(Math.max(h, 0.1), S);
        let ox = 0, oy = 0;
        { const hh = this.hash(name + k); ox = (hh % 1000) / 1000 * (S - w); oy = ((hh >>> 10) % 1000) / 1000 * (S - h); }   // hashed UV offset on every shape, bench included (no repeated streak on every leg)
        uv = [ox, oy, ox + w, oy + h];
      }
      faces[k] = { texture: '#' + ftex, uv: uv.map(r3) };
    }
    const el = { name, from: from.map(r3), to: to.map(r3), faces };
    if (rot) {
      const o = rot.o ? [rot.o[0] + off[0], rot.o[1] + off[1], rot.o[2] + off[2]] : [0, 1, 2].map(i => (from[i] + to[i]) / 2);
      el.rotationOrigin = o.map(r3);
      el['rotation' + rot.axis.toUpperCase()] = rot.a;
    }
    this.els.push(el); return this;
  }
  hash(s) { let h = 7; for (const c of s) h = (h * 31 + c.charCodeAt(0)) >>> 0; return h; }
  // axis-aligned stepped octagon cylinder along axis (3 overlapping cuboids); start = centre of start face; sq = plain square prism
  cyl(axis, name, start, len, r, tex, sq, oct) {   // oct: stepped octagon even below r 0.35 (v060: small round parts such as spent cases)
    const [x, y, z] = start;
    const ins = Math.min(0.03, Math.abs(len) / 8);
    const mk = (n, ha, hb, i0) => { // ha, hb = half extents on the two perpendicular axes; i0 = inset at both ends along the axis (avoids coplanar end caps / z-fighting)
      const L0 = i0, L1 = len - i0; let f, t;
      if (axis === 'x') { f = [x + L0, y - ha, z - hb]; t = [x + L1, y + ha, z + hb]; }
      else if (axis === 'y') { f = [x - ha, y + L0, z - hb]; t = [x + ha, y + L1, z + hb]; }
      else { f = [x - ha, y - hb, z + L0]; t = [x + ha, y + hb, z + L1]; }
      this.box(n, f, t, tex);
    };
    if (sq || (r < 0.35 && !oct)) { mk(name, r * (sq ? 1 : 0.9), r * (sq ? 1 : 0.9), 0); return this; }
    mk(name, r, r * 0.42, 0); mk(name + '_b', r * 0.42, r, ins); mk(name + '_c', r * 0.7, r * 0.7, ins * 2);
    return this;
  }
  json() {
    const textures = {};
    for (const k of Object.keys(this.tex)) textures[k] = TD[k] ? TD[k].p : (this.bench ? 'modernarsenal:block/gunsmithbench/' + k : 'modernarsenal:item/gun/mat/' + k);
    if (this.bench) textures.particle = textures.side || Object.values(textures)[0];
    return { textureWidth: this.size, textureHeight: this.size, textures, elements: this.els };
  }
}
// Z-fight resolver: when two elements have same-facing faces in the same plane that overlap, pull the thicker element's face
// inward by 0.03 u (the thin detail then stands proud) and repeat until no coplanar overlaps remain.
function dezfight(els) {
  const DIRS = [['east', 0, 1], ['west', 0, -1], ['up', 1, 1], ['down', 1, -1], ['south', 2, 1], ['north', 2, -1]];
  for (let pass = 0; pass < 12; pass++) {
    let changed = false;
    for (let i = 0; i < els.length; i++) for (let j = i + 1; j < els.length; j++) {
      const a = els[i], b = els[j];
      for (const [, ax, sg] of DIRS) {
        const pa = sg > 0 ? a.to[ax] : a.from[ax], pb = sg > 0 ? b.to[ax] : b.from[ax];
        if (Math.abs(pa - pb) > 0.004) continue;
        let area = 1; for (let k = 0; k < 3; k++) if (k !== ax) area *= Math.max(0, Math.min(a.to[k], b.to[k]) - Math.max(a.from[k], b.from[k]));
        if (area < 0.0025) continue;
        const ta = a.to[ax] - a.from[ax], tb = b.to[ax] - b.from[ax];
        const t = ta >= tb ? a : b, tt = Math.max(ta, tb);
        if (tt < 0.08) continue;
        if (sg > 0) t.to[ax] = r3(t.to[ax] - 0.03); else t.from[ax] = r3(t.from[ax] + 0.03);
        changed = true;
      }
    }
    if (!changed) break;
  }
}
// metal gun parts: the parts are modelled in the gun palette names (gunmetal / blued-steel for the body, steel-worn for the filed bearing
// surfaces) and written twice with those swapped for the part metal: the iron part (-iron) gets the pitted forged-iron tile and the filed
// bright iron (v060-fix-rust), the steel part (v060-fix2-rust2) bare machined steel and its polished bright tone, so iron and steel read
// apart at slot size by their ingot colours (warm brown-grey vs light neutral grey) and each part keeps two tones
const SW_IRON = { gunmetal: 'iron', 'blued-steel': 'iron', 'steel-worn': 'ironb' }, SW_STEEL = { gunmetal: 'steel', 'blued-steel': 'steel', 'steel-worn': 'steelb' };
function metalJson(shape, SW) {
  const j = shape.json(); let txt = JSON.stringify(j.elements); for (const [k, v] of Object.entries(SW)) txt = txt.split('"#' + k + '"').join('"#' + v + '"');
  j.elements = JSON.parse(txt); for (const k of Object.keys(SW)) delete j.textures[k];
  for (const v of new Set(Object.values(SW))) if (txt.includes('"#' + v + '"')) j.textures[v] = TD[v].p;
  return j;
}
function save(rel, shape) {
  dezfight(shape.els);
  const p = path.join(OUT, rel + '.json'); fs.mkdirSync(path.dirname(p), { recursive: true });
  const metal = /^item\/gunpart\/(barrelshort|barrellong|barrelheavy|receiversmall|receiverlarge|mechanism)$/.test(rel);
  if (metal && rel !== 'item/gunpart/barrelheavy') { const j = metalJson(shape, SW_IRON); fs.writeFileSync(path.join(OUT, rel + '-iron.json'), JSON.stringify(j, null, 1)); console.log(rel + '-iron', j.elements.length); }
  fs.writeFileSync(p, JSON.stringify(metal ? metalJson(shape, SW_STEEL) : shape.json(), null, 1)); console.log(rel, shape.els.length);
}
const S = () => { const s = new Shape(32, false); s.nameMap = [[/^lens_red/, 'reddotlens'], [/^lens_(front|rear|loose)$/, 'lens'], [/^fibre$/, 'fibre'], [/^turret.*cap$|^zoom_ring$|^battery_cap$|^clamp_bolt$/, 'knurl'], [/^turret/, 'turret']]; return s; };

// ===== ATTACHMENTS (real sizes at 32 u = 1 m; mount origins: optics bottom-centre, suppressor rear-centre, foregrip/laser/extmag top-centre) =====
{ // red dot (Aimpoint/EOTech class): 2.5 u long (8 cm), 1.75 u tall incl. mount, 1.25 u wide; lens axis y=1.1
  const s = S(); s.map = { 'black-paint': 'anodblue' }; s.nameMap.unshift([/^lens_rear$/, 'lensclear']);
  s.box('base', [-1.25, 0, -0.75], [1.25, 0.5, 0.75], 'black-paint');
  s.box('base_notch', [-0.75, 0, -0.85], [0.75, 0.4, 0.85], 'black-paint');
  s.cyl('z', 'clamp_knob', [-0.5, 0.25, 0.7], 0.6, 0.35, 'knurl');
  s.box('clamp_lever', [-0.75, 0.0, 0.7], [-0.25, 0.25, 1.2], 'gunmetal');
  // open-frame sight: the view-model pass draws every texel opaque (alpha test only), so a glass pane would be a black wall.
  // The window is an empty opening (y 0.65..1.25, z -0.4..0.4); the reticle dot is a screen overlay (viewmodel.json opticDot).
  s.box('body_floor', [-1.25, 0.5, -0.5], [0.75, 0.65, 0.5], 'black-paint');
  s.box('body_l', [-1.25, 0.65, -0.5], [0.75, 1.25, -0.4], 'black-paint');
  s.box('body_r', [-1.25, 0.65, 0.4], [0.75, 1.25, 0.5], 'black-paint');
  s.box('body_roof', [-1.25, 1.25, -0.5], [0.75, 1.5, 0.5], 'black-paint');
  s.box('hood_top', [0.25, 1.25, -0.6], [1.25, 1.55, 0.6], 'black-paint');
  s.box('hood_top_b', [0.25, 1.55, -0.45], [1.25, 1.75, 0.45], 'black-paint');
  s.box('hood_l', [0.5, 0.5, -0.6], [1.25, 1.5, -0.4], 'black-paint');
  s.box('hood_r', [0.5, 0.5, 0.4], [1.25, 1.5, 0.6], 'black-paint');
  s.box('eyering_l', [-1.5, 0.5, -0.5], [-1.0, 1.5, -0.4], 'black-paint');
  s.box('eyering_r', [-1.5, 0.5, 0.4], [-1.0, 1.5, 0.5], 'black-paint');
  s.box('eyering_b', [-1.5, 0.5, -0.4], [-1.0, 0.65, 0.4], 'black-paint');
  s.box('eyering_t', [-1.5, 1.25, -0.4], [-1.0, 1.5, 0.4], 'black-paint');
  s.cyl('y', 'turret_top', [-0.25, 1.25, 0], 0.75, 0.25, 'gunmetal');
  s.cyl('y', 'turret_top_cap', [-0.25, 1.9, 0], 0.15, 0.28, 'knurl');
  s.cyl('z', 'turret_side', [-0.25, 1.0, 0.4], 0.6, 0.25, 'gunmetal');
  s.cyl('z', 'turret_side_cap', [-0.25, 1.0, 0.95], 0.15, 0.28, 'knurl');
  s.box('battery_cap', [-0.9, 1.5, -0.25], [-0.5, 1.7, 0.25], 'gunmetal');
  // 0.510 art: everything above the mount is squashed to 70 % in height (the sight line drops from 1.1 to 0.92 u: config/viewmodel.json opticSightHeight)
  for (const e of s.els) for (const k of ['from', 'to']) if (e[k][1] > 0.5) e[k][1] = r3(0.5 + (e[k][1] - 0.5) * 0.7);
  save('item/attachment/reddot', s);
}
{ // ACOG TA31: 4.75 u long (15 cm), 46 mm objective; lens axis y=1.25
  const s = S(); s.map = { 'black-paint': 'anodized' };
  s.box('mount_base', [-2.0, 0, -0.6], [2.0, 0.5, 0.6], 'black-paint');
  s.box('mount_notch', [-1.0, 0, -0.75], [1.0, 0.4, 0.75], 'black-paint');
  s.cyl('z', 'clamp_knob', [-1.5, 0.25, 0.55], 0.55, 0.3, 'knurl');
  s.box('clamp_lever', [-1.0, 0.1, 0.55], [0.25, 0.4, 1.05], 'gunmetal');
  s.box('riser', [-1.75, 0.4, -0.5], [1.75, 0.85, 0.5], 'black-paint');
  s.box('rear_mount', [-2.4, 0.4, -0.4], [-1.75, 1.0, 0.4], 'black-paint');
  s.cyl('x', 'tube', [-1.9, 1.25, 0], 3.7, 0.55, 'black-paint');
  s.cyl('x', 'bell_front', [1.5, 1.25, 0], 0.9, 0.75, 'black-paint');
  s.cyl('x', 'bell_lip', [2.25, 1.25, 0], 0.2, 0.82, 'gunmetal');
  s.cyl('x', 'lens_front', [2.4, 1.25, 0], 0.07, 0.62, 'glass-lens', true);
  s.cyl('x', 'eyepiece', [-2.4, 1.25, 0], 0.7, 0.6, 'rubber-grip');
  s.cyl('x', 'eyepiece_step', [-1.9, 1.25, 0], 0.4, 0.68, 'black-paint');
  s.cyl('x', 'lens_rear', [-2.45, 1.25, 0], 0.06, 0.42, 'glass-lens', true);
  s.box('top_housing', [-1.5, 1.65, -0.3], [1.25, 2.0, 0.3], 'black-paint');
  s.box('fibre', [-1.25, 1.95, -0.2], [1.0, 2.15, 0.2], 'fibre');
  s.box('fibre_cap', [1.0, 1.7, -0.25], [1.4, 2.1, 0.25], 'fibre');
  s.cyl('y', 'turret_top', [-0.25, 1.65, 0], 0.6, 0.3, 'gunmetal');
  s.cyl('y', 'turret_top_cap', [-0.25, 2.2, 0], 0.15, 0.33, 'knurl');
  s.cyl('z', 'turret_side', [-0.25, 1.25, 0.45], 0.6, 0.3, 'gunmetal');
  s.cyl('z', 'turret_side_cap', [-0.25, 1.25, 1.0], 0.15, 0.33, 'knurl');
  save('item/attachment/acog', s);
}
{ // long-range scope (3-9x40 hunting class): 10.5 u (33 cm), 1 in tube (r 0.4), 40 mm objective in a 47 mm bell (r 0.74), 40 mm ocular
  // (r 0.6); axis y=1.3 (38 mm over the rail: medium rings on a flat top). v0.600 fix pass: was a 31 mm tube in 50 mm bells on 7 cm
  // tall square block rings (axis 1.5): it read 1.5x too big at the hip. Round ring clamps on short feet now; config/viewmodel.json
  // opticSightHeight.attachment-scope follows the axis height.
  const s = S(); s.map = { 'black-paint': 'anodized' };
  const AY = 1.3;
  s.box('base_rail', [-3.25, 0, -0.6], [3.25, 0.35, 0.6], 'black-paint');
  for (const [n, x] of [['a', -2.85], ['b', 2.35]]) {
    s.box('ring_' + n + '_foot', [x, 0.35, -0.5], [x + 0.5, AY - 0.3, 0.5], 'black-paint');
    s.cyl('x', 'ring_' + n, [x, AY, 0], 0.5, 0.52, 'black-paint');
    s.cyl('z', 'ring_' + n + '_screw', [x + 0.25, AY - 0.05, 0.45], 0.22, 0.12, 'knurl', true);
  }
  s.cyl('x', 'tube', [-3.6, AY, 0], 7.0, 0.4, 'black-paint');
  s.cyl('x', 'bell_a', [2.9, AY, 0], 0.5, 0.55, 'black-paint');
  s.cyl('x', 'bell_b', [3.4, AY, 0], 1.45, 0.74, 'black-paint');
  s.cyl('x', 'bell_lip', [4.8, AY, 0], 0.25, 0.78, 'gunmetal');
  s.cyl('x', 'lens_front', [5.0, AY, 0], 0.08, 0.64, 'glass-lens', true);
  s.cyl('x', 'ocular', [-4.9, AY, 0], 1.4, 0.6, 'black-paint');
  s.cyl('x', 'ocular_rubber', [-5.25, AY, 0], 0.4, 0.66, 'rubber-grip');
  s.cyl('x', 'lens_rear', [-5.3, AY, 0], 0.07, 0.46, 'glass-lens', true);
  s.cyl('x', 'zoom_ring', [-3.5, AY, 0], 0.6, 0.52, 'knurl');
  s.cyl('x', 'ocular_step', [-3.9, AY, 0], 0.4, 0.5, 'gunmetal');
  s.cyl('y', 'turret_elev', [0.25, AY + 0.35, 0], 0.45, 0.32, 'gunmetal');
  s.cyl('y', 'turret_elev_cap', [0.25, AY + 0.8, 0], 0.22, 0.28, 'knurl');
  s.cyl('z', 'turret_wind', [0.25, AY, 0.35], 0.5, 0.32, 'gunmetal');
  s.cyl('z', 'turret_wind_cap', [0.25, AY, 0.85], 0.22, 0.28, 'knurl');
  s.cyl('z', 'parallax', [1.25, AY, -0.85], 0.5, 0.28, 'gunmetal');
  s.cyl('z', 'parallax_cap', [1.25, AY, -1.05], 0.2, 0.3, 'knurl');
  save('item/attachment/scope', s);
}
{ // suppressor: rear-centre, +X; 5 u long (16 cm), 1.2 u diameter
  const s = S(); s.map = { 'black-paint': 'supp' };
  s.cyl('x', 'mount', [0, 0, 0], 0.6, 0.45, 'steel-worn');
  s.cyl('x', 'rear_ring', [0.5, 0, 0], 0.5, 0.65, 'black-paint');
  s.cyl('x', 'body', [1.0, 0, 0], 3.5, 0.6, 'black-paint');
  s.cyl('x', 'band_a', [1.9, 0, 0], 0.15, 0.63, 'knurled');
  s.cyl('x', 'band_b', [2.9, 0, 0], 0.15, 0.63, 'knurled');
  s.cyl('x', 'band_c', [3.7, 0, 0], 0.15, 0.63, 'knurled');
  s.cyl('x', 'end_ring', [4.4, 0, 0], 0.3, 0.64, 'black-paint');
  s.cyl('x', 'end_cap', [4.5, 0, 0], 0.5, 0.52, 'steel-worn');
  s.box('wrench_flat_a', [4.6, -0.3, -0.6], [5.0, 0.3, 0.6], 'steel-worn');
  s.box('wrench_flat_b', [4.6, -0.6, -0.3], [5.0, 0.6, 0.3], 'steel-worn');
  s.cyl('x', 'bore', [4.95, 0, 0], 0.07, 0.25, 'black-paint', true);
  save('item/attachment/suppressor', s);
}
{ // vertical foregrip: top-centre, -Y; 3.5 u (11 cm) tall, 1 u thick. Tan polymer, one smooth core with three finger swells (no zebra rings); element names grip0..3 (derive-anchors finds the left-hand foregrip anchor gripLfg by /^gripd/)
  const s = S();
  s.box('clamp', [-0.75, -0.5, -0.6], [0.75, 0, 0.6], 'black-paint');
  s.cyl('z', 'clamp_knob', [0, -0.25, 0.5], 0.5, 0.3, 'knurl');
  s.box('clamp_foot', [-0.6, -0.65, -0.45], [0.6, -0.4, 0.45], 'black-paint');
  s.cyl('y', 'neck', [0, -0.55, 0], -0.5, 0.4, 'polymer-tan', true);
  s.cyl('y', 'grip0', [0, -1.0, 0], -2.4, 0.46, 'polymer-tan');
  [[-1.2, 0.62], [-1.95, 0.66], [-2.7, 0.6]].forEach(([y, r], i) => s.cyl('y', 'grip' + (i + 1), [0, y, 0], -0.6, r, 'polymer-tan'));
  s.cyl('y', 'cap', [0, -3.4, 0], -0.3, 0.58, 'rubber-grip');
  s.box('front_groove', [0.42, -3.0, -0.25], [0.5, -1.1, 0.25], 'rubber-grip');
  save('item/attachment/foregrip', s);
}
{ // laser / light module: top-centre, -Y; a parkerized-green cylinder 2.4 u (7.5 cm) long with a bright red emitter lens and a switch
  const s = S(); s.map = { 'black-paint': 'anodized' };
  s.box('clamp', [-0.8, -0.5, -0.5], [0.8, 0, 0.5], 'black-paint');
  s.cyl('z', 'clamp_knob', [0.25, -0.25, 0.45], 0.5, 0.25, 'knurl');
  s.cyl('x', 'body', [-1.1, -1.0, 0], 2.2, 0.5, 'parkerized');
  s.cyl('x', 'front_bezel', [1.1, -1.0, 0], 0.3, 0.56, 'gunmetal');
  s.box('emitter', [1.4, -1.25, -0.28], [1.45, -0.75, 0.28], 'glass-red');
  s.box('emitter_ir', [1.38, -1.5, -0.12], [1.43, -1.38, 0.12], 'glass-lens');
  s.box('switch', [-0.6, -1.0, 0.45], [0.1, -0.75, 0.62], 'orange-tip');
  s.cyl('x', 'battery_cap', [-1.4, -1.0, 0], 0.3, 0.46, 'knurl');
  s.box('adjust', [0.3, -1.55, -0.15], [0.7, -1.3, 0.15], 'gunmetal');
  save('item/attachment/laser', s);
}
{ // generic extended magazine: top-centre, -Y; flush solid top face at y=0 (2.2 x 1.3 u), 7.5 u long. Olive polymer, a gentle forward curve, thin ribs
  const s = S();
  s.box('lips', [-1.1, -0.5, -0.65], [1.1, 0, 0.65], 'black-paint');
  for (let i = 0; i < 4; i++) s.box('body' + i, [-1.1 + i * 0.12, -0.4 - (i + 1) * 1.62, -0.65], [1.1 + i * 0.12, -0.4 - i * 1.62 + (i ? 0.02 : 0), 0.65], 'polymer-olive');
  for (let i = 0; i < 4; i++) { const x0 = i * 0.12 + 0.12; s.box('rib' + i, [-1.0 + x0, -1.5 - i * 1.5, 0.64], [1.0 + x0, -1.62 - i * 1.5, 0.72], 'black-paint'); s.box('ribb' + i, [-1.0 + x0, -1.5 - i * 1.5, -0.72], [1.0 + x0, -1.62 - i * 1.5, -0.64], 'black-paint'); }
  s.box('window', [-0.2, -5.3, 0.64], [0.6, -3.5, 0.78], 'black-paint');
  s.box('window_rounds', [-0.1, -5.1, 0.78], [0.5, -3.7, 0.83], 'brass');
  s.box('floorplate', [-0.7, -7.5, -0.75], [1.6, -6.9, 0.75], 'gunmetal');
  s.box('floor_tab', [1.0, -7.9, -0.45], [1.6, -7.2, 0.45], 'gunmetal');
  s.box('clip_link', [-0.3, -0.4, 0.5], [0.3, 0, 0.8], 'steel-worn');
  save('item/attachment/extmag', s);
}
{ // v052-heavy: Thompson 50-round drum (Type L), only for the Thompson. Real size: 6.75 in (171 mm) across, about 60 mm thick, blued
  // pressed steel. Origin = the Thompson's magazine mount (gun 14.8, 0.7, 8): the drum hangs under the magazine well, between the
  // trigger guard and the vertical foregrip, its T-rib slid into the receiver's guides (it slides in and out sideways, either side).
  // v0.700: the drum's axis runs ALONG THE BORE (x), as on the real gun: the rounds lie nose forward in it, so its round faces look at the
  // muzzle and at the shooter and the side view shows its narrow rim; the winding key is on the front face. Before, the axis ran across
  // the gun (z) and the drum stood in it like a wheel (reported on ModDB).
  const s = S();
  const X = 1.12, C = [X, 0.82, 0], R = 5.36 / 2 / Math.cos(11.25 * Math.PI / 180), T = 0.94;   // X: the rear face stands just ahead of the trigger guard (gun x 14.9); R: the stepped disc's flats span the real 171 mm
  // a 16-gon as four axis-aligned slabs whose corners lie on the circle (at 11.25 + 22.5 k degrees): a stepped disc, no star points
  const disc = (name, r, x0, x1, tex) => {
    [11.25, 33.75, 56.25, 78.75].forEach((deg, i) => {
      const a = r * Math.cos(deg * Math.PI / 180), b = r * Math.sin(deg * Math.PI / 180), ins = i * 0.01;   // each slab inset a hair more (no coplanar faces)
      s.box(name + (i ? '_' + 'abc'[i - 1] : ''), [X + x0 + ins, C[1] - b, C[2] - a], [X + x1 - ins, C[1] + b, C[2] + a], tex);
    });
  };
  disc('drum_body', R, -T, T, 'blued-steel');
  disc('drum_face_f', R * 0.86, T - 0.04, T + 0.08, 'gunmetal');
  disc('drum_face_b', R * 0.86, -T - 0.08, -T + 0.04, 'gunmetal');
  // v0.600: the stamped concentric ridge of the real drum face: a raised blued ring plate on each face (the face read as one flat grey disc)
  disc('drum_ridge_f', R * 0.62, T + 0.035, T + 0.125, 'blued-steel');
  disc('drum_ridge_b', R * 0.62, -T - 0.125, -T - 0.035, 'blued-steel');
  disc('drum_ridge_fc', R * 0.42, T + 0.07, T + 0.16, 'gunmetal');
  disc('drum_ridge_bc', R * 0.42, -T - 0.16, -T - 0.07, 'gunmetal');
  s.cyl('x', 'drum_hub', [X + T + 0.06, C[1], C[2]], 0.14, 0.5, 'steel-worn');
  s.box('drum_key', [X + T + 0.18, C[1] - 0.12, C[2] - 0.15], [X + T + 0.28, C[1] + 0.12, C[2] + 1.5], 'steel-worn');
  s.box('drum_key_tab', [X + T + 0.18, C[1] - 0.3, C[2] + 1.2], [X + T + 0.34, C[1] + 0.3, C[2] + 1.55], 'steel-worn');
  s.box('drum_neck', [0.24, 3.3, -0.62], [1.72, 3.7, 0.62], 'blued-steel');
  s.box('drum_rib', [0.2, 3.56, -1.3], [1.78, 3.74, 1.3], 'gunmetal');
  save('item/attachment/drum50', s);
}

// ================= AMMO =================
const mm = v => v / 31.25;
function cartridge(s, name, cx, cz, p) {
  const L = mm(p.len), D = mm(p.dia), BL = mm(p.bl), BD = mm(p.bd);
  const r = D / 2, rimH = mm(1.5), rr = mm(p.rim || p.dia * 1.08) / 2;
  s.box(name + '_stamp', [cx - rr, -0.04, cz - rr], [cx + rr, 0, cz + rr], 'headstamp');
  s.cyl('y', name + '_rim', [cx, 0, cz], rimH, rr, 'case', true);
  const nk = p.neckLen ? mm(p.neckLen) : 0, sh = p.neckLen ? mm(4) : 0;
  s.cyl('y', name + '_case', [cx, rimH, cz], L - rimH - nk - sh, r, 'case', true);
  if (p.neckLen) {
    s.cyl('y', name + '_shoulder', [cx, L - nk - sh, cz], sh, (r + BD / 2) / 2 * 1.05, 'case', true);
    s.cyl('y', name + '_neck', [cx, L - nk, cz], nk, BD / 2 * 1.1, 'case', true);
  }
  const by = L - mm(p.seat || 0), body = BL * 0.55;
  const J = t => t === 'lead' ? 'leadj' : t === 'copper' ? 'jacket' : t;
  s.cyl('y', name + '_bullet', [cx, by, cz], body, BD / 2, J(p.btex), true);
  s.cyl('y', name + '_nose1', [cx, by + body, cz], BL * 0.25, BD / 2 * 0.78, J(p.btex), true);
  s.cyl('y', name + '_nose2', [cx, by + body + BL * 0.25, cz], BL * 0.2, BD / 2 * 0.5, J(p.ntex), true);
}
function tray(s, W, Dp, wallH, file) {
  if (file) s.map = { cardboard: 'tray-' + file };
  s.box('tray_floor', [-W / 2 - 0.12, -0.35, -Dp / 2 - 0.12], [W / 2 + 0.12, -0.04, Dp / 2 + 0.12], 'cardboard');
  s.box('tray_front', [-W / 2 - 0.12, -0.04, -Dp / 2 - 0.12], [W / 2 + 0.12, wallH, -Dp / 2 - 0.02], 'cardboard');
  s.box('tray_back', [-W / 2 - 0.12, -0.04, Dp / 2 + 0.02], [W / 2 + 0.12, wallH, Dp / 2 + 0.12], 'cardboard');
  s.box('tray_left', [-W / 2 - 0.12, -0.04, -Dp / 2 - 0.02], [-W / 2 - 0.02, wallH, Dp / 2 + 0.02], 'cardboard');
  s.box('tray_right', [W / 2 + 0.02, -0.04, -Dp / 2 - 0.02], [W / 2 + 0.12, wallH, Dp / 2 + 0.02], 'cardboard');
  const ly = wallH * 0.2, lh = Math.min(0.25, wallH * 0.6);   // white label strip on the front wall
  s.box('label_strip', [-W / 2 + 0.08, ly, -Dp / 2 - 0.17], [W / 2 - 0.08, ly + lh, -Dp / 2 - 0.12], file ? 'traylabel-' + file : 'traylabel');
}
// neat cardboard tray holding a cols x rows grid of standing cartridges
function cluster(file, cols, rows, p) {
  const s = S(); s.sx = 8; s.sz = 8; s.sy = 6;
  const pitch = mm(p.rim || p.dia) * 1.12 + 0.03;
  const W = cols * pitch, Dp = rows * pitch;
  tray(s, W, Dp, Math.min(mm(p.len) * 0.45, 0.9), file);
  for (let i = 0; i < cols; i++) for (let j = 0; j < rows; j++)
    cartridge(s, 'c' + i + '_' + j, -W / 2 + pitch * (i + 0.5), -Dp / 2 + pitch * (j + 0.5), p);
  save('item/ammo/' + file, s);
}
cluster('9mm', 4, 3, { len: 19, dia: 9.9, bl: 10, bd: 9.0, seat: 4, rim: 10, btex: 'copper', ntex: 'copper' });
cluster('45acp', 3, 3, { len: 23, dia: 12.0, bl: 12, bd: 11.5, seat: 6, rim: 12.3, btex: 'copper', ntex: 'lead' });
cluster('50ae', 3, 2, { len: 32.6, dia: 14.0, bl: 15, bd: 12.7, seat: 9, rim: 14.5, btex: 'copper', ntex: 'copper' });
const rifle = (len, dia, bl, bd, nk, btex, ntex) => ({ len, dia, bl, bd, neckLen: nk, seat: 6, rim: dia, btex, ntex });
cluster('556', 4, 3, rifle(45, 9.5, 20, 5.7, 8, 'copper', 'orange-tip'));
cluster('762x39', 3, 3, rifle(38.7, 11.3, 18, 7.8, 8, 'copper', 'steel-worn'));
cluster('762x51', 3, 3, rifle(51, 11.9, 24, 7.8, 10, 'copper', 'copper'));
cluster('50bmg', 3, 2, rifle(99, 20.4, 38, 12.9, 18, 'copper', 'orange-tip'));
// v06g-gunpack: the 1915+ gun pack calibers (real case dimensions; .22 LR is a rimfire: no neck, the bullet sits in the case mouth)
cluster('22lr', 5, 3, { len: 15.6, dia: 5.7, bl: 13.8, bd: 5.6, seat: 4, rim: 7.0, btex: 'lead', ntex: 'lead' });
cluster('3030', 3, 3, { len: 51, dia: 11.9, bl: 22, bd: 7.8, neckLen: 9.5, seat: 8, rim: 12.7, btex: 'copper', ntex: 'lead' });   // flat-nose soft point: the lead nose is the tip key
cluster('3006', 3, 3, rifle(63.3, 11.9, 27.5, 7.8, 10, 'copper', 'copper'));
cluster('357', 4, 3, { len: 32.8, dia: 9.6, bl: 14.2, bd: 9.1, seat: 7, rim: 9.8, btex: 'copper', ntex: 'copper' });
// 0.520 .303 British (C.I.P.): case 56.4 mm, base 11.7 mm (0.460 in), RIM 13.7 mm (0.540 in), neck 8.4 mm long, bullet 7.92 mm, cartridge 78.1 mm (21.7 mm of the Mk VII spitzer shows)
cluster('303', 3, 3, { len: 56.4, dia: 11.7, bl: 27.7, bd: 7.9, neckLen: 8.4, seat: 6, rim: 13.7, btex: 'copper', ntex: 'copper' });
// 0.600 pre.1 7.62x25mm Tokarev (C.I.P.): bottleneck case 25.0 mm, base 9.83 mm, rim 9.95 mm, neck 8.5 mm across (about 5.5 mm long), bullet 7.85 mm and about 14 mm long, cartridge 35.2 mm
cluster('762x25', 4, 3, { len: 25, dia: 9.83, bl: 14, bd: 7.85, neckLen: 5.5, seat: 3.8, rim: 9.95, btex: 'copper', ntex: 'copper' });
// 0.600 pre.1 7.62x54mmR (C.I.P.): case 53.72 mm, base 12.37 mm, RIM 14.48 mm, neck about 8.5 mm long, bullet 7.92 mm, cartridge 77.16 mm (23.4 mm of the L spitzer shows)
cluster('762x54r', 3, 3, { len: 53.7, dia: 12.4, bl: 28.5, bd: 7.9, neckLen: 8.5, seat: 5, rim: 14.5, btex: 'copper', ntex: 'copper' });
// 0.600 pre.1 7.92x57mm Mauser (C.I.P.): RIMLESS case 57.0 mm, rim / base 11.95 mm, neck about 8.5 mm, bullet 8.2 mm, military cartridge 80.6 mm (23.6 mm of the s.S. shows)
cluster('792x57', 3, 3, rifle(57.0, 11.95, 29.6, 8.2, 8.5, 'copper', 'copper'));
{ // 12ga shells
  const s = S(); s.sx = 8; s.sz = 8; s.sy = 6;
  const cols = 3, rows = 2, pitch = 0.95, W = cols * pitch, Dp = rows * pitch;
  tray(s, W, Dp, 0.7, '12ga');
  for (let i = 0; i < cols; i++) for (let j = 0; j < rows; j++) {
    const cx = -W / 2 + pitch * (i + 0.5), cz = -Dp / 2 + pitch * (j + 0.5), r = 0.4, n = 's' + i + '_' + j;
    s.box(n + '_stamp', [cx - 0.42, -0.04, cz - 0.42], [cx + 0.42, 0, cz + 0.42], 'headstamp');
    s.cyl('y', n + '_base', [cx, 0, cz], 0.55, r * 1.05, 'shellbase');
    s.cyl('y', n + '_hull', [cx, 0.55, cz], 1.55, r, 'shell');
    s.cyl('y', n + '_crimp', [cx, 2.1, cz], 0.12, r * 0.8, 'shellcrimp', true);
  }
  save('item/ammo/12ga', s);
}

// ================= HANDLOADING (spent cases, hull, primers, priming compound, press, bullet mould) =================
// Spent cases: the cartridge of the ammo tray without its bullet, mouth open (a dark bore just proud of the neck), a few standing
// and one or two lying on their side in a loose pile (no tray: brass picked up off the ground). Same dimensions as cluster() above.
function emptyCase(s, name, at, axis, p, dir = 1) {
  // axis 'y' = standing (at = centre of the base); 'x' / 'z' = lying, rim at `at`, mouth towards +axis (dir -1 = towards -axis)
  // v060-fix-items: round (stepped octagon) at every size, an extraction groove above the rim of a rimless case (the rim then reads as a ring),
  // the shoulder steps down to the neck, and the open mouth is a dark bore inside a brass lip (it was a flat black square end)
  const L = mm(p.len), D = mm(p.dia), BD = mm(p.bd), r = D / 2, rimH = mm(1.4), rr = mm(p.rim || p.dia * 1.08) / 2;
  const nk = p.neckLen ? mm(p.neckLen) : 0, sh = p.neckLen ? mm(4) : 0, grH = mm(1.3);
  const rimmed = rr > r * 1.04;
  const [x, y, z] = at;
  const pt = (d) => axis === 'x' ? [x + d * dir, y, z] : axis === 'z' ? [x, y, z + d * dir] : [x, y + d, z];
  const len = (l) => l * (axis === 'y' ? 1 : dir);
  const c = (n, d0, l, rad, tex) => s.cyl(axis, name + n, pt(d0), len(l), rad, tex, false, true);
  c('_rim', 0, rimH, rr, 'case');
  const b0 = rimmed ? rimH : rimH + grH;
  if (!rimmed) c('_groove', rimH, grH, r * 0.78, 'case');
  c('_case', b0, L - b0 - nk - sh, r, 'case');
  let lipR = r;
  if (p.neckLen) {
    c('_shoulder', L - nk - sh, sh, (r + BD / 2) / 2 * 1.08, 'case');
    c('_neck', L - nk, nk, BD / 2 * 1.1, 'case');
    lipR = BD / 2 * 1.1;
  }
  // the open mouth: a dark bore (0.62 of the lip) standing just proud of the mouth face, so the brass lip stays visible around it
  c('_mouth', L - 0.02, 0.04, lipR * 0.62, 'black-paint');
  if (axis === 'y') s.box(name + '_stamp', [x - rr * 0.8, y - 0.03, z - rr * 0.8], [x + rr * 0.8, y, z + rr * 0.8], 'headstamp');
}
// loose pile: [kind, x, z] with kind 'up' (standing) or 'x+', 'x-', 'z+', 'z-' (lying, rim at x,z, mouth towards that direction)
function casingPile(file, p, layout) {
  const s = S(); s.sx = 8; s.sz = 8; s.sy = 6;
  const rr = mm(p.rim || p.dia * 1.08) / 2;
  layout.forEach(([k, x, z], i) => {
    const n = 'k' + i;
    if (k === 'up') emptyCase(s, n, [x, 0, z], 'y', p);
    else emptyCase(s, n, [x, rr, z], k[0], p, k[1] === '+' ? 1 : -1);
  });
  save('item/casing/' + file, s);
}
// pistol cases: short, so the pile is a tight cluster; rifle cases lie in a small fan. Units: shape units (31.25 mm).
const PILE_PISTOL = (d) => [['up', 0, 0], ['up', d * 1.3, -0.04], ['up', 0.6 * d, d * 1.35], ['x+', -d * 0.4, -d * 1.5], ['z-', d * 2.4, d * 1.2]];
const PILE_RIFLE = (d, L) => [['up', 0, 0], ['up', d * 1.3, 0.05], ['up', d * 0.6, d * 1.35], ['x+', -L * 0.9, -d * 1.5], ['z+', d * 2.4, -L * 0.3]];
const CASEP = {
  '9mm': { len: 19, dia: 9.9, bd: 9.0, rim: 10 }, '45acp': { len: 23, dia: 12.0, bd: 11.5, rim: 12.3 }, '50ae': { len: 32.6, dia: 14.0, bd: 12.7, rim: 14.5 },
  '556': { len: 45, dia: 9.5, bd: 5.7, neckLen: 8, rim: 9.5 }, '762x39': { len: 38.7, dia: 11.3, bd: 7.8, neckLen: 8, rim: 11.3 },
  '762x51': { len: 51, dia: 11.9, bd: 7.8, neckLen: 10, rim: 11.9 }, '50bmg': { len: 99, dia: 20.4, bd: 12.9, neckLen: 18, rim: 20.4 },
  // v06g-gunpack; 0.510: the spent .22 LR rimfire case (recovered as scrap brass)
  '22lr': { len: 15.6, dia: 5.7, bd: 5.6, rim: 7.0 },
  '3030': { len: 51, dia: 11.9, bd: 7.8, neckLen: 9.5, rim: 12.7 }, '3006': { len: 63.3, dia: 11.9, bd: 7.8, neckLen: 10, rim: 12 },
  '357': { len: 32.8, dia: 9.6, bd: 9.1, rim: 9.8 }, '38spl': { len: 29.3, dia: 9.6, bd: 9.1, rim: 9.8 },
  '303': { len: 56.4, dia: 11.7, bd: 7.9, neckLen: 8.4, rim: 13.7 },   // 0.520: rimmed
  '762x25': { len: 25, dia: 9.83, bd: 7.85, neckLen: 5.5, rim: 9.95 },   // 0.600 pre.1: rimless bottleneck
  '762x54r': { len: 53.7, dia: 12.4, bd: 7.9, neckLen: 8.5, rim: 14.5 },   // 0.600 pre.1: rimmed
  '792x57': { len: 57.0, dia: 11.95, bd: 8.2, neckLen: 8.5, rim: 11.95 },   // 0.600 pre.1: rimless
};
for (const [cal, p] of Object.entries(CASEP)) {
  const d = mm(p.rim), L = mm(p.len);
  casingPile(cal, p, p.neckLen ? PILE_RIFLE(d, L) : PILE_PISTOL(d));
}
// fired 12 gauge hull: brass head, red hull, the crimp folded open into a ragged square mouth (four flaps), dark inside
function spentHull(s, n, at, axis, dir = 1) {
  const r = 0.4, [x, y, z] = at;
  const pt = (d) => axis === 'x' ? [x + d * dir, y, z] : axis === 'z' ? [x, y, z + d * dir] : [x, y + d, z];
  const len = (l) => l * (axis === 'y' ? 1 : dir);
  s.cyl(axis, n + '_base', pt(0), len(0.55), r * 1.05, 'shellbase');
  s.cyl(axis, n + '_hull', pt(0.55), len(1.5), r, 'shell');
  s.cyl(axis, n + '_mouth', pt(2.0), len(0.07), r * 0.72, 'black-paint', true);
  // open crimp: thin flaps standing past the hull end on four sides (the folds of a star crimp, opened up)
  const t = 0.07, h = 0.2, e = 2.05, a = r * 0.86;
  const flap = (fn, u0, u1, v0, v1) => {   // u/v = the two axes across the hull, measured from its centre
    if (axis === 'y') s.box(fn, [x + u0, y + e, z + v0], [x + u1, y + e + h, z + v1], 'shell');
    else if (axis === 'x') s.box(fn, [x + e * dir, y + u0, z + v0], [x + (e + h) * dir, y + u1, z + v1], 'shell');
    else s.box(fn, [x + u0, y + v0, z + e * dir], [x + u1, y + v1, z + (e + h) * dir], 'shell');
  };
  flap(n + '_flap_n', -a * 0.7, a * 0.7, -a, -a + t);
  flap(n + '_flap_s', -a * 0.7, a * 0.7, a - t, a);
  flap(n + '_flap_w', -a, -a + t, -a * 0.7, a * 0.7);
  flap(n + '_flap_e', a - t, a, -a * 0.7, a * 0.7);
  if (axis === 'y') s.box(n + '_stamp', [x - 0.4, y - 0.03, z - 0.4], [x + 0.4, y, z + 0.4], 'headstamp');
}
{ const s = S(); s.sx = 8; s.sz = 8; s.sy = 6;
  spentHull(s, 'h0', [0, 0, 0], 'y'); spentHull(s, 'h1', [0.95, 0, 0.25], 'y'); spentHull(s, 'h2', [-0.6, 0.42, -1.05], 'x', 1);
  save('item/casing/12ga', s); }
// v060-fix-items: the ejected-case effect (src/Firearms/Client/CasingFx.cs) draws ONE clean case per caliber: lying along +X (mouth +X), centred
// on the origin, the same emptyCase() as the piles; the fired 12 gauge hull likewise. Shape units (32 u = 1 m); the renderer sets the size.
for (const [cal, p] of Object.entries(CASEP)) { const s = S(); emptyCase(s, 'c', [-mm(p.len) / 2, 0, 0], 'x', p); save('item/casing/fx/' + cal, s); }
{ const s = S(); spentHull(s, 'h', [-1.12, 0, 0], 'x', 1); save('item/casing/fx/12ga', s); }

// primers: one round tin of percussion caps with the size's colour on its lid label, and a few loose caps spilled in front (v060-fix-items: the second,
// open tin and the two coloured bands made 6-7 horizontal stripes, a striped cake at icon size). 0.510 art: each size has its own label colour and cup
// metal (tools/texgen-misc.js PRIMER), the large sizes a wider tin and bigger cups.
const PRIMERS = { primer: ['small', 0.52, 0.09, 0.34], 'primer-largepistol': ['largepistol', 0.62, 0.12, 0.34], 'primer-smallrifle': ['smallrifle', 0.52, 0.09, 0.34],
  'primer-largerifle': ['largerifle', 0.62, 0.12, 0.34], 'primer-shotshell': ['shotshell', 0.66, 0.15, 0.5], 'primer-50bmg': ['50bmg', 0.72, 0.17, 0.34] };
for (const [code, [k, R0, cr, th0]] of Object.entries(PRIMERS)) {
  const s = S(); s.sx = 8; s.sz = 8; s.sy = 6; const L = 'plabel-' + k, C = 'pcup-' + k, R = R0 * 1.25, th = th0 * 1.1;
  s.cyl('y', 'tin', [0, 0, 0], th, R, 'aluminum');
  s.cyl('y', 'lid', [0, th - 0.02, 0], 0.12, R + 0.05, 'aluminum');
  s.cyl('y', 'label', [0, th + 0.1, 0], 0.06, R * 0.84, L, false, true);   // 0.06: the octagon's three boxes step 0.0075 apart (no coplanar tops)
  const pc = Math.max(0.1, cr * 0.9);
  [[R + 0.35, 0.15], [R + 0.2, -0.45], [R + 0.75, -0.2], [0.25, R + 0.3], [R + 0.55, 0.5]].forEach(([cx, cz], i) => s.cyl('y', 'loose' + i, [cx, 0, cz], 0.09, pc, C, true));
  save('item/handloading/' + code, s);
}

// priming compound (v060-fix-items): a squat tin with a bright red label band, open, full of pale paste, its lid leaning against it (was a brown
// turned-wood jar with a grey heap: a brown block at icon size)
{ const s = S(); s.sx = 8; s.sz = 8; s.sy = 6; const R = 0.62, H = 0.7;
  s.cyl('y', 'tin', [0, 0, 0], H, R, 'aluminum');
  s.cyl('y', 'tin_label', [0, H * 0.2, 0], H * 0.5, R + 0.03, 'compoundlabel', false, true);
  s.cyl('y', 'tin_rim', [0, H - 0.08, 0], 0.08, R + 0.04, 'aluminum');
  s.cyl('y', 'paste', [0, H - 0.1, 0], 0.14, R - 0.08, 'paste', false, true);
  s.cyl('y', 'paste_heap', [0.08, H + 0.04, -0.05], 0.1, R * 0.5, 'paste', false, true);
  // the lid, standing on its edge and leaning back against the tin (rotated about Z at its foot)
  const LR = R + 0.06;   // a hair wider than the rim, so its side faces are not in the label band's and the rim's planes
  for (const [n, a, b] of [['lid', LR, LR * 0.42], ['lid_b', LR * 0.42, LR], ['lid_c', LR * 0.7, LR * 0.7]])
    s.box(n, [R + 0.42, 0, -b], [R + 0.54, 2 * a, b], 'aluminum', { axis: 'z', a: 24, o: [R + 0.48, 0, 0] });
  s.box('lid_label', [R + 0.535, R * 0.45, -R * 0.55], [R + 0.56, R * 1.65, R * 0.55], 'compoundlabel', { axis: 'z', a: 24, o: [R + 0.48, 0, 0] });
  save('item/handloading/primingcompound', s); }

// reloading press: bench-mounted cast "C" frame on a hardwood board, die in the head, ram with shell holder, side lever with a grip
{ const s = S(); s.sx = 8; s.sz = 8; s.sy = 4;
  s.box('board', [-2.6, 0, -1.8], [2.6, 0.45, 1.8], 'wood-walnut');
  s.box('base', [-1.1, 0.45, -1.1], [1.1, 1.25, 1.2], 'gunmetal');
  s.box('column', [-0.55, 1.25, 0.55], [0.55, 7.9, 1.25], 'gunmetal');
  s.box('head', [-0.85, 6.7, -0.85], [0.85, 7.9, 1.25], 'gunmetal');
  s.cyl('y', 'die', [0, 5.5, 0], 3.2, 0.36, 'steel-worn');
  s.cyl('y', 'die_nut', [0, 7.9, 0], 0.4, 0.56, 'knurl');
  s.cyl('y', 'die_cap', [0, 8.3, 0], 0.35, 0.3, 'steel-worn');
  s.cyl('y', 'ram', [0, 1.25, 0], 2.7, 0.42, 'chrome');
  s.cyl('y', 'shellholder', [0, 3.95, 0], 0.3, 0.5, 'steel-worn');
  s.box('pivot', [0.55, 2.2, -0.35], [1.15, 3.0, 0.35], 'gunmetal');
  s.box('bolt_a', [-0.9, 0.45, -0.9], [-0.6, 0.6, -0.6], 'steel-worn');
  s.box('bolt_b', [0.6, 0.45, -0.9], [0.9, 0.6, -0.6], 'steel-worn');
  const lev = { axis: 'z', a: 22.5, o: [1.0, 2.6, 0] };
  s.box('lever', [1.0, 2.45, -0.14], [6.2, 2.75, 0.14], 'steel-worn', lev);
  s.box('lever_grip', [5.4, 2.3, -0.3], [7.0, 2.9, 0.3], 'rubber-grip', lev);
  save('item/handloading/reloadingpress', s); }

// bullet mould: two-cavity iron block on wooden handles (the halves part at a thin seam), sprue cutter on top. Chunky so the icon reads.
{ const s = S(); s.sx = 8; s.sz = 8; s.sy = 7;
  s.box('block_a', [0.6, 0, -0.85], [3.0, 1.4, -0.05], 'steel-worn');
  s.box('block_b', [0.6, 0, 0.05], [3.0, 1.4, 0.85], 'steel-worn');
  s.box('seam', [0.65, 0.05, -0.05], [2.95, 1.35, 0.05], 'black-paint');
  s.box('sprue', [0.7, 1.4, -0.75], [2.7, 1.6, 0.75], 'gunmetal');
  s.cyl('y', 'sprue_pin', [2.45, 1.6, 0.45], 0.2, 0.14, 'brass', true);
  for (const [i, cx] of [[0, 1.2], [1, 2.0]]) s.cyl('y', 'cavity' + i, [cx, 1.58, 0], 0.05, 0.22, 'black-paint', true);
  s.box('arm_a', [-0.6, 0.35, -0.7], [0.6, 0.95, -0.25], 'steel-worn');
  s.box('arm_b', [-0.6, 0.35, 0.25], [0.6, 0.95, 0.7], 'steel-worn');
  s.box('ferrule_a', [-1.0, 0.28, -0.78], [-0.55, 1.02, -0.17], 'brass');
  s.box('ferrule_b', [-1.0, 0.28, 0.17], [-0.55, 1.02, 0.78], 'brass');
  s.box('handle_a', [-5.2, 0.32, -0.74], [-1.0, 0.98, -0.21], 'wood-light');
  s.box('handle_b', [-5.2, 0.32, 0.21], [-1.0, 0.98, 0.74], 'wood-light');
  save('item/handloading/bulletmould', s); }

// ================= 0.510 AMMUNITION CHAIN (case die, crude press, black powder) =================
// case die: a threaded die body (1-px thread rings) with a coloured caliber band (the caliber's tray hue), a knurled lock ring and the bore on top, and
// a spent case of its caliber standing beside it. 0.510 art: one shape per caliber; the body is wider for a fatter case and taller for a longer one, so
// the .22 die is a small stub and the .50 BMG die a big barrel. v060-fix-items: the chrome punch lying beside the die made the icon a mallet; it is gone.
const DIEP = { '22lr': [15.6, 5.7], '9mm': [19, 9.9], '45acp': [23, 12], '50ae': [32.6, 14], '556': [45, 9.5], '762x39': [38.7, 11.3], '762x51': [51, 11.9], '50bmg': [99, 20.4],
  '12ga': [70, 20], '3030': [51, 11.9], '3006': [63.3, 11.9], '357': [32.8, 9.6], '303': [56.4, 11.7], '762x25': [25, 9.83], '762x54r': [53.7, 12.4], '792x57': [57.0, 11.95] };
function caseDie(s, h, r, B) {
  const tTop = h * 0.5, pitch = 0.11;
  s.cyl('y', 'die_core', [0, 0, 0], h - 0.36, r - 0.02, 'gunmetal');
  for (let i = 0, y = 0.04; y + pitch * 0.5 < tTop; i++, y += pitch) s.cyl('y', 'thread' + i, [0, y, 0], pitch * 0.5, r + 0.03, 'steel-worn');   // thread crests
  if (B) s.cyl('y', 'die_band', [0, tTop + 0.04, 0], h * 0.26, r + 0.04, B);
  s.cyl('y', 'die_ring', [0, h - 0.48, 0], 0.32, r + 0.16, 'knurl');
  s.cyl('y', 'die_cap', [0, h - 0.16, 0], 0.16, r * 0.72, 'steel-worn');
  s.cyl('y', 'die_bore', [0, h - 0.02, 0], 0.04, r * 0.36, 'black-paint', true);
}
for (const [cal, [len, dia]] of Object.entries(DIEP)) {
  const s = S(); s.sx = 8; s.sz = 8; s.sy = 6; const h = 1.2 + len * 0.012, r = 0.42 + dia * 0.022;
  caseDie(s, h, r, 'dieband-' + cal);
  if (cal === '12ga') spentHull(s, 'k', [-1.0, 0.42, -r - 0.62], 'x');   // lying in front, like the long rifle cases
  else {   // a case that would tower over its die (.50 BMG) lies in front of it instead
    const p = CASEP[cal], rr = mm(p.rim) / 2;
    if (mm(p.len) > h * 1.1) emptyCase(s, 'k', [-mm(p.len) * 0.35, rr, -r - rr - 0.2], 'x', p);
    else emptyCase(s, 'k', [r + 0.15 + rr, 0, -0.45], 'y', p);
  }
  save('item/handloading/casedie-' + cal, s);
}
{ const s = S(); s.sx = 8; s.sz = 8; s.sy = 6;   // the generic die (kept for tools that still look it up)
  caseDie(s, 1.6, 0.62, null);
  emptyCase(s, 'k', [0.62 + 0.45, 0, -0.45], 'y', CASEP['556']);
  save('item/handloading/casedie', s); }

// crude press: a wooden board and posts with a copper crossbar, a copper screw with a T handle, a copper shell holder on the board
{ const s = S(); s.sx = 8; s.sz = 8; s.sy = 4;
  s.box('board', [-2.4, 0, -1.5], [2.4, 0.45, 1.5], 'wood-light');
  s.box('post_l', [-1.7, 0.45, -0.35], [-1.15, 5.2, 0.35], 'wood-walnut');
  s.box('post_r', [1.15, 0.45, -0.35], [1.7, 5.2, 0.35], 'wood-walnut');
  s.box('crossbar', [-2.0, 4.6, -0.45], [2.0, 5.3, 0.45], 'copper');
  s.cyl('y', 'screw', [0, 2.0, 0], 4.2, 0.22, 'copper', true);
  s.box('handle', [-1.3, 6.1, -0.12], [1.3, 6.35, 0.12], 'copper');
  s.cyl('y', 'ram_head', [0, 1.55, 0], 0.45, 0.42, 'copper');
  s.cyl('y', 'holder', [0, 0.45, 0], 0.4, 0.5, 'copper');
  s.box('peg_a', [-1.55, 0.45, 0.9], [-1.25, 0.65, 1.2], 'wood-walnut');
  save('item/handloading/crudepress', s); }

// black powder: a small wooden keg with copper hoops, open, a heap of black grains on top and a wooden scoop stuck in it. v060-fix-items: a bulged
// barrel (three staves sections), the loose lid and the scoop beside it are gone (they stuck out at both sides and made the keg small in the slot)
{ const s = S(); s.sx = 8; s.sz = 8; s.sy = 6;
  s.cyl('y', 'keg_low', [0, 0, 0], 0.45, 0.72, 'wood-walnut');
  s.cyl('y', 'keg_mid', [0, 0.4, 0], 0.72, 0.8, 'wood-walnut');
  s.cyl('y', 'keg_top', [0, 1.07, 0], 0.45, 0.72, 'wood-walnut');
  s.cyl('y', 'hoop_low', [0, 0.18, 0], 0.16, 0.77, 'copper', false, true);
  s.cyl('y', 'hoop_mid', [0, 0.69, 0], 0.14, 0.85, 'copper', false, true);
  s.cyl('y', 'hoop_high', [0, 1.2, 0], 0.16, 0.77, 'copper', false, true);
  s.cyl('y', 'powder', [0, 1.45, 0], 0.1, 0.6, 'black-paint', true);
  s.cyl('y', 'powder_heap', [-0.05, 1.55, 0.05], 0.14, 0.36, 'gunmetal', true);
  const sc = { axis: 'z', a: -30, o: [0.2, 1.5, 0] };
  s.box('scoop_handle', [0.17, 1.45, -0.07], [0.31, 2.35, 0.07], 'wood-light', sc);
  s.box('scoop_cup', [0.08, 1.4, -0.16], [0.4, 1.62, 0.16], 'wood-light', sc);
  save('item/handloading/blackpowder', s); }

// ================= ROCKET (PG-7) =================
// Shared profile: tools/modelgen/pg7.js (the RPG-7's loaded round in gen-b.js uses the same one).
//   item/ammo/rocket: the full round (warhead, motor, booster, folded fins), 950 mm at 32 u/m, nose +X.
//   entity/rocket:    the flight body (booster burnt off, fins open) at true size for an entity shape (16 u per block, size 1), nose +X,
//                     centred on the entity's rotation pivot (8, 1.6, 8) = Pos + half the 0.2 hitbox height (EntityShapeRenderer).
const P7 = require('./modelgen/pg7');
function rocket(s, kind, u, X) {
  s.map = { 'warhead-olive': 'warhead', 'steel-worn': 'metalx' };
  s.nameMap = [[/band/, 'band']];
  const MAT = { orange: 'orange-tip', steel: 'steel-worn', warhead: 'warhead-olive', black: 'black-paint', rpg: 'rpg-olive', card: 'cardboard', band: 'band' };
  const R = P7.body(kind);
  for (const q of R.segments) s.cyl('x', q.n, [X(q.b), 0, 0], (q.b - q.a) * u, q.r * u, MAT[q.m]);
  for (const q of R.bands) s.cyl('x', q.n, [X(q.b), 0, 0], (q.b - q.a) * u, q.r * u, MAT[q.m]);
  const F = R.fins, t = F.t / 2 * u, r0 = F.r0 * u, r1 = F.r1 * u, x0 = X(F.b), x1 = X(F.a);
  s.box('fin_up', [x0, r0, -t], [x1, r1, t], 'black-paint');
  s.box('fin_down', [x0, -r1, -t], [x1, -r0, t], 'black-paint');
  s.box('fin_front', [x0, -t, r0], [x1, t, r1], 'black-paint');
  s.box('fin_back', [x0, -t, -r1], [x1, t, -r0], 'black-paint');
}
{ const s = S(); s.sx = 8; s.sy = 1.6; s.sz = 8; const u = P7.U_PER_MM / 2; rocket(s, 'flight', u, mm => (P7.LENGTH / 2 - mm) * u); save('entity/rocket', s); }
{ const s = S(); s.sx = 8; s.sy = 8; s.sz = 8; const u = P7.U_PER_MM; rocket(s, 'round', u, mm => 15 - mm * u); save('item/ammo/rocket', s); }

// ================= GRENADES =================
function pinRing(s, x, y, z, tex) {
  s.box('ring_a', [x, y, z - 0.1], [x + 0.9, y + 0.12, z + 0.1], tex);
  s.box('ring_b', [x, y + 0.6, z - 0.1], [x + 0.9, y + 0.72, z + 0.1], tex);
  s.box('ring_c', [x, y, z - 0.1], [x + 0.12, y + 0.72, z + 0.1], tex);
  s.box('ring_d', [x + 0.8, y, z - 0.1], [x + 0.92, y + 0.72, z + 0.1], tex);
}
{ // M67 frag
  const s = S(); s.sx = 8; s.sz = 8; s.sy = 6;
  s.map = { 'warhead-olive': 'frag', 'steel-worn': 'metalx' };
  const T = 'warhead-olive';
  s.cyl('y', 'body_bot', [0, 0, 0], 0.3, 0.55, T);
  s.cyl('y', 'body_a', [0, 0.3, 0], 0.45, 0.9, T);
  s.cyl('y', 'body_mid', [0, 0.75, 0], 1.1, 1.1, T);
  s.cyl('y', 'body_b', [0, 1.85, 0], 0.45, 0.9, T);
  s.cyl('y', 'body_top', [0, 2.3, 0], 0.3, 0.55, T);
  s.cyl('y', 'neck', [0, 2.6, 0], 0.35, 0.5, 'steel-worn');
  s.cyl('y', 'fuze', [0, 2.95, 0], 0.4, 0.4, 'gunmetal');
  s.box('fuze_head', [-0.35, 3.0, -0.35], [0.5, 3.4, 0.35], 'steel-worn');
  s.box('spoon_a', [0.5, 2.1, -0.3], [0.85, 3.3, 0.3], 'steel-worn');
  s.box('spoon_b', [0.7, 1.3, -0.3], [1.2, 2.2, 0.3], 'steel-worn');
  s.box('spoon_c', [1.0, 0.7, -0.3], [1.3, 1.3, 0.3], 'steel-worn');
  s.box('pin', [-0.1, 3.0, -1.0], [0.3, 3.2, -0.1], 'steel-worn');
  pinRing(s, 0.2, 3.05, -1.0, 'steel-worn');
  s.cyl('y', 'band', [0, 1.6, 0], 0.15, 1.12, 'black-paint');
  save('item/grenade/frag', s);
}
{ // M84 flash
  const s = S(); s.sx = 8; s.sz = 8; s.sy = 5.5;
  s.map = { gunmetal: 'flash', 'steel-worn': 'metalx' };
  const T = 'black-paint', HOLE = 'flashhole';
  s.cyl('y', 'body', [0, 0, 0], 3.2, 0.78, 'gunmetal');
  s.cyl('y', 'cap_bot', [0, -0.15, 0], 0.15, 0.82, T);
  s.cyl('y', 'cap_top', [0, 3.2, 0], 0.35, 0.82, T);
  s.cyl('y', 'neck', [0, 3.55, 0], 0.3, 0.5, 'steel-worn');
  s.cyl('y', 'fuze', [0, 3.85, 0], 0.4, 0.4, 'gunmetal');
  s.box('fuze_head', [-0.35, 3.9, -0.35], [0.5, 4.2, 0.35], 'steel-worn');
  s.box('spoon_a', [0.4, 2.3, -0.28], [0.8, 4.2, 0.28], 'steel-worn');
  s.box('spoon_b', [0.55, 0.9, -0.28], [1.0, 2.4, 0.28], 'steel-worn');
  s.box('pin', [-0.1, 3.9, -1.0], [0.3, 4.1, -0.1], 'steel-worn');
  pinRing(s, 0.2, 3.95, -1.0, 'steel-worn');
  [0.45, 1.35, 2.25].forEach((y, i) => {
    s.box('hole_s' + i, [-0.25, y, -0.8], [0.25, y + 0.4, -0.7], HOLE);
    s.box('hole_n' + i, [-0.25, y, 0.7], [0.25, y + 0.4, 0.8], HOLE);
    s.box('hole_e' + i, [0.7, y, -0.25], [0.8, y + 0.4, 0.25], HOLE);
    s.box('hole_w' + i, [-0.8, y, -0.25], [-0.7, y + 0.4, 0.25], HOLE);
  });
  s.cyl('y', 'stripe', [0, 3.0, 0], 0.1, 0.84, 'black-paint');
  save('item/grenade/flash', s);
}

// ================= GUNPARTS =================
const P = () => { const s = S(); s.sx = 8; s.sy = 8; s.sz = 8; return s; };
{ // barrelshort: a pistol / SMG barrel (Browning tilting type): square chamber hood with the case mouth at the back, locking lug below,
  // round tube, crowned muzzle with the bore (v060-fix2-rust2: the hood, lug and muzzle face make it read as a barrel at slot size)
  const s = P();
  s.cyl('x', 'tube', [-2.0, 0, 0], 5.3, 0.5, 'gunmetal');
  s.box('hood', [-3.7, -0.62, -0.68], [-1.4, 0.78, 0.68], 'steel-worn');
  s.box('chamber_mouth', [-3.76, -0.28, -0.3], [-3.7, 0.32, 0.3], 'black-paint');
  s.box('lug', [-3.1, -1.3, -0.38], [-1.9, -0.62, 0.38], 'gunmetal');
  s.box('lug_pin', [-2.85, -1.15, -0.44], [-2.45, -0.8, 0.44], 'steel-worn');
  s.box('feed_ramp', [-3.6, -0.86, -0.32], [-3.1, -0.62, 0.32], 'gunmetal');
  s.cyl('x', 'crown', [3.3, 0, 0], 0.45, 0.6, 'steel-worn');
  s.cyl('x', 'bore_front', [3.75, 0, 0], 0.02, 0.24, 'black-paint', true);
  save('item/gunpart/barrelshort', s);
}
{ // barrellong: a rifle barrel (AR pattern): barrel extension with the locking lugs, the tube, the gas tube running back over it, the
  // gas block with the triangular front sight tower, a slotted flash hider (v060-fix2-rust2: a little stouter, the sight tower and
  // flash hider larger, the bore at the muzzle, so the slot icon is not a thin line)
  const s = P();
  s.cyl('x', 'tube', [-5.2, 0, 0], 10.8, 0.5, 'gunmetal');
  s.cyl('x', 'chamber', [-7.6, 0, 0], 2.4, 0.72, 'steel-worn');
  s.cyl('x', 'lugs', [-7.9, 0, 0], 0.3, 0.55, 'gunmetal');
  s.cyl('x', 'nut', [-5.3, 0, 0], 0.5, 0.62, 'gunmetal');
  s.box('gas_tube', [-5.0, 0.55, -0.16], [2.6, 0.82, 0.16], 'steel-worn');
  s.box('gas_block', [2.5, -0.7, -0.66], [3.9, 0.95, 0.66], 'gunmetal');
  s.box('sight_tower', [2.8, 0.95, -0.3], [3.6, 2.3, 0.3], 'gunmetal');
  s.box('sight_post', [3.05, 2.3, -0.1], [3.35, 2.75, 0.1], 'steel-worn');
  s.box('bayonet_lug', [3.2, -1.15, -0.2], [3.8, -0.7, 0.2], 'gunmetal');
  s.cyl('x', 'flash_hider', [5.6, 0, 0], 1.6, 0.66, 'black-paint');
  for (const [i, y] of [[0, 0.45], [1, -0.45]]) s.box('slot_' + i, [6.0, y - 0.12, -0.7], [6.9, y + 0.12, 0.7], 'steel-worn');
  s.cyl('x', 'bore', [7.2, 0, 0], 0.02, 0.28, 'steel-worn', true);
  s.cyl('x', 'bore_hole', [7.22, 0, 0], 0.02, 0.18, 'black-paint', true);
  save('item/gunpart/barrellong', s);
}
{ // barrelheavy: a fluted bull barrel (.50 BMG class) with a two-chamber muzzle brake (v060-fix2-rust2: the side ports show in the icon,
  // the flutes are bright bands, the bore shows at the muzzle)
  const s = P();
  s.cyl('x', 'tube', [-6.2, 0, 0], 14.2, 0.78, 'blued-steel');
  s.cyl('x', 'chamber', [-9.0, 0, 0], 2.8, 1.0, 'gunmetal');
  s.cyl('x', 'chamber_ring', [-6.4, 0, 0], 0.4, 1.06, 'steel-worn');
  for (let i = 0; i < 5; i++) s.cyl('x', 'rib' + i, [-3.6 + i * 2.2, 0, 0], 0.7, 0.9, 'steel-worn');
  s.cyl('x', 'brake', [8.0, 0, 0], 2.6, 1.15, 'gunmetal');
  for (const [i, x] of [[0, 8.35], [1, 9.4]]) { s.box('port_l' + i, [x, -0.6, -1.2], [x + 0.75, 0.6, -1.1], 'black-paint'); s.box('port_r' + i, [x, -0.6, 1.1], [x + 0.75, 0.6, 1.2], 'black-paint'); }
  s.cyl('x', 'bore', [10.6, 0, 0], 0.02, 0.42, 'black-paint', true);
  s.box('handle_mount', [-5.5, 0.6, -0.45], [-3.7, 1.25, 0.45], 'gunmetal');
  save('item/gunpart/barrelheavy', s);
}
{ // receiversmall
  const s = P();
  s.box('body', [-4, -1.2, -1.0], [4, 1.0, 1.0], 'gunmetal');
  s.box('top_rail', [-3.8, 1.0, -0.6], [3.8, 1.3, 0.6], 'rail');
  s.box('ejection_port', [-1.5, 0.2, -1.05], [2.0, 0.9, -0.95], 'black-paint');   // v060-fix-rust: port, bolt, selector and mag release on the side the icon shows (-z)
  s.box('bolt', [-1.2, 0.35, -1.08], [1.7, 0.75, -0.97], 'chrome');   // v060-fix-rust: the bright bolt in the port (the icon was one dark block)
  s.box('mag_well', [-1.0, -2.2, -0.8], [1.6, -1.2, 0.8], 'gunmetal');
  s.box('trigger_guard_a', [-0.5, -1.7, -0.3], [-0.2, -1.2, 0.3], 'gunmetal');
  s.box('trigger_guard_b', [-3.0, -1.7, -0.3], [-0.2, -1.5, 0.3], 'gunmetal');
  s.box('trigger_guard_c', [-3.2, -1.7, -0.3], [-3.0, -1.2, 0.3], 'gunmetal');
  s.box('barrel_socket', [4, -0.5, -0.55], [4.7, 0.5, 0.55], 'steel-worn');
  s.box('selector', [-2.5, -0.2, -1.25], [-1.9, 0.3, -0.8], 'steel-worn');
  s.box('pin', [-3.4, -0.8, -1.15], [-3.0, -0.4, 1.15], 'steel-worn');
  s.box('mag_release', [1.9, -1.0, -1.15], [2.4, -0.6, -0.95], 'steel-worn');
  save('item/gunpart/receiversmall', s);
}
{ // receiverlarge
  const s = P();
  s.box('lower', [-7, -1.6, -1.1], [6.5, 0.2, 1.1], 'gunmetal');
  s.box('upper', [-6, 0.2, -1.0], [7, 2.0, 1.0], 'gunmetal');
  s.box('top_rail', [-6, 2.0, -0.6], [6, 2.3, 0.6], 'rail');
  s.box('ejection_port', [-1.0, 0.7, -1.06], [3.5, 1.7, -1.0], 'black-paint');   // v060-fix-rust: on the side the icon shows (-z)
  s.box('bolt', [-0.7, 0.9, -1.1], [1.3, 1.5, -1.0], 'chrome');   // v060-fix-rust: the bolt in the open port; the dust cover hinged open below it
  s.box('dust_cover', [-0.8, 0.35, -1.12], [3.3, 0.65, -1.06], 'steel-worn');
  s.box('mag_well', [-0.5, -3.4, -0.9], [2.5, -1.6, 0.9], 'gunmetal');
  s.box('mag_well_lip', [-0.6, -3.5, -0.95], [2.6, -3.2, 0.95], 'steel-worn');
  s.box('grip_stub', [-3.8, -3.2, -0.6], [-2.4, -1.6, 0.6], 'gunmetal');
  s.box('trigger_guard', [-2.4, -2.0, -0.3], [-0.5, -1.4, 0.3], 'gunmetal');
  s.box('charging_handle', [-5.5, 1.0, -1.7], [-4.6, 1.5, -0.75], 'steel-worn');
  s.box('barrel_nut', [7, 0.3, -0.75], [8, 1.9, 0.75], 'steel-worn');
  s.box('buffer_tube_mount', [-8, -0.6, -0.65], [-7, 0.6, 0.65], 'steel-worn');
  s.box('selector', [-4.0, -0.9, -1.35], [-3.4, -0.4, -0.9], 'steel-worn');
  s.box('pin_a', [-6.4, -1.1, -1.2], [-6.0, -0.7, 1.2], 'steel-worn');
  s.box('pin_b', [-2.4, -1.1, -1.2], [-2.0, -0.7, 1.2], 'steel-worn');
  save('item/gunpart/receiverlarge', s);
}
{ // mechanism
  const s = P();
  s.box('frame_l', [-3.0, -1.5, -1.1], [3.0, 1.2, -0.8], 'gunmetal');
  s.box('frame_r', [-3.0, -1.5, 0.8], [3.0, 1.2, 1.1], 'gunmetal');
  s.box('bolt', [-1.0, 0.1, -0.5], [3.4, 0.9, 0.5], 'chrome');
  s.box('bolt_head', [3.4, 0.2, -0.4], [3.9, 0.8, 0.4], 'gunmetal');
  s.box('bolt_handle', [0.5, 0.5, 0.5], [1.2, 0.9, 1.8], 'steel-worn');
  s.box('spring_rod', [-3.8, 0.2, -0.12], [-1.0, 0.6, 0.12], 'steel-worn');
  for (let i = 0; i < 6; i++) s.box('coil' + i, [-3.7 + i * 0.45, -0.05, -0.55], [-3.5 + i * 0.45, 0.85, 0.55], 'copper');
  s.box('trigger', [-1.7, -2.6, -0.2], [-0.8, -0.5, 0.2], 'chrome');
  s.box('trigger_foot', [-1.5, -2.9, -0.25], [-0.7, -2.5, 0.25], 'chrome');
  s.box('hammer', [-2.2, -0.9, -0.3], [-1.7, 0.4, 0.3], 'gunmetal');
  s.box('hammer_head', [-2.4, 0.3, -0.35], [-1.5, 0.8, 0.35], 'gunmetal');
  s.box('sear', [-0.2, -1.0, -0.3], [0.5, 0.3, 0.3], 'steel-worn');
  s.box('pin_a', [-2.0, -1.2, -1.3], [-1.6, -0.8, 1.3], 'brass');
  s.box('pin_b', [1.6, -1.2, -1.3], [2.0, -0.8, 1.3], 'brass');
  save('item/gunpart/mechanism', s);
}
{ // stock
  const s = P();
  s.box('buttpad', [-6, -3.6, -0.9], [-5.5, 1.6, 0.9], 'rubber-grip');
  s.box('butt', [-5.5, -3.2, -0.8], [-3.5, 1.4, 0.8], 'wood-walnut');
  s.box('comb', [-3.5, -2.0, -0.75], [0.0, 1.4, 0.75], 'wood-walnut');
  s.box('wrist', [0.0, -1.4, -0.7], [4.0, 1.0, 0.7], 'wood-walnut');
  s.box('cheek_riser', [-3.0, 1.2, -0.7], [-0.4, 1.8, 0.7], 'wood-walnut');
  s.box('mount_plate', [4.0, -1.0, -0.8], [4.6, 0.8, 0.8], 'steel-worn');
  s.box('screw_a', [-5.6, 0.6, -0.9], [-5.4, 1.0, -0.7], 'steel-worn');
  s.box('screw_b', [-5.6, -3.0, 0.7], [-5.4, -2.6, 0.9], 'steel-worn');
  s.box('hole', [-2.5, -0.9, 0.7], [-1.0, -0.3, 0.8], 'wood-light');
  save('item/gunpart/stock', s);
}
{ // grip: AR-style pistol grip, handle raked back 16 deg (one rotated frame), finger ridges, knurled side panels, rubber backstrap + butt cap, top tang with retaining screw
  const s = P(); const R = { axis: 'z', a: -16, o: [0.3, 1.0, 0] };
  s.box('core', [-0.95, -4.0, -0.8], [0.95, 1.0, 0.8], 'polymer-black', R);
  s.box('backstrap', [-1.12, -3.7, -0.55], [-0.95, 0.5, 0.55], 'rubber-grip', R);
  for (let i = 0; i < 3; i++) s.box('ridge' + i, [0.95, -0.5 - i * 1.0, -0.62], [1.12, -0.95 - i * 1.0, 0.62], 'rubber-grip', R);
  s.box('panel_l', [-0.8, -3.5, -0.9], [0.8, -0.5, -0.8], 'knurl', R);
  s.box('panel_r', [-0.8, -3.5, 0.8], [0.8, -0.5, 0.9], 'knurl', R);
  s.box('butt_cap', [-1.2, -4.35, -0.92], [1.2, -4.0, 0.92], 'rubber-grip', R);
  s.box('lanyard', [-0.5, -4.35, -0.25], [0.5, -4.2, 0.25], 'black-paint', R);
  s.box('tang', [-1.05, 1.0, -0.72], [1.5, 1.5, 0.72], 'polymer-black');
  s.box('beavertail', [-1.6, 0.35, -0.78], [-0.9, 1.0, 0.78], 'polymer-black');
  s.box('screw', [-0.1, 1.5, -0.3], [0.5, 1.62, 0.3], 'steel-worn');
  s.box('pin', [-0.2, 0.3, 0.8], [0.25, 0.75, 0.97], 'steel-worn', R);
  save('item/gunpart/grip', s);
}
{ // launchtube
  const s = P();
  s.cyl('x', 'tube', [-8, 0, 0], 16, 1.05, 'rpg-olive');
  s.cyl('x', 'bell_rear', [-9.5, 0, 0], 2.0, 1.15, 'rpg-olive');
  s.cyl('x', 'bell_flare', [-10.2, 0, 0], 0.8, 1.45, 'rpg-olive');
  s.cyl('x', 'front_lip', [8.0, 0, 0], 0.5, 1.25, 'black-paint');
  s.cyl('x', 'band_a', [-3.0, 0, 0], 0.6, 1.15, 'black-paint');
  s.cyl('x', 'band_b', [2.0, 0, 0], 0.6, 1.15, 'black-paint');
  s.box('heat_shield', [-1.5, 0.9, -0.9], [4.5, 1.2, 0.9], 'wood-light');
  s.box('sight_mount', [-4.0, 1.0, -0.25], [-3.0, 1.9, 0.25], 'gunmetal');
  s.box('trigger_housing', [-1.0, -2.0, -0.6], [1.0, -0.9, 0.6], 'gunmetal');
  s.cyl('x', 'bore', [8.5, 0, 0], 0.02, 0.8, 'black-paint', true);
  save('item/gunpart/launchtube', s);
}
{ // lens
  const s = P();
  s.cyl('x', 'tube', [-2.5, 0, 0], 3.0, 0.95, 'black-paint');
  s.cyl('x', 'ring_front', [0.5, 0, 0], 0.5, 1.4, 'aluminum');
  s.cyl('x', 'lens_front', [1.0, 0, 0], 0.15, 1.15, 'glass-lens', true);
  s.cyl('x', 'ring_rear', [-3.0, 0, 0], 0.5, 1.2, 'aluminum');
  s.cyl('x', 'lens_rear', [-3.1, 0, 0], 0.1, 0.9, 'glass-lens', true);
  s.cyl('x', 'focus_ring', [-1.8, 0, 0], 0.8, 1.05, 'knurled');
  save('item/gunpart/lens', s);
}

// ================= GUN KIT =================
{ // tidy cleaning kit: canvas roll with straps + buckle, oil bottle and brush, all resting on a leather mat
  const s = P(); s.sy = 6.5; s.nameMap.unshift([/^mat$/, 'leathermat']);
  s.box('mat', [-3.6, -0.25, -2.8], [4.6, 0.0, 2.4], 'leather');
  s.map = { cardboard: 'cloth' };
  s.cyl('x', 'roll', [-3.2, 1.3, 0.1], 4.6, 1.3, 'cardboard');
  s.cyl('x', 'roll_end', [-3.3, 1.3, 0.1], 0.15, 1.0, 'wood-light');
  s.cyl('x', 'strap_a', [-2.4, 1.3, 0.1], 0.4, 1.38, 'leather');
  s.cyl('x', 'strap_b', [-0.5, 1.3, 0.1], 0.4, 1.38, 'leather');
  s.box('buckle', [-0.55, 2.3, -0.3], [-0.0, 2.75, 0.5], 'brass');
  s.box('strap_tail', [-0.45, 2.55, -0.2], [0.8, 2.7, 0.4], 'leather');
  s.map = {};
  s.cyl('y', 'bottle', [2.7, 0, 0.6], 2.4, 0.75, 'black-paint');
  s.box('label', [2.2, 0.6, -0.2], [3.2, 1.7, 0.0], 'cardboard');
  s.cyl('y', 'bottle_neck', [2.7, 2.4, 0.6], 0.4, 0.4, 'black-paint');
  s.cyl('y', 'bottle_cap', [2.7, 2.8, 0.6], 0.45, 0.45, 'orange-tip');
  s.box('brush_handle', [-2.8, 0, -2.3], [1.8, 0.5, -1.6], 'wood-walnut');
  s.box('brush_ferrule', [1.8, 0, -2.35], [2.4, 0.6, -1.55], 'brass');
  s.box('bristles', [2.4, 0, -2.3], [3.8, 0.65, -1.6], 'steel-worn');
  save('item/gunkit', s);
}

// ================= BENCH (16u block) =================
{
  const s = new Shape(16, true); s.nameMap = [[/hammer_head|wrench|vise_jaw|hang_(screwdriver|pliers|chisel)|toolbox_lid|vise_screw|vise_handle|peg_bar/, 'detail']];
  const W = 'top', SD = 'side', M = 'metal', F = 'front';
  [[0.5, 0.5], [13.5, 0.5], [0.5, 12.5], [13.5, 12.5]].forEach((p, i) => s.box('leg' + i, [p[0] + 0.5, 0, p[1] + 1.5], [p[0] + 2.5, 11, p[1] + 3.5], SD));
  s.box('shelf', [1, 3, 2], [15, 4, 14], SD);
  s.box('stretcher_f', [2.5, 2, 2.3], [13.5, 3, 3.3], SD);
  s.box('stretcher_b', [2.5, 2, 12.7], [13.5, 3, 13.7], SD);
  s.box('apron_f', [1, 8, 1.5], [15, 11, 2.5], F);
  s.box('apron_b', [1, 8, 13.5], [15, 11, 14.5], SD);
  s.box('apron_l', [1.0, 8, 2.5], [2.0, 11, 13.5], SD);
  s.box('apron_r', [14.0, 8, 2.5], [15.0, 11, 13.5], SD);
  s.box('drawer', [5, 8.2, 1.2], [11, 10.8, 1.5], SD);
  s.box('drawer_pull', [7, 9.2, 0.7], [9, 9.8, 1.2], M);
  s.box('tabletop', [0, 11, 1], [16, 13, 15], W);
  s.box('top_trim_f', [0, 10.5, 0.6], [16, 11.5, 1.6], SD);
  s.box('rest_a', [3.0, 13, 5], [4.5, 14.2, 8], SD);
  s.box('rest_a_notch', [3.0, 14.2, 5], [3.5, 14.8, 8], SD);
  s.box('rest_a_notch2', [4.0, 14.2, 5], [4.5, 14.8, 8], SD);
  s.box('rest_b', [8.0, 13, 5], [9.5, 14.2, 8], SD);
  s.box('rest_b_notch', [8.0, 14.2, 5], [8.5, 14.8, 8], SD);
  s.box('rest_b_notch2', [9.0, 14.2, 5], [9.5, 14.8, 8], SD);
  // rifle silhouette lying across the two rests
  s.box('gun_receiver', [2.6, 14.8, 6.0], [5.6, 16.0, 7.0], M);
  s.box('gun_barrel', [7.8, 14.9, 6.25], [11.6, 15.4, 6.75], M);
  s.box('gun_handguard', [5.6, 14.8, 6.0], [8.0, 15.5, 7.0], SD);
  s.box('gun_stock', [0.1, 13.8, 6.1], [2.6, 15.0, 6.9], SD);
  s.box('gun_mag', [4.8, 13.6, 6.1], [5.6, 14.8, 6.9], M);
  s.box('gun_sight', [11.0, 15.4, 6.4], [11.4, 15.9, 6.6], M);
  s.box('vise_base', [12.5, 13, 2.5], [15.5, 14.2, 6.5], M);
  s.box('vise_jaw_fixed', [12.5, 14.2, 2.5], [13.25, 16, 6.5], M);
  s.box('vise_jaw_move', [14.75, 14.2, 2.5], [15.5, 16, 6.5], M);
  s.box('vise_screw', [15.5, 14.6, 3.9], [16.0, 15.2, 5.1], M);
  s.box('vise_handle', [15.9, 14.7, 3.0], [16.0, 15.1, 6.0], M);
  s.box('hammer_handle', [4.5, 13, 10.5], [10.5, 13.5, 11.1], SD);
  s.box('hammer_head', [10.5, 13, 10.0], [11.8, 14.0, 11.6], M);
  s.box('toolbox', [1.5, 13, 10], [4.5, 14.5, 13], M);
  s.box('toolbox_lid', [1.3, 14.5, 9.8], [4.7, 15.0, 13.2], M);
  s.box('toolbox_handle', [2.2, 15.0, 11.2], [3.8, 15.4, 11.8], F);
  s.box('wrench', [6.5, 13, 12.2], [11.5, 13.3, 12.8], M);
  s.box('wrench_head', [11.5, 13, 11.9], [12.5, 13.3, 13.1], M);
  s.box('pegboard', [0.5, 13, 14.2], [15.5, 16, 15], SD);
  s.box('peg_bar', [0.5, 15.2, 13.6], [15.5, 15.6, 14.2], M);
  s.box('hang_screwdriver', [2.0, 13.4, 13.6], [2.8, 15.4, 14.2], M);
  s.box('hang_pliers', [5.0, 13.5, 13.6], [6.2, 15.4, 14.2], M);
  s.box('hang_hammer', [8.5, 13.4, 13.6], [9.1, 15.4, 14.2], SD);
  s.box('hang_chisel', [12.0, 13.4, 13.6], [12.6, 15.4, 14.2], M);
  save('block/gunsmithbench', s);
}
require('./modelgen/gen-v06-launchers-misc.js')({ S, save, tray }); // v06-launchers: M203, 40 mm rounds, grenade40 entity
