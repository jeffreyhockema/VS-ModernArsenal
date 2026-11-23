// v06g-mech: first-person clips and clip-role wiring of the 1915+ gun pack actions (lever, break-open, revolver, en-bloc, Model 70
// top-loading bolt), written into ModernArsenal/assets/modernarsenal/config/viewmodel.json in the file's own layout.
//   node tools/shapepreview/v06g-mech-clips.js            -> rewrites the clips below (by name) and the owned keys of the 6 guns
//   node tools/shapepreview/v06g-mech-clips.js --check    -> exit 1 when viewmodel.json is not up to date
//   node tools/shapepreview/v06g-mech-clips.js --sheet    -> offline preview sheets (tools/shapepreview/out/v06g-mech/*.png, emulator)
// Owned per gun: parts, parents, pivots, clips, sounds, shellPose, emptyLock, emptyHide. NOT touched: sight, hip, sprint, anchors
// (the poses / anchors belong to derive-anchors.js and the pose pass). Times are normalized (0..1) and scaled to the real duration:
// lever cycle = cycleTime, inserts = reloadTime per round, open / eject / close = Shared/GunActions.cs ReloadStages, en-bloc = reloadTime.
// Part tracks: pos in shape units, rot in degrees about the part pivot ([x roll about the bore, y yaw, z pitch]); gun tracks: gun-local
// blocks / degrees [roll, yaw, pitch] about the grip pivot. See docs/reports/viewmodel.md and docs/reports/v06g-mech.md.
'use strict';
const fs = require('fs'), path = require('path');
const ROOT = path.join(__dirname, '..', '..');
const FILE = path.join(ROOT, 'ModernArsenal/assets/modernarsenal/config/viewmodel.json');

const Z = [0, 0, 0];
const k = (t, o = {}) => Object.assign({ t }, o);

// ------------------------------------------------------------------ lever (Marlin 39A / 336): lever down 50 deg about the pin, bolt back, case out, lever up
function leverCycle(boltX) {
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.3, { pos: [-0.006, -0.012, 0.004], rot: [-4, 2, -4], ease: 'out' }), k(0.6, { pos: [0.004, -0.004, 0], rot: [-2, 1, -1.5] }), k(1, { pos: Z, rot: Z })],
    parts: {
      lever: [k(0, { rot: Z }), k(0.06, { rot: Z }), k(0.38, { rot: [0, 0, 50], ease: 'out' }), k(0.46, { rot: [0, 0, 50] }), k(0.82, { rot: Z, ease: 'in' })],
      action: [k(0, { pos: Z }), k(0.1, { pos: Z }), k(0.38, { pos: [boltX, 0, 0], ease: 'out' }), k(0.46, { pos: [boltX, 0, 0] }), k(0.8, { pos: Z, ease: 'in' })],
    },
    events: [k(0.08, { sound: 'lever-open' }), k(0.6, { sound: 'lever-close' })],
    hands: { R: [k(0, { at: 'rest' }), k(0.06, { at: 'rest' }), k(0.38, { at: 'rest', off: [1.2, -0.9, 0], ease: 'out' }), k(0.46, { at: 'rest', off: [1.2, -0.9, 0] }), k(0.82, { at: 'rest', ease: 'in' })] },
  };
}

// one round into the tube: from <from> (shape units, relative to the round's rest spot) to the port, pressed in along +x
function tubeInsert(from, port) {
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.4, { pos: [0, 0.006, 0.004], rot: [2, 0, 1] }), k(0.58, { pos: [0.006, -0.012, 0], rot: [-3, 0, -2], ease: 'out' }), k(1, { pos: Z, rot: Z })],
    parts: { shell: [k(0, { hide: true, pos: from }), k(0.1, { hide: false, pos: from }), k(0.38, { pos: port, ease: 'out' }), k(0.56, { pos: Z, ease: 'in' })] },
    events: [k(0.55, { sound: 'round-insert' })],
    hands: { L: [k(0, { at: 'shell', pose: 'pinch' }), k(0.38, { at: 'shell', ease: 'out' }), k(0.56, { at: 'shell', ease: 'in' }), k(0.64, { at: 'shell', off: [0.8, 0, 0] }), k(0.8, { at: 'shell', off: [0.5, -3, 1], pose: 'open' }), k(1, { at: 'shell', off: from, pose: 'pinch' })] },
  };
}

// ------------------------------------------------------------------ break-open (Winchester 21), adapted from m79-reload
const W21_OPEN = { pos: [0.05, 0.03, -0.1], rot: [-10, 30, 15] };   // gun turned in, muzzle up a little: the open breech faces the camera
const W21_BARRELS = -35, W21_LEVER = 70;
const breakOpen = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.2, { pos: [-0.012, 0.01, -0.02], rot: [-6, 7, -2], ease: 'out' }), k(0.75, { pos: W21_OPEN.pos, rot: W21_OPEN.rot, ease: 'inout' }),
    k(0.85, { pos: [0.05, 0.024, -0.1], rot: [-10, 30, 13] }), k(1, W21_OPEN)],
  parts: {
    topLever: [k(0, { rot: Z }), k(0.05, { rot: Z }), k(0.25, { rot: [0, W21_LEVER, 0], ease: 'out' }), k(1, { rot: [0, W21_LEVER, 0] })],
    barrels: [k(0, { rot: Z }), k(0.25, { rot: Z }), k(0.75, { rot: [0, 0, W21_BARRELS], ease: 'in' }), k(0.86, { rot: [0, 0, W21_BARRELS + 4], ease: 'out' }), k(1, { rot: [0, 0, W21_BARRELS] })],
  },
  events: [k(0.1, { sound: 'break-open' }), k(0.82, { sound: 'hull-eject' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.06, { at: 'rest', off: [2.6, 1.5, -0.6], pose: 'grip' }), k(0.3, { at: 'rest', off: [2.6, 1.6, -0.9] }), k(0.5, { at: 'rest', pose: 'trigger' })] },
};
function breakInsert(dz) {   // dz: 0 = right barrel (part shell), -0.94 = left barrel (shell2; the hand follows the right shell's anchor + offset)
  const part = dz === 0 ? 'shell' : 'shell2';
  const from = [-3.5, -2.5, -3], mouth = [-2.6, 0.3, 0];
  const off = (p) => [p[0], p[1], p[2] + dz];
  // right: the anchor rides on the moving shell itself; left: the right shell's anchor (at rest) plus the left shell's path
  const H = (follow, away, extra) => Object.assign({ at: 'shell' }, dz === 0 ? (away ? { off: away } : {}) : { off: off(away || follow) }, extra || {});
  return {
    gun: [k(0, W21_OPEN), k(0.45, { pos: [0.05, 0.034, -0.1], rot: [-9, 30, 16] }), k(0.62, { pos: [0.05, 0.026, -0.1], rot: [-11, 30, 14], ease: 'out' }), k(1, W21_OPEN)],
    parts: {
      topLever: [k(0, { rot: [0, W21_LEVER, 0] })],
      barrels: [k(0, { rot: [0, 0, W21_BARRELS] })],
      [part]: [k(0, { hide: true, pos: from }), k(0.1, { hide: false, pos: from }), k(0.4, { pos: mouth, ease: 'out' }), k(0.6, { pos: Z, ease: 'in' })],
    },
    events: [k(0.6, { sound: 'round-insert' })],
    hands: { L: [k(0, H(from, null, { pose: 'pinch' })), k(0.4, H(mouth, null, { ease: 'out' })), k(0.6, H(Z, null, { ease: 'in' })), k(0.72, H(null, [1, -1, -1])), k(1, H(null, [-2, -6, -3], { pose: 'open' }))] },
  };
}
const breakClose = {
  gun: [k(0, W21_OPEN), k(0.4, { pos: [0.05, 0.04, -0.1], rot: [-8, 30, 19], ease: 'in' }), k(0.48, { pos: [0.06, 0.032, -0.1], rot: [-10, 30, 14], ease: 'out' }), k(1, { pos: Z, rot: Z, ease: 'inout' })],
  parts: {
    topLever: [k(0, { rot: [0, W21_LEVER, 0] }), k(0.4, { rot: [0, W21_LEVER, 0] }), k(0.44, { rot: Z, ease: 'snap' })],
    barrels: [k(0, { rot: [0, 0, W21_BARRELS] }), k(0.42, { rot: Z, ease: 'in' })],
  },
  events: [k(0.42, { sound: 'break-close' })],
  hands: { L: [k(0, { at: 'rest' }), k(1, { at: 'rest' })] },
};

// ------------------------------------------------------------------ revolver (S&W .357): crane swings out to the left, ejector rod, rounds from behind
const SW_OPEN = { pos: [-0.03, 0.06, -0.08], rot: [-55, 18, 15] };   // rolled left, muzzle up: the cylinder comes into view
const SW_UP = { pos: [-0.02, 0.08, -0.08], rot: [-40, 15, 60] };     // muzzle up: the cases fall out
const SW_LOAD = { pos: [-0.04, 0.08, -0.1], rot: [-65, 25, 8] };  // muzzle down for loading
const CRANE = [-90, 0, 0];
const revOpen = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.3, { pos: [-0.01, 0.012, -0.02], rot: [-10, 5, 6], ease: 'out' }), k(1, SW_OPEN)],
  parts: { hammer: [k(0, { rot: Z })], crane: [k(0, { rot: Z }), k(0.2, { rot: Z }), k(0.8, { rot: CRANE, ease: 'out' }), k(1, { rot: CRANE })] },
  events: [k(0.15, { sound: 'revolver-open' })],
  hands: { L: [k(0, { at: 'rest' }), k(0.15, { at: 'rest', off: [2.4, 1.2, -0.6], pose: 'grip' }), k(0.8, { at: 'rest', off: [3.6, 2.2, -2.2] }), k(1, { at: 'rest', off: [3.2, 1.6, -1.6] })] },
};
const revEject = {
  gun: [k(0, SW_OPEN), k(0.3, Object.assign({ ease: 'out' }, SW_UP)), k(0.62, SW_UP), k(1, Object.assign({ ease: 'inout' }, SW_LOAD))],
  parts: {
    crane: [k(0, { rot: CRANE })],
    ejector: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.45, { pos: [-1.3, 0, 0], ease: 'out' }), k(0.55, { pos: [-1.3, 0, 0] }), k(0.68, { pos: Z, ease: 'in' })],
  },
  events: [k(0.3, { sound: 'revolver-eject' })],
  hands: { L: [k(0, { at: 'rest', off: [3.2, 1.6, -1.6] }), k(0.3, { at: 'rest', off: [5.8, 2.6, -1.4], pose: 'open' }), k(0.45, { at: 'rest', off: [4.6, 2.6, -1.4], ease: 'out' }), k(0.68, { at: 'rest', off: [5.8, 2.6, -1.4] }), k(1, { at: 'rest', off: [1.2, 1.2, -2.8], pose: 'pinch' })] },
};
const revInsert = {
  gun: [k(0, SW_LOAD), k(0.5, { pos: [-0.04, 0.084, -0.1], rot: [-64, 25, 9] }), k(0.62, { pos: [-0.04, 0.076, -0.1], rot: [-66, 25, 7], ease: 'out' }), k(1, SW_LOAD)],
  parts: {
    crane: [k(0, { rot: CRANE })],
    shell: [k(0, { hide: true, pos: [-4, 1.5, 0] }), k(0.1, { hide: false, pos: [-4, 1.5, 0] }), k(0.42, { pos: [-1.6, 0.1, 0], ease: 'out' }), k(0.6, { pos: Z, ease: 'in' })],
  },
  events: [k(0.6, { sound: 'round-insert' })],
  hands: { L: [k(0, { at: 'rest', off: [0.4, 0.6, -3.2], pose: 'pinch' }), k(0.42, { at: 'rest', off: [1.4, 1.6, -2.6], ease: 'out' }), k(0.6, { at: 'rest', off: [2.4, 1.8, -2.4], ease: 'in' }),
    k(0.72, { at: 'rest', off: [1.6, 1.2, -2.8], pose: 'open' }), k(1, { at: 'rest', off: [0.4, 0.6, -3.2], pose: 'pinch' })] },
};
const revClose = {
  gun: [k(0, SW_LOAD), k(0.45, { pos: [-0.03, 0.06, -0.07], rot: [-50, 18, 12], ease: 'inout' }), k(0.55, { pos: [-0.03, 0.052, -0.07], rot: [-52, 18, 9], ease: 'out' }), k(1, { pos: Z, rot: Z })],
  parts: { crane: [k(0, { rot: CRANE }), k(0.12, { rot: CRANE }), k(0.5, { rot: Z, ease: 'in' })] },
  events: [k(0.48, { sound: 'revolver-close' })],
  hands: { L: [k(0, { at: 'rest', off: [0.4, 0.6, -3.2], pose: 'open' }), k(0.3, { at: 'rest', off: [3, 2.2, -2.4], pose: 'grip' }), k(0.5, { at: 'rest', off: [2.4, 1.2, -0.6] }), k(0.85, { at: 'rest' })] },
};
// double action: the hammer falls at the shot, the cylinder indexes (90 deg: the 3-slab cylinder looks the same, so the clip end does not jump)
const revShot = {
  gun: [k(0, { pos: Z, rot: Z })],
  parts: { hammer: [k(0, { rot: [0, 0, 35] }), k(0.1, { rot: Z, ease: 'in' })], cylinder: [k(0, { rot: Z }), k(0.12, { rot: Z }), k(0.6, { rot: [90, 0, 0], ease: 'inout' }), k(1, { rot: [90, 0, 0] })] },
};

// ------------------------------------------------------------------ Model 70 (bolt: handle up 90 deg from its 32 deg droop, then back 3.4 u)
const M70_PORT = { pos: [0.06, 0.05, -0.06], rot: [8, 10, 8] };
const M70_LIFT = -90, M70_BACK = -3.4, M70_KNOB = [0, 2.94, -0.66];   // knob offset with the handle lifted (from the pivot / knob geometry)
const m70Cycle = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.2, { pos: [0.01, 0, -0.03], rot: [6, 4, 3], ease: 'out' }), k(0.3, { pos: [0.02, -0.01, -0.07], rot: [6, 5, 3] }), k(0.62, { pos: [0.02, -0.01, -0.07], rot: [6, 5, 3] }),
    k(0.72, { pos: [0.01, 0, -0.03], rot: [6, 4, 3] }), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.16, { rot: Z }), k(0.28, { rot: [M70_LIFT, 0, 0], ease: 'out' }), k(0.62, { rot: [M70_LIFT, 0, 0] }), k(0.74, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: Z }), k(0.29, { pos: Z }), k(0.42, { pos: [M70_BACK, 0, 0], ease: 'out' }), k(0.48, { pos: [M70_BACK, 0, 0] }), k(0.6, { pos: Z, ease: 'in' })],
  },
  events: [k(0.25, { sound: 'bolt-open' }), k(0.66, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.14, { at: 'bolt', pose: 'pinch' }), k(0.28, { at: 'bolt', off: M70_KNOB, ease: 'out' }), k(0.62, { at: 'bolt', off: M70_KNOB }), k(0.74, { at: 'bolt', ease: 'in' }), k(0.88, { at: 'rest', pose: 'trigger' })] },
};
const m70Open = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.4, Object.assign({ ease: 'out' }, M70_PORT)), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.12, { rot: Z }), k(0.42, { rot: [M70_LIFT, 0, 0], ease: 'out' }), k(1, { rot: [M70_LIFT, 0, 0] })],
    action: [k(0, { pos: Z }), k(0.44, { pos: Z }), k(0.75, { pos: [M70_BACK, 0, 0], ease: 'out' }), k(1, { pos: [M70_BACK, 0, 0] })],
  },
  events: [k(0.3, { sound: 'bolt-open' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.12, { at: 'bolt', pose: 'pinch' }), k(0.42, { at: 'bolt', off: M70_KNOB, ease: 'out' }), k(0.75, { at: 'bolt', off: M70_KNOB }), k(1, { at: 'rest', pose: 'triggerOff' })],
    L: [k(0, { at: 'rest' }), k(0.7, { at: 'rest' }), k(1, { at: 'port', off: [0, 1, 0], pose: 'pinch' })] },
};
const m70Insert = {
  gun: [k(0, M70_PORT), k(0.5, { pos: [0.06, 0.035, -0.06], rot: [8, 10, 7], ease: 'out' }), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: [M70_LIFT, 0, 0] })],
    action: [k(0, { pos: [M70_BACK, 0, 0] })],
    shell: [k(0, { hide: true, pos: [0, 3.5, 0] }), k(0.12, { hide: false, pos: [0, 3.5, 0] }), k(0.4, { pos: [0, 1.4, 0], ease: 'out' }), k(0.58, { pos: Z, ease: 'in' })],
  },
  events: [k(0.56, { sound: 'round-insert' })],
  hands: { R: [k(0, { at: 'rest', pose: 'triggerOff' })], L: [k(0, { at: 'port', off: [0, 1, 0], pose: 'pinch' }), k(0.4, { at: 'port', ease: 'out' }), k(0.58, { at: 'port', off: [0, -1.2, 0], ease: 'in' }), k(0.72, { at: 'port', off: [0, 0.4, 0] }), k(1, { at: 'port', off: [0, 1, 0] })] },
};
const m70Close = {
  gun: [k(0, M70_PORT), k(0.6, M70_PORT), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: [M70_LIFT, 0, 0] }), k(0.45, { rot: [M70_LIFT, 0, 0] }), k(0.62, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: [M70_BACK, 0, 0] }), k(0.15, { pos: [M70_BACK, 0, 0] }), k(0.42, { pos: Z, ease: 'in' })],
  },
  events: [k(0.5, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'rest', pose: 'triggerOff' }), k(0.15, { at: 'bolt', off: M70_KNOB, pose: 'pinch' }), k(0.45, { at: 'bolt', off: M70_KNOB }), k(0.62, { at: 'bolt', ease: 'in' }), k(0.85, { at: 'rest', pose: 'trigger' })],
    L: [k(0, { at: 'port', off: [0, 1, 0], pose: 'pinch' }), k(0.3, { at: 'rest' })] },
};

// ------------------------------------------------------------------ en-bloc (M1 Garand): op rod 3.3 back when empty, the clip pings out / is thumbed in
const G_BACK = [-3.3, 0, 0];
const RTHUMB = [-90, 0, 0];   // extra hand rotation while thumbing the clip down (about the hand axes of the chargeR anchor)
const G_TILT = { pos: [0.01, 0.03, -0.05], rot: [-12, 6, 5] };
const enblocPing = {
  gun: [k(0, { pos: Z, rot: Z })],
  parts: {
    action: [k(0, { pos: Z }), k(0.06, { pos: G_BACK, ease: 'out' }), k(1, { pos: G_BACK })],
    clipRounds: [k(0, { hide: true })],
    clip: [k(0, { pos: Z, hide: false }), k(0.06, { pos: [0, 0.6, 0] }), k(0.3, { pos: [-1, 9, 3], rot: [0, 0, 45], ease: 'out' }), k(0.55, { pos: [-2.5, 15, 7], rot: [20, 0, 140] }), k(0.56, { hide: true })],
  },
  events: [k(0.04, { sound: 'enbloc-ping' })],
};
// the insert half (t 0..1): clip from above-right into the well, thumb pressed, op rod slams home ~0.5 s after the push (the enbloc-insert recording)
function enblocInsertKeys(map) {
  const m = (t) => +(map(t)).toFixed(3);
  return {
    gun: [k(m(0), { pos: Z, rot: Z }), k(m(0.18), Object.assign({ ease: 'out' }, G_TILT)), k(m(0.55), G_TILT), k(m(0.6), { pos: [0.01, 0.022, -0.05], rot: [-12, 6, 4], ease: 'out' }),
      k(m(0.78), G_TILT), k(m(0.82), { pos: [0.004, 0.034, -0.05], rot: [-11, 6, 7], ease: 'out' }), k(m(1), { pos: Z, rot: Z })],
    action: [k(m(0), { pos: G_BACK }), k(m(0.74), { pos: G_BACK }), k(m(0.79), { pos: Z, ease: 'in' })],
    clip: [k(m(0), { hide: true, pos: [1, 4, 3] }), k(m(0.12), { hide: false, pos: [1, 4, 3] }), k(m(0.42), { pos: [0, 1.6, 0], ease: 'out' }), k(m(0.56), { pos: Z, ease: 'in' })],
    clipRounds: [k(m(0), { hide: false })],
    hands: [k(m(0), { at: 'rest' }), k(m(0.1), { at: 'chargeR', off: [1.15, 5, 2.1], rot: RTHUMB, pose: 'pinch' }), k(m(0.42), { at: 'chargeR', off: [0.15, 2.6, -0.9], rot: RTHUMB, ease: 'out' }),
      k(m(0.56), { at: 'chargeR', off: [0.15, 1, -0.9], rot: RTHUMB, ease: 'in' }), k(m(0.66), { at: 'chargeR', pose: 'hook' }), k(m(0.76), { at: 'chargeR' }), k(m(0.8), { at: 'chargeR', off: [0.4, -0.6, 0.8], pose: 'open', ease: 'out' }), k(m(0.95), { at: 'rest', pose: 'trigger' })],
    events: [k(m(0.5), { sound: 'enbloc-insert' })],
  };
}
function enblocReload() {
  const e = enblocInsertKeys((t) => t);
  return { gun: e.gun, parts: { action: e.action, clip: e.clip, clipRounds: e.clipRounds }, events: e.events, hands: { R: e.hands } };
}
// partial clip: op rod pulled back by hand, the clip and its rounds pop out (ping), then the insert half (scaled into 0.24..1)
function enblocEjectReload() {
  const s = 0.24, e = enblocInsertKeys((t) => s + t * (1 - s));
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.1, Object.assign({ ease: 'out' }, G_TILT))].concat(e.gun.slice(1)),
    parts: {
      action: [k(0, { pos: Z }), k(0.06, { pos: Z }), k(0.12, { pos: G_BACK, ease: 'out' })].concat(e.action.slice(1)),
      clip: [k(0, { pos: Z, hide: false }), k(0.12, { pos: Z }), k(0.18, { pos: [-0.5, 7, 2.5], rot: [0, 0, 40], ease: 'out' }), k(0.235, { pos: [-1.5, 13, 6], rot: [15, 0, 110], hide: false }), k(0.24, { hide: true, pos: [1, 4, 3], rot: Z })].concat(e.clip.slice(2)),
      clipRounds: [k(0, { hide: false })],
    },
    events: [k(0.12, { sound: 'enbloc-ping' })].concat(e.events),
    hands: { R: [k(0, { at: 'rest' }), k(0.05, { at: 'chargeR', pose: 'hook' }), k(0.12, { at: 'chargeR' }), k(0.2, { at: 'chargeR', off: [1.15, 5, 2.1], rot: RTHUMB, pose: 'pinch' })].concat(e.hands.slice(2)) },
  };
}

// staged reloads: the open / eject / insert clips hold their last frame (the action stays open between stages) and the next stage
// chains on without a cross-fade (ViewModelAnimator: VmClip.Hold / Chain)
const HOLD = { hold: true }, CHAIN = { chain: true }, HOLDCHAIN = { hold: true, chain: true };
const CLIPS = {
  'lever-cycle-39a': leverCycle(-1.6),
  'lever-cycle-336': leverCycle(-2.9),
  'tube-insert-front': tubeInsert([0.5, 3, 2.5], [0.6, 0.7, 0]),     // Marlin 39A: dropped into the port at the front of the tube
  'tube-insert-gate': tubeInsert([-1.4, -1, 3], [-1.3, -0.1, 0.3]),  // Marlin 336: pushed nose first through the loading gate (right side)
  'break-open': Object.assign(breakOpen, HOLD),
  'break-insert-r': Object.assign(breakInsert(0), HOLDCHAIN),
  'break-insert-l': Object.assign(breakInsert(-0.94), HOLDCHAIN),
  'break-close': Object.assign(breakClose, CHAIN),
  'revolver-open': Object.assign(revOpen, HOLD),
  'revolver-eject': Object.assign(revEject, HOLDCHAIN),
  'revolver-insert': Object.assign(revInsert, HOLDCHAIN),
  'revolver-close': Object.assign(revClose, CHAIN),
  'revolver-shot': revShot,
  'm70-bolt-cycle': m70Cycle,
  'm70-bolt-open': Object.assign(m70Open, HOLD),
  'm70-round-insert': Object.assign(m70Insert, HOLDCHAIN),
  'm70-bolt-close': Object.assign(m70Close, CHAIN),
  'enbloc-ping': enblocPing,
  'enbloc-reload': enblocReload(),
  'enbloc-eject-reload': enblocEjectReload(),
};

// ------------------------------------------------------------------ per-gun wiring (only these keys; anchors / poses / sight are left alone)
const NOMAG = { reloadEmpty: null, reloadTactical: null };
const GUNS = {
  marlin39a: {
    parts: { lever: ['lever*'], action: ['bolt'], shell: ['round_load*'] },
    pivots: { lever: [14.05, 4, 8] },
    clips: Object.assign({ cycle: 'lever-cycle-39a', pumpRack: 'lever-cycle-39a', shellInsert: 'tube-insert-front' }, NOMAG),
    shellPose: { pos: [0.06, -0.02, 0], rot: [20, 32, 4] },   // turned across the body: the front of the tube comes to the left of the view
  },
  marlin336: {
    parts: { lever: ['lever*'], action: ['bolt', 'bolt_b'], shell: ['round_load*'] },
    pivots: { lever: [14.4, 3.75, 8] },
    clips: Object.assign({ cycle: 'lever-cycle-336', pumpRack: 'lever-cycle-336', shellInsert: 'tube-insert-gate' }, NOMAG),
    shellPose: { pos: [0.06, 0.03, -0.04], rot: [-45, 20, 5] },     // rolled left: the loading gate on the right side faces up
  },
  win21: {
    parts: { barrels: ['barrel*', 'forend*'], topLever: ['top_lever*'], shell: ['shell_load', 'shell_load_head'], shell2: ['shell_load2', 'shell_load2_head'] },
    parents: { shell: 'barrels', shell2: 'barrels' },
    pivots: { barrels: [15.35, 5.15, 8], topLever: [12.9, 6.6, 8] },
    clips: Object.assign({ reloadOpen: 'break-open', shellInsert: 'break-insert-r', shellInsert2: 'break-insert-l', reloadClose: 'break-close', pumpRack: null, cycle: null }, NOMAG),
    shellPose: { pos: Z, rot: Z },   // the open clips hold the pose (the shotgun category's under-tube roll does not apply)
  },
  sw27: {
    parts: { crane: ['crane*'], cylinder: ['cylinder*'], ejector: ['ejector_rod'], hammer: ['hammer*'], shell: ['round_load*'] },
    parents: { cylinder: 'crane', ejector: 'cylinder', shell: 'cylinder' },   // three levels (shell -> cylinder -> crane): ViewModelAnimator resolves any depth
    pivots: { crane: [4.45, 3.4, 7.6], cylinder: [3.6, 4, 8], hammer: [2.2, 3.95, 8] },
    clips: Object.assign({ reloadOpen: 'revolver-open', reloadEject: 'revolver-eject', shellInsert: 'revolver-insert', reloadClose: 'revolver-close', shot: 'revolver-shot' }, NOMAG),
  },
  model70: {
    parts: { action: ['bolt_body*', 'bolt_shroud', 'bolt_safety'], boltHandle: ['bolt_stem', 'bolt_knob'], shell: ['round_load*'] },
    parents: { boltHandle: 'action' },
    pivots: { boltHandle: [11, 4.75, 8] },
    clips: Object.assign({ cycle: 'm70-bolt-cycle', reloadOpen: 'm70-bolt-open', shellInsert: 'm70-round-insert', reloadClose: 'm70-bolt-close', unjam: 'bolt-unjam' }, NOMAG),
    sounds: { open: 'bolt-open', close: 'bolt-close' },
  },
  garand: {
    parts: { action: ['bolt', 'bolt_roller', 'op_rod*'], clip: ['clip_l', 'clip_r', 'clip_base'], clipRounds: ['clip_round*'] },
    parents: { clipRounds: 'clip' },
    clips: { reloadEmpty: 'enbloc-reload', reloadTactical: 'enbloc-eject-reload', enblocPing: 'enbloc-ping' },
    emptyLock: { action: G_BACK },
    emptyHide: ['clip', 'clipRounds'],
  },
};
const OWNED = ['parts', 'parents', 'pivots', 'clips', 'sounds', 'shellPose', 'emptyLock', 'emptyHide'];

// ------------------------------------------------------------------ house-style JSON (viewmodel.json layout)
const num = (v) => (Number.isInteger(v) ? String(v) : String(+v.toFixed(4)));
function inline(v) {
  if (v === null) return 'null';
  if (Array.isArray(v)) return '[' + v.map(inline).join(', ') + ']';
  if (typeof v === 'object') return '{ ' + Object.entries(v).map(([a, b]) => JSON.stringify(a) + ': ' + inline(b)).join(', ') + ' }';
  if (typeof v === 'number') return num(v);
  return JSON.stringify(v);
}
function keyList(arr, ind) { return '[\n' + arr.map((x) => ind + ' ' + inline(x)).join(',\n') + '\n' + ind + ']'; }
function clipText(name, c) {
  const I2 = '  ', I3 = '   ', I4 = '    ';
  const lines = [];
  if (c.hold) lines.push(I3 + '"hold": true');
  if (c.chain) lines.push(I3 + '"chain": true');
  if (c.gun) lines.push(I3 + '"gun": ' + keyList(c.gun, I3));
  if (c.parts) lines.push(I3 + '"parts": {\n' + Object.entries(c.parts).map(([p, ks]) => I4 + JSON.stringify(p) + ': ' + keyList(ks, I4)).join(',\n') + '\n' + I3 + '}');
  if (c.events) lines.push(I3 + '"events": ' + inline(c.events));
  if (c.hands) lines.push(I3 + '"hands": {\n' + Object.entries(c.hands).map(([h, ks]) => I4 + JSON.stringify(h) + ': ' + keyList(ks, I4)).join(',\n') + '\n' + I3 + '}');
  return I2 + JSON.stringify(name) + ': {\n' + lines.join(',\n') + '\n' + I2 + '}';
}

// ------------------------------------------------------------------ text surgery (keeps the rest of the file byte for byte)
function blockEnd(lines, start, indent) {   // index of the line closing the object opened at `start` (same indent, "}" or "},")
  for (let i = start + 1; i < lines.length; i++) if (lines[i].startsWith(indent + '}')) return i;
  throw new Error('unclosed block at line ' + (start + 1));
}
function apply(src) {
  const crlf = src.includes('\r\n');
  let lines = src.replace(/\r\n/g, '\n').split('\n');
  // guns
  const gStart = lines.findIndex((l) => l === ' "guns": {');
  for (const [id, cfg] of Object.entries(GUNS)) {
    const gi = lines.findIndex((l, i) => i > gStart && l === '  ' + JSON.stringify(id) + ': {');
    if (gi < 0) throw new Error('guns.' + id + ' not found');
    const ge = blockEnd(lines, gi, '  ');
    const body = lines.slice(gi + 1, ge).filter((l) => !OWNED.some((key) => l.startsWith('   ' + JSON.stringify(key) + ':')));
    const own = OWNED.filter((key) => cfg[key] !== undefined).map((key) => '   ' + JSON.stringify(key) + ': ' + inline(cfg[key]));
    const merged = own.map((l) => l + ',').concat(body);
    // the last line of the object must not end with a comma
    const last = merged.length - 1; if (merged[last].endsWith(',')) merged[last] = merged[last].slice(0, -1);
    lines.splice(gi + 1, ge - gi - 1, ...merged);
  }
  // clips: drop ours, append them at the end of the clips block
  let cStart = lines.findIndex((l) => l === ' "clips": {');
  for (const name of Object.keys(CLIPS)) {
    const ci = lines.findIndex((l, i) => i > cStart && l === '  ' + JSON.stringify(name) + ': {');
    if (ci < 0) continue;
    const ce = blockEnd(lines, ci, '  ');
    lines.splice(ci, ce - ci + 1);
  }
  cStart = lines.findIndex((l) => l === ' "clips": {');
  const cEnd = blockEnd(lines, cStart, ' ');
  let prev = cEnd - 1; if (!lines[prev].endsWith(',')) lines[prev] += ',';
  const add = Object.entries(CLIPS).map(([n, c]) => clipText(n, c)).join(',\n').split('\n');
  lines.splice(cEnd, 0, ...add);
  let out = lines.join('\n');
  JSON.parse(out);   // throws on a layout slip
  return crlf ? out.replace(/\n/g, '\r\n') : out;
}

if (require.main === module) {
  const args = process.argv.slice(2);
  const src = fs.readFileSync(FILE, 'utf8');
  const out = apply(src);
  if (args.includes('--check')) { if (out !== src) { console.error('viewmodel.json is not up to date: run node tools/shapepreview/v06g-mech-clips.js'); process.exit(1); } console.log('viewmodel.json up to date'); }
  else if (args.includes('--sheet')) require('./v06g-mech-sheet.js').run(args.filter((a) => !a.startsWith('--')));
  else { if (out !== src) fs.writeFileSync(FILE, out); console.log((out !== src ? 'wrote ' : 'unchanged ') + path.relative(ROOT, FILE) + ' (' + Object.keys(CLIPS).length + ' clips, ' + Object.keys(GUNS).length + ' guns)'); }
}
module.exports = { CLIPS, GUNS, apply };
