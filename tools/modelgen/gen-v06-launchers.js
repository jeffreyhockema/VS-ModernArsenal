// v06-launchers: the M79 grenade launcher shape, built with gen-b's material system (swatches, grime pass, fixZ), so the
// camo region finder (tools/texgen/camo-regions.js, runs gen-b.js in a sandbox) and the rust variant (tools/texgen/rust.js) see it
// like every other gen-b gun. Called from the end of tools/modelgen/gen-b.js with gen-b's helpers:
//   require('./gen-v06-launchers.js')({ G, mk, C, PORT, BOLT });
// Writes shapes/item/gun/m79.json, textures/item/gun/m79/detail.png and the 6 mount-point keys of config/mountpoints/m79.json.
//
// Real gun (Wikipedia "M79 grenade launcher"): 731 mm long, 356 mm (14 in) barrel, 2.7 kg. 32 u = 1 m, muzzle +X, centreline z = 8.
// Element names the code depends on:
//   barrel*        everything that pivots with the break-open barrel (tube, forend, leaf sight, front sight, latch lug, hinge lug);
//                  view-model part "barrel", pivot = the hinge pin (HINGE below)
//   warhead_*      the chambered M406 round, hidden inside the barrel when closed (view-model part "warhead", parent "barrel")
//   latch*         the top lever (view-model part "latch", swings right about its front end)
//   stock_wrist    the right-hand grip (derive-transforms / viewmodel GRIP_ELEMS), trigger
'use strict';
const HINGE = [12.75, 4.25, 8];   // hinge pin centre (shape units): below and in front of the breech face
// v0.600 fix2: the leaf sight sits where the real one is (overlay on the M79 photo, tools/proportion/overlay.js m79): its ladder at x 18.0..18.25,
// over the front end of the forend (it was ~3.75 u further back, over the breech end of the forend). config/viewmodel.json guns.m79.sight follows it; the poses place
// the gun by this point, so adsDist (0.33 -> 0.447), hip.pos and sprint.pos were moved by the same 3.75 u to keep the gun where it was on screen
const SIGHT = [18.125, 7.0, 8];   // leaf-sight aperture centre; the front blade top is on the same height (sight line parallel to the bore)

module.exports = function genM79({ G, mk, C }) {
  const { B, Y, y } = mk(5.5);
  const g = G('m79');
  const set = (name, from, to) => { const e = g.el.find(q => q.name === name); if (!e) throw new Error('no ' + name); if (from) e.from = from; if (to) e.to = to; return e; };
  const GR = (seed) => [['grain', 'sn', seed, 16, 9, -20], ['grain', 'sn', seed + 3, 9, 6, 12], ['grain', 'up', seed + 5, 6, 8, -16]];
  const OLIVE_Y = [205, 170, 40, 255];   // yellow stencil marking of the HE round

  // ------------------------------------------------ stock: flat-sided walnut, thick rubber butt pad, straight wrist
  // v0.600 fix: raised 2.5 u to the photo (the real M79's comb rises from the wrist to a butt whose top is above the bore line; the old
  // stock drooped below it in a dog-leg). Butt 3.5..7.5, comb top from the wrist (5.5) up to the butt top, belly nearly level.
  g.d('butt_pad', 'rubber', [0, 0.75], [3.25, 7.75], 0.75, [['r', 'sn', [0.5, 0.75], [3.25, 7.75], C.dk], ['grid', 'sn', [0.1, 0.4], [3.7, 7.4], 1, 0.6, 0.3, 0.25, C.seam]]);
  g.d('stock_butt', 'wood', [0.75, 2.5], [3.5, 7.5], 0.7, GR(3));
  // comb: straight top line rising 2 u from the wrist to the butt (rotationZ < 0 about the front end lifts the rear)
  g.d('stock_comb', 'wood', [0.25, 7.25], [4.25, 5.5], 0.7, GR(5), { rot: ['z', -16.5, [7.25, 5.5, 8]] });
  // belly: from the toe of the butt, nearly level, to the grip
  g.d('stock_belly', 'wood', [0.75, 7.75], [4.0, 5.75], 0.65, GR(8), { rot: ['z', 5, [7.75, 4.0, 8]] });
  g.b('stock_core', 'wood', [0.75, 5.0], [4.75, 6.0], 0.6);
  g.d('stock_wrist', 'wood', [7.25, 9.5], [3.0, 5.5], 0.6, [...GR(11), ['r', 'sn', [9.25, 9.5], [3.0, 5.5], [30, 16, 6, 120]]]);
  g.b('stock_tang', 'blued', [8.5, 9.5], [5.5, 5.75], 0.25);
  g.b('sling_swivel_rear', 'steel', [1.5, 2.0], [3.0, 3.5], 0.15);
  g.b('butt_screw', 'steel', [0.5, 0.75], [7.0, 7.25], 0.15);

  // v0.600 fix: the metal is dark blued (it was flat mid-grey gunmetal, a plastic look next to the other steel guns)
  // ------------------------------------------------ receiver (steel): standing breech, hinge frame, top lever, safety, trigger group
  g.d('receiver', 'blued', [9.5, 11.75], [3.75, 6.25], 0.75, [
    ['r', 'sn', [9.5, 11.75], [3.75, 3.85], C.seam], ['r', 'sn', [9.5, 9.6], [3.75, 6.25], C.seam],
    ['r', 'sn', [10.1, 10.4], [4.3, 4.6], C.lt], ['r', 'sn', [11.0, 11.3], [4.3, 4.6], C.lt],          // pins
    ['r', 'sn', [9.8, 11.5], [5.6, 5.7], C.seam], ['r', 'east', [-0.3, 0.3], [5.3, 5.7], C.dk],         // breech face: firing pin bushing
    ['r', 'east', [-0.12, 0.12], [5.42, 5.58], C.lt]]);
  g.d('receiver_frame', 'blued', [11.75, 13.25], [3.75, 4.75], 0.75, [['r', 'sn', [12.5, 13.0], [4.0, 4.5], C.dk], ['r', 'sn', [11.75, 13.25], [3.75, 3.85], C.seam]]);
  g.b('hinge_pin', 'steel', [12.5, 13.0], [4.0, 4.5], 0.85);
  g.b('latch', 'steel', [10.0, 11.5], [6.25, 6.5], 0.5);
  g.b('latch_thumb', 'steel', [10.0, 10.5], [6.25, 6.75], [0.5, 1.0]);
  g.b('safety', 'steel', [9.5, 10.0], [6.25, 6.5], 0.25);
  g.b('trigger_guard', 'blued', [9.75, 12.25], [2.5, 2.75], 0.3);
  g.b('trigger_guard_front', 'blued', [12.0, 12.25], [2.5, 3.75], 0.3);
  g.b('trigger_guard_rear', 'blued', [9.75, 10.0], [2.5, 3.75], 0.3);
  g.b('trigger', 'steel', [10.75, 11.0], [3.0, 3.75], 0.15);
  g.b('trigger_curve', 'steel', [10.5, 10.75], [3.0, 3.25], 0.15);

  // ------------------------------------------------ barrel group (pivots about HINGE): 356 mm aluminium tube, 40 mm bore
  const bore = (pre) => [['r', 'east', [-0.45, 0.45], Y(-0.62, 0.62), C.hole], ['r', 'west', [-0.45, 0.45], Y(-0.62, 0.62), C.hole], ...(pre || [])];
  g.d('barrel', 'blued', [11.75, 22.75], Y(-0.75, 0.75), 0.5, bore([['r', 'up', [21.4, 22.75], [-0.5, 0.5], [0, 0, 0, 40]]]));
  g.d('barrel_b', 'blued', [11.75, 22.75], Y(-0.5, 0.5), 0.75, [['r', 'east', [-0.62, 0.62], Y(-0.45, 0.45), C.hole], ['r', 'west', [-0.62, 0.62], Y(-0.45, 0.45), C.hole],
    ['r', 'sn', [11.75, 12.1], Y(-0.5, 0.5), [255, 255, 255, 30]]]);
  // OD 51 mm (radius 0.8 u, off the 0.25 grid on purpose)
  set('barrel', [11.75, 4.7, 7.45], [22.75, 6.3, 8.55]); set('barrel_b', [11.75, 4.95, 7.2], [22.75, 6.05, 8.8]);
  // forend: attached to the barrel on the M79, so it swings down with it; stepped taper at the front
  g.d('barrel_forend', 'wood', [13.75, 18.5], [3.75, 5.75], 1.0, [...GR(17), ['r', 'sn', [14.1, 18.3], [4.35, 4.45], [25, 12, 4, 150]], ['r', 'sn', [16.2, 16.45], [4.9, 5.15], C.lt]]);
  g.d('barrel_forend_tip', 'wood', [18.5, 19.5], [4.0, 5.75], 0.9, GR(23));
  g.b('barrel_forend_cap', 'blued', [13.5, 13.75], [4.0, 5.5], 0.85);
  g.b('barrel_lug', 'steel', [11.75, 12.25], [6.25, 6.5], 0.25);            // top latch lug at the breech
  g.b('barrel_hinge_lug', 'blued', [12.25, 13.25], [4.25, 4.75], 0.5);          // hinge lug, inside the frame when closed
  g.b('barrel_swivel', 'steel', [20.0, 20.5], [4.5, 4.75], 0.15);
  // folding leaf sight (raised): clamp band round the barrel, hinge base, ladder rails, top bar, aperture slider (the window between the
  // slider bars is the aperture), range ticks; the elevation lock knob on the left of the hinge. v0.600 fix2: at the real place (see SIGHT)
  const LX = SIGHT[0] - 0.125;   // ladder rear face (18.0)
  g.b('barrel_leaf_band', 'blued', [18.25, 18.5], [4.65, 6.35], 0.6);
  g.b('barrel_leaf_band_b', 'blued', [18.25, 18.5], [4.9, 6.1], 0.85);
  set('barrel_leaf_band', [18.25, 4.65, 7.4], [18.5, 6.35, 8.6]); set('barrel_leaf_band_b', [18.25, 4.9, 7.15], [18.5, 6.1, 8.85]);
  g.b('barrel_leaf_base', 'blued', [17.75, 18.75], [6.25, 6.5], 0.5);
  g.b('barrel_leaf_knob', 'steel', [18.25, 18.75], [6.25, 6.75], [-0.875, -0.5]);
  g.b('barrel_leaf_l', 'steel', [LX, LX + 0.25], [6.5, 8.75], [-0.5, -0.25]);
  g.b('barrel_leaf_r', 'steel', [LX, LX + 0.25], [6.5, 8.75], [0.25, 0.5]);
  g.b('barrel_leaf_top', 'steel', [LX, LX + 0.25], [8.5, 8.75], [-0.25, 0.25]);
  g.d('barrel_leaf_slider_lo', 'black', [LX - 0.25, LX + 0.5], [6.5, 6.75], 0.5, [['r', 'west', [-0.06, 0.06], [6.5, 6.75], C.white]], { noedge: true });
  g.d('barrel_leaf_slider_hi', 'black', [LX - 0.25, LX + 0.5], [7.25, 7.5], 0.5, [['r', 'west', [-0.5, 0.5], [7.25, 7.3], C.tick]], { noedge: true });
  for (let i = 0; i < 4; i++) g.b('barrel_leaf_tick' + i, 'steel', [LX - 0.25, LX], [7.75 + i * 0.25, 7.875 + i * 0.25], [0.5, 0.75]);
  // front sight: blade on a ramp at the muzzle, top at the sight line
  g.b('barrel_front_base', 'blued', [21.75, 22.5], [6.25, 6.5], 0.25);
  g.b('barrel_front_blade', 'steel', [22.0, 22.25], [6.5, SIGHT[1]], 0.25);
  set('barrel_front_blade', [22.0, 6.5, 7.875], [22.25, SIGHT[1], 8.125]);
  for (let i = 0; i < 4; i++) { const e = set('barrel_leaf_tick' + i); e.from[1] = 7.75 + i * 0.25; e.to[1] = 7.875 + i * 0.25; }

  // ------------------------------------------------ the chambered M406 round (inside the barrel; view-model part "warhead")
  // 40x46 mm: aluminium case 46 mm, olive projectile with the yellow HE stencil, gold fuze; about 101 mm overall
  g.d('warhead_case', 'alu', [11.75, 13.25], Y(-0.75, 0.75), 0.5, [['r', 'west', [-0.2, 0.2], Y(-0.2, 0.2), C.brass], ['r', 'west', [-0.5, 0.5], Y(-0.75, -0.7), C.seam]], { nograime: true });
  g.b('warhead_case_b', 'alu', [11.75, 13.25], Y(-0.5, 0.5), 0.75);
  g.d('warhead_proj', 'warhead', [13.25, 14.25], Y(-0.75, 0.75), 0.5, [['r', 'sn', [13.5, 13.75], Y(-0.75, 0.75), OLIVE_Y], ['r', 'up', [13.5, 13.75], [-0.5, 0.5], OLIVE_Y]], { nograime: true });
  g.b('warhead_proj_b', 'warhead', [13.25, 14.25], Y(-0.5, 0.5), 0.75);
  g.b('warhead_ogive', 'warhead', [14.25, 14.75], Y(-0.5, 0.5), 0.5);
  g.b('warhead_fuze', 'brass', [14.75, 15.0], Y(-0.25, 0.25), 0.25);
  // fit inside the 40 mm bore: case / projectile radius 0.65 (41 mm), the other pieces scaled; head 0.03 u behind the breech face
  const shrink = (n, dy, dz, x0, x1) => { const e = set(n); e.from[1] = r3(e.from[1] + dy); e.to[1] = r3(e.to[1] - dy); e.from[2] = r3(e.from[2] + dz); e.to[2] = r3(e.to[2] - dz); if (x0 != null) e.from[0] = x0; if (x1 != null) e.to[0] = x1; };
  shrink('warhead_case', 0.1, 0.1, 11.78); shrink('warhead_case_b', 0.1, 0.1, 11.79);
  shrink('warhead_proj', 0.14, 0.14); shrink('warhead_proj_b', 0.14, 0.14, 13.26, 14.24);
  shrink('warhead_ogive', 0.1, 0.1); shrink('warhead_fuze', 0.05, 0.05);

  g.save({ muzzle: [22.75, B, 8], eject: [11.75, B, 8], optic: [SIGHT[0], y(0.75), 8], muzzleAttach: [22.75, B, 8], underbarrel: [16.25, 3.75, 8], magazine: [11.75, B, 8] });
  return { HINGE, SIGHT };
};
const r3 = v => Math.round(v * 1000) / 1000;
module.exports.HINGE = HINGE;
module.exports.SIGHT = SIGHT;
