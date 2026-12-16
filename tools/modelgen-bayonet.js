// v06-bayonet: shapes of the bayonet attachments (cuboids, same conventions as tools/modelgen-misc.js attachments).
//   item/attachment/bayonet-6kh2   the 6Kh2 bayonet of the AK-47 (Soviet, adopted with the rifle in 1953): flat double-edged blade, wooden handle
//   item/attachment/bayonet-m9     the M9 bayonet of the M4A1 (US, 1986; NOT the M9 pistol): clip-point blade with a sawback, polymer grip
//   item/attachment/bayonet-s8498  v053-mauser: the German S84/98 III of the Kar98k (1934/35): knife bayonet, no muzzle ring, pommel on the lug
//   item/attachment/bayonet-p1907  v053-mauser: the British Pattern 1907 sword bayonet of the SMLE (1907/08, straight crossguard of 1913 on)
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

// ---- 0.520 pre.4 (v053-54r) M91/30 spike bayonet (Mosin-Nagant M91/30): a socket that slides over the muzzle (locked by a spring catch on the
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
// v053-mauser: the two period bayonets are built from stations measured on side photos (docs/reports/v053-mauser.md, "Bayonets"):
// every x is given in mm from the pommel rear (X), every height in mm below the back line of the hilt and the blade spine (Yd);
// 32 u = 1 m. Helper: a box from x mm a..b, y mm below the spine lo..hi, z either a half-width or a [z0, z1] range.
const mm = (v) => v * 0.032;
function hiltShape(PR, S) {
  const s = new Shape();
  const X = (v) => PR + mm(v), Yd = (v) => S - mm(v);
  s.b = (name, xa, xb, ylo, yhi, z, tex) => s.box(name, [X(xa), Yd(ylo), Array.isArray(z) ? z[0] : -z], [X(xb), Yd(yhi), Array.isArray(z) ? z[1] : z], tex);
  return s;
}

// ---- S84/98 III (Kar98k): knife bayonet with NO muzzle ring. Real: 385 mm overall, 252 mm blade (en.wikipedia "S84/98 III bayonet").
// Photos: Armemuseum AM.096923 (wood grip, the primary: clean background, 9.66 px/mm) and the Wikimedia "Bayonet M84/98" (ribbed bakelite,
// 2.86 px/mm, cross-check). Measured (mm from the pommel rear / below the back line): pommel 0-47.9, deep 25.5, its heel 30.5 at 2-20;
// grip plates 47.9-125.1, deep 25.4 (wood 19.5 + the steel tang edge; the bakelite plates cover ~29 on the second photo); screws at ~59
// and ~107; crossguard 125.1-136.2 (8.7-11 thick), from 5 mm ABOVE the back line to 33-37 below; blade 23.3 wide at the hilt, 22 near the
// point, the point starts 58 mm from the tip on the spine and ~66 on the edge, the tip 9.5 mm below the spine; two fullers (1.4-7.2 and
// 11.8-19 mm) from 14 mm ahead of the crossguard to ~193.
// Mount on the Kar98k (gen-v06g.js KAR98K block, relative to muzzleAttach): the nose cap ends at x -4.22, the bayonet lug runs x -4.22..-2.92
// at y -0.55..-0.27 (half-width 0.13), the barrel underside is y -0.25 and the muzzle y -0.26. So the pommel rear sits on the nose-cap face
// (x -4.22), the T-slot (between the two rails, floor y -0.56) takes the lug and stops at the lug's front end, and the back line is y -0.42:
// that puts the top of the crossguard (5 mm over the back line) at y -0.265, touching under the muzzle. The cleaning rod and its head run
// inside the hilt (as on the rifle, where the rod passes into the bayonet's channel).
{
  const PR = -4.22, S = -0.42, s = hiltShape(PR, S);
  // pommel: the T-slot on the back line between two rails; a stop block closes the slot ahead of the lug; the press button on the right
  s.b('pommel', 0, 47.9, 25.5, 4.4, 0.34, 'blued-steel');
  s.b('pommel_rail_l', 0, 47.9, 4.4, 0, [-0.34, -0.13], 'blued-steel');
  s.b('pommel_rail_r', 0, 47.9, 4.4, 0, [0.13, 0.34], 'blued-steel');
  s.b('slot_stop', 40.6, 47.9, 4.4, 0, 0.13, 'blued-steel');                         // the lug ends at x -2.92 = 40.6 mm from the pommel rear
  s.b('pommel_heel', 2, 20, 30.5, 25.5, 0.3, 'blued-steel');                         // the swell at the bottom of the pommel
  s.b('press_button', 3.5, 14, 23.5, 12, [0.34, 0.4], 'steel-worn');                 // catch button, right side
  // grip: steel tang with the two bakelite plates (ribbed), two screws through both plates
  s.b('tang', 47.9, 125.1, 25.4, 0, 0.22, 'blued-steel');
  s.b('grip_l', 48.5, 124.6, 23, 0.8, [-0.36, -0.22], 'wood-walnut');
  s.b('grip_r', 48.5, 124.6, 23, 0.8, [0.22, 0.36], 'wood-walnut');
  for (let i = 0; i < 5; i++) {                                                       // ribs across the lower plate (bakelite grips)
    const a = 66 + i * 7.5;
    s.b('rib_l' + i, a, a + 2.6, 22, 6, [-0.39, -0.36], 'wood-checkered');
    s.b('rib_r' + i, a, a + 2.6, 22, 6, [0.36, 0.39], 'wood-checkered');
  }
  for (const [n, c] of [['a', 59], ['b', 107.5]]) {
    s.b('screw_l' + n, c - 3.5, c + 3.5, 14.5, 7.5, [-0.385, -0.36], 'blued-steel');
    s.b('screw_r' + n, c - 3.5, c + 3.5, 14.5, 7.5, [0.36, 0.385], 'blued-steel');
  }
  // crossguard: an oval plate without a ring, its rounded ends narrower; the top end stops under the muzzle
  s.b('crossguard', 125.5, 135.5, 32, -3.5, 0.36, 'blued-steel');
  s.b('crossguard_top', 125.5, 135.5, -3.5, -4.85, 0.26, 'blued-steel');
  s.b('crossguard_bot', 125.5, 135.5, 34, 32, 0.26, 'blued-steel');
  // blade: ricasso, then the fullered section (spine land, upper fuller, middle land, lower fuller, edge bevel), then the stepped point
  s.b('ricasso', 135.5, 149.5, 23.3, 0, 0.085, 'steel-worn');
  s.b('blade_spine', 149.5, 327, 1.4, 0, 0.085, 'steel-worn');
  s.b('fuller_a', 149.5, 327, 7.2, 1.4, 0.055, 'gunmetal');
  s.b('blade_mid', 149.5, 327, 11.8, 7.2, 0.08, 'steel-worn');
  s.b('fuller_b', 149.5, 327, 19, 11.8, 0.05, 'gunmetal');
  s.b('blade_edge', 149.5, 327, 22.8, 19, 0.04, 'steel-worn');
  s.b('point_a', 327, 352, 21, 1.2, 0.07, 'steel-worn');
  s.b('point_b', 352, 368.4, 18.8, 3.7, 0.06, 'steel-worn');
  s.b('point_c', 368.4, 379, 15.3, 6.2, 0.045, 'steel-worn');
  s.b('point_d', 379, 385, 11.3, 8, 0.03, 'steel-worn');
  save('item/attachment/bayonet-s8498', s);
}

// ---- Pattern 1907 (SMLE): sword bayonet with the MUZZLE RING on the upper crossguard; straight crossguard (the hooked quillon was dropped in
// 1913). Real: 21 3/4 in = 552 mm overall, 17 in = 432 mm blade (en.wikipedia "Pattern 1907 bayonet"). Photos: Armemuseum AM.097056
// (primary, 6.11 px/mm) and the Wikimedia WW1 P1907 with an inch scale (6.52 px/mm at 552 mm, cross-check). Measured (mm from the pommel rear /
// below the back line): pommel 0-34.7, deep 26, its swell 29.6 at 5-25; grip scales 34.7-116.2, deep 26 with a belly to 30 at 50-98; screws
// at 51 and 98.5, 11 below; crossguard 116.2-126.2 (10 thick), the ring top 21.8 ABOVE the back line (ring outer diameter ~22, centre 10.8
// over the back line), the lower quillon 43.4 below (40.3 on the second photo); blade 26 wide at the hilt, 25 to 290, 23.3 to 440, the point
// from ~110 before the tip mostly on the edge, the tip 5 mm below the spine; one fuller 2-14 below the spine from 149 to 439.
// Mount on the SMLE (gen-v06g.js SMLE block, relative to muzzleAttach): the bayonet boss is centred at y -0.72 (r 0.2) from x -0.15 to
// +0.17, the nose cap's front face is x -0.10 (lower sleeve bottom y -1.06), the bayonet bar x -3.55..-2.45, y -1.25..-1.0 (half-width 0.13).
// So the ring (inner radius 0.24, centre y -0.72) sits on the boss from x -0.10 (against the nose cap) to +0.22, the back line is
// y -0.72 - 10.8 mm = -1.066 (just under the nose-cap sleeve) and the mortise between the pommel rails (floor y -1.258) takes the bar.
{
  const PR = -3.818, S = -1.066, s = hiltShape(PR, S);
  s.b('pommel', 0, 34.7, 26, 6, 0.33, 'gunmetal');
  s.b('pommel_rail_l', 0, 34.7, 6, 0, [-0.33, -0.13], 'gunmetal');
  s.b('pommel_rail_r', 0, 34.7, 6, 0, [0.13, 0.33], 'gunmetal');
  s.b('pommel_heel', 5, 25, 29.6, 26, 0.3, 'gunmetal');
  s.b('catch_plate', 7.7, 14.2, 20.8, 4.4, [0.33, 0.36], 'steel-worn');            // spring-catch cover, right side
  s.b('catch_stud', 8, 15.5, 22.5, 15.5, [-0.38, -0.33], 'steel-worn');             // press stud, left side
  s.b('tang', 34.7, 116.2, 26.5, 0, 0.2, 'gunmetal');
  s.b('grip_l', 35.5, 115.5, 26, 0.6, [-0.34, -0.2], 'wood-walnut');
  s.b('grip_r', 35.5, 115.5, 26, 0.6, [0.2, 0.34], 'wood-walnut');
  s.b('grip_belly', 50, 98, 29.5, 26, 0.3, 'wood-walnut');
  for (const [n, c] of [['a', 51], ['b', 98.5]]) {
    s.b('screw_l' + n, c - 4.5, c + 4.5, 15.5, 6.5, [-0.365, -0.34], 'steel-worn');
    s.b('screw_r' + n, c - 4.5, c + 4.5, 15.5, 6.5, [0.34, 0.365], 'steel-worn');
  }
  // crossguard and the straight lower quillon; the muzzle ring above the back line (octagonal tube: 4 sides + 4 corners)
  s.b('crossguard', 116.2, 126.2, 30, 0, 0.34, 'gunmetal');
  s.b('quillon', 116.2, 126.2, 43.4, 30, 0.2, 'gunmetal');
  {
    const x0 = PR + mm(116.2), x1 = PR + mm(126.2), cy = -0.72, ri = 0.24, ro = 0.352, k = 0.17, kc = 0.27;
    s.box('ring_top', [x0, cy + ri, -k], [x1, cy + ro, k], 'gunmetal');
    s.box('ring_bot', [x0, cy - ro, -k], [x1, cy - ri, k], 'gunmetal');
    s.box('ring_l', [x0, cy - k, -ro], [x1, cy + k, -ri], 'gunmetal');
    s.box('ring_r', [x0, cy - k, ri], [x1, cy + k, ro], 'gunmetal');
    for (const [n, sy, sz] of [['ul', 1, -1], ['ur', 1, 1], ['ll', -1, -1], ['lr', -1, 1]]) {
      s.box('ring_' + n, [x0, cy + sy * k, sz * k], [x1, cy + sy * kc, sz * kc], 'gunmetal');
    }
  }
  // blade: ricasso, the fullered length in two widths (spine land, fuller, lower land), the point in five steps
  s.b('ricasso', 126.2, 149, 26, 0, 0.09, 'steel-worn');
  s.b('blade_spine', 149, 439, 2, 0, 0.09, 'steel-worn');
  s.b('fuller', 149, 439, 14, 2, 0.05, 'gunmetal');
  s.b('blade_lower_a', 149, 294, 25.2, 14, 0.06, 'steel-worn');
  s.b('blade_lower_b', 294, 439, 23.3, 14, 0.06, 'steel-worn');
  s.b('point_a', 439, 482, 21.3, 0, 0.075, 'steel-worn');
  s.b('point_b', 482, 512, 19.2, 0, 0.065, 'steel-worn');
  s.b('point_c', 512, 532, 15.6, 0.3, 0.05, 'steel-worn');
  s.b('point_d', 532, 544, 11.5, 1.2, 0.04, 'steel-worn');
  s.b('point_e', 544, 552, 7.5, 2.5, 0.025, 'steel-worn');
  save('item/attachment/bayonet-p1907', s);
}

// ---- previews: the shape alone and mounted on its gun (the gun shape plus the bayonet shifted to the gun's muzzleAttach point)
if (process.argv.includes('--preview')) {
  const { execFileSync } = require('child_process');
  const PV = path.join(ROOT, 'tools/shapepreview/out'); fs.mkdirSync(PV, { recursive: true });
  const rd = (p) => JSON.parse(fs.readFileSync(p, 'utf8'));
  const render = (shape, png, extra = []) => execFileSync('node', [path.join(ROOT, 'tools/shapepreview/render.js'), shape, png, ...extra], { stdio: 'inherit' });
  for (const [att, gun] of [['bayonet-6kh2', 'ak47'], ['bayonet-m9', 'm4a1'], ['bayonet-mosin', 'mosin'], ['bayonet-s8498', 'kar98k'], ['bayonet-p1907', 'smle']]) {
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
