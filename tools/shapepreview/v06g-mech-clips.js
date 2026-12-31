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
// v06p-hands-a: counter-turn of the hand on the lever (hand-local yaw about the back-of-hand axis, which is the gun's z on these grips) and
// the wrist offset that keeps the knuckles (LEVER_KNUCKLE u along the metacarpals) where the lever carries them. WR_X = the metacarpal
// direction of the Marlins' gripR anchor (derive-anchors.js WR).
const LEVER_HAND_BACK = 22, LEVER_KNUCKLE = 3.3, WR_X = [0.82, -0.57, 0];
const LEVER_HAND = (() => {
  const l = Math.hypot(...WR_X), x = WR_X.map((v) => v / l), a = -LEVER_HAND_BACK * Math.PI / 180;
  const xr = [x[0] * Math.cos(a) - x[1] * Math.sin(a), x[0] * Math.sin(a) + x[1] * Math.cos(a), 0];
  return { rot: [0, -LEVER_HAND_BACK, 0], off: x.map((v, i) => +((v - xr[i]) * LEVER_KNUCKLE).toFixed(3)) };
})();
function leverCycle(boltX) {
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.3, Object.assign({ ease: 'out' }, LEVER_LIFT)), k(0.6, { pos: LEVER_LIFT.pos.map((v) => v * 0.6), rot: LEVER_LIFT.rot.map((v) => v * 0.6) }), k(1, { pos: Z, rot: Z })],
    parts: {
      lever: [k(0, { rot: Z }), k(0.06, { rot: Z }), k(0.38, { rot: [0, 0, 50], ease: 'out' }), k(0.46, { rot: [0, 0, 50] }), k(0.82, { rot: Z, ease: 'in' })],
      action: [k(0, { pos: Z }), k(0.1, { pos: Z }), k(0.38, { pos: [boltX, 0, 0], ease: 'out' }), k(0.46, { pos: [boltX, 0, 0] }), k(0.8, { pos: Z, ease: 'in' })],
    },
    events: [k(0.08, { sound: 'lever-open' }), k(0.6, { sound: 'lever-close' })],
    // v06p-hands-a: the right hand rides the lever (anchor 'lever' = the grip carried by the lever part), so the fingers stay in the loop
    // through the whole swing instead of drifting off it (the old fixed offset moved the hand 1.5 u while the loop moved 3.7 u). The hand
    // turns back by LEVER_HAND_BACK of the lever's 50 deg about the knuckles, so it opens with the lever like a real hand without the
    // wrist swinging round the lever pin; same key times and eases as the lever track.
    hands: { R: [k(0, { at: 'rest' }), k(0.06, { at: 'lever' }), k(0.38, Object.assign({ at: 'lever', ease: 'out' }, LEVER_HAND)), k(0.46, Object.assign({ at: 'lever' }, LEVER_HAND)),
      k(0.82, { at: 'lever', ease: 'in' }), k(0.9, { at: 'rest' })] },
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

// v06p-hands-a: Marlin 39A, one round through the loading port at the FRONT of the magazine tube (the inner tube is pulled out; the
// port is the cut on the right side of the outer tube near the muzzle). The rifle is held up by the wrist, muzzle high and to the left
// (shellPose), so the port comes within reach of the left hand, which brings each round from the side, drops it in through the port and
// lets go. Before, the gun lay across the body and the port was 25 cm out of the left hand's reach (the hand floated off the arm).
const T39_FROM = [0.3, 0.8, 3.2], T39_MOUTH = [0.15, 0.1, 0.75], T39_AWAY = [-1.5, -1, 3.5];
function tubeFront() {
  const H = (off, o) => Object.assign({ at: 'shell' }, off ? { off } : {}, o || {});
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.4, { pos: [0, 0.006, 0.004], rot: [2, 0, 1] }), k(0.58, { pos: [0.006, -0.01, 0], rot: [-2, 0, -2], ease: 'out' }), k(1, { pos: Z, rot: Z })],
    parts: { shell: [k(0, { hide: true, pos: T39_FROM }), k(0.1, { hide: false, pos: T39_FROM }), k(0.38, { pos: T39_MOUTH, ease: 'out' }), k(0.56, { pos: Z, ease: 'in' })] },
    events: [k(0.55, { sound: 'round-insert' })],
    hands: { L: [k(0, H(null, { pose: 'pinch' })), k(0.38, H(null, { ease: 'out' })), k(0.56, H(null, { ease: 'in' })), k(0.64, H([0, 0, 0.6])),
      k(0.8, H(T39_AWAY, { pose: 'open' })), k(1, H(T39_FROM, { pose: 'pinch' }))] },
  };
}

// v06p-hands-a: Marlin 336, one round through the loading gate on the right side of the receiver, as on the real rifle: the left hand
// holds the rifle at the front of the receiver (anchor recvL), the right hand brings the round and the right THUMB pushes it nose first
// through the gate into the tube (anchor shellR rides on the round, thumb on its base), then goes back for the next. Before, the left hand
// let go of the rifle and did the loading while the right hand stayed on the wrist.
const G336_FROM = [-1.2, -1, 3], G336_MOUTH = [-0.7, -0.1, 0.35], G336_AWAY = [-2.5, -2, 3];   // the gate is x 13.4..14.7 (v06p-photo2)
function gateInsert() {
  const H = (off, o) => Object.assign({ at: 'shellR' }, off ? { off } : {}, o || {});
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.4, { pos: [0, 0.006, 0.004], rot: [2, 0, 1] }), k(0.58, { pos: [0.006, -0.012, 0], rot: [-3, 0, -2], ease: 'out' }), k(1, { pos: Z, rot: Z })],
    parts: { shell: [k(0, { hide: true, pos: G336_FROM }), k(0.1, { hide: false, pos: G336_FROM }), k(0.38, { pos: G336_MOUTH, ease: 'out' }), k(0.56, { pos: Z, ease: 'in' })] },
    events: [k(0.55, { sound: 'round-insert' })],
    hands: {
      R: [k(0, H(null, { pose: 'pinch' })), k(0.3, H(null, { pose: 'support' })), k(0.38, H(null, { ease: 'out' })), k(0.56, H(null, { ease: 'in' })), k(0.64, H([0.5, 0, 0])),
        k(0.8, H(G336_AWAY, { pose: 'open' })), k(1, H(G336_FROM, { pose: 'pinch' }))],
      L: [k(0, { at: 'recvL' }), k(1, { at: 'recvL' })],
    },
  };
}

// ------------------------------------------------------------------ break-open (Winchester 21), adapted from m79-reload
// v06p-hands-a: the open gun held with the stock low and the muzzle up 20 deg, rolled a little left, the open chambers facing the eye and
// within the RIGHT hand's reach (it loads now); was { pos: [0.05, 0.03, -0.1], rot: [-10, 30, 15] }, turned 30 deg across the body, which
// put the breech 0.69 blocks from the right shoulder (arm stretch 1.24). The keys around it are nudges of W21_OPEN (same deltas as before).
const W21_OPEN = { pos: [0, 0, -0.05], rot: [-20, 0, 20] };
const W21_BARRELS = -35, W21_LEVER = 70;
const HT = 'huntTrigger', HTO = 'huntTriggerOff';   // v06p-hands-a: the firing-hand poses of these guns (seed ARMS_POSES)
const W21_C = { at: 'shellR', off: [-3.5, -2.5, 3] };   // v06p-hands-a: = shellR + W21_FROM (the right shell's start point)
const breakOpen = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.2, { pos: [-0.012, 0.01, -0.02], rot: [-6, 7, -2], ease: 'out' }), k(0.75, { pos: W21_OPEN.pos, rot: W21_OPEN.rot, ease: 'inout' }),
    k(0.85, nudge(W21_OPEN, [0, -0.006, 0], [0, 0, -2])), k(1, W21_OPEN)],
  parts: {
    topLever: [k(0, { rot: Z }), k(0.05, { rot: Z }), k(0.25, { rot: [0, W21_LEVER, 0], ease: 'out' }), k(1, { rot: [0, W21_LEVER, 0] })],
    barrels: [k(0, { rot: Z }), k(0.25, { rot: Z }), k(0.75, { rot: [0, 0, W21_BARRELS], ease: 'in' }), k(0.86, { rot: [0, 0, W21_BARRELS + 4], ease: 'out' }), k(1, { rot: [0, 0, W21_BARRELS] })],
  },
  events: [k(0.1, { sound: 'break-open' }), k(0.82, { sound: 'hull-eject' })],
  // v06p-hands-a: after the thumb has pushed the top lever, the right hand leaves the wrist and comes up behind the open breech with the
  // first shell (W21_C, where the right-barrel insert starts); the left hand stays on the forend and drops the barrels with it
  hands: { R: [k(0, { at: 'rest' }), k(0.06, { at: 'rest', off: [2.6, 1.5, -0.6], pose: 'grip' }), k(0.3, { at: 'rest', off: [2.6, 1.6, -0.9] }), k(0.55, { at: 'rest', pose: HTO }),
    k(1, Object.assign({ pose: 'pinch' }, W21_C))] },
};
// v06p-hands-a: the shells are dropped in by the RIGHT hand (anchors shellR / shell2R ride on the shell of each barrel) while the left hand
// holds the open gun by the forend, as a side-by-side is loaded: the gun broken over the left hand, the right hand loads and then closes
// it. Every insert starts and ends at W21_C (the right shell's start point), so the stages chain without a jump: the left-barrel insert
// starts there and reaches its own shell by t 0.1, while that shell is still hidden.
const W21_FROM = [-3.5, -2.5, 3], W21_MOUTH = [-2.6, 0.3, 0];   // shell part (barrels frame): from behind, below and right of the chamber
function breakInsertR(part, anchor) {
  const R = [k(0, Object.assign({ pose: 'pinch' }, W21_C))];
  if (anchor !== 'shellR') R.push(k(0.1, { at: anchor, pose: 'pinch' }));
  R.push(k(0.4, { at: anchor, ease: 'out' }), k(0.6, { at: anchor, ease: 'in' }), k(0.7, { at: anchor, off: [-0.8, -0.8, 0.6], pose: 'open' }), k(1, Object.assign({ pose: 'pinch' }, W21_C)));
  return {
    gun: [k(0, W21_OPEN), k(0.45, nudge(W21_OPEN, [0, 0.004, 0], [1, 0, 1])), k(0.62, nudge(W21_OPEN, [0, -0.004, 0], [-1, 0, -1], { ease: 'out' })), k(1, W21_OPEN)],
    parts: {
      topLever: [k(0, { rot: [0, W21_LEVER, 0] })],
      barrels: [k(0, { rot: [0, 0, W21_BARRELS] })],
      [part]: [k(0, { hide: true, pos: W21_FROM }), k(0.1, { hide: false, pos: W21_FROM }), k(0.4, { pos: W21_MOUTH, ease: 'out' }), k(0.6, { pos: Z, ease: 'in' })],
    },
    events: [k(0.6, { sound: 'round-insert' })],
    hands: { R },
  };
}
const breakClose = {
  gun: [k(0, W21_OPEN), k(0.4, nudge(W21_OPEN, [0, 0.01, 0], [2, 0, 4], { ease: 'in' })), k(0.48, nudge(W21_OPEN, [0.01, 0.002, 0], [0, 0, -1], { ease: 'out' })), k(1, { pos: Z, rot: Z, ease: 'inout' })],
  parts: {
    topLever: [k(0, { rot: [0, W21_LEVER, 0] }), k(0.4, { rot: [0, W21_LEVER, 0] }), k(0.44, { rot: Z, ease: 'snap' })],
    barrels: [k(0, { rot: [0, 0, W21_BARRELS] }), k(0.42, { rot: Z, ease: 'in' })],
  },
  events: [k(0.42, { sound: 'break-close' })],
  // v06p-hands-a: the right hand comes back from the breech to the wrist before the gun snaps shut (the left hand lifts the barrels)
  hands: { L: [k(0, { at: 'rest' }), k(1, { at: 'rest' })], R: [k(0, Object.assign({ pose: 'pinch' }, W21_C)), k(0.32, { at: 'rest', pose: HTO, ease: 'inout' }), k(1, { at: 'rest' })] },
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
// v06p-hands-a: the rounds are loaded by the RIGHT hand (anchor shellR: palm down over the open action, the thumb on the round), as on the
// real rifle: the right hand has just opened the bolt, the left hand keeps holding the forend. The thumb presses each round down onto the
// follower (it follows the round into the magazine), the hand lifts away to the right for the next and comes back with it. Before, the
// left hand left the forend and reached across the action, and the right hand hung at the grip.
const M70_HAND_UP = [0, 1.6, 0.6], M70_HAND_AWAY = [-1.2, 1.2, 3.5];
const m70Cycle = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.12, half(M70_CYC, { ease: 'out' })), k(0.24, M70_CYC), k(0.62, M70_CYC), k(0.72, half(M70_CYC)), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.16, { rot: Z }), k(0.28, { rot: [M70_LIFT, 0, 0], ease: 'out' }), k(0.62, { rot: [M70_LIFT, 0, 0] }), k(0.74, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: Z }), k(0.29, { pos: Z }), k(0.42, { pos: [M70_BACK, 0, 0], ease: 'out' }), k(0.48, { pos: [M70_BACK, 0, 0] }), k(0.6, { pos: Z, ease: 'in' })],
  },
  events: [k(0.25, { sound: 'bolt-open' }), k(0.66, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.14, { at: 'bolt', pose: 'pinch' }), k(0.28, { at: 'bolt', off: M70_KNOB, ease: 'out' }), k(0.62, { at: 'bolt', off: M70_KNOB }), k(0.74, { at: 'bolt', ease: 'in' }), k(0.88, { at: 'rest', pose: HT })] },
};
const m70Open = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.12, half(M70_CYC, { ease: 'out' })), k(0.3, M70_CYC), k(0.75, M70_CYC), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.12, { rot: Z }), k(0.42, { rot: [M70_LIFT, 0, 0], ease: 'out' }), k(1, { rot: [M70_LIFT, 0, 0] })],
    action: [k(0, { pos: Z }), k(0.44, { pos: Z }), k(0.75, { pos: [M70_BACK, 0, 0], ease: 'out' }), k(1, { pos: [M70_BACK, 0, 0] })],
  },
  events: [k(0.3, { sound: 'bolt-open' })],
  // v06p-hands-a: after the bolt is back, the right hand goes on to the first round above the open action (the left stays on the forend)
  hands: { R: [k(0, { at: 'rest' }), k(0.12, { at: 'bolt', pose: 'pinch' }), k(0.42, { at: 'bolt', off: M70_KNOB, ease: 'out' }), k(0.75, { at: 'bolt', off: M70_KNOB }),
    k(1, { at: 'shellR', off: M70_ROUND_FROM, pose: 'pinch' })] },
};
const m70Insert = {
  gun: [k(0, M70_PORT), k(0.5, nudge(M70_PORT, [0, -0.015, 0], [0, 0, -1], { ease: 'out' })), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: [M70_LIFT, 0, 0] })],
    action: [k(0, { pos: [M70_BACK, 0, 0] })],
    shell: [k(0, { hide: true, pos: M70_ROUND_FROM }), k(0.12, { hide: false, pos: M70_ROUND_FROM }), k(0.4, { pos: M70_LIPS, ease: 'out' }), k(0.58, { pos: Z, ease: 'in' })],
  },
  events: [k(0.56, { sound: 'round-insert' })],
  // v06p-hands-a: the right hand carries the round (anchor shellR rides on it) down to the feed lips and thumbs it into the magazine, lifts
  // away to the right and comes back with the next one (at t 1 the hand is where the next round appears); the left hand stays on the forend
  hands: { R: [k(0, { at: 'shellR', pose: 'pinch' }), k(0.4, { at: 'shellR', ease: 'out' }), k(0.58, { at: 'shellR', ease: 'in' }), k(0.7, { at: 'shellR', off: M70_HAND_UP }),
    k(0.85, { at: 'shellR', off: M70_HAND_AWAY, pose: 'open' }), k(1, { at: 'shellR', off: M70_ROUND_FROM, pose: 'pinch' })] },
};
const m70Close = {
  gun: [k(0, M70_PORT), k(0.15, M70_CYC), k(0.6, M70_CYC), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: [M70_LIFT, 0, 0] }), k(0.45, { rot: [M70_LIFT, 0, 0] }), k(0.62, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: [M70_BACK, 0, 0] }), k(0.15, { pos: [M70_BACK, 0, 0] }), k(0.42, { pos: Z, ease: 'in' })],
  },
  events: [k(0.5, { sound: 'bolt-close' })],
  // v06p-hands-a: the right hand comes from the round to the knob, runs the bolt home, turns it down and returns to the grip
  hands: { R: [k(0, { at: 'shellR', off: M70_ROUND_FROM, pose: 'pinch' }), k(0.15, { at: 'bolt', off: M70_KNOB, pose: 'pinch' }), k(0.45, { at: 'bolt', off: M70_KNOB }), k(0.62, { at: 'bolt', ease: 'in' }), k(0.85, { at: 'rest', pose: HT })] },
};

// ------------------------------------------------------------------ 0.520 (v052-303) Lee-Enfield SMLE: charger loading
// The rear-locking bolt: the handle lifts about 60 deg (from its 25 deg droop: SMLE_LIFT -65) and the bolt runs back 3.0 u, so the bolt face
// (x 11.95) clears the charger guide in the bridge (x 12.5-13.1). Knob offset with the handle lifted: the knob sits 1.335 u out from the bore
// axis, turned from -25 to +40 deg -> [0, 1.42, -0.19]. The gun is pushed forward and in while the bolt works (the Model 70 poses: the bolt
// is behind the sight point as on the Model 70).
// Charger insert (one step per 5-round charger, ReloadStages.BoltCharger): the right hand brings the charger with its five rounds down
// from above into the guide (part 'charger' = the brass clip, part 'shell' = the five rounds; both lie hidden in the magazine at rest), the
// thumb presses the rounds down out of the charger into the magazine (the hand rides on them: anchor shellR), the hand lifts away and
// the empty charger is pulled out (hidden), and the hand comes back above the action with the next charger (chain).
const SMLE_LIFT = -65, SMLE_BACK = -3.0, SMLE_KNOB = [0, 1.42, -0.19];
const CH_GUIDE = [0.3, 2.29, 0], CH_FROM = [0.3, 4.0, 0];   // the charger in the bridge guide / shown above it
const CH_OUT = [0.3, 3.6, 1.2];                              // the empty charger pulled out up and to the right
const smleCycle = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.12, half(M70_CYC, { ease: 'out' })), k(0.24, M70_CYC), k(0.62, M70_CYC), k(0.72, half(M70_CYC)), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.16, { rot: Z }), k(0.27, { rot: [SMLE_LIFT, 0, 0], ease: 'out' }), k(0.62, { rot: [SMLE_LIFT, 0, 0] }), k(0.72, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: Z }), k(0.28, { pos: Z }), k(0.41, { pos: [SMLE_BACK, 0, 0], ease: 'out' }), k(0.47, { pos: [SMLE_BACK, 0, 0] }), k(0.6, { pos: Z, ease: 'in' })],
  },
  events: [k(0.25, { sound: 'bolt-open' }), k(0.66, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.14, { at: 'bolt', pose: 'pinch' }), k(0.27, { at: 'bolt', off: SMLE_KNOB, ease: 'out' }), k(0.62, { at: 'bolt', off: SMLE_KNOB }), k(0.72, { at: 'bolt', ease: 'in' }), k(0.88, { at: 'rest', pose: HT })] },
};
const smleOpen = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.12, half(M70_CYC, { ease: 'out' })), k(0.3, M70_CYC), k(0.75, M70_CYC), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.12, { rot: Z }), k(0.4, { rot: [SMLE_LIFT, 0, 0], ease: 'out' }), k(1, { rot: [SMLE_LIFT, 0, 0] })],
    action: [k(0, { pos: Z }), k(0.42, { pos: Z }), k(0.75, { pos: [SMLE_BACK, 0, 0], ease: 'out' }), k(1, { pos: [SMLE_BACK, 0, 0] })],
    shell: [k(0, { hide: true })], charger: [k(0, { hide: true })],
  },
  events: [k(0.3, { sound: 'bolt-open' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.12, { at: 'bolt', pose: 'pinch' }), k(0.4, { at: 'bolt', off: SMLE_KNOB, ease: 'out' }), k(0.75, { at: 'bolt', off: SMLE_KNOB }),
    k(1, { at: 'shellR', off: CH_FROM, pose: 'pinch' })] },
};
const smleInsert = {
  gun: [k(0, M70_PORT), k(0.5, nudge(M70_PORT, [0, -0.015, 0], [0, 0, -1], { ease: 'out' })), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: [SMLE_LIFT, 0, 0] })],
    action: [k(0, { pos: [SMLE_BACK, 0, 0] })],
    charger: [k(0, { hide: true, pos: CH_FROM }), k(0.06, { hide: false, pos: CH_FROM }), k(0.24, { pos: CH_GUIDE, ease: 'out' }), k(0.76, { pos: CH_GUIDE }),
      k(0.86, { pos: CH_OUT, ease: 'out' }), k(0.88, { hide: true, pos: CH_OUT })],
    shell: [k(0, { hide: true, pos: CH_FROM }), k(0.06, { hide: false, pos: CH_FROM }), k(0.24, { pos: CH_GUIDE, ease: 'out' }), k(0.34, { pos: CH_GUIDE }),
      k(0.68, { pos: Z, ease: 'in' }), k(0.7, { hide: true, pos: Z })],
  },
  events: [k(0.2, { sound: 'smle-charger' })],
  hands: { R: [k(0, { at: 'shellR', pose: 'pinch' }), k(0.24, { at: 'shellR', ease: 'out' }), k(0.34, { at: 'shellR' }), k(0.68, { at: 'shellR', ease: 'in' }),
    k(0.78, { at: 'shellR', off: addv(CH_GUIDE, [0, 0.2, 0.3]) }), k(0.86, { at: 'shellR', off: addv(CH_OUT, [0, 0.3, 0.3]), pose: 'open' }), k(1, { at: 'shellR', off: CH_FROM, pose: 'pinch' })] },
};
const smleClose = {
  gun: [k(0, M70_PORT), k(0.15, M70_CYC), k(0.6, M70_CYC), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: [SMLE_LIFT, 0, 0] }), k(0.45, { rot: [SMLE_LIFT, 0, 0] }), k(0.62, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: [SMLE_BACK, 0, 0] }), k(0.15, { pos: [SMLE_BACK, 0, 0] }), k(0.42, { pos: Z, ease: 'in' })],
    shell: [k(0, { hide: true })], charger: [k(0, { hide: true })],
  },
  events: [k(0.5, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'shellR', off: CH_FROM, pose: 'pinch' }), k(0.15, { at: 'bolt', off: SMLE_KNOB, pose: 'pinch' }), k(0.45, { at: 'bolt', off: SMLE_KNOB }), k(0.62, { at: 'bolt', ease: 'in' }), k(0.85, { at: 'rest', pose: HT })] },
};

// ------------------------------------------------------------------ 0.600 pre.1 (v053-mauser) Mauser Kar98k: stripper-clip loading
// Mauser 98 bolt: the turned-down handle (48 deg under the horizontal at rest) lifts 90 deg (K98_LIFT -90, to 42 deg over it) and the bolt
// runs back 3.3 u, so the bolt face (x 16.3 -> 13.0) clears the port behind the clip guide (x 13.0-13.3). Knob offset with the handle
// lifted: the knob centre sits 1.555 u out from the bore axis, turned from -48 to +42 deg -> [0, 2.2, 0.12]. Cocks on opening: the lift
// is the stiff part, so the cycle (1.0 s) dwells a little longer on it than the SMLE's (0.8 s). The gun moves as the Model 70's / SMLE's.
// Stripper clip (one step: ReloadStages.BoltCharger, 5 rounds): the hand brings the clip with its five rounds down into the guide (parts
// 'charger' and 'shell' rest hidden INSIDE THE BUTT, so the offsets are large: guide +12.1 / +3.85), the thumb strips the rounds down
// into the magazine (+12.1 / +2.2, then hidden), the hand pulls the empty clip out up and to the right (hidden) and goes to the bolt.
// (On the real rifle closing the bolt also knocks the empty clip out of the guide; the close clip cannot know whether a clip was loaded
// (an open-only reload to clear cases also ends with it), so the hand takes it out, as the SMLE's does.)
const K98_LIFT = -90, K98_BACK = -3.3, K98_KNOB = [0, 2.2, 0.12];
// AutoShot round 1: the knob swings on an arc about the bore and a straight hand path cut through the receiver (the hand vanished at t 0.2):
// the hand follows the arc through the knob offsets at 25 / 50 / 75 % of the lift (-25.5 / -3 / +19.5 deg), keyed where the eased rotation is there
const K98_Q1 = [0, 0.49, 0.36], K98_MID = [0, 1.08, 0.51], K98_Q3 = [0, 1.68, 0.43];
const K98_GUIDE = [12.1, 3.85, 0], K98_FROM = [12.1, 5.6, 0], K98_OUT = [12.1, 5.2, 1.2], K98_MAG = [12.1, 2.2, 0];
const k98Cycle = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.12, half(M70_CYC, { ease: 'out' })), k(0.24, M70_CYC), k(0.64, M70_CYC), k(0.74, half(M70_CYC)), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.15, { rot: Z }), k(0.29, { rot: [K98_LIFT, 0, 0], ease: 'out' }), k(0.63, { rot: [K98_LIFT, 0, 0] }), k(0.74, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.43, { pos: [K98_BACK, 0, 0], ease: 'out' }), k(0.49, { pos: [K98_BACK, 0, 0] }), k(0.62, { pos: Z, ease: 'in' })],
  },
  events: [k(0.27, { sound: 'bolt-open' }), k(0.68, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.13, { at: 'bolt', pose: 'pinch' }), k(0.15, { at: 'bolt' }), k(0.169, { at: 'bolt', off: K98_Q1 }), k(0.191, { at: 'bolt', off: K98_MID }), k(0.22, { at: 'bolt', off: K98_Q3 }), k(0.29, { at: 'bolt', off: K98_KNOB }),
    k(0.63, { at: 'bolt', off: K98_KNOB }), k(0.685, { at: 'bolt', off: K98_Q3 }), k(0.708, { at: 'bolt', off: K98_MID }), k(0.725, { at: 'bolt', off: K98_Q1 }), k(0.74, { at: 'bolt' }), k(0.9, { at: 'rest', pose: HT })] },
};
const k98Open = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.12, half(M70_CYC, { ease: 'out' })), k(0.3, M70_CYC), k(0.75, M70_CYC), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: Z }), k(0.12, { rot: Z }), k(0.42, { rot: [K98_LIFT, 0, 0], ease: 'out' }), k(1, { rot: [K98_LIFT, 0, 0] })],
    action: [k(0, { pos: Z }), k(0.44, { pos: Z }), k(0.75, { pos: [K98_BACK, 0, 0], ease: 'out' }), k(1, { pos: [K98_BACK, 0, 0] })],
    shell: [k(0, { hide: true })], charger: [k(0, { hide: true })],
  },
  events: [k(0.3, { sound: 'bolt-open' })],
  hands: { R: [k(0, { at: 'rest' }), k(0.12, { at: 'bolt', pose: 'pinch' }), k(0.16, { at: 'bolt', off: K98_Q1 }), k(0.208, { at: 'bolt', off: K98_MID }), k(0.27, { at: 'bolt', off: K98_Q3 }),
    k(0.42, { at: 'bolt', off: K98_KNOB }), k(0.75, { at: 'bolt', off: K98_KNOB }),
    k(1, { at: 'shellR', off: K98_FROM, pose: 'pinch' })] },
};
const k98Insert = {
  gun: [k(0, M70_PORT), k(0.5, nudge(M70_PORT, [0, -0.015, 0], [0, 0, -1], { ease: 'out' })), k(1, M70_PORT)],
  parts: {
    boltHandle: [k(0, { rot: [K98_LIFT, 0, 0] })],
    action: [k(0, { pos: [K98_BACK, 0, 0] })],
    charger: [k(0, { hide: true, pos: K98_FROM }), k(0.06, { hide: false, pos: K98_FROM }), k(0.24, { pos: K98_GUIDE, ease: 'out' }), k(0.76, { pos: K98_GUIDE }),
      k(0.86, { pos: K98_OUT, ease: 'out' }), k(0.88, { hide: true, pos: K98_OUT })],
    shell: [k(0, { hide: true, pos: K98_FROM }), k(0.06, { hide: false, pos: K98_FROM }), k(0.24, { pos: K98_GUIDE, ease: 'out' }), k(0.34, { pos: K98_GUIDE }),
      k(0.68, { pos: K98_MAG, ease: 'in' }), k(0.7, { hide: true, pos: K98_MAG })],
  },
  events: [k(0.2, { sound: 'smle-charger' })],
  // shellR rides the part 'shell' (the rounds): no offset while they move; once they are hidden (at K98_MAG) the offsets are taken from there
  hands: { R: [k(0, { at: 'shellR', pose: 'pinch' }), k(0.24, { at: 'shellR', ease: 'out' }), k(0.34, { at: 'shellR' }), k(0.68, { at: 'shellR', ease: 'in' }),
    k(0.78, { at: 'shellR', off: addv(subv(K98_GUIDE, K98_MAG), [0, 0.2, 0.3]) }), k(0.86, { at: 'shellR', off: addv(subv(K98_OUT, K98_MAG), [0, 0.3, 0.3]), pose: 'open' }), k(1, { at: 'shellR', off: subv(K98_FROM, K98_MAG), pose: 'pinch' })] },
};
const k98Close = {
  gun: [k(0, M70_PORT), k(0.15, M70_CYC), k(0.6, M70_CYC), k(1, { pos: Z, rot: Z })],
  parts: {
    boltHandle: [k(0, { rot: [K98_LIFT, 0, 0] }), k(0.45, { rot: [K98_LIFT, 0, 0] }), k(0.62, { rot: Z, ease: 'in' })],
    action: [k(0, { pos: [K98_BACK, 0, 0] }), k(0.15, { pos: [K98_BACK, 0, 0] }), k(0.42, { pos: Z, ease: 'in' })],
    shell: [k(0, { hide: true })], charger: [k(0, { hide: true })],
  },
  events: [k(0.5, { sound: 'bolt-close' })],
  hands: { R: [k(0, { at: 'shellR', off: K98_FROM, pose: 'pinch' }), k(0.15, { at: 'bolt', off: K98_KNOB, pose: 'pinch' }), k(0.45, { at: 'bolt', off: K98_KNOB }), k(0.535, { at: 'bolt', off: K98_Q3 }), k(0.57, { at: 'bolt', off: K98_MID }),
    k(0.597, { at: 'bolt', off: K98_Q1 }), k(0.62, { at: 'bolt' }), k(0.85, { at: 'rest', pose: HT })] },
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
// The M1928A1 fires from an open bolt. An empty BOX magazine holds that bolt open (its follower lifts the trip, which keeps the sear up), so
// with a stick magazine the empty reload is the magazine change only: the trigger finger presses the magazine catch beside the guard, the left
// hand pulls the stick magazine straight down, brings the full one up into the guide and slaps it home (v0.700; before, the clip cocked the
// gun first). A DRUM does not work the trip: the bolt runs home on an empty chamber, and a drum only goes in with the bolt back, so the drum
// reload cocks first (tommyDrumEmpty; guns.thompson.noHoldOpen).
// The model's rest pose has the knob forward (bolt closed; an optic mount sits over the rear of its slot), so an empty stick gun shows it held
// back (emptyLock) and after the reload it eases forward in the last 10 % (a model limit).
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
const tommyMagTactical = (() => {   // also the empty reload with a box magazine (tommyMagEmpty)
  const m = tommyMagKeys(0.1, 0.78);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.12, Object.assign({ ease: 'out' }, TOMMY_MAG)), k(0.69, TOMMY_MAG), k(0.71, nudge(TOMMY_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.75, TOMMY_MAG), k(1, { pos: Z, rot: Z })],
    parts: { mag: m.mag }, events: m.events, hands: { L: [k(0, { at: 'rest' })].concat(m.L, [k(0.94, { at: 'rest', pose: 'grip' })]), R: m.R },
  };
})();
// box magazine, empty: the bolt is already held back, so the hands do the tactical change; the knob stays back until the gun is up again
const tommyMagEmpty = Object.assign({}, tommyMagTactical, { parts: { mag: tommyMagTactical.parts.mag, action: [k(0, { pos: TOMMY_BACK }), k(0.9, { pos: TOMMY_BACK }), k(1, { pos: Z, ease: 'inout' })] } });
// v052-heavy: the 50-round drum (Type L). It does not drop out of the bottom: with the bolt back the drum slides out of the receiver's
// guides sideways (to the left, towards the support hand), the full one slides in from the left until the catch clicks. The hand holds
// the drum's left rim. Same timing as the stick-magazine clips (the reload itself is 1.5x as long: attachment reloadMult).
const DRUM_L = [1.12, 0.4, -2.3], DRUM_AWAY = [-0.5, -9, -12], DRUM_SLIDE = [0, 0, -4.2];
function tommyDrumKeys(t0, span) {
  const q = (x) => +(t0 + x * span).toFixed(3);
  const H = (o) => ({ at: 'mag', off: [DRUM_L[0] + o[0], DRUM_L[1] + o[1], DRUM_L[2] + o[2]] });
  return {
    mag: [k(0, { pos: Z }), k(q(0.1), { pos: Z }), k(q(0.18), { pos: DRUM_SLIDE, ease: 'out' }), k(q(0.36), { pos: DRUM_AWAY, rot: [0, 25, -10], ease: 'in' }), k(q(0.37), { hide: true }),
      k(q(0.48), { hide: false, pos: DRUM_AWAY, rot: [0, 25, -10] }), k(q(0.68), { pos: DRUM_SLIDE, rot: Z, ease: 'out' }), k(q(0.78), { pos: Z, ease: 'in' })],
    L: [k(q(0), Object.assign(H([0, 0, 0]), { pose: 'mag' })), k(q(0.1), H([0, 0, 0])), k(q(0.18), Object.assign(H([0, 0, 0]), { ease: 'out' })), k(q(0.36), Object.assign(H([0, 0, 0]), { ease: 'in' })), k(q(0.48), H([0, 0, 0])),
      k(q(0.68), Object.assign(H([0, 0, 0]), { ease: 'out' })), k(q(0.78), Object.assign(H([0, 0, 0]), { ease: 'in' })), k(q(0.82), Object.assign(H([0, -1.5, -1]), { pose: 'open', ease: 'out' })), k(q(0.86), Object.assign(H([0, -1.2, -1]), { pose: 'open' }))],
    R: [k(0, { at: 'rest', pose: 'trigger' }), k(q(0.02), { at: 'rest', pose: 'triggerOff' }), k(q(0.2), { at: 'rest', pose: 'triggerOff' }), k(q(0.3), { at: 'rest', pose: 'trigger' })],
    events: [k(q(0.15), { sound: 'magout' }), k(q(0.77), { sound: 'magin' })],
  };
}
const tommyDrumEmpty = (() => {   // the bolt is forward: the left hand pulls the knob all the way back (the sear catches it), then the drum change
  const m = tommyDrumKeys(0.3, 0.6);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.1, Object.assign({ ease: 'out' }, TOMMY_CHG)), k(0.24, TOMMY_CHG), k(0.33, Object.assign({ ease: 'inout' }, TOMMY_MAG)), k(0.76, TOMMY_MAG),
      k(0.78, nudge(TOMMY_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.82, TOMMY_MAG), k(1, { pos: Z, rot: Z })],
    parts: { action: [k(0, { pos: Z }), k(0.12, { pos: Z }), k(0.19, { pos: TOMMY_BACK, ease: 'out' }), k(0.9, { pos: TOMMY_BACK }), k(1, { pos: Z, ease: 'inout' })], mag: m.mag },
    events: [k(0.17, { sound: 'charge' })].concat(m.events),
    hands: { L: [k(0, { at: 'rest' }), k(0.1, { at: 'knobL', pose: 'pinch' }), k(0.12, { at: 'knobL' }), k(0.19, { at: 'knobL', ease: 'out' }), k(0.22, { at: 'knobL', off: [0.5, -0.8, -1.6], pose: 'open' })]
      .concat(m.L, [k(0.88, { at: 'rest', pose: 'grip' })]), R: m.R },
  };
})();
const tommyDrumTactical = (() => {
  const m = tommyDrumKeys(0.1, 0.78);
  return { gun: tommyMagTactical.gun, parts: { mag: m.mag }, events: m.events, hands: { L: [k(0, { at: 'rest' })].concat(m.L, [k(0.94, { at: 'rest', pose: 'grip' })]), R: m.R } };
})();

// unjam: the left hand pulls the actuator fully back (the bolt is caught cocked) and lets go
const tommyUnjam = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.18, Object.assign({ ease: 'out' }, TOMMY_CHG)), k(0.6, TOMMY_CHG), k(0.64, nudge(TOMMY_CHG, [0, -0.005, 0], [0, 0, -1.2], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
  parts: { action: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.42, { pos: TOMMY_BACK, ease: 'out' }), k(0.88, { pos: TOMMY_BACK }), k(1, { pos: Z, ease: 'inout' })] },
  events: [k(0.4, { sound: 'charge' })],
  hands: { L: [k(0, { at: 'rest' }), k(0.22, { at: 'knobL', pose: 'pinch' }), k(0.3, { at: 'knobL' }), k(0.42, { at: 'knobL', ease: 'out' }), k(0.5, { at: 'knobL', off: [0.5, -0.8, -1.6], pose: 'open' }),
    k(0.78, { at: 'rest', pose: 'grip' })] },
};

// ------------------------------------------------------------------ 0.520: Lewis gun, pan magazine (Small Arms Training vol. II pamphlet 4 drill, simplified)
// Change magazines: the left hand goes flat on the pan, the thumb presses the catch in the centre block, the pan is lifted straight off
// the magazine post and put away; a full pan is placed on the post, pressed down and turned until the catch engages. After the last round
// the bolt is forward (open-bolt gun), so the empty reload ends with the cocking handle (left side) pulled fully back and let go; with
// rounds left the bolt is already held back by the sear, so the tactical reload only changes the pan.
// Parts: mag = the whole pan (centre block + drum), drum = the turning body (child of mag), action = the cocking handle.
// Hands: panL (left palm on the pan, rides the mag part), chargeL (left hand on the cocking handle, rides the action part).
const LEWIS_PAN = { pos: [-0.01, -0.035, -0.02], rot: [10, 5, -5] };    // lowered, muzzle dipped, top turned to the eye: the pan and the hand on it sit mid-view
const LEWIS_CHG = { pos: [0.02, 0.015, -0.04], rot: [18, 9, 4] };      // rolled left, muzzle up a little: the left side faces the eye and the cocking handle shows under the rim of the pan
const LEWIS_BACK = [-3.6, 0, 0];                                        // cocking-handle stroke (shape u)
const LEWIS_UP = [0, 1.5, 0], LEWIS_AWAY = [-3, -9, -11];               // pan: clear of the post, then down to the left (the pouch)
function lewisPanKeys(t0, span) {
  const q = (x) => +(t0 + x * span).toFixed(3);
  return {
    mag: [k(0, { pos: Z }), k(q(0.1), { pos: Z }), k(q(0.17), { pos: LEWIS_UP, ease: 'out' }), k(q(0.32), { pos: LEWIS_AWAY, rot: [0, 0, 25], ease: 'in' }), k(q(0.33), { hide: true }),
      k(q(0.47), { hide: true, pos: LEWIS_AWAY, rot: [0, 0, 25] }), k(q(0.48), { hide: false }), k(q(0.68), { pos: LEWIS_UP, rot: [0, 30, 0], ease: 'out' }), k(q(0.76), { pos: [0, 0.15, 0], rot: [0, 30, 0], ease: 'in' }),
      k(q(0.86), { pos: Z, rot: Z, ease: 'inout' })],
    L: [k(0, { at: 'rest' }), k(q(0.02), { at: 'rest' }), k(q(0.09), { at: 'panL', pose: 'cup' }), k(q(0.1), { at: 'panL' }), k(q(0.17), { at: 'panL', ease: 'out' }), k(q(0.32), { at: 'panL', ease: 'in' }),
      k(q(0.48), { at: 'panL' }), k(q(0.68), { at: 'panL', ease: 'out' }), k(q(0.76), { at: 'panL', ease: 'in' }), k(q(0.86), { at: 'panL', ease: 'inout' }), k(q(0.9), { at: 'panL', off: [0, 0.5, -0.3], pose: 'open' })],
    events: [k(q(0.11), { sound: 'magout' }), k(q(0.75), { sound: 'magin' })],
  };
}
const lewisPanEmpty = (() => {
  const m = lewisPanKeys(0.04, 0.68);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.08, Object.assign({ ease: 'out' }, LEWIS_PAN)), k(0.55, LEWIS_PAN), k(0.57, nudge(LEWIS_PAN, [0, -0.006, 0], [0, 0, -1.2], { ease: 'out' })), k(0.61, LEWIS_PAN),
      k(0.74, Object.assign({ ease: 'inout' }, LEWIS_CHG)), k(0.9, LEWIS_CHG), k(1, { pos: Z, rot: Z })],
    parts: { mag: m.mag, action: [k(0, { pos: Z }), k(0.78, { pos: Z }), k(0.85, { pos: LEWIS_BACK, ease: 'out' }), k(0.87, { pos: LEWIS_BACK }), k(0.91, { pos: Z, ease: 'in' })] },
    events: m.events.concat([k(0.84, { sound: 'charge' })]),
    hands: { L: m.L.concat([k(0.76, { at: 'chargeL', pose: 'hook' }), k(0.78, { at: 'chargeL' }), k(0.85, { at: 'chargeL', ease: 'out' }), k(0.87, { at: 'chargeL' }),
      k(0.9, { at: 'chargeL', off: [0.4, -1.4, -0.8], pose: 'open' }), k(0.98, { at: 'rest', pose: 'grip' })]) },
  };
})();
const lewisPanTactical = (() => {
  const m = lewisPanKeys(0.05, 0.86);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.1, Object.assign({ ease: 'out' }, LEWIS_PAN)), k(0.7, LEWIS_PAN), k(0.72, nudge(LEWIS_PAN, [0, -0.006, 0], [0, 0, -1.2], { ease: 'out' })), k(0.77, LEWIS_PAN), k(1, { pos: Z, rot: Z })],
    parts: { mag: m.mag }, events: m.events, hands: { L: m.L.concat([k(0.97, { at: 'rest', pose: 'grip' })]) },
  };
})();
const lewisUnjam = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.18, Object.assign({ ease: 'out' }, LEWIS_CHG)), k(0.62, LEWIS_CHG), k(0.66, nudge(LEWIS_CHG, [0, -0.005, 0], [0, 0, -1.2], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
  parts: { action: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.4, { pos: LEWIS_BACK, ease: 'out' }), k(0.46, { pos: LEWIS_BACK }), k(0.56, { pos: Z, ease: 'inout' })] },
  events: [k(0.38, { sound: 'charge' })],
  hands: { L: [k(0, { at: 'rest' }), k(0.22, { at: 'chargeL', pose: 'hook' }), k(0.3, { at: 'chargeL' }), k(0.4, { at: 'chargeL', ease: 'out' }), k(0.46, { at: 'chargeL' }),
    k(0.56, { at: 'chargeL', ease: 'inout' }), k(0.62, { at: 'chargeL', off: [0.4, -1.4, -0.8], pose: 'open' }), k(0.82, { at: 'rest', pose: 'grip' })] },
};
// every shot turns the drum one 16th (22.5 deg, clockwise from above); the drum is 16-fold symmetric, so the end of the clip (the part snaps
// back to 0) is unseen and the turns add up. The real pan turns 1/47 per round; the step is larger so the turn reads at 550 rpm.
const lewisShot = { grip: true, gun: [k(0, { pos: Z, rot: Z })], parts: { drum: [k(0, { rot: Z }), k(0.75, { rot: [0, -22.5, 0], ease: 'inout' }), k(1, { rot: [0, -22.5, 0] })] } };

// ------------------------------------------------------------------ 0.600 pre.1 (v053-ppsh): PPSh-41, 71-round drum, open bolt
// Rest pose = cocked (the cocking handle at the rear of its slot on the RIGHT of the receiver: a loaded open-bolt gun waits with the bolt
// back). Empty = the bolt ran home on an empty chamber (no hold-open): emptyLock puts the handle forward. Drum change (Soviet manual drill,
// simplified): the left hand takes the drum, the thumb presses the catch behind it, the drum is pulled down out of the magazine housing and
// put away; a full drum is pushed up into the housing until the catch clicks (a slap of the palm). After the last round the right hand
// leaves the wrist and pulls the cocking handle back (the bolt is caught by the sear). With rounds left the bolt is already back, so the
// tactical change is the drum only. Unjam: the bolt stopped forward on a bad round; the right hand pulls it back and the round falls out.
// Each shot runs the handle forward and back (it is part of the bolt). Parts: mag = the drum, action = the cocking handle.
const PPSH_MAG = { pos: [0.1, 0.05, -0.07], rot: [20, 12, 9] };     // as the Thompson: rolled left, muzzle up, the drum and housing face the eye
const PPSH_CHG = { pos: [0.06, 0.04, -0.06], rot: [-14, 10, 8] };   // rolled right: the right side and its cocking slot face the eye
const PPSH_FWD = [1.95, 0, 0];                                        // the handle with the bolt home (emptyLock); rest = cocked (0)
const PPSH_OUT = [0.2, -1.4, 0], PPSH_AWAY = [-1, -14, -5];           // drum: tower clear below the housing, then down to the left (the pouch)
function ppshDrumKeys(t0, span) {
  const q = (x) => +(t0 + x * span).toFixed(3);
  return {
    mag: [k(0, { pos: Z }), k(q(0.14), { pos: Z }), k(q(0.24), { pos: PPSH_OUT, ease: 'out' }), k(q(0.42), { pos: PPSH_AWAY, rot: [-10, 0, -14], ease: 'in' }), k(q(0.43), { hide: true }),
      k(q(0.52), { hide: false, pos: PPSH_AWAY, rot: [-10, 0, -14] }), k(q(0.74), { pos: PPSH_OUT, rot: Z, ease: 'out' }), k(q(0.84), { pos: [0, -0.15, 0], ease: 'in' }), k(q(0.9), { pos: Z, ease: 'snap' })],
    L: [k(0, { at: 'rest' }), k(q(0.12), { at: 'mag', pose: 'mag' }), k(q(0.14), { at: 'mag' }), k(q(0.24), { at: 'mag', ease: 'out' }), k(q(0.42), { at: 'mag', ease: 'in' }), k(q(0.52), { at: 'mag' }),
      k(q(0.74), { at: 'mag', ease: 'out' }), k(q(0.84), { at: 'mag', ease: 'in' }), k(q(0.86), { at: 'mag', off: [0, -1.6, -0.6], pose: 'open', ease: 'out' }), k(q(0.9), { at: 'mag', off: [0, -0.4, -0.4], pose: 'open', ease: 'in' }),
      k(q(0.94), { at: 'mag', off: [0, -1.2, -0.6], pose: 'open' })],
    events: [k(q(0.16), { sound: 'magout' }), k(q(0.89), { sound: 'magin' })],
  };
}
const ppshDrumEmpty = (() => {
  const m = ppshDrumKeys(0.02, 0.7);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.1, Object.assign({ ease: 'out' }, PPSH_MAG)), k(0.63, PPSH_MAG), k(0.65, nudge(PPSH_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.68, PPSH_MAG),
      k(0.76, Object.assign({ ease: 'inout' }, PPSH_CHG)), k(0.9, PPSH_CHG), k(0.92, nudge(PPSH_CHG, [0, -0.004, 0], [0, 0, -1.0], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
    parts: { mag: m.mag, action: [k(0, { pos: PPSH_FWD }), k(0.8, { pos: PPSH_FWD }), k(0.87, { pos: [-0.25, 0, 0], ease: 'out' }), k(0.9, { pos: Z, ease: 'in' })] },
    events: m.events.concat([k(0.86, { sound: 'charge' })]),
    hands: { L: m.L.concat([k(0.8, { at: 'rest', pose: 'grip' })]),
      R: [k(0, { at: 'rest', pose: 'trigger' }), k(0.04, { at: 'rest', pose: 'triggerOff' }), k(0.7, { at: 'rest', pose: 'triggerOff' }), k(0.77, { at: 'chargeR', pose: 'hook' }), k(0.8, { at: 'chargeR' }),
        k(0.87, { at: 'chargeR', ease: 'out' }), k(0.9, { at: 'chargeR' }), k(0.93, { at: 'chargeR', off: [0, -1.6, 1.2], pose: 'open' }), k(0.99, { at: 'rest', pose: 'trigger' })] },
  };
})();
const ppshDrumTactical = (() => {
  const m = ppshDrumKeys(0.04, 0.84);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.12, Object.assign({ ease: 'out' }, PPSH_MAG)), k(0.79, PPSH_MAG), k(0.81, nudge(PPSH_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.85, PPSH_MAG), k(1, { pos: Z, rot: Z })],
    parts: { mag: m.mag }, events: m.events,
    hands: { L: m.L.concat([k(0.96, { at: 'rest', pose: 'grip' })]),
      R: [k(0, { at: 'rest', pose: 'trigger' }), k(0.04, { at: 'rest', pose: 'triggerOff' }), k(0.88, { at: 'rest', pose: 'triggerOff' }), k(0.96, { at: 'rest', pose: 'trigger' })] },
  };
})();
const ppshUnjam = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.18, Object.assign({ ease: 'out' }, PPSH_CHG)), k(0.6, PPSH_CHG), k(0.64, nudge(PPSH_CHG, [0, -0.005, 0], [0, 0, -1.2], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
  parts: { action: [k(0, { pos: Z }), k(0.12, { pos: [1.3, 0, 0], ease: 'out' }), k(0.34, { pos: [1.3, 0, 0] }), k(0.44, { pos: [-0.25, 0, 0], ease: 'out' }), k(0.48, { pos: Z, ease: 'in' })] },
  events: [k(0.42, { sound: 'charge' })],
  hands: { R: [k(0, { at: 'rest', pose: 'trigger' }), k(0.2, { at: 'chargeR', pose: 'hook' }), k(0.34, { at: 'chargeR' }), k(0.44, { at: 'chargeR', ease: 'out' }), k(0.48, { at: 'chargeR' }),
    k(0.54, { at: 'chargeR', off: [0, -1.6, 1.2], pose: 'open' }), k(0.8, { at: 'rest', pose: 'trigger' })] },
};
// every shot: the bolt (and its handle) runs home and back (about 60 ms a round at 1000 rpm: the clip lasts one round)
const ppshShot = { grip: true, gun: [k(0, { pos: Z, rot: Z })], parts: { action: [k(0, { pos: Z }), k(0.3, { pos: PPSH_FWD, ease: 'in' }), k(0.42, { pos: PPSH_FWD }), k(1, { pos: Z, ease: 'out' })] } };
// ------------------------------------------------------------------ 0.600 pre.1 (v053-mp40): MP40, 32-round stick magazine, cocking handle on the LEFT
// Open bolt without a hold-open, like the Thompson: after the last round the bolt is forward on an empty chamber. Empty reload: the left
// thumb presses the release button on the left of the magazine housing, the magazine is pulled straight down, the full one pushed up
// until the catch clicks (the Thompson magazine keys: tommyMagKeys), then the left hand goes up to the cocking handle on the left of the
// receiver tube and pulls it fully back (the sear holds the bolt; the model's rest pose has the handle forward, so it eases forward in
// the last 8 %, as on the Thompson). Tactical reload: the bolt is already held back, so only the magazine changes (tommy-mag-tactical).
// Unjam: pull the handle back and let it go, as on the Lewis gun. Shot: the handle is part of the bolt and runs back and forward with it
// on every round (the open slot on the left of the tube).
const MP40_CHG = { pos: [0.08, 0.01, -0.05], rot: [18, 9, 5] };      // rolled left, muzzle up a little: the left side of the tube faces the eye (as LEWIS_CHG)
const MP40_BACK = [-4.3, 0, 0];                                       // cocking-handle stroke along the slot (x 16.17 -> 11.87)
// letting go of the handle: the hand goes straight from the handle back to the magazine housing. The Lewis gun's separate open-hand
// let-go key (off [0.4, -1.4, -0.8], pose open) put the fingers up over the tube, in the line of sight, because the MP40's handle is
// high on the tube (AutoShot round 2).
const mp40MagEmpty = (() => {
  const m = tommyMagKeys(0.05, 0.6);
  return {
    gun: [k(0, { pos: Z, rot: Z }), k(0.1, Object.assign({ ease: 'out' }, TOMMY_MAG)), k(0.51, TOMMY_MAG), k(0.53, nudge(TOMMY_MAG, [0, 0.006, 0], [0, 0, 1.5], { ease: 'out' })), k(0.57, TOMMY_MAG),
      k(0.66, Object.assign({ ease: 'inout' }, MP40_CHG)), k(0.78, MP40_CHG), k(0.8, nudge(MP40_CHG, [0, -0.005, 0], [0, 0, -1.2], { ease: 'out' })), k(0.86, MP40_CHG), k(1, { pos: Z, rot: Z })],
    parts: { mag: m.mag, action: [k(0, { pos: Z }), k(0.7, { pos: Z }), k(0.79, { pos: MP40_BACK, ease: 'out' }), k(0.92, { pos: MP40_BACK }), k(1, { pos: Z, ease: 'inout' })] },
    events: m.events.concat([k(0.78, { sound: 'charge' })]),
    hands: { L: [k(0, { at: 'rest' })].concat(m.L, [k(0.66, { at: 'chargeL', pose: 'hook' }), k(0.7, { at: 'chargeL' }), k(0.79, { at: 'chargeL', ease: 'out' }), k(0.81, { at: 'chargeL' }),
      k(0.93, { at: 'rest', pose: 'grip', ease: 'inout' })]), R: m.R },
  };
})();
const mp40Unjam = {
  gun: [k(0, { pos: Z, rot: Z }), k(0.18, Object.assign({ ease: 'out' }, MP40_CHG)), k(0.62, MP40_CHG), k(0.66, nudge(MP40_CHG, [0, -0.005, 0], [0, 0, -1.2], { ease: 'out' })), k(1, { pos: Z, rot: Z })],
  parts: { action: [k(0, { pos: Z }), k(0.3, { pos: Z }), k(0.4, { pos: MP40_BACK, ease: 'out' }), k(0.46, { pos: MP40_BACK }), k(0.56, { pos: Z, ease: 'inout' })] },
  events: [k(0.38, { sound: 'charge' })],
  hands: { L: [k(0, { at: 'rest' }), k(0.22, { at: 'chargeL', pose: 'hook' }), k(0.3, { at: 'chargeL' }), k(0.4, { at: 'chargeL', ease: 'out' }), k(0.46, { at: 'chargeL' }),
    k(0.56, { at: 'chargeL', ease: 'inout' }), k(0.74, { at: 'rest', pose: 'grip', ease: 'inout' })] },
};
const mp40Shot = { grip: true, gun: [k(0, { pos: Z, rot: Z })], parts: { action: [k(0, { pos: Z }), k(0.35, { pos: MP40_BACK, ease: 'out' }), k(1, { pos: Z, ease: 'in' })] } };

// staged reloads: the open / eject / insert clips hold their last frame (the action stays open between stages) and the next stage
// chains on without a cross-fade (ViewModelAnimator: VmClip.Hold / Chain)
const HOLD = { hold: true }, CHAIN = { chain: true }, HOLDCHAIN = { hold: true, chain: true };
const CLIPS = {
  'lever-cycle-39a': leverCycle(-1.6),
  'lever-cycle-336': leverCycle(-2.9),
  'tube-insert-front': tubeFront(),                                  // Marlin 39A: through the port at the front of the tube (v06p-hands-a)
  'tube-insert-gate': gateInsert(),                                  // Marlin 336: thumbed nose first through the loading gate (v06p-hands-a)
  'break-open': Object.assign(breakOpen, HOLD),
  'break-insert-r': Object.assign(breakInsertR('shell', 'shellR'), HOLDCHAIN),    // v06p-hands-a: right hand (was breakInsert(0), left hand)
  'break-insert-l': Object.assign(breakInsertR('shell2', 'shell2R'), HOLDCHAIN),  // v06p-hands-a (was breakInsert(-0.94))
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
  'tommy-drum-empty': tommyDrumEmpty,   // v052-heavy
  'tommy-drum-tactical': tommyDrumTactical,
  // 0.520
  'lewis-pan-empty': lewisPanEmpty,
  'lewis-pan-tactical': lewisPanTactical,
  'lewis-unjam': lewisUnjam,
  'lewis-shot': lewisShot,
  // 0.520 (v052-303)
  'smle-bolt-cycle': smleCycle,
  'smle-bolt-open': Object.assign(smleOpen, HOLD),
  'smle-charger-insert': Object.assign(smleInsert, HOLDCHAIN),
  'smle-bolt-close': Object.assign(smleClose, CHAIN),
  // 0.600 pre.1 (v053-ppsh)
  'ppsh-drum-empty': ppshDrumEmpty,
  'ppsh-drum-tactical': ppshDrumTactical,
  'ppsh-unjam': ppshUnjam,
  'ppsh-shot': ppshShot,
  // 0.600 pre.1 (v053-mp40)
  'mp40-mag-empty': mp40MagEmpty,
  'mp40-unjam': mp40Unjam,
  'mp40-shot': mp40Shot,
  // 0.600 pre.1 (v053-mauser)
  'k98-bolt-cycle': k98Cycle,
  'k98-bolt-open': Object.assign(k98Open, HOLD),
  'k98-clip-insert': Object.assign(k98Insert, HOLDCHAIN),
  'k98-bolt-close': Object.assign(k98Close, CHAIN),
};

// ------------------------------------------------------------------ per-gun wiring (only these keys; anchors / poses / sight are left alone)
const NOMAG = { reloadEmpty: null, reloadTactical: null };
const GUNS = {
  marlin39a: {
    // v051-hands3: stock = the butt stock behind the wrist (comb, butt, belly, plates); at the cheek-weld ADS eye (v06g-viewmodel-seed.js,
    // eye over the comb) it tilts 12 deg down about the comb nose as the ADS weight passes 0.5, so the comb (0.66 u under the sight line,
    // the cheek rests on it) stays below the near clip plane instead of showing cut open at the bottom of the screen
    parts: { lever: ['lever*'], action: ['bolt'], shell: ['round_load*'], stock: ['stock_comb', 'stock_butt', 'stock_belly', 'butt_plate', 'butt_spacer'] },
    pivots: { lever: [13.2, 4, 8], stock: [10.25, 3.5, 8] },
    adsParts: { stock: { rot: [0, 0, 12], from: 0.5 } },
    clips: Object.assign({ cycle: 'lever-cycle-39a', pumpRack: 'lever-cycle-39a', shellInsert: 'tube-insert-front' }, NOMAG),
    // v06p-hands-a: held up by the wrist, muzzle high and left, pulled back towards the body, rolled so the port (right side) faces up:
    // the front of the tube comes into the left hand's reach (was [0.06, -0.02, 0] / [20, 32, 4]: the port 25 cm out of reach)
    shellPose: { pos: [-0.1, -0.2, 0], rot: [-50, 50, 20] },
  },
  marlin336: {
    parts: { lever: ['lever*'], action: ['bolt', 'bolt_b'], shell: ['round_load*'] },
    pivots: { lever: [13.35, 3.75, 8] },
    clips: Object.assign({ cycle: 'lever-cycle-336', pumpRack: 'lever-cycle-336', shellInsert: 'tube-insert-gate' }, NOMAG),
    // v06p-hands-a: rolled further left with the muzzle raised, so the gate (right side) faces the camera and the right hand, which loads
    // (was [0.06, 0.03, -0.04] / [-45, 20, 5], made for the left hand reaching over)
    shellPose: { pos: [0, -0.05, -0.05], rot: [-60, 0, 20] },
  },
  win21: {
    parts: { barrels: ['barrel*', 'forend*'], topLever: ['top_lever*'], shell: ['shell_load', 'shell_load_head'], shell2: ['shell_load2', 'shell_load2_head'] },
    parents: { shell: 'barrels', shell2: 'barrels' },
    pivots: { barrels: [17.05, 5.03, 8], topLever: [13.1, 6.0, 8] },   // v06p-win21: the hinge pin (photo: x 17.05, 1.0 u under the bore) and the lever pivot (front of the lever, on the tang)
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
    parts: { action: ['bolt_body*', 'bolt_shroud*', 'bolt_safety'], boltHandle: ['bolt_stem', 'bolt_knob'], shell: ['round_load*'] },   // v051-art-pack2: bolt_shroud*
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
    attachClips: { 'attachment-drum50': { reloadEmpty: 'tommy-drum-empty', reloadTactical: 'tommy-drum-tactical' } },   // v052-heavy
    emptyLock: { action: TOMMY_BACK },            // v0.700: an empty box magazine holds the bolt open ...
    noHoldOpen: ['attachment-drum50'],            // ... a drum does not
    sounds: { magout: 'thompson-magout', magin: 'thompson-magin' },
  },
  // 0.520: the Lewis gun (pan magazine: the centre block and the turning drum; pivot = the magazine post)
  lewis: {
    parts: { mag: ['pan_*'], drum: ['drum*'], action: ['charging_handle*'] },
    parents: { drum: 'mag' },
    pivots: { mag: [17, 6.56, 8], drum: [17, 6.56, 8] },
    clips: { reloadEmpty: 'lewis-pan-empty', reloadTactical: 'lewis-pan-tactical', unjam: 'lewis-unjam', shot: 'lewis-shot' },
    sounds: { magout: 'lewis-panoff', magin: 'lewis-panon' },
  },
  // 0.520 (v052-303): the Lee-Enfield SMLE (bolt as on the Model 70; shell = the five rounds of a charger, charger = the brass clip)
  smle: {
    parts: { action: ['bolt_body*', 'bolt_cock*'], boltHandle: ['bolt_stem', 'bolt_knob*'], shell: ['round_load*'], charger: ['charger_clip'] },
    parents: { boltHandle: 'action' },
    pivots: { boltHandle: [10.6, 5.75, 8] },
    clips: Object.assign({ cycle: 'smle-bolt-cycle', reloadOpen: 'smle-bolt-open', shellInsert: 'smle-charger-insert', reloadClose: 'smle-bolt-close', unjam: 'bolt-unjam' }, NOMAG),
    sounds: { open: 'bolt-open', close: 'bolt-close' },
  },
  // 0.600 pre.1 (v053-ppsh): the PPSh-41 (mag = the drum, action = the cocking handle; rest = cocked, emptyLock = the bolt home)
  ppsh: {
    parts: { mag: ['drum*'], action: ['charging_handle*'] },
    pivots: { mag: [16.12, 3.27, 8] },
    clips: { reloadEmpty: 'ppsh-drum-empty', reloadTactical: 'ppsh-drum-tactical', unjam: 'ppsh-unjam', shot: 'ppsh-shot' },
    sounds: { magout: 'ppsh-drumout', magin: 'ppsh-drumin' },
    emptyLock: { action: PPSH_FWD },
  },
  // 0.600 pre.1 (v053-mp40): the MP40 (mag = magazine, action = the cocking handle on the left; tactical reload = the Thompson clip)
  mp40: {
    parts: { mag: ['mag', 'mag_base'], action: ['charging_handle*'] },
    clips: { reloadEmpty: 'mp40-mag-empty', reloadTactical: 'tommy-mag-tactical', unjam: 'mp40-unjam', shot: 'mp40-shot' },   // sounds: the smg defaults (magout-smg, magin-smg, charge-smg)
  },
};
// 0.600 pre.1 (v053-54r) Mosin-Nagant M91/30: the SMLE charger clips (ReloadStages.BoltCharger, one 5-round stripper clip) with the Mosin bolt:
// the straight handle stands out level (6 deg droop) and lifts 90 deg (cock on opening), the knob 1.78 u from the bore axis turns from
// -6 to +84 deg -> offset [0, 1.96, -1.58]; the bolt runs back 3.0 u so its face (x 12.5) clears the clip guides (x 13.55-14.05).
const MOSIN_LIFT = -90, MOSIN_KNOB = [0, 1.96, -1.58];
const mosinClip = (c) => JSON.parse(JSON.stringify(c), (key, v) => {
  if (Array.isArray(v) && v.length === 3 && v[0] === SMLE_LIFT && v[1] === 0 && v[2] === 0) return [MOSIN_LIFT, 0, 0];
  if (Array.isArray(v) && v.length === 3 && v.every((x, i) => x === SMLE_KNOB[i])) return MOSIN_KNOB.slice();
  return v;
});
CLIPS['mosin-bolt-cycle'] = mosinClip(smleCycle);
CLIPS['mosin-bolt-open'] = mosinClip(smleOpen);
CLIPS['mosin-charger-insert'] = mosinClip(smleInsert);
CLIPS['mosin-bolt-close'] = mosinClip(smleClose);
// v053-54r: the SVD's magazine changes are the AK-47 clips (right hand on the charging handle) with a gentler gun track: the long gun
// rolled 38-41 deg brought the deep thumbhole stock up into the lower right of the view and hid the magazine well (AutoShot round 1).
// Roll (x) x SVD_ROLL, yaw / pitch x 0.8, lift x 0.6; the part, hand and sound tracks are the originals.
const SVD_ROLL = 0.55;
const svdSoft = (name) => (vm) => { const c = vm.clips[name]; if (!c) throw new Error('clip ' + name + ' not found');
  const o = JSON.parse(JSON.stringify(c));
  o.gun = o.gun.map((k) => Object.assign({}, k, k.rot ? { rot: [k.rot[0] * SVD_ROLL, k.rot[1] * 0.8, k.rot[2] * 0.8] } : {}, k.pos ? { pos: [k.pos[0], k.pos[1] * 0.6, k.pos[2]] } : {}));
  return o; };
CLIPS['svd-mag-empty'] = svdSoft('mag-empty-rr');
CLIPS['svd-mag-tactical'] = svdSoft('mag-tactical');
GUNS.mosin = {
  parts: { action: ['bolt_body*', 'bolt_cock*'], boltHandle: ['bolt_stem', 'bolt_knob*'], shell: ['round_load*'], charger: ['charger_clip'] },
  parents: { boltHandle: 'action' },
  pivots: { boltHandle: [13.35, 5.75, 8] },
  clips: Object.assign({ cycle: 'mosin-bolt-cycle', reloadOpen: 'mosin-bolt-open', shellInsert: 'mosin-charger-insert', reloadClose: 'mosin-bolt-close', unjam: 'bolt-unjam' }, NOMAG),
  sounds: { open: 'bolt-open', close: 'bolt-close' },
};
// 0.600 pre.1 (v053-mauser): the Mauser Kar98k (the sleeve, cocking piece and safety ride back with the bolt but do not turn; the handle turns)
GUNS.kar98k = {
  parts: { action: ['bolt_body*', 'bolt_sleeve*', 'bolt_cock*', 'bolt_safety*'], boltHandle: ['bolt_stem*', 'bolt_knob*'], shell: ['round_load*'], charger: ['charger_clip*'] },
  parents: { boltHandle: 'action' },
  pivots: { boltHandle: [11.1, 5.6, 8] },
  clips: Object.assign({ cycle: 'k98-bolt-cycle', reloadOpen: 'k98-bolt-open', shellInsert: 'k98-clip-insert', reloadClose: 'k98-bolt-close', unjam: 'bolt-unjam' }, NOMAG),
  sounds: { open: 'bolt-open', close: 'bolt-close' },
};
// v0.700: the sawn-off Winchester 21 is the same gun 7.6 u further back (tools/modelgen/gen-v06g.js SAW_DX): the same parts, clips and pivots
GUNS.sawnoff = Object.assign({}, GUNS.win21, { pivots: { barrels: [9.45, 5.03, 8], topLever: [5.5, 6, 8] } });
// v0.700: the TT-33 (the pistol clips; the slide holds open on the empty magazine; the hammer rides back a little with nothing to show)
GUNS.tt33 = { parts: { mag: ['mag_baseplate', 'mag_body'], action: ['slide', 'slide_front', 'slide_top', 'slide_heel', 'slide_bushing', 'slide_plug', 'sight_front', 'sight_rear*'] } };
// v0.700: the MG 42 (the belt clips of the M249: cover up, drum off, drum on, belt in, cover down, cocking handle on the right)
GUNS.mg42 = {
  parts: { box: ['belt_*'], lid: ['feed_cover*'], action: ['charging_handle', 'charging_knob'] },
  pivots: { lid: [18.6, 5.8, 8] },
  clips: { unjam: 'unjam-rr' },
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
// v052-heavy: the bipod guns get two more parts (the legs), their hinge pivots and the deployed pose (bipodParts; tools/datagen/gen-v052-heavy.js).
// The pack guns (BAR, Lewis) own these keys here; the M249 is not a pack gun, so its bipod keys are merged into its hand-written entry.
const HEAVY = require('../datagen/gen-v052-heavy.js');
const HEAVY_MERGED = [];
for (const id of Object.keys(HEAVY.BIPOD)) {
  const b = HEAVY.vmBipod(id);
  if (GUNS[id]) { const g = GUNS[id]; g.parts = Object.assign({}, g.parts, b.parts); g.pivots = Object.assign({}, g.pivots, b.pivots); g.bipodParts = b.bipodParts; }
  else HEAVY_MERGED.push([id, b]);
}
const OWNED = ['parts', 'parents', 'pivots', 'clips', 'sounds', 'shellPose', 'emptyLock', 'emptyHide', 'noHoldOpen', 'adsParts', 'bipodParts', 'attachClips'];   // v051-hands3: adsParts; v052-heavy: bipodParts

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
  for (const [id, b] of HEAVY_MERGED) {   // v052-heavy: additive (only the bipod keys of a gun this script does not own)
    const g = vm.guns[id];
    if (!g) throw new Error('guns.' + id + ' not found');
    g.parts = Object.assign({}, g.parts, b.parts); g.pivots = Object.assign({}, g.pivots, b.pivots); g.bipodParts = b.bipodParts;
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
