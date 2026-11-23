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
  hands: { L: [k(0, { at: 'rest', off: [3.2, 1.6, -1.6] }), k(0.3, { at: 'rest', off: [5.8, 2.6, -1.4], pose: 'open' }), k(0.45, { at: 'rest', off: [4.6, 2.6, -1.4], ease: 'out' }), k(0.68, { at: 'rest', off: [5.8, 2.6, -1.4] }), k(1, swH({ off: SW_FROM, pose: 'pinch' }))] },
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
  parts: { crane: [k(0, { rot: CRANE }), k(0.12, { rot: CRANE }), k(0.5, { rot: Z, ease: 'in' })] },
  events: [k(0.48, { sound: 'revolver-close' })],
  hands: { L: [k(0, swH({ off: SW_FROM, pose: 'open' })), k(0.3, { at: 'rest', off: [3, 2.2, -2.4], pose: 'grip' }), k(0.5, { at: 'rest', off: [2.4, 1.2, -0.6] }), k(0.85, { at: 'rest' })] },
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

// ------------------------------------------------------------------ en-bloc (M1 Garand): op rod 3.3 back when empty, the clip pings out / is thumbed in
const G_BACK = [-3.3, 0, 0];
// v06g-polish: the reload is framed like a real M1 load. The rifle comes forward and rolls its top towards the eye (G_TILT), so the open
// receiver and the op rod handle face the camera; the right hand comes in from above-right with the clip, the thumb presses it down
// (RPRESS: the chargeR hand turned so the fingers point forward over the receiver, palm down; H_LIPS / H_IN are wrist offsets from that
// anchor, which rides on the op rod), the hand clears up and to the right, then the op rod slams home. Before, the hand was a fist turned
// over the receiver 0.3 blocks from the eye.
const RPRESS = [0, -60, 0];
const G_TILT = { pos: [0.1, 0.03, -0.08], rot: [-25, 8, 8] };
const H_LIPS = [-0.5, 2, 0.6];
const G_CLIP_FROM = [1, 4, 3], G_CLIP_LIPS = [0, 1.6, 0];
const H_FROM = addv(H_LIPS, subv(G_CLIP_FROM, G_CLIP_LIPS)), H_IN = subv(H_LIPS, G_CLIP_LIPS), H_CLEAR = addv(H_IN, [0, 0.8, 6]);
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
    gun: [k(m(0), { pos: Z, rot: Z }), k(m(0.18), Object.assign({ ease: 'out' }, G_TILT)), k(m(0.55), G_TILT), k(m(0.6), nudge(G_TILT, [0, -0.008, 0], [0, 0, -1], { ease: 'out' })),
      k(m(0.78), G_TILT), k(m(0.82), nudge(G_TILT, [-0.006, 0.004, 0], [1, 0, 2], { ease: 'out' })), k(m(1), { pos: Z, rot: Z })],
    action: [k(m(0), { pos: G_BACK }), k(m(0.74), { pos: G_BACK }), k(m(0.79), { pos: Z, ease: 'in' })],
    clip: [k(m(0), { hide: true, pos: G_CLIP_FROM }), k(m(0.12), { hide: false, pos: G_CLIP_FROM }), k(m(0.42), { pos: G_CLIP_LIPS, ease: 'out' }), k(m(0.56), { pos: Z, ease: 'in' })],
    clipRounds: [k(m(0), { hide: false })],
    hands: [k(m(0), { at: 'rest' }), k(m(0.1), { at: 'chargeR', off: H_FROM, rot: RPRESS, pose: 'pinch' }), k(m(0.42), { at: 'chargeR', off: H_LIPS, rot: RPRESS, ease: 'out' }),
      k(m(0.56), { at: 'chargeR', off: H_IN, rot: RPRESS, ease: 'in' }), k(m(0.62), { at: 'chargeR', off: H_IN, rot: RPRESS }), k(m(0.72), { at: 'chargeR', off: H_CLEAR, rot: RPRESS, pose: 'open', ease: 'out' }),
      k(m(0.8), { at: 'chargeR', off: H_CLEAR, rot: RPRESS }), k(m(0.95), { at: 'rest', pose: 'trigger' })],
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
      clip: [k(0, { pos: Z, hide: false }), k(0.12, { pos: Z }), k(0.18, { pos: [-0.5, 7, 2.5], rot: [0, 0, 40], ease: 'out' }), k(0.235, { pos: [-1.5, 13, 6], rot: [15, 0, 110], hide: false }), k(0.24, { hide: true, pos: G_CLIP_FROM, rot: Z })].concat(e.clip.slice(2)),
      clipRounds: [k(0, { hide: false })],
    },
    events: [k(0.12, { sound: 'enbloc-ping' })].concat(e.events),
    hands: { R: [k(0, { at: 'rest' }), k(0.05, { at: 'chargeR', pose: 'hook' }), k(0.12, { at: 'chargeR' }), k(0.2, { at: 'chargeR', off: H_FROM, rot: RPRESS, pose: 'pinch' })].concat(e.hands.slice(2)) },
  };
}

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
    pivots: { lever: [13.2, 4, 8] },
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
  for (const [name, c] of Object.entries(CLIPS)) {
    const o = {};
    for (const k of ['hold', 'chain', 'grip', 'gun', 'parts', 'events', 'hands']) if (c[k] !== undefined) o[k] = c[k];   // v06p-pistols: grip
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
