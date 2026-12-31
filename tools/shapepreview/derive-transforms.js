// Derives every item transform of the mod from the real VS render math (vsemu.js) instead of guessing.
// Writes the SOURCE files that tools/merge/merge-transforms.js copies into the item JSON:
//   - ModernArsenal/assets/modernarsenal/config/mountpoints/<gun>.json : transforms, holdAnimation, viewModel, view (FX frames)
//   - docs/transforms-misc.json                                        : attachments, ammo, grenades, gun parts, gun kit
// Usage:  node tools/shapepreview/derive-transforms.js            (dry run: prints a summary)
//         node tools/shapepreview/derive-transforms.js --write    (writes the files, then run tools/merge/merge-transforms.js)
// Tune the pose parameters in CAT / MISC below and re-run; check the result with emu-render.js.
'use strict';
const fs = require('fs'), path = require('path');
const E = require('./vsemu.js'), S = require('./solve-transforms.js');
const M = E.M, D2R = E.D2R;
const A = path.join(E.ROOT, 'ModernArsenal/assets/modernarsenal');
const r3 = v => Math.round(v * 1000) / 1000;

// ---- 0.510 art-transforms helpers
/** Projected extent of a mesh in the 48 px GUI slot (slot centre = 24,24, VS's own -3,-1 px offset included): { lo, hi } in px. */
function guiExtent(tris, gui) {
  const tf = E.normTf(gui, 'gui'), m = E.guiMatrix(tf, 24, 24, 25.6, 1);
  let lo = [Infinity, Infinity], hi = [-Infinity, -Infinity];
  for (const t of tris) for (const q of t.p) { const v = M.pt(m, q); lo = [Math.min(lo[0], v[0]), Math.min(lo[1], v[1])]; hi = [Math.max(hi[0], v[0]), Math.max(hi[1], v[1])]; }
  return { lo, hi };
}
/** Move the icon so its projected box is centred on (24 + dx, 24 + dy) px of the slot (the solver centres the 3-D box, not the picture). */
function centreGui(tris, gui, dx = 0, dy = 0) {
  const e = guiExtent(tris, gui);
  gui.translation = { x: r3(24 + dx - (e.lo[0] + e.hi[0]) / 2), y: r3(24 + dy - (e.lo[1] + e.hi[1]) / 2), z: gui.translation.z };
  return gui;
}
/** Dropped size: raise the ground scale so the longest side is at least `blocks` long (VS draws the mesh at scale x 0.2). */
function groundAtLeast(ground, tris, blocks) {
  const b = E.bounds(tris), dim = Math.max(...[0, 1, 2].map(i => b.hi[i] - b.lo[i]));
  const need = r3(blocks / (dim * 0.2));
  if (ground.scale < need) ground.scale = need;
  return ground;
}
// Dropped-item floor (blocks, longest side): a vanilla dropped knife / hammer is about 0.6, small guns and loose items were 0.1-0.3 (1-12 px dots)
const GROUND_MIN_GUN = { pistol: 0.55, smg: 0.85, launcher: 0.85 }, GROUND_MIN_ITEM = 0.3;
// Case piles: icon size relative to the .50 BMG pile (the pile is fitted to the slot, so a .22 case looked as big as a .50 BMG case)
const CASE_FILL = 0.8, CASE_REL = { '22lr': 0.45, '9mm': 0.6, '357': 0.6, '38spl': 0.6, '45acp': 0.7, '50ae': 0.7, '556': 0.8, '762x39': 0.8, '12ga': 0.8, '762x51': 0.9, '3030': 0.9, '3006': 0.9, '50bmg': 1, '303': 0.9, '762x25': 0.6, '762x54r': 0.9, '792x57': 0.9 };
const TRAY_FILL = 0.78;   // ammo trays: a milder version, fill = 0.78 * (0.75 + 0.25 * rel)
// GUI crop at the slot top (audit P3): these three fill 0.95 of the slot and the box was centred in 3-D, not as drawn
const GUI_FILL_GUN = { mp5: 0.88, ump45: 0.88, m4a1: 0.88, mp40: 0.88 };   // v053-mp40: the butt loop was cut off at the slot's lower left (AutoShot round 1)

// ------------------------------------------------------------------ guns
const GUNS = ['m1911', 'm9', 'deagle', 'mp5', 'ump45', 'm4a1', 'ak47', 'scarh', 'r870', 'spas12', 'm40a3', 'barrett', 'm249', 'rpg7', 'm79',
  // v06g-gunpack: the 1915+ gun pack (rows 16-23)
  'marlin39a', 'win21', 'sw27', 'model70', 'marlin336', 'thompson', 'garand', 'bar', 'lewis', 'smle', 'ppsh', 'mp40', 'mosin', 'svd', 'kar98k', 'sawnoff', 'tt33', 'mg42'];   // v06-launchers: m79; 0.600 pre.1: ppsh
// hold: player animation (driven by code, see MAItemFirearm/FirearmClient). It must persist (shape animation onAnimationEnd
//   Repeat/Hold): e.g. "axeready" has onAnimationEnd EaseOut, so it fades out after one 2 s cycle and the gun would pulse.
//   holdinglanternrighthand (single static keyframe, Repeat) is the only vanilla pose with the FP right hand in the lower right.
// scale: 0.5 = true size (shapes are 32 u = 1 m)
// hip: world pose in first person (yaw toward the screen centre, muzzle pitch), off: grip offset from the hand (FP world, blocks)
// adsDist: distance eye -> rear sight while aiming (blocks); sightH: sight line height above the optic mount (shape units)
// guiFill: fraction of the 48 px slot the icon spans; ground: groundTransform scale (VS multiplies it by 0.2)
// GUI: long guns are turned about Z onto the slot diagonal (muzzle up-right) so they fill the square slot like vanilla long tools
const GZ = 32;
// v060-fix-items (audit system-icons): long guns sit steeper on the slot diagonal (40, was 32) at 0.96 fill, so the thin wood-stock rifles are drawn
// longer and a little thicker (at 32 the slot width bound them first), and every gun icon is centred as drawn (the pistols touched the slot edge).
const GZ_GUN = 40, FILL_LONG_GUN = 0.96;
const CAT = {
  pistol: { hold: 'holdinglanternrighthand', scale: 0.66, hip: { yaw: 5, pitch: 2 }, off: [0.02, 0.05, 0.0], adsDist: 0.36, sightH: 0.6, guiFill: 0.86, ground: 3.6 },
  smg: { hold: 'holdinglanternrighthand', scale: 0.5, hip: { yaw: 4, pitch: 2 }, off: [0, 0, 0], adsDist: 0.2, sightH: 1.0, guiFill: FILL_LONG_GUN, guiTiltZ: GZ_GUN, ground: 2.6 },
  rifle: { hold: 'holdinglanternrighthand', scale: 0.5, hip: { yaw: 4, pitch: 2 }, off: [0, 0, 0], adsDist: 0.2, sightH: 1.0, guiFill: FILL_LONG_GUN, guiTiltZ: GZ_GUN, ground: 2.5 },
  shotgun: { hold: 'holdinglanternrighthand', scale: 0.5, hip: { yaw: 4, pitch: 2 }, off: [0, 0, 0], adsDist: 0.26, sightH: 0.6, guiFill: FILL_LONG_GUN, guiTiltZ: GZ_GUN, ground: 2.5 },
  sniper: { hold: 'holdinglanternrighthand', scale: 0.5, hip: { yaw: 4, pitch: 2 }, off: [0, 0, 0], adsDist: 0.3, sightH: 1.5, guiFill: FILL_LONG_GUN, guiTiltZ: GZ_GUN, ground: 2.4 },
  lmg: { hold: 'holdinglanternrighthand', scale: 0.5, hip: { yaw: 4, pitch: 2 }, off: [0, 0, 0], adsDist: 0.24, sightH: 1.0, guiFill: FILL_LONG_GUN, guiTiltZ: GZ_GUN, ground: 2.4 },
  launcher: { hold: 'holdinglanternrighthand', scale: 0.5, hip: { yaw: 4, pitch: 2 }, off: [0, 0, 0], adsDist: 0.24, sightH: 1.2, guiFill: FILL_LONG_GUN, guiTiltZ: GZ_GUN, ground: 2.4 },
};
CAT.hunting = { ...CAT.rifle, sightH: 0.6 };   // v06g-gunpack: hunting rifles (marlin39a, model70, marlin336) hold like the rifle class; 'battle' (garand) falls back to rifle
const GRIP_ELEMS = ['pistol_grip', 'grip_frame', 'stock_wrist', 'grip_rear'];
// Third-person two-handed poses (tools/tppose/gen-tppose.js, run it first): per gun the tpHandTransform solved on the seraph
// with the mod's own player animations (patches/player-tppose.json) and the hold / aim / sprint / reload animation codes.
// Their "-fp" variants put the gun exactly where the lantern pose (CAT.hold/hip/off) put it in first person, so the FP
// derivations below are unchanged. Without that file the old one-handed lantern derivation is used.
const TPPOSE_FILE = path.join(E.ROOT, 'tools/tppose/tppose.json');
const TPPOSE = fs.existsSync(TPPOSE_FILE) ? JSON.parse(fs.readFileSync(TPPOSE_FILE, 'utf8')).guns : {};
const VMCFG = JSON.parse(fs.readFileSync(path.join(A, 'config/viewmodel.json'), 'utf8'));

function readJson(p) { return JSON.parse(fs.readFileSync(p, 'utf8')); }
function gunMesh(id) {
  const item = readJson(path.join(A, 'itemtypes/gun', id + '.json'));
  const tex = {}; for (const [k, v] of Object.entries(item.textures || {})) tex[k] = v.base || v;
  return { item, tris: E.tesselate(E.loadShape('modernarsenal:item/gun/' + id), { textures: tex, domain: 'modernarsenal' }) };
}
function gripPoint(tris) {
  for (const n of GRIP_ELEMS) {
    const sel = tris.filter(t => t.name === n); if (!sel.length) continue;
    const b = E.bounds(sel); return [(b.lo[0] + b.hi[0]) / 2, b.lo[1] + (b.hi[1] - b.lo[1]) * 0.65, (b.lo[2] + b.hi[2]) / 2];
  }
  throw new Error('no grip element');
}
/** tpHandTransform with an explicit origin (pivot) and a different pinned point (ADS: the rear sight). */
function solvePinned({ hold, origin, pin, worldRot, scale, target }) {
  const pose = E.seraphPose(E.fpAnims(hold, null));
  const mm = E.playerModelMat({ fp: true, follow: 1 });
  const MA = M.mul(mm, pose.mats.ItemAnchor);
  const ap = pose.elems.ItemAnchor.attachmentpoints.find(a => a.code === 'RightHand');
  const apPos = [+ap.posX / 16, +ap.posY / 16, +ap.posZ / 16], apRot = [+ap.rotationX, +ap.rotationY, +ap.rotationZ];
  const rotOnly = m => { const q = m.slice(); q[12] = q[13] = q[14] = 0; return q; };
  const Rl = M.mul(S.inv(rotOnly(MA)), worldRot);
  const eul = S.eulerXYZ(Rl);
  const r = [0, 1, 2].map(i => { let a = eul[i] - apRot[i]; a = ((a + 180) % 360 + 360) % 360 - 180; return Math.round(a * 100) / 100; });
  // W*pin = MA*(o + s*(ap + t + R*(pin - o)))  ->  t = (MA^-1*target - o)/s - ap - R*(pin - o)
  const Rm = M.RXYZ(M.ident(), (r[0] + apRot[0]) * D2R, (r[1] + apRot[1]) * D2R, (r[2] + apRot[2]) * D2R);
  const q = M.pt(S.inv(MA), target);
  const d = M.dir(Rm, [pin[0] - origin[0], pin[1] - origin[1], pin[2] - origin[2]]);
  const t = [0, 1, 2].map(i => r3((q[i] - origin[i]) / scale - apPos[i] - d[i]));
  return { translation: { x: t[0], y: t[1], z: t[2] }, rotation: { x: r[0], y: r[1], z: r[2] }, origin: { x: r3(origin[0]), y: r3(origin[1]), z: r3(origin[2]) }, scale };
}
/** The same hand pose at another scale: the grip stays put in the hand (s*(ap+t) is constant), only the gun size changes. */
function rescaleTp(tp, s2) {
  const pose = E.seraphPose(E.fpAnims('holdinglanternrighthand', null));
  const ap = pose.elems.ItemAnchor.attachmentpoints.find(a => a.code === 'RightHand');
  const P = [+ap.posX / 16, +ap.posY / 16, +ap.posZ / 16], k = tp.scale / s2, t = [tp.translation.x, tp.translation.y, tp.translation.z];
  const n = [0, 1, 2].map(i => r3((t[i] + P[i]) * k - P[i]));
  return Object.assign({}, tp, { translation: { x: n[0], y: n[1], z: n[2] }, scale: s2 });
}
/** 3x4 matrix (row-major, 12 numbers) mapping SHAPE units -> eye space (right, up, forward), blocks. */
function eyeMatrix(itemMat, eyeY) {
  const S16 = M.S(M.ident(), 1 / 16, 1 / 16, 1 / 16);
  const W = M.mul(itemMat, S16);
  // world (yaw 0, level): right = -X, up = +Y - eyeY, forward = +Z
  const E2 = [-1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, -eyeY, 0, 1];
  const m = M.mul(E2, W);
  return [m[0], m[4], m[8], m[12], m[1], m[5], m[9], m[13], m[2], m[6], m[10], m[14]].map(v => Math.round(v * 10000) / 10000);
}
function deriveGun(id) {
  const { item, tris } = gunMesh(id);
  const cat = item.attributes.firearm.category, C = CAT[cat] || CAT.rifle;   // unknown categories (e.g. "battle") use the rifle pose, like ViewModelConfig.For
  const mp = readJson(path.join(A, 'config/mountpoints', id + '.json'));
  const grip = gripPoint(tris); // tesselate() output is already in block units (shape/16)
  const eyeY = E.seraph().eyeHeight;
  // ---- hand: the third-person two-handed pose when available (see TPPOSE), else grip pinned to the lantern hand (+ small
  //      offset), muzzle forward, slight inward yaw
  const tpp = TPPOSE[id];
  const hold = tpp ? tpp.holdAnimation : C.hold;
  const anims = tpp ? { holdAnimation: tpp.holdAnimation, aimAnimation: tpp.aimAnimation, sprintAnimation: tpp.sprintAnimation, reloadAnimation: tpp.reloadAnimation, stabAnimation: tpp.stabAnimation, drawAnimation: tpp.drawAnimation } : { holdAnimation: C.hold };   // v052-gaps: stab / draw
  const tp = tpp ? tpp.tpHandTransform : S.solveHand({ ready: C.hold, grip, worldRot: S.gunWorldRot(C.hip), scale: C.scale, worldOffset: [-C.off[0], C.off[1], C.off[2]] });
  // ---- ADS: sight point on the view axis at adsDist, bore parallel to the view. Sight point = the per-gun "sight" of
  //      config/viewmodel.json (iron-sight post tip / scope axis, shape units) when present, else optic mount + sightH.
  const vmGun = (VMCFG.guns || {})[id] || {};
  const sight = vmGun.sight ? vmGun.sight.map(v => v / 16) : [mp.optic[0] / 16, (mp.optic[1] + C.sightH) / 16, mp.optic[2] / 16];
  // The held-item transform may be drawn larger than the first-person pose scale C.scale (third-person size, tools/tppose): the
  //      first-person FX frames and the sight pose stay at C.scale (the custom view model), the legacy ADS offsets use the real scale.
  const sTp = tp.scale || C.scale;
  const tpFp = Math.abs(sTp - C.scale) > 1e-6 ? rescaleTp(tp, C.scale) : tp;
  const adsFp = solvePinned({ hold, origin: grip, pin: sight, worldRot: S.gunWorldRot({ yaw: 0, pitch: 0 }), scale: C.scale, target: [0, eyeY, C.adsDist] });
  const ads = solvePinned({ hold, origin: grip, pin: sight, worldRot: S.gunWorldRot({ yaw: 0, pitch: 0 }), scale: sTp, target: [0, eyeY, C.adsDist] });
  const dE = (a, b) => { let d = a - b; d = ((d + 180) % 360 + 360) % 360 - 180; return Math.round(d * 100) / 100; };
  const vm = Object.assign({}, item.attributes.firearm.viewModel || {}, {
    adsX: r3(ads.translation.x - tp.translation.x), adsY: r3(ads.translation.y - tp.translation.y), adsZ: r3(ads.translation.z - tp.translation.z),
    adsRotX: dE(ads.rotation.x, tp.rotation.x), adsRotY: dE(ads.rotation.y, tp.rotation.y), adsRotZ: dE(ads.rotation.z, tp.rotation.z),
  });
  // ---- GUI / ground
  const gui = S.solveGui(tris, { tiltX: -8, tiltY: -18, tiltZ: C.guiTiltZ || 0, fill: GUI_FILL_GUN[id] || C.guiFill });
  centreGui(tris, gui);   // v060-fix-items: every gun (was only the GUI_FILL_GUN ones)
  const ground = S.solveGround(tris, { size: C.ground });
  groundAtLeast(ground, tris, GROUND_MIN_GUN[cat] || 0);
  // ---- FX frames (MountPoints.cs): shape units -> eye space, first person hip / ADS, third person (body yaw, no pitch)
  //      (third person: the aim pose, which is also the pose while firing)
  const fpPose = E.seraphPose(E.fpAnims(hold, null)), mmFp = E.playerModelMat({ fp: true, follow: 1 });
  const tpPose = E.seraphPose(E.tpAnims(tpp ? tpp.aimAnimation : C.hold, null)), mmTp = E.playerModelMat({ fp: false });
  const view = {
    _note: 'Generated by tools/shapepreview/derive-transforms.js. 3x4 row-major matrices: shape units -> eye space (right, up, forward) in blocks; fp* are in the first-person hand-FOV frame.',
    fpHip: eyeMatrix(E.heldItemMatrix(mmFp, fpPose, tpFp), eyeY),
    fpAds: eyeMatrix(E.heldItemMatrix(mmFp, fpPose, adsFp), eyeY),
    tp: eyeMatrix(E.heldItemMatrix(mmTp, tpPose, tp), eyeY),
  };
  return { id, cat, C, mp, gui, tp, ground, ads, vm, view, grip, anims };
}

// ------------------------------------------------------------------ misc items (helditemready pose, small items in the palm)
// key = shape path under item/; gui: 'iso' (3/4 like a block icon) or 'side'; size: max dimension in hand, blocks;
// rot: world rotation in hand (yaw/pitch/roll on top of "model +X forward"); off: FP world offset from the hand
const MISC = {
  // attachments: ground scales hand-tuned in-game in 0.3.0 QA (679f211), raw scale instead of groundBlocks
  'item/attachment/reddot': { gui: 'iso', size: 0.16, ground: 3.2 },
  'item/attachment/acog': { gui: 'iso', size: 0.2, ground: 3 },
  'item/attachment/scope': { gui: 'side', size: 0.34, ground: 2.6, guiTiltZ: GZ, guiTiltY: 30, guiTiltX: -20 },   // v0.600: on the slot diagonal like a long part, the objective lens, turrets and rings toward the viewer (was a thin black side-on line)
  'item/attachment/suppressor': { gui: 'side', size: 0.24, ground: 2.6 },
  'item/attachment/extmag': { gui: 'side', size: 0.22, ground: 2.8 },
  'item/attachment/foregrip': { gui: 'side', size: 0.14, ground: 3.2 },
  'item/attachment/laser': { gui: 'iso', size: 0.14, ground: 3.2 },
  'item/attachment/bayonet-6kh2': { gui: 'side', size: 0.3, ground: 2.6 }, 'item/attachment/bayonet-m9': { gui: 'side', size: 0.3, ground: 2.6 },   // v06-bayonet
  'item/attachment/drum50': { gui: 'side', size: 0.2, ground: 2.8, guiTiltY: 55, guiTiltX: -20 },   // v052-heavy: the Thompson drum; v0.600: three-quarter view of the key side (rim, winding key and neck show; was a flat face-on disc); v0.700: the key faces forward now
  'item/attachment/bayonet-s8498': { gui: 'side', size: 0.36, ground: 2.6 }, 'item/attachment/bayonet-p1907': { gui: 'side', size: 0.48, ground: 2.6 },   // v053-mauser
  'item/ammo/9mm': { gui: 'iso', size: 0.13, ground: 6 }, 'item/ammo/45acp': { gui: 'iso', size: 0.13, ground: 6 }, 'item/ammo/50ae': { gui: 'iso', size: 0.13, ground: 6 },
  'item/ammo/556': { gui: 'iso', size: 0.14, ground: 6 }, 'item/ammo/762x39': { gui: 'iso', size: 0.14, ground: 6 }, 'item/ammo/762x51': { gui: 'iso', size: 0.15, ground: 6 },
  'item/ammo/12ga': { gui: 'iso', size: 0.15, ground: 6 }, 'item/ammo/50bmg': { gui: 'iso', size: 0.17, ground: 6 }, 'item/ammo/rocket': { gui: 'side', size: 0.5, ground: 2.6 },
  'item/grenade/frag': { gui: 'iso', size: 0.12, ground: 5 }, 'item/grenade/flash': { gui: 'iso', size: 0.13, ground: 5 },
  // v060-fix2-rust2: the barrels on the slot diagonal in a three-quarter view (the muzzle and its bore toward the viewer) and the receivers
  // turned to show the top rail as well as the ejection-port side, so each part reads at slot size (they were thin lines and flat dark blocks)
  'item/gunpart/barrelshort': { gui: 'side', size: 0.3, ground: 3, guiTiltZ: GZ, guiTiltY: 35, guiTiltX: -20 }, 'item/gunpart/barrellong': { gui: 'side', size: 0.42, ground: 2.6, guiTiltZ: GZ, guiTiltY: 35, guiTiltX: -20 }, 'item/gunpart/barrelheavy': { gui: 'side', size: 0.46, ground: 2.6, guiTiltZ: GZ, guiTiltY: 35, guiTiltX: -20 },
  'item/gunpart/receiversmall': { gui: 'side', size: 0.28, ground: 3, guiTiltY: -30, guiTiltX: -24 }, 'item/gunpart/receiverlarge': { gui: 'side', size: 0.36, ground: 2.8, guiTiltY: -30, guiTiltX: -24 }, 'item/gunpart/mechanism': { gui: 'iso', size: 0.2, ground: 3 },
  'item/gunpart/stock': { gui: 'side', size: 0.3, ground: 3 }, 'item/gunpart/grip': { gui: 'side', size: 0.15, ground: 3.4 }, 'item/gunpart/launchtube': { gui: 'side', size: 0.5, ground: 2.6, guiTiltZ: GZ },
  'item/gunpart/lens': { gui: 'iso', size: 0.12, ground: 3.6 }, 'item/gunkit': { gui: 'iso', size: 0.26, ground: 3 },
  // handloading (v0.4): spent-case piles, primer tin, compound box, press, mould
  'item/casing/9mm': { gui: 'iso', size: 0.09, groundBlocks: 0.16 }, 'item/casing/45acp': { gui: 'iso', size: 0.09, groundBlocks: 0.16 }, 'item/casing/50ae': { gui: 'iso', size: 0.1, groundBlocks: 0.18 },
  'item/casing/556': { gui: 'iso', size: 0.11, groundBlocks: 0.2 }, 'item/casing/762x39': { gui: 'iso', size: 0.11, groundBlocks: 0.2 }, 'item/casing/762x51': { gui: 'iso', size: 0.12, groundBlocks: 0.22 },
  'item/casing/50bmg': { gui: 'iso', size: 0.16, groundBlocks: 0.3 }, 'item/casing/12ga': { gui: 'iso', size: 0.12, groundBlocks: 0.2 },
  // v06g-gunpack: the pack's calibers (the .22 LR leaves no case)
  'item/ammo/22lr': { gui: 'iso', size: 0.12, ground: 6 }, 'item/ammo/3030': { gui: 'iso', size: 0.14, ground: 6 }, 'item/ammo/3006': { gui: 'iso', size: 0.15, ground: 6 }, 'item/ammo/357': { gui: 'iso', size: 0.13, ground: 6 },
  'item/casing/3030': { gui: 'iso', size: 0.11, groundBlocks: 0.2 }, 'item/casing/3006': { gui: 'iso', size: 0.12, groundBlocks: 0.22 }, 'item/casing/357': { gui: 'iso', size: 0.09, groundBlocks: 0.16 }, 'item/casing/38spl': { gui: 'iso', size: 0.09, groundBlocks: 0.16 },
  // 0.520: .303 British (between the .30-30 and the .30-06)
  'item/ammo/303': { gui: 'iso', size: 0.15, ground: 6 }, 'item/casing/303': { gui: 'iso', size: 0.12, groundBlocks: 0.22 },
  // 0.600 pre.1: 7.62x25 Tokarev (a pistol round: the 9mm / .357 sizes)
  'item/ammo/762x25': { gui: 'iso', size: 0.13, ground: 6 }, 'item/casing/762x25': { gui: 'iso', size: 0.09, groundBlocks: 0.16 },
  // 0.600 pre.1: 7.62x54mmR (as the .303)
  'item/ammo/762x54r': { gui: 'iso', size: 0.15, ground: 6 }, 'item/casing/762x54r': { gui: 'iso', size: 0.12, groundBlocks: 0.22 },
  'item/attachment/bayonet-mosin': { gui: 'side', size: 0.5, ground: 2.6, guiTiltZ: GZ },   // v053-54r: the M91/30 spike bayonet (long and thin: on the slot diagonal like a long gun)
  // 0.600 pre.1: 7.92x57mm Mauser (like the .303 British)
  'item/ammo/792x57': { gui: 'iso', size: 0.15, ground: 6 }, 'item/casing/792x57': { gui: 'iso', size: 0.12, groundBlocks: 0.22 },
  'item/handloading/primer': { gui: 'iso', size: 0.08, groundBlocks: 0.15 }, 'item/handloading/primingcompound': { gui: 'iso', size: 0.08, groundBlocks: 0.15 },
  'item/handloading/reloadingpress': { gui: 'iso', size: 0.28, groundBlocks: 0.45 }, 'item/handloading/bulletmould': { gui: 'side', size: 0.24, groundBlocks: 0.4, guiTiltZ: GZ },
  // 0.510: the .22 LR case pile, case die, crude press, black powder keg
  'item/casing/22lr': { gui: 'iso', size: 0.08, groundBlocks: 0.14 }, 'item/handloading/casedie': { gui: 'iso', size: 0.1, groundBlocks: 0.18 },
  'item/handloading/crudepress': { gui: 'iso', size: 0.24, groundBlocks: 0.4 }, 'item/handloading/blackpowder': { gui: 'iso', size: 0.1, groundBlocks: 0.18 },
};
// 0.510 art-transforms: icon size by caliber (cases, trays), icon position (piles up/right of the stack count, centred pictures), rocket on the diagonal
for (const [k, cfg] of Object.entries(MISC)) {
  const parts = k.split('/'), cal = parts[2], rel = CASE_REL[cal];
  if (parts[1] === 'casing' && rel) { cfg.guiFill = r3(CASE_FILL * rel); cfg.guiShift = [4, -3]; }
  else if (parts[1] === 'ammo' && rel) cfg.guiFill = r3(TRAY_FILL * (0.75 + 0.25 * rel));
}
Object.assign(MISC['item/ammo/rocket'], { guiTiltZ: GZ, guiFill: 0.95 });
for (const k of ['item/handloading/blackpowder', 'item/handloading/casedie', 'item/handloading/reloadingpress', 'item/handloading/crudepress']) MISC[k].guiShift = [0, 0];
// v060-fix-items: one GUI transform serves every case die and it is fitted to the generic (5.56-sized) die, so the .50 BMG / 12 ga dies (taller, with a case
// beside them) were cut off at the slot top: fit the reference die a little smaller
MISC['item/handloading/casedie'].guiFill = 0.58;
// v060-fix-items: first-person hold of the non-gun items. VS draws first and third person with the same tpHandTransform, and in the vanilla
// held-ready pose (the ~2.3 s raise after a slot change or a use) the hand itself is just below the bottom-right corner of the screen, so an
// item pinned at its centre to the hand only showed a sliver (vanilla knives and hammers show because they are long). The first-person pose
// is therefore its own transform, "fpHandTransform" (merged into attributes.maFpHand, applied in first person only by
// src/Shared/FpHeldItems.cs); third person keeps the in-hand transform. minSize: in-hand size floor (blocks, before the 1.8x);
// off: the item's centre from the hand (FP world, blocks: +x = toward the screen centre, +y up, +z forward); rot: world turn in hand.
const MISC_HAND = { minSize: 0.18, off: [0.15, 0.36, 0.16], rot: { yaw: 35, pitch: 10, roll: 0 } };
function deriveMisc(key, cfg) {
  let tris = E.tesselate(E.loadShape('modernarsenal:' + key), { domain: 'modernarsenal' });
  if (cfg.ignore && cfg.ignore.length) tris = tris.filter(t => !cfg.ignore.includes(t.name));   // v0.600 fix2: the item shape's ignoreElements (not drawn on the loose item)
  const b = E.bounds(tris);
  const c = [0, 1, 2].map(i => (b.lo[i] + b.hi[i]) / 2);
  const dim = Math.max(...[0, 1, 2].map(i => b.hi[i] - b.lo[i]));
  const scale = r3(1.8 * cfg.size / dim); // in-hand size: 1.8x life size, comparable to vanilla small items
  const fill = cfg.guiFill || (cfg.gui === 'iso' ? 0.78 : 0.92);
  const gui = cfg.gui === 'iso'
    ? S.solveGui(tris, { tiltX: -22, tiltY: -40, fill })
    : S.solveGui(tris, { tiltX: cfg.guiTiltX ?? -10, tiltY: cfg.guiTiltY ?? -22, tiltZ: cfg.guiTiltZ || 0, fill });   // v0.600: guiTiltX / guiTiltY per item   // guiTiltZ: long parts lie on the slot diagonal like long guns
  if (cfg.guiShift) centreGui(tris, gui, cfg.guiShift[0], cfg.guiShift[1]);   // centre the picture (plus a shift: up/right is -y/+x)
  // hand: default "helditemready"; the item is held up in the palm, turned toward the camera, raised into view
  const tp = S.solveHand({ ready: undefined, grip: c, worldRot: S.gunWorldRot({ yaw: 35, pitch: 10, roll: 0 }), scale, worldOffset: cfg.handOffset || [0.08, 0.12, 0.06] });   // v060-fix-back: handOffset lifts an item into view (sling, holster)
  const H = MISC_HAND, fp = S.solveHand({ ready: undefined, grip: c, worldRot: S.gunWorldRot(H.rot), scale: r3(1.8 * Math.max(cfg.size, H.minSize) / dim), worldOffset: H.off });
  // groundBlocks: dropped size of the longest side in blocks (the VS ground renderer multiplies the scale by 0.2); else a raw scale
  const ground = S.solveGround(tris, { size: cfg.groundBlocks ? r3(cfg.groundBlocks * 16 / (dim * 16 * 0.2)) : cfg.ground });
  groundAtLeast(ground, tris, GROUND_MIN_ITEM);
  // long items lie on their side; boxes/rounds stand upright on the ground
  if (cfg.gui === 'iso') { ground.rotation = { x: 0, y: 0, z: 0 }; ground.origin = { x: r3(c[0]), y: r3(b.lo[1]), z: r3(c[2]) }; }
  return { bbox: { min: b.lo.map(v => r3(v * 16)), max: b.hi.map(v => r3(v * 16)) }, guiTransform: gui, tpHandTransform: tp, fpHandTransform: fp, groundTransform: ground };
}

function main() {
  const write = process.argv.includes('--write');
  const guns = GUNS.map(deriveGun);
  for (const g of guns) {
    console.log(g.id.padEnd(8), g.cat.padEnd(8), 'hold', g.anims.holdAnimation.padEnd(24), 'tp', JSON.stringify(g.tp), '\n         ads', JSON.stringify(g.vm), '\n         gui', JSON.stringify(g.gui));
    if (!write) continue;
    const p = path.join(A, 'config/mountpoints', g.id + '.json');
    const mp = g.mp;
    mp.transforms = { guiTransform: g.gui, tpHandTransform: g.tp, groundTransform: g.ground };
    delete mp.aimAnimation; delete mp.sprintAnimation; delete mp.reloadAnimation; delete mp.stabAnimation; delete mp.drawAnimation;
    Object.assign(mp, g.anims);
    mp.viewModel = g.vm;
    mp.view = g.view;
    fs.writeFileSync(p, JSON.stringify(mp, null, 1) + '\n');
  }
  const miscOut = { _note: 'Generated by tools/shapepreview/derive-transforms.js from the VS render math (tools/shapepreview/vsemu.js). Do not hand-edit: change MISC in that script and re-run with --write, then tools/merge/merge-transforms.js. Shapes use 32 units = 1 m. bbox is in shape units.' };
  for (const [k, cfg] of Object.entries(MISC)) miscOut[k] = deriveMisc(k, cfg);
  console.log('misc items:', Object.keys(MISC).length);
  if (write) {
    fs.writeFileSync(path.join(E.ROOT, 'docs/transforms-misc.json'), JSON.stringify(miscOut, null, 1) + '\n');
    console.log('written: config/mountpoints/*.json, docs/transforms-misc.json -> now run: node tools/merge/merge-transforms.js');
  }
}
if (require.main === module) main();
module.exports = { deriveGun, deriveMisc, CAT, MISC, GUNS, MISC_HAND };
