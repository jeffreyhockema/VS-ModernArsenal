#!/usr/bin/env node
// First-person arm rig (CoD-style gloved arms for the custom view model). Pure Node, deterministic.
// Usage: node tools/modelgen/gen-arms.js
// Writes:
//   ModernArsenal/assets/modernarsenal/shapes/entity/fparms.json  - the RIGHT arm, every bone laid out separately ("exploded":
//       no two bones overlap, so the z-fight check only sees real faces). The left arm is the same mesh mirrored (Z) at runtime.
//   ModernArsenal/assets/modernarsenal/config/fparms.json        - the rig: per bone its parent, layout pivot (where the bone's
//       origin sits in the shape), joint (bone origin in the parent's bone-local frame, fingers only; the arm chain is placed by
//       IK), segment length; per element the bone, the tint channel (sleeve / cuff / skin / none) and the outfit variant
//       (sleeve = long sleeves, bare = short sleeves / sleeveless, all).
// Read by Firearms/Client/ViewModel/ArmsRig.cs and tools/shapepreview/viewmodel-emu.js.
// Units: shape units, 32 u = 1 m (the guns' convention), rendered with the gun's view-model scale (0.5 = true size).
// Bone frame: X = distal (towards the fingertips), Y = dorsal (back of the hand / outside of the arm), Z = X x Y, so on this
// RIGHT arm the thumb is on -Z. Fingers flex about -Z (X turns towards -Y, the palm).
'use strict';
const fs = require('fs'), path = require('path');

const ROOT = path.resolve(__dirname, '..', '..');
const A = path.join(ROOT, 'ModernArsenal/assets/modernarsenal');
const SHAPE = path.join(A, 'shapes/entity/fparms.json');
const RIG = path.join(A, 'config/fparms.json');
const r3 = v => Math.round(v * 1000) / 1000;

// ------------------------------------------------------------------ dimensions (shape units)
const L_UPPER = 9.6, L_FORE = 8.6;           // shoulder->elbow 30 cm, elbow->wrist 27 cm
// finger segments [proximal, middle, distal], width (Z), thickness (Y)
const FINGERS = {
  index: { seg: [1.42, 0.84, 0.68], w: 0.56, h: 0.54, joint: [3.2, 0.03, -0.95] },
  middle: { seg: [1.55, 0.92, 0.72], w: 0.56, h: 0.54, joint: [3.3, 0.03, -0.31] },
  ring: { seg: [1.46, 0.86, 0.68], w: 0.53, h: 0.51, joint: [3.22, 0.01, 0.31] },
  pinky: { seg: [1.12, 0.66, 0.58], w: 0.46, h: 0.46, joint: [3.0, -0.03, 0.86] },
};
const THUMB = { seg: [1.5, 1.12], w: 0.68, h: 0.62, joint: [0.72, -0.14, -1.22] };

// ------------------------------------------------------------------ builder
const elements = [], rigElems = [], bones = [];
let seed = 1;
const rnd = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };
function uv(w, h) {
  w = Math.max(0.25, Math.min(31.5, w)); h = Math.max(0.25, Math.min(31.5, h));
  const u = Math.floor(rnd() * (32 - w) * 4) / 4, v = Math.floor(rnd() * (32 - h) * 4) / 4;
  return [r3(u), r3(v), r3(u + w), r3(v + h)];
}
/**
 * One cuboid of bone `bone` in BONE-LOCAL coordinates (from/to); it is written to the shape at the bone's layout pivot.
 * tex: texture key for every face, or { all, down, up, ... } per face. tint: sleeve | cuff | skin | none. variant: all | sleeve | bare.
 */
function box(bone, name, from, to, tex, tint = 'none', variant = 'all') {
  const b = bones.find(q => q.name === bone);
  const f = from.map((v, i) => r3(v + b.layout[i])), t = to.map((v, i) => r3(v + b.layout[i]));
  const dx = to[0] - from[0], dy = to[1] - from[1], dz = to[2] - from[2];
  const T = typeof tex === 'string' ? { all: tex } : tex;
  const face = (k, w, h) => ({ texture: '#' + (T[k] || T.all), uv: uv(w, h) });
  const nm = bone + '_' + name;
  if (elements.some(e => e.name === nm)) throw new Error('duplicate element ' + nm);
  elements.push({ name: nm, from: f, to: t, faces: {
    north: face('north', dx, dy), east: face('east', dz, dy), south: face('south', dx, dy),
    west: face('west', dz, dy), up: face('up', dx, dz), down: face('down', dx, dz) } });
  rigElems.push({ name: nm, bone, tint, variant });
}
function bone(name, parent, layout, joint, len, alias) { bones.push({ name, parent, layout, joint: joint || null, len: len || 0, alias: alias || null }); }

// ------------------------------------------------------------------ bones (layout: exploded along X / rows along Z)
bone('upper', null, [0, 0, 0], null, L_UPPER);
bone('fore', 'upper', [14, 0, 0], null, L_FORE);
// bare-arm variants (short sleeves) live in alias bones: own layout spot, same matrix as their twin at runtime
bone('upperB', null, [0, 0, 8], null, L_UPPER, 'upper');
bone('foreB', 'upper', [14, 0, 8], null, L_FORE, 'fore');
bone('hand', 'fore', [26, 0, 0], null, 0);
bone('thumb1', 'hand', [32, 0, -6], THUMB.joint, THUMB.seg[0]);
bone('thumb2', 'thumb1', [35, 0, -6], [THUMB.seg[0], 0, 0], THUMB.seg[1]);
let row = -3;
for (const [fn, F] of Object.entries(FINGERS)) {
  bone(fn + '1', 'hand', [32, 0, row], F.joint, F.seg[0]);
  bone(fn + '2', fn + '1', [35, 0, row], [F.seg[0], 0, 0], F.seg[1]);
  bone(fn + '3', fn + '2', [37.5, 0, row], [F.seg[1], 0, 0], F.seg[2]);
  row += 2.5;
}

// ------------------------------------------------------------------ upper arm
box('upper', 'sleeve', [-1.5, -1.55, -1.6], [10.3, 1.55, 1.6], 'sleeve', 'sleeve', 'sleeve');
box('upper', 'fold', [7.5, -1.65, -1.7], [8.7, 1.65, 1.7], 'sleeve', 'sleeve', 'sleeve');
box('upper', 'patch', [2.4, -1.1, 1.6], [5.6, 1.1, 1.7], 'patch', 'none', 'sleeve');
box('upperB', 'bare', [-1.2, -1.3, -1.3], [10.1, 1.3, 1.3], 'skin', 'skin', 'bare');
box('upperB', 'short', [-1.5, -1.6, -1.65], [3.6, 1.6, 1.65], 'sleeve', 'sleeve', 'bare');
box('upperB', 'shortcuff', [3.2, -1.7, -1.75], [4.0, 1.7, 1.75], 'sleeve-cuff', 'cuff', 'bare');

// ------------------------------------------------------------------ forearm (x 0 = elbow, 8.6 = wrist)
box('fore', 'elbow', [-0.9, -1.38, -1.45], [3.1, 1.38, 1.45], 'sleeve', 'sleeve', 'sleeve');
box('fore', 'mid', [3.1, -1.2, -1.3], [6.1, 1.2, 1.3], 'sleeve', 'sleeve', 'sleeve');
box('fore', 'fold', [4.5, -1.27, -1.37], [5.3, 1.27, 1.37], 'sleeve', 'sleeve', 'sleeve');
box('fore', 'cuff', [5.9, -1.24, -1.34], [6.75, 1.24, 1.34], 'sleeve-cuff', 'cuff', 'sleeve');
box('fore', 'wrist', [6.6, -0.58, -0.96], [7.6, 0.58, 0.96], 'skin', 'skin', 'sleeve');
box('foreB', 'elbow', [-0.9, -1.15, -1.25], [3.1, 1.15, 1.25], 'skin', 'skin', 'bare');
box('foreB', 'mid', [3.1, -0.9, -1.08], [6.4, 0.9, 1.08], 'skin', 'skin', 'bare');
box('foreB', 'wrist', [6.3, -0.58, -0.97], [7.6, 0.58, 0.97], 'skin', 'skin', 'bare');
// v052-armfix: every box that overlaps the gauntlet (forearm skin, the hand's wrist block, the strap) sits at least 0.06 u inside
// it. The hand's wrist block shared the gauntlet's -Z face (both -1.04) and flexion rotates about Z, so the two faces stayed coplanar
// at any wrist bend and z-fought (flicker at the wrist in first person); the bare-arm wrist shared its +-Y faces (0.66).
box('fore', 'gauntlet', [7.25, -0.66, -1.04], [8.75, 0.66, 1.04], 'glove-cuff');
box('fore', 'strap', [7.45, 0.62, -0.88], [8.35, 0.78, 0.7], 'knuckle');
box('fore', 'tab', [8.05, -0.36, 1.06], [8.55, 0.36, 1.16], 'knuckle');

// ------------------------------------------------------------------ hand (x 0 = wrist, ~3.3 = knuckles)
box('hand', 'wrist', [-0.6, -0.5, -0.98], [-0.1, 0.52, 0.98], 'glove-cuff');
box('hand', 'palm', [-0.15, -0.44, -1.25], [3.35, 0.42, 1.2], 'glove');
box('hand', 'backpad', [0.5, 0.42, -1.0], [2.4, 0.53, 0.95], 'glove-pad');
box('hand', 'knuckles', [2.55, 0.42, -1.2], [3.3, 0.64, 1.14], 'knuckle');
box('hand', 'thenar', [0.05, -0.6, -1.52], [2.0, 0.22, -0.98], { all: 'glove', down: 'glove-palm' });
box('hand', 'heel', [0.05, -0.57, 0.82], [1.7, 0.18, 1.28], { all: 'glove', down: 'glove-palm' });

// ------------------------------------------------------------------ fingers (each segment from its own joint)
// charcoal all round with a tan pad on the tip: wrapped round a grip the finger fronts are only ever seen as thin edges, where
// tan read as stray leather patches
const PALM = 'glove';
for (const [fn, F] of Object.entries(FINGERS)) {
  for (let s = 0; s < 3; s++) {
    const len = F.seg[s], w = F.w - 0.035 * s, h = F.h - 0.04 * s;
    box(fn + (s + 1), 'seg', [-0.14, -h / 2, -w / 2], [len + (s < 2 ? 0.08 : 0), h / 2, w / 2], PALM);
    if (s === 0) box(fn + '1', 'pad', [0.22, h / 2, -w / 2 + 0.06], [Math.min(1.05, len - 0.15), h / 2 + 0.1, w / 2 - 0.06], 'knuckle');
    if (s === 2) box(fn + '3', 'tip', [len - 0.3, -h / 2 - 0.05, -w / 2 + 0.04], [len - 0.02, h / 2 - 0.12, w / 2 - 0.04], { all: 'knuckle', down: 'glove-palm' });
  }
}
// thumb: charcoal all round (it lies along the frame of a pistol / the receiver in plain view; tan leather there read as stray
// patches), tan only on the pad of the tip
for (let s = 0; s < 2; s++) {
  const len = THUMB.seg[s], w = THUMB.w - 0.05 * s, h = THUMB.h - 0.05 * s;
  box('thumb' + (s + 1), 'seg', [-0.2, -h / 2, -w / 2], [len + (s < 1 ? 0.08 : 0), h / 2, w / 2], 'glove');
  if (s === 1) box('thumb2', 'tip', [len - 0.32, -h / 2 - 0.05, -w / 2 + 0.05], [len - 0.02, h / 2 - 0.12, w / 2 - 0.05], { all: 'knuckle', down: 'glove-palm' });
  else box('thumb1', 'pad', [0.25, h / 2, -w / 2 + 0.08], [1.1, h / 2 + 0.1, w / 2 - 0.08], 'knuckle');
}

// (added last so the UVs of every element above stay as they were)
// tan leather palm panel, inset from the edges: seen edge-on (pistol grip from behind, a hand beside a handguard) the palm reads
// charcoal instead of showing a stray tan strip
box('hand', 'palmpad', [0.25, -0.5, -0.95], [3.15, -0.38, 0.95], 'glove-palm');

// ------------------------------------------------------------------ native style (v052-nativearms)
// "Native" arms: Vintage Story's own blocky arm (upper arm, forearm, block hand, no fingers), textured like the character. At runtime
// (Firearms/Client/ViewModel/NativeArms.cs) the arms are cut out of the player's OWN composed shape (the seraph plus every worn
// garment step-parented onto it, textured with the composited skin), so sleeves, gloves and bracers look exactly like the
// character. The pipeline: take the upper / lower arm element subtrees, ignore their rest rotation, cut the lower arm at the wrist
// (handLen seraph units from its distal end; the hand piece reaches `overlap` units back into the forearm so a bent wrist shows no
// gap), and map each piece into the IK bone frame (X distal, Y dorsal, mesh -Z = thumb side): lengths so the elbow and wrist pivots
// land on upperLen / foreLen, the cross section scaled by the girths, centred on the bone axis; the hand by hand.len / hand.girth,
// its box starting `hand.offset` (rig units, hand frame) from the wrist so the grip runs through the block like a vanilla held item.
// Seraph local frame (seraph-faceless.json): the arm hangs along -Y, the face looks along -X (thumbs forward), the right arm is on -Z
// (outward = dorsal = -Z on the right arm, +Z on the left).
// When the player's shape cannot be used (no player entity yet, another mod replaced the shape) the same pipeline runs on the
// fallback shape written below (shapes/entity/fparms-native.json): the seraph arm boxes with sleeve shells, tinted like the gloved
// arms (OutfitSampler: skin colour + sleeve colour from the worn garment; variant long / short / bare sleeves).
const SERAPH = {   // snapshot of game:shapes/entity/humanoid/seraph-faceless.json (checked against the game files when present)
  UpperArmR: { from: [1, -2.1, -1.2], to: [4, 4.9, 0.8], ro: [2, 4.7, 0.8] },
  LowerArmR: { from: [0.1, -7.3, 0.1], to: [2.6, 0.7, 2.1], ro: [1.3, 0.7, 1.1] },
  UpperArmL: { from: [1, -2.1, 5.4], to: [4, 4.9, 7.4], ro: [2, 4.7, 5.2] },
  LowerArmL: { from: [0.2, -7.3, -0.1], to: [2.7, 0.7, 1.9], ro: [1.4, 0.7, 0.9] },
};
(function checkSeraph() {
  const f = 'G:/Games/Vintagestory/assets/game/shapes/entity/humanoid/seraph-faceless.json';
  if (!fs.existsSync(f)) return;
  let J; try { J = require('vm').runInNewContext('(' + fs.readFileSync(f, 'utf8') + ')', {}, { timeout: 2000 }); } catch (e) { return; }
  const found = {};
  (function walk(list) { for (const e of list || []) { if (SERAPH[e.name]) found[e.name] = e; walk(e.children); } })(J.elements);
  for (const [n, s] of Object.entries(SERAPH)) {
    const e = found[n];
    if (!e || [...e.from, ...e.to, ...e.rotationOrigin].some((v, i) => Math.abs(v - [...s.from, ...s.to, ...s.ro][i]) > 1e-6)) console.log('WARN seraph element', n, 'differs from the snapshot in gen-arms.js');
  }
})();
const NATIVE = {
  handLen: 2.0, overlap: 0.5,
  capStep: 0.02,   // v060-handflicker: layers cut at the wrist (skin, sleeve, glove) get their caps this far apart per rank (no z-fighting)
  // v0.600 fix pass: slimmer (upper 1.25 -> 1.12, fore 1.2 -> 1.07, hand girth 1.1 -> 0.92, hand length 1.6 -> 1.45): the block hands
  // filled the lower screen at pistol ADS and the forearm swung in as a big block in the reload clips. The support hand (offsetL, the
  // left arm) sits 0.7 units further toward the back of the hand than the firing hand (offset): under the handguard instead of around
  // it, so its top no longer pokes through the handguard as a wedge (hip) or rises beside the front sight (ADS).
  upperGirth: 1.12, foreGirth: 1.07,
  hand: { len: 1.45, girth: 0.92, offset: [0.15, -0.6, 0.45], offsetL: [0.15, 0.1, 0.4] },
};
// fallback shape: the four arm boxes (skin) + sleeve shells (long: upper + forearm down to the cuff; short: the top of the upper
// arm). Each variant sits at its own offset so no two faces are coplanar (z-fight check).
const nat = [], natElems = {};
let nseed = 7;
const nrnd = () => { nseed = (nseed * 16807) % 2147483647; return nseed / 2147483647; };
function nuv(w, h) {
  w = Math.max(0.25, Math.min(31.5, w)); h = Math.max(0.25, Math.min(31.5, h));
  const u = Math.floor(nrnd() * (32 - w) * 4) / 4, v = Math.floor(nrnd() * (32 - h) * 4) / 4;
  return [r3(u), r3(v), r3(u + w), r3(v + h)];
}
function nbox(name, from, to, tex, tint, variant, extra) {
  const dx = to[0] - from[0], dy = to[1] - from[1], dz = to[2] - from[2];
  const face = (w, h) => ({ texture: '#' + tex, uv: nuv(w, h) });
  natElems[name] = { tint, variant };
  return Object.assign({ name, from: from.map(r3), to: to.map(r3), faces: {
    north: face(dx, dy), east: face(dz, dy), south: face(dx, dy), west: face(dz, dy), up: face(dx, dz), down: face(dx, dz) } }, extra || {});
}
const shell = (s, d, y0, y1) => [[-d, y0, -d], [s[0] + d, y1, s[2] + d]];
for (const side of ['R', 'L']) {
  const U = SERAPH['UpperArm' + side], L = SERAPH['LowerArm' + side];
  const us = U.to.map((v, i) => v - U.from[i]), ls = L.to.map((v, i) => v - L.from[i]);
  const cuffY = NATIVE.handLen + 0.35;
  const lower = nbox('LowerArm' + side, L.from, L.to, 'skin', 'skin', 'all', { rotationOrigin: L.ro, children: [
    nbox('LowerArm' + side + '-sleeve', ...shell(ls, 0.03, cuffY, ls[1] + 0.03), 'sleeve', 'sleeve', 'long'),
    nbox('LowerArm' + side + '-cuff', ...shell(ls, 0.06, cuffY - 0.05, cuffY + 0.55), 'sleeve-cuff', 'cuff', 'long'),
  ] });
  nat.push(nbox('UpperArm' + side, U.from, U.to, 'skin', 'skin', 'all', { rotationOrigin: U.ro, children: [
    nbox('UpperArm' + side + '-sleeve', ...shell(us, 0.03, -0.03, us[1] + 0.03), 'sleeve', 'sleeve', 'long'),
    nbox('UpperArm' + side + '-short', ...shell(us, 0.04, us[1] * 0.45, us[1] + 0.04), 'sleeve', 'sleeve', 'short'),
    nbox('UpperArm' + side + '-shortcuff', ...shell(us, 0.07, us[1] * 0.45 - 0.05, us[1] * 0.45 + 0.5), 'sleeve-cuff', 'cuff', 'short'),
    lower,
  ] }));
}
const NATIVE_SHAPE = path.join(A, 'shapes/entity/fparms-native.json');
fs.writeFileSync(NATIVE_SHAPE, JSON.stringify({
  editor: { allAngles: false }, textureWidth: 32, textureHeight: 32,
  textures: Object.fromEntries(['skin', 'sleeve', 'sleeve-cuff'].map(k => [k, 'modernarsenal:entity/fparms/' + k])),
  elements: nat,
}, null, 1) + '\n');

// ------------------------------------------------------------------ write
const shape = {
  editor: { allAngles: false },
  textureWidth: 32, textureHeight: 32,
  textures: Object.fromEntries(['glove', 'glove-palm', 'knuckle', 'glove-pad', 'glove-cuff', 'sleeve', 'sleeve-cuff', 'skin', 'patch']
    .map(k => [k, 'modernarsenal:entity/fparms/' + k])),
  elements,
};
const rig = {
  _doc: 'Generated by tools/modelgen/gen-arms.js (do not edit). First-person arm rig: the shape is the RIGHT arm with every bone laid out apart; ' +
    'alias = drawn with the matrix of that bone (variant twins), layout = bone origin in the shape, joint = bone origin in the parent bone frame (fingers; the arm chain is placed by IK), len = segment length. ' +
    'Shape units (32 u = 1 m). Bone frame: X distal, Y dorsal, Z = X x Y (thumb on -Z). Elements: tint channel and outfit variant.',
  shape: 'modernarsenal:shapes/entity/fparms.json',
  upperLen: L_UPPER, foreLen: L_FORE,
  bones: bones.map(b => ({ name: b.name, parent: b.parent, layout: b.layout.map(r3), joint: b.joint && b.joint.map(r3), len: r3(b.len), alias: b.alias })),
  elements: rigElems,
  native: {
    _doc: 'v052-nativearms: the Native arm style (NativeArms.cs). arms = element names of the upper / lower arm in the player shape (seraph-faceless); ' +
      'handLen = hand piece at the distal end of the lower arm (seraph units), overlap = how far the hand piece reaches back into the forearm; ' +
      'capStep = v060-handflicker: the layers cut at the wrist get their cut caps this far apart (seraph units, ranked by cross section) so no two caps share a plane; ' +
      'upperGirth / foreGirth = cross-section scale (rig units per seraph unit; lengths come from upperLen / foreLen); hand.len / hand.girth = the block hand ' +
      '(rig units per seraph unit), hand.offset = where its box starts from the wrist (rig units, hand frame: X to the knuckles, Y back of the hand), hand.offsetL = the same for the support (left) hand. ' +
      'fallbackShape / fallbackElements: the tinted stand-in used when the player shape cannot be read (tint channel, variant long / short / all).',
    arms: { R: { upper: 'UpperArmR', lower: 'LowerArmR' }, L: { upper: 'UpperArmL', lower: 'LowerArmL' } },
    handLen: NATIVE.handLen, overlap: NATIVE.overlap, capStep: NATIVE.capStep, upperGirth: NATIVE.upperGirth, foreGirth: NATIVE.foreGirth,
    hand: NATIVE.hand,
    fallbackShape: 'modernarsenal:shapes/entity/fparms-native.json',
    fallbackElements: natElems,
  },
};
fs.mkdirSync(path.dirname(SHAPE), { recursive: true });
fs.writeFileSync(SHAPE, JSON.stringify(shape, null, 1) + '\n');
fs.writeFileSync(RIG, JSON.stringify(rig, null, 1) + '\n');

// ------------------------------------------------------------------ checks: per-bone connectivity (AABB touch, like conn.js)
const byBone = {};
for (const e of rigElems) (byBone[e.bone] = byBone[e.bone] || []).push(elements.find(q => q.name === e.name));
let bad = 0;
for (const [b, es] of Object.entries(byBone)) {
  for (const variant of ['sleeve', 'bare']) {
    const list = es.filter(e => { const v = rigElems.find(q => q.name === e.name).variant; return v === 'all' || v === variant; });
    const par = list.map((_, i) => i), find = i => par[i] === i ? i : (par[i] = find(par[i]));
    for (let i = 0; i < list.length; i++) for (let j = i + 1; j < list.length; j++) {
      let ok = true; for (let k = 0; k < 3; k++) if (list[i].from[k] > list[j].to[k] + 0.02 || list[j].from[k] > list[i].to[k] + 0.02) ok = false;
      if (ok) par[find(i)] = find(j);
    }
    const comps = new Set(list.map((_, i) => find(i))).size;
    if (comps > 1) { bad++; console.log('bone', b, variant, 'has', comps, 'components'); }
  }
}
console.log('wrote', path.relative(ROOT, SHAPE), elements.length, 'elements,', bones.length, 'bones;', path.relative(ROOT, RIG), bad ? '' : '(every bone connected)');
