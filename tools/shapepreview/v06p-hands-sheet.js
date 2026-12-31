#!/usr/bin/env node
// v06p-hands-b: offline hand / clip preview of the Thompson, M1 Garand, BAR and S&W Model 27 through the view-model emulator (the same
// pose, clip and arm-IK math as the game's ViewModelAnimator / ArmsRig). Per gun: hip (first person, left and right side cameras), ADS
// (full frame and the sight picture at a 12 deg FOV), sprint, hand close-ups, then every clip of the gun at its keyframes, each with a
// side camera on the side the hands work on. The yellow "K" text is the arm stretch (1.00 = no stretch).
//   node tools/shapepreview/v06p-hands-sheet.js [gun ...] [--only <tile regex>] [--out <dir>] [--cols n] [--att drum50]
//   -> tools/shapepreview/out/v06p-hands/<gun>.png
'use strict';
const fs = require('fs'), path = require('path');
const E = require('./vsemu.js');
const VM = require('./viewmodel-emu.js');
const M = E.M;

// [clip role or name, [t ...], extra state, side camera ('L' | 'R')]
const PLAN = {
  thompson: [['reloadEmpty', [0.08, 0.14, 0.19, 0.3, 0.36, 0.45, 0.55, 0.66, 0.74, 0.8, 0.95], {}, 'Z'], ['reloadTactical', [0.15, 0.3, 0.5, 0.7, 0.85], {}, 'Z'],
    ['unjam', [0.2, 0.38, 0.5, 0.7], {}, 'L'], ['inspect', [0.3, 0.6, 0.8], {}, 'L'], ['firemode', [0.4], {}, 'L']],
  garand: [['enblocPing', [0.1, 0.3], { ammo: 0 }, 'R'], ['', [0], { ammo: 0, label: 'EMPTY' }, 'R'],
    ['reloadEmpty', [0.1, 0.2, 0.32, 0.45, 0.56, 0.64, 0.72, 0.8, 0.92], { ammo: 0 }, 'Z'],
    ['reloadTactical', [0.04, 0.1, 0.16, 0.22, 0.3, 0.5, 0.7, 0.85], {}, 'D'], ['unjam', [0.2, 0.38, 0.5, 0.7], {}, 'R'], ['inspect', [0.3, 0.6, 0.8], {}, 'L']],
  bar: [['reloadEmpty', [0.06, 0.14, 0.18, 0.24, 0.32, 0.38, 0.48, 0.6, 0.7, 0.76, 0.9], {}, 'Z'], ['reloadTactical', [0.12, 0.2, 0.35, 0.5, 0.62, 0.68, 0.8], {}, 'B'],
    ['unjam', [0.2, 0.38, 0.5, 0.7], {}, 'L'], ['inspect', [0.3, 0.6, 0.8], {}, 'L'], ['firemode', [0.4], {}, 'L']],
  sw27: [['reloadOpen', [0.2, 0.5, 0.8, 1], {}, 'Y'], ['reloadEject', [0.15, 0.3, 0.45, 0.6, 0.8, 1], {}, 'Y'], ['shellInsert', [0.1, 0.3, 0.45, 0.6, 0.8, 1], { shell: 1 }, 'Y'],
    ['reloadClose', [0.2, 0.4, 0.55, 0.8], {}, 'Y'], ['shot', [0.05, 0.4], {}, 'L'], ['unjam', [0.2, 0.38, 0.55, 0.75], {}, 'L'], ['inspect', [0.3, 0.6, 0.8], {}, 'L']],
};
// 0.520: the Lewis gun (pan change, cocking handle on the left)
PLAN.lewis = [['reloadEmpty', [0.06, 0.11, 0.16, 0.22, 0.27, 0.4, 0.5, 0.56, 0.6, 0.66, 0.74, 0.8, 0.86, 0.94], {}, 'L'], ['reloadTactical', [0.14, 0.3, 0.6, 0.72, 0.8, 0.9], {}, 'L'],
  ['unjam', [0.2, 0.38, 0.5, 0.7], {}, 'L'], ['shot', [0.4, 0.9], {}, 'L'], ['inspect', [0.3, 0.6, 0.8], {}, 'L']];
// 0.520 (v052-303): the SMLE (bolt open, two chargers, bolt close; side camera on the right: the right hand works the action)
PLAN.smle = [['reloadOpen', [0.2, 0.5, 0.8, 1], { ammo: 0 }, 'R'], ['shellInsert', [0.1, 0.25, 0.4, 0.55, 0.7, 0.85, 1], {}, 'Z'], ['reloadClose', [0.2, 0.45, 0.7, 1], {}, 'R'],
  ['cycle', [0.15, 0.3, 0.45, 0.6, 0.8], {}, 'R'], ['unjam', [0.2, 0.38, 0.5, 0.7], {}, 'R'], ['inspect', [0.3, 0.6, 0.8], {}, 'L']];
// 0.600 pre.1 (v053-ppsh): the PPSh-41 (drum change from below-left, the right hand cocks on the right)
PLAN.ppsh = [['reloadEmpty', [0.06, 0.12, 0.2, 0.3, 0.42, 0.55, 0.62, 0.66, 0.74, 0.8, 0.87, 0.95], { ammo: 0 }, 'B'], ['reloadTactical', [0.12, 0.25, 0.4, 0.6, 0.75, 0.82, 0.9], {}, 'B'],
  ['unjam', [0.2, 0.34, 0.44, 0.6], {}, 'R'], ['shot', [0.3, 0.7], {}, 'R'], ['inspect', [0.3, 0.6, 0.8], {}, 'L'], ['firemode', [0.4], {}, 'L']];
// 0.600 pre.1 (v053-mp40): the MP40 (magazine change and cocking on the left, unjam, the handle running with the bolt on every shot)
PLAN.mp40 = [['reloadEmpty', [0.08, 0.15, 0.25, 0.35, 0.45, 0.52, 0.62, 0.7, 0.76, 0.8, 0.86, 0.95], {}, 'L'], ['reloadTactical', [0.14, 0.3, 0.5, 0.62, 0.72, 0.9], {}, 'L'],
  ['unjam', [0.2, 0.38, 0.5, 0.7], {}, 'L'], ['shot', [0.35, 0.7], {}, 'L'], ['inspect', [0.3, 0.6, 0.8], {}, 'L']];
// 0.600 pre.1 (v053-54r): the Mosin-Nagant (as the SMLE: bolt open, stripper clips, bolt close) and the SVD (AK-pattern magazine, charging handle on the right)
PLAN.mosin = PLAN.smle.map((r) => r.slice());
PLAN.svd = [['reloadEmpty', [0.08, 0.2, 0.35, 0.5, 0.65, 0.8, 0.95], {}, 'Z'], ['reloadTactical', [0.15, 0.3, 0.5, 0.7, 0.85], {}, 'Z'],
  ['unjam', [0.2, 0.38, 0.5, 0.7], {}, 'R'], ['inspect', [0.3, 0.6, 0.8], {}, 'L']];
// 0.600 pre.1 (v053-mauser): the Kar98k (bolt open, one stripper clip, bolt close)
PLAN.kar98k = [['reloadOpen', [0.2, 0.5, 0.8, 1], { ammo: 0 }, 'R'], ['shellInsert', [0.1, 0.25, 0.4, 0.55, 0.7, 0.85, 1], {}, 'Z'], ['reloadClose', [0.2, 0.45, 0.7, 1], {}, 'R'],
  ['cycle', [0.15, 0.3, 0.45, 0.6, 0.8], {}, 'R'], ['unjam', [0.2, 0.38, 0.5, 0.7], {}, 'R'], ['inspect', [0.3, 0.6, 0.8], {}, 'L']];
// v0.700: the sawn-off Winchester 21 (the Win 21's break-open clips), the TT-33 (the pistol clips) and the MG 42 (the belt clips of the M249)
PLAN.sawnoff = [['reloadOpen', [0.2, 0.5, 0.75, 1], { ammo: 0 }, 'Y'], ['shellInsert', [0.2, 0.5, 0.8, 1], {}, 'Y'], ['shellInsert2', [0.5, 0.8], {}, 'Y'], ['reloadClose', [0.3, 0.7], {}, 'Y'],
  ['unjam', [0.2, 0.5], {}, 'L'], ['inspect', [0.3, 0.6], {}, 'L']];
PLAN.tt33 = [['', [0], { ammo: 0, label: 'EMPTY' }, 'R'], ['reloadEmpty', [0.2, 0.3, 0.42, 0.55, 0.63, 0.74, 0.8, 0.9], { ammo: 0 }, 'L'], ['reloadTactical', [0.3, 0.55, 0.8], {}, 'L'], ['unjam', [0.2, 0.5], {}, 'L'], ['inspect', [0.3, 0.6], {}, 'L']];
PLAN.mg42 = [['reloadEmpty', [0.06, 0.14, 0.22, 0.3, 0.36, 0.48, 0.57, 0.64, 0.72, 0.8, 0.88, 0.95], { ammo: 0 }, 'D'], ['reloadTactical', [0.15, 0.35, 0.6, 0.8], {}, 'L'], ['unjam', [0.2, 0.38, 0.5], {}, 'R'], ['inspect', [0.3, 0.6], {}, 'L']];
const CAM = {
  L: { eye: [-0.9, 0.08, -0.34], at: [0.06, -0.1, -0.34], fov: 40 },
  R: { eye: [0.95, 0.12, -0.3], at: [0.08, -0.1, -0.34], fov: 40 },
  T: { eye: [0.06, 1.0, -0.32], at: [0.06, -0.1, -0.33], fov: 40 },
  // gun-relative cameras (g: eye / target in gun shape units, follow the gun through the clip): close above-right / above-left of the action
  C: { g: { eye: [12, 13, 21], at: [13, 5.5, 8] }, fov: 45 },
  D: { g: { eye: [11, 13, -5], at: [13, 5, 8] }, fov: 45 },
  B: { g: { eye: [9, -6, -6], at: [13, 3, 8] }, fov: 45 },   // from below-left (magazine work)
  // the player's own eye, zoomed on the action (first person, narrow FOV): what the hands do, as seen in game
  Z: { g: { eye: null, at: [13, 5, 8] }, fov: 30 },
  Y: { g: { eye: null, at: [3.5, 4, 8] }, fov: 30 },   // the revolver's cylinder
};

function tilesFor(id, atts) {
  const S = VM.gunSetup(id, atts), C = S.G.clips;
  const tiles = [['HIP', {}], ['HIP LEFT', { cam: CAM.L }], ['HIP RIGHT', { cam: CAM.R }], ['ADS', { ads: 1 }], ['ADS 12 DEG', { ads: 1, fovOverride: 12 }], ['SPRINT', { sprint: 1 }]];
  { // close-ups of both rest hands (0.3 blocks from the held point)
    const ev = VM.evaluate(S, { ammo: 5 });
    const P = (n) => { const an = S.G.anchors[n]; if (!an) return null; const base = an.part ? ev.partMats[an.part] : ev.m; return M.pt(base, an.p.map((v) => v / 16)).slice(0, 3); };
    const gd = (d) => { const v = M.dir(ev.m, d); const l = Math.hypot(...v); return v.map((q) => q / l); };
    const cam = (p, d, label) => { if (!p) return; const dir = gd(d), up = gd([0, 1, 0]); tiles.push([label, { cam: { eye: p.map((v, i) => v + dir[i] * 0.3), at: p, up, fov: 40 } }]); };
    cam(P('gripR'), [0.15, 0.1, 1], 'R CLOSE RIGHT'); cam(P('gripR'), [0.15, 0.1, -1], 'R CLOSE LEFT');
    cam(P(S.G.leftRest || 'gripL'), [0.1, -0.5, -1], 'L CLOSE LEFT'); cam(P(S.G.leftRest || 'gripL'), [0.1, -0.3, 1], 'L CLOSE RIGHT');
  }
  for (const [role, ts, extra, side] of PLAN[id] || []) {
    const clip = role === '' ? '' : C[role] !== undefined ? C[role] : role;
    if (clip === null) continue;
    for (const t of ts) {
      const st = Object.assign({ clip: clip || undefined, t }, extra || {});
      const label = (extra && extra.label) || ((clip || role) + ' ' + t).toUpperCase();
      tiles.push([label, st]);
      if (clip) tiles.push([label + ' ' + side, Object.assign({ cam: CAM[side] }, st)]);
    }
  }
  return { S, tiles };
}

function run(ids, opt = {}) {
  if (!ids.length) ids = Object.keys(PLAN);
  const out = opt.out || path.join(__dirname, 'out', 'v06p-hands');
  fs.mkdirSync(out, { recursive: true });
  const files = [];
  for (const id of ids) {
    const { S, tiles } = tilesFor(id, opt.att ? opt.att.split(',') : []);   // --att drum50
    if (opt.only) { const re = new RegExp(opt.only, 'i'); for (let i = tiles.length - 1; i >= 0; i--) if (!re.test(tiles[i][0])) tiles.splice(i, 1); }
    const cols = opt.cols || 4, tw = opt.tw || 480, th = Math.round(tw * 9 / 16), rows = Math.ceil(tiles.length / cols);
    const cv = new E.Canvas(cols * tw + (cols + 1) * 6, rows * th + (rows + 1) * 6 + 20, [24, 26, 30]);
    E.text(cv, id + ' hands (v06p-hands-b)' + (opt.tag ? '  ' + opt.tag : ''), 6, 6, [230, 230, 230], 2);
    tiles.forEach(([label, st], i) => {
      const vp = [6 + (i % cols) * (tw + 6), 26 + Math.floor(i / cols) * (th + 6), tw, th];
      const s = Object.assign({ ammo: 5, debugArms: true }, st);
      if (st.cam && st.cam.g) { // gun-relative camera: placed with this frame's gun matrix
        const m = VM.evaluate(S, Object.assign({}, s, { cam: undefined })).m, P = (q) => M.pt(m, q.map((v) => v / 16)).slice(0, 3), d = M.dir(m, [0, 1, 0]);
        s.cam = { eye: st.cam.g.eye ? P(st.cam.g.eye) : [0, 0, 0], at: P(st.cam.g.at), up: st.cam.g.eye ? d : [0, 1, 0], fov: st.cam.fov };
      }
      if (st.fovOverride) { // the sight picture: same eye and pose, narrow camera
        const keep = VM.CFG.adsFov; VM.CFG.adsFov = st.fovOverride; try { VM.drawTile(cv, vp, S, s, label); } finally { VM.CFG.adsFov = keep; }
      } else VM.drawTile(cv, vp, S, s, label);
    });
    const f = path.join(out, id + (opt.suffix || '') + '.png'); cv.save(f); files.push(f); console.log(f);
  }
  return files;
}

if (require.main === module) {
  const a = process.argv.slice(2), opt = {};
  for (const k of ['only', 'out', 'cols', 'tag', 'suffix', 'tw', 'att']) { const i = a.indexOf('--' + k); if (i >= 0) { opt[k] = a[i + 1]; a.splice(i, 2); } }
  if (opt.cols) opt.cols = +opt.cols; if (opt.tw) opt.tw = +opt.tw;
  run(a, opt);
}
module.exports = { run, PLAN };
