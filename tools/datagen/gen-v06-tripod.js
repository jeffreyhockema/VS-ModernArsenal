#!/usr/bin/env node
'use strict';
// v06-tripod: the M192 Lightweight Ground Mount for the M249. Deterministic; run: node tools/datagen/gen-v06-tripod.js [--merge-lang]
// Writes:
//   shapes/block/tripod-m192.json          static block: three legs, head, T&E housing and levers, pintle post (authored facing north)
//   shapes/block/tripod-m192-cradle.json   the part that turns with the gun (pintle fork, T&E arm / adapter), drawn by TripodGunRenderer
//   blocktypes/tripod-m192.json            block (class MABlockTripod, entity MABETripod, variants side = where the gun points)
//   recipes/grid/tripod-m192.json          steel tier: 3 steel ingots (legs), a steel plate (head), a steel mechanism (T&E)
//   config/handbook/23-modernarsenal-tripod.json  handbook page 23
//   docs/lang-keys-v06-tripod.json         every string of the feature (merged into lang/en.json by merge-lang.js)
// Real numbers (sources in docs/reports/v06-tripod.md): M192 weight 5.2 kg (11.5 lb), height on level 25.9 cm, extended length
// 80.6 cm, traverse 900 mils, elevation + depression 510 mils (Valor Tactical data sheet "M192 with MWO kit"); M249 on the tripod
// 16 in (FM 3-22.68 Table 1-1). The C# side (src/Tripod/TripodGeometry.cs) repeats PINTLE_H and the gun pin point: keep in sync.
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..');
const AS = path.join(ROOT, 'ModernArsenal', 'assets', 'modernarsenal');
const DOCS = path.join(ROOT, 'docs');
const D = 'modernarsenal';
const R3 = (v) => Math.round(v * 1000) / 1000;
function w(rel, obj, tabs) {
  const p = path.join(AS, rel);
  fs.mkdirSync(path.dirname(p), { recursive: true });
  fs.writeFileSync(p, JSON.stringify(obj, null, tabs ? '\t' : 1) + '\n');
}

// ---------------------------------------------------------------- geometry (block units, 16 per block; north-authored: gun to -Z)
const U = 16;
const PINTLE_H = 0.40 * U;        // = TripodGeometry.PintleHeight: the gun's front pins (top of the cradle fork)
const HEAD_TOP = 0.259 * U;       // M192 height on level 25.9 cm
const HEAD = { x0: 6.9, x1: 9.1, z0: 6.9, z1: 9.1, y0: HEAD_TOP - 1.0, y1: HEAD_TOP };
const LEG_T = 0.95;               // leg tube ~5.9 cm (0.4 u read as wire; M192 legs are chunky tube sections with clamps)
// feet: front leg 0.45 m ahead, rear legs 0.35 m back and 0.29 m apart each side (extended length 80.6 cm)
const FEET = { front: [8, 0, 8 - 0.45 * U], rearL: [8 - 0.29 * U, 0, 8 + 0.34 * U], rearR: [8 + 0.29 * U, 0, 8 + 0.34 * U] };
const TEX = { metal: `${D}:item/gun/mat/parkerized`, dark: `${D}:item/gun/mat/black-paint`, rubber: `${D}:item/gun/mat/rubber-grip`, steel: `${D}:item/gun/mat/gunmetal` };
const TW = 32;                    // UV space (64 px textures: 2 px per unit)

let uvSeed = 0;
function faces(tex, d) {
  // UV rectangles the size of the face, offset per element so neighbouring parts do not repeat the same texels
  const off = (uvSeed++ * 5.3) % 20;
  const r = (wd, ht) => [R3(off), R3(off), R3(Math.min(TW, off + Math.max(0.05, wd))), R3(Math.min(TW, off + Math.max(0.05, ht)))];
  const t = '#' + tex;
  return {
    north: { texture: t, uv: r(d[0], d[1]) }, south: { texture: t, uv: r(d[0], d[1]) },
    east: { texture: t, uv: r(d[2], d[1]) }, west: { texture: t, uv: r(d[2], d[1]) },
    up: { texture: t, uv: r(d[0], d[2]) }, down: { texture: t, uv: r(d[0], d[2]) },
  };
}
function box(name, tex, from, to, extra) {
  const d = [to[0] - from[0], to[1] - from[1], to[2] - from[2]];
  return Object.assign({ name, from: from.map(R3), to: to.map(R3), faces: faces(tex, d) }, extra || {});
}
/** A straight tube from a to b: a zero-size pivot element turned about Y holding the tube turned about X (single-axis rotations). */
function tube(name, tex, a, b, t) {
  const dx = b[0] - a[0], dy = b[1] - a[1], dz = b[2] - a[2];
  const h = Math.hypot(dx, dz), L = Math.hypot(h, dy);
  const yaw = Math.atan2(dx, dz) * 180 / Math.PI;      // from +Z toward +X
  const pitch = Math.atan2(-dy, h) * 180 / Math.PI;    // + = going down
  const child = box(name, tex, [-t / 2, -t / 2, 0], [t / 2, t / 2, L], { rotationOrigin: [0, 0, 0], rotationX: R3(pitch) });
  return { name: name + '_pivot', from: a.map(R3), to: a.map(R3), rotationOrigin: a.map(R3), rotationY: R3(yaw), faces: {}, children: [child] };
}

// ---------------------------------------------------------------- static block shape
const els = [];
els.push(box('head', 'metal', [HEAD.x0, HEAD.y0, HEAD.z0], [HEAD.x1, HEAD.y1, HEAD.z1]));
els.push(box('pintle_post', 'steel', [7.55, HEAD.y1, 7.55], [8.45, PINTLE_H - 1.3, 8.45]));
els.push(box('te_housing', 'dark', [7.25, HEAD.y0 + 0.1, HEAD.z1], [8.75, HEAD.y1 - 0.15, HEAD.z1 + 1.4]));
els.push(box('te_lever_l', 'dark', [7.0, HEAD.y0 + 0.35, HEAD.z1 + 1.4], [7.35, HEAD.y0 + 0.7, HEAD.z1 + 3.0]));
els.push(box('te_lever_r', 'dark', [8.65, HEAD.y0 + 0.35, HEAD.z1 + 1.4], [9.0, HEAD.y0 + 0.7, HEAD.z1 + 3.0]));
els.push(box('limit_stop', 'steel', [8.9, HEAD.y0 + 0.2, 7.4], [9.5, HEAD.y1 - 0.2, 8.6]));
const hub = (z) => [8, HEAD.y0 + 0.5, z];
const lerp = (a, b, k) => a.map((v, i) => v + (b[i] - v) * k);
/** One leg: a steel lower tube, a dark painted upper section, a clamp collar and a rubber foot with a wider pad. */
function leg(id, top, foot) {
  const bot = [foot[0], 0.45, foot[2]];
  els.push(tube('leg_' + id, 'steel', lerp(top, bot, 0.3), bot, LEG_T * 0.9));
  els.push(tube('leg_' + id + '_up', 'metal', top, lerp(top, bot, 0.42), LEG_T * 1.15));
  els.push(tube('leg_' + id + '_clamp', 'dark', lerp(top, bot, 0.36), lerp(top, bot, 0.46), LEG_T * 1.45));
  els.push(box('foot_' + id, 'rubber', [foot[0] - 0.85, 0, foot[2] - 0.85], [foot[0] + 0.85, 0.5, foot[2] + 0.85]));
  els.push(box('footcap_' + id, 'dark', [foot[0] - 0.55, 0.5, foot[2] - 0.55], [foot[0] + 0.55, 0.7, foot[2] + 0.55]));
}
leg('front', hub(HEAD.z0 + 0.3), FEET.front);
leg('rear_l', [7.4, HEAD.y0 + 0.5, HEAD.z1 - 0.3], FEET.rearL);
leg('rear_r', [8.6, HEAD.y0 + 0.5, HEAD.z1 - 0.3], FEET.rearR);
// hub block where the legs meet the head
els.push(box('leg_hub', 'dark', [6.6, HEAD.y0 - 0.15, HEAD.z0 - 0.2], [9.4, HEAD.y0 + 0.75, HEAD.z1 + 0.2]));
const shape = { editor: { allAngles: true }, textureWidth: TW, textureHeight: TW, textures: Object.assign({}, TEX, { particle: TEX.metal }), elements: els };
w('shapes/block/tripod-m192.json', shape);

// ---------------------------------------------------------------- cradle (turns and pitches with the gun about (8, PINTLE_H, 8))
// gun at true size: its width 6.72..9.28 shape units = 1.28 block units, centred on x = 8. Rear (T&E) hole 0.383 blocks behind the pins.
const P = PINTLE_H, REAR_Z = 8 + (25.0 - 12.75) / 32 * U, REAR_Y = P - (5.75 - 4.4) / 32 * U;
const cradle = [
  box('bushing', 'steel', [7.6, P - 1.3, 7.6], [8.4, P - 0.75, 8.4]),
  box('fork_base', 'metal', [7.15, P - 0.75, 7.45], [8.85, P - 0.5, 8.55]),
  box('fork_l', 'metal', [7.15, P - 0.5, 7.45], [7.33, P + 0.35, 8.55]),
  box('fork_r', 'metal', [8.67, P - 0.5, 7.45], [8.85, P + 0.35, 8.55]),
  box('te_arm', 'dark', [7.75, P - 0.75, 8.55], [8.25, P - 0.45, REAR_Z + 0.3]),
  box('te_adapter', 'steel', [7.8, REAR_Y - 0.06, REAR_Z - 0.3], [8.2, P - 0.4, REAR_Z + 0.2]),
  box('te_pin', 'steel', [7.25, REAR_Y - 0.1, REAR_Z - 0.12], [8.75, REAR_Y + 0.12, REAR_Z + 0.12]),
];
w('shapes/block/tripod-m192-cradle.json', { editor: { allAngles: false }, textureWidth: TW, textureHeight: TW, textures: Object.assign({}, TEX, { particle: TEX.metal }), elements: cradle });

// ---------------------------------------------------------------- block
const ROT = { north: 0, east: 270, south: 180, west: 90 };   // vanilla chest convention (north-authored shape)
w('blocktypes/tripod-m192.json', {
  code: 'tripod-m192',
  class: 'MABlockTripod',
  entityClass: 'MABETripod',
  variantgroups: [{ code: 'side', states: ['north', 'east', 'south', 'west'] }],
  shapeByType: Object.fromEntries(Object.entries(ROT).map(([s, r]) => [`*-${s}`, { base: `${D}:block/tripod-m192`, rotateY: r }])),
  textures: Object.fromEntries(Object.entries(TEX).map(([k, v]) => [k, { base: v }])),
  attributes: {
    handbook: { groupBy: ['tripod-m192-*'] },
    // gun ids that fit the pintle (MABETripod.Fits)
    mountableGuns: ['m249'],
  },
  creativeinventory: { general: ['*-north'], [D]: ['*-north'] },
  blockmaterial: 'Metal',
  resistance: 2.5,
  lightAbsorption: 0,
  faceCullMode: 'NeverCull',
  sidesolid: { all: false },
  sideopaque: { all: false },
  emitSideAo: { all: false },
  replaceable: 90,
  // low and easy to step over (the rear legs are where the gunner kneels): selection covers the tripod, collision only the head
  collisionbox: { x1: 0.36, y1: 0, z1: 0.36, x2: 0.64, y2: 0.3, z2: 0.64 },
  selectionbox: { x1: 0.1, y1: 0, z1: 0.0, x2: 0.9, y2: 0.45, z2: 0.95 },
  drops: [{ type: 'block', code: `${D}:tripod-m192-north`, quantity: { avg: 1 } }],
  sounds: { place: 'game:block/heavymetal-hit', break: 'game:block/heavymetal-hit', hit: 'game:block/heavymetal-hit', walk: 'game:walk/stone' },
  rainPermeable: true,
  materialDensity: 3000,
  maxstacksize: 1,
  guiTransform: { rotation: { x: -22, y: -135, z: 0 }, origin: { x: 0.5, y: 0.25, z: 0.5 }, scale: 1.7 },
  groundTransform: { origin: { x: 0.5, y: 0, z: 0.5 }, scale: 2.2 },
  tpHandTransform: { translation: { x: -1.0, y: -0.6, z: -0.6 }, rotation: { x: 0, y: 0, z: -10 }, scale: 0.7 },
  fpHandTransform: { translation: { x: 0, y: 0.1, z: 0.4 }, rotation: { x: 0, y: -45, z: 0 }, scale: 1.4 },
});

w('recipes/grid/tripod-m192.json', {
  ingredientPattern: '_M_,IPI,_I_',
  ingredients: {
    M: { type: 'item', code: `${D}:gunpart-mechanism-steel` },
    P: { type: 'item', code: 'game:metalplate-steel' },
    I: { type: 'item', code: 'game:ingot-steel' },
  },
  width: 3,
  height: 3,
  output: { type: 'block', code: `${D}:tripod-m192-north`, quantity: 1 },
}, true);

// ---------------------------------------------------------------- handbook + lang
const item = (code, label) => `<a href="handbook://block-${D}:${code}">${label}</a>`;
const gun = (code, label) => `<a href="handbook://item-${D}:${code}">${label}</a>`;
const H = (t) => `<strong>${t}</strong><br>`;
const HB =
  H('The tripod') +
  `The ${item('tripod-m192-north', 'M192 Tripod')} is the US Army's lightweight ground mount for the ${gun('gun-m249', 'M249')} (and the M240): three steel legs, a pintle that takes the gun's front mounting pins and a traversing and elevating (T&amp;E) mechanism pinned to the hole above the trigger guard. It weighs 5.2 kg. Craft it from three steel ingots, a steel plate and a steel firing mechanism. Place it on solid ground; the front leg points the way you look.<br><br>` +
  H('Mounting the gun') +
  `Right-click the tripod with an M249 in your hand: the gun goes onto the pintle with everything on it (the rounds in the box, attachments, finish, wear). Sneak and right-click with an empty hand to take the gun back; sneak and right-click the empty tripod to fold it up. Breaking the tripod drops both.<br><br>` +
  H('Manning it') +
  `Right-click a tripod with a gun on it to man it. You stand behind the gun and turn it with the mouse, but only as far as the real mount allows: 25 degrees left and right of the front leg (900 mils of traverse) and from 11 degrees down to 17 degrees up (510 mils). Left click fires, right click aims, the fire mode is the gun's own, and <hk>modernarsenal-reload</hk> reloads it from the ammunition you carry. The mount takes the recoil: on the tripod the gun spreads about a third as much as from the shoulder and climbs far less. Sneak or press a movement key to let go. Only one gunner at a time.<br><br>` +
  H('Where to set it up') +
  `<strong>Fighting position</strong>: put the tripod on a wall, sandbag line or step one block high, with room behind and below it. You stand behind it at the lower level with the gun at your shoulder, as in a dug-in machine gun position.<br>` +
  `<strong>On the ground</strong>: on your own floor you sit behind the tripod. Real gunners lie prone behind the M192; the game has no prone pose, so the seated position stands in for it.<br>` +
  `The tripod needs one free block behind it for the gunner. It is a heavy, fixed weapon: you cannot move while you man it, and anybody who reaches the gun can take it off when nobody mans it, so guard it.<br>`;

w('config/handbook/23-modernarsenal-tripod.json', { pageCode: 'modernarsenal-tripod', title: `${D}:handbook-tripod-title`, text: `${D}:handbook-tripod-text` }, true);

const lang = {
  'handbook-tripod-title': 'Modern Arsenal 23: Tripod-mounted machine gun',
  'handbook-tripod-text': HB,
  'tripod-help-mount': 'Mount the M249 on the tripod',
  'tripod-help-man': 'Man the gun (sneak or move to let go)',
  'tripod-help-take': 'Take the gun off / fold the tripod (empty hand)',
  'tripod-err-busy': 'Someone is manning this gun.',
  'tripod-err-noroom': 'There is no room for a gunner behind the tripod.',
  'tripod-err-wronggun': 'Only the M249 fits the pintle of this tripod.',
  'tripod-err-disabled': 'Tripods are switched off on this server.',
  'tripod-info-empty': 'No gun mounted. Right-click with an M249 to mount it.',
  'tripod-info-gun': 'Mounted: {0} ({1} rounds)',
  'tripod-info-manned': 'Manned by {0}',
  'tripod-manned-hint': 'Manning the gun: left click fires, right click aims, sneak or move to let go.',
};
for (const s of Object.keys(ROT)) {
  lang[`block-tripod-m192-${s}`] = 'M192 Tripod';
  lang[`blockdesc-tripod-m192-${s}`] = 'Lightweight ground mount for the M249. Right-click with the gun to mount it, then right-click to man it: 25 degrees of traverse each way, 17 up and 11 down, a fraction of the recoil and spread.';
}
fs.writeFileSync(path.join(DOCS, 'lang-keys-v06-tripod.json'), JSON.stringify(lang, null, 2) + '\n');
console.log('v06-tripod: tripod block (' + els.length + ' + ' + cradle.length + ' cradle elements), recipe, handbook page 23, ' + Object.keys(lang).length + ' lang keys');

if (process.argv.includes('--merge-lang')) {
  require('child_process').execFileSync(process.execPath, [path.join(__dirname, 'merge-lang.js')], { stdio: 'inherit' });
}
