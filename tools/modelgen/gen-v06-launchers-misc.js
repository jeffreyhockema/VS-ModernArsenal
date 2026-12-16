// v06-launchers: misc shapes of the 40x46 mm grenade launchers, called from the end of tools/modelgen-misc.js with its helpers:
//   require('./modelgen/gen-v06-launchers-misc.js')({ S, save, tray });
// Writes (32 u = 1 m unless noted; palette textures only, no new texture files):
//   item/attachment/m203   M203 under-barrel launcher. Mount origin (0,0,0) = top centre where it meets the gun (the M4A1's
//                          underbarrel point, the bottom of the handguard rail at x 19.6). It spans x -2.95..3.4 = gun x 16.65..23.0:
//                          from just in front of the magazine release / delta ring to the front of the front sight base, below the
//                          handguard. The launcher bore is 1.3 u below the origin (2.15 u = 67 mm under the rifle bore). v0.600 fix2: the
//                          only parts above y 0 are the folding leaf sight (m203_leaf*), clamped on the rifle's top rail behind the front
//                          sight base (gun x 20.4..22.0, rail rib tops at y 1.8), folded down flat.
//                          Element names: m203_muzzle* = the muzzle ring (its max X / centre YZ is the flash point read by
//                          tools/datagen/gen-v06-launchers.js), m203_barrel* = the tube that slides forward to load, m203_trigger.
//   item/ammo/40mm         two M406 HE rounds standing in a small card tray (aluminium case, olive projectile, yellow band, gold fuze)
//   item/ammo/40mm-buck    two M576 buckshot rounds (aluminium case, black cap with a dark-green band)
//   entity/grenade40       the flying M406 projectile (no case) at true size for an entity shape (16 u per block, size 1), nose +X,
//                          centred on the entity rotation pivot (8, 0.8, 8); drawn 2.5x size for visibility
'use strict';
const MM32 = 0.032;   // u per mm at 32 u = 1 m

// 40x46 mm profile, mm from the case head: case 0..46 (rim radius 21.5, body 21), then the projectile part outside the case.
const CASE = { len: 46, r: 21, rim: 21.6, rimLen: 2.5 };
const HE = [ // [from, to, radius, material] along the axis, mm from the case head
  [46, 58, 20, 'warhead-olive'], [58, 64, 20.3, 'band'], [64, 80, 20, 'warhead-olive'], [80, 89, 15, 'warhead-olive'], [89, 95, 10.5, 'warhead-olive'], [95, 101, 6.5, 'brass']];
const BUCK = [[46, 64, 20, 'black-paint'], [64, 70, 20.3, 'polymer-olive'], [70, 84, 20, 'black-paint'], [84, 89, 15.5, 'black-paint']];

module.exports = function genV06LaunchersMisc({ S, save, tray }) {
  // ------------------------------------------------ M203
  {
    // v0.600: the receiver in the dark grey hard-anodized aluminium of the real M203 (was the near-black optic anodizing: it merged with
    // the M4's black handguard at the hip and read as a black box in the slot), the tube a lighter parkerized grey
    const s = S(); s.map = { 'black-paint': 'parkerized-dark' };
    const BY = -1.3;   // launcher bore height below the mount origin
    s.box('m203_mount', [-2.6, -0.4, -0.7], [2.25, 0, 0.7], 'black-paint');                         // clamp rail under the handguard
    for (let i = 0; i < 4; i++) s.box('m203_mount_bolt' + i, [-2.2 + i * 1.3, -0.35, 0.68], [-1.95 + i * 1.3, -0.1, 0.78], 'steel-worn');
    s.box('m203_receiver', [-2.95, -2.3, -0.85], [-0.45, -0.35, 0.85], 'black-paint');
    s.box('m203_receiver_top', [-2.85, -0.4, -0.6], [-0.55, -0.3, 0.6], 'black-paint');
    s.box('m203_receiver_seam', [-0.75, -2.25, -0.88], [-0.6, -0.4, 0.88], 'gunmetal');
    s.box('m203_barrel_latch', [-1.25, -1.65, -0.98], [-0.8, -1.15, -0.85], 'steel-worn');          // barrel release on the left
    // handguard over the top half of the launcher barrel (between the rifle and the tube), ribbed sides
    s.box('m203_handguard', [-0.45, -1.2, -0.95], [2.4, -0.4, 0.95], 'polymer-black');
    for (let i = 0; i < 5; i++) { const x = -0.2 + i * 0.55; s.box('m203_hg_rib_r' + i, [x, -1.1, 0.95], [x + 0.25, -0.5, 1.02], 'polymer-black'); s.box('m203_hg_rib_l' + i, [x, -1.1, -1.02], [x + 0.25, -0.5, -0.95], 'polymer-black'); }
    s.cyl('x', 'm203_barrel', [-0.45, BY, 0], 3.45, 0.8, 'parkerized');
    s.cyl('x', 'm203_barrel_ring', [1.2, BY, 0], 0.25, 0.84, 'parkerized');
    s.cyl('x', 'm203_muzzle', [3.0, BY, 0], 0.4, 0.86, 'gunmetal');
    s.cyl('x', 'm203_bore', [3.1, BY, 0], 0.33, 0.62, 'black-paint', true);
    // trigger group under the receiver (just in front of the M4's magazine), safety lever inside the guard
    s.box('m203_trigger_housing', [-2.7, -2.55, -0.45], [-0.9, -2.3, 0.45], 'black-paint');
    s.box('m203_guard_bottom', [-2.75, -3.1, -0.22], [-0.85, -2.9, 0.22], 'black-paint');
    s.box('m203_guard_front', [-1.05, -3.1, -0.22], [-0.85, -2.55, 0.22], 'black-paint');
    s.box('m203_guard_rear', [-2.75, -3.1, -0.22], [-2.55, -2.55, 0.22], 'black-paint');
    s.box('m203_trigger', [-1.85, -2.85, -0.12], [-1.6, -2.55, 0.12], 'steel-worn');
    s.box('m203_safety', [-2.35, -2.75, -0.1], [-2.1, -2.55, 0.1], 'steel-worn');
    // v0.600 fix2: the folding leaf sight. On the real gun it is part of the M203 kit but clamps on top of the rifle's handguard, just
    // behind the front sight base; folded down (forward) it lies flat on the rail, below the rifle's sight line (the M4A1's rail rib tops
    // are 1.8 u above the mount origin, its front sight base starts 2.5 u in front of it). Clamp base on the ribs with a jaw down each
    // side of the rail, hinge pin, leaf frame (two side bars, the top bar at the front, one range bar).
    s.box('m203_leaf_base', [0.8, 1.7, -0.55], [1.55, 1.95, 0.55], 'black-paint');
    s.box('m203_leaf_jaw_l', [0.85, 1.4, -0.62], [1.5, 1.9, -0.52], 'black-paint');
    s.box('m203_leaf_jaw_r', [0.85, 1.4, 0.52], [1.5, 1.9, 0.62], 'black-paint');
    s.box('m203_leaf_hinge', [0.95, 1.92, -0.5], [1.15, 2.05, 0.5], 'steel-worn');
    s.box('m203_leaf_l', [1.0, 1.9, -0.45], [2.4, 2.0, -0.3], 'gunmetal');
    s.box('m203_leaf_r', [1.0, 1.9, 0.3], [2.4, 2.0, 0.45], 'gunmetal');
    s.box('m203_leaf_top', [2.25, 1.9, -0.3], [2.4, 2.0, 0.3], 'gunmetal');
    s.box('m203_leaf_bar', [1.7, 1.9, -0.3], [1.8, 1.98, 0.3], 'gunmetal');
    save('item/attachment/m203', s);
  }

  // ------------------------------------------------ rounds (standing, two per tray)
  const round = (s, n, cx, cz, prof) => {
    const u = MM32;
    s.cyl('y', n + '_rim', [cx, 0, cz], CASE.rimLen * u, CASE.rim * u, 'aluminum');
    s.cyl('y', n + '_case', [cx, CASE.rimLen * u, cz], (CASE.len - CASE.rimLen) * u, CASE.r * u, 'aluminum');
    for (const [i, [a, b, r, m]] of prof.entries()) s.cyl('y', n + '_p' + i, [cx, a * u, cz], (b - a) * u, r * u, m);
  };
  const pair = (file, prof) => {
    const s = S(); s.sx = 8; s.sz = 8; s.sy = 6;
    const pitch = CASE.rim * 2 * MM32 * 1.08, W = 2 * pitch, Dp = pitch;
    tray(s, W, Dp, 0.55);
    for (let i = 0; i < 2; i++) round(s, 'r' + i, -W / 2 + pitch * (i + 0.5), 0, prof);
    save('item/ammo/' + file, s);
  };
  pair('40mm', HE);
  pair('40mm-buck', BUCK);

  // ------------------------------------------------ flying M406 projectile (entity, 16 u per block), nose +X
  {
    // 0.510 art: drawn 2.5x true size (0.8 u radius) so the round reads in flight. v0.600 fix pass: the brass case stub it had is gone:
    // the case stays in the launcher, only the olive, yellow-banded projectile with its gold fuze flies
    const s = S(); s.sx = 8; s.sy = 0.8; s.sz = 8; const u = MM32 / 2 * 2.5;
    const tail = CASE.len, nose = 101, mid = (tail + nose) / 2, X = mm => (mm - mid) * u;
    for (const [i, [a, b, r, m]] of HE.entries()) s.cyl('x', 'p' + i, [X(a), 0, 0], (b - a) * u, r * u, m);
    save('entity/grenade40', s);
  }
};
