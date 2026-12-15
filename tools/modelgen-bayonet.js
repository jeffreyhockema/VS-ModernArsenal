// v06-bayonet: shapes of the two bayonet attachments (cuboids, same conventions as tools/modelgen-misc.js attachments).
//   item/attachment/bayonet-6kh2   the 6Kh2 bayonet of the AK-47 (Soviet, adopted with the rifle in 1953): flat double-edged blade, wooden handle
//   item/attachment/bayonet-m9     the M9 bayonet of the M4A1 (US, 1986; NOT the M9 pistol): clip-point blade with a sawback, polymer grip
// Run: node tools/modelgen-bayonet.js [--preview]   (--preview also renders each shape, and mounted on its gun, into tools/shapepreview/out/)
// Mount: origin = the barrel axis at the muzzle tip (the same point as the suppressor, mountpoints "muzzleAttach"), +X forward, +Y up.
// Real sizes at 32 units = 1 m: 6Kh2 overall ~31 cm / blade 20 cm (about 9.8 u / 6.2 u), M9 overall 30.5 cm / blade 18 cm (9.5 u / 5.7 u).
// The handle lies BEHIND the muzzle ring under the barrel (it clips the lug under the front sight base), the blade runs forward under the bore.
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.resolve(__dirname, '..');
const OUT = path.join(ROOT, 'ModernArsenal/assets/modernarsenal/shapes');
const r3 = (v) => Math.round(v * 1000) / 1000;
const FACES = ['north', 'east', 'south', 'west', 'up', 'down'];

class Shape {
  constructor() { this.els = []; this.tex = {}; }
  hash(s) { let h = 7; for (const c of s) h = (h * 31 + c.charCodeAt(0)) >>> 0; return h; }
  box(name, f, t, tex) {
    const from = [0, 1, 2].map((i) => Math.min(f[i], t[i])), to = [0, 1, 2].map((i) => Math.max(f[i], t[i]));
    this.tex[tex] = true;
    const d = [to[0] - from[0], to[1] - from[1], to[2] - from[2]];
    const dims = { north: [d[0], d[1]], south: [d[0], d[1]], east: [d[2], d[1]], west: [d[2], d[1]], up: [d[0], d[2]], down: [d[0], d[2]] };
    const faces = {};
    for (const k of FACES) {
      const w = Math.min(Math.max(dims[k][0], 0.1), 32), h = Math.min(Math.max(dims[k][1], 0.1), 32);
      const hh = this.hash(name + k), ox = (hh % 1000) / 1000 * (32 - w), oy = ((hh >>> 10) % 1000) / 1000 * (32 - h);
      faces[k] = { texture: '#' + tex, uv: [ox, oy, ox + w, oy + h].map(r3) };
    }
    this.els.push({ name, from: from.map(r3), to: to.map(r3), faces });
    return this;
  }
  // axis-aligned stepped octagon along X (3 overlapping cuboids, like Shape.cyl in modelgen-misc.js)
  ringX(name, x, len, y, z, r, tex) {
    const ins = 0.03;
    this.box(name, [x, y - r, z - r * 0.42], [x + len, y + r, z + r * 0.42], tex);
    this.box(name + '_b', [x + ins, y - r * 0.42, z - r], [x + len - ins, y + r * 0.42, z + r], tex);
    this.box(name + '_c', [x + 2 * ins, y - r * 0.7, z - r * 0.7], [x + len - 2 * ins, y + r * 0.7, z + r * 0.7], tex);
    return this;
  }
  json() {
    const textures = {};
    for (const k of Object.keys(this.tex)) textures[k] = 'modernarsenal:item/gun/mat/' + k;
    return { textureWidth: 32, textureHeight: 32, textures, elements: this.els };
  }
}
function save(rel, s) {
  const p = path.join(OUT, rel + '.json'); fs.mkdirSync(path.dirname(p), { recursive: true });
  fs.writeFileSync(p, JSON.stringify(s.json(), null, 1)); console.log(rel, s.els.length, 'elements');
}

// ---- 6Kh2 (AK-47): wood handle, flat double-edged blade, blued steel
{
  const s = new Shape();
  s.ringX('muzzle_ring', -1.05, 0.85, 0, 0, 0.95, 'blued-steel');                 // collar round the muzzle
  s.box('crossguard', [-1.0, -2.1, -0.5], [-0.1, -0.8, 0.5], 'blued-steel');    // ring to blade/handle bridge
  s.box('handle', [-4.1, -2.0, -0.45], [-1.0, -0.95, 0.45], 'wood-walnut');       // handle under the barrel, behind the ring
  s.box('handle_cap', [-4.3, -2.05, -0.5], [-4.1, -0.9, 0.5], 'steel-worn');      // pommel / latch housing
  s.box('latch', [-4.3, -0.9, -0.2], [-3.7, -0.5, 0.2], 'steel-worn');            // catch that takes the lug under the front sight base
  s.box('blade', [-0.1, -2.25, -0.13], [4.9, -1.15, 0.13], 'steel-worn');         // 20 cm blade
  s.box('blade_taper', [4.9, -2.1, -0.11], [6.0, -1.3, 0.11], 'steel-worn');
  s.box('blade_point', [6.0, -1.95, -0.07], [6.5, -1.5, 0.07], 'steel-worn');
  s.box('fuller', [0.3, -1.75, 0.13], [4.3, -1.65, 0.17], 'blued-steel');          // fuller line on both faces
  s.box('fuller_b', [0.3, -1.75, -0.17], [4.3, -1.65, -0.13], 'blued-steel');
  save('item/attachment/bayonet-6kh2', s);
}

// ---- M9 bayonet (M4A1): polymer grip with grooves, clip-point blade with a sawback, parkerized
{
  const s = new Shape();
  s.ringX('muzzle_ring', -0.95, 0.75, 0, 0, 0.95, 'parkerized');
  s.box('crossguard', [-0.9, -2.05, -0.5], [-0.1, -0.8, 0.5], 'parkerized');
  s.box('grip', [-4.0, -2.0, -0.5], [-0.9, -0.95, 0.5], 'polymer-black');
  for (let i = 0; i < 4; i++) {                                                     // finger grooves
    s.box('groove' + i, [-3.6 + i * 0.7, -2.02, -0.52], [-3.35 + i * 0.7, -0.93, 0.52], 'rubber-grip');
  }
  s.box('pommel', [-4.25, -2.05, -0.55], [-4.0, -0.9, 0.55], 'parkerized');
  s.box('latch', [-4.25, -0.9, -0.22], [-3.65, -0.5, 0.22], 'parkerized');           // catch for the lug on the front sight base
  s.box('pommel_hole', [-4.28, -1.7, -0.2], [-4.25, -1.3, 0.2], 'black-paint');      // wire-cutter / scabbard stud hole
  s.box('blade', [-0.1, -2.2, -0.12], [4.3, -1.2, 0.12], 'parkerized');              // 18 cm blade
  s.box('blade_clip', [4.3, -2.1, -0.1], [5.4, -1.45, 0.1], 'parkerized');           // clip point
  s.box('blade_point', [5.4, -1.95, -0.06], [5.8, -1.6, 0.06], 'parkerized');
  for (let i = 0; i < 6; i++) s.box('saw' + i, [0.4 + i * 0.5, -1.3, -0.1], [0.65 + i * 0.5, -1.15, 0.1], 'steel-worn');  // sawback teeth on the spine
  save('item/attachment/bayonet-m9', s);
}

// ---- 0.530 (v053-54r) M91/30 spike bayonet (Mosin-Nagant M91/30): a socket that slides over the muzzle (locked by a spring catch on the
// front sight base), an elbow, and a four-edged (cruciform) spike that runs forward beside the barrel. Real sizes (worldbayonets.com Russia 2:
// 502 mm overall, blade 429 to 432 mm, muzzle ring 14.7 mm); proportions from the Commons photo "Shtik3lineika.jpg" (public domain): socket
// 66 mm long, the spike axis 19.5 mm off the bore, spike 14 mm across at the root tapering to a flat screwdriver point, 412 mm ahead of the
// muzzle. Mounted on the RIGHT of the barrel and a little below it (as carried on the M91/30). Origin = muzzle tip; +Z = the gun's right side.
{
  const s = new Shape();
  const SY = -0.31, SZ = 0.54;                                                         // spike axis: 0.62 u off the bore, 30 deg under the right side
  s.ringX('socket', -2.1, 2.2, 0, 0, 0.34, 'blued-steel');                         // tube round the barrel (70 mm)
  s.ringX('socket_collar', -2.12, 0.32, 0, 0, 0.4, 'blued-steel');                  // locking collar at the rear end
  s.box('catch', [-1.75, -0.12, 0.3], [-1.05, 0.12, 0.44], 'steel-worn');           // spring catch on the right of the tube
  s.box('elbow', [-0.25, SY - 0.26, 0.05], [0.45, 0.02, SZ + 0.2], 'blued-steel');  // neck from the tube to the spike root
  // cruciform spike in four tapering steps: a vertical and a horizontal slab per step (ends staggered so no end faces are coplanar)
  const steps = [[0.45, 3.9, 0.23], [3.9, 7.4, 0.19], [7.4, 10.9, 0.14], [10.9, 13.2, 0.1]];
  steps.forEach(([x0, x1, h], i) => {
    s.box('spike' + i, [x0, SY - h, SZ - 0.05], [x1, SY + h, SZ + 0.05], 'gunmetal');
    s.box('spike' + i + '_b', [x0 + 0.02, SY - 0.05, SZ - h], [x1 - 0.02, SY + 0.05, SZ + h], 'gunmetal');
  });
  s.box('spike_point', [13.2, SY - 0.06, SZ - 0.035], [13.55, SY + 0.06, SZ + 0.035], 'gunmetal');   // the flat screwdriver point
  save('item/attachment/bayonet-mosin', s);
}

// ---- previews: the shape alone and mounted on its gun (the gun shape plus the bayonet shifted to the gun's muzzleAttach point)
if (process.argv.includes('--preview')) {
  const { execFileSync } = require('child_process');
  const PV = path.join(ROOT, 'tools/shapepreview/out'); fs.mkdirSync(PV, { recursive: true });
  const rd = (p) => JSON.parse(fs.readFileSync(p, 'utf8'));
  const render = (shape, png, extra = []) => execFileSync('node', [path.join(ROOT, 'tools/shapepreview/render.js'), shape, png, ...extra], { stdio: 'inherit' });
  for (const [att, gun] of [['bayonet-6kh2', 'ak47'], ['bayonet-m9', 'm4a1'], ['bayonet-mosin', 'mosin']]) {
    render(path.join(OUT, 'item/attachment', att + '.json'), path.join(PV, att + '.png'), ['--scale', '24']);
    const g = rd(path.join(OUT, 'item/gun', gun + '.json')), a = rd(path.join(OUT, 'item/attachment', att + '.json'));
    const mp = rd(path.join(ROOT, 'ModernArsenal/assets/modernarsenal/config/mountpoints', gun + '.json')).muzzleAttach;
    const textures = Object.assign({}, g.textures, a.textures);
    const els = g.elements.concat(a.elements.map((e) => ({ ...e, name: 'att_' + e.name, from: e.from.map((v, i) => v + mp[i]), to: e.to.map((v, i) => v + mp[i]) })));
    const combo = path.join(PV, gun + '-' + att + '.json');
    fs.writeFileSync(combo, JSON.stringify({ ...g, textures, elements: els }));
    render(combo, path.join(PV, gun + '-' + att + '.png'));
  }
}
