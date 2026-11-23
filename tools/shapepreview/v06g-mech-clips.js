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
// v06g-polish: pose helpers (a pose = { pos, rot } gun track value)
const nudge = (P, dp, dr, o) => Object.assign({ pos: P.pos.map((v, i) => v + dp[i]), rot: P.rot.map((v, i) => v + dr[i]) }, o || {});
const half = (P, o) => Object.assign({ pos: P.pos.map((v) => v / 2), rot: P.rot.map((v) => v / 2) }, o || {});
const addv = (a, b) => a.map((v, i) => v + b[i]), subv = (a, b) => a.map((v, i) => v - b[i]);

// ------------------------------------------------------------------ lever (Marlin 39A / 336): lever down 50 deg about the pin, bolt back, case out, lever up
// v06g-polish: at the hip the lever swung partly below the frame (and under the hotbar). The gun now lifts and rolls its bottom towards the
// eye while the lever works (LEVER_LIFT; it used to dip down), and settles back: the loop and the hand on it stay in view. Rest pose unchanged.
const LEVER_LIFT = { pos: [0, 0.045, -0.02], rot: [12, 4, 1] };
function leverCycle(boltX) {
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.3, Object.assign({ ease: 'out' }, LEVER_LIFT)), k(0.6, { pos: LEVER_LIFT.pos.map((v) => v * 0.6), rot: LEVER_LIFT.rot.map((v) => v * 0.6) }), k(1, { pos: Z, rot: Z })],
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
const W21_HAND = [-1, -2.5, -0.5];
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
  // v06g-polish: + W21_HAND, the hand holds the shell by its base from lower down: before, the hand and forearm covered the whole breech
  // (the shell comes in from behind, so a hand behind it sits between the eye and the chamber); now the shell is seen going in
  const H = (follow, away, extra) => Object.assign({ at: 'shell', off: addv(dz === 0 ? (away || Z) : off(away || follow), W21_HAND) }, extra || {});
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
// v06g-polish: loading pose. Was rolled 65 deg to the left, which put the swung-out cylinder (it swings to the LEFT) at the bottom of the
// frame. Now the gun comes to the middle of the view turned across the body (muzzle to the right and down 30 deg, rolled a little right):
// the swung-out cylinder faces the camera and the left hand, the chamber mouths face left, and the rounds go in seen from the side.
// (Seen from behind instead, the hand that holds the round always covers the cylinder.)
const SW_LOAD = { pos: [0.02, 0.02, -0.13], rot: [15, -45, -30] };
const SW_SHUT = { pos: [0.01, 0.02, -0.07], rot: [8, -20, -12] };   // the cylinder is swung shut with the muzzle coming back up
const SW_FROM = [-3.5, 2.5, -1], SW_MOUTH = [-1.6, 0.1, 0];   // the loose round (shell part, in the cylinder frame): start, chamber mouth
// left hand on the round: the 'shell' anchor (derive-anchors, on the round_load element; built for loading a tube from below) turned
// (SW_HROT, hand-local degrees) and moved (SW_HOFF, wrist, shell-part units) so the hand holds the case behind the round, fingers
// along the bore, back of the hand to the gun's left: the pistol support-hand orientation. Solved for metacarpals (0.96, -0.25, -0.1)
// and back of hand (-0.19, -0.34, -0.92) in gun axes with the crane open (part axes = gun x, -z, y), held point unchanged.
const SW_HROT = [-111.9, -32.7, 73.4], SW_HOFF = [-0.95, -0.07, 2.07];
const swH = (o) => Object.assign({ at: 'shell', rot: SW_HROT }, o, { off: (o && o.off ? o.off : Z).map((v, i) => +(v + SW_HOFF[i]).toFixed(3)) });
const CRANE = [-90, 0, 0];
// v06p-hands-b: the hands follow the S&W revolver manual of arms: the right thumb pushes the thumbpiece (cylinder latch) forward (pose
// pistolLatch, trigger finger off), the left fingers push the cylinder out to the left from its right side and the left hand holds it
// (anchor cylL, rides on the crane, so the hand really swings the cylinder); muzzle up, the left thumb, reaching forward from the hand on the
// cylinder, drives the ejector rod in (the hand follows the rod's stroke); rounds go in one by one (left hand on the round, unchanged); the left hand pushes the
// cylinder shut (cylL again, the crane closes under it) and goes back to the support grip. Before, the left hand worked at fixed offsets of
// its support grip and never touched the cylinder or the rod. The right hand stays on the grip (the hipAlign rest pose of v06p-pistols).
const SW_THUMB = [0.9, 0, 0];   // the left hand on the cylinder slid forward: the thumb on the rod tip (the rod's stroke is 1.3 u)
const revOpen = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.3, { pos: [-0.01, 0.012, -0.02], rot: [-10, 5, 6], ease: 'out' }), k(1, SW_OPEN)],
  parts: { hammer: [k(0, { rot: Z })], crane: [k(0, { rot: Z }), k(0.24, { rot: Z }), k(0.8, { rot: CRANE, ease: 'out' }), k(1, { rot: CRANE })] },
  events: [k(0.15, { sound: 'revolver-open' })],
  hands: {
    R: [k(0, { at: 'rest', pose: 'pistolTrigger' }), k(0.1, { at: 'rest', pose: 'pistolLatch' }), k(0.3, { at: 'rest', pose: 'pistolLatch' }), k(0.5, { at: 'rest', pose: 'pistolTriggerOff' })],
    // the hand slides forward under the cylinder, then rides the crane out (taking the cylinder anchor while the crane is still closed turned
    // the hand fingers-down over the frame, so the forearm came in from above)
    L: [k(0, { at: 'rest' }), k(0.2, { at: 'rest', off: [1.4, 0.4, 0], pose: 'open' }), k(0.5, { at: 'cylL', pose: 'grip' }), k(1, { at: 'cylL' })],
  },
};
const revEject = {
  gun: [k(0, SW_OPEN), k(0.3, Object.assign({ ease: 'out' }, SW_UP)), k(0.62, SW_UP), k(1, Object.assign({ ease: 'inout' }, SW_LOAD))],
  parts: {
    crane: [k(0, { rot: CRANE })],
    ejector: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.45, { pos: [-1.3, 0, 0], ease: 'out' }), k(0.55, { pos: [-1.3, 0, 0] }), k(0.68, { pos: Z, ease: 'in' })],
  },
  events: [k(0.3, { sound: 'revolver-eject' })],
  hands: { L: [k(0, { at: 'cylL' }), k(0.12, { at: 'cylL' }), k(0.26, { at: 'cylL', off: [0.4, 0, 0], pose: 'open' }), k(0.3, { at: 'cylL', off: SW_THUMB }), k(0.45, { at: 'cylL', off: subv(SW_THUMB, [1.3, 0, 0]), ease: 'out' }),
    k(0.55, { at: 'cylL', off: subv(SW_THUMB, [1.3, 0, 0]) }), k(0.68, { at: 'cylL', off: [0.4, 0, 0], ease: 'in' }), k(1, swH({ off: SW_FROM, pose: 'pinch' }))] },
};

const revInsert = {
  gun: [k(0, SW_LOAD), k(0.5, nudge(SW_LOAD, [0, 0.004, 0], [0, 0, 1])), k(0.62, nudge(SW_LOAD, [0, -0.004, 0], [0, 0, -1], { ease: 'out' })), k(1, SW_LOAD)],
  parts: {
    crane: [k(0, { rot: CRANE })],
    shell: [k(0, { hide: true, pos: SW_FROM }), k(0.1, { hide: false, pos: SW_FROM }), k(0.42, { pos: SW_MOUTH, ease: 'out' }), k(0.6, { pos: Z, ease: 'in' })],
  },
  events: [k(0.6, { sound: 'round-insert' })],
  // v06g-polish: the left hand pinches the round itself (anchor 'shell' rides on the round, through cylinder and crane)
  hands: { L: [k(0, swH({ pose: 'pinch' })), k(0.42, swH({ ease: 'out' })), k(0.6, swH({ ease: 'in' })),
    k(0.72, swH({ off: [-1.5, 1.5, 0.5], pose: 'open' })), k(1, swH({ off: SW_FROM, pose: 'pinch' }))] },
};
const revClose = {
  gun: [k(0, SW_LOAD), k(0.45, SW_SHUT), k(0.55, nudge(SW_SHUT, [0, -0.008, 0], [-2, 0, -3], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
  parts: { crane: [k(0, { rot: CRANE }), k(0.16, { rot: CRANE }), k(0.44, { rot: Z, ease: 'in' })] },
  events: [k(0.48, { sound: 'revolver-close' })],
  // v06p-hands-b: the left hand comes from the last round onto the cylinder (cylL) and swings it shut with the crane, then back to the grip
  // (it lets go half way, the cylinder is flicked shut: riding it all the way turned the hand over the frame again)
  hands: { L: [k(0, swH({ off: SW_FROM, pose: 'open' })), k(0.16, { at: 'cylL', pose: 'grip' }), k(0.3, { at: 'cylL', ease: 'in' }), k(0.44, { at: 'rest', off: [1.4, 0.4, 0], pose: 'open' }), k(0.8, { at: 'rest', pose: 'support' })],
    R: [k(0, { at: 'rest', pose: 'pistolTriggerOff' }), k(0.6, { at: 'rest', pose: 'pistolTriggerOff' }), k(0.9, { at: 'rest', pose: 'pistolTrigger' })] },
};

// v06p-hands-b: revolver unjam (it used unjam-pistol, which racks a slide the revolver does not have: nothing moved): the right thumb cocks
// the hammer (single action), the cylinder turns to the next chamber, the thumb lets the hammer down; the support hand stays
const revUnjam = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.2, { pos: [0, 0.01, -0.01], rot: [-12, 6, 8], ease: 'out' }), k(0.7, { pos: [0, 0.01, -0.01], rot: [-12, 6, 8] }), k(1, { pos: Z, rot: Z })],
  parts: { hammer: [k(0, { rot: Z }), k(0.22, { rot: Z }), k(0.38, { rot: [0, 0, 35], ease: 'out' }), k(0.62, { rot: [0, 0, 35] }), k(0.78, { rot: Z, ease: 'inout' })],
    cylinder: [k(0, { rot: Z }), k(0.24, { rot: Z }), k(0.38, { rot: [90, 0, 0], ease: 'inout' }), k(1, { rot: [90, 0, 0] })] },
  events: [],
  hands: { R: [k(0, { at: 'rest', pose: 'pistolTrigger' }), k(0.2, { at: 'rest', pose: 'pistolCock' }), k(0.38, { at: 'rest', off: [-0.2, 0.15, 0], pose: 'pistolCock' }), k(0.78, { at: 'rest', pose: 'pistolCock' }), k(0.92, { at: 'rest', pose: 'pistolTrigger' })] },
};
// double action: the hammer falls at the shot, the cylinder indexes (90 deg: the 3-slab cylinder looks the same, so the clip end does not jump)
// v06p-pistols: grip = the hands stay on the grip with the trigger finger ON through the shot (it used to switch the right hand to the
// trigger-off pose: the index and the rifle-grip thumb stuck out at every shot), and no hand cross-fade (the hands lagged the kick)
const revShot = {
  grip: true,
  gun: [k(0, { pos: Z, rot: Z })],
  parts: { hammer: [k(0, { rot: [0, 0, 35] }), k(0.1, { rot: Z, ease: 'in' })], cylinder: [k(0, { rot: Z }), k(0.12, { rot: Z }), k(0.6, { rot: [90, 0, 0], ease: 'inout' }), k(1, { rot: [90, 0, 0] })] },
};

// ------------------------------------------------------------------ Model 70 (bolt: handle up 90 deg from its 32 deg droop, then back 3.4 u)
// v06g-polish: the Model 70's bolt sits 3.8 u BEHIND its sight point (the M40A3's 5.8 u ahead of it), so at the hip pose the lifted knob
// and the right hand came within ~0.25 blocks of the eye and filled the lower-right corner. While the bolt works, the gun is pushed
// forward and in (M70_CYC, M70_PORT): the action then sits where the M40A3's does, mid-right, with the hand at a normal size.
const M70_CYC = { pos: [0.2, -0.02, -0.07], rot: [7, 6, 4] };
const M70_PORT = { pos: [0.17, -0.01, -0.07], rot: [-12, 10, 9] };   // loading: rolled left, the open top of the action faces the camera
const M70_LIFT = -90, M70_BACK = -3.4, M70_KNOB = [0, 2.94, -0.66];   // knob offset with the handle lifted (from the pivot / knob geometry)
const M70_ROUND_FROM = [0, 3.5, 0], M70_LIPS = [0, 1.4, 0];   // the loose round: shown above the open action, then at the feed lips
const m70Cycle = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.12, half(M70_CYC, { ease: 'out' })), k(0.24, M70_CYC), k(0.62, M70_CYC), k(0.72, half(M70_CYC)), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.16, { rot: Z }), k(0.28, { rot: [M70_LIFT, 0, 0], ease: 'out' }), k(0.62, { rot: [M70_LIFT, 0, 0] }), k(0.74, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: Z }), k(0.29, { pos: Z }), k(0.42, { pos: [M70_BACK, 0, 0], ease: 'out' }), k(0.48, { pos: [M70_BACK, 0, 0] }), k(0.6, { pos: Z, ease: 'in' })],
  },
  events: [k(0.25, { sound: 'bolt-open' }), k(0.66, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.14, { at: 'bolt', pose: 'pinch' }), k(0.28, { at: 'bolt', off: M70_KNOB, ease: 'out' }), k(0.62, { at: 'bolt', off: M70_KNOB }), k(0.74, { at: 'bolt', ease: 'in' }), k(0.88, { at: 'rest', pose: 'trigger' })] },
};
const m70Open = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.12, half(M70_CYC, { ease: 'out' })), k(0.3, M70_CYC), k(0.75, M70_CYC), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.12, { rot: Z }), k(0.42, { rot: [M70_LIFT, 0, 0], ease: 'out' }), k(1, { rot: [M70_LIFT, 0, 0] })],
    action: [k(0, { pos: Z }), k(0.44, { pos: Z }), k(0.75, { pos: [M70_BACK, 0, 0], ease: 'out' }), k(1, { pos: [M70_BACK, 0, 0] })],
  },
  events: [k(0.3, { sound: 'bolt-open' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.12, { at: 'bolt', pose: 'pinch' }), k(0.42, { at: 'bolt', off: M70_KNOB, ease: 'out' }), k(0.75, { at: 'bolt', off: M70_KNOB }), k(1, { at: 'rest', pose: 'triggerOff' })],
    L: [k(0, { at: 'rest' }), k(0.7, { at: 'rest' }), k(1, { at: 'shell', off: M70_ROUND_FROM, pose: 'pinch' })] },
};
const m70Insert = {
  gun: [k(0, M70_PORT), k(0.5, nudge(M70_PORT, [0, -0.015, 0], [0, 0, -1], { ease: 'out' })), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: [M70_LIFT, 0, 0] })],
    action: [k(0, { pos: [M70_BACK, 0, 0] })],
    shell: [k(0, { hide: true, pos: M70_ROUND_FROM }), k(0.12, { hide: false, pos: M70_ROUND_FROM }), k(0.4, { pos: M70_LIPS, ease: 'out' }), k(0.58, { pos: Z, ease: 'in' })],
  },
  events: [k(0.56, { sound: 'round-insert' })],
  // v06g-polish: the left hand pinches the round itself (anchor 'shell' rides on the round): down to the feed lips, then the round is
  // pressed in and the hand stays at the lips, comes back up for the next one (at t 1 the hand is where the next round appears)
  hands: { R: [k(0, { at: 'rest', pose: 'triggerOff' })], L: [k(0, { at: 'shell', pose: 'pinch' }), k(0.4, { at: 'shell', ease: 'out' }), k(0.58, { at: 'shell', off: M70_LIPS, ease: 'in' }), k(0.7, { at: 'shell', off: [0, 2, -0.4] }),
    k(0.85, { at: 'shell', off: [-0.5, 3.6, -1.6], pose: 'open' }), k(1, { at: 'shell', off: M70_ROUND_FROM, pose: 'pinch' })] },
};
const m70Close = {
  gun: [k(0, M70_PORT), k(0.15, M70_CYC), k(0.6, M70_CYC), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: [M70_LIFT, 0, 0] }), k(0.45, { rot: [M70_LIFT, 0, 0] }), k(0.62, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: [M70_BACK, 0, 0] }), k(0.15, { pos: [M70_BACK, 0, 0] }), k(0.42, { pos: Z, ease: 'in' })],
  },
  events: [k(0.5, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'rest', pose: 'triggerOff' }), k(0.15, { at: 'bolt', off: M70_KNOB, pose: 'pinch' }), k(0.45, { at: 'bolt', off: M70_KNOB }), k(0.62, { at: 'bolt', ease: 'in' }), k(0.85, { at: 'rest', pose: 'trigger' })],
    L: [k(0, { at: 'shell', off: M70_ROUND_FROM, pose: 'pinch' }), k(0.3, { at: 'rest' })] },
};

// ------------------------------------------------------------------ en-bloc (M1 Garand): op rod 3.3 back when empty, the clip pings out / is thumbed in
// v06p-hands-b: the reloads follow the manual of arms, FM 23-5 (1943 / 1965):
//   para 12b, loading: the right hand puts the clip on the follower and the thumb presses it straight down until it catches, while the edge
//     of the same hand lies against the op-rod handle (held back, so the bolt cannot close on the thumb: "M1 thumb"); the thumb swings
//     out to the right, the hand lets go and the op rod drives the bolt home;
//   para 13b, a partly fired clip: the right hand pulls the op-rod handle back and HOLDS it, the left palm goes over the receiver and the
//     left thumb presses the clip latch (left rear of the receiver): the clip pops up into the left hand, which takes it away; only then
//     does the right hand let go of the handle and load a full clip (para 12b).
// Hands: anchor clipR (derive-anchors, Garand extra: the loading hand, on the body; the clip's offsets are added so the hand carries the
// clip; pose 'blade' = flat hand, thumb out) and clipL (the left palm, on the clip part, pose 'cup'). Before, the right hand was a turned
// pinch on the op-rod anchor that floated above the rifle at the start and the end of the clip.
const G_BACK = [-3.3, 0, 0];
const G_TILT = { pos: [0.1, 0.03, -0.08], rot: [-10, 15, 12] };   // v06p-hands-b: was roll -25: the receiver top now faces the eye less, so the loading hand lies along the right side with the thumb over the top instead of covering the receiver
// the clip's path (clip part, shape u): from the belt below-right, over the receiver, onto the follower, pressed down
const G_CL_BELT = [1, -4, 5], G_CL_OVER = [0.4, 2.4, 1.0], G_CL_LIPS = [0, 1.4, 0];
const G_THUMB_OUT = [0.2, 0.4, 1.2], G_HAND_OFF = [0.8, -1.2, 3.0];   // thumb swung clear to the right; hand off the op-rod handle
const enblocPing = {
  gun: [k(0, { pos: Z, rot: Z })],
  parts: {
    action: [k(0, { pos: Z }), k(0.06, { pos: G_BACK, ease: 'out' }), k(1, { pos: G_BACK })],
    clipRounds: [k(0, { hide: true })],
    clip: [k(0, { pos: Z, hide: false }), k(0.06, { pos: [0, 0.6, 0] }), k(0.3, { pos: [-1, 9, 3], rot: [0, 0, 45], ease: 'out' }), k(0.55, { pos: [-2.5, 15, 7], rot: [20, 0, 140] }), k(0.56, { hide: true })],
  },
  events: [k(0.04, { sound: 'enbloc-ping' })],
};
// the insert half (t 0..1, mapped by `map`): clip from the belt, onto the follower, thumb press, edge of the hand on the op-rod handle, thumb
// out, the op rod slams home ~0.5 s after the push (the enbloc-insert recording: event at 0.5, slam 0.74-0.79, both unchanged)
function enblocInsertKeys(map) {
  const m = (t) => +(map(t)).toFixed(3);
  const R = (t, off, o) => k(m(t), Object.assign({ at: 'clipR', off }, o || {}));
  return {
    gun: [k(m(0), { pos: Z, rot: Z }), k(m(0.18), Object.assign({ ease: 'out' }, G_TILT)), k(m(0.55), G_TILT), k(m(0.6), nudge(G_TILT, [0, -0.008, 0], [0, 0, -1], { ease: 'out' })),
      k(m(0.78), G_TILT), k(m(0.82), nudge(G_TILT, [-0.006, 0.004, 0], [1, 0, 2], { ease: 'out' })), k(m(1), { pos: Z, rot: Z })],
    action: [k(m(0), { pos: G_BACK }), k(m(0.74), { pos: G_BACK }), k(m(0.79), { pos: Z, ease: 'in' })],
    clip: [k(m(0), { hide: true, pos: G_CL_BELT }), k(m(0.16), { hide: false, pos: G_CL_BELT }), k(m(0.32), { pos: G_CL_OVER, ease: 'out' }), k(m(0.44), { pos: G_CL_LIPS, ease: 'inout' }), k(m(0.56), { pos: Z, ease: 'in' })],
    clipRounds: [k(m(0), { hide: false })],
    hands: [k(m(0), { at: 'rest' }), k(m(0.07), { at: 'rest', off: [0.5, -1.2, 1.2], pose: 'open' }), R(0.16, G_CL_BELT, { pose: 'pinch' }), R(0.32, G_CL_OVER, { ease: 'out' }),
      R(0.44, G_CL_LIPS, { pose: 'blade' }), R(0.56, Z, { ease: 'in' }), R(0.64, Z), R(0.7, G_THUMB_OUT, { pose: 'open', ease: 'out' }), R(0.74, G_THUMB_OUT),
      R(0.8, G_HAND_OFF, { ease: 'out' }), k(m(0.95), { at: 'rest', pose: 'trigger' })],
    events: [k(m(0.5), { sound: 'enbloc-insert' })],
  };
}
function enblocReload() {
  const e = enblocInsertKeys((t) => t);
  return { gun: e.gun, parts: { action: e.action, clip: e.clip, clipRounds: e.clipRounds }, events: e.events, hands: { R: e.hands } };
}
// partial clip (FM 23-5 para 13b): the right hand pulls the op rod back and holds it; the left palm over the receiver, the thumb on the latch;
// the clip pops up into the left hand, which carries it away (down-left, out of view) and returns to the forend; then the insert half (0.38..1)
const G_CL_POP = [0, 1.7, 0.1], G_CL_AWAY = [-3, -9, -10];
function enblocEjectReload() {
  const s = 0.38, e = enblocInsertKeys((t) => s + t * (1 - s));
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.1, Object.assign({ ease: 'out' }, G_TILT))].concat(e.gun.slice(1)),
    parts: {
      action: [k(0, { pos: Z }), k(0.06, { pos: Z }), k(0.12, { pos: G_BACK, ease: 'out' })].concat(e.action.slice(1)),
      clip: [k(0, { pos: Z, hide: false }), k(0.155, { pos: Z }), k(0.19, { pos: G_CL_POP, ease: 'out' }), k(0.22, { pos: G_CL_POP }), k(0.3, { pos: G_CL_AWAY, rot: [-20, 0, 30], ease: 'in' }),
        k(0.305, { hide: true }), k(+(e.clip[1].t - 0.002).toFixed(3), { pos: G_CL_AWAY, rot: [-20, 0, 30] }), k(e.clip[1].t, { hide: false, pos: G_CL_BELT, rot: Z })].concat(e.clip.slice(2)),
      clipRounds: [k(0, { hide: false })],
    },
    events: [k(0.155, { sound: 'enbloc-ping' })].concat(e.events),
    hands: {
      R: [k(0, { at: 'rest' }), k(0.05, { at: 'chargeR', pose: 'hook' }), k(0.12, { at: 'chargeR' }), k(0.3, { at: 'chargeR' })].concat(e.hands.slice(1)),
      L: [k(0, { at: 'rest' }), k(0.1, { at: 'clipL', off: [0, 1.2, -0.6], pose: 'open' }), k(0.15, { at: 'clipL', pose: 'cup' }), k(0.19, { at: 'clipL', pose: 'grip' }), k(0.22, { at: 'clipL' }),
        k(0.3, { at: 'clipL', ease: 'in' }), k(0.42, { at: 'rest', pose: 'grip' })],
    },
  };
}
// v06p-hands-b: unjam = immediate action (FM 23-5): the right hand pulls the op-rod handle fully back and lets it go
const garandUnjam = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.18, Object.assign({ ease: 'out' }, half(G_TILT))), k(0.62, half(G_TILT)), k(0.68, nudge(half(G_TILT), [0, -0.006, 0], [0, 0, -1.5], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
  parts: { action: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.42, { pos: G_BACK, ease: 'out' }), k(0.56, { pos: G_BACK }), k(0.62, { pos: Z, ease: 'in' })] },
  events: [],
  hands: { R: [k(0, { at: 'rest' }), k(0.22, { at: 'chargeR', pose: 'hook' }), k(0.3, { at: 'chargeR' }), k(0.42, { at: 'chargeR', ease: 'out' }), k(0.56, { at: 'chargeR' }),
    k(0.62, { at: 'chargeR', off: [3.3, -0.4, 1.4], pose: 'open', ease: 'out' }), k(0.86, { at: 'rest', pose: 'trigger' })] },
};

// ------------------------------------------------------------------ v06p-hands-b: BAR M1918 magazine reloads and immediate action (FM 23-15, 1940)
// para 67a: "the automatic rifleman pushes the magazine release with his right thumb and the magazine falls out of its own weight"; full
// magazines are grasped and carried forward from the belt by the right hand and inserted "with one rapid, smooth movement" (para 67b);
// para 67b(2): the operating handle is drawn to the rear after the last shot (the left hand: the handle is on the left side); para 34b:
// "pull the operating handle completely to the rear and then push it forward". The left hand stays on the forearm otherwise. Before, the
// BAR played the AR clips (the left hand swapped the magazine, then slapped an M4 bolt catch it does not have, and the tactical reload
// was the M249 feed-cover clip) with the gun rolled 40 deg so the butt filled the right of the screen.
// Hands: magR (right hand on the magazine part), releaseR (right thumb at the release in the trigger guard), chargeL (left hand on the
// operating handle, rides the 'action' part = the handle).
const BAR_CHG = { pos: [0.03, 0.03, -0.05], rot: [-22, 10, 6] };   // rolled right: the left side and the operating handle face the eye
const BAR_MAG = { pos: [0.05, 0.05, -0.06], rot: [18, 14, 9] };    // rolled left, muzzle up a little: the magazine well faces the eye
const BAR_BACK = [-4.2, 0, 0];                                      // operating-handle stroke (shape u)
const BAR_DROP = [0, -16, 0.5], BAR_BELT = [0.5, -15, 4], BAR_WELL = [0, -2.2, 0];   // magazine: fallen out, at the belt, at the well
// the right hand's magazine change (t0 = release press); cocked: true = the empty reload (the left hand worked the handle first)
function barMagKeys(t0, span) {
  const q = (x) => +(t0 + x * span).toFixed(3);
  return {
    mag: [k(0, { pos: Z }), k(q(0.06), { pos: Z }), k(q(0.1), { pos: [0, -1.2, 0], ease: 'out' }), k(q(0.24), { pos: BAR_DROP, rot: [6, 0, -10], ease: 'in' }), k(q(0.25), { hide: true }),
      k(q(0.44), { hide: true, pos: BAR_BELT, rot: [0, 0, -12] }), k(q(0.45), { hide: false }), k(q(0.66), { pos: BAR_WELL, rot: [0, 0, -4], ease: 'out' }), k(q(0.74), { pos: Z, rot: Z, ease: 'in' })],
    R: [k(0, { at: 'rest' }), k(q(-0.06), { at: 'rest' }), k(q(0.02), { at: 'releaseR', pose: 'grip' }), k(q(0.08), { at: 'releaseR', off: [0, 0.25, -0.1] }),
      k(q(0.2), { at: 'releaseR', off: [0.5, -3, 1.5], pose: 'open' }), k(q(0.44), { at: 'magR', pose: 'mag' }), k(q(0.66), { at: 'magR', ease: 'out' }),
      k(q(0.74), { at: 'magR', ease: 'in' }), k(q(0.78), { at: 'magR', off: [0, -1.4, 0.2], pose: 'open', ease: 'out' }), k(q(0.82), { at: 'magR', off: [0, -0.9, 0.2], pose: 'open' }), k(q(1), { at: 'rest', pose: 'trigger' })],
    events: [k(q(0.09), { sound: 'magout' }), k(q(0.73), { sound: 'magin' })],
  };
}
const barMagEmpty = (() => {
  const m = barMagKeys(0.3, 0.6);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.1, Object.assign({ ease: 'out' }, BAR_CHG)), k(0.24, BAR_CHG), k(0.34, Object.assign({ ease: 'inout' }, BAR_MAG)), k(0.79, BAR_MAG),
      k(0.82, nudge(BAR_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.86, BAR_MAG), k(1, { pos: Z, rot: Z })],
    parts: { action: [k(0, { pos: Z }), k(0.13, { pos: Z }), k(0.19, { pos: BAR_BACK, ease: 'out' }), k(0.21, { pos: BAR_BACK }), k(0.26, { pos: Z, ease: 'inout' })], mag: m.mag },
    events: [k(0.18, { sound: 'charge' })].concat(m.events),
    hands: { R: m.R, L: [k(0, { at: 'rest' }), k(0.11, { at: 'chargeL', pose: 'hook' }), k(0.13, { at: 'chargeL' }), k(0.19, { at: 'chargeL', ease: 'out' }), k(0.21, { at: 'chargeL' }),
      k(0.26, { at: 'chargeL', ease: 'inout' }), k(0.29, { at: 'chargeL', off: [0.4, -1.4, -0.8], pose: 'open' }), k(0.38, { at: 'rest', pose: 'grip' })] },
  };
})();
const barMagTactical = (() => {
  const m = barMagKeys(0.1, 0.78);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.12, Object.assign({ ease: 'out' }, BAR_MAG)), k(0.67, BAR_MAG), k(0.71, nudge(BAR_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.75, BAR_MAG), k(1, { pos: Z, rot: Z })],
    parts: { mag: m.mag }, events: m.events, hands: { R: m.R },
  };
})();
const barUnjam = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.18, Object.assign({ ease: 'out' }, BAR_CHG)), k(0.62, BAR_CHG), k(0.66, nudge(BAR_CHG, [0, -0.005, 0], [0, 0, -1.2], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
  parts: { action: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.4, { pos: BAR_BACK, ease: 'out' }), k(0.46, { pos: BAR_BACK }), k(0.56, { pos: Z, ease: 'inout' })] },
  events: [k(0.38, { sound: 'charge' })],
  hands: { L: [k(0, { at: 'rest' }), k(0.22, { at: 'chargeL', pose: 'hook' }), k(0.3, { at: 'chargeL' }), k(0.4, { at: 'chargeL', ease: 'out' }), k(0.46, { at: 'chargeL' }),
    k(0.56, { at: 'chargeL', ease: 'inout' }), k(0.62, { at: 'chargeL', off: [0.4, -1.4, -0.8], pose: 'open' }), k(0.82, { at: 'rest', pose: 'grip' })] },
};

// ------------------------------------------------------------------ v06p-hands-b: Thompson M1928A1 stick-magazine reloads and the actuator
// The M1928A1 fires from an open bolt and has no bolt hold-open: after the last round the bolt is forward on an empty chamber, so the
// empty reload cocks first (the left hand pulls the actuator knob on top of the receiver all the way back; it stays back, cocked), then
// changes the magazine (the trigger finger presses the magazine catch beside the guard, the left hand pulls the stick magazine straight
// down, brings the full one up into the guide and slaps it home), as the drill of the field manual (FM 23-40) orders loading: cock, then
// insert the magazine. Before, the Thompson played the generic SMG clips: the gun rolled 38 deg (the butt filled the right of the screen)
// and the left hand charged from the RIGHT side over the receiver (the forearm crossed the whole view).
// The model's rest pose has the knob forward (bolt closed), so after the reload the knob eases forward in the last 10 % (a model limit).
const TOMMY_CHG = { pos: [0.12, 0, -0.07], rot: [-16, 10, 8] };   // pushed forward and in, the top of the receiver turned towards the eye: the knob and the hand on it sit mid-view, not at the camera
const TOMMY_MAG = { pos: [0.12, 0.05, -0.07], rot: [20, 12, 9] };    // pushed forward and in, rolled left, muzzle up: the magazine well faces the eye
const TOMMY_BACK = [-3.2, 0, 0];                                     // actuator stroke (shape u)
const TOMMY_OUT = [-0.5, -14, -2], TOMMY_IN = [0, -2.4, 0];          // magazine: pulled away down, below the well
function tommyMagKeys(t0, span) {
  const q = (x) => +(t0 + x * span).toFixed(3);
  return {
    mag: [k(0, { pos: Z }), k(q(0.1), { pos: Z }), k(q(0.16), { pos: [0, -2.4, 0], ease: 'out' }), k(q(0.36), { pos: TOMMY_OUT, rot: [-12, 0, -10], ease: 'in' }), k(q(0.37), { hide: true }),
      k(q(0.48), { hide: false, pos: TOMMY_OUT, rot: [-12, 0, -10] }), k(q(0.7), { pos: TOMMY_IN, rot: Z, ease: 'out' }), k(q(0.78), { pos: Z, ease: 'in' })],
    L: [k(q(0), { at: 'mag', pose: 'mag' }), k(q(0.1), { at: 'mag' }), k(q(0.16), { at: 'mag', ease: 'out' }), k(q(0.36), { at: 'mag', ease: 'in' }), k(q(0.48), { at: 'mag' }),
      k(q(0.7), { at: 'mag', ease: 'out' }), k(q(0.78), { at: 'mag', ease: 'in' }), k(q(0.82), { at: 'mag', off: [0, -2, 0], pose: 'open', ease: 'out' }), k(q(0.86), { at: 'mag', off: [0, -1.5, 0], pose: 'open' })],
    R: [k(0, { at: 'rest', pose: 'trigger' }), k(q(0.02), { at: 'rest', pose: 'triggerOff' }), k(q(0.2), { at: 'rest', pose: 'triggerOff' }), k(q(0.3), { at: 'rest', pose: 'trigger' })],
    events: [k(q(0.13), { sound: 'magout' }), k(q(0.77), { sound: 'magin' })],
  };
}
const tommyMagEmpty = (() => {
  const m = tommyMagKeys(0.3, 0.6);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.1, Object.assign({ ease: 'out' }, TOMMY_CHG)), k(0.24, TOMMY_CHG), k(0.33, Object.assign({ ease: 'inout' }, TOMMY_MAG)), k(0.76, TOMMY_MAG),
      k(0.78, nudge(TOMMY_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.82, TOMMY_MAG), k(1, { pos: Z, rot: Z })],
    parts: { action: [k(0, { pos: Z }), k(0.12, { pos: Z }), k(0.19, { pos: TOMMY_BACK, ease: 'out' }), k(0.9, { pos: TOMMY_BACK }), k(1, { pos: Z, ease: 'inout' })], mag: m.mag },
    events: [k(0.17, { sound: 'charge' })].concat(m.events),
    hands: { L: [k(0, { at: 'rest' }), k(0.1, { at: 'knobL', pose: 'pinch' }), k(0.12, { at: 'knobL' }), k(0.19, { at: 'knobL', ease: 'out' }), k(0.22, { at: 'knobL', off: [0.5, -0.8, -1.6], pose: 'open' })]
      .concat(m.L, [k(0.88, { at: 'rest', pose: 'grip' })]), R: m.R },
  };
})();
const tommyMagTactical = (() => {
  const m = tommyMagKeys(0.1, 0.78);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.12, Object.assign({ ease: 'out' }, TOMMY_MAG)), k(0.69, TOMMY_MAG), k(0.71, nudge(TOMMY_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.75, TOMMY_MAG), k(1, { pos: Z, rot: Z })],
    parts: { mag: m.mag }, events: m.events, hands: { L: [k(0, { at: 'rest' })].concat(m.L, [k(0.94, { at: 'rest', pose: 'grip' })]), R: m.R },
  };
})();
// unjam: the left hand pulls the actuator fully back (the bolt is caught cocked) and lets go
const tommyUnjam = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.18, Object.assign({ ease: 'out' }, TOMMY_CHG)), k(0.6, TOMMY_CHG), k(0.64, nudge(TOMMY_CHG, [0, -0.005, 0], [0, 0, -1.2], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
  parts: { action: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.42, { pos: TOMMY_BACK, ease: 'out' }), k(0.88, { pos: TOMMY_BACK }), k(1, { pos: Z, ease: 'inout' })] },
  events: [k(0.4, { sound: 'charge' })],
  hands: { L: [k(0, { at: 'rest' }), k(0.22, { at: 'knobL', pose: 'pinch' }), k(0.3, { at: 'knobL' }), k(0.42, { at: 'knobL', ease: 'out' }), k(0.5, { at: 'knobL', off: [0.5, -0.8, -1.6], pose: 'open' }),
    k(0.78, { at: 'rest', pose: 'grip' })] },
};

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
  'revolver-unjam': revUnjam,   // v06p-hands-b
  'm70-bolt-cycle': m70Cycle,
  'm70-bolt-open': Object.assign(m70Open, HOLD),
  'm70-round-insert': Object.assign(m70Insert, HOLDCHAIN),
  'm70-bolt-close': Object.assign(m70Close, CHAIN),
  'enbloc-ping': enblocPing,
  'enbloc-reload': enblocReload(),
  'enbloc-eject-reload': enblocEjectReload(),
  // v06p-hands-b
  'garand-unjam': garandUnjam,
  'garand-inspect': inspectFrom('inspect-rifle'),
  'bar-mag-empty': barMagEmpty,
  'bar-mag-tactical': barMagTactical,
  'bar-unjam': barUnjam,
  'tommy-mag-empty': tommyMagEmpty,
  'tommy-mag-tactical': tommyMagTactical,
  'tommy-unjam': tommyUnjam,
};

// ------------------------------------------------------------------ per-gun wiring (only these keys; anchors / poses / sight are left alone)
const NOMAG = { reloadEmpty: null, reloadTactical: null };
const GUNS = {
  marlin39a: {
    parts: { lever: ['lever*'], action: ['bolt'], shell: ['round_load*'] },
    pivots: { lever: [13.2, 4, 8] },
    clips: Object.assign({ cycle: 'lever-cycle-39a', pumpRack: 'lever-cycle-39a', shellInsert: 'tube-insert-front' }, NOMAG),
    shellPose: { pos: [0.06, -0.02, 0], rot: [20, 32, 4] },   // turned across the body: the front of the tube comes to the left of the view
  },
  marlin336: {
    parts: { lever: ['lever*'], action: ['bolt', 'bolt_b'], shell: ['round_load*'] },
    pivots: { lever: [13.35, 3.75, 8] },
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
    clips: Object.assign({ reloadOpen: 'revolver-open', reloadEject: 'revolver-eject', shellInsert: 'revolver-insert', reloadClose: 'revolver-close', shot: 'revolver-shot', unjam: 'revolver-unjam' }, NOMAG),   // v06p-hands-b: unjam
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
    clips: { reloadEmpty: 'enbloc-reload', reloadTactical: 'enbloc-eject-reload', enblocPing: 'enbloc-ping', unjam: 'garand-unjam', inspect: 'garand-inspect' },   // v06p-hands-b: unjam, inspect
    emptyLock: { action: G_BACK },
    emptyHide: ['clip', 'clipRounds'],
  },
  // v06p-hands-b: the BAR's own clips (FM 23-15); parts as seeded (v06g-viewmodel-seed.js)
  bar: {
    parts: { mag: ['mag', 'mag_base'], action: ['charging_handle*'] },
    clips: { reloadEmpty: 'bar-mag-empty', reloadTactical: 'bar-mag-tactical', unjam: 'bar-unjam' },
  },
  // v06p-hands-b: the Thompson's own clips; parts and sounds as seeded (v06g-viewmodel-seed.js)
  thompson: {
    parts: { mag: ['mag', 'mag_base', 'mag_rib'], action: ['charging_handle*'] },
    clips: { reloadEmpty: 'tommy-mag-empty', reloadTactical: 'tommy-mag-tactical', unjam: 'tommy-unjam' },
    sounds: { magout: 'thompson-magout', magin: 'thompson-magin' },
  },
};
// v06p-hands-b: finger poses the pack clips add to arms.poses (new names only: no existing pose is changed). Thumb [yaw, pitch, roll, curl2],
// fingers [curl1, curl2, curl3, spread] (config/viewmodel.json arms._doc).
const POSES = {
  blade: { thumb: [40, 12, 0, 5], index: [6, 6, 4, -2], middle: [6, 6, 4, 0], ring: [7, 7, 5, 1], pinky: [8, 8, 6, 2] },   // flat hand, fingers together, thumb out (the M1 clip push)
  pistolLatch: { base: 'pistolTriggerOff', thumb: [-6, 12, -14, 0] },
  pistolCock: { base: 'pistolTriggerOff', thumb: [10, -25, -10, 15] },   // revolver: the thumb up and back on the hammer spur   // revolver: trigger finger off, the thumb pushes the cylinder latch forward
};
// v06p-hands-b: a gun-specific copy of a category inspect clip's gun track, without its hand and part tracks (the rifle inspect taps a
// magazine the en-bloc Garand does not have; its hand fell back to the forend with an open hand)
function inspectFrom(name) { return (vm) => { const c = vm.clips[name]; if (!c) throw new Error('clip ' + name + ' not found'); return { duration: c.duration, gun: c.gun, events: [] }; }; }
const OWNED = ['parts', 'parents', 'pivots', 'clips', 'sounds', 'shellPose', 'emptyLock', 'emptyHide'];

// ------------------------------------------------------------------ write (the shared layout of tools/shapepreview/autoshot/vmjson.js, the same
// one derive-anchors.js writes, so the two scripts never reformat each other)
const VMJ = require('./autoshot/vmjson.js');
function apply(src) {
  const vm = JSON.parse(src);
  for (const [id, cfg] of Object.entries(GUNS)) {
    const g = vm.guns[id];
    if (!g) throw new Error('guns.' + id + ' not found');
    for (const key of OWNED) { if (cfg[key] !== undefined) g[key] = cfg[key]; else delete g[key]; }
  }
  for (const [name, p] of Object.entries(POSES)) vm.arms.poses[name] = p;   // v06p-hands-b
  for (const [name, c0] of Object.entries(CLIPS)) {
    const c = typeof c0 === 'function' ? c0(vm) : c0;   // v06p-hands-b: a clip built from the live file (inspectFrom)
    const o = {};
    for (const k of ['duration', 'hold', 'chain', 'grip', 'gun', 'parts', 'events', 'hands']) if (c[k] !== undefined) o[k] = c[k];   // v06p-pistols: grip
    delete vm.clips[name];
    vm.clips[name] = JSON.parse(JSON.stringify(o, (k, v) => (typeof v === 'number' ? +v.toFixed(4) : v)));
  }
  return VMJ.fmt(vm, 0) + '\n';
}

if (require.main === module) {
  const args = process.argv.slice(2);
  const src = fs.readFileSync(FILE, 'utf8').replace(/\r\n/g, '\n');   // v06g-polish: a CRLF checkout (core.autocrlf) is not 'out of date'
  const out = apply(src);
  if (args.includes('--check')) { if (out !== src) { console.error('viewmodel.json is not up to date: run node tools/shapepreview/v06g-mech-clips.js'); process.exit(1); } console.log('viewmodel.json up to date'); }
  else if (args.includes('--sheet')) require('./v06g-mech-sheet.js').run(args.filter((a) => !a.startsWith('--')));
  else { if (out !== src) fs.writeFileSync(FILE, out); console.log((out !== src ? 'wrote ' : 'unchanged ') + path.relative(ROOT, FILE) + ' (' + Object.keys(CLIPS).length + ' clips, ' + Object.keys(GUNS).length + ' guns)'); }
}
module.exports = { CLIPS, GUNS, apply };
