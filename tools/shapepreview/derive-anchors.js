#!/usr/bin/env node
// Derives the first-person HAND anchors of every gun from its shape (named elements / mount points) and writes them into
// config/viewmodel.json -> guns.<id>.anchors. Re-run after any gun model change (the art generators keep the element names):
//   node tools/shapepreview/derive-anchors.js            (dry run: prints the anchors)
//   node tools/shapepreview/derive-anchors.js --write    (writes viewmodel.json)
//
// An anchor is the WRIST target of one hand plus the hand orientation, in gun shape units (or in the frame of a moving part:
// "part"), so the arm IK (Firearms/Client/ViewModel/ArmsRig.cs, viewmodel-emu.js) can put the hand there:
//   { "hand": "R"|"L", "pos": [wrist x,y,z], "x": [metacarpal dir], "y": [dorsal dir], "p": [held point], "part": "action", "pose": "grip" }
// Hand frame (gen-arms.js): X = from the wrist towards the knuckles, Y = back of the hand, mesh Z = X x Y on the right hand and
// -(X x Y) on the (mirrored) left hand, so mesh -Z is always the thumb side.
// Each spec below picks elements by NAME and places the hand relative to their (rotated) bounds:
//   P (held point) = bounds fraction `at`; wrist = P + Y * r - X * palm + Zmesh * z
//   r (palm centre distance from P along Y) defaults to the bounds' half extent along Y + 0.45 (palm half thickness).
'use strict';
const fs = require('fs'), path = require('path');
const VM = require('./autoshot/vmjson.js');
const ROOT = path.resolve(__dirname, '..', '..');
const A = path.join(ROOT, 'ModernArsenal/assets/modernarsenal');
const r3 = v => Math.round(v * 1000) / 1000;

// ------------------------------------------------------------------ vectors
const add = (a, b) => a.map((v, i) => v + b[i]), sub = (a, b) => a.map((v, i) => v - b[i]), mul = (a, k) => a.map(v => v * k);
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const norm = a => { const l = Math.hypot(...a) || 1; return a.map(v => v / l); };
const D2R = Math.PI / 180;
function rotXYZ(v, rx, ry, rz) { // VS ShapeElement: R = Rx * Ry * Rz (applied to the local point)
  let [x, y, z] = v, c, s;
  c = Math.cos(rz * D2R); s = Math.sin(rz * D2R); [x, y] = [x * c - y * s, x * s + y * c];
  c = Math.cos(ry * D2R); s = Math.sin(ry * D2R); [x, z] = [x * c + z * s, -x * s + z * c];
  c = Math.cos(rx * D2R); s = Math.sin(rx * D2R); [y, z] = [y * c - z * s, y * s + z * c];
  return [x, y, z];
}

/** rotate v about the unit axis a by deg (right-handed) */
function rotAxis(v, a, deg) {
  const c = Math.cos(deg * D2R), s = Math.sin(deg * D2R), d = dot(a, v), cr = cross(a, v);
  return v.map((q, i) => q * c + cr[i] * s + a[i] * d * (1 - c));
}

// ------------------------------------------------------------------ shape access
function loadShape(file) { return JSON.parse(fs.readFileSync(file, 'utf8')); }
function flat(shape) {
  const out = {};
  (function walk(list, off) { for (const e of list || []) { out[e.name] = { ...e, off }; if (e.children) walk(e.children, add(off, e.from)); } })(shape.elements, [0, 0, 0]);
  return out;
}
/** element-local frame: local point (from-relative fractions) -> shape coords, local dir -> shape dir */
function elemFrame(e) {
  const ro = add(e.rotationOrigin || e.from, e.off), rx = e.rotationX || 0, ry = e.rotationY || 0, rz = e.rotationZ || 0;
  const from = add(e.from, e.off), to = add(e.to, e.off);
  return {
    from, to,
    point: f => { const p = from.map((v, i) => v + (to[i] - v) * f[i]); return add(ro, rotXYZ(sub(p, ro), rx, ry, rz)); },
    dir: d => norm(rotXYZ(d, rx, ry, rz)),
    half: d => { const h = to.map((v, i) => (v - from[i]) / 2); return Math.abs(d[0]) * h[0] + Math.abs(d[1]) * h[1] + Math.abs(d[2]) * h[2]; },
  };
}
/** AABB frame of several elements (rotations included through their corners) */
function boxFrame(els) {
  const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
  for (const e of els) {
    const f = elemFrame(e);
    for (let c = 0; c < 8; c++) { const p = f.point([c & 1, (c >> 1) & 1, (c >> 2) & 1]); for (let i = 0; i < 3; i++) { lo[i] = Math.min(lo[i], p[i]); hi[i] = Math.max(hi[i], p[i]); } }
  }
  return {
    from: lo, to: hi,
    point: f => lo.map((v, i) => v + (hi[i] - v) * f[i]),
    dir: d => norm(d),
    half: d => { const h = hi.map((v, i) => (v - lo[i]) / 2); return Math.abs(d[0]) * h[0] + Math.abs(d[1]) * h[1] + Math.abs(d[2]) * h[2]; },
  };
}

// ------------------------------------------------------------------ anchor styles
// frame: 'elem' = directions / fractions in the first element's own (rotated) frame; 'box' = gun axes, AABB of all elements.
const S = {
  // right hand on a pistol grip: knuckle line along the grip, fingers round the front, index at the trigger
  gripR: (el, o = {}) => ({ hand: 'R', elems: [el], frame: 'elem', at: [0.5, 0.62, 0.5], x: [1, 0, 0], y: [0, 0, 1], palm: 'front', zAlign: 'trigger', pose: 'trigger', ...o }),
  // left hand under a handguard / forend: palm on the lower left, metacarpals diagonal, fingers wrapping under to the right
  guardL: (els, fx, o = {}) => ({ hand: 'L', elems: els, frame: 'box', at: [fx, 0.42, 0.5], y: [0, -0.62, -0.78], x: [0.6, -0.62, 0.5], palm: 1.9, pose: 'grip', ...o }),
  // left hand on a vertical grip (foregrip attachment / RPG second grip): like a pistol grip from the left side
  vgripL: (els, o = {}) => ({ hand: 'L', elems: els, frame: 'box', at: [0.5, 0.55, 0.5], y: [0, 0, -1], x: [1, -0.15, 0], palm: 'front', pose: 'grip', ...o }),
  // left hand holding a magazine on its left side, fingers round the front, thumb up at the magwell
  magL: (els, o = {}) => ({ hand: 'L', elems: els, frame: 'box', at: [0.5, 0.3, 0.5], y: [0, 0, -1], x: [0.97, -0.25, 0], palm: 'front', pose: 'mag', part: 'mag', ...o }),
  // left hand under a pistol magazine (base plate in the palm)
  magPistolL: (els, o = {}) => ({ hand: 'L', elems: els, frame: 'box', at: [0.5, 0.0, 0.5], y: [0.1, -0.95, -0.3], x: [0.95, 0.1, 0.25], palm: 1.6, pose: 'cup', part: 'mag', ...o }),
  // left hand hooking a charging handle / knob from above-outside (side: +1 right, -1 left)
  hookL: (els, side, o = {}) => ({ hand: 'L', elems: els, frame: 'box', at: [0.5, 0.6, 0.5], y: [0, 0.6, 0.8 * side], x: [0.25, -0.75, 0.6 * side], palm: 2.7, pose: 'hook', part: 'action', ...o }),
};

// ------------------------------------------------------------------ per gun (element names only; positions come from the shape)
const C = { pistolSupport: true };
const SPECS = {
  m1911: { support: 'grip_frame', mag: S.magPistolL(['mag_baseplate']), slide: 'slide', trigger: 'trigger', selector: 'thumb_safety' },
  m9: { support: 'grip_frame', mag: S.magPistolL(['mag_baseplate']), slide: 'slide_rear', trigger: 'trigger', selector: 'decocker_L' },
  deagle: { support: 'grip_frame', mag: S.magPistolL(['mag_baseplate']), slide: 'slide', trigger: 'trigger', selector: 'safety_L' },
  mp5: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['handguard'], 0.5), magwell: ['magwell'], mag: S.magL(['mag1', 'mag2', 'mag3']), charge: S.hookL(['cocking_handle'], -1, { at: [0.5, 0.5, 0.3] }), trigger: 'trigger', selector: 'selector_L' },
  ump45: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['handguard'], 0.55), magwell: ['magwell'], mag: S.magL(['mag']), charge: S.hookL(['charge_handle'], -1), trigger: 'trigger', selector: 'selector_L' },
  m4a1: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['handguard_core'], 0.5), magwell: ['magwell'], mag: S.magL(['mag1', 'mag2']), charge: S.hookL(['charge_handle'], -1, { at: [0.6, 0.6, 0.1], y: [-0.25, 0.9, -0.35], x: [0.1, -0.35, 0.93] }), boltcatch: 'bolt_release', trigger: 'trigger', selector: 'selector' },
  ak47: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['lower_handguard'], 0.5), magwell: ['mag_trunk'], mag: S.magL(['mag1', 'mag2', 'mag3', 'mag4']), charge: S.hookL(['charging_handle'], 1), chargeR: 'charging_handle', trigger: 'trigger', selector: 'selector' },
  scarh: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['handguard'], 0.3), magwell: ['magwell'], mag: S.magL(['mag']), charge: S.hookL(['charging_knob'], -1), trigger: 'trigger', selector: 'safety_lever_l' },
  r870: { gripR: S.gripR('stock_wrist', { at: [0.62, 0.45, 0.5], x: [0.82, -0.57, 0], y: [0, 0, 1], zShift: 0.9 }), gripL: S.guardL(['forend'], 0.45, { part: 'action' }), shell: 'shell_load', trigger: 'trigger', selector: 'safety_button' },
  spas12: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['forend'], 0.4, { part: 'action' }), shell: 'shell_load', trigger: 'trigger' },
  m40a3: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['forend'], 0.35), bolt: 'bolt_knob', port: 'receiver', mag: null, trigger: 'trigger', selector: 'safety' },
  barrett: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['mag_well'], 0.55, { at: [0.55, 0.5, 0.5], y: [0, -0.3, -0.95] }), mag: S.magL(['mag']), charge: S.hookL(['charging_knob'], 1), chargeR: 'charging_knob', trigger: 'trigger', selector: 'safety' },
  m249: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['handguard'], 0.45), lid: 'feed_cover', box: 'ammo_box', charge: S.hookL(['charging_knob'], 1), chargeR: 'charging_knob', trigger: 'trigger' },
  rpg7: { gripR: S.gripR('grip_rear'), gripL: S.vgripL(['grip_front']), warhead: ['warhead_body', 'warhead_body_b'], trigger: 'trigger', selector: 'safety_lever' },
  // v06-launchers: M79 (gripL on the forend, which pivots with the barrel; warhead = the round, pinched at the case behind the breech)
  m79: { gripR: S.gripR('stock_wrist', { at: [0.6, 0.5, 0.5], x: [0.88, -0.48, 0], y: [0, 0, 1], zShift: 0.9 }), gripL: S.guardL(['barrel_forend'], 0.4, { part: 'barrel' }),
    warhead: { elems: ['warhead_case', 'warhead_case_b'], at: [0.4, 0.4, 0.5], y: [0.6, -0.79, -0.3], x: [0.2, 0.2, 0.95], palm: 1.9, pose: 'grip' }, trigger: 'trigger', selector: 'safety' },
};
// v06g-gunpack: the 1915+ gun pack (element names from tools/modelgen/v06g-parts.json; WR = the r870 wrist options)
const WR = { at: [0.62, 0.45, 0.5], x: [0.82, -0.57, 0], y: [0, 0, 1], zShift: 0.9 };
Object.assign(SPECS, {
  // v06g-poses: on these slim forends the default hold height (at y 0.42) put the left thumb and fingertips into the sight line at ADS
  // (the eye looks along the barrel just over the forend): the hand holds lower (y 0.1-0.3) and, on the Marlins, mid-forend
  marlin39a: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.55, { at: [0.55, 0.1, 0.5] }), shell: 'round_load', trigger: 'trigger' },
  marlin336: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.55, { at: [0.55, 0.3, 0.5] }), shell: 'round_load', trigger: 'trigger' },
  win21: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.4, { part: 'barrels', at: [0.4, 0.3, 0.5] }), shell: 'shell_load', trigger: 'trigger', selector: 'safety' },
  // v06g-polish: shell = the loose round of the loading clips (part 'shell'), so the left hand pinches the cartridge (asked by v06g-mech)
  // v06p-hands-b: cylL = the left hand pushing the cylinder out and holding it (rides on the crane): palm on the left of the cylinder, fingers
  // wrapping under it to its right side (they push it out to the left), thumb forward towards the ejector rod (S&W revolver handling:
  // thumbpiece forward, push the cylinder out, muzzle up, push the ejector rod). A palm strike on the rod tip was tried: with the muzzle up the
  // left forearm then crossed the whole view.
  sw27: { support: 'grip_frame', trigger: 'trigger', selector: 'thumb_latch', shell: 'round_load',
    extra: {
      cylL: { hand: 'L', elems: ['cylinder'], frame: 'box', at: [0.5, 0.5, 0], x: [0.1, -0.8, 0.6], y: [0, 0.6, -0.8], palm: 1.8, r: 0.75, pose: 'grip', part: 'crane' },
    } },
  model70: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['forend'], 0.35, { at: [0.35, 0.3, 0.5] }), bolt: 'bolt_knob', port: 'receiver_r', trigger: 'trigger', selector: 'bolt_safety', shell: 'round_load' },
  thompson: { gripR: S.gripR('pistol_grip'), gripL: S.vgripL(['grip_front']), magwell: ['magwell'], mag: S.magL(['mag']), charge: S.hookL(['charging_handle_knob'], 1, { at: [0.5, 0.9, 0.5], y: [0, 1, 0], x: [0.3, 0, -0.95] }), trigger: 'trigger', selector: 'selector_L',
    // v06p-hands-b: knobL = the left hand on the actuator knob on top of the receiver, reaching over from the LEFT (palm down, fingers across
    // to the right round the knob); the old 'charge' anchor came from the right, so the left forearm crossed the whole view
    extra: { knobL: { hand: 'L', elems: ['charging_handle_knob'], frame: 'box', at: [0.5, 0.7, 0.4], x: [0.1, -0.3, 0.95], y: [-0.1, 0.95, 0.3], palm: 1.9, r: 0.5, pose: 'pinch', part: 'action' } } },
  // v06g-poses: Garand / BAR support hand further back on the forend (0.5 / 0.45 stretched the left arm to 1.2-1.3)
  garand: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.35), chargeR: 'op_rod_handle', trigger: 'trigger', selector: 'safety',
    // v06p-hands-b (FM 23-5 para 12b / 13b): clipR = the right hand loading a clip: fingers forward along the right of the receiver, back of
    // the hand outward, the edge of the hand against the op-rod handle (held back), the thumb over the top on the clip (held point = the
    // top of the seated clip; clip keys move the hand with the clip). clipL = the left palm over the receiver catching a partial clip
    // (rides on the clip part), fingers across to the right, thumb towards the rear-left on the clip latch.
    extra: {
      clipR: { hand: 'R', elems: ['clip_l', 'clip_r', 'clip_base'], frame: 'box', at: [0.5, 1, 0.5], x: [1, 0.15, 0], y: [0, 0.2, 1], palm: 1.0, r: 1.5, z: 1.0, pose: 'blade' },
      clipL: { hand: 'L', elems: ['clip_l', 'clip_r', 'clip_base'], frame: 'box', at: [0.45, 1, 0.5], x: [0.3, -0.15, 0.94], y: [0, 1, 0], palm: 1.9, r: 0.45, pose: 'cup', part: 'clip' },
    } },
  // v06p-hands-b: BAR left hand 0.3 -> 0.42 along the forearm and higher on it (at y 0.42 -> 0.6): it hung under the rear of the forearm
  // by the magazine ("low under the receiver"). Extra anchors for the FM 23-15 reloads: magR = the right hand on the magazine (para 67: the
  // right hand carries the full magazine from the belt and seats it), releaseR = the right hand forward at the trigger guard, thumb on the
  // magazine release, chargeL = the left hand on the operating handle (left side), fingers round its knob from below.
  bar: { gripR: S.gripR('stock_wrist', WR), gripL: S.guardL(['forend'], 0.42, { at: [0.42, 0.6, 0.5] }), mag: S.magL(['mag']), charge: S.hookL(['charging_handle_knob'], -1), trigger: 'trigger', selector: 'selector_L',
    extra: {
      magR: { hand: 'R', elems: ['mag'], frame: 'box', at: [0.5, 0.3, 0.5], y: [0, 0, 1], x: [0.97, -0.25, 0], palm: 'front', pose: 'mag', part: 'mag' },
      releaseR: { hand: 'R', elems: ['mag_release'], frame: 'box', at: [0.5, 0.5, 1], y: [0, -0.3, 1], x: [0.6, 0.8, 0], palm: 2.0, r: 0.9, pose: 'grip' },
      chargeL: { hand: 'L', elems: ['charging_handle_knob'], frame: 'box', at: [0.5, 0.3, 0], y: [0, -0.5, -0.87], x: [0.25, 0.85, -0.45], palm: 2.4, r: 0.5, pose: 'hook', part: 'action' },
    } },
  // 0.520 Lewis: firing hand on the pistol grip, support hand cradling the rear of the radiator casing ('forend' = a name-only box there).
  // panL = the left palm flat on top of the pan, fingers across to the right, thumb at the centre catch (rides the pan: part mag);
  // chargeL = the left hand on the cocking handle (left side), as on the BAR.
  lewis: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['forend'], 0.36), charge: S.hookL(['charging_handle_knob'], -1), trigger: 'trigger',
    extra: {
      panL: { hand: 'L', elems: ['pan_hub'], frame: 'box', at: [0.4, 1, 0.5], x: [0.3, -0.15, 0.94], y: [0, 1, 0], palm: 1.9, r: 0.3, pose: 'cup', part: 'mag' },
      chargeL: { hand: 'L', elems: ['charging_handle_knob'], frame: 'box', at: [0.5, 0.3, 0], y: [0, -0.5, -0.87], x: [0.25, 0.85, -0.45], palm: 2.4, r: 0.5, pose: 'hook', part: 'action' },
    } },
});
void C;

// v06p-hands-a: hands of the Marlin 39A / 336, the Model 70 and the Win 21 (replaces their rows above). Firing hand: pose huntTrigger
// (the thumb along the right side of the wrist: the wrapped thumb stood in the low iron-sight picture at ADS). Support hand: pose forendL
// (thumb laid forward along the forend). New anchors (see derive()): lever = the firing grip carried by the lever (fingers stay in the
// loop while it swings); shellR / shell2R = the RIGHT hand on the loose round (the Model 70 and the 336 are loaded with the right thumb,
// the Win 21 shells are dropped in by the right hand while the left holds the open barrels); recvL (336) = the left hand under the
// receiver, supporting the rifle while the right thumb works the loading gate.
const HUNT = { pose: 'huntTrigger' };
Object.assign(SPECS, {
  // 39A shell: the default tube-from-below hand turned 90 deg about the metacarpals (back of the hand out, fingers along the tube at the port)
  marlin39a: { gripR: S.gripR('stock_wrist', { ...WR, ...HUNT }), gripL: S.guardL(['forend'], 0.55, { at: [0.55, 0.1, 0.5], pose: 'forendL' }), trigger: 'trigger',
    shell: { elem: 'round_load', y: [-0.84, -0.04, 0.55], x: [0.487, -0.516, 0.705] },
    lever: { part: 'lever', pose: 'huntTriggerOff' } },
  // 336 shellR: back of the hand out to the right, fingers down round the receiver, the thumb forward on the base of the round in the
  // gate (z shifts the wrist so the thumb, not the fingers, is on the round); recvL: the left hand at the front of the receiver
  marlin336: { gripR: S.gripR('stock_wrist', { ...WR, ...HUNT }), gripL: S.guardL(['forend'], 0.45, { at: [0.45, 0.3, 0.5], pose: 'forendL' }), shell: 'round_load', trigger: 'trigger',
    lever: { part: 'lever', pose: 'huntTriggerOff' },
    shellR: { hand: 'R', elems: ['round_load'], frame: 'box', at: [0, 0.5, 0.5], y: [0, 0.1, 1], x: [0.3, -0.9, -0.2], palm: 2.4, r: 0.6, z: 1.4, pose: 'support', part: 'shell' },
    recvL: S.guardL(['forend'], 0.06, { at: [0.06, 0.3, 0.5], pose: 'forendL' }) },
  // Win 21 (v06p-win21: 0.35 of the new long splinter forend, 4 in ahead of the frame = a natural field-gun hold; was 0.25 of the beavertail); shellR / shell2R: the right hand holds a
  // shell by its base from below and to the right (the left-hand shell anchor mirrored), so the forearm comes in low from the right
  // instead of arching over the open breech
  win21: { gripR: S.gripR('stock_wrist', { ...WR, ...HUNT, at: [0.62, 0.0, 0.5], zShift: 1.8 }), gripL: S.guardL(['forend'], 0.2, { part: 'barrels', at: [0.2, 0.3, 0.5], pose: 'forendL' }), shell: 'shell_load', trigger: 'trigger', selector: 'safety',
    shellR: { hand: 'R', elems: ['shell_load'], frame: 'box', at: [0.2, 0.3, 0.5], y: [-0.25, -0.85, 0.45], x: [0.55, 0.1, -0.85], palm: 2.45, pose: 'pinch', part: 'shell' },
    shell2R: { hand: 'R', elems: ['shell_load2'], frame: 'box', at: [0.2, 0.3, 0.5], y: [-0.25, -0.85, 0.45], x: [0.55, 0.1, -0.85], palm: 2.45, pose: 'pinch', part: 'shell2' } },
  // Model 70 shellR: palm down over the open action, fingers forward along it, thumb and fingers on the round (press it down and back)
  model70: { gripR: S.gripR('pistol_grip', HUNT), gripL: S.guardL(['forend'], 0.35, { at: [0.35, 0.3, 0.5], pose: 'forendL' }), bolt: 'bolt_knob', port: 'receiver_r', trigger: 'trigger', selector: 'bolt_safety', shell: 'round_load',
    shellR: { hand: 'R', elems: ['round_load'], frame: 'box', at: [0.35, 1, 0.5], y: [0.1, 0.9, 0.5], x: [0.9, -0.3, -0.2], palm: 3.2, pose: 'pinch', part: 'shell' } },
  // 0.520 (v052-303) Lee-Enfield SMLE: held like the Model 70 (same low forend top under a handguard, same hunting grip), the support hand
  // just ahead of the receiver (12 % of the long fore-end, about x 18: behind the rear sight); shellR = the right thumb on the top round
  // of the charger (the part 'shell' carries the five rounds; the hand rides them down into the magazine)
  smle: { gripR: S.gripR('pistol_grip', HUNT), gripL: S.guardL(['forend'], 0.12, { at: [0.12, 0.3, 0.5], pose: 'forendL' }), bolt: 'bolt_knob', port: 'receiver_r_front', trigger: 'trigger', selector: 'safety', shell: 'round_load',
    shellR: { hand: 'R', elems: ['round_load'], frame: 'box', at: [0.35, 1, 0.5], y: [0.1, 0.9, 0.5], x: [0.9, -0.3, -0.2], palm: 3.2, pose: 'pinch', part: 'shell' } },
  // 0.600 pre.1 (v053-ppsh) PPSh-41: firing hand on the wrist (semi-pistol grip, thumb along its side: the sight line is only 2 u over the wrist),
  // support hand under the short fore-end between the trigger guard and the drum (thumb forward); mag = the left hand on the drum;
  // chargeR = the right hand on the cocking handle (right side of the receiver)
  ppsh: { gripR: S.gripR('stock_wrist', { ...WR, ...HUNT }), gripL: S.guardL(['forend'], 0.5, { at: [0.5, 0.3, 0.5], pose: 'forendL' }), mag: S.magL(['drum']), chargeR: 'charging_handle_knob',
    trigger: 'trigger', selector: 'selector' },
  // 0.600 pre.1 (v053-54r) Mosin-Nagant M91/30: held like the SMLE (straight wrist: the 'pistol_grip' box inside it, hunting grip), the support hand
  // on the deep stock section behind the rear sight (stock_fore_mid x 17-22.8, 45 %: about x 19.6, the slim fore-end starts at the rear band)
  mosin: { gripR: S.gripR('pistol_grip', HUNT), gripL: S.guardL(['stock_fore_mid'], 0.45, { at: [0.45, 0.3, 0.5], pose: 'forendL' }), bolt: 'bolt_knob', port: 'receiver_r', trigger: 'trigger', selector: 'bolt_cock', shell: 'round_load',
    shellR: { hand: 'R', elems: ['round_load'], frame: 'box', at: [0.35, 1, 0.5], y: [0.1, 0.9, 0.5], x: [0.9, -0.3, -0.2], palm: 3.2, pose: 'pinch', part: 'shell' } },
  // 0.600 pre.1 (v053-54r) SVD: the AK-47 hold (raked grip of the thumbhole stock, support hand round the handguard at 10 %: x 18.4, the AK-47's reach (the SVD's forend starts 1.5 u further forward), charging handle on the right)
  svd: { gripR: S.gripR('pistol_grip'), gripL: S.guardL(['forend'], 0.1), magwell: ['mag_trunk'], mag: S.magL(['mag']), charge: S.hookL(['charging_handle'], 1), chargeR: 'charging_handle', trigger: 'trigger', selector: 'selector' },
  // 0.600 pre.1 (v053-mauser) Mauser Kar98k: held like the SMLE (hunting grip on the semi-pistol grip), the support hand under the handguard at the
  // rear sight base (21 % of the fore-end, x 18.9; 25 % stretched the arm to 1.15 at ADS); shellR = the right thumb on the top round of the stripper clip (part 'shell', the five rounds)
  kar98k: { gripR: S.gripR('pistol_grip', HUNT), gripL: S.guardL(['forend'], 0.21, { at: [0.21, 0.3, 0.5], pose: 'forendL' }), bolt: 'bolt_knob', port: 'receiver_r_front', trigger: 'trigger', selector: 'bolt_safety', shell: 'round_load',
    shellR: { hand: 'R', elems: ['round_load'], frame: 'box', at: [0.35, 1, 0.5], y: [0.1, 0.9, 0.5], x: [0.9, -0.3, -0.2], palm: 3.2, pose: 'pinch', part: 'shell' } },
});

// v06p-ads: ADS clutter fixes of the older shotguns (the right hand stood in the sight picture as a dark block, as the Model 70's did).
// The firing hand sits lower on the wrist and the thumb lies along its side (HUNT pose), the support thumb lies forward along the forend
// (forendL): like the Win 21 (v06p-win21 revision 2). The rest of each row (shell, trigger, selector) is the original.
Object.assign(SPECS, {
  r870: { ...SPECS.r870, gripR: S.gripR('stock_wrist', { ...WR, ...HUNT, at: [0.62, 0.0, 0.5], zShift: 1.8 }), gripL: S.guardL(['forend'], 0.45, { part: 'action', pose: 'forendL' }) },
  spas12: { ...SPECS.spas12, gripR: S.gripR('pistol_grip', { ...HUNT, at: [0.5, 0.62, 0.5], zShift: 0.5 }), gripL: S.guardL(['forend'], 0.4, { part: 'action', pose: 'forendL' }) },
});

// v051-hands: support-hand ORIENTATION of the two Marlins (39A, 336; hold point and pose unchanged). The guardL default points the
// metacarpals forward-right-DOWN (x y -0.62) while the left forearm rises to the forend from the lower left (forearm direction in the gun
// frame about [0.72, 0.41, 0.56] at the hip): the wrist was bent 63 deg at the hip (44 extension + 34 ulnar deviation) and 76 deg at ADS
// (55 ulnar, past the anatomical limit), the "weird wrist angle" seen on the 39A. HUNT_L lays the metacarpals along the forearm (forward,
// slightly up, right across the forend, 31 deg from the bore so the fingers still wrap the far side) with the palm cupping the forend
// from below-left, turned 29 deg towards the shooter: bend 14 deg at the hip (13 ext / 4 uln), 25 at ADS, 20-24 in the lever cycle,
// 16 in the unjam (arms-emu.js); sprint 41 (radial, was 23). rAxis keeps the palm on the forend (see solveAt).
// Not applied to the Win 21 / Model 70 (same forendL hold): their forend top is near the bore line, so the wrapped fingertips rose above
// the barrels / forend right of the front sight at ADS (docs/reports/v051-hands.md).
const HUNT_L = { x: [0.856, 0.151, 0.494], y: [0.47, -0.627, -0.622], rAxis: [1, 0, 0] };
for (const id of ['marlin39a', 'marlin336']) SPECS[id] = { ...SPECS[id], gripL: { ...SPECS[id].gripL, ...HUNT_L } };

// v051-hands2: the HUNT_L fix for every other support hand (hold points and finger poses unchanged except the Model 70's hold height).
// The guardL default bent the left wrist 59-68 deg at the hip and 73-118 deg at ADS on all of them (mostly ulnar deviation, past the
// ~35 deg anatomical limit): the knuckles pointed down while the forearm rises to the gun. The left forearm runs about [0.7, 0.4, 0.6]
// (gun frame) at the hip but much steeper at ADS on the rifles ([0.1-0.4, 0.85, 0.45]: the shoulder is far below the raised gun), so
// each frame lays the metacarpals between those two directions, back of the hand down, palm under the handguard / forend, fingers round
// its far (right) side, thumb along its left side. Picked by a grid search over the hand frame (tools/shapepreview/wrist-search.js;
// cost = wrist bend at hip / ADS / half ADS / sprint and in every clip phase that holds gripL, measured by wrist-audit.js, plus the
// ADS sight-picture pixel check), then judged in the emulator and in game (docs/reports/v051-hands2.md). Numbers = wrist bend in deg:
//  CARBINE_L (MP5, UMP45, M4A1 and its M203 hand, AK-47, SCAR-H): under-handguard grip, metacarpals 63 deg across the bore and rising;
//    hip 17-20 (was 61-64), ADS 27-42, mostly extension (was 93-112).
//  PUMP_L (870, SPAS-12): the hand wraps the pump from below; hip 11-12, ADS 12-13 (was 61-77), pump stroke <= 33 (was 77-79).
//  RIFLE_L (M40A3, Garand, BAR, M249, M79): the forend in the palm, fingers up its right side; hip 14-17, ADS 16-27 (was 59-99).
//  BARRETT_L: palm on the left of the magazine well as before (the hand under it would go through the magazine); hip 27, ADS 32.
//  M70_L / W21_L (Model 70, Win 21): their forend top is near the bore line, so frames that wrap the fingers higher (HUNT_L,
//    RIFLE_L) put the fingertips beside the front sight at ADS; these keep them at or below the gun line (the Model 70 also holds
//    lower, at y 0.3 -> 0.0); Model 70 hip 18 / ADS 25 (was 68 / 76), Win 21 32 / 42 (was 65 / 79).
//  VGRIP_L (Thompson front grip and every foregrip attachment, gripLfg): hand round the grip, metacarpals rising 30 deg; Thompson
//    hip 13 / ADS 12 (was 53 / 73), foregrips 18-27 / 15-39 (was 35-84 / 31-103).
// Sprint: one anchor serves hip, ADS and sprint; the frames trade sprint for the other two (45-72 deg there, was 22-62).
const CARBINE_L = { x: [0.453, 0.423, 0.785], y: [0.495, -0.852, 0.173], rAxis: [1, 0, 0] };
const PUMP_L = { x: [0.814, 0.342, 0.47], y: [0.449, -0.883, -0.136], rAxis: [1, 0, 0] };
const RIFLE_L = { x: [0.612, 0.5, 0.612], y: [0.471, -0.853, 0.225], rAxis: [1, 0, 0] };
const M70_L = { x: [0.807, 0.174, 0.565], y: [-0.063, -0.925, 0.374], rAxis: [1, 0, 0], at: [0.35, 0.0, 0.5] };
const W21_L = { x: [0.863, -0.087, 0.498], y: [0.1, -0.936, -0.337], rAxis: [1, 0, 0] };
const BARRETT_L = { x: [0.671, 0.574, 0.47], y: [0.574, 0, -0.819], rAxis: [1, 0, 0] };
const VGRIP_L = { x: [0.709, 0.5, 0.497], y: [0.636, -0.15, -0.757] };
// v060-fix-aim: the Native arm style's block hand (fparms.json native.hand) is a solid box; at the VGRIP_L wrist the foregrip ran along the
// outside of its palm face (tan grip showing jagged through the side of the fist). Its "native" wrist moves this far along the hand's Y
// (shape units, negative = towards the palm) so the grip axis runs through the fist: only the neck shows between hand and handguard.
// Checked with viewmodel-emu (outfit nfield) at hip, ADS and sprint; the gloved hand keeps the anchor itself (fingers round the grip).
// v060 integration: the support hand's box has its own offset (fparms.json native.hand.offsetL, v0.600 fix pass: the left hand sits
// under rifle handguards); the box moves that much further toward the back of the hand than with hand.offset, so the wrist shift takes
// it back out (-1.0 tuned against hand.offset, -1.7 with offsetL), keeping the fist round the grip and not double-offset.
const NATIVE_HAND = (JSON.parse(fs.readFileSync(path.join(A, 'config/fparms.json'), 'utf8')).native || {}).hand || {};
const NATIVE_VGRIP_DY = +(-1.0 - (NATIVE_HAND.offsetL && NATIVE_HAND.offset ? NATIVE_HAND.offsetL[1] - NATIVE_HAND.offset[1] : 0)).toFixed(3);
// guns whose own support grip is a vertical grip held in the VGRIP_L frame get the same Native wrist (the Thompson's front grip)
const NATIVE_VGRIP_GUNS = ['thompson'];
const nativeShift = (a, dy) => { const l = Math.hypot(...a.y); return { pos: a.pos.map((v, i) => +(v + dy * a.y[i] / l).toFixed(3)) }; };
const HANDS2 = { mp5: CARBINE_L, ump45: CARBINE_L, m4a1: CARBINE_L, ak47: CARBINE_L, scarh: CARBINE_L, r870: PUMP_L, spas12: PUMP_L,
  m40a3: RIFLE_L, garand: RIFLE_L, bar: RIFLE_L, lewis: RIFLE_L, m249: RIFLE_L, m79: RIFLE_L, barrett: BARRETT_L, model70: M70_L, win21: W21_L, thompson: VGRIP_L,
  smle: { ...M70_L, at: [0.12, 0.0, 0.5] },   // v052-303: the Model 70 frame, held just ahead of the receiver
  ppsh: { ...M70_L, at: [0.5, 0.0, 0.5] }, mosin: { ...M70_L, at: [0.45, 0.0, 0.5] }, svd: CARBINE_L,   // 0.600 pre.1: the Model 70 frame (the fore-end top is level with the bore)
  kar98k: { ...M70_L, at: [0.21, 0.0, 0.5] } };   // v053-mauser: the same frame
for (const [id, o] of Object.entries(HANDS2)) SPECS[id] = { ...SPECS[id], gripL: { ...SPECS[id].gripL, ...o } };
SPECS.m4a1.gripLgl = CARBINE_L;   // the M203 hand (derive(): guardL on the launcher tube + handguard)

// v051-hands3: PER-POSE variants (withVariants below; runtime blend in ArmsRig.cs VmAnchor.Resolve / arms-emu.js variantBlend). The hip
// anchors above are unchanged; a variant only acts while the ADS / sprint weight is above 0. Chosen with tools/shapepreview/pose-search.js
// (wrist bend in the pose and half-way into it, the cycle clip at ADS, ADS sight-window / right-glove pixels, sprint fingertip clearance,
// stretch, how far the hand turns from its hip anchor), judged with variant-sheet.js and in game (docs/reports/v051-hands3.md).
// ADS (the cheek-weld eye of v06g-viewmodel-seed.js):
//  HUNT_L_ADS (both Marlins): the support hand turned 15 deg further along the steeper ADS forearm (palm a little more under the forend):
//    ADS bend 25 -> 9, half ADS 17 -> 11, lever cycle at ADS 35 -> 18; no hand pixel in the sight window.
//  Model 70: the hold drops 0.25 u down the forend at ADS (same frame): the ring / little fingertips beside the front sight 486 -> 185 px
//    at the new eye; bend unchanged (25).
//  Firing hands (gripR, and the lever anchor that copies it): zShift moves the hand down the wrist / pistol grip at ADS (the index leaves
//    the trigger line by 0.5-1.3 u, unseen at ADS), so the glove's top edge leaves the lower right of the sight picture.
const HUNT_L_ADS = { x: [0.883, 0.342, 0.321], y: [0.466, -0.72, -0.514], rAxis: [1, 0, 0] };
SPECS.marlin39a.gripL = { ...SPECS.marlin39a.gripL, ads: HUNT_L_ADS };
SPECS.marlin336.gripL = { ...SPECS.marlin336.gripL, ads: HUNT_L_ADS };
SPECS.model70.gripL = { ...SPECS.model70.gripL, ads: { at: [0.35, -0.5, 0.5] } };
SPECS.smle.gripL = { ...SPECS.smle.gripL, ads: { at: [0.12, -0.5, 0.5] } };   // v052-303: as the Model 70
SPECS.mosin.gripL = { ...SPECS.mosin.gripL, ads: { at: [0.45, -0.5, 0.5] } };   // v053-54r: as the SMLE
SPECS.svd.gripL = { ...SPECS.svd.gripL, ads: { ...HUNT_L_ADS, at: [0.1, -0.3, 0.5] } };   // v053-54r: the hunting-rifle ADS turn, 0.3 u lower: ADS bend 38 -> 6, half ADS 31 -> 12, sight window 127 -> 0 px (the PSO-1 covers the view at full ADS anyway)
SPECS.kar98k.gripL = { ...SPECS.kar98k.gripL, ads: { at: [0.21, -0.5, 0.5] } };   // v053-mauser: as the SMLE
SPECS.marlin39a.gripR = { ...SPECS.marlin39a.gripR, ads: { zShift: 1.4 } };
SPECS.marlin336.gripR = { ...SPECS.marlin336.gripR, ads: { zShift: 1.9 } };
SPECS.model70.gripR = { ...SPECS.model70.gripR, ads: { zShift: 1.25 } };
SPECS.smle.gripR = { ...SPECS.smle.gripR, ads: { zShift: 1.25 } };
SPECS.ppsh.gripR = { ...SPECS.ppsh.gripR, ads: { zShift: 1.25 } };   // 0.600 pre.1: the PPSh firing hand down the wrist at ADS (its glove filled the lower right)
SPECS.mosin.gripR = { ...SPECS.mosin.gripR, ads: { zShift: 1.25 } };   // v053-54r: as the SMLE
SPECS.kar98k.gripR = { ...SPECS.kar98k.gripR, ads: { zShift: 1.25 } };   // v053-mauser
// v0.600 fix2: the M79 support hand at ADS. With the cheek-weld eye on the comb (adsDist 0.33) the forend (2 u wide, wider than the 1.5 u
// receiver) stood beside the receiver, and the Native block hand under it showed as a flat sleeve-cuff block to the right of the receiver
// (the gloved fingertips on both sides). At ADS the hand slides 1.4 u forward and down the forend with the metacarpals more along the
// barrel (frame rise 30 / yaw 10 / roll 0): the receiver hides it. Searched over frame and hold point (visible support-hand px of the
// Native stand-in and the gloved hand at ADS, bend at ADS and half ADS, stretch): Native px 1077 -> 0, gloved 899 -> 270, bend 23 -> 12
// (half ADS 1 -> 13), stretch 1.08; near-clip.js 0 at FOV 50 / 70 / 90.
SPECS.m79.gripL = { ...SPECS.m79.gripL, ads: { x: [0.853, 0.5, 0.15], y: [0.492, -0.866, 0.087], at: [0.7, 0, 0.5] } };
SPECS.bar.gripR = { ...SPECS.bar.gripR, ads: { zShift: 1.9 } };   // v051-art-pack2: the BAR firing hand 1 u down the wrist at ADS (like the hunting rifles): it crossed the camera near plane (cut open, near-clip.js 688 px) and its back filled the lower right
// SPRINT (the gun swings down-left and cants): one support anchor bent the wrist 40-72 deg there (mostly flexion and radial deviation)
// and the wrapped fingertips stood over the thin forends of the Garand, BAR and Model 70. Each sprint frame lays the metacarpals more
// across the forend (the knuckles under it, towards the far side), back of the hand down; searched with the bend as a bound (28 deg) and
// the smallest turn from the hip hand as the objective (20-43 deg: a re-grip, not a new hold), fingertip clearance weighted. The Garand,
// BAR and Model 70 also hold lower on the forend while sprinting (at y), so the fingertips stay below its top.
const R = [1, 0, 0];
const SPRINT_L = {
  carbine: { x: [0.5, 0, 0.866], y: [0.224, -0.966, -0.129], rAxis: R },          // MP5, UMP45, M4A1 (+ M203 hand), AK-47, SCAR-H
  pump: { x: [0.763, -0.087, 0.64], y: [0.264, -0.863, -0.432], rAxis: R },       // 870, SPAS-12
  rifle: { x: [0.342, 0, 0.94], y: [-0.243, -0.966, 0.089], rAxis: R },           // M40A3, M249, M79
  garand: { x: [0.643, 0, 0.766], y: [0, -1, 0], rAxis: R, at: [0.35, -0.4, 0.5] },
  bar: { x: [0.643, 0, 0.766], y: [0.198, -0.966, -0.166], rAxis: R, at: [0.42, 0, 0.5] },
  barrett: { x: [0.64, -0.087, 0.763], y: [0.725, -0.258, -0.638], rAxis: R },
  model70: { x: [0.5, 0, 0.866], y: [-0.433, -0.866, 0.25], rAxis: R, at: [0.35, -0.4, 0.5] },
  win21: { x: [0.64, -0.087, 0.763], y: [-0.056, -0.996, -0.067], rAxis: R },
  smle: { x: [0.5, 0, 0.866], y: [-0.433, -0.866, 0.25], rAxis: R, at: [0.12, -0.4, 0.5] },   // v052-303: the Model 70 frame
  ppsh: { x: [0.185, -0.315, 0.931], y: [0.52, -0.772, -0.365], rAxis: R, at: [0.203, -0.247, 0.5], pad: 0.338, palm: 1.809, z: -0.193 },   // 0.600 pre.1: hand-clip-search --pose sprint (bend 37 -> 9)
  mosin: { x: [0.5, 0, 0.866], y: [-0.433, -0.866, 0.25], rAxis: R, at: [0.45, -0.4, 0.5] },   // v053-54r: the SMLE frame
  kar98k: { x: [0.5, 0, 0.866], y: [-0.433, -0.866, 0.21], rAxis: R, at: [0.25, -0.4, 0.5] },   // v053-mauser: the SMLE frame
  thompson: { x: [0.64, -0.087, 0.763], y: [0.502, -0.704, -0.502] },             // the front grip (VGRIP_L, no rAxis)
  hunt: { x: [0.766, 0, 0.643], y: [0.455, -0.707, -0.542], rAxis: R },           // Marlin 39A, 336
};
const SPRINT_OF = { mp5: 'carbine', ump45: 'carbine', m4a1: 'carbine', ak47: 'carbine', scarh: 'carbine', r870: 'pump', spas12: 'pump',
  m40a3: 'rifle', m249: 'rifle', m79: 'rifle', lewis: 'rifle', garand: 'garand', bar: 'bar', barrett: 'barrett', model70: 'model70', win21: 'win21', smle: 'smle', ppsh: 'ppsh', kar98k: 'kar98k',
  thompson: 'thompson', marlin39a: 'hunt', marlin336: 'hunt', mosin: 'mosin', svd: 'carbine' };   // v053-54r: mosin, svd
for (const [id, k] of Object.entries(SPRINT_OF)) SPECS[id].gripL = { ...SPECS[id].gripL, sprint: SPRINT_L[k] };
SPECS.m4a1.gripLgl = { ...SPECS.m4a1.gripLgl, sprint: SPRINT_L.carbine };
// v052-win21hand: support hands that went through the steel (ModDB report on the Win 21: "the left hand clips a bit on the barrel").
// Measured with tools/shapepreview/hand-clip.js: oriented-box overlap of every glove / finger box with the gun's steel that is not
// inside the wood (fingers resting in the wood surface are normal on every gun), at hip, ADS, sprint, half-way into each, bob, kick and
// every clip phase. The new holds cradle the forend from below like HUNT_L on the Marlins: hold point lower on the forend, metacarpals
// forward, up and right across it, back of the hand down-left, so the curled fingers wrap its right side under the barrel and the
// thumb lies along its upper left side; finger pose (forendL) unchanged. Chosen with tools/shapepreview/hand-clip-search.js (cost:
// wrist bend, visible-steel overlap (also half-way into the pose for the sprint frames), fingertip / palm contact with the wood, no
// finger out of the near side, fingertips below the barrel top), judged in hand-clip-sheet.js and in game (docs/reports/v052-win21hand.md).
// Overlap in shape units (a finger box is 0.54 thick), wrist bend in deg (wrist-audit.js):
//  Win 21 (W21_L): the curled index and middle fingers came up the right side of the forend INTO the barrels (index tip 0.26 above
//    the rib, middle finger 0.34 deep in the right barrel, wrist box 0.40 in the frame bar). Now 0 at hip / ADS / sprint and in every
//    reload / inspect phase (unjam pull 0.16, was 0.40: the thumb brushes the left barrel), every fingertip under the forend top (5.99,
//    rib 6.40); bend hip 32 -> 21, ADS 42 -> 8, half ADS 38 -> 10, sprint 26 -> 17, break-open / inserts / close 51 / 42 / 42 ->
//    29 / 19 / 32; no glove pixel in the ADS sight window (107 -> 0 px). New sprint frame W21_S2 (the old one, with the new hold
//    point, put the index into the right barrel half-way into sprint).
//  Model 70 (M70_L): the fingers wrapped over the top of the barrel (0.38 deep, tips 5.47 vs barrel top 5.63, forend top 4.76),
//    also at ADS and sprint (0.19, 0.38 half-way). Now 0 everywhere, tips at 4.95; bend hip 18 -> 14, ADS 25 -> 14, half ADS 17 -> 4,
//    sprint 24 -> 23, bolt clips 18-21 -> 14-18, round insert 6 -> 19; ADS sight window 211 -> 0 px, so the ADS variant (hold
//    0.25 lower) is no longer needed. New sprint frame M70_S2.
//  SMLE (Model 70 frame): the index tip came out of the near (left) side of the forend (0.38) and the middle finger touched the
//    barrel (0.08). Now 0, same hold spot just ahead of the receiver; bend hip 19 -> 14, ADS 22 -> 14, half 15 -> 1, sprint 30
//    (unchanged frame), bolt clips 19-20 -> 14-24, charger insert 11 -> 24; ADS variant dropped (sight window 0 px either way).
// Not changed (light side contact, listed in the report): Marlin 336 / 39A index on the barrel side 0.25, Garand op rod 0.20,
// 870 barrel 0.16, SPAS-12 0.
const W21_L2 = { x: [0.868, 0.338, 0.364], y: [0.489, -0.708, -0.51], rAxis: [1, 0, 0], at: [0.36, -0.382, 0.5], pad: 0.053, palm: 2.343, z: 0.755 };
const W21_S2 = { x: [0.639, -0.167, 0.751], y: [0.543, -0.594, -0.594], rAxis: [1, 0, 0], at: [0.361, -0.347, 0.5], pad: 0.032, palm: 2.327, z: 0.435 };
SPECS.win21.gripL = { ...SPECS.win21.gripL, ...W21_L2, sprint: W21_S2 };
const M70_L2 = { x: [0.806, 0.352, 0.475], y: [0.591, -0.501, -0.632], rAxis: [1, 0, 0], at: [0.271, -0.678, 0.5], pad: 0.343, palm: 2.085, z: 0.796 };
const M70_S2 = { x: [0.641, -0.167, 0.749], y: [0.448, -0.711, -0.542], rAxis: [1, 0, 0], at: [0.449, -0.536, 0.5], pad: 0.342, palm: 1.731, z: 0.377 };
SPECS.model70.gripL = { ...SPECS.model70.gripL, ...M70_L2, ads: undefined, sprint: M70_S2 };
const SMLE_L2 = { x: [0.753, 0.398, 0.524], y: [0.641, -0.625, -0.445], rAxis: [1, 0, 0], at: [0.122, -0.393, 0.5], pad: 0.074, palm: 2.43, z: 0.717 };
SPECS.smle.gripL = { ...SPECS.smle.gripL, ...SMLE_L2, ads: undefined };
// 0.600 pre.1 (v053-ppsh): the PPSh support hand under its short fore-end (1.75 u between the trigger guard and the drum, 6.5 u ahead of the
// wrist: the forearm comes up steeply). The Model 70 frame bent the wrist 48 / 82 / 67 deg (hip / ADS / half ADS, radial deviation); this
// one (hand-clip-search.js ppsh --wood '^(forend|stock_fore)', palm weight 40) cradles it from below with the fingers up its right side:
// 11 / 25 / 12, palm 0.33 u off the wood, the index tip brushing the trigger plate (0.10), no hand pixel in the ADS sight window.
const PPSH_L2 = { x: [0.135, 0.637, 0.759], y: [0.891, -0.413, 0.188], rAxis: [1, 0, 0], at: [0.387, -0.576, 0.5], pad: -0.188, palm: 2.228, z: 0.699 };
SPECS.ppsh.gripL = { ...SPECS.ppsh.gripL, ...PPSH_L2 };
SPECS.mosin.gripL = { ...SPECS.mosin.gripL, ...SMLE_L2, at: [0.45, -0.393, 0.5], ads: undefined };   // v053-54r: the SMLE hold on the Mosin's stock behind the rear sight
// v053-mauser Kar98k: the SMLE hold frame at its own spot on the fore-end
const K98_L2 = { ...SMLE_L2, at: [0.21, -0.393, 0.5] };
SPECS.kar98k.gripL = { ...SPECS.kar98k.gripL, ...K98_L2, ads: undefined };
// Marlin 39A tube load (v051-art-pack row 18): the 'shell' hand turned 90 deg about the forearm so the palm and fingertips face the
// camera (back of the hand forward-left, metacarpals 30 deg down and 30 deg to the right) and it pinches the .22 at 40 % of its length:
// the round shows in the fingers on the way to the port (emulator: 29-43 px of a 640 x 360 frame at clip t 0.2-0.5, was 0 at every
// phase; the old hand covered it with its back), wrist bend <= 18 deg (was 10), stretch 1.11. Chosen with tools/shapepreview/shell-search.js.
SPECS.marlin39a.shell = { ...SPECS.marlin39a.shell, x: [0.75, -0.5, 0.433], y: [0.5, 0, -0.866], at: [0.4, 0.3, 0.5] };
// 0.600 pre.1 (v053-mp40) MP40: firing hand on the pistol grip; support hand round the magazine housing (the usual hold; the soldier was
// told not to hold the magazine itself, which strains its lips and the feed) in the Thompson front-grip frame (VGRIP_L: the housing is
// a short vertical grip just ahead of the trigger guard), the Thompson sprint frame; mag = the left hand on the stick magazine;
// chargeL = the left hand on the cocking handle (LEFT side of the receiver tube), as on the BAR and the Lewis gun.
// ADS variant (pose-search.js --pose ads --norax, rise 64 yaw 50 roll 120): the support wrist at ADS 34 -> 10 deg, half ADS 21 -> 11,
// no hand pixel in the sight window (the hip frame bent it 34 deg at the cheek-weld eye, adsDist 0.26)
SPECS.mp40 = { gripR: S.gripR('pistol_grip'), gripL: { ...S.vgripL(['magwell']), ...VGRIP_L, sprint: SPRINT_L.thompson, ads: { x: [0.282, 0.899, 0.336], y: [0.375, 0.219, -0.901] } }, magwell: ['magwell'], mag: S.magL(['mag']),
  charge: S.hookL(['charging_handle_knob'], -1), trigger: 'trigger',
  extra: { chargeL: { hand: 'L', elems: ['charging_handle_knob'], frame: 'box', at: [0.5, 0.3, 0], y: [0, -0.5, -0.87], x: [0.25, 0.85, -0.45], palm: 2.4, r: 0.5, pose: 'hook', part: 'action' } } };

// v0.700: the sawn-off Winchester 21 takes the Win 21's hands (same elements 7.6 u further back; no butt, so the hunting wrist hold stays);
// the TT-33 the two-handed pistol hold; the MG 42 the M249's hold and belt hands: gripL on the slotted barrel jacket behind the bipod, box = the
// left hand round the belt drum on the left side, chargeR = the right hand on the cocking handle.
SPECS.sawnoff = { ...SPECS.win21 };
SPECS.tt33 = { support: 'grip_frame', mag: S.magPistolL(['mag_baseplate']), slide: 'slide', trigger: 'trigger' };
SPECS.mg42 = { gripR: S.gripR('pistol_grip'), gripL: { ...S.guardL(['handguard'], 0.17), ...RIFLE_L, sprint: SPRINT_L.rifle }, lid: 'feed_cover', box: 'belt_drum', charge: S.hookL(['charging_knob'], 1), chargeR: 'charging_knob', trigger: 'trigger' };

// ------------------------------------------------------------------ solve one anchor
function solveAt(spec, E, extra = {}, hs = 1) {
  const els = spec.elems.map(n => { if (!E[n]) throw new Error('missing element ' + n); return E[n]; });
  const F = spec.frame === 'elem' ? elemFrame(els[0]) : boxFrame(els);
  const P = F.point(spec.at);
  let Y = F.dir(spec.y), X = F.dir(spec.x);
  X = norm(sub(X, mul(Y, dot(X, Y))));                                     // orthonormalize X against Y
  const Zm = spec.hand === 'R' ? cross(X, Y) : mul(cross(X, Y), -1);       // mesh +Z (thumb is on -Z)
  // hs = hand scale of the gun's category (arms.categories.<cat>.handScale): the hand is drawn hs times its modelled size about
  // the wrist, so every hand-local distance (palm thickness, knuckle distance, finger offsets) scales with it
  // v051-hands: rAxis = measure the half extent across that axis only (Y with its rAxis component removed). A back-of-hand direction
  // tilted along a long part (the hunting support hand: Y tilted towards the muzzle) otherwise counts the part's LENGTH and pushes the hand off it.
  const rY = spec.rAxis ? norm(sub(Y, mul(norm(spec.rAxis), dot(Y, norm(spec.rAxis))))) : (spec.frame === 'elem' ? spec.y : Y);
  const r = spec.r != null ? spec.r * hs : F.half(rY) + (spec.pad || 0) + 0.45 * hs;
  // palm: 'front' = knuckles at the front face of the held part (pistol grip style); number = hand-local x of P
  const palm = spec.palm === 'front' ? 3.3 * hs - F.half(spec.frame === 'elem' ? spec.x : X) - 0.05 : spec.palm * hs;
  let z = (spec.z || 0) * hs;
  if (spec.zAlign === 'trigger' && extra.trigger) z += dot(sub(extra.trigger, P), Zm) + (0.95 + (spec.zShift || 0)) * hs;
  let wrist = add(add(add(P, mul(Y, r)), mul(X, -palm)), mul(Zm, z));
  // swing the hand about the knuckles: yaw = about the held part's up axis (wrap the palm round the back of a grip),
  // pitch = about its right axis (+ turns the fingers up, so the wrist end drops)
  for (const [deg, ax] of [[spec.yaw, [0, 1, 0]], [spec.pitch, [0, 0, 1]]]) {
    if (!deg) continue;
    const K = add(wrist, mul(X, 3.3 * hs)), rot = v => rotAxis(v, F.dir(ax), deg);
    wrist = add(K, rot(sub(wrist, K))); X = rot(X); Y = rot(Y);
  }
  const a ={ hand: spec.hand, pos: wrist.map(r3), x: X.map(r3), y: Y.map(r3), p: P.map(r3), pose: spec.pose };
  if (spec.part) a.part = spec.part;
  return a;
}
// v051-hands3: per-pose anchor variants. A spec may carry 'ads' / 'sprint' = overrides of the spec itself (any solveAt key: x, y, at,
// palm, r, rAxis, ...); each is solved like the base and stored as anchor.ads / anchor.sprint = { pos, x, y } (same frame / part as the
// anchor). At runtime (ArmsRig.cs VmAnchor.Resolve, arms-emu.js variantBlend) the hand blends hip -> ads by the smoothed ADS weight, then
// -> sprint by the smoothed sprint weight, the same curve the gun pose follows. A spec without them gives the anchor exactly as before.
function withVariants(spec, f) {
  const { ads, sprint, ...base } = spec;
  const a = f(base);
  for (const [k, o] of [['ads', ads], ['sprint', sprint]]) if (o) { const v = f({ ...base, ...o }); a[k] = { pos: v.pos, x: v.x, y: v.y }; }
  return a;
}
const centre = (E, names) => boxFrame(names.map(n => E[n])).point([0.5, 0.5, 0.5]);

// Pistol two-handed grip (thumbs-forward isosceles), shared by the three pistols. Directions in the grip_frame element's own
// frame: x = front-back across the grip (towards the front strap), y = up the (raked) grip, z = right side.
const PISTOL = {
  // firing hand: palm on the right grip panel, web high on the backstrap, fingers round the front strap, index on the trigger
  // yaw -25: the palm wraps round behind the backstrap (wrist behind the grip, not beside it); pitch 28: metacarpals nearer the
  // bore line, so the wrist sits lower and the forearm runs down out of the sight picture instead of over the grip
  // pose pistolTrigger: the firing thumb lies forward along the left of the frame (v06g: the rifle 'trigger' thumb poked out left of the grip)
  gripR: { at: [0.5, 0.62, 0.5], x: [1, 0, 0], y: [0, 0, 1], pad: 0.25, yaw: -25, pitch: 28, pose: 'pistolTrigger' },
  // support hand: palm on the left grip panel under the right thumb, fingers over the right fingers, thumb forward on the frame
  // (pitch / yaw as above, mirrored; 'at' high enough that the thumb lies along the frame under the slide)
  // v06g: yaw 30 -> 15 and shift 0.3 -> 0.7. Yaw 30 pointed the left metacarpals forward-LEFT, so the left forearm (coming from the lower
  // left) met the hand at ~100 deg of wrist extension (the 'broken wrist' look) and the broad back of the hand faced the camera; the
  // larger shift tucks the palm onto the firing fingers (narrower cluster, no gap seen from above, no grip panel poking through).
  support: { at: [0.62, 0.55, 0.5], y: [0, -0.3, -0.95], x: [1, -0.5, 0], palm: 2.55, pad: 0.25, shift: [0, 0, 0.7], yaw: 15, pitch: 28, pose: 'support' },
};

/** opt.hs: hand scale override (default: the category's arms handScale); opt.pistol: PISTOL overrides (tuning). */
function derive(id, opt = {}) {
  const shape = loadShape(path.join(A, 'shapes/item/gun', id + '.json')), E = flat(shape);
  const mp = JSON.parse(fs.readFileSync(path.join(A, 'config/mountpoints', id + '.json'), 'utf8'));
  const sp = SPECS[id], out = {}, hs = opt.hs ?? handScale(cat(id));
  const solve = (spec, E2, extra) => withVariants(spec, q => solveAt(q, E2, extra, hs));
  const trig = sp.trigger && E[sp.trigger] ? boxFrame([E[sp.trigger]]).point([0.5, 0.12, 0.5]) : null;
  const PS = { gripR: { ...PISTOL.gripR, ...(opt.pistol || {}).gripR }, support: { ...PISTOL.support, ...(opt.pistol || {}).support } };
  out.gripR = sp.support ? solve(S.gripR(sp.support, PS.gripR), E, { trigger: trig }) : solve(sp.gripR, E, { trigger: trig });
  if (trig) out.trigger = { p: trig.map(r3) };
  if (sp.selector && E[sp.selector]) out.selector = { p: centre(E, [sp.selector]).map(r3) };
  if (sp.gripL) out.gripL = solve(sp.gripL, E);
  if (out.gripL && NATIVE_VGRIP_GUNS.includes(id)) out.gripL.native = nativeShift(out.gripL, NATIVE_VGRIP_DY);   // v060 integration: Thompson front grip, Native fist
  // v06p-hands-a: lever = the firing-hand grip carried by a moving part (the part frame equals the gun frame at rest, so the anchor is
  // gripR's numbers with "part"): a clip moving the hand onto it keeps the fingers in the lever loop while the lever swings
  if (sp.lever) out.lever = { ...out.gripR, part: sp.lever.part, pose: sp.lever.pose || out.gripR.pose };
  if (sp.support) { // pistol support hand: left palm on the left side of the grip, below the right thumb, fingers over the right fingers
    const q = PS.support;
    out.gripL = solve({ hand: 'L', elems: [sp.support], frame: 'elem', ...q }, E);
    const g = elemFrame(E[sp.support]); out.gripL.pos = add(out.gripL.pos, mul(g.dir(q.shift), hs * Math.hypot(...q.shift))).map(r3); // shift in the grip frame (x hand scale)
  }
  if (sp.magwell) out.magwell = solve(S.magL(sp.magwell, { at: [0.5, 0.25, 0.5], part: undefined, pose: 'grip' }), E);
  if (sp.mag) out.mag = solve(sp.mag, E);
  if (sp.charge) out.charge = solve(sp.charge, E);
  // right-side charging handles: the RIGHT hand leaves the grip and racks it (AK, Barrett, M249)
  if (sp.chargeR) out.chargeR = solve({ hand: 'R', elems: [sp.chargeR], frame: 'box', at: [0.5, 0.5, 0.8], y: [-0.15, -0.35, 1], x: [0.25, 0.95, 0.1], palm: 2.55, pose: 'hook', part: 'action' }, E);
  // AR-15 bolt catch: left palm slaps the bolt release on the left side of the receiver
  if (sp.boltcatch) out.boltcatch = solve({ hand: 'L', elems: [sp.boltcatch], frame: 'box', at: [0.5, 0.5, 0], y: [0, 0.15, -1], x: [0.75, 0.65, 0], palm: 1.7, r: 0.5, pose: 'open' }, E);
  if (sp.slide) out.slide = solve({ hand: 'L', elems: [sp.slide], frame: 'box', at: [0.18, 0.85, 0.5], y: [-0.2, 0.92, -0.35], x: [0.15, -0.4, 0.9], palm: 2.1, pose: 'rack', part: 'action' }, E);
  // bolt handle (right side of the receiver): the RIGHT hand reaches out from the grip to the right of the receiver, BELOW the scope line, palm up, fingers pointing left and
  // up so they wrap the knob from underneath. Rides the 'action' part (slides back with the bolt) but NOT the handle's roll: the clip keys lift the hand along the knob arc.
  if (sp.bolt) out.bolt = solve({ hand: 'R', elems: [sp.bolt], frame: 'box', at: [0.5, 0.35, 0.7], y: [0.42, -0.77, 0.48], x: [0.45, 0.2, -0.87], palm: 2.75, pose: 'pinch', part: 'action' }, E);
  if (sp.port) out.port = solve({ hand: 'L', elems: [sp.port], frame: 'box', at: [0.62, 1.0, 0.62], y: [-0.2, 0.9, -0.4], x: [0.3, -0.35, 0.89], palm: 2.6, pose: 'pinch' }, E);
  // v06p-hands-a: an object = overrides of the default shell spec (the Marlin 39A turns the hand so its back faces out at the tube port)
  if (sp.shell) out.shell = solve({ hand: 'L', elems: [sp.shell.elem || sp.shell], frame: 'box', at: [0.2, 0.3, 0.5], y: [-0.25, -0.85, -0.45], x: [0.55, 0.1, 0.85], palm: 2.45, pose: 'pinch', part: 'shell', ...(typeof sp.shell === 'object' ? sp.shell : {}) }, E);
  // v06p-hands-a: extra hand anchors given as full specs (shellR / shell2R: the right hand on a loose round; recvL: the left hand under a receiver)
  for (const n of ['shellR', 'shell2R', 'recvL']) if (sp[n]) out[n] = solve(sp[n], E);
  if (sp.warhead) out.warhead = solve(Array.isArray(sp.warhead) ? { hand: 'L', elems: sp.warhead, frame: 'box', at: [0.45, 0.45, 0.5], y: [0, -0.62, -0.78], x: [0.5, -0.62, 0.6], palm: 1.9, pose: 'grip', part: 'warhead' }
    : { hand: 'L', frame: 'box', pose: 'grip', part: 'warhead', ...sp.warhead }, E);   // v06-launchers: object = full spec (M79)
  if (sp.lid) out.lid = solve({ hand: 'L', elems: [sp.lid], frame: 'box', at: [0.12, 0.8, 0.5], y: [-0.2, 0.85, -0.45], x: [0.3, -0.45, 0.85], palm: 2.4, pose: 'hook', part: 'lid' }, E);
  if (sp.box) out.box = solve({ hand: 'L', elems: [sp.box], frame: 'box', at: [0.5, 0.4, 0.5], y: [0, -0.2, -1], x: [0.95, -0.3, 0], palm: 'front', pose: 'grip', part: 'box' }, E);
  // v06p-hands-b: gun-specific extra anchors (full solveAt specs, by name), for clip hand keys that no shared style covers (the Garand clip
  // thumb and partial-clip catch, the BAR right-hand magazine change, the Thompson actuator, the revolver cylinder hold). Guns without
  // 'extra' are unaffected.
  if (sp.extra) for (const [n, spec] of Object.entries(sp.extra)) out[n] = solve(spec, E);
  // foregrip attachment (vertical grip under the handguard): attachment shape at the underbarrel mount point
  if (mp.underbarrel && !['pistol'].includes(cat(id)) && id !== 'rpg7') {
    const fg = loadShape(path.join(A, 'shapes/item/attachment/foregrip.json')), FE = flat(fg);
    const names = Object.keys(FE).filter(n => /^grip\d/.test(n));
    for (const n of Object.keys(FE)) { FE[n] = { ...FE[n], from: add(FE[n].from, mp.underbarrel), to: add(FE[n].to, mp.underbarrel), off: FE[n].off }; if (FE[n].rotationOrigin) FE[n].rotationOrigin = add(FE[n].rotationOrigin, mp.underbarrel); }
    out.gripLfg = solve(S.vgripL(names, { at: [0.5, 0.5, 0.5], ...VGRIP_L }), FE);   // v051-hands2: VGRIP_L frame
    out.gripLfg.native = nativeShift(out.gripLfg, NATIVE_VGRIP_DY);   // v060-fix-aim: the Native block fist round the grip
  }
  // v06-launchers: M203 under-barrel launcher fitted (M4A1 only): the left hand wraps the launcher tube + handguard (anchor gripLgl;
  // the C# picks it like gripLfg when the M203 is mounted)
  if (id === 'm4a1' && fs.existsSync(path.join(A, 'shapes/item/attachment/m203.json'))) {
    const GE = flat(loadShape(path.join(A, 'shapes/item/attachment/m203.json')));
    for (const n of Object.keys(GE)) { GE[n] = { ...GE[n], from: add(GE[n].from, mp.underbarrel), to: add(GE[n].to, mp.underbarrel) }; if (GE[n].rotationOrigin) GE[n].rotationOrigin = add(GE[n].rotationOrigin, mp.underbarrel); }
    out.gripLgl = solve(S.guardL(['m203_barrel', 'm203_barrel_b', 'm203_handguard'], 0.3, sp.gripLgl || {}), GE);   // v051-hands2: frame override
  }
  return out;
}
/** Hand grenades (GrenadeViewModel): right hand round the body (spoon in the palm), left index in the pin ring. */
function deriveGrenade(id) {
  const type = id.slice(8), E = flat(loadShape(path.join(A, 'shapes/item/grenade', type + '.json')));
  const body = Object.keys(E).filter(n => /^body(_mid)?(_b)?$/.test(n) && (type !== 'frag' || n.startsWith('body_mid')));
  const ring = Object.keys(E).filter(n => /^ring_/.test(n));
  return {
    gripR: solveAt({ hand: 'R', elems: body, frame: 'box', at: [0.5, 0.5, 0.5], y: [1, 0, 0.25], x: [0, 0.2, -1], palm: 1.75, pose: 'ball' }, E),
    pin: solveAt({ hand: 'L', elems: ring, frame: 'box', at: [0.5, 0.5, 0.5], y: [-0.2, 0.75, -0.65], x: [0.65, -0.45, 0.6], palm: 2.85, pose: 'hook', part: 'pin' }, E),
  };
}
function handScale(c) { const a = VM.load().arms || {}; return ((a.categories || {})[c] || {}).handScale ?? a.handScale ?? 1; }
function cat(id) { return JSON.parse(fs.readFileSync(path.join(A, 'itemtypes/gun', id + '.json'), 'utf8')).attributes.firearm.category; }

if (require.main === module) {
  const write = process.argv.includes('--write');
  const only = process.argv.slice(2).filter(a => !a.startsWith('--'));
  const vm = VM.load();
  for (const id of only.length ? only : Object.keys(SPECS).concat(['grenade-frag', 'grenade-flash'])) {
    const an = id.startsWith('grenade-') ? deriveGrenade(id) : derive(id);
    if (!write) console.log(id, JSON.stringify(an));
    vm.guns[id] = vm.guns[id] || {};
    vm.guns[id].anchors = an;
  }
  if (write) { VM.save(vm); console.log('wrote anchors into', path.relative(ROOT, VM.FILE)); }
}
module.exports = { derive, SPECS, PISTOL, S, withVariants };
