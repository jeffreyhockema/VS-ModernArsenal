// Third-person two-handed gun poses (CoD / Battlefield look) for the seraph, solved with IK from per-category pose tables.
//
// Writes (with --write):
//   ModernArsenal/assets/modernarsenal/patches/player-tppose.json  : JSON patch adding the keyframed animations to
//        game:shapes/entity/humanoid/seraph-faceless.json (/animations/-) and their metadata to
//        game:entities/humanoid/player.json (/client/animations/-). Additive only: never replaces vanilla arrays.
//   tools/tppose/tppose.json : per gun: tpHandTransform (grip in the right hand of the aim pose), animation codes,
//        third-person FX frame; read by tools/shapepreview/derive-transforms.js.
// Without --write it prints the solve errors. `node tools/tppose/gen-tppose.js --render` also renders emulator previews into
// tools/tppose/out/ (front / side / back / top for every state), see render.js.
//
// The gun is rigid in the right hand (one tpHandTransform per gun for every state), so every state solves the right arm for the
// SAME hand-to-gun relation: the aim pose fixes it (position-only IK with a relaxed wrist), the other states solve position +
// orientation (wrist = ItemAnchor rotation absorbs the rest). The left hand is solved for position only (the handguard, the
// magwell during reloads, the right hand for pistols).
'use strict';
const fs = require('fs'), path = require('path');
const L = require('./lib.js');
const ACTIONS = require('./actions.js');   // v052-gaps
const { E, SV, M, D2R } = L;
const A = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal');
const OUT = path.join(__dirname, 'out');
const r3 = v => Math.round(v * 1000) / 1000, r2 = v => Math.round(v * 100) / 100;

// Element weight of the arm elements (AddAverage). The idle animation (weight 1) still runs, so an arm gets W/(W+1) of the
// keyframe; the solver bakes that factor in. Walk (1) / sprint (2) arm swings are suppressed to < 1 %.
const ARM_W = 500;
const BW = ARM_W / (ARM_W + 1);

// ------------------------------------------------------------------ guns
// group: animation set. scale: tpHandTransform scale (0.5 = true size; pistols 0.66 like before, readable in third person).
// left: support-hand point on the gun [x, y] (shape units, bottom of the handguard / forend / tube); mag: magwell point.
// Third-person size: shapes are modelled at 0.5 = true size, but the blocky seraph (big head, thick arms) makes true-size guns read as
// toys, so guns are drawn bigger than true size.
// v060-fix-back: ONE factor for every long gun (0.62 = 1.24x true) so drawn lengths keep the real order (the old per-class factors drew
// an M249 shorter than an R870 and a Kar98k shorter than a Garand); pistols 0.8 (1.6x, small guns need more to read in a fist).
const TP_LONG = 0.62, PS = 0.8, SMG = TP_LONG, RIF = TP_LONG, SNP = TP_LONG, BAR = TP_LONG, LMG = TP_LONG, RPG = TP_LONG;
const GUNS = {
  m1911: { group: 'pistol', scale: PS }, m9: { group: 'pistol', scale: PS }, deagle: { group: 'pistol', scale: PS },
  mp5: { group: 'smg', scale: SMG, left: [17.0, 6.2], mag: [13.4, 4.4] },
  ump45: { group: 'smg', scale: SMG, left: [17.0, 6.8], mag: [13.0, 5.7] },
  m4a1: { group: 'rifle', scale: RIF, left: [19.0, 6.5], mag: [14.7, 4.4] },
  ak47: { group: 'rifle', scale: RIF, left: [18.0, 4.8], mag: [13.1, 4.0] },
  scarh: { group: 'rifle', scale: RIF, left: [21.5, 5.3], mag: [15.0, 4.0] },
  r870: { group: 'shotgun', scale: RIF, left: [20.5, 5.3], mag: [13.0, 5.0] },
  spas12: { group: 'shotgun', scale: RIF, left: [19.5, 5.8], mag: [12.0, 5.8] },
  m40a3: { group: 'sniper', scale: SNP, left: [20.0, 3.0], mag: [17.3, 2.7] },
  barrett: { group: 'barrett', scale: BAR, left: [23.0, 5.6], mag: [15.6, 3.8] },
  m249: { group: 'lmg', scale: LMG, left: [24.5, 6.0], mag: [20.0, 3.4] },
  rpg7: { group: 'rpg', scale: RPG, left: [28.0, 4.3], mag: [36.0, 5.0], ref: [14.0, 4.0] },
  // v06-launchers: M79, a shouldered long gun with its own group (LONG tables) so the shotgun / rifle group averages stay as they are;
  // left hand under the forend, reload hand at the breech (the round goes in from behind the tipped barrel)
  m79: { group: 'gl', scale: RIF, left: [16.0, 3.75], mag: [12.0, 6.5] },
  // v06g-gunpack: the 1915+ gun pack. New groups (not the shared rifle / smg / pistol ones) so that the poses and hand transforms of the
  // existing guns do not move. Hand points [x, y] from the shapes (forend underside + 2 u, loading spot); first cut, phase 2b tunes them.
  // v06g-poses: the four wrist-stock long guns share 'hunt'. Their hand points are chosen ON each gun so that, relative to the grip and at
  // the drawn scale, they are the same for all four (the animation is shared): left hand under the forend 0.42 blocks ahead of the grip
  // (forend underside + 2 u, the existing convention), reload hand at the receiver side 0.17 blocks ahead of the grip at grip height.
  // That takes the per-gun hand error from 1.0-5.7 cm (hold / aim) and 2-22 cm (reload: the 39A loads at the muzzle end) to under 1 cm.
  // The Model 70 (sniper scale, pistol-grip stock, grip 1.3 u lower) and the BAR (LMG scale, magazine reload) got their own groups.
  marlin39a: { group: 'hunt', scale: RIF, left: [19.25, 5.85], mag: [13.0, 5.56] },
  marlin336: { group: 'hunt', scale: RIF, left: [18.88, 5.6], mag: [12.63, 5.48] },
  win21: { group: 'hunt', scale: RIF, left: [21.0, 6.1], mag: [14.75, 5.95] },   // v06p-win21: new stock_wrist and forend: same offsets from the grip as the Marlins and the Garand (left 10.5 u ahead and 0.36 u under the grip height, reload hand 4.25 u ahead)
  garand: { group: 'hunt', scale: RIF, left: [20.0, 6.0], mag: [13.75, 5.89] },
  model70: { group: 'm70', scale: SNP, left: [21.0, 5.25], mag: [13.9, 5.5] },
  smle: { group: 'm70', scale: SNP, left: [18.0, 5.45], mag: [13.6, 3.75] },   // v052-303: Lee-Enfield, hand under the fore-end behind the rear sight
  mosin: { group: 'm70', scale: SNP, left: [18.5, 5.45], mag: [13.8, 3.75] },   // v053-54r: Mosin-Nagant, held as the SMLE (same grip-to-hand offsets)
  svd: { group: 'sniper', scale: SNP, left: [19.5, 5.5], mag: [14.6, 3.0] },     // v053-54r: SVD, with the M40A3 (pistol grip, scope, hand under the handguard)
  kar98k: { group: 'k98', scale: SNP, left: [18.9, 5.3], mag: [13.2, 6.0] },   // v053-mauser: own group (keeps the m70 values); hand under the handguard at the rear sight, the reload hand at the clip guide   // v052-303: Lee-Enfield, hand under the fore-end behind the rear sight
  bar: { group: 'bar', scale: LMG, left: [23.0, 6.5], mag: [14.6, 5.0] },
  // 0.520 Lewis: own group (pistol grip under a long receiver, the support hand under the rear of the radiator casing, the reload hand on the pan on top)
  lewis: { group: 'lewis', scale: LMG, left: [23.0, 5.4], mag: [17.0, 7.8] },
  // v06g-poses: the Thompson (860 mm, AK-sized) at the rifle scale instead of the SMG one, hand higher on the vertical grip and 0.3 u back
  // (the left arm ran out of reach at aim: 5.0 cm short)
  thompson: { group: 'tommy', scale: RIF, left: [19.8, 6.5], mag: [13.35, 4.5] },
  sw27: { group: 'revolver', scale: PS },
  // 0.600 pre.1 (v053-ppsh) PPSh-41: own group (wrist stock, the support hand under the short fore-end, the reload hand on the drum below)
  ppsh: { group: 'ppsh', scale: RIF, left: [13.2, 5.4], mag: [16.1, 3.6] },
};
// v06p-hands-a: the Marlins' hand points re-chosen after the v06p model passes (new wrists / forends, the 336 reworked by v06p-photo2):
// their left-hand and reload offsets from the grip now equal the mean of the Win 21's and the Garand's, so the shared 'hunt' animation
// holds all four within half a centimetre again (they had drifted to 1.4 cm (39A) and 2.0-2.2 cm (336))
Object.assign(GUNS.marlin39a, { left: [19.5, 5.96], mag: [13.25, 5.8] });
Object.assign(GUNS.marlin336, { left: [18.5, 5.14], mag: [12.25, 4.99] });
// 0.600 pre.1 (v053-mp40): the MP40 (833 mm, Thompson-sized: rifle scale), own group so no other gun's pose moves; the left hand round the
// magazine housing (x 18.4, hand point 5.75 = 2 u under the bore), the reload hand on the magazine below it
GUNS.mp40 = { group: 'mp40', scale: RIF, left: [18.4, 7.75], mag: [18.4, 6.25] };
// v0.700: follow = the gun uses its group's animations without moving them (it is left out of the group's average). The TT-33 is held like the
// other pistols; the sawn-off Winchester 21 like the full gun (ref = where its butt would be, so the same hands hold it). The MG 42 has its own
// group: the reload hand on the belt drum, 5 u nearer the grip than the M249's box.
GUNS.tt33 = { group: 'pistol', scale: PS, follow: true };
GUNS.sawnoff = { group: 'hunt', scale: RIF, left: [13.4, 6.1], mag: [7.15, 5.95], ref: [-7.6, 4.7], follow: true, drawLike: 'pistol' };
GUNS.mg42 = { group: 'mg42', scale: LMG, left: [21.0, 5.9], mag: [16.8, 3.4] };
const GRIP_ELEMS = ['pistol_grip', 'grip_frame', 'stock_wrist', 'grip_rear'];

// ------------------------------------------------------------------ pose tables (body frame: [right, up, forward] blocks)
// ref: where the gun's reference point goes (long guns: the butt pad centre; pistols: the grip; RPG: the tube bottom under
//      the heat guard, i.e. the shoulder contact). yaw (+ = muzzle to the left), pitch (+ = up), roll (+ = cant top to the right).
// poleR / poleL: preferred elbow directions. left: 'gun' (support point), 'mag' (magwell), 'grip' (pistols: over the right
// hand), null = the left arm is not keyed (free: the vanilla walk / sprint arm swing). add: Add-mode offsets (head, neck,
// torso; rx = roll (+ left), ry = yaw (+ left), rz = pitch (+ down)).
const LONG = {
  aim: { ref: [0.115, 1.475, 0.07], yaw: 2, pitch: 0, roll: 0, poleR: [0.9, -0.7, -0.2], poleL: [-0.3, -1, 0], left: 'gun',
         add: { Head: { rotationX: -10, rotationZ: 9 }, Neck: { rotationZ: 3 }, UpperTorso: { rotationY: -6 } } },
  hold: { ref: [0.12, 1.43, 0.06], yaw: 14, pitch: -24, roll: 4, poleR: [0.6, -1, -0.2], poleL: [-0.2, -1, 0.1], left: 'gun',
          add: { UpperTorso: { rotationY: -4 } } },
  sprint: { ref: [0.2, 1.3, 0.08], yaw: 48, pitch: -36, roll: -18, poleR: [0.6, -1, -0.4], poleL: [-0.4, -1, -0.2], left: 'gun',
            add: { UpperTorso: { rotationY: -10 } } },
  reload: { ref: [0.13, 1.4, 0.12], yaw: 16, pitch: -10, roll: 22, poleR: [0.6, -1, -0.2], poleL: [-0.3, -1, 0.1], left: 'mag',
            add: { Head: { rotationZ: 12, rotationY: 4 }, UpperTorso: { rotationY: -4 } } },
};
const GROUPS = {
  pistol: {
    aim: { ref: [0.03, 1.56, 0.78], yaw: 1, pitch: 0, roll: 0, poleR: [0.5, -1, 0], poleL: [-0.5, -1, 0], left: 'grip',
           add: { Head: { rotationZ: 6 }, UpperTorso: { rotationZ: 4 } } },
    hold: { ref: [0.04, 1.16, 0.5], yaw: 4, pitch: -42, roll: 0, poleR: [0.4, -1, -0.2], poleL: [-0.4, -1, -0.2], left: 'grip', add: { Head: { rotationZ: 6 } } },
    sprint: { ref: [0.17, 1.33, 0.2], yaw: 10, pitch: 68, roll: -10, poleR: [0.5, -1, -0.4], poleL: null, left: null, add: {} },
    reload: { ref: [0.05, 1.35, 0.32], yaw: 18, pitch: 10, roll: 30, poleR: [0.5, -1, -0.3], poleL: [-0.5, -1, -0.2], left: 'mag',
              add: { Head: { rotationZ: 12 } } },
  },
  smg: LONG, rifle: LONG, shotgun: LONG, sniper: LONG, barrett: LONG, lmg: LONG, gl: LONG,   // v06-launchers: gl
  rpg: {
    aim: { ref: [0.215, 1.585, 0.02], yaw: 2, pitch: 0, roll: 0, poleR: [0.8, -1, -0.2], poleL: [-0.3, -1, 0], left: 'gun',
           add: { Head: { rotationX: -4, rotationZ: 5 }, UpperTorso: { rotationY: -4 } } },
    hold: { ref: [0.215, 1.585, 0.0], yaw: 4, pitch: 16, roll: 0, poleR: [0.7, -1, -0.2], poleL: [-0.3, -1, 0.1], left: 'gun', add: {} },
    sprint: { ref: [0.22, 1.585, -0.02], yaw: 4, pitch: 40, roll: 0, poleR: [0.6, -1, -0.2], poleL: null, left: null, add: {} },
    reload: { ref: [0.16, 1.15, 0.15], yaw: 30, pitch: 30, roll: 0, poleR: [0.6, -1, -0.3], poleL: [-0.4, -1, 0], left: 'mag', add: {} },
  },
};
GROUPS.hunt = LONG; GROUPS.tommy = LONG; GROUPS.revolver = GROUPS.pistol;   // v06g-gunpack
GROUPS.m70 = LONG; GROUPS.bar = LONG; GROUPS.lewis = LONG;   // v06g-poses
GROUPS.ppsh = LONG;   // 0.600 pre.1
GROUPS.mp40 = LONG;   // v053-mp40
GROUPS.k98 = LONG;   // v053-mauser: the Kar98k (own group so the m70 values of the Model 70 / SMLE stay)
GROUPS.mg42 = LONG;   // v0.700
const STATES = ['aim', 'hold', 'sprint', 'reload'];
const animCode = (state, group) => `ma-${state}-${group}`;

// ------------------------------------------------------------------ gun geometry (gun-local blocks after scale, rel. to ref)
function gunGeo(id) {
  const g = GUNS[id];
  const tris = E.tesselate(E.loadShape('modernarsenal:item/gun/' + id), { domain: 'modernarsenal' });
  const s = g.scale, u = v => v / 16 * s;      // shape units -> blocks at scale
  let grip = null;
  for (const n of GRIP_ELEMS) {
    const sel = tris.filter(t => t.name === n); if (!sel.length) continue;
    const b = E.bounds(sel); grip = [(b.lo[0] + b.hi[0]) / 2, b.lo[1] + (b.hi[1] - b.lo[1]) * 0.65, (b.lo[2] + b.hi[2]) / 2]; break;
  }
  const bb = E.bounds(tris);
  const zc = (bb.lo[2] + bb.hi[2]) / 2;
  // butt: centre of everything within 0.6 u of the rear
  const rear = tris.filter(t => t.p.some(p => p[0] < bb.lo[0] + 0.6 / 16)); const rb = E.bounds(rear);
  const butt = [bb.lo[0], (rb.lo[1] + rb.hi[1]) / 2, zc];
  let ref = butt;
  if (g.group === 'pistol') ref = grip;
  if (g.ref) ref = [g.ref[0] / 16, g.ref[1] / 16, zc];
  const gripB = grip;                                                        // shape blocks (unscaled)
  // support hand: below the handguard and a little to its left (the forearm comes in from the left)
  const left = g.left ? [g.left[0] / 16, (g.left[1] - 2.0) / 16, zc - 1.2 / 16]
    : [grip[0] + 0.9 / 16, grip[1] - 1.2 / 16, zc - 1.6 / 16];              // pistols: wrapped over the right hand
  const mag = g.mag ? [g.mag[0] / 16, (g.mag[1] - 1.5) / 16, zc - 1.2 / 16] : [grip[0] - 0.4 / 16, bb.lo[1] - 1.0 / 16, zc - 1.0 / 16];
  const rel = p => [(p[0] - ref[0]) * s, (p[1] - ref[1]) * s, (p[2] - ref[2]) * s];
  void u;
  return { id, tris, s, refShape: ref, gripShape: gripB, grip: rel(grip), left: rel(left), mag: rel(mag), butt: rel(butt), muzzleX: bb.hi[0] };
}
const avg = (vs) => [0, 1, 2].map(i => vs.reduce((a, v) => a + v[i], 0) / vs.length);

// ------------------------------------------------------------------ solve one group
function solveGroup(group, guns) {
  const T = GROUPS[group];
  const geo = guns.map(gunGeo);
  const lead = geo.filter(g => !GUNS[g.id].follow);   // v0.700
  const G = { grip: avg(lead.map(g => g.grip)), left: avg(lead.map(g => g.left)), mag: avg(lead.map(g => g.mag)) };
  const res = {}; let Rrel = null;
  for (const st of STATES) {
    const P = T[st];
    const Gw = SV.gunWorldRot({ yaw: P.yaw, pitch: P.pitch, roll: P.roll });
    const refW = L.bodyToWorld(P.ref);
    const at = (local) => L.add(refW, M.dir(Gw, local));
    const base = L.keysToPose({}, 1, P.add || {});
    const poleR = M.dir(M.ident(), L.bodyToWorld(P.poleR));
    let right;
    if (!Rrel) {
      right = L.solveArm('R', base, { hand: at(G.grip), pole: poleR, bw: BW, wristWeight: 4 });
      Rrel = M.mul(L.T3(right.anchorRot), L.rotOnly(Gw));            // G = Ra * Rrel
    } else {
      const want = M.mul(L.rotOnly(Gw), L.T3(Rrel));                  // Ra = G * Rrel^T
      right = L.solveArm('R', base, { hand: at(G.grip), rot: want, pole: poleR, bw: BW, wristWeight: 1 });
    }
    let left = null;
    if (P.left) {
      const tgt = P.left === 'mag' ? G.mag : G.left;                  // pistols: G.left is already "over the right hand"
      left = L.solveArm('L', Object.assign({}, base, poseOf(right.keys)), { hand: at(tgt), pole: L.bodyToWorld(P.poleL), bw: BW, wristWeight: 1 });
    }
    // per-gun left-hand error (the animation is shared by the group)
    const perGun = geo.map(g => { const tl = P.left === 'mag' ? g.mag : g.left; const d = L.len(L.sub(M.dir(Gw, L.sub(tl, g.grip)), M.dir(Gw, L.sub(P.left === 'mag' ? G.mag : G.left, G.grip)))); return { id: g.id, leftOff: r3(d) }; });
    res[st] = { P, Gw, refW, right, left, perGun };
  }
  return { group, geo, G, Rrel, states: res, fp: solveFp(group, Rrel) };
}
// First-person variant ("<code>-fp", used by the vanilla FP animation set): the FP hands are hidden while the custom view
// model draws the gun, but the vanilla held-item path still uses tpHandTransform in first person (rusted guns, the legacy
// fallback). So the FP right arm is solved to put the gun exactly where the old lantern-based derivation put it in first
// person (derive-transforms.js CAT hip / off), with the SAME hand-to-gun relation as third person.
const FP_CAT = { pistol: 'pistol', smg: 'smg', rifle: 'rifle', shotgun: 'shotgun', sniper: 'sniper', barrett: 'sniper', lmg: 'lmg', rpg: 'launcher', gl: 'launcher', hunt: 'rifle', tommy: 'smg', revolver: 'pistol', m70: 'rifle', bar: 'lmg', lewis: 'lmg', ppsh: 'smg', k98: 'rifle' };   // v06g-poses: m70 bar   // v06g-gunpack: hunt tommy revolver   // v06-launchers: gl
FP_CAT.mp40 = 'smg';   // v053-mp40
FP_CAT.mg42 = 'lmg';   // v0.700
const LANTERN_FP = [9, -28, -62, -30, -7, -24, 0, 0, 0, 1.3, -2.7, -4];
function solveFp(group, Rrel) {
  const C = require('../shapepreview/derive-transforms.js').CAT[FP_CAT[group]];
  const mmFp = E.playerModelMat({ fp: true });
  const pl = E.seraphPose(['idle-fp', 'holdinglanternrighthand-fp']);
  const MA = M.mul(mmFp, pl.mats.ItemAnchor); const ap = L.apOf('ItemAnchor');
  const hand = L.add(M.pt(MA, [+ap.posX / 16, +ap.posY / 16, +ap.posZ / 16]).slice(0, 3), [-C.off[0], C.off[1], C.off[2]]);
  const want = M.mul(SV.gunWorldRot(C.hip), L.T3(Rrel));
  // idle-fp offsets the arms sideways (offsetZ -7 / +7) at weight 1: negligible against ARM_W, so the base pose is empty
  const sol = L.solveArm('R', {}, { hand, rot: want, pole: [-0.6, -1, -0.3], bw: BW, wristWeight: 0.5, offsets: true, elbowW: 0.3, x0: LANTERN_FP, mm: mmFp });
  return sol;
}
function poseOf(keys) { return L.keysToPose(keys, BW); }

// ------------------------------------------------------------------ outputs
function animJson(group, st, r) {
  const els = {};
  const put = (keys) => { for (const [n, k] of Object.entries(keys)) els[n] = Object.fromEntries(Object.entries(k).map(([a, v]) => [a, r2(v)])); };
  put(r.right.keys); if (r.left) put({ UpperArmL: r.left.keys.UpperArmL, LowerArmL: r.left.keys.LowerArmL });
  for (const [n, k] of Object.entries(r.P.add || {})) els[n] = Object.assign({ rotationX: 0, rotationY: 0, rotationZ: 0 }, k);
  return { name: `Modern Arsenal ${st} ${group}`, code: animCode(st, group), quantityframes: 30, onActivityStopped: 'EaseOut', onAnimationEnd: 'Repeat',
    keyframes: [{ frame: 0, elements: els }] };
}
function metaJson(group, st, r) {
  const ew = {}, eb = {};
  const armEls = Object.keys(r.right.keys).concat(r.left ? ['UpperArmL', 'LowerArmL'] : []);
  for (const n of armEls) { ew[n] = ARM_W; eb[n] = 'AddAverage'; }
  // head / neck / torso offsets are pure Add (on top of walk, sprint, head look): not in elementWeight
  return [
    { code: animCode(st, group), animation: animCode(st, group), blendMode: 'Add', easeInSpeed: st === 'aim' ? 12 : 8, easeOutSpeed: 8, elementWeight: ew, elementBlendMode: eb },
    // first person: one right-arm pose per group (see solveFp); the left arm stays vanilla
    // (the shape animation code equals the meta code: PlayerAnimationManager.IsAnimationActive looks the "-fp" variant up by it)
    { code: animCode(st, group) + '-fp', animation: animCode(st, group) + '-fp', blendMode: 'Add', easeInSpeed: 10, easeOutSpeed: 10,
      elementWeight: { UpperArmR: ARM_W, LowerArmR: ARM_W, ItemAnchor: ARM_W }, elementBlendMode: { UpperArmR: 'AddAverage', LowerArmR: 'AddAverage', ItemAnchor: 'AddAverage' } },
  ];
}
/** tpHandTransform for one gun: its own grip pinned to the RightHand point of the aim pose, rotation = the group's Rrel. */
function handTransform(sol, g) {
  const r = sol.states.aim;
  const pose = Object.assign(L.keysToPose({}, 1, r.P.add || {}), poseOf(r.right.keys));
  const m = L.chainMats(pose, 'ItemAnchor'); const MA = m.ItemAnchor;
  const ap = L.apOf('ItemAnchor'); const apP = [+ap.posX / 16, +ap.posY / 16, +ap.posZ / 16], apR = [+ap.rotationX, +ap.rotationY, +ap.rotationZ];
  const eul = SV.eulerXYZ(sol.Rrel);
  const rot = [0, 1, 2].map(i => { let a = eul[i] - apR[i]; a = ((a + 180) % 360 + 360) % 360 - 180; return r2(a); });
  // W*o = MA*(o + s*(ap + t)) with o = grip  ->  t = (MA^-1 * handWorld - o)/s - ap ; handWorld = MA*ap (grip in the hand)
  const o = g.gripShape; const hw = M.pt(MA, apP);
  const q = M.pt(SV.inv(MA), hw);
  const t = [0, 1, 2].map(i => r3((q[i] - o[i]) / g.s - apP[i]));
  return { translation: { x: t[0], y: t[1], z: t[2] }, rotation: { x: rot[0], y: rot[1], z: rot[2] }, origin: { x: r3(o[0]), y: r3(o[1]), z: r3(o[2]) }, scale: g.s };
}

function main() {
  const write = process.argv.includes('--write');
  const byGroup = {}; for (const [id, g] of Object.entries(GUNS)) (byGroup[g.group] = byGroup[g.group] || []).push(id);
  const sols = {};
  for (const [grp, ids] of Object.entries(byGroup)) {
    const sol = sols[grp] = solveGroup(grp, ids);
    for (const st of STATES) {
      const r = sol.states[st];
      console.log(`${grp.padEnd(8)} ${st.padEnd(7)} R hand ${(r.right.handErr * 100).toFixed(1)} cm rot ${r.right.rotErr.toFixed(1)} deg elbow ${(L.len(L.sub(r.right.elbow, r.right.elbowWant)) * 100).toFixed(1)} cm` +
        (r.left ? ` | L hand ${(r.left.handErr * 100).toFixed(1)} cm elbow ${(L.len(L.sub(r.left.elbow, r.left.elbowWant)) * 100).toFixed(1)} cm` : ' | L free') +
        `  wristR ${JSON.stringify(r.right.x.slice(6, 9))} perGun ${r.perGun.map(p => p.id + ' ' + (p.leftOff * 100).toFixed(1)).join(', ')}`);
    }
  }
  for (const [grp, sol] of Object.entries(sols)) console.log(`${grp.padEnd(8)} fp      R hand ${(sol.fp.handErr * 100).toFixed(1)} cm rot ${sol.fp.rotErr.toFixed(1)} deg  x ${JSON.stringify(sol.fp.x)}`);
  const out = { _note: 'Generated by tools/tppose/gen-tppose.js. Per gun: tpHandTransform (third-person two-handed pose), animation codes, TP FX frame.', guns: {} };
  const shapeOps = [], metaOps = [];
  for (const [grp, sol] of Object.entries(sols)) {
    const fpEls = {}; for (const [n, k] of Object.entries(sol.fp.keys)) fpEls[n] = Object.fromEntries(Object.entries(k).map(([a, v]) => [a, r2(v)]));
    // Shapes are loaded on both sides (Universal). Entity types only exist as assets on the server (clients receive them from
    // the server), so the metadata patch is Server-side: a Universal one only adds "missing file" counts to the client log.
    for (const st of STATES) {
      shapeOps.push({ op: 'add', path: '/animations/-', value: { name: `Modern Arsenal ${st} ${grp} (first person)`, code: animCode(st, grp) + '-fp', quantityframes: 30, onActivityStopped: 'EaseOut', onAnimationEnd: 'Repeat', keyframes: [{ frame: 0, elements: fpEls }] }, file: 'game:shapes/entity/humanoid/seraph-faceless.json', side: 'Universal' });
      shapeOps.push({ op: 'add', path: '/animations/-', value: animJson(grp, st, sol.states[st]), file: 'game:shapes/entity/humanoid/seraph-faceless.json', side: 'Universal' });
      for (const m of metaJson(grp, st, sol.states[st])) metaOps.push({ op: 'add', path: '/client/animations/-', value: m, file: 'game:entities/humanoid/player.json', side: 'Server' });
    }
    for (const g of sol.geo) {
      out.guns[g.id] = { group: grp, tpHandTransform: handTransform(sol, g), holdAnimation: animCode('hold', grp), aimAnimation: animCode('aim', grp),
        sprintAnimation: animCode('sprint', grp), reloadAnimation: animCode('reload', grp) };
    }
  }
  // v052-gaps: one-shot actions (bayonet stab, draw from the sling / holster, stow), tools/tppose/actions.js; appended after the static
  // poses so the existing ops keep their order
  const bayonetGroups = new Set(Object.keys(require('../datagen/gen-v06-bayonet.js').BAYONET_OF).map(id => GUNS[id] && GUNS[id].group).filter(Boolean));
  const act = ACTIONS.build(sols, GROUPS, bayonetGroups);
  for (const line of act.report) console.log(line);
  shapeOps.push(...act.shapeOps); metaOps.push(...act.metaOps);
  for (const [id, g] of Object.entries(out.guns)) {
    const c = act.codes[g.group] || {}, d = act.codes[GUNS[id].drawLike] || c;   // v0.700: drawLike = drawn from the holster, not from the back
    if (c.stab) g.stabAnimation = c.stab;
    if (d.draw) g.drawAnimation = d.draw;
  }
  fs.mkdirSync(OUT, { recursive: true });
  const patch = shapeOps.concat(metaOps);
  // a key that sets one axis of a group must set all three (the game reads them all; see completeGroups in actions.js)
  for (const op of shapeOps) for (const kf of op.value.keyframes || []) for (const [el, k] of Object.entries(kf.elements)) {
    for (const g of [['offsetX', 'offsetY', 'offsetZ'], ['rotationX', 'rotationY', 'rotationZ'], ['stretchX', 'stretchY', 'stretchZ']]) {
      const n = g.filter(x => k[x] !== undefined).length;
      if (n && n < 3) throw new Error(`partial key group in ${op.value.code} frame ${kf.frame} ${el}: ${JSON.stringify(k)}`);
    }
  }
  if (write) {
    fs.writeFileSync(path.join(A, 'patches/player-tppose.json'), JSON.stringify(patch, null, 1) + '\n');
    fs.writeFileSync(path.join(__dirname, 'tppose.json'), JSON.stringify(out, null, 1) + '\n');
    console.log('written: patches/player-tppose.json (' + patch.length + ' ops), tools/tppose/tppose.json');
  }
  return { sols, out, patch };
}
if (require.main === module) main();
module.exports = { main, GUNS, GROUPS, STATES, animCode, solveGroup, gunGeo, handTransform, BW, ARM_W };
