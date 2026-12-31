// v06g-gunpack: seeds config/viewmodel.json guns.<id> for the 8 gun-pack guns (parts, parents, pivots, sight, a few clip/sound reuses).
// The numbers come from tools/modelgen/v06g-parts.json (the shape generator's real pivots) and docs/reports/v06g-models.md.
// Only NEW guns.<id> entries are touched; keys that already exist are left alone, so hand tuning (phase 2b) survives a re-run.
// Usage: node tools/shapepreview/v06g-viewmodel-seed.js [--write|--check]   (run by tools/release.ps1 before v06g-mech-clips.js,
// gen-tppose, derive-transforms and derive-anchors.js --write, which adds the hand anchors)
'use strict';
const VM = require('./autoshot/vmjson.js');
const SEED = {
  marlin39a: { parts: { lever: ['lever*'], action: ['bolt'], round: ['round_load*'] }, pivots: { lever: [14.05, 4.0, 8] }, sight: [12.5, 5.66, 8] },
  marlin336: { parts: { lever: ['lever*'], action: ['bolt', 'bolt_b'], round: ['round_load*'] }, pivots: { lever: [14.4, 3.75, 8] }, sight: [12.5, 5.7, 8] },
  win21: { parts: { barrels: ['barrel*', 'forend*'], topLever: ['top_lever*'], shell: ['shell_load', 'shell_load_head'], shell2: ['shell_load2', 'shell_load2_head'] },
    parents: { shell: 'barrels', shell2: 'barrels' }, pivots: { barrels: [15.35, 5.15, 8], topLever: [12.9, 6.6, 8] }, sight: [13.0, 6.6, 8] },
  sw27: { parts: { crane: ['crane*'], cylinder: ['cylinder*'], ejector: ['ejector_rod'], hammer: ['hammer*'], round: ['round_load*'] },
    parents: { cylinder: 'crane', ejector: 'cylinder' }, pivots: { crane: [4.45, 3.4, 7.6], cylinder: [3.6, 4.0, 8], hammer: [2.2, 3.95, 8] }, sight: [3.7, 5.36, 8] },
  // the Model 70 reuses the m40a3 bolt clips and sounds (part keys action / boltHandle); the handle droop sign is unchecked (2b)
  model70: { parts: { action: ['bolt_body*', 'bolt_shroud*', 'bolt_safety'], boltHandle: ['bolt_stem', 'bolt_knob'], round: ['round_load*'] },
    parents: { boltHandle: 'action' }, pivots: { boltHandle: [11.0, 4.75, 8] }, sight: [14.5, 5.5, 8],
    clips: { reloadEmpty: 'bolt-reload', reloadTactical: 'bolt-reload', cycle: 'bolt-cycle', unjam: 'bolt-unjam' },
    sounds: { magout: 'magout-sniper', magin: 'round-insert', charge: 'charge-rifle', open: 'bolt-open', close: 'bolt-close' } },
  thompson: { parts: { mag: ['mag', 'mag_base', 'mag_rib'], action: ['charging_handle*'] }, sight: [13.0, 6.95, 8], sounds: { magout: 'thompson-magout', magin: 'thompson-magin' } },
  // v06p-integration: no garand `sounds` here: v06g-mech-clips.js owns that key and deletes it (the enbloc clips carry the enbloc-insert /
  // enbloc-ping events), so seeding it made `seed --write` disagree with the live file
  garand: { parts: { action: ['bolt', 'bolt_roller', 'op_rod*'], clip: ['clip_l', 'clip_r', 'clip_base'], clipRounds: ['clip_round*'] }, parents: { clipRounds: 'clip' }, sight: [13.0, 6.55, 8] },
  // v06p-hands-b: no bar `clips` here any more: v06g-mech-clips.js owns that key for the BAR (its own FM 23-15 reload clips)
  bar: { parts: { mag: ['mag', 'mag_base'], action: ['charging_handle*'] }, sight: [13.5, 6.95, 8] },
  // 0.520 Lewis: parts, pivots, clips and sounds belong to v06g-mech-clips.js
  lewis: { sight: [13.0, 7.94, 8] },
  // 0.520 (v052-303) SMLE: parts, pivots, clips and sounds belong to v06g-mech-clips.js
  smle: { sight: [14.5, 6.53, 8] },
  // 0.600 pre.1 (v053-ppsh) PPSh-41: parts, pivots, clips and sounds belong to v06g-mech-clips.js
  ppsh: { sight: [12.38, 7.17, 8] },
  // 0.600 pre.1 (v053-mp40) MP40: parts, pivots, clips and sounds belong to v06g-mech-clips.js
  mp40: { sight: [13.46, 8.67, 8] },
  // 0.600 pre.1 (v053-54r) Mosin-Nagant: parts, pivots, clips and sounds belong to v06g-mech-clips.js. SVD: the AK-pattern magazine and the
  // charging handle on the right (the AK-47's right-hand clips); sight = the PSO-1 axis 3 u ahead of the eyecup (as the M40A3 / Barrett)
  mosin: { sight: [14.5, 6.41, 8] },
  svd: { parts: { mag: ['mag', 'mag_base'], action: ['charging_handle*'] }, sight: [8.3, 7.08, 8], clips: { reloadEmpty: 'svd-mag-empty', reloadTactical: 'svd-mag-tactical', unjam: 'unjam-rr' } },   // v053-54r: svd-mag-* = the AK clips with a gentler gun track (v06g-mech-clips.js)
  // 0.600 pre.1 (v053-mauser) Kar98k: parts, pivots, clips and sounds belong to v06g-mech-clips.js
  kar98k: { sight: [14.5, 6.26, 8] },
  // v0.700: the sawn-off Winchester 21, the TT-33 and the MG 42 (clips and sounds: v06g-mech-clips.js)
  sawnoff: { sight: [5.4, 7.1, 8] },
  tt33: { sight: [2.4, 4.34, 8] },
  mg42: { sight: [15, 6.95, 8] },
};
// v06g-poses: the first-person pose tuning (written with --write, OVERWRITING these keys; the 14 older guns are never touched).
// sight = a point ON the sight line (front-sight top = rear notch / aperture centre height, z 8): ADS puts it on the view axis with the bore
// parallel, so any x on the line gives the same sight picture. x is chosen so the grip sits 3-4 u behind it like on the older guns (the
// rear sights of the Marlins / Model 70 are 9 u forward on the barrel, which put the receiver and the hands in the camera), and at the
// optic mount x where the gun takes an optic, so iron and optic ADS hold the gun at the same place. adsDist 0.3 (hunting rifles, like the
// sniper class): the eye sits over the comb instead of over the receiver. Win 21 hip: muzzle 1.5 deg lower than the shotgun default.
const POSES = {
  marlin39a: { sight: [10.0, 5.66, 8], adsDist: 0.3 },   // v06p: the real rear sight (x 15.4) is only 3 u from an eye at 12.5
  marlin336: { sight: [10.0, 5.7, 8], adsDist: 0.3 },
  model70: { sight: [14.5, 5.5, 8], adsDist: 0.3 },
  win21: { sight: [13.0, 7.1, 8], hip: { pos: [0.155, -0.045, 0.37], rot: [-8, 9, 1.5] } },   // v06p-win21: the 38 u gun carried a little lower and 0.04 blocks nearer the body (left-arm stretch 1.10 -> 1.03, the muzzle no longer climbs toward the crosshair)
  // v051-art-pack: own hip turn (the pistol hip [-4, 9, 3] with 7 deg more yaw and the muzzle 7 deg lower): seen from that slight rear angle the
  // short barrel over the tall frame read as pointing straight up and frame, cylinder and hand merged; now the barrel runs left in profile and the
  // cylinder shows. The position is moved 1.9 cm so the firing palm stays on the M1911A1 hip spot (hipAlign; pistol-hands.js).
  sw27: { sight: [3.7, 5.36, 8], hip: { pos: [0.1064, -0.0368, 0.4068], rot: [-4, 16, -4] } },
  thompson: { sight: [13.0, 6.95, 8] },   // v06p models-c: the real sight line (front and rear +0.95 over the bore)
  garand: { sight: [13.0, 6.55, 8], adsDist: 0.22 },   // v06p-hands-b: with the larger aperture (gen-v06g.js) the ring and post read like the M4A1's
  bar: { sight: [13.5, 6.95, 8] },
  // 0.520 Lewis: the rear aperture stands at x 9.8, far back on the receiver; the sight point at x 13 puts the eye 4.5 u behind it (cheek on the butt)
  lewis: { sight: [13.0, 7.94, 8] },
  // 0.520 (v052-303) SMLE: the sight line 0.78 u over the bore (front blade top, rear U notch); x 14.5 like the Model 70 (eye over the comb)
  smle: { sight: [14.5, 6.53, 8], adsDist: 0.36, adsFov: 32, adsShoulder: [0, 0, -0.14] },   // adsFov 32: the front blade 32 u from the eye read as 4 px at 38
  // 0.600 pre.1 (v053-ppsh) PPSh-41: the sight line 1.17 u over the bore (front post tip, L-flip notch); the point at the rear notch puts the eye
  // over the comb (smg adsDist 0.27 = 8.6 u behind it); adsFov 32: the L-flip notch sits mid-gun, 27 cm from the eye, and the front post
  // 12 u further: at the smg lens they read as a few pixels (as on the SMLE)
  ppsh: { sight: [12.38, 7.17, 8], adsFov: 32 },
  // 0.600 pre.1 (v053-mp40) MP40: the sight line 0.92 u over the bore (hooded post top, flip-sight notch); x 13.46 = the rear notch, 3.5 u ahead of the grip top
  mp40: { sight: [13.46, 8.67, 8], adsDist: 0.26 },
  // 0.600 pre.1 (v053-54r) Mosin-Nagant M91/30: the sight line 0.66 u over the bore (front post top in its hood, rear notch); held like the SMLE
  mosin: { sight: [14.5, 6.41, 8], adsDist: 0.36, adsFov: 32, adsShoulder: [0, 0, -0.14] },
  // 0.600 pre.1 (v053-54r) SVD: the integral PSO-1 (ADS = the reticle overlay; the gun is hidden at full ADS like the M40A3)
  svd: { sight: [8.3, 7.08, 8], adsOverlay: 'modernarsenal:textures/gui/pso1-overlay.png', hip: { pos: [0.16, -0.045, 0.38], rot: [-5, 10, 2.5] } },   // the PSO-1 reticle (tools/shapepreview/fxgen.js); hip 0.04 closer than the sniper default (left-arm stretch 1.28 -> 1.22: the forend starts 1.5 u ahead of the AK-47's)
  smle: { sight: [14.5, 6.53, 8], adsDist: 0.36, adsFov: 32, adsShoulder: [0, 0, -0.14] },
  // 0.600 pre.1 (v053-mauser) Kar98k: the sight line 0.66 u over the bore (front post top, rear V notch); x 14.5 and adsFov 32 as the SMLE
  kar98k: { sight: [14.5, 6.26, 8], adsDist: 0.36, adsFov: 32, adsShoulder: [0, 0, -0.14] },   // adsFov 32: the front blade 32 u from the eye read as 4 px at 38
  // v0.700: the sawn-off is held out like a big pistol (no butt to shoulder); its sight line runs over the rib as on the Win 21
  sawnoff: { sight: [5.4, 7.1, 8], adsDist: 0.42, hip: { pos: [0.13, -0.04, 0.4], rot: [-6, 9, 2] } },
  tt33: { sight: [2.4, 4.34, 8] },
  // v0.700 MG 42: the sight line 2.2 u over the bore (hooded front post on its folding stem, tangent notch)
  mg42: { sight: [15, 6.95, 8] },
};
// arms.categories.hunting: the support shoulder forward like the sniper class (the long forends)
const ARMS_HUNTING = { shoulderL: [-0.19, -0.38, 0.08] };
// v06p-hands-a: hand poses of the Marlins, the Model 70 and the Win 21 (NEW pose names, written with --write; no existing pose changes).
// huntTrigger: the rifle trigger grip with the thumb laid along the right side of the wrist instead of wrapped over its top: with these
// low iron sights (the sight line 0.6-1 u over the wrist) the wrapped thumb stood in the lower half of the sight picture at ADS (on the
// Model 70 as a dark slab under the receiver). forendL: the support hand round the forend with the thumb laid forward along the left
// side (the default grip thumb stood up into the sight line, the "tube" left of the bead at ADS).
const ARMS_POSES = {
  huntTrigger: { base: 'trigger', thumb: [0, 20, -20, 5], off: 'huntTriggerOff' },
  huntTriggerOff: { base: 'huntTrigger', index: [6, 10, 6, -2] },
  forendL: { base: 'grip', thumb: [-10, 5, 0, 5] },
};
// v06p-hands-a: adsDist 0.3 -> 0.38 (Marlins) / 0.5 (Model 70), Win 21 0.5 (was the shotgun 0.4): the eye further back over the comb,
// so the rear sight, the comb and the firing hand take less of the sight picture (at 0.3 the Model 70's right hand sat 8 cm from the eye
// and filled the lower right as a dark mass). Left-arm stretch at ADS 1.15 / 1.20 / 1.16 (the M249 is 1.19 at the hip).
Object.assign(POSES.marlin39a, { adsDist: 0.38 });
Object.assign(POSES.marlin336, { adsDist: 0.38 });
Object.assign(POSES.model70, { adsDist: 0.5 });
// v06p-win21: sight y 6.6 -> 7.1: the sight line 0.7 u over the rib top, so the rib and its two tubes read as a wedge running to the bead (at 6.6 the lever and the breech filled the middle of the picture and the rib was a grazing line)
Object.assign(POSES.win21, { adsDist: 0.4 });   // v06p-win21: back to the shotgun 0.4 (the eye nearer the stock: the right hand leaves the picture, left-arm stretch 1.06; 0.5 put the gun far off and both hands in the lower half)
// v051-hands3: a cheek-weld ADS on the three hunting rifles. The eye moves forward onto the comb (39A: from 2.2 u behind the butt plate to
// x 5.5, 4.9 u behind the tang; 336 x 2.3; Model 70 x 3), so the rear sight reads 1.5-2.5 times larger and the comb and the firing glove
// leave the lower frame. adsFov 38 (global 48): a narrower view-model lens at full ADS crops the wrist wood right under the eye and enlarges
// the sights further. adsShoulder: the head comes forward onto the comb, not the shoulders: they stay with the butt, so in eye space they
// move back by the same distance (the adsDist difference) and the arms hold the gun as they did with the eye at the butt. Near plane: the
// 39A comb top is only 0.66 u under the sight line, so its butt stock tilts down about the comb nose at ADS (v06g-mech-clips.js adsParts)
// to stay clear of the near clip plane (tools/shapepreview/near-clip.js). adsClipDamp: the lever cycle's gun track (0.045 blocks up, 12 deg
// roll) is damped at ADS (39A 90 %, 336 60 %): undamped it lifted the comb into the near plane (cut open at the bottom of the screen) at
// this eye; the cheek stays on the comb and the lever and hands do the work.
Object.assign(POSES.marlin39a, { adsDist: 0.14, adsFov: 38, adsShoulder: [0, 0, -0.24], adsClipDamp: 0.9 });
Object.assign(POSES.marlin336, { adsDist: 0.24, adsFov: 38, adsShoulder: [0, 0, -0.14], adsClipDamp: 0.6 });
Object.assign(POSES.model70, { adsDist: 0.36, adsFov: 38, adsShoulder: [0, 0, -0.14] });
const vm = VM.load();
for (const [id, p] of Object.entries(POSES)) Object.assign(vm.guns[id] = vm.guns[id] || {}, p);
vm.arms.categories.hunting = Object.assign(vm.arms.categories.hunting || {}, ARMS_HUNTING);
for (const [n, p] of Object.entries(ARMS_POSES)) vm.arms.poses[n] = p;
for (const [id, seed] of Object.entries(SEED)) {
  const g = (vm.guns[id] = vm.guns[id] || {});
  for (const [k, v] of Object.entries(seed)) if (g[k] === undefined) g[k] = v;
}
// v06p-integration: --check (read-only, exit 1 when the live file differs from what --write would produce; used by release.ps1 -Check),
// and --write only rewrites the file when something changed. release.ps1 runs this BEFORE derive-transforms, which reads guns.<id>.sight.
const fs = require('fs');
const out = VM.fmt(vm, 0) + '\n', cur = fs.readFileSync(VM.FILE, 'utf8').replace(/\r\n/g, '\n');
if (process.argv.includes('--check')) {
  if (out !== cur) { console.error('viewmodel.json is not up to date: run node tools/shapepreview/v06g-viewmodel-seed.js --write'); process.exit(1); }
  console.log('viewmodel.json seed up to date');
} else if (process.argv.includes('--write')) {
  if (out !== cur) VM.save(vm);
  console.log((out !== cur ? 'seeded' : 'unchanged:') + ' guns.<id> for', Object.keys(SEED).join(' '));
} else console.log('dry run; use --write or --check');
